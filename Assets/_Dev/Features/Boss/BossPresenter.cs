using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatHud;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスの Model と View を繋ぐ Presenter。
    ///
    /// - 毎フレーム：プレイヤーとの距離・角度・アニメ進捗を集めて Model に考えさせ、
    ///   結果（アニメ・移動・旋回・当たり判定）を View に反映し、当たった相手に被弾を渡す。
    /// - <see cref="IHittable"/>：プレイヤーの剣がボスの Hurtbox を拾うと呼ばれ、Model にダメージを入れる。
    /// - HUD：戦闘開始でボスバーを出し、HP の変化を流し、撃破で隠す（BossHudModel は親スコープ＝プレイヤー側のもの）。
    ///
    /// 【親スコープ】BossScope は PlayerControllerScope の子なので、IPlayerView（プレイヤーの位置）・
    /// BossHudModel（HUD）をそのまま注入できる。
    /// </summary>
    public sealed class BossPresenter : IStartable, ITickable, IDisposable, IHittable, IParryable, IHitFreezable, IDeathblowTarget, ISlowable, IPoiseBreakable
    {
        readonly BossModel _model;
        readonly IBossView _view;
        readonly IPlayerView _player;
        readonly BossHudModel _hud;
        readonly CombatEventHub _combatEvents;
        readonly IBossArenaView _arena;
        readonly EncounterModel _encounter;
        readonly TinkerTinker.Tide.TideModel _tide;
        readonly PlayerActivity _activity; // プレイヤーの行動の記録（頭脳を持つボスが読む）
        readonly CompositeDisposable _disposables = new();
        Transform _grabAnchor; // 拘束攻撃で最後に掴みに行った部位（プレイヤーが捕まった知らせが自分宛てか見分ける）

        // 攻撃判定：「同じ技で同じ相手に 1 回だけ」の記録係と、判定結果の受け皿。
        readonly HitRegistry _hitRegistry = new();
        readonly List<BladeHitCandidate> _candidates = new();

        readonly List<BladeHitCandidate> _blastCandidates = new();
        readonly Action<Vector3> _onProjectileImpact;

        int _lastAnimationSerial = -1;
        int _lastProjectileSerial;
        int _lastLandingSerial;
        int _lastRoarSerial;
        int _lastTakeOffSerial;
        int _lastImpactSerial;
        int _lastTelegraphSerial;
        int _lastGlintSerial;
        int _lastReappearSerial;
        int _lastLeapAimSerial, _lastLeapDropSerial, _lastLeapImpactSerial;
        Vector3 _leapTarget;
        bool _wasVanished;
        bool _wasBurrowing;
        float _orthrusNovaTimer;
        int _lastCueSwingId = -1;
        int _lastBreathSerial = -1;

        /// <summary>ボス部屋に入った時に自動で歩かせる秒数（歩きの速さ 1.6m/s で約 4m）。</summary>
        const float AutoWalkSeconds = 2.5f;
        readonly List<ElectricRing> _rings = new();
        // 潮柱（港の武将）：予告を出して噴くのを待っている柱。
        readonly List<Geyser> _geyserBuild = new();
        readonly List<(Vector3 pos, float timer)> _geysers = new();      // 広がっている電撃の輪（カニの第 2 形態）
        readonly List<BladeHitCandidate> _ringCandidates = new();
        bool _breathing;      // ブレスの音が鳴っている（BreathEnd を出すまで）
        float _breathQuiet;   // ブレスの当たり区間が途切れてからの秒数

        public BossPresenter(BossModel model, IBossView view, IPlayerView player, BossHudModel hud, CombatEventHub combatEvents,
                             IBossArenaView arena, EncounterModel encounter, TinkerTinker.Tide.TideModel tide, PlayerActivity activity)
        {
            _activity = activity;
            _arena = arena;
            _encounter = encounter;
            _tide = tide;
            _model = model;
            _view = view;
            _player = player;
            _hud = hud;
            _combatEvents = combatEvents;
            // 着弾コールバックは使い回す（毎発ラムダを new しない）。
            _onProjectileImpact = center =>
            {
                ApplyBlast(center, _view.Settings.ProjectileBlastRadius, _view.Settings.ProjectileDamage);
                Publish(BossCueKind.ShotImpact, center);
            };
        }

        public void Start()
        {
            // 乱数の種は固定しない（毎回違う行動パターン）。テストでは Model に固定の種を渡して再現する。
            _model.Initialize(_view.Settings, _view.Attacks, Environment.TickCount);
            _view.BindHittable(this);
            // 最後に制圧した拠点の位置を覚える（SummonAtCapturedBase の中ボスをそこへ降ろすため）。
            _encounter.BaseEvents
                .Subscribe(e => { if (e.Kind == BaseCampEventKind.Captured) { _lastCapturedBase = e.Position; _hasCapturedBase = true; } })
                .AddTo(_disposables);

            _model.State
                .Subscribe(state =>
                {
                    // 登場前は姿もロックオンも無し。降りてくるところから見せる。
                    _view.SetVisible(state != BossState.Hidden);
                    if (state == BossState.Hidden) _view.SetTargetable(false);
                    if (state == BossState.Arrive)
                    {
                        _view.SetTargetable(true);
                        Publish(BossCueKind.Arrive, _view.Position);
                        // 海の中から現れる登場（カニ）：浮かび上がる瞬間に水柱で体を包む（見た目だけ・ダメージ無し）。
                        // ゆっくり床から生えてくるように見えた（2026-10-07）ので、浮上は一瞬にして水しぶきで隠す。
                        if (_view.Settings.EntranceAltitude < 0f) SurfaceBurst(_view.SnapToGround(_view.Position));
                        // 見せ場：降りてくるボスへカメラを向ける（名乗りまで離さない）。
                        Spotlight(BossSpotlightKind.Arrive);
                    }
                    // 名乗り（登場の咆哮・抜刀）：名前を大きく出す。形態変化の咆哮（PhaseShift）では出さない。
                    if (state == BossState.Intro) Spotlight(BossSpotlightKind.Title);
                    if (state == BossState.Dead) Spotlight(BossSpotlightKind.Defeated);
                    // 節目の演出（画面 FX・揺れ・スロー）。中身は演出側（CombatFxDirector）が決める。
                    if (state == BossState.KnockdownStart) Publish(BossCueKind.Knockdown, _view.MuzzlePosition);
                    if (state == BossState.Dead)
                    {
                        Publish(BossCueKind.Defeated, _view.MuzzlePosition);
                        // 葬られた：倒れるモーションの後、体が灰になって昇る（使徒も聖骸も。2026-12-12）。
                        _view.BeginAshen();
                        _combatEvents.PublishEmbers(TinkerTinker.GameFlow.GrowthRules.BossEmbers(_view.IsFinalBoss), _view.Position);
                        if (!_view.Settings.KeepArenaSealedOnDeath) _arena.SetSealed(false); // 撃破で霧が晴れる（2 連戦前座は閉じたまま）
                        // 中ボス（使徒）：討ち取ったことを知らせる（ボス部屋内の前座ボスは除く）。
                        if (!_view.IsFinalBoss && !_arena.Exists) _encounter.ReportGeneral(GeneralEventKind.Defeated, _view.DisplayName, _view.Position);
                    }
                    if (state == BossState.Arrive && !_view.IsFinalBoss && !_arena.Exists)
                        _encounter.ReportGeneral(GeneralEventKind.Appeared, _view.DisplayName, _view.Position);
                    // 戦闘開始（咆哮）でボスバーを出す。撃破で隠し、ロックオンできなくする。
                    if (state == BossState.Intro) _hud.Show(_view.DisplayName, HpRatio, _view.Epithet);
                    if (state == BossState.Dead)
                    {
                        _hud.Hide();
                        _view.SetTargetable(false);
                    }
                })
                .AddTo(_disposables);

            _model.Hp
                .Subscribe(_ => _hud.SetHpRatio(HpRatio))
                .AddTo(_disposables);
            // 体幹（HP バーの下の帯）。ダウン中は 0（崩れた）のまま＝灯葬の好機が見える。
            _model.Poise
                .Subscribe(p => _hud.SetPoiseRatio(_model.CurrentMaxPoise > 0f ? p / _model.CurrentMaxPoise : 1f))
                .AddTo(_disposables);

            // 拘束攻撃：プレイヤーが自分の部位に捕まったら締め上げのモーションへ（咆哮の声）、離されたら隙へ。
            _combatEvents.PlayerGrabbed
                .Subscribe(anchor =>
                {
                    if (anchor == null || anchor != _grabAnchor) return;
                    if (_model.BeginGrabHold()) Publish(BossCueKind.Roar, _view.GetPartPosition("Head"));
                })
                .AddTo(_disposables);
            _combatEvents.PlayerGrabReleased
                .Subscribe(anchor => { if (anchor != null && anchor == _grabAnchor) _model.EndGrabHold(); })
                .AddTo(_disposables);

            // プレイヤーが倒れて灯火台から復活したら、ボス戦をやり直す（撃破済みならそのまま）。
            _combatEvents.PlayerRespawned
                .Subscribe(_ => ResetBattle())
                .AddTo(_disposables);

            // 雑魚の撃破数が規定に届くまで、ボス部屋の門は施錠（通れない）。届いたら解錠。
            _encounter.BossUnlocked
                .Subscribe(unlocked => _arena.SetLocked(!unlocked))
                .AddTo(_disposables);
        }

        /// <summary>
        /// ボス戦をやり直す（フロムゲーと同じ：倒れたらボスは HP 満タンで登場前に戻り、霧の門も開く）。
        /// 登場前（まだ戦っていない）・撃破済みなら何もしない。
        /// </summary>
        void ResetBattle()
        {
            BossState s = _model.State.CurrentValue;
            if (s == BossState.Hidden || s == BossState.Dead) return;
            Spotlight(BossSpotlightKind.Cancel);
            // 中ボス：戦いが取りやめになったことを知らせる（雑魚の補充を止めていたのを戻す）。ボス部屋内の前座ボスは除く。
            if (!_view.IsFinalBoss && !_arena.Exists) _encounter.ReportGeneral(GeneralEventKind.Retreated, _view.DisplayName, _view.Position);
            _view.ResetToHome();
            _model.Initialize(_view.Settings, _view.Attacks, Environment.TickCount); // Hidden へ（購読が姿とロックオンを消す）
            _view.ApplyAltitude(_model.CurrentAltitude);
            _rings.Clear();
            _hud.Hide();
            _arena.ResetBattle();
            // 壊した部位は元に戻る（やり直し）。
            _breakDamage.Clear();
            _brokenParts.Clear();
            _view.RestoreParts();
        }

        float HpRatio => _view.Settings.MaxHp > 0f ? _model.Hp.CurrentValue / _view.Settings.MaxHp : 0f;

        public void Tick()
        {
            float dt = Time.deltaTime;

            // --- 1. 状況を集める ---
            Vector3 toPlayer = _player.CharacterPosition - _view.Position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            Vector3 forward = _view.Forward;
            forward.y = 0f;
            float absAngle = distance > 0.01f ? Vector3.Angle(forward, toPlayer) : 0f;
            float signedAngle = distance > 0.01f ? Vector3.SignedAngle(forward, toPlayer, Vector3.up) : 0f;
            float nt = _view.GetNormalizedTime(_model.Animation);

            // --- 1.5 ボス部屋：プレイヤーが中に入ったら呼び寄せて、入口を霧で閉じる（2 連戦の後半は外部合図を待つ）---
            if (_arena.Exists && _model.IsHidden && !_view.Settings.WaitForExternalSummon)
            {
                Vector3 fromCenter = _player.CharacterPosition - _arena.Center;
                fromCenter.y = 0f;
                if (fromCenter.magnitude <= _arena.Radius)
                {
                    _model.Summon();
                    _arena.SetSealed(true);
                    // フロムゲーの霧の門：入った瞬間は操作を取り上げて、部屋の中心へ数歩あるかせる（その間にボスが降りてくる）。
                    _combatEvents.PublishPlayerAutoWalk(new AutoWalkRequest(-fromCenter.normalized, AutoWalkSeconds));
                }
            }

            // --- 1.6 中ボス（武将）：拠点を規定数制圧し、プレイヤーが平原にいたら呼び寄せる（ボス部屋も自動歩きも無し）---
            if (!_arena.Exists && _model.IsHidden)
            {
                var st = _view.Settings;
                int captured = _encounter.BasesCaptured.CurrentValue;
                if (_encounter.MusouRun)
                {
                    // エリア制：エリア 3 を片付けて使徒の広場へ入ったら呼ぶ（以前は累計 500 体）。
                    if (!_view.IsFinalBoss && st.SummonOnBasesCaptured > 0 && _encounter.MusouApostleReady)
                    {
                        _view.Warp(_player.CharacterPosition + _player.CharacterForward * 10f, _player.CharacterPosition);
                        _model.Summon();
                    }
                }
                else if (ShouldSummonByBases(st.SummonOnBasesCaptured, captured,
                                        Flat(_player.CharacterPosition - _view.HomePosition).magnitude, st.SummonRadius))
                {
                    _model.Summon();
                }
                // 最後に制圧した拠点の近くにプレイヤーがいれば、そこへ降ろす（最初の位置で待ち続けて現れないのを防ぐ）。
                else if (st.SummonAtCapturedBase && _hasCapturedBase &&
                         ShouldSummonByBases(st.SummonOnBasesCaptured, captured,
                                             Flat(_player.CharacterPosition - _lastCapturedBase).magnitude, CapturedBaseSummonRadius))
                {
                    Vector3 toward = Flat(_player.CharacterPosition - _lastCapturedBase);
                    Vector3 spot = _lastCapturedBase + (toward.sqrMagnitude > 1f ? toward.normalized * CapturedBaseOffset : Vector3.zero);
                    _view.Warp(spot, _player.CharacterPosition);
                    _model.Summon();
                }
            }

            // --- 2. 考える ---
            _model.Tick(new BossSenses(distance, absAngle, nt, signedAngle, _activity != null ? _activity.Read : default), dt);
            LogBrainDecision();

            // --- 2.5 霧隠れ：消えている間は姿・食らい判定・ロックオンを切る。現れる瞬間にプレイヤーの背後へ移す ---
            bool vanished = _model.IsVanished;
            if (vanished != _wasVanished && !_model.IsHidden) // 登場前（倒れてやり直し）に姿を出さない
            {
                _wasVanished = vanished;
                _view.SetVisible(!vanished);
                _view.SetTargetable(!vanished);
                Vector3 feet = _view.SnapToGround(_view.Position);
                if (vanished) _view.PlayBlast(feet, 2.5f * _view.BodyScale, true); // 霧に溶ける時の小さな波紋
            }
            if (_lastReappearSerial != _model.ReappearSerial)
            {
                _lastReappearSerial = _model.ReappearSerial;
                Vector3 back = _player.CharacterForward;
                back.y = 0f;
                back = back.sqrMagnitude > 1e-4f ? back.normalized : -toPlayer.normalized;
                Vector3 at = _player.CharacterPosition - back * _view.Settings.VanishBehindDistance;
                _view.Warp(at, _player.CharacterPosition);
                if (_arena.Exists) _view.ClampInside(_arena.Center, _arena.Radius); // 壁の外には現れない
                // 現れた合図：頭が赤く光る（ディレイ攻撃の予告と同じ光と音）＝振り向いて避ける・弾く。
                Publish(BossCueKind.Telegraph, _view.MuzzlePosition);
            }

            // --- 2.6 霧への大跳躍（カエル）／地中潜り＆飛び出し（第 4 章の蛇：LeapAltitude < 0） ---
            bool burrow = _view.Settings.LeapAltitude < 0f;
            bool isBurrowing = burrow && _model.State.CurrentValue == BossState.Leap && _model.CurrentAltitude < -0.05f;
            if (isBurrowing && !_wasBurrowing)
            {
                // 地中へ潜り始める瞬間：足元に衝撃波と土柱を出して「地面を砕いて潜る」手応えを作る。
                Vector3 feet = _view.SnapToGround(_view.Position);
                float r = Mathf.Max(4f, _view.Settings.LeapBlastRadius * 0.7f);
                _view.PlayBlast(feet, r, true);
                _view.PlayGeyser(feet, Mathf.Max(3.2f, _view.Settings.LeapBlastRadius * 0.6f));
                Publish(BossCueKind.Stomp, feet);
            }
            _wasBurrowing = isBurrowing;

            if (_lastLeapAimSerial != _model.LeapAimSerial)
            {
                _lastLeapAimSerial = _model.LeapAimSerial;
                _leapTarget = _view.SnapToGround(_player.CharacterPosition);
                // 島の上のプレイヤーには、島のすぐ外の水面から飛び出す（第 5 章のサメ。フィルタが無ければそのまま）。
                if (_view.LeapTargetFilter != null) _leapTarget = _view.LeapTargetFilter(_leapTarget);
                _view.ShowGeyserWarning(_leapTarget, _view.Settings.LeapBlastRadius, _model.LeapWarningSeconds);
                Publish(BossCueKind.LeapAim, _leapTarget); // カメラが引いて着地点と周りを見せる
            }
            if (_lastLeapDropSerial != _model.LeapDropSerial)
            {
                _lastLeapDropSerial = _model.LeapDropSerial;
                _view.Warp(_leapTarget, _player.CharacterPosition);
                if (_arena.Exists) _view.ClampInside(_arena.Center, _arena.Radius);
                if (burrow)
                {
                    // 地中から飛び出す瞬間：地表を割って土柱と衝撃波を噴き上げ、ぬるっと出る違和感を無くす。
                    Vector3 burst = _view.SnapToGround(_view.Position);
                    _view.PlayGeyser(burst, Mathf.Max(4f, _view.Settings.LeapBlastRadius * 0.85f));
                    _view.PlayBlast(burst, Mathf.Max(3.5f, _view.Settings.LeapBlastRadius * 0.65f), true);
                    Publish(BossCueKind.Geyser, burst);
                }
            }
            if (_lastLeapImpactSerial != _model.LeapImpactSerial)
            {
                _lastLeapImpactSerial = _model.LeapImpactSerial;
                Vector3 center = _view.SnapToGround(_view.Position);
                _view.PlayBlast(center, _view.Settings.LeapBlastRadius, true);
                if (burrow) _view.PlayGeyser(center, Mathf.Max(3.5f, _view.Settings.LeapBlastRadius * 0.7f));
                ApplyBlast(center, _view.Settings.LeapBlastRadius, _view.Settings.LeapDamage);
                Publish(BossCueKind.LandingImpact, center);
                // 第 3 章バトラクス大技：第 2 形態の大跳躍着地から、周囲 5 点に時間差の赤霧衝撃波を噴かせる。
                if (!burrow && _model.Phase.CurrentValue >= 2 && IsBatrachus)
                    QueueRingGeysers(center, 5, 6.5f, 0.75f, 0.12f);
            }

            // --- 3. 見た目と移動に反映 ---
            _view.SetAnimationSpeed(_model.AnimationSpeed * _model.AnimationSpeedScale);
            _view.SetSlowed(_model.IsSlowed);
            // 旋回アニメの終わり：向きを確定するのと、待機アニメへの切り替えを同じフレームで行う（見た目がつながる）。
            if (_model.TurnCommitDegrees != 0f) _view.RotateBy(_model.TurnCommitDegrees);
            if (_model.AnimationSerial != _lastAnimationSerial)
            {
                _view.PlayAnimation(_model.Animation, _model.AnimationFade);
                _lastAnimationSerial = _model.AnimationSerial;
            }
            if (_model.StrafeSpeed != 0f) _view.MoveRight(_model.StrafeSpeed * dt);
            if (_model.TurnSpeed > 0f)
            {
                if (float.IsNaN(_model.DesiredPlayerAngle))
                {
                    _view.TurnTowards(_player.CharacterPosition, _model.TurnSpeed * dt);
                }
                else
                {
                    // 「プレイヤーを正面から DesiredPlayerAngle の方向に置く」向き＝プレイヤーへの向きをその角度だけ逆に回した方向。
                    Vector3 dir = Quaternion.Euler(0f, -_model.DesiredPlayerAngle, 0f) * toPlayer;
                    _view.TurnTowards(_view.Position + dir, _model.TurnSpeed * dt);
                }
            }
            if (_model.MoveSpeed != 0f) _view.MoveForward(_model.MoveSpeed * dt); // 負＝ステップで後ろへ
            // 部屋があれば、飛びかかりや急降下で壁を突き抜けないよう部屋の中に留める。
            // 空中では壁の上を飛べるので少し外まで許す（旋回飛行・急襲の飛び抜けの余地）。
            if (_arena.Exists) _view.ClampInside(_arena.Center, _arena.Radius + (_model.IsAirborne ? 12f : 0f));
            // ブレスの狙い：頭の向きをプレイヤーへどれだけ寄せるか。
            _view.SetBreathAim(_player.CharacterPosition, _model.BreathAimWeight);
            _view.ApplyAltitude(_model.CurrentAltitude);

            // --- 3.2 飛び道具：Model が「撃つ」「着地で叩く」と決めた回数だけ実行する ---
            // （番号の差分で見るので、1 フレームに 2 発撃つ判定が出ても取りこぼさない）
            while (_lastProjectileSerial < _model.ProjectileSerial)
            {
                _lastProjectileSerial++;
                FireProjectile();
            }
            if (_lastLandingSerial != _model.LandingSerial)
            {
                _lastLandingSerial = _model.LandingSerial;
                Vector3 center = _view.SnapToGround(_view.Position);
                _view.PlayBlast(center, _view.Settings.LandingBlastRadius, true);
                ApplyBlast(center, _view.Settings.LandingBlastRadius, _view.Settings.LandingDamage);
                Publish(BossCueKind.LandingImpact, center);
                // 港の武将：降り立った足元を囲んで潮柱が 2 重に噴き上がる＝海が割れて現れる。
                if (_view.Settings.EntranceGeysers > 0)
                    StartGeysers(GeyserPattern.Rings, _view.Settings.EntranceGeysers, center, _view.Forward);
            }
            // 飛び立ち：地面を蹴った瞬間に足元から砂煙と揺れ（巨大な焦げ跡が出ないよう半径を控えめに）。
            if (_lastTakeOffSerial != _model.TakeOffSerial)
            {
                _lastTakeOffSerial = _model.TakeOffSerial;
                Vector3 ground = _view.SnapToGround(_view.Position);
                Publish(BossCueKind.TakeOff, ground);
            }
            // 地面を叩く一撃：部位の真下に衝撃波（見た目）と揺れ。
            if (_lastImpactSerial != _model.ImpactSerial)
            {
                _lastImpactSerial = _model.ImpactSerial;
                Vector3 ground = _view.SnapToGround(_view.GetPartPosition(_model.ImpactPart));
                _view.PlayBlast(ground, 4.5f * _view.BodyScale, true);
                Publish(BossCueKind.Stomp, ground);
                // 港の武将：突いた所から潮柱（技ごとの並び方）。
                int atk = _model.CurrentAttackIndex;
                if (atk >= 0 && atk < _view.Attacks.Count && _view.Attacks[atk].Geysers != GeyserPattern.None)
                    StartGeysers(_view.Attacks[atk].Geysers, _view.Attacks[atk].GeyserCount, ground, _view.Forward);
                // 第 2 形態（祭殿が浅瀬になった後）のカニ：叩いた所から水面を伝う電撃の輪が広がる。
                var st = _view.Settings;
                if (st.ElectricRingPhase > 0 && _model.Phase.CurrentValue >= st.ElectricRingPhase && st.ElectricRingDamage > 0f)
                {
                    _rings.Add(new ElectricRing(ground, st.ElectricRingSpeed, st.ElectricRingRadius, st.ElectricRingWidth));
                    _view.PlayElectricRing(ground, st.ElectricRingSpeed, st.ElectricRingRadius, st.ElectricRingWidth);
                    Publish(BossCueKind.ElectricRing, ground);
                }
            }
            TickElectricRings(dt);
            TickGeysers(dt);
            // 当てる部位の光り：最初の当たり区間が開く少し前（避けるタイミングの合図）。
            // 攻撃の予告（扇・閃き・光の玉）：技の間だけ「最初の当たりまでの残り秒」を流す。技の外は -1（予告を消す）。
            _view.SetAttackTelegraph(_model.State.CurrentValue == BossState.Attack ? _model.FirstHitIn : -1f,
                                     _model.CurrentAttackIndex, _model.FirstHitPart);
            if (_lastGlintSerial != _model.GlintSerial)
            {
                _lastGlintSerial = _model.GlintSerial;
                var part = string.IsNullOrEmpty(_model.GlintPart) ? null : _view.GetPartTransform(_model.GlintPart);
                Publish(BossCueKind.Glint, part != null ? part.position : _view.MuzzlePosition);
            }
            // ディレイ攻撃の溜め：頭（口）が光る予告。
            if (_lastTelegraphSerial != _model.TelegraphSerial)
            {
                _lastTelegraphSerial = _model.TelegraphSerial;
                Publish(BossCueKind.Telegraph, _view.MuzzlePosition);
            }
            if (_lastRoarSerial != _model.RoarSerial)
            {
                _lastRoarSerial = _model.RoarSerial;
                bool phaseShift = _model.State.CurrentValue == BossState.PhaseShift;
                Vector3 feet = _view.SnapToGround(_view.Position);
                // 形態変化の咆哮は、見た目だけの衝撃波（ダメージ無し）を足元から広げて「空気が変わった」を見せる。
                if (phaseShift) _view.PlayBlast(feet, 9f * _view.BodyScale, true);
                // 最初の咆哮（登場時）は、足元から広がる衝撃波で近くのプレイヤーにダメージ（回避で抜ける・ガードで受ける。弾けない）。
                // 登場の咆哮で気を抜いていると食らう＝「ボスが来た」の一撃。
                else if (_view.Settings.RoarDamage > 0f)
                {
                    float radius = _view.Settings.RoarBlastRadius;
                    _view.PlayBlast(feet, radius, true);
                    ApplyBlast(feet, radius, _view.Settings.RoarDamage);
                }
                Publish(phaseShift ? BossCueKind.PhaseShift : BossCueKind.Roar, _view.MuzzlePosition);
                if (phaseShift) _arena.OnPhaseShift(); // 第 3 章：祭殿に霧が満ちる
                // 第 6 章オルトロス大技：第 2 形態への咆哮で周囲 6 本の業火の火柱リングを噴き上げる。
                if (phaseShift && IsOrthrus)
                {
                    QueueRingGeysers(feet, 6, 7.2f, 0.95f, 0.08f);
                    _orthrusNovaTimer = 10f;
                }
                // 第 2 形態の咆哮で親衛隊を呼ぶ（群れの Presenter が合図で部隊を出す）。
                if (phaseShift && _view.PhaseSquad != null) _encounter.TriggerSquad(_view.PhaseSquad);
            }

            // 第 6 章オルトロス第 2 形態：10 秒ごとに周囲へ業火の火柱リング（大技）を放つ。
            if (IsOrthrus && _model.Phase.CurrentValue >= 2 && _model.State.CurrentValue != BossState.Dead
                && _model.State.CurrentValue != BossState.Hidden && _model.State.CurrentValue != BossState.Dormant)
            {
                _orthrusNovaTimer -= dt;
                if (_orthrusNovaTimer <= 0f && (_model.State.CurrentValue == BossState.Observe || _model.State.CurrentValue == BossState.Chase))
                {
                    _orthrusNovaTimer = 10f;
                    Vector3 feet = _view.SnapToGround(_view.Position);
                    _view.PlayBlast(feet, 4.5f, true);
                    QueueRingGeysers(feet, 6, 7.2f, 1.05f, 0.1f);
                }
            }

            // --- 3.5 押し合い：プレイヤーが胴体にめり込んでいたら外へ押し出す
            //     （撃破後は体が崩れる・飛行中は頭上を通る・登場前は姿が無いので押さない）---
            if (_model.State.CurrentValue != BossState.Dead && !_model.IsAirborne && !_model.IsHidden && !_model.IsVanished)
            {
                _view.GetBody(out Vector3 bodyA, out Vector3 bodyB, out float bodyRadius);
                Vector3 push = BodyPush.Resolve(bodyA, bodyB, bodyRadius, _player.CharacterPosition, _player.BodyRadius);
                if (push != Vector3.zero) _player.Displace(push);
            }

            // --- 3.8 攻撃の当たり区間が開いた瞬間を知らせる（音：爪を振る風切り／ブレスの噴射）---
            bool breathNow = false;
            foreach (var w in _model.ActiveHits) if (w.Part == "Breath") breathNow = true;
            // ブレスの止み：区間の切れ目（数フレーム）で止めないよう、0.6 秒出ていなかったら止んだとみなす。
            if (breathNow) _breathQuiet = 0f;
            else if (_breathing && (_breathQuiet += dt) > 0.6f)
            {
                _breathing = false;
                Publish(BossCueKind.BreathEnd, _view.MuzzlePosition);
            }
            if (_model.ActiveHits.Count > 0 && _model.HitSwingId != _lastCueSwingId)
            {
                _lastCueSwingId = _model.HitSwingId;
                bool breath = false;
                foreach (var w in _model.ActiveHits) if (w.Part == "Breath") breath = true;
                // ブレスは 3 区間続けて浴びせるので、最初の区間（同じ技の中）だけ鳴らす。
                if (!breath) Publish(BossCueKind.Swing, _view.GetPartPosition(_model.ActiveHits[0].Part));
                else if (_model.AttackSerial != _lastBreathSerial)
                {
                    _lastBreathSerial = _model.AttackSerial;
                    _breathing = true;
                    _breathQuiet = 0f;
                    Publish(BossCueKind.Breath, _view.MuzzlePosition);
                }
            }

            // --- 4. 攻撃判定 ---
            _view.SweepAttack(_model.ActiveHits, _candidates);
            if (_candidates.Count == 0) return;
            // 近接（爪・顎・尻尾）は弾ける。ブレスは弾けない（ガードはできる）。
            bool parryable = true;
            foreach (var w in _model.ActiveHits) if (w.Part == "Breath") parryable = false;
            foreach (var candidate in _candidates)
            {
                // 同じ一振り（技×当たり区間）で同じ相手には 1 回だけ。連携技の 2 段目は別の一振りとして当たる。
                if (!_hitRegistry.TryRegister(_model.HitSwingId, candidate.Target)) continue;
                var hit = new HitInfo
                {
                    Damage = CurrentDamage() * candidate.DamageMultiplier * AttackPower,
                    Point = candidate.Point,
                    Direction = _view.Forward,
                    AttackerPosition = _view.Position,
                    AttackStep = _model.CurrentAttackIndex + 1,
                    // ガード不能の一撃は弾けもしない（避けるしかない）。
                    Attacker = parryable && !_model.CurrentAttackUnblockable ? this : null,
                    Unblockable = _model.CurrentAttackUnblockable,
                };
                // 拘束攻撃：捕まえる区間なら、掴む部位と締め上げの強さを渡す（ガード・パリィ不可＝避けるしかない）。
                foreach (var w in _model.ActiveHits)
                {
                    if (!w.Grab || _model.CurrentAttackIndex < 0) continue;
                    var def = _view.Attacks[_model.CurrentAttackIndex];
                    hit.Grab = true;
                    hit.GrabAnchor = _view.GetPartTransform(w.Part);
                    hit.GrabSeconds = def.GrabSeconds;
                    hit.GrabTickDamage = def.GrabTickDamage * AttackPower;
                    hit.GrabThrowDamage = def.GrabThrowDamage * AttackPower;
                    hit.Unblockable = true;
                    hit.Attacker = null;
                    _grabAnchor = hit.GrabAnchor;
                    break; // 掴む部位は最初の区間（尾の先 TailTip を先に並べる）
                }
                candidate.Target.ReceiveHit(hit);
            }
        }

        /// <summary>
        /// 電撃の輪を広げ、輪の線に地面に立っているプレイヤーが重なったら 1 回当てる（跳んでいれば当たらない）。
        /// 当てる相手は範囲の問い合わせ（QueryBlast）で輪の外周までの食らい判定を集め、輪の線の上にいる物だけ。
        /// </summary>
        void TickElectricRings(float dt)
        {
            if (_rings.Count == 0) return;
            bool dead = _model.State.CurrentValue == BossState.Dead;
            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                var ring = _rings[i];
                ring.Tick(dt);
                if (!dead && !ring.HasHit && ring.TryHit(_player.CharacterPosition, _player.IsGrounded))
                {
                    _view.QueryBlast(ring.Center, ring.Radius + ring.Width, _ringCandidates);
                    foreach (var c in _ringCandidates)
                    {
                        Vector3 dir = Flat(c.Point - ring.Center);
                        c.Target.ReceiveHit(new HitInfo
                        {
                            Damage = _view.Settings.ElectricRingDamage * AttackPower,
                            Point = c.Point,
                            Direction = dir.sqrMagnitude > 1e-4f ? dir.normalized : _view.Forward,
                            AttackerPosition = ring.Center,
                            AttackStep = 0,
                        });
                    }
                }
                if (ring.Finished || dead) _rings.RemoveAt(i);
            }
        }

        /// <summary>
        /// 海から飛び出す水しぶき：中央の太い水柱と、周りの 8 本（見た目と音・揺れだけ。当たり判定なし）。
        /// </summary>
        void SurfaceBurst(Vector3 center)
        {
            float s = _view.BodyScale;
            _view.PlayGeyser(center, 4.5f * s);
            _combatEvents.PublishBossCue(new BossCue(BossCueKind.Geyser, center, _view.IsFinalBoss, _view.Voice, _view.GeyserColor,
                    _view.PlayPackCue(BossCueKind.Geyser, center)));
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = _view.SnapToGround(center + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 3.2f * s);
                _view.PlayGeyser(p, 1.6f * s);
                _combatEvents.PublishBossCue(new BossCue(BossCueKind.Geyser, p, _view.IsFinalBoss, _view.Voice, _view.GeyserColor,
                    _view.PlayPackCue(BossCueKind.Geyser, p)));
            }
        }

        /// <summary>
        /// 潮柱を並べる：柱ごとに地面の予告（水色の円）を出し、予告＋並びの遅れのあと噴き上がる（TickGeysers）。
        /// 浅瀬では予告を水面の上に出す（水の底の円は見えにくい）。
        /// </summary>
        void StartGeysers(GeyserPattern pattern, int count, Vector3 origin, Vector3 forward)
        {
            var st = _view.Settings;
            float radius = st.GeyserRadius * _view.BodyScale;
            GeyserVolley.Build(pattern, count, origin, forward, _view.BodyScale, _geyserBuild);
            foreach (var g in _geyserBuild)
            {
                Vector3 p = _view.SnapToGround(g.Position);
                if (_tide.IsInitialized) p.y = Mathf.Max(p.y, _tide.LevelAt(p));
                float wait = st.GeyserWarning + g.Delay;
                _view.ShowGeyserWarning(p, radius, wait);
                _geysers.Add((p, wait));
            }
        }

        bool IsOrthrus => !string.IsNullOrEmpty(_view.DisplayName) && _view.DisplayName.Contains("オルトロス");
        bool IsBatrachus => !string.IsNullOrEmpty(_view.DisplayName) && _view.DisplayName.Contains("バトラクス");

        /// <summary>中心の周囲へ等間隔に予告付き柱（火柱・赤霧柱）を並べて大技を放つ。</summary>
        void QueueRingGeysers(Vector3 center, int count, float ringRadius, float baseWait, float stagger)
        {
            var st = _view.Settings;
            float radius = Mathf.Max(2.6f, st.GeyserRadius) * _view.BodyScale;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                Vector3 p = _view.SnapToGround(center + new Vector3(Mathf.Cos(a) * ringRadius, 0f, Mathf.Sin(a) * ringRadius));
                float wait = baseWait + i * stagger;
                _view.ShowGeyserWarning(p, radius, wait);
                _geysers.Add((p, wait));
            }
        }

        /// <summary>予告が塗りきった柱を噴き上げる：柱の見た目・合図（音と演出）・半径内に当てる（撃破後は出さない）。</summary>
        void TickGeysers(float dt)
        {
            if (_geysers.Count == 0) return;
            bool dead = _model.State.CurrentValue == BossState.Dead;
            var st = _view.Settings;
            float radius = Mathf.Max(2.6f, st.GeyserRadius) * _view.BodyScale;
            float damage = st.GeyserDamage > 0f ? st.GeyserDamage : 18f;
            for (int i = _geysers.Count - 1; i >= 0; i--)
            {
                var g = _geysers[i];
                g.timer -= dt;
                if (g.timer > 0f) { _geysers[i] = g; continue; }
                _geysers.RemoveAt(i);
                if (dead) continue;
                _view.PlayGeyser(g.pos, radius);
                _combatEvents.PublishBossCue(new BossCue(BossCueKind.Geyser, g.pos, _view.IsFinalBoss, _view.Voice, _view.GeyserColor,
                    _view.PlayPackCue(BossCueKind.Geyser, g.pos)));
                ApplyBlast(g.pos, radius, damage);
            }
        }

        /// <summary>攻撃を弾かれた（IParryable）：体幹が大きく削れる。</summary>
        public void OnParried(in HitInfo hit) => _model.ApplyParried();

        /// <summary>鋼の極み：体勢を最大値の何割か直接削る（IPoiseBreakable）。</summary>
        public void BreakPoiseRatio(float ratio) => _model.ApplyPoiseRatio(ratio);

        /// <summary>プレイヤーの攻撃がボス・機騎士の体幹を削る量の倍率（2026-11-15 試遊：削れ過ぎるので 0.65＝約 35% 減）。</summary>
        public const float PlayerPoiseDamageScale = 0.4f;

        void Publish(BossCueKind kind, Vector3 position) => _combatEvents.PublishBossCue(new BossCue(kind, position, _view.IsFinalBoss, _view.Voice,
            usesPackFx: _view.PlayPackCue(kind, position)));

        void Spotlight(BossSpotlightKind kind) =>
            _combatEvents.PublishBossSpotlight(new BossSpotlight(kind, _view.SpotlightFocus, _view.DisplayName, _view.Epithet, _view.IsFinalBoss, _view.IntroLine));

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// 拠点の制圧で中ボスを呼ぶか（純粋関数）。required が 0 以下なら使わない。
        /// radius が 0 より大きければ、プレイヤーが最初の位置からその距離以内にいる時だけ（遠くの灯火台にいる間に降りてこない）。
        /// </summary>
        /// <summary>最後に制圧した拠点からこの距離(m)以内にプレイヤーがいれば、そこへ中ボスを降ろす。</summary>
        const float CapturedBaseSummonRadius = 30f;
        /// <summary>降ろす点は拠点の中心（楔の台座）からプレイヤーの方へずらす(m)。</summary>
        const float CapturedBaseOffset = 7f;
        Vector3 _lastCapturedBase;
        bool _hasCapturedBase;

        public static bool ShouldSummonByBases(int required, int captured, float playerDistance, float radius)
        {
            if (required <= 0 || captured < required) return false;
            return radius <= 0f || playerDistance <= radius;
        }

        /// <summary>
        /// エネルギー弾を 1 発撃つ。狙いは「撃った瞬間のプレイヤーの足元」（追尾しない＝走っていれば避けられる）。
        /// 着弾点はプレイヤーの位置を地面に合わせた点。
        /// </summary>
        void FireProjectile()
        {
            var settings = _view.Settings;
            Vector3 target = _view.SnapToGround(_player.CharacterPosition);
            _view.FireProjectile(_view.MuzzlePosition, target, settings.ProjectileSpeed, settings.ProjectileBlastRadius, _onProjectileImpact);
            Publish(BossCueKind.Shot, _view.MuzzlePosition);
        }

        /// <summary>
        /// 範囲攻撃（弾の爆発・着地の衝撃波）の判定とダメージ。半径内の相手に 1 回ずつ当てる。
        /// 攻撃者の位置はボス本体にする（プレイヤーのガード判定＝「正面から来たか」をボスの方向で判断させる）。
        /// </summary>
        void ApplyBlast(Vector3 center, float radius, float damage)
        {
            if (_model.State.CurrentValue == BossState.Dead) return; // 撃破後に着弾した弾は無害
            _view.QueryBlast(center, radius, _blastCandidates);
            foreach (var candidate in _blastCandidates)
            {
                Vector3 dir = candidate.Point - center;
                dir.y = 0f;
                var hit = new HitInfo
                {
                    Damage = damage * AttackPower,
                    Point = candidate.Point,
                    Direction = dir.sqrMagnitude > 1e-4f ? dir.normalized : _view.Forward,
                    AttackerPosition = _view.Position,
                    AttackStep = 0,
                };
                candidate.Target.ReceiveHit(hit);
            }
        }

        /// <summary>全体の攻撃力の倍率（BossSettings.AttackPower、0 以下は 1）。</summary>
        float AttackPower => _view.Settings.AttackPower > 0f ? _view.Settings.AttackPower : 1f;

        /// <summary>今有効な当たり判定のうち、一番大きいダメージを採用する（複数部位が同時に当たっても 1 回分）。</summary>
        float CurrentDamage()
        {
            float max = 0f;
            foreach (var h in _model.ActiveHits) max = Mathf.Max(max, h.Damage);
            return max;
        }

        /// <summary>局所ヒットストップ：斬られた瞬間にボスのアニメだけ一瞬止める（攻撃側の PlayerPresenter が呼ぶ）。</summary>
        public void Freeze(float seconds) => _view.Freeze(seconds);

        /// <summary>致命の一撃を刺せるか（ダウン中・このダウンでまだ受けていない）。</summary>
        public bool CanDeathblow => _model.CanDeathblow;

        /// <summary>とどめのモーションの間は起き上がらずに待つ。</summary>
        public void BeginDeathblow(float seconds) => _model.BeginDeathblow(seconds);

        public bool ReceiveHit(in HitInfo hit)
        {
            // 体幹ダメージは HP ダメージと同じ量（強い攻撃ほど崩しやすい）。
            // 殻（カニ）：正面から斬られたら HP は少しだけ（体幹は全部削れる＝殻を叩き続けてもひっくり返せる）。
            // ひっくり返っている間（ダウン中）は腹がむき出しなので殻は効かない。
            //
            // 【手応えの差（2026-10-13）】以前は殻で受けても true を返していたので、ふつうのヒット演出（斬る音・閃光・ヒットストップ・
            // 連続ヒット数）がそのまま出て、上に火花が 1 つ増えるだけ＝「正面は通りにくい」がゲーム中に分からなかった。
            //   ・殻で受けた → ダメージは入れるが false を返す（攻撃側はヒット演出・連続ヒット数・気力の回復を出さない）。
            //     代わりに ShellDeflect（「シャキン」と弾かれる金属音・白い火花・ごく短い止まり）を出す。
            //   ・殻のあるボスの横・背中・ひっくり返った腹に入った → ふつうのヒット演出に WeakPointHit（赤橙の大きな閃光と重い打撃音）を重ねる。
            // 「同じ一振りで同じ相手に 1 回」の記録は攻撃側が ReceiveHit の前に付けるので、false を返しても毎フレーム当たり直さない。
            var st = _view.Settings;
            float hpDamage = hit.Damage * DebugDamageScale; // デバッグ：ボスを簡単に倒せるモード（エディタだけ）
            // 致命の一撃：殻（カニ）も関係なく、ダウン中に 1 回だけ。刺された後は起き上がりへ。
            if (hit.Deathblow) return _model.ApplyDeathblow(hpDamage);
            // プレイヤーの技量で体幹がよく削れる。2026-11-15 試遊「体幹が溜まりやすい」：全体に PlayerPoiseDamageScale（0.65 → 試遊2 で 0.4）を掛けて減らした。
            float poiseDamage = hit.Damage * (hit.PoiseScale > 0f ? hit.PoiseScale : 1f) * PlayerPoiseDamageScale * DifficultyTuning.BossPoiseDamageScale;
            if (st.ShellHalfAngle <= 0f)
            {
                // ドラゴン・武将は殻なし（今まで通り）。ただし刀の武将の居合の構えに斬りかかった時は刀で受け流される
                // ＝ヒット演出の代わりに弾かれる金属音と火花（殻と同じ ShellDeflect）、その直後に返しの居合が来る。
                bool ok = _model.ApplyDamage(hpDamage, poiseDamage);
                if (ok && _model.ConsumeDeflected())
                {
                    _combatEvents.PublishEnemyCue(EnemyCueKind.ShellDeflect, hit.Point);
                    return false;
                }
                // 反応なしの当たり（炎の継続ダメージ）：のけぞり・部位の反応は出さない（部位の破壊の蓄積だけ数える）。
                if (ok && hit.NoReaction) { TryBreakPart(hit, hpDamage); return true; }
                if (ok && !TryFlinch(hit, hpDamage)) ApplyPartHit(hit, hpDamage);
                return ok;
            }

            float scale = IsKnockedDown ? 1f
                : ElectricRing.ShellScale(_view.Forward, hit.AttackerPosition - _view.Position, st.ShellHalfAngle, st.ShellDamageScale);
            bool accepted = _model.ApplyDamage(hpDamage * scale, poiseDamage);
            if (!accepted) return false; // 登場前・撃破後など（何も出さない）
            if (hit.NoReaction)
            {
                // 反応なしの当たり：殻の弾き音・弱点の閃光・部位の反応は出さない（0.5 秒ごとに鳴り続けないように）。
                TryBreakPart(hit, hpDamage * scale);
                return true;
            }
            if (scale < 1f)
            {
                // 殻で受けても、大きな爪そのものへの当たりは爪の破壊に数える（殻は胴を守るだけ）。
                TryBreakPart(hit, hpDamage);
                _combatEvents.PublishEnemyCue(EnemyCueKind.ShellDeflect, hit.Point);
                return false;
            }
            _combatEvents.PublishEnemyCue(EnemyCueKind.WeakPointHit, hit.Point);
            ApplyPartHit(hit, hpDamage * scale);
            return true;
        }

        /// <summary>
        /// 部位ごとの反応（頭への重い一撃でよろける・脚を斬り続けると転ぶ）を頭脳へ渡し、起きたら手応えを出す。
        /// よろけ＝装甲を割ったような火花と「崩した」音（GuardBroken の合図）、転倒＝ダウンの演出はダウンの状態の変化で出る。
        /// </summary>
        // 部位の破壊：鍵ごとに溜まったダメージと、壊した鍵。
        readonly Dictionary<string, float> _breakDamage = new();
        readonly HashSet<string> _brokenParts = new();

        void ApplyPartHit(in HitInfo hit, float damage)
        {
            TryBreakPart(hit, damage);
            var r = _model.ApplyPartHit(hit.Part, damage, hit.Heavy || hit.Technique || hit.Launch);
            if (r == BossPartReaction.HeadStagger) _combatEvents.PublishEnemyCue(EnemyCueKind.GuardBroken, hit.Point);
        }

        /// <summary>壊せる部位に当たったらダメージを溜め、超えたら壊す（技を封じる・転ぶ・千切れる・ご褒美）。</summary>
        void TryBreakPart(in HitInfo hit, float damage)
        {
            string key = hit.BreakKey;
            if (string.IsNullOrEmpty(key) || _brokenParts.Contains(key)) return;
            _breakDamage.TryGetValue(key, out float sum);
            sum += Mathf.Max(0f, damage);
            _breakDamage[key] = sum;
            if (sum < _view.Settings.MaxHp * BossPartBreak.BreakRatio) return;
            _brokenParts.Add(key);
            _model.BreakPart(key);
            Vector3 at = _view.BreakPart(key);
            _combatEvents.PublishEnemyCue(EnemyCueKind.PartBroken, at);
            _combatEvents.PublishEmbers(BossPartBreak.EmberReward, at);
        }

        /// <summary>
        /// 機騎士ののけぞり（2026-10-27）：一撃の形・当たった向き（前後左右）・強さを頭脳へ渡す。のけぞるかどうかは BossModel が決める
        /// （大きなボスは BossSettings.FlinchDamage が 0＝のけぞらない）。
        /// </summary>
        bool TryFlinch(in HitInfo hit, float damage)
        {
            Vector3 dir = hit.Direction;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) { dir = _view.Position - hit.AttackerPosition; dir.y = 0f; }
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -_view.Forward;
            bool fromLeft = HitGeometry.ResolveSide(_view.Position, _view.Forward, hit.AttackerPosition) == HitGeometry.FromLeft;
            var side = EnemyReactions.ResolveSide(_view.Forward, dir, fromLeft);
            return _model.ApplyFlinch(damage, hit.Shape, side, hit.Heavy, hit.Technique, hit.Launch);
        }

        /// <summary>
        /// デバッグ：ボスを簡単に倒せるモード（メニュー <c>Tinker/Progress/Weak Bosses (Debug)</c>、EditorPrefs）。
        /// ON の間は、ボス・武将への HP ダメージが <see cref="DebugDamageMultiplier"/> 倍（体幹はそのまま＝ダウンの頻度は変えない）。
        /// 第 2 形態・撃破の演出・結末までをすぐ確かめるため。エディタだけ（ビルドでは常に 1）。
        /// </summary>
        public const string WeakBossesPrefKey = "TinkerTinker.WeakBosses";
        public const float DebugDamageMultiplier = 10f;

        int _loggedBrainSerial;

        /// <summary>
        /// デバッグ：頭脳が何かを決めたら「なぜそうしたか」をコンソールに出す（メニュー Tinker/Boss/Log Boss Brain、エディタだけ）。
        /// 調整の手がかり（回復を咎めすぎ・回避を読みすぎ等）を実プレイで確かめるため。
        /// </summary>
        void LogBrainDecision()
        {
            if (_model.BrainDecisionSerial == _loggedBrainSerial) return;
            _loggedBrainSerial = _model.BrainDecisionSerial;
#if UNITY_EDITOR
            if (!UnityEditor.EditorPrefs.GetBool(LogBrainPrefKey, false)) return;
            string move = _model.CurrentAttackIndex >= 0 && _model.CurrentAttackIndex < _view.Attacks.Count && _model.State.CurrentValue == BossState.Attack
                ? _view.Attacks[_model.CurrentAttackIndex].Name : _model.State.CurrentValue.ToString();
            UnityEngine.Debug.Log($"[BossBrain] {_view.DisplayName}: {_model.BrainReason} → {move}" +
                                  (_model.CurrentAttackUnblockable ? "（ガード不能）" : ""));
#endif
        }

        /// <summary>頭脳のログを出すか（EditorPrefs。Tinker/Boss/Log Boss Brain で切り替える）。</summary>
        public const string LogBrainPrefKey = "TinkerTinker.LogBossBrain";

        static float DebugDamageScale
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(WeakBossesPrefKey, false) ? DebugDamageMultiplier : 1f;
#else
                return 1f;
#endif
            }
        }

        bool IsKnockedDown
        {
            get
            {
                var s = _model.State.CurrentValue;
                return s == BossState.KnockdownStart || s == BossState.KnockdownLoop || s == BossState.KnockdownEnd;
            }
        }

        public void ApplySlow(float seconds, float speedScale) => _model.ApplySlow(seconds, speedScale);

        public void Dispose()
        {
            _disposables.Dispose();
            _view.SetSlowed(false);
            _view.BindHittable(null);
        }
    }
}

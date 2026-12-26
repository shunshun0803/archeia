using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Audio;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章④ 最後のボス「嵐牙の番人テュポーン」（サメ）の戦いの進行役。BossScope（ボスの子スコープ）が SharkConfig のある時だけ登録する。
    /// ボスの体（BossModel の状態遷移・技の当たり・隙）はそのまま使い、ここは「HP で変わる戦場」を受け持つ。
    ///
    /// 【形態】HP で 3 つ（SharkPhaseTracker）：
    ///  ・Land（〜60%）＝陸の戦い。噛みつき・爪・尾・突進・叩きつけ・挑発→大技。
    ///  ・Storm（60% 以下）＝嵐をまとう。嵐の目が祭壇へ寄って居座り（StormLockModel）、雷が降り続ける（予告つき）。体が紫白に光り、
    ///    突進が雷の道を残し（LightningTrail）、挑発・叩きつけが周りに 3〜5 本の雷を呼ぶ。祭壇の 4 本の避雷針に雷が落ちた時、サメが 6m 以内にいると
    ///    痺れる（RodShockModel：体勢が大きく削れ、半分以下ならダウン）。プレイヤーが近くに立てた呼び針でも同じ。
    ///  ・Sunk（30% 以下）＝甲板が沈む。3 秒で甲板が沈んで水が満ち（TideModel.SetFlooded）、サメは大跳躍の仕組みで「潜る → 背びれが泡の輪と
    ///    一緒に近づく（約 1.6 秒の予告）→ 足元から飛び出す」を 3 回続ける。浮き上がった隙が攻撃のチャンス。避雷針の台座の島の上は飛び出しが
    ///    島の外へ逸れる（IslandMath）代わりに、雷が余分に狙う。
    /// 【撃破】嵐が晴れる（嵐の目・落雷・雨が収まり、空が少し明るくなる）。祭壇の光が赤から水色へ祓われるのは BossArena、クリア画面は GameFlowPresenter。
    /// 【やり直し】プレイヤーが倒れて復活したら、形態・嵐の居座り・甲板・水・調整値を全部元へ戻す（ボスは登場前へ戻る）。
    /// </summary>
    public sealed class SharkPresenter : IStartable, ITickable, IDisposable
    {
        readonly BossModel _model;
        readonly IBossView _view;
        readonly FortressInteractions _hub;
        readonly CombatEventHub _events;
        readonly IPlayerView _player;
        readonly TinkerTinker.Tide.TideModel _tide;
        readonly IGameFlowView _flow;
        readonly ISoundPlayer _sound;
        readonly SharkConfig _cfg;
        readonly CompositeDisposable _disposables = new CompositeDisposable();

        readonly SharkPhaseTracker _phase = new SharkPhaseTracker();
        readonly StormLockModel _lock = new StormLockModel();
        readonly RodShockModel _shock = new RodShockModel();
        readonly DeckSinkModel _deck = new DeckSinkModel();
        readonly LightningTrail _trail = new LightningTrail();
        readonly System.Random _rng = new System.Random(5454);
        readonly List<Vector3> _islands = new List<Vector3>();
        readonly List<Vector3> _trailPoints = new List<Vector3>();
        readonly List<BladeHitCandidate> _hits = new List<BladeHitCandidate>();

        FortressFx _fx;
        SharkFin _fin;
        LayerMask _hurtMask;
        Vector3 _deckBase;
        MaterialPropertyBlock _mpb;
        float _glow;            // 体の光（0＝赤い光／1＝嵐の紫白）
        bool _wasAttacking;
        int _lastAttack = -1;
        int _lastAimSerial;
        bool _finActive;
        float _finElapsed, _finTotal, _finBubble;
        Vector3 _finStart, _finTarget;
        float _trailVisual;
        bool _defeated;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public SharkPresenter(BossModel model, IBossView view, FortressInteractions hub, CombatEventHub events, IPlayerView player,
                              TinkerTinker.Tide.TideModel tide, IGameFlowView flow, ISoundPlayer sound, SharkConfig cfg)
        {
            _model = model; _view = view; _hub = hub; _events = events; _player = player; _tide = tide; _flow = flow; _sound = sound; _cfg = cfg;
        }

        /// <summary>今の形態（確認・テスト用）。</summary>
        public SharkPhase Phase => _phase.Phase;

        public void Start()
        {
            _hurtMask = LayerMask.GetMask("Hurtbox");
            _mpb = new MaterialPropertyBlock();
            foreach (var t in _cfg.Islands) if (t != null) _islands.Add(t.position);
            if (_cfg.Deck != null) _deckBase = _cfg.Deck.position;

            _fx = _cfg.gameObject.AddComponent<FortressFx>();
            _fx.Init(_cfg.Fortress != null ? _cfg.Fortress.SparkMaterial : null, _cfg.Fortress != null ? _cfg.Fortress.EyeCloudMaterial : null);
            var finGo = new GameObject("SharkFin");
            finGo.transform.SetParent(_cfg.transform.parent, false);
            _fin = finGo.AddComponent<SharkFin>();
            _fin.Init(_cfg.FinMaterial, Mathf.Max(1f, _cfg.transform.lossyScale.x));

            _hub.RodStruck += OnRodStruck;
            _hub.LureStruck += OnLureStruck;
            _view.LeapTargetFilter = Retarget;
            _events.PlayerRespawned.Subscribe(_ => ResetBattle()).AddTo(_disposables);
            _lastAimSerial = _model.LeapAimSerial;
        }

        public void Dispose()
        {
            _hub.RodStruck -= OnRodStruck;
            _hub.LureStruck -= OnLureStruck;
            if (_view != null) _view.LeapTargetFilter = null;
            _hub.StormLockWeight = 0f;
            _hub.ElevatedPlayerStrike = 0f;
            _disposables.Dispose();
        }

        float WaterLevel => _tide.IsInitialized ? _tide.FloodWaterLevel : 0f;

        public void Tick()
        {
            float dt = Time.deltaTime, now = Time.time;
            var state = _model.State.CurrentValue;
            if (state == BossState.Dead)
            {
                if (!_defeated) OnDefeated();
                return;
            }
            if (state == BossState.Hidden || state == BossState.Dormant) return;

            float maxHp = Mathf.Max(1f, _view.Settings.MaxHp);
            if (_phase.Advance(_model.Hp.CurrentValue / maxHp, out var entered)) EnterPhase(entered);

            // 嵐の居座り・甲板の沈み。
            _lock.Tick(dt);
            _hub.StormLockWeight = _lock.Weight;
            if (_deck.Started)
            {
                _deck.Tick(dt);
                if (_cfg.Deck != null) _cfg.Deck.position = _deckBase + Vector3.down * _deck.Drop;
            }

            // 島の上のプレイヤーは雷に余分に狙われる（水中の形態）。
            bool onIsland = _phase.Phase == SharkPhase.Sunk && IslandMath.OnIsland(_islands, _cfg.IslandHalfSize, _player.CharacterPosition, WaterLevel);
            _hub.ElevatedPlayerStrike = onIsland ? SharkRules.ElevatedStrikeChance : 0f;

            TickGlow(dt);
            TickAttacks(now, state);
            TickTrail(now, dt);
            TickFin(dt);
        }

        // ================================================================ 形態の始まり

        void EnterPhase(SharkPhase phase)
        {
            if (phase == SharkPhase.Storm)
            {
                _lock.SetLocked(true);
                _hub.StormLockCenter = new Vector2(_cfg.AltarCenter.x, _cfg.AltarCenter.z);
                _hub.StormClear = false;
                // 嵐の覚醒を視覚的にド派手に見せる：周囲へ紫電スパークと落雷 3 本を放つ。
                Vector3 p = _view.Position;
                var violet = new Color(1.6f, 1.3f, 3.6f);
                _fx.Sparks(p + Vector3.up * 2f, violet, 55, 16f, 0.24f, 0.9f);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI * 2f / 3f;
                    Vector3 spot = p + new Vector3(Mathf.Cos(a) * 5.5f, 0f, Mathf.Sin(a) * 5.5f);
                    _cfg.Bolts?.Strike(spot + Vector3.up * 22f, spot, 1.8f, 0.48f, 0.45f, violet);
                }
                _view.PlayBlast(p, 7.5f, true);
                Notice("嵐が祭壇へ集まる\n避雷針の近くへサメを誘え", new Color(0.7f, 0.65f, 1f));
            }
            else if (phase == SharkPhase.Sunk)
            {
                _deck.Start();
                _tide.SetFlooded(true);
                // 大跳躍の仕組みを「水へ潜って足元から飛び出す」に使い回す（調整値を差し替え、体の頭脳にも伝える）。
                _view.OverrideSettings(SharkSwimTuning.Apply(_view.BaseSettings));
                _model.ReplaceSettings(_view.Settings);
                Vector3 p = _view.Position;
                _view.PlayGeyser(p, 8.5f);
                _fx.Sparks(p + Vector3.up * 1.5f, new Color(0.7f, 1.5f, 2.8f), 60, 18f, 0.26f, 1.0f);
                _events.PublishBossCue(new BossCue(BossCueKind.PhaseShift, p, _view.IsFinalBoss, _view.Voice,
                    new Color(0.75f, 0.85f, 1.4f, 1f), _view.PlayPackCue(BossCueKind.PhaseShift, p)));
                Notice("甲板が沈む\n水の中から牙が来る　島へ上がれ", new Color(0.6f, 0.85f, 1f));
            }
        }

        // ================================================================ 技の始まり・突進の雷の道

        void TickAttacks(float now, BossState state)
        {
            bool attacking = state == BossState.Attack;
            int idx = _model.CurrentAttackIndex;
            if (attacking && (!_wasAttacking || idx != _lastAttack))
            {
                // 第 1 形態（陸）からでも大振りの技に水しぶき・電撃スパークを添えて派手さを底上げする。
                Vector3 p = _view.SnapToGround(_view.Position);
                if (Array.IndexOf(_cfg.CallStrikeAttacks, idx) >= 0)
                {
                    if (_phase.Phase >= SharkPhase.Storm)
                        _hub.CallStrikes?.Invoke(_player.CharacterPosition, SharkRules.CallRadius, StrikeCallPattern.CountFor(_rng));
                    _fx.Sparks(p + Vector3.up * 1.6f, new Color(1.4f, 1.3f, 3.2f), 28, 12f, 0.22f, 0.65f);
                    _view.PlayGeyser(p, 4.5f);
                }
                else if (Array.IndexOf(_cfg.ChargeAttacks, idx) >= 0)
                {
                    _fx.Sparks(p + Vector3.up * 1.2f, new Color(0.8f, 1.6f, 2.8f), 22, 11f, 0.2f, 0.55f);
                }
            }
            _wasAttacking = attacking;
            _lastAttack = attacking ? idx : -1;

            // 突進中は、通った所に雷の道を敷く（嵐の形態以降）。
            if (attacking && Array.IndexOf(_cfg.ChargeAttacks, idx) >= 0 && _phase.Phase >= SharkPhase.Storm && !_model.IsVanished)
            {
                Vector3 pos = _view.SnapToGround(_view.Position);
                if (_trail.Lay(pos, now)) _fx.Sparks(pos + Vector3.up * 0.2f, new Color(1.4f, 1.2f, 2.6f), 18, 9f, 0.2f, 0.6f);
            }
        }

        void TickTrail(float now, float dt)
        {
            _trail.Expire(now);
            if (_trail.Count == 0) return;
            // 道の見た目：生きている点どうしを細い雷でつなぎ、ちらつかせる。
            _trailVisual -= dt;
            if (_trailVisual <= 0f)
            {
                _trailVisual = 0.3f;
                _trail.CopyAlive(now, _trailPoints);
                int start = Mathf.Max(0, _trailPoints.Count - 9);
                for (int i = start; i + 1 < _trailPoints.Count; i++)
                    _cfg.Bolts?.Strike(_trailPoints[i] + Vector3.up * 0.25f, _trailPoints[i + 1] + Vector3.up * 0.25f, 0.35f, 0.13f, 0.3f,
                                       new Color(1.5f, 1.3f, 3f));
            }
            Vector3 feet = _player.CharacterPosition;
            if (_trail.TryTick(feet, now)) Hurt(feet, 1.2f, SharkRules.TrailDamage);
        }

        // ================================================================ 避雷針・呼び針の痺れ

        void OnRodStruck(string id, Vector3 top) => Shock(top, top);

        void OnLureStruck(Vector3 spot) => Shock(spot + Vector3.up * 4f, spot);

        /// <summary>
        /// 雷が落ちた所（point）の近くにサメがいれば痺れさせる。from＝見た目の雷の出どころ（避雷針の先端）。
        /// 嵐の形態から（陸の形態では避雷針に雷が落ちてもサメには何も起きない）。
        /// </summary>
        void Shock(Vector3 from, Vector3 point)
        {
            if (_phase.Phase < SharkPhase.Storm) return;
            float maxPoise = Mathf.Max(1f, _view.Settings.MaxPoise);
            var r = _shock.Evaluate(_view.Position, point, Vulnerable(), _model.Poise.CurrentValue / maxPoise, Time.time);
            if (!r.Shocked) return;
            if (r.Kind == RodShockKind.Knockdown) _model.ForceKnockdown();
            _model.ApplyDamage(_view.Settings.MaxHp * r.DamageRatio, maxPoise * r.PoiseRatio);
            Vector3 body = _view.Position + Vector3.up * 2.2f * Mathf.Max(1f, _cfg.transform.lossyScale.x);
            var violet = new Color(1.4f, 1.3f, 3.4f);
            _cfg.Bolts?.Strike(from, body, 1.4f, 0.5f, 0.45f, violet);
            _cfg.Bolts?.Strike(from, body, 0.8f, 0.25f, 0.35f, new Color(2.5f, 2.5f, 3.5f));
            _fx.Sparks(body, violet, 40, 12f, 0.2f, 0.8f);
            _sound.Play(SoundId.CrabElectric, body, 1f);
            Notice(r.Kind == RodShockKind.Knockdown ? "雷がサメを貫いた\n倒れた！" : "雷がサメを貫いた\n怯んでいる", new Color(0.85f, 0.8f, 1.2f));
        }

        /// <summary>痺れさせられる状態か：陸にいて、空・水中・ダウン・登場前・咆哮・撃破後ではない。</summary>
        bool Vulnerable()
        {
            var s = _model.State.CurrentValue;
            if (s == BossState.Dead || s == BossState.Hidden || s == BossState.Dormant || s == BossState.Intro || s == BossState.PhaseShift) return false;
            return !_model.IsAirborne && !_model.IsVanished && !_model.IsKnockedDown;
        }

        // ================================================================ 水中の形態：背びれ・島

        void TickFin(float dt)
        {
            if (_lastAimSerial != _model.LeapAimSerial)
            {
                _lastAimSerial = _model.LeapAimSerial;
                if (_phase.Phase == SharkPhase.Sunk) StartFin();
            }
            if (!_finActive) return;
            _finElapsed += dt;
            if (_finElapsed >= _finTotal || _model.State.CurrentValue == BossState.Dead)
            {
                _finActive = false;
                _fin.SetVisible(false);
                return;
            }
            Vector3 p = FinPath.Position(_finStart, _finTarget, _finElapsed, _finTotal);
            p.y = WaterLevel;
            Vector3 dir = _finTarget - p;
            _fin.SetPose(p, dir);
            _fin.SetVisible(FinPath.Visible(_finElapsed, _finTotal));
            // 背びれの引き波と、飛び出す所の泡の輪（予告）。
            _fx.Sparks(p, new Color(0.8f, 0.95f, 1.2f, 0.8f), 1, 2.5f, 0.14f, 0.6f);
            _finBubble -= dt;
            if (_finBubble <= 0f)
            {
                _finBubble = 0.18f;
                float r = Mathf.Max(1.5f, _view.Settings.LeapBlastRadius * 0.85f);
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + (_finElapsed * 3f)) * Mathf.PI * 2f / 8f;
                    var q = new Vector3(_finTarget.x + Mathf.Cos(a) * r, WaterLevel + 0.05f, _finTarget.z + Mathf.Sin(a) * r);
                    _fx.Sparks(q, new Color(0.7f, 0.9f, 1.3f, 0.7f), 1, 1.8f, 0.16f, 0.9f);
                }
            }
        }

        void StartFin()
        {
            _finStart = _view.Position;
            _finStart.y = WaterLevel;
            _finTarget = _view.SnapToGround(_player.CharacterPosition);
            if (_view.LeapTargetFilter != null) _finTarget = _view.LeapTargetFilter(_finTarget);
            _finTarget.y = WaterLevel;
            _finTotal = Mathf.Max(0.5f, _model.LeapWarningSeconds);
            _finElapsed = 0f;
            _finBubble = 0f;
            _finActive = true;
            _fin.SetPose(_finStart, _finTarget - _finStart);
            _fin.SetVisible(true);
        }

        /// <summary>飛び出しの狙い：島の上のプレイヤーには島のすぐ外の水面（BossView が大跳躍の着地点を決める時に呼ぶ）。</summary>
        Vector3 Retarget(Vector3 snapped)
        {
            if (_phase.Phase != SharkPhase.Sunk) return snapped;
            Vector3 feet = _player.CharacterPosition;
            Vector3 t = IslandMath.Retarget(_islands, _cfg.IslandHalfSize, feet, WaterLevel);
            if ((t - feet).sqrMagnitude < 1e-4f) return snapped;
            t.y = snapped.y;
            return _view.SnapToGround(t);
        }

        // ================================================================ 体の光・撃破・やり直し

        /// <summary>嵐の形態に入ると体の発光が赤から紫白へ（1.5 秒）。水中の形態はそのまま。</summary>
        void TickGlow(float dt)
        {
            float target = _phase.Phase >= SharkPhase.Storm ? 1f : 0f;
            if (Mathf.Approximately(_glow, target)) return;
            _glow = Mathf.MoveTowards(_glow, target, dt / 1.5f);
            ApplyGlow();
        }

        void ApplyGlow()
        {
            if (_cfg.BodyRenderers == null) return;
            Color c = Color.Lerp(_cfg.BaseGlow, _cfg.StormGlow, _glow);
            foreach (var r in _cfg.BodyRenderers)
            {
                if (r == null) continue;
                if (_glow <= 0f) { r.SetPropertyBlock(null); continue; } // 元の材質へ戻す
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, c);
                r.SetPropertyBlock(_mpb);
            }
        }

        void OnDefeated()
        {
            _defeated = true;
            _lock.Snap(false);
            _hub.StormLockWeight = 0f;
            _hub.ElevatedPlayerStrike = 0f;
            _hub.StormClear = true; // 落雷・嵐の目・雨が収まる（FortressPresenter）
            _cfg.Fortress?.Lightning?.SetCalm(true);
            _finActive = false;
            _fin.SetVisible(false);
            _trail.Clear();
            Notice("嵐が晴れていく\n祭壇の光が祓われる", new Color(0.7f, 0.95f, 1f));
        }

        /// <summary>プレイヤーが倒れて復活：ボスは登場前へ戻る（BossPresenter）。ここでは戦場を元へ戻す。</summary>
        void ResetBattle()
        {
            _phase.Reset();
            _lock.Snap(false);
            _shock.Reset();
            _deck.Reset();
            _trail.Clear();
            _defeated = false;
            _glow = 0f;
            ApplyGlow();
            _finActive = false;
            _fin.SetVisible(false);
            if (_cfg.Deck != null) _cfg.Deck.position = _deckBase;
            _tide.SetFlooded(false, instant: true);
            _hub.StormLockWeight = 0f;
            _hub.StormClear = false;
            _hub.ElevatedPlayerStrike = 0f;
            _cfg.Fortress?.Lightning?.SetCalm(false);
            // 調整値を元へ（BossPresenter が登場前へ戻す時にも元の値を読む）。
            _view.OverrideSettings(null);
            _model.ReplaceSettings(_view.Settings);
            _wasAttacking = false;
            _lastAttack = -1;
        }

        // ================================================================ 道具

        void Notice(string text, Color color) => _flow?.ShowNotice(text, color);

        /// <summary>center の周り radius にいる全員（プレイヤー）へ感電のダメージ（サメ自身は除く）。</summary>
        void Hurt(Vector3 center, float radius, float damage)
        {
            _hits.Clear();
            AreaBlast.Query(center, radius, _hurtMask, _cfg.transform, _hits);
            float power = _view.Settings.AttackPower > 0f ? _view.Settings.AttackPower : 1f;
            foreach (var c in _hits)
            {
                Vector3 dir = c.Point - center; dir.y = 0f;
                c.Target.ReceiveHit(new HitInfo
                {
                    Damage = damage * power,
                    Point = c.Point,
                    Direction = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward,
                    AttackerPosition = _view.Position,
                    AttackStep = 0,
                    Shape = HitShape.Shock,
                });
            }
        }
    }
}

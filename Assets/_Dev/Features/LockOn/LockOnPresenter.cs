using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// ロックオンの Model と View を繋ぐ純粋 C# クラス。
    ///
    /// - <see cref="IStartable"/>：ロック対象の変化を購読し、View（カメラ切り替え・マーカー）へ反映する。
    ///   ボスの見せ場（<see cref="BossSpotlight"/>）も購読し、登場・撃破の間カメラをボスへ固定する。
    /// - <see cref="ITickable"/>：毎フレーム入力を読み、ON/OFF・左右切り替え・自動解除を Model に行わせる。
    ///
    /// 候補集め（物理検索）は押された時だけ行う。毎フレーム OverlapSphere する必要は無いため。
    ///
    /// 【見せ場のカメラをロックオンで作る理由】ロックオンカメラは「プレイヤーの背後からボスを捉える」ので、
    /// 専用のカメラを置かずに、見上げ角と距離を広げるだけで登場の画になる。名乗りのあとは固定だけを解けば
    /// そのままロックオンした状態で戦闘に入れる（ボスを探す手間が無い）。
    /// </summary>
    public sealed class LockOnPresenter : IStartable, ITickable, IDisposable
    {
        /// <summary>登場：名乗りが来なかった時の安全弁（降りてくる〜名乗りまでの最長）。</summary>
        const float ArriveHoldSeconds = BossSpotlightTiming.Arrive;
        /// <summary>名乗りから何秒でカメラを返すか（名前の表示が消えるくらい）。</summary>
        const float TitleHoldSeconds = BossSpotlightTiming.Title;
        /// <summary>撃破：崩れ落ちるボスを見届ける秒数（実時間。撃破のスロー 1.4 秒＋倒れきるまで）。</summary>
        const float DefeatHoldSeconds = BossSpotlightTiming.Defeated;

        readonly LockOnModel _model;
        readonly ILockOnView _view;
        readonly CombatEventHub _combatEvents;
        readonly CompositeDisposable _disposables = new();

        // 候補の受け皿。毎回 new しないよう使い回す（GC 回避）。
        readonly List<ILockOnTarget> _candidates = new();

        // 見せ場のカメラにしているか（View へ戻す指示を 1 回だけ出すため）。
        bool _cinematic;


        public LockOnPresenter(LockOnModel model, ILockOnView view, CombatEventHub combatEvents)
        {
            _model = model;
            _view = view;
            _combatEvents = combatEvents;
        }

        public void Start()
        {
            // 対象が変わったら（ロック・切り替え・解除）カメラとマーカーへ反映。
            _model.Target
                .Subscribe(target => _view.SetLockedTarget(target))
                .AddTo(_disposables);

            _combatEvents.BossSpotlights
                .Subscribe(OnSpotlight)
                .AddTo(_disposables);

            // 演出の寄り・引き（2026-10-27、TASKS.md B）：溜めで寄って、放つ瞬間に一気に引く。
            _combatEvents.SkillCues.Subscribe(OnSkillCue).AddTo(_disposables);
            _combatEvents.BossCues.Subscribe(OnBossCue).AddTo(_disposables);
            _combatEvents.DeathblowStarted
                // 2026-11-15 試遊：灯葬のあとカメラの戻りが遅く、主人公がほとんど映らなかった。
                // 寄りを 0.3→0.12 に浅く（主人公が画面に収まる）、刺した瞬間は引き過ぎず（0.12→0）に留まらず（0.15→0）、
                // 戻りを 0.9→0.3 秒に（刺してから約 0.4 秒で元の距離）。
                .Subscribe(_ => _view.PlayZoom(new CameraZoomShot(0.12f, 0.45f, -1f, 0f, 0f, 0.3f))) // 灯葬の構えで主人公に寄る
                .AddTo(_disposables);
            _combatEvents.PlayerHitLanded
                .Where(hit => hit.Deathblow)
                .Subscribe(_ => _view.ReleaseZoom()) // 刺した瞬間に引く
                .AddTo(_disposables);

            // スロー＋寄り（2026-10-28、TASKS.md B）：パリィ成功・ぎりぎりの回避のスロー（ParryFx・DodgeFx）の間だけ寄って、
            // スローが解ける頃にゆっくり戻る＝止まった一瞬に何が起きたか（弾いた刃・すり抜けた一撃）が大きく見える。
            _combatEvents.PlayerParried
                .Subscribe(_ => _view.PlayZoom(new CameraZoomShot(0.28f, 0.08f, 0.3f, 0f, 0f, 0f, 0.6f)))
                .AddTo(_disposables);
            _combatEvents.PlayerDodged
                .Where(_ => Time.unscaledTime - _lastDodgeZoom >= DodgeZoomInterval) // 囲まれて連続ですり抜けても寄りっぱなしにしない
                .Subscribe(_ =>
                {
                    _lastDodgeZoom = Time.unscaledTime;
                    _view.PlayZoom(new CameraZoomShot(0.18f, 0.1f, 0.3f, 0f, 0f, 0f, 0.5f));
                })
                .AddTo(_disposables);

            // ヒットストップ中にわずかに押し込む：強攻撃・技・吹き飛ばす一撃の最初の当たりで、止まっている間（0.1〜0.3 秒）だけ 6〜9% 寄る。
            // 当たりは頻繁に出るので、ほかの寄り・引き（無双乱舞・咆哮など）の最中は出さない。
            _combatEvents.PlayerHitLanded
                .Where(hit => !hit.Deathblow && (hit.Heavy || hit.Technique || hit.Launch) && hit.SwingId != _lastPushSwing)
                .Subscribe(hit =>
                {
                    _lastPushSwing = hit.SwingId;
                    float amount = hit.Launch || hit.Technique ? 0.09f : 0.06f;
                    _view.PlayZoom(new CameraZoomShot(amount, 0.04f, 0.12f, 0f, 0f, 0f, 0.3f), onlyIfIdle: true);
                })
                .AddTo(_disposables);

            // 決めの一撃：一瞬だけ二人を横から撮る（スロー中＝ゲームの時間で 0.8×0.3 秒＋戻りの少し）。
            _combatEvents.FinisherCuts
                .Subscribe(c => { _view.PlayFinisherCut(c.Attacker, c.Victim); })
                .AddTo(_disposables);

            // 仕掛けが動いた時のカット：動いた所（跳ね橋・扉・霧の壁）を一瞬映す。
            _combatEvents.Showcases
                .Subscribe(s => { _view.PlayShowcase(s.Point, s.Radius, s.Seconds); })
                .AddTo(_disposables);

            // とどめの組み：組みの間だけ二人を横から撮る。
            _combatEvents.ExecutionStarted
                .Subscribe(e => { _view.PlayExecutionShot(e.Attacker, e.Victim, e.Seconds); })
                .AddTo(_disposables);
        }

        /// <summary>
        /// スキルの一撃：無双乱舞は発動の光の柱で寄って、締めの衝撃波まで寄ったまま待ち、締めで大きく引く。
        /// ほかの技は地面を叩く衝撃波・飛ぶ斬撃で、短く寄ってすぐ引く（重い一撃が広がっていく様子を見せる）。
        /// </summary>
        void OnSkillCue(SkillCue cue)
        {
            switch (cue.Kind)
            {
                case SkillFxKind.Pillar:
                    _view.PlayZoom(new CameraZoomShot(0.32f, 0.5f, -1f, 0.5f, 0.6f, 1.4f));
                    break;
                case SkillFxKind.Finale:
                    _view.ReleaseZoom();
                    break;
                case SkillFxKind.Shockwave:
                case SkillFxKind.SlashWave:
                    if (cue.Ultimate) break; // 無双乱舞の途中は寄ったまま
                    _view.PlayZoom(new CameraZoomShot(0.12f, 0.1f, 0f, 0.22f, 0.15f, 0.7f));
                    break;
            }
        }

        /// <summary>
        /// ボスの咆哮・第 2 形態：一瞬寄ってから大きく引いて全体を見せる。
        /// 大技の予兆（大跳躍・地中へ潜る・飛び立ち・ブレス）：ゆっくり（0.5〜0.6 秒）引いて、その間は引いたまま＝着地点の予告の円・
        /// 空のボス・ブレスの通り道が画面に入る。終わったらゆっくり戻る。
        /// </summary>
        void OnBossCue(BossCue cue)
        {
            switch (cue.Kind)
            {
                case BossCueKind.Roar: _view.PlayZoom(new CameraZoomShot(0.15f, 0.25f, 0f, 0.35f, 0.5f, 1.3f)); break;
                case BossCueKind.PhaseShift: _view.PlayZoom(new CameraZoomShot(0.2f, 0.35f, 0f, 0.45f, 0.8f, 1.6f)); break;
                case BossCueKind.LeapAim: _view.PlayZoom(new CameraZoomShot(0f, 0f, 0f, 0.5f, 2.2f, 1.2f, 0.5f)); break;
                case BossCueKind.TakeOff: _view.PlayZoom(new CameraZoomShot(0f, 0f, 0f, 0.45f, 2.5f, 1.5f, 0.6f)); break;
                case BossCueKind.Breath: _view.PlayZoom(new CameraZoomShot(0f, 0f, 0f, 0.4f, 1.8f, 1.2f, 0.5f)); break;
            }
        }

        /// <summary>すり抜けの寄りを続けて出さない間隔（実時間の秒。DodgeFx の MinInterval と同じ）。</summary>
        const float DodgeZoomInterval = 0.8f;
        float _lastDodgeZoom = -99f;
        int _lastPushSwing;

        void OnSpotlight(BossSpotlight s)
        {
            switch (s.Kind)
            {
                case BossSpotlightKind.Arrive:
                    Focus(s.Focus, ArriveHoldSeconds);
                    break;
                case BossSpotlightKind.Title:
                    // 登場の固定中なら残りを短く付け直す。固定していなければ（眠っていたボスが起きた等）ここから向ける。
                    if (_model.IsHeld) _model.ExtendHold(TitleHoldSeconds);
                    else Focus(s.Focus, TitleHoldSeconds);
                    break;
                case BossSpotlightKind.Defeated:
                    Focus(s.Focus, DefeatHoldSeconds);
                    break;
                case BossSpotlightKind.Cancel:
                    if (_model.IsHeld) _model.Release(); // 次の Tick で見せ場のカメラも戻る
                    break;
            }
        }

        void Focus(Transform focus, float seconds)
        {
            var target = _view.ResolveTarget(focus);
            if (target == null) return;
            _cinematic = true;
            _view.SetCinematic(true);
            _model.Hold(target, seconds);
        }

        public void Tick()
        {
            LockOnSettings s = _view.Settings;
            LockOnContext ctx = _view.GetContext();

            // スティック弾きは戻し状態の追跡のため、ロックの有無にかかわらず毎フレーム判定する。
            int flick = _model.ProcessFlick(_view.SwitchStickX, s);

            if (_view.LockOnPressed)
            {
                // ON/OFF。解除だけなら候補は要らないが、分岐を減らすため常に集めてから渡す（押した瞬間だけなので軽い）。
                _view.GatherCandidates(s.MaxDistance, _candidates);
                bool wasLocked = _model.IsLocked;
                _model.Toggle(_candidates, ctx, s);
                // ロックしようとして相手がいなかった：カメラを背後へ戻す（ダークソウルと同じ。周りを見失った時の立て直し）。
                if (!wasLocked && !_model.IsLocked && !_model.IsHeld) _view.RecenterBehind();
            }
            else if (_model.IsLocked)
            {
                // 十字キー（ボタン）を優先し、無ければスティック弾き。
                int direction = _view.NextPressed ? 1 : _view.PreviousPressed ? -1 : flick;
                if (direction != 0)
                {
                    _view.GatherCandidates(s.MaxDistance, _candidates, includeParts: true);
                    _model.Switch(direction, _candidates, ctx, s);
                }
            }

            // 死亡・離れすぎの自動解除。見せ場の固定は実時間で減らす（撃破のスロー中も同じ秒数で返す）。
            // 【自動で掛け直さない】倒した・離れたで外れたら、そのまま自由カメラへ戻す。
            //   以前は「倒したら近くの次の敵へ自動でロックを引き継ぐ」処理があったが、無双では敵が次々に倒れるため、
            //   プレイヤーは「倒したから外れた」と思っているのに実際は別の雑魚へ移っていて、右スティックで視点を
            //   動かせない（ロックオンのカメラが向きを握ったまま）＝「外れたはずなのに動かせない」不具合になった
            //   （2026-12-06 試遊の指摘）。次を狙う時はロックのボタンをもう一度押す（ダークソウルと同じ）。
            _model.Tick(ctx.PlayerPosition, s, Time.unscaledDeltaTime);
            // 固定が解けたら（時間切れ・復活での Release など、どこで解けても）見せ場のカメラを戻す。
            if (_cinematic && !_model.IsHeld)
            {
                _cinematic = false;
                _view.SetCinematic(false);
            }
        }

        public void Dispose() => _disposables.Dispose();
    }
}

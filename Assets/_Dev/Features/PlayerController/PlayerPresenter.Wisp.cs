using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「灯の精（Wisp）ビルド」の効果をまとめた部分（partial。天空は Perks.cs、残光は Afterglow.cs、氷は Frost.cs）。
    ///
    /// 【役割分担】精の数・攻撃の間隔・守りの精の間隔・軌道と飛行の位置は Perks/WispLogic.cs の純粋クラス（テスト済み）、数値は PerkEffects。
    /// ここは「それを実際の標的探し・ダメージ・特殊攻撃にする」だけ。精の見た目（光の玉・尾・輪）は WispOrbs が
    /// PerkModel.Wisps（WispSwarm）の位置を読んで描き、一回きりの光は CombatEventHub.WispCues で流す。
    ///
    /// 流れ（Docs/Perks.md §2）：
    ///   数 … 特殊攻撃のカードで 1 体＋精を呼ぶ＋精の宴の一時の精（最大 6、レギオン中は倍＝最大 12）を毎フレーム WispSwarm.SetCount へ。
    ///   自動攻撃 … interval（1.2 秒。灯の導きで 0.9/0.7）ごとに 1 体が、12m 以内の一番近い敵へ飛んで 5 ダメージ。
    ///        標的は発射時に決め、着いた瞬間（WispSwarm.Tick の arrived）に当てる。当たりは普通の HitInfo／HitRegistry（番号は毎回新しい）。
    ///        ヒットストップなし（quiet＋noFreeze）・盾崩しなし（technique=false）・特殊ゲージは溜めない（special=true）の軽い一撃。
    ///   ウィスプショット（C10） … 剣を振り下ろす進捗 0.47 で、軌道にいる精が全員 扇に前へ飛ぶ（1 体 1 本の道、手前の敵に 8 ダメージ）。
    ///   ウィスプレギオン（C11） … 最中は精が倍。剣の一撃（進捗 0.16/0.39/0.67）ごとに全員が近くの敵へ突撃して 6 ダメージ。最中は無敵（スキル中の共通規則）。
    ///   精の怒り … 精の当たりで気力 +2（段階 2 は必殺ゲージ +1）。精の宴 … 雑魚を倒すと 6 秒だけ精 +1。
    ///   守りの精 … ReceiveHit が「まともに食らう」一撃を精 1 体が肩代わりして完全に無かったことに（WispTryAbsorb）。
    ///   極み … 精が 2 倍の大きさ（見た目）・当たるたびに周り 2m が爆ぜて 6 ダメージ・背中に金の光の輪（見た目）。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly WispScheduler _wispSched = new WispScheduler();
        readonly WispFeastState _wispFeast = new WispFeastState();
        readonly WispGuardState _wispGuard = new WispGuardState();
        readonly List<int> _wispArrived = new List<int>();
        readonly List<BladeHitCandidate> _wispCands = new List<BladeHitCandidate>();
        readonly List<BladeHitCandidate> _wispBurstCands = new List<BladeHitCandidate>();
        readonly List<Vector3> _wispPoints = new List<Vector3>();
        readonly List<int> _wispBurstIdx = new List<int>();

        /// <summary>精ごとの「着いたら当てる相手」。Has=false は空振り（扇の 1 本に敵がいなかった）。</summary>
        struct WispShot
        {
            public bool Has;
            public BladeHitCandidate Cand;
            public float Damage;
        }
        readonly WispShot[] _wispShots = new WispShot[WispSwarm.MaxSlots];

        bool _wispInit;
        float _wispRetryAt;
        bool _wispApplyAccepted;

        /// <summary>【計測・テスト】精が飛ばされた回数・当てた回数・肩代わりした回数（累計）。</summary>
        public int WispFiredCount { get; private set; }
        public int WispHitCount { get; private set; }
        public int WispAbsorbCount { get; private set; }
        /// <summary>【計測】今の精の数（レギオン・一時の精を含む）。</summary>
        public int WispTotalNow => _perks.Wisps.Count;

        bool WispSetCardOwned => _perks.CurrentSpecialSetId == "wisp";
        bool WispLegionNow => _model.SkillIndex.CurrentValue == SpecialSets.WispLegionSkillIndex;

        // ---------------------------------------------------------------- 毎フレーム

        void TickWisp()
        {
            var swarm = _perks.Wisps;
            Vector3 owner = _view.CharacterPosition;
            if (!_wispInit)
            {
                _wispInit = true;
                // 精の宴：雑魚を倒すたびに一時の精（最大数は強化の段階）。
                _combatEvents.EnemyDefeated.Subscribe(_ =>
                {
                    int lv = _perks.LevelOf(PerkIds.SpiritFeast);
                    if (lv > 0) _wispFeast.OnKill(Time.time, PerkEffects.FeastMax(lv), PerkEffects.FeastSeconds);
                }).AddTo(_disposables);
            }

            // 倒れている間は精もいない（復活したら戻る）。
            if (_model.IsDead.CurrentValue)
            {
                swarm.SetCount(0, owner);
                _resonantWispShots.Clear();
                return;
            }

            float now = Time.time;
            int total = WispCounts.Compute(WispSetCardOwned, PerkEffects.CallBonus(_perks.LevelOf(PerkIds.CallSpirit)),
                                           _wispFeast.Count(now), WispLegionNow);
#if UNITY_EDITOR
            if (DebugWispCountOverride > 0) total = DebugWispCountOverride; // 【デバッグ】負荷の計測用に精の数を固定する
#endif
            // L2 の共鳴は特殊攻撃のウィスプのカードを持っていなくても、追い撃ち用の精を 1 体だけ呼ぶ。
            swarm.SetCount(Mathf.Max(total, _resonantWispShots.Count > 0 || _wispShots[0].Has ? 1 : 0), owner);

            // 位置と局面を進め、標的に着いた精が当てる。
            swarm.Tick(Time.deltaTime, owner, _wispArrived);
            for (int i = 0; i < _wispArrived.Count; i++) WispArrive(_wispArrived[i]);
            SendResonantWisps();

            // 自動攻撃（レギオンの最中も続く）。精が 1 体もいない・戦っていない（語り・演出中）間は飛ばさない。
            if (total <= 0) { _wispSched.Reset(); return; }
            if (_story != null && !_story.PlayReady.CurrentValue) return;
            float interval = PerkEffects.WispInterval(_perks.LevelOf(PerkIds.LampGuide));
            if (_wispSched.Tick(Time.deltaTime, interval, hasTarget: now >= _wispRetryAt, hasIdleWisp: swarm.IdleCount > 0))
            {
                if (!WispAutoFire()) { _wispSched.Hold(interval); _wispRetryAt = now + 0.25f; } // 敵がいない：貯めたまま 0.25 秒おきに探す
            }
        }

        // ---------------------------------------------------------------- 発射

        /// <summary>周り 12m の一番近い敵へ精を 1 体飛ばす。飛ばせたら true（敵がいなければ false）。</summary>
        bool WispAutoFire()
        {
            Vector3 owner = _view.CharacterPosition;
            WispGatherCandidates(owner, PerkEffects.WispRange);
            int idx = WispTargeting.Nearest(owner, _wispPoints, PerkEffects.WispRange);
            if (idx < 0) return false;
            int slot = _perks.Wisps.NextIdle();
            if (slot < 0) return false;
            WispSend(slot, _wispCands[idx], PerkEffects.WispHitDamage);
            return true;
        }

        /// <summary>候補（生きている敵）を集め、位置の一覧（_wispPoints）を作る。</summary>
        void WispGatherCandidates(Vector3 center, float radius)
        {
            _view.GatherTargets(center + Vector3.up, radius, crowdOnly: false, _wispCands);
            for (int i = _wispCands.Count - 1; i >= 0; i--)
                if (_wispCands[i].Target is IFrostable f && !f.IsAlive) _wispCands.RemoveAt(i); // 倒れた雑魚は狙わない
            _wispPoints.Clear();
            foreach (var c in _wispCands) _wispPoints.Add(c.Point);
        }

        void WispSend(int slot, in BladeHitCandidate cand, float damage)
        {
            if (!_perks.Wisps.Launch(slot, cand.Point)) return;
            _wispShots[slot] = new WispShot { Has = true, Cand = cand, Damage = damage };
            WispFiredCount++;
        }

        /// <summary>
        /// ウィスプショット：軌道にいる精が全員、前へ扇に飛ぶ。精ごとに角度をずらし（24° おき）、その向きの幅 1.6m の道の中で
        /// いちばん手前の敵を狙う（いなければ 10m 先まで飛んで消える）。8 ダメージずつ。
        /// </summary>
        void WispShotVolley()
        {
            var swarm = _perks.Wisps;
            Vector3 owner = _view.CharacterPosition;
            Vector3 fwd = Flat(_view.CharacterForward);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            WispGatherCandidates(owner, PerkEffects.WispShotDistance + 2f);
            int n = swarm.IdleCount, k = 0;
            for (int i = 0; i < swarm.Count; i++)
            {
                if (swarm.PhaseOf(i) != WispPhase.Orbit) continue;
                float ang = (k - (n - 1) * 0.5f) * PerkEffects.WispShotAngleStep;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * fwd;
                int hit = WispTargeting.InLane(owner, dir, _wispPoints, PerkEffects.WispShotDistance, PerkEffects.WispShotLaneHalfWidth);
                if (hit >= 0)
                {
                    float secs = Mathf.Clamp(Flat(_wispPoints[hit] - owner).magnitude / 45f, 0.12f, 0.3f);
                    if (swarm.Launch(i, _wispPoints[hit], secs)) { _wispShots[i] = new WispShot { Has = true, Cand = _wispCands[hit], Damage = PerkEffects.WispShotDamage }; WispFiredCount++; }
                }
                else
                {
                    Vector3 end = owner + dir * PerkEffects.WispShotDistance + Vector3.up * 1.3f;
                    if (swarm.Launch(i, end, 0.22f)) { _wispShots[i] = default; WispFiredCount++; }
                }
                k++;
            }
            _combatEvents.PublishWispCue(new WispCue(WispCueKind.Volley, owner));
        }

        /// <summary>
        /// ウィスプレギオンの剣の一撃ごと：軌道にいる精が全員、近くの敵（近い順に割り振り）へ突撃して 6 ダメージずつ。
        /// 敵が少なければ 1 体に何体も集まる＝一撃に合わせて全員が刺さる。
        /// </summary>
        void WispLegionVolley()
        {
            var swarm = _perks.Wisps;
            Vector3 owner = _view.CharacterPosition;
            WispGatherCandidates(owner, 10f);
            if (_wispCands.Count == 0) return;
            // 近い順に並べる（割り振りで近い敵から順に当てる）。
            var order = new List<int>(_wispCands.Count);
            for (int i = 0; i < _wispCands.Count; i++) order.Add(i);
            order.Sort((a, b) => Flat(_wispPoints[a] - owner).sqrMagnitude.CompareTo(Flat(_wispPoints[b] - owner).sqrMagnitude));
            int k = 0;
            for (int i = 0; i < swarm.Count; i++)
            {
                if (swarm.PhaseOf(i) != WispPhase.Orbit) continue;
                int j = order[k % order.Count];
                WispSend(i, _wispCands[j], PerkEffects.LegionDamage);
                k++;
            }
        }

        // ---------------------------------------------------------------- 着いた精の当たり

        void WispArrive(int slot)
        {
            var shot = _wispShots[slot];
            _wispShots[slot] = default;
            if (!shot.Has || shot.Cand.Target == null) return;
            Vector3 from = _perks.Wisps.Position(slot);
            WispStrike(shot.Cand, shot.Damage, from, out bool landed);
            if (!landed) return;
            WispHitCount++;
            _combatEvents.PublishWispCue(new WispCue(WispCueKind.Hit, shot.Cand.Point));

            // 精の怒り：気力 +2（段階 2 は必殺ゲージ +1）。
            int rage = _perks.LevelOf(PerkIds.SpiritRage);
            if (rage > 0)
            {
                _resources.AddSpirit(PerkEffects.WispRageSpirit(rage), _view.ResourceSettings);
                float m = PerkEffects.WispRageMusou(rage);
                if (m > 0f) _resources.AddMusou(m, _view.ResourceSettings);
            }

            // 大共鳴（半径 3.5m・12 ダメ）または増翼/翼の宴所持時（小爆発：半径 3.0m・9 ダメ）に着弾バーストを発生させる。
            bool mastery = PerkEffects.WispMastery(_perks.Build.CurrentValue);
            if (mastery)
                WispBurstAround(shot.Cand, PerkEffects.WispBurstRadius, PerkEffects.WispBurstDamage);
            else if (_perks.LevelOf(PerkIds.CallSpirit) > 0 || _perks.LevelOf(PerkIds.SpiritFeast) > 0)
                WispBurstAround(shot.Cand, 3.0f, 9f);
        }

        /// <summary>精の一撃。軽い一撃：技ではない（盾崩しなし）・ヒットストップなし・演出なし・特殊ゲージは溜めない。番号は毎回新しい。</summary>
        void WispStrike(in BladeHitCandidate cand, float damage, Vector3 from, out bool landed)
        {
            _wispApplyAccepted = false;
            ApplyHit(cand, --_strikeSerial, damage, from, Flat(cand.Point - from), 0, launch: false, normalAttack: false, ultimate: false,
                     useRegistry: true, technique: false, shape: HitShape.Thrust, special: true, quiet: true, noFreeze: true, chill: 0f);
            landed = _wispApplyAccepted;
        }

        void WispBurstAround(in BladeHitCandidate primary, float radius, float damage)
        {
            Vector3 center = primary.Point;
            WispGatherBurst(center, radius);
            // 本人の番号（候補の中で同じ相手）を除く。
            int exclude = -1;
            for (int i = 0; i < _wispBurstCands.Count; i++) if (ReferenceEquals(_wispBurstCands[i].Target, primary.Target)) { exclude = i; break; }
            WispBurst.Select(center, radius, _wispPoints, exclude, _wispBurstIdx);
            for (int k = 0; k < _wispBurstIdx.Count; k++)
            {
                var c = _wispBurstCands[_wispBurstIdx[k]];
                WispStrike(c, damage, center, out _);
            }
            _combatEvents.PublishWispCue(new WispCue(WispCueKind.Burst, center, radius));
        }

        void WispGatherBurst(Vector3 center, float radius)
        {
            _view.GatherTargets(center + Vector3.up * 0.2f, radius + 0.6f, crowdOnly: false, _wispBurstCands);
            for (int i = _wispBurstCands.Count - 1; i >= 0; i--)
                if (_wispBurstCands[i].Target is IFrostable f && !f.IsAlive) _wispBurstCands.RemoveAt(i);
            _wispPoints.Clear();
            foreach (var c in _wispBurstCands) _wispPoints.Add(c.Point);
        }

        // ---------------------------------------------------------------- 守りの精（ReceiveHit が読む）

        /// <summary>受けるはずの一撃を精が肩代わりできたか（できたらその一撃は無かったことになる）。</summary>
        bool WispTryAbsorb()
        {
            if (!_perks.Enabled) return false;
            int lv = _perks.LevelOf(PerkIds.GuardSpirit);
            if (lv <= 0) return false;
            var swarm = _perks.Wisps;
            if (!_wispGuard.TryAbsorb(Time.time, lv, swarm.Count)) return false;
            swarm.HideOne(WispGuardState.WispReturnSeconds);
            WispAbsorbCount++;
            _combatEvents.PublishWispCue(new WispCue(WispCueKind.Absorb, _view.CharacterPosition + Vector3.up * 1.3f));
            NotifyPerkProc(PerkIds.GuardSpirit, PerkFamily.Wisp, "守護翼！", "光翼が一撃を肩代わり", major: true);
            return true;
        }

        // ---------------------------------------------------------------- テスト・デバッグの入口

#if UNITY_EDITOR
        /// <summary>【デバッグ・エディタのみ】0 より大きければ精の数をこの値に固定（12 体での負荷の計測用）。</summary>
        public int DebugWispCountOverride;
#endif

        /// <summary>【デバッグ・テスト】標的を探さずに今すぐ 1 体飛ばす（自動攻撃の 1 回ぶん）。飛ばせたか。</summary>
        public bool DebugWispFire() => WispAutoFire();

        /// <summary>【デバッグ・テスト】ウィスプショットを今すぐ（剣を振らずに）出す。</summary>
        public void DebugWispShot() => WispShotVolley();
    }
}

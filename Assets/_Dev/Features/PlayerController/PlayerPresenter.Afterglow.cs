using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「残光（Afterglow）ビルド」の効果をまとめた部分（partial。天空は PlayerPresenter.Perks.cs の下半分）。
    ///
    /// 【役割分担】時間の決まり（いつ・何秒・何回）は Perks/AfterglowLogic.cs の純粋クラス（テスト済み）、数値は PerkEffects。
    /// ここは「それを実際の当たり判定・移動・演出の合図にする」だけ。見た目の部品は知らず、CombatEventHub.AfterglowCues へ合図を流す。
    ///
    /// 効かせ方の一覧：
    ///   特殊攻撃 シャドウスラスト（C6）… 駆け抜ける間 ResolveShadowSweep が通り道を毎フレーム調べ、1 回ずつ斬る（HitRegistry）。
    ///        駆け抜けるのは通常のスキルのルートモーション（雑魚はプレイヤーを塞がない＝すり抜ける）。
    ///   強化特殊攻撃 ミラージュ（C7）… 一撃のたびに、分身 2 体が 0.15・0.3 秒遅れで同じ一撃を 40% でなぞる（AfterglowScheduleEchoes）。
    ///   114 残像の刃 … 回避の始まりに残像を置き、0.3 秒後にその場を斬る（AfterimageBladeState）。
    ///   115 加速 … すり抜けた後、移動と攻撃が速い（AccelerationState → PerkMoveSpeedScale と攻撃速度）。
    ///   極み（4 枚）… すり抜けた瞬間、時間が止まり近くの敵を最大 6 体斬って戻る（AfterglowMasteryState）。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly AccelerationState _accel = new AccelerationState();
        readonly AfterimageBladeState _blade = new AfterimageBladeState();
        readonly AfterglowMasteryState _mastery = new AfterglowMasteryState();

        int _afEvadeDir;
        int _afChainSerial;
        bool _afAccelShown;
        readonly List<Vector3> _afMarkers = new List<Vector3>();
        readonly List<Vector3> _afFired = new List<Vector3>();

        // シャドウスラストの連続判定
        int _shadowId;
        float _shadowLastNt;
        int _afLastSkill;

        // ミラージュの分身
        struct Echo
        {
            public float At;
            public SkillStrike Strike;
            public Vector3 Origin;
            public Vector3 Forward;
        }
        readonly List<Echo> _echoes = new List<Echo>();
        float _cloneFrameTimer;
        const float CloneFrameInterval = 0.04f;

        // 極みの時間停止
        bool _afMasteryPending;
        Vector3 _afOrigin, _afForward;
        readonly List<BladeHitCandidate> _afTargets = new List<BladeHitCandidate>();
        readonly List<BladeHitCandidate> _afGather = new List<BladeHitCandidate>();
        readonly List<Vector3> _afPoints = new List<Vector3>();
        readonly List<int> _afOwners = new List<int>();
        readonly Dictionary<IHittable, int> _afOwnerIds = new Dictionary<IHittable, int>();

        /// <summary>時間停止の連斬の間は当たらない（ReceiveHit が見る）。</summary>
        bool AfterglowInvulnerable => _mastery.IsInvulnerable(Time.unscaledTime);

        // ---------------------------------------------------------------- 毎フレーム

        void TickAfterglow()
        {
            float now = Time.time;
            var pos = _view.CharacterPosition;

            // 115 加速＋共通祝福「風足」＋無双エリア制圧後の移動加速（移動のだるさを解消）を合成して Model へ渡す。
            float stride = _perks.Enabled ? PerkEffects.SwiftStrideScale(_perks.LevelOf(PerkIds.SwiftStride)) : 1f;
            float transit = _musouCombat && _encounter != null && _encounter.MusouArea.SpawnPaused ? 1.25f : 1f;
            float feverRush = _perks.Enabled && _combo != null && _combo.FeverTier > 0
                ? PerkEffects.FeverRushSpeedScale(_perks.LevelOf(PerkIds.FeverRush)) : 1f;
            float goldDesp = _perks.Enabled && _perks.LevelOf(PerkIds.GoldEmberDesperation) > 0 && HpRatio <= 0.35f ? 1.25f : 1f;
            _model.PerkMoveSpeedScale = _accel.Scale(now) * stride * transit * feverRush * goldDesp;
            bool accelOn = _accel.IsActive(now);
            if (_afAccelShown && !accelOn)
            {
                _afAccelShown = false;
                _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.AccelerationEnd));
            }

            // 114 残像の刃：回避が始まった（0→非0・続けての回避）瞬間に残像を置く。
            int evade = _model.EvadeDir.CurrentValue;
            bool evadeStarted = evade > 0 && (_afEvadeDir == 0 || _model.EvadeChainSerial != _afChainSerial);
            _afEvadeDir = evade;
            _afChainSerial = _model.EvadeChainSerial;
            int bladeLv = _perks.LevelOf(PerkIds.AfterimageBlade);
            if (evadeStarted && bladeLv > 0)
            {
                _blade.OnEvadeStart(bladeLv, now, pos);
                _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.PinGhost, pos, PerkEffects.AfterimageBladeDelay));
            }
            _afMarkers.Clear(); _afFired.Clear();
            _blade.Tick(now, pos, _afMarkers, _afFired);
            foreach (var m in _afMarkers)
                _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.PinGhost, m, PerkEffects.AfterimageBladeDelay - PerkEffects.AfterimageBladeMidSeconds));
            foreach (var p in _afFired) FireAfterimageBlade(p);

            // スキルの始まりの合図（見た目）。
            int skill = _model.SkillIndex.CurrentValue;
            if (skill != _afLastSkill)
            {
                _afLastSkill = skill;
                if (skill == SpecialSets.ShadowThrustSkillIndex)
                    _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.Trail, pos, 0.7f));
                else _shadowId = 0;
                _cloneFrameTimer = 0f;
            }

            // ミラージュ：分身の見た目（今のポーズを 0.04 秒おきに焼いて、0.15・0.3 秒遅れで見せる）と、遅れた一撃。
            if (skill == SpecialSets.MirageSkillIndex)
            {
                _cloneFrameTimer -= Time.deltaTime;
                if (_cloneFrameTimer <= 0f)
                {
                    _cloneFrameTimer = CloneFrameInterval;
                    foreach (var d in PerkEffects.MirageDelays)
                        _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.CloneFrame, pos, d));
                }
            }
            for (int i = _echoes.Count - 1; i >= 0; i--)
            {
                if (now < _echoes[i].At) continue;
                var e = _echoes[i];
                _echoes.RemoveAt(i);
                if (!_model.IsDead.CurrentValue)
                    ExecuteStrike(e.Strike, ultimate: false, charge: true, damageScale: PerkEffects.MirageEchoDamageScale,
                                  originOverride: e.Origin, forwardOverride: e.Forward, echo: true);
            }

            TickTimeStop();
        }

        // ---------------------------------------------------------------- 115 加速・極みの引き金

        /// <summary>すり抜けた瞬間（PerkOnDodged から）。加速の開始と、極みの時間停止の予約。</summary>
        void AfterglowOnDodged()
        {
            int lv = _perks.LevelOf(PerkIds.Acceleration);
            if (lv > 0)
            {
                _accel.Trigger(lv, Time.time);
                if (!_afAccelShown)
                {
                    _afAccelShown = true;
                    _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.AccelerationBegin, default, PerkEffects.AccelerationSeconds(lv)));
                }
            }
            // 時間停止は、すり抜けの演出（回避成功のスロー）が先に時間を触った後の次のフレームに始める（こちらの 0.05 倍を最後の書き込みにするため）。
            if (PerkEffects.AfterglowMastery(_perks.Build.CurrentValue) && _mastery.CanStart(Time.unscaledTime)) _afMasteryPending = true;
        }

        // ---------------------------------------------------------------- 特殊攻撃 シャドウスラスト

        /// <summary>
        /// 駆け抜ける間（クリップ進捗 SweepFrom〜SweepTo）、毎フレーム周りを調べて、通り道の相手に 1 回ずつダメージ。
        /// 同じ駆け抜けは 1 つの SwingId＝HitRegistry が「同じ相手に 1 回」を保証する（雑魚にもボスにも入る）。
        /// 止まらないよう noFreeze（ヒットストップ無し）＝群れを駆け抜けても勢いが落ちない。
        /// </summary>
        void ResolveShadowSweep(float nt)
        {
            if (_shadowId == 0 || nt < _shadowLastNt) _shadowId = --_strikeSerial;
            _shadowLastNt = nt;
            if (nt < PerkEffects.ShadowThrustSweepFrom || nt > PerkEffects.ShadowThrustSweepTo) return;

            Vector3 pos = _view.CharacterPosition;
            Vector3 forward = Flat(_view.CharacterForward);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            _view.GatherTargets(pos + Vector3.up, PerkEffects.ShadowThrustRadius * SkillRangeScale, crowdOnly: false, _areaHits);
            foreach (var c in _areaHits)
                ApplyHit(c, _shadowId, PerkEffects.ShadowThrustDamage, pos, forward, 4, launch: false, normalAttack: false, ultimate: false,
                         useRegistry: true, technique: true, shape: HitShape.Thrust, special: true, noFreeze: true);
        }

        // ---------------------------------------------------------------- 強化特殊攻撃 ミラージュ

        /// <summary>今の一撃を、分身が 0.15・0.3 秒遅れでなぞる予約（その時のプレイヤーの位置と向きで、40% の威力）。</summary>
        void AfterglowScheduleEchoes(in SkillStrike strike)
        {
            Vector3 fwd = Flat(_view.CharacterForward);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            foreach (var d in PerkEffects.MirageDelays)
                _echoes.Add(new Echo { At = Time.time + d, Strike = strike, Origin = _view.CharacterPosition, Forward = fwd });
        }

        // ---------------------------------------------------------------- 114 残像の刃

        /// <summary>残像が置かれた場所を斬る（半径 2.5m・6 ダメージ）。ヒットストップは出さない（回避の流れを止めない）。</summary>
        void FireAfterimageBlade(Vector3 p)
        {
            if (_model.IsDead.CurrentValue) return;
            int id = --_strikeSerial;
            _view.GatherTargets(p + Vector3.up, PerkEffects.AfterimageBladeRadius, crowdOnly: false, _areaHits);
            foreach (var c in _areaHits)
                ApplyHit(c, id, PerkEffects.AfterimageBladeDamage, p, Flat(c.Point - p), 4, launch: false, normalAttack: false, ultimate: false,
                         useRegistry: false, technique: true, shape: HitShape.Slash, special: true, noFreeze: true);
            _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.BladeSlash, p));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Spin, p, Vector3.forward, PerkEffects.AfterimageBladeRadius, 0f, 0f, 0.12f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, p, Vector3.forward, PerkEffects.AfterimageBladeRadius * 0.9f, 0f, 0f, 0.14f, false));
            NotifyPerkProc(PerkIds.AfterimageBlade, PerkFamily.Afterglow, "残影", "残像の円弧斬り");
        }

        // ---------------------------------------------------------------- 極み：時間停止の連斬

        /// <summary>予約があれば始め（周りの敵を選び、時間を止める）、動いている間は斬りを順に出し、終わったら元の位置へ戻る。時刻は実時間。</summary>
        void TickTimeStop()
        {
            float now = Time.unscaledTime;

            if (_afMasteryPending)
            {
                _afMasteryPending = false;
                TryBeginTimeStop(now);
            }
            if (!_mastery.IsActive) return;

            while (_mastery.TryNextCut(now, out int i))
                if (i < _afTargets.Count) PerformTimeStopCut(_afTargets[i]);

            if (_mastery.IsDone(now))
            {
                // 元の位置へ戻る。カメラへは知らせない（Teleport ではなく Displace）＝時間が止まっている間カメラはほとんど動かず、戻れば元の絵。
                _view.Displace(new Vector3(_afOrigin.x - _view.CharacterPosition.x, 0f, _afOrigin.z - _view.CharacterPosition.z));
                _view.SnapFacing(_afForward);
                _mastery.Finish(now);
                _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.TimeStopEnd, _view.CharacterPosition));
                // 時間停止連斬の締め：元の位置の周囲 7.5m へ一斉爆散の衝撃波を放ち、周囲の雑魚をまとめて吹き飛ばす。
                PerkBlast(7.5f, 28f, launch: true, SkillFxKind.Shockwave, 0.35f, HitShape.Blast);
            }
        }

        void TryBeginTimeStop(float now)
        {
            if (_model.IsDead.CurrentValue || !_mastery.CanStart(now)) return;
            Vector3 origin = _view.CharacterPosition;
            _view.GatherTargets(origin + Vector3.up, PerkEffects.TimeStopRange, crowdOnly: false, _afGather);
            _afPoints.Clear(); _afOwners.Clear(); _afOwnerIds.Clear();
            foreach (var c in _afGather)
            {
                if (!_afOwnerIds.TryGetValue(c.Target, out int owner)) { owner = _afOwnerIds.Count; _afOwnerIds[c.Target] = owner; }
                _afPoints.Add(c.Point);
                _afOwners.Add(owner);
            }
            var picks = AfterglowMasteryState.PickTargets(origin, _afPoints, _afOwners, PerkEffects.TimeStopRange, PerkEffects.TimeStopMaxTargets);
            if (picks.Count == 0 || !_mastery.TryStart(now, picks.Count)) return;

            _afTargets.Clear();
            foreach (int idx in picks) _afTargets.Add(_afGather[idx]);
            _afOrigin = origin;
            Vector3 fwd = Flat(_view.CharacterForward);
            _afForward = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            _hitStop.Request(PerkEffects.TimeStopSeconds, PerkEffects.TimeStopScale); // 世界の時間を 0.05 倍に（実時間 0.6 秒）
            _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.TimeStopBegin, origin, PerkEffects.TimeStopSeconds));
        }

        /// <summary>1 体を斬る：相手の手前へ跳び（ボスは動かさない＝動くのは自分だけ）、向き直って一閃、光の筋を残す。</summary>
        void PerformTimeStopCut(in BladeHitCandidate c)
        {
            Vector3 cur = _view.CharacterPosition;
            Vector3 to = Flat(c.Point - _afOrigin);
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : _afForward;
            Vector3 stand = c.Point - dir * PerkEffects.TimeStopStandOff;
            _view.Displace(new Vector3(stand.x - cur.x, 0f, stand.z - cur.z));
            _view.SnapFacing(dir);
            int id = --_strikeSerial;
            ApplyHit(c, id, PerkEffects.TimeStopCutDamage, stand, dir, 4, launch: false, normalAttack: false, ultimate: false,
                     useRegistry: false, technique: true, shape: HitShape.Slash, special: true, noFreeze: true);
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.SlashFan, c.Point, dir, 3.2f, 0f, 0f, 0.12f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, new Vector3(c.Point.x, _view.CharacterPosition.y, c.Point.z), dir, 1.6f, 0f, 0f, 0.08f, false));
            _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.TimeStopCut, c.Point));
            _combatEvents.PublishAfterglowCue(new AfterglowCue(AfterglowCueKind.PinGhost, stand, 0.5f));
        }

        // ---------------------------------------------------------------- テスト・デバッグの入口

        /// <summary>【デバッグ・テスト】極みの時間停止を今すぐ予約する（すり抜けの代わり）。</summary>
        public void DebugBeginTimeStop() => _afMasteryPending = true;

#if UNITY_EDITOR
        SpecialInput.Fire _debugFire;
        /// <summary>【デバッグ・エディタのみ】特殊攻撃（Special）／強化特殊攻撃（Ex）を次のフレームに出す。入力を流し込めない確認用。</summary>
        public void DebugFireSpecial(SpecialInput.Fire kind) => _debugFire = kind;
        int _debugSkill;
        /// <summary>【デバッグ】スキル 1〜3 を次の Tick で出す（入力を流し込めない時）。</summary>
        public void DebugPressSkill(int index) => _debugSkill = index;
#endif
    }
}

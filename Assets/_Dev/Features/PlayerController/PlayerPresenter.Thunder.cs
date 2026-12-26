using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「雷（Thunder）ビルド」の効果をまとめた部分（partial。天空は Perks.cs、残光は Afterglow.cs、氷は Frost.cs、灯の精は Wisp.cs、狂戦士は Berserk.cs）。
    ///
    /// 【役割分担】帯電の表・連鎖の相手選び・見切りの雷・極みの冷却・落雷の雨の時刻表は Perks/ThunderLogic.cs の純粋クラス（テスト済み）、
    /// 数値は ThunderRules / PerkEffects。ここは「それを実際の当たり判定・ダメージ・見た目の合図（ThunderCue）にする」だけ。
    /// 見た目（稲妻・火花・閃光）は BuildVisuals / ThunderBolts が合図を受けて出す（紫と白）。
    ///
    /// 流れ（Docs/Perks.md §2 雷）：
    ///   帯電 … □ の通常攻撃が当たるたびに敵へ +20（帯電しやすい 162 で ×1.5/×2）。サンダースラストの当たりは +60。ApplyHit が受理された後に ThunderOnHit が足す。
    ///   落雷 … 帯電が 100 に届いた敵へ落雷（14 ダメージ×雷の勢い 164）。冷却 0.6 秒の間はその敵へ足さない。
    ///   連鎖 … 落雷の相手の近く（5m・連鎖の広がり 163 で 7.5m）にいる「帯電している敵」へ最大 3 体（段階 2 は 4 体）飛び移り、飛び先も落雷を受けて帯電が空になる。
    ///   見切りの雷 165 … すり抜けた後の最初の 1（段階 2 は 2）振りは、当たれば帯電を満タンにして必ず落雷。
    ///   サンダーサークル（強化特殊攻撃）… 技の始まりから落雷の雨 6 本を約 1.2 秒かけて降らせる（周り 6m、1 本ごとに半径 1.8m へ当たる。当たった敵に帯電 +40）。最中は無敵（スキル中の共通規則）。
    ///   極み（雷 4 枚以上）… □ の 4 段目の当たり区間が開いた瞬間、周り 6m へ大落雷（30 ダメージ、当たった敵に帯電 +50）。6 秒に 1 回。
    ///
    /// 【落雷そのものは帯電を足さない】落雷の ApplyHit は技（technique）あつかいにしているので、ThunderOnHit の「通常攻撃だけ足す」条件に当たらず、
    ///   落雷が落雷を呼ぶ無限ループにならない（雨・極みの帯電は明示的に ThunderCharge で足す）。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly ThunderField<IHittable> _thunder = new ThunderField<IHittable>();
        readonly Dictionary<IHittable, BladeHitCandidate> _thunderCands = new Dictionary<IHittable, BladeHitCandidate>();
        readonly List<IHittable> _thunderRemoved = new List<IHittable>();
        readonly List<IHittable> _thunderChain = new List<IHittable>();
        readonly List<BladeHitCandidate> _thunderHits = new List<BladeHitCandidate>();
        readonly List<BladeHitCandidate> _thunderSplash = new List<BladeHitCandidate>();
        readonly ThunderForesight _thunderForesight = new ThunderForesight();
        readonly ThunderMasteryState _thunderMastery = new ThunderMasteryState();
        readonly ThunderRain _thunderRain = new ThunderRain();
        int _thunderMasterySwing = int.MinValue; // 大落雷を出した振り（1 振り 1 回）
        float _thunderChargeCueAt;               // 帯電の火花の間引き（実時間）
        bool _thunderInBolt;                     // 落雷の処理中（再入しない）
        int _thunderRainTurn;                    // 落雷の雨で、次に狙う敵の番号（順番に散らす）

        /// <summary>【計測・テスト】落雷（1 本）・連鎖（飛び移り）・雨の落雷・大落雷を出した回数の累計。</summary>
        public int ThunderBoltCount { get; private set; }
        public int ThunderChainCount { get; private set; }
        public int ThunderRainCount { get; private set; }
        public int ThunderMasteryCount { get; private set; }
        /// <summary>【計測】今帯電している敵の数。</summary>
        public int ThunderChargedNow => _thunder.Count;
        /// <summary>【計測・テスト】この敵の帯電の量。</summary>
        public float ThunderChargeOf(IHittable target) => _thunder.ChargeOf(target);

        /// <summary>雷の仕組みが働いているか：強化が有効で、雷の特殊攻撃を選んでいる、または雷のカードを 1 枚でも持っている。</summary>
        bool ThunderOn => _perks.Enabled && (_perks.CurrentSpecialSetId == "thunder" || _perks.Build.CurrentValue.Count(PerkFamily.Thunder) > 0);

        // ---------------------------------------------------------------- 毎フレーム

        /// <summary>毎フレーム（TickPerks の最後）：帯電の自然減衰・落雷の雨の時刻。</summary>
        void TickThunder()
        {
            float now = Time.time;
            _thunderRemoved.Clear();
            _thunder.Tick(now, Time.deltaTime, _thunderRemoved);
            for (int i = 0; i < _thunderRemoved.Count; i++) _thunderCands.Remove(_thunderRemoved[i]);

            if (_thunderRain.Active)
            {
                if (_health.IsDead.CurrentValue) { _thunderRain.Cancel(); return; }
                int due = _thunderRain.Tick(now);
                for (int i = 0; i < due; i++) ThunderRainBolt();
            }
        }

        // ---------------------------------------------------------------- きっかけ

        /// <summary>スキル（特殊攻撃）が始まった瞬間：サンダーサークルは落雷の雨の時刻表を始める。サンダースラストは踏み込みの輪の合図。</summary>
        void ThunderOnSkillStart(int skillIndex)
        {
            if (!_perks.Enabled) return;
            if (skillIndex == SpecialSets.ThunderCircleSkillIndex)
            {
                _thunderRain.Begin(Time.time);
                _thunderRainTurn = 0;
            }
            else if (skillIndex == SpecialSets.ThunderThrustSkillIndex)
            {
                _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Thrust, _view.CharacterPosition));
            }
        }

        /// <summary>攻撃をすり抜けた：見切りの雷（165）を武装する（段階 1＝次の 1 振り、段階 2＝次の 2 振り）。</summary>
        void ThunderOnDodged()
        {
            if (!ThunderOn) return;
            _thunderForesight.Arm(ThunderRules.ForesightSwings(_perks.LevelOf(PerkIds.ForesightBolt)), Time.time);
        }

        /// <summary>
        /// 攻撃が 1 体に当たった（ApplyHit が受理した直後）：□ の通常攻撃なら帯電 +20、サンダースラストなら +60。
        /// 見切りの雷が効いている振りは、帯電を満タンにして必ず落雷にする。
        /// </summary>
        void ThunderOnHit(in BladeHitCandidate candidate, int swingId, bool normalAttack, bool technique, bool special, bool heavy, bool quiet)
        {
            if (_thunderInBolt || !ThunderOn) return;
            int skill = _model.SkillIndex.CurrentValue;
            float amount = 0f;
            bool plainSwing = false;
            if (skill == SpecialSets.ThunderThrustSkillIndex) amount = ThunderRules.SpecialCharge;
            else if (skill == 0 && normalAttack && !technique && !special && !heavy && !quiet) { amount = ThunderRules.HitCharge; plainSwing = true; }
            if (amount <= 0f) return;

            bool forced = plainSwing && _thunderForesight.Covers(swingId, Time.time);
            ThunderCharge(candidate, amount, forced);
        }

        /// <summary>
        /// 敵へ帯電を足す（帯電しやすいの倍率を掛ける。forced＝満タンにする）。満タンになったら落雷。
        /// 落雷の処理中（_thunderInBolt）は呼ばない。雨・大落雷・通常攻撃・サンダースラストから使う。
        /// </summary>
        void ThunderCharge(in BladeHitCandidate candidate, float amount, bool forced)
        {
            if (candidate.Target == null) return;
            float now = Time.time;
            float gain = forced ? ThunderRules.Threshold : amount * ThunderRules.GainScale(_perks.LevelOf(PerkIds.Chargeable));
            _thunderCands[candidate.Target] = candidate;
            bool full = _thunder.Add(candidate.Target, gain, candidate.Point, now);

            // 帯電の火花（敵 1 体ずつ。0.05 秒に 1 回まで＝群れを斬っても粒が溢れない）。
            if (Time.unscaledTime >= _thunderChargeCueAt && !full)
            {
                _thunderChargeCueAt = Time.unscaledTime + 0.05f;
                _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Charge, candidate.Point, default, _thunder.ChargeOf(candidate.Target) / ThunderRules.Threshold));
            }
            if (full) ThunderBolt(candidate);
        }

        // ---------------------------------------------------------------- 落雷・連鎖

        /// <summary>落雷 1 本分のダメージ（基本 14 × 雷の勢い（今のヒット数））。</summary>
        float ThunderBoltDamage() =>
            ThunderRules.BoltDamage * ThunderRules.MomentumScale(_perks.LevelOf(PerkIds.ThunderMomentum), _combo.Count.CurrentValue);

        /// <summary>落雷の一撃を 1 体へ（技あつかい・雷の形・継続の当たり扱い＝止まりも画面の演出も出さない）。受理されたら true。</summary>
        bool ThunderApplyBolt(in BladeHitCandidate candidate, float damage)
        {
            Vector3 origin = _view.CharacterPosition;
            Vector3 dir = Flat(candidate.Point - origin);
            ApplyHit(candidate, --_strikeSerial, damage, origin, dir, 4, false, false, false, useRegistry: false, technique: true, shape: HitShape.Shock, quiet: true);
            return _wispApplyAccepted;
        }

        static bool ThunderAlive(IHittable t) => !(t is IFrostable f) || f.IsAlive;

        /// <summary>満タンになった敵へ落雷し、近くの帯電している敵へ連鎖する。</summary>
        void ThunderBolt(in BladeHitCandidate origin)
        {
            _thunderInBolt = true;
            float now = Time.time;
            float damage = ThunderBoltDamage();
            _thunder.TryGetPosition(origin.Target, out Vector3 originPos);
            if (ThunderApplyBolt(origin, damage))
            {
                ThunderBoltCount++;
                _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Strike, originPos));
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, new Vector3(originPos.x, _view.CharacterPosition.y, originPos.z), Vector3.forward, 2.8f, 0f, 0f, 0.1f, false));
            }
            _thunder.Discharge(origin.Target, now);

            // 連鎖：近くの帯電している敵へ飛び移る（近い順）。飛び先も落雷を受けて帯電が空になる。
            int lvSpread = _perks.LevelOf(PerkIds.ChainSpread);
            _thunder.PickChain(origin.Target, originPos, ThunderRules.ChainRangeFor(lvSpread), ThunderRules.ChainMaxFor(lvSpread), _thunderChain, ThunderAlive);
            Vector3 from = originPos;
            for (int i = 0; i < _thunderChain.Count; i++)
            {
                var t = _thunderChain[i];
                if (!_thunderCands.TryGetValue(t, out var cand)) continue;
                _thunder.TryGetPosition(t, out Vector3 to);
                if (ThunderApplyBolt(cand, damage))
                {
                    ThunderChainCount++;
                    _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Chain, from, to));
                    _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Strike, to));
                }
                _thunder.Discharge(t, now);
                from = to;
            }
            _thunderInBolt = false;
        }

        // ---------------------------------------------------------------- サンダーサークル：落雷の雨

        /// <summary>雨の落雷 1 本：周り 6m の敵（順番に）か、いなければ地面のどこかへ落ち、半径 1.8m に落雷のダメージと帯電 +40。</summary>
        void ThunderRainBolt()
        {
            Vector3 origin = _view.CharacterPosition;
            _view.GatherTargets(origin + Vector3.up, ThunderRules.RainRadius, crowdOnly: false, _thunderHits);
            Vector3 point;
            if (_thunderHits.Count > 0)
            {
                // 順番に別の敵を狙う（同じ敵に集中せず散らす）。
                point = _thunderHits[_thunderRainTurn++ % _thunderHits.Count].Point;
            }
            else
            {
                var r = Random.insideUnitCircle * ThunderRules.RainRadius;
                point = origin + new Vector3(r.x, 1f, r.y);
            }

            ThunderRainCount++;
            _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Strike, point));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, new Vector3(point.x, origin.y, point.z), Vector3.forward, ThunderRules.RainSplash, 0f, 0f, 0.14f, false));
            ThunderSplash(point, ThunderRules.RainSplash, ThunderBoltDamage(), ThunderRules.RainCharge);
        }

        /// <summary>
        /// 一点に落ちた落雷：center の周り radius に落雷のダメージ（技・雷の形）を与え、当たった敵に帯電 +charge。
        /// 帯電が満タンになった敵はその場で通常の落雷＋連鎖（_thunderSplash に集めてから処理する＝列挙中に別の収集を始めない）。
        /// </summary>
        void ThunderSplash(Vector3 center, float radius, float damage, float charge)
        {
            _thunderInBolt = true; // ダメージを与える間は帯電を足さない（技あつかいなので元々足さないが、念のため）
            _view.GatherTargets(center, radius, crowdOnly: false, _thunderSplash);
            int hitCount = 0;
            for (int i = 0; i < _thunderSplash.Count; i++)
                if (ThunderApplyBolt(_thunderSplash[i], damage)) hitCount++;
            _thunderInBolt = false;
            if (hitCount == 0) return;
            for (int i = 0; i < _thunderSplash.Count; i++) ThunderCharge(_thunderSplash[i], charge, false);
        }

        // ---------------------------------------------------------------- 極み：大落雷

        /// <summary>
        /// 極みの大落雷：□ の 4 段目の当たり区間が開いた最初のフレームに、周り 6m へ（30 ダメージ・当たった敵に帯電 +50）。6 秒に 1 回。
        /// PerkFlyingBlade と同じ場所（ResolveBladeHits の最後）から呼ぶ。
        /// </summary>
        void ThunderMasteryCheck(int step, int swingId, int airStep)
        {
            if (!ThunderOn || !PerkEffects.ThunderMastery(_perks.Build.CurrentValue)) return;
            if (!_model.IsHitActive || step != 4 || airStep > 0 || _model.IsHeavyCombo || swingId == _thunderMasterySwing) return;
            _thunderMasterySwing = swingId;
            if (!_thunderMastery.TryUse(Time.time)) return;
            ThunderMasteryStrike();
        }

        void ThunderMasteryStrike()
        {
            Vector3 origin = _view.CharacterPosition;
            ThunderMasteryCount++;
            _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Mastery, origin, default, ThunderRules.MasteryRadius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, Vector3.forward, ThunderRules.MasteryRadius, 0f, 0f, 0.36f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, origin, Vector3.forward, 3.5f, 0f, 0f, 0.22f, false));

            _thunderInBolt = true;
            _view.GatherTargets(origin + Vector3.up, ThunderRules.MasteryRadius, crowdOnly: false, _thunderHits);
            float damage = ThunderRules.MasteryDamage * ThunderRules.MomentumScale(_perks.LevelOf(PerkIds.ThunderMomentum), _combo.Count.CurrentValue);
            int shown = 0;
            for (int i = 0; i < _thunderHits.Count; i++)
            {
                if (ThunderApplyBolt(_thunderHits[i], damage) && shown++ < 8)
                    _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Strike, _thunderHits[i].Point));
            }
            _thunderInBolt = false;
            // 当たった敵に帯電 +50（満タンになった敵はそのまま通常の落雷＋連鎖）。ThunderCharge が _thunderHits を触らないので列挙しても安全。
            for (int i = 0; i < _thunderHits.Count; i++) ThunderCharge(_thunderHits[i], ThunderRules.MasteryCharge, false);
        }

        // ---------------------------------------------------------------- 計測・確認用（エディタの確認メニュー・テストが使う）

        /// <summary>【確認用】周りの敵に帯電を足す（満タンなら落雷・連鎖が出る）。戻り値は足した敵の数。</summary>
        public int DebugThunderChargeAround(float radius, float amount)
        {
            if (!_perks.Enabled) return 0;
            var list = new List<BladeHitCandidate>();
            _view.GatherTargets(_view.CharacterPosition + Vector3.up, radius, crowdOnly: false, list);
            for (int i = 0; i < list.Count; i++) ThunderCharge(list[i], amount, false);
            return list.Count;
        }

        /// <summary>【確認用】落雷の雨を今すぐ始める（技の最中でなくても）。</summary>
        public void DebugBeginThunderRain() { _thunderRain.Begin(Time.time); _thunderRainTurn = 0; }

        /// <summary>【確認用】大落雷を冷却を無視して出す。</summary>
        public void DebugThunderMastery() { ThunderMasteryStrike(); }

        /// <summary>【確認用】見切りの雷を今すぐ武装する（すり抜けたのと同じ）。</summary>
        public void DebugThunderArmForesight() { ThunderOnDodged(); }
    }
}

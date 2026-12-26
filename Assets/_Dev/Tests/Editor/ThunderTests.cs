using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 雷（Thunder）ビルドの単体テスト：帯電の表（足す・満タン・冷却・自然減衰）・連鎖の相手選び（距離・本数・近い順・自分を除く・倒れた敵を除く）・
    /// 強化の数値（帯電しやすい・連鎖の広がり・雷の勢い）・見切りの雷の状態・極みの冷却・落雷の雨の時刻表・特殊攻撃の組と C14/C15 の枠・カードの系統。
    /// 実際の当たり・稲妻の見た目（PlayerPresenter.Thunder / BuildVisuals）は Play で確かめる。
    /// </summary>
    public class ThunderTests
    {
        sealed class Foe { }

        // ---------------------------------------------------------------- 帯電の表

        [Test]
        public void Field_Add_ReachesThresholdAfterFiveNormalHits()
        {
            var f = new ThunderField<Foe>();
            var a = new Foe();
            for (int i = 0; i < 4; i++) Assert.IsFalse(f.Add(a, ThunderRules.HitCharge, Vector3.zero, 0f), "4 発では満タンにならない");
            Assert.AreEqual(80f, f.ChargeOf(a), 1e-4f);
            Assert.IsTrue(f.Add(a, ThunderRules.HitCharge, Vector3.zero, 0f), "5 発目で 100");
        }

        [Test]
        public void Field_Discharge_EmptiesAndBlocksGainDuringCooldown()
        {
            var f = new ThunderField<Foe>();
            var a = new Foe();
            f.Add(a, 100f, Vector3.zero, 0f);
            f.Discharge(a, 1f);
            Assert.AreEqual(0f, f.ChargeOf(a), 1e-4f);
            Assert.IsTrue(f.InCooldown(a, 1.3f));
            Assert.IsFalse(f.Add(a, 100f, Vector3.zero, 1.3f), "冷却中は足さない");
            Assert.AreEqual(0f, f.ChargeOf(a), 1e-4f);
            Assert.IsFalse(f.InCooldown(a, 1f + ThunderRules.EnemyCooldown + 0.01f));
            Assert.IsTrue(f.Add(a, 100f, Vector3.zero, 1f + ThunderRules.EnemyCooldown + 0.01f), "冷却が明けたら足せる");
        }

        [Test]
        public void Field_Decays_AfterDelay_AndRemovesEmptyEntries()
        {
            var f = new ThunderField<Foe>();
            var a = new Foe();
            f.Add(a, 60f, Vector3.zero, 0f);
            var removed = new List<Foe>();
            f.Tick(ThunderRules.DecayDelay - 0.1f, 1f, removed);
            Assert.AreEqual(60f, f.ChargeOf(a), 1e-4f, "遅れの間は抜けない");
            f.Tick(ThunderRules.DecayDelay + 0.1f, 1f, removed);
            Assert.AreEqual(30f, f.ChargeOf(a), 1e-4f, "1 秒で 30 抜ける");
            f.Tick(ThunderRules.DecayDelay + 1.2f, 1f, removed);
            Assert.AreEqual(0f, f.ChargeOf(a), 1e-4f);
            Assert.AreEqual(0, f.Count, "空になったら表から消える（プールで使い回す敵へ持ち越さない）");
            Assert.Contains(a, removed);
        }

        // ---------------------------------------------------------------- 連鎖の相手選び

        [Test]
        public void PickChain_NearestFirst_WithinRange_ExcludesOriginAndUncharged()
        {
            var f = new ThunderField<Foe>();
            var origin = new Foe(); var near = new Foe(); var mid = new Foe(); var far = new Foe(); var empty = new Foe();
            f.Add(origin, 100f, Vector3.zero, 0f);
            f.Add(near, 20f, new Vector3(1f, 0f, 0f), 0f);
            f.Add(mid, 20f, new Vector3(3f, 0f, 0f), 0f);
            f.Add(far, 20f, new Vector3(8f, 0f, 0f), 0f);
            f.Add(empty, 0.5f, new Vector3(2f, 0f, 0f), 0f); // 帯電 1 未満は対象外
            var res = new List<Foe>();
            int n = f.PickChain(origin, Vector3.zero, ThunderRules.ChainRange, ThunderRules.ChainMax, res);
            Assert.AreEqual(2, n, "7m 以内は near と mid だけ（far は 8m、origin 自身は除く、帯電 1 未満は除く）");
            Assert.AreSame(near, res[0]);
            Assert.AreSame(mid, res[1]);
        }

        [Test]
        public void PickChain_LimitedByMax_AndSkipsDeadTargets()
        {
            var f = new ThunderField<Foe>();
            var origin = new Foe();
            var foes = new List<Foe>();
            f.Add(origin, 100f, Vector3.zero, 0f);
            for (int i = 0; i < 6; i++) { var x = new Foe(); foes.Add(x); f.Add(x, 20f, new Vector3(1f + i * 0.5f, 0f, 0f), 0f); }
            var res = new List<Foe>();
            Assert.AreEqual(3, f.PickChain(origin, Vector3.zero, 5f, 3, res), "最大 3 体");
            CollectionAssert.AreEqual(new[] { foes[0], foes[1], foes[2] }, res, "近い順");
            // 一番近い敵が倒れていたら選ばない（次の敵が繰り上がる）。
            Assert.AreEqual(3, f.PickChain(origin, Vector3.zero, 5f, 3, res, x => !ReferenceEquals(x, foes[0])));
            CollectionAssert.AreEqual(new[] { foes[1], foes[2], foes[3] }, res);
            Assert.AreEqual(0, f.PickChain(origin, Vector3.zero, 5f, 0, res));
        }

        // ---------------------------------------------------------------- 強化の数値

        [Test]
        public void Rules_Chargeable_ScalesTheGain()
        {
            Assert.AreEqual(1f, ThunderRules.GainScale(0), 1e-5f);
            Assert.AreEqual(1.5f, ThunderRules.GainScale(1), 1e-5f);
            Assert.AreEqual(2f, ThunderRules.GainScale(2), 1e-5f);
            // 2 倍なら 3 発（20×2×3＝120）で満タン。
            var f = new ThunderField<Foe>(); var a = new Foe();
            float g = ThunderRules.HitCharge * ThunderRules.GainScale(2);
            Assert.IsFalse(f.Add(a, g, Vector3.zero, 0f)); Assert.IsFalse(f.Add(a, g, Vector3.zero, 0f));
            Assert.IsTrue(f.Add(a, g, Vector3.zero, 0f), "段階 2 は 3 発で満タン");
        }

        [Test]
        public void Rules_ChainSpread_RangeAtLv1_ExtraTargetAtLv2()
        {
            Assert.AreEqual(7f, ThunderRules.ChainRangeFor(0), 1e-5f);
            Assert.AreEqual(9.5f, ThunderRules.ChainRangeFor(1), 1e-5f);
            Assert.AreEqual(9.5f, ThunderRules.ChainRangeFor(2), 1e-5f);
            Assert.AreEqual(5, ThunderRules.ChainMaxFor(0));
            Assert.AreEqual(5, ThunderRules.ChainMaxFor(1));
            Assert.AreEqual(7, ThunderRules.ChainMaxFor(2));
        }

        [Test]
        public void Rules_Momentum_ScalesWithHitCount_CappedAt100()
        {
            Assert.AreEqual(1f, ThunderRules.MomentumScale(0, 100), 1e-5f, "持っていなければ等倍");
            Assert.AreEqual(1f, ThunderRules.MomentumScale(1, 0), 1e-5f);
            Assert.AreEqual(1.25f, ThunderRules.MomentumScale(1, 50), 1e-5f);
            Assert.AreEqual(1.5f, ThunderRules.MomentumScale(1, 100), 1e-5f, "段階 1 は 100 ヒットで +50%");
            Assert.AreEqual(1.5f, ThunderRules.MomentumScale(1, 500), 1e-5f, "100 で頭打ち");
            Assert.AreEqual(2f, ThunderRules.MomentumScale(2, 100), 1e-5f, "段階 2 は +100%");
        }

        // ---------------------------------------------------------------- 見切りの雷

        [Test]
        public void Foresight_Lv1_CoversOnlyTheFirstSwing_AllHitsOfThatSwing()
        {
            var s = new ThunderForesight();
            Assert.IsFalse(s.Covers(1, 0f), "武装していない");
            s.Arm(ThunderRules.ForesightSwings(1), 0f);
            Assert.IsTrue(s.Covers(10, 0.5f));
            Assert.IsTrue(s.Covers(10, 0.5f), "同じ振りの 2 体目の当たりにも効く");
            Assert.IsFalse(s.Covers(11, 0.9f), "次の振りには効かない（段階 1）");
        }

        [Test]
        public void Foresight_Lv2_CoversTwoSwings_AndExpires()
        {
            var s = new ThunderForesight();
            s.Arm(ThunderRules.ForesightSwings(2), 0f);
            Assert.IsTrue(s.Covers(1, 0.2f)); Assert.IsTrue(s.Covers(2, 0.6f));
            Assert.IsFalse(s.Covers(3, 1f), "3 振り目は効かない");
            s.Arm(1, 10f);
            Assert.IsFalse(s.Covers(4, 10f + ThunderRules.ForesightWindowSeconds + 0.1f), "期限切れ");
            s.Arm(0, 20f);
            Assert.IsFalse(s.Covers(5, 20.1f), "段階 0 は武装しない");
        }

        // ---------------------------------------------------------------- 極み・雨

        [Test]
        public void MasteryState_CooldownIsSixSeconds()
        {
            var m = new ThunderMasteryState();
            Assert.IsTrue(m.TryUse(1f));
            Assert.IsFalse(m.TryUse(4f), "3.5 秒たつまで使えない");
            Assert.IsTrue(m.TryUse(1f + ThunderRules.MasteryCooldown + 0.01f));
        }

        [Test]
        public void Rain_SixBolts_OverAboutOnePointTwoSeconds_NoneMissedByLargeFrames()
        {
            var r = new ThunderRain();
            Assert.IsFalse(r.Active);
            r.Begin(10f);
            Assert.AreEqual(0, r.Tick(10.1f), "最初の遅れ（0.2 秒）の前");
            Assert.AreEqual(1, r.Tick(10.21f));
            Assert.AreEqual(0, r.Tick(10.25f));
            Assert.AreEqual(1, r.Tick(10.35f));
            Assert.AreEqual(5, r.Tick(11.1f), "1 フレームで複数でも取りこぼさない（3〜7 本目）");
            Assert.AreEqual(2, r.Tick(11.5f), "8・9 本目");
            Assert.IsFalse(r.Active);
            Assert.AreEqual(0, r.Tick(20f));
            float last = ThunderRules.RainFirstDelay + ThunderRules.RainInterval * (ThunderRules.RainBolts - 1);
            Assert.AreEqual(1.32f, last, 1e-4f, "降り終わるのは約 1.32 秒");
            r.Begin(0f); r.Cancel();
            Assert.IsFalse(r.Active);
        }

        // ---------------------------------------------------------------- 特殊攻撃の組・枠・カード

        [Test]
        public void SpecialSet_Thunder_UsesSlots14And15_AndIsImplemented()
        {
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.ThunderCircleSkillIndex));
            Assert.IsTrue(SpecialSets.Thunder.Implemented);
            Assert.AreSame(SpecialSets.Thunder, SpecialSets.Find("thunder"));
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 14, SpecialSets.Thunder.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 15, SpecialSets.Thunder.Ex.SkillIndex);
            Assert.AreEqual("サンダースラスト", SpecialSets.Thunder.Special.Name);
            Assert.AreEqual("サンダーサークル", SpecialSets.Thunder.Ex.Name);
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.ThunderThrustSkillIndex));
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.ThunderCircleSkillIndex));
            Assert.IsTrue(SpecialSets.Thunder.OwnsSkill(SpecialSets.ThunderCircleSkillIndex));
            string name;
            MoveTier tier;
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.ThunderThrustSkillIndex, out name, out tier));
            Assert.AreEqual("サンダースラスト", name);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.ThunderCircleSkillIndex, out name, out tier));
            Assert.AreEqual("サンダーサークル", name);
        }

        [Test]
        public void Moveset_ThunderSlots_HaveMeasuredStrikes_AndEndPointsReturnControlAfterThem()
        {
            var moveset = PlayerSkillMoveset.CreateDefault();
            var thrust = moveset.Get(SpecialSets.ThunderThrustSkillIndex);
            var circle = moveset.Get(SpecialSets.ThunderCircleSkillIndex);
            Assert.AreEqual(1, thrust.Length, "突き 1 回");
            Assert.AreEqual(0.48f, thrust[0].Time, 1e-4f);
            Assert.IsFalse(thrust[0].Launch, "吹き飛ばさない＝敵が留まって帯電が連鎖につながる");
            Assert.AreEqual(2, circle.Length);
            Assert.AreEqual(0.38f, circle[0].Time, 1e-4f);
            Assert.AreEqual(0.62f, PlayerModel.ChargeEndPoint(SpecialSets.ThunderThrustSkillIndex, 0.85f), 1e-4f);
            Assert.AreEqual(0.85f, PlayerModel.ChargeEndPoint(SpecialSets.ThunderCircleSkillIndex, 0.9f), 1e-4f);
            Assert.Greater(0.62f, thrust[0].Time);
            Assert.Greater(0.85f, circle[1].Time);
        }

        [Test]
        public void Catalog_ThunderCards_AreImplemented_AndChainLightningMovedHere()
        {
            var list = PerkCatalog.Build();
            foreach (int id in new[] { PerkIds.ThunderSet, PerkIds.ChainLightning, PerkIds.Chargeable, PerkIds.ChainSpread, PerkIds.ThunderMomentum, PerkIds.ForesightBolt })
            {
                var p = list.Find(x => x.Id == id);
                Assert.IsNotNull(p, "card " + id);
                Assert.AreEqual(PerkFamily.Thunder, p.Family, p.Name);
                Assert.IsTrue(p.Implemented, p.Name);
            }
            Assert.AreEqual(6, list.FindAll(p => p.Family == PerkFamily.Thunder).Count, "特殊攻撃 1＋強化 5（雷の連なりを含む）");
            Assert.AreEqual(6, PerkIds.ChainLightning, "雷の連なりの番号は据え置き（セーブの鍵）");
            Assert.AreEqual(10, PerkFamilies.Count);
            Assert.IsTrue(PerkFamilies.IsBuild(PerkFamily.Thunder));
            Assert.AreEqual("紫電", PerkFamilies.Japanese(PerkFamily.Thunder));
        }

        [Test]
        public void Build_FourThunderCards_IsMastery_AndMasteryEffectOn()
        {
            var cards = new[] { PerkFamily.Thunder, PerkFamily.Thunder, PerkFamily.Thunder, PerkFamily.Common };
            var s3 = BuildStates.Compute(cards, new List<PerkFamily>(cards));
            Assert.AreEqual(PerkFamily.Thunder, s3.Dominant);
            Assert.AreEqual(ResonanceTier.Resonance, s3.Tier);
            Assert.IsFalse(PerkEffects.ThunderMastery(s3));
            var cards4 = new[] { PerkFamily.Thunder, PerkFamily.Thunder, PerkFamily.Thunder, PerkFamily.Thunder };
            var s4 = BuildStates.Compute(cards4, new List<PerkFamily>(cards4));
            Assert.AreEqual(ResonanceTier.Mastery, s4.Tier);
            Assert.IsTrue(PerkEffects.ThunderMastery(s4));
            Assert.IsFalse(PerkEffects.ThunderMastery(BuildState.Empty));
        }

        [Test]
        public void Aura_ThunderStyle_IsVioletSparks_Short_Additive()
        {
            var s = AuraStyle.For(PerkFamily.Thunder);
            Assert.IsTrue(s.Additive);
            Assert.IsTrue(s.Stretch, "火花は細長い");
            Assert.Less(s.Life.y, 0.4f, "短命");
            Assert.Greater(s.Tint.b, s.Tint.g, "紫（青が緑より強い）");
            Assert.Greater(s.Tint.r, s.Tint.g, "紫（赤が緑より強い）");
        }
    }
}

using NUnit.Framework;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>鋼の返し、自動パリィと反撃、カードの段階、技枠を検証する。</summary>
    public class SteelTests
    {
        [Test]
        public void ShieldMemory_CapsAtThree_AndRetainsOneAtLevelTwo()
        {
            var memory = new SteelShieldMemory();
            memory.OnGuard(0);
            Assert.IsFalse(memory.TryShieldBash(0));
            for (int i = 0; i < 4; i++) memory.OnGuard(1);
            Assert.AreEqual(3, memory.Count);
            Assert.IsTrue(memory.TryShieldBash(1));
            Assert.AreEqual(0, memory.Count);
            memory.OnGuard(2);
            memory.OnGuard(2);
            Assert.IsTrue(memory.TryShieldBash(2));
            Assert.AreEqual(1, memory.Count);
            memory.Clear();
            Assert.IsFalse(memory.TryShieldBash(2));
        }

        [Test]
        public void Steadfast_ParriesWithinWindow_AndFinishesOnce()
        {
            var stance = new SteelSteadfastStance();
            Assert.IsTrue(stance.Begin(10f));
            Assert.IsFalse(stance.Begin(10.1f));
            Assert.IsTrue(stance.TryAutoParry(10f));
            Assert.IsTrue(stance.TryAutoParry(11.49f));
            Assert.IsFalse(stance.TryFinish(11.49f, out _));
            Assert.IsFalse(stance.TryAutoParry(11.5f));
            Assert.IsTrue(stance.TryFinish(11.5f, out float damage));
            Assert.AreEqual(76f, damage);
            Assert.IsFalse(stance.TryFinish(11.6f, out _));
            Assert.IsTrue(stance.Begin(12f));
            stance.Cancel();
            Assert.IsFalse(stance.TryFinish(14f, out _));
        }

        [Test]
        public void GuardAndParryRules_UseCardLevelsAndMastery()
        {
            Assert.AreEqual(0.15f, SteelRules.ParryWindow(0, 0.15f));
            Assert.AreEqual(0.4f, SteelRules.ParryWindow(1, 0.3f));
            Assert.AreEqual(0.5f, SteelRules.ParryWindow(2, 0.3f));
            Assert.AreEqual(0.6f, PerkEffects.SteelGuardDamageScale(0, 0.6f));
            Assert.AreEqual(0.2f, PerkEffects.SteelGuardDamageScale(1, 0.6f));
            Assert.AreEqual(0.1f, PerkEffects.SteelGuardDamageScale(2, 0.6f));
            Assert.AreEqual(10f, SteelRules.GuardGauge(20f, 1));
            Assert.AreEqual(0f, SteelRules.GuardGauge(20f, 0));
            Assert.AreEqual(6f, SteelRules.Reflect(20f, true), 0.001f);
            Assert.AreEqual(0f, SteelRules.Reflect(20f, false));
            Assert.AreEqual(30f, SteelRules.BossPoiseDamage(200f, true), 0.001f);
            Assert.AreEqual(1.3f, PerkEffects.SteelRiposteScale(1));
            Assert.AreEqual(1.6f, PerkEffects.SteelRiposteScale(2));
            Assert.AreEqual(1.3f, PerkEffects.SteelGuardMoveScale(2));
            Assert.IsFalse(PerkEffects.SteelGuardNoFlinch(1));
            Assert.IsTrue(PerkEffects.SteelGuardNoFlinch(2));
        }

        [Test]
        public void SpecialSet_UsesTheNextTwoChargeSlots()
        {
            var set = SpecialSets.Find("steel");
            Assert.IsTrue(set.Implemented);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 18, set.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 19, set.Ex.SkillIndex);
            Assert.IsTrue(PlayerModel.IsChargeIndex(set.Ex.SkillIndex));
            var moveset = PlayerSkillMoveset.CreateDefault();
            Assert.AreEqual(PerkEffects.ShieldChargeStrikeAt, moveset.Get(set.Special.SkillIndex)[0].Time);
            Assert.AreEqual(PerkEffects.SteadfastStrikeAt, moveset.Get(set.Ex.SkillIndex)[0].Time);
        }
    }
}

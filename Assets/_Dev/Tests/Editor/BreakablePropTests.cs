using NUnit.Framework;
using TinkerTinker.Field;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 壊せるフィールドオブジェクトの純粋ルール（<see cref="BreakablePropRules"/>）の単体テスト。
    /// </summary>
    public class BreakablePropTests
    {
        [Test]
        public void CrystalGivesMoreEmbersAndHealThanUrnAndCrate()
        {
            Assert.Greater(BreakablePropRules.Embers(BreakableKind.EmberCrystal), BreakablePropRules.Embers(BreakableKind.Crate));
            Assert.Greater(BreakablePropRules.Embers(BreakableKind.Crate), BreakablePropRules.Embers(BreakableKind.Urn));
            Assert.Greater(BreakablePropRules.HealAmount(BreakableKind.EmberCrystal), BreakablePropRules.HealAmount(BreakableKind.Crate));
            Assert.AreEqual(0f, BreakablePropRules.HealAmount(BreakableKind.Urn));
        }

        [Test]
        public void AllKindsSpawnReasonableDebrisCount()
        {
            foreach (BreakableKind kind in System.Enum.GetValues(typeof(BreakableKind)))
            {
                int n = BreakablePropRules.DebrisCount(kind);
                Assert.GreaterOrEqual(n, 5);
                Assert.LessOrEqual(n, 12);
            }
        }
    }
}

using NUnit.Framework;
using TinkerTinker.Temple;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>第 4 章「寺院の機構」の決まり（扉が開く条件・保存のキー・動きの緩急）。</summary>
    public class TempleTests
    {
        [Test]
        public void Gate_OpensOnlyWhenAllRequiredAreActive()
        {
            Assert.IsFalse(TempleRules.GateOpen(new[] { true, false }), "片方だけでは開かない");
            Assert.IsTrue(TempleRules.GateOpen(new[] { true, true }));
            Assert.IsFalse(TempleRules.GateOpen(new bool[0]), "決まりが空なら開かない（配線忘れで勝手に開かない）");
            Assert.IsFalse(TempleRules.GateOpen(null));
            Assert.AreEqual(1, TempleRules.CountActive(new[] { true, false }));
        }

        [Test]
        public void Key_IncludesRegion()
        {
            Assert.AreEqual("ch4:mech:gear", TempleRules.Key("ch4", "gear"));
            Assert.AreEqual(":mech:bell", TempleRules.Key(null, "bell"));
        }

        [Test]
        public void Ease_StartsAndEndsSlowly()
        {
            Assert.AreEqual(0f, TempleRules.Ease(-1f));
            Assert.AreEqual(1f, TempleRules.Ease(2f));
            Assert.AreEqual(0.5f, TempleRules.Ease(0.5f), 1e-5f);
            Assert.Less(TempleRules.Ease(0.1f), 0.1f, "出だしはゆっくり");
            Assert.Greater(TempleRules.Ease(0.9f), 0.9f, "終わりもゆっくり");
        }
    }
}

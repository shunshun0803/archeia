using NUnit.Framework;
using TinkerTinker.Perks;

namespace TinkerTinker.Tests
{
    /// <summary>受けた祝福の系統まとめ（BlessingGroups）：系統の並び・枚数・段階の言葉・特殊攻撃名の整形。</summary>
    public class BlessingListTests
    {
        [Test]
        public void Groups_AreOrderedByFamily_CommonLast_AndCounted()
        {
            var owned = new System.Collections.Generic.List<(PerkFamily, string, int, bool)>
            {
                (PerkFamily.Common, "予備の回復薬", 1, false),
                (PerkFamily.Thunder, "特殊攻撃：サンダースラスト", 1, true),
                (PerkFamily.Thunder, "雷の連なり", 2, false),
                (PerkFamily.Sky, "長い滞空", 1, false),
            };
            var g = BlessingGroups.Build(owned);
            Assert.AreEqual(3, g.Count);
            Assert.AreEqual(PerkFamily.Sky, g[0].Family);
            Assert.AreEqual(PerkFamily.Thunder, g[1].Family);
            Assert.AreEqual(PerkFamily.Common, g[2].Family);
            Assert.AreEqual(2, g[1].Count);
            Assert.AreEqual("サンダースラスト", g[1].Entries[0].Name, "特殊攻撃の接頭辞は外す");
        }

        [Test]
        public void ChipText_ShowsCountAndTier()
        {
            var g = new BlessingGroup { Family = PerkFamily.Thunder, Tier = ResonanceTier.Mastery };
            for (int i = 0; i < 6; i++) g.Entries.Add(new BlessingEntry("x", 1, false));
            Assert.AreEqual("紫電 6 枚・大共鳴", BlessingGroups.ChipText(g));
            var one = new BlessingGroup { Family = PerkFamily.Frost };
            one.Entries.Add(new BlessingEntry("x", 1, false));
            Assert.AreEqual("氷華 1 枚", BlessingGroups.ChipText(one));
        }
    }
}

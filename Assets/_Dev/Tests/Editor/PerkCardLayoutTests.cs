using NUnit.Framework;
using TinkerTinker.Perks.EditorTools;

namespace TinkerTinker.Tests
{
    /// <summary>すべての強化カードの本文（段階 1・2）と世界観の文が、実フォントでカードの枠に収まる（編集モードで点検）。</summary>
    public class PerkCardLayoutTests
    {
        [Test]
        public void AllCards_FitInCard()
        {
            var problems = PerkCardAudit.Run(out var info);
            UnityEngine.Debug.Log("[PerkCardAudit] " + info);
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}

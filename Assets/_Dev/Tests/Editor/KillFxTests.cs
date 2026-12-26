using NUnit.Framework;
using TinkerTinker.CombatFx;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 敵撃破（単体・マルチキル）とレベルアップ演出レシピ（<see cref="KillFx"/>）の単体テスト。
    /// </summary>
    public class KillFxTests
    {
        [Test]
        public void SingleKillHasNoFlashAndNoHitStop()
        {
            var p = KillFx.BuildKill(1);
            Assert.AreEqual(0f, p.Flash, "単体撃破では画面チカチカ防止のためフラッシュを出さない");
            Assert.AreEqual(0f, p.HitStopDuration, "単体撃破では世界を止めない");
            Assert.AreEqual(0, p.Priority, "パリィや致命などの大演出を上書きしない");
        }

        [Test]
        public void MultiKillScalesUpAndTriggersMicroHitStopAtThree()
        {
            var p1 = KillFx.BuildKill(1);
            var p2 = KillFx.BuildKill(2);
            var p3 = KillFx.BuildKill(3);

            Assert.Greater(p2.RadialBlur, p1.RadialBlur);
            Assert.Greater(p3.Shake, p2.Shake);
            Assert.AreEqual(0f, p2.HitStopDuration);
            Assert.Greater(p3.HitStopDuration, 0f, "3体以上の連続撃破でマイクロヒットストップ");
            Assert.Less(p3.HitStopScale, 0.5f);
        }

        [Test]
        public void LevelUpHasWarmGoldFlashAndLowPriority()
        {
            var p = KillFx.BuildLevelUp();
            Assert.Greater(p.Flash, 0f);
            Assert.Greater(p.FlashColor.r, p.FlashColor.b, "暖色（金）のフラッシュ");
            Assert.AreEqual(0, p.Priority);
        }
    }
}

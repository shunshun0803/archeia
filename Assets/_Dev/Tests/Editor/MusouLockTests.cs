using NUnit.Framework;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 覚醒中は必殺ゲージを溜めない（PlayerResourceModel.MusouLocked）。
    /// 12-06：覚醒中の灯の刃の当たりで満タンに戻り、終わった直後にまた覚醒できて覚醒が切れ目なく続いた。
    /// </summary>
    public class MusouLockTests
    {
        [Test]
        public void Locked_IgnoresEveryGaugeSource()
        {
            var s = PlayerResourceSettings.Default;
            var r = new PlayerResourceModel { MusouLocked = true };
            for (int i = 0; i < 500; i++) r.OnHitLanded(true, false, s, vsCrowd: true);
            r.AddMusou(50f, s);
            r.OnParried(s);
            r.OnDamaged(100f, s);
            Assert.AreEqual(0f, r.Musou.CurrentValue, "覚醒中はどの入口からも溜まらない");
        }

        [Test]
        public void Unlocked_FillsAgain()
        {
            var s = PlayerResourceSettings.Default;
            var r = new PlayerResourceModel { MusouLocked = true };
            r.OnHitLanded(true, false, s, vsCrowd: true);
            r.MusouLocked = false;
            r.OnHitLanded(true, false, s, vsCrowd: true);
            Assert.Greater(r.Musou.CurrentValue, 0f, "覚醒が終われば普段どおり溜まる");
        }
    }
}

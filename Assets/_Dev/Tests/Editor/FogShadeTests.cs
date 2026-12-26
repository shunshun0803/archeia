using NUnit.Framework;
using TinkerTinker.Grunt;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>第 3 章の霧影兵（FogVeil・GruntSettings.Shade）。</summary>
    public sealed class FogShadeTests
    {
        [Test]
        public void Start_VeiledOnlyInFog()
        {
            Assert.IsTrue(FogVeil.Start(inClear: false).Veiled);
            Assert.IsFalse(FogVeil.Start(inClear: true).Veiled);
        }

        [Test]
        public void RevealsImmediately_InClear()
        {
            var v = FogVeil.Start(false);
            Assert.IsTrue(v.Step(true, 0.01f), "晴れに入った瞬間に実体化");
            Assert.IsFalse(v.Veiled);
        }

        [Test]
        public void HidesAgain_OnlyAfterDelay()
        {
            var v = FogVeil.Start(true);
            Assert.IsFalse(v.Step(false, FogVeil.HideDelay * 0.5f));
            Assert.IsFalse(v.Veiled, "縁を行き来してもすぐには溶けない");
            Assert.IsFalse(v.Step(true, 0.1f), "晴れに戻ると数え直し");
            Assert.IsFalse(v.Step(false, FogVeil.HideDelay * 0.6f));
            Assert.IsTrue(v.Step(false, FogVeil.HideDelay * 0.6f));
            Assert.IsTrue(v.Veiled);
        }

        [Test]
        public void ShadeSettings_AreFogShadeAndFaster()
        {
            var s = GruntSettings.Shade;
            Assert.IsTrue(s.FogShade);
            Assert.That(s.VeilSpeedScale, Is.GreaterThan(1f));
            Assert.IsFalse(GruntSettings.Default.FogShade);
            Assert.IsTrue(s.Harder(1.5f, 1.3f, 0.8f).FogShade, "章の難しさを掛けても霧影兵のまま");
        }

        [Test]
        public void FogCamp_DoesNotCountKillsWhileGuarded()
        {
            var camp = new BaseCampModel(2);
            camp.KillsPaused = true;
            camp.OnGarrisonKilled();
            Assert.AreEqual(2, camp.KillsRemaining, "霧に守られている間は数えない");
            camp.KillsPaused = false;
            camp.OnGarrisonKilled();
            Assert.AreEqual(1, camp.KillsRemaining);
        }
    }
}

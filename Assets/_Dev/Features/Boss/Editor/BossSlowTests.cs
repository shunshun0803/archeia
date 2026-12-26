using NUnit.Framework;

namespace TinkerTinker.Boss.EditorTools
{
    public sealed class BossSlowTests
    {
        [Test]
        public void RepeatedHitRefreshesDurationWithoutStackingMultiplier()
        {
            using var model = new BossModel();
            var settings = BossSettings.Default;
            settings.EntranceFromSky = false;
            settings.BaseSpeed = 1.2f;
            model.Initialize(settings, null, 1);
            var far = new BossSenses(1000f, 0f, 0f);
            model.ApplySlow(3f, .7f);
            model.Tick(far, 2f);
            model.ApplySlow(3f, .7f);
            model.Tick(far, 2.75f);

            Assert.That(model.IsSlowed, Is.True);
            Assert.That(model.AnimationSpeed, Is.EqualTo(.84f).Within(.0001f));
            model.Tick(far, .25f);
            Assert.That(model.IsSlowed, Is.False);
            Assert.That(model.AnimationSpeed, Is.EqualTo(1.2f).Within(.0001f));
        }

        [Test]
        public void ReinitializingBossClearsSlow()
        {
            using var model = new BossModel();
            var settings = BossSettings.Default;
            settings.EntranceFromSky = false;
            model.Initialize(settings, null, 1);
            model.ApplySlow(3f, .7f);
            model.Initialize(settings, null, 1);

            Assert.That(model.SlowSpeedScale, Is.EqualTo(1f));
        }
    }
}

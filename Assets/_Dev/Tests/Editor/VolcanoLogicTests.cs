using NUnit.Framework;
using TinkerTinker.Volcano;

namespace TinkerTinker.Tests.EditMode
{
    public sealed class VolcanoLogicTests
    {
        [TestCase(0, 0f)]
        [TestCase(3, 0.546875f)]
        [TestCase(6, 1.75f)]
        [TestCase(12, 3.5f)]
        [TestCase(18, 1.75f)]
        [TestCase(24, 0f)]
        [TestCase(27, 0.546875f)]
        public void Pulse_RepeatsWithSmoothRiseAndFall(double seconds, float height)
        {
            Assert.AreEqual(height, new LavaPulseModel().HeightAt(1, seconds), 0.0001f);
        }

        [Test]
        public void Ignition_FixesOnlyItsOwnLayer()
        {
            var model = new LavaPulseModel();
            var altar = model.Altar(2);
            Assert.IsTrue(altar.TryStart(10));
            Assert.IsFalse(altar.TryStart(11));
            Assert.IsFalse(altar.Tick(11.99));
            Assert.AreEqual(3.5f, model.HeightAt(2, 12));
            Assert.IsTrue(altar.Tick(12));
            Assert.IsFalse(altar.Tick(13));
            Assert.IsFalse(altar.TryStart(13));
            Assert.AreEqual(0f, model.HeightAt(2, 36));
            Assert.AreEqual(3.5f, model.HeightAt(1, 36));
            Assert.AreEqual(3.5f, model.HeightAt(3, 36));
        }

        [Test]
        public void Cancel_DiscardsPartialCharge()
        {
            var altar = new FurnaceAltarState(1);
            Assert.IsTrue(altar.TryStart(10));
            Assert.AreEqual(0.5f, altar.ProgressAt(11));
            altar.Cancel();
            Assert.IsFalse(altar.IsCharging);
            Assert.AreEqual(0f, altar.ProgressAt(12));
            Assert.IsFalse(altar.Tick(12));
            Assert.IsTrue(altar.TryStart(13));
            Assert.IsFalse(altar.Tick(14));
            Assert.IsTrue(altar.Tick(15));
        }

        [Test]
        public void Restore_AppliesSavedStateImmediately()
        {
            var model = new LavaPulseModel();
            var altar = model.Altar(3);
            Assert.AreEqual("ch6:altar:3", altar.SaveKey);
            altar.TryStart(11);
            altar.Restore(true);
            Assert.IsTrue(altar.IsLit);
            Assert.IsFalse(altar.IsCharging);
            Assert.AreEqual(0f, model.HeightAt(3, 12));
            Assert.IsFalse(altar.Tick(13));
            altar.Restore(false);
            Assert.AreEqual(3.5f, model.HeightAt(3, 12));
        }

        [TestCase(false, false, false, false, "第1層の炉の火を灯せ [↑ / G]")]
        [TestCase(false, true, true, false, "第1層の炉の火を灯せ [↑ / G]")]
        [TestCase(true, false, false, false, "第2層の炉の火を灯せ [↑ / G]")]
        [TestCase(true, true, false, false, "第3層の炉の火を灯せ [↑ / G]")]
        [TestCase(true, true, true, false, "炉心の祭壇へ")]
        [TestCase(true, true, true, true, null)]
        public void Objective_UsesFirstUnlitLayerThenCore(bool first, bool second, bool third, bool atCore, string text)
        {
            Assert.AreEqual(text, VolcanoObjective.Text(VolcanoObjective.Decide(first, second, third, atCore)));
        }

        [TestCase(3.51f, true, false, false, 0f, 0f)]
        [TestCase(3.49f, false, false, false, 0f, 0f)]
        [TestCase(3.5f, true, false, true, 18f, 1f)]
        [TestCase(3.49f, true, true, true, 0f, 0f)]
        public void Contact_ChecksAreaSurfaceAndInvulnerability(float footY, bool inArea, bool invulnerable,
            bool returns, float damage, float seconds)
        {
            var result = LavaContactRules.Decide(footY, 3.5f, inArea, invulnerable);
            Assert.AreEqual(returns, result.ReturnToLand);
            Assert.AreEqual(damage, result.Damage);
            Assert.AreEqual(seconds, result.InvulnerabilitySeconds);
        }
    }
}

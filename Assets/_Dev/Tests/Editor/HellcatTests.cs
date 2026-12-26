using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Volcano;

namespace TinkerTinker.Tests.Editor
{
    /// <summary>第 6 章最終ボス「永遠の鋳造者、アルケウス」（ヘルキャット）の 3 段階決戦ロジックの検証。</summary>
    public sealed class HellcatTests
    {
        [Test]
        public void PhaseTracker_AdvancesThroughAllThreePhases_AndResets()
        {
            var tracker = new HellcatPhaseTracker();
            Assert.AreEqual(HellcatPhase.King, tracker.Phase);

            Assert.IsFalse(tracker.Advance(0.8f, out _));
            Assert.IsTrue(tracker.Advance(0.65f, out var p2));
            Assert.AreEqual(HellcatPhase.Meltdown, p2);
            Assert.AreEqual(HellcatPhase.Meltdown, tracker.Phase);

            Assert.IsFalse(tracker.Advance(0.4f, out _));
            Assert.IsTrue(tracker.Advance(0.30f, out var p3));
            Assert.AreEqual(HellcatPhase.FinalRite, p3);
            Assert.AreEqual(HellcatPhase.FinalRite, tracker.Phase);

            Assert.IsFalse(tracker.Advance(0.1f, out _));

            tracker.Reset();
            Assert.AreEqual(HellcatPhase.King, tracker.Phase);
        }

        [Test]
        public void PhaseTracker_HandlesSkipDirectlyToFinalRite()
        {
            var tracker = new HellcatPhaseTracker();
            Assert.IsTrue(tracker.Advance(0.20f, out var p));
            Assert.AreEqual(HellcatPhase.FinalRite, p);
        }

        [Test]
        public void Phase3Tuning_EnablesLeapAndBoostsSpeed()
        {
            var baseSettings = BossSettings.Default;
            baseSettings.LeapChance = 0f;
            baseSettings.Phase2Speed = 1.25f;

            var tuned = HellcatPhase3Tuning.Apply(baseSettings);
            Assert.Greater(tuned.LeapChance, 0.2f);
            Assert.Greater(tuned.Phase2Speed, baseSettings.Phase2Speed);
            Assert.GreaterOrEqual(tuned.MaxFollowUps, 4);
        }
    }
}

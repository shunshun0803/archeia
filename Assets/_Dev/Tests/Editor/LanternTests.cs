using NUnit.Framework;
using TinkerTinker.Lantern;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>第 3 章の霧払いの灯籠（LanternState・LanternMath）。</summary>
    public sealed class LanternTests
    {
        [Test]
        public void Great_StaysLit_AndGrowsToFullRadius()
        {
            var s = new LanternState(LanternKind.Great, growSeconds: 2f);
            Assert.IsTrue(s.Light());
            Assert.AreEqual(0f, s.RadiusFactor, 1e-4f);
            s.Tick(1f);
            Assert.That(s.RadiusFactor, Is.InRange(0.1f, 0.9f));
            s.Tick(500f);
            Assert.IsTrue(s.IsLit);
            Assert.AreEqual(1f, s.RadiusFactor, 1e-4f);
            Assert.IsTrue(s.Persistent);
            Assert.IsFalse(s.Light(), "灯っている灯籠はもう一度灯せない");
        }

        [Test]
        public void Instant_StartsAtFullRadius()
        {
            var s = new LanternState(LanternKind.Small);
            s.Light(instant: true);
            Assert.AreEqual(1f, s.RadiusFactor, 1e-4f);
        }

        [Test]
        public void Timed_ShrinksThenGoesOut_AndCanBeRelit()
        {
            var s = new LanternState(LanternKind.Timed, duration: 40f, growSeconds: 2f, shrinkSeconds: 6f);
            Assert.IsFalse(s.Persistent);
            s.Light();
            s.Tick(10f);
            Assert.AreEqual(1f, s.RadiusFactor, 1e-4f);
            Assert.IsFalse(s.Fading);
            Assert.AreEqual(30f, s.Remaining, 1e-3f);
            s.Tick(27f); // 残り 3 秒
            Assert.IsTrue(s.Fading);
            Assert.That(s.RadiusFactor, Is.InRange(0.01f, 0.99f));
            Assert.IsTrue(s.Tick(5f), "消えた瞬間を知らせる");
            Assert.IsFalse(s.IsLit);
            Assert.AreEqual(0f, s.RadiusFactor);
            Assert.IsTrue(s.Light(), "残り火は消えたらまた灯せる");
        }

        [Test]
        public void Foothold_RisesOnlyInsideClear_AndSolidAboveThreshold()
        {
            Vector3 c = Vector3.zero;
            Assert.IsTrue(LanternMath.InsideClear(new Vector3(10f, 0f, 0f), c, 13f));
            Assert.IsFalse(LanternMath.InsideClear(new Vector3(12f, 0f, 0f), c, 13f), "縁の 15% は浮かばない");
            Assert.IsFalse(LanternMath.InsideClear(new Vector3(1f, 0f, 0f), c, 0f));

            float r = 0f;
            for (int i = 0; i < 10; i++) r = LanternMath.StepRise(r, true, 0.1f);
            Assert.AreEqual(1f, r, 1e-4f);
            Assert.That(r, Is.GreaterThanOrEqualTo(LanternMath.SolidRise));
            r = LanternMath.StepRise(r, false, 0.6f); // 沈む方が遅い（1.2 秒）
            Assert.AreEqual(0.5f, r, 1e-3f);
            Assert.That(r, Is.LessThan(LanternMath.SolidRise));
        }

        [Test]
        public void Seal_OpensOnlyWhenAllLit()
        {
            Assert.IsFalse(LanternMath.AllLit(new[] { true, false, true }));
            Assert.IsTrue(LanternMath.AllLit(new[] { true, true, true }));
            Assert.IsTrue(LanternMath.AllLit(new bool[0]));
        }
    }
}

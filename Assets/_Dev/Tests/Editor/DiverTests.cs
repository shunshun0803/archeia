using NUnit.Framework;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>潜り兵（第 2 章）：浅瀬で潜り、背後から飛び出しざまに斬る。潜っている間は斬れない。</summary>
    public sealed class DiverTests
    {
        static GruntModel Spawn()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Diver);
            return m;
        }

        static GruntSenses Near(bool inWater, bool engaged = true) =>
            new GruntSenses(5f, 0f, false, 0.5f, 0f, inWater, engaged);

        static void Wait(GruntModel m, float seconds, bool inWater)
        {
            for (float t = 0f; t < seconds; t += 0.1f) m.Tick(Near(inWater), 0.1f);
        }

        [Test]
        public void Dives_OnlyInWater_AfterCooldown()
        {
            var m = Spawn();
            m.Tick(Near(true), 0.1f);
            Assert.IsFalse(m.Submerged, "出てすぐは潜らない");
            Wait(m, 3f, inWater: false);
            Assert.IsFalse(m.Submerged, "陸では潜らない");
            m.Tick(Near(true), 0.1f);
            Assert.IsTrue(m.Submerged, "浅瀬なら潜る");
            Assert.IsTrue(m.ConsumeDive());
        }

        [Test]
        public void DoesNotDive_WhenNotEngaged()
        {
            var m = Spawn();
            for (float t = 0f; t < 4f; t += 0.1f) m.Tick(Near(true, engaged: false), 0.1f);
            Assert.IsFalse(m.Submerged);
        }

        [Test]
        public void Submerged_CannotBeHit_ThenSurfacesIntoAttack()
        {
            var m = Spawn();
            Wait(m, 3f, inWater: false);
            m.Tick(Near(true), 0.1f);
            Assert.AreEqual(GruntHitResult.Ignored, m.Hit(10f, Vector3.forward, false, false, Vector3.forward), "潜っている間は斬れない");
            Wait(m, GruntSettings.Diver.SubmergedSeconds + 0.1f, inWater: true);
            Assert.IsTrue(m.ConsumeSurface(), "飛び出した");
            Assert.AreEqual(GruntState.Attack, m.State, "飛び出しざまに斬る（番を待たない）");
            Assert.AreEqual(GruntHitResult.Hit, m.Hit(10f, Vector3.forward, false, false, Vector3.forward));
        }

        [Test]
        public void OtherGrunts_NeverDive()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Default);
            for (float t = 0f; t < 10f; t += 0.1f) m.Tick(Near(true), 0.1f);
            Assert.IsFalse(m.Submerged);
        }
    }
}

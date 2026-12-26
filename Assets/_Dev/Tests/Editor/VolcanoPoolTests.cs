using NUnit.Framework;
using TinkerTinker.GameFlow;
using TinkerTinker.Volcano;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>第 6 章②：溶岩だまりの幾何・祭壇の保存と復元・祭壇の無い溶岩・案内の順番・知らせの副題。</summary>
    public sealed class VolcanoPoolTests
    {
        [Test]
        public void Surface_IsTwoMetersBelowFloorWhenLow_AndCrossesFloorOnlyWhenHigh()
        {
            Assert.AreEqual(8f, VolcanoPoolRules.SurfaceY(10f, 0f), 1e-4f);
            Assert.Less(VolcanoPoolRules.SurfaceY(10f, 1.9f), 10f, "h<2m の間は床より下＝歩ける");
            Assert.Greater(VolcanoPoolRules.SurfaceY(10f, 3.5f), 10f, "満ちた時は床を越える");
        }

        [Test]
        public void FloodedShare_IsAboutHalfOfThePulse()
        {
            int flooded = 0, n = 2400;
            for (int i = 0; i < n; i++)
                if (VolcanoPoolRules.SurfaceY(0f, LavaPulseModel.PulseAt(i * 0.01)) > 0f) flooded++;
            float share = flooded / (float)n;
            Assert.That(share, Is.InRange(0.40f, 0.52f), "満ちて床を越えるのは周期の半分弱＝引いている間に渡れる");
        }

        [Test]
        public void DiscScale_GrowsFromNothing_AndIsFullWhenFlooded()
        {
            Assert.AreEqual(0f, VolcanoPoolRules.DiscScale(5f, 0f), 1e-4f);
            Assert.AreEqual(1f, VolcanoPoolRules.DiscScale(5f, 3.5f), 1e-4f);
            Assert.Greater(VolcanoPoolRules.DiscScale(5f, 2f), VolcanoPoolRules.DiscScale(5f, 1f));
        }

        [Test]
        public void Inside_UsesHorizontalCircleWithMargin()
        {
            var c = new Vector3(10f, 5f, 10f);
            Assert.IsTrue(VolcanoPoolRules.Inside(c, 4f, new Vector3(13f, 99f, 10f)));
            Assert.IsFalse(VolcanoPoolRules.Inside(c, 4f, new Vector3(15f, 5f, 10f)));
            Assert.IsTrue(VolcanoPoolRules.Inside(c, 4f, new Vector3(15f, 5f, 10f), 2f));
        }

        [Test]
        public void LayerZero_AlwaysPulses_LitLayerStaysLow()
        {
            var m = new LavaPulseModel();
            m.Altar(1).Restore(true);
            Assert.AreEqual(0f, m.HeightAt(1, 12));
            Assert.AreEqual(3.5f, m.HeightAt(2, 12));
            Assert.AreEqual(3.5f, m.HeightAt(0, 12), "祭壇の無い溶岩は灯しても変わらない");
        }

        [Test]
        public void Restore_FromSave_MatchesLitState_AndSaveKeys()
        {
            var m = new LavaPulseModel();
            m.Altar(2).Restore(true);
            Assert.IsTrue(m.Altar(2).IsLit);
            Assert.IsFalse(m.Altar(1).IsLit);
            Assert.AreEqual("ch6:altar:2", m.Altar(2).SaveKey);
            Assert.IsFalse(m.Altar(2).TryStart(0), "灯った祭壇は溜め直せない");
        }

        [Test]
        public void NextUnlitLayer_FollowsLayerOrder()
        {
            Assert.AreEqual(1, VolcanoPoolRules.NextUnlitLayer(false, false, false));
            Assert.AreEqual(2, VolcanoPoolRules.NextUnlitLayer(true, false, false));
            Assert.AreEqual(3, VolcanoPoolRules.NextUnlitLayer(true, true, false));
            Assert.AreEqual(0, VolcanoPoolRules.NextUnlitLayer(true, true, true));
            Assert.AreEqual(VolcanoStep.CoreAltar, VolcanoObjective.Decide(true, true, true, false));
        }

        [Test]
        public void ContactOnPool_DamagesOnce_ThenInvulnerableOnlyReturns()
        {
            float floor = 10f, h = 3.5f;
            float lava = VolcanoPoolRules.SurfaceY(floor, h);
            var first = LavaContactRules.Decide(floor, lava, true, false);
            Assert.AreEqual(18f, first.Damage);
            Assert.IsTrue(first.ReturnToLand);
            var second = LavaContactRules.Decide(floor, lava, true, true);
            Assert.AreEqual(0f, second.Damage);
            Assert.IsTrue(second.ReturnToLand);
            Assert.IsFalse(LavaContactRules.Decide(floor, VolcanoPoolRules.SurfaceY(floor, 0f), true, false).ReturnToLand, "引いている間は触れない");
        }

        [Test]
        public void FurnaceNotice_HasSubtitle()
        {
            NoticeSubtitles.Split("炉の火が灯った\n第1層の溶岩が引いた", out var head, out var detail);
            Assert.AreEqual("FURNACE KINDLED", NoticeSubtitles.For(head, detail));
        }
    }
}

using NUnit.Framework;
using TinkerTinker.WingShield;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 熾火の翼盾の計算（状態 → 板の広がり・膜の明るさ）。Docs/Notes/WingShield.md の受け入れ条件と数値の表を確かめる。
    /// 揺れ（構えの sin）が混ざると値がぶれるので、揺れを 0 にした設定で測る。
    /// </summary>
    public sealed class WingShieldTests
    {
        const float Dt = 1f / 120f;

        static WingShieldModel NewModel()
        {
            var s = new WingShieldSettings { IdleSwayDeg = 0f };
            return new WingShieldModel(s);
        }

        static void Run(WingShieldModel m, float seconds, bool guarding)
        {
            for (float t = 0f; t < seconds - 1e-5f; t += Dt) m.Tick(Dt, guarding);
        }

        [Test]
        public void OpenTimeIsShorterThanParryWindow()
        {
            // 受け入れ条件：開き切るまで（0.08 秒）がパリィの受付（0.15 秒）より短い。
            var s = new WingShieldSettings();
            Assert.Less(s.OpenSeconds, 0.15f);
        }

        [Test]
        public void StartsFoldedWithoutMembrane()
        {
            var m = NewModel();
            m.Tick(Dt, false);
            Assert.AreEqual(m.Settings.FoldedSpreadDeg, m.SpreadDeg, 0.01f);
            Assert.AreEqual(0f, m.MembraneIntensity, 0.0001f);
        }

        [Test]
        public void OpensFullyWithinOpenSeconds()
        {
            var m = NewModel();
            Run(m, m.Settings.OpenSeconds + Dt, true);
            Assert.AreEqual(1f, m.Openness, 0.0001f);
            // 開き切った直後は行き過ぎ（ばね）で開いた広がり以上。
            Assert.GreaterOrEqual(m.SpreadDeg, m.Settings.OpenSpreadDeg - 0.01f);
        }

        [Test]
        public void OvershootSettlesBackToOpenSpread()
        {
            var m = NewModel();
            float peak = 0f;
            for (float t = 0f; t < 0.4f; t += Dt) { m.Tick(Dt, true); if (m.SpreadDeg > peak) peak = m.SpreadDeg; }
            Assert.Greater(peak, m.Settings.OpenSpreadDeg + m.Settings.OpenOvershootDeg * 0.8f);
            Assert.AreEqual(m.Settings.OpenSpreadDeg, m.SpreadDeg, 0.01f);
            Assert.AreEqual(m.Settings.MembraneIdleIntensity, m.MembraneIntensity, 0.001f);
        }

        [Test]
        public void FoldsWithinFoldSecondsAndMembraneFadesFirst()
        {
            var m = NewModel();
            Run(m, 0.5f, true);
            // 畳む途中：膜（開き具合の 2 乗）は板の開き（ゆるみ後の割合）より先に薄くなる。
            Run(m, m.Settings.FoldSeconds * 0.5f, false);
            float spreadRatio = (m.SpreadDeg - m.Settings.FoldedSpreadDeg) / (m.Settings.OpenSpreadDeg - m.Settings.FoldedSpreadDeg);
            Assert.Less(m.MembraneIntensity / m.Settings.MembraneIdleIntensity, spreadRatio);
            Run(m, m.Settings.FoldSeconds * 0.5f + Dt, false);
            Assert.AreEqual(m.Settings.FoldedSpreadDeg, m.SpreadDeg, 0.01f);
            Assert.AreEqual(0f, m.MembraneIntensity, 0.0001f);
        }

        [Test]
        public void BlockPushesAndBrightensThenRecovers()
        {
            var m = NewModel();
            Run(m, 0.5f, true);
            m.NotifyBlocked();
            m.Tick(Dt, true);
            Assert.Less(m.SpreadDeg, m.Settings.OpenSpreadDeg - m.Settings.BlockPushDeg * 0.9f);
            Assert.Greater(m.MembraneIntensity, m.Settings.MembraneBlockIntensity * 0.9f);
            Assert.Greater(m.MembraneRipple, 0.9f);
            Run(m, m.Settings.BlockRecoverSeconds, true);
            Assert.AreEqual(m.Settings.OpenSpreadDeg, m.SpreadDeg, 0.01f);
            Assert.AreEqual(m.Settings.MembraneIdleIntensity, m.MembraneIntensity, 0.001f);
        }

        [Test]
        public void ParryFlashesWiderAndBrighterThanBlock()
        {
            var m = NewModel();
            Run(m, 0.5f, true);
            m.NotifyParried();
            float peakSpread = 0f, peakIntensity = 0f;
            for (float t = 0f; t < 0.1f; t += Dt)
            {
                m.Tick(Dt, true);
                if (m.SpreadDeg > peakSpread) peakSpread = m.SpreadDeg;
                if (m.MembraneIntensity > peakIntensity) peakIntensity = m.MembraneIntensity;
            }
            Assert.Greater(peakSpread, m.Settings.OpenSpreadDeg + m.Settings.ParryExtraSpreadDeg * 0.9f);
            Assert.Greater(peakIntensity, m.Settings.MembraneParryIntensity * 0.9f);
            Assert.Greater(m.Settings.MembraneParryIntensity, m.Settings.MembraneBlockIntensity); // 受け止めとはっきり違う
        }

        [Test]
        public void ParryKeepsWingsOpenEvenIfGuardReleased()
        {
            // 弾くモーション中にガードの入力が離れても、閃きの間は開いたまま。
            var m = NewModel();
            Run(m, 0.5f, true);
            m.NotifyParried();
            Run(m, 0.2f, false);
            Assert.AreEqual(1f, m.Openness, 0.0001f);
            Run(m, 0.6f, false);
            Assert.AreEqual(0f, m.Openness, 0.0001f);
        }

        [Test]
        public void BladeAnglesMatchSpec()
        {
            // 仕様：開いた広がり 110 度で板の角度は -55／-18／18／55。
            var m = NewModel();
            Run(m, 0.5f, true);
            Assert.AreEqual(-55f, m.BladeAngleDeg(0), 0.05f);
            Assert.AreEqual(-18f, m.BladeAngleDeg(1), 0.05f);
            Assert.AreEqual(18f, m.BladeAngleDeg(2), 0.05f);
            Assert.AreEqual(55f, m.BladeAngleDeg(3), 0.05f);
        }

        [Test]
        public void GrowsToOpenScaleOnlyWhenOpen()
        {
            // 2026-12-09 ユーザー「展開時を大きく」：畳んだ時は今の大きさ（1 倍）、開き切ると OpenScale 倍、畳むと戻る。
            var m = NewModel();
            m.Tick(Dt, false);
            Assert.AreEqual(1f, m.BladeScale, 0.0001f);
            Run(m, 0.4f, true);
            Assert.AreEqual(m.Settings.OpenScale, m.BladeScale, 0.001f);
            Run(m, 0.5f, false);
            Assert.AreEqual(1f, m.BladeScale, 0.0001f);
        }

        [Test]
        public void ParryGrowsBeyondOpenScaleAndBlockDoesNotShrink()
        {
            var m = NewModel();
            Run(m, 0.4f, true);
            m.NotifyBlocked();
            m.Tick(Dt, true);
            Assert.AreEqual(m.Settings.OpenScale, m.BladeScale, 0.001f);
            Run(m, 0.3f, true);
            m.NotifyParried();
            float peak = 0f;
            for (float t = 0f; t < 0.2f; t += Dt) { m.Tick(Dt, true); if (m.BladeScale > peak) peak = m.BladeScale; }
            Assert.Greater(peak, m.Settings.OpenScale + m.Settings.ParryExtraScale * 0.8f);
        }
    }
}

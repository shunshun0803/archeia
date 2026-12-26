using NUnit.Framework;
using TinkerTinker.Tide;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>潮と水門（第 2 章）：水門ごとの水位・両方で海が引く・深みの判定・保存の鍵・浅瀬の減速・雑魚の難しさ。</summary>
    public sealed class TideTests
    {
        static TideModel Make()
        {
            var s = TideSettings.Default;
            s.Basin = new TideRegion(70f, -35f, 90f, -5f);
            s.Canal = new TideRegion(-92f, 13f, -66f, 21f);
            var t = new TideModel();
            t.Initialize(s);
            return t;
        }

        static void Settle(TideModel t)
        {
            for (int i = 0; i < 400; i++) t.Tick(0.05f);
        }

        [Test]
        public void Sluices_DrainTheirOwnRegion()
        {
            var t = Make();
            Assert.AreEqual(t.Settings.SeaHigh, t.SeaLevel);
            t.Toggle(Sluice.East);
            Settle(t);
            Assert.AreEqual(t.Settings.BasinLow, t.BasinLevel, 1e-4f, "東の水門で船渠の水が抜ける");
            Assert.AreEqual(t.Settings.CanalHigh, t.CanalLevel, 1e-4f, "運河はそのまま");
            Assert.AreEqual(t.Settings.SeaHigh, t.SeaLevel, 1e-4f, "片方だけでは海は引かない");
            Assert.IsFalse(t.BreakwaterExposed);
        }

        [Test]
        public void BothSluices_LowerTheSea_AndCanBeUndone()
        {
            var t = Make();
            t.Toggle(Sluice.East);
            t.Toggle(Sluice.West);
            Settle(t);
            Assert.AreEqual(t.Settings.SeaLow, t.SeaLevel, 1e-4f, "両方開けると潮が引く");
            Assert.IsTrue(t.BreakwaterExposed);
            t.Toggle(Sluice.West);
            Settle(t);
            Assert.AreEqual(t.Settings.SeaHigh, t.SeaLevel, 1e-4f, "閉じれば戻る（詰まない）");
            Assert.AreEqual(t.Settings.CanalHigh, t.CanalLevel, 1e-4f);
        }

        [Test]
        public void Levels_MoveGradually_AndRestoreInstantly()
        {
            var t = Make();
            t.Toggle(Sluice.East);
            t.Tick(0.1f);
            Assert.Greater(t.BasinLevel, t.Settings.BasinLow, "すぐには引かない（水が抜けていく様子を見せる）");
            var u = Make();
            u.SetOpen(Sluice.West, true, instant: true);
            Assert.AreEqual(u.Settings.CanalLow, u.CanalLevel, 1e-4f, "保存から戻す時はすぐ合わせる");
        }

        [Test]
        public void DeepWater_UsesRegionLevel()
        {
            var t = Make();
            var inCanal = new Vector3(-80f, 0f, 17f);
            var atSea = new Vector3(0f, 0f, 0f);
            Assert.IsTrue(t.IsTooDeep(inCanal, -3.6f), "運河の底（水位 1.6）は深み");
            Assert.IsFalse(t.IsTooDeep(atSea, -0.4f), "市場の浅瀬（0.4m）は歩ける");
            Assert.IsTrue(t.IsTooDeep(atSea, -1.6f), "満潮の防波堤（1.6m）は深み");
            t.SetOpen(Sluice.East, true, true);
            t.SetOpen(Sluice.West, true, true);
            Assert.IsFalse(t.IsTooDeep(atSea, -1.6f), "潮が引けば防波堤を歩ける");
            Assert.IsFalse(t.IsTooDeep(inCanal, -3.6f), "運河の水を抜けば底を歩ける");
        }

        [Test]
        public void SwitchKey_IsPerRegionAndSide()
        {
            Assert.AreEqual("ch2:sluice:east", TidePresenter.SwitchKey("ch2", Sluice.East));
            Assert.AreEqual("ch2:sluice:west", TidePresenter.SwitchKey("ch2", Sluice.West));
        }

        [Test]
        public void Shallows_SlowMovement_UntilTheTideRecedes()
        {
            var t = Make();
            Vector3 market = new Vector3(0f, 0f, -38f);
            Assert.AreEqual(1f, t.SpeedScaleAt(market, 0.5f), 1e-4f, "水より上は等速");
            Assert.AreEqual(t.Settings.WadeSpeedScale, t.SpeedScaleAt(market, -0.4f), 1e-4f, "膝下の浅瀬（市場の床）で 0.85 倍");
            float edge = t.SpeedScaleAt(market, -0.15f);
            Assert.That(edge, Is.GreaterThan(t.Settings.WadeSpeedScale).And.LessThan(1f), "水際はなめらかに遅くなる");
            t.Toggle(Sluice.East);
            t.Toggle(Sluice.West);
            Settle(t);
            Assert.AreEqual(1f, t.SpeedScaleAt(market, -0.4f), 1e-4f, "潮が引いて市場が乾けば元の速さ");
        }

        [Test]
        public void Shallows_OldSettingsWithZeroes_UseDefaults()
        {
            var s = TideSettings.Default;
            s.WadeDepth = 0f;
            s.WadeSpeedScale = 0f;
            var t = new TideModel();
            Assert.AreEqual(1f, t.SpeedScaleAt(Vector3.zero, -1f), 1e-4f, "潮の無い場面は等速");
            t.Initialize(s);
            Assert.AreEqual(0.85f, t.SpeedScaleAt(Vector3.zero, -0.4f), 1e-4f, "後から足した設定が 0 でも既定値");
        }

        [Test]
        public void GruntSettings_Harder_ScalesHpPoiseDamageAndRecovery()
        {
            // 2026-11-16：隊長は体幹を廃止したので、体幹の倍率は体幹を持つ重装兵で確かめる。
            var c = TinkerTinker.Grunt.GruntSettings.Heavy;
            var h = c.Harder(1.3f, 1.3f, 0.85f);
            Assert.AreEqual(c.MaxHp * 1.3f, h.MaxHp, 1e-3f);
            Assert.AreEqual(c.Poise * 1.3f, h.Poise, 1e-3f);
            Assert.AreEqual(c.Damage * 1.2f, h.Damage, 1e-3f, "攻撃力の倍率は上限 1.2");
            Assert.AreEqual(c.RecoverySeconds * 0.85f, h.RecoverySeconds, 1e-3f);
            Assert.AreEqual(c.GuardHalfAngle, h.GuardHalfAngle, "種類の性格はそのまま");
        }

        [Test]
        public void NearestLandPoint_PicksClosestDryPoint_SkippingSubmergedOnes()
        {
            var t = Make();
            var points = new System.Collections.Generic.List<Vector3>
            {
                new Vector3(0f, -1.6f, 20f),   // 防波堤（満潮では沈んでいる）
                new Vector3(0f, -0.4f, -38f),  // 市場（膝下＝入れる）
                new Vector3(0f, 6f, -116f),    // 岬
            };
            Vector3 swimmer = new Vector3(3f, -5f, 15f); // 防波堤のそばの深い海
            Assert.AreEqual(1, t.NearestLandPoint(swimmer, points), "沈んでいる防波堤は選ばず、次に近い市場へ");
            t.Toggle(Sluice.East);
            t.Toggle(Sluice.West);
            for (int i = 0; i < 400; i++) t.Tick(0.05f);
            Assert.AreEqual(0, t.NearestLandPoint(swimmer, points), "潮が引けば防波堤の上へ");
            Assert.AreEqual(-1, t.NearestLandPoint(swimmer, new System.Collections.Generic.List<Vector3>()), "点が無ければ -1");
        }
    }
}

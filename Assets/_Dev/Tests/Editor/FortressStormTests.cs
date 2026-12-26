using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Fortress;
using UnityEngine;

namespace TinkerTinker.Tests
{
    /// <summary>第 5 章②の純粋ロジック（嵐の目・落雷の的・充電・呼び針・電線・昇降機・大砲）。</summary>
    public class FortressStormTests
    {
        static readonly Vector3[] Rods =
        {
            new Vector3(98f, 42f, -1f), new Vector3(92f, 17f, -50f), new Vector3(-22f, 34f, -1f), new Vector3(-64f, 27f, -38f),
            new Vector3(-34f, 19f, -86f), new Vector3(10f, 19f, -112f), new Vector3(14f, 25f, -150f),
        };

        [Test]
        public void Eye_MovesAndStaysInOrbit()
        {
            var c = Vector2.zero;
            Vector2 a = StormEyeModel.EyePosition(0f, c), b = StormEyeModel.EyePosition(30f, c);
            Assert.Greater(Vector2.Distance(a, b), 20f, "目は動く");
            for (float t = 0f; t < 1200f; t += 5f)
            {
                float r = StormEyeModel.EyePosition(t, c).magnitude;
                Assert.GreaterOrEqual(r, StormEyeModel.BaseRadius - StormEyeModel.RadiusSwing - 0.01f);
                Assert.LessOrEqual(r, StormEyeModel.BaseRadius + StormEyeModel.RadiusSwing + 0.01f);
            }
        }

        [Test]
        public void Eye_ReachesEveryRodOften_EnoughToBeFair()
        {
            // 10 分のあいだ、どの避雷針も目の範囲に入る時間が 5% 以上ある（中央の内郭の塔も）。
            foreach (var rod in Rods)
            {
                int inZone = 0, n = 0;
                for (float t = 0f; t < 600f; t += 1f, n++)
                    if (StormEyeModel.InZone(StormEyeModel.EyePosition(t, Vector2.zero), rod)) inZone++;
                Assert.GreaterOrEqual(inZone / (float)n, 0.05f, $"塔 {rod} が範囲に入る時間が少なすぎる");
            }
        }

        [Test]
        public void Interval_CoreIsFasterThanEdge_AndNoneOutside()
        {
            Assert.That(StormEyeModel.NextInterval(0f, 0f), Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(StormEyeModel.NextInterval(0f, 1f), Is.EqualTo(2.8f).Within(0.001f));
            Assert.That(StormEyeModel.NextInterval(StormEyeModel.ZoneRadius, 0f), Is.EqualTo(5f).Within(0.001f));
            Assert.Greater(StormEyeModel.NextInterval(StormEyeModel.ZoneRadius, 1f), StormEyeModel.NextInterval(0f, 1f));
            Assert.IsTrue(float.IsPositiveInfinity(StormEyeModel.NextInterval(StormEyeModel.ZoneRadius + 1f, 0.5f)));
            // 目の中心の平均はおよそ 2 秒に 1 回。
            float avg = (StormEyeModel.CoreMin + StormEyeModel.CoreMax) * 0.5f;
            Assert.That(avg, Is.InRange(1.8f, 2.6f));
        }

        [Test]
        public void Intensity_FullAtCore_ZeroFar()
        {
            Assert.That(StormEyeModel.Intensity(Vector2.zero, Vector3.zero), Is.EqualTo(1f).Within(0.001f));
            Assert.That(StormEyeModel.Intensity(Vector2.zero, new Vector3(500f, 0f, 0f)), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void Targeting_PrefersRodsInZone()
        {
            var rng = new System.Random(1);
            var eye = new Vector2(92f, -50f); // 船渠の塔の真上
            int rod = 0, total = 400;
            for (int i = 0; i < total; i++)
            {
                var t = StrikeTargeting.Choose(eye, Rods, new List<Vector3>(), new Vector3(-200f, 0f, 0f), false, false, Vector3.zero, rng);
                if (t.Kind == StrikeKind.Rod) rod++;
                Assert.AreNotEqual(StrikeKind.Player, t.Kind);
            }
            Assert.Greater(rod, total * 0.9f, "範囲に避雷針があれば、ほぼ避雷針に落ちる");
        }

        [Test]
        public void Targeting_NeverHitsPlayerWhenCovered()
        {
            var rng = new System.Random(2);
            var eye = new Vector2(0f, 0f);
            var player = new Vector3(0f, 5f, 0f); // 目の真下
            for (int i = 0; i < 2000; i++)
            {
                var t = StrikeTargeting.Choose(eye, new List<Vector3>(), new List<Vector3>(), player, false, false, Vector3.zero, rng);
                Assert.AreNotEqual(StrikeKind.Player, t.Kind, "屋根の下のプレイヤーは狙わない");
            }
        }

        [Test]
        public void Targeting_ExposedPlayerCanBeHit_WhenNothingElse()
        {
            var rng = new System.Random(3);
            var eye = Vector2.zero;
            int hit = 0;
            for (int i = 0; i < 400; i++)
            {
                var t = StrikeTargeting.Choose(eye, new List<Vector3>(), new List<Vector3>(), new Vector3(5f, 0f, 5f), true, false, Vector3.zero, rng);
                if (t.Kind == StrikeKind.Player) hit++;
            }
            Assert.Greater(hit, 250);
        }

        [Test]
        public void Targeting_PlayerOutsideZoneIsSafe()
        {
            var rng = new System.Random(4);
            for (int i = 0; i < 500; i++)
            {
                var t = StrikeTargeting.Choose(Vector2.zero, new List<Vector3>(), new List<Vector3>(), new Vector3(300f, 0f, 0f), true, false, Vector3.zero, rng);
                Assert.AreNotEqual(StrikeKind.Player, t.Kind);
            }
        }

        [Test]
        public void Targeting_LureRedirectsNearbyStrikes()
        {
            var rng = new System.Random(5);
            var lure = new Vector3(-44f, 13f, 34f);
            var eye = new Vector2(-44f, 34f);
            int lured = 0;
            for (int i = 0; i < 100; i++)
            {
                var t = StrikeTargeting.Choose(eye, new List<Vector3>(), new List<Vector3>(), new Vector3(300f, 0f, 0f), false, true, lure, rng);
                if (t.Kind == StrikeKind.Lure) { lured++; Assert.AreEqual(lure, t.Position); }
            }
            Assert.Greater(lured, 90);
            // 呼び針が立っていなければ誘われない
            var none = StrikeTargeting.Choose(eye, new List<Vector3>(), new List<Vector3>(), new Vector3(300f, 0f, 0f), false, false, lure, rng);
            Assert.AreNotEqual(StrikeKind.Lure, none.Kind);
        }

        [Test]
        public void RodCharge_LastsFortySeconds()
        {
            var s = new RodChargeState();
            Assert.IsFalse(s.IsCharged(0f));
            s.Strike(10f);
            Assert.IsTrue(s.IsCharged(10f));
            Assert.IsTrue(s.IsCharged(49.9f));
            Assert.IsFalse(s.IsCharged(50.1f));
            Assert.That(s.Glow(30f), Is.EqualTo(1f).Within(0.001f));
            Assert.Less(s.Glow(49f), 0.3f);
            s.Strike(45f); // 当て直すと伸びる
            Assert.IsTrue(s.IsCharged(80f));
        }

        [Test]
        public void Lure_ActiveTwentySeconds_AndPullsEye()
        {
            var l = new LureState();
            Assert.IsFalse(l.IsActive(0f));
            l.Activate(100f);
            Assert.IsTrue(l.IsActive(100f));
            Assert.IsTrue(l.IsActive(119.9f));
            Assert.IsFalse(l.IsActive(120.1f));
            Assert.That(l.EyePull(100f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(l.EyePull(110f), Is.EqualTo(LureState.MaxPull).Within(0.001f));
            Assert.Greater(l.EyePull(122f), 0f);
            Assert.That(l.EyePull(126f), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void Cable_SpeedEasesInAndDurationMatchesDistance()
        {
            Assert.That(CableMath.SpeedAt(0f), Is.EqualTo(5f).Within(0.001f));
            Assert.That(CableMath.SpeedAt(0.5f), Is.EqualTo(10.5f).Within(0.001f));
            Assert.That(CableMath.SpeedAt(5f), Is.EqualTo(16f).Within(0.001f));
            foreach (float len in new[] { 5f, 10f, 40f, 58f })
            {
                float t = CableMath.DurationFor(len);
                Assert.That(CableMath.DistanceAt(t), Is.EqualTo(len).Within(0.05f), $"長さ {len}m");
            }
            float prev = 0f;
            for (float t = 0f; t < 6f; t += 0.1f)
            {
                float d = CableMath.DistanceAt(t);
                Assert.GreaterOrEqual(d, prev);
                prev = d;
            }
            Assert.IsTrue(CableMath.IsUsable(true, false));
            Assert.IsTrue(CableMath.IsUsable(false, true));
            Assert.IsFalse(CableMath.IsUsable(false, false));
        }

        [Test]
        public void Cable_PointOnHasSagInTheMiddleOnly()
        {
            var a = new Vector3(0f, 10f, 0f); var b = new Vector3(40f, 4f, 0f);
            Assert.AreEqual(a, CableMath.PointOn(a, b, 0f, 1.5f));
            Assert.That(CableMath.PointOn(a, b, 1f, 1.5f).y, Is.EqualTo(4f).Within(0.001f));
            Assert.That(CableMath.PointOn(a, b, 0.5f, 1.5f).y, Is.EqualTo(7f - 1.5f).Within(0.001f));
        }

        [Test]
        public void Lift_RidesBothWays_AndOnlyWhenPowered()
        {
            Assert.IsFalse(LiftModel.CanOperate(false, false));
            Assert.IsTrue(LiftModel.CanOperate(true, false));
            Assert.IsTrue(LiftModel.CanOperate(false, true));
            var lift = new LiftModel(12f);
            Assert.IsTrue(lift.AtBottom);
            Assert.IsTrue(lift.SendOpposite());
            Assert.IsFalse(lift.Send(0), "動いている間は受けない");
            for (int i = 0; i < 400 && lift.Moving; i++) lift.Tick(0.02f);
            Assert.IsTrue(lift.AtTop);
            Assert.IsFalse(lift.Send(1), "もう上にいる");
            Assert.IsTrue(lift.SendOpposite());
            for (int i = 0; i < 400 && lift.Moving; i++) lift.Tick(0.02f);
            Assert.IsTrue(lift.AtBottom);
            // 12m を 4.5m/s ＝約 2.7 秒
            var l2 = new LiftModel(12f); l2.SendOpposite();
            float t = 0f; while (l2.Moving) { l2.Tick(0.05f); t += 0.05f; }
            Assert.That(t, Is.EqualTo(12f / LiftModel.Speed).Within(0.15f));
        }

        // ---- 今やること（2026-11-27：ルールは「横の避雷針で雷を呼ぶ」1 つ）。
        [Test]
        public void Objective_FollowsGateThenCampsThenKeepGateThenAltar()
        {
            Assert.AreEqual(FortressStep.PierGate, FortressObjective.Decide(false, 3, 0, false, false), "最初は桟橋の門");
            Assert.AreEqual(FortressStep.Camps, FortressObjective.Decide(true, 3, 1, false, false), "門が開いたら拠点の制圧");
            Assert.AreEqual(FortressStep.KeepGate, FortressObjective.Decide(true, 3, 3, false, false), "全部制圧したら内郭の南門");
            Assert.AreEqual(FortressStep.Altar, FortressObjective.Decide(true, 3, 3, true, false), "南門が開いたら祭壇");
            Assert.AreEqual(FortressStep.None, FortressObjective.Decide(true, 3, 3, true, true), "祭壇まで来たら案内しない");
            Assert.AreEqual(FortressStep.None, FortressObjective.Decide(false, 3, 0, false, true), "祭壇では門の案内も出さない");
        }

        [Test]
        public void Objective_TextsAreShortAndTeachTheOneRule()
        {
            string gate = FortressObjective.Text(FortressStep.PierGate, 3, 0);
            StringAssert.Contains("南門", gate);
            StringAssert.Contains("雷を呼ぶ", gate);
            StringAssert.Contains("↑ / G", gate);
            StringAssert.Contains("雷を呼ぶ", FortressObjective.Text(FortressStep.KeepGate, 3, 3));
            StringAssert.Contains("1 / 3", FortressObjective.Text(FortressStep.Camps, 3, 1).Replace("（", "").Replace("）", ""));
            Assert.IsNull(FortressObjective.Text(FortressStep.None, 3, 3));
            foreach (FortressStep st in System.Enum.GetValues(typeof(FortressStep)))
            {
                string t = FortressObjective.Text(st, 3, 1);
                if (t != null) Assert.LessOrEqual(t.Length, 40, "1 行に収まる長さ：" + t);
            }
        }

        [Test]
        public void CallKeys_AreDistinctPerDevice()
        {
            var keys = new HashSet<string>
            {
                FortressPower.KeyPierGate, FortressPower.KeyGate, FortressPower.KeyLiftPowered, FortressPower.KeyWall, FortressPower.KeyVault,
            };
            Assert.AreEqual(5, keys.Count);
        }

        [Test]
        public void SafeSpot_ProtectsNearBonfireAndGateOnly()
        {
            var spots = new List<Vector3> { new Vector3(0f, 2f, 154f), new Vector3(-72f, 8f, -42f) };
            Assert.IsTrue(StrikeTargeting.InSafeSpot(new Vector3(0f, 20f, 160f), spots));   // 高さは見ない
            Assert.IsTrue(StrikeTargeting.InSafeSpot(new Vector3(-70f, 8f, -40f), spots));
            Assert.IsFalse(StrikeTargeting.InSafeSpot(new Vector3(0f, 2f, 175f), spots));   // 祭壇の中は対象外
            Assert.IsFalse(StrikeTargeting.InSafeSpot(Vector3.zero, null));
        }
    }
}

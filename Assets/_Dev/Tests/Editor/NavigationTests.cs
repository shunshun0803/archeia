using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Grunt;
using TinkerTinker.Navigation;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>道しるべ（次の目標の選び方・画面の端の矢印・地図の座標）の単体テスト。</summary>
    public class NavigationTests
    {
        static readonly Vector3[] Bases = { new Vector3(-16f, 0f, -12f), new Vector3(17f, 0f, -2f), new Vector3(-10f, 0f, 17f) };

        static List<BaseCampStatus> Status(params BaseCampState[] states)
        {
            var list = new List<BaseCampStatus>();
            for (int i = 0; i < states.Length; i++) list.Add(new BaseCampStatus("拠点" + i, states[i], 3));
            return list;
        }

        static List<NavTarget> Build(NavSituation s, List<BaseCampStatus> status)
        {
            var results = new List<NavTarget>();
            NavObjectives.Build(s, Bases, status, new[] { Vector3.zero }, new[] { true }, results);
            return results;
        }

        static int Arrows(List<NavTarget> t, NavKind? kind = null)
        {
            int n = 0;
            foreach (var x in t) if (x.Arrow && (kind == null || x.Kind == kind)) n++;
            return n;
        }

        [Test]
        public void Tutorial_ShowsNoArrows()
        {
            var t = Build(new NavSituation { TutorialRunning = true, HasGate = true }, Status(BaseCampState.Hostile, BaseCampState.Hostile, BaseCampState.Hostile));
            Assert.AreEqual(0, Arrows(t), "チュートリアル中は目の前の指示に集中");
            Assert.AreEqual(1 + 3 + 1, t.Count, "地図には灯火台・拠点・門を出す");
        }

        [Test]
        public void AfterTutorial_PointsToPlain()
        {
            var t = Build(new NavSituation { HasGate = true, HasPlain = true }, Status(BaseCampState.Hostile, BaseCampState.Hostile, BaseCampState.Hostile));
            Assert.AreEqual(1, Arrows(t));
            Assert.AreEqual(1, Arrows(t, NavKind.Plain));
            t = Build(new NavSituation { HasGate = true }, Status(BaseCampState.Hostile, BaseCampState.Hostile, BaseCampState.Hostile));
            Assert.AreEqual(0, Arrows(t), "平原の無いシーン（祠）では指さない");
        }

        [Test]
        public void InPlain_PointsToUncapturedBasesWithCommanderHighlighted()
        {
            var t = Build(new NavSituation { PlainEngaged = true, HasGate = true },
                Status(BaseCampState.Captured, BaseCampState.CommanderOut, BaseCampState.Hostile));
            Assert.AreEqual(2, Arrows(t), "制圧した拠点は矢印なし");
            Assert.AreEqual(1, Arrows(t, NavKind.BaseCommander));
            Assert.IsTrue(t.Exists(x => x.Kind == NavKind.BaseCaptured && !x.Arrow), "制圧した拠点は地図だけ");
            Assert.IsTrue(t.Exists(x => x.Kind == NavKind.BossGateLocked && !x.Arrow), "閉じた門は地図だけ");
        }

        [Test]
        public void General_TakesOverArrows_ThenGateWhenUnlocked()
        {
            var t = Build(new NavSituation { PlainEngaged = true, GeneralActive = true, HasGate = true },
                Status(BaseCampState.Captured, BaseCampState.Captured, BaseCampState.Hostile));
            Assert.AreEqual(1, Arrows(t), "武将との一騎打ちの間は武将だけを指す");
            Assert.AreEqual(1, Arrows(t, NavKind.General));

            t = Build(new NavSituation { PlainEngaged = true, BossUnlocked = true, HasGate = true },
                Status(BaseCampState.Captured, BaseCampState.Captured, BaseCampState.Captured));
            Assert.AreEqual(1, Arrows(t, NavKind.BossGate), "全拠点制圧で門を指す");
            Assert.AreEqual(1, Arrows(t));
        }

        [Test]
        public void BossFight_HidesGateArrow_ButKeepsItOnMap()
        {
            var t = Build(new NavSituation { PlainEngaged = true, BossUnlocked = true, HasGate = true, BossFight = true },
                Status(BaseCampState.Captured, BaseCampState.Captured, BaseCampState.Captured));
            Assert.AreEqual(0, Arrows(t), "ボスが現れたら門はもう指さない");
            Assert.IsTrue(t.Exists(x => x.Kind == NavKind.BossGate), "地図には門を残す");
        }

        [Test]
        public void ScreenEdge_ClampsOffscreenAndFlipsBehind()
        {
            var size = new Vector2(1920f, 1080f);
            Assert.IsTrue(ScreenEdge.Place(new Vector3(960f, 540f, 10f), size, 70f, out var p, out _));
            Assert.AreEqual(new Vector2(960f, 540f), p);

            Assert.IsFalse(ScreenEdge.Place(new Vector3(5000f, 540f, 10f), size, 70f, out p, out float angle), "右の画面外");
            Assert.AreEqual(1920f - 70f, p.x, 0.01f);
            Assert.AreEqual(0f, angle, 0.01f, "右を指す");

            // カメラの後ろで画面の右に写った点は、反転して左を指す（真後ろ寄りの左にある）。
            Assert.IsFalse(ScreenEdge.Place(new Vector3(1200f, 540f, -5f), size, 70f, out p, out angle));
            Assert.AreEqual(70f, p.x, 0.01f);
            Assert.AreEqual(180f, Mathf.Abs(angle), 0.01f);
        }

        [Test]
        public void MapProjection_NorthUp()
        {
            Vector2 p = MapProjection.ToMap(new Vector3(10f, 5f, 20f), new Vector2(0f, 10f), 50f, 100f);
            Assert.AreEqual(new Vector2(20f, 20f), p, "x→右、z→上、2px/m");
            Assert.AreEqual(new Vector2(94f, -94f), MapProjection.ClampToMap(new Vector2(500f, -500f), 100f, 6f));
            Assert.AreEqual(-90f, MapProjection.HeadingToUiRotation(Vector3.right), 0.01f, "東向き＝時計回りに 90°");
        }

        [Test]
        public void MapReveal_ShowsOnlyExploredAreasAndNearbyPaths()
        {
            var areas = new[] { new Vector4(0f, 0f, 10f), new Vector4(100f, 0f, 10f) };
            var segs = new[] { new Vector4(10f, 0f, 30f, 0f), new Vector4(70f, 0f, 90f, 0f) };
            var r = new MapReveal(areas, segs);
            Assert.IsFalse(r.AreaShown[0], "最初は何も見えない");
            var na = new List<int>();
            var ns = new List<int>();
            Assert.IsTrue(r.Explore(new Vector3(0f, 0f, 0f), na, ns));
            Assert.IsTrue(r.AreaShown[0], "入ったエリアは見える");
            Assert.IsFalse(r.AreaShown[1], "行っていないエリアは見えない");
            Assert.IsTrue(r.SegmentShown[0], "近くの道は見える");
            Assert.IsFalse(r.SegmentShown[1], "遠くの道は見えない");
            CollectionAssert.AreEqual(new[] { 0 }, na);
            Assert.IsFalse(r.Explore(new Vector3(0f, 0f, 0f), null, null), "同じ所では増えない");
        }

        [Test]
        public void MapReveal_MarkersNeedDiscovery()
        {
            var r = new MapReveal(new[] { new Vector4(0f, 0f, 10f) }, null);
            r.Explore(Vector3.zero, null, null);
            Assert.IsTrue(r.IsMarkerKnown(new Vector3(5f, 0f, 0f), Vector3.zero, out bool n1), "見えたエリアの中の目印は分かる");
            Assert.IsTrue(n1);
            Assert.IsFalse(r.IsMarkerKnown(new Vector3(200f, 0f, 0f), Vector3.zero, out _), "遠くて行っていない所の目印は出さない");
            Assert.IsTrue(r.IsMarkerKnown(new Vector3(200f, 0f, 0f), new Vector3(190f, 0f, 0f), out _), "近くまで行けば分かる");
            Assert.IsTrue(r.IsMarkerKnown(new Vector3(200f, 0f, 0f), Vector3.zero, out bool n2), "一度分かれば遠くからでも出る");
            Assert.IsFalse(n2);
            Assert.IsTrue(r.IsMarkerKnown(new Vector3(300f, 0f, 0f), new Vector3(295f, 0f, 0f), out _, remember: false));
            Assert.IsFalse(r.IsMarkerKnown(new Vector3(300f, 0f, 0f), Vector3.zero, out _, remember: false), "動く目印は覚えない");
        }
    }
}

using NUnit.Framework;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using TinkerTinker.Navigation;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>2026-11-15 試遊2：復活先の選択・平原の雑魚の上限・次の拠点・雑魚の体勢倍率の単体テスト。</summary>
    public class PlaytestRound2Tests
    {
        [Test]
        public void RespawnChoices_ListsOnlyLitHearths_LastRestedFirst()
        {
            var m = new GameFlowModel();
            m.Begin(4);
            m.Light(0);
            m.Light(2);          // 最後に灯した＝復活地点
            Assert.AreEqual(new[] { 2, 0 }, m.RespawnChoices());
            Assert.IsFalse(m.ChooseRespawn(3), "灯っていない灯火台は選べない");
            Assert.AreEqual(2, m.Checkpoint);
            Assert.IsTrue(m.ChooseRespawn(0));
            Assert.AreEqual(0, m.Checkpoint);
            Assert.AreEqual(new[] { 0, 2 }, m.RespawnChoices());
        }

        [Test]
        public void RespawnChoices_SingleHearth_HasOneEntry()
        {
            var m = new GameFlowModel();
            m.Begin(3);
            m.Light(0);
            Assert.AreEqual(1, m.RespawnChoices().Length);
        }

        [Test]
        public void FieldCap_ShrinksWithCapturedCamps()
        {
            Assert.AreEqual(14, GruntHordePresenter.FieldCap(14, 0, 3));
            Assert.AreEqual(9, GruntHordePresenter.FieldCap(14, 1, 3));
            Assert.AreEqual(4, GruntHordePresenter.FieldCap(14, 2, 3));
            Assert.AreEqual(0, GruntHordePresenter.FieldCap(14, 3, 3));
            Assert.AreEqual(14, GruntHordePresenter.FieldCap(14, 0, 0), "拠点が無いシーンはそのまま");
        }

        [Test]
        public void NextBaseIndex_IsNearestUncaptured()
        {
            var e = new EncounterModel();
            e.Begin(0, new[] { "A", "B", "C" });
            e.SetBasePosition(0, new Vector3(0, 0, 0));
            e.SetBasePosition(1, new Vector3(50, 0, 0));
            e.SetBasePosition(2, new Vector3(20, 0, 0));
            e.ReportCaptured(0, Vector3.zero);
            Assert.AreEqual(2, e.NextBaseIndex(Vector3.zero));
            e.ReportCaptured(2, new Vector3(20, 0, 0));
            Assert.AreEqual(1, e.NextBaseIndex(new Vector3(20, 0, 0)));
            e.ReportCaptured(1, new Vector3(50, 0, 0));
            Assert.AreEqual(-1, e.NextBaseIndex(Vector3.zero));
            e.Dispose();
        }

        [Test]
        public void NavObjectives_HighlightsNearestUncapturedBase()
        {
            var e = new EncounterModel();
            e.Begin(0, new[] { "A", "B" });
            e.ReportCaptured(0, Vector3.zero);
            var s = new NavSituation { PlainEngaged = true, PlayerPosition = Vector3.zero, HasPlayerPosition = true };
            var results = new System.Collections.Generic.List<NavTarget>();
            NavObjectives.Build(s, new[] { Vector3.zero, new Vector3(30, 0, 0) }, e.Bases, new Vector3[0], new bool[0], results);
            Assert.IsTrue(results.Exists(t => t.Kind == NavKind.Base && t.Next && t.Arrow));
            e.Dispose();
        }
    }
}

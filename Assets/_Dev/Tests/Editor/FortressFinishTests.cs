using NUnit.Framework;
using TinkerTinker.Field.Editor;
using TinkerTinker.Field.Editor.Fortress;
using TinkerTinker.Story;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 第 5 章⑤（仕上げ）のデータの整合：地名の並びと位置、語りかけ、灯火台・言伝・宝箱の置き場所の決まり。
    /// シーンを開かずに、組み立ての表だけを見る（置き場所の自動探索そのものは Unity 上でしか確かめられない）。
    /// </summary>
    public class FortressFinishTests
    {
        [Test]
        public void StoryAreas_HaveNamesAndPositiveRadii_AndNoDuplicates()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var a in FortressBuilder.StoryAreas())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(a.Name));
                Assert.Greater(a.Radius, 0f, a.Name);
                Assert.IsTrue(seen.Add(a.Name), "地名の重複：" + a.Name);
            }
        }

        [Test]
        public void StoryAreas_OverlappingPairs_AreOrderedNarrowFirst()
        {
            // 最初に当たった地名が出るので、重なる所は狭い方を先に並べる（CLAUDE.md の決まり）。
            var areas = FortressBuilder.StoryAreas();
            for (int i = 0; i < areas.Length; i++)
                for (int j = i + 1; j < areas.Length; j++)
                {
                    Vector3 d = areas[i].Center - areas[j].Center; d.y = 0f;
                    bool overlap = d.magnitude < areas[i].Radius + areas[j].Radius;
                    if (overlap) Assert.LessOrEqual(areas[i].Radius, areas[j].Radius, $"{areas[i].Name} は {areas[j].Name} より先なら狭いはず");
                }
        }

        [Test]
        public void StoryAreas_CentersAreOnWalkableGround()
        {
            var net = FortressLayout.Network;
            foreach (var a in FortressBuilder.StoryAreas())
                Assert.IsTrue(net.IsWalkable(a.Center), "地名の中心が歩ける所にある：" + a.Name);
        }

        [Test]
        public void GreetingLines_TeachTheOneRule_AndEndWithTheFirstGate()
        {
            var lines = FortressBuilder.GreetingLines;
            Assert.GreaterOrEqual(lines.Length, 3);
            string all = string.Join("", lines);
            StringAssert.Contains("嵐の目", all);
            StringAssert.Contains("避雷針", all);
            StringAssert.Contains("電線", all);
            StringAssert.Contains("南門", lines[lines.Length - 1]);
            StringAssert.Contains("雷を呼", all);
        }

        [Test]
        public void Ending_PointsToChapterSix_TheVolcanoToTheSouth()
        {
            string all = string.Join("", TinkerTinker.Field.Editor.Fortress.FortressBossBuilder.EndingLines);
            StringAssert.Contains("南", all);
            StringAssert.Contains("火", all);
        }

        [Test]
        public void ExtraBonfires_AreOnLand_AndAwayFromCampsAndHints()
        {
            var net = FortressLayout.Network;
            foreach (var (name, cands, _) in FortressExtrasBuilder.ExtraBonfires)
            {
                Assert.IsNotEmpty(cands, name);
                foreach (var c in cands) Assert.IsTrue(net.IsWalkable(new Vector3(c.x, 0f, c.y)), $"{name} の候補 {c} が陸の上");
                Vector2 p = cands[0];
                foreach (var camp in FortressEncounterBuilder.Camps)
                    Assert.Greater(Vector2.Distance(p, new Vector2(camp.want.x, camp.want.z)), 16f, $"{name} は拠点 {camp.name} の襲いかかる範囲の外");
                foreach (var h in FortressMechanismBuilder.Hints)
                    Assert.GreaterOrEqual(Vector2.Distance(p, new Vector2(h.X, h.Z)), 12f, $"{name} と言伝が近すぎる（{h.X},{h.Z}）");
            }
        }

        [Test]
        public void Hints_StayAwayFromEveryBonfire()
        {
            // 言伝は灯火台から 10m 以上離す（灯火台の案内と読む案内が重ならないように）。
            foreach (var h in FortressMechanismBuilder.Hints)
            {
                foreach (var (name, pos) in FortressLayout.Bonfires)
                    Assert.GreaterOrEqual(Vector2.Distance(new Vector2(h.X, h.Z), new Vector2(pos.x, pos.z)), 10f, $"言伝（{h.X},{h.Z}）と {name}");
                foreach (var (name, cands, _) in FortressExtrasBuilder.ExtraBonfires)
                    Assert.GreaterOrEqual(Vector2.Distance(new Vector2(h.X, h.Z), cands[0]), 10f, $"言伝（{h.X},{h.Z}）と {name}");
            }
        }

        [Test]
        public void Hints_CoverTheRulesOfTheChapter()
        {
            string all = "";
            foreach (var h in FortressMechanismBuilder.Hints) all += h.Text + "\n";
            foreach (var key in new[] { "嵐の目", "避雷針", "電線", "青白い円", "雷を呼", "昇降機", "雷槍兵", "拠点", "サメ", "使徒", "灯台" })
                StringAssert.Contains(key, all, "言伝に出てこない決まり：" + key);
            foreach (var h in FortressMechanismBuilder.Hints)
                Assert.IsFalse(string.IsNullOrWhiteSpace(h.Text));
        }

        [Test]
        public void LoadingTips_IncludeStormFortressTips()
        {
            string all = string.Join("", TinkerTinker.Transitions.LoadingTips.All);
            StringAssert.Contains("落雷", all);
            StringAssert.Contains("電線", all);
        }
    }
}

using NUnit.Framework;
using TinkerTinker.Field.Editor;
using TinkerTinker.Field.Editor.Volcano;
using TinkerTinker.Transitions;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」①（土台）のデータの整合。シーンを開かずに、VolcanoLayout の表だけを見る：
    /// 層の高さが上から下へ降りる・道が 30° 以下・道の端がエリアにつながる・予約地がそろっている・地名の並び・読み込み画面の表。
    /// </summary>
    public class VolcanoLayoutTests
    {
        /// <summary>主ルートのエリア（火口の縁 → 炉心の祭壇）の数。Areas の先頭からこの個数が上から下の順。</summary>
        const int MainRouteCount = 8;

        [Test]
        public void MainRoute_FloorHeights_DescendFromSummitToFurnaceBottom()
        {
            var areas = VolcanoLayout.Areas;
            Assert.GreaterOrEqual(areas.Length, MainRouteCount);
            Assert.AreEqual("火口の縁", areas[0].Name);
            Assert.AreEqual("炉心の祭壇", areas[MainRouteCount - 1].Name);
            for (int i = 1; i < MainRouteCount; i++)
                Assert.Less(areas[i].FloorY, areas[i - 1].FloorY, $"{areas[i].Name} は {areas[i - 1].Name} より低いはず");
            Assert.AreEqual(VolcanoLayout.RimY, areas[0].FloorY);
            Assert.AreEqual(VolcanoLayout.AltarY, areas[MainRouteCount - 1].FloorY);
        }

        [Test]
        public void Areas_HaveUniqueNames_AndDoNotOverlap()
        {
            var areas = VolcanoLayout.Areas;
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < areas.Length; i++)
            {
                Assert.IsTrue(seen.Add(areas[i].Name), "エリア名の重複：" + areas[i].Name);
                for (int j = i + 1; j < areas.Length; j++)
                {
                    float d = Horizontal(areas[i].Center, areas[j].Center);
                    Assert.Greater(d, areas[i].Radius + areas[j].Radius + 5f, $"{areas[i].Name} と {areas[j].Name} が重なっている");
                }
            }
        }

        [Test]
        public void Areas_StayInsideTheBoundaryRock_AndTheTerrain()
        {
            Vector3 o = VolcanoLayout.TerrainOrigin, s = VolcanoLayout.TerrainSize;
            foreach (var a in VolcanoLayout.Areas)
            {
                float r = new Vector2(a.Center.x, a.Center.z).magnitude + a.Radius;
                Assert.Less(r, VolcanoLayout.BoundaryRadius, a.Name + " は外周の岩の壁の内側");
                Assert.GreaterOrEqual(a.Center.x - a.Radius, o.x, a.Name);
                Assert.LessOrEqual(a.Center.x + a.Radius, o.x + s.x, a.Name);
                Assert.GreaterOrEqual(a.Center.z - a.Radius, o.z, a.Name);
                Assert.LessOrEqual(a.Center.z + a.Radius, o.z + s.z, a.Name);
                Assert.Less(a.FloorY, o.y + s.y, a.Name);
            }
        }

        [Test]
        public void Paths_AreAtMost30Degrees_AndNeverZeroLength()
        {
            foreach (var p in VolcanoLayout.Paths)
            {
                Assert.GreaterOrEqual(p.Points.Length, 2, p.Name);
                for (int i = 0; i + 1 < p.Points.Length; i++)
                {
                    float h = Horizontal(p.Points[i], p.Points[i + 1]);
                    float dy = Mathf.Abs(p.Points[i + 1].y - p.Points[i].y);
                    Assert.Greater(h, 0.5f, p.Name + " の区間が短すぎる");
                    float deg = Mathf.Atan2(dy, h) * Mathf.Rad2Deg;
                    Assert.LessOrEqual(deg, 30f, $"{p.Name} の {i} 番目の区間が {deg:0.0}°");
                }
            }
        }

        [Test]
        public void Paths_EndsTouchAnAreaAtTheSameFloorHeight()
        {
            foreach (var p in VolcanoLayout.Paths)
            {
                AssertEndInArea(p.Name + "（始点）", p.Points[0]);
                AssertEndInArea(p.Name + "（終点）", p.Points[p.Points.Length - 1]);
            }
        }

        static void AssertEndInArea(string label, Vector3 end)
        {
            bool ok = false;
            foreach (var a in VolcanoLayout.Areas)
                if (Horizontal(end, a.Center) <= a.Radius && Mathf.Abs(end.y - a.FloorY) < 0.01f) { ok = true; break; }
            Assert.IsTrue(ok, label + " が、同じ高さの床のエリアの中に無い");
        }

        [Test]
        public void SideDetours_AreDeadEnds_AndTheMainRouteIsOneChain()
        {
            // 寄り道（主ルート以外のエリア）に入る道はちょうど 1 本（行き止まり）。主ルートの各エリアは次のエリアとつながる。
            var areas = VolcanoLayout.Areas;
            for (int i = MainRouteCount; i < areas.Length; i++)
            {
                int links = 0;
                foreach (var p in VolcanoLayout.Paths)
                {
                    if (Touches(p.Points[0], areas[i]) || Touches(p.Points[p.Points.Length - 1], areas[i])) links++;
                }
                Assert.AreEqual(1, links, areas[i].Name + " は行き止まり（道は 1 本）");
            }
            for (int i = 0; i + 1 < MainRouteCount; i++)
            {
                bool linked = false;
                foreach (var p in VolcanoLayout.Paths)
                {
                    var a = p.Points[0]; var b = p.Points[p.Points.Length - 1];
                    if ((Touches(a, areas[i]) && Touches(b, areas[i + 1])) || (Touches(b, areas[i]) && Touches(a, areas[i + 1]))) linked = true;
                }
                Assert.IsTrue(linked, $"{areas[i].Name} → {areas[i + 1].Name} の道がある");
            }
        }

        [Test]
        public void ShortcutPath_ClimbsFromTheFurnaceFloorBackToTheRim()
        {
            TerrainNetwork.Path? shortcut = null;
            foreach (var p in VolcanoLayout.Paths) if (p.Name == "炉の外周の近道") shortcut = p;
            Assert.IsTrue(shortcut.HasValue);
            var pts = shortcut.Value.Points;
            Assert.AreEqual(VolcanoLayout.ApproachY, pts[0].y, 0.01f);
            Assert.AreEqual(VolcanoLayout.RimY, pts[pts.Length - 1].y, 0.01f);
            for (int i = 1; i < pts.Length; i++) Assert.Greater(pts[i].y, pts[i - 1].y, "近道は登り一方");
        }

        static bool Touches(Vector3 end, TerrainNetwork.Area a) =>
            Horizontal(end, a.Center) <= a.Radius && Mathf.Abs(end.y - a.FloorY) < 0.01f;

        [Test]
        public void Bonfires_AreOnTheirFloors_AndAwayFromPathEnds()
        {
            Assert.GreaterOrEqual(VolcanoLayout.Bonfires.Length, 3);
            Assert.AreEqual("Bonfire_Rim", VolcanoLayout.Bonfires[0].name, "最初の灯火台＝始まりの復活地点＝火口の縁");
            foreach (var (name, pos) in VolcanoLayout.Bonfires)
            {
                bool inside = false;
                foreach (var a in VolcanoLayout.Areas)
                    if (Horizontal(pos, a.Center) < a.Radius - 2f && Mathf.Abs(pos.y - a.FloorY) < 0.01f) inside = true;
                Assert.IsTrue(inside, name + " が自分の床の高さのエリアの中にない");
                foreach (var p in VolcanoLayout.Paths)
                {
                    Assert.GreaterOrEqual(Horizontal(pos, p.Points[0]), 6f, $"{name} が {p.Name} の端に近すぎる");
                    Assert.GreaterOrEqual(Horizontal(pos, p.Points[p.Points.Length - 1]), 6f, $"{name} が {p.Name} の端に近すぎる");
                }
            }
        }

        [Test]
        public void PlayerStart_IsOnTheRim()
        {
            var a = VolcanoLayout.Areas[0];
            Assert.Less(Horizontal(VolcanoLayout.PlayerStart, a.Center), a.Radius);
            Assert.AreEqual(VolcanoLayout.RimY, VolcanoLayout.PlayerStart.y, 0.01f);
        }

        [Test]
        public void Outside_IsALavaLakeInTheMiddle_AndWallsRiseOutward_WithinTheTerrainHeight()
        {
            // 中心＝溶岩の湖（水面 0 より 1.3m（深み）以上下）。外へ向かって壁が立ち上がり、地形の高さに収まる。
            Assert.Less(VolcanoLayout.Outside(new Vector3(0f, 0f, 0f), 0f), VolcanoLayout.LavaLevel - 1.3f);
            Vector3 o = VolcanoLayout.TerrainOrigin, s = VolcanoLayout.TerrainSize;
            float max = float.MinValue;
            for (float x = o.x; x <= o.x + s.x; x += 20f)
                for (float z = o.z; z <= o.z + s.z; z += 20f)
                {
                    float h = VolcanoLayout.Outside(new Vector3(x, 0f, z), 0f);
                    if (h > max) max = h;
                    Assert.GreaterOrEqual(h, VolcanoLayout.LavaFloor - 3f);
                }
            Assert.LessOrEqual(max, o.y + s.y, "外周の壁は地形の高さに収まる");
            Assert.Greater(VolcanoLayout.Outside(new Vector3(200f, 0f, 0f), 0f), VolcanoLayout.Outside(new Vector3(60f, 0f, 0f), 0f), "外ほど高い（すり鉢）");
        }

        [Test]
        public void TideSettings_AreAStaticLavaLake()
        {
            var t = VolcanoLayout.TideSettings();
            Assert.AreEqual(VolcanoLayout.LavaLevel, t.SeaHigh);
            Assert.AreEqual(VolcanoLayout.LavaLevel, t.SeaLow);
            Assert.AreEqual(0f, t.FloodRadius, "満ちる円は使わない");
        }

        // ---------------------------------------------------------------- 予約地

        [Test]
        public void Hooks_HaveUniqueNames_AndSitOnWalkableGround()
        {
            var hooks = VolcanoLayout.AllHooks();
            var net = VolcanoLayout.Network;
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var (name, pos, _) in hooks)
            {
                Assert.IsTrue(name.StartsWith("Hook_"), name);
                Assert.IsTrue(seen.Add(name), "予約地の名前の重複：" + name);
                Assert.IsTrue(net.IsWalkable(pos), name + " が歩ける所にない");
            }
        }

        [Test]
        public void Hooks_CoverEbbVentsFurnaceAltarsShortcutDoorAndAltarArena()
        {
            Assert.GreaterOrEqual(VolcanoLayout.EbbPools.Length, 2, "溶岩の引きで沈む道の候補");
            Assert.GreaterOrEqual(VolcanoLayout.Vents.Length, 3, "噴き出し口（D）");
            Assert.AreEqual(3, VolcanoLayout.FurnaceAltars.Length, "炉の火の祭壇は 3 つの階に 1 つずつ（E）");
            Assert.GreaterOrEqual(VolcanoLayout.DepthZones.Length, 6, "赤い光の深さ帯（J）");
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var h in VolcanoLayout.AllHooks()) names.Add(h.name);
            Assert.IsTrue(names.Contains("Hook_ShortcutDoor"));
            Assert.IsTrue(names.Contains("Hook_AltarArena"));
            foreach (var f in VolcanoLayout.FurnaceAltars)
            {
                Assert.IsTrue(names.Contains(f.Name), f.Name);
                Assert.IsTrue(names.Contains(f.DoorName), f.DoorName);
            }
        }

        [Test]
        public void FurnaceAltars_AreOnTheirOwnLayer_AndDoorsLieOnThePathDownToTheNextLayer()
        {
            var areas = VolcanoLayout.Areas;
            // 階 1・2・3 ＝ 炉の回廊・溶鉄の工房・冷えた溶岩の広場（Areas の 2・3・4 番）。
            for (int k = 0; k < 3; k++)
            {
                var f = VolcanoLayout.FurnaceAltars[k];
                var layer = areas[2 + k];
                Assert.AreEqual(k + 1, f.Layer);
                Assert.Less(Horizontal(f.Pos, layer.Center), layer.Radius, f.Name + " は自分の階のエリアの中");
                Assert.AreEqual(layer.FloorY, f.Pos.y, 0.01f, f.Name);
                // 扉は次の階へ降りる道の途中（床の高さが自分の階と次の階の間）。
                Assert.Less(f.DoorPos.y, layer.FloorY, f.DoorName);
                Assert.Greater(f.DoorPos.y, areas[3 + k].FloorY, f.DoorName);
            }
        }

        [Test]
        public void EbbPools_AreLowPaths_ThatTheHighLavaWouldSubmerge()
        {
            foreach (var e in VolcanoLayout.EbbPools)
                Assert.LessOrEqual(e.pos.y, VolcanoLayout.ApproachY + 1.5f, e.name + " は溶岩が満ちると沈むほど低い");
            Assert.Greater(VolcanoLayout.EbbLavaHigh, VolcanoLayout.AltarY, "満ちた溶岩は祭壇の床より高い（祭壇の低い道が沈む）");
        }

        [Test]
        public void DepthAt_GrowsAsTheHeightDrops_AndZonesFollow()
        {
            Assert.AreEqual(0f, VolcanoLayout.DepthAt(VolcanoLayout.RimY), 1e-5f);
            Assert.AreEqual(1f, VolcanoLayout.DepthAt(VolcanoLayout.AltarY), 1e-5f);
            Assert.Less(VolcanoLayout.DepthAt(VolcanoLayout.CorridorY), VolcanoLayout.DepthAt(VolcanoLayout.PlazaY));
            float prev = -1f;
            foreach (var z in VolcanoLayout.DepthZones)
            {
                Assert.GreaterOrEqual(z.depth, prev, z.name + " は上の層より濃いか同じ");
                prev = z.depth;
            }
        }

        [Test]
        public void PathPoint_ReturnsPointsOnThePath_AndThrowsForUnknownNames()
        {
            Vector3 start = VolcanoLayout.PathPoint("炉心への低い道", 0f);
            Vector3 end = VolcanoLayout.PathPoint("炉心への低い道", 1f);
            Assert.AreEqual(VolcanoLayout.ApproachY, start.y, 0.01f);
            Assert.AreEqual(VolcanoLayout.AltarY, end.y, 0.01f);
            Vector3 mid = VolcanoLayout.PathPoint("炉心への低い道", 0.5f);
            Assert.Less(mid.y, start.y);
            Assert.Greater(mid.y, end.y);
            Assert.Throws<System.ArgumentException>(() => VolcanoLayout.PathPoint("存在しない道", 0.5f));
        }

        // ---------------------------------------------------------------- 物語・読み込み画面

        [Test]
        public void StoryAreas_HaveNamesAndPositiveRadii_NoDuplicates_AndNarrowFirst()
        {
            var areas = VolcanoBuilder.StoryAreas();
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < areas.Length; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(areas[i].Name));
                Assert.Greater(areas[i].Radius, 0f, areas[i].Name);
                Assert.IsTrue(seen.Add(areas[i].Name), "地名の重複：" + areas[i].Name);
                for (int j = i + 1; j < areas.Length; j++)
                {
                    float d = Horizontal(areas[i].Center, areas[j].Center);
                    if (d < areas[i].Radius + areas[j].Radius)
                        Assert.LessOrEqual(areas[i].Radius, areas[j].Radius, $"{areas[i].Name} は {areas[j].Name} より先なら狭いはず");
                }
            }
        }

        [Test]
        public void StoryAreas_CentersAreWalkable_AndEveryLayerHasAName()
        {
            var net = VolcanoLayout.Network;
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var a in VolcanoBuilder.StoryAreas())
            {
                Assert.IsTrue(net.IsWalkable(a.Center), "地名の中心が歩ける所にある：" + a.Name);
                names.Add(a.Name);
            }
            foreach (var layer in VolcanoLayout.Areas) Assert.IsTrue(names.Contains(layer.Name), "地名がある：" + layer.Name);
        }

        [Test]
        public void Greeting_TellsToDescend_AndMentionsTheVolcanoLore()
        {
            var lines = VolcanoBuilder.GreetingLines;
            Assert.GreaterOrEqual(lines.Length, 3);
            string all = string.Join("", lines);
            StringAssert.Contains("降り", all);
            StringAssert.Contains("緋の澱", all);
            StringAssert.Contains("熾火", all);
        }

        [Test]
        public void LoadingTable_KnowsChapterSix_WithTheSameLabelAndTitleAsTheLayout()
        {
            var info = LoadingTable.Resolve(VolcanoBuilder.ScenePath);
            Assert.AreEqual(VolcanoLayout.ChapterLabel, info.Label);
            Assert.AreEqual(VolcanoLayout.ChapterTitle, info.Title);
            Assert.AreEqual("ch6", info.ArtKey);
        }

        static float Horizontal(Vector3 a, Vector3 b) => new Vector2(b.x - a.x, b.z - a.z).magnitude;
    }
}

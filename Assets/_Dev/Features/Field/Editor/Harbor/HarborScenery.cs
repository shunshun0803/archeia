using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 第 2 章「水没した港」の景色（目印・水辺・緑・道の灯り）を置く。シーンの <c>HarborScenery</c> を作り直す。
    /// 港の組み立て（HarborBuilder）の中で呼ばれるほか、メニュー <c>Tinker/Chapter2/Build Harbor Scenery</c> で景色だけ作り直せる。
    ///
    /// 【なぜ】土台だけでは「灰色の砂の板が海に浮かんでいる」だけで港に見えなかった（2026-10-05）。
    ///  第 1 章の「地名どおりの目印」と同じ考えで、地名ごとにひと目で分かる物を置き、間を水辺の物と緑で埋める。
    /// 【目印】岬＝崩れた円い灯台（頂上に赤く侵された灯）／沈んだ市場＝水に浸かった屋台の柱と木箱、縁の石のアーチ／
    ///  造船所＝船渠の中の空の船の骨組み（竜骨と肋材）・岸の足場・起重機・木箱／倉庫街＝屋根の落ちた石の倉庫の並び・荷車／
    ///  防波堤＝両脇に並ぶ石柱（満潮で道が沈んでいる時も、柱の列で「ここに道がある」と分かる＝謎解きの手がかり）。
    /// 【水辺】桟橋（木の床と脚）・海から突き出た岩・沈没船の骨組み。【緑】陸の縁の茂み・草・木。【灯り】道の両脇のオベリスク。
    /// 【空ける所】拠点・水門の塔・宝箱・灯火台・始まりの場所・武将の降りる所・船渠と運河の中（船の骨組みは別）・道の上・
    ///  鐘楼の島（謎解き）・沖の祭殿（ボス部屋）。種固定＝毎回同じ配置。素材は ToonScapes（git 対象外）。
    /// </summary>
    internal static class HarborScenery
    {
        const string RootName = "HarborScenery";
        const string Kit = BossArenaBuilder.Kit;
        const string Wood = "Assets/ToonScapes/Spring Isles/Prefabs/Props/Wood Props/";
        const string Rocks = "Assets/ToonScapes/Spring Isles/Prefabs/Rocks/";
        const string Trees = "Assets/ToonScapes/Spring Isles/Prefabs/Vegetation/Trees/";
        const string Plants = "Assets/ToonScapes/Spring Isles/Prefabs/Vegetation/Plants & Flowers/";
        const string Wall = Kit + "TSI_Stone_Wall_Straight_01A";
        const string Pillar = BossArenaBuilder.PillarBlock;
        const string WoodPillar = Wood + "TSI_Wood_Pillar_01A";
        const string WoodDeck = Wood + "TSI_Wood_Platform_01A";

        [MenuItem("Tinker/Chapter2/Build Harbor Scenery")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != HarborBuilder.ScenePath) { Debug.LogWarning("[HarborScenery] 港のシーン（Chapter2_Harbor）を開いてから実行してください。"); return; }
            var terrain = Terrain.activeTerrain;
            Build(terrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            HarborBuilder.BuildLandPoints(terrain); // 景色の当たり判定が変わるので、深みからの戻り先も作り直す
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>景色を置く（シーンの HarborScenery を作り直す）。</summary>
        public static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null || !BossArenaBuilder.KitAvailable())
            {
                Debug.LogWarning("[HarborScenery] 地形か ToonScapes の素材がありません（THIRDPARTY_ASSETS.md 参照）。景色は置きません。");
                return;
            }
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(2026));
            Occupied.Clear();
            var root = new GameObject(RootName).transform;

            Lighthouse(ctx, Group(root, "Cape_Lighthouse"));
            Market(ctx, Group(root, "Market"));
            Shipyard(ctx, Group(root, "Shipyard"));
            Warehouses(ctx, Group(root, "Warehouses"));
            Breakwater(ctx, Group(root, "Breakwater"));
            Piers(ctx, Group(root, "Piers"));
            SeaRocks(ctx, Group(root, "SeaRocks"));
            Wrecks(ctx, Group(root, "Wrecks"));
            Greenery(ctx, Group(root, "Greenery"));
            PathLights(ctx, Group(root, "PathLights"));
            CorruptedLamps(ctx, Group(root, "CorruptedLamps"));
            DistantIslands(ctx, Group(root, "DistantIslands"));

            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            int count = root.GetComponentsInChildren<Renderer>(true).Length;
            Debug.Log($"[HarborScenery] 港の景色を置きました（描画部品 {count}）。");
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // ---------------------------------------------------------------- 空ける所

        static readonly (Vector3 c, float r)[] KeepOut =
        {
            (new Vector3(0f, 0f, -34f), 10f), (new Vector3(62f, 0f, -24f), 10f), (new Vector3(-66f, 0f, -24f), 10f), // 拠点
            (HarborLayout.EastTower, 4f), (HarborLayout.WestTower, 4f),                                                 // 水門の塔
            (HarborLayout.WestTower + new Vector3(6f, 0f, -6f), 6f), (HarborLayout.EastTower + new Vector3(2f, 0f, -12f), 6f), // 水門の防衛の部隊が出る所
            (HarborLayout.DockChest, 3f), (HarborLayout.CanalChest, 3f),                                                // 宝箱
            (HarborLayout.FirstBonfire, 4.5f), (HarborLayout.PlayerStart, 4f),                                          // 灯火台・始まり
            (HarborLayout.GeneralSpawn, 7f),                                                                            // 武将の降りる所
            (HarborLayout.BellIslandCenter, 17f), (HarborLayout.ShrineCenter, 30f),                                     // 謎解きの島・祭殿
            (HarborLayout.BridgeCenter, 6f),                                                                            // 浮き橋
            (new Vector3(55f, 0f, -17f), 5f),                                                                          // 造船所の拠点の起重機と操作台（CampRuleBuilder）
        };

        /// <summary>p に物を置いてはいけないか（拠点・塔・宝箱・道の上・船渠と運河の中など）。margin は物の大きさの分。</summary>
        static bool Blocked(Vector3 p, float margin)
        {
            foreach (var (c, r) in KeepOut) if (Flat(p - c).magnitude < r + margin) return true;
            foreach (var (c, r) in Occupied) if (Flat(p - c).magnitude < r + margin) return true;
            foreach (var b in new[] { HarborLayout.Dock, HarborLayout.Canal })
                if (p.x > b.XMin - 1f - margin && p.x < b.XMax + 1f + margin && p.z > b.ZMin - 1f - margin && p.z < b.ZMax + 1f + margin) return true;
            foreach (var path in HarborLayout.Paths)
                if (DistanceToPath(p, path) < path.HalfWidth + 0.8f + margin) return true;
            return false;
        }

        /// <summary>この組み立てで置いた大きな物（倉庫）の場所。あとから置く木・茂み・木箱がめり込まないように避ける。</summary>
        static readonly List<(Vector3 c, float r)> Occupied = new();

        static float DistanceToPath(Vector3 p, TerrainNetwork.Path path)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < path.Points.Length; i++)
            {
                Vector2 a = XZ(path.Points[i]), b = XZ(path.Points[i + 1]), q = XZ(p);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, (q - (a + ab * t)).magnitude);
            }
            return best;
        }

        // ---------------------------------------------------------------- 目印

        /// <summary>岬の灯台跡：半径 3.4m の円い石の塔（東は入口で空き、北西は崩れて低い）、頂上に赤く侵された灯。</summary>
        static void Lighthouse(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            Vector3 c = ctx.Ground(HarborLayout.CapeCenter + new Vector3(-7f, 0f, -3f));
            const int pieces = 12;
            const float radius = 3.4f;
            Occupied.Add((c, radius + 1.5f)); // 塔の中と周りに木を生やさない（2026-10-21 の点検：塔の中に秋の木が生えていた）
            float lampDeg = 330f, lampTop = 11.5f; // 灯を載せる壁（高い側＝崩れた北西の反対）とその上端
            for (int i = 0; i < pieces; i++)
            {
                float deg = i * 360f / pieces;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 0f)) < 20f) continue; // 東＝入口
                float a = deg * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // 北西（135°）ほど崩れて低く、反対側は高く残る。
                float broken = Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(deg, 135f)) / 70f);
                float h = Mathf.Lerp(11f, 2.5f, broken) + (float)ctx.Rng.NextDouble() * 1.2f;
                Vector3 p = ctx.Ground(c + outward * radius);
                var go = ctx.SpawnFit(Wall, p, new Vector3(1.95f, h, 0.7f), parent);
                if (go != null) go.transform.RotateAround(p, Vector3.up, 90f - deg);
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 315f)) < 16f) { lampDeg = deg; lampTop = p.y - c.y + h; }
            }
            // 倒れた上部と転がった石材（崩れた側の外）。
            for (int i = 0; i < 5; i++)
            {
                float a = (110f + i * 12f) * Mathf.Deg2Rad;
                Vector3 p = ctx.Ground(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius + 1.5f + i * 0.7f));
                var go = ctx.SpawnByHeight(Kit + "TSI_Stone_Block_0" + (1 + ctx.Rng.Next(9)) + "A", p, 0.8f + (float)ctx.Rng.NextDouble() * 0.6f, parent);
                if (go != null) go.transform.rotation = Quaternion.Euler(8f, (float)ctx.Rng.NextDouble() * 360f, -6f);
            }
            // 頂上の灯：高い側の壁の上端に載る結晶と、遠くから見える赤い点光源（侵された灯台）。
            // 以前は塔の真ん中（中は空洞）の 11.5m 上に置いていて宙に浮いていた（2026-10-21 の点検）。
            Vector3 top = c + Vector3.up * (lampTop + 0.75f) + new Vector3(Mathf.Cos(lampDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(lampDeg * Mathf.Deg2Rad)) * radius;
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = "LighthouseLamp";
            Object.DestroyImmediate(lamp.GetComponent<BoxCollider>());
            lamp.transform.SetParent(parent, true);
            lamp.transform.SetPositionAndRotation(top, Quaternion.Euler(45f, 0f, 45f));
            lamp.transform.localScale = new Vector3(0.9f, 1.3f, 0.9f);
            var lampMat = BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f);
            BossArenaBuilder.SetupGlowRenderer(lamp.GetComponent<MeshRenderer>(), lampMat);
            SetGlowColor(lamp.GetComponent<MeshRenderer>(), new Color(3.2f, 0.4f, 0.3f));
            Light(parent, top, new Color(1f, 0.35f, 0.3f), 22f, 2.4f);
        }

        /// <summary>沈んだ市場：水に浸かった屋台（木の柱 4 本＋傾いた天板＋木箱）と、縁の石のアーチ。</summary>
        static void Market(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            Vector3 center = HarborLayout.MarketCenter;
            int stalls = 0;
            for (int i = 0; i < 80 && stalls < 9; i++)
            {
                float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                float r = 10f + (float)ctx.Rng.NextDouble() * 16f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (Blocked(p, 2.5f)) continue;
                Stall(ctx, parent, ctx.Ground(p), (float)ctx.Rng.NextDouble() * 360f);
                stalls++;
            }
            // 縁の門の名残（石柱 2 本＋落ちかけた梁）：道の出入口を避けて 5 つ。
            // 【注意】パックの TSI_Stone_Arch は丸い輪の門（月門）で、第 1 章で世界観に合わないとして使わないことにした形なので使わない。
            int gates = 0;
            for (int i = 0; i < 40 && gates < 5; i++)
            {
                float deg = (float)ctx.Rng.NextDouble() * 360f;
                float a = deg * Mathf.Deg2Rad;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 26.5f;
                if (Blocked(p, 3f)) continue;
                RuinedGate(ctx, parent, ctx.Ground(p), 90f - deg);
                gates++;
            }
        }

        /// <summary>崩れた門：石柱 2 本（片方は折れて低い）と、片側が落ちて斜めになった梁。</summary>
        static void RuinedGate(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 p, float yaw)
        {
            var gate = new GameObject("RuinedGate").transform;
            gate.SetParent(parent, true);
            gate.position = p;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float h = 4.5f + (float)ctx.Rng.NextDouble();
            ctx.SpawnFit(Pillar, ctx.Ground(p + rot * new Vector3(-2f, 0f, 0f)), new Vector3(0.9f, h, 0.9f), gate);
            ctx.SpawnFit(Pillar, ctx.Ground(p + rot * new Vector3(2f, 0f, 0f)), new Vector3(0.9f, h * 0.5f, 0.9f), gate);
            var beam = ctx.SpawnFit(Wall, p + Vector3.up * (h * 0.75f), new Vector3(5f, 0.7f, 0.9f), gate);
            if (beam != null)
            {
                beam.transform.RotateAround(p, Vector3.up, yaw);
                beam.transform.RotateAround(p + rot * new Vector3(-2f, h, 0f), rot * Vector3.forward, -12f);
            }
        }

        static void Stall(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 p, float yaw)
        {
            var stall = new GameObject("Stall").transform;
            stall.SetParent(parent, true);
            stall.position = p;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float h = 2.4f + (float)ctx.Rng.NextDouble() * 0.6f;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    // 1 本は折れて短い（古びた屋台）。
                    float ph = (x == 1 && z == 1 && ctx.Rng.NextDouble() < 0.5) ? h * 0.45f : h;
                    ctx.SpawnFit(WoodPillar, p + rot * new Vector3(x * 1.2f, 0f, z * 1.0f), new Vector3(0.22f, ph, 0.22f), stall);
                }
            var top = ctx.SpawnFit(WoodDeck, p + Vector3.up * h, new Vector3(2.8f, 0.12f, 2.4f), stall);
            if (top != null)
            {
                top.transform.RotateAround(p, Vector3.up, yaw);                             // 屋台の向きに合わせる
                top.transform.RotateAround(p + Vector3.up * h, rot * Vector3.right, 8f);    // 傾いた天板
            }
            var crate = ctx.SpawnByHeight(Wood + "TSI_Wood_Crate_0" + (1 + ctx.Rng.Next(3)) + "A", p + rot * new Vector3(1.9f, 0f, 0.4f), 0.8f, stall);
            if (crate != null) crate.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 6f);
        }

        /// <summary>造船所：船渠の中の空の船の骨組み（竜骨＋肋材）、岸の足場と木箱、起重機。</summary>
        static void Shipyard(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            var dock = HarborLayout.Dock;
            // 骨組みは船渠の平らな底（南の坂を下りきった所）に東西向きで置く。南北に置くと南半分が坂に埋まった。
            // 両端は岸壁から 2.5m 空ける＝坂から北の端の宝箱まで、船の脇を通って歩ける。満潮では肋材が水から突き出て見える。
            float keelZ = dock.ZMax - 7f;
            ShipSkeleton(ctx, parent, new Vector3(dock.XMin + 4f, 0f, keelZ), new Vector3(dock.XMax - 4f, 0f, keelZ), 4.5f, 0f);

            // 岸の足場（船渠の西の岸に沿って）と木箱。
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = ctx.Ground(new Vector3(dock.XMin - 2.2f, 0f, dock.ZMin + 5f + i * 6.5f));
                if (KeepOutHit(p, 1f)) continue; // 拠点・塔には掛けない（船渠の岸の脇なので道・船渠の判定は使わない）
                var sc = ctx.SpawnByHeight(Wood + "TSI_Wood_Scaffold_01A", p, 4.5f, parent);
                if (sc != null) sc.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            CrateStacks(ctx, parent, HarborLayout.ShipyardCenter, 23f, 7);

            // 起重機：太い柱＋腕木＋吊られた木箱（船渠の南東の角）。
            Vector3 cb = ctx.Ground(new Vector3(dock.XMax + 3f, 0f, dock.ZMin - 2f));
            if (!Blocked(cb, 0f))
            {
                ctx.SpawnFit(WoodPillar, cb, new Vector3(0.7f, 10f, 0.7f), parent);
                ctx.SpawnFit(WoodPillar, cb + Vector3.up * 9.6f + new Vector3(-3.5f, 0f, 0f), new Vector3(8f, 0.45f, 0.45f), parent);
                var hang = ctx.SpawnByHeight(Wood + "TSI_Wood_Crate_02A", cb + new Vector3(-6.8f, 5f, 0f), 1.1f, parent);
                if (hang != null) hang.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            }
        }

        /// <summary>
        /// 空の船の骨組み：from→to の竜骨（木の梁）と、2.4m おきに左右へ開いた肋材（木の柱を外へ傾ける）。
        /// tilt＝船全体の横倒しの角度（沈没船は傾ける）。
        /// </summary>
        static void ShipSkeleton(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 from, Vector3 to, float ribLength, float tilt)
        {
            var ship = new GameObject("ShipSkeleton").transform;
            ship.SetParent(parent, true);
            Vector3 a = ctx.Ground(from), b = ctx.Ground(to);
            Vector3 dir = Flat(b - a);
            float len = dir.magnitude;
            dir /= Mathf.Max(0.01f, len);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            // 竜骨（向きは後で回す：まず Z 方向に置く）。
            var keel = ctx.SpawnFit(WoodPillar, new Vector3(mid.x, Mathf.Min(a.y, b.y), mid.z), new Vector3(0.55f, 0.55f, len), ship);
            if (keel != null) keel.transform.RotateAround(new Vector3(mid.x, keel.transform.position.y, mid.z), Vector3.up, Vector3.SignedAngle(Vector3.forward, dir, Vector3.up));
            int ribs = Mathf.Max(2, Mathf.FloorToInt(len / 2.4f));
            for (int i = 0; i <= ribs; i++)
            {
                float t = i / (float)ribs;
                Vector3 basePos = Vector3.Lerp(a, b, t);
                basePos.y = Mathf.Min(a.y, b.y) + 0.3f;
                // 船首・船尾ほど肋材が短く閉じる（船の形）。
                float shape = Mathf.Sin(Mathf.Lerp(0.25f, 0.95f, t) * Mathf.PI);
                float ribLen = ribLength * Mathf.Lerp(0.55f, 1f, shape);
                float open = Mathf.Lerp(18f, 38f, shape);
                for (int s = -1; s <= 1; s += 2)
                {
                    var rib = ctx.SpawnFit(WoodPillar, basePos, new Vector3(0.3f, ribLen, 0.3f), ship);
                    if (rib == null) continue;
                    rib.transform.RotateAround(basePos, dir, -s * open);
                }
            }
            if (Mathf.Abs(tilt) > 0.01f) ship.RotateAround(mid, dir, tilt);
        }

        /// <summary>
        /// 倉庫街：屋根の落ちた石の倉庫を、拠点（-66,-24）を囲む L 字の「倉庫通り」に並べる。
        /// 西の岸沿いに 2 棟（入口は東＝拠点の方）、南の岸沿いに 2 棟（入口は北）。間の広場に木箱と荷車。
        /// 【以前】4 棟を向きもばらばらに散らしていて、1 棟は木立に埋もれ、1 棟は西の水門の塔に食い込み、
        ///  通りに見えなかった（「倉庫の配置がおかしい」2026-10-07）。水門の塔と防衛の部隊が出る所（塔の東 9m）は空ける。
        /// </summary>
        static void Warehouses(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            // (中心, 幅＝入口の壁の長さ, 奥行き, 入口の向き) 。yaw -90＝入口が東、180＝入口が北。
            var spots = new[]
            {
                (new Vector3(-94f, 0f, -14f), 7f, 6f, -90f),
                (new Vector3(-94f, 0f, -5f), 6.5f, 6f, -90f),
                (new Vector3(-74f, 0f, -38f), 7f, 5.5f, 180f),
                (new Vector3(-63f, 0f, -39f), 6.5f, 5.5f, 180f),
            };
            foreach (var (c, w, d, yaw) in spots)
            {
                float r = Mathf.Max(w, d) * 0.5f;
                if (Blocked(c, r - 1.5f)) continue;
                Building(ctx, parent, ctx.Ground(c), w, d, 3.8f + (float)ctx.Rng.NextDouble() * 1.0f, yaw);
                Occupied.Add((c, r + 0.8f));
                // 入口の脇に木箱（倉庫の荷が運び出された跡）。
                Vector3 front = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
                Vector3 side = Vector3.Cross(Vector3.up, front);
                CrateStacks(ctx, parent, c + front * (d * 0.5f + 1.6f) + side * (w * 0.35f), 1.2f, 1);
            }
            // 倉庫に囲まれた広場（拠点の外側）に荷車。
            var carts = new[] { new Vector3(-84f, 0f, -18f), new Vector3(-85f, 0f, -37f), new Vector3(-86f, 0f, -6f) };
            foreach (var p in carts)
            {
                if (Blocked(p, 1.5f)) continue;
                var cart = ctx.SpawnByHeight(Wood + "TSI_Wood_Cart_01A", ctx.Ground(p), 1.6f, parent);
                if (cart != null) cart.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                Occupied.Add((p, 1.5f));
            }
        }

        /// <summary>屋根の落ちた石の建物：幅 w・奥行き d・高さ h の四方の壁（前の壁の真ん中は入口で空き、ところどころ低く崩れる）。</summary>
        static void Building(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 c, float w, float d, float h, float yaw)
        {
            var bld = new GameObject("Warehouse").transform;
            bld.SetParent(parent, true);
            bld.position = c;
            const float t = 0.6f;
            // 後ろ・左右の壁、前は入口（2.4m）の両脇。
            WallPiece(ctx, bld, c + new Vector3(0f, 0f, d * 0.5f), new Vector3(w, h, t));
            WallPiece(ctx, bld, c + new Vector3(-w * 0.5f, 0f, 0f), new Vector3(t, h * (0.6f + (float)ctx.Rng.NextDouble() * 0.4f), d));
            WallPiece(ctx, bld, c + new Vector3(w * 0.5f, 0f, 0f), new Vector3(t, h, d));
            float side = (w - 2.4f) * 0.5f;
            WallPiece(ctx, bld, c + new Vector3(-(1.2f + side * 0.5f), 0f, -d * 0.5f), new Vector3(side, h * 0.8f, t));
            WallPiece(ctx, bld, c + new Vector3(1.2f + side * 0.5f, 0f, -d * 0.5f), new Vector3(side, h, t));
            // 中に落ちた梁と石材。
            var beam = ctx.SpawnFit(WoodPillar, c + new Vector3(0.5f, 0.2f, 0.8f), new Vector3(w * 0.8f, 0.35f, 0.35f), bld);
            if (beam != null) beam.transform.RotateAround(c, Vector3.up, 25f);
            bld.RotateAround(c, Vector3.up, yaw);
        }

        // 壁は建物の床（中心の地面の高さ）にそろえる。回転する前の位置で地面を測ると、向きを変えた建物では別の場所の高さになる。
        static void WallPiece(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 p, Vector3 size) =>
            ctx.SpawnFit(Wall, p, size, parent);

        static void CrateStacks(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 center, float radius, int count)
        {
            int placed = 0;
            for (int i = 0; i < count * 8 && placed < count; i++)
            {
                float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt((float)ctx.Rng.NextDouble()) * radius;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (Blocked(p, 1.2f)) continue;
                Vector3 g = ctx.Ground(p);
                int n = 1 + ctx.Rng.Next(3);
                for (int k = 0; k < n; k++)
                {
                    // 上の段は下の箱の真上に少しずらして積む（以前は横に最大 0.8m ずらしていて、下の箱から外れて宙に浮いた）。
                    float jitter = k == 0 ? 1.6f : 0.25f;
                    var c = ctx.SpawnByHeight(Wood + "TSI_Wood_Crate_0" + (1 + ctx.Rng.Next(3)) + "A",
                        g + new Vector3(((float)ctx.Rng.NextDouble() - 0.5f) * jitter, k * 0.85f, ((float)ctx.Rng.NextDouble() - 0.5f) * jitter), 0.85f, parent);
                    if (k == 0 && c != null) g = new Vector3(c.transform.position.x, g.y, c.transform.position.z);
                    if (c != null) c.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                }
                placed++;
            }
        }

        /// <summary>防波堤：両脇に 10m おきの石柱と、頂の光の溝。満潮で道が沈んでいても、柱の列が沖への道を示す。</summary>
        static void Breakwater(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            for (float z = 0f; z <= 76f; z += 10f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p = ctx.Ground(new Vector3(s * 5.6f, 0f, z));
                    float h = 4.6f - p.y * 0.2f + (float)ctx.Rng.NextDouble() * 0.8f; // 沈んだ所ほど少し高く（水面から出るように）
                    if (ctx.Rng.NextDouble() < 0.15) h *= 0.55f; // ところどころ折れている
                    ctx.SpawnFit(Pillar, p, new Vector3(0.9f, h, 0.9f), parent);
                    BossArenaBuilder.AddGlowStrip(parent, p + Vector3.up * (h - 0.35f) + new Vector3(-s * 0.47f, 0f, 0f), new Vector3(0.05f, 0.5f, 0.5f));
                }
            }
        }

        // ---------------------------------------------------------------- 水辺

        /// <summary>桟橋：陸の縁から海へ伸びる木の床（水面の上 0.9m）と、海の底まで届く脚。</summary>
        static void Piers(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            Pier(ctx, parent, HarborLayout.CapeCenter + new Vector3(13f, 0f, 4f), Vector3.right, 11f);
            Pier(ctx, parent, HarborLayout.CapeCenter + new Vector3(-13f, 0f, 6f), Vector3.left, 9f);
            Pier(ctx, parent, HarborLayout.ShipyardCenter + new Vector3(4f, 0f, -22f), Vector3.back, 12f);
            Pier(ctx, parent, HarborLayout.WarehouseCenter + new Vector3(-22f, 0f, -2f), Vector3.left, 10f);
            Pier(ctx, parent, HarborLayout.ShipyardCenter + new Vector3(22f, 0f, 6f), Vector3.right, 9f);
        }

        static void Pier(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 start, Vector3 dir, float length)
        {
            var pier = new GameObject("Pier").transform;
            pier.SetParent(parent, true);
            Vector3 g0 = ctx.Ground(start);
            float deckY = Mathf.Max(g0.y, HarborLayout.WaterLevelHigh + 0.9f);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 mid = start + dir * (length * 0.5f);
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            Vector3 deckSize = alongX ? new Vector3(length, 0.25f, 3f) : new Vector3(3f, 0.25f, length);
            ctx.SpawnFit(WoodDeck, new Vector3(mid.x, deckY, mid.z), deckSize, pier);
            for (float d = 1f; d <= length; d += 3f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p = ctx.Ground(start + dir * d + side * s * 1.35f);
                    float h = deckY - p.y + 0.6f;
                    if (h < 0.4f) continue;
                    ctx.SpawnFit(WoodPillar, p, new Vector3(0.28f, h, 0.28f), pier);
                }
            }
            // 先端の係留柱。
            ctx.SpawnFit(WoodPillar, new Vector3(start.x, deckY, start.z) + dir * (length - 0.5f) + side * 1.1f, new Vector3(0.35f, 1f, 0.35f), pier);
        }

        /// <summary>海から突き出た岩：陸から離れた海（深さ 3m 超）に、水面から頭を出す大きさで。</summary>
        static void SeaRocks(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            int placed = 0;
            for (int i = 0; i < 400 && placed < 36; i++)
            {
                Vector3 p = new Vector3(((float)ctx.Rng.NextDouble() - 0.5f) * 280f, 0f, ((float)ctx.Rng.NextDouble() - 0.5f) * 280f);
                Vector3 g = ctx.Ground(p);
                if (g.y > -3f) continue;                                  // 浅い所・陸は避ける
                if (Mathf.Abs(p.x) < 9f && p.z > -12f && p.z < 86f) continue; // 防波堤の通り道
                if (Blocked(p, 3f)) continue;
                bool nearLand = false;
                foreach (var a in HarborLayout.Areas) if (Flat(p - a.Center).magnitude < a.Radius + 8f) nearLand = true;
                if (nearLand && ctx.Rng.NextDouble() < 0.6) continue;    // 岸のすぐそばは少なめ
                string name = "TSI_Rock_Large_0" + (1 + ctx.Rng.Next(5)) + "ABC"[ctx.Rng.Next(3)];
                float h = -g.y + 1.5f + (float)ctx.Rng.NextDouble() * 5f;  // 水面から 1.5〜6.5m 出る
                var go = ctx.SpawnByHeight(Rocks + name, g, h, parent);
                if (go != null) go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                placed++;
            }
        }

        /// <summary>沈没船：海の中で傾いた船の骨組み（2 隻）。</summary>
        static void Wrecks(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            ShipSkeleton(ctx, parent, new Vector3(38f, 0f, -82f), new Vector3(52f, 0f, -70f), 6f, 24f);
            ShipSkeleton(ctx, parent, new Vector3(-42f, 0f, 30f), new Vector3(-30f, 0f, 46f), 6.5f, -30f);
        }

        // ---------------------------------------------------------------- 緑

        /// <summary>陸の縁の茂み・草・花と、何本かの木（岬・造船所・倉庫街・運河の岸）。</summary>
        static void Greenery(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            string[] greens = { "TSI_Bush_01A", "TSI_Bush_02A", "TSI_Plant_01A", "TSI_Plant_03A", "TSI_Grass_Patch_01A", "TSI_Grass_Patch_02A", "TSI_Flower_Patch_01A" };
            string[] treeNames = { "TSI_Broadleaf_Tree_01A", "TSI_Broadleaf_Tree_03A", "TSI_Amberleaf_Tree_01A", "TSI_Broadleaf_Shrub_01A" };
            foreach (var area in HarborLayout.Areas)
            {
                if (area.FloorY < 0.5f) continue; // 浅瀬（市場）には生やさない
                if (area.Center == HarborLayout.BellIslandCenter || area.Center == HarborLayout.ShrineCenter) continue;
                // 縁の茂み・草。
                for (int i = 0; i < 70; i++)
                {
                    float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                    float r = area.Radius - 0.5f - (float)ctx.Rng.NextDouble() * 4f;
                    Vector3 p = area.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (Blocked(p, 0.5f)) continue;
                    string name = greens[ctx.Rng.Next(greens.Length)];
                    float h = name.Contains("Bush") ? 0.9f + (float)ctx.Rng.NextDouble() * 0.8f : 0.35f + (float)ctx.Rng.NextDouble() * 0.45f;
                    var go = ctx.SpawnByHeight(Plants + name, ctx.Ground(p), h, parent);
                    if (go != null) go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                }
                // 木（縁寄りに数本）。
                int trees = 0;
                for (int i = 0; i < 40 && trees < Mathf.RoundToInt(area.Radius / 5f); i++)
                {
                    float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                    float r = area.Radius - 2f - (float)ctx.Rng.NextDouble() * 4f;
                    Vector3 p = area.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (Blocked(p, 2.5f)) continue;
                    string name = treeNames[ctx.Rng.Next(treeNames.Length)];
                    float h = name.Contains("Shrub") ? 2.5f + (float)ctx.Rng.NextDouble() * 1.5f : 6f + (float)ctx.Rng.NextDouble() * 4f;
                    var go = ctx.SpawnByHeight(Trees + name, ctx.Ground(p) - Vector3.up * 0.2f, h, parent);
                    if (go != null) go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                    trees++;
                }
            }
        }

        // ---------------------------------------------------------------- 灯り

        /// <summary>道の両脇のオベリスク（光の溝入りの石柱）：12m おきに左右交互＝夜でも道筋が分かる。防波堤は柱の列があるので除く。</summary>
        static void PathLights(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            foreach (var path in HarborLayout.Paths)
            {
                if (path.Name == "防波堤") continue;
                float walked = 0f;
                int side = 1;
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    Vector3 d = Flat(b - a);
                    float len = d.magnitude;
                    if (len < 0.01f) continue;
                    d /= len;
                    Vector3 n = Vector3.Cross(Vector3.up, d);
                    for (float t = 6f - walked; t < len; t += 12f)
                    {
                        Vector3 p = a + d * t + n * side * (path.HalfWidth + 1.3f);
                        side = -side;
                        if (KeepOutHit(p, 1f)) continue; // 道の脇なので道の判定は使わず、拠点・塔などだけ避ける
                        var g = ctx.Ground(p);
                        if (g.y < HarborLayout.WaterLevelHigh - 0.2f) continue; // 水に沈む所には置かない
                        BossArenaBuilder.BuildObelisk(ctx, parent, g, 2.6f);
                    }
                    walked = (walked + len) % 12f;
                }
            }
        }

        /// <summary>
        /// 赤く侵された古代の灯：石の台座の上に浮かぶ赤い結晶と、足元を照らす弱い点光源。陸の縁・広場に点々と（夜の港に赤い光の点）。
        /// 道の灯り（シアンのオベリスク）が「行ける道」、赤い灯が「侵された港」＝色で意味を分ける。点光源は多すぎると重いので 16 まで。
        /// </summary>
        static void CorruptedLamps(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            var spots = new List<Vector3>();
            foreach (var area in HarborLayout.Areas)
            {
                if (area.Center == HarborLayout.BellIslandCenter || area.Center == HarborLayout.ShrineCenter) continue;
                int want = area.Radius >= 24f ? 4 : 2;
                int got = 0;
                for (int i = 0; i < 30 && got < want; i++)
                {
                    float a = (i * 137.5f + area.Radius * 7f) * Mathf.Deg2Rad; // 黄金角でばらす（種に依らず毎回同じ）
                    Vector3 p = area.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (area.Radius - 3.5f);
                    if (Blocked(p, 1f)) continue;
                    bool near = false;
                    foreach (var q in spots) if (Flat(p - q).magnitude < 10f) near = true;
                    if (near) continue;
                    spots.Add(p);
                    got++;
                }
            }
            var mat = BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f);
            int lights = 0;
            foreach (var s in spots)
            {
                Vector3 g = ctx.Ground(s);
                var post = ctx.SpawnFit(Pillar, g, new Vector3(0.55f, 1.9f, 0.55f), parent);
                if (post != null) post.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 90f, 0f);
                var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gem.name = "CorruptedLamp";
                Object.DestroyImmediate(gem.GetComponent<BoxCollider>());
                gem.transform.SetParent(parent, true);
                gem.transform.SetPositionAndRotation(g + Vector3.up * 2.45f, Quaternion.Euler(45f, 0f, 45f));
                gem.transform.localScale = new Vector3(0.38f, 0.55f, 0.38f);
                var r = gem.GetComponent<MeshRenderer>();
                BossArenaBuilder.SetupGlowRenderer(r, mat);
                SetGlowColor(r, new Color(3.2f, 0.35f, 0.25f));
                if (lights++ < 16) Light(parent, g + Vector3.up * 2.3f, new Color(1f, 0.32f, 0.25f), 9f, 1.3f);
            }
        }

        /// <summary>
        /// 沖の島影：大きな崖（パックの背景用の崖）を、港を囲む遠い輪（半径 230〜330m）に並べる。海の底から生やすので根元は水に沈む。
        /// 夜の霧で青くかすみ、海の広さと「港の外にも世界がある」感じを出す。祭殿の向こう（北）は少なめにして、ボスの舞台の抜けを残す。
        /// </summary>
        static void DistantIslands(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            for (int i = 0; i < 16; i++)
            {
                float deg = i * 22.5f + (float)ctx.Rng.NextDouble() * 12f;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 90f)) < 18f) continue; // 北（祭殿の向こう）は空ける
                float a = deg * Mathf.Deg2Rad;
                float r = 230f + (float)ctx.Rng.NextDouble() * 100f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, -12f, Mathf.Sin(a) * r);
                string name = "TSI_Background_Cliff_0" + (1 + ctx.Rng.Next(7)) + "A";
                var go = ctx.SpawnByHeight(Rocks + name, p, 40f + (float)ctx.Rng.NextDouble() * 45f, parent);
                if (go == null) continue;
                go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // 遠くて触れない
                foreach (var rr in go.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static bool KeepOutHit(Vector3 p, float margin)
        {
            foreach (var (c, r) in KeepOut) if (Flat(p - c).magnitude < r + margin) return true;
            return false;
        }

        // ---------------------------------------------------------------- 道具

        static void Light(Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        static void SetGlowColor(Renderer r, Color c)
        {
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
    }
}

using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Lantern;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」③a：霧払いの灯籠・灯の足場・赤い霧の壁・沈んだ祠の小島の宝箱を置く（シーンの <c>Lanterns</c> を作り直す）。
    /// 沼の組み立て（MarshBuilder）の中で呼ばれるほか、メニュー <c>Tinker/Chapter3/Build Lanterns</c> で灯籠だけ作り直せる。
    ///
    /// 【灯籠の並び】
    ///   大灯籠 3 つ＝白骨の森・止水の水車場・見捨てられた灯台（灯台の灯そのもの）。3 つ灯すと、霧の炉の祭殿（ボス）の
    ///     入口 2 か所を塞ぐ「赤い霧の壁」が晴れる＝この章の目的（西・東・北東に散らばる 3 つを探して灯す）。
    ///   灯籠 9 つ＝道沿い・浮島・墓所など。灯すと周りが晴れる（道の先・敵・深い穴が見える）。
    ///   残り火の灯籠 3 つ＝東の浮島 → 沼の中の石柱 → 沈んだ祠の小島。灯すと 40 秒だけ周りに「灯の足場」が浮かぶ。
    ///     浮島で 1 つ目を灯す → 足場を渡って石柱の 2 つ目を灯す → 小島へ。帰りは小島の 3 つ目から（石柱でもう一度灯す）。
    /// 【見た目】石の柱＋笠＋籠の中の炎の結晶（AncientGlow、FogLantern が _Color を書く）＋点光源。ToonScapes の石材を使う。
    /// </summary>
    internal static class LanternBuilder
    {
        const string RootName = "Lanterns";
        const string FogRedPath = "Assets/_Dev/ShaderLab/Materials/FogWallRed.mat";

        // ---------------------------------------------------------------- 置き場所（景色の組み立てが避ける）

        /// <summary>沈んだ祠の小島（足場の行き先・宝箱）。MarshLayout の網のエリア。</summary>
        public static readonly Vector3 IsletCenter = new Vector3(54f, 0f, 14f);
        public const float IsletRadius = 5.5f;
        static readonly Vector3 TimedA = new Vector3(35.5f, 0f, -7f);   // 東の浮島の北東の縁
        static readonly Vector3 Column = new Vector3(43f, 0f, 2f);      // 沼の中の石柱（2 つ目の残り火）
        static readonly Vector3 TimedC = IsletCenter + new Vector3(-3.2f, 0f, -2.6f); // 小島の縁（帰りの残り火）
        // 赤い霧の壁：霧の炉の祭殿の入口 2 か所（南の道の端・東の水道橋の道の端）。向き＝道の進む向き（壁は道を横切る）。
        internal static readonly (Vector3 pos, Vector3 dir, float width)[] SealGates =
        {
            (new Vector3(0f, 0f, 111.5f), Vector3.forward, 13f),
            (new Vector3(28.5f, 0f, 134.8f), new Vector3(-34f, 0f, 16f).normalized, 12f),
        };

        struct Site
        {
            public string Id, Label;
            public LanternKind Kind;
            public Vector3 Pos;
            public float Radius;
            public Site(string id, string label, LanternKind kind, Vector3 pos, float radius) { Id = id; Label = label; Kind = kind; Pos = pos; Radius = radius; }
        }

        static Site[] Sites => new[]
        {
            new Site("forest", "白骨の森の大灯籠", LanternKind.Great, MarshLayout.ForestCenter + new Vector3(2f, 0f, 19f), 32f),
            new Site("mill", "止水の水車場の大灯籠", LanternKind.Great, MarshLayout.MillCenter + new Vector3(-5f, 0f, 7f), 30f),
            // 灯台は塔の入口で灯す（灯は塔の頂。FogLantern の炎＝頂の結晶）。
            new Site("lighthouse", "見捨てられた灯台の灯", LanternKind.Great, MarshScenery.LighthouseTower + new Vector3(-3.6f, 0f, -3.6f), 46f),
            new Site("reeds", "葦原の灯籠", LanternKind.Small, new Vector3(-9f, 0f, -108f), 16f),
            new Site("island_w", "西の浮島の灯籠", LanternKind.Small, MarshLayout.IslandWest + new Vector3(-6f, 0f, 6f), 16f),
            new Site("island_e", "東の浮島の灯籠", LanternKind.Small, MarshLayout.IslandEast + new Vector3(2f, 0f, -8f), 16f),
            new Site("island_n", "北の浮島の灯籠", LanternKind.Small, MarshLayout.IslandNorth + new Vector3(-7f, 0f, 2f), 16f),
            new Site("crypt_path", "墓所への道の灯籠", LanternKind.Small, new Vector3(-118f, 0f, 62f), 15f),
            new Site("crypt", "沼底の墓所の灯籠", LanternKind.Small, MarshLayout.CryptCenter + new Vector3(0f, 0f, -6f), 15f),
            new Site("climb", "灯台への坂の灯籠", LanternKind.Small, new Vector3(121f, 0f, 30f), 15f),
            new Site("aqueduct", "水道橋の道の灯籠", LanternKind.Small, new Vector3(56f, 0f, 116f), 15f),
            new Site("shortcut", "北の道の灯籠", LanternKind.Small, new Vector3(5f, 0f, 78f), 15f),
            new Site("ember_a", "残り火の灯籠", LanternKind.Timed, TimedA, 13f),
            new Site("ember_b", "残り火の灯籠", LanternKind.Timed, Column, 13f),
            new Site("ember_c", "残り火の灯籠", LanternKind.Timed, TimedC, 13f),
            // 霧の炉の祭殿の四隅の残り火：ボス戦の第 2 形態で霧が満ちたら、灯した所だけ晴れる（カエルの着地点の予告が見える）。
            new Site("arena_ne", "祭殿の残り火", LanternKind.Timed, MarshLayout.FurnaceCenter + new Vector3(10f, 0f, 9f), 12f),
            new Site("arena_nw", "祭殿の残り火", LanternKind.Timed, MarshLayout.FurnaceCenter + new Vector3(-10f, 0f, 9f), 12f),
            new Site("arena_se", "祭殿の残り火", LanternKind.Timed, MarshLayout.FurnaceCenter + new Vector3(10f, 0f, -9f), 12f),
            new Site("arena_sw", "祭殿の残り火", LanternKind.Timed, MarshLayout.FurnaceCenter + new Vector3(-10f, 0f, -9f), 12f),
        };

        /// <summary>灯の足場の並び（区間ごとに、浮かばせる灯籠の番号）。</summary>
        static (Vector3 from, Vector3 to, int[] lanterns)[] FootholdRuns => new[]
        {
            (TimedA, Column, new[] { 12, 13 }),
            (Column, TimedC, new[] { 13, 14 }),
        };

        /// <summary>景色の組み立て（MarshScenery）が物を置いてはいけない所（灯籠の周り・足場の線・小島）。</summary>
        internal static bool IsReserved(Vector3 p, float margin)
        {
            foreach (var s in Sites) if (Flat(p - s.Pos).magnitude < 2.5f + margin) return true;
            foreach (var (a, b, _) in FootholdRuns) if (DistanceToSegment(p, a, b) < 2.4f + margin) return true;
            if (Flat(p - IsletCenter).magnitude < IsletRadius + 1f + margin) return true;
            foreach (var (gp, _, w) in SealGates) if (Flat(p - gp).magnitude < w * 0.5f + 1.5f + margin) return true;
            return false;
        }

        [MenuItem("Tinker/Chapter3/Build Lanterns")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MarshBuilder.ScenePath) { Debug.LogWarning("[LanternBuilder] 沼のシーン（Chapter3_Marsh）を開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>灯籠一式を置き、GameFlowConfig に登録する（宝箱も）。</summary>
        public static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null || !BossArenaBuilder.KitAvailable())
            {
                Debug.LogWarning("[LanternBuilder] 地形か ToonScapes の素材がありません。灯籠は置きません。");
                return;
            }
            var root = new GameObject(RootName).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(4404));
            var fog = Object.FindFirstObjectByType<MarshFogController>();
            var glow = BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f);

            var lanterns = new List<FogLantern>();
            foreach (var s in Sites)
            {
                Vector3 g = ctx.Ground(s.Pos);
                if (s.Id == "ember_b") g = new Vector3(s.Pos.x, StoneColumn(ctx, root, s.Pos), s.Pos.z);
                lanterns.Add(s.Id == "lighthouse" ? LighthouseLamp(root, s, g, fog)
                    : BuildLantern(ctx, root, s, g, fog, glow));
            }
            var footholds = BuildFootholds(ctx, root, lanterns);
            var seal = BuildSeal(ctx, root, lanterns.FindAll(l => l.Kind == LanternKind.Great).ToArray());
            var chest = BuildIslet(ctx, root, envLayer);

            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.GetComponent<LanternFoothold>() == null) t.gameObject.layer = envLayer;

            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                flow.SetLanterns(lanterns.ToArray(), new[] { seal });
                var so = new SerializedObject(flow);
                var chests = so.FindProperty("_chests");
                chests.arraySize = 1;
                chests.GetArrayElementAtIndex(0).objectReferenceValue = chest;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flow);
            }
            Debug.Log($"[LanternBuilder] 灯籠 {lanterns.Count}・灯の足場 {footholds}・赤い霧の壁 1・宝箱 1 を置きました。");
        }

        // ---------------------------------------------------------------- 灯籠の形

        /// <summary>灯籠 1 基。大灯籠は 2 段の台座＋太い柱＋大きな籠、灯籠は柱＋笠＋籠、残り火は低い火皿。</summary>
        static FogLantern BuildLantern(BossArenaBuilder.Ctx ctx, Transform parent, Site s, Vector3 g, MarshFogController fog, Material glow)
        {
            var root = new GameObject("Lantern_" + s.Id).transform;
            root.SetParent(parent, true);
            root.position = g;
            float scale = s.Kind == LanternKind.Great ? 1.8f : s.Kind == LanternKind.Small ? 1f : 0.7f;
            float postH = s.Kind == LanternKind.Timed ? 0.9f : 2.0f * scale;
            const string Block = BossArenaBuilder.PillarBlock;
            if (s.Kind == LanternKind.Great)
            {
                ctx.SpawnFit(Block, g + Vector3.down * 0.2f, new Vector3(2.8f, 0.6f, 2.8f), root);
                ctx.SpawnFit(Block, g + Vector3.up * 0.4f, new Vector3(2.0f, 0.5f, 2.0f), root);
                g += Vector3.up * 0.9f;
            }
            ctx.SpawnFit(Block, g, new Vector3(0.45f * scale, postH, 0.45f * scale), root);
            Vector3 cage = g + Vector3.up * postH;
            float cageH = s.Kind == LanternKind.Timed ? 0.25f : 0.9f * scale;
            float cageW = s.Kind == LanternKind.Timed ? 0.9f : 0.75f * scale;
            ctx.SpawnFit(Block, cage, new Vector3(cageW + 0.15f, 0.12f, cageW + 0.15f), root); // 籠の底（残り火は火皿）
            if (s.Kind != LanternKind.Timed)
            {
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        ctx.SpawnFit(Block, cage + new Vector3(x, 0f, z) * cageW * 0.45f, new Vector3(0.09f * scale, cageH, 0.09f * scale), root);
                ctx.SpawnFit(Block, cage + Vector3.up * cageH, new Vector3(cageW * 1.5f, 0.18f * scale, cageW * 1.5f), root); // 笠
            }
            // 炎の結晶。
            var flame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flame.name = "Flame";
            Object.DestroyImmediate(flame.GetComponent<BoxCollider>());
            flame.transform.SetParent(root, true);
            float fs = s.Kind == LanternKind.Timed ? 0.3f : 0.32f * scale;
            flame.transform.SetPositionAndRotation(cage + Vector3.up * (s.Kind == LanternKind.Timed ? 0.3f : cageH * 0.5f + 0.06f), Quaternion.Euler(45f, 0f, 45f));
            flame.transform.localScale = new Vector3(fs, fs * 1.4f, fs);
            var fr = flame.GetComponent<MeshRenderer>();
            BossArenaBuilder.SetupGlowRenderer(fr, glow);
            var light = AddLight(root, flame.transform.position, s.Kind == LanternKind.Great ? 18f : s.Kind == LanternKind.Small ? 10f : 7f);

            // 晴れの中心は炎の少し下（球の中心が高いと地面まで届きにくい）。
            var center = new GameObject("ClearCenter").transform;
            center.SetParent(root, true);
            center.position = ctx.Ground(s.Pos) + Vector3.up * 1f;
            var interact = new GameObject("Interact").transform;
            interact.SetParent(root, true);
            interact.position = g;
            var lantern = root.gameObject.AddComponent<FogLantern>();
            lantern.Configure(s.Id, s.Label, s.Kind, s.Radius, 40f, fog, interact, center, new Renderer[] { fr }, light);
            // 当たり判定（柱）。
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.radius = s.Kind == LanternKind.Great ? 1.2f : 0.35f;
            col.height = postH + 1f;
            col.center = new Vector3(0f, (postH + 1f) * 0.5f, 0f);
            return lantern;
        }

        /// <summary>灯台の灯：塔の入口で灯し、炎は塔の頂の結晶（景色の組み立てが置いた LighthouseLamp_Unlit）。晴れの中心は丘の上。</summary>
        static FogLantern LighthouseLamp(Transform parent, Site s, Vector3 g, MarshFogController fog)
        {
            var root = new GameObject("Lantern_" + s.Id).transform;
            root.SetParent(parent, true);
            root.position = g;
            Renderer lamp = null;
            var scenery = GameObject.Find("MarshScenery");
            if (scenery != null)
                foreach (var r in scenery.GetComponentsInChildren<Renderer>(true))
                    if (r.gameObject.name == "LighthouseLamp_Unlit") { lamp = r; break; }
            Vector3 top = lamp != null ? lamp.transform.position : MarshScenery.LighthouseTower + Vector3.up * 40f;
            var light = AddLight(root, top + Vector3.up * 0.5f, 70f);
            var center = new GameObject("ClearCenter").transform;
            center.SetParent(root, true);
            center.position = new Vector3(MarshScenery.LighthouseTower.x, g.y + 2f, MarshScenery.LighthouseTower.z);
            var lantern = root.gameObject.AddComponent<FogLantern>();
            lantern.Configure(s.Id, s.Label, s.Kind, s.Radius, 40f, fog, root, center, lamp != null ? new[] { lamp } : new Renderer[0], light);
            return lantern;
        }

        static Light AddLight(Transform parent, Vector3 pos, float range)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.62f, 0.32f);
            l.range = range;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        /// <summary>沼の中の石柱（2 つ目の残り火の台）：深い沼の底から立つ太い石の柱、上面は水面の上 0.3m。上面の高さを返す。</summary>
        static float StoneColumn(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 p)
        {
            Vector3 g = ctx.Ground(p);
            const float top = 0.3f;
            float h = top - g.y + 0.3f;
            var go = ctx.SpawnFit(BossArenaBuilder.PillarBlock, g + Vector3.down * 0.3f, new Vector3(2.6f, h, 2.6f), parent);
            if (go != null)
            {
                go.name = "EmberColumn";
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // 伸ばした石材の当たり判定は使わない
            }
            // 乗れる上面（自前の箱）。
            var col = new GameObject("EmberColumnCollider");
            col.transform.SetParent(parent, true);
            col.transform.position = new Vector3(p.x, top - h * 0.5f, p.z);
            col.AddComponent<BoxCollider>().size = new Vector3(2.5f, h, 2.5f);
            return top;
        }

        // ---------------------------------------------------------------- 灯の足場

        /// <summary>区間ごとに、2m おきに直径 2.4m の石（重なり気味＝歩いて渡れる）。石柱・小島の縁の手前は空ける。</summary>
        static int BuildFootholds(BossArenaBuilder.Ctx ctx, Transform parent, List<FogLantern> lanterns)
        {
            var group = new GameObject("Footholds").transform;
            group.SetParent(parent, true);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/MarshProp.mat");
            var amber = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/AncientGlowAmber.mat")
                        ?? BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f);
            int count = 0;
            foreach (var (from, to, ids) in FootholdRuns)
            {
                var src = new FogLantern[ids.Length];
                for (int i = 0; i < ids.Length; i++) src[i] = lanterns[ids[i]];
                Vector3 d = Flat(to - from);
                float len = d.magnitude;
                for (float t = 1.8f; t < len - 1.4f; t += 2f)
                {
                    Vector3 p = Flat(from) + d.normalized * t;
                    p.y = 0.22f; // 上面＝水面の上 0.22m
                    Foothold(group, p, src, stoneMat, amber, count++);
                }
            }
            return count;
        }

        static void Foothold(Transform parent, Vector3 p, FogLantern[] lanterns, Material stoneMat, Material glow, int index)
        {
            var root = new GameObject("Foothold_" + index).transform;
            root.SetParent(parent, true);
            root.position = p;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);
            var stone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stone.name = "Stone";
            Object.DestroyImmediate(stone.GetComponent<Collider>());
            stone.transform.SetParent(visual, false);
            stone.transform.localPosition = new Vector3(0f, -0.6f, 0f);
            stone.transform.localScale = new Vector3(2.4f, 0.6f, 2.4f); // 高さ 1.2m（上面＝root の高さ）
            stone.transform.localRotation = Quaternion.Euler(0f, index * 37f, 0f);
            var sr = stone.GetComponent<MeshRenderer>();
            sr.sharedMaterial = stoneMat;
            var rune = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rune.name = "Rune";
            Object.DestroyImmediate(rune.GetComponent<Collider>());
            rune.transform.SetParent(visual, false);
            rune.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            rune.transform.localScale = new Vector3(1.3f, 0.02f, 1.3f); // 上面に刻まれた灯の輪
            var rr = rune.GetComponent<MeshRenderer>();
            BossArenaBuilder.SetupGlowRenderer(rr, glow);
            // 当たり判定は浮いている時だけ（LanternFoothold が切り替える）。上面の高さに合わせた平たい箱。
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.3f, 0f);
            box.size = new Vector3(2.2f, 0.6f, 2.2f);
            var foothold = root.gameObject.AddComponent<LanternFoothold>();
            foothold.Configure(lanterns, visual, box, rr);
        }

        // ---------------------------------------------------------------- 赤い霧の壁

        static LanternSeal BuildSeal(BossArenaBuilder.Ctx ctx, Transform parent, FogLantern[] greats)
        {
            var root = new GameObject("RedFogSeal").transform;
            root.SetParent(parent, true);
            var gates = new List<TinkerTinker.Boss.FogGate>();
            foreach (var (pos, dir, width) in SealGates)
            {
                Vector3 g = ctx.Ground(pos);
                var gateRoot = new GameObject("SealGate").transform;
                gateRoot.SetParent(root, true);
                gateRoot.position = g;
                // 道の幅いっぱい・高さ 10m の赤い霧。板は道を横切る向き（板の正面＝道の進む向き）。
                // 下端は地面の下 1.5m から（縁のぼかしで下端が浮いて見えないように）。
                var gate = BossArenaBuilder.BuildFogGate(gateRoot, g + Vector3.down * 1.5f, width, 11.5f);
                gate.transform.rotation = Quaternion.LookRotation(Flat(dir));
                var r = gate.GetComponent<Renderer>();
                r.sharedMaterial = RedFogMaterial(r.sharedMaterial);
                gates.Add(gate);
                // 両脇に崩れた石柱（片方は高く、片方は折れて低い）。
                Vector3 side = Vector3.Cross(Vector3.up, Flat(dir));
                for (int s = -1; s <= 1; s += 2)
                    ctx.SpawnFit(BossArenaBuilder.PillarBlock, ctx.Ground(pos + side * s * (width * 0.5f + 0.6f)), new Vector3(1.2f, s < 0 ? 7f : 3.8f, 1.2f), gateRoot);
            }
            var seal = root.gameObject.AddComponent<LanternSeal>();
            seal.Configure("赤い霧", "赤い霧が晴れていく\n霧の炉の祭殿への道が開いた", gates.ToArray(), greats);
            return seal;
        }

        internal static Material RedFogMaterial(Material src)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(FogRedPath);
            if (m == null)
            {
                m = new Material(src);
                AssetDatabase.CreateAsset(m, FogRedPath);
            }
            m.SetColor("_Color", new Color(1.9f, 0.35f, 0.25f, 1f));
            m.SetFloat("_Scanlines", 0f); // 古代の障壁ではなく、渦巻く赤い霧
            m.SetFloat("_NoiseScale", 2.2f);
            m.SetFloat("_EdgeFade", 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 沈んだ祠の小島

        /// <summary>小島：崩れた祠（低い石垣の輪と 2 本の柱）と宝箱（命の灯片）。</summary>
        static TreasureChest BuildIslet(BossArenaBuilder.Ctx ctx, Transform parent, int envLayer)
        {
            var root = new GameObject("SunkenShrine").transform;
            root.SetParent(parent, true);
            Vector3 c = ctx.Ground(IsletCenter);
            for (int i = 0; i < 4; i++)
            {
                float deg = 30f + i * 90f;
                Vector3 o = Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, ctx.Ground(IsletCenter + o * 3.4f), new Vector3(0.8f, i % 2 == 0 ? 3.2f : 1.4f, 0.8f), root);
            }
            Vector3 facing = Flat(TimedC - IsletCenter).normalized;
            return TreasureBuilder.BuildChest(ctx, root, "ch3_sunken_shrine", TreasureKind.Vitality, c + facing * 0.5f, facing, TreasureBuilder.GoldMaterial(), envLayer);
        }

        // ---------------------------------------------------------------- 道具

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 q = new Vector2(p.x, p.z), aa = new Vector2(a.x, a.z), bb = new Vector2(b.x, b.z);
            Vector2 ab = bb - aa;
            float t = Mathf.Clamp01(Vector2.Dot(q - aa, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (q - (aa + ab * t)).magnitude;
        }
    }
}

using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」のシーンを組み立てる（メニュー <c>Tinker/Chapter4/Build Jungle Scene</c>）。①土台の段：地形・大河・灯火台・物語・草。
    ///
    /// 初回は第 3 章のシーンを複製し、沼の物（地形・水・霧・灯籠・景色・拠点・武将・カエル・言伝・部隊）を消す。
    /// 潮の仕組み（Tide）は残して「水位が動かない大河」に設定し直す（裂け目の底へ落ちたら最寄りの陸へ戻す＝2 章の深みと同じ）。
    /// 夜の環境音（Jungle Night Humid…）は第 3 章のまま＝密林の夜にそのまま合う。
    /// 寺院の機構（歯車・回る床・上下する橋）・景色・敵・刀の武将・ヘビは後の段（②〜）で足す。毎回、地形は網から作り直す。
    /// </summary>
    public static class JungleBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter4_Jungle.unity";
        const string SourceScenePath = "Assets/_Dev/Scenes/Chapter3_Marsh.unity";
        const string StagePath = "Assets/_Dev/Features/Story/Data/Chapter4_JungleTemple.asset";
        const string EnvFolder = "Assets/_Dev/Environment/Chapter4";
        const string TerrainDataPath = EnvFolder + "/JungleTerrainData.asset";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string TerrainName = "JungleTerrain";
        const string WaterName = "JungleRiver";
        const string BonfireRoot = "Bonfires";

        static readonly Vector3 TerrainOrigin = new Vector3(-220f, -10f, -220f);
        static readonly Vector3 TerrainSize = new Vector3(440f, 90f, 440f);

        /// <summary>第 3 章の物で、密林では消す物（シーンの直下の名前）。</summary>
        static readonly string[] StripNames =
        {
            "MarshTerrain", "MarshWater", "MarshFog", "MarshScenery", "Lanterns", "BaseCamps", "CampRules", "General_Nebula",
            "FieldSquads", "FurnaceArena", "Boss_SciFiFrog", "HintMessages", "GruntProjectiles", "MarshExtras", "Bonfires",
        };

        [MenuItem("Tinker/Chapter4/Build Jungle Scene")]
        public static void Build()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty) EditorSceneManager.SaveScene(active);
            else EditorSceneManager.SaveOpenScenes();
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (fresh && !AssetDatabase.CopyAsset(SourceScenePath, ScenePath))
            {
                Debug.LogError("[JungleBuilder] 第 3 章のシーンを複製できませんでした。");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (fresh) Strip();

            var terrain = BuildTerrain(out bool newData);
            BuildWater();
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var bonfires = BuildBonfires(terrain, envLayer);
            ConfigureSystems(bonfires);
            TempleArchitecture.Build(envLayer); // 寺院の建物（石積みの基壇・回廊・塔＝立体の探索）
            TempleMechanismBuilder.Build(terrain, envLayer); // ②寺院の機構（跳ね橋・大歯車・水車・鐘・月の回廊の扉）
            JungleEncounterBuilder.Build(envLayer); // ③拠点（封印の拠点）・封石・雑魚の群れ・刀の武将
            JungleBossBuilder.Build(terrain); // ④祭壇の岩山のボス部屋と蛇神ナーガラジャ
            JungleScenery.Build(terrain, envLayer); // 建物の外の森・下草・夜の明かり（建物の当たり判定と拠点を避けて置く）
            JungleExtrasBuilder.Build(terrain, envLayer); // 宝箱（登った先・降りた先）と地面の言伝
            ConfigureTide(terrain);
            ConfigureAtmosphere();
            BuildGrass(terrain);
            PlacePlayer(terrain);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(ScenePath);

            if (newData) EditorApplication.delayCall += PaintLater; // 新しい TerrainData の塗りは次の更新で（保存の再読み込みで消えるため）
            else Paint(terrain);
            JungleLayout.Network.LogSteepPaths(terrain);
            Debug.Log("[JungleBuilder] 第 4 章「密林の寺院」の土台（地形・大河・灯火台・物語・草）を組み立てました。");
        }

        // ---------------------------------------------------------------- 沼の物を消す

        static void Strip()
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (System.Array.IndexOf(StripNames, root.name) >= 0) Object.DestroyImmediate(root);
            // 雑魚の群れ：今は湧かない（③で密林の種類と拠点を入れる）。霧も無い。
            var horde = Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>();
            if (horde != null)
            {
                var so = new SerializedObject(horde);
                so.FindProperty("_variants").arraySize = 0;
                so.FindProperty("_bases").arraySize = 0;
                so.FindProperty("_prefab").objectReferenceValue = null;
                var squads = so.FindProperty("_squads");
                if (squads != null) squads.arraySize = 0;
                var fog = so.FindProperty("_fog");
                if (fog != null) fog.objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---------------------------------------------------------------- 地形

        static Terrain BuildTerrain(out bool newData)
        {
            if (!AssetDatabase.IsValidFolder(EnvFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter4");
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            newData = data == null;
            if (newData)
            {
                data = new TerrainData { heightmapResolution = 513, alphamapResolution = 512, baseMapResolution = 512 };
                data.size = TerrainSize;
                data.terrainLayers = new[]
                {
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Grass.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Dirt.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Rock.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Chapter2/Harbor_Sand.terrainlayer"),
                };
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }

            // 高さ：網の外（崖・大河の裂け目）から始めて、網で段・道を作る。
            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    Vector3 world = TerrainOrigin + new Vector3((float)x / (res - 1) * TerrainSize.x, 0f, (float)z / (res - 1) * TerrainSize.z);
                    heights[z, x] = Mathf.Clamp01((JungleLayout.Outside(world, 0f) - TerrainOrigin.y) / TerrainSize.y);
                }
            JungleLayout.Network.Shape(heights, TerrainOrigin, TerrainSize);
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            var go = GameObject.Find(TerrainName);
            if (go == null) go = Terrain.CreateTerrainGameObject(data);
            go.name = TerrainName;
            go.transform.position = TerrainOrigin;
            var terrain = go.GetComponent<Terrain>();
            terrain.terrainData = data;
            go.GetComponent<TerrainCollider>().terrainData = data;
            terrain.materialTemplate = TerrainMaterial();
            terrain.drawInstanced = false;
            terrain.basemapDistance = 2000f;
            terrain.detailObjectDistance = 0f;
            terrain.treeDistance = 0f;
            return terrain;
        }

        /// <summary>
        /// 密林の地面の色（ToonTerrain の複製）：深い緑の下草（レイヤー 0）・湿った土の道（1）・苔むした崖の岩（2）・
        /// 風化した寺院の石畳（3）。夜の月明かりで沈まないよう、苔の緑は少し明るめ・石畳は白っぽい灰緑。
        /// </summary>
        static Material TerrainMaterial()
        {
            string path = Mat + "ToonTerrainJungle.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonTerrain.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonTerrain"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_GrassColor", new Color(0.17f, 0.32f, 0.15f));
            m.SetColor("_GrassColorDark", new Color(0.10f, 0.22f, 0.11f));
            m.SetColor("_DirtColor", new Color(0.30f, 0.23f, 0.15f));
            m.SetColor("_RockColor", new Color(0.26f, 0.30f, 0.22f)); // 0.17 では夜の崖の影が真っ黒になった
            m.SetColor("_SandColor", new Color(0.44f, 0.45f, 0.38f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static void PaintLater()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var go = GameObject.Find(TerrainName);
            if (go == null) return;
            Paint(go.GetComponent<Terrain>());
        }

        /// <summary>
        /// 塗り：歩ける所＝下草（まだら）、寺院の段＝石畳（中庭は半分ほど草に呑まれる）、道＝土、
        /// 崖（傾斜 40° 以上）・裂け目の壁＝苔むした岩、崖の上の平らな所＝下草（後の段で木を茂らせる）、裂け目の底＝岩。
        /// </summary>
        static void Paint(Terrain terrain)
        {
            var data = terrain.terrainData;
            int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
            if (layers < 4) { Debug.LogWarning("[JungleBuilder] 地形のレイヤーが 4 つありません。"); return; }
            var alpha = new float[h, w, layers];
            var net = JungleLayout.Network;
            Vector3 origin = terrain.GetPosition();
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (z + 0.5f) / h;
                    Vector3 world = origin + new Vector3(u * data.size.x, 0f, v * data.size.z);
                    float current = terrain.SampleHeight(world) + origin.y;
                    float steep = data.GetSteepness(u, v);
                    net.Walkability(world, current, out float walk, out _);
                    float land = Mathf.SmoothStep(0f, 1f, walk);

                    // 寺院の石畳：外回廊に囲まれた敷地（縁 4m で草へ）。
                    float stone = JungleLayout.StoneAmount(world);
                    // 石畳の割れ目から草：ノイズで所々を草に（中庭ほど多く）。
                    float n = Mathf.PerlinNoise(world.x * 0.08f + 19f, world.z * 0.08f + 37f);
                    stone *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.45f, n + (stone > 0.7f ? 0.15f : 0f)));
                    // 大広間の床は全部石（草のレイヤーが無い＝揺れる草が屋内に生えない）。
                    if (JungleLayout.InsideHall(world, 0.5f)) stone = 1f;

                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 42f, steep));
                    if (current < JungleLayout.WaterLevel + 0.5f) rock = 1f; // 濠・涸れた水路の底
                    float grassW = (1f - rock) * (1f - stone * land);
                    alpha[z, x, 0] = grassW;
                    alpha[z, x, 2] = rock;
                    alpha[z, x, 3] = (1f - rock) * stone * land;
                    alpha[z, x, 1] = 0f;
                    float sum = alpha[z, x, 0] + alpha[z, x, 2] + alpha[z, x, 3];
                    if (sum > 0f) { alpha[z, x, 0] /= sum; alpha[z, x, 2] /= sum; alpha[z, x, 3] /= sum; }
                }
            net.PaintPaths(terrain, alpha, 1);
            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        // ---------------------------------------------------------------- 大河の水面

        static void BuildWater()
        {
            var go = GameObject.Find(WaterName);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Plane);
                go.name = WaterName;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.transform.position = new Vector3(0f, JungleLayout.WaterLevel, 0f);
            go.transform.localScale = new Vector3(60f, 1f, 60f); // 600m＝地方全体（見えるのは裂け目の底だけ）
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = WaterMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>大河の水（ToonWater の複製）：深い青緑、流れのある波、白い泡。</summary>
        static Material WaterMaterial()
        {
            string path = Mat + "ToonWaterJungle.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonWater.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonWater"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_ShallowColor", new Color(0.12f, 0.34f, 0.30f, 0.80f));
            m.SetColor("_DeepColor", new Color(0.02f, 0.10f, 0.11f, 0.96f));
            m.SetFloat("_DepthMid", 1.2f);
            m.SetFloat("_DepthSoftness", 0.6f);
            m.SetFloat("_DepthMax", 4f);
            m.SetColor("_FoamColor", new Color(0.75f, 0.85f, 0.82f, 1f));
            m.SetFloat("_FoamDistance", 0.35f);
            m.SetFloat("_WaveHeight", 0.06f);
            m.SetFloat("_WaveSpeed", 0.9f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 灯火台・仕組み・物語

        static Bonfire[] BuildBonfires(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(BonfireRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(BonfireRoot).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(41));
            var list = new List<Bonfire>();
            foreach (var (name, pos) in JungleLayout.Bonfires)
                list.Add(BonfireBuilder.BuildOne(ctx, root, name, ctx.Ground(pos), envLayer));
            return list.ToArray();
        }

        static void ConfigureSystems(Bonfire[] bonfires)
        {
            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                SetArray(so.FindProperty("_bonfires"), bonfires);
                foreach (var name in new[] { "_doors", "_chests", "_lightPuzzles", "_gates", "_messages", "_cranes", "_lanterns" })
                {
                    var p = so.FindProperty(name);
                    if (p != null) p.arraySize = 0;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var stageConfig = Object.FindFirstObjectByType<StageConfig>();
            if (stageConfig != null)
            {
                var so = new SerializedObject(stageConfig);
                so.FindProperty("_stage").objectReferenceValue = Stage();
                so.FindProperty("_openingMovie").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var net = JungleLayout.Network;
                var so = new SerializedObject(nav);
                so.FindProperty("_showMap").boolValue = true;
                so.FindProperty("_hasPlain").boolValue = false;
                so.FindProperty("_mapCenter").vector2Value = new Vector2(0f, 0f);
                so.FindProperty("_mapHalfExtent").floatValue = 215f;
                SetVectors(so.FindProperty("_mapAreas"), net.MapAreas());
                SetVectors(so.FindProperty("_mapSegments"), net.MapSegments());
                so.FindProperty("_bases").arraySize = 0;
                SetArray(so.FindProperty("_bonfires"), bonfires);
                so.FindProperty("_general").objectReferenceValue = null;
                so.FindProperty("_bossGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>大河の仕組み：潮の仕組みを「水位が動かない川」に設定し直し、裂け目へ落ちた時に戻る点（陸の上）を用意する。</summary>
        static void ConfigureTide(Terrain terrain)
        {
            var tideGo = GameObject.Find("Tide");
            if (tideGo == null) tideGo = new GameObject("Tide");
            var config = tideGo.GetComponent<TinkerTinker.Tide.TideConfig>();
            if (config == null) config = tideGo.AddComponent<TinkerTinker.Tide.TideConfig>();
            var water = GameObject.Find(WaterName);
            config.Configure(JungleLayout.TideSettings(), water != null ? water.transform : null, null, null, null, 0f,
                             new TinkerTinker.Tide.SluiceTower[0]);
            config.ConfigureFlood(null, 0f);

            var points = new List<Vector3>();
            void Add(Vector3 c)
            {
                Vector3 g = c;
                g.y = terrain.SampleHeight(c) + terrain.GetPosition().y;
                if (g.y > JungleLayout.WaterLevel + 1f) points.Add(g);
            }
            foreach (var a in JungleLayout.Areas)
            {
                Add(a.Center);
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI / 4f;
                    Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.5f);
                }
            }
            foreach (var path in JungleLayout.Paths)
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                    for (float t = 0f; t <= len; t += 6f) Add(Vector3.Lerp(a, b, len > 0f ? t / len : 0f));
                }
            config.ConfigureLandPoints(points.ToArray());
            EditorUtility.SetDirty(config);
        }

        /// <summary>
        /// 夜の明るさ（このシーンの SkyAtmosphere＝空の色は共有でも、環境光の強さはシーンごと）：環境光 0.65 → 2.0（1.5 でも影の崖が真っ黒だった）。
        /// 段の崖の間の深い道は月明かりが届かず、崖の面が真っ黒・木の形も見えなかった（2026-10-20 の Play）。
        /// </summary>
        static void ConfigureAtmosphere()
        {
            var sa = Object.FindFirstObjectByType<SkyAtmosphere>();
            if (sa == null) return;
            var so = new SerializedObject(sa);
            so.FindProperty("_ambientIntensity").floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sa);
        }

        static void BuildGrass(Terrain terrain)
        {
            var go = GameObject.Find("GrassField");
            if (go == null) go = new GameObject("GrassField");
            var grass = go.GetComponent<GrassField>();
            if (grass == null) grass = go.AddComponent<GrassField>();
            var so = new SerializedObject(grass);
            so.FindProperty("_terrain").objectReferenceValue = terrain;
            so.FindProperty("_material").objectReferenceValue = GrassMaterial();
            so.FindProperty("_heightRange").vector2Value = new Vector2(0.5f, 1.15f); // 密林の深い下草
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            so.FindProperty("_interactor").objectReferenceValue = player != null ? player.transform : null;
            so.FindProperty("_grassLayer").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grass);
        }

        /// <summary>密林の下草（ToonGrass の複製）：先端は濃く瑞々しい緑（湿地の枯れたオリーブ色と見分ける）。</summary>
        static Material GrassMaterial()
        {
            string path = Mat + "ToonGrassJungle.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonGrass.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonGrass"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_TipColor", new Color(0.30f, 0.50f, 0.20f));
            m.SetFloat("_TipPower", 1.1f);
            m.SetFloat("_ColorVariation", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void PlacePlayer(Terrain terrain)
        {
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            if (player == null) return;
            Vector3 p = JungleLayout.PlayerStart;
            p.y = terrain.SampleHeight(p) + terrain.GetPosition().y + 0.05f;
            player.transform.SetPositionAndRotation(p, Quaternion.identity); // 北＝寺院を向く
        }

        /// <summary>第 4 章の物語のデータ（あらすじ・灯火の声・地名）。文の磨き込みは⑤で。</summary>
        static StageDefinition Stage()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(StagePath);
            bool created = s == null;
            if (created) s = ScriptableObject.CreateInstance<StageDefinition>();
            s.RegionId = "ch4";
            s.ChapterLabel = "第四章";
            s.Title = "密林の寺院";
            s.OpeningLines = new[]
            {
                "密林の奥、千年の根に呑まれた石の寺院がある。",
                "古代の技師たちは、その回廊と塔に歯車を仕込み、蛇神をまつる祭壇を守らせた。",
                "いま、寺院の楔は赤い光の封印に閉ざされ、濠の跳ね橋は上がったまま動かない。",
                "灯守は、蔦に覆われた参道へ踏み入った。",
            };
            s.GreetingSpeaker = "灯火の声";
            s.GreetingLines = new[]
            {
                "この寺院は、登って攻めるものだ。",
                "屋根も、根も、塔の縁も、すべてが道になる。",
                "まずは西の廃塔の大歯車で、濠の跳ね橋を下ろせ。",
            };
            // 地名（重なる所は狭い方を先に）。
            s.Areas = new[]
            {
                Area("苔むした参道口", "蔦に呑まれた寺院の入口", JungleLayout.EntranceCenter, 16f),
                Area("根に呑まれた小寺院", "大樹が抱く石の祠", JungleLayout.SmallTempleCenter, 22f),
                Area("西の廃塔", "寺院を動かす大歯車", JungleLayout.GearTowerCenter, 24f),
                Area("僧院の大伽藍", "柱の林に沈む、僧たちの消えた堂", JungleLayout.MonasteryHallCenter, 26f),
                Area("涸れた水路", "水の絶えた古い水路", JungleLayout.SluiceCenter, 20f),
                Area("蛇神の祭壇", "赤い光の源", JungleLayout.AltarCenter, 30f),
                Area("散らばる遺跡", "密林に沈む石の群れ", JungleLayout.RuinFieldCenter, 40f),
                Area("寺院の敷地", "外回廊に囲まれた聖域", JungleLayout.EnclosureCenter, 60f),
            };
            s.ClearTitle = "蛇神は鎮まった";
            s.AllBasesCapturedText = "寺院の守りが崩れた";
            // 第 4 章の結末：全 6 章のうち 4 つ目。四つの地は祓ったが、残る二つの地（海と火の山）にまだ赤い光が燃えている＝「つづく」で締める。
            // 結末のあとは祠へ戻り、第 5・6 章の門は閉じたまま（まだ渡れない）。
            s.EndingLines = new[]
            {
                "祭壇の赤い光は消え、蛇神は石の眠りに還った。",
                "寺院の歯車は千年ぶりに静かに止まり、根の下で光が水色に揺れる。",
                "草原も、港も、湿地も、密林も。四つの地の赤い光は祓われた。",
                "だが、嵐の海の彼方と、火を噴く山の奥で、赤い光はなお燃えている。",
                "灯守は次の灯を求め、祠へと還る。",
                "つづく",
            };
            s.NextScenePath = "Assets/_Dev/Scenes/Hub.unity";
            s.FirstScenePath = "Assets/_Dev/Scenes/Dev.unity";
            if (created) AssetDatabase.CreateAsset(s, StagePath);
            else EditorUtility.SetDirty(s);
            return s;
        }

        static StoryArea Area(string name, string subtitle, Vector3 center, float radius) =>
            new StoryArea { Name = name, Subtitle = subtitle, Center = center, Radius = radius };

        static void SetArray(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        static void SetVectors(SerializedProperty prop, Vector4[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).vector4Value = items[i];
        }

        static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}

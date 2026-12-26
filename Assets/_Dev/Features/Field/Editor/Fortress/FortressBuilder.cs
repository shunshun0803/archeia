using System.Collections.Generic;
using TinkerTinker.CombatVfx;
using TinkerTinker.Fortress;
using TinkerTinker.GameFlow;
using TinkerTinker.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章「嵐の海上要塞」のシーンを組み立てる（メニュー <c>Tinker/Chapter5/Build Fortress Scene</c>）。①土台の段：
    /// 地形・海・要塞の建物・灯火台・嵐の空（雨・稲光）・物語・地図。何度実行しても同じ結果（決定的・作り直し可）。
    ///
    /// 初回は第 4 章のシーンを複製し、密林の物（地形・川・寺院・機構・景色・拠点・機騎士・ヘビ・言伝・部隊・草）を消す。
    /// PlayerControllerScope が探す部品（群れ・チュートリアル・道しるべ・物語・潮など）は中身を空にして残す。
    /// 落雷の仕組み・拠点・雑魚・機騎士・サメは後の段（②〜）で足す。①は「見た目と歩ける地形」まで。
    /// 【海】網の外は深い海（-9m）。潮の仕組み（Tide）の深み判定を「水位が動かない海」に設定し、落ちたら最寄りの陸へ戻す（第 2 章と同じ）。
    /// </summary>
    public static class FortressBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter5_Fortress.unity";
        const string SourceScenePath = "Assets/_Dev/Scenes/Chapter4_Jungle.unity";
        const string StagePath = "Assets/_Dev/Features/Story/Data/Chapter5_StormFortress.asset";
        const string EnvFolder = "Assets/_Dev/Environment/Chapter5";
        const string TerrainDataPath = EnvFolder + "/FortressTerrainData.asset";
        const string LookProfilePath = EnvFolder + "/Chapter5 Look Profile.asset";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string TerrainName = "FortressTerrain";
        const string WaterName = "StormSea";
        const string BonfireRoot = "Bonfires";

        /// <summary>第 4 章の物で、要塞では消す物（シーンの直下の名前）。</summary>
        static readonly string[] StripNames =
        {
            "JungleTerrain", "JungleRiver", "Bonfires", "TempleArchitecture", "TempleMechanisms", "BaseCamps", "JungleSeals",
            "General_Shiranui", "FieldSquads", "JungleScenery", "JungleExtras", "HintMessages", "AltarArena", "Boss_SciFiSnake", "GrassField",
        };

        [MenuItem("Tinker/Chapter5/Build Fortress Scene")]
        public static void Build()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty) EditorSceneManager.SaveScene(active);
            else EditorSceneManager.SaveOpenScenes();
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (fresh && !AssetDatabase.CopyAsset(SourceScenePath, ScenePath))
            {
                Debug.LogError("[FortressBuilder] 第 4 章のシーンを複製できませんでした。");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (fresh) Strip();
            if (!AssetDatabase.IsValidFolder(EnvFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter5");

            var terrain = BuildTerrain(out bool newData);
            BuildWater();
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var bonfires = BuildBonfires(terrain, envLayer);
            ConfigureSystems(bonfires);
            FortressArchitecture.Build(terrain, envLayer); // 要塞の建物（城壁・歩廊・塔・暗渠・避雷針の塔と電線）
            ConfigureTide(terrain);
            ConfigureStorm();   // 空・光・雨・稲光・音
            FortressMechanismBuilder.Build(terrain, envLayer); // ②：電線・昇降機・雷を呼ぶ避雷針・南門・秘密の通路・宝箱・言伝
            PlacePlayer(terrain);
            FortressEncounterBuilder.Build(); // ③：拠点（嵐・避雷針・水際）・雑魚（雷槍兵）・二刀の機騎士・部隊
            FortressBossBuilder.Build(terrain, envLayer); // ④：嵐の祭壇（避雷針・島・呼び針・水）と最後のボス「嵐牙の番人テュポーン」（サメ）
            FortressExtrasBuilder.Build(terrain, envLayer); // ⑤：寄り道の灯火台・宝箱（物語は Stage()、言伝は Mechanisms が書く）
            FortressDressing.Build(terrain, envLayer);     // 飾り：主ルートの敷石と灯籠・戦場の遮蔽物と廃墟

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(ScenePath);

            if (newData) EditorApplication.delayCall += PaintLater; // 新しい TerrainData の塗りは次の更新で（保存の再読み込みで消えるため）
            else Paint(terrain);
            FortressLayout.Network.LogSteepPaths(terrain);
            Debug.Log("[FortressBuilder] 第 5 章「嵐の海上要塞」の土台（地形・海・建物・灯火台・嵐・物語）を組み立てました。");
        }


        /// <summary>
        /// 地形から飾りまでの「マップ部分だけ」を組み直す（海・嵐の空・雨・プレイヤーの位置は触らない）。2026-11-28 のマップ作り直し用。
        /// 順番は固定：地形 → 灯火台 → 建物 → 潮 → 仕掛け → 拠点・雑魚 → ボス（仕掛けの後）→ 寄り道 → 物語 → 飾り。
        /// </summary>
        [MenuItem("Tinker/Chapter5/Rebuild Fortress Map (No Storm)")]
        public static void RebuildMap()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) { Debug.LogWarning("[FortressBuilder] 第 5 章のシーンを開いてから実行してください。"); return; }
            EditorSceneManager.SaveScene(scene);
            var terrain = BuildTerrain(out bool newData);
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var bonfires = BuildBonfires(terrain, envLayer);
            ConfigureSystems(bonfires);
            FortressArchitecture.Build(terrain, envLayer);
            ConfigureTide(terrain);
            FortressMechanismBuilder.Build(terrain, envLayer);
            FortressEncounterBuilder.Build();
            FortressBossBuilder.Build(terrain, envLayer);
            FortressExtrasBuilder.Build(terrain, envLayer);
            Stage();
            FortressDressing.Build(terrain, envLayer);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (newData) EditorApplication.delayCall += PaintLater; else Paint(terrain);
            FortressLayout.Network.LogSteepPaths(terrain);
            Debug.Log("[FortressBuilder] マップ部分（地形・建物・仕掛け・拠点・ボス・寄り道・飾り）を組み直しました。");
        }
        // ---------------------------------------------------------------- 密林の物を消す

        static void Strip()
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (System.Array.IndexOf(StripNames, root.name) >= 0) Object.DestroyImmediate(root);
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
            // 第 4 章の残響の領域（大伽藍・祭壇）は要塞では要らない。
            var sound = Object.FindFirstObjectByType<TinkerTinker.Audio.SoundSystem>();
            if (sound != null)
            {
                var zones = sound.transform.Find("ReverbZones");
                if (zones != null) Object.DestroyImmediate(zones.gameObject);
            }
        }

        // ---------------------------------------------------------------- 地形

        static Terrain BuildTerrain(out bool newData)
        {
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            newData = data == null;
            if (newData)
            {
                data = new TerrainData { heightmapResolution = 513, alphamapResolution = 512, baseMapResolution = 512 };
                data.size = FortressLayout.TerrainSize;
                data.terrainLayers = new[]
                {
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Grass.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Dirt.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Rock.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Chapter2/Harbor_Sand.terrainlayer"),
                };
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }

            Vector3 origin = FortressLayout.TerrainOrigin, size = FortressLayout.TerrainSize;
            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    Vector3 world = origin + new Vector3((float)x / (res - 1) * size.x, 0f, (float)z / (res - 1) * size.z);
                    heights[z, x] = Mathf.Clamp01((FortressLayout.Outside(world, 0f) - origin.y) / size.y);
                }
            FortressLayout.Network.Shape(heights, origin, size);
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            var go = GameObject.Find(TerrainName);
            if (go == null) go = Terrain.CreateTerrainGameObject(data);
            go.name = TerrainName;
            go.transform.position = origin;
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

        /// <summary>要塞の地面の色（ToonTerrain の複製）：濡れた灰青の石畳（レイヤー 3）・暗い濡れた道（1）・海藻と苔（0）・黒い岩（2）。</summary>
        static Material TerrainMaterial()
        {
            string path = Mat + "ToonTerrainFortress.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonTerrain.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonTerrain"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_GrassColor", new Color(0.13f, 0.21f, 0.19f));
            m.SetColor("_GrassColorDark", new Color(0.08f, 0.14f, 0.14f));
            m.SetColor("_DirtColor", new Color(0.20f, 0.21f, 0.24f));
            m.SetColor("_RockColor", new Color(0.15f, 0.17f, 0.21f));
            m.SetColor("_SandColor", new Color(0.30f, 0.33f, 0.39f));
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

        /// <summary>塗り：歩ける所＝石畳（ところどころ海藻と苔）、道＝濡れた土、傾斜 32° 以上と海の底＝黒い岩。</summary>
        static void Paint(Terrain terrain)
        {
            var data = terrain.terrainData;
            int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
            if (layers < 4) { Debug.LogWarning("[FortressBuilder] 地形のレイヤーが 4 つありません。"); return; }
            var alpha = new float[h, w, layers];
            var net = FortressLayout.Network;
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
                    float n = Mathf.PerlinNoise(world.x * 0.07f + 19f, world.z * 0.07f + 37f);
                    float weed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.8f, n)) * 0.6f; // 石畳の割れ目の海藻・苔
                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 40f, steep));
                    if (current < FortressLayout.WaterLevel + 0.3f) rock = 1f; // 海の底・水際
                    float stone = (1f - rock) * land;
                    alpha[z, x, 3] = stone * (1f - weed);
                    alpha[z, x, 0] = stone * weed + (1f - rock) * (1f - land) * 0.0f;
                    alpha[z, x, 2] = rock + (1f - rock) * (1f - land);
                    alpha[z, x, 1] = 0f;
                    float sum = alpha[z, x, 0] + alpha[z, x, 2] + alpha[z, x, 3];
                    if (sum > 0f) { alpha[z, x, 0] /= sum; alpha[z, x, 2] /= sum; alpha[z, x, 3] /= sum; }
                }
            net.PaintPaths(terrain, alpha, 1);
            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        // ---------------------------------------------------------------- 嵐の海

        static void BuildWater()
        {
            var go = GameObject.Find(WaterName);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Plane);
                go.name = WaterName;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.transform.position = new Vector3(0f, FortressLayout.WaterLevel, 0f);
            go.transform.localScale = new Vector3(120f, 1f, 120f); // 1200m＝水平線まで
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = WaterMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>嵐の海（ToonWater の複製）：暗い藍、高く荒い波（波高 0.5m・波長 14m）、広く出る泡。</summary>
        static Material WaterMaterial()
        {
            string path = Mat + "ToonWaterStorm.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonWater.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonWater"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_ShallowColor", new Color(0.07f, 0.16f, 0.20f, 0.88f));
            m.SetColor("_DeepColor", new Color(0.012f, 0.035f, 0.06f, 0.98f));
            m.SetFloat("_DepthMid", 2.2f);
            m.SetFloat("_DepthSoftness", 1.2f);
            m.SetFloat("_DepthMax", 8f);
            m.SetColor("_HorizonColor", new Color(0.10f, 0.12f, 0.17f, 1f));
            m.SetFloat("_FresnelPower", 3f);
            m.SetColor("_FoamColor", new Color(0.82f, 0.88f, 0.94f, 1f));
            m.SetFloat("_FoamDistance", 1.6f);       // 岸の泡を広く（荒れた海）
            m.SetFloat("_FoamNoiseScale", 1.7f);
            m.SetFloat("_FoamSpeed", 0.9f);
            m.SetFloat("_RefractionStrength", 0.03f);
            m.SetFloat("_WaveHeight", 0.55f);
            m.SetFloat("_WaveLength", 14f);
            m.SetFloat("_WaveSpeed", 2.2f);
            m.SetColor("_SpecColor", new Color(0.5f, 0.62f, 0.85f, 1f));
            m.SetFloat("_SpecSize", 0.975f);
            m.SetFloat("_RippleScale", 0.9f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 灯火台・仕組み・物語

        static Bonfire[] BuildBonfires(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(BonfireRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(BonfireRoot).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(51));
            var list = new List<Bonfire>();
            foreach (var (name, pos) in FortressLayout.Bonfires)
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
                foreach (var name in new[] { "_doors", "_chests", "_lightPuzzles", "_gates", "_messages", "_cranes", "_lanterns", "_mechanisms", "_templeGates" })
                {
                    var p = so.FindProperty(name);
                    if (p != null && p.isArray) p.arraySize = 0;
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
                var net = FortressLayout.Network;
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

        /// <summary>海の仕組み：潮の仕組みを「水位が動かない海」に設定し直し、深みに落ちた時に戻る点（陸の上）を用意する。</summary>
        static void ConfigureTide(Terrain terrain)
        {
            var tideGo = GameObject.Find("Tide");
            if (tideGo == null) tideGo = new GameObject("Tide");
            var config = tideGo.GetComponent<TinkerTinker.Tide.TideConfig>();
            if (config == null) config = tideGo.AddComponent<TinkerTinker.Tide.TideConfig>();
            var water = GameObject.Find(WaterName);
            config.Configure(FortressLayout.TideSettings(), water != null ? water.transform : null, null, null, null, 0f,
                             new TinkerTinker.Tide.SluiceTower[0]);
            config.ConfigureFlood(null, 0f);

            var points = new List<Vector3>();
            void Add(Vector3 c)
            {
                Vector3 g = c;
                g.y = terrain.SampleHeight(c) + terrain.GetPosition().y;
                if (g.y > FortressLayout.WaterLevel + 1f) points.Add(g);
            }
            foreach (var a in FortressLayout.Areas)
            {
                Add(a.Center);
                // 島の縁に近い輪（0.85）も入れる：海に落ちた時に「いちばん近い陸」が遠い島の中心側へ飛ばされないように。
                for (int k = 0; k < 12; k++)
                {
                    float ang = k * Mathf.PI / 6f;
                    Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.5f);
                    Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.85f);
                }
            }
            foreach (var path in FortressLayout.Paths)
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                    for (float t = 0f; t <= len; t += 6f) Add(Vector3.Lerp(a, b, len > 0f ? t / len : 0f));
                }
            config.ConfigureLandPoints(points.ToArray());
            EditorUtility.SetDirty(config);
        }

        // ---------------------------------------------------------------- 嵐の空・光・雨・稲光・音

        /// <summary>
        /// 嵐の夜：空（低く重い暗い雲・月はほとんど見えない）・月のライト（弱く冷たい）・濃い霧・暗く青い仕上げ（シーン専用の Volume）・雨・稲光・雨の環境音。
        /// 共有のアセット（ToonSky.mat・Global Volume のプロファイル）は書き換えず、要塞専用の複製を使う。
        /// </summary>
        static void ConfigureStorm()
        {
            // --- 空：ToonSky の複製（ToonSkyStorm.mat）を SkyAtmosphere に差す。
            const string skyPath = Mat + "ToonSkyStorm.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonSky.mat");
                sky = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonSky"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetColor("_ZenithColor", new Color(0.020f, 0.026f, 0.045f));
            sky.SetColor("_HorizonColor", new Color(0.085f, 0.100f, 0.135f));
            sky.SetColor("_GroundColor", new Color(0.03f, 0.036f, 0.05f));
            sky.SetFloat("_HorizonHeight", 0.55f);
            sky.SetFloat("_SunSize", 0.0002f);       // 月はほぼ見えない（雲に隠れている）
            sky.SetFloat("_SunGlow", 0.04f);
            sky.SetFloat("_HorizonWarmth", 0f);
            sky.SetColor("_CloudColor", new Color(0.14f, 0.16f, 0.21f));
            sky.SetColor("_CloudShadowColor", new Color(0.03f, 0.035f, 0.05f));
            sky.SetFloat("_CloudCoverage", 0.92f);   // 空一面の厚い雲
            sky.SetFloat("_CloudSoftness", 0.22f);
            sky.SetFloat("_CloudScale", 0.8f);
            sky.SetFloat("_CloudSpeed", 0.045f);     // 流れが速い
            sky.SetFloat("_CloudOpacity", 1f);
            EditorUtility.SetDirty(sky);

            var atmo = Object.FindFirstObjectByType<SkyAtmosphere>();
            if (atmo != null)
            {
                var so = new SerializedObject(atmo);
                so.FindProperty("_skyMaterial").objectReferenceValue = sky;
                so.FindProperty("_fogEnabled").boolValue = true;
                so.FindProperty("_fogDensity").floatValue = 0.0125f;   // 雨と海霧で遠くが沈む
                so.FindProperty("_fogColorScale").floatValue = 1f;
                so.FindProperty("_ambientIntensity").floatValue = 1.7f; // 暗すぎて道が見えないのを避ける
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(atmo);
            }

            // --- 月のライト：弱く冷たい（雲越し）。向きは南西の低め＝波と城壁の面に陰影が出る。
            var sun = FindSun();
            if (sun != null)
            {
                sun.color = new Color(0.52f, 0.64f, 0.92f);
                sun.intensity = 0.55f;
                sun.transform.rotation = Quaternion.Euler(34f, 205f, 0f);
                sun.shadows = LightShadows.Soft;
                EditorUtility.SetDirty(sun);
            }

            BuildLookVolume();

            // --- 雨（カメラ追従の粒）。
            var rainGo = GameObject.Find("StormRain");
            if (rainGo != null) Object.DestroyImmediate(rainGo);
            rainGo = new GameObject("StormRain");
            var rain = rainGo.AddComponent<StormRain>();
            var rso = new SerializedObject(rain);
            rso.FindProperty("_material").objectReferenceValue = RainMaterial();
            rso.ApplyModifiedPropertiesWithoutUndo();

            // --- 稲光（見た目だけ）。遠くの空の稲妻の線は LightningBolts を同じ物に付けて使う。
            var lgo = GameObject.Find("StormLightning");
            if (lgo != null) Object.DestroyImmediate(lgo);
            lgo = new GameObject("StormLightning");
            var bolts = lgo.AddComponent<LightningBolts>();
            var bso = new SerializedObject(bolts);
            bso.FindProperty("_material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Mat + "Lightning.mat");
            bso.ApplyModifiedPropertiesWithoutUndo();
            var lightning = lgo.AddComponent<StormLightning>();
            var lso = new SerializedObject(lightning);
            lso.FindProperty("_sun").objectReferenceValue = sun;
            lso.FindProperty("_bolts").objectReferenceValue = bolts;
            lso.FindProperty("_thunder").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Leohpaz/RPG_Essentials_Free/8_Atk_Magic_SFX/18_Thunder_02.wav");
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- 道中の音：雨の環境音（草原の風・虫の声の代わり）。暗渠の残響（石の廊下）。
            var sound = Object.FindFirstObjectByType<TinkerTinker.Audio.SoundSystem>();
            if (sound != null)
            {
                var sso = new SerializedObject(sound);
                sso.FindProperty("_exploreOverride").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ARPG Effects/Sound/rain_loop.wav");
                sso.ApplyModifiedPropertiesWithoutUndo();
                var old = sound.transform.Find("ReverbZones");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var root = new GameObject("ReverbZones").transform;
                root.SetParent(sound.transform, false);
                foreach (var (name, p) in new[] { ("Culvert_A", new Vector3(-88f, 3f, -98f)), ("Culvert_B", new Vector3(-74f, 3f, -136f)), ("Culvert_C", new Vector3(-50f, 3f, -162f)), ("Culvert_D", new Vector3(-24f, 3f, -178f)) })
                {
                    var z = new GameObject(name);
                    z.transform.SetParent(root, false);
                    z.transform.position = p;
                    z.AddComponent<TinkerTinker.Audio.AudioReverbArea>().Configure(TinkerTinker.Audio.AudioReverbArea.AreaShape.Sphere,
                        TinkerTinker.Audio.ReverbPreset.StoneCorridor, Vector3.one, 20f, 5f);
                }
            }
        }

        static Light FindSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        static Material RainMaterial()
        {
            string path = Mat + "StormRain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "SparkParticle.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Unlit/SparkParticle"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Intensity", 1.3f);
            m.SetFloat("_Softness", 1.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>要塞専用の仕上げ（Look Volume・優先度 5）。暗い灰青・彩度を落とす・冷たい影・強めの暗角と粒子・稲光でも白飛びしすぎない Bloom。</summary>
        static void BuildLookVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, LookProfilePath);
            }
            Tonemapping tm = Get<Tonemapping>(profile);
            tm.mode.Override(TonemappingMode.Neutral);
            ColorAdjustments ca = Get<ColorAdjustments>(profile);
            ca.postExposure.Override(0.7f);
            ca.contrast.Override(14f);
            ca.saturation.Override(-22f);
            WhiteBalance wb = Get<WhiteBalance>(profile);
            wb.temperature.Override(-14f);
            wb.tint.Override(2f);
            ShadowsMidtonesHighlights smh = Get<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.90f, 0.97f, 1.10f, 0.06f));
            smh.midtones.Override(new Vector4(0.98f, 1f, 1.04f, 0f));
            smh.highlights.Override(new Vector4(0.98f, 1.0f, 1.04f, 0f));
            smh.shadowsStart.Override(0f);
            smh.shadowsEnd.Override(0.35f);
            smh.highlightsStart.Override(0.55f);
            smh.highlightsEnd.Override(1f);
            Vignette vg = Get<Vignette>(profile);
            vg.intensity.Override(0.34f);
            vg.smoothness.Override(0.5f);
            FilmGrain fg = Get<FilmGrain>(profile);
            fg.type.Override(FilmGrainLookup.Thin2);
            fg.intensity.Override(0.2f);
            fg.response.Override(0.8f);
            Bloom bl = Get<Bloom>(profile);
            bl.threshold.Override(1.0f);
            bl.intensity.Override(1.3f);
            bl.scatter.Override(0.7f);
            bl.highQualityFiltering.Override(true);
            EditorUtility.SetDirty(profile);
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();

            var go = GameObject.Find("Look Volume");
            if (go == null)
            {
                go = new GameObject("Look Volume");
                var baseVol = GameObject.Find("Global Volume");
                if (baseVol != null) go.transform.SetParent(baseVol.transform.parent);
            }
            var vol = go.GetComponent<Volume>();
            if (vol == null) vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.weight = 1f;
            vol.sharedProfile = profile;
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            // 前回の保存で部品の実体が失われている（null）項目は捨てる。
            profile.components.RemoveAll(x => x == null);
            if (!profile.TryGet(out T c)) c = profile.Add<T>(true);
            // 部品はプロファイルのサブアセットとして保存されないと、次の読み込みで消える（今回の MissingReference の原因）。
            if (!AssetDatabase.Contains(c)) AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ---------------------------------------------------------------- 始まりの位置・物語

        static void PlacePlayer(Terrain terrain)
        {
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            if (player == null) return;
            Vector3 p = FortressLayout.PlayerStart;
            p.y = terrain.SampleHeight(p) + terrain.GetPosition().y + 0.05f;
            player.transform.SetPositionAndRotation(p, Quaternion.identity); // 北＝要塞を向く
        }

        /// <summary>
        /// 灯火の声の語りかけ（目覚めの後の字幕）。この章の遊び方の軸（嵐の目・避雷針・電線）を先に教え、最初の目的地で終わる。
        /// </summary>
        internal static readonly string[] GreetingLines =
        {
            "この要塞は、嵐とともに動いている。",
            "空の暗い渦が嵐の目だ。雷はその下に集まる。地面に青白い円が出たら、すぐ離れろ。",
            "仕掛けの横には避雷針がある。前で ↑ / G を押して雷を呼べば、門も昇降機も動く。電線は、剣で滑って渡れる。",
            "まずは目の前の南門だ。横の避雷針で雷を呼び、門を開けろ。",
        };

        /// <summary>
        /// 地名（入ると上寄りに出る）。**重なる所は狭い方を先に**並べる（最初に当たった物が出る）。
        /// 大きな島の中に細い堤道や通路があるので、堤道・暗渠・坂を島より前に置く。
        /// </summary>
        internal static StoryArea[] StoryAreas() => new[]
        {
            Area("上陸の桟橋", "嵐の海に突き出た石の船着き場", FortressLayout.PierCenter, 17f),
            Area("外海壁の堤道", "桟橋から要塞へ続く長い石の堤", new Vector3(5f, 3.2f, -150f), 22f),
            Area("暗渠", "雷の落ちない暗い通路", new Vector3(-62f, 1.2f, -152f), 24f),
            Area("内郭への大坂", "要塞の中心へ登る坂", new Vector3(-14f, 8.5f, -36f), 14f),
            Area("祭壇への長い堤道", "嵐の祭壇へ続く細い堤", new Vector3(8f, 10f, 80f), 30f),
            Area("祭壇の手前の小島", "嵐の祭壇の門前", FortressLayout.AltarGateCenter, 14f),
            Area("嵐の祭壇", "赤い光の源", FortressLayout.AltarCenter, 30f),
            Area("灯台の岩", "千年灯り続けた塔", FortressLayout.LighthouseCenter, 18f),
            Area("西の砲台", "海を睨む古い大砲", FortressLayout.BatteryCenter, 26f),
            Area("東の船渠", "船を直した工房", FortressLayout.DockCenter, 26f),
            Area("封印の宝物庫", "雷で封じられた小部屋", FortressLayout.VaultCenter, 12f),
            Area("東の岩棚", "波に洗われる寄り道", FortressLayout.EastLedgeCenter, 12f),
            Area("内郭", "要塞の中心", FortressLayout.KeepCenter, 34f),
            Area("下の稜堡の中庭", "要塞の入口の広場", FortressLayout.CourtyardCenter, 42f),
        };

        /// <summary>第 5 章の物語のデータ（あらすじ・灯火の声・地名・結末）を作る／更新する。</summary>
        internal static StageDefinition Stage()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(StagePath);
            bool created = s == null;
            if (created) s = ScriptableObject.CreateInstance<StageDefinition>();
            s.RegionId = "ch5";
            s.ChapterLabel = "第五章";
            s.Title = "嵐の海上要塞";
            s.OpeningLines = new[]
            {
                "荒れる海のただなかに、古代アルケイアの要塞が島々に分かれて浮かんでいる。",
                "嵐の夜ごと、雷が要塞の避雷針に落ち、その電気で門も昇降機も動いた。",
                "いま、塔の光は赤く染まり、雷は敵にも味方にも降りそそぐ。",
                "灯守は小舟を降り、濡れた桟橋に立った。",
            };
            s.GreetingSpeaker = "灯火の声";
            s.GreetingLines = (string[])GreetingLines.Clone();
            s.Areas = StoryAreas();
            s.ClearTitle = "嵐は鎮まった";
            s.AllBasesCapturedText = "要塞の守りが崩れた";
            s.EndingLines = (string[])FortressBossBuilder.EndingLines.Clone(); // 第 6 章（南の火山）への手がかりを含む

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

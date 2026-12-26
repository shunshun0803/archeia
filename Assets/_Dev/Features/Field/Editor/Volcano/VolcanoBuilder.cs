using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Story;
using TinkerTinker.Volcano;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」のシーンを組み立てる（メニュー <c>Tinker/Chapter6/Build Volcano Scene</c>）。①土台の段：
    /// 地形（火口の縁から炉の底へ降りるらせん）・溶岩の湖・灯火台・暗い赤橙の煙の空・灰と火の粉・物語・地図・仕掛けの予約地。
    /// 何度実行しても同じ結果（決定的・作り直し可）。
    ///
    /// 初回は第 5 章のシーンを複製し、要塞の物（地形・海・要塞の建物・仕掛け・拠点・機騎士・サメ・部隊・言伝・雨・稲光）を消す。
    /// PlayerControllerScope が探す部品（群れ・チュートリアル・道しるべ・物語・潮など）は中身を空にして残す。
    /// 拠点・雑魚・機騎士・ヘルキャット・溶岩の満ち引きは後の段（②〜⑤）で足す。①は「見た目と歩ける地形」まで。
    /// 【溶岩】網の外は深い溶岩の湖（-9m）。潮の仕組み（Tide）の深み判定を「水位が動かない湖」に設定し、落ちたら最寄りの陸へ戻す
    ///   （第 5 章の海と同じ）。TODO(②)：溶岩に触れた時の小さなダメージと、炉の鼓動の満ち引き。
    /// 【未実行】このクラスは書いただけで、エディタでの実行はまだ（Unity を開いて Build Volcano Scene を実行する）。
    /// </summary>
    public static class VolcanoBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter6_Volcano.unity";
        const string SourceScenePath = "Assets/_Dev/Scenes/Chapter5_Fortress.unity";
        const string StagePath = "Assets/_Dev/Features/Story/Data/Chapter6_VolcanoFurnace.asset";
        const string EnvFolder = "Assets/_Dev/Environment/Chapter6";
        const string TerrainDataPath = EnvFolder + "/VolcanoTerrainData.asset";
        const string LookProfilePath = EnvFolder + "/Chapter6 Look Profile.asset";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string TerrainName = "VolcanoTerrain";
        const string WaterName = "LavaSea";
        const string BonfireRoot = "Bonfires";
        const string HooksRoot = "VolcanoHooks";
        const string AshName = "VolcanoAsh";

        /// <summary>第 5 章の物で、火山では消す物（シーンの直下の名前）。</summary>
        static readonly string[] StripNames =
        {
            "FortressTerrain", "StormSea", "Bonfires", "FortressArchitecture", "FortressMechanisms", "FortressExtras",
            "BaseCamps", "General_Tempesta", "FieldSquads", "HintMessages", "SharkArena", "Boss_SciFiShark",
            "StormRain", "StormLightning",
        };

        [MenuItem("Tinker/Chapter6/Build Volcano Scene")]
        public static void Build()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty) EditorSceneManager.SaveScene(active);
            else EditorSceneManager.SaveOpenScenes();
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (fresh && !AssetDatabase.CopyAsset(SourceScenePath, ScenePath))
            {
                Debug.LogError("[VolcanoBuilder] 第 5 章のシーンを複製できませんでした。");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (fresh) Strip();
            if (!AssetDatabase.IsValidFolder(EnvFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter6");

            var terrain = BuildTerrain(out bool newData);
            BuildLava();
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var bonfires = BuildBonfires(terrain, envLayer);
            ConfigureSystems(bonfires);
            ConfigureTide(terrain);
            ConfigureAtmosphere();   // 空・光・Look Volume・灰と火の粉・音
            BuildHooks(terrain);     // ②〜⑤ の仕掛けの予約地（空のオブジェクト）
            VolcanoArchitectureBuilder.Build(terrain, envLayer); // 大建築（巨門・列柱城壁・溶岩架橋・巨大坩堝・決戦巨柱・補給所）
            VolcanoMechanismBuilder.Build(terrain, envLayer);    // ② 炉の火の祭壇・扉・言伝
            VolcanoEncounterBuilder.Build();                     // ③ 拠点・雑魚・使徒ヴルカン・拠点外の部隊
            VolcanoBossBuilder.Build(terrain, envLayer);         // ④ 炉心の祭壇・2連戦ボス（オルトロス → アルケウス）
            VolcanoExtrasBuilder.Build();                        // ⑤ 宝箱・近道の扉・言伝
            PlacePlayer(terrain);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(ScenePath);

            if (newData) EditorApplication.delayCall += PaintLater; // 新しい TerrainData の塗りは次の更新で（保存の再読み込みで消えるため）
            else Paint(terrain);
            VolcanoLayout.Network.LogSteepPaths(terrain);
            Debug.Log("[VolcanoBuilder] 第 6 章「溶岩の火山炉」の土台（地形・溶岩・灯火台・空・灰と火の粉・物語・予約地）を組み立てました。");
        }

        // ---------------------------------------------------------------- 要塞の物を消す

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
            // 第 5 章の残響の領域（暗渠）は火山では要らない。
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
                data.size = VolcanoLayout.TerrainSize;
                data.terrainLayers = new[]
                {
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Grass.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Dirt.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Rock.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Chapter2/Harbor_Sand.terrainlayer"),
                };
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }

            Vector3 origin = VolcanoLayout.TerrainOrigin, size = VolcanoLayout.TerrainSize;
            data.size = size;
            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    Vector3 world = origin + new Vector3((float)x / (res - 1) * size.x, 0f, (float)z / (res - 1) * size.z);
                    heights[z, x] = Mathf.Clamp01((VolcanoLayout.Outside(world, 0f) - origin.y) / size.y);
                }
            VolcanoLayout.Network.Shape(heights, origin, size);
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

        /// <summary>火山の地面の色（ToonTerrain の複製）：灰（レイヤー 0）・煤けた道（1）・黒い玄武岩（2）・焼けた石畳（3）。TODO：光る亀裂。</summary>
        static Material TerrainMaterial()
        {
            string path = Mat + "ToonTerrainVolcano.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonTerrain.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonTerrain"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_GrassColor", new Color(0.21f, 0.19f, 0.19f));      // 灰
            m.SetColor("_GrassColorDark", new Color(0.12f, 0.105f, 0.105f)); // 灰のまだらの濃い方
            m.SetColor("_DirtColor", new Color(0.11f, 0.095f, 0.09f));      // 煤けた道
            m.SetColor("_RockColor", new Color(0.065f, 0.06f, 0.07f));      // 黒い玄武岩
            m.SetColor("_SandColor", new Color(0.30f, 0.23f, 0.19f));       // 焼けた石畳（熱で赤茶けた）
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

        /// <summary>塗り：歩ける所＝焼けた石畳（ところどころ灰）、道＝煤けた土、傾斜 32° 以上と溶岩の底＝黒い岩、すり鉢の壁＝灰。</summary>
        static void Paint(Terrain terrain)
        {
            var data = terrain.terrainData;
            int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
            if (layers < 4) { Debug.LogWarning("[VolcanoBuilder] 地形のレイヤーが 4 つありません。"); return; }
            var alpha = new float[h, w, layers];
            var net = VolcanoLayout.Network;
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
                    float ashPatch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.78f, n)) * 0.55f; // 石畳に積もった灰
                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(32f, 42f, steep));
                    if (current < VolcanoLayout.LavaLevel + 0.4f) rock = 1f; // 溶岩の湖の底・水際
                    float stone = (1f - rock) * land;
                    alpha[z, x, 3] = stone * (1f - ashPatch);
                    alpha[z, x, 0] = stone * ashPatch + (1f - rock) * (1f - land); // 網の外のなだらかな所（すり鉢の壁）は灰
                    alpha[z, x, 2] = rock;
                    alpha[z, x, 1] = 0f;
                    float sum = alpha[z, x, 0] + alpha[z, x, 2] + alpha[z, x, 3];
                    if (sum > 0f) { alpha[z, x, 0] /= sum; alpha[z, x, 2] /= sum; alpha[z, x, 3] /= sum; }
                }
            net.PaintPaths(terrain, alpha, 1);
            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        // ---------------------------------------------------------------- 溶岩の湖

        static void BuildLava()
        {
            var go = GameObject.Find(WaterName);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Plane);
                go.name = WaterName;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.transform.position = new Vector3(0f, VolcanoLayout.LavaLevel, 0f);
            go.transform.localScale = new Vector3(60f, 1f, 60f); // 600m＝すり鉢の外壁まで（外は岩の壁なので 1200m は要らない）
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = VolcanoMechanismBuilder.LavaMaterial(pool: false);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }


        // ---------------------------------------------------------------- 灯火台・仕組み・物語

        static Bonfire[] BuildBonfires(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(BonfireRoot);
            if (old != null) Object.DestroyImmediate(old);
            // 無双×ローグライトのノンストップ進行に統一するため、第 6 章では灯火台を置かない
            // （回復は拠点制圧・レベルアップ・ボス撃破の自動回復と雫補充で賄う）。
            return System.Array.Empty<Bonfire>();
        }

        static void ConfigureSystems(Bonfire[] bonfires)
        {
            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                SetArray(so.FindProperty("_bonfires"), bonfires);
                foreach (var name in new[] { "_doors", "_chests", "_lightPuzzles", "_gates", "_messages", "_cranes", "_lanterns", "_seals", "_mechanisms", "_templeGates" })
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
                var net = VolcanoLayout.Network;
                var so = new SerializedObject(nav);
                so.FindProperty("_showMap").boolValue = true;
                so.FindProperty("_hasPlain").boolValue = false;
                so.FindProperty("_mapCenter").vector2Value = new Vector2(0f, 0f);
                so.FindProperty("_mapHalfExtent").floatValue = 155f;
                SetVectors(so.FindProperty("_mapAreas"), net.MapAreas());
                SetVectors(so.FindProperty("_mapSegments"), net.MapSegments());
                so.FindProperty("_bases").arraySize = 0;
                SetArray(so.FindProperty("_bonfires"), bonfires);
                so.FindProperty("_general").objectReferenceValue = null;
                so.FindProperty("_bossGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>溶岩の仕組み：潮の仕組みを「水位が動かない湖」に設定し直し、溶岩に落ちた時に戻る点（陸の上）を用意する。</summary>
        static void ConfigureTide(Terrain terrain)
        {
            var tideGo = GameObject.Find("Tide");
            if (tideGo == null) tideGo = new GameObject("Tide");
            var config = tideGo.GetComponent<TinkerTinker.Tide.TideConfig>();
            if (config == null) config = tideGo.AddComponent<TinkerTinker.Tide.TideConfig>();
            var lava = GameObject.Find(WaterName);
            config.Configure(VolcanoLayout.TideSettings(), lava != null ? lava.transform : null, null, null, null, 0f,
                             new TinkerTinker.Tide.SluiceTower[0]);
            config.ConfigureFlood(null, 0f);

            var points = new List<Vector3>();
            void Add(Vector3 c)
            {
                Vector3 g = c;
                g.y = terrain.SampleHeight(c) + terrain.GetPosition().y;
                if (g.y > VolcanoLayout.LavaLevel + 1f) points.Add(g);
            }
            foreach (var a in VolcanoLayout.Areas)
            {
                Add(a.Center);
                // 島の縁に近い輪も入れる：溶岩に落ちた時に「いちばん近い陸」が遠い島の中心側へ飛ばされないように。
                for (int k = 0; k < 12; k++)
                {
                    float ang = k * Mathf.PI / 6f;
                    Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.5f);
                    Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.85f);
                }
            }
            foreach (var path in VolcanoLayout.Paths)
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                    for (float t = 0f; t <= len; t += 6f) Add(Vector3.Lerp(a, b, len > 0f ? t / len : 0f));
                }
            config.ConfigureLandPoints(points.ToArray());
            EditorUtility.SetDirty(config);
        }

        // ---------------------------------------------------------------- 空・光・灰と火の粉・音

        /// <summary>
        /// 火山の空気：暗い赤橙の煙の空・溶岩に照らされた暖色のライト・赤橙の濃い霧・熱を帯びた仕上げ（シーン専用の Volume）・灰と火の粉・火の環境音。
        /// 共有のアセット（ToonSky.mat・Global Volume のプロファイル）は書き換えず、火山専用の複製を使う。
        /// </summary>
        static void ConfigureAtmosphere()
        {
            // --- 空：ToonSky の複製（ToonSkyVolcano.mat）を SkyAtmosphere に差す。
            const string skyPath = Mat + "ToonSkyVolcano.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonSky.mat");
                sky = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonSky"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetColor("_ZenithColor", new Color(0.040f, 0.016f, 0.016f));
            sky.SetColor("_HorizonColor", new Color(0.46f, 0.150f, 0.055f)); // 地平線は溶岩の照り返しの橙
            sky.SetColor("_GroundColor", new Color(0.09f, 0.03f, 0.02f));
            sky.SetFloat("_HorizonHeight", 0.5f);
            sky.SetFloat("_SunSize", 0.0004f);       // 太陽は噴煙に隠れてほぼ見えない
            sky.SetFloat("_SunGlow", 0.06f);
            sky.SetFloat("_HorizonWarmth", 1f);
            sky.SetColor("_CloudColor", new Color(0.26f, 0.10f, 0.07f));      // 赤黒い噴煙
            sky.SetColor("_CloudShadowColor", new Color(0.05f, 0.02f, 0.02f));
            sky.SetFloat("_CloudCoverage", 0.9f);    // 空一面の噴煙
            sky.SetFloat("_CloudSoftness", 0.28f);
            sky.SetFloat("_CloudScale", 0.9f);
            sky.SetFloat("_CloudSpeed", 0.02f);      // ゆっくり渦巻く
            sky.SetFloat("_CloudOpacity", 1f);
            EditorUtility.SetDirty(sky);

            var atmo = Object.FindFirstObjectByType<SkyAtmosphere>();
            if (atmo != null)
            {
                var so = new SerializedObject(atmo);
                so.FindProperty("_skyMaterial").objectReferenceValue = sky;
                so.FindProperty("_fogEnabled").boolValue = true;
                so.FindProperty("_fogDensity").floatValue = 0.0055f;   // 煙と熱気で遠くが赤橙に沈む（0.0095 では火口の縁から炉の底が見えなかった）
                so.FindProperty("_fogColorScale").floatValue = 0.55f;  // 明るい橙の霧だと全体が橙一色に溶けたので暗く
                so.FindProperty("_ambientIntensity").floatValue = 1.6f; // 暗すぎて道が見えないのを避ける
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(atmo);
            }

            // --- 光：溶岩の照り返しの暖色。向きは低めで、斜面と石畳の面に陰影が出る。
            var sun = FindSun();
            if (sun != null)
            {
                sun.color = new Color(1.0f, 0.50f, 0.26f);
                sun.intensity = 1.0f;
                sun.transform.rotation = Quaternion.Euler(34f, 160f, 0f);
                sun.shadows = LightShadows.Soft;
                EditorUtility.SetDirty(sun);
            }

            BuildLookVolume();

            // --- 第 5 章の雨・稲光が残っていたら消す（Strip は初回だけなので、作り直しの時のため）。
            foreach (var n in new[] { "StormRain", "StormLightning" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            // --- 灰と火の粉（カメラ追従の粒）。
            var ashGo = GameObject.Find(AshName);
            if (ashGo != null) Object.DestroyImmediate(ashGo);
            ashGo = new GameObject(AshName);
            var ash = ashGo.AddComponent<VolcanoAsh>();
            var aso = new SerializedObject(ash);
            aso.FindProperty("_emberMaterial").objectReferenceValue = ParticleMaterial("VolcanoEmber.mat", 3.0f, 1.6f);
            aso.FindProperty("_ashMaterial").objectReferenceValue = ParticleMaterial("VolcanoAsh.mat", 1.1f, 2.0f);
            aso.ApplyModifiedPropertiesWithoutUndo();

            // --- 道中の音：火の燃える環境音（草原の風・虫の声の代わり）。
            var sound = Object.FindFirstObjectByType<TinkerTinker.Audio.SoundSystem>();
            if (sound != null)
            {
                var sso = new SerializedObject(sound);
                sso.FindProperty("_exploreOverride").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ARPG Effects/Sound/fire_loop.wav");
                sso.ApplyModifiedPropertiesWithoutUndo();
                var old = sound.transform.Find("ReverbZones");
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
        }

        static Light FindSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        /// <summary>灰・火の粉の粒の材質（SparkParticle の複製）。</summary>
        static Material ParticleMaterial(string file, float intensity, float softness)
        {
            string path = Mat + file;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "SparkParticle.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Unlit/SparkParticle"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Softness", softness);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>火山専用の仕上げ（Look Volume・優先度 5）。暖色の熱気・コントラスト強め・赤い影・溶岩の光を拾う強めの Bloom。</summary>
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
            ca.postExposure.Override(0.55f);
            ca.contrast.Override(16f);
            ca.saturation.Override(6f);
            WhiteBalance wb = Get<WhiteBalance>(profile);
            wb.temperature.Override(20f);
            wb.tint.Override(6f);
            ShadowsMidtonesHighlights smh = Get<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(1.10f, 0.94f, 0.90f, 0.05f));      // 影は赤黒く
            smh.midtones.Override(new Vector4(1.04f, 0.98f, 0.94f, 0f));
            smh.highlights.Override(new Vector4(1.06f, 1.0f, 0.92f, 0f));
            smh.shadowsStart.Override(0f);
            smh.shadowsEnd.Override(0.35f);
            smh.highlightsStart.Override(0.55f);
            smh.highlightsEnd.Override(1f);
            Vignette vg = Get<Vignette>(profile);
            vg.intensity.Override(0.34f);
            vg.smoothness.Override(0.5f);
            FilmGrain fg = Get<FilmGrain>(profile);
            fg.type.Override(FilmGrainLookup.Thin2);
            fg.intensity.Override(0.18f);
            fg.response.Override(0.8f);
            Bloom bl = Get<Bloom>(profile);
            bl.threshold.Override(0.9f);
            bl.intensity.Override(1.8f);   // 溶岩と火の粉を光らせる
            bl.scatter.Override(0.72f);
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
            // 部品はプロファイルのサブアセットとして保存されないと、次の読み込みで消える（第 5 章で踏んだ MissingReference の原因）。
            if (!AssetDatabase.Contains(c)) AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ---------------------------------------------------------------- 仕掛けの予約地（② 以降）

        /// <summary>
        /// 空のオブジェクトで予約地を置く（溶岩の引き・噴き出し口・炉の火の祭壇と扉・近道の扉・祭壇のボス部屋・赤い光の深さ帯）。
        /// データは VolcanoLayout。② 以降の組み立てがこの名前を探して仕掛けを置く。作り直しのたびに消して置き直す。
        /// </summary>
        static void BuildHooks(Terrain terrain)
        {
            var old = GameObject.Find(HooksRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(HooksRoot).transform;
            foreach (var (name, pos, _) in VolcanoLayout.AllHooks())
            {
                var g = new GameObject(name);
                g.transform.SetParent(root, false);
                g.transform.position = pos;
            }
        }

        // ---------------------------------------------------------------- 始まりの位置・物語

        static void PlacePlayer(Terrain terrain)
        {
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            if (player == null) return;
            Vector3 p = VolcanoLayout.PlayerStart;
            p.y = terrain.SampleHeight(p) + terrain.GetPosition().y + 0.05f;
            player.transform.SetPositionAndRotation(p, Quaternion.identity); // 北＝炉の底の方を向く
        }

        /// <summary>灯火の声の語りかけ（最初の巫女の残響）。</summary>
        internal static readonly string[] GreetingLines =
        {
            "……ここが永遠の始まりにして、緋の澱の源――始原の火山炉です。",
            "あなたが胸に抱くその熾火は、千年前に民が捨てた人の火の、最後のひと欠片。……私が、祠へ隠したものです。",
            "下へ降りるほど、澱みの熱は濃くなります。……どうか、最後まで火種を絶やさぬように。",
        };

        /// <summary>最終決戦クリア後の結末の語り（このあとスタッフロール → タイトルへ）。</summary>
        internal static readonly string[] EndingLines =
        {
            "千年間燃え続けた始原の炉が、いま静かに息を引き取った。",
            "緋の澱は灰へと還り、止まっていたアルケイアの時間はようやく終わりを迎える。",
            "胸の熾火もまた役目を終え、やわらかな火の粉となって夜空へ昇っていく。",
            "永遠は澱み、灰のみが清い。",
            "こうして灯守の巡礼は終わり、世界にはただ、新しい朝が訪れた。",
        };

        /// <summary>
        /// 地名（入ると上寄りに出る）。**重なる所は狭い方を先に**並べる（最初に当たった物が出る）。
        /// 寄り道・近道・小さな足場を大きな層より前に置く。
        /// </summary>
        internal static StoryArea[] StoryAreas() => new[]
        {
            Area("炉の外周の近道", "炉の底から火口へ戻る細い尾根", new Vector3(56f, 25f, -80f), 16f),
            Area("鎖の昇降坑", "炉の底へ降りる古い竪穴", VolcanoLayout.Areas[5].Center + new Vector3(0f, VolcanoLayout.LiftY, 0f), 18f),
            Area("炉の底の手前", "炉心の祭壇の門前", VolcanoLayout.Areas[6].Center + new Vector3(0f, VolcanoLayout.ApproachY, 0f), 18f),
            Area("灰の斜面", "崩れた外壁が続く灰の道", VolcanoLayout.Areas[1].Center + new Vector3(0f, VolcanoLayout.SlopeY, 0f), 22f),
            Area("火口の縁", "炉を見下ろす山頂", VolcanoLayout.RimCenter + new Vector3(0f, VolcanoLayout.RimY, 0f), 28f),
            Area("炉心の祭壇", "赤い光の源", VolcanoLayout.AltarCenter + new Vector3(0f, VolcanoLayout.AltarY, 0f), 32f),
            Area("溶鉄の工房", "第二層　溶けた鉄が流れる作業場", VolcanoLayout.Areas[3].Center + new Vector3(0f, VolcanoLayout.WorkshopY, 0f), 34f),
            Area("冷えた溶岩の広場", "第三層　固まった溶岩の広場", VolcanoLayout.Areas[4].Center + new Vector3(0f, VolcanoLayout.PlazaY, 0f), 36f),
            Area("炉の回廊", "第一層　炉を取り巻く古い回廊", VolcanoLayout.Areas[2].Center + new Vector3(0f, VolcanoLayout.CorridorY, 0f), 36f),
        };

        /// <summary>第 6 章の物語のデータ（あらすじ・灯火の声・地名・結末）を作る／更新する。</summary>
        internal static StageDefinition Stage()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(StagePath);
            bool created = s == null;
            if (created) s = ScriptableObject.CreateInstance<StageDefinition>();
            s.RegionId = "ch6";
            s.ChapterLabel = VolcanoLayout.ChapterLabel;
            s.Title = VolcanoLayout.ChapterTitle;
            // 2026-12-12：あらすじは章の物語の一か所（MusouChapterSetup.StoryLinesFor）から取る（WorldBible 1 節）。
            s.OpeningLines = TinkerTinker.Grunt.EditorTools.MusouChapterSetup.StoryLinesFor("ch6").opening;
            s.GreetingSpeaker = "灯火の声";
            s.GreetingLines = (string[])GreetingLines.Clone();
            s.Areas = StoryAreas();
            s.ClearTitle = "始原炉の古王を葬った";
            s.AllBasesCapturedText = "炉の守りが崩れた";
            s.EndingLines = (string[])EndingLines.Clone();

            s.NextScenePath = "Assets/_Dev/Scenes/Title.unity";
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

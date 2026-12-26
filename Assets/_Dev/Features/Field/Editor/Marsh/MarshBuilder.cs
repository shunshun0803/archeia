using System.Collections.Generic;
using System.Reflection;
using TinkerTinker.GameFlow;
using TinkerTinker.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」のシーンを組み立てる（メニュー <c>Tinker/Chapter3/Build Marsh Scene</c>）。①土台の段：地形・沼・霧・灯火台・物語。
    ///
    /// 初回は第 2 章のシーンを複製し、港の物（地形・水・景色・拠点・ボス・謎解き）を消す。潮の仕組み（Tide）は残して、
    /// 「水位が動かない沼」に設定し直す（浅い沼で足が重い・深い沼で岸へ戻される＝2 章と同じ仕組みをそのまま使う）。
    /// 霧は MarshFog（MarshFogController）＋ PC_Renderer に足す MarshFogRendererFeature。
    /// 敵・拠点・灯籠・景色は後の段（②〜）で足す。毎回、地形は網から作り直す（手で彫った所は消える）。
    /// </summary>
    public static class MarshBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter3_Marsh.unity";
        const string SourceScenePath = "Assets/_Dev/Scenes/Chapter2_Harbor.unity";
        const string StagePath = "Assets/_Dev/Features/Story/Data/Chapter3_MistMarsh.asset";
        const string EnvFolder = "Assets/_Dev/Environment/Chapter3";
        const string TerrainDataPath = EnvFolder + "/MarshTerrainData.asset";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string TerrainName = "MarshTerrain";
        const string WaterName = "MarshWater";
        const string FogName = "MarshFog";
        const string BonfireRoot = "Bonfires";

        static readonly Vector3 TerrainOrigin = new Vector3(-180f, -15f, -180f);
        static readonly Vector3 TerrainSize = new Vector3(360f, 60f, 360f);

        /// <summary>第 2 章の物で、湿地では消す物（シーンの直下の名前）。</summary>
        static readonly string[] StripNames =
        {
            "HarborTerrain", "HarborWater", "Bonfires", "TideObjects", "LightPuzzle_Bell", "HarborScenery", "BaseCamps", "CampRules",
            "General_Glaucus", "FieldSquads", "ShrineArena", "Boss_SciFiCrab", "HintMessages", "GruntProjectiles",
        };

        [MenuItem("Tinker/Chapter3/Build Marsh Scene")]
        public static void Build()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty) EditorSceneManager.SaveScene(active);
            else EditorSceneManager.SaveOpenScenes();
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (fresh && !AssetDatabase.CopyAsset(SourceScenePath, ScenePath))
            {
                Debug.LogError("[MarshBuilder] 第 2 章のシーンを複製できませんでした。");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (fresh) Strip();

            var terrain = BuildTerrain(out bool newData);
            BuildWater();
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var bonfires = BuildBonfire(terrain, envLayer);
            ConfigureSystems(bonfires);
            BuildFog(); // 灯籠が霧の部品を参照するので先に
            MarshScenery.Build(terrain, envLayer); // ②場所ごとの作り込み（深みの戻り先が物にめり込まないよう、潮の設定より先に）
            LanternBuilder.Build(terrain, envLayer); // ③灯籠・灯の足場・赤い霧の壁・沈んだ祠の宝箱
            MarshEncounterBuilder.Build(Object.FindFirstObjectByType<MarshFogController>()); // ③b 霧影兵の群れと霧の拠点
            MarshBossBuilder.Build(terrain, Object.FindFirstObjectByType<MarshFogController>()); // ④霧の炉の祭殿とカエル
            MarshExtrasBuilder.Build(terrain, envLayer); // ⑤近道の扉・寄り道の宝箱・部隊・親衛隊・沼の環境音
            ConfigureTide(terrain);
            HintMessageBuilder.Build(HintMessageBuilder.Marsh, HintMessageBuilder.HarborSigilFloor); // ⑤地面の言伝（沼の水面も 0）
            BuildGrass(terrain);
            EnsureFogFeature();
            PlacePlayer(terrain);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(ScenePath);

            if (newData) EditorApplication.delayCall += PaintLater; // 新しい TerrainData の塗りは次の更新で（保存の再読み込みで消えるため）
            else Paint(terrain);
            MarshLayout.Network.LogSteepPaths(terrain);
            Debug.Log("[MarshBuilder] 第 3 章「霧の湿地」の土台（地形・沼・霧・灯火台・物語）を組み立てました。");
        }

        // ---------------------------------------------------------------- 港の物を消す

        static void Strip()
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (System.Array.IndexOf(StripNames, root.name) >= 0) Object.DestroyImmediate(root);
            // 雑魚の群れ：今は湧かない（③で湿地の種類と拠点を入れる）。
            var horde = Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>();
            if (horde != null)
            {
                var so = new SerializedObject(horde);
                so.FindProperty("_variants").arraySize = 0;
                so.FindProperty("_bases").arraySize = 0;
                so.FindProperty("_prefab").objectReferenceValue = null;
                var squads = so.FindProperty("_squads");
                if (squads != null) squads.arraySize = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---------------------------------------------------------------- 地形

        static Terrain BuildTerrain(out bool newData)
        {
            if (!AssetDatabase.IsValidFolder(EnvFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter3");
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

            // 高さ：網の外（沼・深い沼・端の丘）から始めて、網で陸・土手道を作る。
            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    Vector3 world = TerrainOrigin + new Vector3((float)x / (res - 1) * TerrainSize.x, 0f, (float)z / (res - 1) * TerrainSize.z);
                    heights[z, x] = Mathf.Clamp01((MarshLayout.Outside(world, 0f) - TerrainOrigin.y) / TerrainSize.y);
                }
            MarshLayout.Network.Shape(heights, TerrainOrigin, TerrainSize);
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
        /// 湿地の地面の色（ToonTerrain の複製）：苔（レイヤー 0）・ぬかるんだ土手道（1）・深い沼の底の黒い泥（2）・岸と浅い沼の底の泥（3）。
        /// 不気味・重い方向（ダークソウルの病み村・腐れ湖）：彩度を落とした暗い緑褐色。
        /// </summary>
        static Material TerrainMaterial()
        {
            string path = Mat + "ToonTerrainMarsh.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonTerrain.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonTerrain"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_GrassColor", new Color(0.24f, 0.29f, 0.18f));
            m.SetColor("_GrassColorDark", new Color(0.17f, 0.22f, 0.14f));
            m.SetColor("_DirtColor", new Color(0.30f, 0.25f, 0.18f));
            m.SetColor("_RockColor", new Color(0.10f, 0.11f, 0.09f));
            m.SetColor("_SandColor", new Color(0.23f, 0.20f, 0.15f));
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
        /// 塗り：陸の内側＝苔（まだら・所々に泥）、陸の縁と水面より低い所（浅い沼の底）＝泥、深い沼の底＝黒い泥、土手道＝ぬかるみ。
        /// 苔（レイヤー 0）に合わせて GrassField の草（湿地の葦の代わり）が生える。
        /// </summary>
        static void Paint(Terrain terrain)
        {
            var data = terrain.terrainData;
            int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
            if (layers < 4) { Debug.LogWarning("[MarshBuilder] 地形のレイヤーが 4 つありません。"); return; }
            var alpha = new float[h, w, layers];
            var net = MarshLayout.Network;
            Vector3 origin = terrain.GetPosition();
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    Vector3 world = origin + new Vector3((x + 0.5f) / w * data.size.x, 0f, (z + 0.5f) / h * data.size.z);
                    float current = terrain.SampleHeight(world) + origin.y;
                    net.Walkability(world, current, out float walk, out _);
                    float land = Mathf.SmoothStep(0f, 1f, walk);
                    float depth = -999f;
                    foreach (var area in MarshLayout.Areas)
                        depth = Mathf.Max(depth, area.Radius - new Vector2(world.x - area.Center.x, world.z - area.Center.z).magnitude);
                    float inland = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 4f, depth));
                    if (current < MarshLayout.WaterLevel + 0.25f) inland = 0f;
                    float n = Mathf.PerlinNoise(world.x * 0.06f + 23f, world.z * 0.06f + 51f);
                    float moss = inland * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.36f, n));
                    // 網の外：浅い沼の底は泥（3）、深い沼の底は黒い泥（2）、端の丘は泥（3）＋苔（0）を少し。
                    float outsideDeep = current < -1.2f ? 1f : 0f;
                    float hill = Mathf.InverseLerp(2f, 6f, current) * (1f - land);
                    alpha[z, x, 0] = land * moss + hill * 0.5f;
                    alpha[z, x, 3] = land * (1f - moss) + (1f - land) * (1f - outsideDeep) * (1f - hill * 0.5f);
                    alpha[z, x, 2] = (1f - land) * outsideDeep;
                    float sum = alpha[z, x, 0] + alpha[z, x, 2] + alpha[z, x, 3];
                    if (sum > 0f) { alpha[z, x, 0] /= sum; alpha[z, x, 2] /= sum; alpha[z, x, 3] /= sum; }
                }
            net.PaintPaths(terrain, alpha, 1);
            data.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        // ---------------------------------------------------------------- 水面

        static void BuildWater()
        {
            var go = GameObject.Find(WaterName);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Plane);
                go.name = WaterName;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.transform.position = new Vector3(0f, MarshLayout.WaterLevel, 0f);
            go.transform.localScale = new Vector3(300f, 1f, 300f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = WaterMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>沼の水（ToonWater の複製）：濁った緑褐色、浅い所でもすぐ底が見えなくなる、波はほとんど無い、泡は灰色の浮き草。</summary>
        static Material WaterMaterial()
        {
            string path = Mat + "ToonWaterMarsh.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonWater.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonWater"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_ShallowColor", new Color(0.16f, 0.20f, 0.12f, 0.80f));
            m.SetColor("_DeepColor", new Color(0.04f, 0.06f, 0.04f, 0.96f));
            m.SetFloat("_DepthMid", 0.5f);
            m.SetFloat("_DepthSoftness", 0.3f);
            m.SetFloat("_DepthMax", 2.5f);
            m.SetColor("_HorizonColor", new Color(0.20f, 0.24f, 0.22f, 1f));
            m.SetColor("_FoamColor", new Color(0.35f, 0.40f, 0.30f, 1f));
            m.SetFloat("_FoamDistance", 0.12f);
            m.SetFloat("_WaveHeight", 0.015f);
            m.SetFloat("_WaveSpeed", 0.15f);
            m.SetColor("_SpecColor", new Color(0.6f, 0.62f, 0.55f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 灯火台・仕組み・物語

        static Bonfire[] BuildBonfire(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(BonfireRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(BonfireRoot).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(31));
            var list = new System.Collections.Generic.List<Bonfire>
            {
                BonfireBuilder.BuildOne(ctx, root, "Bonfire_Ferry", ctx.Ground(MarshLayout.FirstBonfire), envLayer),
            };
            // 広い章なので、大灯籠の 3 か所と祭殿への道にも（MarshExtrasBuilder.ExtraBonfires）。最初の 1 基が始まりの復活地点。
            foreach (var (name, pos) in MarshExtrasBuilder.ExtraBonfires)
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
                foreach (var name in new[] { "_doors", "_chests", "_lightPuzzles", "_gates", "_messages", "_cranes" })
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
                var net = MarshLayout.Network;
                var so = new SerializedObject(nav);
                so.FindProperty("_showMap").boolValue = true;
                so.FindProperty("_hasPlain").boolValue = false;
                so.FindProperty("_mapCenter").vector2Value = new Vector2(0f, -5f);
                so.FindProperty("_mapHalfExtent").floatValue = 175f;
                SetVectors(so.FindProperty("_mapAreas"), net.MapAreas());
                SetVectors(so.FindProperty("_mapSegments"), net.MapSegments());
                so.FindProperty("_bases").arraySize = 0;
                SetArray(so.FindProperty("_bonfires"), bonfires);
                so.FindProperty("_general").objectReferenceValue = null;
                so.FindProperty("_bossGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>沼の仕組み：2 章の潮の仕組みを「水位が動かない沼」に設定し直し、深い沼から戻る点（陸の上）を用意する。</summary>
        static void ConfigureTide(Terrain terrain)
        {
            var tideGo = GameObject.Find("Tide");
            if (tideGo == null) tideGo = new GameObject("Tide");
            var config = tideGo.GetComponent<TinkerTinker.Tide.TideConfig>();
            if (config == null) config = tideGo.AddComponent<TinkerTinker.Tide.TideConfig>();
            var water = GameObject.Find(WaterName);
            config.Configure(MarshLayout.TideSettings(), water != null ? water.transform : null, null, null, null, 0f,
                             new TinkerTinker.Tide.SluiceTower[0]);
            config.ConfigureFlood(null, 0f);

            // 戻る点：各エリアの中心と半分の半径の輪・道沿い 6m おき（水面より上の所だけ）。
            var points = new List<Vector3>();
            void Add(Vector3 c)
            {
                Vector3 g = c;
                g.y = terrain.SampleHeight(c) + terrain.GetPosition().y;
                if (g.y > MarshLayout.WaterLevel + 0.1f) points.Add(g);
            }
            foreach (var a in MarshLayout.Areas)
            {
                Add(a.Center);
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI / 4f;
                    Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.5f);
                }
            }
            foreach (var path in MarshLayout.Paths)
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                    for (float t = 0f; t <= len; t += 6f) Add(Vector3.Lerp(a, b, len > 0f ? t / len : 0f));
                }
            config.ConfigureLandPoints(points.ToArray());
            EditorUtility.SetDirty(config);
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
            so.FindProperty("_heightRange").vector2Value = new Vector2(0.45f, 1.0f); // 第 1 章より高い湿地の草
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            so.FindProperty("_interactor").objectReferenceValue = player != null ? player.transform : null;
            so.FindProperty("_grassLayer").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grass);
        }

        /// <summary>
        /// 湿地の草（ToonGrass の複製）：先端は枯れたくすんだオリーブ色。第 1 章の明るい黄緑のままだと、
        /// 暗く重い沼の中で草だけが春の草原の色に浮いた（2026-10-14 の Play で気づいた）。根元の色は地面から同期される。
        /// </summary>
        static Material GrassMaterial()
        {
            string path = Mat + "ToonGrassMarsh.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonGrass.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonGrass"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_TipColor", new Color(0.34f, 0.33f, 0.19f));
            m.SetFloat("_TipPower", 1.2f);
            m.SetFloat("_ColorVariation", 0.12f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 霧

        static void BuildFog()
        {
            var go = GameObject.Find(FogName);
            if (go == null) go = new GameObject(FogName);
            var fog = go.GetComponent<MarshFogController>();
            if (fog == null) fog = go.AddComponent<MarshFogController>();
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            fog.Configure(player != null ? player.transform : null);
            // 濃さ：地面近くは 10m 先で半分以上・20m 先でほぼ見えない（以前の 0.045 では見通しがほとんど変わらず、
            // 灯籠で晴らす意味が薄かった＝2026-10-14）。上へは 3.5m ごとに 1/e＝枯れ木の梢・塔・水道橋は霧の上に見える。
            var dso = new SerializedObject(fog);
            dso.FindProperty("_density").floatValue = 0.26f;
            dso.FindProperty("_fogColor").colorValue = new Color(0.17f, 0.20f, 0.19f);
            dso.FindProperty("_heightFalloff").floatValue = 3.5f;
            dso.FindProperty("_playerClearRadius").floatValue = 4f;
            dso.ApplyModifiedPropertiesWithoutUndo();
            // 灯火台の周りはいつも少し晴れている（休む所が霧に沈まないように）。灯籠は実行中に自分で足す。
            var fso = new SerializedObject(fog);
            fso.FindProperty("_clearers").arraySize = 0;
            fso.ApplyModifiedPropertiesWithoutUndo();
            var bonfireRoot = GameObject.Find(BonfireRoot);
            if (bonfireRoot != null)
                foreach (var b in bonfireRoot.GetComponentsInChildren<Bonfire>()) fog.SetClearer(b.transform, 10f);
            EditorUtility.SetDirty(fog);
            // 雲海は霧のシェーダーの中で描く（MarshFog.shader）。以前の板の物が残っていたら消す。
            foreach (var n in new[] { "FogSea_Low", "FogSea_High" })
            {
                var t = go.transform.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
        }

        /// <summary>PC_Renderer（と Mobile_Renderer）に霧の RendererFeature が無ければ足す（霧の場面でだけ描くので他の章には影響しない）。</summary>
        static void EnsureFogFeature()
        {
            foreach (var path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (data == null) continue;
                if (data.rendererFeatures.Exists(f => f is MarshFogRendererFeature)) continue;
                var feature = ScriptableObject.CreateInstance<MarshFogRendererFeature>();
                feature.name = "MarshFog";
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
                // 機能の一覧の対応表（m_RendererFeatureMap）にも足す（無いと再読み込みで外れる）。
                var mapField = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", BindingFlags.NonPublic | BindingFlags.Instance);
                if (mapField?.GetValue(data) is List<long> map && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id))
                    map.Add(id);
                data.SetDirty();
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
                Debug.Log($"[MarshBuilder] {path} に霧の RendererFeature を足しました。");
            }
        }

        static void PlacePlayer(Terrain terrain)
        {
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            if (player == null) return;
            Vector3 p = MarshLayout.PlayerStart;
            p.y = terrain.SampleHeight(p) + terrain.GetPosition().y + 0.05f;
            player.transform.SetPositionAndRotation(p, Quaternion.identity); // 北＝沼を向く
        }

        /// <summary>第 3 章の物語のデータ（あらすじ・灯火の声・地名）。文の磨き込みは⑤で。</summary>
        static StageDefinition Stage()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(StagePath);
            bool created = s == null;
            if (created) s = ScriptableObject.CreateInstance<StageDefinition>();
            s.RegionId = "ch3";
            s.ChapterLabel = "第三章";
            s.Title = "霧の湿地";
            s.OpeningLines = new[]
            {
                "かつて清らかな水で都を潤した浄水の地は、",
                "いまは霧の炉が吐く赤い霧に呑まれ、腐れた沼に沈んでいる。",
                "灯籠はすべて消え、霧の奥では何かが跳ねる音がするという。",
                "灯守は、霧の湿地へ降り立った。",
            };
            s.GreetingSpeaker = "灯火の声";
            s.GreetingLines = new[]
            {
                "この霧は、灯でしか払えぬ。",
                "古い灯籠に灯をともせ。霧の向こうに道が見える。",
            };
            // 地名（重なる所は狭い方を先に）。
            s.Areas = new[]
            {
                Area("沈黙の渡し場", "朽ちた舟が眠る岸", MarshLayout.FerryCenter, 16f),
                Area("沼底の墓所", "沈んだ墓標の群れ", MarshLayout.CryptCenter, 12f),
                Area("見捨てられた灯台", "霧の海に浮かぶ丘", MarshLayout.LighthouseCenter, 15f),
                Area("止水の水車場", "止まったままの大水車", MarshLayout.MillCenter, 24f),
                Area("霧の炉の祭殿", "赤い霧の源", MarshLayout.FurnaceCenter, 26f),
                Area("白骨の森", "白い枯れ木の林", MarshLayout.ForestCenter, 30f),
                Area("腐れ沼", "膝まで沈む泥の沼", MarshLayout.MarshCenter, MarshLayout.MarshRadius),
            };
            s.ClearTitle = "霧は晴れた";
            s.AllBasesCapturedText = "沼の守りが崩れた";
            s.EndingLines = new[]
            {
                "霧の炉は静まり、湿地に久しく見なかった月の光が差した。",
                "灯守は次の灯を求め、祠へと還る。",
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

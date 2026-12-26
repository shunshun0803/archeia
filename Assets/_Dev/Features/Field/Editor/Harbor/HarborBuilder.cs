using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 第 2 章「水没した港」のシーン（Chapter2_Harbor.unity）の土台を組み立てる。メニュー <c>Tinker/Chapter2/Build Harbor Scene</c>。
    ///
    /// 【作り方】祠と同じく、初回は第 1 章のシーンを複製してフィールド固有の物（地形・草・ボス・拠点・小物…）を消す。
    ///   プレイヤー・カメラ・戦闘の仕組み・HUD・PlayerControllerScope が探す部品はそのまま使う（同じゲームの別の地方）。
    /// 【地形】300m 四方の新しい TerrainData（`Environment/Chapter2/HarborTerrainData.asset`、Force Text でもバイナリ保存なので
    ///   .gitattributes の `*TerrainData.asset binary` に当たる名前）。高さは HarborLayout の網で作る（網の外は深い海の底）。
    ///   塗り：陸と浅瀬の床＝砂（レイヤー 0）、道＝石畳（レイヤー 1）、海の底と急な斜面＝岩（レイヤー 2）。色は港用のマテリアル。
    ///   新しく作った TerrainData の塗りは保存の再インポートで消えるので、初回は次のエディタ更新（delayCall）で塗る（第 1 章と同じ注意）。
    /// 【水面】`HarborWater`（Tinker/ToonWater、600m の板、高さ＝満潮の水面）。
    /// 【仕組みの部品】灯火台 1 基（岬）、物語（第二章のデータ）、道しるべの地図（範囲と網）、拠点 3 つと雑魚の群れ（第 3 段）。
    ///   ボスは後の段で足す。チュートリアルは無効。
    /// 2 回目以降は地形・水面・灯火台・設定だけ作り直す（手で置いた物は残る）。
    /// </summary>
    public static class HarborBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter2_Harbor.unity";
        const string Chapter1ScenePath = "Assets/_Dev/Scenes/Dev.unity";
        const string StagePath = "Assets/_Dev/Features/Story/Data/Chapter2_SunkenHarbor.asset";
        const string EnvFolder = "Assets/_Dev/Environment/Chapter2";
        const string TerrainDataPath = EnvFolder + "/HarborTerrainData.asset";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string TerrainName = "HarborTerrain";
        const string WaterName = "HarborWater";
        const string BonfireRoot = "Bonfires";
        const string TideRoot = "Tide";
        const string TideObjectsRoot = "TideObjects";

        static readonly Vector3 TerrainOrigin = new Vector3(-150f, -15f, -150f);
        static readonly Vector3 TerrainSize = new Vector3(300f, 50f, 300f);

        /// <summary>第 1 章の物で、港では消す物（シーンの直下の名前）。</summary>
        static readonly string[] StripNames =
        {
            "Plane", "Humanoid_Fe_Sword_Shield", "FieldTerrain", "GrassField", "Boss_SciFiDragon", "BossArena",
            "FieldBounds", "BaseCamps", "FieldProps", "General_Varga", "Bonfires", "ExplorationExtras", "ReturnGate_Hub",
            "Enemy", "AfterimagePool",
        };

        [MenuItem("Tinker/Chapter2/Build Harbor Scene")]
        public static void Build()
        {
            // 港のシーンを開いたまま組み直す時は確認のダイアログを出さずに保存する（どうせ作り直す）。
            // ダイアログ（モーダル）が出ると、MCP から呼んだ時に Unity が「応答なし」のまま止まって見えた。
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty) EditorSceneManager.SaveScene(active);
            else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (fresh && !AssetDatabase.CopyAsset(Chapter1ScenePath, ScenePath))
            {
                Debug.LogError("[HarborBuilder] 第 1 章のシーンを複製できませんでした。");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (fresh) Strip();

            var terrain = BuildTerrain(out bool newData);
            BuildWater();
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var bonfires = BuildBonfire(terrain, envLayer);
            var chests = new List<TreasureChest>(BuildTide(terrain, envLayer));
            // 鐘楼の島：光の導管の謎解き（解くと封印の中の宝箱を開けられる）。
            var puzzle = LightPuzzleBuilder.Build(terrain, envLayer, out var vaultChest);
            if (vaultChest != null) chests.Add(vaultChest);
            ConfigureSystems(bonfires, chests.ToArray(), puzzle);
            HarborScenery.Build(terrain, envLayer); // 港の景色（目印・水辺・緑・道の灯り）
            BuildGrass(terrain);                    // 揺れる草（陸の内側の草のレイヤーに生える）
            BuildLandPoints(terrain);               // 深みに入った時の戻り先（景色の当たり判定を避けるので景色の後）
            BuildEncounters();
            BuildGeneral();
            // 拠点の外の部隊（岬の坂の見回り、船渠・運河の底・防波堤・土手道の待ち伏せ、水門の守り、武将の親衛隊）。
            // 武将の親衛隊を武将に結びつけるので、武将を組んだ後。
            SquadBuilder.Build(SquadBuilder.Harbor, SquadBuilder.HarborDefenses, SquadBuilder.HarborGeneralGuard);
            BuildBoss(terrain, envLayer);
            // 地面の言伝（潜り兵・大盾・水門・光の謎解き・カニの殻のヒント）。景色・祭殿の床ができてから地面に置く。
            HintMessageBuilder.Build(HintMessageBuilder.Harbor, HintMessageBuilder.HarborSigilFloor);
            PlacePlayer(terrain);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(ScenePath);

            if (newData) EditorApplication.delayCall += () => PaintLater(); // 新しい TerrainData の塗りは次の更新で
            else Paint(terrain);
            HarborLayout.Network.LogSteepPaths(terrain);
            Debug.Log("[HarborBuilder] 第 2 章「水没した港」の土台（地形・水面・灯火台・物語）を組み立てました。");
        }

        // ---------------------------------------------------------------- 第 1 章の物を消す

        static void Strip()
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (System.Array.IndexOf(StripNames, root.name) >= 0) Object.DestroyImmediate(root);

            // チュートリアル：部品は残して無効（PlayerControllerScope が探すため）。中の組み物（中庭・木人）は消す。
            var start = Object.FindFirstObjectByType<TinkerTinker.Tutorial.TutorialArea>();
            if (start != null)
            {
                for (int i = start.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(start.transform.GetChild(i).gameObject);
                var so = new SerializedObject(start);
                so.FindProperty("_tutorialEnabled").boolValue = false;
                so.FindProperty("_exitGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                start.transform.position = new Vector3(0f, -300f, 0f);
            }

            // 雑魚の群れ：今は湧かない（第 3 段で港の種類と拠点を入れる）。
            var horde = Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>();
            if (horde != null)
            {
                var so = new SerializedObject(horde);
                so.FindProperty("_variants").arraySize = 0;
                so.FindProperty("_bases").arraySize = 0;
                so.FindProperty("_prefab").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var list = new List<string>();
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects()) list.Add(root.name);
            Debug.Log("[HarborBuilder] 残したシーンの直下の物: " + string.Join(", ", list));
        }

        // ---------------------------------------------------------------- 地形

        static Terrain BuildTerrain(out bool newData)
        {
            if (!AssetDatabase.IsValidFolder(EnvFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter2");
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            newData = data == null;
            if (newData)
            {
                data = new TerrainData
                {
                    heightmapResolution = 513,
                    alphamapResolution = 512,
                    baseMapResolution = 512,
                };
                data.size = TerrainSize;
                data.terrainLayers = new[]
                {
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Grass.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Dirt.terrainlayer"),
                    AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Dev/Environment/Field_Rock.terrainlayer"),
                    SandLayer(),
                };
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }
            else if (data.terrainLayers.Length < 4)
            {
                // 以前の港（3 レイヤー）：砂のレイヤーを足す（塗りは Paint でやり直す）。
                var layers = new List<TerrainLayer>(data.terrainLayers) { SandLayer() };
                data.terrainLayers = layers.ToArray();
                EditorUtility.SetDirty(data);
            }

            // 高さ：海の底から始めて、網で陸・浅瀬・道を作る（毎回ここから作り直す＝手で彫った所は消える）。
            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    Vector3 world = TerrainOrigin + new Vector3((float)x / (res - 1) * TerrainSize.x, 0f, (float)z / (res - 1) * TerrainSize.z);
                    heights[z, x] = Mathf.Clamp01((HarborLayout.Seabed(world, 0f) - TerrainOrigin.y) / TerrainSize.y);
                }
            HarborLayout.Network.Shape(heights, TerrainOrigin, TerrainSize);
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
            terrain.drawInstanced = false;       // ToonTerrain は非インスタンス頂点前提
            terrain.basemapDistance = 2000f;     // 標準のベースマップ描画に切り替えない
            terrain.detailObjectDistance = 0f;
            terrain.treeDistance = 0f;
            return terrain;
        }

        /// <summary>砂のレイヤー（ToonTerrain は色だけで塗るので、テクスチャの無い TerrainLayer で枠だけ用意する）。</summary>
        static TerrainLayer SandLayer()
        {
            const string path = EnvFolder + "/Harbor_Sand.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer != null) return layer;
            layer = new TerrainLayer { tileSize = new Vector2(8f, 8f) };
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        /// <summary>港の地面の色（ToonTerrain の複製）：草（レイヤー 0）・石畳（1）・海の底の岩（2）・砂（3）。</summary>
        static Material TerrainMaterial()
        {
            string path = Mat + "ToonTerrainHarbor.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonTerrain.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/ToonTerrain"));
                AssetDatabase.CreateAsset(m, path);
            }
            // 陸の内側は潮風の草（第 1 章の草原より少しくすんだ緑）、水際と浅瀬は砂。
            m.SetColor("_GrassColor", new Color(0.40f, 0.56f, 0.30f));
            m.SetColor("_GrassColorDark", new Color(0.30f, 0.45f, 0.24f));
            m.SetColor("_SandColor", new Color(0.78f, 0.72f, 0.56f));
            m.SetColor("_DirtColor", new Color(0.50f, 0.50f, 0.47f));       // 石畳
            m.SetColor("_RockColor", new Color(0.30f, 0.34f, 0.36f));       // 海の底の岩
            EditorUtility.SetDirty(m);
            return m;
        }

        static void PaintLater()
        {
            // Play を始めた直後に重なると、シーンを触れない（塗りは TerrainData の資産に書くのでシーンの保存は要らない）。
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var go = GameObject.Find(TerrainName);
            if (go == null) return;
            Paint(go.GetComponent<Terrain>());
        }

        /// <summary>
        /// 塗り：陸の内側＝草（まだら・所々に砂）、陸の縁 0.5〜3m と水面より低い所（浅瀬の市場）＝砂、道＝石畳、
        /// 網の外（海の底・岸の斜面）＝岩。船渠・運河の底は石畳、岸壁は岩。
        /// 【なぜ】全部を砂一色にしていた時は、夜だと灰色の板が海に浮かんでいるようにしか見えなかった（2026-10-05）。
        /// 草（レイヤー 0）の重みに合わせて GrassField の草が生える。
        /// </summary>
        static void Paint(Terrain terrain)
        {
            var data = terrain.terrainData;
            int w = data.alphamapWidth, h = data.alphamapHeight, layers = data.alphamapLayers;
            if (layers < 4) { Debug.LogWarning("[HarborBuilder] 地形のレイヤーが 4 つありません。"); return; }
            var alpha = new float[h, w, layers];
            var net = HarborLayout.Network;
            Vector3 origin = terrain.GetPosition();
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    Vector3 world = origin + new Vector3((x + 0.5f) / w * data.size.x, 0f, (z + 0.5f) / h * data.size.z);
                    float current = terrain.SampleHeight(world) + origin.y;
                    net.Walkability(world, current, out float walk, out _);
                    float land = Mathf.SmoothStep(0f, 1f, walk);
                    // 陸の内側からの深さ（一番深いエリア）。縁ほど砂、内側ほど草。
                    float depth = -999f;
                    foreach (var area in HarborLayout.Areas)
                        depth = Mathf.Max(depth, area.Radius - new Vector2(world.x - area.Center.x, world.z - area.Center.z).magnitude);
                    float inland = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 3f, depth));
                    if (current < HarborLayout.WaterLevelHigh + 0.4f) inland = 0f; // 水に浸かる所・水際は砂
                    // 祭殿（ボス部屋）は丸い石畳の板が地形の少し上にあり、草が床を突き抜けるので生やさない。
                    if (new Vector2(world.x - HarborLayout.ShrineCenter.x, world.z - HarborLayout.ShrineCenter.z).magnitude < 27f) inland = 0f;
                    // 草はまだらに（ノイズで所々に砂の地肌が出る）。境目は狭く＝草と砂をくっきり分ける
                    // （広くぼかすと、どこも草と砂の半々が混ざった くすんだ灰色 になった）。草が 7 割ほど。
                    float n = Mathf.PerlinNoise(world.x * 0.05f + 13f, world.z * 0.05f + 41f);
                    // 【注意】Unity の Mathf.SmoothStep(a, b, t) は「t(0..1) で a→b をなめらかに補間」で、シェーダーの smoothstep（境目 a..b で 0→1）
                    // とは違う。SmoothStep(0.33, 0.39, n) と書くと値が 0.33〜0.39 にしかならず、どこも草と砂が半々の灰色になった。
                    float grass = inland * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.36f, n));
                    alpha[z, x, 0] = land * grass;
                    alpha[z, x, 3] = land * (1f - grass);
                    alpha[z, x, 2] = 1f - land;
                }
            net.PaintPaths(terrain, alpha, 1);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    Vector3 world = origin + new Vector3((x + 0.5f) / w * data.size.x, 0f, (z + 0.5f) / h * data.size.z);
                    foreach (var b in net.Basins)
                    {
                        float bw = b.Weight(world);
                        if (bw <= 0f) continue;
                        int layer = bw > 0.95f ? 1 : 2; // 底＝石畳、壁と坂＝岩（草は生やさない）
                        for (int l = 0; l < layers; l++) alpha[z, x, l] = l == layer ? 1f : 0f;
                    }
                }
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
                Object.DestroyImmediate(go.GetComponent<Collider>()); // 当たり判定は無し（深みの押し戻しは第 2 段の仕組みで）
            }
            go.transform.position = new Vector3(0f, HarborLayout.WaterLevelHigh, 0f);
            // 3000m 四方：600m では高い所から見ると海の端が四角く切れて見えた。霧（約 400m でほぼ見えない）の向こうまで伸ばす。
            go.transform.localScale = new Vector3(300f, 1f, 300f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = WaterMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Material WaterMaterial()
        {
            string path = Mat + "ToonWater.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Tinker/ToonWater"));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        // ---------------------------------------------------------------- 灯火台・仕組み・プレイヤー

        static Bonfire[] BuildBonfire(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(BonfireRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(BonfireRoot).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(11));
            var first = BonfireBuilder.BuildOne(ctx, root, "Bonfire_Cape", ctx.Ground(HarborLayout.FirstBonfire), envLayer);
            return new[] { first };
        }

        static void ConfigureSystems(Bonfire[] bonfires, TreasureChest[] chests, TinkerTinker.Puzzle.LightPuzzle puzzle)
        {
            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                SetArray(so.FindProperty("_bonfires"), bonfires);
                so.FindProperty("_doors").arraySize = 0;
                SetArray(so.FindProperty("_chests"), chests);
                SetArray(so.FindProperty("_lightPuzzles"), puzzle != null ? new Object[] { puzzle } : new Object[0]);
                so.FindProperty("_gates").arraySize = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var stageConfig = Object.FindFirstObjectByType<StageConfig>();
            if (stageConfig != null)
            {
                var so = new SerializedObject(stageConfig);
                so.FindProperty("_stage").objectReferenceValue = Stage();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 道しるべ：港の大きさの地図（網の輪と道）。平原・拠点・武将・門は後の段で。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var net = HarborLayout.Network;
                var so = new SerializedObject(nav);
                so.FindProperty("_showMap").boolValue = true;
                so.FindProperty("_hasPlain").boolValue = false;
                so.FindProperty("_mapCenter").vector2Value = new Vector2(0f, -4f);
                so.FindProperty("_mapHalfExtent").floatValue = 140f;
                SetVectors(so.FindProperty("_mapAreas"), net.MapAreas());
                SetVectors(so.FindProperty("_mapSegments"), net.MapSegments());
                so.FindProperty("_bases").arraySize = 0;
                SetArray(so.FindProperty("_bonfires"), bonfires);
                so.FindProperty("_general").objectReferenceValue = null;
                so.FindProperty("_bossGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---------------------------------------------------------------- 拠点と雑魚（第 3 段）

        const string GruntDir = "Assets/_Dev/Features/Grunt/";

        /// <summary>
        /// 拠点 3 つ（HarborLayout.Camps）と雑魚の群れ（第 1 章より硬く・痛く、盾兵と射手が多い）。
        /// 群れは市場（岬から下りた所）に入ると動き出し、市場の外 34m までは追ってくる（造船所・倉庫街の守備隊はそれぞれの拠点の近くで襲う）。
        /// 種類のプレハブは第 1 章と共通（Tinker/Grunt/Build Variants で作った物）。
        /// </summary>
        static void BuildEncounters()
        {
            var camps = BaseCampBuilder.Build(HarborLayout.Camps);
            // 拠点ごとの決まり（市場＝潮・造船所＝起重機・倉庫街＝狼煙）と、その仕掛け。
            CampRuleBuilder.Build(camps, Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            var horde = Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>();
            if (horde == null) { Debug.LogWarning("[HarborBuilder] GruntHordeConfig がありません。"); return; }

            var soldier = LoadGrunt("GruntSoldier");
            var shield = LoadGrunt("GruntShield");
            var archer = LoadGrunt("GruntArcher");
            var captain = LoadGrunt("GruntCaptain");
            var heavy = LoadGrunt("GruntHeavy");
            var diver = LoadGrunt("GruntDiver");
            if (soldier == null) { Debug.LogWarning("[HarborBuilder] 雑魚のプレハブがありません（Tinker/Grunt/Build Variants を先に）。"); return; }

            static TinkerTinker.Grunt.GruntSettings Hard(TinkerTinker.Grunt.GruntSettings s) =>
                s.Harder(HarborLayout.GruntHp, HarborLayout.GruntDamage, HarborLayout.GruntRecovery);
            var variants = new List<TinkerTinker.Grunt.GruntVariant>
            {
                // 第 1 章（剣 6 : 盾 2 : 射手 1.5）より盾兵・射手の割合を上げる。
                new TinkerTinker.Grunt.GruntVariant { Name = "剣兵", Prefab = soldier, Settings = Hard(TinkerTinker.Grunt.GruntSettings.Default), PoolSize = 26, MaxAlive = 14, Weight = 4f },
            };
            if (shield != null)
                variants.Add(new TinkerTinker.Grunt.GruntVariant { Name = "盾兵", Prefab = shield, Settings = Hard(TinkerTinker.Grunt.GruntSettings.Shield), PoolSize = 10, MaxAlive = 7, Weight = 3f });
            if (archer != null)
                variants.Add(new TinkerTinker.Grunt.GruntVariant { Name = "射手", Prefab = archer, Settings = Hard(TinkerTinker.Grunt.GruntSettings.Archer), PoolSize = 8, MaxAlive = 6, Weight = 2.5f });
            // 重装兵（第 2 章の新種）：大盾で正面を受け止める＝回り込むか技で崩す。頭上に HP・体幹のバー。
            if (heavy != null)
                variants.Add(new TinkerTinker.Grunt.GruntVariant { Name = "重装兵", Prefab = heavy, Settings = Hard(TinkerTinker.Grunt.GruntSettings.Heavy), PoolSize = 6, MaxAlive = 4, Weight = 1.6f, ShowHealthBar = true });
            else Debug.LogWarning("[HarborBuilder] 重装兵のプレハブがありません（Tinker/Grunt/Build Variants で作れます）。");
            // 潜り兵（第 2 章の新種）：浅瀬に潜って背後から飛び出す。浅瀬の市場で多く出会う（潮を引かせると潜れない）。
            if (diver != null)
                variants.Add(new TinkerTinker.Grunt.GruntVariant { Name = "潜り兵", Prefab = diver, Settings = Hard(TinkerTinker.Grunt.GruntSettings.Diver), PoolSize = 8, MaxAlive = 5, Weight = 2.4f });
            else Debug.LogWarning("[HarborBuilder] 潜り兵のプレハブがありません（Tinker/Grunt/Build Variants で作れます）。");
            if (captain != null)
                variants.Add(new TinkerTinker.Grunt.GruntVariant { Name = "隊長", Prefab = captain, Settings = Hard(TinkerTinker.Grunt.GruntSettings.Captain), PoolSize = 3, MaxAlive = 3, Weight = 0f, EveryKills = 15, ShowHealthBar = true, Commander = true });
            horde.SetVariants(variants.ToArray());

            var so = new SerializedObject(horde);
            Vector3 market = HarborLayout.MarketCenter;
            so.FindProperty("_spawnCenter").vector3Value = new Vector3(market.x, 0f, market.z);
            so.FindProperty("_spawnRadius").floatValue = 22f;
            so.FindProperty("_activationRadius").floatValue = 36f;  // 市場の縁（半径 30m）に下りた所で動き出す
            so.FindProperty("_leashRadius").floatValue = 34f;
            so.FindProperty("_minSpawnDistance").floatValue = 12f;
            so.FindProperty("_fieldMaxAlive").intValue = 6;
            so.FindProperty("_maxAlive").intValue = 28;
            so.FindProperty("_initialWave").intValue = 12;
            so.FindProperty("_killQuota").intValue = 50;
            // 第 1 章（近接 2・射手 1・0.9 秒／2 秒おき）より攻めが厚い。
            so.FindProperty("_maxAttackers").intValue = 3;
            so.FindProperty("_maxShooters").intValue = 2;
            so.FindProperty("_grantInterval").floatValue = 0.75f;
            so.FindProperty("_shooterGrantInterval").floatValue = 1.6f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(horde);
            TinkerTinker.Grunt.EditorTools.HordeDensity.ApplyToActiveScene(); // 群れの濃さ（同時の数・守備隊）は章ごとの表で上書き

            // 道しるべ：拠点を地図・画面の端の矢印に（見つけてから出る）。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var nso = new SerializedObject(nav);
                SetArray(nso.FindProperty("_bases"), camps);
                nso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// 港の武将「潮槍将グラウコス」（槍）。拠点を 2 つ制圧すると市場の南寄りへ降りてくる（GeneralBuilder＝第 1 章のヴァルガと同じ仕組み）。
        /// 部品（軌跡・衝撃波）は第 1 章のシーンのドラゴンから借りる（GeneralBuilder が一時的に重ねて開く）。
        /// </summary>
        static void BuildGeneral()
        {
            var view = TinkerTinker.Boss.EditorTools.GeneralBuilder.Build(TinkerTinker.Boss.EditorTools.SpearGeneral.Spec(HarborLayout.GeneralSpawn));
            if (view == null) return;
            // 道しるべ：武将の印（見えている間だけ地図と画面の端に出る）。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                so.FindProperty("_general").objectReferenceValue = view.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// 沖の祭殿（ボス部屋）とボス「潮鎧の番人カルキノス」（カニ）。カニは海の中で待ち、祭殿に入ると浮かび上がる。
        /// 第 2 形態で満ちる潮の水面を潮の設定（TideConfig）に渡す。道しるべの「門」は祭殿の門。
        /// </summary>
        static void BuildBoss(Terrain terrain, int envLayer)
        {
            var arena = ShrineArenaBuilder.Build(terrain, envLayer, out var floodWater);
            var tide = Object.FindFirstObjectByType<TinkerTinker.Tide.TideConfig>();
            if (tide != null)
            {
                tide.ConfigureFlood(floodWater, terrain.SampleHeight(HarborLayout.ShrineCenter) + terrain.GetPosition().y);
                EditorUtility.SetDirty(tide);
            }
            if (arena == null) return;
            Vector3 spot = ShrineArenaBuilder.BossSpot;
            spot.y = terrain.SampleHeight(spot) + terrain.GetPosition().y;
            var boss = TinkerTinker.Boss.EditorTools.CrabBuilder.Build(spot, ShrineArenaBuilder.BossFacing, arena);
            if (boss == null) return;
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                var gate = arena.GetComponentInChildren<TinkerTinker.Boss.FogGate>(true);
                so.FindProperty("_bossGate").objectReferenceValue = gate != null ? gate.transform : arena.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// 揺れる草（第 1 章と同じ GrassField）：地形の草のレイヤー（0）の重みに合わせて生える。草の色は地形のマテリアルから同期される。
        /// 押しのけ（プレイヤーが通ると草が倒れる）はプレイヤーの位置を使う。
        /// </summary>
        static void BuildGrass(Terrain terrain)
        {
            var go = GameObject.Find("GrassField");
            if (go == null) go = new GameObject("GrassField");
            var grass = go.GetComponent<GrassField>();
            if (grass == null) grass = go.AddComponent<GrassField>();
            var so = new SerializedObject(grass);
            so.FindProperty("_terrain").objectReferenceValue = terrain;
            so.FindProperty("_material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonGrass.mat");
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            so.FindProperty("_interactor").objectReferenceValue = player != null ? player.transform : null;
            so.FindProperty("_grassLayer").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(grass);
        }

        /// <summary>
        /// 深みに入った時の戻り先の点（TideConfig）：各エリアの中心と半分の半径の輪の上・道沿い 5m おき。
        /// 船渠・運河の中（水位で沈む）と、景色の当たり判定（岩・建物・木・屋台）に重なる所は除く＝開けた所だけ。
        /// どれが今の潮で沈んでいないかは遊んでいる時に TideModel.NearestLandPoint が見る。
        /// </summary>
        internal static void BuildLandPoints(Terrain terrain)
        {
            var tide = Object.FindFirstObjectByType<TinkerTinker.Tide.TideConfig>();
            if (tide == null) return;
            Physics.SyncTransforms();
            int envMask = LayerMask.GetMask(BossArenaBuilder.EnvironmentLayer);
            var candidates = new List<Vector3>();
            foreach (var a in HarborLayout.Areas)
            {
                candidates.Add(a.Center);
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI / 4f;
                    candidates.Add(a.Center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * a.Radius * 0.5f);
                }
            }
            foreach (var path in HarborLayout.Paths)
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                    for (float t = 0f; t <= len; t += 5f) candidates.Add(Vector3.Lerp(a, b, len > 0f ? t / len : 0f));
                }
            var points = new List<Vector3>();
            foreach (var c in candidates)
            {
                bool inBasin = false;
                foreach (var b in HarborLayout.Network.Basins) if (b.Contains(c)) inBasin = true;
                if (inBasin) continue;
                Vector3 g = c;
                g.y = terrain.SampleHeight(c) + terrain.GetPosition().y;
                if (Physics.CheckCapsule(g + Vector3.up * 0.5f, g + Vector3.up * 1.6f, 0.6f, envMask, QueryTriggerInteraction.Ignore)) continue;
                points.Add(g);
            }
            tide.ConfigureLandPoints(points.ToArray());
            EditorUtility.SetDirty(tide);
            Debug.Log($"[HarborBuilder] 深みからの戻り先を {points.Count} 点用意しました。");
        }

        static TinkerTinker.Grunt.GruntView LoadGrunt(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(GruntDir + name + ".prefab");
            return go != null ? go.GetComponent<TinkerTinker.Grunt.GruntView>() : null;
        }

        // ---------------------------------------------------------------- 潮と水門（第 2 段）

        /// <summary>
        /// 潮の仕掛けを組む：船渠・運河の水面の板、浮き橋、水門の塔 2 本、水を抜いた時だけ行ける宝箱 2 つ、潮の設定（シーンの `Tide`）。
        /// 宝箱を返す（GameFlowConfig に登録する）。
        /// </summary>
        static TreasureChest[] BuildTide(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(TideObjectsRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(TideObjectsRoot).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(23));
            var settings = HarborLayout.TideSettings();
            ShrineArenaBuilder.AddFlood(ref settings); // 第 2 形態で祭殿に潮が満ちる

            // 船渠・運河の水面（区画の長方形ぴったりの板。海の板はこの範囲に穴を開ける）。
            var basinWater = RegionWater(root, "DockWater", settings.Basin, settings.BasinHigh);
            var canalWater = RegionWater(root, "CanalWater", settings.Canal, settings.CanalHigh);

            // 浮き橋：石の平たい台（当たり判定つき）。根元の高さ＝上面（TideConfig が運河の水面＋0.3m に合わせる）。
            var bridge = new GameObject("FloatingBridge").transform;
            bridge.SetParent(root, false);
            Vector3 bc = HarborLayout.BridgeCenter;
            bridge.position = new Vector3(bc.x, settings.CanalHigh + 0.3f, bc.z);
            Vector3 bs = HarborLayout.BridgeSize;
            var slab = ctx.SpawnFit(BossArenaBuilder.PillarBlock, bridge.position - Vector3.up * bs.y, bs, bridge);
            foreach (var c in slab.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var box = bridge.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -bs.y * 0.5f, 0f);
            box.size = bs;
            // 縁の光の溝（浮き橋だと分かるように）。
            BossArenaBuilder.AddGlowStrip(bridge, bridge.position + new Vector3(bs.x * 0.5f - 0.2f, 0.02f, 0f), new Vector3(0.12f, 0.04f, bs.z * 0.9f));
            BossArenaBuilder.AddGlowStrip(bridge, bridge.position + new Vector3(-bs.x * 0.5f + 0.2f, 0.02f, 0f), new Vector3(0.12f, 0.04f, bs.z * 0.9f));

            var towers = new[]
            {
                BuildTower(ctx, root, "SluiceTower_East", TinkerTinker.Tide.Sluice.East, "東の水門", ctx.Ground(HarborLayout.EastTower), envLayer),
                BuildTower(ctx, root, "SluiceTower_West", TinkerTinker.Tide.Sluice.West, "西の水門", ctx.Ground(HarborLayout.WestTower), envLayer),
            };

            var gold = TreasureBuilder.GoldMaterial();
            var chests = new[]
            {
                TreasureBuilder.BuildChest(ctx, root, "ch2_dock_floor", TreasureKind.Estus, ctx.Ground(HarborLayout.DockChest), Vector3.back, gold, envLayer),
                TreasureBuilder.BuildChest(ctx, root, "ch2_canal_floor", TreasureKind.Vitality, ctx.Ground(HarborLayout.CanalChest), Vector3.right, gold, envLayer),
            };

            var tideGo = GameObject.Find(TideRoot);
            if (tideGo == null) tideGo = new GameObject(TideRoot);
            var config = tideGo.GetComponent<TinkerTinker.Tide.TideConfig>();
            if (config == null) config = tideGo.AddComponent<TinkerTinker.Tide.TideConfig>();
            var sea = GameObject.Find(WaterName);
            config.Configure(settings, sea != null ? sea.transform : null, basinWater, canalWater, bridge,
                             HarborLayout.Canal.FloorY + 0.3f, towers);
            EditorUtility.SetDirty(config);
            return chests;
        }

        /// <summary>区画の長方形ぴったりの水面の板（Plane は 10m 四方なので 1/10 に縮める）。</summary>
        static Transform RegionWater(Transform parent, string name, TinkerTinker.Tide.TideRegion region, float level)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            Vector2 c = (region.Min + region.Max) * 0.5f;
            Vector2 size = region.Max - region.Min;
            go.transform.position = new Vector3(c.x, level, c.y);
            go.transform.localScale = new Vector3(size.x / 10f, 1f, size.y / 10f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = WaterMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>
        /// 水門の塔：太い石の柱（高さ 7m）＋四面の光の溝＋頂上に浮かぶ結晶＋灯り。閉じている間は赤（侵された水門）、開けると青。
        /// </summary>
        static TinkerTinker.Tide.SluiceTower BuildTower(BossArenaBuilder.Ctx ctx, Transform parent, string name, TinkerTinker.Tide.Sluice sluice,
                                                        string label, Vector3 p, int envLayer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = p;
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, p, new Vector3(3.2f, 0.6f, 3.2f), go.transform);
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, p + Vector3.up * 0.6f, new Vector3(2.2f, 6.4f, 2.2f), go.transform);
            var glows = new List<Renderer>();
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                glows.Add(BossArenaBuilder.AddGlowStrip(go.transform, p + Vector3.up * 3.8f + n * 1.12f,
                                                        new Vector3(Mathf.Abs(n.z) * 0.18f + 0.04f, 4.8f, Mathf.Abs(n.x) * 0.18f + 0.04f)));
            }
            var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crystal.name = "Crystal";
            Object.DestroyImmediate(crystal.GetComponent<BoxCollider>());
            crystal.transform.SetParent(go.transform, true);
            crystal.transform.position = p + Vector3.up * 8.2f;
            crystal.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            crystal.transform.localScale = new Vector3(0.7f, 1.2f, 0.7f);
            var cr = crystal.GetComponent<MeshRenderer>();
            BossArenaBuilder.SetupGlowRenderer(cr, BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f));
            glows.Add(cr);
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, true);
            lightGo.transform.position = p + Vector3.up * 8f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 16f;
            light.intensity = 2.4f;
            light.shadows = LightShadows.None;
            if (envLayer >= 0)
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            var tower = go.AddComponent<TinkerTinker.Tide.SluiceTower>();
            tower.Configure(sluice, label, glows.ToArray(), light);
            EditorUtility.SetDirty(tower);
            return tower;
        }

        static void PlacePlayer(Terrain terrain)
        {
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            if (player == null) return;
            Vector3 p = HarborLayout.PlayerStart;
            p.y = terrain.SampleHeight(p) + terrain.GetPosition().y + 0.05f;
            player.transform.SetPositionAndRotation(p, Quaternion.identity); // 北＝港を向く
        }

        /// <summary>第 2 章の物語のデータ（あらすじ・灯火の声・地名）。文の磨き込みは第 5 段で。</summary>
        static StageDefinition Stage()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(StagePath);
            bool created = s == null;
            if (created) s = ScriptableObject.CreateInstance<StageDefinition>();
            s.RegionId = "ch2";
            s.ChapterLabel = "第二章";
            s.Title = "水没した港";
            s.OpeningLines = new[]
            {
                "かつてアルケイアの空の船が行き交った港は、",
                "いまは赤い光に侵された水門のせいで、満ちた潮の底に沈んでいる。",
                "沖の祭殿には、潮を呼ぶ番人が棲むという。",
                "灯守は、沈んだ港へ降り立った。",
            };
            s.GreetingSpeaker = "灯火の声";
            s.GreetingLines = new[]
            {
                "潮は、東と西の水門が狂わせている。",
                "水門を鎮めれば、沖への道が海から現れるだろう。",
            };
            s.Areas = new[]
            {
                Area("灯台跡の岬", "潮風の吹く高台", HarborLayout.CapeCenter, 16f),
                Area("鐘楼の島", "鳴らぬ鐘が眠る", HarborLayout.BellIslandCenter, 16f),
                Area("造船所", "空の船の骨組みが残る", HarborLayout.ShipyardCenter, 24f),
                Area("倉庫街", "潮に呑まれた路地", HarborLayout.WarehouseCenter, 24f),
                Area("沖の祭殿", "赤き潮の源", HarborLayout.ShrineCenter, 26f),
                Area("沈んだ市場", "膝まで浸かった石畳", HarborLayout.MarketCenter, 30f),
            };
            s.ClearTitle = "潮は鎮まった";
            s.AllBasesCapturedText = "港の守りが崩れた"; // 第 2 章のボスへの道は門ではなく潮（水門の謎解き）
            s.EndingLines = new[]
            {
                "水門は静かに閉じ、港に本来の潮の満ち引きが戻った。",
                "灯守は次の灯を求め、祠へと還る。",
            };
            s.NextScenePath = "Assets/_Dev/Scenes/Hub.unity";
            s.FirstScenePath = Chapter1ScenePath;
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

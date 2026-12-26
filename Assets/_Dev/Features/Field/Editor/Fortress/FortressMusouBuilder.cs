using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using TinkerTinker.Perks;
using TinkerTinker.UiKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章「嵐の海上要塞」（Chapter5_Fortress.unity）へ無双モード（エリア制・霧の門・案内の光・章設定アセット）を
    /// 決定的に配置するエディタツール。何度実行しても同じ結果になる。
    ///
    /// 【道順（Docs/Notes/MusouChapters.md 確定仕様）】
    ///   上陸の桟橋 (0,-190)［避雷針で桟橋の門を開ける］→ エリア 1：下の稜堡の中庭 (20.9,-96.0)
    ///   → エリア 2：西の砲台 (-90.0,-54.0) → エリア 3：東の船渠 (100.0,-66.0)［大群の波・制圧で内郭南門と昇降機が自動開通］
    ///   → 使徒の広場：内郭 (0,15)［使徒テンペスタ］→ 聖骸：嵐の祭壇 (0,182)［テュポーン］。
    /// </summary>
    public static class FortressMusouBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter5_Fortress.unity";
        public const string AssetPath = MusouChapterSetup.DataFolder + "/MusouChapter_Ch5.asset";
        const string RootName = "MusouRoute";

        static readonly Vector3[] ProbeWaypoints =
        {
            // 桟橋 → 外海壁 → ①中庭 (20.9, 5.0, -96.0)
            new Vector3(0f, 2.5f, -172f), new Vector3(5f, 3.2f, -150f), new Vector3(-4f, 4.0f, -132f), new Vector3(20.9f, 5.0f, -96f),
            // ①中庭 → 西の堤道 → ②西の砲台 (-90, 7.5, -54)
            new Vector3(-33f, 5.0f, -71f), new Vector3(-60f, 7.5f, -60f), new Vector3(-90f, 7.5f, -54f),
            // ②砲台 → 中庭経由 → ③東の船渠 (100, 3.0, -66)
            new Vector3(-47f, 6.2f, -66f), new Vector3(0f, 5.0f, -85f), new Vector3(51f, 4.0f, -76f), new Vector3(100f, 3.0f, -66f),
            // ③船渠 → 大坂 → ④内郭 (0, 14.0, 15)
            new Vector3(51f, 4.0f, -76f), new Vector3(0f, 5.0f, -49f), new Vector3(-14f, 8.5f, -36f), new Vector3(-6f, 14.0f, -14f), new Vector3(0f, 14.0f, 15f),
            // ④内郭 → 北の長い堤道 → ⑤嵐の祭壇 (0, 1.5, 182)
            new Vector3(0f, 14.0f, 46f), new Vector3(8f, 10.0f, 80f), new Vector3(-6f, 6.5f, 112f), new Vector3(0f, 3.5f, 138f), new Vector3(0f, 1.5f, 182f),
        };

        [MenuItem("Tinker/Chapter5/Setup Fortress Musou")]
        public static void Setup()
        {
            // 先にシーンを開いてからアセットを取得・接続する（OpenScene の UnloadUnusedAssets 対策）。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var asset = MusouChapterSetup.EnsureAsset(
                AssetPath,
                "ch5",
                new[] { 160, 180, 200 },
                new[]
                {
                    new Vector2(20.9f, -96f),  // エリア 1：下の稜堡の中庭
                    new Vector2(-90f, -54f),   // エリア 2：西の砲台
                    new Vector2(100f, -66f),   // エリア 3：東の船渠（大群の波）
                    new Vector2(0f, 15f),      // 使徒の広場：内郭
                    new Vector2(0f, 182f),     // 聖骸：嵐の祭壇
                },
                wavePlaza: 2,
                new[] { PerkFamily.Thunder, PerkFamily.Sky, PerkFamily.Purify, PerkFamily.Berserk },
                ProbeWaypoints);

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            var terrain = Terrain.activeTerrain;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/FogWall.mat");
            if (config == null || terrain == null || material == null)
            {
                Debug.LogError("[FortressMusouBuilder] GruntHordeConfig / Terrain / FogWall.mat のいずれかが見つかりません。");
                return;
            }

            // 仕様決定事項 2：使徒テンペスタを内郭 (0, 14, 15) へ移し、一本道で嵐の祭壇へ繋げる。
            var tempesta = GameObject.Find("General_Tempesta");
            if (tempesta != null)
            {
                tempesta.transform.position = Floor(terrain, 0f, 15f);
                EditorUtility.SetDirty(tempesta);
            }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            var route = root.AddComponent<MusouRouteView>();

            // gates[i] は CanEnter(i + 1, apostleDefeated) で開く。
            //   0: 中庭 → 西の砲台（高さ 12m で上の城壁歩廊 11m も同時に塞ぐ）
            //   1: 中庭 → 東の船渠（高さ 10m で上の城壁歩廊 9m も同時に塞ぐ）
            //   2: なし（エリア 3 制圧で内郭の南門と昇降機が自動開通）
            //   3: 内郭 → 北の長い堤道（両脇が深い海になる (4, 62) に置き、使徒テンペスタ撃破で開く）
            var batteryGate = Gate(root.transform, terrain, material, "西の砲台への霧", -47f, -66f, 66f, 18f, height: 12f);
            var dockGate = Gate(root.transform, terrain, material, "東の船渠への霧", 51f, -76f, 98f, 16f, height: 10f);
            var altarRoadGate = Gate(root.transform, terrain, material, "嵐の祭壇への霧", 4f, 62f, 12f, 16f);

            // 一本道外の脇道・近道を常時封鎖する（両脇が深い海になる位置）。
            Gate(root.transform, terrain, material, "暗渠入口の封鎖霧", -90f, -81f, 0f, 12f, permanent: true);
            Gate(root.transform, terrain, material, "灯台堤道の封鎖霧", 42f, 13.5f, 90f, 14f, permanent: true);
            Gate(root.transform, terrain, material, "宝物庫小道の封鎖霧", -38f, 36f, 65f, 14f, permanent: true);
            Gate(root.transform, terrain, material, "東の岩棚の封鎖霧", 118f, -60f, 55f, 12f, permanent: true);

            var routeData = new SerializedObject(route);
            var gateArr = routeData.FindProperty("_gates");
            gateArr.arraySize = 4;
            gateArr.GetArrayElementAtIndex(0).objectReferenceValue = batteryGate;
            gateArr.GetArrayElementAtIndex(1).objectReferenceValue = dockGate;
            gateArr.GetArrayElementAtIndex(2).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(3).objectReferenceValue = altarRoadGate;

            var guideArr = routeData.FindProperty("_guides");
            guideArr.arraySize = 4;
            guideArr.GetArrayElementAtIndex(0).objectReferenceValue = Guide(root.transform, batteryGate.transform.position);
            guideArr.GetArrayElementAtIndex(1).objectReferenceValue = Guide(root.transform, dockGate.transform.position);
            guideArr.GetArrayElementAtIndex(2).objectReferenceValue = Guide(root.transform, Floor(terrain, 0f, 15f) + Vector3.up * 2f);
            guideArr.GetArrayElementAtIndex(3).objectReferenceValue = Guide(root.transform, altarRoadGate.transform.position);

            routeData.FindProperty("_alwaysLocked").arraySize = 0;
            routeData.FindProperty("_openAtStart").arraySize = 0;
            routeData.ApplyModifiedPropertiesWithoutUndo();

            var cfgData = new SerializedObject(config);
            cfgData.FindProperty("_musouChapter").objectReferenceValue = asset;
            cfgData.FindProperty("_musouCrowd").intValue = 56;
            cfgData.FindProperty("_musouRoute").objectReferenceValue = route;
            cfgData.FindProperty("_activationRadius").floatValue = 52f;
            cfgData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);

            if (!config.MusouEnabled)
                Debug.LogError("[FortressMusouBuilder] MusouEnabled が false のままです。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[FortressMusouBuilder] 第 5 章の無双設定（{AssetPath}）と MusouRoute を配置・保存しました。MusouEnabled={config.MusouEnabled}");
        }

        static Vector3 Floor(Terrain terrain, float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
            return p;
        }

        static FogGate Gate(Transform parent, Terrain terrain, Material material, string label,
            float x, float z, float yaw, float width, bool permanent = false, float height = 6.6f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = label;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Floor(terrain, x, z) + Vector3.up * (height * 0.42f), Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(width, height, 1f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var wall = go.AddComponent<BoxCollider>();
            wall.size = new Vector3(1f, 1f, 0.75f);
            go.layer = LayerMask.NameToLayer("Environment");
            if (permanent) return null;
            return go.AddComponent<FogGate>();
        }

        static Light Guide(Transform parent, Vector3 at)
        {
            var point = new GameObject("導きの灯").AddComponent<Light>();
            point.transform.SetParent(parent, false);
            point.transform.position = at;
            point.type = LightType.Point;
            point.color = UiStyle.Amber;
            point.range = 9f;
            point.intensity = 2.5f;
            point.enabled = false;
            return point;
        }
    }
}

using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using TinkerTinker.Perks;
using TinkerTinker.UiKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」（Chapter6_Volcano.unity）へ無双モード（エリア制・霧の門・案内の光・章設定アセット）を
    /// 決定的に配置するエディタツール。何度実行しても同じ結果になる。
    ///
    /// 【道順（Docs/Notes/MusouChapters.md 確定仕様）】
    ///   火口の縁 (0,-101) → 灰の斜面 (-50,-72) → エリア 1：第一層 炉の回廊 (-70,-24)［制圧で第 1 の扉開放］
    ///   → エリア 2：第二層 溶鉄の工房 (-40,52)［制圧で第 2 の扉開放］
    ///   → エリア 3：第三層 冷えた溶岩の広場 (54,58)［大群の波・制圧で第 3 の扉開放］
    ///   → 使徒の広場：炉の底の手前 (52,-26)［使徒ヴルカン］→ 聖骸：炉心の祭壇 (0,6)［オルトロス → アルケウス 2 連戦］。
    /// </summary>
    public static class VolcanoMusouBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter6_Volcano.unity";
        public const string AssetPath = MusouChapterSetup.DataFolder + "/MusouChapter_Ch6.asset";
        const string RootName = "MusouRoute";

        static readonly Vector3[] ProbeWaypoints =
        {
            // 火口の縁 → 灰の斜面 → ①炉の回廊 (-70,-24)
            new Vector3(0f, 0f, -96f), new Vector3(-28f, 0f, -84f), new Vector3(-50f, 0f, -72f), new Vector3(-70f, 0f, -24f),
            // ①炉の回廊 → 第 1 の扉 → ②溶鉄の工房 (-40,52)
            new Vector3(-62.5f, 1f, 16.2f), new Vector3(-40f, 1f, 52f),
            // ②溶鉄の工房 → 第 2 の扉 → ③冷えた溶岩の広場 (54,58)
            new Vector3(-4.3f, 2f, 57f), new Vector3(54f, 2f, 58f),
            // ③冷えた広場 → 第 3 の扉 → 昇降坑 → ④炉の底の手前 (52,-26)
            new Vector3(61.5f, 3f, 37.7f), new Vector3(74f, 3f, 16f), new Vector3(52f, 3f, -26f),
            // ④炉の底の手前 → 炉心への低い道 → ⑤炉心の祭壇 (0,6)
            new Vector3(26f, 4f, -10f), new Vector3(0f, 4f, 6f),
        };

        [MenuItem("Tinker/Chapter6/Setup Volcano Musou")]
        public static void Setup()
        {
            // 先にシーンを開いてからアセットを取得・接続する（OpenScene の UnloadUnusedAssets 対策）。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var asset = MusouChapterSetup.EnsureAsset(
                AssetPath,
                "ch6",
                new[] { 160, 190, 210 },
                new[]
                {
                    new Vector2(-70f, -24f),  // エリア 1：第一層 炉の回廊
                    new Vector2(-40f, 52f),   // エリア 2：第二層 溶鉄の工房
                    new Vector2(54f, 58f),    // エリア 3：第三層 冷えた溶岩の広場（大群の波）
                    new Vector2(52f, -26f),   // 使徒の広場：炉の底の手前
                    new Vector2(0f, 6f),      // 聖骸：炉心の祭壇
                },
                wavePlaza: 2,
                new[] { PerkFamily.Fire, PerkFamily.Berserk, PerkFamily.Steel, PerkFamily.Wisp },
                ProbeWaypoints);

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            var terrain = Terrain.activeTerrain;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/FogWall.mat");
            if (config == null || terrain == null || material == null)
            {
                Debug.LogError("[VolcanoMusouBuilder] GruntHordeConfig / Terrain / FogWall.mat のいずれかが見つかりません。");
                return;
            }

            // 仕様決定事項 2：使徒ヴルカンを炉の底の手前 (52, 4, -26) へ移し、一本道で炉心の祭壇へ繋げる。
            var vulcan = GameObject.Find("General_Vulcan");
            if (vulcan != null)
            {
                vulcan.transform.position = Floor(terrain, 52f, -26f);
                EditorUtility.SetDirty(vulcan);
            }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            var route = root.AddComponent<MusouRouteView>();

            // 各層の扉（Door_1〜Door_3）は VolcanoPresenter がエリア 1〜3 制圧と連動して自動で開く。
            // gates[3] は炉心への低い道の入口を塞ぎ、使徒ヴルカン撃破（BossUnlocked）で開く。
            var coreRoadGate = Gate(root.transform, terrain, material, "炉心への霧", 32f, -14f, 122f, 13f);

            // 炉の外周の近道（火口の縁へ戻る道）は常時封鎖する。
            Gate(root.transform, terrain, material, "外周近道の封鎖霧", 58f, -42f, 20f, 12f, permanent: true);

            var routeData = new SerializedObject(route);
            var gateArr = routeData.FindProperty("_gates");
            gateArr.arraySize = 4;
            gateArr.GetArrayElementAtIndex(0).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(1).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(2).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(3).objectReferenceValue = coreRoadGate;

            var guideArr = routeData.FindProperty("_guides");
            guideArr.arraySize = 4;
            guideArr.GetArrayElementAtIndex(0).objectReferenceValue = Guide(root.transform, Floor(terrain, -62.5f, 16.2f) + Vector3.up * 2.5f);
            guideArr.GetArrayElementAtIndex(1).objectReferenceValue = Guide(root.transform, Floor(terrain, -4.3f, 57f) + Vector3.up * 2.5f);
            guideArr.GetArrayElementAtIndex(2).objectReferenceValue = Guide(root.transform, Floor(terrain, 61.5f, 37.7f) + Vector3.up * 2.5f);
            guideArr.GetArrayElementAtIndex(3).objectReferenceValue = Guide(root.transform, coreRoadGate.transform.position);

            routeData.FindProperty("_alwaysLocked").arraySize = 0;
            routeData.FindProperty("_openAtStart").arraySize = 0;
            routeData.ApplyModifiedPropertiesWithoutUndo();

            var cfgData = new SerializedObject(config);
            cfgData.FindProperty("_musouChapter").objectReferenceValue = asset;
            cfgData.FindProperty("_musouCrowd").intValue = 56;
            cfgData.FindProperty("_musouRoute").objectReferenceValue = route;
            cfgData.FindProperty("_activationRadius").floatValue = 65f;
            cfgData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);

            if (!config.MusouEnabled)
                Debug.LogError("[VolcanoMusouBuilder] MusouEnabled が false のままです。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[VolcanoMusouBuilder] 第 6 章の無双設定（{AssetPath}）と MusouRoute を配置・保存しました。MusouEnabled={config.MusouEnabled}");
        }

        static Vector3 Floor(Terrain terrain, float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
            return p;
        }

        static FogGate Gate(Transform parent, Terrain terrain, Material material, string label,
            float x, float z, float yaw, float width, bool permanent = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = label;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Floor(terrain, x, z) + Vector3.up * 2.4f, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(width, 6.6f, 1f);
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

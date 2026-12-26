using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using TinkerTinker.Perks;
using TinkerTinker.UiKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」（Chapter4_Jungle.unity）へ無双モード（エリア制・案内の光・章設定アセット）を
    /// 決定的に配置するエディタツール。何度実行しても同じ結果になる。
    ///
    /// 【地形と寺院機構に沿った行き戻りゼロの一本道（2 エリア → 使徒シラヌイ → 聖骸ナーガラジャ）】
    ///   参道口 (0,-188) → エリア 1：南の密林・遺跡群 (0,-66)［220 体・制圧で大歯車が回り濠の跳ね橋が自動降下］
    ///   → 跳ね橋を渡り楼門へ → エリア 2：外回廊の中庭 (-40,100)［240 体・大群の波］
    ///   → 使徒の広場：外回廊の中庭中央 (0,68)［使徒シラヌイ・撃破で月の回廊の封印の扉が自動開放］
    ///   → 月の回廊・中央の大塔・空中の石橋 → 聖骸：蛇神の祭壇 (0,188)［ナーガラジャ］。
    ///   ※開けた密林に不自然な霧の壁を立てず、濠の跳ね橋と月の回廊の封印扉という本物の寺院機構だけで完全に仕切る。
    /// </summary>
    public static class JungleMusouBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter4_Jungle.unity";
        public const string AssetPath = MusouChapterSetup.DataFolder + "/MusouChapter_Ch4.asset";
        const string RootName = "MusouRoute";

        static readonly Vector3[] ProbeWaypoints =
        {
            // 参道口 → 小寺院 → ①南の密林・遺跡群 (0,-66)
            new Vector3(0f, 0f, -170f), new Vector3(-6f, 0f, -140f), new Vector3(-4f, 0f, -100f), new Vector3(0f, 0f, -66f),
            // ①遺跡群 → 跳ね橋 → ②外回廊の中庭 (-40,100)
            new Vector3(0f, 1f, -2f), new Vector3(0f, 1f, 20f), new Vector3(0f, 1f, 46f),
            new Vector3(-20f, 1f, 76f), new Vector3(-40f, 1f, 100f),
            // ②外回廊の中庭 → ③使徒の広場 (0,68)
            new Vector3(-20f, 2f, 82f), new Vector3(0f, 2f, 68f),
            // ③使徒の広場 → 月の回廊・大塔 → ④蛇神の祭壇 (0,188)
            new Vector3(0f, 3f, 82f), new Vector3(0f, 3f, 140f), new Vector3(0f, 3f, 188f),
        };

        [MenuItem("Tinker/Chapter4/Setup Jungle Musou")]
        public static void Setup()
        {
            // 先にシーンを開いてからアセットを取得・接続する（OpenScene の UnloadUnusedAssets 対策）。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var asset = MusouChapterSetup.EnsureAsset(
                AssetPath,
                "ch4",
                new[] { 220, 240 },
                new[]
                {
                    new Vector2(0f, -66f),    // エリア 1：南の密林・遺跡群
                    new Vector2(-40f, 100f),  // エリア 2：外回廊の中庭（大群の波）
                    new Vector2(0f, 68f),     // 使徒の広場：外回廊の中庭中央
                    new Vector2(0f, 188f),    // 聖骸：蛇神の祭壇
                },
                wavePlaza: 1,
                new[] { PerkFamily.Steel, PerkFamily.Sky, PerkFamily.Berserk, PerkFamily.Purify },
                ProbeWaypoints);

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            var terrain = Terrain.activeTerrain;
            if (config == null || terrain == null)
            {
                Debug.LogError("[JungleMusouBuilder] GruntHordeConfig または Terrain が見つかりません。");
                return;
            }

            // 使徒シラヌイを外回廊の中庭中央 (0, 6.0, 68) へ移し、一本道で月の回廊・祭壇へ繋げる。
            var shiranui = GameObject.Find("General_Shiranui");
            if (shiranui != null)
            {
                shiranui.transform.position = Floor(terrain, 0f, 68f);
                EditorUtility.SetDirty(shiranui);
            }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            var route = root.AddComponent<MusouRouteView>();

            // 仕切りはすべて既存の寺院機構（エリア 1 制圧→濠の跳ね橋降下、使徒撃破→月の回廊の封印扉開放）が担う。
            var routeData = new SerializedObject(route);
            var gateArr = routeData.FindProperty("_gates");
            gateArr.arraySize = 3;
            gateArr.GetArrayElementAtIndex(0).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(1).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(2).objectReferenceValue = null;

            var guideArr = routeData.FindProperty("_guides");
            guideArr.arraySize = 3;
            guideArr.GetArrayElementAtIndex(0).objectReferenceValue = Guide(root.transform, Floor(terrain, 0f, 6f) + Vector3.up * 2.5f);
            guideArr.GetArrayElementAtIndex(1).objectReferenceValue = Guide(root.transform, Floor(terrain, 0f, 68f) + Vector3.up * 2f);
            guideArr.GetArrayElementAtIndex(2).objectReferenceValue = Guide(root.transform, new Vector3(0f, 19.5f, 81.5f));

            routeData.FindProperty("_alwaysLocked").arraySize = 0;
            routeData.FindProperty("_openAtStart").arraySize = 0;
            routeData.ApplyModifiedPropertiesWithoutUndo();

            var cfgData = new SerializedObject(config);
            cfgData.FindProperty("_musouChapter").objectReferenceValue = asset;
            cfgData.FindProperty("_musouCrowd").intValue = 56;
            cfgData.FindProperty("_musouRoute").objectReferenceValue = route;
            cfgData.FindProperty("_activationRadius").floatValue = 62f;
            cfgData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);

            if (!config.MusouEnabled)
                Debug.LogError("[JungleMusouBuilder] MusouEnabled が false のままです。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[JungleMusouBuilder] 第 4 章の無双設定（{AssetPath}）と MusouRoute を配置・保存しました。MusouEnabled={config.MusouEnabled}");
        }

        static Vector3 Floor(Terrain terrain, float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
            return p;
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

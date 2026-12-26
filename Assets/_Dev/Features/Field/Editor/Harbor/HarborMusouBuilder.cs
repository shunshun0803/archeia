using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using TinkerTinker.Perks;
using TinkerTinker.UiKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 第 2 章「水没した港」（Chapter2_Harbor.unity）へ無双モード（エリア制・霧の門・案内の光・章設定アセット）を
    /// 決定的に配置するエディタツール。何度実行しても同じ結果になる。
    ///
    /// 【道順（Docs/Notes/MusouChapters.md 確定仕様）】
    ///   灯台跡の岬 (0,-122) → エリア 1：沈んだ市場 (0,-34) → エリア 2：造船所 (62,-24)［制圧で東水門が自動開放］
    ///   → エリア 3：倉庫街 (-66,-24)［大群の波・制圧で西水門が自動開放 → 潮が引いて防波堤出現］
    ///   → 使徒の広場：乾いた市場 (0,-48)［使徒グラウコス］→ 聖骸：沖の祭殿 (0,108)［カルキノス］。
    ///   鐘楼の島への運河口 (-78,4) は常時閉じた霧で塞ぎ、一本道のテンポを守る。
    /// </summary>
    public static class HarborMusouBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter2_Harbor.unity";
        public const string AssetPath = MusouChapterSetup.DataFolder + "/MusouChapter_Ch2.asset";
        const string RootName = "MusouRoute";

        static readonly Vector3[] ProbeWaypoints =
        {
            // 岬 → 坂 → ①沈んだ市場 (0,-34)
            new Vector3(0f, 0f, -102f), new Vector3(0f, 0f, -86f), new Vector3(2f, 0f, -70f), new Vector3(0f, 0f, -34f),
            // 市場 → ②造船所 (62,-24)
            new Vector3(26f, 1f, -33f), new Vector3(44f, 1f, -28f), new Vector3(62f, 1f, -24f),
            // 造船所 → 市場経由 → ③倉庫街 (-66,-24)
            new Vector3(44f, 2f, -28f), new Vector3(22f, 2f, -33f), new Vector3(0f, 2f, -34f),
            new Vector3(-26f, 2f, -32f), new Vector3(-48f, 2f, -25f), new Vector3(-66f, 2f, -24f),
            // 倉庫街 → 乾いた市場（使徒の広場 (0,-48)）
            new Vector3(-44f, 3f, -28f), new Vector3(-20f, 3f, -36f), new Vector3(0f, 3f, -48f),
            // 市場 → 防波堤 → 沖の祭殿 (0,108)
            new Vector3(0f, 4f, -10f), new Vector3(0f, 4f, 14f), new Vector3(0f, 4f, 42f),
            new Vector3(0f, 4f, 68f), new Vector3(0f, 4f, 86f), new Vector3(0f, 4f, 108f),
        };

        [MenuItem("Tinker/Chapter2/Setup Harbor Musou")]
        public static void Setup()
        {
            // 【注意】OpenScene は内部で UnloadUnusedAssets を走らせるため、必ず先にシーンを開いてからアセットを取得・接続する。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var asset = MusouChapterSetup.EnsureAsset(
                AssetPath,
                "ch2",
                new[] { 160, 180, 200 },
                new[]
                {
                    new Vector2(0f, -34f),    // エリア 1：沈んだ市場
                    new Vector2(62f, -24f),   // エリア 2：造船所
                    new Vector2(-66f, -24f),  // エリア 3：倉庫街（大群の波）
                    new Vector2(0f, -48f),    // 使徒の広場：乾いた市場
                    new Vector2(0f, 108f),    // 聖骸：沖の祭殿
                },
                wavePlaza: 2,
                new[] { PerkFamily.Frost, PerkFamily.Steel, PerkFamily.Thunder, PerkFamily.Afterglow },
                ProbeWaypoints);

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            var terrain = Terrain.activeTerrain;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/FogWall.mat");
            if (config == null || terrain == null || material == null)
            {
                Debug.LogError("[HarborMusouBuilder] GruntHordeConfig / Terrain / FogWall.mat のいずれかが見つかりません。");
                return;
            }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            var route = root.AddComponent<MusouRouteView>();

            // gates[i] は CanEnter(i + 1, apostleDefeated) で開く。
            //   0: 市場 → 造船所（エリア 1 制圧で開く）
            //   1: 市場 → 倉庫街（エリア 2 制圧で開く）
            //   2: なし（エリア 3 制圧では西の水門が開いて潮が引き、市場へ戻って使徒グラウコスと戦う）
            //   3: 防波堤の入口（使徒グラウコス撃破で開く）
            var eastGate = Gate(root.transform, terrain, material, "造船所への霧", 40f, -29.5f, 103f, 16f);
            var westGate = Gate(root.transform, terrain, material, "倉庫街への霧", -40f, -27.5f, 72f, 18f);
            // 防波堤の霧：潮が引いた後も両脇が深い海になる細い堤道 (0, 14) に置き、使徒撃破前のすり抜けを防ぐ。
            var jettyGate = Gate(root.transform, terrain, material, "防波堤の霧", 0f, 14f, 0f, 16f);
            // 鐘楼の島への土手道：浮き橋の北の細い首根っこ (-80, 34) を塞ぎ、水門の塔を邪魔せず一本道を守る。
            Gate(root.transform, terrain, material, "鐘楼への封鎖霧", -80f, 34f, 0f, 16f, permanent: true);

            var routeData = new SerializedObject(route);
            var gateArr = routeData.FindProperty("_gates");
            gateArr.arraySize = 4;
            gateArr.GetArrayElementAtIndex(0).objectReferenceValue = eastGate;
            gateArr.GetArrayElementAtIndex(1).objectReferenceValue = westGate;
            gateArr.GetArrayElementAtIndex(2).objectReferenceValue = null;
            gateArr.GetArrayElementAtIndex(3).objectReferenceValue = jettyGate;

            var guideArr = routeData.FindProperty("_guides");
            guideArr.arraySize = 4;
            guideArr.GetArrayElementAtIndex(0).objectReferenceValue = Guide(root.transform, eastGate.transform.position);
            guideArr.GetArrayElementAtIndex(1).objectReferenceValue = Guide(root.transform, westGate.transform.position);
            guideArr.GetArrayElementAtIndex(2).objectReferenceValue = Guide(root.transform, Floor(terrain, 0f, -48f) + Vector3.up * 2f);
            guideArr.GetArrayElementAtIndex(3).objectReferenceValue = Guide(root.transform, jettyGate.transform.position);

            routeData.FindProperty("_alwaysLocked").arraySize = 0;
            routeData.FindProperty("_openAtStart").arraySize = 0;
            routeData.ApplyModifiedPropertiesWithoutUndo();

            var cfgData = new SerializedObject(config);
            cfgData.FindProperty("_musouChapter").objectReferenceValue = asset;
            cfgData.FindProperty("_musouCrowd").intValue = 56;
            cfgData.FindProperty("_musouRoute").objectReferenceValue = route;
            cfgData.FindProperty("_activationRadius").floatValue = 42f;
            cfgData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);

            if (!config.MusouEnabled)
                Debug.LogError("[HarborMusouBuilder] MusouEnabled が false のままです（_musouChapter の参照設定に失敗）。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HarborMusouBuilder] 第 2 章の無双設定（{AssetPath}）と MusouRoute を配置・保存しました。MusouEnabled={config.MusouEnabled}");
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

using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using TinkerTinker.Perks;
using TinkerTinker.UiKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」（Chapter3_Marsh.unity）へ無双モード（エリア制・霧の門・案内の光・章設定アセット）を
    /// 決定的に配置するエディタツール。何度実行しても同じ結果になる。
    ///
    /// 【地形に沿った行き戻りゼロの一本道（2 エリア → 雲海の上の使徒 → 水道橋 → 聖骸）】
    ///   沈黙の渡し場 (0,-156) → 葦原の参道 → エリア 1：腐れ沼 (0,-25)［220 体・浮島 3 つの灯籠で霧払い］
    ///   → 東の土手道 (62,-32) → エリア 2：止水の水車場 (108,-42)［240 体・大群の波］
    ///   → 坂を登って雲海の上へ → 使徒の広場：見捨てられた灯台 (104,100)［使徒ネブラ・撃破で赤い霧の壁が晴れる］
    ///   → 崩れた水道橋 → 聖骸：霧の炉の祭殿 (0,140)［バトラクス］。
    ///   ※すべての霧の門を「両脇が深い沼 (-2.5m) の細い土手道」に置くため、すり抜けや不自然な沼横断バリアが発生しない。
    /// </summary>
    public static class MarshMusouBuilder
    {
        public const string ScenePath = "Assets/_Dev/Scenes/Chapter3_Marsh.unity";
        public const string AssetPath = MusouChapterSetup.DataFolder + "/MusouChapter_Ch3.asset";
        const string RootName = "MusouRoute";

        static readonly Vector3[] ProbeWaypoints =
        {
            // 渡し場 → 葦原の参道 → ①腐れ沼 (0,-25)
            new Vector3(0f, 0f, -136f), new Vector3(-5f, 0f, -108f), new Vector3(3f, 0f, -76f),
            new Vector3(-12f, 0f, -42f), new Vector3(0f, 0f, -25f),
            // ①腐れ沼 → 東の土手道 → ②止水の水車場 (108,-42)
            new Vector3(38f, 1f, -18f), new Vector3(62f, 1f, -32f), new Vector3(85f, 1f, -40f), new Vector3(108f, 1f, -42f),
            // ②水車場 → 灯台への坂 → ③見捨てられた灯台（使徒ネブラ (104,100)）
            new Vector3(112f, 2f, -16f), new Vector3(116f, 2f, 20f), new Vector3(110f, 2f, 60f), new Vector3(104f, 2f, 100f),
            // ③灯台 → 崩れた水道橋 → ④霧の炉の祭殿 (0,140)
            new Vector3(90f, 3f, 104f), new Vector3(60f, 3f, 120f), new Vector3(26f, 3f, 136f), new Vector3(0f, 3f, 140f),
        };

        [MenuItem("Tinker/Chapter3/Setup Marsh Musou")]
        public static void Setup()
        {
            // 先にシーンを開いてからアセットを取得・接続する（OpenScene の UnloadUnusedAssets 対策）。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var asset = MusouChapterSetup.EnsureAsset(
                AssetPath,
                "ch3",
                new[] { 220, 240 },
                new[]
                {
                    new Vector2(0f, -25f),    // エリア 1：腐れ沼
                    new Vector2(108f, -42f),  // エリア 2：止水の水車場（大群の波）
                    new Vector2(104f, 100f),  // 使徒の広場：見捨てられた灯台（雲海の上）
                    new Vector2(0f, 140f),    // 聖骸：霧の炉の祭殿
                },
                wavePlaza: 1,
                new[] { PerkFamily.Purify, PerkFamily.Afterglow, PerkFamily.Wisp, PerkFamily.Frost },
                ProbeWaypoints);

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            var terrain = Terrain.activeTerrain;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/FogWall.mat");
            if (config == null || terrain == null || material == null)
            {
                Debug.LogError("[MarshMusouBuilder] GruntHordeConfig / Terrain / FogWall.mat のいずれかが見つかりません。");
                return;
            }

            // 使徒ネブラを見捨てられた灯台の丘 (104, 16, 100) へ移し、雲海の上の決戦 → 水道橋 → 祭殿の一本道にする。
            var nebula = GameObject.Find("General_Nebula");
            if (nebula != null)
            {
                nebula.transform.position = Floor(terrain, 104f, 100f);
                EditorUtility.SetDirty(nebula);
            }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            var route = root.AddComponent<MusouRouteView>();

            // gates[i] は CanEnter(i + 1, apostleDefeated) で開く。すべて両脇が深い沼 (-2.5m) の細い土手道に置く。
            //   0: 腐れ沼 → 止水の水車場（東の土手道）
            //   1: 止水の水車場 → 見捨てられた灯台（灯台への坂）
            //   2: なし（使徒ネブラ撃破で水道橋の先の赤い霧の壁 LanternSeal が自動で晴れる）
            var millPathGate = Gate(root.transform, terrain, material, "水車場への霧", 62f, -32f, 115f, 16f);
            var lighthouseGate = Gate(root.transform, terrain, material, "灯台坂への霧", 112f, -16f, 0f, 16f);

            // 旧2エリア構成時の常時封鎖霧（白骨の森への封鎖霧等）は3エリア構成（エリア2＝白骨の森）で
            // 進行不能を引き起こすため配置しない。進行制御はバトル結界リングと LanternSeal（RedFogSeal）で行う。

            var routeData = new SerializedObject(route);
            var gateArr = routeData.FindProperty("_gates");
            gateArr.arraySize = 3;
            gateArr.GetArrayElementAtIndex(0).objectReferenceValue = millPathGate;
            gateArr.GetArrayElementAtIndex(1).objectReferenceValue = lighthouseGate;
            gateArr.GetArrayElementAtIndex(2).objectReferenceValue = null;

            var guideArr = routeData.FindProperty("_guides");
            guideArr.arraySize = 3;
            guideArr.GetArrayElementAtIndex(0).objectReferenceValue = Guide(root.transform, millPathGate.transform.position);
            guideArr.GetArrayElementAtIndex(1).objectReferenceValue = Guide(root.transform, lighthouseGate.transform.position);
            guideArr.GetArrayElementAtIndex(2).objectReferenceValue = Guide(root.transform, Floor(terrain, 27.1f, 135.4f) + Vector3.up * 2.5f);

            routeData.FindProperty("_alwaysLocked").arraySize = 0;
            routeData.FindProperty("_openAtStart").arraySize = 0;
            routeData.ApplyModifiedPropertiesWithoutUndo();

            var cfgData = new SerializedObject(config);
            cfgData.FindProperty("_musouChapter").objectReferenceValue = asset;
            cfgData.FindProperty("_musouCrowd").intValue = 56;
            cfgData.FindProperty("_musouRoute").objectReferenceValue = route;
            cfgData.FindProperty("_activationRadius").floatValue = 58f;
            cfgData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);

            if (!config.MusouEnabled)
                Debug.LogError("[MarshMusouBuilder] MusouEnabled が false のままです。");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[MarshMusouBuilder] 第 3 章の無双設定（{AssetPath}）と MusouRoute を配置・保存しました。MusouEnabled={config.MusouEnabled}");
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

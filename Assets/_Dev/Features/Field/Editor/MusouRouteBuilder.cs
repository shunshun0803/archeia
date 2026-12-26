using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.UiKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>既存の道の分岐口に霧と案内灯を置く。地形や既存の配置には触れない。</summary>
    static class MusouRouteBuilder
    {
        const string RootName = "MusouRoute";

        [MenuItem("Tinker/Chapter1/Build Musou Route")]
        public static void Build()
        {
            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            var terrain = Terrain.activeTerrain;
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/FogWall.mat");
            if (config == null || !config.MusouEnabled || terrain == null || material == null)
            {
                Debug.LogWarning("無双試作の設定がある第1章と、霧の素材を開いてから実行してください。");
                return;
            }

            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "無双の道を組み立てる");
            var route = root.AddComponent<MusouRouteView>();
            // 道順（2026-12-06 エリア 4 つ化）：中庭の東の裏口 → 崖沿いの小道 → ①岩場 → 東の分岐 → ②平原 → ③森 → ④塔跡 → 使徒。
            // gates[k] は「エリア k+1 を片付けたら開く」霧。幅は道の半幅の両側まで確保する。
            FogGate[] gates =
            {
                Gate(root.transform, terrain, material, "岩場の霧", 33f, -11f, 111f, 16f), // 岩場 → 平原（もとは常時閉じていた東の分岐）
                Gate(root.transform, terrain, material, "平原の霧", -34f, -1f, 285f, 15f),
                Gate(root.transform, terrain, material, "森の霧", -65f, 19f, 338f, 14f),
                Gate(root.transform, terrain, material, "塔跡の霧", -47f, 51f, 55f, 14f)
            };
            // 中庭の出口を北の門から東の裏口へ替える：
            //  ・チュートリアルの出口（TutorialArea の霧）を、裏口の内側に置いた新しい霧にする（終わるまで裏口から出られない）
            //  ・もとの出口（北の門の霧）は無双の間ずっと閉じる（谷道から平原へ、岩場を飛ばして行けないように）
            //  ・裏口の近道の扉は始めから開けておく（外からしか開かない扉なので、中庭の側からは開けられない）
            var tutorial = Object.FindFirstObjectByType<TinkerTinker.Tutorial.TutorialArea>();
            FogGate northGate = null;
            if (tutorial != null)
                foreach (var g in tutorial.GetComponentsInChildren<FogGate>(true))
                    if (northGate == null || Vector3.Distance(g.transform.position, StartAreaBuilder.GatePosition)
                                          < Vector3.Distance(northGate.transform.position, StartAreaBuilder.GatePosition)) northGate = g;
            Vector3 backDoor = ExplorationLayout.CourtyardBackDoor + Vector3.left * 1.5f; // 扉の板の 1.5m 内側
            var backGate = Gate(root.transform, terrain, material, "裏口の霧", backDoor.x, backDoor.z, 90f, 7f);
            if (tutorial != null)
            {
                var tutorialData = new SerializedObject(tutorial);
                tutorialData.FindProperty("_exitGate").objectReferenceValue = backGate;
                tutorialData.ApplyModifiedProperties();
            }
            TinkerTinker.Travel.ShortcutDoor backDoorSlab = null;
            foreach (var d in Object.FindObjectsByType<TinkerTinker.Travel.ShortcutDoor>(FindObjectsSortMode.None))
                if (d.Id == "courtyard_backdoor") backDoorSlab = d;
            // 別の既存の道は常時閉じ、参道への近道から先行できないようにする。
            Gate(root.transform, terrain, material, "森の脇道", -83f, 7f, 284f, 10f, true);
            Gate(root.transform, terrain, material, "塔跡の近道", -29f, 22f, 305f, 10f, true);
            var routeData = new SerializedObject(route);
            var gateArray = routeData.FindProperty("_gates");
            gateArray.arraySize = gates.Length;
            var guideArray = routeData.FindProperty("_guides");
            guideArray.arraySize = gates.Length + 1;
            for (int i = 0; i < gates.Length; i++)
            {
                gateArray.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
                guideArray.GetArrayElementAtIndex(i).objectReferenceValue = Guide(root.transform, gates[i].transform.position);
            }
            guideArray.GetArrayElementAtIndex(gates.Length).objectReferenceValue =
                Guide(root.transform, Floor(terrain, -29f, 62f) + Vector3.up * 1.7f);
            var locked = routeData.FindProperty("_alwaysLocked");
            locked.arraySize = northGate != null ? 1 : 0;
            if (northGate != null) locked.GetArrayElementAtIndex(0).objectReferenceValue = northGate;
            var doors = routeData.FindProperty("_openAtStart");
            doors.arraySize = backDoorSlab != null ? 1 : 0;
            if (backDoorSlab != null) doors.GetArrayElementAtIndex(0).objectReferenceValue = backDoorSlab;
            routeData.ApplyModifiedProperties();
            if (northGate == null || backDoorSlab == null) Debug.LogWarning("無双の道：北の門の霧か、中庭の裏口の扉が見つかりませんでした。");
            var configData = new SerializedObject(config);
            configData.FindProperty("_musouRoute").objectReferenceValue = route;
            configData.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(config.gameObject.scene);
            EditorSceneManager.SaveScene(config.gameObject.scene);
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

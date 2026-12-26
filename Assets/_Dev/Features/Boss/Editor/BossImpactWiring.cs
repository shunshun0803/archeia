using TinkerTinker.CombatVfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 全 6 章のシーン上のすべての BossView へ、そのシーンの ImpactLayersEmitter / GroundMarkEmitter を
    /// 決定的に配線するエディタツール。
    ///
    /// 【なぜ】第 2〜6 章のボス・使徒（全 11 体）で _impactLayers / _groundMarks が未配線（null）になっており、
    ///   潮柱（Geyser）や地面叩きつけ（GroundImpact）の自作 VFX が丸ごとスキップされていたため（2026-12-09 発覚）。
    /// </summary>
    public static class BossImpactWiring
    {
        static readonly string[] ScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        [MenuItem("Tinker/Boss/Wire Boss Impact VFX (All Chapters)")]
        public static void WireAll()
        {
            string start = EditorSceneManager.GetActiveScene().path;
            int totalWired = 0;
            foreach (var path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var layers = Object.FindFirstObjectByType<ImpactLayersEmitter>();
                var marks = Object.FindFirstObjectByType<GroundMarkEmitter>();
                int count = 0;
                foreach (var boss in Object.FindObjectsByType<BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var so = new SerializedObject(boss);
                    bool changed = false;
                    var il = so.FindProperty("_impactLayers");
                    if (il != null && il.objectReferenceValue != layers) { il.objectReferenceValue = layers; changed = true; }
                    var gm = so.FindProperty("_groundMarks");
                    if (gm != null && gm.objectReferenceValue != marks) { gm.objectReferenceValue = marks; changed = true; }
                    if (changed)
                    {
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(boss);
                        count++;
                    }
                }
                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    totalWired += count;
                    Debug.Log($"[BossImpactWiring] {scene.name}：{count} 体の BossView へ ImpactLayers/GroundMarks を配線・保存しました。");
                }
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
            Debug.Log($"[BossImpactWiring] 全章の配線完了（合計 {totalWired} 体更新）。");
        }
    }
}

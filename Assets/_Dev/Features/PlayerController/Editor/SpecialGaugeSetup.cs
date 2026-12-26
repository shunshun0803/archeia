using TinkerTinker.CombatVfx;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// 特殊ゲージ（△ の特殊攻撃）の保存済みの値を、5 つのシーン（第 1 章・祠・第 2〜4 章）へ書く（何度実行しても同じ結果）。
    ///
    /// 【書くもの】
    ///  ・Player に SpecialBladeGlow（剣の輪郭光。材質 SpecialBladeGlow.mat と、剣閃を明るくするための CombatVfxConfig を結ぶ）
    ///  ・言伝（HintMessage）の古い文言（強攻撃・派生攻撃）を特殊攻撃の言い方へ
    /// 特殊ゲージの数値（溜まる量など）は PlayerResourceSettings の 0 を既定値に読み替えるのでシーンへは書かない。
    /// </summary>
    public static class SpecialGaugeSetup
    {
        const string MaterialPath = "Assets/_Dev/ShaderLab/Materials/SpecialBladeGlow.mat";

        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Hub.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
        };

        static readonly (string from, string to)[] HintReplacements =
        {
            ("盾の兵には△の強攻撃\n盾ごと崩せる", "盾の兵には特殊攻撃（△）\n盾ごと崩せる"),
            ("スキルか派生攻撃で崩そう", "スキルか強化特殊攻撃（△ 長押し）で崩そう"),
        };

        [MenuItem("Tinker/Player/Setup Special Gauge (All Scenes)")]
        public static void SetupAllScenes()
        {
            var material = EnsureMaterial();
            EditorSceneManager.SaveOpenScenes();
            string original = EditorSceneManager.GetActiveScene().path;
            int glow = 0, hints = 0;
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var view = Object.FindFirstObjectByType<PlayerView>();
                if (view != null)
                {
                    var comp = view.GetComponent<SpecialBladeGlow>();
                    if (comp == null) comp = Undo.AddComponent<SpecialBladeGlow>(view.gameObject);
                    var so = new SerializedObject(comp);
                    so.FindProperty("_glowMaterial").objectReferenceValue = material;
                    so.FindProperty("_vfxConfig").objectReferenceValue = Object.FindFirstObjectByType<CombatVfxConfig>();
                    so.FindProperty("_overlayScale").floatValue = 1.22f; // 輪郭が刃の外へにじむ大きさ
                    so.ApplyModifiedPropertiesWithoutUndo();
                    glow++;
                }
                foreach (var hint in Object.FindObjectsByType<HintMessage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var hso = new SerializedObject(hint);
                    var text = hso.FindProperty("_text");
                    string t = text.stringValue;
                    foreach (var (from, to) in HintReplacements) t = t.Replace(from, to);
                    if (t == text.stringValue) continue;
                    text.stringValue = t;
                    hso.ApplyModifiedPropertiesWithoutUndo();
                    hints++;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            Debug.Log($"[SpecialGaugeSetup] 剣の光を {glow} シーンに設定、言伝を {hints} 件書き換えました。");
        }

        /// <summary>剣の輪郭光の材質（回避の残像と同じ Unlit/Afterimage の暖かい白金）。無ければ作る。</summary>
        static Material EnsureMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m != null) return m;
            var shader = Shader.Find("Unlit/Afterimage");
            m = new Material(shader) { name = "SpecialBladeGlow" };
            m.SetColor("_Color", new Color(2.4f, 1.9f, 1.0f, 1f));
            AssetDatabase.CreateAsset(m, MaterialPath);
            AssetDatabase.SaveAssets();
            return m;
        }
    }
}

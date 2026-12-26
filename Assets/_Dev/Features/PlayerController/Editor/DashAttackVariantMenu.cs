using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// ダッシュ攻撃の候補（B2 / B3 / B8）を切り替えるメニュー（2026-11-15 試遊）。
    /// メニュー <c>Tinker/Animation/Dash Attack Variant/B2|B3|B8</c>（今の候補にチェックが付く）。
    ///
    /// 【やること】①Animator（PlayerLocomotion.controller）の Attack5 ステートのクリップを差し替える
    /// ②各章のシーン（Dev / Chapter2_Harbor / Chapter3_Marsh / Chapter4_Jungle / Hub）の PlayerView._dashAttackVariant を同じ値にして保存する。
    /// 【なぜシーンも書くか】クリップと「そのクリップに合う当たり区間」（<see cref="DashAttackVariants"/>）は必ず対で変えないと空振りするため。
    /// チェックの判定は Animator の Attack5 のクリップ名（＝実際に鳴る・動く方）を見る。
    /// </summary>
    public static class DashAttackVariantMenu
    {
        const string ControllerPath = "Assets/_Dev/Animation/PlayerLocomotion.controller";
        const string MenuRoot = "Tinker/Animation/Dash Attack Variant/";

        static readonly string[] ScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Hub.unity",
        };

        [MenuItem(MenuRoot + "B2")] static void SetB2() => Apply(DashAttackVariant.B2);
        [MenuItem(MenuRoot + "B3")] static void SetB3() => Apply(DashAttackVariant.B3);
        [MenuItem(MenuRoot + "B8")] static void SetB8() => Apply(DashAttackVariant.B8);

        [MenuItem(MenuRoot + "B2", true)] static bool ValidateB2() { UnityEditor.Menu.SetChecked(MenuRoot + "B2", Current() == "B2"); return true; }
        [MenuItem(MenuRoot + "B3", true)] static bool ValidateB3() { UnityEditor.Menu.SetChecked(MenuRoot + "B3", Current() == "B3"); return true; }
        [MenuItem(MenuRoot + "B8", true)] static bool ValidateB8() { UnityEditor.Menu.SetChecked(MenuRoot + "B8", Current() == "B8"); return true; }

        static AnimatorState FindAttack5(AnimatorController c)
        {
            foreach (var l in c.layers)
                foreach (var cs in l.stateMachine.states)
                    if (cs.state.name == "Attack5") return cs.state;
            return null;
        }

        static string Current()
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var s = c != null ? FindAttack5(c) : null;
            return s != null && s.motion != null ? s.motion.name : "";
        }

        public static void Apply(DashAttackVariant v)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var state = controller != null ? FindAttack5(controller) : null;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{DashAttackClipExtractor.OutFolder}/{DashAttackVariants.ClipName(v)}.anim");
            if (state == null || clip == null)
            {
                Debug.LogError($"[DashAttackVariantMenu] Attack5 ステートかクリップが見つかりません（先に Extract Dash Attack Clips）: {v}");
                return;
            }
            state.motion = clip;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            // 開いているシーンを覚えて、終わったら戻す。
            string original = EditorSceneManager.GetActiveScene().path;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int n = 0;
            foreach (var path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var pv in Object.FindObjectsOfType<PlayerView>(true))
                {
                    var so = new SerializedObject(pv);
                    var p = so.FindProperty("_dashAttackVariant");
                    if (p == null) continue;
                    p.enumValueIndex = (int)v;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    n++;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            Debug.Log($"[DashAttackVariantMenu] ダッシュ攻撃 = {v}（Attack5 のクリップ差し替え＋{n} 個の PlayerView を更新）");
        }
    }
}

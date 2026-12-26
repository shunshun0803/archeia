using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// メニュー Tinker/Boss/Log Boss Brain（チェック付き・EditorPrefs）：ON の間、頭脳を持つボス（今はカエル）が
    /// 何かを決めるたびに「なぜ・何を」をコンソールに出す（[BossBrain] 回復を咎める → 跳びのしかかり など）。
    /// 実プレイで頭脳の効き方（咎めすぎ・読みすぎ）を確かめて、FrogBrain の定数を調整するため。エディタだけ。
    /// </summary>
    public static class BossBrainMenu
    {
        const string MenuPath = "Tinker/Boss/Log Boss Brain";

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            bool on = !EditorPrefs.GetBool(BossPresenter.LogBrainPrefKey, false);
            EditorPrefs.SetBool(BossPresenter.LogBrainPrefKey, on);
            Debug.Log($"[BossBrain] 頭脳のログ：{(on ? "ON" : "OFF")}");
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(MenuPath, EditorPrefs.GetBool(BossPresenter.LogBrainPrefKey, false));
            return true;
        }
    }
}

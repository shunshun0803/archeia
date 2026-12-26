using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using UnityEditor;
using UnityEngine;
using VContainer;

namespace TinkerTinker.Travel.EditorTools
{
    /// <summary>
    /// エディタのデバッグ開始（「Start At Chapter N」「Start At Boss」）で途中の章から始めた時、祝福のレベルを少し持たせる。
    ///
    /// 【なぜ】祝福は章ごとにリセットされ、ふつうに遊べば章の途中で 5〜7 レベルになっている。デバッグで章の頭から始めると
    /// Lv1 のまま後半の敵・ボスと戦うことになり、「ボスが固い？プレイヤーが弱い？」と感じた（2026-11-27 の第 5 章の試遊）。
    /// そこで、遊べる状態になった瞬間に <see cref="TargetLevel"/> までの経験値を 1 回だけ足す（祝福は自分で選ぶ）。
    /// エディタだけ・ビルドには入らない。第 1 章（デバッグ開始なし）には何もしない。
    /// </summary>
    [InitializeOnLoad]
    public static class DebugChapterBoost
    {
        /// <summary>デバッグ開始で持たせるレベル（ふつうに遊んだ章の後半くらい）。</summary>
        const int TargetLevel = 6;

        static readonly string[] Keys =
        {
            "TinkerTinker.StartAtChapter2", "TinkerTinker.StartAtChapter3", "TinkerTinker.StartAtChapter4",
            "TinkerTinker.StartAtChapter5", "TinkerTinker.StartAtChapter6", "TinkerTinker.StartAtBoss",
        };

        static bool _done;

        static DebugChapterBoost()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && AnyDebugStart())
                {
                    _done = false;
                    EditorApplication.update += WaitAndGrant;
                }
                else if (change == PlayModeStateChange.ExitingPlayMode)
                {
                    EditorApplication.update -= WaitAndGrant;
                }
            };
        }

        static bool AnyDebugStart()
        {
            foreach (var k in Keys) if (EditorPrefs.GetBool(k, false)) return true;
            return false;
        }

        /// <summary>スコープが出来て遊べる状態になったら、足りない分の経験値を 1 回だけ足す。</summary>
        static void WaitAndGrant()
        {
            if (_done || !Application.isPlaying) return;
            var scope = Object.FindFirstObjectByType<PlayerControllerScope>();
            if (scope == null || scope.Container == null) return;
            if (!scope.Container.Resolve<StoryModel>().PlayReady.CurrentValue) return;
            _done = true;
            EditorApplication.update -= WaitAndGrant;

            var perks = scope.Container.Resolve<PerkModel>();
            if (!perks.Enabled) return; // 祠など祝福の無い場所
            int need = PerkRules.CumulativeXp(TargetLevel) - PerkRules.CumulativeXp(perks.Level.CurrentValue) - perks.XpIntoLevel;
            if (need <= 0) return;
            perks.AddXp(need);
            Debug.Log($"[DebugChapterBoost] デバッグ開始なので祝福を Lv{TargetLevel} まで上げました（経験値 +{need}）。");
        }
    }
}

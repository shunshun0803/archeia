using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// ボスの頭脳の配線（技の性格 BossMoveTags と、BossSettings.Brain の種類）を 1 か所にまとめる。
    ///
    /// 【なぜここに表を持つか】竜の技データ（DragonMoveset.asset）は手で作ったアセットで組み立てのコードが無い。
    /// カニ・武将は組み立てのコードがあるが、技は名前で引けるので、どのボスも「技の名前 → 性格」の表をここに置き、
    /// 組み立て（CrabBuilder・GeneralBuilder）とメニュー <c>Tinker/Boss/Apply Boss Brains</c> の両方がここを使う。
    /// カエルは最初に組み立てのコード（FrogBuilder）に直接書いたので、そちらに任せる。
    ///
    /// 性格の付け方（BossMoveTags）：Fast＝出が速い（振り終わりを突く）、GuardBreak＝重い一撃（固いガードをガード不能で崩す）、
    /// GapCloser＝遠くから詰める（回復・離れた相手に）、MultiHit＝何度も当たる・溜め（回避を読む）、Ranged＝飛び道具・遠間、
    /// Sweep＝横・後ろに広い（回り込まれた時）。連携の続き（重みの小さい 2 段目以降）は頭脳からはほぼ選ばれないので付けなくてよい。
    /// </summary>
    public static class BossBrainSetup
    {
        const BossMoveTags Fast = BossMoveTags.Fast, Guard = BossMoveTags.GuardBreak, Gap = BossMoveTags.GapCloser,
                           Multi = BossMoveTags.MultiHit, Ranged = BossMoveTags.Ranged, Sweep = BossMoveTags.Sweep;

        /// <summary>技データ（アセットの名前）→ 頭脳の種類と、技の名前 → 性格。</summary>
        static readonly Dictionary<string, (BossBrainKind kind, Dictionary<string, BossMoveTags> tags)> Table = new()
        {
            ["DragonMoveset"] = (BossBrainKind.Dragon, new()
            {
                ["素早い爪・右"] = Fast, ["素早い爪・左"] = Fast,
                ["直線ブレス"] = Ranged,
                ["尻尾なぎ払い"] = Sweep,                 // 横・後ろ（60〜180°）だけ
                ["重い爪・右"] = Guard, ["重い爪・左"] = Guard,
                ["噛みつき→尻尾"] = Multi,
                ["叩きつけ"] = Guard,
                ["飛びかかり"] = Gap | Guard,             // 14m の間合い詰め
                ["尻尾なぎ払い・改"] = Sweep,             // 全周
                ["薙ぎ払いブレス"] = Ranged | Sweep,
                ["暴れ引っかき"] = Multi | Guard,
            }),
            ["CrabMoveset"] = (BossBrainKind.Crab, new()
            {
                ["大鋏の振り下ろし"] = Fast,
                ["叩き潰し"] = Guard,
                ["全身の叩きつけ"] = Sweep | Guard,       // 全周（回り込んだ相手に）
                ["跳びかかり"] = Gap | Guard,
                ["突進"] = Gap,
                ["三連の鋏"] = Multi,
                ["挑発"] = Ranged,                       // 泡を吐いてから必ず大技へ
            }),
            ["GeneralMoveset"] = (BossBrainKind.General, new() // 守護将ヴァルガ（大剣）
            {
                ["横薙ぎ"] = Fast | Sweep,
                ["叩きつけ"] = Guard,
                ["大上段"] = Guard,
                ["薙ぎ払い連撃"] = Multi | Sweep,
                ["跳び斬り"] = Gap | Guard,
                ["突進斬り"] = Gap,
                ["大地割り"] = Guard,
                ["回転斬り"] = Sweep,
            }),
            ["SpearGeneralMoveset"] = (BossBrainKind.General, new() // 潮槍将グラウコス（槍）
            {
                ["穿ち突き"] = Fast,
                ["薙ぎ返し"] = Sweep,
                ["跳び突き下ろし"] = Guard,
                ["二段突き"] = Fast | Multi,
                ["遠間突き"] = Gap,                      // 長い間合い
                ["大突き"] = Guard,
                ["突進突き"] = Gap,
                ["旋槍"] = Sweep,
                ["乱れ突き"] = Multi,
                ["天槍落とし"] = Gap | Guard,
                ["連突き"] = Multi,
            }),
            ["AssassinGeneralMoveset"] = (BossBrainKind.General, new() // 影刃将ネブラ（暗殺者）
            {
                ["斬り払い"] = Fast,
                ["逆手突き"] = Fast,
                ["二連"] = Fast | Multi,
                ["跳び斬り"] = Gap,
                ["影刺し"] = Guard,
                ["足払い"] = Fast | Sweep,
                ["瞬影斬"] = Gap,
                ["影縫い"] = Guard,
                ["影の乱舞"] = Multi,
            }),
            ["DualGeneralMoveset"] = (BossBrainKind.General, new() // 嵐刃将テンペスタ（二刀）
            {
                ["二刀の連斬"] = Fast | Multi,
                ["交差の返し"] = Fast | Multi,
                ["三連・払い"] = Fast | Multi,
                ["五連・締め"] = Fast,
                ["六連・斬り上げ"] = Fast | Multi,
                ["交差斬り"] = Fast | Guard,             // 両手が同時＝ガードを崩す
                ["旋刃"] = Gap | Multi,                  // 回りながら 6.6m 詰める
                ["跳び斬り"] = Gap | Guard,
                ["十字の大交差"] = Gap | Guard,
                ["雷刃・走り"] = Guard | Sweep,
                ["雷刃・落とし"] = Guard | Sweep,
                ["雷迅の連撃"] = Gap | Multi,
                ["無限の刃"] = Multi,
            }),
            ["SharkMoveset"] = (BossBrainKind.Shark, new() // 嵐牙の番人テュポーン（サメ）
            {
                ["噛みつき・右"] = Fast,
                ["噛みつき・左"] = Fast,
                ["叩きつけ"] = Guard | Multi,            // 溜めあり＝回避を読む
                ["尾の薙ぎ・右"] = Sweep,
                ["尾の薙ぎ・左"] = Sweep,
                ["尾の回転"] = Sweep | Guard,
                ["突進"] = Gap | Guard,                  // 9m 突っ込む＝離れた相手・回復を咎める
                ["飛びかかり"] = Gap | Guard,
                ["挑発"] = Ranged,                       // 予告してから必ず大技へ
                ["二連突進"] = Gap,
            }),
            ["KatanaGeneralMoveset"] = (BossBrainKind.General, new() // 静刃将シラヌイ（刀）
            {
                ["一閃"] = Fast,
                ["返し"] = Fast,
                ["踏み込み斬り"] = Gap,
                ["二段斬り"] = Fast | Multi,
                ["大薙ぎ"] = Sweep,
                ["三連閃"] = Multi,
                ["雷閃"] = Guard,
                ["地擦り"] = Guard | Sweep,
                ["飛燕落とし"] = Gap | Guard,
                ["百花繚乱"] = Gap | Multi,
                ["瞬閃"] = Gap | Fast,                  // 9m 踏み込みの居合
                ["居合連斬"] = Multi,
            }),
        };

        /// <summary>技データに性格を書く（表に無い技データ・技は触らない）。書いたら true。</summary>
        public static bool ApplyTags(BossMoveset moveset)
        {
            if (moveset == null || !Table.TryGetValue(moveset.name, out var entry)) return false;
            foreach (var a in moveset.Attacks)
                a.Tags = entry.tags.TryGetValue(a.Name, out var t) ? t : BossMoveTags.None;
            EditorUtility.SetDirty(moveset);
            return true;
        }

        /// <summary>技データから頭脳の種類（表に無ければ None）。</summary>
        public static BossBrainKind KindFor(BossMoveset moveset) =>
            moveset != null && Table.TryGetValue(moveset.name, out var entry) ? entry.kind : BossBrainKind.None;

        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
        };

        /// <summary>
        /// 今あるシーンのボス・武将へ頭脳を入れる：技データに性格を書き、BossView の設定の Brain を技データに合わせる。
        /// 組み立てをやり直さずに済む（組み立てのコードも同じ表を使うので、作り直しても同じになる）。
        /// </summary>
        [MenuItem("Tinker/Boss/Apply Boss Brains")]
        public static void ApplyToScenes()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:BossMoveset"))
                ApplyTags(AssetDatabase.LoadAssetAtPath<BossMoveset>(AssetDatabase.GUIDToAssetPath(guid)));
            AssetDatabase.SaveAssets();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string active = EditorSceneManager.GetActiveScene().path;
            var settingsField = typeof(BossView).GetField("_settings", BindingFlags.NonPublic | BindingFlags.Instance);
            var movesetField = typeof(BossView).GetField("_moveset", BindingFlags.NonPublic | BindingFlags.Instance);
            int changed = 0;
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var view in Object.FindObjectsByType<BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var kind = KindFor(movesetField.GetValue(view) as BossMoveset);
                    var s = (BossSettings)settingsField.GetValue(view);
                    if (kind == BossBrainKind.None || s.Brain == kind) continue;
                    s.Brain = kind;
                    settingsField.SetValue(view, s);
                    EditorUtility.SetDirty(view);
                    changed++;
                    Debug.Log($"[BossBrainSetup] {view.DisplayName}（{System.IO.Path.GetFileNameWithoutExtension(path)}）に頭脳 {kind} を入れました。");
                }
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(active)) EditorSceneManager.OpenScene(active, OpenSceneMode.Single);
            Debug.Log($"[BossBrainSetup] 頭脳を入れました（{changed} 体）。");
        }
    }
}

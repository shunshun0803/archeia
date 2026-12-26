using System;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 部位の破壊（2026-10-29、TASKS.md C「部位の破壊（角・尻尾が折れると技が変わる）」）の決まり（純粋関数）。
    ///
    /// 【何が壊れるか】食らい判定の名前から決まる「壊せる部位」（Combat/Hurtbox.BreakKeyFromName）：
    ///   tail＝尾（竜・ヘビ）／launcher＝背中の発射台（カエル）／bigclaw＝大きな爪（カニ）。
    /// 【壊れると】その部位に溜まったダメージが最大 HP の <see cref="BreakRatio"/> を超えたら、部位が千切れて（骨を縮めて消す）転び、
    ///   その部位を使う技を封じる（尾の薙ぎ・尾の叩きつけ・尾の巻きつけ／ロケットの斉射／大きな爪の振り下ろし）＝残りの技で戦い方が変わる。
    ///   ご褒美に経験値。倒れて灯火台からやり直すと元に戻る（ボス戦のやり直し）。
    /// </summary>
    public static class BossPartBreak
    {
        public const string Tail = "tail", Launcher = "launcher", BigClaw = "bigclaw";

        /// <summary>壊れるまでの量（最大 HP に対する割合）。部位の反応（頭 5%・脚 9%）より多く＝狙って斬り続けた結果。</summary>
        public const float BreakRatio = 0.1f;

        /// <summary>壊した時のご褒美（経験値）。</summary>
        public const int EmberReward = 40;

        /// <summary>知らせに出す部位の名前。</summary>
        public static string DisplayName(string key) => key switch
        {
            Tail => "尾",
            Launcher => "発射台",
            BigClaw => "大爪",
            _ => "部位",
        };

        /// <summary>この技が壊れた部位を使うか（使うなら封じる）。</summary>
        public static bool UsesPart(BossAttackDefinition def, string key)
        {
            if (def == null || string.IsNullOrEmpty(key)) return false;
            if (key == Launcher) return def.ProjectileCount > 0;
            if (def.Hits == null) return false;
            foreach (var h in def.Hits)
            {
                if (string.IsNullOrEmpty(h.Part)) continue;
                if (key == Tail && h.Part.IndexOf("tail", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (key == BigClaw && string.Equals(h.Part, "ClawR", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}

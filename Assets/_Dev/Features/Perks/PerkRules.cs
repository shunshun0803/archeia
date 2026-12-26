using System;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 経験値とレベルの曲線（純粋関数）。
    ///
    /// 【決め方】「1 章で 6〜7 回レベルが上がる」ように合わせた（章ごとの経験値の見積もりは Tinker/Perks/Audit Chapter XP）。
    ///   各章の確実に手に入る経験値（拠点・部隊・機騎士・ボス。欠片と同じ値）は 第 1 章 約 296・第 2 章 約 519・第 3 章 約 370・第 4 章 約 589。
    ///   拠点の制圧ボーナス（<see cref="CampCaptureXp"/> × 拠点数）を足し、必要経験値を
    ///     レベル 1→2 = 30（チュートリアルの終わりに与える分）、レベル L→L+1 = 45 + 14 × (L − 2)（L ≥ 2）
    ///   にすると、チュートリアル込みで 第 1 章 6 回・第 2 章 7 回・第 3 章 6 回・第 4 章 8 回（部隊を倒し尽くした場合）になる。
    ///   平原を歩き回る雑魚（倒し放題）を狩れば、その分は上乗せ。
    /// </summary>
    public static class PerkRules
    {
        /// <summary>レベル 1 → 2 に必要な経験値。序盤からテンポよく祝福を選べるように軽めに設定。</summary>
        public const int FirstLevelXp = 16;

        /// <summary>拠点を制圧した時にまとめて入る経験値（兵長 15 点とは別。無双の「拠点を落とした」手応え）。</summary>
        public const int CampCaptureXp = 35;

        /// <summary>レベルの上限（これ以上は上がらない。1 章で届かない高さ）。</summary>
        public const int MaxLevel = 30;

        /// <summary>レベル level から次のレベルへ上がるのに必要な経験値（群れを 1〜2 箇所薙ぎ払うたびにポンポン上がるテンポ）。</summary>
        public static int XpToNext(int level)
        {
            if (level <= 1) return FirstLevelXp;
            return 22 + 8 * (level - 2);
        }

        /// <summary>そのレベルに届くのに必要な経験値の合計（レベル 1 は 0）。</summary>
        public static int CumulativeXp(int level)
        {
            int sum = 0;
            for (int l = 1; l < level; l++) sum += XpToNext(l);
            return sum;
        }

        /// <summary>経験値の合計から今のレベルを求める（1 から始まる）。</summary>
        public static int LevelFor(int totalXp)
        {
            int level = 1;
            int xp = Math.Max(0, totalXp);
            while (level < MaxLevel && xp >= XpToNext(level))
            {
                xp -= XpToNext(level);
                level++;
            }
            return level;
        }

        /// <summary>今のレベルの中で貯めた経験値（次のレベルまでの途中経過）。</summary>
        public static int XpIntoLevel(int totalXp) => Math.Max(0, totalXp) - CumulativeXp(LevelFor(totalXp));
    }
}

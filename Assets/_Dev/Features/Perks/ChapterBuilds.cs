using System.Collections.Generic;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 章ごとに出す祝福の系統（2026-12-06 ユーザー決定。共通はどの章でも出る）。
    /// 【なぜ絞るか】9 系統が毎回全部出ると、1 回目にうまくいった系統をまた選び、章が変わっても遊びが同じになる。
    ///   章の景色・敵に合う 4 系統だけを出し、どの系統も 2〜3 章で出るように回す（候補が少ないぶん同じ系統が揃い、共鳴・極みに届きやすい）。
    /// 【今】無双になっているのは第 1 章だけ。他の章の組は無双にする時に決める。
    /// </summary>
    public static class ChapterBuilds
    {
        /// <summary>第 1 章「灯の草原」：飛翔・業火・光翼・残光。</summary>
        public static readonly IReadOnlyCollection<PerkFamily> Chapter1 = new[]
        {
            PerkFamily.Sky, PerkFamily.Fire, PerkFamily.Wisp, PerkFamily.Afterglow,
        };

        /// <summary>第 2 章「水没した港」：氷華・金剛・紫電・聖印（残光の連続を崩し、港の群れで聖印連鎖を早期体験）。</summary>
        public static readonly IReadOnlyCollection<PerkFamily> Chapter2 = new[]
        {
            PerkFamily.Frost, PerkFamily.Steel, PerkFamily.Thunder, PerkFamily.Purify,
        };

        /// <summary>第 3 章「霧の湿地」：聖印・残光・光翼・修羅（氷華の連続を崩し、中盤から修羅を解禁）。</summary>
        public static readonly IReadOnlyCollection<PerkFamily> Chapter3 = new[]
        {
            PerkFamily.Purify, PerkFamily.Afterglow, PerkFamily.Wisp, PerkFamily.Berserk,
        };

        /// <summary>第 4 章「密林の寺院」：金剛・飛翔・氷華・業火（業火を中盤にも復活させ、シラヌイと金剛対決）。</summary>
        public static readonly IReadOnlyCollection<PerkFamily> Chapter4 = new[]
        {
            PerkFamily.Steel, PerkFamily.Sky, PerkFamily.Frost, PerkFamily.Fire,
        };

        /// <summary>第 5 章「嵐の海上要塞」：紫電・飛翔・残光・修羅（後半でも残光を使え、嵐と紫電の主役回）。</summary>
        public static readonly IReadOnlyCollection<PerkFamily> Chapter5 = new[]
        {
            PerkFamily.Thunder, PerkFamily.Sky, PerkFamily.Afterglow, PerkFamily.Berserk,
        };

        /// <summary>第 6 章「溶岩の火山炉」：業火・修羅・金剛・紫電（最終決戦にふさわしい強ビルド 4 系統の集大成）。</summary>
        public static readonly IReadOnlyCollection<PerkFamily> Chapter6 = new[]
        {
            PerkFamily.Fire, PerkFamily.Berserk, PerkFamily.Steel, PerkFamily.Thunder,
        };
    }
}

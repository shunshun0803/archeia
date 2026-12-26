using System;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 強化カードの系統（ビルド）。Docs/Perks.md の第 2 版：9 つのビルドと共通。
    /// 同じ系統を集めるほど「共鳴」「極み」で見た目が変わる（<see cref="BuildStates"/>）。Common はビルドではなく、数えるが共鳴・極みの対象にしない。
    /// </summary>
    public enum PerkFamily
    {
        Sky,       // 天空
        Afterglow, // 残光
        Frost,     // 氷
        Wisp,      // 灯の精
        Berserk,   // 狂戦士
        Thunder,   // 雷
        Fire,      // 炎
        Common,    // 共通
        Purify,    // 祓い
        Steel,     // 鋼
    }

    /// <summary>カードの種類。SpecialSet は「特殊攻撃の組を入れ替える」カード（系統の 1 枚として数える）。</summary>
    public enum PerkKind
    {
        Perk,
        SpecialSet,
        /// <summary>
        /// 金の祝福（2026-12-06 ユーザー採用 案 A。Docs/Notes/GoldBlessing.md）。まれに 3 枚のうち 1 枚が金に置き換わって出る、
        /// 1 枚で遊び方が変わる強さの祝福。段階は無い（1 回で完成）。系統は共通として数える（共鳴・極みには数えない）。
        /// ふつうの抽選（PerkDraw）には入らず、PerkModel が【金の出る率】で別に引く。
        /// </summary>
        Gold,
    }

    /// <summary>
    /// 強化カード 1 枚分の定義（Docs/Perks.md §4 の 1 行）。効果の数値はコード（<see cref="PerkEffects"/>）が持ち、ここは「見せる情報」と出る条件だけ。
    ///
    /// 【なぜ Implemented を持つか】カードの効果は段階的に実装する。Implemented=false のカードは抽選に出さない
    /// （選んでも何も起きないカードを渡さない）。
    /// 【番号】セーブの鍵＝変えない（第 1 版の実装済み 10 枚は元の番号のまま系統だけ振り直した）。
    /// </summary>
    [Serializable]
    public sealed class PerkDefinition
    {
        [Tooltip("番号（セーブの鍵＝変えない）")]
        public int Id;
        public PerkFamily Family;
        public PerkKind Kind;
        public string Name = "";
        [Tooltip("段階 1 の効果の文（このカードだけで読める文）")]
        public string Level1Text = "";
        [Tooltip("段階 2 の効果の文（特殊攻撃のカードは段階なしなので空）")]
        public string Level2Text = "";
        [Tooltip("効果を入れたか。false のカードは抽選に出さない")]
        public bool Implemented;
        [Tooltip("特殊攻撃のカードの時の、組の番号（SpecialSets.Find の鍵）。ふつうのカードは空")]
        public string SpecialSetId = "";

        /// <summary>最大の段階（ふつうは 2、特殊攻撃のカード・金の祝福は 1）。</summary>
        public int MaxLevel => Kind == PerkKind.Perk ? 2 : 1;

        public bool IsSpecialSet => Kind == PerkKind.SpecialSet;
        public bool IsGold => Kind == PerkKind.Gold;

        /// <summary>段階 level（1 か 2）の効果の文。</summary>
        public string TextFor(int level) => level >= 2 && !string.IsNullOrEmpty(Level2Text) ? Level2Text : Level1Text;
    }

    /// <summary>系統の表示（色・英名・日本語名）。</summary>
    public static class PerkFamilies
    {
        public static readonly PerkFamily[] All = { PerkFamily.Sky, PerkFamily.Afterglow, PerkFamily.Frost, PerkFamily.Wisp, PerkFamily.Berserk, PerkFamily.Thunder, PerkFamily.Fire, PerkFamily.Purify, PerkFamily.Steel, PerkFamily.Common };
        /// <summary>ビルド（共鳴・極みの対象）の系統。</summary>
        public static readonly PerkFamily[] Builds = { PerkFamily.Sky, PerkFamily.Afterglow, PerkFamily.Frost, PerkFamily.Wisp, PerkFamily.Berserk, PerkFamily.Thunder, PerkFamily.Fire, PerkFamily.Purify, PerkFamily.Steel };

        /// <summary>系統の数（Common を含む。系統ごとの枚数の配列の大きさ）。</summary>
        public const int Count = 10;

        public static bool IsBuild(PerkFamily f) => f != PerkFamily.Common;

        public static Color Color(PerkFamily f) => f switch
        {
            PerkFamily.Sky => new Color(0.45f, 0.78f, 1f),          // 空色
            PerkFamily.Afterglow => new Color(0.31f, 0.89f, 0.933f), // シアン #4fe3ee
            PerkFamily.Frost => new Color(0.78f, 0.92f, 1f),         // 白に近い水色
            PerkFamily.Wisp => new Color(1f, 0.78f, 0.28f),          // 金・熾火
            PerkFamily.Berserk => new Color(0.92f, 0.26f, 0.22f),    // 赤
            PerkFamily.Thunder => new Color(0.72f, 0.52f, 1f),       // 紫がかった白（紫＋白）
            PerkFamily.Fire => new Color(1f, 0.55f, 0.1f),           // 明るい橙（狂戦士の赤・灯の精の金と見分ける）
            PerkFamily.Purify => new Color32(0xD8, 0xCF, 0xC0, 0xFF), // 葬りの灰白（12-12：蒼白は永遠の色なので外した。WorldBible 5 節）
            PerkFamily.Steel => new Color32(0x7B, 0x88, 0x96, 0xFF),  // 鈍銀
            _ => new Color(0.82f, 0.84f, 0.88f),                      // 共通＝銀灰
        };

        public static string English(PerkFamily f) => f switch
        {
            PerkFamily.Sky => "Sky",
            PerkFamily.Afterglow => "Afterglow",
            PerkFamily.Frost => "Frost",
            PerkFamily.Wisp => "Wisp",
            PerkFamily.Berserk => "Berserk",
            PerkFamily.Thunder => "Thunder",
            PerkFamily.Fire => "Fire",
            PerkFamily.Purify => "Purify",
            PerkFamily.Steel => "Steel",
            _ => "Common",
        };

        public static string Japanese(PerkFamily f) => f switch
        {
            PerkFamily.Sky => "飛翔",
            PerkFamily.Afterglow => "残光",
            PerkFamily.Frost => "氷華",
            PerkFamily.Wisp => "光翼",
            PerkFamily.Berserk => "修羅",
            PerkFamily.Thunder => "紫電",
            PerkFamily.Fire => "業火",
            PerkFamily.Purify => "聖印",
            PerkFamily.Steel => "金剛",
            _ => "共通",
        };
    }
}

using System.Collections.Generic;
using TinkerTinker.CombatHud;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Perks
{
    /// <summary>受けた祝福の 1 枚分（View へ渡す表示用の値。強化のルールは持たない）。</summary>
    public readonly struct BlessingEntry
    {
        public readonly string Name;
        public readonly int Level;
        public readonly bool IsSpecial;
        public readonly string Description;
        public BlessingEntry(string name, int level, bool isSpecial, string description = "")
        {
            Name = name;
            Level = level;
            IsSpecial = isSpecial;
            Description = description ?? "";
        }
    }

    /// <summary>系統 1 つ分のまとまり（持っているカードの一覧・枚数・共鳴/極みの段階）。</summary>
    public sealed class BlessingGroup
    {
        public PerkFamily Family;
        public ResonanceTier Tier;
        public readonly List<BlessingEntry> Entries = new List<BlessingEntry>();
        public int Count => Entries.Count;
    }

    /// <summary>
    /// 受けた祝福を系統ごとにまとめる純粋関数と、まとめた結果の文字（テスト `BlessingListTests`）。
    /// 【なぜ分けたか】選ぶ画面の下の帯（チップ）・一覧パネル・一時停止の「受けた祝福」ページの 3 か所が同じ並べ方を使うため。
    /// 以前は全カードを 1 行に並べていて、7 ビルドを持つと画面の左右へはみ出した。
    /// </summary>
    public static class BlessingGroups
    {
        /// <summary>手に入れた順の（名前・段階・系統・特殊攻撃か）を、系統ごと（PerkFamilies.All の順、共通は最後）にまとめる。無い系統は作らない。</summary>
        public static List<BlessingGroup> Build(IEnumerable<(PerkFamily family, string name, int level, bool special)> owned)
        {
            var expanded = new List<(PerkFamily family, string name, int level, bool special, string description)>();
            if (owned != null)
                foreach (var o in owned) expanded.Add((o.family, o.name, o.level, o.special, ""));
            return Build(expanded);
        }

        /// <summary>効果説明文つきで系統ごとにまとめる（ポーズ画面の「受けた祝福」一覧用）。</summary>
        public static List<BlessingGroup> Build(IEnumerable<(PerkFamily family, string name, int level, bool special, string description)> owned)
        {
            var map = new Dictionary<PerkFamily, BlessingGroup>();
            if (owned != null)
            {
                foreach (var o in owned)
                {
                    if (!map.TryGetValue(o.family, out var g)) map[o.family] = g = new BlessingGroup { Family = o.family };
                    g.Entries.Add(new BlessingEntry(PerkCardFit.CardName(o.name, o.special), o.level, o.special, o.description));
                }
            }
            var list = new List<BlessingGroup>();
            foreach (var f in PerkFamilies.All)
            {
                if (!map.TryGetValue(f, out var g)) continue;
                // 共鳴・極みは枚数で決まる（共通は対象外）。BuildState と同じ式を使う＝画面の数と HUD の数が食い違わない。
                g.Tier = PerkFamilies.IsBuild(f) ? BuildStates.TierOf(g.Count) : ResonanceTier.None;
                list.Add(g);
            }
            return list;
        }

        /// <summary>段階の言葉（1 枚だけ・共通は空）。</summary>
        public static string TierWord(ResonanceTier t) => t == ResonanceTier.Mastery ? "大共鳴" /* 12-09「極み」から変更（Terminology.md） */ : t == ResonanceTier.Resonance ? "共鳴" : "";

        /// <summary>チップの文字：「雷 6 枚・極み」「天空 2 枚・共鳴」「氷 1 枚」。</summary>
        public static string ChipText(BlessingGroup g)
        {
            string tier = TierWord(g.Tier);
            return PerkFamilies.Japanese(g.Family) + " " + g.Count + " 枚" + (tier.Length > 0 ? "・" + tier : "");
        }

        public static string LevelText(BlessingEntry e) => e.IsSpecial ? "特殊攻撃" : e.Level >= 2 ? "II" : "I";
    }

    /// <summary>
    /// 受けた祝福の一覧を、与えられた領域へ UI として組む（選ぶ画面の一覧パネルと一時停止のページが共用）。
    /// 系統ごとに「見出し（印・系統名・枚数・段階）」＋カード名と段階の行。2 列で入らなければ 3 列、それでも入らなければ行を詰める。
    /// 領域の左上を原点に置く（UiTheme.PlaceTopLeft）。毎回作り直す（開く時だけ呼ぶ想定）。
    /// </summary>
    public static class BlessingPanelUi
    {
        const float HeaderH = 44f, SectionGap = 16f;

        /// <summary>領域の子を全部消して組み直す。area の大きさは width × height（参照解像度 1920x1080 上の px）。</summary>
        public static void Build(RectTransform area, IReadOnlyList<BlessingGroup> groups, float width, float height, float rowH = 30f, int fontSize = 22, bool showDescription = false)
        {
            for (int i = area.childCount - 1; i >= 0; i--) Object.Destroy(area.GetChild(i).gameObject);
            if (groups == null || groups.Count == 0)
            {
                var none = UiTheme.NewText(area, "None", 26, UiTheme.Dim, TextAnchor.MiddleCenter);
                UiTheme.PlaceTopLeft(none.rectTransform, 0f, 0f, width, height);
                none.text = "―  まだ 受けていない  ―";
                return;
            }

            // 説明文を表示する時は 1 行の高さを広げて見やすくする。
            float baseRh = showDescription ? Mathf.Max(rowH, 50f) : rowH;
            int cols = 2;
            float rh = baseRh;
            var columns = Split(groups, cols, rh, height);
            if (MaxHeight(columns, rh) > height) { cols = 3; columns = Split(groups, cols, rh, height); }
            float minRh = showDescription ? 38f : 22f;
            while (MaxHeight(columns, rh) > height && rh > minRh) { rh -= 2f; columns = Split(groups, cols, rh, height); }

            float colGap = 48f;
            float colW = (width - colGap * (cols - 1)) / cols;
            for (int c = 0; c < columns.Count; c++)
            {
                float x = c * (colW + colGap);
                float y = 0f;
                foreach (var g in columns[c])
                {
                    y = BuildSection(area, g, x, y, colW, rh, fontSize, showDescription);
                    y += SectionGap;
                }
            }
        }

        static float SectionHeight(BlessingGroup g, float rh) => HeaderH + g.Entries.Count * rh;

        static float MaxHeight(List<List<BlessingGroup>> cols, float rh)
        {
            float best = 0f;
            foreach (var col in cols)
            {
                float h = 0f;
                foreach (var g in col) h += SectionHeight(g, rh) + SectionGap;
                best = Mathf.Max(best, h - SectionGap);
            }
            return best;
        }

        /// <summary>系統の並びを保ったまま、全体の高さを列数で割った目標で順に詰める（系統の途中では列を割らない）。</summary>
        static List<List<BlessingGroup>> Split(IReadOnlyList<BlessingGroup> groups, int cols, float rh, float maxH)
        {
            float total = 0f;
            foreach (var g in groups) total += SectionHeight(g, rh) + SectionGap;
            float target = total / cols;
            var result = new List<List<BlessingGroup>>();
            for (int i = 0; i < cols; i++) result.Add(new List<BlessingGroup>());
            int col = 0;
            float used = 0f;
            foreach (var g in groups)
            {
                float h = SectionHeight(g, rh) + SectionGap;
                // この系統を足すと目標を大きく超えるなら次の列へ（超過が半分以内なら今の列へ入れる）。
                if (col < cols - 1 && used > 0f && used + h * 0.5f > target) { col++; used = 0f; }
                result[col].Add(g);
                used += h;
            }
            return result;
        }

        static float BuildSection(RectTransform area, BlessingGroup g, float x, float y, float w, float rh, int fontSize, bool showDescription)
        {
            Color c = PerkFamilies.Color(g.Family);
            // 見出し：印・系統名・「n 枚・段階」。下に系統の色の細い線。
            var glyph = UiTheme.NewImage(area, "Glyph", UiSprites.PerkGlyph(g.Family), c);
            UiTheme.PlaceTopLeft(glyph.rectTransform, x, y + 4f, 34f, 34f);
            var name = UiTheme.NewText(area, "FamilyName", 28, c, TextAnchor.MiddleLeft, UiTheme.SerifBold);
            name.text = PerkFamilies.Japanese(g.Family);
            UiTheme.PlaceTopLeft(name.rectTransform, x + 44f, y, 200f, HeaderH - 4f);
            var info = UiTheme.NewText(area, "FamilyInfo", 22, UiTheme.Dim, TextAnchor.MiddleRight);
            string tier = BlessingGroups.TierWord(g.Tier);
            info.text = g.Count + " 枚" + (tier.Length > 0 ? "・<color=" + UiTheme.Hex(c) + ">" + tier + "</color>" : "");
            UiTheme.PlaceTopLeft(info.rectTransform, x + w - 220f, y, 220f, HeaderH - 4f);
            var rule = UiTheme.NewImage(area, "Rule", UiSprites.Fade(), new Color(c.r, c.g, c.b, 0.7f));
            UiTheme.PlaceTopLeft(rule.rectTransform, x, y + HeaderH - 4f, w, 1f);

            float ry = y + HeaderH;
            foreach (var e in g.Entries)
            {
                bool hasDesc = showDescription && !string.IsNullOrEmpty(e.Description);
                float titleH = hasDesc ? 24f : rh;
                var dia = UiTheme.NewImage(area, "Dia", UiSprites.Diamond(true), c);
                UiTheme.PlaceTopLeft(dia.rectTransform, x + 6f, ry + (titleH - 10f) * 0.5f, 10f, 10f);
                var t = UiTheme.NewText(area, "Entry", fontSize, UiTheme.Ink, TextAnchor.MiddleLeft);
                t.text = e.Name;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiTheme.PlaceTopLeft(t.rectTransform, x + 28f, ry, w - 28f - 110f, titleH);
                var lv = UiTheme.NewText(area, "Level", fontSize - 2, c, TextAnchor.MiddleRight, UiTheme.NumberOrSerif(BlessingGroups.LevelText(e)));
                lv.text = BlessingGroups.LevelText(e);
                UiTheme.PlaceTopLeft(lv.rectTransform, x + w - 110f, ry, 110f, titleH);
                if (hasDesc)
                {
                    var desc = UiTheme.NewText(area, "Desc", 15, UiTheme.Dim, TextAnchor.UpperLeft);
                    desc.text = e.Description;
                    desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                    desc.verticalOverflow = VerticalWrapMode.Truncate;
                    UiTheme.PlaceTopLeft(desc.rectTransform, x + 28f, ry + titleH, w - 32f, Mathf.Max(18f, rh - titleH));
                }
                ry += rh;
            }
            return ry;
        }
    }
}

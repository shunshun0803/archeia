using System.Collections.Generic;
using TinkerTinker.CombatHud;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Perks.EditorTools
{
    /// <summary>
    /// すべての強化カードの文が、実際のフォントでカードの枠に収まるかを編集モードで点検する（Play 不要）。
    /// PerkSelectView と同じ道具（PerkCardFit）・同じ寸法・同じフォントで、名前・札・系統名・段階・本文・下の 2 行を測る。
    /// 報告：はみ出し（本文が最小サイズでも枠より高い／1 行の物が幅を超える）、行頭に来てはいけない文字（禁則）、
    /// 縮めたカード（本文 20pt 未満・名前 36pt 未満）の一覧。
    /// </summary>
    public static class PerkCardAudit
    {
        const string NoLineStart = "。、，．）」』】・！？ーゃゅょっぁぃぅぇぉゎ％%";

        [MenuItem("Tinker/UI/Audit Perk Cards")]
        static void Menu()
        {
            var problems = Run(out var info);
            Debug.Log("[PerkCardAudit] " + info);
            if (problems.Count == 0) Debug.Log("[PerkCardAudit] 問題なし");
            else Debug.LogWarning("[PerkCardAudit] 問題 " + problems.Count + " 件\n" + string.Join("\n", problems));
        }

        /// <summary>点検する。戻り値＝問題の一覧（空なら全部収まっている）。info＝縮めたカードの一覧など。</summary>
        public static List<string> Run(out string info)
        {
            var problems = new List<string>();
            var shrunk = new List<string>();
            var root = new GameObject("PerkCardAudit").transform;
            try
            {
                var name = UiTheme.NewText(root, "Name", 36, UiTheme.Ink, TextAnchor.UpperLeft, UiTheme.SerifBold);
                var body = UiTheme.NewText(root, "Body", 20, UiTheme.Ink, TextAnchor.UpperLeft);
                body.lineSpacing = PerkCardFit.BodyLineSpacing;
                var flavor = UiTheme.NewText(root, "Flavor", PerkCardFit.FlavorMaxSize, UiTheme.Dim, TextAnchor.UpperLeft);
                flavor.lineSpacing = PerkCardFit.FlavorLineSpacing;
                foreach (var family in PerkFamilies.All)
                {
                    string text = PerkSelectView.FamilyFlavor(family);
                    if (!PerkCardFit.FitBody(flavor, text, PerkCardFit.FlavorWidth, PerkCardFit.FlavorHeight,
                        PerkCardFit.FlavorMaxSize, PerkCardFit.FlavorMinSize))
                        problems.Add(family + " : 世界観の文が枠に入らない");
                    foreach (string line in flavor.text.Split('\n'))
                        CheckLine(problems, family + " 世界観の文", flavor, line, PerkCardFit.FlavorWidth);
                }
                var syn = UiTheme.NewText(root, "Syn", 16, Color.white, TextAnchor.LowerLeft);
                var cat = UiTheme.NewText(root, "Cat", 16, Color.white, TextAnchor.UpperLeft);
                var tag = UiTheme.NewText(root, "Tag", 14, Color.white, TextAnchor.MiddleCenter, UiTheme.Number);
                var level = UiTheme.NewText(root, "Level", 18, Color.white, TextAnchor.UpperLeft, UiTheme.Number);
                int count = 0;
                foreach (var d in PerkCatalog.Build())
                {
                    count++;
                    for (int lv = 1; lv <= (d.IsSpecialSet ? 1 : 2); lv++)
                    {
                        string id = d.Name + " Lv" + lv;
                        bool special = d.IsSpecialSet;
                        // 名前（1 行）
                        string shown = PerkCardFit.CardName(d.Name, special);
                        if (!PerkCardFit.FitLine(name, shown, PerkCardFit.TextWidth, PerkCardFit.NameMaxSize, PerkCardFit.NameMinSize))
                            problems.Add(id + " : 名前がはみ出す（" + shown + "）");
                        else if (name.fontSize < PerkCardFit.NameMaxSize) shrunk.Add(id + " 名前 " + name.fontSize + "pt");
                        // 本文
                        string src = d.TextFor(lv);
                        if (!PerkCardFit.FitBody(body, src, PerkCardFit.TextWidth, PerkCardFit.BodyHeight, PerkCardFit.BodyMaxSize, PerkCardFit.BodyMinSize))
                            problems.Add(id + " : 本文が枠に入らない（" + body.fontSize + "pt・高さ " + body.preferredHeight.ToString("0") + " > " + PerkCardFit.BodyHeight + "）");
                        else if (body.fontSize < PerkCardFit.BodyMaxSize) shrunk.Add(id + " 本文 " + body.fontSize + "pt");
                        var lines = body.text.Split('\n');
                        foreach (var ln in lines)
                        {
                            float w = PerkCardFit.Measure(body.font, body.fontSize, ln);
                            if (w > PerkCardFit.TextWidth + 0.5f) problems.Add(id + " : 本文の行が幅を超える（" + w.ToString("0") + "）「" + ln + "」");
                            if (ln.Length > 0 && NoLineStart.IndexOf(ln[0]) >= 0) problems.Add(id + " : 行頭に禁則の文字「" + ln + "」");
                        }
                        if (lines.Length > 1 && lines[lines.Length - 1].Length == 1) problems.Add(id + " : 最後の行が 1 文字「" + lines[lines.Length - 1] + "」");
                        // 札・系統名・段階
                        CheckLine(problems, id + " 札", tag, special ? "特殊攻撃" : lv > 1 ? "LV UP" : "NEW", 74f - 8f);
                        CheckLine(problems, id + " 系統名", cat, PerkFamilies.English(d.Family).ToUpperInvariant() + "  ・  " + PerkFamilies.Japanese(d.Family), 340f - 74f);
                        CheckLine(problems, id + " 段階", level, special ? "SPECIAL" : lv > 1 ? "LV 1 → LV 2" : "LV 1", PerkCardFit.TextWidth);
                        // 下の 2 行（最悪ケース：共鳴・極みの説明が付く）
                        if (PerkFamilies.IsBuild(d.Family) && lv == 1)
                        {
                            string j = PerkFamilies.Japanese(d.Family);
                            CheckLine(problems, id + " 下1行", syn, "◇ " + j + " 2 枚目", PerkCardFit.TextWidth);
                            CheckLine(problems, id + " 下2行", syn, "共鳴 ─ 剣閃の色が変わる", PerkCardFit.TextWidth);
                            CheckLine(problems, id + " 下2行", syn, "大共鳴 ─ 体に光がまとう", PerkCardFit.TextWidth);
                        }
                    }
                }
                info = count + " 枚を点検。縮めたカード " + shrunk.Count + " 件" + (shrunk.Count > 0 ? "：" + string.Join(" / ", shrunk) : "");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
            return problems;
        }

        static void CheckLine(List<string> problems, string id, Text t, string s, float width)
        {
            float w = PerkCardFit.Measure(t.font, t.fontSize, s);
            if (w > width) problems.Add(id + " : 1 行が幅を超える（" + w.ToString("0") + " > " + width.ToString("0") + "）「" + s + "」");
        }
    }
}

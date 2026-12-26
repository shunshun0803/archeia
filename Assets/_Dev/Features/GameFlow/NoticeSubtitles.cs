namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 知らせ（画面中央の石板）の見出しと説明の分け方、および主な知らせにだけ付ける英語の小さな副題（Cinzel）の対応表。純粋関数（テスト対象）。
    ///
    /// 【なぜ文言をキーにするか】知らせは GameFlowPresenter などが日本語の文字列で ShowNotice を呼ぶ（約 60 か所）。呼び出しごとに種類の
    /// 引数を足すより、見出しの特徴（「〜を制圧した」「〜を手に入れた」…）から表で引く方が呼び出し側を変えずに済む。
    /// 副題を付けるのは主な知らせだけ（拠点・兵長・全拠点・討ち取り・宝箱・灯火台・仕掛け・部隊・レベルアップ）。それ以外は副題なし。
    /// </summary>
    public static class NoticeSubtitles
    {
        /// <summary>知らせの全文を「見出し」と「説明（なければ空）」に分ける。改行区切りと、旧形式の「 ─ 」区切りの両方を受ける。</summary>
        public static void Split(string text, out string heading, out string detail)
        {
            heading = text ?? "";
            detail = "";
            if (string.IsNullOrEmpty(text)) return;
            int nl = text.IndexOf('\n');
            if (nl > 0)
            {
                heading = text.Substring(0, nl).Trim();
                detail = text.Substring(nl + 1).Trim();
                return;
            }
            int dash = text.IndexOf(" ─ ", System.StringComparison.Ordinal);
            if (dash > 0)
            {
                heading = text.Substring(0, dash).Trim();
                detail = text.Substring(dash + 3).Trim();
            }
        }

        /// <summary>見出しと説明から英語の副題を返す（付けない知らせは空文字）。</summary>
        public static string For(string heading, string detail)
        {
            heading = heading ?? "";
            detail = detail ?? "";
            if (heading.EndsWith("を制圧した"))
                return detail.Contains("全拠点制圧") ? "ALL SANCTUARIES RECLAIMED" : "SANCTUARY RECLAIMED";
            if (heading.Contains("楔の番人が現れた") || heading.Contains("拠点兵長が現れた")
                || heading == "遺兵の鉄衛が現れた" || heading == "機械兵の隊長が現れた" || heading == "遺兵の隊長が現れた")
                return "COMMANDER APPEARS";
            if (heading == "精鋭が現れた") return "ELITE APPEARS"; // 第 1 章の無双の強い雑魚（12-06「隊長」→「精鋭」）
            if (heading.Contains("を討ち取った") || heading.Contains("を葬った")) return "APOSTLE FELLED";
            if (heading.Contains("を手に入れた")) return "TREASURE OBTAINED";
            if (heading == "灯火台に光が灯った") return "BONFIRE LIT";
            if (heading == "炉の火が灯った") return "FURNACE KINDLED";
            if (heading.Contains("が開いた")) return "GATE OPENED";
            if (heading.Contains("動くようになった") || heading.EndsWith("封印が解けた")) return "MECHANISM AWAKENED";
            if (heading == "部隊を退けた") return "SQUAD CLEARED";
            if (heading == "レベルアップ") return "LEVEL UP";
            return "";
        }

        /// <summary>副題の字間を空ける（英大文字の列を、1 字ごとに空白を挟んで広く見せる。語の間は空白 3 つ）。Cinzel に細い空白の字形が無くても崩れない。</summary>
        public static string Track(string subtitle)
        {
            if (string.IsNullOrEmpty(subtitle)) return "";
            var sb = new System.Text.StringBuilder(subtitle.Length * 2);
            for (int i = 0; i < subtitle.Length; i++)
            {
                char c = subtitle[i];
                if (c == ' ') { sb.Append("   "); continue; }
                sb.Append(c);
                if (i + 1 < subtitle.Length && subtitle[i + 1] != ' ') sb.Append(' ');
            }
            return sb.ToString();
        }
    }
}

using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 強化カードの文を「枠に収める」道具（実行時の PerkSelectView と、編集モードの点検 PerkCardAudit が同じ物を使う）。
    ///
    /// 【なぜ自前で改行を入れるか】Unity の Text は日本語を文字単位で折り返すので、「ダメー/ジ」「吹き/飛ばす」のように
    /// 語の途中で切れて不自然になる。そこで実際のフォントの文字幅で貪欲に詰め、切ってよい所（句読点の後・かなから漢字/カタカナへの境目・
    /// 空白の後ろなど）を優先して自前の \n を入れる。禁則（閉じ括弧・句読点・小さい「ゃ」「っ」を行頭に置かない、カタカナ語や漢字熟語や
    /// 数字+単位を割らない）も守る。入りきらなければ文字を 1pt ずつ縮める（最小まで縮めて入らなければ点検が報告する）。
    /// </summary>
    public static class PerkCardFit
    {
        // カード（420 x 510）の中身の寸法。PerkSelectView の配置と同じ値（変えるなら両方）。
        public const float TextWidth = 340f;
        public const float BodyHeight = 128f;
        public const float FlavorWidth = 348f, FlavorHeight = 36f;
        public const float BodyLineSpacing = 1.2f, FlavorLineSpacing = 1.15f;
        public const int FlavorMaxSize = 14, FlavorMinSize = 12;
        public const int BodyMaxSize = 19, BodyMinSize = 15;
        public const int NameMaxSize = 36, NameMinSize = 26;
        const float Margin = 3f; // 字幅の足し算の誤差の余裕

        /// <summary>幅いっぱいで折り返した文（\n 入り）。fontSize での実際の字幅で測る。</summary>
        public static string Wrap(Font font, int size, string text, float width)
        {
            var sb = new StringBuilder();
            foreach (var para in text.Split('\n'))
            {
                if (sb.Length > 0) sb.Append('\n');
                WrapParagraph(font, size, para, width - Margin, sb);
            }
            return sb.ToString();
        }

        static float Adv(Font font, int size, char c)
        {
            font.RequestCharactersInTexture(c.ToString(), size, FontStyle.Normal);
            return font.GetCharacterInfo(c, out var ci, size, FontStyle.Normal) ? ci.advance : size;
        }

        public static float Measure(Font font, int size, string s)
        {
            float w = 0f;
            for (int i = 0; i < s.Length; i++) w += Adv(font, size, s[i]);
            return w;
        }

        static void WrapParagraph(Font font, int size, string p, float width, StringBuilder sb)
        {
            int start = 0;
            float w = 0f;
            for (int i = 0; i < p.Length; i++)
            {
                w += Adv(font, size, p[i]);
                if (w <= width || i == start) continue;
                int b = FindBreak(p, start, i);
                sb.Append(p, start, b - start).Append('\n');
                start = b;
                while (start < p.Length && p[start] == ' ') start++; // 行頭の半角空白は捨てる
                w = 0f;
                for (int k = start; k <= i; k++) w += Adv(font, size, p[k]);
            }
            if (start < p.Length) sb.Append(p, start, p.Length - start);
        }

        /// <summary>i 文字目で幅を超えた時の切れ目（その手前で改行する位置）。強い切れ目を 8 文字まで遡って探し、なければ切れる所のうち最も後ろ。</summary>
        static int FindBreak(string p, int start, int i)
        {
            int weak = -1;
            for (int b = i; b > start; b--)
            {
                if (!CanBreak(p[b - 1], p[b])) continue;
                if (p[b - 1] == ' ' && b >= 2 && char.IsDigit(p[b - 2])) continue; // 「3 体」「25% 減り」のように数字と単位を離さない
                if (IsStrong(p[b - 1], p[b]) && i - b <= 8) return b;
                if (weak < 0) weak = b;
            }
            return weak > 0 ? weak : i;
        }

        static bool IsKata(char c) => (c >= 0x30A1 && c <= 0x30FF) || c == 'ー';
        static bool IsKanji(char c) => (c >= 0x4E00 && c <= 0x9FFF) || c == '々';
        static bool IsHira(char c) => c >= 0x3041 && c <= 0x309F;
        static bool IsAscii(char c) => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '%' || c == '+' || c == '-';

        const string NoLineStart = "。、，．）」』】・！？ーゃゅょっぁぃぅぇぉゎ％%:：";
        const string NoLineEnd = "（「『【";

        static bool CanBreak(char a, char b)
        {
            if (b == ' ') return false;                     // 空白は前の語に付ける
            if (a == ' ') return true;
            if (NoLineStart.IndexOf(b) >= 0) return false;
            if (NoLineEnd.IndexOf(a) >= 0) return false;
            if (IsKata(a) && IsKata(b)) return false;       // カタカナ語を割らない
            if (IsKanji(a) && IsKanji(b)) return false;     // 漢字の熟語を割らない
            if (IsKanji(a) && IsHira(b)) return false;      // 送り仮名を割らない
            if (IsAscii(a) && IsAscii(b)) return false;     // 数字・単位を割らない
            return true;
        }

        static bool IsStrong(char a, char b)
        {
            if (a == '、' || a == '。' || a == '）' || a == ' ') return true;
            if (IsHira(a) && (IsKanji(b) || IsKata(b) || b == '（' || b == '「')) return true;
            if (IsKata(a) && (IsHira(b) || IsKanji(b))) return true;
            return false;
        }

        /// <summary>
        /// 文を t に入れて、枠（width x height）に収まる最大の文字サイズを選ぶ。折り返しは Wrap の \n、Text 側は折り返さない。
        /// 戻り値＝収まったか（最小サイズでも収まらなければ false で、最小サイズのまま入れる）。
        /// </summary>
        public static bool FitBody(Text t, string src, float width, float height, int maxSize, int minSize)
        {
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            for (int size = maxSize; size >= minSize; size--)
            {
                t.fontSize = size;
                t.text = Wrap(t.font, size, src, width);
                if (t.preferredHeight <= height) return true;
            }
            return false;
        }

        /// <summary>1 行に収める（名前用）。収まる最大サイズ。収まらなければ最小サイズで false。</summary>
        public static bool FitLine(Text t, string src, float width, int maxSize, int minSize)
        {
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            t.text = src;
            for (int size = maxSize; size >= minSize; size--)
            {
                t.fontSize = size;
                if (Measure(t.font, size, src) <= width - Margin) return true;
            }
            return false;
        }

        /// <summary>カードの表示名（特殊攻撃は札に「特殊攻撃」と出るので名前から接頭辞を外す＝13 文字が 8 文字になり 36pt で 1 行に収まる）。</summary>
        public static string CardName(string name, bool isSpecial) => isSpecial && name.StartsWith("特殊攻撃：") ? name.Substring("特殊攻撃：".Length) : name;
    }
}

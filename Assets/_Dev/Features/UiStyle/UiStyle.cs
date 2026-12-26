using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.UiKit
{
    /// <summary>
    /// UI 方向 F1「古代石碑・紋章（ファンタジー × 2 階調トゥーン）」の共通定義：パレット・サイズ・書体・スプライトの取得口。
    ///
    /// 【方針】ゲーム本編の 2 階調トゥーン＋細い暗い輪郭に合わせ、古い石板（暗い石）＋鈍銀の彫り線＋蒼白の聖域光を基調にする。
    ///  - 主人公の灯（琥珀 Amber）は HP・必殺・回復薬・案内（次に行く所）だけに使う。
    ///  - 聖域光（Pale）は気力・「祓われた」・選択・強調の色。危険・侵食は Danger だけ。
    ///  - 形は <see cref="StyleSpriteFactory"/> がベタ塗り＋輪郭で描く。エディタメニュー `Tinker/UI/Bake Style Sprites` で PNG
    ///    （9-slice の枠つき）に焼き、実行時は Resources から読む。PNG が無い環境でも同じ絵を生成して使う。
    /// 【static について】色の定数と、読み込んだスプライトの参照キャッシュだけ（ゲームの状態は持たない）。
    /// </summary>
    public static class UiStyle
    {
        // ---- パレット（承認済みモック mock_F1 の値）
        public static readonly Color Stone = Hex(0x1B2029);        // 暗い石（板の地）
        public static readonly Color StoneLight = Hex(0x262D39);   // 明るい石（板の上の面）
        public static readonly Color Outline = Hex(0x0A0D12);      // 輪郭
        public static readonly Color Silver = Hex(0x7B8896);       // 鈍銀（彫り線・主）
        public static readonly Color SilverDim = Hex(0x495463);    // 鈍銀（彫り線・従）
        public static readonly Color Slot = Hex(0x0F131A);         // ゲージの溝
        public static readonly Color SlotDeep = Hex(0x141820);     // 空の菱形・小瓶のガラス
        public static readonly Color MapGround = Hex(0x10151D);    // 地図の地

        public static readonly Color Pale = Hex(0x8FDCE6);         // 聖域光（気力・祓われた・選択）
        public static readonly Color PaleDark = Hex(0x4A828F);
        public static readonly Color PaleLight = Hex(0xE4FAFC);

        public static readonly Color Amber = Hex(0xE89D3C);        // 主人公の灯（HP・必殺・回復薬・案内だけ）
        public static readonly Color AmberDark = Hex(0xA85E19);
        public static readonly Color AmberLight = Hex(0xE89D3C);
        public static readonly Color AmberCore = Hex(0xFFE4B5);

        public static readonly Color Danger = Hex(0xD44856);       // 危険・侵食
        public static readonly Color Chip = Hex(0x7A2A33);         // 受けたダメージの帯（Danger より暗い赤）

        public static readonly Color TextMain = Hex(0xEEF4F6);
        public static readonly Color TextSub = Hex(0x8A9AA8);

        /// <summary>旧名（本文の色）。TextMain の別名。</summary>
        public static readonly Color Bone = TextMain;
        /// <summary>旧名。琥珀（Amber）の別名。</summary>
        public static readonly Color Ember = Amber;
        /// <summary>旧名。聖域光（Pale）の別名。</summary>
        public static readonly Color Purified = Pale;

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <summary>リッチテキスト用の #RRGGBB。</summary>
        public static string HexString(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        // ---- 寸法
        /// <summary>小さい文字の最小サイズ（日本語の明朝は 18 未満だと潰れて読めない）。</summary>
        public const int MinTextSize = 20;

        // ---- 書体（役割は 3 つまで＋数字）
        /// <summary>Display＝ラテン文字の大見出し・ロゴ（Cinzel）／Heading・HeadingBold＝日本語の見出し・知らせ・名前（Noto Serif JP）／
        /// Body・BodyBold＝小さな日本語の補助文字（Zen Kaku Gothic New）／Number＝数字（Cinzel）。</summary>
        public enum UiFontRole { Display, Heading, HeadingBold, Body, BodyBold, Number }
        // F1：数字（4/4 など）・ボタンのラベル（R1）・羅針盤の N は Cinzel（Display）に統一。Rajdhani は HUD では使わない。

        /// <summary>ゴシックは小さくても潰れないので 18 まで下げてよい（明朝は MinTextSize）。</summary>
        public const int MinGothicSize = 18;

        static Font _display, _body, _bodyBold;

        static Font Load(ref Font cache, string path)
        {
            if (cache == null) cache = Resources.Load<Font>(path);
            return cache;
        }

        /// <summary>Cinzel（ラテン・数字専用）。ファイルが無ければ null。</summary>
        public static Font Cinzel => Load(ref _display, "UiFonts/Cinzel");

        /// <summary>役割から書体を返す。フォントのファイルが無い環境では従来の書体に落ちる（表示は崩れない）。</summary>
        public static Font FontFor(UiFontRole role)
        {
            switch (role)
            {
                case UiFontRole.Display: return Load(ref _display, "UiFonts/Cinzel") ?? TinkerTinker.CombatHud.UiTheme.SerifBold;
                case UiFontRole.Body: return Load(ref _body, "UiFonts/ZenKakuGothicNew-Regular") ?? TinkerTinker.CombatHud.UiTheme.Serif;
                case UiFontRole.BodyBold: return Load(ref _bodyBold, "UiFonts/ZenKakuGothicNew-Bold") ?? FontFor(UiFontRole.Body);
                case UiFontRole.Heading: return TinkerTinker.CombatHud.UiTheme.Serif;
                case UiFontRole.HeadingBold: return TinkerTinker.CombatHud.UiTheme.SerifBold;
                default: return FontFor(UiFontRole.Display); // 数字は Cinzel（Rajdhani は使わない）
            }
        }

        /// <summary>
        /// ボタンのラベルに使う書体。R1・OPTIONS・Esc・G のような英数字は Cinzel、□△○✕↑↓ や「左クリック」のように
        /// Cinzel に字形が無い文字を含む時は、ゴシック（Zen Kaku Gothic New Bold）へ字ごとではなくラベル単位で落とす。
        /// </summary>
        public static Font FontForLabel(string label)
        {
            var display = FontFor(UiFontRole.Display);
            if (display == null || string.IsNullOrEmpty(label)) return FontFor(UiFontRole.BodyBold);
            foreach (var ch in label)
                if (ch > 0x24F) return FontFor(UiFontRole.BodyBold); // Latin の範囲外（□△○✕↑↓・日本語）は Cinzel に字形が無い
            return display;
        }

        /// <summary>
        /// 英字の字間を広げた文字列（Legacy Text には字間の設定が無いので、1 字ごとに空白を挟んで近似する）。
        /// 挟む空白は、フォントに字形がある中でいちばん細い物（U+200A 極細 → U+2009 細 → 通常の空白）。語の間は空白をさらに足す。
        /// </summary>
        public static string Track(string text, Font font, int wordGap = 2)
        {
            if (string.IsNullOrEmpty(text)) return "";
            char sp = ' ';
            if (font != null)
            {
                if (font.HasCharacter('\u200A')) sp = '\u200A';
                else if (font.HasCharacter('\u2009')) sp = '\u2009';
            }
            var sb = new System.Text.StringBuilder(text.Length * 2);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == ' ') { for (int k = 0; k < wordGap; k++) sb.Append(' '); continue; }
                sb.Append(c);
                if (i + 1 < text.Length && text[i + 1] != ' ') sb.Append(sp);
            }
            return sb.ToString();
        }

        /// <summary>ゴシック（本文書体）か。</summary>
        public static bool IsGothic(Font f) => f != null && f.name.StartsWith("ZenKaku");

        // ---- スプライト
        static readonly Dictionary<string, UnityEngine.Sprite> Cache = new Dictionary<string, UnityEngine.Sprite>();

        /// <summary>焼いた PNG（Resources/UiStyle/名前）があればそれを、無ければ同じ絵を生成して返す。</summary>
        public static UnityEngine.Sprite Sprite(string name)
        {
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<UnityEngine.Sprite>("UiStyle/" + name);
            if (s == null) s = StyleSpriteFactory.CreateSprite(name);
            Cache[name] = s;
            return s;
        }

        /// <summary>キャッシュを捨てる（エディタで焼き直した後・テスト用）。</summary>
        public static void ClearCache() => Cache.Clear();
    }
}

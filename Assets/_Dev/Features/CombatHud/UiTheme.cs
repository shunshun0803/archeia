using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// UI デザイン「D 静謐 × 古代機械」の共通テーマ（色・書体・文字の作り方）。
    ///
    /// 【方針】枠を作らず、細いゲージと「影つきの素の文字」だけで見せる。ラベルは明朝（Noto Serif JP）、数字は Rajdhani、
    /// 差し色は細いシアンの回路線 1 本だけ。画像ファイルは使わず、形はすべて <see cref="UiSprites"/> がコードで描く。
    /// 【static について】色の定数と、Resources から読んだフォントの参照キャッシュだけを持つ（ゲームの状態は持たない）。
    /// </summary>
    public static class UiTheme
    {
        // ---- 色（方向 F1 のパレット。UiStyle が正本で、ここは呼び出しの多い名前を残した別名）
        public static readonly Color Ink = TinkerTinker.UiKit.UiStyle.TextMain;   // #EEF4F6 本文
        public static readonly Color Dim = TinkerTinker.UiKit.UiStyle.TextSub;    // #8A9AA8 ラベル
        public static readonly Color Gold = new Color(0.851f, 0.647f, 0.282f);    // #d9a548（技名・祝福など旧画面の金。F1 の対象外画面で残っている）
        /// <summary>主人公の灯の琥珀 #E89D3C。HP・必殺・回復薬・案内（次に行く所）だけに使う。</summary>
        public static readonly Color Ember = TinkerTinker.UiKit.UiStyle.Amber;
        public static readonly Color Red = TinkerTinker.UiKit.UiStyle.Danger;     // #D44856 危険・侵食
        /// <summary>聖域の淡い光 #8FDCE6。選択・強調・気力・祓われた。（旧名 Cyan を呼び出しの多さから残した。旧画面の青緑ではなく F1 の淡い光）</summary>
        public static readonly Color Cyan = TinkerTinker.UiKit.UiStyle.Pale;
        public static readonly Color Purified = TinkerTinker.UiKit.UiStyle.Pale;  // 祓われた
        public static readonly Color Silver = TinkerTinker.UiKit.UiStyle.Silver;  // #7B8896 彫り線
        public static readonly Color CyanDark = TinkerTinker.UiKit.UiStyle.PaleDark; // #4A828F
        public static readonly Color Warm = new Color(0.957f, 0.973f, 0.98f);     // #F4F8FA ヒット数
        public static readonly Color Track = new Color(1f, 1f, 1f, 0.13f);        // ゲージの背景（#fff2）

        /// <summary>リッチテキスト用の 16 進（#RRGGBB）。</summary>
        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        // ---- フォント
        static UiFontSet _set;
        static Font _fallback;

        static UiFontSet Set
        {
            get
            {
                if (_set == null) _set = Resources.Load<UiFontSet>("UiFonts/UiFontSet");
                return _set;
            }
        }

        static Font Fallback
        {
            get
            {
                if (_fallback == null) _fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _fallback;
            }
        }

        /// <summary>本文・ラベル（明朝）。アセットが無い環境では標準フォントに落ちる＝表示は崩れない。</summary>
        public static Font Serif => Set != null && Set.Serif != null ? Set.Serif : Fallback;
        public static Font SerifBold => Set != null && Set.SerifBold != null ? Set.SerifBold : Serif;
        /// <summary>小さな日本語 UI 文字（Zen Kaku Gothic New）。無ければ明朝。</summary>
        public static Font Gothic => TinkerTinker.UiKit.UiStyle.FontFor(TinkerTinker.UiKit.UiStyle.UiFontRole.Body);
        public static Font GothicBold => TinkerTinker.UiKit.UiStyle.FontFor(TinkerTinker.UiKit.UiStyle.UiFontRole.BodyBold);
        /// <summary>ラテン文字の大見出し・ロゴ（Cinzel）。</summary>
        public static Font Display => TinkerTinker.UiKit.UiStyle.FontFor(TinkerTinker.UiKit.UiStyle.UiFontRole.Display);
        /// <summary>フォント未指定の Text に使う既定：28 以下の日本語はゴシック、それより大きければ明朝。</summary>
        public const int GothicMaxSize = 28;

        /// <summary>数字（Rajdhani）。日本語は含まないので数字・英字・記号だけに使う。</summary>
        // F1：数字は Cinzel（Display）。Cinzel が無い環境でだけ従来の Rajdhani に落ちる。
        public static Font Number => TinkerTinker.UiKit.UiStyle.Cinzel ?? (Set != null && Set.Number != null ? Set.Number : Fallback);
        public static Font NumberLight => Number;

        /// <summary>
        /// Rajdhani（ラテン文字・数字・一部の約物だけ）で描けない文字（日本語・矢印・罫線）が含まれているか。
        /// 数字フォントの Text に「秒」や「↓」を入れると字形が出ない（OS の代替字体に落ちるか空白）ので、その場合は明朝へ切り替える。
        /// </summary>
        public static bool NeedsCjk(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var ch in text)
                if (ch > 0x24F && !(ch >= 0x2010 && ch <= 0x2026) && ch != 0x2212) return true;
            return false;
        }

        /// <summary>数字フォントを使いたい Text の中身に応じて、Number か明朝かを返す。</summary>
        public static Font NumberOrSerif(string text) => NeedsCjk(text) ? Gothic : Number;

        // ---- 文字の作り方

        /// <summary>
        /// Text に D のスタイルを当てる（フォント・影・折り返しなし）。影はモックの text-shadow（0 1px 6px 黒 80%）の代わりに
        /// 細い 1 枚の Shadow で近似する（Legacy Text はぼかし影を持たない）。
        /// </summary>
        public static void Style(Text t, int size, Color color, Font font = null, bool shadow = true)
        {
            t.font = font != null ? font : (size <= GothicMaxSize ? Gothic : Serif);
            // 明朝（日本語）は 20 未満だと潰れて読めないので下限を設ける。ゴシック・数字書体は小さくてもよい。
            bool small = t.font == Number || t.font == NumberLight || TinkerTinker.UiKit.UiStyle.IsGothic(t.font);
            t.fontSize = t.font == Number || t.font == NumberLight ? size
                : Mathf.Max(size, small ? TinkerTinker.UiKit.UiStyle.MinGothicSize : TinkerTinker.UiKit.UiStyle.MinTextSize);
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow) SoftShadow(t.gameObject);
        }

        /// <summary>やわらかい影（黒 75%・1.6px 下）。すでに Shadow があれば値だけ合わせる。</summary>
        public static void SoftShadow(GameObject go)
        {
            var s = go.GetComponent<Shadow>();
            if (s == null) s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.75f);
            s.effectDistance = new Vector2(0f, -1.6f);
        }

        /// <summary>子の Text のうち標準フォントのままの物を、全部明朝に差し替える（シーンに置いてある HUD の書体をまとめて直す）。</summary>
        public static void ApplySerif(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                if (t.font == null || t.font.name.StartsWith("LegacyRuntime") || t.font.name.StartsWith("Arial")) t.font = t.fontSize <= GothicMaxSize ? Gothic : Serif;
            }
        }

        /// <summary>空の RectTransform 付きオブジェクトを作る。</summary>
        public static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>RectTransform を「親の左上から (x, -y)・幅 w 高さ h」に置く（左上アンカー・左上ピボット）。</summary>
        public static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>画像を 1 枚作る（スプライト無しなら単色の板）。</summary>
        public static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var rt = NewRect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>文字を 1 つ作る（アンカー・ピボットは呼び出し側で決める）。</summary>
        public static Text NewText(Transform parent, string name, int size, Color color, TextAnchor align, Font font = null)
        {
            var rt = NewRect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            Style(t, size, color, font);
            t.alignment = align;
            t.supportRichText = true;
            return t;
        }

        /// <summary>
        /// 細い仕切り線（差し色の仕切り。途中に小さな段差と節点）を作る。
        /// width は線全体の幅、notchAt は段差の位置（0..1）。
        /// </summary>
        public static Image NewCircuitLine(Transform parent, string name, float width, float notchAt, float alpha = 0.55f)
        {
            // 方向 F1：回路ではなく、鈍銀の細い仕切り線（まっすぐ 1 本）。
            var img = NewImage(parent, name, UiSprites.CircuitLine(notchAt), new Color(Silver.r, Silver.g, Silver.b, alpha));
            img.rectTransform.sizeDelta = new Vector2(width, 8f);
            return img;
        }
    }

    /// <summary>
    /// 選択中のボタンに細いシアンの下線（と、ほんのり暗いシアンの面）を出す。
    /// 箱ではなく「線で選ぶ」静かな見せ方（D の指定）。選択（十字キー・キーボード）とマウスの乗りのどちらにも反応。
    /// </summary>
    public sealed class UiSelectLine : MonoBehaviour, UnityEngine.EventSystems.ISelectHandler, UnityEngine.EventSystems.IDeselectHandler,
        UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Graphic Line;
        public Graphic Glow;
        bool _selected, _hover;

        void Apply()
        {
            bool on = _selected || _hover;
            if (Line != null) Line.enabled = on;
            if (Glow != null) Glow.enabled = on;
        }

        void OnEnable() { _selected = _hover = false; Apply(); }
        public void OnSelect(UnityEngine.EventSystems.BaseEventData e) { _selected = true; Apply(); }
        public void OnDeselect(UnityEngine.EventSystems.BaseEventData e) { _selected = false; Apply(); }
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { _hover = true; Apply(); }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { _hover = false; Apply(); }
    }
}

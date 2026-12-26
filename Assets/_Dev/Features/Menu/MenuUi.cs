using System;
using TinkerTinker.CombatHud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TinkerTinker.Menu
{
    /// <summary>
    /// メニューの UI 部品をコードで組む道具（状態を持たない）。GameFlowView などと同じく画像ファイル無しの単色＋Legacy Text
    /// （TMP Essentials 未導入のため）。基準解像度 1920x1080。
    ///
    /// 【操作】uGUI の Button / Slider と EventSystem の標準の操作に任せる＝ゲームパッド（十字キー・スティック・決定）、
    /// キーボード（矢印・Enter）、マウス（クリック）がそのまま使える。シーンに EventSystem が無ければ作る
    /// （入力は Input System 用のモジュール。旧 Input の StandaloneInputModule は使わない）。
    /// </summary>
    public static class MenuUi
    {
        // F1：選択・強調は聖域の淡い光（Pale）。Gold は旧画面（技名・祝福）が使う金
        public static readonly Color Accent = UiTheme.Cyan;
        public static readonly Color Gold = UiTheme.Gold;

        public static Font DefaultFont => UiTheme.Serif; // Noto Serif JP

        /// <summary>
        /// 操作できる EventSystem を 1 つ保証する。
        /// 読み込み画面は遷移中に元のシーンの EventSystem を止める（enabled=false）ので、止まったままの物しか見つからない時は
        /// 見つかった物を「ある」と数えず、有効な物を作る（以前は止まった物を見つけて作らず、メニューが押せなくなる恐れがあった）。
        /// repair が true の時は、止まっている EventSystem・入力モジュールを有効に戻す。
        /// </summary>
        public static void EnsureEventSystem(bool repair = false)
        {
            var cur = EventSystem.current;
            if (cur != null && cur.enabled && cur.isActiveAndEnabled)
            {
                var m = cur.GetComponent<InputSystemUIInputModule>();
                if (m != null && !m.enabled) m.enabled = true;
                return;
            }
            if (repair && cur != null)
            {
                cur.enabled = true;
                if (cur.isActiveAndEnabled) return;
            }
            foreach (var es in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            {
                if (es == null || !es.isActiveAndEnabled) continue;
                return;
            }
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static Canvas MakeCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>画面いっぱいの板（中身を入れるページ・暗幕）。</summary>
        public static RectTransform MakePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = color.a > 0.01f;
            return rt;
        }

        /// <summary>中身を入れるだけの空のページ（画面いっぱい・透明）。</summary>
        public static RectTransform MakePage(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Text MakeText(Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.font = fontSize <= UiTheme.GothicMaxSize ? UiTheme.Gothic : DefaultFont; // 小さな日本語はゴシック
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.text = text;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            UiTheme.SoftShadow(go);
            return t;
        }

        /// <summary>
        /// 選択式のボタン。D：箱ではなく線で選ぶ。選ばれている（ゲームパッド・キーボードのカーソル／マウスが乗っている）間だけ、
        /// 文字の下に細いシアンの線とごく薄い光（UiSelectLine）が出る。
        /// </summary>
        public static Button MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, Action onClick, int fontSize = 40)
        {
            var go = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            img.color = Color.clear;                     // 地の箱は描かない（クリックの判定だけ残す）
            img.raycastTarget = true;
            var button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = img;
            // 方向 F1：選択の合図は「左の四芒星の印＋聖域光の細い下線」（半透明の面は使わない）。
            var glow = UiTheme.NewImage(go.transform, "SelectGlow", TinkerTinker.UiKit.UiStyle.Sprite("star4"), TinkerTinker.UiKit.UiStyle.Pale);
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            glow.rectTransform.sizeDelta = new Vector2(24f, 24f);
            glow.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            var line = UiTheme.NewImage(go.transform, "SelectLine", null, new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.95f));
            line.rectTransform.anchorMin = new Vector2(0.1f, 0f);
            line.rectTransform.anchorMax = new Vector2(0.9f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.sizeDelta = new Vector2(0f, 1.6f);
            line.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            var sel = go.AddComponent<UiSelectLine>();
            sel.Line = line;
            sel.Glow = glow;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var t = MakeText(go.transform, label, Vector2.zero, size, fontSize, TextAnchor.MiddleCenter, UiTheme.Ink);
            t.name = "Label";
            return button;
        }

        /// <summary>押せるかどうかを切り替える（押せない時は文字も灰色に）。</summary>
        public static void SetInteractable(Button button, bool interactable)
        {
            button.interactable = interactable;
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = interactable ? UiTheme.Ink : new Color(0.45f, 0.45f, 0.45f);
        }

        /// <summary>
        /// 名前つきのスライダー（0..1）。十字キー左右で 10% ずつ（Slider の標準の操作）。右に「80%」の数字。
        /// </summary>
        public static Slider MakeSlider(Transform parent, string label, Vector2 pos, float value, Action<float> onChanged)
        {
            var row = new GameObject("Row_" + label, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = rowRt.anchorMax = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(1100f, 70f);
            rowRt.anchoredPosition = pos;
            MakeText(row.transform, label, new Vector2(-330f, 0f), new Vector2(400f, 70f), 34, TextAnchor.MiddleLeft, UiTheme.Ink);
            var valueText = MakeText(row.transform, "", new Vector2(470f, 0f), new Vector2(140f, 70f), 34, TextAnchor.MiddleRight, Accent);

            var sGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sGo.transform.SetParent(row.transform, false);
            var sRt = (RectTransform)sGo.transform;
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(520f, 14f);
            sRt.anchoredPosition = new Vector2(110f, 0f);

            var bg = Stretch(sGo.transform, "Background", UiTheme.Track);
            var fillArea = Stretch(sGo.transform, "Fill Area", Color.clear);
            var fill = Stretch(fillArea, "Fill", new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.7f));
            var handleArea = Stretch(sGo.transform, "Handle Slide Area", Color.clear);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea, false);
            var hRt = (RectTransform)handle.transform;
            hRt.sizeDelta = new Vector2(4f, 30f); // 細い縦線のつまみ
            var hImg = handle.GetComponent<Image>();
            hImg.color = Color.white;

            var slider = sGo.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            var cb = slider.colors;
            cb.normalColor = UiTheme.Dim;
            cb.highlightedColor = Accent;
            cb.selectedColor = Accent;
            slider.colors = cb;
            slider.SetValueWithoutNotify(value);
            valueText.text = Mathf.RoundToInt(value * 100f) + "%";
            slider.onValueChanged.AddListener(v =>
            {
                valueText.text = Mathf.RoundToInt(v * 100f) + "%";
                onChanged?.Invoke(v);
            });
            bg.SetAsFirstSibling();
            return slider;
        }

        static void Fit(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static RectTransform Stretch(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = color.a > 0.01f;
            return rt;
        }
    }
}

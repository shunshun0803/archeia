using TinkerTinker.CombatHud;
using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Story
{
    /// <summary>物語の既存キャンバスに、一度だけスタッフロールの画面を組み立てる。</summary>
    internal sealed class StaffRollView
    {
        const float ContentTopGap = 36f;
        const float CreditSpacing = 138f;
        // Body の 2 行目からの行の間隔（33 の文字に対して 1.4 倍）。
        const float ExtraLineSpacing = 46f;

        readonly RectTransform _root;
        readonly RectTransform _viewport;
        readonly RectTransform _content;
        readonly float _contentHeight;
        readonly GlyphLine _skip;

        internal StaffRollView(RectTransform parent)
        {
            _root = UiTheme.NewRect(parent, "StaffRoll");
            Stretch(_root, Vector2.zero, Vector2.zero);
            var background = _root.gameObject.AddComponent<Image>();
            background.color = UiStyle.Outline;
            background.raycastTarget = false;

            _viewport = UiTheme.NewRect(_root, "Viewport");
            Stretch(_viewport, new Vector2(0f, 112f), new Vector2(0f, -178f));
            _viewport.gameObject.AddComponent<RectMask2D>();

            _content = UiTheme.NewRect(_viewport, "Roll");
            _content.anchorMin = new Vector2(0f, 0f);
            _content.anchorMax = new Vector2(1f, 0f);
            _content.pivot = new Vector2(0.5f, 1f);
            float y = ContentTopGap;
            foreach (var credit in StaffRollLogic.Credits)
            {
                if (!string.IsNullOrEmpty(credit.Heading))
                    Line(_content, "Role", credit.Heading, y, 25, UiStyle.Silver, UiTheme.Serif);
                // 名前の多い役割は複数行に分ける（1 行に詰めると best fit で文字が小さくなりすぎる）。
                var lines = StaffRollLogic.BodyLines(credit);
                for (int i = 0; i < lines.Length; i++)
                    Line(_content, "Credit", lines[i], y + 48f + i * ExtraLineSpacing, 33, UiStyle.Bone,
                        UiTheme.NeedsCjk(lines[i]) ? UiTheme.Serif : UiTheme.Display);
                y += CreditSpacing + (lines.Length - 1) * ExtraLineSpacing;
            }
            _contentHeight = y;
            _content.sizeDelta = new Vector2(0f, _contentHeight);

            var header = UiTheme.NewRect(_root, "Header");
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = Vector2.one;
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 178f);
            Line(header, "Title", "ARCHEIA", 58f, 56, UiStyle.Bone, UiTheme.Display);
            Line(header, "Subtitle", "THE EMBER RITE", 114f, 24, UiStyle.Silver, UiTheme.Display);
            var rule = UiTheme.NewImage(header, "Rule", null, UiStyle.SilverDim);
            rule.rectTransform.anchorMin = new Vector2(0.37f, 0f);
            rule.rectTransform.anchorMax = new Vector2(0.63f, 0f);
            rule.rectTransform.sizeDelta = new Vector2(0f, 1f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, 14f);

            _skip = GlyphLine.Create(_root, "Skip", 26, UiStyle.Bone);
            var skipRect = (RectTransform)_skip.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(0.5f, 0f);
            skipRect.anchoredPosition = new Vector2(0f, 56f);
            _skip.Set("スキップ   [Start / Esc]");
            Hide();
        }

        internal void Show()
        {
            _root.gameObject.SetActive(true);
            Render(0f);
        }

        internal bool Render(float elapsed)
        {
            float height = _viewport.rect.height;
            _content.anchoredPosition = new Vector2(0f, StaffRollLogic.ScrollY(elapsed, height, _contentHeight));
            bool canSkip = StaffRollLogic.CanSkip(elapsed);
            if (_skip.gameObject.activeSelf != canSkip) _skip.gameObject.SetActive(canSkip);
            return StaffRollLogic.IsDone(elapsed, height, _contentHeight);
        }

        internal void Hide() => _root.gameObject.SetActive(false);

        static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        static void Line(RectTransform parent, string name, string value, float fromTop, int size, Color color, Font font)
        {
            var text = UiTheme.NewText(parent, name, size, color, TextAnchor.MiddleCenter, font);
            text.text = value;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 20;
            text.resizeTextMaxSize = size;
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.anchoredPosition = new Vector2(0f, -fromTop);
            rect.sizeDelta = new Vector2(-120f, Mathf.Max(52f, size * 1.4f));
        }
    }
}

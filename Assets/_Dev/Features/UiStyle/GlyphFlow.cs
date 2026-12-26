using System.Collections.Generic;
using TinkerTinker.CombatHud;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.UiKit
{
    /// <summary>
    /// 折り返す文章の中に「[△ / E]」のボタン板をそのまま埋め込んで並べる部品（チュートリアルの説明用）。
    ///
    /// 【なぜ GlyphLine ではないか】GlyphLine は 1 行だけ（折り返せない）。説明文は 100〜150 字で複数行になるので、
    /// 文字を 1 字ずつの幅（Font.GetCharacterInfo の advance）で測って自前で折り返し、行ごとに Text と板を置く。
    /// 日本語は字の間のどこでも折れる前提（句読点の行頭禁則は扱わない簡易版）。デバイスが切り替わったら描き直す。
    /// </summary>
    public sealed class GlyphFlow : MonoBehaviour
    {
        string _raw = "";
        float _width = 800f;
        int _size = 22;
        Color _color = Color.white;
        Font _font;
        int _builtVersion = -1;
        float _height;
        readonly List<GameObject> _parts = new List<GameObject>();

        public float Height => _height;

        public static GlyphFlow Create(Transform parent, string name, int size, Color color, Font font)
        {
            var rt = UiTheme.NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            var g = rt.gameObject.AddComponent<GlyphFlow>();
            g._size = size; g._color = color; g._font = font;
            return g;
        }

        /// <summary>文章と折り返し幅を設定して組み、高さを返す。</summary>
        public float Set(string raw, float width)
        {
            _raw = raw ?? "";
            _width = width;
            Rebuild();
            return _height;
        }

        void Update()
        {
            if (_builtVersion != InputDeviceTracker.Version && _raw.Length > 0) Rebuild();
        }

        float Advance(char c)
        {
            if (_font == null) return _size;
            _font.RequestCharactersInTexture(c.ToString(), _size, FontStyle.Normal);
            return _font.GetCharacterInfo(c, out var ci, _size, FontStyle.Normal) ? ci.advance : _size;
        }

        void Rebuild()
        {
            foreach (var p in _parts) if (p != null) Destroy(p);
            _parts.Clear();
            _builtVersion = InputDeviceTracker.Version;
            float lineH = _size * 1.5f + 6f;
            float x = 0f, y = 0f;
            var run = new System.Text.StringBuilder();
            float runStart = 0f;

            void Flush()
            {
                if (run.Length == 0) return;
                var t = UiTheme.NewText(transform, "Run", _size, _color, TextAnchor.MiddleLeft, _font);
                t.text = run.ToString();
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiTheme.PlaceTopLeft(t.rectTransform, runStart, y, x - runStart + 8f, lineH);
                _parts.Add(t.gameObject);
                run.Length = 0;
            }

            void NewLine() { Flush(); x = 0f; y += lineH; runStart = 0f; }

            int pos = 0;
            while (pos < _raw.Length)
            {
                int open = _raw.IndexOf('[', pos);
                int close = open < 0 ? -1 : _raw.IndexOf(']', open + 1);
                int textEnd = (open < 0 || close < 0) ? _raw.Length : open;
                for (int i = pos; i < textEnd; i++)
                {
                    char c = _raw[i];
                    if (c == '\n') { NewLine(); continue; }
                    float a = Advance(c);
                    if (x + a > _width && run.Length > 0) NewLine();
                    if (run.Length == 0) runStart = x;
                    run.Append(c);
                    x += a;
                }
                if (open < 0 || close < 0) break;
                // ボタン板
                Flush();
                string label = InputGlyphs.KeyLabel(_raw.Substring(open + 1, close - open - 1), InputDeviceTracker.Device);
                var font = UiStyle.FontForLabel(label);
                bool latin = font == UiStyle.Cinzel;
                float plateH = _size + 8f;
                var tmp = UiTheme.NewText(transform, "Measure", Mathf.Max(latin ? 16 : UiStyle.MinGothicSize, _size - (latin ? 6 : 4)), UiStyle.TextMain, TextAnchor.MiddleCenter, font);
                tmp.text = label;
                float pw = Mathf.Max(plateH, Mathf.Ceil(tmp.preferredWidth) + 22f);
                if (x + pw > _width && x > 0f) NewLine();
                var img = UiTheme.NewImage(transform, "Plate", UiStyle.Sprite("crest_ring"), Color.white);
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 48f / plateH;
                UiTheme.PlaceTopLeft(img.rectTransform, x + 3f, y + (lineH - plateH) * 0.5f, pw, plateH);
                tmp.transform.SetParent(img.transform, false);
                tmp.name = "Key";
                var rt = tmp.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                _parts.Add(img.gameObject);
                x += pw + 8f;
                runStart = x;
                pos = close + 1;
            }
            Flush();
            _height = y + lineH;
            ((RectTransform)transform).sizeDelta = new Vector2(_width, _height);
        }
    }
}

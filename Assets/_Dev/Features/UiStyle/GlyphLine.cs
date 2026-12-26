using System.Collections.Generic;
using TinkerTinker.CombatHud;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.UiKit
{
    /// <summary>
    /// 「雷を呼ぶ [↑ / G]」のようなボタン表記つきの 1 行を、円環紋章（石の輪）つきのボタン案内として描く部品。
    ///
    /// 文字列のうち角かっこの中身を <see cref="InputGlyphs"/> でいまのデバイスの表記に直し、暗い石の円環紋章（crest_ring。幅が要る
    /// 「左クリック」などは両端が半円のままの丸薬型に伸びる）の中に置く。英数字のラベルは Cinzel、□△○✕↑↓・日本語を含むラベルは
    /// ゴシックへ落とす（<see cref="UiStyle.FontForLabel"/>）。
    /// ほかの文字はそのまま並べる。デバイスが切り替わった（<see cref="InputDeviceTracker.Version"/> が変わった）ら自動で描き直す。
    /// 並べるのは HorizontalLayoutGroup＋ContentSizeFitter（親の位置は呼び出し側が anchoredPosition で決める）。
    /// 板の前の文字は「動詞」のように読むので、文字は板の左右どちらにあってもよい。
    /// </summary>
    public sealed class GlyphLine : MonoBehaviour
    {
        string _raw = "";
        int _size = 26;
        Color _color = Color.white;
        Font _font;
        int _builtVersion = -1;
        string _builtRaw;
        readonly List<GameObject> _parts = new List<GameObject>();
        bool _inited;

        /// <summary>空の GlyphLine を作る（親の下に、中央を軸に左右へ広がる行）。</summary>
        public static GlyphLine Create(Transform parent, string name, int size, Color color, Font font = null)
        {
            var rt = UiTheme.NewRect(parent, name);
            var gl = rt.gameObject.AddComponent<GlyphLine>();
            gl._size = Mathf.Max(UiStyle.MinGothicSize, size);
            gl._color = color;
            gl._font = font;
            gl.Init();
            return gl;
        }

        void Init()
        {
            if (_inited) return;
            _inited = true;
            var rt = (RectTransform)transform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            var h = gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            h.spacing = 12f;
            var f = gameObject.AddComponent<ContentSizeFitter>();
            f.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public string Raw => _raw;

        /// <summary>表示する文字列を設定する。同じ文字列・同じデバイスなら何もしない。</summary>
        public void Set(string raw)
        {
            raw = raw ?? "";
            if (raw == _raw && _builtVersion == InputDeviceTracker.Version && _builtRaw == raw) return;
            _raw = raw;
            Rebuild();
        }

        public void SetColor(Color c)
        {
            _color = c;
            foreach (var p in _parts)
                if (p != null && p.name == "Verb") p.GetComponent<Text>().color = c;
        }

        void Update()
        {
            if (_builtVersion != InputDeviceTracker.Version) Rebuild();
        }

        void Rebuild()
        {
            Init();
            foreach (var p in _parts) if (p != null) Destroy(p);
            _parts.Clear();
            _builtVersion = InputDeviceTracker.Version;
            _builtRaw = _raw;
            var segs = InputGlyphs.Parse(_raw, InputDeviceTracker.Device);
            foreach (var s in segs)
            {
                if (s.IsKey) AddPlate(s.Text);
                else AddVerb(s.Text);
            }
        }

        void AddVerb(string text)
        {
            var t = UiTheme.NewText(transform, "Verb", _size, _color, TextAnchor.MiddleCenter, _font);
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = Mathf.Ceil(t.preferredWidth);
            le.preferredHeight = _size + 12f;
            _parts.Add(t.gameObject);
        }

        void AddPlate(string label)
        {
            float h = _size + 10f;
            var img = UiTheme.NewImage(transform, "Plate", UiStyle.Sprite("crest_ring"), Color.white);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 48f / h; // 48px の絵を高さ h に合わせる（枠＝半円の部分も同じ倍率）
            var font = UiStyle.FontForLabel(label);
            bool latin = font == UiStyle.Cinzel;
            var t = UiTheme.NewText(img.transform, "Key", Mathf.Max(latin ? 16 : UiStyle.MinGothicSize, _size - (latin ? 6 : 5)), UiStyle.TextMain, TextAnchor.MiddleCenter, font);
            t.text = label;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = Mathf.Max(h, Mathf.Ceil(t.preferredWidth) + 22f);
            le.preferredHeight = h;
            _parts.Add(img.gameObject);
        }
    }
}

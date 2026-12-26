using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud
{
    /// <summary>技名の表示の抽象（EditMode テストで差し替えられるように）。</summary>
    public interface IMoveNameView
    {
        /// <summary>技名を出す（前の表示は置き換える）。</summary>
        void Show(string name, MoveTier tier);

        /// <summary>致命の一撃が刺さった瞬間の大きな「致命」の文字（画面の中央）。</summary>
        void ShowDeathblow();
    }

    /// <summary>
    /// 技名の表示（シーンの `MoveNameHUD` に付ける）。無双シリーズのように、技を出した瞬間に画面の左側へ技名が
    /// 左から滑り込んで大きめに現れ（弾む）、少し留まって消える。
    ///
    /// 【見た目】半透明の黒い帯＋左端に格の色の縦線＋技名（影付き）。格で大きさ・色・表示時間を変える
    ///   （通常＝小さく白く短く、強＝シアン、技＝大きく白く光る、奥義＝特大の金）。
    /// 【UI はコードで組む】GameFlowView と同じく、要素が少なく配置が固定なので Awake で自前の Canvas を作る（配線漏れが無い）。
    /// 【時間】実時間（unscaledDeltaTime）で動かす＝ヒットストップ・スロー中も表示が進む。
    /// </summary>
    public sealed class MoveNameView : MonoBehaviour, IMoveNameView
    {
        [SerializeField] int _sortingOrder = 40;
        [Tooltip("画面の中での位置（左下を 0,0 とした割合）")]
        [SerializeField] Vector2 _anchor = new Vector2(0.06f, 0.36f);

        RectTransform _root;
        Outline _glow;
        Image _band;
        Image _accent;
        Text _label;
        CanvasGroup _group;

        float _age = -1f;     // 表示してからの秒数（-1 なら非表示）
        RectTransform _stamp; // 「致命」の文字（画面の中央）
        CanvasGroup _stampGroup;
        RectTransform _stampLine;
        RectTransform _stampLine2;
        float _stampAge = -1f;
        const float StampSeconds = 2.4f;
        float _hold;          // 留まる秒数
        float _baseScale = 1f;

        const float SlideIn = 0.12f;  // 滑り込む時間
        const float FadeOut = 0.35f;  // 消える時間

        void Awake() => Build();

        void Build()
        {
            var canvasGo = new GameObject("MoveNameCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _sortingOrder;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var rootGo = new GameObject("MoveName", typeof(RectTransform));
            rootGo.transform.SetParent(canvasGo.transform, false);
            _root = rootGo.GetComponent<RectTransform>();
            _root.anchorMin = _root.anchorMax = _anchor;
            _root.pivot = new Vector2(0f, 0.5f);
            _root.sizeDelta = new Vector2(620f, 90f);
            _group = rootGo.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;

            _band = MakeImage(_root, "Band", Color.clear); // D：帯の箱は描かない（素の文字）
            var bandRt = _band.rectTransform;
            bandRt.anchorMin = new Vector2(0f, 0.15f);
            bandRt.anchorMax = new Vector2(1f, 0.85f);
            bandRt.offsetMin = bandRt.offsetMax = Vector2.zero;

            _accent = MakeImage(_root, "Accent", Color.white);
            var acRt = _accent.rectTransform;
            // D：左の縦棒をやめ、文字の下に左から薄れていく細い線（強い技ほど色が付く）。
            acRt.anchorMin = new Vector2(0f, 0f);
            acRt.anchorMax = new Vector2(1f, 0f);
            acRt.pivot = new Vector2(0f, 0f);
            acRt.sizeDelta = new Vector2(0f, 1f);
            acRt.anchoredPosition = new Vector2(0f, 2f);
            _accent.sprite = UiSprites.Fade();

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(_root, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(2f, 0f);
            trt.offsetMax = Vector2.zero;
            _label = textGo.AddComponent<Text>();
            _label.font = UiTheme.SerifBold; // D：技名は明朝の太字
            _label.alignment = TextAnchor.MiddleLeft;
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            _label.fontStyle = FontStyle.Normal;
            _label.raycastTarget = false;
            UiTheme.SoftShadow(textGo); // D：縁取りをやめ、やわらかい影だけ（強い技は Show で淡いシアンの光を足す）
            _glow = textGo.AddComponent<Outline>();
            _glow.effectColor = Color.clear;
            _glow.effectDistance = new Vector2(3f, 3f);
            BuildStamp(canvasGo.transform);
        }

        /// <summary>
        /// 灯葬の判（とどめの瞬間に画面の中央に出る文字）。
        /// 【2026-10-21 に作り直し】太字の赤い「灯葬」＋斜めの斬り線は「少しダサい。英語にしてみて」と言われた。
        ///   → エルデンリングの「ENEMY FELLED」寄りに：画面を横切る薄暗い帯の上に、字間を広げた細い金の英字「LAST RITES」
        ///   （＝葬送の儀。灯を手向けて葬る「灯葬」の英訳）と、上下の細い金の線。叩きつけずに、少し大きい所からすっと収まり、静かに消える。
        ///   字は素材パックの明朝寄りの Kurale（git の外）。無い環境では標準の字。実時間（ヒットストップの間も進む）。
        /// </summary>
        void BuildStamp(Transform canvas)
        {
            var go = new GameObject("DeathblowStamp", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            _stamp = go.GetComponent<RectTransform>();
            _stamp.anchorMin = _stamp.anchorMax = new Vector2(0.5f, 0.56f);
            _stamp.sizeDelta = new Vector2(2400f, 150f);
            _stampGroup = go.AddComponent<CanvasGroup>();
            _stampGroup.alpha = 0f;
            _stampGroup.blocksRaycasts = false;

            // 画面を横切る薄暗い帯（文字を背景から浮かせる）。
            var band = MakeImage(_stamp, "Band", new Color(0f, 0f, 0f, 0.4f));
            band.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            band.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            band.rectTransform.sizeDelta = new Vector2(0f, 130f);
            // 上下の細い金の線（真ん中から左右へ伸びる）。
            var line = MakeImage(_stamp, "LineTop", new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.85f));
            _stampLine = line.rectTransform;
            _stampLine.anchorMin = _stampLine.anchorMax = new Vector2(0.5f, 0.5f);
            _stampLine.anchoredPosition = new Vector2(0f, 52f);
            _stampLine.sizeDelta = new Vector2(1100f, 2f);
            var lineB = MakeImage(_stamp, "LineBottom", new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.85f));
            _stampLine2 = lineB.rectTransform;
            _stampLine2.anchorMin = _stampLine2.anchorMax = new Vector2(0.5f, 0.5f);
            _stampLine2.anchoredPosition = new Vector2(0f, -52f);
            _stampLine2.sizeDelta = new Vector2(1100f, 2f);

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(_stamp, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var label = textGo.AddComponent<Text>();
            var serif = Resources.Load<Font>("Font/Kurale-Regular"); // 英字の判は素材パックの細い明朝（無ければ Noto Serif JP）
            label.font = UiTheme.Display != null ? UiTheme.Display : (serif != null ? serif : UiTheme.Serif); // Cinzel
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.fontStyle = FontStyle.Normal;
            label.fontSize = 76;
            label.text = "L A S T    R I T E S"; // 字間を広げる（Legacy Text は字間の設定が無いので空白で）
            label.color = new Color(1f, 0.9f, 0.7f);
            label.raycastTarget = false;
            var glow = textGo.AddComponent<Shadow>();
            glow.effectColor = new Color(1f, 0.55f, 0.2f, 0.55f);
            glow.effectDistance = new Vector2(0f, -2f);
            var glow2 = textGo.AddComponent<Outline>();
            glow2.effectColor = new Color(0.9f, 0.45f, 0.15f, 0.25f);
            glow2.effectDistance = new Vector2(2f, 2f);
        }

        public void ShowDeathblow()
        {
            if (_stamp == null) return;
            _stampAge = 0f;
        }

        void UpdateStamp()
        {
            if (_stampAge < 0f || _stamp == null) return;
            _stampAge += Time.unscaledDeltaTime;
            if (_stampAge >= StampSeconds)
            {
                _stampGroup.alpha = 0f;
                _stampAge = -1f;
                return;
            }
            // 少し大きい所（1.12 倍）から 0.35 秒ですっと収まり（ease-out）、留まって、最後の 0.7 秒で消える。
            float settle = Mathf.Clamp01(_stampAge / 0.35f);
            float ease = 1f - (1f - settle) * (1f - settle);
            _stamp.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, ease);
            float fadeIn = Mathf.Clamp01(_stampAge / 0.25f);
            float fadeOut = 1f - Mathf.Clamp01((_stampAge - (StampSeconds - 0.7f)) / 0.7f);
            _stampGroup.alpha = fadeIn * fadeOut;
            // 上下の線は 0.45 秒で真ん中から左右へ伸びる。
            float run = Mathf.Clamp01(_stampAge / 0.45f);
            float w = 1100f * (1f - (1f - run) * (1f - run));
            _stampLine.sizeDelta = new Vector2(w, 2f);
            _stampLine2.sizeDelta = new Vector2(w, 2f);
        }

        static Image MakeImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public void Show(string name, MoveTier tier)
        {
            if (_label == null) return;
            _label.text = name;
            Color accent;
            switch (tier)
            {
                case MoveTier.Ultimate:
                    _label.fontSize = 64; _baseScale = 1.1f; _hold = 1.8f;
                    accent = UiTheme.Gold;
                    _label.color = new Color(1f, 0.9f, 0.62f);
                    _glow.effectColor = new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.2f);
                    break;
                case MoveTier.Skill:
                    _label.fontSize = 48; _baseScale = 1.05f; _hold = 1.3f;
                    accent = UiTheme.Cyan;
                    _label.color = UiTheme.Warm;
                    _glow.effectColor = new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.16f); // 強い技＝ほのかなシアンの光
                    break;
                case MoveTier.Strong:
                    _label.fontSize = 40; _baseScale = 1f; _hold = 0.9f;
                    accent = new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.8f);
                    _label.color = UiTheme.Warm;
                    _glow.effectColor = new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.12f);
                    break;
                default:
                    _label.fontSize = 30; _baseScale = 0.95f; _hold = 0.55f;
                    accent = new Color(1f, 1f, 1f, 0.35f);
                    _label.color = UiTheme.Ink;
                    _glow.effectColor = Color.clear;
                    break;
            }
            _accent.color = accent;
            // 帯の幅を文字の長さに合わせる（1 文字 ≒ フォントサイズ）。
            _root.sizeDelta = new Vector2(40f + name.Length * _label.fontSize * 1.02f, _label.fontSize * 1.5f);
            _age = 0f;
        }

        void Update()
        {
            UpdateStamp();
            if (_age < 0f || _root == null) return;
            _age += Time.unscaledDeltaTime;
            float total = SlideIn + _hold + FadeOut;
            if (_age >= total)
            {
                _group.alpha = 0f;
                _age = -1f;
                return;
            }
            // 滑り込み：左から 60px、ease-out。出た瞬間に少し大きく（1.25 倍）→ 等倍へ弾む。
            float inT = Mathf.Clamp01(_age / SlideIn);
            float ease = 1f - (1f - inT) * (1f - inT);
            _root.anchoredPosition = new Vector2(-60f * (1f - ease), 0f);
            float pop = Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(_age / (SlideIn * 2f)));
            _root.localScale = Vector3.one * _baseScale * pop;
            // 透明度：滑り込みで現れ、最後の FadeOut 秒で消える。
            float outT = Mathf.Clamp01((_age - SlideIn - _hold) / FadeOut);
            _group.alpha = ease * (1f - outT);
        }
    }
}

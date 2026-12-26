using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// ラストラッシュとエリア制圧の画面演出の View（2026-12-06 L1〜L3）。表示だけを持ち、いつ出すかは <see cref="MusouRushPresenter"/> が決める。
    ///
    /// 【作り】シーンに置かず、DI（RegisterComponentOnNewGameObject）で生まれた時に自分の Canvas を組み立てる。
    /// 既存の HUD（GameFlowView など）の配線や見た目を変えずに、上へ 1 枚重ねるだけにするため。
    ///   ・暗転の幕：画面全体の黒。0.4 秒で「暗く→戻る」（L1）。
    ///   ・縁の赤：中央が透けて縁だけ赤い板（手続きで作る放射状の絵）。ラストラッシュ中は約 1.6 回／秒で脈打つ（L2）。
    ///   ・白い一閃：エリア制圧の瞬間に 0.15 秒（L3）。
    ///   ・中央の大きな文字：見出し（日本語の明朝・太字）＋下に数字（Cinzel）。少し大きく出て縮みながら止まる＝「ドン」と置く。
    /// 【時間】全部 unscaledDeltaTime。締めのスロー（timeScale 0.3）の間も文字と幕は普通の速さで動く。
    /// 【書体・色】archeia-craft の UI の決まり：危険＝Danger（深紅）、祓った＝Pale（蒼白）。琥珀は使わない（主人公の灯の色なので）。
    /// </summary>
    public sealed class MusouRushView : MonoBehaviour, IMusouRushView
    {
        // 【暗転の長さ】秒・【暗転の濃さ】0..1。
        const float DarkenSeconds = 0.4f;
        const float DarkenAlpha = 0.6f;
        // 【大きな文字の出ている時間】秒（出る 0.18 秒・止まる・消える 0.4 秒を含む）。
        const float BannerSeconds = 1.8f;
        // 【縁の脈の速さ】回／秒・【縁の赤の濃さ】最小〜最大。
        const float PulseHz = 1.6f;
        const float PulseMin = 0.22f, PulseMax = 0.5f;

        Image _dark, _edge, _flash;
        Text _title, _sub;
        CanvasGroup _banner;
        float _darkT = -1f;      // 暗転の経過（負＝出していない）
        float _flashT = -1f;
        float _bannerT = -1f;
        float _edgeAlpha;        // 今の縁の赤の濃さ（なめらかに追う）
        bool _pulse;

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40; // HUD より上、一時停止のメニュー（それより大きい）より下
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _edge = FullScreen("RushEdge", Color.clear);
            _edge.sprite = BuildEdgeSprite();
            _dark = FullScreen("RushDarken", Color.clear);
            _flash = FullScreen("SecureFlash", Color.clear);

            var bannerGo = new GameObject("RushBanner", typeof(RectTransform), typeof(CanvasGroup));
            bannerGo.transform.SetParent(transform, false);
            var rt = (RectTransform)bannerGo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 120f); // 画面の真ん中より少し上（キャラの頭に重ねない）
            rt.sizeDelta = new Vector2(1400f, 260f);
            _banner = bannerGo.GetComponent<CanvasGroup>();
            _banner.alpha = 0f;
            _banner.blocksRaycasts = false;
            _title = Label(rt, "Title", UiStyle.FontFor(UiStyle.UiFontRole.HeadingBold), 92, new Vector2(0f, 40f));
            _sub = Label(rt, "Sub", UiStyle.FontFor(UiStyle.UiFontRole.Number), 64, new Vector2(0f, -70f));
        }

        Image FullScreen(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Text Label(RectTransform parent, string name, Font font, int size, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(1400f, size * 1.5f);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            // 細い暗い輪郭（本編の 2 階調トゥーンの輪郭に合わせる）。明るい草原でも文字の形が残る。
            var o = go.GetComponent<Outline>();
            o.effectColor = new Color(UiStyle.Outline.r, UiStyle.Outline.g, UiStyle.Outline.b, 0.9f);
            o.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        /// <summary>
        /// 縁だけ赤い板の絵：中心からの距離 0.55 までは透明、そこから縁へ smoothstep で濃くなる白（色は Image.color で付ける）。
        /// 128px で十分（引き伸ばしてもぼけた縁なので粗さが見えない）。
        /// </summary>
        static Sprite BuildEdgeSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RushEdge" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(u * u * 0.8f + v * v); // 横長の画面に合わせて横を少し縮める
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, d));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        public void PlayRushStart(int remaining)
        {
            _darkT = 0f;
            ShowBanner("最後の突撃", UiStyle.Danger, $"残り {remaining}", UiStyle.TextMain);
        }

        public void SetRushPulse(bool on) => _pulse = on;

        public void PlayAreaSecured(string title)
        {
            _flashT = 0f;
            _pulse = false;
            ShowBanner(title, UiStyle.Pale, "", UiStyle.TextMain);
        }

        void ShowBanner(string title, Color titleColor, string sub, Color subColor)
        {
            _title.text = UiStyle.Track(title, _title.font);
            _title.color = titleColor;
            _sub.text = sub;
            _sub.color = subColor;
            _bannerT = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // 暗転：前半 0.12 秒で一気に暗く、残りで戻る（「ドン」の後に視界が戻る）。
            if (_darkT >= 0f)
            {
                _darkT += dt;
                float k = _darkT < 0.12f ? _darkT / 0.12f : 1f - Mathf.InverseLerp(0.12f, DarkenSeconds, _darkT);
                _dark.color = new Color(0f, 0f, 0f, DarkenAlpha * Mathf.Clamp01(k));
                if (_darkT >= DarkenSeconds) { _darkT = -1f; _dark.color = Color.clear; }
            }

            // 白い一閃：0.15 秒で消える（白一色の加算は避け、半透明の白を重ねるだけ＝コントラストを潰しすぎない）。
            if (_flashT >= 0f)
            {
                _flashT += dt;
                float a = 0.55f * (1f - Mathf.Clamp01(_flashT / 0.15f));
                _flash.color = new Color(0.9f, 0.98f, 1f, a);
                if (_flashT >= 0.15f) { _flashT = -1f; _flash.color = Color.clear; }
            }

            // 縁の赤：脈打つ目標へなめらかに寄せる（入りも終わりも 0.3 秒ほどで馴染む）。
            float target = _pulse ? Mathf.Lerp(PulseMin, PulseMax, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PulseHz * Mathf.PI * 2f)) : 0f;
            _edgeAlpha = Mathf.MoveTowards(_edgeAlpha, target, dt * 2.5f);
            var danger = UiStyle.Danger;
            _edge.color = new Color(danger.r, danger.g * 0.6f, danger.b * 0.6f, _edgeAlpha);

            // 大きな文字：0.18 秒で 1.35 倍→1 倍へ縮みながら現れ、止まり、最後の 0.4 秒で消える。
            if (_bannerT >= 0f)
            {
                _bannerT += dt;
                float inK = Mathf.Clamp01(_bannerT / 0.18f);
                float scale = Mathf.Lerp(1.35f, 1f, 1f - (1f - inK) * (1f - inK));
                float outK = Mathf.InverseLerp(BannerSeconds - 0.4f, BannerSeconds, _bannerT);
                _banner.alpha = inK * (1f - outK);
                _banner.transform.localScale = new Vector3(scale, scale, 1f);
                if (_bannerT >= BannerSeconds) { _bannerT = -1f; _banner.alpha = 0f; }
            }
        }
    }
}

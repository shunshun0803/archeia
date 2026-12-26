using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TinkerTinker.CombatHud;
using TinkerTinker.Menu;
using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TinkerTinker.Transitions
{
    /// <summary>
    /// シーンの切り替えを隠す読み込み画面（常駐の UI。SceneLoader が呼ぶ）。
    ///
    /// 【流れ】① 暗転（実時間、FadeCurve のイーズ。呼び出し側がすでに暗転していれば素早く）
    ///   ② 行き先の章の札・題・背景の絵（ゆっくり寄るパン）・ヒント・灯の進み表示を出す
    ///   ③ LoadSceneAsync（allowSceneActivation=false で 0.9 まで読み、最低 FadeCurve.MinLoadSeconds 見せる）
    ///   ④ timeScale を 1 に戻してから切り替え（新しいシーンが Start で 0 にする＝語りなど、を壊さないため切り替えの前に戻す）
    ///   ⑤ 新しいシーンの Start が走るまで数フレーム黒で待ち、内容を消してから黒を明ける。
    /// 【入力】読み込み中は板が画面を覆い（UI のクリックを遮る）、元のシーンの EventSystem を止め、
    ///   timeScale を 0 にして元のシーンの動きを止める。
    /// 【static について】<see cref="_instance"/> は「この常駐 UI の 1 つだけ」を指す。ゲームの状態は持たない
    ///   （DontDestroyOnLoad の物は VContainer のスコープに入れられないため）。タイトルが「ゲームから戻ってきたか」を
    ///   知るための 1 回限りの記録（<see cref="ConsumeArrival"/>）だけ持つ。
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        static LoadingScreen _instance;

        Canvas _canvas;
        CanvasGroup _contentGroup;
        Image _plate;
        Image _art;
        RectTransform _artRt;
        Text _label, _title, _tip;
        Image _labelPlate;
        Image _barGlow;
        Image[] _hearths;
        RectTransform _barFillRt, _barGlowRt;
        bool _busy;
        float _shownAt;
        float _progress;     // 表示用の進み（0..1）
        string _arrivedScene = "";
        int _lastTip = -1;

        const float BarWidth = 1680f;

        /// <summary>読み込み中か。</summary>
        public static bool IsBusy => _instance != null && _instance._busy;

        /// <summary>path のシーンを、読み込み画面を挟んで読む（plain なら絵や文字を出さず黒だけ）。読み込み中の呼び出しは無視する。</summary>
        public static void Load(string path, bool alreadyBlack = false, bool plain = false)
        {
            if (IsBusy) return;
            if (_instance == null)
            {
                var go = new GameObject("LoadingScreen");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<LoadingScreen>();
                _instance.Build();
            }
            _instance.RunAsync(path, alreadyBlack, plain).Forget();
        }

        /// <summary>
        /// 直前の読み込みの行き先が scenePath なら true を返し、記録を消す（1 回限り）。
        /// タイトルが「ゲームから戻ってきた＝ロゴを飛ばす」を決めるのに使う。
        /// </summary>
        public static bool ConsumeArrival(string scenePath)
        {
            if (_instance == null) return false;
            bool hit = !string.IsNullOrEmpty(_instance._arrivedScene) &&
                       string.Equals(_instance._arrivedScene, LoadingTable.SceneName(scenePath), StringComparison.OrdinalIgnoreCase);
            _instance._arrivedScene = "";
            return hit;
        }

        // ---------------------------------------------------------------- 流れ

        async UniTaskVoid RunAsync(string path, bool alreadyBlack, bool plain)
        {
            _busy = true;
            var ct = this.GetCancellationTokenOnDestroy();
            if (string.IsNullOrEmpty(path)) path = SceneManager.GetActiveScene().path;
            _arrivedScene = "";
            _progress = 0f;
            Apply(LoadingTable.Resolve(path));
            PickTip();
            SetContentAlpha(0f);
            _plate.color = new Color(0f, 0f, 0f, 0f);
            _canvas.enabled = true;
            _plate.raycastTarget = true; // 元のシーンの UI を押せないように覆う

            // 元のシーンを止める（入力と時間）。
            var oldEvents = EventSystem.current;
            if (oldEvents != null) oldEvents.enabled = false;
            Time.timeScale = 0f;
            bool switched = false;

            try
            {
                // ① 暗転
                await FadePlate(0f, 1f, alreadyBlack ? 0.12f : FadeCurve.OutSeconds, ct);

                // ② 内容を出す
                _shownAt = Time.unscaledTime;
                if (!plain) await FadeContent(0f, 1f, 0.5f, ct);

                // ③ 非同期の読み込み（行き先が有効になる前の 0.9 で止める）
                var op = StartAsyncLoad(path);
                while (op != null && !op.isDone && !(plain ? op.progress >= 0.9f : FadeCurve.CanReveal(op.progress, Time.unscaledTime - _shownAt)))
                {
                    _progress = Mathf.MoveTowards(_progress, FadeCurve.NormalizeLoadProgress(op.progress), Time.unscaledDeltaTime * 1.2f);
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                }
                _progress = 1f;
                UpdateBar();

                // ④ 切り替え：新しいシーンの Start が timeScale を決められるよう、先に 1 に戻す。
                Time.timeScale = 1f;
                switched = true;
                _arrivedScene = LoadingTable.SceneName(path);
                if (op != null)
                {
                    op.allowSceneActivation = true;
                    while (!op.isDone) await UniTask.Yield(PlayerLoopTiming.Update, ct);
                }
                // ⑤ 新しいシーンの Awake/Start が済むまで黒のまま待つ。
                for (int i = 0; i < 4; i++) await UniTask.Yield(PlayerLoopTiming.Update, ct);
                if (!plain) await FadeContent(1f, 0f, 0.25f, ct);
                _plate.raycastTarget = false;
                await FadePlate(1f, 0f, FadeCurve.InSeconds, ct);
                _canvas.enabled = false;
                _busy = false;
            }
            finally
            {
                // どんな終わり方（キャンセル・例外）でも画面の覆いと入力を必ず戻す。
                // 止めたままの EventSystem や timeScale 0、押せない板が残ると、遷移先のメニューが固まる。
                if (_plate != null)
                {
                    _plate.raycastTarget = false;
                    _plate.color = new Color(0f, 0f, 0f, 0f);
                }
                SetContentAlpha(0f);
                if (_canvas != null) _canvas.enabled = false;
                if (!switched && Time.timeScale == 0f) Time.timeScale = 1f;
                if (oldEvents != null) oldEvents.enabled = true;
                var es = EventSystem.current;
                if (es != null && !es.enabled) es.enabled = true;
                _busy = false;
            }
        }

        static AsyncOperation StartAsyncLoad(string path)
        {
            AsyncOperation op;
#if UNITY_EDITOR
            // エディタ：ビルド設定に入っていないシーンもパスで読める。
            op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            op = SceneManager.LoadSceneAsync(LoadingTable.SceneName(path));
#endif
            if (op != null) op.allowSceneActivation = false;
            return op;
        }

        async UniTask FadePlate(float from, float to, float seconds, CancellationToken ct)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                _plate.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, FadeCurve.Ease(t / seconds)));
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
            _plate.color = new Color(0f, 0f, 0f, to);
        }

        async UniTask FadeContent(float from, float to, float seconds, CancellationToken ct)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                SetContentAlpha(Mathf.Lerp(from, to, FadeCurve.Ease(t / seconds)));
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
            SetContentAlpha(to);
        }

        void SetContentAlpha(float a) { if (_contentGroup != null) _contentGroup.alpha = a; }

        // ---------------------------------------------------------------- 内容

        void Apply(LoadingInfo info)
        {
            _label.text = info.Label;
            bool hasLabel = !string.IsNullOrEmpty(info.Label);
            _label.gameObject.SetActive(hasLabel);
            if (_labelPlate != null) _labelPlate.gameObject.SetActive(hasLabel);
            _title.text = info.Title;
            var set = Resources.Load<LoadingArtSet>("Loading/LoadingArtSet");
            var sprite = set != null ? set.Find(info.ArtKey) : null;
            _art.sprite = sprite;
            _art.enabled = sprite != null;
            _artRt.localScale = Vector3.one;
        }

        void PickTip()
        {
            _lastTip = LoadingTips.PickIndex(LoadingTips.All.Length, UnityEngine.Random.value, _lastTip);
            _tip.text = _lastTip >= 0 ? LoadingTips.All[_lastTip] : "";
        }

        void Update()
        {
            if (!_busy || _canvas == null || !_canvas.enabled) return;
            float t = Time.unscaledTime - _shownAt;
            // 背景のゆっくりしたパン（寄りながら右上へ流れる）。
            float k = Mathf.Clamp01(t / 8f);
            float s = Mathf.Lerp(1.04f, 1.14f, k);
            _artRt.localScale = new Vector3(s, s, 1f);
            _artRt.anchoredPosition = new Vector2(Mathf.Lerp(-30f, 36f, k), Mathf.Lerp(-12f, 18f, k));
            UpdateBar();
            // 道上の灯火台ノード：進み具合が通過したら琥珀に灯る。
            if (_hearths != null)
            {
                for (int i = 0; i < _hearths.Length; i++)
                {
                    float at = (i + 1f) / (_hearths.Length + 1f);
                    bool lit = _progress >= at;
                    _hearths[i].color = lit ? UiStyle.Amber : UiStyle.SilverDim;
                }
            }
        }

        void UpdateBar()
        {
            float w = BarWidth * Mathf.Clamp01(_progress);
            _barFillRt.sizeDelta = new Vector2(w, 5f);
            _barGlowRt.anchoredPosition = new Vector2(w, 0f);
            _barGlow.color = Color.Lerp(UiStyle.Amber, UiStyle.AmberCore, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
        }

        // ---------------------------------------------------------------- 組み立て

        void Build()
        {
            _canvas = MenuUi.MakeCanvas(transform, "LoadingCanvas", 32000);
            _plate = UiTheme.NewImage(_canvas.transform, "Plate", null, new Color(0f, 0f, 0f, 0f));
            Stretch(_plate.rectTransform);

            var content = UiTheme.NewRect(_canvas.transform, "Content");
            Stretch(content);
            _contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            _contentGroup.blocksRaycasts = false;

            // 背景の絵（少し大きく置いてパンで動かす。はみ出しは枠で切る）。
            var artFrame = UiTheme.NewRect(content, "ArtFrame");
            Stretch(artFrame);
            artFrame.gameObject.AddComponent<RectMask2D>();
            _art = UiTheme.NewImage(artFrame, "Art", null, new Color(0.82f, 0.86f, 0.9f, 1f));
            _artRt = _art.rectTransform;
            _artRt.anchorMin = _artRt.anchorMax = new Vector2(0.5f, 0.5f);
            _artRt.sizeDelta = new Vector2(1920f, 1080f);
            _art.preserveAspect = false;

            // 文字を読みやすくする下側の暗いグラデ。Fade は「左が濃く右へ薄い」絵なので 90 度回して「下が濃く上へ薄い」にする。
            var shade = UiTheme.NewImage(content, "ShadeBottom", UiSprites.Fade(), new Color(0f, 0f, 0f, 0.85f));
            var srt0 = shade.rectTransform;
            srt0.anchorMin = srt0.anchorMax = new Vector2(0.5f, 0f);
            srt0.sizeDelta = new Vector2(760f, 1920f);        // 回した後の見かけは 幅 1920・高さ 760
            srt0.anchoredPosition = new Vector2(0f, 380f);
            srt0.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // 上部の細い神殿石梁
            var topBeam = UiTheme.NewImage(content, "TopBeam", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(topBeam.rectTransform, 120f, 74f, BarWidth, 1.2f);

            // 左上：楔の縦光柱＋段落ち石札の章ラベル＋題（mock_F5_loading）
            var vBeam = UiTheme.NewImage(content, "KeystoneBeam", null, new Color(UiStyle.Pale.r, UiStyle.Pale.g, UiStyle.Pale.b, 0.45f));
            UiTheme.PlaceTopLeft(vBeam.rectTransform, 114f, 0f, 1.4f, 340f);
            var keystone = UiTheme.NewImage(content, "Keystone", UiStyle.Sprite("star4"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(keystone.rectTransform, 103f, 152f, 24f, 24f);

            _labelPlate = UiTheme.NewImage(content, "LabelPlate", UiStyle.Sprite("stone_plate"), Color.white);
            _labelPlate.type = Image.Type.Sliced;
            _labelPlate.pixelsPerUnitMultiplier = 2.0f;
            UiTheme.PlaceTopLeft(_labelPlate.rectTransform, 140f, 144f, 168f, 42f);
            _label = UiTheme.NewText(content, "Label", 20, UiStyle.AmberCore, TextAnchor.MiddleCenter, UiTheme.Serif);
            UiTheme.PlaceTopLeft(_label.rectTransform, 140f, 144f, 168f, 42f);

            _title = UiTheme.NewText(content, "Title", 62, UiStyle.TextMain, TextAnchor.UpperLeft, UiTheme.SerifBold);
            UiTheme.PlaceTopLeft(_title.rectTransform, 140f, 204f, 1400f, 84f);
            var titleRule = UiTheme.NewImage(content, "TitleRule", null, UiStyle.Silver);
            UiTheme.PlaceTopLeft(titleRule.rectTransform, 140f, 294f, 460f, 1.5f);
            var titleTip = UiTheme.NewImage(content, "TitleTip", UiStyle.Sprite("rule_tip"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(titleTip.rectTransform, 598f, 289f, 20f, 11f);

            // 下部：上下の極細石梁で挟んだヒント帯
            var tipBeamTop = UiTheme.NewImage(content, "TipBeamTop", null, UiStyle.SilverDim);
            PlaceBL(tipBeamTop.rectTransform, 120f, 174f, BarWidth, 1.2f);
            var tipBeamBot = UiTheme.NewImage(content, "TipBeamBot", null, new Color(UiStyle.SilverDim.r, UiStyle.SilverDim.g, UiStyle.SilverDim.b, 0.7f));
            PlaceBL(tipBeamBot.rectTransform, 120f, 118f, BarWidth, 1f);

            var tipStar = UiTheme.NewImage(content, "TipStar", UiStyle.Sprite("star4"), UiStyle.Amber);
            PlaceBL(tipStar.rectTransform, 132f, 136f, 20f, 20f);
            var tipHead = UiTheme.NewText(content, "TipHead", 16, UiStyle.AmberCore, TextAnchor.MiddleLeft, UiTheme.Display);
            tipHead.text = UiStyle.Track("TIP", UiTheme.Display);
            PlaceBL(tipHead.rectTransform, 162f, 130f, 80f, 32f);
            _tip = UiTheme.NewText(content, "Tip", 22, UiStyle.TextMain, TextAnchor.MiddleLeft, UiTheme.Serif);
            PlaceBL(_tip.rectTransform, 250f, 124f, 1520f, 44f);

            // LOADING ラベル（Cinzel）
            var status = UiTheme.NewText(content, "Status", 15, UiStyle.TextSub, TextAnchor.LowerRight, UiTheme.Display);
            status.text = UiStyle.Track("LOADING", UiTheme.Display);
            var srt = status.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-120f, 78f);
            srt.sizeDelta = new Vector2(300f, 26f);

            // 進みの線（灯火台ノードを左から灯しながら進む琥珀バー）
            var track = UiTheme.NewImage(content, "BarTrack", null, UiStyle.Slot);
            track.rectTransform.anchorMin = track.rectTransform.anchorMax = Vector2.zero;
            track.rectTransform.pivot = new Vector2(0f, 0.5f);
            track.rectTransform.anchoredPosition = new Vector2(120f, 56f);
            track.rectTransform.sizeDelta = new Vector2(BarWidth, 5f);
            var fill = UiTheme.NewImage(track.transform, "Fill", null, UiStyle.Amber);
            _barFillRt = fill.rectTransform;
            _barFillRt.anchorMin = _barFillRt.anchorMax = new Vector2(0f, 0.5f);
            _barFillRt.pivot = new Vector2(0f, 0.5f);
            _barFillRt.anchoredPosition = Vector2.zero;
            _barFillRt.sizeDelta = new Vector2(0f, 5f);

            // 道上の灯火台ノード 3 つ
            _hearths = new Image[3];
            for (int i = 0; i < _hearths.Length; i++)
            {
                float x = BarWidth * ((i + 1f) / (_hearths.Length + 1f));
                var h = UiTheme.NewImage(track.transform, "Hearth" + i, UiStyle.Sprite("star4"), UiStyle.SilverDim);
                var hrt = h.rectTransform;
                hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 0.5f);
                hrt.sizeDelta = new Vector2(16f, 16f);
                hrt.anchoredPosition = new Vector2(x, 0f);
                _hearths[i] = h;
            }

            // 先端の揺れる火種
            _barGlow = UiTheme.NewImage(track.transform, "Glow", UiStyle.Sprite("star4"), UiStyle.AmberCore);
            _barGlowRt = _barGlow.rectTransform;
            _barGlowRt.anchorMin = _barGlowRt.anchorMax = new Vector2(0f, 0.5f);
            _barGlowRt.sizeDelta = new Vector2(24f, 24f);
            _canvas.enabled = false;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void PlaceBL(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}

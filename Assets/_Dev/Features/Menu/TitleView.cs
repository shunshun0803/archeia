using R3;
using TinkerTinker.CombatHud;
using TinkerTinker.UiKit;
using TinkerTinker.Transitions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TinkerTinker.Menu
{
    /// <summary>タイトル画面で選ばれたこと。</summary>
    public enum TitleCommand
    {
        NewGame,
        Continue,
        Quit,
    }

    public interface ITitleView
    {
        Observable<TitleCommand> Commands { get; }
        Observable<MenuFeedback> Feedback { get; }
        Observable<(SettingKind kind, float value)> SettingChanged { get; }
        /// <summary>設定値とセーブの有無を渡して準備する（題はまだ出さない。出すのは BeginReveal）。hasSave＝つづきから を押せるか。</summary>
        void Show(bool hasSave, float master, float bgm, float sfx, float vibration);
        /// <summary>題の登場（光の掃き・メニューの滑り込み）を始める。</summary>
        void BeginReveal();
        /// <summary>題とメニューを最後の状態まで一気に進める（スキップ）。</summary>
        void SkipToMenu();
        /// <summary>題の登場が済みメニューが操作できるか。</summary>
        bool IsRevealComplete { get; }
        /// <summary>メニューのページが開いていて、実際に押せる状態か（登場完了の保険の判定に使う）。</summary>
        bool IsMenuReady { get; }
        /// <summary>ロゴカードの濃さ（0＝出さない）。</summary>
        void SetLogo(float alpha);
        /// <summary>前回の確認以降にボタンが押されたか（読むと消える。起動直後の短い間は無視）。</summary>
        bool ConsumeAnyPress();
        /// <summary>設定ページの輪郭線ボタンへ今の状態を反映する（Show の前に呼ぶ）。</summary>
        void SetOutline(bool on);
        /// <summary>本編（第 6 章）クリア済みかを設定する。クリア後は朝焼けの証と全章再挑戦ボタンへ切り替える。</summary>
        void SetGameCleared(bool cleared) { }
        /// <summary>暗転の濃さ（0＝見える、1＝真っ黒）。</summary>
        void SetFade(float alpha);
    }

    /// <summary>
    /// タイトル画面の見た目（Title.unity の `Title` に付ける。Awake で自前の Canvas を組む）。
    /// 背景はシーンの夜空とカメラ（TitleCamera がゆっくり回る）。題「灯守」＋読み＋副題が明転と一緒にゆっくり現れ、
    /// 少し遅れてメニュー（はじめから・つづきから・操作説明・設定・終了）。セーブがある時に はじめから を押すと確認を挟む
    /// （セーブを消して最初から）。題の後ろの光は脈打つ（灯火）。
    /// </summary>
    public sealed class TitleView : MenuViewBase, ITitleView
    {
        readonly Subject<TitleCommand> _commands = new();
        RectTransform _main;
        RectTransform _confirmNew;
        Button _continue;
        Text _title;
        Text _ruby;
        RectTransform _logoRule;
        Image[] _logoRuleImages;
        Image _logoRuleStar;
        Text _subtitle;
        Text _clearBadge;
        Image _glow;
        Image _fade;
        CanvasGroup _menuGroup;
        bool _hasSave;
        readonly TitleRevealClock _clock = new();   // 題・メニューの登場の時計（純粋 C#。スキップは最終状態へ進めるだけ）
        float _titleVis = 1f;   // 題ブロックの見え具合（確認・操作説明・設定のページを開いている間は 0 へ消す）
        float _titleA;          // 題の登場フェードの進み（0..1）
        CanvasGroup _logoGroup;
        RectTransform _sweep;   // 題の上を横切る光の帯
        Image _sweepImage;
        RectTransform _sweepMask; // 光の帯を切り抜く型（題と同じ文字）
        float _pressIgnoreUntil;   // 起動直後に押していたボタンでスキップしてしまわないための待ち

        public Observable<TitleCommand> Commands => _commands;

        const float TitleFadeIn = TitleRevealClock.TitleFadeIn;
        const float MenuDelay = TitleRevealClock.MenuDelay;
        const float SweepStart = TitleRevealClock.SweepStart;    // 題の光の掃きの始まり・長さ
        const float SweepSeconds = TitleRevealClock.SweepSeconds;

        void Awake()
        {
            BuildRoot("TitleCanvas", 100, new Color(0f, 0f, 0f, 0f));

            // 題の後ろの灯り（中心が明るい円＝コードで描いた丸い絵）。
            var glowGo = new GameObject("Glow", typeof(RectTransform), typeof(Image));
            glowGo.transform.SetParent(Canvas.transform, false);
            var grt = (RectTransform)glowGo.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(1300f, 520f);
            grt.anchoredPosition = new Vector2(0f, 250f);
            _glow = glowGo.GetComponent<Image>();
            _glow.sprite = MakeGlowSprite();
            _glow.color = new Color(0.95f, 0.62f, 0.25f, 0f);
            _glow.raycastTarget = false;
            glowGo.transform.SetSiblingIndex(0);
            glowGo.SetActive(false); // F1：光の玉は使わない（旧い部品の配線だけ残す）

            _ruby = MenuUi.MakeText(Canvas.transform, MenuTexts.GameTitleRuby, new Vector2(0f, 400f), new Vector2(800f, 60f), 36, TextAnchor.MiddleCenter, MenuUi.Accent);
            // 方向 F1：ロゴ「ARCHEIA」は Cinzel・銀白（TextMain）・暗い輪郭・字間を広く。金・光のにじみ・灯りの玉は使わない。
            _title = MenuUi.MakeText(Canvas.transform, UiStyle.Track(MenuTexts.GameTitle, UiTheme.Display), new Vector2(0f, 270f), new Vector2(1700f, 220f), 140, TextAnchor.MiddleCenter, UiStyle.TextMain);
            _title.font = UiTheme.Display; // Cinzel（ラテン文字のロゴ）
            foreach (var sh in _title.GetComponents<Shadow>()) Destroy(sh);
            var titleOutline = _title.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = UiStyle.Outline;
            titleOutline.effectDistance = new Vector2(2.5f, -2.5f);
            _subtitle = MenuUi.MakeText(Canvas.transform, UiStyle.Track(MenuTexts.GameSubtitle, UiTheme.Display, 3),
                new Vector2(0f, 135f), new Vector2(1200f, 60f), 30, TextAnchor.MiddleCenter, UiStyle.TextSub);
            _subtitle.font = UiTheme.Display;
            // 本編クリア後の証バッジ（未クリア時は非表示）
            _clearBadge = MenuUi.MakeText(Canvas.transform, "─ 朝明けの記憶 ─　本編クリア済み（全章再挑戦可）",
                new Vector2(0f, 82f), new Vector2(1200f, 44f), 26, TextAnchor.MiddleCenter, new Color(0.95f, 0.85f, 0.65f, 0.95f));
            _clearBadge.gameObject.SetActive(false);
            // 題と副題のあいだの細い鈍銀の罫線（中央に四芒星）
            _logoRule = UiTheme.NewRect(Canvas.transform, "LogoRule");
            _logoRule.anchorMin = _logoRule.anchorMax = new Vector2(0.5f, 0.5f);
            _logoRule.sizeDelta = new Vector2(700f, 30f);
            _logoRule.anchoredPosition = new Vector2(0f, 178f);
            _logoRuleImages = new[]
            {
                RuleLine(_logoRule, -190f, 300f), RuleLine(_logoRule, 190f, 300f),
            };
            var ruleStar = UiTheme.NewImage(_logoRule, "Star", UiStyle.Sprite("star4"), UiStyle.Pale);
            ruleStar.rectTransform.anchorMin = ruleStar.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            ruleStar.rectTransform.sizeDelta = new Vector2(30f, 30f);
            _logoRuleStar = ruleStar;

            _main = AddPage("Main");
            _menuGroup = _main.gameObject.AddComponent<CanvasGroup>();
            var controls = BuildControlsPage();
            var settings = BuildSettingsPage();
            // 操作説明・設定のページは題と重ならないよう暗幕を敷く。
            foreach (var p in new[] { controls, settings })
            {
                var dim = MenuUi.MakePanel(p, "Dim", new Color(0.02f, 0.03f, 0.06f, 0.88f));
                dim.SetAsFirstSibling();
            }

            _confirmNew = AddPage("ConfirmNew");
            var cdim = MenuUi.MakePanel(_confirmNew, "Dim", new Color(0.02f, 0.03f, 0.06f, 0.94f)); // 確認は暗幕を濃く（題は別途フェードで隠す）
            cdim.SetAsFirstSibling();
            MenuUi.MakeText(_confirmNew, "最初から始めますか？", new Vector2(0f, 160f), new Vector2(1200f, 90f), 52, TextAnchor.MiddleCenter, UiTheme.Ink);
            MenuUi.MakeText(_confirmNew, "今の進み具合（祓った地方・宝箱・近道）は消えます。", new Vector2(0f, 60f), new Vector2(1200f, 60f), 30,
                            TextAnchor.MiddleCenter, UiStyle.Danger);
            var no = Button(_confirmNew, "いいえ", new Vector2(0f, -80f), () => Back());
            Button(_confirmNew, "はじめから", new Vector2(0f, -180f), () => _commands.OnNext(TitleCommand.NewGame));
            SetFirstSelect(_confirmNew, no);

            // メニューは左下に寄せる（画面の中央下は祭壇の結晶を見せる）。
            const float mx = -620f;
            var newGame = Button(_main, "はじめから", new Vector2(mx, -70f), OnNewGame, 440f);
            _continue = Button(_main, "つづきから", new Vector2(mx, -160f), () => _commands.OnNext(TitleCommand.Continue), 440f);
            Button(_main, "操作説明", new Vector2(mx, -250f), () => PushPage(controls), 440f);
            Button(_main, "設定", new Vector2(mx, -340f), () => PushPage(settings), 440f);
            Button(_main, "終了", new Vector2(mx, -430f), () => _commands.OnNext(TitleCommand.Quit), 440f);
            SetFirstSelect(_main, newGame);
            // 方向 A：板は敷かない。読みやすさは ①TitleCamera が祭壇を右へずらして左下を空ける ②メニュー裏の弱いビネット
            // （縁なしの柔らかい暗がり）③文字の細い暗い縁取り、で確保する。
            var shade = UiTheme.NewImage(_main, "MenuShade", MakeGlowSprite(), new Color(0.02f, 0.02f, 0.03f, 0.42f));
            shade.rectTransform.anchorMin = shade.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            shade.rectTransform.sizeDelta = new Vector2(820f, 760f);
            shade.rectTransform.anchoredPosition = new Vector2(mx, -250f);
            shade.transform.SetAsFirstSibling();
            foreach (var label in _main.GetComponentsInChildren<Text>(true))
            {
                var ol = label.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.02f, 0.02f, 0.03f, 0.75f);
                ol.effectDistance = new Vector2(1.5f, -1.5f);
            }
            _ruby.gameObject.SetActive(false); // 読み（カタカナ）の行は廃止

            // 題の上を一度だけ横切る光の帯。題と同じ文字を型（Mask）にして、文字の上だけを光らせる。
            // 以前は四角い枠で切っていたので、題の後ろを灰色の板が横切って見えた（2026-12-12）。
            var sweepText = UnityEngine.Object.Instantiate(_title, Canvas.transform, false);
            sweepText.name = "SweepMask";
            foreach (var fx in sweepText.GetComponents<Shadow>()) DestroyImmediate(fx); // 影・縁取りは型に入れない（光が文字からはみ出す）
            sweepText.color = Color.white;
            sweepText.raycastTarget = false;
            sweepText.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _sweepMask = sweepText.rectTransform;
            var sweepMask = _sweepMask;
            _sweepMask.gameObject.SetActive(false);
            _sweepImage = UiTheme.NewImage(sweepMask, "Band", MakeBandSprite(), new Color(UiStyle.PaleLight.r, UiStyle.PaleLight.g, UiStyle.PaleLight.b, 0f));
            _sweep = _sweepImage.rectTransform;
            _sweep.anchorMin = _sweep.anchorMax = new Vector2(0.5f, 0.5f);
            _sweep.sizeDelta = new Vector2(340f, 360f);
            _sweep.localRotation = Quaternion.Euler(0f, 0f, 14f);

            // 暗転の板。
            _fade = MenuUi.MakePanel(Canvas.transform, "Fade", Color.black).GetComponent<Image>();
            _fade.raycastTarget = false;

            // ロゴカード（いちばん手前。黒地に小さな社名。ゲームから戻った時は出さない）。
            var logo = MenuUi.MakePanel(Canvas.transform, "LogoCard", Color.black);
            logo.GetComponent<Image>().raycastTarget = false;
            _logoGroup = logo.gameObject.AddComponent<CanvasGroup>();
            _logoGroup.blocksRaycasts = false;
            var logoText = MenuUi.MakeText(logo, "TinkerTinker", new Vector2(0f, 10f), new Vector2(900f, 90f), 52, TextAnchor.MiddleCenter, UiTheme.Ink);
            logoText.font = UiTheme.Display;
            var logoLine = UiTheme.NewCircuitLine(logo, "LogoLine", 320f, 0.5f, 0.6f);
            logoLine.rectTransform.anchorMin = logoLine.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            logoLine.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            _logoGroup.alpha = 0f;
            _pressIgnoreUntil = Time.unscaledTime + 0.35f;

            SetTitleAlpha(0f);
            Root.gameObject.SetActive(false);
        }

        /// <summary>題の罫線の片側（鈍銀の細い線）。</summary>
        static Image RuleLine(RectTransform parent, float x, float w)
        {
            var img = UiTheme.NewImage(parent, "Rule", null, UiStyle.Silver);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(w, 1.5f);
            img.rectTransform.anchoredPosition = new Vector2(x, 0f);
            return img;
        }

        void OnNewGame()
        {
            // セーブがある時だけ確認（消してしまう前に一度止める）。
            if (_hasSave) PushPage(_confirmNew);
            else _commands.OnNext(TitleCommand.NewGame);
        }

        public void Show(bool hasSave, float master, float bgm, float sfx, float vibration)
        {
            _hasSave = hasSave;
            MenuUi.SetInteractable(_continue, hasSave);
            SetSettingValues(master, bgm, sfx, vibration);
        }

        public void BeginReveal() => _clock.Begin();

        /// <summary>
        /// 題とメニューを最終状態まで進める（冪等）。以前は「_shownAt = 今 - 100」と書いていて、Play 開始から 100 秒未満だと
        /// 負の値が「未開始」の印と衝突し、メニューが永遠に開かなかった。今は時計の経過秒を最終値へ進めるだけ。
        /// 最終状態（題が出る・メニューが開く・最初のボタンを選ぶ）は Update が毎フレーム保証する。
        /// </summary>
        public void SkipToMenu() => _clock.Skip();

        public bool IsRevealComplete => _clock.Complete;

        public bool IsMenuReady => IsOpen && _menuGroup != null && _clock.Complete && _clock.Interactable;

        public void SetLogo(float alpha)
        {
            if (_logoGroup != null) _logoGroup.alpha = Mathf.Clamp01(alpha);
        }

        public bool ConsumeAnyPress()
        {
            // 呼ばれたフレームに押されたボタン（キーボード・マウス・パッド）があるか。起動直後の短い間は無視する。
            if (Time.unscaledTime < _pressIgnoreUntil) return false;
            var k = Keyboard.current;
            if (k != null && k.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame)) return true;
            foreach (var g in Gamepad.all)
            {
                if (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame ||
                    g.buttonNorth.wasPressedThisFrame || g.startButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame ||
                    g.leftShoulder.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame ||
                    g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame) return true;
            }
            return false;
        }

        /// <summary>暗転の濃さ。直線の進み(0..1)を受け、FadeCurve のイーズで濃さにする（ゲーム中の暗転と曲線をそろえる）。</summary>
        public void SetGameCleared(bool cleared)
        {
            if (_clearBadge != null) _clearBadge.gameObject.SetActive(cleared);
            if (cleared)
            {
                Color dawnGold = new Color(0.92f, 0.82f, 0.64f, 0.92f);
                if (_logoRuleImages != null)
                    foreach (var img in _logoRuleImages) if (img != null) img.color = dawnGold;
                if (_logoRuleStar != null) _logoRuleStar.color = dawnGold;
                if (_continue != null)
                {
                    var txt = _continue.GetComponentInChildren<Text>();
                    if (txt != null) txt.text = "灯守の祠へ（全章再挑戦）";
                }
            }
        }

        public void SetFade(float alpha)
        {
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, FadeCurve.Ease(alpha));
        }

        protected override void Update()
        {
            _clock.Tick(Time.unscaledDeltaTime);
            if (_clock.Started)
            {
                float t = _clock.Elapsed;
                SetTitleAlpha(Mathf.Clamp01(t / TitleFadeIn));
                // 題の後ろの灯りはゆっくり脈打つ。
                float pulse = 0.18f + 0.07f * Mathf.Sin(Time.unscaledTime * 1.6f);
                _glow.color = new Color(_glow.color.r, _glow.color.g, _glow.color.b, pulse * Mathf.Clamp01(t / TitleFadeIn) * _titleVis);
                if (!IsOpen && _clock.MenuShouldBeOpen)
                {
                    Open(_main);
                    _menuGroup.alpha = 0f;
                }
                if (IsOpen)
                {
                    // メニューは題のあとに、左から少し滑り込みながら現れる。
                    float m = _clock.MenuAlpha;
                    _menuGroup.alpha = m;
                    _main.anchoredPosition = new Vector2(Mathf.Lerp(-90f, 0f, m), 0f);
                    // 見え切るまで・スキップを押したボタンが落ち着くまでは押せない。
                    _menuGroup.interactable = _clock.Interactable;
                    _menuGroup.blocksRaycasts = true;
                    // 入力の保険：EventSystem が無い・止まっていたら作り直す／戻す（読み込み画面が止めたままにしていても復帰する）。
                    if (_clock.Complete) MenuUi.EnsureEventSystem(true);
                }
                // 題の光の掃き（一度だけ、左から右へ）。
                float sw = (t - SweepStart) / SweepSeconds;
                bool sweeping = sw >= 0f && sw <= 1f;
                if (_sweepMask.gameObject.activeSelf != sweeping) _sweepMask.gameObject.SetActive(sweeping);
                if (sweeping)
                {
                    _sweepMask.anchoredPosition = ((RectTransform)_title.transform).anchoredPosition; // 題は下りながら現れるので追いかける
                    _sweep.anchoredPosition = new Vector2(Mathf.Lerp(-950f, 950f, FadeCurve.Ease(sw)), 0f);
                    _sweepImage.color = new Color(UiStyle.PaleLight.r, UiStyle.PaleLight.g, UiStyle.PaleLight.b, 0.8f * Mathf.Sin(sw * Mathf.PI) * _titleVis); // 文字の上だけなので 0.22 → 0.8 に強める
                }
            }
            // 2026-11-15 試遊2：サブページ（確認・操作説明・設定）が開いている間は題と灯りを消す（確認の文字が題に重なって読めなかった）。
            bool sub = IsOpen && CurrentPage != null && CurrentPage != _main;
            _titleVis = Mathf.MoveTowards(_titleVis, sub ? 0f : 1f, Time.unscaledDeltaTime * 4f);
            SetTitleAlpha(_titleA);
            base.Update();
        }

        void SetTitleAlpha(float a)
        {
            _titleA = a;
            float k = a * a * (3f - 2f * a) * _titleVis;
            _title.color = new Color(UiStyle.TextMain.r, UiStyle.TextMain.g, UiStyle.TextMain.b, k);
            _ruby.color = new Color(MenuUi.Accent.r, MenuUi.Accent.g, MenuUi.Accent.b, k * 0.85f);
            float sa = Mathf.Clamp01(a * 1.5f - 0.5f) * _titleVis;
            _subtitle.color = new Color(UiStyle.TextSub.r, UiStyle.TextSub.g, UiStyle.TextSub.b, sa);
            if (_logoRuleImages != null)
            {
                foreach (var r in _logoRuleImages) r.color = new Color(UiStyle.Silver.r, UiStyle.Silver.g, UiStyle.Silver.b, sa);
                _logoRuleStar.color = new Color(UiStyle.Pale.r, UiStyle.Pale.g, UiStyle.Pale.b, sa);
            }
            if (_glow != null) _glow.enabled = false;
            // 題は少し上から下りてくる。
            ((RectTransform)_title.transform).anchoredPosition = new Vector2(0f, 270f + (1f - k) * 30f);
        }

        /// <summary>中心が明るく左右へ消える縦の帯の絵（光の掃き用）。</summary>
        static Sprite MakeBandSprite()
        {
            const int w = 64;
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int x = 0; x < w; x++)
            {
                float k = 1f - Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                float a = k * k;
                for (int y = 0; y < 2; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, 2), new Vector2(0.5f, 0.5f));
        }

        /// <summary>中心ほど明るい楕円の絵（画像ファイル無しでコードで描く）。</summary>
        static Sprite MakeGlowSprite()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _commands.Dispose();
        }
    }
}

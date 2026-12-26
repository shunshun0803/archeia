using TinkerTinker.CombatHud;
using System.Collections.Generic;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TinkerTinker.Menu
{
    /// <summary>メニューの手応え（音を鳴らすきっかけ）。View は音を知らないので Presenter が音に変える。</summary>
    public enum MenuFeedback
    {
        Move,    // カーソルが動いた
        Confirm, // 決定
        Back,    // 戻る
    }

    /// <summary>
    /// タイトル画面とポーズメニューの共通の土台（UI をコードで組む MonoBehaviour）。
    ///
    /// 【ページ】画面いっぱいのページを重ねて、1 枚だけ表示する。進むと前のページと選んでいたボタンを覚え、
    ///   戻る（Esc・ゲームパッドの ○/B・Start）で 1 つ前へ。最初のページで戻ると OnBackAtRoot（ポーズなら再開）。
    /// 【カーソル】ページを開いたら最初のボタンを選ぶ（ゲームパッドで操作できるように）。マウスで何も無い所を押して
    ///   選択が外れても、次のフレームで選び直す。選択が変わったら Feedback(Move)＝カーソル音。
    /// 【共通のページ】操作説明（ゲームパッド／キーボード）と設定（音量 3 本）は両方で同じ物を使う。
    /// 時間を止めている間（Time.timeScale 0）も動くよう、時間は実時間で見る。
    /// </summary>
    public abstract class MenuViewBase : MonoBehaviour
    {
        readonly Subject<MenuFeedback> _feedback = new();
        readonly Subject<(SettingKind kind, float value)> _settingChanged = new();
        readonly Stack<(RectTransform page, GameObject selected)> _history = new();
        readonly Dictionary<RectTransform, Selectable> _firstSelect = new();
        readonly Dictionary<SettingKind, Slider> _sliders = new();
        Button _outlineButton;
        Text _outlineLabel;
        bool _outlineOn;

        protected Canvas Canvas { get; private set; }
        protected RectTransform Root { get; private set; }
        RectTransform _current;
        /// <summary>今開いているページ（タイトルが題の出し入れに使う）。</summary>
        protected RectTransform CurrentPage => _current;
        GameObject _lastSelected;
        float _inputGuardUntil;

        public Observable<MenuFeedback> Feedback => _feedback;
        public Observable<(SettingKind kind, float value)> SettingChanged => _settingChanged;

        /// <summary>今メニューを表示しているか。</summary>
        public bool IsOpen => Root != null && Root.gameObject.activeSelf;

        protected void BuildRoot(string name, int sortingOrder, Color dim)
        {
            MenuUi.EnsureEventSystem();
            Canvas = MenuUi.MakeCanvas(transform, name, sortingOrder);
            Root = MenuUi.MakePanel(Canvas.transform, "Root", dim);
        }

        protected RectTransform AddPage(string name, Selectable first = null)
        {
            var page = MenuUi.MakePage(Root, name);
            page.gameObject.SetActive(false);
            if (first != null) _firstSelect[page] = first;
            return page;
        }

        protected void SetFirstSelect(RectTransform page, Selectable first) => _firstSelect[page] = first;

        /// <summary>ボタンを作る（押すと決定の手応えを出してから onClick）。</summary>
        protected Button Button(Transform parent, string label, Vector2 pos, System.Action onClick, float width = 520f, int fontSize = 40)
        {
            return MenuUi.MakeButton(parent, label, pos, new Vector2(width, 78f), () =>
            {
                if (Time.unscaledTime < _inputGuardUntil) return;
                _feedback.OnNext(MenuFeedback.Confirm);
                onClick?.Invoke();
            }, fontSize);
        }

        /// <summary>メニューを開いて、最初のページを出す。</summary>
        protected void Open(RectTransform firstPage)
        {
            Root.gameObject.SetActive(true);
            _history.Clear();
            ShowPageInternal(firstPage, null);
            // 開くのに使ったボタン（Esc・Start・決定）で、すぐ戻ったり決定したりしないように少し待つ。
            _inputGuardUntil = Time.unscaledTime + 0.2f;
        }

        protected void Close()
        {
            if (_current != null) _current.gameObject.SetActive(false);
            _current = null;
            _history.Clear();
            Root.gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>次のページへ進む（戻るで今のページと選んでいたボタンへ戻れる）。</summary>
        protected void PushPage(RectTransform page)
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (_current != null) _history.Push((_current, selected));
            ShowPageInternal(page, null);
        }

        /// <summary>1 つ前のページへ。最初のページなら false。</summary>
        protected bool Back()
        {
            if (_history.Count == 0) return false;
            var (page, selected) = _history.Pop();
            ShowPageInternal(page, selected);
            return true;
        }

        void ShowPageInternal(RectTransform page, GameObject select)
        {
            if (_current != null) _current.gameObject.SetActive(false);
            _current = page;
            page.gameObject.SetActive(true);
            if (select == null && _firstSelect.TryGetValue(page, out var first) && first != null) select = first.gameObject;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(select);
            _lastSelected = select;
        }

        /// <summary>最初のページで「戻る」が押された（ポーズメニューなら再開）。</summary>
        protected virtual void OnBackAtRoot() { }

        // ---------------------------------------------------------------- 共通のページ

        protected RectTransform BuildControlsPage()
        {
            var page = AddPage("Controls");
            // 1920x1080 の中心原点。題 y=440 → 見出し y=350 → 行は y=290 から 46px 刻み（15 行で最後が y=-354）→ 戻る y=-440 の上に収まる。
            MenuUi.MakeText(page, "操作説明", new Vector2(0f, 440f), new Vector2(800f, 90f), 60, TextAnchor.MiddleCenter, MenuUi.Gold);
            BuildControlsColumn(page, "ゲームパッド", MenuTexts.ControlsPadRows, -480f);
            BuildControlsColumn(page, "キーボード・マウス", MenuTexts.ControlsKeyboardRows, 480f);
            var back = Button(page, "戻る", new Vector2(0f, -440f), () => { if (Back()) _feedback.OnNext(MenuFeedback.Back); }, 360f);
            SetFirstSelect(page, back);
            return page;
        }

        /// <summary>
        /// 操作説明の 1 列（ラベル | 値の 2 桁の表）。1 行ごとに別の Text を置き、ラベル列は最長の「ブレイズストーム」（8 字×28px）が
        /// 入る固定幅 280、値は左端をそろえた幅 600。全角スペースで桁をそろえる方式はフォントで崩れるので使わない。
        /// </summary>
        void BuildControlsColumn(RectTransform page, string header, string[,] rows, float centerX)
        {
            const float colWidth = 860f, labelWidth = 280f, valueWidth = 580f, pitch = 46f, firstY = 290f;
            float left = centerX - colWidth * 0.5f;
            MenuUi.MakeText(page, "<b>" + header + "</b>", new Vector2(centerX, 350f), new Vector2(colWidth, 56f), 36, TextAnchor.MiddleLeft, MenuUi.Accent);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = firstY - i * pitch;
                MenuUi.MakeText(page, rows[i, 0], new Vector2(left + labelWidth * 0.5f, y), new Vector2(labelWidth, pitch), 28, TextAnchor.MiddleLeft, MenuUi.Accent);
                MenuUi.MakeText(page, rows[i, 1], new Vector2(left + labelWidth + valueWidth * 0.5f, y), new Vector2(valueWidth, pitch), 28, TextAnchor.MiddleLeft, UiTheme.Ink);
            }
        }

        protected RectTransform BuildSettingsPage()
        {
            var page = AddPage("Settings");
            MenuUi.MakeText(page, "設定", new Vector2(0f, 300f), new Vector2(800f, 90f), 60, TextAnchor.MiddleCenter, MenuUi.Gold);
            _sliders[SettingKind.Master] = MenuUi.MakeSlider(page, "全体の音量", new Vector2(0f, 140f), 1f, v => _settingChanged.OnNext((SettingKind.Master, v)));
            _sliders[SettingKind.Bgm] = MenuUi.MakeSlider(page, "BGM", new Vector2(0f, 40f), 1f, v => _settingChanged.OnNext((SettingKind.Bgm, v)));
            _sliders[SettingKind.Sfx] = MenuUi.MakeSlider(page, "効果音", new Vector2(0f, -60f), 1f, v => _settingChanged.OnNext((SettingKind.Sfx, v)));
            _sliders[SettingKind.Vibration] = MenuUi.MakeSlider(page, "振動", new Vector2(0f, -160f), 1f, v => _settingChanged.OnNext((SettingKind.Vibration, v)));
            // 輪郭線（FlatKit Outline の試験導入）：決定ボタンで ON/OFF。音量と同じ「設定」の 1 行として並べる（デザイン D：線で選ぶ）。
            _outlineButton = MenuUi.MakeButton(page, "", new Vector2(0f, -225f), new Vector2(700f, 70f), () =>
            {
                _outlineOn = !_outlineOn;
                RefreshOutlineLabel();
                _settingChanged.OnNext((SettingKind.Outline, _outlineOn ? 1f : 0f));
            }, 34);
            _outlineLabel = _outlineButton.GetComponentInChildren<Text>();
            RefreshOutlineLabel();
            MenuUi.MakeText(page, "十字キー左右・矢印キーで調整", new Vector2(0f, -285f), new Vector2(900f, 50f), 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
            var back = Button(page, "戻る", new Vector2(0f, -360f), () => { if (Back()) _feedback.OnNext(MenuFeedback.Back); }, 360f);
            SetFirstSelect(page, _sliders[SettingKind.Master]);
            return page;
        }

        /// <summary>輪郭線の今の状態をボタンへ反映する（開く時に Presenter が呼ぶ。通知は出さない）。</summary>
        public void SetOutline(bool on)
        {
            _outlineOn = on;
            RefreshOutlineLabel();
        }

        void RefreshOutlineLabel()
        {
            if (_outlineLabel != null) _outlineLabel.text = "輪郭線　" + (_outlineOn ? "ON" : "OFF");
        }

        /// <summary>設定のスライダーに今の値を入れる（開く時に呼ぶ。数字の表示を合わせるため同じ値で SettingChanged が出るが、害は無い）。</summary>
        public void SetSettingValues(float master, float bgm, float sfx, float vibration = 1f)
        {
            if (_sliders.TryGetValue(SettingKind.Vibration, out var vib)) vib.SetValueWithoutNotify(vibration);
            if (_sliders.TryGetValue(SettingKind.Master, out var m)) m.SetValueWithoutNotify(master);
            if (_sliders.TryGetValue(SettingKind.Bgm, out var b)) b.SetValueWithoutNotify(bgm);
            if (_sliders.TryGetValue(SettingKind.Sfx, out var s)) s.SetValueWithoutNotify(sfx);
            foreach (var kv in _sliders) kv.Value.onValueChanged.Invoke(kv.Value.value); // 数字の表示を合わせる
        }

        // ---------------------------------------------------------------- 毎フレーム

        protected virtual void Update()
        {
            if (!IsOpen || _current == null) return;
            var es = EventSystem.current;
            if (es != null)
            {
                var sel = es.currentSelectedGameObject;
                // マウスで何も無い所を押して選択が外れた → 最後に選んでいた物（無ければ最初のボタン）を選び直す。
                if (sel == null || !sel.activeInHierarchy)
                {
                    GameObject fallback = _lastSelected != null && _lastSelected.activeInHierarchy ? _lastSelected
                        : (_firstSelect.TryGetValue(_current, out var f) && f != null ? f.gameObject : null);
                    if (fallback != null) es.SetSelectedGameObject(fallback);
                }
                else if (sel != _lastSelected)
                {
                    if (_lastSelected != null) _feedback.OnNext(MenuFeedback.Move);
                    _lastSelected = sel;
                }
            }

            if (Time.unscaledTime < _inputGuardUntil) return;
            if (BackPressed())
            {
                if (Back()) _feedback.OnNext(MenuFeedback.Back);
                else OnBackAtRoot();
            }
        }

        static bool BackPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        }

        protected virtual void OnDestroy()
        {
            _feedback.Dispose();
            _settingChanged.Dispose();
        }
    }
}

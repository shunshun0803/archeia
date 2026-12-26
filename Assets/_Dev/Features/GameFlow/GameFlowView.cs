using TinkerTinker.UiKit;
using TinkerTinker.CombatHud;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.GameFlow
{
    /// <summary>1 周の流れの表示の抽象（EditMode テストで差し替えられるように）。</summary>
    public interface IGameFlowView
    {
        /// <summary>画面下中央の操作の案内（「休む」など）。null / 空で消す。</summary>
        void SetPrompt(string text);

        /// <summary>画面上部中央の「今やること」1 行（null / 空で消す）。第 5 章が使う。</summary>
        void SetObjectiveLine(string text) { }

        /// <summary>今、操作の案内（↑ / G を押すと何かが起きる）が出ているか。強化の画面を ↑ で開く時、灯火台や宝箱の操作と重ならないために見る。</summary>
        bool HasPrompt => false;

        /// <summary>地面の言伝を読む板を出す（null で閉じる）。</summary>
        void SetMessage(string text);

        /// <summary>画面の中央下に一瞬出る知らせ（「待ち伏せだ」「灯火台が灯った」など）。</summary>
        void ShowNotice(string text, Color color);

        /// <summary>
        /// 台詞の欄（画面上部の 1 か所だけ）：灯火の声・目覚めの語りかけ・使徒の最期のひとこと。操作を止めない。delay で開始を遅らせられる。
        /// 2026-12-05：声と敵の台詞が別々の場所（上・中央・下）に出て UI が重なっていたので、台詞は全部この欄に集めた。
        /// 同時に 2 つは出さない。今の台詞があれば順番待ち（読み終えてから次）。
        /// </summary>
        void ShowWhisper(string speaker, string line, float seconds = 5.2f, float delay = 0f) { }

        /// <summary>敵（ボス・武将）の台詞。欄は ShowWhisper と同じで、話し手の名前だけ深紅にする。</summary>
        void ShowEnemyLine(string speaker, string line, float seconds = 4.5f, float delay = 0f) => ShowWhisper(speaker, line, seconds, delay);

        /// <summary>台詞の欄を（フェードして）消す。語りかけを途中で終える時など。</summary>
        void HideWhisper() { }

        /// <summary>目覚めの語りかけの次の行：順番待ちせず、今の行をすぐ置き換える（ボタンで送れるように）。</summary>
        void ReplaceWhisper(string speaker, string line, float seconds) => ShowWhisper(speaker, line, seconds);

        /// <summary>灯火の雫の残り（左下）。</summary>
        void SetEstus(int charges, int max);

        /// <summary>暗転の濃さ 0..1。</summary>
        void SetFade(float alpha);
        /// <summary>死亡復活の暗転中に攻略ヒントを表示する（null/空文字で非表示）。</summary>
        void SetFadeTip(string text) { }

        /// <summary>クリア画面を出す。</summary>
        void ShowResult(string title, string body, string hint);
        /// <summary>クリア画面の濃さ（1＝見える、0 以下＝片付ける）。エンディングへ自動で進む時に消す。</summary>
        void SetResultAlpha(float alpha) { }

        /// <summary>ボスの名乗り：名前を画面下寄りに大きく出す（final＝最後のボス＝金、中ボス＝深紅）。</summary>
        void ShowBossTitle(string name, string epithet, string line, bool final);

        /// <summary>上下の黒い帯を seconds 秒（実時間）出す。呼び直すと残りの秒を付け直す、0 で引っ込める。</summary>
        void ShowLetterbox(float seconds);

        /// <summary>2026-11-15 試遊2：倒れた時の復活先の選択（labels＝灯火台の名前の一覧、selected＝最初に選んでおく行）。</summary>
        void ShowRespawnChoice(string[] labels, int selected);

        /// <summary>力尽きた時のコンティニュー画面を開く（見出し・攻略ヒント・選択肢一覧）。</summary>
        void ShowContinueChoice(string heading, string tip, string[] labels, int selected) => ShowRespawnChoice(labels, selected);

        /// <summary>復活先の選択を閉じる。</summary>
        void HideRespawnChoice();

        /// <summary>選ばれた行の番号（ShowRespawnChoice に渡した labels の添字）。</summary>
        R3.Observable<int> RespawnChosen { get; }

        /// <summary>クリア済み章への再出撃前ブリーフィング画面を開く（ステージ情報・攻略・前回の記録・最初の祝福選択）。</summary>
        void ShowReplayBriefing(string title, string stageInfo, string strategyTip, string recordText, string perkLabel, string perkDesc) { }
        /// <summary>出撃前ブリーフィング画面の選択中祝福表示だけを更新する。</summary>
        void UpdateReplayBriefingPerk(string perkLabel, string perkDesc) { }
        /// <summary>出撃前ブリーフィング画面を閉じる。</summary>
        void HideReplayBriefing() { }
        /// <summary>出撃前ブリーフィングの操作通知（0=出撃, 1=戻る, 2=前の祝福, 3=次の祝福）。</summary>
        R3.Observable<int> ReplayBriefingAction => R3.Observable.Empty<int>();
    }

    /// <summary>
    /// 1 周の流れの表示（シーンの `GameFlow` に付ける）。
    ///
    /// 【UI はコードで組み立てる】案内・知らせ・灯火の雫・暗転・クリア画面は数が少なく配置も固定なので、
    /// シーンに手で置くより Awake で自前の Canvas を作る方が配線漏れが無い（Legacy Text＝TMP 未導入のため）。
    /// 知らせのフェードは実時間（unscaledDeltaTime）で動かす＝ボス撃破のスロー中も進む。
    /// </summary>
    public sealed class GameFlowView : MonoBehaviour, IGameFlowView
    {
        [SerializeField] int _sortingOrder = 50; // 戦闘 HUD より上（暗転がすべてを覆う）

        GlyphLine _prompt;
        GlyphLine _objectiveLine;
        GameObject _messageRoot;
        Text _messageBody;
        GameObject _promptLine;
        GameObject _noticeLines;
        Image _estusLabel;
        Image _estusPlate;
        Image _estusDivider;
        Text _notice;
        Text _estus;
        GlyphLine _estusKey;
        Image _fade;
        Text _fadeTip;
        GameObject _resultRoot;
        CanvasGroup _resultGroup;
        Text _resultTitle;
        Text _resultBody;
        GlyphLine _resultHint;

        float _noticeTimer;
        Color _noticeColor;
        const float NoticeSeconds = 2.6f;
        const float QueuedNoticeSeconds = 1.8f;
        const int MaxQueuedNotices = 4;
        float _noticeDuration = NoticeSeconds;
        readonly System.Collections.Generic.Queue<(string text, Color color)> _noticeQueue = new();

        // ボスの名乗り（名前・肩書き・左右に伸びる線）。
        RectTransform _titleRoot;
        Text _titleName;
        Text _titleEpithet;
        Text _titleQuote;
        Image _titleLine;
        Color _titleColor;
        float _titleTimer;
        const float TitleSeconds = 3.6f;
        float _titleDuration = TitleSeconds;

        void Awake() => Build();

        void Build()
        {
            var canvasGo = new GameObject("GameFlowCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _sortingOrder;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            // 上下の黒い帯（ボスの登場・名乗り・撃破の見せ場、2026-10-28）。画面の上端・下端に付けて、高さを伸び縮みさせる。
            _barTop = MakeBar(root, "LetterboxTop", top: true);
            _barBottom = MakeBar(root, "LetterboxBottom", top: false);

            // 案内（画面下の中央、ボスバーより上）
            // 方向 A：「雷を呼ぶ [↑ / G]」のようなボタン案内は、真鍮縁の板つきの 1 行（GlyphLine）。デバイスが変われば表記も変わる。
            _prompt = GlyphLine.Create(root, "Prompt", 28, UiStyle.Bone, UiTheme.GothicBold);
            var prt = (RectTransform)_prompt.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);
            prt.anchoredPosition = new Vector2(0f, 285f);

            // 今やること（画面上部の中央・1 行）。左の PlayerHP と右の戦況パネルの間の空きにスリムに収める。
            _objectiveLine = GlyphLine.Create(root, "ObjectiveLine", 22, UiStyle.Bone);
            var ort = (RectTransform)_objectiveLine.transform;
            ort.anchorMin = ort.anchorMax = new Vector2(0.5f, 1f);
            ort.anchoredPosition = new Vector2(0f, -28f);
            _objectiveLine.gameObject.SetActive(false);

            // 地面の言伝（ダークソウルのメッセージ）：画面の下寄りの半透明の板に、見出し「灯火の言伝」と本文。
            // 案内（Prompt）のすぐ上に置く＝読みながら「閉じる」の案内も見える。
            _messageRoot = new GameObject("Message", typeof(RectTransform));
            _messageRoot.transform.SetParent(root, false);
            var mrt = _messageRoot.GetComponent<RectTransform>();
            mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0f);
            mrt.anchoredPosition = new Vector2(0f, 390f);
            mrt.sizeDelta = new Vector2(1100f, 220f);
            var mbg = _messageRoot.AddComponent<Image>();
            mbg.color = new Color(0.02f, 0.03f, 0.05f, 0.45f); // D：暗幕は薄く
            mbg.raycastTarget = false;
            var mhead = MakeText(mrt, "Header", new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(1000f, 40f), 26, TextAnchor.MiddleCenter);
            mhead.text = "灰文"; // 2026-12-05「言伝」から改名（世界観：灰になった先代の灯守が灰で書き残した文）
            mhead.color = UiTheme.Cyan;
            _messageBody = MakeText(mrt, "Body", new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(1000f, 140f), 38, TextAnchor.MiddleCenter);
            _messageBody.color = UiTheme.Ink;
            _messageBody.lineSpacing = 1.2f;
            _messageRoot.SetActive(false);

            // 知らせ：石板（notice_plate）＋上の四芒星の紋章＋左右の罫線（先端に菱形）。見出し（Noto Serif JP・字間広め）、
            // 主な知らせだけ英語の副題（Cinzel）、説明の 1 行（ゴシック・小）。大きさは文言に合わせて LayoutNotice が決める。
            BuildNotice(root);

            // プレイ中のささやき字幕（操作を止めない。画面下部に静かに浮かび、フェードアウトする）。
            BuildWhisper(root);

            // 方向 F1：左下は石板の中に「小瓶＋×4/4（Cinzel）＋↓ の円環紋章」（文字のラベルと仕切り線は無し）。
            var resLine = UiTheme.NewImage(root, "ResourcesLine", null, Color.clear); // 隠し旗の互換用（非表示の空の板）
            resLine.gameObject.SetActive(false);
            // 欠片・強化石の列は 2026-11-17 に撤去（通貨が無くなった）。回復薬だけが左端に残る。経験値は PerkHudView が出す。
            _estusPlate = UiTheme.NewImage(root, "EstusPlate", UiStyle.Sprite("stone_plate"), Color.white);
            _estusPlate.type = Image.Type.Sliced;
            _estusPlate.pixelsPerUnitMultiplier = 1.3f;
            PlaceBottomLeft(_estusPlate.rectTransform, 50f, 46f, 212f, 80f, new Vector2(0f, 0f));
            _estusLabel = UiTheme.NewImage(root, "Flask", UiStyle.Sprite("flask"), Color.white);
            PlaceBottomLeft(_estusLabel.rectTransform, 64f, 59f, 36f, 50f, new Vector2(0f, 0f));
            _estusDivider = UiTheme.NewImage(root, "EstusDivider", null, new Color(UiStyle.SilverDim.r, UiStyle.SilverDim.g, UiStyle.SilverDim.b, 0.95f));
            PlaceBottomLeft(_estusDivider.rectTransform, 114f, 60f, 1.2f, 52f, new Vector2(0f, 0f));
            _estus = MakeValue(root, "Estus", 126f, 61f, 96f);
            _estus.rectTransform.sizeDelta = new Vector2(96f, 50f);
            _estus.alignment = TextAnchor.MiddleLeft;
            // 数字の右に、回復のボタン（円環紋章・デバイス追従）。位置は板の右端に固定。
            _estusKey = GlyphLine.Create(root, "EstusKey", 24, UiStyle.TextMain);
            _estusKey.Set("[↓ / X]");
            var ekr = (RectTransform)_estusKey.transform;
            ekr.anchorMin = ekr.anchorMax = new Vector2(0f, 0f);
            ekr.pivot = new Vector2(0.5f, 0.5f);
            ekr.anchoredPosition = new Vector2(226f, 86f);
            // ボスの名乗り（フロムゲーの名前表示）：画面の中央に、肩書き → 細い線 → 大きな名前 → 台詞。
            // 下部のボス HP バーや上部のささやき字幕と重ならないよう中央に置く。
            var titleGo = new GameObject("BossTitle", typeof(RectTransform));
            titleGo.transform.SetParent(root, false);
            _titleRoot = titleGo.GetComponent<RectTransform>();
            _titleRoot.anchorMin = _titleRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _titleRoot.sizeDelta = new Vector2(1600f, 260f);
            _titleEpithet = MakeText(_titleRoot, "Epithet", new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(1400f, 50f), 28, TextAnchor.MiddleCenter);
            var lineGo = new GameObject("Line", typeof(RectTransform));
            lineGo.transform.SetParent(_titleRoot, false);
            var lineRt = lineGo.GetComponent<RectTransform>();
            lineRt.anchorMin = lineRt.anchorMax = new Vector2(0.5f, 0.5f);
            lineRt.anchoredPosition = new Vector2(0f, 38f);
            lineRt.sizeDelta = new Vector2(900f, 1.5f);
            _titleLine = lineGo.AddComponent<Image>();
            _titleLine.raycastTarget = false;
            _titleName = MakeText(_titleRoot, "Name", new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1600f, 130f), 80, TextAnchor.MiddleCenter);
            _titleName.font = UiTheme.SerifBold;
            // 名乗りの台詞（名前の下、少し遅れて現れる）。
            _titleQuote = MakeText(_titleRoot, "Quote", new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(1500f, 50f), 32, TextAnchor.MiddleCenter);
            titleGo.SetActive(false);

            // 暗転（最前面の黒い板）。クリア画面はこの上に置く。
            var fadeGo = new GameObject("Fade", typeof(RectTransform));
            fadeGo.transform.SetParent(root, false);
            Stretch(fadeGo.GetComponent<RectTransform>());
            _fade = fadeGo.AddComponent<Image>();
            _fade.color = new Color(0f, 0f, 0f, 0f);
            _fade.raycastTarget = false;
            _fadeTip = MakeText(fadeGo.transform, "FadeTip", new Vector2(0.5f, 0.24f), Vector2.zero, new Vector2(1480f, 96f), 28, TextAnchor.MiddleCenter);
            _fadeTip.color = new Color(0.95f, 0.88f, 0.72f, 0f);
            _fadeTip.gameObject.SetActive(false);

            // クリア画面
            _resultRoot = new GameObject("Result", typeof(RectTransform));
            _resultRoot.transform.SetParent(root, false);
            Stretch(_resultRoot.GetComponent<RectTransform>());
            _resultGroup = _resultRoot.AddComponent<CanvasGroup>();
            var bg = _resultRoot.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.02f, 0.03f, 0.78f);
            _resultTitle = MakeText(_resultRoot.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 320f), new Vector2(1600f, 130f), 88, TextAnchor.MiddleCenter);
            _resultTitle.color = UiTheme.Ember;
            _resultBody = MakeText(_resultRoot.transform, "Body", new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1050f, 480f), 36, TextAnchor.MiddleCenter);
            _resultBody.lineSpacing = 1.24f;
            _resultHint = GlyphLine.Create(_resultRoot.transform, "Hint", 30, UiStyle.Bone);
            ((RectTransform)_resultHint.transform).anchorMin = ((RectTransform)_resultHint.transform).anchorMax = new Vector2(0.5f, 0.5f);
            ((RectTransform)_resultHint.transform).anchoredPosition = new Vector2(0f, -340f);
            _resultRoot.SetActive(false);

            BuildRespawnChoice(root);
            BuildReplayBriefing(root);
        }

        // ---------------------------------------------------------------- 復活先の選択（2026-11-15 試遊2）

        readonly R3.Subject<int> _respawnChosen = new();
        GameObject _respawnRoot;
        Text _respawnHead;
        Text _respawnTip;
        UnityEngine.UI.Button[] _respawnButtons;
        CursorLockMode _prevCursorLock;
        bool _prevCursorVisible;
        bool _respawnCursorSaved;

        public R3.Observable<int> RespawnChosen => _respawnChosen;

        /// <summary>
        /// 力尽きた後のコンティニュー画面（直前からやり直す／章の最初から／タイトルへ戻る）。
        /// デザイン D：暗幕＋明朝の見出し＋細いシアン線＋攻略ヒント＋素の文字のボタン。
        /// EventSystem の標準操作（十字キー・スティック・矢印・決定・マウス）で選ぶ。
        /// </summary>
        void BuildRespawnChoice(Transform root)
        {
            TinkerTinker.Menu.MenuUi.EnsureEventSystem();
            if (root.GetComponentInParent<GraphicRaycaster>() == null) root.gameObject.AddComponent<GraphicRaycaster>(); // マウスで選べるように
            _respawnRoot = new GameObject("RespawnChoice", typeof(RectTransform));
            _respawnRoot.transform.SetParent(root, false);
            Stretch(_respawnRoot.GetComponent<RectTransform>());
            var dim = _respawnRoot.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.03f, 0.86f);
            _respawnHead = TinkerTinker.Menu.MenuUi.MakeText(_respawnRoot.transform, "命火が尽きた", new Vector2(0f, 320f), new Vector2(1200f, 90f), 60,
                TextAnchor.MiddleCenter, UiTheme.Ink);
            _respawnHead.font = UiTheme.SerifBold;
            var line = UiTheme.NewCircuitLine(_respawnRoot.transform, "Line", 740f, 0.5f, 0.6f);
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            line.rectTransform.anchoredPosition = new Vector2(0f, 255f);
            _respawnTip = TinkerTinker.Menu.MenuUi.MakeText(_respawnRoot.transform, "", new Vector2(0f, 195f), new Vector2(1280f, 64f), 26,
                TextAnchor.MiddleCenter, new Color(0.86f, 0.88f, 0.90f, 0.92f));
            _respawnButtons = new UnityEngine.UI.Button[GameFlowModel.MaxRespawnChoices];
            for (int i = 0; i < _respawnButtons.Length; i++)
            {
                int index = i;
                _respawnButtons[i] = TinkerTinker.Menu.MenuUi.MakeButton(_respawnRoot.transform, "", new Vector2(0f, 70f - i * 92f), new Vector2(760f, 74f),
                    () => _respawnChosen.OnNext(index), 36);
            }
            _respawnRoot.SetActive(false);
        }

        public void ShowContinueChoice(string heading, string tip, string[] labels, int selected)
        {
            if (_respawnHead != null && !string.IsNullOrEmpty(heading)) _respawnHead.text = heading;
            if (_respawnTip != null)
            {
                bool hasTip = !string.IsNullOrEmpty(tip);
                _respawnTip.gameObject.SetActive(hasTip);
                if (hasTip) _respawnTip.text = tip;
            }
            ShowRespawnChoice(labels, selected);
        }

        public void ShowRespawnChoice(string[] labels, int selected)
        {
            if (_respawnRoot == null) return;
            if (!_respawnCursorSaved)
            {
                _prevCursorLock = Cursor.lockState;
                _prevCursorVisible = Cursor.visible;
                _respawnCursorSaved = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _respawnRoot.SetActive(true);
            for (int i = 0; i < _respawnButtons.Length; i++)
            {
                bool on = labels != null && i < labels.Length;
                _respawnButtons[i].gameObject.SetActive(on);
                if (on) _respawnButtons[i].GetComponentInChildren<Text>().text = labels[i];
            }
            int sel = Mathf.Clamp(selected, 0, Mathf.Max(0, (labels?.Length ?? 1) - 1));
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(_respawnButtons[sel].gameObject);
        }

        public void HideRespawnChoice()
        {
            if (_respawnRoot != null) _respawnRoot.SetActive(false);
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            if (_respawnCursorSaved)
            {
                Cursor.lockState = _prevCursorLock;
                Cursor.visible = _prevCursorVisible;
                _respawnCursorSaved = false;
            }
        }

        void OnDestroy()
        {
            _respawnChosen.Dispose();
            _replayAction.Dispose();
        }

        // ---------------------------------------------------------------- クリア済み章の再出撃ブリーフィング

        readonly R3.Subject<int> _replayAction = new();
        GameObject _replayRoot;
        Text _replayTitle, _replayInfo, _replayTip, _replayRecord, _replayPerkName, _replayPerkDesc;
        UnityEngine.UI.Button _replayLaunchBtn;

        public R3.Observable<int> ReplayBriefingAction => _replayAction;

        void BuildReplayBriefing(Transform root)
        {
            TinkerTinker.Menu.MenuUi.EnsureEventSystem();
            if (root.GetComponentInParent<GraphicRaycaster>() == null) root.gameObject.AddComponent<GraphicRaycaster>();
            _replayRoot = new GameObject("ReplayBriefing", typeof(RectTransform));
            _replayRoot.transform.SetParent(root, false);
            Stretch(_replayRoot.GetComponent<RectTransform>());
            var dim = _replayRoot.AddComponent<Image>();
            dim.color = new Color(0.015f, 0.022f, 0.036f, 0.90f);

            _replayTitle = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "", new Vector2(0f, 390f), new Vector2(1400f, 78f), 50, TextAnchor.MiddleCenter, UiTheme.Ink);
            _replayTitle.font = UiTheme.SerifBold;
            var topLine = UiTheme.NewCircuitLine(_replayRoot.transform, "TopLine", 1360f, 0.5f, 0.6f);
            topLine.rectTransform.anchorMin = topLine.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            topLine.rectTransform.anchoredPosition = new Vector2(0f, 342f);

            _replayInfo = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "", new Vector2(0f, 274f), new Vector2(1460f, 96f), 25, TextAnchor.MiddleCenter, UiTheme.Ink);
            _replayInfo.lineSpacing = 1.25f;

            // 中段左：攻略のヒント
            var tipHead = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "■ 攻略のヒント", new Vector2(-370f, 178f), new Vector2(680f, 36f), 24, TextAnchor.MiddleLeft, UiTheme.Ember);
            tipHead.font = UiTheme.SerifBold;
            _replayTip = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "", new Vector2(-370f, 88f), new Vector2(680f, 140f), 22, TextAnchor.UpperLeft, UiTheme.Ink);
            _replayTip.lineSpacing = 1.3f;

            // 中段右：前回のプレイ記録
            var recHead = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "■ 前回のプレイ記録", new Vector2(370f, 178f), new Vector2(680f, 36f), 24, TextAnchor.MiddleLeft, UiTheme.Cyan);
            recHead.font = UiTheme.SerifBold;
            _replayRecord = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "", new Vector2(370f, 88f), new Vector2(680f, 140f), 22, TextAnchor.UpperLeft, UiTheme.Ink);
            _replayRecord.lineSpacing = 1.3f;

            var midLine = UiTheme.NewCircuitLine(_replayRoot.transform, "MidLine", 1360f, 0.5f, 0.45f);
            midLine.rectTransform.anchorMin = midLine.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            midLine.rectTransform.anchoredPosition = new Vector2(0f, -12f);

            // 下段：最初の祝福を選ぶ
            var perkHead = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "■ 最初の祝福を選んで出撃", new Vector2(0f, -54f), new Vector2(900f, 36f), 25, TextAnchor.MiddleCenter, UiTheme.Ember);
            perkHead.font = UiTheme.SerifBold;
            TinkerTinker.Menu.MenuUi.MakeButton(_replayRoot.transform, "◀ 前の祝福", new Vector2(-500f, -128f), new Vector2(230f, 60f), () => _replayAction.OnNext(2), 26);
            TinkerTinker.Menu.MenuUi.MakeButton(_replayRoot.transform, "次の祝福 ▶", new Vector2(500f, -128f), new Vector2(230f, 60f), () => _replayAction.OnNext(3), 26);
            _replayPerkName = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "", new Vector2(0f, -112f), new Vector2(720f, 44f), 32, TextAnchor.MiddleCenter, UiTheme.Ink);
            _replayPerkName.font = UiTheme.SerifBold;
            _replayPerkDesc = TinkerTinker.Menu.MenuUi.MakeText(_replayRoot.transform, "", new Vector2(0f, -178f), new Vector2(980f, 82f), 21, TextAnchor.UpperCenter, UiTheme.Dim);
            _replayPerkDesc.lineSpacing = 1.2f;

            // 最下段：出撃 / 戻る
            _replayLaunchBtn = TinkerTinker.Menu.MenuUi.MakeButton(_replayRoot.transform, "この設定で出撃する", new Vector2(-210f, -310f), new Vector2(360f, 68f), () => _replayAction.OnNext(0), 30);
            TinkerTinker.Menu.MenuUi.MakeButton(_replayRoot.transform, "戻る", new Vector2(210f, -310f), new Vector2(280f, 68f), () => _replayAction.OnNext(1), 30);
            _replayRoot.SetActive(false);
        }

        public void ShowReplayBriefing(string title, string stageInfo, string strategyTip, string recordText, string perkLabel, string perkDesc)
        {
            if (_replayRoot == null) return;
            _replayTitle.text = title ?? "";
            _replayInfo.text = stageInfo ?? "";
            _replayTip.text = strategyTip ?? "";
            _replayRecord.text = recordText ?? "";
            UpdateReplayBriefingPerk(perkLabel, perkDesc);
            _replayRoot.SetActive(true);
            if (UnityEngine.EventSystems.EventSystem.current != null && _replayLaunchBtn != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(_replayLaunchBtn.gameObject);
        }

        public void UpdateReplayBriefingPerk(string perkLabel, string perkDesc)
        {
            if (_replayPerkName != null) _replayPerkName.text = perkLabel ?? "";
            if (_replayPerkDesc != null) _replayPerkDesc.text = perkDesc ?? "";
        }

        public void HideReplayBriefing()
        {
            if (_replayRoot != null) _replayRoot.SetActive(false);
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>左下基準のラベル（小さな明朝・くすんだ色）。</summary>
        static Text MakeLabel(Transform parent, string text, float x, float y)
        {
            var t = MakeText(parent, "Label_" + text, new Vector2(0f, 0f), new Vector2(x, y), new Vector2(260f, 24f), 16, TextAnchor.LowerLeft);
            t.rectTransform.pivot = new Vector2(0f, 0f);
            t.color = UiTheme.Dim;
            t.text = text;
            return t;
        }

        /// <summary>左下基準の数字（Cinzel）。</summary>
        static Text MakeValue(Transform parent, string name, float x, float y, float w)
        {
            var t = MakeText(parent, name, new Vector2(0f, 0f), new Vector2(x, y), new Vector2(w, 36f), 30, TextAnchor.LowerLeft);
            t.rectTransform.pivot = new Vector2(0f, 0f);
            t.font = UiTheme.Number;
            t.supportRichText = true;
            return t;
        }

        static void PlaceBottomLeft(RectTransform rt, float x, float y, float w, float h, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = pivot;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ---------------------------------------------------------------- 知らせの石板（F1）

        RectTransform _noticeRoot;
        CanvasGroup _noticeGroup;
        Image _noticePlate, _noticeCrest, _noticeCrestStar, _noticeRuleL, _noticeRuleR, _noticeTipL, _noticeTipR, _noticeSubRule, _noticeSubDiamond;
        Text _noticeSub, _noticeDetail;
        static readonly Color NoticeSubColor = new Color(0.663f, 0.737f, 0.776f); // #A9BCC6（モックの英語の副題）

        void BuildNotice(Transform root)
        {
            var rootGo = new GameObject("Notice", typeof(RectTransform), typeof(CanvasGroup));
            rootGo.transform.SetParent(root, false);
            _noticeRoot = (RectTransform)rootGo.transform;
            // 2026-12-05：中央下へ（以前は上寄り y=-290 で、上の地名・台詞の欄と重なっていた）。
            // 画面の下から 330px＝下のボスゲージ・回復薬より上、プレイヤーの頭より下の帯。上半分は台詞の欄と地名に空ける。
            _noticeRoot.anchorMin = _noticeRoot.anchorMax = new Vector2(0.5f, 0f);
            _noticeRoot.pivot = new Vector2(0.5f, 0.5f);
            _noticeRoot.anchoredPosition = new Vector2(0f, NoticeFromBottom);
            _noticeRoot.sizeDelta = new Vector2(10f, 10f);
            _noticeGroup = rootGo.GetComponent<CanvasGroup>();
            _noticeGroup.alpha = 0f;
            _noticeGroup.blocksRaycasts = false;

            Image Mk(string n, string sprite, Color c, bool sliced = false)
            {
                var img = UiTheme.NewImage(_noticeRoot, n, sprite != null ? UiStyle.Sprite(sprite) : null, c);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                if (sliced) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.4f; }
                return img;
            }
            var rule = UiStyle.Silver;
            _noticeRuleL = Mk("RuleL", null, rule);
            _noticeRuleR = Mk("RuleR", null, rule);
            _noticeTipL = Mk("TipL", "rule_tip", Color.white);
            _noticeTipR = Mk("TipR", "rule_tip", Color.white);
            _noticePlate = Mk("Plate", "notice_plate", Color.white, true);
            _noticeSubRule = Mk("SubRule", null, UiStyle.SilverDim);
            _noticeSubDiamond = Mk("SubDiamond", "rule_tip", Color.white);
            _noticeCrest = Mk("Crest", "crest_ring", Color.white);
            _noticeCrestStar = Mk("CrestStar", "star4", UiStyle.Pale);

            _notice = MakeText(_noticeRoot, "Heading", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 56f), 40, TextAnchor.MiddleCenter);
            _notice.font = UiTheme.SerifBold;
            _notice.color = UiStyle.TextMain;
            _notice.text = "";
            _noticeSub = MakeText(_noticeRoot, "Subtitle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 24f), 15, TextAnchor.MiddleCenter);
            _noticeSub.font = UiTheme.Display; // Cinzel
            _noticeSub.color = NoticeSubColor;
            _noticeDetail = MakeText(_noticeRoot, "Detail", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 30f), 22, TextAnchor.MiddleCenter);
            _noticeDetail.font = UiTheme.Gothic;
            _noticeDetail.color = UiTheme.Dim;
            _noticeDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
            rootGo.SetActive(false);
        }

        static void SetRect(Graphic g, float x, float y, float w, float h)
        {
            var rt = g.rectTransform;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>知らせの文言に合わせて石板の大きさと中身の位置を決める（見出し・副題・説明の有無で高さが変わる）。</summary>
        void LayoutNotice(string heading, string sub, string detail)
        {
            _notice.text = Spread(heading);
            _noticeSub.text = NoticeSubtitles.Track(sub);
            _noticeDetail.text = detail;
            bool hasSub = !string.IsNullOrEmpty(sub), hasDetail = !string.IsNullOrEmpty(detail);
            _noticeSub.gameObject.SetActive(hasSub);
            _noticeDetail.gameObject.SetActive(hasDetail);
            _noticeSubRule.gameObject.SetActive(hasSub);
            _noticeSubDiamond.gameObject.SetActive(hasSub);

            float headW = _notice.preferredWidth;
            float subW = hasSub ? _noticeSub.preferredWidth : 0f;
            float w = Mathf.Clamp(Mathf.Max(headW, subW) + 150f, 440f, 1500f);
            float detailH = 0f;
            if (hasDetail)
            {
                _noticeDetail.rectTransform.sizeDelta = new Vector2(Mathf.Min(1200f, w - 80f), 30f);
                detailH = Mathf.Max(30f, _noticeDetail.preferredHeight);
                _noticeDetail.rectTransform.sizeDelta = new Vector2(Mathf.Min(1200f, w - 80f), detailH);
            }
            float topPad = 42f, headH = 52f;
            float h = topPad + headH + (hasSub ? 42f : 0f) + (hasDetail ? detailH + 10f : 0f) + 22f;
            float top = h * 0.5f;

            SetRect(_noticePlate, 0f, 0f, w, h);
            float headY = top - topPad - headH * 0.5f;
            _notice.rectTransform.anchoredPosition = new Vector2(0f, headY);
            float y = headY - headH * 0.5f;
            if (hasSub)
            {
                float ruleY = y - 4f;
                SetRect(_noticeSubRule, 0f, ruleY, Mathf.Min(260f, w - 120f), 1f);
                SetRect(_noticeSubDiamond, 0f, ruleY, 12f, 8f);
                float subY = ruleY - 17f;
                _noticeSub.rectTransform.anchoredPosition = new Vector2(0f, subY);
                y = subY - 12f;
            }
            if (hasDetail) _noticeDetail.rectTransform.anchoredPosition = new Vector2(0f, y - 8f - detailH * 0.5f);

            // 上の紋章（板の上端にまたがる）と、左右の罫線（板の中央の高さ、先端に菱形）
            SetRect(_noticeCrest, 0f, top, 40f, 40f);
            SetRect(_noticeCrestStar, 0f, top, 24f, 24f);
            float edge = w * 0.5f;
            SetRect(_noticeRuleL, -(edge + 60f), 0f, 120f, 1.5f);
            SetRect(_noticeRuleR, edge + 60f, 0f, 120f, 1.5f);
            SetRect(_noticeTipL, -(edge + 126f), 0f, 20f, 12f);
            SetRect(_noticeTipR, edge + 126f, 0f, 20f, 12f);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = UiTheme.Serif;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = UiTheme.Ink;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>(); // 明るい空の上でも読めるように
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(0f, -1.6f); // D：やわらかい細い影
            return t;
        }

        public void SetObjectiveLine(string text)
        {
            if (_objectiveLine == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (_objectiveLine.gameObject.activeSelf != show) _objectiveLine.gameObject.SetActive(show);
            if (show) _objectiveLine.Set(text);
        }

        bool _hasPrompt;
        public bool HasPrompt => _hasPrompt;

        public void SetPrompt(string text)
        {
            _hasPrompt = !string.IsNullOrEmpty(text);
            if (_prompt == null) return;
            _prompt.Set(text ?? "");
            if (_promptLine != null) _promptLine.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>
        /// 案内の文字の中の「[↑ / G]」「[□ / 左クリック]」のようなボタン表記を、D の小さなシアンの文字に直す
        /// （モックはシアンの細枠のキー表示。Legacy Text は枠を描けないので、色と大きさで「キー」らしく見せる）。
        /// </summary>
        static string Decorate(string text)
        {
            return System.Text.RegularExpressions.Regex.Replace(text, @"\[([^\]]+)\]",
                m => $"<color={UiTheme.Hex(UiTheme.Cyan)}><size=20>[{m.Groups[1].Value}]</size></color>");
        }

        public void SetMessage(string text)
        {
            if (_messageRoot == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show) _messageBody.text = text;
            if (_messageRoot.activeSelf != show) _messageRoot.SetActive(show);
        }
        /// <summary>
        /// 字間を少し空ける（Legacy Text には字間の設定が無いので、極細の空白を挟んで近似する）。
        /// リッチテキストのタグ「&lt;…&gt;」の中と改行の前後には入れない。
        /// </summary>
        public static string Spread(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new System.Text.StringBuilder(text.Length * 2);
            bool inTag = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                sb.Append(c);
                if (c == '<') inTag = true;
                else if (c == '>') inTag = false;
                if (inTag || c == '>' || c == '\n' || c == ' ' || c == '　') continue;
                if (i + 1 < text.Length && text[i + 1] != '\n' && text[i + 1] != '<' && text[i + 1] != ' ') sb.Append(' ');
            }
            return sb.ToString();
        }


        /// <summary>
        /// 「見出し ─ 説明」の形の知らせは、説明を 2 行目に小さく（0.7 倍）出す。1 行に並べると長い説明が画面からはみ出し、
        /// 見出しと説明の区別も付きにくかった。区切りの無い短い知らせはそのまま。
        /// </summary>
        public static string FormatNotice(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            int i = text.IndexOf(" ─ ", System.StringComparison.Ordinal);
            if (i <= 0)
            {
                // 改行で区切られた知らせ（見出し＋説明）は、2 行目以降を小さく。
                int nl = text.IndexOf('\n');
                if (nl <= 0 || text.Contains("<size")) return text;
                return text.Substring(0, nl) + "\n<size=26>" + text.Substring(nl + 1) + "</size>";
            }
            string head = text.Substring(0, i);
            string body = text.Substring(i + 3);
            return head + "\n<size=24>" + body + "</size>";
        }


        /// <summary>知らせの石板の中心の高さ（画面の下から, 参照解像度 1080 の px）。</summary>
        const float NoticeFromBottom = 330f;

        public void ShowNotice(string text, Color color)
        {
            if (_notice == null) return;
            // 表示中の知らせがあれば順番待ちにする（武将を討ち取った直後に残りの拠点の兵長が一斉に現れ、
            // 「討ち取った」が一瞬で上書きされて読めなかった）。待ちが溜まりすぎたら古いものから捨てる。
            if (_noticeTimer > 0f)
            {
                if (_noticeQueue.Count >= MaxQueuedNotices) _noticeQueue.Dequeue();
                _noticeQueue.Enqueue((text, color));
                return;
            }
            StartNotice(text, color);
        }

        void StartNotice(string text, Color color)
        {
            NoticeSubtitles.Split(text, out var heading, out var detail);
            LayoutNotice(heading, NoticeSubtitles.For(heading, detail), detail);
            _noticeColor = color;
            _noticeRoot.gameObject.SetActive(true);
            _noticeGroup.alpha = 0f;
            // 後ろに待ちがある間は短めに回す（全部読めて、かつ流れが滞らないように）。
            _noticeTimer = _noticeQueue.Count > 0 ? QueuedNoticeSeconds : NoticeSeconds;
            _noticeDuration = _noticeTimer;
        }

        public void SetEstus(int charges, int max)
        {
            if (_estus == null) return;
            // 回復薬が無い遊び方（命火）では、札ごと隠す（本数 0 を見せると「切れた」と誤解される）。
            bool shown = max > 0;
            foreach (var g in new Graphic[] { _estusPlate, _estusLabel, _estusDivider, _estus })
                if (g != null) g.gameObject.SetActive(shown);
            if (!shown)
            {
                if (_estusKey != null) _estusKey.gameObject.SetActive(false);
                return;
            }
            // 「×4 / 4」：× と上限は小さく控えめな色、残数は大きく芯の色（琥珀の淡色）。Cinzel に × が無ければ x で代用。
            var cin = UiStyle.Cinzel;
            string mul = cin != null && !cin.HasCharacter('×') ? "x" : "×";
            string sub = UiTheme.Hex(UiStyle.TextSub);
            string main = UiTheme.Hex(charges > 0 ? UiStyle.AmberCore : UiStyle.SilverDim);
            _estus.text = $"<size=18><color={sub}>{mul}</color></size> <size=34><color={main}>{charges}</color></size><size=18><color=#6F7F8E> / {max}</color></size>";
            if (_estusKey != null) _estusKey.gameObject.SetActive(_estus.gameObject.activeSelf);
            if (_estusLabel != null) _estusLabel.color = charges > 0 ? Color.white : new Color(0.55f, 0.55f, 0.6f, 0.85f);
        }

        /// <summary>暗転の濃さ。呼び出し側は直線の進み(0..1)を渡し、ここでイーズを掛けて濃さにする（全場面で曲線をそろえる＝FadeCurve）。</summary>
        public void SetFade(float alpha)
        {
            float eased = TinkerTinker.Transitions.FadeCurve.Ease(alpha);
            if (_fade != null) _fade.color = new Color(0f, 0f, 0f, eased);
            if (_fadeTip != null && _fadeTip.gameObject.activeSelf)
                _fadeTip.color = new Color(0.95f, 0.88f, 0.72f, eased);
        }

        public void SetFadeTip(string text)
        {
            if (_fadeTip == null) return;
            bool show = !string.IsNullOrEmpty(text);
            _fadeTip.gameObject.SetActive(show);
            if (show) _fadeTip.text = text;
        }

        public void ShowResult(string title, string body, string hint)
        {
            if (_resultRoot == null) return;
            _resultRoot.SetActive(true);
            _resultGroup.alpha = 1f;
            _resultTitle.text = title;
            _resultBody.text = body;
            _resultHint.Set(hint);
            SetPrompt(null);
        }

        public void SetResultAlpha(float alpha)
        {
            if (_resultRoot == null) return;
            _resultGroup.alpha = Mathf.Clamp01(alpha);
            if (alpha <= 0f) _resultRoot.SetActive(false);
        }

        public void ShowBossTitle(string name, string epithet, string line, bool final)
        {
            if (_titleRoot == null || string.IsNullOrEmpty(name)) return;
            // 最後のボス＝白金（遺跡の番人の格）、中ボス＝深紅（武将の光の色と揃える）。
            _titleColor = final ? new Color(1f, 0.9f, 0.62f) : new Color(1f, 0.42f, 0.4f);
            _titleName.text = name;
            _titleEpithet.text = epithet ?? "";
            // 名乗りの台詞は名前の下には出さず、共通の台詞の欄（上）へ。名前が出て 0.7 秒後に。
            _titleQuote.text = "";
            if (!string.IsNullOrEmpty(line)) ShowEnemyLine(name, line, TitleSeconds + 1.2f, 0.7f);
            _titleTimer = TitleSeconds;
            _titleDuration = _titleTimer;
            _titleRoot.gameObject.SetActive(true);
            UpdateTitle();
        }

        /// <summary>
        /// 名乗りのアニメ（実時間）：0.5 秒かけて名前が少し大きい所から縮みながら現れ、線が中央から左右へ伸びる。
        /// 最後の 0.9 秒で全体が消える。
        /// </summary>
        void UpdateTitle()
        {
            float t = _titleDuration - _titleTimer;               // 出てからの秒数
            float appear = Mathf.Clamp01(t / 0.5f);
            float ease = 1f - (1f - appear) * (1f - appear);      // 出だしが速く、終わりがゆっくり（ease-out）
            float alpha = appear * Mathf.Clamp01(_titleTimer / 0.9f);

            _titleName.color = new Color(_titleColor.r, _titleColor.g, _titleColor.b, alpha);
            _titleName.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, ease);
            // 肩書きは名前より 0.2 秒遅れて、少し暗く。
            float epithetAlpha = Mathf.Clamp01((t - 0.2f) / 0.5f) * Mathf.Clamp01(_titleTimer / 0.9f);
            _titleEpithet.color = new Color(UiTheme.Dim.r, UiTheme.Dim.g, UiTheme.Dim.b, epithetAlpha);
            // 線：中央から左右へ伸びる（横の拡大率 0 → 1）。
            _titleLine.color = new Color(_titleColor.r, _titleColor.g, _titleColor.b, alpha * 0.8f);
            _titleLine.rectTransform.localScale = new Vector3(Mathf.Lerp(0f, 1f, Mathf.Clamp01(t / 0.8f)), 1f, 1f);
            // 台詞は名前より 0.7 秒遅れて、白く。
            float quoteAlpha = Mathf.Clamp01((t - 0.7f) / 0.5f) * Mathf.Clamp01(_titleTimer / 0.9f);
            _titleQuote.color = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, quoteAlpha);
        }

        // ---------------------------------------------------------------- 上下の黒い帯（2026-10-28）

        /// <summary>帯の太さ（画面の高さに対する割合）と、出入りの秒数（実時間）。</summary>
        const float LetterboxHeight = 0.1f, LetterboxInSeconds = 0.5f, LetterboxOutSeconds = 0.7f;
        RectTransform _barTop, _barBottom;
        float _letterbox;      // 今の出具合 0..1
        float _letterboxHold;  // あと何秒出しておくか（実時間）

        public void ShowLetterbox(float seconds) => _letterboxHold = Mathf.Max(0f, seconds);

        static RectTransform MakeBar(Transform root, string name, bool top)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = go.GetComponent<RectTransform>();
            float y = top ? 1f : 0f;
            rt.anchorMin = new Vector2(0f, y);
            rt.anchorMax = new Vector2(1f, y);
            rt.pivot = new Vector2(0.5f, y);
            rt.sizeDelta = new Vector2(0f, 0f);
            var img = go.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            return rt;
        }

        void UpdateLetterbox(float dt)
        {
            if (_barTop == null) return;
            if (_letterboxHold > 0f) _letterboxHold -= dt;
            float want = _letterboxHold > 0f ? 1f : 0f;
            float speed = want > _letterbox ? 1f / LetterboxInSeconds : 1f / LetterboxOutSeconds;
            float next = Mathf.MoveTowards(_letterbox, want, speed * dt);
            if (Mathf.Approximately(next, _letterbox) && next <= 0f) return;
            _letterbox = next;
            // 参照解像度 1080 の高さに対する割合。出入りは SmoothStep でなめらかに。
            float h = 1080f * LetterboxHeight * Mathf.SmoothStep(0f, 1f, _letterbox);
            _barTop.sizeDelta = new Vector2(0f, h);
            _barBottom.sizeDelta = new Vector2(0f, h);
        }

        // ---------------------------------------------------------------- 台詞の欄（操作を止めない）

        // 2026-12-05 作り直し（試遊「台詞の欄がチープ」「後ろが透けてなくていい」「もっと大きく」「台詞は順番待ち」）：
        //  ・知らせと同じ石板（notice_plate・不透明）＋上端の紋章。後ろの透けた黒い帯はやめた。
        //  ・文字を大きく（話し手 26／台詞 34）、幅も最大 1160px に。物語を語る大事な場所なので、知らせより読みやすく。
        //  ・台詞は順番待ち（前の台詞を読み終えてから次）。目覚めの語りかけだけは「次へ」で今の行を置き換える（ReplaceWhisper）。
        RectTransform _whisperRoot;
        CanvasGroup _whisperGroup;
        Image _whisperPlate, _whisperCrest, _whisperCrestStar;
        Text _whisperSpeaker;
        Text _whisperLine;
        float _whisperDelay;
        float _whisperTimer;
        float _whisperDuration;
        const float WhisperFadeIn = 0.35f;
        const float WhisperFadeOut = 0.6f;
        const int MaxQueuedLines = 6;

        struct QueuedLine { public string Speaker, Line; public float Seconds, Delay; public Color SpeakerColor; }
        readonly System.Collections.Generic.Queue<QueuedLine> _lineQueue = new();

        void BuildWhisper(Transform root)
        {
            // 上中央：方角の帯（y=-48〜-100）の下。左上の HP・右上の目標と重ならない幅に収める。
            var go = new GameObject("Whisper", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(root, false);
            _whisperRoot = (RectTransform)go.transform;
            _whisperRoot.anchorMin = _whisperRoot.anchorMax = new Vector2(0.5f, 1f);
            _whisperRoot.pivot = new Vector2(0.5f, 1f);
            _whisperRoot.anchoredPosition = new Vector2(0f, -128f);
            _whisperRoot.sizeDelta = new Vector2(900f, 140f);
            _whisperGroup = go.GetComponent<CanvasGroup>();
            _whisperGroup.alpha = 0f;
            _whisperGroup.blocksRaycasts = false;

            // 石板（知らせと同じ notice_plate、9 分割で伸ばす）。枠いっぱいに広げる。
            _whisperPlate = UiTheme.NewImage(_whisperRoot, "Plate", UiStyle.Sprite("notice_plate"), Color.white);
            _whisperPlate.type = Image.Type.Sliced;
            _whisperPlate.pixelsPerUnitMultiplier = 1.4f;
            Stretch(_whisperPlate.rectTransform);

            // 上端にまたがる紋章（輪＋四芒星）。灯火の声の時は琥珀、敵の時は深紅に（話し手の色に合わせる）。
            _whisperCrest = UiTheme.NewImage(_whisperRoot, "Crest", UiStyle.Sprite("crest_ring"), Color.white);
            _whisperCrestStar = UiTheme.NewImage(_whisperRoot, "CrestStar", UiStyle.Sprite("star4"), UiStyle.AmberCore);
            foreach (var img in new[] { _whisperCrest, _whisperCrestStar })
            {
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.rectTransform.anchoredPosition = Vector2.zero;
            }
            _whisperCrest.rectTransform.sizeDelta = new Vector2(40f, 40f);
            _whisperCrestStar.rectTransform.sizeDelta = new Vector2(24f, 24f);

            _whisperSpeaker = MakeText(_whisperRoot, "Speaker", new Vector2(0.5f, 1f), new Vector2(0f, -WhisperSpeakerY), new Vector2(1200f, 34f), 26, TextAnchor.MiddleCenter);
            _whisperSpeaker.font = UiTheme.Serif;
            _whisperSpeaker.color = UiStyle.AmberCore;

            _whisperLine = MakeText(_whisperRoot, "Line", new Vector2(0.5f, 1f), new Vector2(0f, -WhisperLineTop), new Vector2(1200f, 48f), 34, TextAnchor.UpperCenter);
            _whisperLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            _whisperLine.font = UiTheme.Serif;
            _whisperLine.color = UiStyle.TextMain;
            _whisperLine.lineSpacing = 1.25f;
            _whisperLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            _whisperLine.verticalOverflow = VerticalWrapMode.Overflow;

            go.SetActive(false);
        }

        const float WhisperMaxWidth = 1160f; // 左上の HP・気力（x≦330）と右上の目標（x≧1550）に掛からない幅
        const float WhisperMinWidth = 640f;
        const float WhisperPadX = 120f;
        const float WhisperSpeakerY = 44f;   // 話し手の名前の中心（板の上端から）
        const float WhisperLineTop = 70f;    // 台詞の上端（板の上端から）
        const float WhisperBottomPad = 30f;

        /// <summary>台詞の文字量に合わせて板の幅と高さを決める（1 行でも 2 行でも板からはみ出さない）。</summary>
        void LayoutWhisper()
        {
            float maxTextW = WhisperMaxWidth - WhisperPadX;
            // 1 行に並べた時の幅を測り、何行になるかを決めてから行の長さをそろえる
            // （そのまま折り返すと「…届きませ／ん。」のように最後の 1〜2 文字だけ次の行に落ちる）。
            _whisperLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            float oneLineW = _whisperLine.preferredWidth;
            _whisperLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            int lines = Mathf.Max(1, Mathf.CeilToInt(oneLineW / maxTextW));
            float balancedW = lines == 1 ? oneLineW + 4f : Mathf.Min(maxTextW, oneLineW / lines + _whisperLine.fontSize * 1.5f);
            float prefW = Mathf.Max(balancedW, _whisperSpeaker.preferredWidth);
            float panelW = Mathf.Clamp(prefW + WhisperPadX, WhisperMinWidth, WhisperMaxWidth);
            float textW = Mathf.Min(panelW - WhisperPadX, lines == 1 ? maxTextW : balancedW);
            _whisperLine.rectTransform.sizeDelta = new Vector2(textW, 48f);
            float textH = Mathf.Max(46f, _whisperLine.preferredHeight);
            _whisperLine.rectTransform.sizeDelta = new Vector2(textW, textH);
            _whisperLine.rectTransform.anchoredPosition = new Vector2(0f, -WhisperLineTop);
            _whisperRoot.sizeDelta = new Vector2(panelW, WhisperLineTop + textH + WhisperBottomPad);
        }

        public void ShowWhisper(string speaker, string line, float seconds = 5.2f, float delay = 0f)
            => QueueLine(speaker, line, seconds, delay, UiStyle.AmberCore);

        public void ShowEnemyLine(string speaker, string line, float seconds = 4.5f, float delay = 0f)
            => QueueLine(speaker, line, seconds, delay, EnemySpeakerColor);

        /// <summary>目覚めの語りかけの「次の行」：今の行をすぐ置き換える（順番待ちの台詞はその後に流れる）。</summary>
        public void ReplaceWhisper(string speaker, string line, float seconds)
        {
            if (_whisperRoot == null || string.IsNullOrEmpty(line)) return;
            StartLine(new QueuedLine { Speaker = speaker, Line = line, Seconds = seconds, Delay = 0f, SpeakerColor = UiStyle.AmberCore }, keepAlpha: true);
        }

        /// <summary>敵の話し手の色＝中ボスの名乗りの深紅と同じ（灯火の声の琥珀と見分ける）。</summary>
        static readonly Color EnemySpeakerColor = new Color(1f, 0.42f, 0.4f);

        public void HideWhisper()
        {
            if (_whisperRoot == null || _whisperTimer <= 0f) return;
            if (_whisperDelay > 0f) { _whisperTimer = 0f; _whisperDelay = 0f; _whisperRoot.gameObject.SetActive(false); return; }
            // 残りをフェードアウトの長さに縮める＝その場から消えていく（次の待ちがあれば、その後に出る）。
            _whisperTimer = Mathf.Min(_whisperTimer, WhisperFadeOut);
        }

        /// <summary>
        /// 台詞を出す。今出ている（または出る前の待ちの）台詞があれば順番待ちへ（2026-12-05「セリフは順番待ちにする」）。
        /// 待ちが溜まりすぎたら古いものから捨てる（同じ台詞が連続で積まれた時も 1 つにまとめる）。
        /// </summary>
        void QueueLine(string speaker, string line, float seconds, float delay, Color speakerColor)
        {
            if (_whisperRoot == null || string.IsNullOrEmpty(line)) return;
            var q = new QueuedLine { Speaker = speaker, Line = line, Seconds = seconds, Delay = delay, SpeakerColor = speakerColor };
            if (_whisperTimer > 0f)
            {
                if (_whisperLine.text == line) return;
                foreach (var w in _lineQueue) if (w.Line == line) return;
                if (_lineQueue.Count >= MaxQueuedLines) _lineQueue.Dequeue();
                _lineQueue.Enqueue(q);
                return;
            }
            StartLine(q, keepAlpha: false);
        }

        void StartLine(QueuedLine q, bool keepAlpha)
        {
            _whisperSpeaker.color = q.SpeakerColor;
            _whisperCrestStar.color = q.SpeakerColor;
            _whisperSpeaker.text = string.IsNullOrEmpty(q.Speaker) ? "" : Spread(q.Speaker);
            _whisperLine.text = q.Line;
            LayoutWhisper();
            _whisperDuration = Mathf.Max(2f, q.Seconds);
            _whisperTimer = _whisperDuration;
            _whisperDelay = Mathf.Max(0f, q.Delay);
            // 置き換え（語りかけの次の行）は板を出したまま中身だけ替える＝ちらつかない。
            bool show = _whisperDelay <= 0f;
            if (!(keepAlpha && show && _whisperRoot.gameObject.activeSelf)) _whisperGroup.alpha = 0f;
            else _whisperDuration = _whisperTimer + WhisperFadeIn; // 出だしのフェードを飛ばす
            _whisperRoot.gameObject.SetActive(show);
        }

        void UpdateWhisper(float dt)
        {
            if (_whisperRoot == null) return;
            if (_whisperTimer <= 0f)
            {
                if (_lineQueue.Count > 0) StartLine(_lineQueue.Dequeue(), keepAlpha: false);
                return;
            }
            if (_whisperDelay > 0f)
            {
                _whisperDelay -= dt;
                if (_whisperDelay > 0f) return;
                _whisperDelay = 0f;
                _whisperRoot.gameObject.SetActive(true);
            }
            _whisperTimer -= dt;
            if (_whisperTimer <= 0f)
            {
                _whisperTimer = 0f;
                _whisperGroup.alpha = 0f;
                _whisperRoot.gameObject.SetActive(false);
                if (_lineQueue.Count > 0) StartLine(_lineQueue.Dequeue(), keepAlpha: false);
                return;
            }
            float elapsed = _whisperDuration - _whisperTimer;
            float fadeIn = Mathf.Clamp01(elapsed / WhisperFadeIn);
            float fadeOut = Mathf.Clamp01(_whisperTimer / WhisperFadeOut);
            _whisperGroup.alpha = fadeIn * fadeOut;
        }

        void Update()
        {
            UpdateLetterbox(Time.unscaledDeltaTime);
            UpdateWhisper(Time.unscaledDeltaTime);
            if (_titleTimer > 0f)
            {
                _titleTimer -= Time.unscaledDeltaTime;
                UpdateTitle();
                if (_titleTimer <= 0f) _titleRoot.gameObject.SetActive(false);
            }
            if (_notice == null || _noticeTimer <= 0f) return;
            _noticeTimer -= Time.unscaledDeltaTime;
            // 出だし 0.3 秒で現れ、最後の 0.6 秒で消える。
            float t = _noticeDuration - _noticeTimer;
            float a = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01(_noticeTimer / 0.6f);
            _noticeGroup.alpha = a;
            if (_noticeTimer <= 0f)
            {
                _notice.text = "";
                if (_noticeQueue.Count == 0) _noticeRoot.gameObject.SetActive(false);
                if (_noticeQueue.Count > 0)
                {
                    var next = _noticeQueue.Dequeue();
                    StartNotice(next.text, next.color);
                }
            }
        }
    }
}

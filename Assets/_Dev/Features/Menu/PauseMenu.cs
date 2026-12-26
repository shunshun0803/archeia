using TinkerTinker.CombatHud;
using TinkerTinker.UiKit;
using System;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Menu
{
    /// <summary>ポーズ中か（純粋 C#・Scoped）。ポーズ中はゲームの入力が止まる（PlayerView.SetGameplayInput）。</summary>
    public sealed class PauseModel : IDisposable
    {
        readonly ReactiveProperty<bool> _isPaused = new(false);
        public ReadOnlyReactiveProperty<bool> IsPaused => _isPaused;
        public void Set(bool paused) => _isPaused.Value = paused;

        public void Dispose()
        {
            _isPaused.Dispose();
        }
    }

    /// <summary>ポーズメニューで選ばれたこと。</summary>
    public enum PauseCommand
    {
        Resume,
        ToTitle,
    }

    public interface IPauseMenuView
    {
        Observable<PauseCommand> Commands { get; }
        Observable<MenuFeedback> Feedback { get; }
        Observable<(SettingKind kind, float value)> SettingChanged { get; }
        bool IsOpen { get; }
        /// <summary>設定ページの輪郭線ボタンへ今の状態を反映する（Show の前に呼ぶ）。</summary>
        void SetOutline(bool on);
        /// <param name="status">今の祝福のレベルと選べる回数の 1 行（祝福を使わない場面は空）。最初のページの題の下に出す。</param>
        void Show(float master, float bgm, float sfx, float vibration, string status);
        /// <summary>「受けた祝福」のページの中身（見出しのリッチテキスト＋系統ごとにまとめた一覧）。開く前に Presenter が入れる。</summary>
        void SetBlessings(string headerRichText, System.Collections.Generic.IReadOnlyList<TinkerTinker.Perks.BlessingGroup> groups);
        void Hide();
    }

    /// <summary>
    /// ポーズメニューの見た目（シーンの `PauseMenu` に付ける。Awake で自前の Canvas を組む）。
    /// ページ＝メニュー（再開・操作説明・設定・タイトルへ戻る）／操作説明／設定／タイトルへ戻る確認。
    /// 暗幕の上に「一時停止」と灯守の小さな題。最初のページで戻る（Esc・Start・○/B）と再開。
    /// </summary>
    public sealed class PauseMenuView : MenuViewBase, IPauseMenuView
    {
        readonly Subject<PauseCommand> _commands = new();
        RectTransform _main;
        Text _statusText;
        Text _perksHeader;
        RectTransform _perksList; // 系統ごとの一覧（選ぶ画面の一覧パネルと同じ BlessingPanelUi で組む）

        public Observable<PauseCommand> Commands => _commands;

        void Awake()
        {
            BuildRoot("PauseMenuCanvas", 200, new Color(0.031f, 0.043f, 0.067f, 0.88f));

            _main = AddPage("Main");
            // mock_F3_pause：上下の神殿石梁＋中央の縦石柱 1 本で左右 2 ペインに静かに分ける。
            BuildBeam(_main, "TopBeam", 382f, 1620f, UiStyle.SilverDim);
            BuildBeam(_main, "BottomBeam", -372f, 1620f, UiStyle.SilverDim);

            // 左上ヘッダー（灯火＋一時停止＋PAUSE）
            var star = UiTheme.NewImage(_main, "TitleFlame", UiStyle.Sprite("star4"), UiStyle.Amber);
            UiTheme.PlaceTopLeft(star.rectTransform, 144f, 108f, 24f, 24f);
            MenuUi.MakeText(_main, "一時停止", new Vector2(-680f, 418f), new Vector2(260f, 52f), 36, TextAnchor.MiddleLeft, UiStyle.TextMain);
            var pauseSub = MenuUi.MakeText(_main, UiStyle.Track("PAUSE", UiTheme.Display), new Vector2(-470f, 415f), new Vector2(200f, 32f), 15, TextAnchor.MiddleLeft, UiStyle.TextSub);
            pauseSub.font = UiTheme.Display;

            // 中央の縦石柱（左メニュー x=150..530 と右ペイン x=620..1760 を分ける）
            var pillar = UiTheme.NewImage(_main, "CenterPillar", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(pillar.rectTransform, 556f, 158f, 1.4f, 754f);
            var pillarKey = UiTheme.NewImage(_main, "PillarKeystone", UiStyle.Sprite("star4"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(pillarKey.rectTransform, 546f, 148f, 20f, 20f);

            // 右ペイン：開いた瞬間から「灯の儀と、聖骸の葬り」と現在の祝福状況を表示（箱なし・余白で魅せる）
            MenuUi.MakeText(_main, "灯の儀と、聖骸の葬り", new Vector2(180f, 290f), new Vector2(960f, 56f), 34, TextAnchor.MiddleLeft, UiStyle.TextMain);
            var rightSub = MenuUi.MakeText(_main, UiStyle.Track("THE EMBER RITE  &  OLD RELICS", UiTheme.Display, 2),
                new Vector2(180f, 248f), new Vector2(960f, 30f), 14, TextAnchor.MiddleLeft, UiStyle.Pale);
            rightSub.font = UiTheme.Display;
            var rightRule = UiTheme.NewImage(_main, "RightRule", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(rightRule.rectTransform, 632f, 314f, 1110f, 1.2f);
            var rightStar = UiTheme.NewImage(_main, "RightStar", UiStyle.Sprite("star4"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(rightStar.rectTransform, 1177f, 304f, 20f, 20f);

            // 現在の祝福レベルと選べる回数（右ペイン上部）
            _statusText = MenuUi.MakeText(_main, "", new Vector2(180f, 182f), new Vector2(1060f, 40f), 22, TextAnchor.MiddleLeft, UiStyle.Pale);
            _statusText.supportRichText = true;

            // 世界観の本文（7行・右ペイン）
            const string lore =
                "空の都アルケイアは死を拒み、胸の「人の火」を捨てて、消えない<color=#EFA5AD>不滅の火</color>を入れた。\n" +
                "燃え尽きられない火は千年で澱んで<color=#EFA5AD>緋の澱</color>となり、死ねない民は心を失って遺兵となった。\n" +
                "捨てられた人の火の最後のひと欠片「熾火」を継ぐ<color=#FADDA6>灯守（ひもり）</color>だけが、彼らに終わりを授けられる。\n\n" +
                "エリアの遺兵を斬り払えば、そこを覆う緋の澱は引いていく。各地の「使徒」の先には、\n" +
                "王の命令に縛られたまま狂った<color=#EFA5AD>「聖骸」</color>が楔を守っている。\n" +
                "聖骸の体勢を崩し切った瞬間、終の秘跡<color=#FADDA6>「ラストライツ」</color>で灰へ還し葬れ。\n\n" +
                "<color=#8A9AA8>――永遠は澱み、灰のみが清い。灯火台に身を寄せ、火種を絶やさず歩み続けよ。</color>";
            var loreText = MenuUi.MakeText(_main, lore, new Vector2(180f, -80f), new Vector2(1080f, 440f), 22, TextAnchor.UpperLeft, UiStyle.TextMain);
            loreText.supportRichText = true;
            loreText.lineSpacing = 1.38f;

            var controls = BuildControlsPage();
            var guide = BuildGuidePage();
            var perks = BuildPerksPage();
            var settings = BuildSettingsPage();

            var confirm = AddPage("ConfirmTitle");
            BuildBeam(confirm, "ConfirmBeam", 220f, 900f, UiStyle.SilverDim);
            MenuUi.MakeText(confirm, "タイトルへ戻りますか？", new Vector2(0f, 150f), new Vector2(1200f, 84f), 48, TextAnchor.MiddleCenter, UiStyle.TextMain);
            MenuUi.MakeText(confirm, "宝箱・近道・祓った地方は保存されています。\n続きは今の地方の始まりから。", new Vector2(0f, 44f),
                            new Vector2(1200f, 110f), 26, TextAnchor.MiddleCenter, UiStyle.TextSub);
            var no = Button(confirm, "いいえ", new Vector2(0f, -90f), () => Back());
            Button(confirm, "タイトルへ", new Vector2(0f, -190f), () => _commands.OnNext(PauseCommand.ToTitle));
            SetFirstSelect(confirm, no);

            // 左ペイン：メニュー項目 6 つ（x = -610、幅 360）
            const float lx = -610f;
            var resume = Button(_main, "再開", new Vector2(lx, 240f), () => _commands.OnNext(PauseCommand.Resume), 360f);
            Button(_main, "受けた祝福", new Vector2(lx, 150f), () => PushPage(perks), 360f);
            Button(_main, "手引き", new Vector2(lx, 60f), () => PushPage(guide), 360f);
            Button(_main, "操作説明", new Vector2(lx, -30f), () => PushPage(controls), 360f);
            Button(_main, "設定", new Vector2(lx, -120f), () => PushPage(settings), 360f);
            Button(_main, "タイトルへ戻る", new Vector2(lx, -270f), () => PushPage(confirm), 360f);
            SetFirstSelect(_main, resume);

            Root.gameObject.SetActive(false);
        }

        /// <summary>神殿の石梁（細い水平線＋両端の槍先フィニアル）。</summary>
        static void BuildBeam(RectTransform parent, string name, float y, float width, Color lineColor)
        {
            var line = UiTheme.NewImage(parent, name, null, lineColor);
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(width, 1.5f);
            line.rectTransform.anchoredPosition = new Vector2(0f, y);
            var tipL = UiTheme.NewImage(parent, name + "L", UiStyle.Sprite("rule_tip"), UiStyle.Silver);
            tipL.rectTransform.anchorMin = tipL.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tipL.rectTransform.sizeDelta = new Vector2(18f, 10f);
            tipL.rectTransform.anchoredPosition = new Vector2(-width * 0.5f - 8f, y);
            tipL.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var tipR = UiTheme.NewImage(parent, name + "R", UiStyle.Sprite("rule_tip"), UiStyle.Silver);
            tipR.rectTransform.anchorMin = tipR.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tipR.rectTransform.sizeDelta = new Vector2(18f, 10f);
            tipR.rectTransform.anchoredPosition = new Vector2(width * 0.5f + 8f, y);
        }

        /// <summary>
        /// 手引き：灯の儀・祝福・回復薬・灯火台・宝箱・言伝の説明（文言は MenuTexts.Guide）。
        /// </summary>
        RectTransform BuildGuidePage()
        {
            var page = AddPage("Guide");
            MenuUi.MakeText(page, "手引き", new Vector2(0f, 412f), new Vector2(900f, 80f), 52, TextAnchor.MiddleCenter, UiStyle.TextMain);
            BuildBeam(page, "GuideBeam", 360f, 1460f, UiStyle.SilverDim);
            var star = UiTheme.NewImage(page, "GuideStar", UiStyle.Sprite("star4"), UiStyle.Pale);
            star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            star.rectTransform.sizeDelta = new Vector2(20f, 20f);
            star.rectTransform.anchoredPosition = new Vector2(0f, 360f);

            var body = MenuUi.MakeText(page, MenuTexts.Guide, new Vector2(0f, -18f), new Vector2(1460f, 690f), 23, TextAnchor.UpperLeft, UiStyle.TextMain);
            body.supportRichText = true;
            body.lineSpacing = 1.02f;
            var back = Button(page, "戻る", new Vector2(0f, -445f), () => Back(), 360f);
            SetFirstSelect(page, back);
            return page;
        }

        /// <summary>受けた祝福のページ：この章で選んだ祝福を系統ごとにまとめて並べる（中身は SetBlessings で入れる）。</summary>
        RectTransform BuildPerksPage()
        {
            var page = AddPage("Perks");
            MenuUi.MakeText(page, "受けた祝福", new Vector2(0f, 440f), new Vector2(900f, 80f), 52, TextAnchor.MiddleCenter, UiStyle.TextMain);
            BuildBeam(page, "PerksBeam", 392f, 1460f, UiStyle.SilverDim);
            _perksHeader = MenuUi.MakeText(page, "", new Vector2(0f, 355f), new Vector2(1560f, 40f), 25, TextAnchor.MiddleCenter, UiStyle.TextSub);
            _perksHeader.supportRichText = true;
            _perksList = UiTheme.NewRect(page, "BlessingList");
            UiTheme.PlaceTopLeft(_perksList, 160f, 212f, 1600f, 690f);
            var back = Button(page, "戻る", new Vector2(0f, -470f), () => Back(), 360f);
            SetFirstSelect(page, back);
            return page;
        }

        public void SetBlessings(string headerRichText, System.Collections.Generic.IReadOnlyList<TinkerTinker.Perks.BlessingGroup> groups)
        {
            if (_perksHeader != null) _perksHeader.text = headerRichText;
            if (_perksList != null) TinkerTinker.Perks.BlessingPanelUi.Build(_perksList, groups, 1600f, 700f, 52f, 20, showDescription: true);
        }

        public void Show(float master, float bgm, float sfx, float vibration, string status)
        {
            SetSettingValues(master, bgm, sfx, vibration);
            if (_statusText != null) _statusText.text = status;
            Open(_main);
        }

        public void Hide() => Close();

        protected override void OnBackAtRoot() => _commands.OnNext(PauseCommand.Resume);

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _commands.Dispose();
        }
    }
}

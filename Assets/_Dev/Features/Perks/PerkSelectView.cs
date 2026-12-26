using System.Collections;
using System.Collections.Generic;
using R3;
using TinkerTinker.CombatHud;
using TinkerTinker.Menu;
using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TinkerTinker.Perks
{
    /// <summary>選ぶ画面の 1 枚分の表示内容（View は強化のルールを知らない）。</summary>
    public readonly struct PerkCardData
    {
        public readonly PerkFamily Family;
        public readonly string Name;
        public readonly int NewLevel;
        public readonly bool IsUpgrade;   // すでに持っている強化の段階を上げる
        public readonly bool IsSpecial;
        public readonly string Text;
        public readonly string Synergy;   // 組み合わさる強化の名前（無ければ空）
        public readonly bool IsGold;      // 金の祝福（金の縁・遅れて光の筋とともに出る）
        public PerkCardData(PerkFamily family, string name, int newLevel, bool isUpgrade, bool isSpecial, string text, string synergy, bool isGold = false)
        {
            Family = family; Name = name; NewLevel = newLevel; IsUpgrade = isUpgrade; IsSpecial = isSpecial; Text = text; Synergy = synergy; IsGold = isGold;
        }
    }

    /// <summary>選ぶ画面の内容全体。</summary>
    public sealed class PerkSelectData
    {
        public int Level;
        public int RemainingAfter;      // この後あと何回選べるか
        public int Rerolls;
        public PerkCardData[] Cards = System.Array.Empty<PerkCardData>();
        public (PerkFamily family, string name, int level)[] Owned = System.Array.Empty<(PerkFamily, string, int)>();
        /// <summary>受けた祝福を系統ごとにまとめたもの（下のチップと一覧パネルが使う）。</summary>
        public BlessingGroup[] Groups = System.Array.Empty<BlessingGroup>();
    }

    public interface IPerkSelectView
    {
        bool IsOpen { get; }
        /// <summary>カードを選んで決定した（左から 0 番）。</summary>
        Observable<int> Chosen { get; }
        Observable<Unit> RerollRequested { get; }
        /// <summary>選ばずに閉じた（Esc・○）。強化は選べる回数のまま残る。</summary>
        Observable<Unit> CancelRequested { get; }
        Observable<MenuFeedback> Feedback { get; }
        void Show(PerkSelectData data);
        /// <summary>選び直した後など、今出ている内容を差し替える（開いたまま）。</summary>
        void Refresh(PerkSelectData data);
        void Hide();
    }

    /// <summary>
    /// 祝福を選ぶ画面（mock_Perk.html をコードで組む。シーンには置かず PlayerControllerScope が実行時に GameObject を作る）。
    ///
    /// 【見た目】暗くぼかした背景（開く瞬間の画面を縮小して引き伸ばす＝ぼかし）に、3 枚のカードを横に並べる。選択中のカードは系統の色の枠と光、
    /// 少し浮く。見出し（Level Up / Lv n / 祝福を選ぶ）、操作の案内、下に受けた祝福の系統ごとのチップ（□ / Q で全カードの一覧パネル）。
    /// 【操作】時間は止まっている（PerkPresenter が timeScale 0）ので、時間は実時間（unscaledDeltaTime）で見る。入力は入力デバイスを直接読む
    ///   （ゲームの入力は PerkPresenter が止めている）：← → / 十字キー / 左スティックで選ぶ、Enter / Space / ✕ で決定、R / △ で選び直し、Esc / ○ で閉じる。
    ///   マウスはカードに乗せて選び、押して決定。開いた直後 0.3 秒は決定を受けない（開いたボタンがそのまま決定にならないように）。
    /// </summary>
    public sealed class PerkSelectView : MonoBehaviour, IPerkSelectView
    {
        readonly Subject<int> _chosen = new();
        readonly Subject<Unit> _reroll = new();
        readonly Subject<Unit> _cancel = new();
        readonly Subject<MenuFeedback> _feedback = new();

        sealed class CardUi
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Glow, Bg, Frame, TopLine, GlyphImage, Rule, TagFrame, SelectStar, TopFace, Shine;
            public bool Gold;
            public float GoldAge;    // 金のカードが並び始めてからの実時間（遅れて出る・光の筋）
            public Text Cat, Name, Level, Body, Flavor, Syn, Tag;
            public float Lift;       // 選択中に浮く量（0..14、なめらかに追う）
            public float BaseY;
            public PerkFamily Family;
            public bool Visible;
        }

        RectTransform _root;
        CanvasGroup _rootGroup;
        RawImage _blur;
        Image _scrim;
        Text _levelLabel, _levelNumber, _levelTitle, _remaining;
        RectTransform _headerRow;
        readonly CardUi[] _cards = new CardUi[3];
        Text _rerollText;
        Text _ownedLabel;
        RectTransform _ownedRow;
        // 一覧パネル（受けた祝福を系統ごとに全部並べる。□ / Q で開閉）
        RectTransform _panel;
        RectTransform _panelBody;
        bool _panelOpen;
        RenderTexture _blurTexture;
        int _selected;
        float _openedAt;
        float _stickCooldown;
        float _fade;           // 0..1（開く時のフェード）
        bool _open;
        int _cardCount;
        PerkSelectData _data;
        Coroutine _capture;

        const float CardW = 420f, CardH = 510f, CardGap = 56f, CardTop = 300f, LiftMax = 14f;

        public bool IsOpen => _open;
        public Observable<int> Chosen => _chosen;
        public Observable<Unit> RerollRequested => _reroll;
        public Observable<Unit> CancelRequested => _cancel;
        public Observable<MenuFeedback> Feedback => _feedback;

        void Awake()
        {
            MenuUi.EnsureEventSystem();
            var canvas = MenuUi.MakeCanvas(transform, "PerkSelectCanvas", 150); // HUD より上、一時停止メニュー（200）より下
            _rootGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            _root = MenuUi.MakePanel(canvas.transform, "Root", new Color(0f, 0f, 0f, 0.001f));
            _root.GetComponent<Image>().raycastTarget = true; // 後ろのゲームの UI を押させない

            // 背景：開く瞬間の画面をぼかして暗くする（ぼかしが取れるまでは暗い板だけ）。
            var blurGo = new GameObject("Blur", typeof(RectTransform), typeof(RawImage));
            blurGo.transform.SetParent(_root, false);
            var brt = (RectTransform)blurGo.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
            _blur = blurGo.GetComponent<RawImage>();
            _blur.color = new Color(0.45f, 0.45f, 0.45f, 1f); // モックの brightness(.45)
            _blur.raycastTarget = false;
            _blur.enabled = false;
            _scrim = UiTheme.NewImage(_root, "Scrim", null, new Color(0.01f, 0.015f, 0.02f, 0.78f));
            var srt = _scrim.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;

            BuildHeader();
            for (int i = 0; i < _cards.Length; i++) _cards[i] = BuildCard(i);
            BuildControls();
            BuildOwned();
            BuildPanel();
            _root.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 組み立て

        void BuildHeader()
        {
            _levelLabel = UiTheme.NewText(_root, "LevelLabel", 15, UiStyle.TextSub, TextAnchor.UpperCenter, UiTheme.Display);
            UiTheme.PlaceTopLeft(_levelLabel.rectTransform, 0f, 82f, 1920f, 24f);
            _levelLabel.text = UiStyle.Track("CHOOSE A BLESSING", UiTheme.Display, 3);

            _headerRow = UiTheme.NewRect(_root, "HeaderRow");
            UiTheme.PlaceTopLeft(_headerRow, 0f, 110f, 1920f, 84f);
            _levelNumber = UiTheme.NewText(_headerRow, "LevelNumber", 54, UiStyle.AmberCore, TextAnchor.LowerLeft, UiTheme.Display);
            _levelTitle = UiTheme.NewText(_headerRow, "LevelTitle", 40, UiStyle.TextMain, TextAnchor.LowerLeft);
            _levelTitle.text = "祝福を選ぶ";

            // 見出し下の細い鈍銀の石梁（両端に槍先、中央に蒼白の楔）
            var left = UiTheme.NewImage(_root, "RuleL", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(left.rectTransform, 640f, 214f, 290f, 1.5f);
            var tipL = UiTheme.NewImage(_root, "RuleTipL", UiStyle.Sprite("rule_tip"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(tipL.rectTransform, 622f, 209f, 20f, 11f);
            tipL.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var right = UiTheme.NewImage(_root, "RuleR", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(right.rectTransform, 990f, 214f, 290f, 1.5f);
            var tipR = UiTheme.NewImage(_root, "RuleTipR", UiStyle.Sprite("rule_tip"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(tipR.rectTransform, 1278f, 209f, 20f, 11f);
            var star = UiTheme.NewImage(_root, "RuleStar", UiStyle.Sprite("star4"), UiStyle.Pale);
            UiTheme.PlaceTopLeft(star.rectTransform, 949f, 204f, 22f, 22f);

            _remaining = UiTheme.NewText(_root, "Remaining", 18, UiStyle.TextSub, TextAnchor.UpperCenter);
            UiTheme.PlaceTopLeft(_remaining.rectTransform, 0f, 236f, 1920f, 28f);
        }

        CardUi BuildCard(int index)
        {
            var ui = new CardUi();
            float x = (1920f - (3 * CardW + 2 * CardGap)) * 0.5f + index * (CardW + CardGap);
            ui.BaseY = CardTop;
            ui.Root = UiTheme.NewRect(_root, "Card" + index);
            UiTheme.PlaceTopLeft(ui.Root, x, CardTop, CardW, CardH);
            ui.Group = ui.Root.gameObject.AddComponent<CanvasGroup>();

            // F1・2階調トゥーン統一：ぼかしグローは使わない（参照だけ残して非表示）
            ui.Glow = UiTheme.NewImage(ui.Root, "Glow", null, Color.clear);
            ui.Glow.enabled = false;

            // 段落ち暗石プレート（9-Slice）
            var bg = UiTheme.NewImage(ui.Root, "Bg", UiStyle.Sprite("stone_plate"), Color.white);
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.4f;
            UiTheme.PlaceTopLeft(bg.rectTransform, 0f, 0f, CardW, CardH);
            ui.Bg = bg;

            // 上部の明面（2階調の面割り）
            var topFace = UiTheme.NewImage(ui.Root, "TopFace", null, new Color(UiStyle.StoneLight.r, UiStyle.StoneLight.g, UiStyle.StoneLight.b, 0.72f));
            UiTheme.PlaceTopLeft(topFace.rectTransform, 12f, 12f, CardW - 24f, 142f);
            ui.TopFace = topFace;

            // 金のカードの光の筋：カードの形で切り抜いた中を、斜めの光が左から右へ走る（金の時だけ出す）。
            var shineMask = UiTheme.NewRect(ui.Root, "ShineMask");
            UiTheme.PlaceTopLeft(shineMask, 0f, 0f, CardW, CardH);
            shineMask.gameObject.AddComponent<RectMask2D>();
            ui.Shine = UiTheme.NewImage(shineMask, "Shine", null, new Color(1f, 0.92f, 0.62f, 0f));
            ui.Shine.raycastTarget = false;
            UiTheme.PlaceTopLeft(ui.Shine.rectTransform, -120f, -120f, 70f, CardH + 240f);
            ui.Shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);

            // 選択中の細い琥珀外枠（非選択時は鈍銀）
            ui.Frame = UiTheme.NewImage(ui.Root, "Frame", UiSprites.Frame(), UiStyle.SilverDim);
            ui.Frame.type = Image.Type.Sliced;
            UiTheme.PlaceTopLeft(ui.Frame.rectTransform, -3f, -3f, CardW + 6f, CardH + 6f);

            // 系統色の縁の一部だけ（上辺中央の細い帯）
            ui.TopLine = UiTheme.NewImage(ui.Root, "TopLine", null, Color.white);
            UiTheme.PlaceTopLeft(ui.TopLine.rectTransform, (CardW - 180f) * 0.5f, 0f, 180f, 4f);

            // 選択中の下部灯星
            ui.SelectStar = UiTheme.NewImage(ui.Root, "SelectStar", UiStyle.Sprite("star4"), UiStyle.Amber);
            UiTheme.PlaceTopLeft(ui.SelectStar.rectTransform, (CardW - 22f) * 0.5f, CardH - 11f, 22f, 22f);

            // 段階・特殊攻撃札（段落ち小板）
            ui.TagFrame = UiTheme.NewImage(ui.Root, "TagFrame", UiStyle.Sprite("stone_plate"), Color.white);
            ui.TagFrame.type = Image.Type.Sliced;
            ui.TagFrame.pixelsPerUnitMultiplier = 2.0f;
            UiTheme.PlaceTopLeft(ui.TagFrame.rectTransform, CardW - 24f - 88f, 22f, 88f, 28f);
            ui.Tag = UiTheme.NewText(ui.Root, "Tag", 14, UiStyle.AmberCore, TextAnchor.MiddleCenter, UiTheme.Display);
            UiTheme.PlaceTopLeft(ui.Tag.rectTransform, CardW - 24f - 88f, 22f, 88f, 28f);

            ui.Cat = UiTheme.NewText(ui.Root, "Cat", 16, Color.white, TextAnchor.UpperLeft);
            UiTheme.PlaceTopLeft(ui.Cat.rectTransform, 36f, 36f, 280f, 24f);
            ui.GlyphImage = UiTheme.NewImage(ui.Root, "Glyph", null, Color.white);
            UiTheme.PlaceTopLeft(ui.GlyphImage.rectTransform, 36f, 76f, 62f, 62f);
            ui.Name = UiTheme.NewText(ui.Root, "Name", 34, UiStyle.TextMain, TextAnchor.UpperLeft, UiTheme.SerifBold);
            UiTheme.PlaceTopLeft(ui.Name.rectTransform, 36f, 166f, 348f, 50f);
            ui.Level = UiTheme.NewText(ui.Root, "Level", 16, Color.white, TextAnchor.UpperLeft, UiTheme.Display);
            UiTheme.PlaceTopLeft(ui.Level.rectTransform, 36f, 218f, 348f, 24f);
            ui.Rule = UiTheme.NewImage(ui.Root, "Rule", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(ui.Rule.rectTransform, 36f, 254f, 348f, 1.2f);
            ui.Body = UiTheme.NewText(ui.Root, "Body", 19, UiStyle.TextMain, TextAnchor.UpperLeft);
            UiTheme.PlaceTopLeft(ui.Body.rectTransform, 36f, 268f, PerkCardFit.TextWidth + 10f, 130f);
            ui.Body.lineSpacing = PerkCardFit.BodyLineSpacing;

            // 世界観フレーバー（1〜2 行の静かな余韻）
            ui.Flavor = UiTheme.NewText(ui.Root, "Flavor", PerkCardFit.FlavorMaxSize, UiStyle.TextSub, TextAnchor.UpperLeft);
            UiTheme.PlaceTopLeft(ui.Flavor.rectTransform, 36f, 404f, PerkCardFit.FlavorWidth, PerkCardFit.FlavorHeight);
            ui.Flavor.lineSpacing = PerkCardFit.FlavorLineSpacing;

            ui.Syn = UiTheme.NewText(ui.Root, "Syn", 15, Color.white, TextAnchor.LowerLeft);
            UiTheme.PlaceTopLeft(ui.Syn.rectTransform, 36f, CardH - 22f - 46f, PerkCardFit.TextWidth, 46f);
            ui.Syn.supportRichText = true;

            // マウス：乗せると選び、押すと決定。
            var hit = ui.Root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            var pointer = ui.Root.gameObject.AddComponent<PerkCardPointer>();
            pointer.Owner = this;
            pointer.Index = index;
            return ui;
        }

        sealed class PerkCardPointer : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
        {
            public PerkSelectView Owner;
            public int Index;
            public void OnPointerEnter(PointerEventData e) => Owner.SelectByPointer(Index);
            public void OnPointerClick(PointerEventData e) => Owner.ConfirmByPointer(Index);
        }

        readonly System.Collections.Generic.List<(Text KeyText, string RawToken)> _deviceKeyHints = new();
        int _shownDeviceVersion = -1;

        void BuildControls()
        {
            // 操作の案内（選ぶ／決定／選び直し／あとで／一覧）。現在使っているデバイス側だけを表示する。
            const float gap = 26f;
            float w1 = 94f + 12f + 60f;
            float w2 = 120f + 12f + 60f;
            float w3 = 96f + 12f + 100f + 8f + 130f;   // 選び直しの後ろに「（残り n 回）」が付く
            float w4 = 96f + 12f + 80f;
            float w5 = 96f + 12f + 60f;
            float total = w1 + w2 + w3 + w4 + w5 + gap * 4f;
            float x = (1920f - total) * 0.5f;
            MakeKeyHint(x, "← → / ← →", "選ぶ", UiTheme.Dim, 94f, 60f);
            x += w1 + gap;
            MakeKeyHint(x, "✕ / Enter", "決定", UiTheme.Ink, 120f, 60f);
            x += w2 + gap;
            MakeKeyHint(x, "△ / R", "選び直し", UiTheme.Ink, 96f, 100f);
            _rerollText = UiTheme.NewText(_root, "RerollLeft", 17, UiTheme.Dim, TextAnchor.MiddleLeft);
            UiTheme.PlaceTopLeft(_rerollText.rectTransform, x + 96f + 12f + 100f + 8f, 860f, 130f, 34f);
            x += w3 + gap;
            MakeKeyHint(x, "○ / Esc", "あとで", UiTheme.Dim, 96f, 80f);
            x += w4 + gap;
            MakeKeyHint(x, "□ / Q", "一覧", UiTheme.Ink, 96f, 60f);
            RefreshDeviceKeyHints();
        }

        void MakeKeyHint(float x, string rawToken, string label, Color labelColor, float keyW, float labelW)
        {
            var frame = UiTheme.NewImage(_root, "KeyFrame", UiSprites.Frame(), new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.7f));
            frame.type = Image.Type.Sliced;
            UiTheme.PlaceTopLeft(frame.rectTransform, x, 860f, keyW, 34f);
            string shown = TinkerTinker.UiKit.InputGlyphs.KeyLabel(rawToken, TinkerTinker.UiKit.InputDeviceTracker.Device);
            var k = UiTheme.NewText(_root, "Key", 18, UiTheme.Cyan, TextAnchor.MiddleCenter, UiTheme.NumberOrSerif(shown));
            UiTheme.PlaceTopLeft(k.rectTransform, x, 860f, keyW, 34f);
            k.text = shown;
            _deviceKeyHints.Add((k, rawToken));
            var t = UiTheme.NewText(_root, "KeyLabel", 22, labelColor, TextAnchor.MiddleLeft);
            UiTheme.PlaceTopLeft(t.rectTransform, x + keyW + 12f, 860f, labelW, 34f);
            t.text = label;
        }

        void RefreshDeviceKeyHints()
        {
            _shownDeviceVersion = TinkerTinker.UiKit.InputDeviceTracker.Version;
            var dev = TinkerTinker.UiKit.InputDeviceTracker.Device;
            for (int i = 0; i < _deviceKeyHints.Count; i++)
            {
                var item = _deviceKeyHints[i];
                if (item.KeyText == null) continue;
                string shown = TinkerTinker.UiKit.InputGlyphs.KeyLabel(item.RawToken, dev);
                item.KeyText.font = UiTheme.NumberOrSerif(shown);
                item.KeyText.text = shown;
            }
        }

        void BuildOwned()
        {
            _ownedLabel = UiTheme.NewText(_root, "OwnedLabel", 17, UiTheme.Dim, TextAnchor.UpperCenter);
            UiTheme.PlaceTopLeft(_ownedLabel.rectTransform, 0f, 950f, 1920f, 26f);
            _ownedLabel.text = "B L E S S I N G S  ・  受 け た 祝 福";
            _ownedRow = UiTheme.NewRect(_root, "OwnedRow");
            UiTheme.PlaceTopLeft(_ownedRow, 0f, 984f, 1920f, 84f); // チップが 2 行になっても画面（1080）に収まる高さ
        }

        /// <summary>
        /// 一覧パネル（受けた祝福を系統ごとに全部並べる）。選ぶ画面の上に重ねる暗い板で、開く時に中身を組み直す。
        /// 【なぜ別画面か】チップは系統ごとの枚数しか出せないので、「どのカードをどの段階で持っているか」を確かめる場所が要る。
        /// </summary>
        void BuildPanel()
        {
            _panel = UiTheme.NewRect(_root, "BlessingPanel");
            UiTheme.PlaceTopLeft(_panel, 0f, 0f, 1920f, 1080f);
            var bg = _panel.gameObject.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.03f, 0.04f, 1f);
            bg.raycastTarget = true; // 後ろのカードを押させない
            var title = UiTheme.NewText(_panel, "Title", 17, UiTheme.Gold, TextAnchor.UpperCenter);
            UiTheme.PlaceTopLeft(title.rectTransform, 0f, 56f, 1920f, 26f);
            title.text = "B L E S S I N G S";
            var head = UiTheme.NewText(_panel, "Head", 40, UiTheme.Ink, TextAnchor.UpperCenter);
            UiTheme.PlaceTopLeft(head.rectTransform, 0f, 86f, 1920f, 56f);
            head.text = "受 け た 祝 福";
            var rl = UiTheme.NewImage(_panel, "RuleL", UiSprites.Fade(), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.7f));
            UiTheme.PlaceTopLeft(rl.rectTransform, 920f, 152f, 270f, 1f);
            rl.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var rr = UiTheme.NewImage(_panel, "RuleR", UiSprites.Fade(), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.7f));
            UiTheme.PlaceTopLeft(rr.rectTransform, 1000f, 152f, 270f, 1f);
            var dia = UiTheme.NewImage(_panel, "RuleDiamond", UiSprites.Diamond(false), UiTheme.Gold);
            UiTheme.PlaceTopLeft(dia.rectTransform, 953f, 146f, 14f, 14f);

            _panelBody = UiTheme.NewRect(_panel, "Body");
            UiTheme.PlaceTopLeft(_panelBody, 160f, 184f, 1600f, 800f);

            // 閉じる案内（現在使用中のデバイス側のみ表示）。
            var key = UiTheme.NewText(_panel, "CloseKey", 18, UiTheme.Cyan, TextAnchor.MiddleCenter);
            UiTheme.PlaceTopLeft(key.rectTransform, 800f, 1004f, 160f, 34f);
            string closeToken = "○ / Esc";
            key.text = TinkerTinker.UiKit.InputGlyphs.KeyLabel(closeToken, TinkerTinker.UiKit.InputDeviceTracker.Device);
            _deviceKeyHints.Add((key, closeToken));
            var lab = UiTheme.NewText(_panel, "CloseLabel", 22, UiTheme.Ink, TextAnchor.MiddleLeft);
            UiTheme.PlaceTopLeft(lab.rectTransform, 972f, 1004f, 200f, 34f);
            lab.text = "閉じる";
            _panel.gameObject.SetActive(false);
        }

        void OpenPanel()
        {
            if (_panelOpen) return;
            _panelOpen = true;
            BlessingPanelUi.Build(_panelBody, _data != null ? _data.Groups : null, 1600f, 800f);
            _panel.gameObject.SetActive(true);
            _feedback.OnNext(MenuFeedback.Confirm);
        }

        void ClosePanel()
        {
            if (!_panelOpen) return;
            _panelOpen = false;
            _panel.gameObject.SetActive(false);
            _feedback.OnNext(MenuFeedback.Back);
        }

        // ---------------------------------------------------------------- 表示

        public void Show(PerkSelectData data)
        {
            _open = true;
            _panelOpen = false;
            if (_panel != null) _panel.gameObject.SetActive(false);
            _openedAt = Time.unscaledTime;
            _fade = 0f;
            _selected = 0;
            _stickCooldown = 0f;
            _root.gameObject.SetActive(true);
            _rootGroup.alpha = 0f;
            _blur.enabled = false;
            foreach (var c in _cards) c.Gold = false; // 開くたびに金は遅れて出し直す
            Apply(data, resetSelection: true);
            for (int i = 0; i < _cards.Length; i++) _cards[i].Lift = i == _selected ? LiftMax : 0f;
            if (_capture != null) StopCoroutine(_capture);
            _capture = StartCoroutine(CaptureBlur());
        }

        public void Refresh(PerkSelectData data) => Apply(data, resetSelection: false);

        public void Hide()
        {
            _open = false;
            _panelOpen = false;
            if (_capture != null) { StopCoroutine(_capture); _capture = null; }
            _root.gameObject.SetActive(false);
            ReleaseBlur();
        }

        void Apply(PerkSelectData data, bool resetSelection)
        {
            _data = data;
            _cardCount = Mathf.Min(data.Cards.Length, _cards.Length);
            if (resetSelection || _selected >= _cardCount) _selected = 0;

            _levelNumber.text = "Lv " + data.Level;
            _levelTitle.text = "祝 福 を 選 ぶ";
            LayoutHeader();
            bool firstPick = data.Owned == null || data.Owned.Length == 0;
            _remaining.gameObject.SetActive(firstPick || data.RemainingAfter > 0);
            if (firstPick)
            {
                string extra = data.RemainingAfter > 0 ? $"　（残り +{data.RemainingAfter} 回）" : "";
                _remaining.text = $"3 枚から 1 つ選んで強化　／　同じ系統を 2 枚で「共鳴」、4 枚で「大共鳴」へ進化{extra}";
            }
            else
            {
                _remaining.text = $"こ の あ と  も う  <color={UiTheme.Hex(UiTheme.Warm)}><size=22>{data.RemainingAfter}</size></color>  回 選 べ る";
            }
            _remaining.supportRichText = true;
            _rerollText.text = $"（残り {data.Rerolls} 回）";
            _rerollText.color = data.Rerolls > 0 ? UiTheme.Dim : new Color(UiTheme.Red.r, UiTheme.Red.g, UiTheme.Red.b, 0.8f);

            // カードは枚数だけ並べ直す（宝箱は 2 枚。中央にそろえる）。
            float total = _cardCount * CardW + (_cardCount - 1) * CardGap;
            for (int i = 0; i < _cards.Length; i++)
            {
                var ui = _cards[i];
                ui.Visible = i < _cardCount;
                ui.Root.gameObject.SetActive(ui.Visible);
                if (!ui.Visible) continue;
                UiTheme.PlaceTopLeft(ui.Root, (1920f - total) * 0.5f + i * (CardW + CardGap), CardTop, CardW, CardH);
                FillCard(ui, data.Cards[i]);
            }
            BuildOwnedRow(data);
        }

        void LayoutHeader()
        {
            // 「Lv 4」と「強化を選ぶ」を、間 26px で並べて中央にそろえる。
            float w1 = Mathf.Max(60f, _levelNumber.preferredWidth + 4f);
            float w2 = Mathf.Max(60f, _levelTitle.preferredWidth + 4f);
            float x = (1920f - (w1 + 26f + w2)) * 0.5f;
            UiTheme.PlaceTopLeft(_levelNumber.rectTransform, x, 0f, w1, 84f);
            UiTheme.PlaceTopLeft(_levelTitle.rectTransform, x + w1 + 26f, 0f, w2, 84f);
            _levelTitle.rectTransform.anchoredPosition += new Vector2(0f, 8f); // 数字の太い字と下端（ベースライン）をそろえる
        }

        // ---- 金の祝福の色（12-06 仕様：琥珀は主人公の灯だけに使うので、金はこれ専用の明るい金にする）
        static readonly Color GoldBright = new Color(1f, 0.85f, 0.38f, 1f);
        static readonly Color GoldDeep = new Color(0.72f, 0.54f, 0.18f, 1f);
        const float GoldDelay = 0.35f;     // 【金の遅れ】ほかの 2 枚より遅れて出る秒
        const float GoldPopSeconds = 0.3f; // 出る時に 1.12 倍から戻る秒
        const float GoldShineSeconds = 0.5f, GoldShineEvery = 2.6f; // 光の筋が走る長さと、その後の繰り返しの間隔

        void FillCard(CardUi ui, PerkCardData d)
        {
            bool wasGold = ui.Gold;
            ui.Gold = d.IsGold;
            if (d.IsGold && !wasGold) ui.GoldAge = 0f; // 新しく金が並んだ時だけ遅れて出す（選び直しで残った金は出し直さない）
            if (d.IsGold) { FillGoldCard(ui, d); return; }
            ui.TopFace.color = new Color(UiStyle.StoneLight.r, UiStyle.StoneLight.g, UiStyle.StoneLight.b, 0.72f);
            UiTheme.PlaceTopLeft(ui.TopLine.rectTransform, (CardW - 180f) * 0.5f, 0f, 180f, 4f);
            ui.Shine.color = new Color(1f, 0.92f, 0.62f, 0f);
            Color c = PerkFamilies.Color(d.Family);
            ui.Family = d.Family;
            ui.TopLine.color = c;
            ui.Cat.color = c;
            ui.Cat.text = PerkFamilies.English(d.Family).ToUpperInvariant() + "  ・  " + PerkFamilies.Japanese(d.Family);
            ui.GlyphImage.sprite = UiSprites.PerkGlyph(d.Family);
            ui.GlyphImage.color = c;
            PerkCardFit.FitLine(ui.Name, PerkCardFit.CardName(d.Name, d.IsSpecial), PerkCardFit.TextWidth, PerkCardFit.NameMaxSize, PerkCardFit.NameMinSize);
            ui.Level.color = c;
            string lv = d.IsSpecial ? "SPECIAL" : d.IsUpgrade ? $"LV {d.NewLevel - 1} → <color={UiTheme.Hex(UiTheme.Warm)}>LV {d.NewLevel}</color>" : $"LV {d.NewLevel}";
            ui.Level.supportRichText = true;
            ui.Level.font = UiTheme.NumberOrSerif(lv);
            ui.Level.text = lv;
            ui.Rule.color = UiStyle.SilverDim;
            PerkCardFit.FitBody(ui.Body, d.Text, PerkCardFit.TextWidth, PerkCardFit.BodyHeight, PerkCardFit.BodyMaxSize, PerkCardFit.BodyMinSize);
            if (ui.Flavor != null)
                PerkCardFit.FitBody(ui.Flavor, FamilyFlavor(d.Family), PerkCardFit.FlavorWidth,
                    PerkCardFit.FlavorHeight, PerkCardFit.FlavorMaxSize, PerkCardFit.FlavorMinSize);
            ui.Syn.color = c;
            ui.Syn.text = d.Synergy ?? "";
            ui.Tag.color = d.IsSpecial ? UiStyle.AmberCore : d.IsUpgrade ? UiStyle.Pale : UiStyle.AmberCore;
            ui.Tag.text = d.IsSpecial ? "特殊攻撃" : d.IsUpgrade ? "LV UP" : "NEW";
            ui.Tag.font = UiStyle.FontForLabel(ui.Tag.text);
            ui.TagFrame.color = Color.white;
            ui.Frame.color = UiStyle.SilverDim;
        }

        /// <summary>金のカード：縁・上の帯・系統の欄・札を金に。系統ではなく「GOLD ・ 金の祝福」と出す。</summary>
        void FillGoldCard(CardUi ui, PerkCardData d)
        {
            ui.Family = d.Family;
            ui.TopFace.color = new Color(0.36f, 0.27f, 0.10f, 0.55f); // 上の明面を金寄りの暖色に
            ui.TopLine.color = GoldBright;
            UiTheme.PlaceTopLeft(ui.TopLine.rectTransform, 12f, 0f, CardW - 24f, 4f); // 金は上辺いっぱい
            ui.Cat.color = GoldBright;
            ui.Cat.text = "GOLD  ・  金の祝福";
            ui.GlyphImage.sprite = UiStyle.Sprite("star4");
            ui.GlyphImage.color = GoldBright;
            PerkCardFit.FitLine(ui.Name, d.Name, PerkCardFit.TextWidth, PerkCardFit.NameMaxSize, PerkCardFit.NameMinSize);
            ui.Level.color = GoldBright;
            ui.Level.font = UiTheme.Display;
            ui.Level.text = "RARE";
            ui.Rule.color = GoldDeep;
            PerkCardFit.FitBody(ui.Body, d.Text, PerkCardFit.TextWidth, PerkCardFit.BodyHeight, PerkCardFit.BodyMaxSize, PerkCardFit.BodyMinSize);
            if (ui.Flavor != null)
                PerkCardFit.FitBody(ui.Flavor, "灰の底に、まだ消えぬ金の火がある。", PerkCardFit.FlavorWidth,
                    PerkCardFit.FlavorHeight, PerkCardFit.FlavorMaxSize, PerkCardFit.FlavorMinSize);
            ui.Syn.color = GoldBright;
            ui.Syn.text = "まれにしか出ない祝福";
            ui.Tag.color = GoldBright;
            ui.Tag.text = "金";
            ui.Tag.font = UiStyle.FontForLabel(ui.Tag.text);
            ui.TagFrame.color = GoldBright;
            ui.Frame.color = GoldDeep;
        }

        /// <summary>金のカードの出方と光：遅れて出て弾み、光の筋が走る。その後も間をおいて筋が走り続ける（実時間）。</summary>
        void TickGold(CardUi ui, bool sel, float dt)
        {
            ui.GoldAge += dt;
            float t = ui.GoldAge - GoldDelay;
            if (t < 0f) { ui.Group.alpha = 0f; ui.Root.localScale = Vector3.one; return; }
            float pop = Mathf.Clamp01(t / GoldPopSeconds);
            float s = Mathf.Lerp(1.12f, 1f, 1f - (1f - pop) * (1f - pop));
            ui.Root.localScale = new Vector3(s, s, 1f);
            ui.Group.alpha = Mathf.Lerp(0f, sel ? 1f : 0.92f, Mathf.Clamp01(t / 0.12f)); // 金は選んでいなくても明るめ
            float cycle = t < GoldShineSeconds ? t : (t - GoldShineSeconds) % GoldShineEvery;
            bool first = t < GoldShineSeconds;
            float u = Mathf.Clamp01(cycle / GoldShineSeconds);
            var rt = ui.Shine.rectTransform;
            rt.anchoredPosition = new Vector2(Mathf.Lerp(-140f, CardW + 70f, u), rt.anchoredPosition.y);
            float a = cycle < GoldShineSeconds ? Mathf.Sin(u * Mathf.PI) * (first ? 0.55f : 0.22f) : 0f;
            ui.Shine.color = new Color(1f, 0.92f, 0.62f, a);
            ui.Frame.color = Color.Lerp(sel ? GoldBright : GoldDeep, Color.white, first ? (1f - u) * 0.6f : 0f);
        }

        /// <summary>系統ごとの世界観フレーバー（Docs/WorldBible.md）。</summary>
        public static string FamilyFlavor(PerkFamily family)
        {
            switch (family)
            {
                // 2026-12-12：祝福＝熾火に眠る先代の灯守たちの火の名残（WorldBible 5 節）。各系統は先代ひとりの戦い方。
                case PerkFamily.Sky: return "空の門を越えようとした灯守は、風に乗る術を遺した。";
                case PerkFamily.Afterglow: return "刃を交える一瞬、聖骸は昔の顔に戻るという。";
                case PerkFamily.Frost: return "止まった時間の冷たさを、刃に写した灯守がいた。";
                case PerkFamily.Wisp: return "灰となった灯守は、後を継ぐ者の肩に宿る。";
                case PerkFamily.Berserk: return "異端の灯守は、緋の澱を祓うため狂いを刃に宿した。";
                case PerkFamily.Thunder: return "空の船を動かした雷を、聖骸を砕く杭に変えた灯守がいた。";
                case PerkFamily.Fire: return "永遠を終わらせるのは、いつか灰になる人の火だけだ。";
                case PerkFamily.Purify: return "印を刻み、まとめて灰へ還す。葬りの作法を極めた灯守の技。";
                case PerkFamily.Steel: return "誰よりも長く旅した灯守は、盾で己の火を守り抜いた。";
                default: return "永遠は澱み、灰のみが清い。";
            }
        }

        /// <summary>
        /// 下の帯：持っている系統ごとに小さなチップ 1 つ（印・「雷 6 枚・極み」）。中央にそろえ、幅が足りなければ 2 行に折り返す。
        /// カード単位の一覧は画面の外へはみ出すので、ここでは系統の集まり具合だけを見せて、詳細は一覧パネルへ（□ / Q）。
        /// </summary>
        void BuildOwnedRow(PerkSelectData data)
        {
            for (int i = _ownedRow.childCount - 1; i >= 0; i--) Destroy(_ownedRow.GetChild(i).gameObject);
            if (data.Groups.Length == 0)
            {
                var none = UiTheme.NewText(_ownedRow, "None", 17, UiTheme.Dim, TextAnchor.MiddleCenter);
                UiTheme.PlaceTopLeft(none.rectTransform, 0f, 0f, 1920f, 32f);
                none.text = "―  まだ 受けていない  ―";
                return;
            }
            const float chipH = 34f, chipGap = 16f, rowGap = 8f, maxRowW = 1700f;
            var chips = new List<(BlessingGroup g, Text text, float w)>();
            foreach (var g in data.Groups)
            {
                var t = UiTheme.NewText(_ownedRow, "ChipText", 19, PerkFamilies.Color(g.Family), TextAnchor.MiddleLeft);
                t.text = BlessingGroups.ChipText(g);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                chips.Add((g, t, 12f + 22f + 8f + t.preferredWidth + 14f)); // 左余白＋印＋間＋文字＋右余白
            }
            // 行へ振り分ける（1 行の幅が maxRowW を超えたら次の行へ）。
            var rows = new List<List<int>> { new List<int>() };
            float rowW = 0f;
            for (int i = 0; i < chips.Count; i++)
            {
                float add = chips[i].w + (rows[rows.Count - 1].Count > 0 ? chipGap : 0f);
                if (rowW + add > maxRowW && rows[rows.Count - 1].Count > 0) { rows.Add(new List<int>()); rowW = 0f; add = chips[i].w; }
                rows[rows.Count - 1].Add(i);
                rowW += add;
            }
            for (int r = 0; r < rows.Count; r++)
            {
                float total = 0f;
                foreach (int idx in rows[r]) total += chips[idx].w;
                total += (rows[r].Count - 1) * chipGap;
                float x = (1920f - total) * 0.5f;
                float y = r * (chipH + rowGap);
                foreach (int idx in rows[r])
                {
                    var (g, text, w) = chips[idx];
                    Color c = PerkFamilies.Color(g.Family);
                    var frame = UiTheme.NewImage(_ownedRow, "ChipFrame", UiStyle.Sprite("stone_plate"), Color.white);
                    frame.type = Image.Type.Sliced;
                    frame.pixelsPerUnitMultiplier = 2.0f;
                    UiTheme.PlaceTopLeft(frame.rectTransform, x, y, w, chipH);
                    var topBar = UiTheme.NewImage(_ownedRow, "ChipTop", null, c);
                    UiTheme.PlaceTopLeft(topBar.rectTransform, x + 6f, y, w - 12f, 2.5f);
                    var glyph = UiTheme.NewImage(_ownedRow, "ChipGlyph", UiSprites.PerkGlyph(g.Family), c);
                    UiTheme.PlaceTopLeft(glyph.rectTransform, x + 12f, y + 6f, 22f, 22f);
                    UiTheme.PlaceTopLeft(text.rectTransform, x + 12f + 22f + 8f, y, w - 12f - 22f - 8f, chipH);
                    x += w + chipGap;
                }
            }
        }

        // ---------------------------------------------------------------- ぼかした背景

        IEnumerator CaptureBlur()
        {
            // 画面を撮る間は自分を隠す（自分の絵が背景に写り込まないように）。
            _rootGroup.alpha = 0f;
            yield return new WaitForEndOfFrame();
            Texture2D shot = null;
            try { shot = ScreenCapture.CaptureScreenshotAsTexture(); } catch (System.Exception) { shot = null; }
            if (shot != null)
            {
                // 小さな絵へ 3 回縮めて引き伸ばす（双線形補間で滑らかにぼける）。
                ReleaseBlur();
                var a = RenderTexture.GetTemporary(256, 144);
                var b = RenderTexture.GetTemporary(128, 72);
                _blurTexture = new RenderTexture(64, 36, 0) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                a.filterMode = b.filterMode = FilterMode.Bilinear;
                Graphics.Blit(shot, a);
                Graphics.Blit(a, b);
                Graphics.Blit(b, _blurTexture);
                RenderTexture.ReleaseTemporary(a);
                RenderTexture.ReleaseTemporary(b);
                Destroy(shot);
                _blur.texture = _blurTexture;
                _blur.enabled = true;
                _scrim.color = new Color(0.01f, 0.015f, 0.02f, 0.4f); // ぼかしの上は薄く（モックの scrim と同程度）
            }
            _capture = null;
        }

        void ReleaseBlur()
        {
            if (_blurTexture != null) { _blurTexture.Release(); Destroy(_blurTexture); _blurTexture = null; }
            if (_blur != null) _blur.enabled = false;
            if (_scrim != null) _scrim.color = new Color(0.01f, 0.015f, 0.02f, 0.78f);
        }

        // ---------------------------------------------------------------- 毎フレーム

        void Update()
        {
            if (!_open) return;
            if (_shownDeviceVersion != TinkerTinker.UiKit.InputDeviceTracker.Version) RefreshDeviceKeyHints();
            float dt = Time.unscaledDeltaTime;
            if (_capture == null) _fade = Mathf.MoveTowards(_fade, 1f, dt / 0.22f);
            _rootGroup.alpha = _capture == null ? Mathf.SmoothStep(0f, 1f, _fade) : 0f;

            // 選択中のカードは琥珀の細枠と下部灯星が灯り、わずかに浮く（2階調トゥーン・グローなし）。
            for (int i = 0; i < _cardCount; i++)
            {
                var ui = _cards[i];
                bool sel = i == _selected;
                ui.Lift = Mathf.MoveTowards(ui.Lift, sel ? LiftMax : 0f, dt * 160f);
                ui.Root.anchoredPosition = new Vector2(ui.Root.anchoredPosition.x, -(CardTop - ui.Lift));
                if (ui.SelectStar != null) ui.SelectStar.enabled = sel;
                if (ui.Gold) { TickGold(ui, sel, dt); continue; }
                ui.Root.localScale = Vector3.one;
                ui.Frame.color = sel ? UiStyle.Amber : UiStyle.SilverDim;
                ui.Group.alpha = sel ? 1f : 0.78f;
            }

            if (Time.unscaledTime - _openedAt < 0.3f) return; // 開いたボタンが決定にならないように
            ReadInput(dt);
        }

        void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            int move = 0;
            bool confirm = false, reroll = false, cancel = false, list = false;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) move = -1;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) move = 1;
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) confirm = true;
                if (kb.rKey.wasPressedThisFrame) reroll = true;
                if (kb.qKey.wasPressedThisFrame) list = true;
                if (kb.escapeKey.wasPressedThisFrame) cancel = true;
            }
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) move = -1;
                if (pad.dpad.right.wasPressedThisFrame) move = 1;
                // 左スティックは弾いた時だけ 1 回（倒しっぱなしで走り抜けないよう、戻してから次を受ける）。
                float sx = pad.leftStick.x.ReadValue();
                _stickCooldown -= dt;
                if (Mathf.Abs(sx) < 0.3f) _stickCooldown = 0f;
                else if (Mathf.Abs(sx) > 0.7f && _stickCooldown <= 0f) { move = sx > 0f ? 1 : -1; _stickCooldown = 0.3f; }
                if (pad.buttonSouth.wasPressedThisFrame) confirm = true;
                if (pad.buttonNorth.wasPressedThisFrame) reroll = true;
                if (pad.buttonWest.wasPressedThisFrame) list = true; // □（決定=✕・選び直し=△・あとで=○ のどれとも重ならない）
                if (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) cancel = true;
            }

            // 一覧パネルが開いている間は、閉じる操作（□ / Q / Esc / ○）だけを受ける（後ろのカードを選んで決定しないように）。
            if (_panelOpen)
            {
                if (list || cancel) ClosePanel();
                return;
            }
            if (list) { OpenPanel(); return; }

            if (move != 0 && _cardCount > 0)
            {
                int next = Mathf.Clamp(_selected + move, 0, _cardCount - 1);
                if (next != _selected) { _selected = next; _feedback.OnNext(MenuFeedback.Move); }
            }
            if (confirm && _cardCount > 0) { _feedback.OnNext(MenuFeedback.Confirm); _chosen.OnNext(_selected); }
            else if (reroll) _reroll.OnNext(Unit.Default);
            else if (cancel) _cancel.OnNext(Unit.Default);
        }

        void SelectByPointer(int index)
        {
            if (!_open || _panelOpen || index >= _cardCount || index == _selected) return;
            _selected = index;
            _feedback.OnNext(MenuFeedback.Move);
        }

        void ConfirmByPointer(int index)
        {
            if (!_open || _panelOpen || index >= _cardCount || Time.unscaledTime - _openedAt < 0.3f) return;
            _selected = index;
            _feedback.OnNext(MenuFeedback.Confirm);
            _chosen.OnNext(index);
        }

        void OnDestroy()
        {
            ReleaseBlur();
            _chosen.Dispose();
            _reroll.Dispose();
            _cancel.Dispose();
            _feedback.Dispose();
        }
    }
}

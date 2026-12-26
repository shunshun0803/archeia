using TinkerTinker.CombatHud;
using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Tutorial
{
    /// <summary>チュートリアルの表示の抽象（EditMode テストで差し替えられるように）。</summary>
    public interface ITutorialView
    {
        /// <summary>段階を表示する（index は 1 から、total は段階の数）。</summary>
        void ShowStep(int index, int total, string title, string body);

        /// <summary>進み具合（「3 / 8」など）。</summary>
        void SetProgress(string progress);

        /// <summary>全部終わった表示。seconds 秒後に消える。</summary>
        void ShowDone(string title, string body, float seconds);

        void Hide();

        /// <summary>戦いの中の知らせ（BattleTips）。seconds 秒後に消える。</summary>
        void ShowTip(string title, string body, float seconds) { }
    }

    /// <summary>
    /// チュートリアルの指示パネル（画面上部の中央）。見出し・説明・進み具合の 3 行。
    /// 段階が進むたびにパネルを一瞬光らせて「できた」を伝える（実時間で動かす＝ヒットストップ中も進む）。
    /// </summary>
    public sealed class TutorialView : MonoBehaviour, ITutorialView
    {
        [SerializeField] GameObject _root;
        [SerializeField] Image _panel;
        [SerializeField] Text _stepLabel;
        [SerializeField] Text _title;
        [SerializeField] Text _body;
        [SerializeField] Text _progress;

                static readonly Color FlashColor = new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.22f);

        GlyphFlow _bodyFlow;  // 説明文（[△ / E] はボタン板で描く）。_body の Text は文字を空にして枠だけ使う
        string _bodyRaw = "";

        float _flash;       // 1→0 で光が引く
        float _hideTimer;   // 0 より大きければ、0 になった時に消す

        void Awake()
        {
            if (_root == null) _root = gameObject;
            Restyle();
        }

        /// <summary>
        /// 2026-11-15 試遊2：パネルはシーンに置いた旧い Text（標準フォント）のままだったので、起動時にデザイン D へ当て直す。
        /// 見出し＝明朝の太字・説明＝明朝・段階/進み＝シアン（数字は Rajdhani）。パネルの下に細いシアンの回路線を足す。
        /// 文字の大きさと位置はシーンの値をそのまま使う（レイアウトは変えない）。
        /// </summary>
        void Restyle()
        {
            void Apply(Text t, Font f, Color c)
            {
                if (t == null) return;
                t.font = f;
                t.color = c;
                t.supportRichText = true;
                UiTheme.SoftShadow(t.gameObject);
                var ol = t.GetComponent<Outline>();
                if (ol != null) ol.enabled = false; // 縁取りは使わない
            }
            Apply(_stepLabel, UiTheme.Gothic, UiTheme.Cyan);
            Apply(_title, UiTheme.SerifBold, UiTheme.Ink);
            Apply(_body, UiTheme.Gothic, UiTheme.Ink); // 透けない石板の上なので本文の色で読みやすく
            Apply(_progress, UiTheme.Number, UiTheme.Ember);
            if (_panel != null)
            {
                // 2026-12-06 ユーザー「後ろが半透明の欄じゃなくて、しっかりした背景があるテキスト欄の方が」：
                // 薄い半透明（3 割）の地では、覚醒の光や明るい空の上で説明文が読めなかった（12-06 撮影）。
                // 右上のエリアの板と同じ透けない石板（stone_plate）＋上の縁の鈍銀の線にして、HUD の板の作りを揃える。
                _panel.sprite = UiStyle.Sprite("stone_plate");
                _panel.type = Image.Type.Sliced;
                _panel.pixelsPerUnitMultiplier = 1.5f;
                _panel.color = Color.white;
                var top = UiTheme.NewImage(_panel.transform, "TopLine", null, UiStyle.Silver);
                top.rectTransform.anchorMin = new Vector2(0f, 1f);
                top.rectTransform.anchorMax = new Vector2(1f, 1f);
                top.rectTransform.pivot = new Vector2(0.5f, 1f);
                top.rectTransform.offsetMin = new Vector2(10f, -9f);
                top.rectTransform.offsetMax = new Vector2(-10f, -7f);
                top.transform.SetAsFirstSibling();
                // 段階が進んだ合図の光：石板の色は白より明るくできないので、上に薄いシアンの板を重ねて光らせる（文字の下）。
                _flashImage = UiTheme.NewImage(_panel.transform, "Flash", null, new Color(FlashColor.r, FlashColor.g, FlashColor.b, 0f));
                _flashImage.rectTransform.anchorMin = Vector2.zero;
                _flashImage.rectTransform.anchorMax = Vector2.one;
                _flashImage.rectTransform.offsetMin = new Vector2(6f, 6f);
                _flashImage.rectTransform.offsetMax = new Vector2(-6f, -6f);
                _flashImage.raycastTarget = false;
                _flashImage.transform.SetAsFirstSibling();
            }
        }

        Image _flashImage;

        public void ShowStep(int index, int total, string title, string body)
        {
            _root.SetActive(true);
            _hideTimer = 0f;
            if (_stepLabel != null) _stepLabel.text = $"チュートリアル  {index} / {total}";
            if (_title != null) _title.text = title;
            SetBody(body);
            _flash = index > 1 ? 1f : 0f; // 2 段階目以降は「前の段階をクリアした」合図に光らせる
            FitPanel();
        }

        // 2026-11-15 試遊4：「わくからはみでてる」。パネルは 860x150 固定・説明は 60px（2 行）固定で、
        // 長い説明（派生攻撃・回復など 100〜150 字）が枠の下へ溢れていた。
        // 対策：①幅を広げる（最大 1100、画面が狭ければ画面幅-80）②説明は折り返して、必要な高さを文字の生成器から計算
        // ③パネルの高さを「見出しまでの固定部分＋説明の高さ＋余白」に自動で合わせる（上端アンカー＝下へ伸びる）。
        const float MaxPanelWidth = 900f; // F1：左上の HP の石板（右端 508px）に重ならないよう、幅を狭めて右へ寄せる
        const float BodyTop = 78f;       // 説明の上端（パネル上端から）
        const float BottomPad = 26f;     // 下の余白（回路線の分を含む）
        const int BodyFontSize = 22;
        const float PanelTop = -112f;    // パネルの上端（画面上端から。方角の帯の下端 -100 より 12px 下）

        void FitPanel()
        {
            if (_panel == null || _body == null) return;
            var pr = _panel.rectTransform;
            var parent = pr.parent as RectTransform;
            float avail = parent != null && parent.rect.width > 100f ? parent.rect.width - 80f : MaxPanelWidth;
            float width = Mathf.Min(MaxPanelWidth, avail);
            pr.sizeDelta = new Vector2(width, pr.sizeDelta.y);
            // 2026-12-05：上中央の方角の帯（上端から 48〜100px）とパネル（上端 36px）が重なっていた。見た目は変えず、
            // パネルの上端だけ帯の下（112px）へ下げる。
            pr.anchoredPosition = new Vector2(60f, PanelTop);

            // 説明の折り返しは GlyphFlow が自前で行う（途中のボタン表記を板にするため）。幅＝パネル幅-40（左右 20 の余白）。
            _body.text = "";
            _body.fontSize = BodyFontSize;
            float textWidth = width - 40f;
            if (_bodyFlow == null) _bodyFlow = GlyphFlow.Create(_body.rectTransform, "BodyFlow", BodyFontSize, UiTheme.Ink, UiTheme.Gothic);
            float h = Mathf.Max(_bodyFlow.Set(_bodyRaw, textWidth), BodyFontSize * 1.4f);

            var br = _body.rectTransform;
            br.sizeDelta = new Vector2(br.sizeDelta.x, h);
            pr.sizeDelta = new Vector2(width, BodyTop + h + BottomPad);
        }

        void SetBody(string body) => _bodyRaw = body ?? "";

        public void SetProgress(string progress)
        {
            if (_progress == null) return;
            // 「1.2 / 1.5 秒」のように日本語が混じる進み具合は Rajdhani に字形が無いので明朝で描く（数字だけの時は Rajdhani）
            _progress.font = UiTheme.NumberOrSerif(progress);
            _progress.text = progress;
        }

        public void ShowDone(string title, string body, float seconds)
        {
            _root.SetActive(true);
            if (_stepLabel != null) _stepLabel.text = "チュートリアル  完了";
            if (_title != null) _title.text = title;
            SetBody(body);
            SetProgress("");
            _flash = 1f;
            _hideTimer = Mathf.Max(0.01f, seconds);
            FitPanel();
        }

        public void ShowTip(string title, string body, float seconds)
        {
            _root.SetActive(true);
            if (_stepLabel != null) _stepLabel.text = "手引き";
            if (_title != null) _title.text = title;
            SetBody(body);
            SetProgress("");
            _flash = 1f;
            _hideTimer = Mathf.Max(0.01f, seconds);
            FitPanel();
        }

        public void Hide()
        {
            _hideTimer = 0f;
            _root.SetActive(false);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 1.8f);
                if (_flashImage != null) _flashImage.color = new Color(FlashColor.r, FlashColor.g, FlashColor.b, FlashColor.a * _flash * _flash);
            }
            if (_hideTimer > 0f)
            {
                _hideTimer -= dt;
                if (_hideTimer <= 0f) _root.SetActive(false);
            }
        }
    }
}

using Shun0.Foundations;
using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// ソウルライク風の HP バー（左上にプレイヤー、画面下にボス）。
    ///
    /// 【バーの作り】各バーは「背景」「遅れて減る帯（チップ）」「本体」の 3 枚重ね。
    ///  ・本体はダメージを受けた瞬間に減る。
    ///  ・チップ（明るい色）は少し遅れてから本体に追いつくように減る → 「今どれだけ削られたか」が一目で分かる
    ///    （ダークソウル等でおなじみの表現）。回復した時はチップを即座に合わせる。
    /// 伸び縮みは Image の Filled ではなく RectTransform の右端アンカー（anchorMax.x = 割合）で行う
    /// （スプライト無しの単色 Image でも確実に動くため）。
    /// </summary>
    public sealed partial class CombatHudView : ReactiveView, ICombatHudView
    {
        [Header("プレイヤー HP")]
        [Tooltip("本体（ダメージで即座に減る）")]
        [SerializeField] RectTransform _playerFill;

        [Tooltip("遅れて減る帯")]
        [SerializeField] RectTransform _playerChip;

        [Header("ボス HP")]
        [Tooltip("ボスバー全体（非表示にする単位）")]
        [SerializeField] GameObject _bossRoot;

        [SerializeField] Text _bossName;

        [SerializeField] RectTransform _bossFill;

        [SerializeField] RectTransform _bossChip;

        [Header("チップ（遅れて減る帯）")]
        [Tooltip("ダメージ後、チップが減り始めるまでの待ち時間(秒)")]
        [SerializeField] float _chipDelay = 0.5f;

        [Header("気力・無双ゲージ")]
        [Tooltip("気力バーの本体（スキルを撃つと減る）")]
        [SerializeField] RectTransform _spiritFill;

        [Tooltip("無双ゲージの本体")]
        [SerializeField] RectTransform _musouFill;

        [Tooltip("無双ゲージの本体の Image（満タンで光らせる）")]
        [SerializeField] Image _musouImage;

        [Tooltip("満タンの時に出す「無双 RB」の表示")]
        [SerializeField] GameObject _musouReady;

        [Header("連続ヒット数")]
        [Tooltip("連続ヒットの表示全体（2 ヒット未満で隠す）")]
        [SerializeField] RectTransform _comboRoot;

        [SerializeField] Text _comboCount;

        [SerializeField] Text _comboLabel;

        [Tooltip("途切れるまでの残り時間の帯")]
        [SerializeField] RectTransform _comboTimer;

        [Header("撃破数")]
        [Tooltip("撃破数の表示（右上）。未設定なら出さない")]
        [SerializeField] Text _kills;

        [Tooltip("チップが本体に追いつく速さ（1 秒あたりの割合）")]
        [SerializeField] float _chipSpeed = 0.6f;

        // 各バーの今の割合とチップの割合・待ち時間。
        Bar _player;
        Bar _boss;

        struct Bar
        {
            public float Target;   // 本体の割合
            public float Chip;     // チップの割合
            public float Wait;     // チップが減り始めるまでの残り時間
        }

        void Awake()
        {
            _player = new Bar { Target = 1f, Chip = 1f };
            _boss = new Bar { Target = 1f, Chip = 1f };
            if (_bossRoot != null) _bossRoot.SetActive(false);
            ApplyTheme(); // デザイン D（静謐×古代機械）へコードで作り替える（全シーンのシーン配置の HUD を 1 か所で直す）
            BuildControlGuide(); // 画面右下のコンパクトな操作ボタンガイド（使用デバイスのみ自動表示）
            // コンボ表示を右上の戦況パネルと重ならない中央右寄りへ調整する。
            if (_comboRoot != null) _comboRoot.anchoredPosition = new Vector2(-60f, 20f);
        }

        public void SetPlayerHp(float ratio)
        {
            // 最大 HP の 10% 以上を一度に失ったら HP ブロックを短く揺らす（大ダメージの手応え。強さは減った割合に比例）。
            float drop = _player.Target - Mathf.Clamp01(ratio);
            if (drop >= 0.10f) StartHpShake(drop);
            SetTarget(ref _player, ratio, _playerFill, _playerChip);
            if (drop >= FlameFlashDrop) StartFlameChunk(); // 被弾の削り（時間の燃えは 1 フレームでは小さいので光らない）
        }

        // ---- HP の揺れ（実時間。ヒットストップ・スロー中でも同じ長さで揺れる）
        RectTransform[] _shakeParts;
        Vector2[] _shakeBase;
        float _shakeLeft, _shakeAmp;
        const float ShakeSeconds = 0.35f;

        void StartHpShake(float drop)
        {
            if (_shakeParts == null)
            {
                var list = new System.Collections.Generic.List<RectTransform>();
                foreach (var n in new[] { "HpPlate", "HpSlot", "PlayerHP", "HpCapLeft", "HpCapRight", "FlameBar" })
                    if (Child(n) is RectTransform rt) list.Add(rt);
                _shakeParts = list.ToArray();
                _shakeBase = new Vector2[_shakeParts.Length];
                for (int i = 0; i < _shakeParts.Length; i++) _shakeBase[i] = _shakeParts[i].anchoredPosition;
            }
            _shakeAmp = Mathf.Lerp(4f, 14f, Mathf.InverseLerp(0.10f, 0.5f, drop)); // 10% で 4px、50% 以上で 14px
            _shakeLeft = ShakeSeconds;
        }

        void TickHpShake(float dt)
        {
            if (_shakeParts == null || _shakeLeft <= 0f) return;
            _shakeLeft = Mathf.Max(0f, _shakeLeft - dt);
            float k = _shakeLeft / ShakeSeconds;           // 1→0 で収まる
            var off = _shakeLeft <= 0f ? Vector2.zero : new Vector2(Random.Range(-1f, 1f), Random.Range(-0.6f, 0.6f)) * (_shakeAmp * k * k);
            for (int i = 0; i < _shakeParts.Length; i++) _shakeParts[i].anchoredPosition = _shakeBase[i] + off;
        }

        public void SetBossHp(float ratio) => SetTarget(ref _boss, ratio, _bossFill, _bossChip);

        // ---- ボスの体幹のバー（2026-10-21「灯葬の説明って作中にあったっけ？」を調べて、体幹が画面に出ていなかったので足した）。
        // HP バーのすぐ下の細い帯。隻狼の体幹と同じく「真ん中から左右へ伸びる」＝崩れ（ダウン＝灯葬の好機）に近いほど長く、黄 → 橙 → 赤。
        // シーンの配線を増やさないよう、HP バー（_bossFill の親）を手本に起動時にコードで作る。
        RectTransform _poiseFill;
        UnityEngine.UI.Image _poiseImage;
        float _poiseShown;

        public void SetBossPoise(float ratio)
        {
            if (_poiseFill == null) BuildPoiseBar();
            if (_poiseFill == null) return;
            float broken = 1f - Mathf.Clamp01(ratio); // 削れた割合
            _poiseShown = broken;
            // F1・聖骸の体勢：左から右へ蒼白の聖光が伸び、緋の澱を押し戻す構図（崩れに近いほど明るく）。
            _poiseFill.anchorMin = new Vector2(0f, 0f);
            _poiseFill.anchorMax = new Vector2(broken, 1f);
            _poiseImage.color = Color.Lerp(TinkerTinker.UiKit.UiStyle.PaleDark, TinkerTinker.UiKit.UiStyle.Pale, Mathf.InverseLerp(0.15f, 1f, broken));
        }

        void BuildPoiseBar()
        {
            if (_bossFill == null || _bossFill.parent == null || _bossFill.parent.parent == null) return;
            // 【試遊 4】以前は Fill の親（Inner＝HP バーの内側いっぱい）を基準にしていたため、体勢の帯が HP バーと同じ幅・高さで描かれていた。
            // HP バー本体（Inner の親）を基準に、BossBar の直下へ「HP バーの 76% 幅・5px の帯」を HP バーの下 9px に置く。
            var hpBar = (RectTransform)_bossFill.parent.parent;
            var bg = new GameObject("PoiseBar", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            bg.SetParent(hpBar.parent, false);
            bg.anchorMin = hpBar.anchorMin;
            bg.anchorMax = hpBar.anchorMax;
            bg.pivot = new Vector2(0.5f, 0.5f);
            bg.sizeDelta = new Vector2(hpBar.sizeDelta.x, 5f);
            bg.anchoredPosition = hpBar.anchoredPosition + new Vector2(0f, -hpBar.sizeDelta.y * 0.5f - 10f);
            bg.GetComponent<UnityEngine.UI.Image>().color = TinkerTinker.UiKit.UiStyle.Slot;
            bg.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            _poiseFill = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            _poiseFill.SetParent(bg, false);
            _poiseFill.offsetMin = Vector2.zero;
            _poiseFill.offsetMax = Vector2.zero;
            _poiseImage = _poiseFill.GetComponent<UnityEngine.UI.Image>();
        }

        public void SetKills(int kills, int quota)
        {
            if (_kills == null) return;
            _kills.gameObject.SetActive(quota > 0);
            // 規定数に届いたら「ボスへの道が開いた」合図に色を変える。
            _kills.text = kills >= quota ? $"撃破 {kills}　門が開いた" : $"撃破 {kills} / {quota}";
            _kills.color = kills >= quota ? UiTheme.Purified : UiTheme.Ink;
        }

        Text _musouKills;
        Image _musouBlessingProgress;

        public void SetMusouProgress(int kills, string text)
        {
            if (kills < 0)
            {
                if (_musouKills != null) _musouKills.gameObject.SetActive(false);
                return;
            }

            if (_musouKills == null)
            {
                // 拠点の目標に上書きされないよう、撃破数は独立した小さな表示にする。
                var canvas = GetComponentInParent<Canvas>();
                if (canvas == null && _kills != null) canvas = _kills.GetComponentInParent<Canvas>();
                if (canvas == null) return;
                var label = new GameObject("MusouKills", typeof(RectTransform), typeof(Text));
                _musouKills = label.GetComponent<Text>();
                var rect = _musouKills.rectTransform;
                rect.SetParent(canvas.transform, false);
                // 連撃を右下寄りに分け、右上の目標と撃破の領域を空ける。
                if (_comboRoot != null) _comboRoot.anchoredPosition = new Vector2(-56f, -125f);
                // 試作の撃破数は目標の下へ置き、左下の祝福一覧とは離す。
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-48f, -144f);
                _musouKills.alignment = TextAnchor.MiddleRight;
                rect.sizeDelta = new Vector2(300f, 34f);
                _musouKills.font = UiStyle.FontForLabel("撃破");
                _musouKills.fontSize = 20;
                _musouKills.horizontalOverflow = HorizontalWrapMode.Overflow;
                _musouKills.color = UiStyle.TextMain;
                _musouKills.raycastTarget = false;
                var track = new GameObject("BlessingTrack", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                track.rectTransform.SetParent(rect, false);
                track.rectTransform.anchorMin = track.rectTransform.anchorMax = track.rectTransform.pivot = new Vector2(1f, 0f);
                track.rectTransform.sizeDelta = new Vector2(150f, 3f);
                track.color = UiStyle.TextSub * new Color(1f, 1f, 1f, 0.45f);
                track.raycastTarget = false;
                _musouBlessingProgress = new GameObject("BlessingProgress", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                _musouBlessingProgress.rectTransform.SetParent(track.rectTransform, false);
                _musouBlessingProgress.rectTransform.anchorMin = Vector2.zero;
                _musouBlessingProgress.rectTransform.offsetMin = _musouBlessingProgress.rectTransform.offsetMax = Vector2.zero;
                _musouBlessingProgress.color = UiStyle.Pale;
                _musouBlessingProgress.raycastTarget = false;
            }

            _musouKills.gameObject.SetActive(true);
            // 2026-12-05：「撃破 123 ／ 500」→ エリア制の「エリア 2　残り 37」（場所・見た目は同じ、文言だけ）。
            _musouKills.text = text ?? "";
            if (_musouBlessingProgress != null)
                _musouBlessingProgress.rectTransform.anchorMax = new Vector2(TinkerTinker.Grunt.MusouRunRules.BlessingProgress(kills), 1f);
        }

        // ---------------------------------------------------------------- 無双の右上の石板（12-06 ユーザー採用 案 1「残りの数を大きな数字で」）
        // 前は「敵を倒して道を開け」が大きく、知りたい「エリア 1　残り 67」が小さかった。無双で知りたいのは残りの数なので、
        // 石板の中に琥珀の大きな数字（Cinzel）で出し、目標の文は石板の下に小さく置く。
        RectTransform _areaPanel;
        Text _areaLine, _areaNumber, _areaSuffix, _areaBig;
        const float AreaPanelW = 300f, AreaPanelH = 112f, AreaPanelRight = 48f, AreaPanelTop = 36f;

        public void SetMusouArea(string areaLine, string number, string suffix)
        {
            if (_areaPanel == null) BuildAreaPanel();
            if (_areaPanel == null) return;
            _areaPanel.gameObject.SetActive(true);
            _areaLine.text = areaLine ?? "";
            bool hasNumber = !string.IsNullOrEmpty(number);
            _areaNumber.gameObject.SetActive(hasNumber);
            _areaSuffix.gameObject.SetActive(hasNumber);
            _areaBig.gameObject.SetActive(!hasNumber);
            if (hasNumber)
            {
                if (_areaNumber.text != number && _areaNumber.text != "") _areaPop = 1f; // 減った瞬間に数字を少し弾ませる
                _areaNumber.text = number;
                _areaSuffix.text = suffix ?? "";
            }
            else _areaBig.text = suffix ?? "";
        }

        float _areaPop;

        void BuildAreaPanel()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var plate = UiTheme.NewImage(canvas.transform, "MusouAreaPanel", UiStyle.Sprite("stone_plate"), Color.white);
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1.5f;
            _areaPanel = plate.rectTransform;
            _areaPanel.anchorMin = _areaPanel.anchorMax = _areaPanel.pivot = Vector2.one;
            _areaPanel.anchoredPosition = new Vector2(-AreaPanelRight, -AreaPanelTop);
            _areaPanel.sizeDelta = new Vector2(AreaPanelW, AreaPanelH);
            var top = UiTheme.NewImage(_areaPanel, "TopLine", null, UiStyle.Silver); // 上の縁の鈍銀の彫り線
            top.rectTransform.anchorMin = new Vector2(0f, 1f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            top.rectTransform.offsetMin = new Vector2(10f, -9f);
            top.rectTransform.offsetMax = new Vector2(-10f, -7f);

            _areaLine = UiTheme.NewText(_areaPanel, "AreaLine", 18, UiStyle.TextSub, TextAnchor.UpperRight, UiTheme.Serif);
            PlaceTopRight(_areaLine.rectTransform, -18f, -14f, 260f, 26f);
            // 大きな数字：琥珀の Cinzel。右端は「体 残り」の左。
            _areaNumber = UiTheme.NewText(_areaPanel, "AreaNumber", 58, UiStyle.Amber, TextAnchor.LowerRight, UiStyle.Cinzel ?? UiTheme.SerifBold);
            PlaceTopRight(_areaNumber.rectTransform, -104f, -34f, 180f, 70f);
            var outline = _areaNumber.gameObject.AddComponent<Outline>();
            outline.effectColor = UiStyle.Outline;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            _areaSuffix = UiTheme.NewText(_areaPanel, "AreaSuffix", 20, UiStyle.TextMain, TextAnchor.LowerRight, UiTheme.Serif);
            PlaceTopRight(_areaSuffix.rectTransform, -18f, -70f, 90f, 30f);
            _areaBig = UiTheme.NewText(_areaPanel, "AreaBig", 34, UiStyle.TextMain, TextAnchor.LowerRight, UiTheme.Serif);
            PlaceTopRight(_areaBig.rectTransform, -18f, -44f, 260f, 50f);

            // 祝福までの進み（前は「エリア 2　残り 37」の文字の下にあった細い線）を石板の下の縁へ移す。
            var track = _musouKills != null ? _musouKills.transform.Find("BlessingTrack") as RectTransform : null;
            if (track != null)
            {
                track.SetParent(_areaPanel, false);
                track.anchorMin = track.anchorMax = track.pivot = new Vector2(1f, 0f);
                track.anchoredPosition = new Vector2(-18f, 10f);
                track.sizeDelta = new Vector2(AreaPanelW - 36f, 3f);
            }
            if (_musouKills != null) _musouKills.enabled = false; // 文字の表示は石板が担う

            // 目標の文（_kills）は石板の下に小さく。見出し「目標」と線は出さない（石板が見出しの代わり）。
            if (_kills != null)
            {
                _kills.rectTransform.anchoredPosition = new Vector2(-AreaPanelRight - 12f, -(AreaPanelTop + AreaPanelH + 8f));
                _objectivesSmall = true;
                if (!string.IsNullOrEmpty(_lastObjective)) _kills.text = StyleObjective(_lastObjective, true);
            }
            if (_objectiveLabel != null) _objectiveLabel.gameObject.SetActive(false);
            if (_objectiveLine != null) _objectiveLine.gameObject.SetActive(false);
        }

        void TickAreaPanel(float dt)
        {
            if (_areaNumber == null) return;
            _areaPop = Mathf.Max(0f, _areaPop - dt * 6f);
            float sc = 1f + 0.12f * _areaPop;
            _areaNumber.rectTransform.localScale = new Vector3(sc, sc, 1f);
        }

        bool _objectivesSmall;
        string _lastObjective;

        public void SetObjective(string text)
        {
            _lastObjective = text;
            if (_kills == null) return;
            bool show = !string.IsNullOrEmpty(text);
            _kills.gameObject.SetActive(show);
            if (!show) return;
            // 拠点ごとの行を並べるので、枠からはみ出しても切らずに下へ伸ばす。行ごとの色はリッチテキストで付ける。
            _kills.supportRichText = true;
            _kills.verticalOverflow = VerticalWrapMode.Overflow;
            _kills.horizontalOverflow = HorizontalWrapMode.Overflow;
            _kills.color = UiTheme.Dim;
            _kills.text = StyleObjective(text, _objectivesSmall);
        }

        public void SetSpirit(float ratio) { SetWidth(_spiritFill, Mathf.Clamp01(ratio)); ApplyOrbs(_spiritOrbs, ratio); }

        bool _musouFull;

        public void SetMusou(float ratio)
        {
            SetWidth(_musouFill, Mathf.Clamp01(ratio));
            ApplyMusou(ratio);
            _musouFull = ratio >= 0.999f;
            if (_musouGlyph != null) _musouGlyph.gameObject.SetActive(_musouFull);
            if (!_musouFull && _musouImage != null) _musouImage.color = MusouColor;
        }

        static readonly Color MusouColor = UiStyle.Amber; // 必殺＝琥珀（F1。旧い手置きのバーの色。今は非表示）

        // ---- 特殊ゲージの菱形（必殺ゲージの右。新しいバーは作らず、小さな菱形が本数ぶん灯る）。
        // 組み立ては CombatHudView.Style.cs の BuildSpecialPips。ここは見た目の更新だけ。
        Image[] _specialPipOutline;
        Image[] _specialPipFill;
        RectTransform[] _specialPipRoot;
        GlyphLine _specialHint;
        int _specialBars;
        float _specialPop; // 本数が増えた瞬間の弾み（1→0）

        public void SetSpecial(int bars, int maxBars, float partial, bool showHint)
        {
            if (_specialPipRoot == null) return;
            bool grew = bars > _specialBars;
            _specialBars = bars;
            if (grew) _specialPop = 1f;
            for (int i = 0; i < _specialPipRoot.Length; i++)
            {
                bool exists = i < maxBars;
                _specialPipRoot[i].gameObject.SetActive(exists);
                if (!exists) continue;
                bool lit = i < bars;
                // 灯った星は聖域光、次に溜まる 1 つだけ端数ぶん明るく、ほかは暗い鈍銀。
                var dim = new Color(UiStyle.SilverDim.r, UiStyle.SilverDim.g, UiStyle.SilverDim.b, 0.9f);
                var c = lit ? UiStyle.Pale : Color.Lerp(dim, UiStyle.Silver, i == bars ? Mathf.Clamp01(partial) : 0f);
                _specialPipFill[i].color = c;
            }
            LayoutSpecialPlate(maxBars, showHint && bars >= 1);
            if (_specialHint != null) _specialHint.gameObject.SetActive(showHint && bars >= 1);
        }

        void TickSpecialPips(float dt)
        {
            if (_specialPipRoot == null) return;
            _specialPop = Mathf.Max(0f, _specialPop - dt * 3.5f);
            for (int i = 0; i < _specialPipRoot.Length; i++)
            {
                // 本数が増えた瞬間、最後に灯った菱形だけ大きく弾む。
                float s = 1f + (i == _specialBars - 1 ? 0.7f * _specialPop * _specialPop : 0f);
                _specialPipRoot[i].localScale = new Vector3(s, s, 1f);
            }
        }

        // 連続ヒットの弾み（1→0 で元の大きさへ）と、区切りの光（1→0）。
        float _comboPop;
        float _comboPopScale;
        float _comboFlash;
        int _comboValue;

        public void SetCombo(int count)
        {
            if (_comboRoot == null) return;
            bool show = count >= 2;
            _comboRoot.gameObject.SetActive(show);
            if (count > _comboValue) { _comboPop = 1f; _comboPopScale = 0.35f; }
            _comboValue = count;
            if (!show) return;
            if (_comboCount != null) _comboCount.text = count.ToString();
            if (_comboLabel != null) _comboLabel.text = "ヒット";
        }

        public void SetComboTimer(float ratio) => SetWidth(_comboTimer, Mathf.Clamp01(ratio));

        public void PlayComboMilestone(int count)
        {
            _comboPop = 1f;
            _comboPopScale = 1.1f;  // 区切りは大きく弾む
            _comboFlash = 1f;
        }

        /// <summary>ヒット数の段階で色を変える（多いほど熱く）：白 → シアン → 金 → 赤橙。</summary>
        static Color ComboColor(int count)
        {
            if (count >= 200) return new Color(1f, 0.45f, 0.25f);
            if (count >= 100) return new Color(1f, 0.82f, 0.3f);
            if (count >= 50) return UiTheme.Cyan;
            return UiTheme.Warm;
        }

        // ---- 撃破時の見せ方（2026-11-16 試遊 4）：HP が 0 になって隠す時は、バーを 0 まで流して残し、少しして薄く消す。
        // 以前は撃破と同時に消していたので、最後の一撃で大きく減った帯が見えないまま消えた。
        Text _bossEpithet;
        CanvasGroup _bossFade;
        bool _bossFading;      // 撃破後の表示中
        float _bossFadeTimer;  // 実時間（ヒットストップ・スローでも進める）
        const float BossHoldSeconds = 1.0f, BossFadeSeconds = 0.4f;

        public void SetBossEpithet(string epithet)
        {
            if (_bossEpithet != null) _bossEpithet.text = epithet ?? "";
        }

        public void SetBossVisible(bool visible)
        {
            if (_bossRoot == null) return;
            if (_bossFade == null && _bossRoot != null)
            {
                _bossFade = _bossRoot.GetComponent<CanvasGroup>();
                if (_bossFade == null) _bossFade = _bossRoot.AddComponent<CanvasGroup>();
            }
            if (visible)
            {
                _bossFading = false;
                _bossFade.alpha = 1f;
                _bossRoot.SetActive(true);
                return;
            }
            // 倒した（HP が 0）なら 0 を見せてから消す。やり直し・戦闘取りやめ（HP が残っている）は即座に隠す。
            if (_boss.Target <= 0.001f && _bossRoot.activeSelf)
            {
                _bossFading = true;
                _bossFadeTimer = 0f;
                return;
            }
            _bossFading = false;
            _bossRoot.SetActive(false);
        }

        void TickBossFade(float dt)
        {
            if (!_bossFading) return;
            _bossFadeTimer += dt;
            float over = _bossFadeTimer - BossHoldSeconds;
            if (over > 0f) _bossFade.alpha = Mathf.Clamp01(1f - over / BossFadeSeconds);
            if (over >= BossFadeSeconds)
            {
                _bossFading = false;
                _bossRoot.SetActive(false);
                _bossFade.alpha = 1f;
            }
        }

        public void SetBossName(string bossName)
        {
            if (_bossName != null) _bossName.text = bossName;
        }

        void SetTarget(ref Bar bar, float ratio, RectTransform fill, RectTransform chip)
        {
            ratio = Mathf.Clamp01(ratio);
            if (ratio < bar.Target)
            {
                // 減った：チップは今の位置に残して、少し待ってから追いかけさせる。
                // 0 になる（撃破）時は待ちを短く・流れを速くして、バーが消える前に減りきるのを見せる（Animate が Target<=0 で加速）。
                bar.Wait = ratio <= 0.001f ? Mathf.Min(_chipDelay, 0.15f) : _chipDelay;
            }
            else
            {
                // 増えた（回復・復活）：チップも即座に合わせる（チップが本体より短いと表示が破綻するため）。
                bar.Chip = ratio;
            }
            bar.Target = ratio;
            SetWidth(fill, bar.Target);
            SetWidth(chip, bar.Chip);
        }

        // チップのアニメーションだけは毎フレーム必要（時間で追いかけるため）。ヒットストップ中も進むよう実時間で。
        void Update()
        {
            SyncThemeLabels();
            float dt = Time.unscaledDeltaTime;
            Animate(ref _player, _playerChip, dt);
            Animate(ref _boss, _bossChip, dt);
            TickBossFade(dt);
            TickHpShake(dt);
            TickFlameBar(dt);
            TickAreaPanel(dt);
            TickSpecialPips(dt);
            TickOrbs();
            TickControlGuide();

            // 連続ヒットの弾み（ease-out で元の大きさへ）と区切りの白い光。
            if (_comboRoot != null && _comboRoot.gameObject.activeSelf)
            {
                _comboPop = Mathf.Max(0f, _comboPop - dt * 6f);
                _comboFlash = Mathf.Max(0f, _comboFlash - dt * 1.5f);
                float s = 1f + _comboPopScale * _comboPop * _comboPop;
                _comboRoot.localScale = new Vector3(s, s, 1f);
                if (_comboCount != null) _comboCount.color = Color.Lerp(ComboColor(_comboValue), Color.white, _comboFlash);
            }

            // 無双ゲージが満タンの間は脈打つように光らせる（「撃てる」の合図）。
            if (_musouFull && _musouImage != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                _musouImage.color = Color.Lerp(MusouColor, new Color(1f, 1f, 0.85f), pulse);
            }
        }

        void Animate(ref Bar bar, RectTransform chip, float dt)
        {
            if (bar.Chip <= bar.Target) return;
            if (bar.Wait > 0f)
            {
                bar.Wait -= dt;
                return;
            }
            bar.Chip = Mathf.MoveTowards(bar.Chip, bar.Target, _chipSpeed * (bar.Target <= 0.001f ? 2.5f : 1f) * dt);
            SetWidth(chip, bar.Chip);
        }

        /// <summary>左端固定のまま、右端アンカーを割合の位置に置いて幅を変える。</summary>
        static void SetWidth(RectTransform rect, float ratio)
        {
            if (rect == null) return;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(ratio, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}

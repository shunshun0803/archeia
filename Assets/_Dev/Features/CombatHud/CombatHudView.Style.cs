using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// CombatHudView の見た目（デザイン D「静謐 × 古代機械」）。
    ///
    /// 【なぜコードで直すか】HUD の部品（PlayerHP・BossBar・Combo…）は 5 つのシーン（Dev・Hub・第 2〜4 章）に手で置いてあり、
    /// 見た目を変えるたびに全部のシーンを編集するのは大変で漏れも出る。そこで Awake の最後に 1 回、
    /// 位置・大きさ・色・書体・目盛り・ラベルをこのファイルでまとめて書き換える（シーンの配線はそのまま）。
    /// 挙動（チップ＝遅れて減る帯・体勢・コンボの弾み・マップの描き足し…）は本体の CombatHudView.cs のまま。
    ///
    /// 【レイアウトの基準】1920x1080、左上から (x, y)。モック mock_D.html の px をそのまま使う。
    /// </summary>
    public sealed partial class CombatHudView
    {
        Text _objectiveLabel;
        Image _objectiveLine;

        Transform Child(string name) => transform.Find(name);

        void ApplyTheme()
        {
            UiTheme.ApplySerif(transform);

            BuildPlayerGauges(); // 方向 A：真鍮枠の HP バー＋灯火の玉（気力・必殺）。ラベルと下敷きは廃止
            // ---- 聖骸（ボス・画面下の中央）：箱を置かず、神殿の石梁＋細い深紅 2 階調の溝＋緋の澱に侵された中央楔（mock_F2_boss）。
            var bossBar = Child("BossBar") as RectTransform;
            if (bossBar != null)
            {
                bossBar.anchorMin = bossBar.anchorMax = new Vector2(0.5f, 0f);
                bossBar.pivot = new Vector2(0.5f, 0f);
                bossBar.anchoredPosition = new Vector2(0f, 126f);
                bossBar.sizeDelta = new Vector2(1240f, 150f);
            }
            if (_bossFill != null)
            {
                var hp = (RectTransform)_bossFill.parent.parent; // Fill → Inner → HP
                hp.anchorMin = hp.anchorMax = new Vector2(0.5f, 0f);
                hp.pivot = new Vector2(0.5f, 0.5f);
                hp.sizeDelta = new Vector2(1060f, 14f);
                hp.anchoredPosition = new Vector2(0f, 34f);
                var track = hp.GetComponent<Image>();
                track.color = UiStyle.Slot;
                var edge = hp.gameObject.GetComponent<Outline>();
                if (edge == null) edge = hp.gameObject.AddComponent<Outline>();
                edge.effectColor = UiStyle.SilverDim;
                edge.effectDistance = new Vector2(1f, 1f);

                // 深紅 2 階調フラット（乾いた深紅：暗面 #7C1E29 / 明面 #BF3E4C / 芯 #EFA5AD）
                var bossFillImg = _bossFill.GetComponent<Image>();
                bossFillImg.color = UiStyle.Hex(0x7C1E29);
                if (_bossFill.Find("Hi") == null)
                    AddTwoTone(_bossFill, UiStyle.Hex(0xBF3E4C), UiStyle.Hex(0xEFA5AD), 0.42f);
                if (_bossChip != null) _bossChip.GetComponent<Image>().color = new Color(0.95f, 0.88f, 0.82f, 0.82f);
                AddTicks((RectTransform)_bossFill.parent);
                var ticksImg = _bossFill.parent.Find("Ticks")?.GetComponent<Image>();
                if (ticksImg != null) ticksImg.color = new Color(0.06f, 0.08f, 0.11f, 0.45f);

                if (bossBar != null)
                {
                    // 上辺の神殿石梁（左右端の深紅槍先＋中央の侵食ライン＋楔）
                    if (bossBar.Find("BossBeam") == null)
                    {
                        var beam = UiTheme.NewImage(bossBar, "BossBeam", null, UiStyle.Silver);
                        beam.rectTransform.anchorMin = beam.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        beam.rectTransform.sizeDelta = new Vector2(1180f, 1.5f);
                        beam.rectTransform.anchoredPosition = new Vector2(0f, 47f);

                        var stain = UiTheme.NewImage(bossBar, "BossStain", null, UiStyle.Hex(0x7C1E29));
                        stain.rectTransform.anchorMin = stain.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        stain.rectTransform.sizeDelta = new Vector2(440f, 2f);
                        stain.rectTransform.anchoredPosition = new Vector2(0f, 47f);

                        var tipL = UiTheme.NewImage(bossBar, "BossTipL", UiStyle.Sprite("rule_tip"), UiStyle.Danger);
                        tipL.rectTransform.anchorMin = tipL.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        tipL.rectTransform.sizeDelta = new Vector2(22f, 12f);
                        tipL.rectTransform.anchoredPosition = new Vector2(-598f, 47f);
                        tipL.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

                        var tipR = UiTheme.NewImage(bossBar, "BossTipR", UiStyle.Sprite("rule_tip"), UiStyle.Danger);
                        tipR.rectTransform.anchorMin = tipR.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        tipR.rectTransform.sizeDelta = new Vector2(22f, 12f);
                        tipR.rectTransform.anchoredPosition = new Vector2(598f, 47f);

                        var keystone = UiTheme.NewImage(bossBar, "BossKeystone", UiStyle.Sprite("star4"), UiStyle.Danger);
                        keystone.rectTransform.anchorMin = keystone.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        keystone.rectTransform.sizeDelta = new Vector2(22f, 22f);
                        keystone.rectTransform.anchoredPosition = new Vector2(0f, 47f);
                    }

                    // 下敷き：箱を置かずに文字とバーを浮かせる、下が濃く上へ薄れる暗幕。
                    if (bossBar.Find("BossShade") == null)
                    {
                        var img = UiTheme.NewImage(bossBar, "BossShade", UiSprites.BottomShade(), new Color(0.03f, 0.04f, 0.06f, 0.82f));
                        var srt = img.rectTransform;
                        srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0f);
                        srt.pivot = new Vector2(0.5f, 0f);
                        srt.sizeDelta = new Vector2(1560f, 210f);
                        srt.anchoredPosition = new Vector2(0f, -40f);
                        srt.SetAsFirstSibling();
                    }
                }
            }
            if (_bossName != null)
            {
                UiTheme.Style(_bossName, 38, UiStyle.TextMain);
                _bossName.alignment = TextAnchor.LowerCenter;
                var nrt = _bossName.rectTransform;
                nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0f);
                nrt.pivot = new Vector2(0.5f, 0f);
                nrt.sizeDelta = new Vector2(1120f, 50f);
                nrt.anchoredPosition = new Vector2(0f, 56f);
                var ol = _bossName.gameObject.GetComponent<Outline>();
                if (ol == null) ol = _bossName.gameObject.AddComponent<Outline>();
                ol.effectColor = UiStyle.Outline;
                ol.effectDistance = new Vector2(1.5f, -1.5f);
                if (bossBar != null && _bossEpithet == null)
                {
                    _bossEpithet = UiTheme.NewText(bossBar, "BossEpithet", 20, UiStyle.TextSub, TextAnchor.LowerCenter);
                    var eo = _bossEpithet.gameObject.AddComponent<Outline>();
                    eo.effectColor = UiStyle.Outline;
                    eo.effectDistance = new Vector2(1.2f, -1.2f);
                    var ert = _bossEpithet.rectTransform;
                    ert.anchorMin = ert.anchorMax = new Vector2(0.5f, 0f);
                    ert.pivot = new Vector2(0.5f, 0f);
                    ert.sizeDelta = new Vector2(1120f, 28f);
                    ert.anchoredPosition = new Vector2(0f, 108f);
                    _bossEpithet.text = "";
                }
            }

            // ---- 目標（右上）：ラベル＋回路線＋右揃えの一覧。
            if (_kills != null)
            {
                UiTheme.Style(_kills, 18, UiTheme.Dim);
                _kills.alignment = TextAnchor.UpperRight;
                _kills.lineSpacing = 1.7f;
                _kills.supportRichText = true;
                var krt = _kills.rectTransform;
                krt.anchorMin = krt.anchorMax = new Vector2(1f, 1f);
                krt.pivot = new Vector2(1f, 1f);
                krt.sizeDelta = new Vector2(640f, 420f); // 右揃えなので幅を広げても位置は変わらない（Noto Serif JP は字幅が広く、長い「決まりの様子」の行が 420 を超えた）
                krt.anchoredPosition = new Vector2(-64f, -84f);

                _objectiveLabel = UiTheme.NewText(transform, "ObjectiveLabel", 17, UiTheme.Dim, TextAnchor.UpperRight);
                var lrt = _objectiveLabel.rectTransform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(1f, 1f);
                lrt.pivot = new Vector2(1f, 1f);
                lrt.sizeDelta = new Vector2(420f, 26f);
                lrt.anchoredPosition = new Vector2(-64f, -50f);
                _objectiveLabel.text = "目標";
                _objectiveLine = UiTheme.NewCircuitLine(transform, "ObjectiveDivider", 420f, 0.76f);
                var drt = _objectiveLine.rectTransform;
                drt.anchorMin = drt.anchorMax = new Vector2(1f, 1f);
                drt.pivot = new Vector2(1f, 1f);
                drt.anchoredPosition = new Vector2(-64f, -76f);
            }

            // ---- コンボ（右）：大きな数字（Rajdhani）＋「ヒット」＋細い残り時間。
            if (_comboRoot != null)
            {
                if (_comboCount != null)
                {
                    UiTheme.Style(_comboCount, 96, UiTheme.Warm, UiTheme.NumberLight);
                    _comboCount.alignment = TextAnchor.UpperRight;
                    PlaceTopRight(_comboCount.rectTransform, -4f, 0f, 260f, 100f); // Rajdhani の数字は右端が 7px はみ出すので 4px 内へ
                }
                if (_comboLabel != null)
                {
                    UiTheme.Style(_comboLabel, 16, UiTheme.Dim);
                    _comboLabel.alignment = TextAnchor.UpperRight;
                    PlaceTopRight(_comboLabel.rectTransform, 0f, -96f, 200f, 24f);
                }
                if (_comboTimer != null)
                {
                    var back = (RectTransform)_comboTimer.parent;
                    PlaceTopRight(back, 0f, -128f, 150f, 3f);
                    back.GetComponent<Image>().color = UiTheme.Track;
                    _comboTimer.GetComponent<Image>().color = UiTheme.Warm;
                }
            }

            // ---- チュートリアル：見た目は TutorialView.Restyle が持つ（12-06：透けない石板に。ここで薄い暗幕に塗り直していたので外した）。

            // 残りの Text にもやわらかい影を（明るい背景の上でも読める）。
            foreach (var t in GetComponentsInChildren<Text>(true)) UiTheme.SoftShadow(t.gameObject);
        }

        /// <summary>目標の見出し・線を、一覧（_kills）の表示に合わせて出し入れする。</summary>
        void SyncThemeLabels()
        {
            if (_kills == null) return;
            bool on = _kills.gameObject.activeSelf && !_objectivesSmall; // 無双の石板がある時は見出しと線を出さない
            if (_objectiveLabel != null && _objectiveLabel.gameObject.activeSelf != on) _objectiveLabel.gameObject.SetActive(on);
            if (_objectiveLine != null && _objectiveLine.gameObject.activeSelf != on) _objectiveLine.gameObject.SetActive(on);
        }

        /// <summary>
        /// 目標の一覧のリッチテキストを D の色に直す（組み立ては BaseObjectiveText の純粋関数のまま＝テストはそのまま通る）。
        /// 先頭行（「拠点 1 / 3」）は少し大きく、白→生成り・水色→D のシアン・橙→くすんだ赤。
        /// </summary>
        static string StyleObjective(string text, bool small = false)
        {
            text = text.Replace("#FFFFFF", UiTheme.Hex(UiTheme.Ink))
                       .Replace("#80F2FF", UiTheme.Hex(UiTheme.Purified))
                       .Replace("#FF7A55", "#D6705F")
                       .Replace("#9AA3AD", UiTheme.Hex(UiTheme.Dim));
            int i = text.IndexOf('\n');
            string first = i < 0 ? text : text.Substring(0, i);
            string rest = i < 0 ? "" : text.Substring(i);
            // 無双の石板がある時は、目標の文は石板の下の小さな添え書き（主役は石板の残りの数）。
            if (small) return $"<color={UiTheme.Hex(UiTheme.Ink)}>{first}</color>{rest}";
            return $"<size=34><color={UiTheme.Hex(UiTheme.Warm)}>{first}</color></size>{rest}";
        }

        // ---------------------------------------------------------------- 部品

        /// <summary>
        /// ゲージ 1 本（枠・背景の黒板をやめ、細い薄白の溝に色の線）。親（PlayerHP など）の下の Inner/Chip/Fill を使い回して、
        /// 色・位置・大きさだけ直し、最前面に目盛りを重ねる。
        /// </summary>
        void StyleGauge(Transform bar, float x, float y, float w, float h, Color fill, Color chip)
        {
            if (bar == null) return;
            var rt = (RectTransform)bar;
            UiTheme.PlaceTopLeft(rt, x, y, w, h);
            var bg = bar.GetComponent<Image>();
            if (bg != null) bg.color = UiTheme.Track;
            var inner = bar.Find("Inner") as RectTransform;
            if (inner == null) return;
            inner.offsetMin = inner.offsetMax = Vector2.zero; // 内側の余白 2px をなくす（細い線なので）
            var f = inner.Find("Fill")?.GetComponent<Image>();
            if (f != null) f.color = fill;
            var c = inner.Find("Chip")?.GetComponent<Image>();
            if (c != null) c.color = chip;
            AddTicks(inner);
        }

        /// <summary>目盛り（20px ごとのごく薄い切れ目）を最前面に重ねる。</summary>
        static void AddTicks(RectTransform bar)
        {
            var ticks = UiTheme.NewImage(bar, "Ticks", UiSprites.Tick(), Color.white);
            ticks.type = Image.Type.Tiled;
            var trt = ticks.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            ticks.transform.SetAsLastSibling();
        }

        void Label(string text, float x, float y, int size, Color color)
        {
            var t = UiTheme.NewText(transform, "Label_" + text, size, color, TextAnchor.MiddleLeft);
            UiTheme.PlaceTopLeft(t.rectTransform, x, y, 48f, 24f);
            t.text = text;
        }

        static void PlaceTopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}

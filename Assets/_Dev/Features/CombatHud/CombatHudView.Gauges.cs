using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 左上のプレイヤーゲージ（UI 方向 F1「古代石碑・紋章」。mock_F1 の左上ブロックと同じ配置）。
    ///
    /// 【構成】HP＝石板（stone_plate）に溝（hp_frame）を掘り、琥珀の 2 階調のバーをはめる。左端に菱形の紋章（hp_cap_left）、右端に槍先（hp_tip_right）。
    ///   気力＝聖域光の菱形 5 つ（点灯数＝割合、端数の 1 つだけ暗く小さい）。
    ///   必殺＝細い石板の溝に琥珀のバー（満タンで芯の色 #FFE4B5 へ脈打つ）、右に R1 の円環紋章。
    ///   特殊ゲージ＝小さな石板に四芒星。1 本以上溜まって案内を出す間だけ、同じ板の中に「△ 長押し」の紋章と文字が伸びる。
    ///   ラベル（HP／気力／必殺）と Lv・経験値の行は出さない（数字ではなく形で読む）。
    /// 【データの流れは従来のまま】HP は Inner/Fill/Chip の幅（チップ＝遅れて減る帯）を本体 CombatHudView が駆動する。
    ///   気力・必殺は割合を受け取って菱形の点灯／バーの長さに変える。
    /// 【2 階調の塗り】Image は単色しか塗れないので、バーは「暗い琥珀の下地」の上に「明るい琥珀の上半分」「芯の細い線」を子として重ねる
    ///   （子は親の幅に追従するので、幅を変えるだけで 3 枚がそろって伸び縮みする）。
    /// </summary>
    public sealed partial class CombatHudView
    {
        // モックの座標（1920x1080・左上基準）をそのまま使う。
        const float PlateX = 50f, PlateY = 42f, PlateW = 436f, PlateH = 48f;
        const float GrooveX = 102f, GrooveY = 56f, GrooveW = 378f, GrooveH = 20f;
        const float PipRowY = 112f, PipX0 = 106f, PipStep = 32f;
        const float MusouY = 147f;

        Image[] _spiritOrbs;     // 気力：点灯した菱形（空の菱形の上に重ね、明るさと大きさで端数を表す）
        RectTransform _musouFx;  // 必殺：バーの塗り（anchorMax.x＝割合）
        Image _musouBase, _musouHi, _musouCore;
        GlyphLine _musouGlyph;
        RectTransform _specialPlate;
        float _specialStarsW;

        // ---------------------------------------------------------------- 命火の燃える HP バー（案 A「燃える芯」）
        // 2026-12-05 ユーザー「端から炎が燃え広がっていくように光らせて燃やす。今は炎感がない」。
        // 見た目は 1 枚のシェーダー（Resources/UiFx/FlameBar.shader）：本体の炎の流れ・燃えている端の白熱・上へ立つ舌・火の粉・燃えた跡の熾き。
        // 表示の端（_flameShown）：減る時は即座に（残りの量がはっきり読める＝時間で減る命）、
        //   増える時（撃破・種火・復活）は【燃え広がりの速さ】で右へ伸ばし、その間は端を強く光らせる＝炎が燃え広がって満ちるのが見える。
        Image _flameBar;
        Material _flameMat;
        float _flameIgniteWait;
        const float FlameIgniteDelay = 2.5f;     // 始まりの燃え広がりを、暗転が明けるまで待つ秒（実時間）
        float _flameShown, _flameSpread, _flameFlash, _flameHeat, _flameHeatShown;
        float _flameChunk, _flameChunkFrom, _flameLow;
        // 十の石室（12-06 ユーザー採用 案 A「1 本の長方形は素人っぽい」）：1 マス＝1 割。マスが 1 つ尽きた瞬間に、そのマスが燃え上がって消える。
        const int FlameSegments = 10;             // 下の縁の刻みの数（1 割ごと）
        const float FlameTipLength = 1.1f;        // 【棒の先の長さ】右端が尖る長さ（バーの高さ単位）
        const float FlameCellLostSeconds = 0.5f; // 【マスが尽きる演出の長さ】
        int _flameCells = -1;
        float _flameCellLost;
        const float FlameSpreadPerSecond = 1.4f; // 【燃え広がりの速さ】割合/秒：空から満タンまで約 0.7 秒（12-06「戻りは速く強く走らせる」）
        const float FlameFlashDrop = 0.02f;     // 【被弾の閃き】一度にこれ以上減ったら端が緋に閃き、失った分が千切れて飛ぶ
        const float FlameChunkSeconds = 0.55f;  // 【千切れの長さ】燃えかすが飛んで落ちるまでの秒
        const float FlameBarTop = 0.5f;         // 板のうちバーが占める下側の割合（上は炎の舌と火の粉の余白＝板の枠の外まで舌が立つ）
        // 低火の消えかけ（ろうそくの途切れと煙）が始まる割合と、最大になる割合。始まりは低火の境目（LifeFlameRules.LowFlame）にそろえる。
        const float FlameSputterFull = 0.08f;
        static readonly int FillId = Shader.PropertyToID("_Fill"), HeatId = Shader.PropertyToID("_Heat"),
            SpreadId = Shader.PropertyToID("_Spread"), FlashId = Shader.PropertyToID("_Flash"),
            BarTopId = Shader.PropertyToID("_BarTop"), AspectId = Shader.PropertyToID("_Aspect"),
            ChunkId = Shader.PropertyToID("_Chunk"), ChunkFromId = Shader.PropertyToID("_ChunkFrom"), LowId = Shader.PropertyToID("_Low"),
            ShapeId = Shader.PropertyToID("_Shape"), TaperId = Shader.PropertyToID("_Taper"), TicksId = Shader.PropertyToID("_Ticks"),
            SegmentsId = Shader.PropertyToID("_Segments"), CellLostId = Shader.PropertyToID("_CellLost"), CellLostIdxId = Shader.PropertyToID("_CellLostIdx");

        // ---------------------------------------------------------------- 乱れの段（2026-12-06 ユーザー採用 案 C「段ごとに 1 つずつ足す」）
        // 以前はバーの右に灯皿を 3 つ並べて数で見せていた（案 A「三つの灯」）。ユーザー「アイコンではなく命火の燃焼エフェクトで差を」
        // ＋「5 段ぐらい」で、印は外し、命火のバーそのものの燃え方で 5 段を見せる（FlameBar.shader の _Unrest）：
        //   1 舌が高く立つ／2 火の粉が散る／3 緋へ／4 黒い煙と震え／5 白熱の芯と赤く脈打つ外枠。段ごとに要素が 1 つ増える＝数えられる。
        int _unrest;
        float _unrestShown;   // シェーダーへ渡す段（0..5。段の値へなめらかに寄せる＝要素がふっと現れる・消える）
        float _unrestFlare;   // 積もった瞬間の燃え上がり（1→0）
        static readonly int UnrestId = Shader.PropertyToID("_Unrest"), UnrestFlareId = Shader.PropertyToID("_UnrestFlare");
        // 【段の移り変わりの速さ】段／秒：積もる時は 0.25 秒で次の段へ（すぐ分かる）、鎮まる時は 0.6 秒かけて静まる（「鎮まった」が見える）。
        const float UnrestRisePerSecond = 4f, UnrestCalmPerSecond = 1.7f;
        // 【積もった瞬間の燃え上がりの長さ】秒。
        const float UnrestFlareSeconds = 0.5f;

        // 命火の時の HP 板の太さ（12-06「バーを今の 2 倍の太さに」）。上へ 12px・下へ 8px 広げる＝下の気力の列（上端 100px）に当たらない。
        const float FlameGrowUp = 12f, FlameGrowDown = 8f;

        public void SetFlameMode(bool on)
        {
            if (!on || _flameBar != null) return;
            var shader = Resources.Load<Shader>("UiFx/FlameBar");
            var hp = Child("PlayerHP");
            if (shader == null || hp == null) return;

            // ---- HP の板・溝・紋章・槍先を太く組み直す（バーは溝の高さ 20 → 40）。
            float grow = FlameGrowUp + FlameGrowDown;
            float gy = GrooveY - FlameGrowUp, gh = GrooveH + grow;
            float midY = gy + gh * 0.5f;
            if (Child("HpPlate") is RectTransform plate) UiTheme.PlaceTopLeft(plate, PlateX, PlateY - FlameGrowUp, PlateW, PlateH + grow);
            if (Child("HpSlot") is RectTransform slot) UiTheme.PlaceTopLeft(slot, GrooveX - 4f, gy - 4f, GrooveW + 8f, gh + 8f);
            UiTheme.PlaceTopLeft((RectTransform)hp, GrooveX + 1f, gy + 1f, GrooveW - 2f, gh - 2f);
            if (Child("HpCapLeft") is RectTransform cap) UiTheme.PlaceTopLeft(cap, 74f - 33f, midY - 33f, 66f, 66f);
            if (Child("HpCapRight") is RectTransform tip) UiTheme.PlaceTopLeft(tip, PlateX + PlateW - 10f, midY - 30f, 34f, 60f);
            _shakeParts = null; // 揺れの基準位置を組み直した後の位置で取り直す

            _flameMat = new Material(shader);
            float barW = GrooveW - 2f, barH = gh - 2f;
            float h = barH / FlameBarTop;
            _flameBar = UiTheme.NewImage(transform, "FlameBar", null, Color.white);
            _flameBar.material = _flameMat;
            _flameBar.raycastTarget = false;
            UiTheme.PlaceTopLeft(_flameBar.rectTransform, GrooveX + 1f, gy + 1f - (h - barH), barW, h);
            _flameBar.transform.SetSiblingIndex(hp.GetSiblingIndex() + 1); // バーの上、左の紋章・右の槍先の下
            _flameMat.SetFloat(BarTopId, FlameBarTop);
            _flameMat.SetFloat(AspectId, barW / barH);
            // 12-06 ユーザー採用「b と c の合体で端っこから燃えていく感じに」：仕切り（十の石室）をやめ、1 本の尖った棒＋下の縁の刻みに。
            // 外枠はシェーダーが棒の形で描くので、四角い溝（HpSlot）と右の槍先（HpCapRight）は隠す。
            _flameMat.SetFloat(SegmentsId, 0f);
            _flameMat.SetFloat(ShapeId, 1f);
            _flameMat.SetFloat(TaperId, FlameTipLength);
            _flameMat.SetFloat(TicksId, FlameSegments);
            if (Child("HpSlot") is RectTransform slotRt && slotRt.GetComponent<Graphic>() is Graphic slotG) slotG.enabled = false;
            if (Child("HpCapRight") is RectTransform tipRt && tipRt.GetComponent<Graphic>() is Graphic tipG) tipG.enabled = false;
            // 元の琥珀のバーとチップは隠す（チップは「時間で減り続ける」と常に追いかけて白い帯が出続けるため。燃えた跡は熾きが担う）。
            foreach (var g in hp.GetComponentsInChildren<Graphic>(true)) g.enabled = false;
            _flameShown = 0f; // 始まりは左から燃え広がって満ちる（暗転が明けてから見えるよう少し待つ）
            _flameIgniteWait = FlameIgniteDelay;


            // 左上の見やすさの順（12-06 ユーザー採用 案 1）：命火（太い炎の 10 マス）を主役に、必殺は淡い金にして炎の色と分ける。
            _musouPale = true;
            SetMusouTint(0f);
            if (Child("MusouStar") is RectTransform star && star.GetComponent<Image>() is Image si) si.color = UiStyle.AmberCore;
        }

        bool _musouPale; // 命火の時：必殺を淡い金（芯の色）に（命火の炎と同じ琥珀で紛らわしかった）

        public void SetFlameHeat(float heat) => _flameHeat = Mathf.Clamp01(heat);

        /// <summary>乱れの数（0..5）。増えた瞬間はバーの端が燃え上がる。段の見た目は TickFlameBar で寄せる。</summary>
        public void SetUnrest(int unrest)
        {
            if (unrest > _unrest) _unrestFlare = 1f;
            _unrest = unrest;
        }

        void TickFlameBar(float dt)
        {
            if (_flameMat == null) return;
            float target = _player.Target;
            if (_flameIgniteWait > 0f) { _flameIgniteWait -= dt; target = 0f; }
            if (target <= _flameShown) _flameShown = target;
            else
            {
                _flameShown = Mathf.Min(target, _flameShown + FlameSpreadPerSecond * dt);
                _flameSpread = 1f;
            }
            _flameSpread = Mathf.Max(0f, _flameSpread - dt * 2.5f);
            _flameFlash = Mathf.Max(0f, _flameFlash - dt * 3f);
            _flameChunk = Mathf.Max(0f, _flameChunk - dt / FlameChunkSeconds);
            _flameHeatShown = Mathf.MoveTowards(_flameHeatShown, _flameHeat, dt * 2f); // 色は 0.5 秒かけて移る
            float low = _flameIgniteWait > 0f ? 0f : Mathf.InverseLerp(TinkerTinker.LifeFlame.LifeFlameRules.LowFlame, FlameSputterFull, _flameShown);
            _flameLow = Mathf.MoveTowards(_flameLow, low, dt * 2f);
            _flameMat.SetFloat(FillId, _flameShown);
            _flameMat.SetFloat(SpreadId, _flameSpread);
            _flameMat.SetFloat(FlashId, _flameFlash);
            _flameMat.SetFloat(HeatId, _flameHeatShown);
            _flameMat.SetFloat(ChunkId, _flameChunk);
            _flameMat.SetFloat(ChunkFromId, _flameChunkFrom);
            _flameMat.SetFloat(LowId, _flameLow);
            // マスが 1 つ尽きた瞬間（表示の量が区切りをまたいで減った）：そのマスを燃え上がらせて消す。増える時は何もしない。
            int cells = Mathf.CeilToInt(_flameShown * FlameSegments - 1e-4f);
            if (_flameCells >= 0 && cells < _flameCells && _flameIgniteWait <= 0f)
            {
                _flameCellLost = 1f;
                _flameMat.SetFloat(CellLostIdxId, cells); // 尽きたマス（0 始まり）＝新しいマスの数と同じ番号
            }
            _flameCells = cells;
            _flameCellLost = Mathf.Max(0f, _flameCellLost - dt / FlameCellLostSeconds);
            _flameMat.SetFloat(CellLostId, _flameCellLost);
            // 乱れの段：積もる時は速く、鎮まる時はゆっくり寄せる。
            float rate = _unrest > _unrestShown ? UnrestRisePerSecond : UnrestCalmPerSecond;
            _unrestShown = Mathf.MoveTowards(_unrestShown, _unrest, dt * rate);
            _unrestFlare = Mathf.Max(0f, _unrestFlare - dt / UnrestFlareSeconds);
            _flameMat.SetFloat(UnrestId, _unrestShown);
            _flameMat.SetFloat(UnrestFlareId, _unrestFlare);
        }


        /// <summary>被弾で一度に減った時：失った区間（前の表示の端 → 新しい量）を千切れさせて燃えかすを飛ばす。</summary>
        void StartFlameChunk()
        {
            if (_flameMat == null) return;
            _flameFlash = 1f;
            _flameChunkFrom = Mathf.Max(_flameShown, _flameChunk > 0f ? _flameChunkFrom : 0f);
            _flameChunk = 1f;
        }

        void BuildPlayerGauges()
        {
            // 旧い手置きのバーと下敷きは隠す（挙動の配線は残す）。
            foreach (var n in new[] { "PlayerGaugeShade", "PlayerSpirit", "PlayerMusou" })
            {
                var c = Child(n);
                if (c != null) c.gameObject.SetActive(false);
            }

            // ---- HP：石板＋溝＋琥珀のバー＋紋章＋槍先
            var plate = UiTheme.NewImage(transform, "HpPlate", UiStyle.Sprite("stone_plate"), Color.white);
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1.5f;
            UiTheme.PlaceTopLeft(plate.rectTransform, PlateX, PlateY, PlateW, PlateH);
            plate.transform.SetAsFirstSibling();

            var groove = UiTheme.NewImage(transform, "HpSlot", UiStyle.Sprite("hp_frame"), Color.white);
            groove.type = Image.Type.Sliced;
            groove.pixelsPerUnitMultiplier = 1.4f;
            UiTheme.PlaceTopLeft(groove.rectTransform, GrooveX - 4f, GrooveY - 4f, GrooveW + 8f, GrooveH + 8f);
            groove.transform.SetSiblingIndex(1);

            var hp = Child("PlayerHP");
            if (hp != null)
            {
                UiTheme.PlaceTopLeft((RectTransform)hp, GrooveX + 1f, GrooveY + 1f, GrooveW - 2f, GrooveH - 2f);
                var bg = hp.GetComponent<Image>();
                if (bg != null) bg.color = new Color(0f, 0f, 0f, 0f); // 背景は溝が担う
                var inner = hp.Find("Inner") as RectTransform;
                if (inner != null)
                {
                    inner.offsetMin = inner.offsetMax = Vector2.zero;
                    var f = inner.Find("Fill")?.GetComponent<Image>();
                    if (f != null)
                    {
                        f.color = UiStyle.AmberDark;
                        AddTwoTone(f.rectTransform, UiStyle.Amber, UiStyle.AmberCore, 0.45f);
                    }
                    var ch = inner.Find("Chip")?.GetComponent<Image>();
                    if (ch != null) ch.color = UiStyle.Chip;
                }
                hp.SetAsLastSibling();
            }

            var cap = UiTheme.NewImage(transform, "HpCapLeft", UiStyle.Sprite("hp_cap_left"), Color.white);
            UiTheme.PlaceTopLeft(cap.rectTransform, 74f - 28f, 66f - 28f, 56f, 56f);
            var tip = UiTheme.NewImage(transform, "HpCapRight", UiStyle.Sprite("hp_tip_right"), Color.white);
            UiTheme.PlaceTopLeft(tip.rectTransform, PlateX + PlateW - 8f, 66f - 22f, 28f, 44f);

            // ---- 気力：聖域光の菱形 5 つ（HP の溝の下、細い鈍銀の横軸の上）
            var axis = UiTheme.NewImage(transform, "SpiritAxis", null, new Color(UiStyle.SilverDim.r, UiStyle.SilverDim.g, UiStyle.SilverDim.b, 0.9f));
            UiTheme.PlaceTopLeft(axis.rectTransform, PipX0 - 10f, PipRowY - 0.6f, 186f, 1.2f);
            _spiritOrbs = BuildPipRow("Spirit", PipX0, PipRowY, 5, 18f, 24f, PipStep);

            // ---- 必殺：細い石板＋琥珀のバー＋R1
            BuildMusouMeter(MusouY);
            // ---- 特殊ゲージ：小さな石板＋四芒星
            BuildSpecialPips(72f, 174f);
        }

        /// <summary>Image の子に「明るい上半分」と「芯の細い線」を重ねて 2 階調に見せる（親の幅にそろって伸縮する）。</summary>
        Image[] AddTwoTone(RectTransform bar, Color hi, Color core, float hiFrom)
        {
            var h = UiTheme.NewImage(bar, "Hi", null, hi);
            h.rectTransform.anchorMin = new Vector2(0f, hiFrom);
            h.rectTransform.anchorMax = new Vector2(1f, 1f);
            h.rectTransform.offsetMin = h.rectTransform.offsetMax = Vector2.zero;
            var c = UiTheme.NewImage(bar, "Core", null, core);
            c.rectTransform.anchorMin = new Vector2(0f, 0.7f);
            c.rectTransform.anchorMax = new Vector2(1f, 0.86f);
            c.rectTransform.offsetMin = c.rectTransform.offsetMax = Vector2.zero;
            return new[] { h, c };
        }

        void BuildMusouMeter(float yCenter)
        {
            // mock_F2_boss：分厚い箱プレートを廃し、上辺の細い鈍銀線＋スリムな暗石溝＋左の灯星＋右の R1 円環に絞る。
            const float gx = 102f, gw = 224f, gh = 11f;
            var beam = UiTheme.NewImage(transform, "MusouBeam", null, UiStyle.SilverDim);
            UiTheme.PlaceTopLeft(beam.rectTransform, gx - 2f, yCenter - gh * 0.5f - 6f, gw + 8f, 1.1f);

            var slot = UiTheme.NewImage(transform, "MusouSlot", UiStyle.Sprite("musou_frame"), Color.white);
            slot.type = Image.Type.Sliced;
            slot.pixelsPerUnitMultiplier = 1.4f;
            UiTheme.PlaceTopLeft(slot.rectTransform, gx - 3f, yCenter - gh * 0.5f - 3f, gw + 6f, gh + 6f);

            var area = UiTheme.NewRect(transform, "MusouArea");
            UiTheme.PlaceTopLeft(area, gx, yCenter - gh * 0.5f, gw, gh);
            _musouFx = UiTheme.NewRect(area, "Fill");
            _musouFx.anchorMin = Vector2.zero;
            _musouFx.anchorMax = new Vector2(0f, 1f);
            _musouFx.offsetMin = _musouFx.offsetMax = Vector2.zero;
            _musouBase = _musouFx.gameObject.AddComponent<Image>();
            _musouBase.color = UiStyle.AmberDark;
            _musouBase.raycastTarget = false;
            var tone = AddTwoTone(_musouFx, UiStyle.Amber, UiStyle.AmberCore, 0.45f);
            _musouHi = tone[0];
            _musouCore = tone[1];

            // 左の灯星（四芒星・琥珀）
            var star = UiTheme.NewImage(transform, "MusouStar", UiStyle.Sprite("star4"), UiStyle.Amber);
            star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0f, 1f);
            star.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            star.rectTransform.sizeDelta = new Vector2(20f, 20f);
            star.rectTransform.anchoredPosition = new Vector2(84f, -yCenter);

            // 満タンの時だけ R1 の円環紋章（デバイスに追従）。シーンに置いてある旧い案内の文字は使わない。
            if (_musouReady != null) _musouReady.transform.localScale = Vector3.zero;
            _musouGlyph = GlyphLine.Create(transform, "MusouGlyph", 22, UiStyle.TextMain);
            _musouGlyph.Set("[RB / V]");
            var grt = (RectTransform)_musouGlyph.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0f, 1f);
            grt.pivot = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = new Vector2(gx + gw + 28f, -yCenter);
            _musouGlyph.gameObject.SetActive(false);
        }

        /// <summary>菱形の列（x＝先頭の菱形の左端、step＝間隔）。w×h は 1 個の大きさ。空の菱形の上に点灯の菱形を重ねる。</summary>
        Image[] BuildPipRow(string name, float x, float yCenter, int count, float w, float h, float step)
        {
            var row = UiTheme.NewRect(transform, name + "Pips");
            UiTheme.PlaceTopLeft(row, 0f, 0f, 1f, 1f);
            var fills = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var slot = UiTheme.NewImage(row, "Pip" + i, UiStyle.Sprite("pip_empty"), Color.white);
                slot.rectTransform.anchorMin = slot.rectTransform.anchorMax = new Vector2(0f, 1f);
                slot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                slot.rectTransform.anchoredPosition = new Vector2(x + step * i + w * 0.5f, -yCenter);
                slot.rectTransform.sizeDelta = new Vector2(w, h);
                var full = UiTheme.NewImage(slot.transform, "Full", UiStyle.Sprite("pip_full"), new Color(1f, 1f, 1f, 0f));
                full.rectTransform.anchorMin = Vector2.zero;
                full.rectTransform.anchorMax = Vector2.one;
                full.rectTransform.offsetMin = full.rectTransform.offsetMax = Vector2.zero;
                fills[i] = full;
            }
            return fills;
        }

        /// <summary>割合 → 菱形の点灯。i 個目は (ratio×個数 − i) を 0..1 に丸めた明るさ（端数の 1 つだけ中間＝暗く小さい）。</summary>
        static void ApplyOrbs(Image[] orbs, float ratio)
        {
            if (orbs == null) return;
            ratio = Mathf.Clamp01(ratio);
            for (int i = 0; i < orbs.Length; i++)
            {
                float a = Mathf.Clamp01(ratio * orbs.Length - i);
                // 端数の菱形は 0.25..1 に（まったく灯らない菱形との差が見えるように）
                orbs[i].color = new Color(1f, 1f, 1f, a <= 0.001f ? 0f : Mathf.Lerp(0.25f, 1f, a));
                float sc = a >= 0.999f ? 1f : Mathf.Lerp(0.6f, 0.9f, a); // 端数は小さい
                orbs[i].rectTransform.localScale = new Vector3(sc, sc, 1f);
            }
        }

        /// <summary>必殺：バーは割合どおり。満タンの脈動は TickOrbs。</summary>
        void ApplyMusou(float ratio)
        {
            ratio = Mathf.Clamp01(ratio);
            if (_musouFx != null) _musouFx.anchorMax = new Vector2(ratio, 1f);
            if (ratio < 0.999f) SetMusouTint(0f);
        }

        /// <summary>満タンの脈動（0..1）。琥珀の 2 階調を芯の色 #FFE4B5 へ寄せる。</summary>
        void SetMusouTint(float k)
        {
            if (_musouBase == null) return;
            if (_musouPale)
            {
                // 淡い金：地は芯の色を少し沈めた金、上半分は芯の色、満タンで白へ寄る。
                var deep = new Color(0.78f, 0.66f, 0.45f);
                _musouBase.color = Color.Lerp(deep, UiStyle.AmberCore, k * 0.7f);
                _musouHi.color = Color.Lerp(UiStyle.AmberCore, Color.white, k);
                _musouCore.color = Color.Lerp(Color.white, Color.white, k);
                return;
            }
            _musouBase.color = Color.Lerp(UiStyle.AmberDark, UiStyle.Amber, k * 0.7f);
            _musouHi.color = Color.Lerp(UiStyle.Amber, UiStyle.AmberCore, k);
            _musouCore.color = Color.Lerp(UiStyle.AmberCore, Color.white, k * 0.6f);
        }

        void BuildSpecialPips(float x, float y)
        {
            // mock_F2_boss：分厚い箱プレートを廃し、下辺の極細鈍銀線＋四芒星＋案内の軽やかな構図にする。
            const int count = 3;
            const float size = 20f, gap = 25f, plateH = 30f;
            _specialStarsW = 18f + gap * 2f + size;
            var plate = UiTheme.NewImage(transform, "SpecialPlate", null, Color.clear);
            plate.enabled = false; // 参照だけ維持（SetSpecial の幅更新で下線と連動）
            _specialPlate = plate.rectTransform;
            UiTheme.PlaceTopLeft(_specialPlate, x, y, _specialStarsW, plateH);
            var underline = UiTheme.NewImage(_specialPlate, "SpecialUnderline", null, UiStyle.SilverDim);
            underline.rectTransform.anchorMin = new Vector2(0f, 0f);
            underline.rectTransform.anchorMax = new Vector2(1f, 0f);
            underline.rectTransform.pivot = new Vector2(0.5f, 0f);
            underline.rectTransform.sizeDelta = new Vector2(0f, 1.1f);
            underline.rectTransform.anchoredPosition = Vector2.zero;

            var root = UiTheme.NewRect(transform, "SpecialPips");
            UiTheme.PlaceTopLeft(root, 0f, 0f, 1f, 1f);
            _specialPipRoot = new RectTransform[count];
            _specialPipFill = new Image[count];
            _specialPipOutline = new Image[count];
            float cy = y + plateH * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var holder = UiTheme.NewRect(root, "Pip" + i);
                holder.anchorMin = holder.anchorMax = new Vector2(0f, 1f);
                holder.pivot = new Vector2(0.5f, 0.5f); // 弾みは中心から
                holder.sizeDelta = new Vector2(size, size);
                holder.anchoredPosition = new Vector2(x + 18f + gap * i + size * 0.5f - 6f, -cy);
                var fill = UiTheme.NewImage(holder, "Fill", UiStyle.Sprite("star4"), UiStyle.SilverDim);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                _specialPipRoot[i] = holder;
                _specialPipFill[i] = fill;
                _specialPipOutline[i] = null;
                holder.gameObject.SetActive(i < 2);
            }
            // 案内：1 本以上溜まっている時だけ（CombatHudPresenter が最初の数回に絞る）。同じ板の中、星の列のすぐ右。
            // 位置は最大本数ぶんの列の右端で固定（本数が増減しても動かさない）。板は SetSpecial が伸ばす。
            _specialHint = GlyphLine.Create(root, "SpecialHint", 22, UiStyle.TextMain);
            _specialHint.Set("[△ / E] 長押し：強化特殊"); // 12-06 何が起きるかまで書く（「長押し」だけでは分からなかった）
            var hrt = (RectTransform)_specialHint.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 0.5f);
            hrt.anchoredPosition = new Vector2(x + 18f + gap * 2f + size + 12f, -cy);
            _specialHint.gameObject.SetActive(false);
            var divider = UiTheme.NewImage(root, "SpecialDivider", null, new Color(UiStyle.SilverDim.r, UiStyle.SilverDim.g, UiStyle.SilverDim.b, 0.95f));
            UiTheme.PlaceTopLeft(divider.rectTransform, x + 18f + gap * 2f + size + 2f, cy - 9f, 1.2f, 18f);
            divider.gameObject.SetActive(false);
            _specialDivider = divider.gameObject;
        }

        GameObject _specialDivider;

        /// <summary>特殊の板の幅：星の列の分。案内を出す間は、右へ紋章と文字のぶんだけ伸ばす（同じ板の中に収める）。</summary>
        void LayoutSpecialPlate(int maxBars, bool hint)
        {
            if (_specialPlate == null) return;
            float starsW = 18f + 26f * Mathf.Max(0, maxBars - 1) + 22f;
            _specialStarsW = starsW;
            float w = hint ? starsW + 12f + 236f : starsW; // 案内の文「長押し：強化特殊」の幅
            _specialPlate.sizeDelta = new Vector2(w, _specialPlate.sizeDelta.y);
            if (_specialHint != null)
            {
                var hrt = (RectTransform)_specialHint.transform;
                hrt.anchoredPosition = new Vector2(_specialPlate.anchoredPosition.x + starsW + 12f, hrt.anchoredPosition.y);
            }
            if (_specialDivider != null)
            {
                var drt = (RectTransform)_specialDivider.transform;
                drt.anchoredPosition = new Vector2(_specialPlate.anchoredPosition.x + starsW + 2f, drt.anchoredPosition.y);
                _specialDivider.SetActive(hint);
            }
        }

        /// <summary>必殺バーの満タンの脈動（満タンの間だけ、毎フレーム）。</summary>
        void TickOrbs()
        {
            if (_musouFx == null || !_musouFull) return;
            SetMusouTint(0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
        }
    }
}

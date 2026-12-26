using TinkerTinker.UiKit;
using System.Collections.Generic;
using TinkerTinker.CombatHud;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Navigation
{
    /// <summary>道しるべ View の抽象（Presenter はこれ越しに場所を読み、表示する物を渡す）。</summary>
    public interface INavigationView
    {
        IReadOnlyList<Vector3> BasePositions { get; }
        IReadOnlyList<Vector3> BonfirePositions { get; }
        IReadOnlyList<bool> BonfireLit { get; }
        bool HasGate { get; }
        Vector3 GatePosition { get; }
        Vector3 PlainCenter { get; }
        bool HasPlain { get; }
        /// <summary>武将の今の位置（シーンに武将がいなければ false）。</summary>
        bool TryGetGeneralPosition(out Vector3 position);

        /// <summary>今フレームの道しるべ（毎フレーム渡す。中身は Presenter が使い回すリスト）。</summary>
        void SetTargets(IReadOnlyList<NavTarget> targets);

        /// <summary>プレイヤーの今の位置（地図を描き足す・目印が分かったかの判定）。</summary>
        Vector3 PlayerPosition { get; }
        /// <summary>地図のエリアの輪（x,z,半径）と道の線分（x0,z0,x1,z1）。</summary>
        Vector4[] MapAreas { get; }
        Vector4[] MapSegments { get; }
        /// <summary>地図で見えている輪・道（見えていない物は描かない）。</summary>
        void SetMapRevealed(IReadOnlyList<bool> areas, IReadOnlyList<bool> segments);
    }

    /// <summary>
    /// 道しるべ（画面の端の矢印・画面上の印）と地図の表示（シーンの `Navigation` に付ける）。
    ///
    /// 【UI はコードで組み立てる】GameFlowView と同じく Awake で自前の Canvas を作る（配線漏れが無い）。
    /// 丸・輪・三角の絵（スプライト）も起動時にコードで描く＝画像ファイルを用意しなくてよい。
    ///
    /// 【描くタイミング】カメラ（Cinemachine）は LateUpdate で動くので、それより後（実行順 1000）に位置を合わせる
    ///  （先に合わせると 1 フレーム前のカメラで計算して矢印が揺れる）。
    ///
    /// 【地図】北（+Z）が上の固定の地図で、初期エリア → 平原 → ボス部屋の一本道を丸ごと収める（`_mapCenter`・`_mapHalfExtent`）。
    ///  背景にエリアの輪（`_mapAreas`）と道（`_mapPath`）を描き、その上に灯火台・拠点・武将・門・プレイヤーの向きを重ねる。
    ///  TODO: 広いフィールドにするならプレイヤー中心で回る地図に変える（今は一本道が全部入る大きさなので固定）。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class NavigationView : MonoBehaviour, INavigationView
    {
        [Header("参照（組み立てツール／Inspector で割り当て）")]
        [SerializeField] Camera _camera;
        [SerializeField] Transform _player;
        [SerializeField] BaseCamp[] _bases;
        [SerializeField] Bonfire[] _bonfires;
        [Tooltip("武将のルート（General_Varga）。いなければ空")]
        [SerializeField] Transform _general;
        [Tooltip("遺跡（ボス部屋）の門の位置。いなければ空")]
        [SerializeField] Transform _bossGate;
        [Tooltip("平原があるシーンか（祠のように無い所では「平原」を指さない）")]
        [SerializeField] bool _hasPlain = true;
        [Tooltip("平原の中心（チュートリアルを終えた直後の行き先）")]
        [SerializeField] Vector3 _plainCenter = new Vector3(0f, 0f, -2f);

        [Header("地図")]
        [Tooltip("地図を出すか（祠のように狭い場所では出さない）")]
        [SerializeField] bool _showMap = true;
        [SerializeField] Vector2 _mapCenter = new Vector2(0f, -2f);
        [Tooltip("地図に収める範囲の半幅(m)。一本道（初期エリアの壁 z=-91 〜 ボス部屋の壁 z=88）が入る大きさ")]
        [SerializeField] float _mapHalfExtent = 92f;
        [SerializeField] float _mapSizePx = 270f;
        [Tooltip("エリアの輪（x,z＝中心、w＝半径 m）")]
        [SerializeField] Vector4[] _mapAreas = { new Vector4(0f, -74f, 17f), new Vector4(0f, -2f, 34f), new Vector4(0f, 62f, 26f) };
        [Tooltip("道の線分（x0, z0, x1, z1）。組み立てツール（FieldAreasBuilder）が探索型の道の網から書き込む")]
        [SerializeField] Vector4[] _mapSegments = System.Array.Empty<Vector4>();

        [Header("道しるべ")]
        [Tooltip("画面の端の矢印を置く枠の内側の余白(px、1920x1080 基準)：x=左右、y=下（ボスバー・灯火の雫）、z=上（HP バー・拠点の一覧）")]
        [SerializeField] Vector3 _edgeMargin = new Vector3(80f, 170f, 190f);
        [Tooltip("これより近い目標は画面上の印を出さない(m)（目の前の敵に印が重なってうるさいので）")]
        [SerializeField] float _hideMarkerWithin = 7f;
        [SerializeField] int _sortingOrder = 20;

        // --- 組み立てた UI ---
        RectTransform _canvasRect;
        RectTransform _mapRoot;
        RectTransform _mapPlayer;
        readonly List<Widget> _pointers = new();
        readonly List<Image> _mapDots = new();
        readonly List<Image> _mapAreaImages = new();
        readonly List<Image> _mapSegmentImages = new();
        IReadOnlyList<NavTarget> _targets = System.Array.Empty<NavTarget>();
        Sprite _disc, _ring, _triangle;
        const float MapPx = 210f; // 方向 A 第 1 段の調整：300 → 210（約 30% 小さく）。D：地図は固定サイズ（シーンの _mapSizePx は使わない＝全シーンで同じ大きさ）

        readonly List<Vector3> _basePositions = new();
        readonly List<Vector3> _bonfirePositions = new();
        readonly List<bool> _bonfireLit = new();

        /// <summary>画面の端の矢印／画面上の印 1 つ分（矢印・印・文字）。</summary>
        sealed class Widget
        {
            public RectTransform Root;
            public RectTransform Arrow;
            public Image ArrowImage;
            public Image Icon;
            public Text Label;
        }

        public IReadOnlyList<Vector3> BasePositions => _basePositions;
        public IReadOnlyList<Vector3> BonfirePositions => _bonfirePositions;
        public IReadOnlyList<bool> BonfireLit => _bonfireLit;
        public bool HasGate => _bossGate != null;
        public Vector3 GatePosition => _bossGate != null ? _bossGate.position : Vector3.zero;
        public Vector3 PlainCenter => _plainCenter;
        public bool HasPlain => _hasPlain;

        public bool TryGetGeneralPosition(out Vector3 position)
        {
            position = _general != null ? _general.position : Vector3.zero;
            return _general != null;
        }

        public void SetTargets(IReadOnlyList<NavTarget> targets) => _targets = targets ?? System.Array.Empty<NavTarget>();

        public Vector3 PlayerPosition => _player != null ? _player.position : (_camera != null ? _camera.transform.position : Vector3.zero);
        public Vector4[] MapAreas => _mapAreas ?? System.Array.Empty<Vector4>();
        public Vector4[] MapSegments => _mapSegments ?? System.Array.Empty<Vector4>();

        public void SetMapRevealed(IReadOnlyList<bool> areas, IReadOnlyList<bool> segments)
        {
            for (int i = 0; i < _mapAreaImages.Count; i++) _mapAreaImages[i].gameObject.SetActive(areas != null && i < areas.Count && areas[i]);
            for (int i = 0; i < _mapSegmentImages.Count; i++) _mapSegmentImages[i].gameObject.SetActive(segments != null && i < segments.Count && segments[i]);
        }

        void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            _disc = MakeSprite(Shape.Disc);
            _ring = MakeSprite(Shape.Ring);
            _triangle = MakeSprite(Shape.Triangle);
            Build();
            if (_bases != null) foreach (var b in _bases) if (b != null) _basePositions.Add(b.Center);
        }

        void Update()
        {
            // 灯火台の位置と灯り（灯りは変わるので毎フレーム読み直す）。
            _bonfirePositions.Clear();
            _bonfireLit.Clear();
            if (_bonfires == null) return;
            foreach (var b in _bonfires)
            {
                if (b == null) continue;
                _bonfirePositions.Add(b.Position);
                _bonfireLit.Add(b.IsLit);
            }
        }

        void LateUpdate()
        {
            UpdatePointers();
            UpdateCompass();
        }

        // ---------------------------------------------------------------- 組み立て

        void Build()
        {
            var canvasGo = new GameObject("NavigationCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _sortingOrder;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = canvasGo.GetComponent<RectTransform>();
            BuildCompass();
        }

        /// <summary>羅針盤の先端 1 つ（中心から (x, y) の所。rotation は Z 回転）。</summary>
        void AddCompassTip(RectTransform frame, string name, float x, float y, float w, float h, float rotation, Color color)
        {
            var img = NewImage(frame, name, TinkerTinker.UiKit.UiStyle.Sprite("compass_tip"), color);
            img.rectTransform.anchoredPosition = new Vector2(x, y);
            img.rectTransform.sizeDelta = new Vector2(w, h);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        }

        Image NewImage(RectTransform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        RectTransform _compass;
        readonly Text[] _cardinals = new Text[4];
        readonly Text[] _compassMarks = new Text[4];
        readonly Text[] _compassDistances = new Text[4];
        readonly float[] _markPositions = new float[4];
        readonly float[] _markDistanceSq = new float[4];
        // 目盛り（2026-12-05「方角の帯に目盛りを」）：15° ごとに細い線、45° ごとに少し長い線。
        // 東西南北（90° ごと）は文字があるので線は置かない。斜め（NE/SE/SW/NW）は小さな文字＋長い線。
        const int TickStep = 15;
        readonly Image[] _ticks = new Image[360 / TickStep];
        readonly Text[] _interCardinals = new Text[4];

        // 地図の探索情報は進行に使うので保存を維持し、表示だけ方角の帯にする。
        void BuildCompass()
        {
            // 12-06 ユーザー採用 案 1「石板の帯」：前は石板の絵を暗い半透明の色で塗り、引き伸ばしていた（Simple）ので
            // 半透明の黒い長方形に見えた（F1 から外れて手抜きに見えた）。左上の HP の板と同じく、透けない石板を 9 分割で伸ばし、
            // 上下に鈍銀の彫り線、両端に階段状に欠けた留め石、中央の下に今向いている向きの針を付ける。
            var band = NewImage(_canvasRect, "DirectionBand", UiStyle.Sprite("stone_plate"), Color.white);
            band.type = Image.Type.Sliced;
            band.pixelsPerUnitMultiplier = 1.5f;
            _compass = band.rectTransform;
            _compass.anchorMin = _compass.anchorMax = new Vector2(0.5f, 1f);
            _compass.anchoredPosition = new Vector2(0f, -74f);
            _compass.sizeDelta = new Vector2(520f, 56f);
            BuildCompassFrame(_compass, 520f, 56f);
            string[] directions = { "N", "E", "S", "W" };
            for (int i = 0; i < directions.Length; i++)
            {
                _cardinals[i] = NewText(_compass, directions[i], 16, TextAnchor.MiddleCenter);
                _cardinals[i].font = UiStyle.Cinzel;
                _cardinals[i].text = directions[i];
                _cardinals[i].rectTransform.sizeDelta = new Vector2(28f, 24f);
                _compassMarks[i] = NewText(_compass, "Marker", 15, TextAnchor.MiddleCenter);
                _compassMarks[i].text = i == 0 ? "◆" : i == 1 ? "◇" : i == 2 ? "✦" : "◈";
                _compassMarks[i].rectTransform.sizeDelta = new Vector2(32f, 22f);
                _compassMarks[i].color = i == 0 ? UiStyle.Amber : i == 1 ? UiStyle.Danger : UiStyle.Pale;
                _compassDistances[i] = NewText(_compass, "Distance", 11, TextAnchor.MiddleCenter);
                _compassDistances[i].font = UiStyle.Cinzel;
                _compassDistances[i].rectTransform.sizeDelta = new Vector2(56f, 16f);
            }
            // 目盛りは帯の上の縁から下へ垂らす（印と距離は帯の中ほど〜下なので重ならない）。文字より先に作る＝文字の下に描かれる。
            for (int i = 0; i < _ticks.Length; i++)
            {
                int deg = i * TickStep;
                if (deg % 90 == 0) continue;
                bool major = deg % 45 == 0;
                var tick = NewImage(_compass, "Tick", null, UiStyle.Silver);
                tick.rectTransform.sizeDelta = new Vector2(major ? 2f : 1.5f, major ? 11f : 7f);
                tick.rectTransform.SetAsFirstSibling();
                _ticks[i] = tick;
            }
            string[] inter = { "NE", "SE", "SW", "NW" };
            for (int i = 0; i < inter.Length; i++)
            {
                _interCardinals[i] = NewText(_compass, inter[i], 12, TextAnchor.MiddleCenter);
                _interCardinals[i].font = UiStyle.Cinzel;
                _interCardinals[i].text = inter[i];
                _interCardinals[i].color = UiStyle.TextSub;
                _interCardinals[i].rectTransform.sizeDelta = new Vector2(30f, 16f);
            }
        }

        /// <summary>方角の帯の飾り：上下の鈍銀の彫り線・両端の階段状の留め石（大小 2 段の石）・中央の下の向きの針。</summary>
        void BuildCompassFrame(RectTransform band, float w, float h)
        {
            for (int k = 0; k < 2; k++)
            {
                var line = NewImage(band, k == 0 ? "TopLine" : "BottomLine", null, UiStyle.Silver);
                line.rectTransform.sizeDelta = new Vector2(w - 24f, 2f);
                line.rectTransform.anchoredPosition = new Vector2(0f, (k == 0 ? 1f : -1f) * (h * 0.5f - 2.5f)); // 縁に寄せる（内側だと N などの文字に触れた）
            }
            for (int side = -1; side <= 1; side += 2)
            {
                // 階段状の留め石：背の高い細い石の外に、背の低い石をもう 1 段（隅が階段に欠けて見える）。
                var inner = NewImage(band, "CapInner", UiStyle.Sprite("stone_plate"), Color.white);
                inner.type = Image.Type.Sliced;
                inner.pixelsPerUnitMultiplier = 3f;
                inner.rectTransform.sizeDelta = new Vector2(14f, h + 10f);
                inner.rectTransform.anchoredPosition = new Vector2(side * (w * 0.5f + 4f), 0f);
                var outer = NewImage(band, "CapOuter", UiStyle.Sprite("stone_plate"), Color.white);
                outer.type = Image.Type.Sliced;
                outer.pixelsPerUnitMultiplier = 3f;
                outer.rectTransform.sizeDelta = new Vector2(10f, h - 14f);
                outer.rectTransform.anchoredPosition = new Vector2(side * (w * 0.5f + 15f), 0f);
            }
            // 向きの針（帯の下の縁から上を指す小さな三角）＝今カメラが向いている所。
            var needle = NewImage(band, "Needle", UiStyle.Sprite("compass_tip"), UiStyle.TextMain);
            needle.rectTransform.sizeDelta = new Vector2(12f, 14f);
            needle.rectTransform.anchoredPosition = new Vector2(0f, -h * 0.5f - 6f);
        }

        void UpdateCompass()
        {
            if (_compass == null || _camera == null) return;
            // このプロジェクトは Play に入る時にドメインを読み直さない（DisableDomainReload）。Play 中にスクリプトが再コンパイルされると、
            // readonly の配列（_cardinals など）は空で作り直され、_compass だけが残る → 毎フレーム例外 → Error Pause で止まっていた（2026-12-05）。
            // 欠けていたら帯を作り直す。
            if (_cardinals[0] == null || _compassMarks[0] == null || _interCardinals[0] == null)
            {
                Destroy(_compass.gameObject);
                BuildCompass();
            }
            Vector3 fwd = _camera.transform.forward;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            const float halfAngle = 85f, width = 240f;
            for (int i = 0; i < _cardinals.Length; i++)
            {
                float angle = Mathf.DeltaAngle(yaw, i * 90f);
                _cardinals[i].gameObject.SetActive(Mathf.Abs(angle) <= halfAngle);
                _cardinals[i].rectTransform.anchoredPosition = new Vector2(angle * width / halfAngle, 13f);
                _markDistanceSq[i] = float.PositiveInfinity;
            }
            // 目盛りと斜めの方角：帯の端へ行くほど薄く（帯の石板の縁で切れて見えないように）。
            for (int i = 0; i < _ticks.Length; i++)
            {
                if (_ticks[i] == null) continue;
                float angle = Mathf.DeltaAngle(yaw, i * TickStep);
                bool on = Mathf.Abs(angle) <= halfAngle;
                _ticks[i].gameObject.SetActive(on);
                if (!on) continue;
                bool major = (i * TickStep) % 45 == 0;
                float h = major ? 11f : 7f;
                _ticks[i].rectTransform.anchoredPosition = new Vector2(angle * width / halfAngle, 26f - 3f - h * 0.5f);
                var c = UiStyle.Silver;
                _ticks[i].color = new Color(c.r, c.g, c.b, (major ? 1f : 0.7f) * EdgeFade(angle, halfAngle));
            }
            for (int i = 0; i < _interCardinals.Length; i++)
            {
                float angle = Mathf.DeltaAngle(yaw, 45f + i * 90f);
                bool on = Mathf.Abs(angle) <= halfAngle;
                _interCardinals[i].gameObject.SetActive(on);
                if (!on) continue;
                _interCardinals[i].rectTransform.anchoredPosition = new Vector2(angle * width / halfAngle, 4f); // 長い目盛り（上の縁〜y=12）の下
                var c = UiStyle.TextSub;
                _interCardinals[i].color = new Color(c.r, c.g, c.b, 0.85f * EdgeFade(angle, halfAngle));
            }

            Vector3 position = PlayerPosition;
            foreach (var target in _targets)
            {
                int slot = target.Kind switch
                {
                    NavKind.NextArea => 0, // 無双の次の広場：門が開く前（Arrow なし）も帯には出して、次に向かう方角を先に見せる
                    NavKind.Captain => 1,
                    NavKind.General => 2,
                    NavKind.BossGate => 3,
                    NavKind.BossGateLocked when target.Arrow => 3,
                    _ when target.Arrow => 0,
                    _ => -1,
                };
                if (slot < 0) continue;
                Vector3 delta = target.Position - position;
                delta.y = 0f;
                float distanceSq = delta.sqrMagnitude;
                if (distanceSq < 0.01f || distanceSq >= _markDistanceSq[slot]) continue;
                float angle = Mathf.DeltaAngle(yaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
                _markDistanceSq[slot] = distanceSq;
                _markPositions[slot] = Mathf.Clamp(angle / halfAngle, -1f, 1f) * width;
            }
            for (int i = 0; i < _compassMarks.Length; i++)
            {
                bool visible = !float.IsPositiveInfinity(_markDistanceSq[i]);
                float x = _markPositions[i];
                for (int j = 0; visible && j < i; j++)
                    if (_compassMarks[j].gameObject.activeSelf && Mathf.Abs(_markPositions[j] - x) < 42f)
                        x = Mathf.Clamp(x + (x < 0f ? 44f : -44f), -width, width);
                _markPositions[i] = x;
                _compassMarks[i].gameObject.SetActive(visible);
                _compassDistances[i].gameObject.SetActive(visible);
                if (!visible) continue;
                float row = i % 2 == 0 ? 0f : -3f;
                _compassMarks[i].rectTransform.anchoredPosition = new Vector2(x, row);
                string distance = $"{Mathf.RoundToInt(Mathf.Sqrt(_markDistanceSq[i]))}m";
                if (_compassDistances[i].text != distance) _compassDistances[i].text = distance;
                _compassDistances[i].rectTransform.anchoredPosition = new Vector2(x, -16f + row);
            }
        }

        /// <summary>帯の端（±halfAngle）に近づくほど 0 へ（外側 20° でなめらかに消える）。</summary>
        static float EdgeFade(float angle, float halfAngle) => Mathf.Clamp01((halfAngle - Mathf.Abs(angle)) / 20f);

        Text NewText(RectTransform parent, string name, int size, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var t = go.AddComponent<Text>();
            t.font = UiTheme.Serif;
            t.fontSize = size;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(0f, -1.6f);
            return t;
        }

        Widget GetPointer(int index)
        {
            while (_pointers.Count <= index)
            {
                var w = new Widget();
                var go = new GameObject("Pointer", typeof(RectTransform));
                go.transform.SetParent(_canvasRect, false);
                w.Root = go.GetComponent<RectTransform>();
                w.Root.anchorMin = w.Root.anchorMax = Vector2.zero; // 左下基準＝画面の座標をそのまま使う
                w.Root.sizeDelta = new Vector2(40f, 40f);
                w.ArrowImage = NewImage(w.Root, "Arrow", UiSprites.Chevron(), Color.white); // D：細い山形の矢じり
                w.Arrow = w.ArrowImage.rectTransform;
                w.Arrow.sizeDelta = new Vector2(24f, 24f);
                w.Icon = NewImage(w.Root, "Icon", _disc, Color.white);
                w.Icon.rectTransform.sizeDelta = new Vector2(18f, 18f);
                w.Label = NewText(w.Root, "Label", 18, TextAnchor.MiddleCenter);
                w.Label.rectTransform.sizeDelta = new Vector2(380f, 28f); // 200 では「次の拠点  〇〇の拠点  22m」(275px) が枠を超えた
                _pointers.Add(w);
            }
            return _pointers[index];
        }

        // ---------------------------------------------------------------- 道しるべ

        static bool IsBase(NavKind k) => k == NavKind.Base || k == NavKind.BaseCommander;

        bool _hasNext;

        void UpdatePointers()
        {
            int used = 0;
            _hasNext = false;
            foreach (var t in _targets) if (t.Next && t.Arrow) { _hasNext = true; break; }
            if (_camera != null && _canvasRect != null)
            {
                // Canvas の座標（1920x1080 基準に拡大縮小された単位）と画面のピクセルの比。
                float scale = _canvasRect.rect.width > 0f ? Screen.width / _canvasRect.rect.width : 1f;
                Vector2 canvasSize = _canvasRect.rect.size;
                var safe = new Rect(_edgeMargin.x, _edgeMargin.y,
                                    canvasSize.x - _edgeMargin.x * 2f, canvasSize.y - _edgeMargin.y - _edgeMargin.z);
                Vector3 playerPos = _player != null ? _player.position : _camera.transform.position;
                foreach (var t in _targets)
                {
                    if (!t.Arrow) continue;
                    float distance = Vector3.Distance(Flat(playerPos), Flat(t.Position));
                    // 目標の少し上を指す（拠点の楔・武将の頭の上あたり）。
                    Vector3 sp = _camera.WorldToScreenPoint(t.Position + Vector3.up * 2.5f);
                    Vector3 canvasPoint = new Vector3(sp.x / scale, sp.y / scale, sp.z);
                    bool onScreen = ScreenEdge.Place(canvasPoint, safe, out Vector2 pos, out float angle);
                    if (onScreen && distance < _hideMarkerWithin) continue;

                    var w = GetPointer(used++);
                    w.Root.gameObject.SetActive(true);
                    w.Root.anchoredPosition = pos;
                    Color c = ColorOf(t.Kind);
                    float pulse = t.Kind == NavKind.BaseCommander ? 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
                    // 2026-11-15 試遊2：次の拠点は金色でゆっくり脈打つ。未制圧の拠点が複数ある時、ほかの拠点の矢印は控えめに。
                    if (t.Next && IsBase(t.Kind)) { c = Color.Lerp(c, UiStyle.Amber, 0.85f); pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3.5f); }
                    else if (IsBase(t.Kind) && _hasNext) pulse *= 0.55f;
                    c.a *= pulse;
                    w.Icon.color = c;
                    w.ArrowImage.color = c;
                    float iconSize = ApplyKind(w.Icon, t.Kind, 1.2f);
                    w.Icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
                    w.Icon.color = c;
                    w.Label.text = t.Kind == NavKind.NextArea ? $"次へ  {t.Label}  {distance:0}m"
                        : t.Next && IsBase(t.Kind) && _hasNext ? $"次の拠点  {t.Label}  {distance:0}m" : $"{t.Label}  {distance:0}m";
                    w.Label.color = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 0.9f * pulse);
                    if (onScreen)
                    {
                        // 画面の中：目標の上に下向きの三角＋文字。
                        w.Arrow.anchoredPosition = new Vector2(0f, -4f);
                        w.Arrow.localRotation = Quaternion.Euler(0f, 0f, 180f);
                        w.Icon.rectTransform.anchoredPosition = new Vector2(0f, 20f);
                        w.Label.rectTransform.anchoredPosition = new Vector2(0f, 46f);
                    }
                    else
                    {
                        // 画面の端：外へ向けた三角（目標の方向）と、内側に印と文字。
                        Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                        w.Arrow.anchoredPosition = dir * 18f;
                        w.Arrow.localRotation = Quaternion.Euler(0f, 0f, angle - 90f); // 三角の絵は上向き
                        w.Icon.rectTransform.anchoredPosition = Vector2.zero;
                        w.Label.rectTransform.anchoredPosition = -dir * 40f + new Vector2(0f, -4f);
                    }
                    // 文字が画面の左右の端からはみ出さないよう、半分の幅を見て内側へ寄せる（Noto Serif JP は字幅が広く、長い名前が端で切れる）。
                    var lrt = w.Label.rectTransform;
                    float halfW = w.Label.preferredWidth * 0.5f + 24f;
                    float labelX = pos.x + lrt.anchoredPosition.x;
                    float clampedX = Mathf.Clamp(labelX, halfW, Mathf.Max(halfW, canvasSize.x - halfW));
                    lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x + (clampedX - labelX), lrt.anchoredPosition.y);
                }
            }
            for (int i = used; i < _pointers.Count; i++) _pointers[i].Root.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 地図

        void UpdateMap()
        {
            if (_mapRoot == null) return;
            float half = MapPx * 0.5f;
            int used = 0;
            foreach (var t in _targets)
            {
                while (_mapDots.Count <= used) _mapDots.Add(NewImage(_mapRoot, "Dot", UiSprites.Diamond(false), Color.white));
                var dot = _mapDots[used++];
                dot.gameObject.SetActive(true);
                Vector2 p = MapProjection.ClampToDial(MapProjection.ToMap(t.Position, _mapCenter, _mapHalfExtent, half), half, 6f);
                dot.rectTransform.anchoredPosition = p;
                float size = t.Kind == NavKind.Plain ? 0f : ApplyKind(dot, t.Kind, 1f); // 平原は地図の輪で分かるので点は出さない
                dot.rectTransform.sizeDelta = new Vector2(size, size);
                Color c = MapColorOf(t.Kind);
                if (t.Kind == NavKind.BaseCommander) c.a *= 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f);
                if (t.Next && t.Arrow && t.Kind != NavKind.Storm) c = UiStyle.Amber; // 次に行く所の案内は琥珀
                dot.color = c;
                // 兵長のしるし（菱形の上の山形の冠）。それ以外では隠す。
                var crown = dot.transform.childCount > 0 ? dot.transform.GetChild(0).GetComponent<Image>() : null;
                if (t.Kind == NavKind.BaseCommander)
                {
                    if (crown == null)
                    {
                        crown = NewImage(dot.rectTransform, "Crown", UiSprites.Crown(), new Color(1f, 0.69f, 0.63f));
                        crown.rectTransform.anchoredPosition = new Vector2(0f, 12f);
                        crown.rectTransform.sizeDelta = new Vector2(14f, 14f);
                    }
                    crown.gameObject.SetActive(true);
                }
                else if (crown != null) crown.gameObject.SetActive(false);
            }
            for (int i = used; i < _mapDots.Count; i++) _mapDots[i].gameObject.SetActive(false);

            if (_player != null && _mapPlayer != null)
            {
                _mapPlayer.anchoredPosition = MapProjection.ClampToDial(MapProjection.ToMap(_player.position, _mapCenter, _mapHalfExtent, half), half, 8f);
                // 向きはカメラの向き（スティックで進む方向＝カメラ基準なので、地図と画面の対応が分かりやすい）。
                Vector3 fwd = _camera != null ? _camera.transform.forward : _player.forward;
                _mapPlayer.localRotation = Quaternion.Euler(0f, 0f, MapProjection.HeadingToUiRotation(fwd));
                _mapPlayer.SetAsLastSibling();
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// 種類ごとの印の形と大きさを Image に当てて、大きさ(px)を返す（D の地図・矢印で共用）。
        /// 敵の拠点＝縁だけの菱形、兵長＝塗った菱形（地図では冠つき）、制圧済み＝丸にチェック、灯火台＝炎、
        /// 武将＝塗った菱形、門＝縁だけの菱形。scale は画面の端の矢印用の拡大率。
        /// </summary>
        static float ApplyKind(Image img, NavKind kind, float scale)
        {
            switch (kind)
            {
                case NavKind.BaseCommander: img.sprite = UiSprites.Diamond(true); return 16f * scale;
                case NavKind.General: img.sprite = UiSprites.Diamond(true); return 20f * scale;
                case NavKind.BaseCaptured: img.sprite = TinkerTinker.UiKit.UiStyle.Sprite("star4"); return 20f * scale; // 制圧済み＝聖域光の四芒星
                case NavKind.Bonfire: img.sprite = UiSprites.Diamond(true); return 12f * scale;
                case NavKind.BonfireUnlit: img.sprite = UiSprites.Diamond(true); return 10f * scale;
                case NavKind.BossGate: case NavKind.BossGateLocked: img.sprite = UiSprites.Diamond(false); return 20f * scale;
                case NavKind.Storm: img.sprite = UiSprites.ThinRing(); return 30f * scale; // 嵐の目：大きな細い輪
                default: img.sprite = UiSprites.Diamond(true); return 14f * scale; // 敵の拠点：塗った菱形（危険の赤）
            }
        }

        /// <summary>地図の印の色（F1）：敵＝危険の赤、制圧済み・目標＝聖域光、灯火台＝淡い鈍銀、次に行く所の案内は琥珀（UpdateMap が上書き）。</summary>
        static Color MapColorOf(NavKind kind) => kind switch
        {
            NavKind.Base => UiStyle.Danger,
            NavKind.BaseCommander => UiStyle.Danger,
            NavKind.BaseCaptured => UiStyle.Pale,
            NavKind.Bonfire => UiStyle.Pale,
            NavKind.BonfireUnlit => new Color(UiStyle.SilverDim.r, UiStyle.SilverDim.g, UiStyle.SilverDim.b, 0.85f),
            NavKind.General => UiStyle.Danger,
            NavKind.BossGate => UiStyle.Pale,
            NavKind.Storm => new Color(0.72f, 0.55f, 1f, 0.95f), // 稲妻の紫
            _ => ColorOf(kind),
        };

        /// <summary>種類ごとの色（画面の端の矢印）。敵＝危険の赤、制圧＝聖域光、門＝琥珀（次に行く所の案内）。</summary>
        public static Color ColorOf(NavKind kind) => kind switch
        {
            NavKind.Base => UiStyle.Danger,
            NavKind.BaseCommander => UiStyle.Danger,
            NavKind.BaseCaptured => UiStyle.Pale,
            NavKind.General => UiStyle.Danger,
            NavKind.BossGate => UiStyle.Amber,
            NavKind.NextArea => UiStyle.Amber,
            NavKind.BossGateLocked => new Color(0.55f, 0.55f, 0.6f, 0.8f),
            NavKind.Plain => UiTheme.Ink,
            NavKind.Bonfire => UiStyle.Pale,
            _ => new Color(0.5f, 0.5f, 0.5f, 0.7f),
        };

        // ---------------------------------------------------------------- 絵（コードで描く）

        enum Shape { Disc, Ring, Triangle }

        /// <summary>64x64 の白い絵を描いてスプライトにする（色は Image.color で付ける）。縁は 1.5px でぼかしてギザギザを消す。</summary>
        static Sprite MakeSprite(Shape shape)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f; // -1..1
                float r = Mathf.Sqrt(u * u + v * v);
                float a;
                const float aa = 1.5f / n * 2f;
                switch (shape)
                {
                    case Shape.Disc: a = Mathf.Clamp01((1f - r) / aa); break;
                    case Shape.Ring: a = Mathf.Clamp01((1f - r) / aa) * Mathf.Clamp01((r - 0.86f) / aa); break;
                    default:
                        // 上向きの三角：頂点 (0,1)、底辺 y=-1。高さ v での半幅は (1-v)/2 なので、そこから |u| を引いた余りが
                        // 左右の辺までの近さ。底辺までの近さ (v+1) と小さい方で縁をぼかす。
                        float side = (1f - v) * 0.5f - Mathf.Abs(u);
                        a = Mathf.Clamp01(Mathf.Min(side, v + 1f) / aa);
                        break;
                }
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 剣閃（ウェポントレイル）。刃の根元と先端を毎フレーム記録し、刃が通過した「面」そのものをメッシュにして描く。
    ///
    /// 【方式：刃の掃引面（swept surface）】
    /// Unity の MeleeWeaponTrail / X-WeaponTrail、Unreal の AnimTrail と同じ定番方式。
    /// 記録した「根元の列」と「先端の列」の間を四角形で埋める＝帯の幅方向は“刃そのものの向き”になる。
    ///
    /// 【なぜ作り替えたか（旧：カメラ正対リボン方式の限界）】
    /// 旧方式は刃の中点の軌跡に沿って、幅方向を「軌跡の接線 × カメラ方向」で計算していた。
    /// この計算は、振り終わりの急カーブや振りがカメラの奥/手前へ向かう瞬間に不安定になり、
    /// 平滑化や幅の絞りをいくら足しても「先端がくるくる回る」現象が残った（軌跡から向きを推測する方式の構造的な弱点）。
    /// 掃引面は向きを推測せず剣の実際の向きを使うので、剣が瞬間的に裏返らない限り帯もねじれない。
    ///
    /// 【トレードオフ】振りの面を真横（エッジオン）から見ると帯が細く見える。三人称視点では一瞬なので許容し、
    /// シェーダーの断面グロー（WeaponTrail.shader）と Bloom で光の刃に見せて補う。
    ///
    /// 【滑らかさ＝Catmull-Rom 補間】
    /// 記録はフレーム単位なので、速い振りでは点の間隔が広く、そのままだと折れ線（カクカク）になる。
    /// 記録点の間を centripetal Catmull-Rom スプラインで <see cref="_subdivisions"/> 個ずつ補間して弧にする。
    /// centripetal（knot = 距離^0.5）は、点の間隔が不揃いでも曲線がはみ出して輪を作りにくい変種。
    ///
    /// 【駆動】<see cref="CombatVfxDirector"/> が PlayerModel.AttackStep を購読し、攻撃中だけ <see cref="SetEmit"/> で ON。
    /// emit=false でも既存の帯は寿命で消えるまで描き続ける（尾が溶ける）。
    ///
    /// 【空間】刃の位置は world で記録し、描画時に this.transform のローカルへ変換して頂点にする。
    /// この GameObject をどこに置いても帯は world 上の正しい場所に出る。
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WeaponTrail : MonoBehaviour
    {
        [Header("刃の追跡ポイント（Weapon_Sword の下に空 GameObject を2つ置いて割当）")]
        [Tooltip("刃の根元（ガード付近）。帯の片側の縁になる")]
        [SerializeField] Transform _bladeBase;

        [Tooltip("刃の先端。帯のもう片側の縁。速度ゲートの基準にも使う")]
        [SerializeField] Transform _bladeTip;

        [Tooltip("帯の先端側を刃先からさらに伸ばす長さ(m)。剣の当たり判定の延長（PlayerView._bladeReachExtension）と揃えると" +
                 "「光が届いた所まで当たる」と見た目で分かる")]
        [SerializeField] float _tipExtension = 0.4f;

        [Tooltip("帯の根元側を刃の根元からさらに柄の方へ伸ばす長さ(m)。外側の光の層（グロー）を芯より太く見せる用。芯の層は 0")]
        [SerializeField] float _baseExtension = 0f;

        [Header("見た目")]
        [Tooltip("1記録点が生きる秒数＝尾の長さ。短いほどキビキビ、長いほど尾を引く")]
        [SerializeField] float _lifetime = 0.22f;

        [Tooltip("尾に沿った色（左=刃の直近／右=消え際）。alpha が加算の重み＝消え際は 0 へ")]
        [SerializeField] Gradient _colorOverLife;

        [Tooltip("尾に沿った幅倍率（左=刃の直近1.0／右=消え際）。古い部分ほど帯を細くして刃っぽく見せる")]
        [SerializeField] AnimationCurve _widthOverLife = AnimationCurve.Linear(0f, 1f, 1f, 0.25f);

        [Tooltip("幅を細めるときの寄せ先（0=根元へ寄せる / 1=先端へ寄せる）。1 だと先端の弧だけが尾に残る定番の見た目")]
        [SerializeField, Range(0f, 1f)] float _shrinkPivot = 1f;

        [Tooltip("頂点色に掛ける全体強度。1超で Bloom が拾って発光する")]
        [SerializeField] float _hdrIntensity = 3f;

        [Header("記録と補間")]
        [Tooltip("これ以上刃先が動いたら新しい点を記録(m)。停止中にゼロ長ポリゴンが潰れて出るのを防ぐ")]
        [SerializeField] float _minSegmentDistance = 0.02f;

        [Tooltip("刃先がこの速度(m/s)以上で動いている時だけ記録。振りかぶり/振り終わりの遅いブレを捨て、速い斬りだけ残す。0で常時記録")]
        [SerializeField] float _minTipSpeed = 3f;

        [Tooltip("記録点の間に Catmull-Rom で挟む補間点の数。大きいほど弧が滑らか（頂点数は増える）")]
        [SerializeField, Range(0, 8)] int _subdivisions = 4;

        [Tooltip("帯の先頭を“今の刃の位置”に常にくっつける（記録待ちの間に刃と帯が離れて見えるのを防ぐ）")]
        [SerializeField] bool _attachHeadToBlade = true;

        // --- 内部状態 ---------------------------------------------------------

        /// <summary>記録した刃の一断面（ある瞬間の根元/先端の world 座標と生成時刻）。</summary>
        struct Segment
        {
            public Vector3 BasePos;
            public Vector3 TipPos;
            public float BirthTime;
        }

        // 記録点の列。先頭[0]が一番古い（消える側）、末尾が一番新しい（刃の直近）。
        readonly List<Segment> _segments = new();
        // メッシュ生成用の制御点（記録点＋今の刃位置）と、補間後の断面列。使い回して GC を避ける。
        readonly List<Segment> _controls = new();
        readonly List<Segment> _samples = new();

        bool _emit;
        Vector3 _lastRecordedTip; // 最後に「記録した」刃先（minSegmentDistance 判定用）
        Vector3 _prevFrameTip;    // 前フレームの刃先（速度ゲート用。記録の有無に関わらず毎フレーム更新）

        // メッシュ生成用の使い回しバッファ。
        Mesh _mesh;
        MeshFilter _filter;
        readonly List<Vector3> _vertices = new();
        readonly List<Color> _colors = new();
        readonly List<Vector2> _uvs = new();
        readonly List<int> _indices = new();

        /// <summary>刃先の今のワールド位置（スキル演出が「刃先に光を出す」ために使う）。未設定なら自分の位置。</summary>
        public Vector3 TipWorld => _bladeTip != null ? _bladeTip.position : transform.position;

        // 特殊ゲージで剣閃を明るく・色づける（SpecialBladeGlow が CombatVfxConfig 経由で書く）。既定は無変化。
        float _boost = 1f;
        Color _boostTint = Color.white;
        float _boostTintAmount;

        /// <summary>明るさの倍率と、色を寄せる先・割合を設定する（1・白・0 で元どおり）。</summary>
        public void SetBoost(float brightness, Color tint, float tintAmount)
        {
            _boost = Mathf.Max(0f, brightness);
            _boostTint = tint;
            _boostTintAmount = Mathf.Clamp01(tintAmount);
        }

        // ---- ビルドの共鳴の色（BuildVisuals が CombatVfxConfig 経由で書く）
        // 板の絵（WeaponTrailTex）の色は頂点色でなく材質の _ColDeep/_ColMid/_ColHot/_ColWhite で決まるので、
        // MaterialPropertyBlock でこの 4 色だけを系統色の色相へ寄せる（明るさは元のまま＝Bloom の光り方が変わらない）。
        static readonly int ColDeepId = Shader.PropertyToID("_ColDeep");
        static readonly int ColMidId = Shader.PropertyToID("_ColMid");
        static readonly int ColHotId = Shader.PropertyToID("_ColHot");
        static readonly int ColWhiteId = Shader.PropertyToID("_ColWhite");
        MaterialPropertyBlock _paletteBlock;
        Renderer _paletteRenderer;

        /// <summary>剣閃の色を系統色へ寄せる（amount 0 で元の色）。_ColDeep を持たない材質（旧シェーダー・陽炎）には何もしない。</summary>
        public void SetPalette(Color tint, float amount)
        {
            if (_paletteRenderer == null) _paletteRenderer = GetComponent<MeshRenderer>();
            var mat = _paletteRenderer != null ? _paletteRenderer.sharedMaterial : null;
            if (mat == null || !mat.HasProperty(ColDeepId)) return;
            _paletteBlock ??= new MaterialPropertyBlock();
            _paletteRenderer.GetPropertyBlock(_paletteBlock);
            _paletteBlock.SetColor(ColDeepId, TinkerTinker.CombatVfx.BuildTint.Apply(mat.GetColor(ColDeepId), tint, amount));
            _paletteBlock.SetColor(ColMidId, TinkerTinker.CombatVfx.BuildTint.Apply(mat.GetColor(ColMidId), tint, amount));
            _paletteBlock.SetColor(ColHotId, TinkerTinker.CombatVfx.BuildTint.Apply(mat.GetColor(ColHotId), tint, amount));
            // 芯の白はごく一部だけ。完全には染めない（白い芯が残ると色のついた帯でも剣閃らしく見える）。
            _paletteBlock.SetColor(ColWhiteId, TinkerTinker.CombatVfx.BuildTint.Apply(mat.GetColor(ColWhiteId), tint, amount * 0.4f));
            _paletteRenderer.SetPropertyBlock(_paletteBlock);
        }

        void Reset()
        {
            // Inspector に初めて付けた時の既定グラデーション：白い芯 → シアン → 透明。
            _colorOverLife = new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.4f, 0.9f, 1f), 0.5f), // シアン
                    new GradientColorKey(new Color(0.1f, 0.4f, 1f), 1f),   // 青
                },
                alphaKeys = new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0f, 1f), // 消え際で透明＝尾が溶ける
                },
            };
        }

        void Awake()
        {
            _filter = GetComponent<MeshFilter>();

            // 動的更新するメッシュを1つ用意（MarkDynamic で頻繁な書き換えに最適化）。
            _mesh = new Mesh { name = "WeaponTrailMesh" };
            _mesh.MarkDynamic();
            _filter.sharedMesh = _mesh;

            // 光の帯なので影は不要。
            var r = GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;

            if (_colorOverLife == null) Reset();
        }

        /// <summary>攻撃中だけ帯を伸ばすための ON/OFF。Director が AttackStep 変化で叩く。</summary>
        public void SetEmit(bool emit)
        {
            // 立ち上がりで刃位置を仕込み直し、OFF→ON の瞬間に古い点と繋がって長い直線が走るのを防ぐ。
            if (emit && !_emit && _bladeTip != null)
            {
                _lastRecordedTip = TipPosition;
                _prevFrameTip = TipPosition;
            }
            _emit = emit;
        }

        // アニメーションでボーンが動くのは Update の後。だから刃のサンプルは必ず LateUpdate で行う
        // （Update で取ると1フレーム前の姿勢を拾って軌跡がズレる）。
        /// <summary>刃先の延長を縮める（プレイヤーの当たり判定の延長を絞った分、光も合わせる）。0 未満にはしない。Play のたびに保存値から 1 回だけ呼ぶ。</summary>
        public void ReduceTipExtension(float amount) => _tipExtension = Mathf.Max(0f, _tipExtension - amount);

        /// <summary>帯の根元の位置（刃の根元から柄の方へ _baseExtension だけ延長）。</summary>
        Vector3 BasePosition
        {
            get
            {
                Vector3 b = _bladeBase.position;
                Vector3 dir = b - _bladeTip.position;
                return dir.sqrMagnitude > 1e-6f ? b + dir.normalized * _baseExtension : b;
            }
        }

        /// <summary>帯の先端の位置（刃先から刃の向きへ _tipExtension だけ延長）。</summary>
        Vector3 TipPosition
        {
            get
            {
                Vector3 b = _bladeBase.position;
                Vector3 t = _bladeTip.position;
                Vector3 dir = t - b;
                return dir.sqrMagnitude > 1e-6f ? t + dir.normalized * _tipExtension : t;
            }
        }

        void LateUpdate()
        {
            float now = Time.time;

            // 1) emit 中なら、「速く動いていて」かつ「十分動いた」時だけ新しい断面を記録する。
            if (_emit && _bladeBase != null && _bladeTip != null)
            {
                Vector3 tip = TipPosition;

                // 刃先の瞬間速度(m/s)。前フレーム刃先との差 ÷ dt。
                float dt = Time.deltaTime;
                float speed = dt > 1e-5f ? (tip - _prevFrameTip).magnitude / dt : 0f;

                bool fastEnough = speed >= _minTipSpeed;
                bool movedEnough = _segments.Count == 0 ||
                    (tip - _lastRecordedTip).sqrMagnitude >= _minSegmentDistance * _minSegmentDistance;

                if (fastEnough && movedEnough)
                {
                    _segments.Add(new Segment { BasePos = BasePosition, TipPos = tip, BirthTime = now });
                    _lastRecordedTip = tip;
                }

                // 速度計算の基準は「記録したか」に関わらず毎フレーム更新する。
                _prevFrameTip = tip;
            }

            // 2) 寿命を過ぎた古い点を先頭から捨てる（emit が切れても尾はここで自然に消えていく）。
            while (_segments.Count > 0 && now - _segments[0].BirthTime > _lifetime)
                _segments.RemoveAt(0);

            // 3) 現在の点列からメッシュを組み直す。
            RebuildMesh(now);
        }

        /// <summary>
        /// 記録点（＋今の刃位置）を Catmull-Rom で補間し、根元の列と先端の列の間を四角形で埋める。
        /// 頂点は断面ごとに 2 つ：根元側(V=0)と先端側(V=1)。U は帯に沿った位置。
        /// </summary>
        void RebuildMesh(float now)
        {
            _vertices.Clear();
            _colors.Clear();
            _uvs.Clear();
            _indices.Clear();

            // --- 制御点：記録点の列。emit 中は末尾に「今の刃」を足して、帯の先頭を刃に密着させる ---
            _controls.Clear();
            _controls.AddRange(_segments);
            if (_attachHeadToBlade && _emit && _segments.Count > 0 && _bladeBase != null && _bladeTip != null)
            {
                _controls.Add(new Segment { BasePos = BasePosition, TipPos = TipPosition, BirthTime = now });
            }

            int m = _controls.Count;
            if (m < 2)
            {
                // 帯を張れない（点が1つ以下）ならメッシュを空にして描画を止める。
                _mesh.Clear();
                return;
            }

            // --- 補間：各区間 [i, i+1] を (subdivisions+1) 等分して断面を作る ---
            _samples.Clear();
            int steps = _subdivisions + 1;
            for (int i = 0; i < m - 1; i++)
            {
                // Catmull-Rom は前後 1 点ずつ（計4点）を使う。列の端では、端点を外側へ鏡映した“仮の点”で補う。
                Segment p0 = i > 0 ? _controls[i - 1] : Mirror(_controls[0], _controls[1]);
                Segment p1 = _controls[i];
                Segment p2 = _controls[i + 1];
                Segment p3 = i + 2 < m ? _controls[i + 2] : Mirror(_controls[m - 1], _controls[m - 2]);

                // 最終区間だけ終点(f=1)まで含める。それ以外は次区間の始点と重複するので f<1 まで。
                int count = (i == m - 2) ? steps + 1 : steps;
                for (int s = 0; s < count; s++)
                {
                    float f = (float)s / steps;
                    _samples.Add(new Segment
                    {
                        // 根元の列と先端の列を別々に補間する。どちらも同じ f なので断面の対応は崩れない。
                        BasePos = CentripetalCatmullRom(p0.BasePos, p1.BasePos, p2.BasePos, p3.BasePos, f),
                        TipPos = CentripetalCatmullRom(p0.TipPos, p1.TipPos, p2.TipPos, p3.TipPos, f),
                        BirthTime = Mathf.Lerp(p1.BirthTime, p2.BirthTime, f),
                    });
                }
            }

            // --- 頂点：断面ごとに根元側・先端側の 2 頂点 ---
            int n = _samples.Count;
            for (int i = 0; i < n; i++)
            {
                Segment sample = _samples[i];

                // この断面の「古さ」0(刃の直近)〜1(消え際)。色/幅/alpha をこれで決める。
                float age = Mathf.Clamp01((now - sample.BirthTime) / _lifetime);

                // 古い断面ほど帯を細くする。_shrinkPivot の位置（既定=先端）へ両端を寄せる。
                float k = _widthOverLife.Evaluate(age);
                Vector3 pivot = Vector3.Lerp(sample.BasePos, sample.TipPos, _shrinkPivot);
                Vector3 basePos = Vector3.Lerp(pivot, sample.BasePos, k);
                Vector3 tipPos = Vector3.Lerp(pivot, sample.TipPos, k);

                Color c = _colorOverLife.Evaluate(age);
                if (_boostTintAmount > 0f) c = new Color(Mathf.Lerp(c.r, _boostTint.r, _boostTintAmount), Mathf.Lerp(c.g, _boostTint.g, _boostTintAmount),
                                                         Mathf.Lerp(c.b, _boostTint.b, _boostTintAmount), c.a);
                float k2 = _hdrIntensity * _boost;
                Color vcol = new Color(c.r * k2, c.g * k2, c.b * k2, c.a);

                float u = (float)i / (n - 1); // 帯に沿った位置（0=尾 / 1=刃の直近）

                // V=0 が根元側、V=1 が先端側。シェーダーの断面グローはこの V で光の芯の位置を決める。
                _vertices.Add(transform.InverseTransformPoint(basePos));
                _colors.Add(vcol);
                _uvs.Add(new Vector2(u, 0f));

                _vertices.Add(transform.InverseTransformPoint(tipPos));
                _colors.Add(vcol);
                _uvs.Add(new Vector2(u, 1f));
            }

            // 隣接断面をクアッド(2三角形)で連結。断面 i の頂点 index は (2i)=根元, (2i+1)=先端。
            // シェーダーは Cull Off（両面描画）なので巻き順は気にしない。
            for (int i = 0; i < n - 1; i++)
            {
                int a0 = 2 * i;
                int a1 = 2 * i + 1;
                int b0 = 2 * (i + 1);
                int b1 = 2 * (i + 1) + 1;

                _indices.Add(a0); _indices.Add(a1); _indices.Add(b0);
                _indices.Add(a1); _indices.Add(b1); _indices.Add(b0);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_indices, 0);
            _mesh.RecalculateBounds();
        }

        /// <summary>端点 a を、隣の点 b と反対側へ鏡映した仮の制御点（a + (a - b)）。列の両端の補間に使う。</summary>
        static Segment Mirror(Segment a, Segment b)
        {
            return new Segment
            {
                BasePos = 2f * a.BasePos - b.BasePos,
                TipPos = 2f * a.TipPos - b.TipPos,
                BirthTime = a.BirthTime,
            };
        }

        /// <summary>
        /// centripetal Catmull-Rom スプライン（Barry–Goldman の再帰形）で p1→p2 間の位置 f(0..1) を返す。
        /// knot の間隔を「点間距離の平方根」にすると、点の間隔が不揃いでも曲線が行き過ぎて輪を作りにくい
        /// （等間隔 knot の uniform 版は、速い振りの端で膨らんで帯がねじれて見えることがある）。
        /// </summary>
        static Vector3 CentripetalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float f)
        {
            float t0 = 0f;
            float t1 = t0 + Knot(p0, p1);
            float t2 = t1 + Knot(p1, p2);
            float t3 = t2 + Knot(p2, p3);

            float t = Mathf.Lerp(t1, t2, f);

            Vector3 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
            Vector3 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;

            Vector3 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
            Vector3 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;

            return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
        }

        /// <summary>knot 間隔 = 距離^0.5（centripetal）。点が重なっても 0 除算しないよう下限を設ける。</summary>
        static float Knot(Vector3 a, Vector3 b)
        {
            return Mathf.Max(Mathf.Sqrt(Vector3.Distance(a, b)), 1e-4f);
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Temple
{
    /// <summary>
    /// 寺院の機構（大歯車・水車・鐘）。近くで ↑ / G で動かす（GameFlowPresenter.TickMechanisms）。一度動かしたら動いたまま（保存）。
    ///
    /// 【見た目】止まっている間は光の溝が赤く（赤い光に軋んでいる）、動かすと回る部品（_spinners）が回り出し、光が水色に戻る＝祓った。
    ///   鐘（_swinger）は揺れて止まる。つながった跳ね橋（_bridge）があれば下ろす。封印の扉（TempleGate）は扉の側がこの機構を見る。
    /// </summary>
    public sealed class TempleMechanism : MonoBehaviour
    {
        [SerializeField] string _id = "gear";
        [Tooltip("案内の文（「大歯車を回す」など）")]
        [SerializeField] string _verb = "大歯車を回す";
        [Tooltip("動かした時の知らせ")]
        [SerializeField] string _notice = "大歯車が回りだした";
        [Tooltip("操作する所（この近く _range m で操作できる）")]
        [SerializeField] Transform _lever;
        [SerializeField] float _range = 3f;
        [Tooltip("回る部品（自分の Z 軸まわりに回る）")]
        [SerializeField] Transform[] _spinners;
        [SerializeField] float _spinSpeed = 40f;
        [Tooltip("揺れる部品（鐘。X 軸まわりに揺れて止まる）")]
        [SerializeField] Transform _swinger;
        [Tooltip("光る部品（AncientMachine／AncientGlow。止まっている間は赤、動くと水色）")]
        [SerializeField] Renderer[] _glows;
        [Tooltip("つながった跳ね橋（動かすと下りる）")]
        [SerializeField] TempleBridge _bridge;

        static readonly Color Dormant = new Color(2.2f, 0.35f, 0.25f);
        static readonly Color Purified = new Color(2.2f, 1.7f, 1.2f); // 12-12：シアン → 夜明けの暖かい白（WorldBible 1 節）
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        bool _active;
        float _spin;     // 回りだしの速さ（0..1、動かしてから 2 秒で全速）
        float _swingT = -1f;
        MaterialPropertyBlock _mpb;

        public string Id => _id;
        public string Verb => _verb;
        public string Notice => _notice;
        public bool IsActive => _active;
        public float Range => _range;
        public Vector3 LeverPosition => _lever != null ? _lever.position : transform.position;

        /// <summary>
        /// 動かした時に遠くで動く物（跳ね橋）を見せるカメラの的（2026-10-28、仕掛けが動いた時のカット）。跳ね橋が無ければ false。
        /// point＝見る所、radius＝収めたい大きさ(m)、seconds＝動いている長さ。
        /// </summary>
        public bool TryGetShowcase(out Vector3 point, out float radius, out float seconds)
        {
            point = default; radius = 0f; seconds = 0f;
            if (_bridge == null) return false;
            point = _bridge.ShowcasePoint;
            radius = 16f; // 長さ 28m の橋板の半分ほど
            seconds = _bridge.LowerSeconds;
            return true;
        }

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string id, string verb, string notice, Transform lever, Transform[] spinners, Transform swinger,
                              Renderer[] glows, TempleBridge bridge)
        {
            _id = id;
            _verb = verb;
            _notice = notice;
            _lever = lever;
            _spinners = spinners;
            _swinger = swinger;
            _glows = glows;
            _bridge = bridge;
            ApplyGlow();
        }

        void Awake() => ApplyGlow();

        /// <summary>動かす（instant＝保存から戻す時。回る部品は全速から、鐘は揺らさない）。動かしたら true。</summary>
        public bool Activate(bool instant)
        {
            if (_active) return false;
            _active = true;
            _spin = instant ? 1f : 0f;
            _swingT = instant ? -1f : 0f;
            if (_bridge != null) _bridge.Lower(instant);
            ApplyGlow();
            return true;
        }

        void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            _spin = Mathf.Min(1f, _spin + dt / 2f);
            if (_spinners != null)
                foreach (var s in _spinners)
                    if (s != null) s.Rotate(0f, 0f, _spinSpeed * _spin * dt, Space.Self);
            if (_swinger != null && _swingT >= 0f)
            {
                // 鐘：振れ幅 35° から 6 秒で減衰しながら揺れる（周期 1.6 秒）。
                _swingT += dt;
                float amp = 35f * Mathf.Exp(-_swingT * 0.6f);
                _swinger.localRotation = Quaternion.Euler(amp * Mathf.Sin(_swingT * Mathf.PI * 2f / 1.6f), 0f, 0f);
                if (_swingT > 8f) { _swingT = -1f; _swinger.localRotation = Quaternion.identity; }
            }
        }

        void ApplyGlow()
        {
            if (_glows == null) return;
            _mpb ??= new MaterialPropertyBlock();
            Color c = _active ? Purified : Dormant;
            foreach (var r in _glows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(GlowColorId, c);
                _mpb.SetColor(ColorId, c);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}

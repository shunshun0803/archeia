using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 呼び針（第 5 章）：決まった場所に立てる雷を誘う針。立てると 20 秒間、近く（40m）の落雷を引き寄せ、
    /// 嵐の目もこちらへ寄ってくる（<see cref="LureState"/>）。呼び針に落ちた雷は周り 5m の全員（敵もプレイヤーも）に当たる。
    /// 敵の群れの真ん中に誘って一掃する・封印された宝物庫の封印を焼くために使う。
    /// 見た目は先の尖った鉄の針と、立てている間だけ光る輪（立っていない時は暗い）。
    /// </summary>
    public sealed class FortressLureSpot : MonoBehaviour
    {
        [SerializeField] string _id;
        [SerializeField] string _label;
        [SerializeField] Transform _tip;
        [SerializeField] Renderer[] _glows;
        [SerializeField] Light _light;
        [Tooltip("この呼び針の落雷で焼ける封印（宝物庫）。無ければ null")]
        [SerializeField] FortressBarrier _seal;
        [SerializeField] float _sealRadius = 12f;

        public const float Range = 3.2f;

        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        readonly LureState _state = new LureState();
        MaterialPropertyBlock _mpb;
        float _shown = -1f;

        public string Id => _id;
        public string Label => _label;
        public Vector3 TipPosition => _tip != null ? _tip.position : transform.position + Vector3.up * 5f;
        public Vector3 Position => transform.position;
        public FortressBarrier Seal => _seal;
        public float SealRadius => _sealRadius;
        public bool IsActive => _state.IsActive(Time.time);
        public float Remaining => _state.Remaining(Time.time);
        public float EyePull => _state.EyePull(Time.time);

        public void Configure(string id, string label, Transform tip, Renderer[] glows, Light light, FortressBarrier seal)
        {
            _id = id; _label = label; _tip = tip; _glows = glows; _light = light; _seal = seal;
        }

        public void Activate() => _state.Activate(Time.time);
        public void Deactivate() => _state.Activate(float.NegativeInfinity);

        void Awake() { _mpb = new MaterialPropertyBlock(); Apply(0f); }

        void Update()
        {
            float g = _state.IsActive(Time.time) ? 0.7f + 0.3f * Mathf.Sin(Time.time * 14f) : 0f;
            if (Mathf.Approximately(g, _shown) && g <= 0f) return;
            Apply(g);
        }

        void Apply(float g)
        {
            _shown = g;
            _mpb ??= new MaterialPropertyBlock();
            Color c = Color.Lerp(new Color(0.5f, 0.15f, 0.12f), new Color(1.6f, 0.8f, 2.8f), g);
            if (_glows != null)
                foreach (var r in _glows)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(GlowColorId, c);
                    _mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (_light != null) { _light.intensity = Mathf.Lerp(0.3f, 4.5f, g); _light.color = new Color(0.75f, 0.55f, 1f); }
        }
    }
}

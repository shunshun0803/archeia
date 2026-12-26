using TinkerTinker.Field;
using UnityEngine;

namespace TinkerTinker.Lantern
{
    /// <summary>
    /// 霧払いの灯籠（第 3 章「霧の湿地」。シーンに置き、GameFlowConfig._lanterns に登録）。
    ///
    /// 【決まり】近くで ↑ / G で灯す（GameFlowPresenter.TickLanterns）。灯すと周りの霧が押し退けられるように晴れる
    ///   （MarshFogController.SetClearer に、半径を LanternState.RadiusFactor で広げながら書く）。
    ///   大灯籠・灯籠はずっと灯る（保存）、残り火の灯籠はしばらくで縮んで消える（灯の足場が沈む）。
    /// 【見た目】炎の結晶（_flames、AncientGlow の _Color を MPB で）と点光源。消えている間は燻った暗い橙、
    ///   灯ると明るい琥珀で揺らぎ、残り火の消えかけは激しく明滅して知らせる。
    /// 【晴れの中心】_clearCenter（無ければ自分）。灯台の灯のように灯が高い所にある物は、晴れの中心を地面の近くに置く
    ///   （球なので、高い所を中心にすると地面まで届かない）。
    /// </summary>
    public sealed class FogLantern : MonoBehaviour
    {
        [Tooltip("保存の名前（地方の中で一意。「forest」など）")]
        [SerializeField] string _id = "lantern";
        [Tooltip("知らせに出す名前（「白骨の森の大灯籠」など）")]
        [SerializeField] string _label = "灯籠";
        [SerializeField] LanternKind _kind = LanternKind.Small;
        [Tooltip("晴らす半径(m)")]
        [SerializeField] float _radius = 15f;
        [Tooltip("残り火の灯っている秒数")]
        [SerializeField] float _duration = 40f;
        [Tooltip("操作できる距離(m)")]
        [SerializeField] float _range = 2.6f;
        [SerializeField] Transform _interactPoint;
        [SerializeField] Transform _clearCenter;
        [SerializeField] MarshFogController _fog;
        [SerializeField] Renderer[] _flames;
        [SerializeField] Light _light;
        [SerializeField] float _lightIntensity = 2.6f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color UnlitColor = new Color(0.22f, 0.09f, 0.04f);
        static readonly Color LitColor = new Color(3.4f, 1.7f, 0.55f);

        LanternState _state;
        MaterialPropertyBlock _mpb;
        float _flicker;

        public string Id => _id;
        public string Label => _label;
        public LanternKind Kind => _kind;
        public float Range => _range;
        public Vector3 Position => _interactPoint != null ? _interactPoint.position : transform.position;
        public Vector3 ClearCenter => _clearCenter != null ? _clearCenter.position : transform.position;
        public LanternState State => _state ??= new LanternState(_kind, _duration);
        public bool IsLit => State.IsLit;
        /// <summary>今晴らしている半径(m)（灯の足場が浮かぶかの判定に使う）。</summary>
        public float ActiveRadius => _radius * State.RadiusFactor;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string id, string label, LanternKind kind, float radius, float duration, MarshFogController fog,
                              Transform interactPoint, Transform clearCenter, Renderer[] flames, Light light)
        {
            _id = id; _label = label; _kind = kind; _radius = radius; _duration = duration; _fog = fog;
            _interactPoint = interactPoint; _clearCenter = clearCenter; _flames = flames; _light = light;
            _state = null;
        }

        /// <summary>灯す（instant＝保存から戻す時。最初から半径いっぱい）。灯せたら true。</summary>
        public bool Ignite(bool instant = false)
        {
            if (!State.Light(instant)) return false;
            Apply();
            return true;
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _flicker = Random.value * 10f;
            Apply();
        }

        void OnDisable()
        {
            if (_fog != null) _fog.SetClearer(_clearCenter != null ? _clearCenter : transform, 0f);
        }

        void Update()
        {
            bool wasLit = State.IsLit;
            State.Tick(Time.deltaTime);
            if (wasLit || State.IsLit) Apply();
        }

        void Apply()
        {
            var center = _clearCenter != null ? _clearCenter : transform;
            if (_fog != null) _fog.SetClearer(center, ActiveRadius);

            // 炎：灯っている間は柔らかく揺らぎ、消えかけは激しく明滅。消えている時は燻った暗い橙。
            _flicker += Time.deltaTime * (State.Fading ? 14f : 3.1f);
            float wave = State.Fading
                ? 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(_flicker))
                : 0.88f + 0.12f * Mathf.Sin(_flicker) * Mathf.Sin(_flicker * 0.37f + 1.3f);
            float grow = State.IsLit ? Mathf.Clamp01(State.Age / 0.6f) : 0f;
            Color c = Color.Lerp(UnlitColor, LitColor * wave, grow);
            if (_flames != null)
                foreach (var r in _flames)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (_light != null)
            {
                _light.enabled = State.IsLit;
                _light.intensity = _lightIntensity * wave * grow;
            }
        }
    }
}

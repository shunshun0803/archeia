using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 炉の火の祭壇（各層に 1 基）の見た目。消えている間は暗い赤、溜めている間は進み具合に応じて橙へ明るくなり、灯ると明るく揺らめく。
    /// 状態（灯った・溜めの進み）は VolcanoPresenter が <see cref="SetState"/> で渡す（このクラスは決まりを持たない）。
    /// </summary>
    public sealed class VolcanoAltar : MonoBehaviour
    {
        [SerializeField] int _layer;
        [SerializeField] Renderer[] _glows;
        [SerializeField] Light _light;
        [SerializeField] ParticleSystem _flames;
        [SerializeField] bool _usesFlameSheet;

        public const float Range = 3.4f;

        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        MaterialPropertyBlock _mpb;
        bool _lit;
        float _progress;
        GameObject _beacon;
        Renderer _beaconRenderer;

        public int Layer => _layer;
        public Vector3 Position => transform.position;
        public bool IsLit => _lit;

        public void Configure(int layer, Renderer[] glows, Light light, ParticleSystem flames, bool usesFlameSheet = false)
        {
            _layer = layer; _glows = glows; _light = light; _flames = flames; _usesFlameSheet = usesFlameSheet;
        }

        /// <summary>灯っているか／溜めの進み 0..1。</summary>
        public void SetState(bool lit, float progress)
        {
            _lit = lit;
            _progress = Mathf.Clamp01(progress);
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            CreateBeacon();
        }

        /// <summary>
        /// 未点灯の祭壇を遠くからでも一目で発見できるようにする橙金の光の柱（灯すと消える）。
        /// </summary>
        void CreateBeacon()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "AltarBeacon";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 13f, 0f);
            go.transform.localScale = new Vector3(0.55f, 13f, 0.55f);

            var mr = go.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            // 半透明の光の柱として描画（URP Unlit Transparent 設定）
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", new Color(1.0f, 0.52f, 0.16f, 0.28f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _beacon = go;
            _beaconRenderer = mr;
        }

        void Update()
        {
            Color c;
            float intensity;
            float flick = 0.5f + 0.5f * Mathf.Sin(Time.time * 11f) * Mathf.Sin(Time.time * 4.3f + 1f);
            if (_lit)
            {
                c = Color.Lerp(new Color(2.6f, 0.9f, 0.18f), new Color(3.4f, 1.6f, 0.4f), flick);
                intensity = 3.4f + 1.2f * flick;
            }
            else
            {
                // 暗い赤 → 溜めるほど橙。
                c = Color.Lerp(new Color(0.55f, 0.08f, 0.05f), new Color(3f, 1.2f, 0.3f), _progress);
                intensity = Mathf.Lerp(0.5f, 3.2f, _progress) * (_progress > 0f ? 0.8f + 0.4f * flick : 1f);
            }
            _mpb ??= new MaterialPropertyBlock();
            if (_glows != null)
                foreach (var r in _glows)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(GlowColorId, c);
                    _mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (_beacon != null)
            {
                bool showBeacon = !_lit;
                if (_beacon.activeSelf != showBeacon) _beacon.SetActive(showBeacon);
                if (showBeacon && _beaconRenderer != null)
                {
                    float pulse = 0.22f + 0.14f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f)) + _progress * 0.25f;
                    _beaconRenderer.GetPropertyBlock(_mpb);
                    _mpb.SetColor("_BaseColor", new Color(1.0f, 0.56f, 0.18f, pulse));
                    _beaconRenderer.SetPropertyBlock(_mpb);
                }
            }
            if (_light != null)
            {
                _light.color = new Color(1f, 0.5f, 0.2f);
                _light.intensity = intensity;
                _light.range = _lit ? 18f : 10f;
            }
            if (_flames != null)
            {
                // くすぶり → 溜め → 点火で、火皿を起点に炎の高さと密度を上げる。
                float heat = _lit ? 1f : _progress * 0.72f;
                var main = _flames.main;
                var em = _flames.emission;
                if (_usesFlameSheet)
                {
                    main.startSizeX = Mathf.Lerp(0.22f, 1.1f, heat);
                    main.startSizeY = Mathf.Lerp(0.38f, 2.75f, heat) * (0.94f + flick * 0.12f);
                    main.startColor = Color.Lerp(new Color(0.75f, 0.22f, 0.13f, 0.55f), Color.white, heat);
                    em.rateOverTime = Mathf.Lerp(3f, 16f, heat);
                }
                else
                {
                    main.startSize = Mathf.Lerp(0.13f, 0.55f, heat);
                    main.startSpeed = Mathf.Lerp(0.35f, 2.1f, heat);
                    em.rateOverTime = Mathf.Lerp(2f, 30f, heat);
                }
            }
        }
    }
}

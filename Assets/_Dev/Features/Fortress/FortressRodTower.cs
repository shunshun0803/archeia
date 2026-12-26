using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 避雷針の塔 1 基（第 5 章）。落雷を受けると 40 秒間「充電」され、コイルと先端の玉が赤から水色に光る（電気が通った印）。
    /// （2026-11-27 から仕掛けは動かさない＝動かすのは FortressCallRod。嵐の見た目と、サメ戦の祭壇の避雷針に使う。）充電の長さ・光り方は <see cref="RodChargeState"/>（純粋ロジック）が決める。
    ///
    /// 【見た目】AncientGlow 系のマテリアルの色（_GlowColor / _Color）を MaterialPropertyBlock で赤⇄水色に。点光源も同じ色で、充電の最初は脈打つ。
    ///   光る部品は Awake で子から自動で集める（名前が RodCoil / RodTip の物）＝建物の組み立てが部品を渡さなくてよい。
    /// 【時間】ゲーム時間（Time.time）。ポーズ・ヒットストップ中は進まない。
    /// </summary>
    public sealed class FortressRodTower : MonoBehaviour
    {
        [SerializeField] string _id;
        [SerializeField] string _label;
        [Tooltip("柱の先端（電線の端・落雷の的）のワールド位置")]
        [SerializeField] Vector3 _top;
        [SerializeField] Renderer[] _glows;
        [SerializeField] Light _light;

        static readonly Color Dormant = new Color(2.2f, 0.35f, 0.25f);
        static readonly Color Charged = new Color(0.3f, 1.7f, 2.6f);
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        readonly RodChargeState _charge = new RodChargeState();
        MaterialPropertyBlock _mpb;
        float _shownGlow = -1f;

        public string Id => _id;
        public string Label => _label;
        public Vector3 Top => _top;

        /// <summary>今、電気が通っているか（落雷から 40 秒）。</summary>
        public bool IsCharged => _charge.IsCharged(Time.time);
        public float ChargeRemaining => _charge.Remaining(Time.time);

        public void Configure(string id, string label, Vector3 top)
        {
            _id = id;
            _label = label;
            _top = top;
        }

        void Awake() => AutoWire();

        void AutoWire()
        {
            if (_glows == null || _glows.Length == 0)
            {
                var list = new List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("RodCoil") || r.name.StartsWith("RodTip")) list.Add(r);
                _glows = list.ToArray();
            }
            if (_light == null) _light = GetComponentInChildren<Light>(true);
            _mpb ??= new MaterialPropertyBlock();
            Apply(0f, true);
        }

        /// <summary>落雷を受けた（40 秒の充電を始める／当て直す）。</summary>
        public void Strike() => _charge.Strike(Time.time);

        /// <summary>充電を強制的に切る（デバッグ・テスト用）。</summary>
        public void ClearCharge() => _charge.Strike(float.NegativeInfinity);

        void Update()
        {
            float g = _charge.Glow(Time.time);
            if (Mathf.Approximately(g, _shownGlow) && g <= 0f) return;
            Apply(g, false);
        }

        void Apply(float glow, bool force)
        {
            if (!force && Mathf.Approximately(glow, _shownGlow)) return;
            _shownGlow = glow;
            _mpb ??= new MaterialPropertyBlock();
            Color c = Color.Lerp(Dormant, Charged, glow);
            if (_glows != null)
                foreach (var r in _glows)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(GlowColorId, c);
                    _mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (_light != null)
            {
                _light.color = Color.Lerp(new Color(1f, 0.3f, 0.25f), new Color(0.45f, 0.85f, 1f), glow);
                // 充電中は脈打つ（落雷の直後ほど強く）。
                float pulse = glow > 0f ? 1f + 0.35f * Mathf.Sin(Time.time * 18f) * glow : 1f;
                _light.intensity = Mathf.Lerp(1.8f, 5f, glow) * pulse;
                _light.range = Mathf.Lerp(14f, 24f, glow);
            }
        }
    }
}

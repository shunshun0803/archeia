using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 「雷を呼ぶ避雷針」（第 5 章、2026-11-27 のギミック整理）。第 5 章の仕掛けの決まりは<b>これ 1 つだけ</b>：
    /// 仕掛け（門・昇降機・壊せる壁・封印）の横に立つこの針の前で ↑ / G → 足元に予告の円 → 約 2 秒後に雷が針へ落ちる → 仕掛けが動いて、そのまま動いたままになる。
    /// 嵐の目の位置・運は関係しない。以前は「避雷針に落ちるのを待つ／呼び針を立てて引き寄せる」の 2 つの仕組みがあり、遊び手に伝わらなかった。
    ///
    /// 【見た目】開く前＝赤くゆっくり脈打つ（「触れるもの」の目印）／呼んだ後（落ちるまで）＝白紫に激しく明滅／開いた後＝水色で静かに光る。
    /// 【状態】Pending（雷待ち）と Done（済）は FortressPresenter が書く。Done はセーブから復元する（<see cref="MarkDone"/>）。
    /// </summary>
    public sealed class FortressCallRod : MonoBehaviour
    {
        [SerializeField] string _id;
        [SerializeField] string _label;
        [SerializeField] Transform _tip;
        [SerializeField] Renderer[] _glows;
        [SerializeField] Light _light;

        public const float Range = 3.4f;

        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        MaterialPropertyBlock _mpb;

        public string Id => _id;
        public string Label => _label;
        public Vector3 TipPosition => _tip != null ? _tip.position : transform.position + Vector3.up * 5f;
        public Vector3 Position => transform.position;
        public bool IsPending { get; private set; }
        public bool IsDone { get; private set; }

        public void Configure(string id, string label, Transform tip, Renderer[] glows, Light light)
        {
            _id = id; _label = label; _tip = tip; _glows = glows; _light = light;
        }

        /// <summary>雷待ちにする（呼んだ瞬間）。</summary>
        public void BeginCall() { if (!IsDone) IsPending = true; }

        /// <summary>雷が落ちて仕掛けが動いた（以後は動いたまま）。</summary>
        public void MarkDone() { IsDone = true; IsPending = false; }

        void Awake() => _mpb = new MaterialPropertyBlock();

        void Update()
        {
            Color c;
            float intensity;
            if (IsDone) { c = new Color(0.3f, 1.7f, 2.6f); intensity = 2.4f; }
            else if (IsPending)
            {
                float f = 0.5f + 0.5f * Mathf.Sin(Time.time * 40f);
                c = Color.Lerp(new Color(1.6f, 0.8f, 2.8f), new Color(3f, 3f, 3.4f), f);
                intensity = 2f + 5f * f;
            }
            else
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f);
                c = Color.Lerp(new Color(0.9f, 0.2f, 0.16f), new Color(2.2f, 0.35f, 0.25f), p);
                intensity = 0.8f + 1.4f * p;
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
            if (_light != null)
            {
                _light.color = IsDone ? new Color(0.45f, 0.85f, 1f) : (IsPending ? new Color(0.8f, 0.75f, 1f) : new Color(1f, 0.3f, 0.25f));
                _light.intensity = intensity;
                _light.range = 14f;
            }
        }
    }
}

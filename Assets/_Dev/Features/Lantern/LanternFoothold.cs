using UnityEngine;

namespace TinkerTinker.Lantern
{
    /// <summary>
    /// 灯の足場（第 3 章）：灯った灯籠の晴れの中にある間だけ、沼の底から浮かび上がって乗れる古代の石。
    ///
    /// 【決まり】_lanterns のどれかが灯っていて、自分がその晴れの内側（LanternMath.InsideClear）にあれば浮かぶ。
    ///   残り火の灯籠が消えると（半径が縮むと）沈む＝乗っていたら深い沼に落ち、潮の仕組みで岸へ戻される。
    ///   浮かび具合は LanternMath.StepRise で 0..1、SolidRise 以上の間だけ当たり判定がある。
    /// 【見た目】_visual を沈んだ位置（_sunkDepth 下）から上がらせ、刻まれた光（_glow）を浮かび具合で明るく。
    /// </summary>
    public sealed class LanternFoothold : MonoBehaviour
    {
        [SerializeField] FogLantern[] _lanterns;
        [SerializeField] Transform _visual;
        [SerializeField] Collider _collider;
        [SerializeField] Renderer _glow;
        [SerializeField] float _sunkDepth = 1.1f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color GlowColor = new Color(2.4f, 1.3f, 0.45f);

        float _rise;
        MaterialPropertyBlock _mpb;
        Vector3 _restLocal;

        public float Rise => _rise;
        public bool Solid => _rise >= LanternMath.SolidRise;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(FogLantern[] lanterns, Transform visual, Collider collider, Renderer glow)
        {
            _lanterns = lanterns; _visual = visual; _collider = collider; _glow = glow;
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (_visual != null) _restLocal = _visual.localPosition;
            Apply();
        }

        void Update()
        {
            bool lit = false;
            if (_lanterns != null)
                foreach (var l in _lanterns)
                    if (l != null && l.IsLit && LanternMath.InsideClear(transform.position, l.ClearCenter, l.ActiveRadius)) { lit = true; break; }
            float next = LanternMath.StepRise(_rise, lit, Time.deltaTime);
            if (Mathf.Approximately(next, _rise)) return;
            _rise = next;
            Apply();
        }

        void Apply()
        {
            float r = Mathf.SmoothStep(0f, 1f, _rise);
            if (_visual != null) _visual.localPosition = _restLocal + Vector3.down * _sunkDepth * (1f - r);
            if (_collider != null) _collider.enabled = Solid;
            if (_glow != null)
            {
                _glow.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, GlowColor * r);
                _glow.SetPropertyBlock(_mpb);
                _glow.enabled = r > 0.02f;
            }
        }
    }
}

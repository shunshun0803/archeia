using UnityEngine;

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 灯火台 1 基（シーンに置く。StartAreaBuilder などの組み立てツールが作る）。
    /// 見た目は「古代の灯火」：石の台座に光る結晶と点光源。灯っていない時は暗く、灯ると明るく揺らめく。
    /// 休む位置（<see cref="RestPoint"/>）はプレイヤーが座る場所と向き（灯火台の方を向く）。
    /// </summary>
    public sealed class Bonfire : MonoBehaviour
    {
        [Tooltip("プレイヤーが座る場所と向き（灯火台の方を向く）。未設定なら灯火台の手前 1.3m")]
        [SerializeField] Transform _restPoint;
        [SerializeField] Light _light;
        [Tooltip("灯ると明るくなる光（AncientGlow のマテリアル。_Pulse を上げる）")]
        [SerializeField] Renderer[] _glows;
        [SerializeField] ParticleSystem _flame;

        [SerializeField] float _unlitIntensity = 0.4f;
        [SerializeField] float _litIntensity = 4f;

        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        MaterialPropertyBlock _mpb;
        bool _lit;
        float _level; // 0=消えている 1=灯っている（なめらかに）

        public Vector3 Position => transform.position;

        /// <summary>灯っているか（地図の色分け用）。</summary>
        public bool IsLit => _lit;

        public Pose RestPose
        {
            get
            {
                if (_restPoint != null) return new Pose(_restPoint.position, _restPoint.rotation);
                Vector3 p = transform.position - transform.forward * 1.3f;
                return new Pose(p, Quaternion.LookRotation(transform.forward));
            }
        }

        public void SetLit(bool lit)
        {
            _lit = lit;
            if (_flame != null)
            {
                if (lit && !_flame.isPlaying) _flame.Play();
                else if (!lit && _flame.isPlaying) _flame.Stop();
            }
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            SetLit(false);
            Apply(0f);
        }

        void Update()
        {
            _level = Mathf.MoveTowards(_level, _lit ? 1f : 0f, Time.deltaTime * 1.5f);
            Apply(_level);
        }

        void Apply(float level)
        {
            // 灯っている時はゆらめく（2 つの sin を重ねた不規則な明滅）。
            float flicker = _lit ? 1f + 0.12f * Mathf.Sin(Time.time * 11f) + 0.08f * Mathf.Sin(Time.time * 23f + 1.3f) : 1f;
            if (_light != null) _light.intensity = Mathf.Lerp(_unlitIntensity, _litIntensity, level) * flicker;
            if (_glows == null) return;
            _mpb ??= new MaterialPropertyBlock(); // Play 中の再コンパイルで消えても落ちない
            foreach (var r in _glows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PulseId, Mathf.Lerp(0.25f, 2.2f, level) * flicker);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}

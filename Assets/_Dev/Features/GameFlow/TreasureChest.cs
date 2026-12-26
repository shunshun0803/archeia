using UnityEngine;

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 宝箱 1 つ（古代の石の箱。組み立ては Field/Editor/TreasureBuilder）。
    ///
    /// 【役割】見た目だけを持つ（蓋が開く・光が消える）。近づいた時の案内・開ける操作・中身の付与・保存は GameFlowPresenter が行う
    /// （灯火台・近道の扉と同じ分担）。開けたかどうかは ProgressModel に「地方:id」で保存され、次からはシーン開始時に開いた状態。
    /// 【見た目】閉じている間は合わせ目の光の溝がゆっくり脈打ち、小さな灯りが周りを照らす＝暗い寄り道の奥でも見つけやすい。
    /// 開けると蓋が後ろへ 105° 開き（0.7 秒）、光が消える。
    /// </summary>
    public sealed class TreasureChest : MonoBehaviour
    {
        [SerializeField] string _id;
        [SerializeField] TreasureKind _kind;
        [Tooltip("蓋の回転の軸（箱の後ろの上の辺）。ローカル x 軸まわりに開く")]
        [SerializeField] Transform _lid;
        [Tooltip("合わせ目の光（AncientGlow の Renderer）")]
        [SerializeField] Renderer[] _glows;
        [SerializeField] Light _light;
        [Tooltip("開けられる距離(m)")]
        [SerializeField] float _range = 2.4f;

        const float OpenSeconds = 0.7f;
        const float OpenAngle = 105f;
        static readonly int PulseId = Shader.PropertyToID("_Pulse");

        MaterialPropertyBlock _mpb;
        float _openT;
        float _lightIntensity = -1f;

        public string Id => _id;
        public TreasureKind Kind => _kind;
        public float Range => _range;
        public Vector3 Position => transform.position;
        public bool IsOpened { get; private set; }

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string id, TreasureKind kind, Transform lid, Renderer[] glows, Light light)
        {
            _id = id;
            _kind = kind;
            _lid = lid;
            _glows = glows;
            _light = light;
        }

        /// <summary>開ける。instant＝シーン開始時に保存から戻す時（演出なしで開いた姿に）。</summary>
        public void Open(bool instant)
        {
            if (IsOpened) return;
            IsOpened = true;
            _openT = instant ? 1f : 0f;
            Apply(_openT);
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (_light != null) _lightIntensity = _light.intensity;
        }

        void Update()
        {
            if (!IsOpened)
            {
                // 閉じている間：光の溝をゆっくり脈打たせる（遠くからも「何かある」とわかる）。
                SetGlow(0.9f + 0.5f * Mathf.Sin(Time.time * 2.2f));
                return;
            }
            if (_openT >= 1f) return;
            _openT = Mathf.Min(1f, _openT + Time.deltaTime / OpenSeconds);
            Apply(_openT);
        }

        void Apply(float t)
        {
            // 蓋は勢いよく開いて最後にゆっくり止まる（ease-out）。
            float k = 1f - (1f - t) * (1f - t);
            if (_lid != null) _lid.localRotation = Quaternion.Euler(-OpenAngle * k, 0f, 0f);
            SetGlow(Mathf.Lerp(1.4f, 0f, t));
            if (_light != null)
            {
                if (_lightIntensity < 0f) _lightIntensity = _light.intensity;
                _light.intensity = Mathf.Lerp(_lightIntensity, 0f, t);
                _light.enabled = t < 1f;
            }
        }

        void SetGlow(float pulse)
        {
            if (_glows == null) return;
            _mpb ??= new MaterialPropertyBlock();
            foreach (var r in _glows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PulseId, pulse);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}

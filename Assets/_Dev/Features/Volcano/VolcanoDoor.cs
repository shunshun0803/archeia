using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 層から下へ降りる道をふさぐ鉄の扉。祭壇の火が灯ると溝が冷え、床へ沈んで開く（開き始めた瞬間に当たり判定を切る）。
    /// 一度開いたら閉じない（保存は VolcanoPresenter が祭壇の鍵で行い、シーンの始めに instant: true で開いた状態にする）。
    /// 当たり判定は道の幅より広い＝崖の縁の細い所を回り込んで通り抜けられない。
    /// </summary>
    public sealed class VolcanoDoor : MonoBehaviour
    {
        [SerializeField] int _layer;
        [SerializeField] Transform _visual;
        [SerializeField] Collider[] _colliders;
        [SerializeField] Transform _showcase;
        [SerializeField] float _sinkDepth = 9f;

        [SerializeField] Renderer[] _grooves;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color HotGroove = new Color(2.3f, 0.85f, 0.18f);
        static readonly Color ColdGroove = new Color(0.16f, 0.075f, 0.060f);
        MaterialPropertyBlock _properties;

        const float OpenSeconds = 2.6f;

        float _t = -1f;
        Vector3 _closedLocal;
        bool _captured;

        public int Layer => _layer;
        public bool IsOpen => _t >= 0f;
        public Vector3 ShowcasePoint => _showcase != null ? _showcase.position : transform.position + Vector3.up * 3f;
        public Vector3 Position => transform.position;

        public void Configure(int layer, Transform visual, Collider[] colliders, Transform showcase, float sinkDepth, Renderer[] grooves = null)
        {
            _layer = layer; _visual = visual; _colliders = colliders; _showcase = showcase; _sinkDepth = sinkDepth; _grooves = grooves;
        }

        void Capture()
        {
            if (_captured || _visual == null) return;
            _closedLocal = _visual.localPosition;
            _captured = true;
        }

        void Awake() => Capture();

        /// <summary>開く。instant＝シーンの始めに保存から戻す時（演出なしで開いた状態）。</summary>
        public void Open(bool instant)
        {
            if (IsOpen) return;
            Capture();
            _t = instant ? 1f : 0f;
            if (_colliders != null) foreach (var c in _colliders) if (c != null) c.enabled = false;
            Apply();
        }

        void Update()
        {
            if (_t < 0f || _t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.deltaTime / OpenSeconds);
            Apply();
        }

        void Apply()
        {
            if (_visual == null) return;
            float k = _t * _t * (3f - 2f * _t); // 重く動き出して止まる
            float shake = _t < 1f ? Mathf.Sin(_t * 80f) * 0.05f * (1f - _t) : 0f;
            _visual.localPosition = _closedLocal + new Vector3(shake, -_sinkDepth * k, 0f);
            if (_grooves != null)
            {
                // 戸板が隠れる前に琥珀の光を落とし、赤熱が引いていく様子を見せる。
                _properties ??= new MaterialPropertyBlock();
                var color = Color.Lerp(HotGroove, ColdGroove, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t * 2f)));
                foreach (var groove in _grooves)
                {
                    if (groove == null) continue;
                    groove.GetPropertyBlock(_properties);
                    _properties.SetColor(ColorId, color);
                    groove.SetPropertyBlock(_properties);
                }
            }
            if (_t >= 1f) _visual.gameObject.SetActive(false);
        }
    }
}

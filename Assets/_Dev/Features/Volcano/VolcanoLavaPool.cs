using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 炉の鼓動で上下する溶岩だまり 1 つ（低い道の上）。Layer 1..3＝その層の祭壇を灯すと低いまま固定される／0＝祭壇の無い最後の関門（常に脈打つ）。
    /// 見た目の形と接触判定の範囲は別で、水面の高さは <see cref="VolcanoPoolRules.SurfaceY"/>。決まり（いつ浸かるか）は VolcanoPresenter。
    /// </summary>
    public sealed class VolcanoLavaPool : MonoBehaviour
    {
        [SerializeField] int _layer;
        [SerializeField] float _radius = 4f;
        [SerializeField] float _floorY;
        [SerializeField] Transform _disc;
        [SerializeField] Light _light;
        [SerializeField] Renderer _surfaceRenderer;

        public Renderer SurfaceRenderer => _surfaceRenderer;

        public int Layer => _layer;
        public float Radius => _radius;
        public float FloorY => _floorY;
        public Vector3 Center => transform.position;
        public float Height { get; private set; }

        public void Configure(int layer, float radius, float floorY, Transform disc, Light light, Renderer surfaceRenderer = null)
        {
            _layer = layer; _radius = radius; _floorY = floorY; _disc = disc; _light = light; _surfaceRenderer = surfaceRenderer;
        }

        public float SurfaceY => VolcanoPoolRules.SurfaceY(_floorY, Height);

        /// <summary>鼓動の高さ h を反映して溶岩の面を動かす。</summary>
        public void Apply(float h)
        {
            Height = h;
            if (_disc == null) return;
            float s = VolcanoPoolRules.DiscScale(_floorY, h);
            bool show = s > 0.01f;
            if (_disc.gameObject.activeSelf != show) _disc.gameObject.SetActive(show);
            if (_light != null) _light.enabled = show;
            if (!show) return;
            var p = transform.position;
            _disc.position = new Vector3(p.x, SurfaceY, p.z);
            // 旧シーンの円盤だけは元の伸縮を保つ。新しい面は道の幅に合わせた形を維持する。
            if (_surfaceRenderer == null)
                _disc.localScale = new Vector3(_radius * 2f * s, 0.08f, _radius * 2f * s);
            if (_light != null)
            {
                _light.intensity = 2.5f * s;
                _light.transform.position = new Vector3(p.x, SurfaceY + 1.2f, p.z);
            }
        }
    }
}

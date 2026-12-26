using Shun0.Foundations;
using UnityEngine;

namespace TinkerTinker.WingShield
{
    /// <summary>
    /// 熾火の翼盾の View：4 枚の板の回転・扇形の光の膜・パリィの火の粉を描く（判定は持たない）。
    ///
    /// 設計の意図：
    /// - 板は「回転の軸（_bladePivots）」の子に置く。軸のローカル Z 回りに角度だけ回す＝板の形（今は仮の細長い四角、
    ///   後で Blender の羽根の板）を差し替えても、軸の子を入れ替えるだけで済む（仕様「作る順番」3）。
    /// - 扇の面は軸の親（このコンポーネントの Transform）のローカル XY 平面。板は +Y へ伸びる。
    ///   Z 回りに a 度回すと +Y は (-sin a, cos a, 0) へ向くので、膜の頂点も同じ式で置く（板と膜がずれない）。
    /// - 膜は毎フレーム作り直す（頂点 34 個）。明るさ・波は MaterialPropertyBlock で渡す（材質の複製を作らない）。
    /// - 膜が 0 の時は GameObject ごと止める。武器の出し入れ（WeaponPresenceView）は「有効な描画だけ」隠して戻すので、
    ///   止めた膜には触らない＝素手の時に膜だけ浮かぶこともない（隠れている間は膜を出す条件＝ガードにならない）。
    /// </summary>
    public sealed class WingShieldView : ReactiveView, IWingShieldView
    {
        [Tooltip("翼盾の数値（Docs/Notes/WingShield.md「数値の表」）")]
        [SerializeField] WingShieldSettings _settings = new WingShieldSettings();
        public WingShieldSettings Settings => _settings;

        [Tooltip("板の回転の軸 4 つ（外左・内左・内右・外右）。ローカル Z 回りに回す")]
        [SerializeField] Transform[] _bladePivots = new Transform[4];
        [SerializeField] MeshFilter _membraneFilter;
        [SerializeField] MeshRenderer _membraneRenderer;
        [Tooltip("膜の外の縁までの長さ（m）。外の板 0.32m より少し短く＝板の先が膜から出て羽根の先に見える")]
        [SerializeField] float _membraneRadius = 0.29f;
        [Tooltip("膜の根元の長さ（m）。腕甲に埋まる所")]
        [SerializeField] float _membraneInner = 0.03f;
        [SerializeField] Material _sparkMaterial;
        [SerializeField] Color _emberColor = new Color(1f, 0.55f, 0.18f);

        const int Segments = 16; // 扇の分割数（110 度で 1 区切り約 7 度。縁の角が目立たない最小）

        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int RippleId = Shader.PropertyToID("_Ripple");

        Mesh _mesh;
        Vector3[] _vertices;
        MaterialPropertyBlock _block;
        ParticleSystem _sparks;
        float _lastSpread = -1f;
        float _lastScale = -1f;
        float _scale = 1f;

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            _mesh = new Mesh { name = "WingMembrane" };
            _mesh.MarkDynamic();
            _vertices = new Vector3[(Segments + 1) * 2];
            var uv = new Vector2[_vertices.Length];
            var tris = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float u = i / (float)Segments;
                uv[i * 2] = new Vector2(u, 0f);     // 根元
                uv[i * 2 + 1] = new Vector2(u, 1f); // 外の縁
                if (i == Segments) continue;
                int t = i * 6, v = i * 2;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 3;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            _mesh.vertices = _vertices;
            _mesh.uv = uv;
            _mesh.triangles = tris;
            // 境界は開いた最大の大きさで固定（毎フレーム計算し直さない。カメラの外判定で消えないように少し大きめ）。
            // 開いた大きさ（OpenScale＋パリィ）まで入るように。
            float maxR = _membraneRadius * (_settings.OpenScale + _settings.ParryExtraScale);
            _mesh.bounds = new Bounds(new Vector3(0f, maxR * 0.5f, 0f), Vector3.one * (maxR * 2.2f));
            if (_membraneFilter != null) _membraneFilter.sharedMesh = _mesh;
            if (_membraneRenderer != null) _membraneRenderer.gameObject.SetActive(false);
            _sparks = CreateSparks();
        }

        public void Render(float[] bladeAnglesDeg, float spreadDeg, float bladeScale, float membraneIntensity, float membraneRipple)
        {
            // 板は回転の軸（根元）ごと大きくする＝根元は腕甲に付いたまま、先だけが伸びる。
            _scale = bladeScale;
            var scale = Vector3.one * bladeScale;
            for (int i = 0; i < _bladePivots.Length && i < bladeAnglesDeg.Length; i++)
            {
                if (_bladePivots[i] == null) continue;
                _bladePivots[i].localRotation = Quaternion.Euler(0f, 0f, bladeAnglesDeg[i]);
                _bladePivots[i].localScale = scale;
            }

            if (_membraneRenderer == null) return;
            bool show = membraneIntensity > 0.01f;
            if (_membraneRenderer.gameObject.activeSelf != show) _membraneRenderer.gameObject.SetActive(show);
            if (!show) return;

            // 扇の頂点：外側の板と同じ角度の範囲（-spread/2 〜 +spread/2）。広がりが変わった時だけ作り直す。
            if (!Mathf.Approximately(spreadDeg, _lastSpread) || !Mathf.Approximately(bladeScale, _lastScale))
            {
                _lastSpread = spreadDeg;
                _lastScale = bladeScale;
                float half = spreadDeg * 0.5f;
                for (int i = 0; i <= Segments; i++)
                {
                    float a = Mathf.Deg2Rad * Mathf.Lerp(-half, half, i / (float)Segments);
                    var dir = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);
                    _vertices[i * 2] = dir * _membraneInner;
                    _vertices[i * 2 + 1] = dir * (_membraneRadius * bladeScale); // 板と同じ倍で外の縁を広げる
                }
                _mesh.vertices = _vertices;
            }

            _membraneRenderer.GetPropertyBlock(_block);
            _block.SetFloat(IntensityId, membraneIntensity);
            _block.SetFloat(RippleId, membraneRipple);
            _membraneRenderer.SetPropertyBlock(_block);
        }

        public void PlayParryBurst()
        {
            if (_sparks == null) return;
            // 扇の外の縁あたりから外へ散る（受け止めとはっきり違う「パッ」）。
            _sparks.transform.localPosition = new Vector3(0f, _membraneRadius * _scale * 0.7f, 0f);
            _sparks.Emit(40);
        }

        protected override void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            base.OnDestroy();
        }

        ParticleSystem CreateSparks()
        {
            if (_sparkMaterial == null) return null;
            var go = new GameObject("WingShieldSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.useUnscaledTime = true; // パリィのヒットストップ中も散る
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.5f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(_emberColor, new Color(1f, 0.9f, 0.6f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.3f; // 弾けた火の粉は少し落ちる（出す時の昇る粒と違いを付ける）
            main.maxParticles = 80;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere; // 扇の表（ローカル +Z の外側）へ半球に散る
            shape.radius = 0.12f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _sparkMaterial;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.5f;
            return ps;
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 火山の灰と火の粉（第 6 章）。カメラの周りだけに 2 種類の粒を出す＝ゆっくり落ちる灰と、立ち昇る火の粉。
    ///
    /// 【なぜカメラ追従か】StormRain（第 5 章の雨）と同じ。マップ全体（440m 四方）に粒を撒くと膨大になるので、
    ///   発生源をカメラに付いて動く箱にして、粒は World 空間で動かす（カメラが動いても粒は置いて行かれる＝自然）。
    /// 【火の粉】カメラの足元（下 6m）から上へ昇る橙の粒。溶岩の湖から舞い上がってくる印象。加算合成で Bloom に拾わせる。
    /// 【灰】カメラの頭上（上 12m）からゆっくり降る灰色の薄い粒。風で横に流れる。暗い背景に薄く光る程度（加算合成の `Unlit/SparkParticle`）。
    /// 【負荷の上限】同時の粒は <see cref="_maxEmbers"/> と <see cref="_maxAsh"/> で頭打ち（既定 360 + 560）。
    /// 【強さ】<see cref="Intensity"/>（0..1）で出る量を変えられる。② 以降で「深いほど濃い」「噴火の瞬間に激しく」に使う想定。
    /// </summary>
    public sealed class VolcanoAsh : MonoBehaviour
    {
        [SerializeField] Material _emberMaterial;
        [SerializeField] Material _ashMaterial;
        [Tooltip("火の粉の同時の粒の上限（負荷の天井）")]
        [SerializeField] int _maxEmbers = 360;
        [Tooltip("灰の同時の粒の上限（負荷の天井）")]
        [SerializeField] int _maxAsh = 560;
        [Tooltip("火の粉が昇る速さ(m/s)")]
        [SerializeField] float _emberRiseSpeed = 1.7f;
        [Tooltip("灰が落ちる速さ(m/s)")]
        [SerializeField] float _ashFallSpeed = 0.8f;
        [Tooltip("風（水平方向の速さ m/s）。灰も火の粉もこの向きへ流れる")]
        [SerializeField] Vector3 _wind = new Vector3(1.6f, 0f, 0.7f);
        [Tooltip("発生源の箱の一辺(m)。カメラの周りこの範囲に出る")]
        [SerializeField] float _area = 40f;
        [Range(0f, 1f)] [SerializeField] float _intensity = 1f;

        const float EmberBelow = 6f;   // 火の粉の発生源＝カメラの何 m 下
        const float AshAbove = 12f;    // 灰の発生源＝カメラの何 m 上
        const float EmberLife = 8f;    // 火の粉の寿命(秒)。昇る速さ × 寿命 ≒ 14m
        const float AshLife = 24f;     // 灰の寿命(秒)。落ちる速さ × 寿命 ≒ 19m

        ParticleSystem _embers;
        ParticleSystem _ash;
        Transform _camera;

        /// <summary>出る量 0..1。</summary>
        public float Intensity
        {
            get => _intensity;
            set { _intensity = Mathf.Clamp01(value); ApplyRates(); }
        }

        /// <summary>今の粒の数（確認・計測用）。</summary>
        public int AliveParticles => (_embers != null ? _embers.particleCount : 0) + (_ash != null ? _ash.particleCount : 0);

        void Awake()
        {
            // 材質が未設定でも動くように（組み立て前の確認用）：粒用の加算シェーダーで仮の材質を作る。
            if (_emberMaterial == null) _emberMaterial = FallbackMaterial(2.5f);
            if (_ashMaterial == null) _ashMaterial = FallbackMaterial(1.1f);

            _embers = CreateSystem("Embers", _maxEmbers, EmberLife,
                new ParticleSystem.MinMaxCurve(0.07f, 0.16f),
                new Color(1f, 0.46f, 0.12f, 1f), new Color(1f, 0.72f, 0.28f, 1f), _emberMaterial);
            _ash = CreateSystem("Ash", _maxAsh, AshLife,
                new ParticleSystem.MinMaxCurve(0.05f, 0.11f),
                new Color(0.50f, 0.44f, 0.42f, 0.5f), new Color(0.62f, 0.56f, 0.52f, 0.6f), _ashMaterial);

            // 火の粉＝上へ昇りながらゆらぐ。灰＝ゆっくり落ちる。どちらも風で横へ流れる。
            SetVelocity(_embers, _wind.x, _emberRiseSpeed, _wind.z);
            SetVelocity(_ash, _wind.x * 1.4f, -_ashFallSpeed, _wind.z * 1.4f);
            SetNoise(_embers, 0.9f, 0.5f);
            SetNoise(_ash, 0.5f, 0.3f);

            ApplyRates();
            _embers.Play();
            _ash.Play();
        }

        ParticleSystem CreateSystem(string name, int max, float life, ParticleSystem.MinMaxCurve size, Color c0, Color c1, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // カメラが動いても粒は置いて行かれる
            main.maxParticles = max;
            main.startLifetime = life;
            main.startSpeed = 0f; // 速度は velocityOverLifetime で与える（風と合成するため）
            main.startSize = size;
            main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            main.gravityModifier = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(_area, 2f, _area);

            // 出た直後と消える前はフェード（急に現れたり消えたりしない）。
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sharedMaterial = material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        static void SetVelocity(ParticleSystem ps, float x, float y, float z)
        {
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = x;
            vel.y = y;
            vel.z = z;
        }

        static void SetNoise(ParticleSystem ps, float strength, float frequency)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.quality = ParticleSystemNoiseQuality.Low; // 粒が多いので軽い品質で十分
        }

        static Material FallbackMaterial(float intensity)
        {
            var shader = Shader.Find("Unlit/SparkParticle");
            if (shader == null) return null;
            var m = new Material(shader);
            m.SetFloat("_Intensity", intensity);
            return m;
        }

        void ApplyRates()
        {
            if (_embers != null)
            {
                var e = _embers.emission;
                e.rateOverTime = _maxEmbers / EmberLife * 0.9f * _intensity; // 上限の 9 割で定常（頭打ちにならない）
            }
            if (_ash != null)
            {
                var e = _ash.emission;
                e.rateOverTime = _maxAsh / AshLife * 0.9f * _intensity;
            }
        }

        void LateUpdate()
        {
            if (_camera == null)
            {
                var cam = Camera.main;
                if (cam != null) _camera = cam.transform;
                else return;
            }
            Vector3 upwind = new Vector3(-_wind.x, 0f, -_wind.z) * 2f; // 風下へ流れる分、少し風上から出す
            Vector3 c = _camera.position;
            _embers.transform.position = c + Vector3.down * EmberBelow + upwind;
            _ash.transform.position = c + Vector3.up * AshAbove + upwind;
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 嵐の雨（第 5 章）。カメラの真上に箱状の発生源を置いてカメラに追従させ、細長い筋の粒を斜めに降らせる。
    ///
    /// 【なぜカメラ追従か】マップ全体（440m 四方）に雨を降らせると粒が膨大になる。見えるのはカメラの周りだけなので、
    ///   発生源をカメラに付いて動く小さな箱にして、粒は World 空間で動かす（カメラが動いても雨は置いて行かれる＝自然）。
    /// 【負荷の上限】同時の粒は <see cref="_maxParticles"/>（既定 1400）で頭打ち。1 粒は Stretched Billboard の板 1 枚。
    /// 【強さ】<see cref="Intensity"/>（0..1）で降る量を変えられる。②以降で「嵐の目が近いほど強い」「ピーク時に激しく」に使う想定。
    /// 【風】<see cref="_wind"/> の向きへ斜めに降る（嵐の演出と、雨の筋が縦棒に見えるのを避けるため）。
    /// </summary>
    public sealed class StormRain : MonoBehaviour
    {
        [SerializeField] Material _material;
        [Tooltip("同時に存在できる粒の上限（負荷の天井）")]
        [SerializeField] int _maxParticles = 1400;
        [Tooltip("1 秒に生む粒の数（Intensity 1 のとき）")]
        [SerializeField] float _ratePerSecond = 1800f;
        [Tooltip("落下の速さ(m/s)")]
        [SerializeField] float _fallSpeed = 34f;
        [Tooltip("風（水平方向の速さ m/s）")]
        [SerializeField] Vector3 _wind = new Vector3(7f, 0f, 3f);
        [Tooltip("発生源の箱の一辺(m)。カメラの周りこの範囲に降る")]
        [SerializeField] float _area = 46f;
        [Tooltip("カメラの何 m 上から降らせるか")]
        [SerializeField] float _height = 18f;
        [Range(0f, 1f)] [SerializeField] float _intensity = 1f;

        ParticleSystem _ps;
        ParticleSystem.EmissionModule _emission;
        Transform _camera;

        /// <summary>雨の強さ 0..1。</summary>
        public float Intensity
        {
            get => _intensity;
            set { _intensity = Mathf.Clamp01(value); ApplyRate(); }
        }

        /// <summary>今の粒の数（確認・計測用）。</summary>
        public int AliveParticles => _ps != null ? _ps.particleCount : 0;

        void Awake()
        {
            var go = new GameObject("RainParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = _maxParticles;
            // 寿命 × 速さ ≒ 発生源の高さ＋少し（地面すれすれまで落ちて消える）。
            main.startLifetime = (_height + 6f) / _fallSpeed;
            main.startSpeed = 0f;       // 速度は velocityOverLifetime で与える（風と合成するため）
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.82f, 1f, 0.30f), new Color(0.85f, 0.9f, 1f, 0.5f));
            main.gravityModifier = 0f;

            _emission = _ps.emission;
            ApplyRate();

            var shape = _ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(_area, 0.5f, _area);

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = _wind.x;
            vel.y = -_fallSpeed;
            vel.z = _wind.z;

            var rend = _ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.035f; // 速さに比例して伸びる＝速い粒ほど長い筋
            rend.lengthScale = 2f;
            rend.sharedMaterial = _material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.allowRoll = false;

            _ps.Play();
        }

        void ApplyRate()
        {
            if (_ps == null) return;
            var e = _ps.emission;
            e.rateOverTime = _ratePerSecond * _intensity;
        }

        void LateUpdate()
        {
            if (_camera == null)
            {
                var cam = Camera.main;
                if (cam != null) _camera = cam.transform;
                else return;
            }
            // カメラの真上の少し風上へ（斜めに降るので、風下側に粒が流れていく分を補う）。
            Vector3 upwind = new Vector3(-_wind.x, 0f, -_wind.z) * 0.35f;
            _ps.transform.position = _camera.position + Vector3.up * _height + upwind;
        }
    }
}

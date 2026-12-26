using System.Collections.Generic;
using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 嵐の稲光（第 5 章・①土台＝見た目だけ）。20〜40 秒ごとに、空が一瞬白く光り、太陽（月）のライトが跳ね、遠くの空に稲妻が走り、
    /// 少し遅れて雷鳴が聞こえる。②以降の「落雷の仕組み」はこのクラスの <see cref="TriggerFlash"/> を呼ぶ想定（落雷の瞬間に画面が光る）。
    ///
    /// 【光り方】2 回ちらつく（強い→間→もっと強い→尾を引いて消える）＝本物の稲光に近い。強さ 0..1 の合成値 <see cref="CurrentFlash"/> を
    ///   ライト・環境光・フォグ色・空に掛ける。時間は実時間（ヒットストップ中も止まらない）。
    /// 【空の材質】共有のアセットを書き換えないよう、開始時に空のマテリアルを複製して RenderSettings.skybox に入れる。
    ///   環境光・フォグ色は SkyAtmosphere が起動時に決めた値を基準に覚え、光った分だけ足して必ず戻す。
    /// 【雷鳴】稲光の 0.4〜2.5 秒後（距離の遅れ）に 2D で鳴らす。素材はビルダーが割り当てる（Leohpaz の雷）。
    /// 【間隔】<see cref="_minInterval"/>〜<see cref="_maxInterval"/>（既定 20〜40 秒）。最初は <see cref="_firstDelay"/> 秒後。固定シードなので毎回同じ順番。
    /// </summary>
    public sealed class StormLightning : MonoBehaviour
    {
        [SerializeField] Light _sun;
        [SerializeField] LightningBolts _bolts;
        [SerializeField] AudioClip _thunder;
        [SerializeField] float _minInterval = 20f;
        [SerializeField] float _maxInterval = 40f;
        [Tooltip("最初の稲光までの秒数（試遊で早く見られるように短め）")]
        [SerializeField] float _firstDelay = 8f;
        [Tooltip("稲光の間、太陽のライトに足す強さ")]
        [SerializeField] float _sunSpike = 2.4f;
        [Tooltip("稲光の色（青白い）")]
        [SerializeField] Color _flashColor = new Color(0.75f, 0.85f, 1f);
        [SerializeField] int _seed = 5150;

        struct Pulse { public float Start, Duration, Strength; }

        readonly List<Pulse> _pulses = new();
        System.Random _rng;
        float _nextAt;
        float _thunderAt = -1f;
        float _thunderVolume;
        float _flashStrength;      // 今の稲光の強さ（0..1）
        AudioSource _audio;
        Material _skyInstance;
        Color _skyZenith, _skyHorizon;
        Color _ambSky, _ambEquator, _ambGround, _fog;
        float _sunBase;
        Color _sunColorBase;
        bool _ready;
        float _calm, _calmTarget; // 嵐が晴れた度合い（最後のボスを倒すと 1＝空が少し明るく、ランダムな稲光は止む）
        bool _released;           // 空・環境光・霧を夜明け（SkyAtmosphere.BeginDawn）に明け渡したか

        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");

        /// <summary>
        /// 嵐が晴れる（最後のボスを倒した時）：ランダムな稲光を止める。false で元の嵐へ（やり直し）。
        /// 晴れた後の空・環境光・霧は、同じ時に始まる「聖骸を葬った後の夜明け」（SkyAtmosphere.BeginDawn）に任せ、ここでは書かない。
        /// 【2026-12-12 の不具合】ここが Start で覚えた霧の色（その時は緋の澱の赤）を書き戻し続け、夜明けの空が赤い霧に上書きされていた。
        /// </summary>
        public void SetCalm(bool calm)
        {
            _calmTarget = calm ? 1f : 0f;
            _released = calm;
        }

        Color Lift(Color c) => _calm <= 0f ? c : Color.Lerp(c, c * 1.55f + new Color(0.03f, 0.04f, 0.06f, 0f), _calm);

        /// <summary>今の稲光の強さ（0..1）。②以降で他の演出が参照できる。</summary>
        public float CurrentFlash => _flashStrength;

        /// <summary>これまでに光った回数（確認用）。</summary>
        public int FlashCount { get; private set; }

        /// <summary>次の稲光までの秒数（確認用）。</summary>
        public float SecondsToNext => Mathf.Max(0f, _nextAt - Time.unscaledTime);

        void Start()
        {
            _rng = new System.Random(_seed);
            _nextAt = Time.unscaledTime + _firstDelay;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.priority = 40;
            CaptureBase();
        }

        /// <summary>SkyAtmosphere が決めた環境光・フォグを基準として覚え、空の材質を複製する（Start で 1 回）。</summary>
        void CaptureBase()
        {
            _ambSky = RenderSettings.ambientSkyColor;
            _ambEquator = RenderSettings.ambientEquatorColor;
            _ambGround = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fogColor;
            if (RenderSettings.skybox != null)
            {
                _skyInstance = new Material(RenderSettings.skybox);
                RenderSettings.skybox = _skyInstance;
                _skyZenith = _skyInstance.GetColor(ZenithId);
                _skyHorizon = _skyInstance.GetColor(HorizonId);
            }
            if (_sun != null) { _sunBase = _sun.intensity; _sunColorBase = _sun.color; }
            _ready = true;
        }

        void OnDestroy() => Restore();

        void OnDisable() => Restore();

        void Restore()
        {
            if (!_ready) return;
            _calm = 0f;
            Apply(0f);
        }

        /// <summary>
        /// 稲光を起こす。strength 0..1。skyDirection は稲妻を出す空の向き（水平）。②以降の落雷からも呼べる。
        /// </summary>
        public void TriggerFlash(float strength = 1f, bool withThunder = true, Vector3? skyDirection = null)
        {
            float now = Time.unscaledTime;
            strength = Mathf.Clamp01(strength);
            // 2 回ちらつく：弱め→間→強い→尾（本物の稲光の形）。
            _pulses.Add(new Pulse { Start = now, Duration = 0.09f, Strength = 0.55f * strength });
            _pulses.Add(new Pulse { Start = now + 0.16f, Duration = 0.5f, Strength = strength });
            FlashCount++;
            SpawnDistantBolt(skyDirection);
            if (withThunder && _thunder != null)
            {
                _thunderAt = now + 0.4f + (float)_rng.NextDouble() * 2.1f;
                _thunderVolume = Mathf.Lerp(0.35f, 0.9f, strength);
            }
        }

        void SpawnDistantBolt(Vector3? dir)
        {
            if (_bolts == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 d;
            if (dir.HasValue) d = dir.Value;
            else
            {
                // カメラの向きの前方 ±70° の水平方向へ（画面に入る側で光らせる）。
                Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
                d = Quaternion.Euler(0f, ((float)_rng.NextDouble() - 0.5f) * 140f, 0f) * f;
            }
            Vector3 origin = cam.transform.position;
            float dist = 190f + (float)_rng.NextDouble() * 60f;
            Vector3 ground = origin + d * dist; ground.y = 0f;
            Vector3 top = ground + new Vector3(((float)_rng.NextDouble() - 0.5f) * 30f, 150f, ((float)_rng.NextDouble() - 0.5f) * 30f);
            _bolts.Strike(top, ground, 12f, 1.6f, 0.28f, new Color(0.8f, 0.9f, 1f) * 3f);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            bool calmChanged = !Mathf.Approximately(_calm, _calmTarget);
            if (calmChanged) _calm = Mathf.MoveTowards(_calm, _calmTarget, Time.unscaledDeltaTime / 3f);
            if (now >= _nextAt && _calmTarget < 0.5f)
            {
                TriggerFlash(0.7f + (float)_rng.NextDouble() * 0.3f);
                _nextAt = now + _minInterval + (float)_rng.NextDouble() * (_maxInterval - _minInterval);
            }
            if (_thunderAt > 0f && now >= _thunderAt)
            {
                _thunderAt = -1f;
                _audio.PlayOneShot(_thunder, _thunderVolume);
            }

            // 稲光の強さ＝今動いているパルスの最大（尾は (1-t)² で消える）。
            float s = 0f;
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                var p = _pulses[i];
                float t = (now - p.Start) / p.Duration;
                if (t >= 1f) { _pulses.RemoveAt(i); continue; }
                if (t < 0f) continue;
                float v = p.Strength * (1f - t) * (1f - t);
                if (v > s) s = v;
            }
            if (!_ready) return;
            if (calmChanged || Mathf.Abs(s - _flashStrength) > 0.001f || s > 0f)
            {
                _flashStrength = s;
                Apply(s);
            }
        }

        /// <summary>稲光の強さ f（0..1）をライト・環境光・フォグ・空へ反映（0 で元に戻る）。</summary>
        void Apply(float f)
        {
            _flashStrength = f;
            if (_sun != null)
            {
                _sun.intensity = _sunBase + _sunSpike * f;
                _sun.color = Color.Lerp(_sunColorBase, _flashColor, f);
            }
            if (_released) return; // 空・環境光・霧は夜明けの物（太陽のライトだけ戻す）
            Color white = _flashColor;
            RenderSettings.ambientSkyColor = Color.Lerp(Lift(_ambSky), white * 1.4f, f * 0.8f);
            RenderSettings.ambientEquatorColor = Color.Lerp(Lift(_ambEquator), white * 1.1f, f * 0.7f);
            RenderSettings.ambientGroundColor = Color.Lerp(Lift(_ambGround), white * 0.5f, f * 0.5f);
            RenderSettings.fogColor = Color.Lerp(Lift(_fog), white * 0.75f, f * 0.6f);
            if (_skyInstance != null)
            {
                _skyInstance.SetColor(ZenithId, Color.Lerp(Lift(_skyZenith), white, f * 0.85f));
                _skyInstance.SetColor(HorizonId, Color.Lerp(Lift(_skyHorizon), white * 1.1f, f * 0.9f));
            }
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Tide
{
    /// <summary>
    /// 場面ごとの潮の設定と見た目の参照（シーンの `Tide` に付ける。RegisterComponentInHierarchy で注入）。
    /// 潮の無い場面（第 1 章・祠）にも空の物を置き、`_enabled` を OFF にしておく（PlayerControllerScope が探すため）。
    ///
    /// 【見た目】水位に合わせて水面の板（海・船渠・運河）を上下させ、浮き橋を運河の水面に浮かべる（底より下へは沈まない）。
    ///   海の板は船渠と運河の範囲を「穴」として描かない（ToonWater の _HoleRect0/1）＝区画ごとに別の水位を見せられる。
    /// </summary>
    public sealed class TideConfig : MonoBehaviour
    {
        [SerializeField] bool _enabled;
        [SerializeField] TideSettings _settings = TideSettings.Default;

        [Header("水面の板")]
        [SerializeField] Transform _sea;
        [SerializeField] Transform _basin;
        [SerializeField] Transform _canal;

        [Header("浮き橋（運河の水面に浮かぶ）")]
        [SerializeField] Transform _bridge;
        [Tooltip("浮き橋の上面が水面からどれだけ上に出るか(m)")]
        [SerializeField] float _bridgeFreeboard = 0.3f;
        [Tooltip("浮き橋がこれより下へは沈まない（運河の底に着く高さ m）")]
        [SerializeField] float _bridgeRestY = -3.3f;

        [Header("祭殿に満ちる潮（ボスの第 2 形態）")]
        [Tooltip("満ちる円の水面（円盤）。満ちていない時は隠す")]
        [SerializeField] Transform _floodWater;
        [Tooltip("床の高さ(m)。水位がこれより上の時だけ円盤を見せる")]
        [SerializeField] float _floodFloorY = 1f;

        [Header("深みからの戻り先")]
        [Tooltip("深みに入った時に戻す陸地の点（地面の高さ込み。エリアの中心と道沿い）。一番近くて今の潮で沈んでいない所へ戻す")]
        [SerializeField] Vector3[] _landPoints;

        [Header("水門の塔")]
        [SerializeField] SluiceTower[] _towers;

        static readonly int HoleRect0 = Shader.PropertyToID("_HoleRect0");
        static readonly int HoleRect1 = Shader.PropertyToID("_HoleRect1");
        MaterialPropertyBlock _mpb;

        public bool Enabled => _enabled;
        public TideSettings Settings => _settings;
        public SluiceTower[] Towers => _towers ?? System.Array.Empty<SluiceTower>();
        public Vector3[] LandPoints => _landPoints ?? System.Array.Empty<Vector3>();

        /// <summary>組み立てツールから：深みからの戻り先。</summary>
        public void ConfigureLandPoints(Vector3[] points) => _landPoints = points;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(TideSettings settings, Transform sea, Transform basin, Transform canal, Transform bridge, float bridgeRestY,
                              SluiceTower[] towers)
        {
            _enabled = true;
            _settings = settings;
            _sea = sea;
            _basin = basin;
            _canal = canal;
            _bridge = bridge;
            _bridgeRestY = bridgeRestY;
            _towers = towers;
        }

        /// <summary>
        /// 組み立てツールから：祭殿に満ちる潮の円・水位・満ちる速さ（水位の動く速さ m/秒。満ちる時はその 1.6 倍）を設定に書く。
        /// 第 5 章のサメの甲板が沈む（manual＝形態変化の合図では満ちず、サメの Presenter が満たす）。
        /// </summary>
        public void SetFlood(Vector2 center, float radius, float level, bool manual, float speed)
        {
            _settings.FloodCenter = center;
            _settings.FloodRadius = radius;
            _settings.FloodLevel = level;
            _settings.FloodManual = manual;
            if (speed > 0f) _settings.Speed = speed;
        }

        /// <summary>組み立てツールから：祭殿に満ちる潮の水面（円盤）と床の高さ。</summary>
        public void ConfigureFlood(Transform floodWater, float floorY)
        {
            _floodWater = floodWater;
            _floodFloorY = floorY;
        }

        void Awake()
        {
            if (!_enabled || _sea == null) return;
            // 海の板に穴（船渠・運河の範囲）を開ける。
            var r = _sea.GetComponent<Renderer>();
            if (r == null) return;
            _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetVector(HoleRect0, new Vector4(_settings.Basin.Min.x, _settings.Basin.Min.y, _settings.Basin.Max.x, _settings.Basin.Max.y));
            _mpb.SetVector(HoleRect1, new Vector4(_settings.Canal.Min.x, _settings.Canal.Min.y, _settings.Canal.Max.x, _settings.Canal.Max.y));
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>水位を見た目へ（水面の板の高さ・浮き橋・塔の光）。</summary>
        public void Apply(TideModel tide)
        {
            SetY(_sea, tide.SeaLevel);
            SetY(_basin, tide.BasinLevel);
            SetY(_canal, tide.CanalLevel);
            if (_bridge != null) SetY(_bridge, Mathf.Max(_bridgeRestY, tide.CanalLevel + _bridgeFreeboard));
            foreach (var t in Towers) if (t != null) t.SetOpen(tide.IsOpen(t.Sluice));
            if (_floodWater != null)
            {
                bool show = tide.FloodWaterLevel > _floodFloorY + 0.02f;
                if (_floodWater.gameObject.activeSelf != show) _floodWater.gameObject.SetActive(show);
                if (show) SetY(_floodWater, tide.FloodWaterLevel);
            }
        }

        static void SetY(Transform t, float y)
        {
            if (t == null) return;
            var p = t.position;
            if (Mathf.Approximately(p.y, y)) return;
            p.y = y;
            t.position = p;
        }
    }
}

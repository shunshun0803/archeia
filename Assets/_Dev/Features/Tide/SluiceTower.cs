using UnityEngine;

namespace TinkerTinker.Tide
{
    /// <summary>
    /// 水門の塔 1 つ（組み立ては Field/Editor/Harbor/HarborBuilder）。近づいて ↑ / G で開け閉め（操作は GameFlowPresenter）。
    /// 見た目は石の塔に光の溝と浮かぶ結晶。閉じている＝赤い光（侵された水門）、開けた＝青い光（祓った）。
    /// </summary>
    public sealed class SluiceTower : MonoBehaviour
    {
        [SerializeField] Sluice _sluice;
        [SerializeField] string _label = "水門";
        [Tooltip("開け閉めできる距離(m)")]
        [SerializeField] float _range = 3.2f;
        [SerializeField] Renderer[] _glows;
        [SerializeField] Light _light;
        [Tooltip("初めて開ける時に這い出てくる守りの部隊（合図で出る GruntSquad）。倒しきると水門が開く。空なら守り無し")]
        [SerializeField] TinkerTinker.Grunt.GruntSquad _defenseSquad;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color Closed = new Color(2.6f, 0.3f, 0.2f);
        static readonly Color Opened = new Color(0.3f, 1.6f, 2.4f);
        MaterialPropertyBlock _mpb;
        int _state = -1;

        public Sluice Sluice => _sluice;
        public string Label => _label;
        public float Range => _range;
        public Vector3 Position => transform.position;
        public TinkerTinker.Grunt.GruntSquad DefenseSquad => _defenseSquad;

        /// <summary>組み立てツールから守りの部隊を設定する。</summary>
        public void SetDefenseSquad(TinkerTinker.Grunt.GruntSquad squad) => _defenseSquad = squad;

        bool _defending;

        /// <summary>
        /// 防衛中（封印を解いている間）：光を琥珀色で脈打たせる。終わったら開閉の色へ戻す。
        /// </summary>
        public void SetDefending(bool defending)
        {
            _defending = defending;
            if (!defending) { int s = _state; _state = -1; SetOpen(s == 1); }
        }

        void Update()
        {
            if (!_defending) return;
            float k = 0.6f + 0.4f * Mathf.Sin(Time.time * 6f);
            Color c = new Color(3.2f, 1.6f, 0.3f) * k;
            _mpb ??= new MaterialPropertyBlock();
            if (_glows != null)
                foreach (var r in _glows)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (_light != null) _light.color = new Color(1f, 0.7f, 0.3f) * (0.6f + 0.4f * k);
        }

        public void Configure(Sluice sluice, string label, Renderer[] glows, Light light)
        {
            _sluice = sluice;
            _label = label;
            _glows = glows;
            _light = light;
        }

        public void SetOpen(bool open)
        {
            int s = open ? 1 : 0;
            if (s == _state) return;
            _state = s;
            Color c = open ? Opened : Closed;
            _mpb ??= new MaterialPropertyBlock();
            if (_glows != null)
                foreach (var r in _glows)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (_light != null) _light.color = open ? new Color(0.4f, 0.85f, 1f) : new Color(1f, 0.35f, 0.25f);
        }
    }
}

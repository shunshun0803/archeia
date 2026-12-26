using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 平原の拠点 1 つ（シーンに置く見た目と調整値）。ルールは <see cref="BaseCampModel"/>、群れの動かし方は GruntHordePresenter。
    ///
    /// 【見た目】中央の台座に浮かぶ結晶（楔）と、遠くからでも見える光の柱。縁には低い石の輪と、地面に光る輪。
    ///  光の色で状態がわかる：敵の拠点＝赤橙、拠点兵長が現れている＝赤く脈打つ、制圧＝味方のシアン。
    ///  色はマテリアルを複製せず MaterialPropertyBlock で書く（拠点ごとに違う色を 1 枚のマテリアルで出せる）。
    ///  組み立ては <c>Tinker/Field/Build Base Camps</c>（BaseCampBuilder）。
    /// </summary>
    public sealed class BaseCamp : MonoBehaviour
    {
        [Tooltip("拠点の名前（HUD と知らせに出る）")]
        [SerializeField] string _displayName = "拠点";

        [Tooltip("拠点の広さ(m)。守備隊はこの円の中に湧き、楔の周りに立って守る")]
        [SerializeField] float _radius = 8f;

        [Tooltip("プレイヤーが中心からこの距離(m)に入ると守備隊が襲ってくる（離れれば持ち場へ戻る）")]
        [SerializeField] float _aggroRadius = 17f;

        [Tooltip("守備隊の数（倒されても、制圧されるまで補充される）")]
        [SerializeField] int _garrisonSize = 6;

        [Tooltip("拠点兵長が現れるまでに倒す守備隊の数")]
        [SerializeField] int _killsToCommander = 8;

        [Tooltip("守備隊の補充の間隔(秒)")]
        [SerializeField] float _reinforceInterval = 2.5f;

        [Header("拠点の決まり（第 2 章）")]
        [Tooltip("ふつう／潮の拠点／起重機の拠点／狼煙の拠点（BaseCampRule）")]
        [SerializeField] BaseCampRule _rule = BaseCampRule.None;

        [Tooltip("拠点兵長の種類の名前（空なら群れの既定＝隊長）。起重機の拠点は大盾の重装兵")]
        [SerializeField] string _commanderVariant = "";

        [Tooltip("拠点兵長の HP の倍率（重装兵を兵長にする時に硬くする。0 以下は 1）")]
        [SerializeField] float _commanderHpScale = 1f;

        [Tooltip("潮の拠点：楔が水に浸かっている間に湧く守備隊の種類の名前")]
        [SerializeField] string _tideVariant = "潜り兵";

        [Tooltip("狼煙の拠点：狼煙台")]
        [SerializeField] SignalBeacon _beacon;

        [Tooltip("狼煙の拠点：火が入ってから狼煙が上がるまで(秒)")]
        [SerializeField] float _beaconSeconds = 35f;

        [Tooltip("狼煙の拠点：狼煙が上がった時に増える「兵長までの数」と守備隊の数")]
        [SerializeField] int _beaconReinforcement = 6;

        [Header("封印の拠点（第 4 章）")]
        [Tooltip("封印の拠点：この機構（高い所の封石）を解くまで楔が守られる")]
        [SerializeField] TinkerTinker.Temple.TempleMechanism _seal;

        [Header("嵐の拠点（第 5 章）")]
        [Tooltip("嵐の拠点：嵐の目がこの距離(m)以内に来ると守備隊が雷をまとう")]
        [SerializeField] float _stormRange = 70f;


        [Header("見た目")]
        [Tooltip("AncientMachine のマテリアルの部品（台座・結晶・地面の輪）。_GlowColor を状態の色にする")]
        [SerializeField] Renderer[] _glowRenderers;

        [Tooltip("光の柱（EnergyLaser）。_Color を状態の色にする")]
        [SerializeField] Renderer[] _beamRenderers;

        [SerializeField] Light _light;

        [Tooltip("楔の周りを渦巻く粒（AmbientFx。色は状態＝敵 赤橙／兵長 赤／制圧 夜明けの白に追従）。未設定なら何もしない")]
        [SerializeField] ParticleSystem _swirl;

        [ColorUsage(false, true)] [SerializeField] Color _hostileColor = new Color(2.6f, 0.55f, 0.18f);
        [ColorUsage(false, true)] [SerializeField] Color _commanderColor = new Color(3.2f, 0.25f, 0.2f);
        [ColorUsage(false, true)] [SerializeField] Color _capturedColor = new Color(2.2f, 1.7f, 1.2f); // 12-12：シアン → 夜明けの暖かい白（祓う＝永遠に戻すのでなく終わらせる。WorldBible 1 節）

        /// <summary>
        /// 無双モード用：探索時代の拠点の名残（楔の赤い光の柱・台座・狼煙台）を非表示にする。
        /// 拠点の座標や守備隊の湧き位置自体はそのまま使うため、GameObject 自体は壊さない。
        /// </summary>
        public void HideVisualsForMusou()
        {
            if (_glowRenderers != null) foreach (var r in _glowRenderers) if (r != null) r.enabled = false;
            if (_beamRenderers != null) foreach (var r in _beamRenderers) if (r != null) r.enabled = false;
            if (_light != null) _light.enabled = false;
            if (_swirl != null) _swirl.gameObject.SetActive(false);
            if (_beacon != null) _beacon.gameObject.SetActive(false);
        }

        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int BeamColorId = Shader.PropertyToID("_Color");

        MaterialPropertyBlock _block;
        BaseCampState _state = BaseCampState.Hostile;
        Color _shown;

        public string DisplayName => _displayName;
        public Vector3 Center => transform.position;
        public float Radius => _radius;
        public float AggroRadius => _aggroRadius;
        public int GarrisonSize => _garrisonSize;
        public int KillsToCommander => _killsToCommander;
        public float ReinforceInterval => _reinforceInterval;
        public BaseCampRule Rule => _rule;
        public string CommanderVariant => _commanderVariant;
        public float CommanderHpScale => _commanderHpScale > 0f ? _commanderHpScale : 1f;
        public string TideVariant => _tideVariant;
        public SignalBeacon Beacon => _beacon;
        public TinkerTinker.Temple.TempleMechanism Seal => _seal;
        public float StormRange => _stormRange > 0f ? _stormRange : 70f;
        public float BeaconSeconds => _beaconSeconds;
        public int BeaconReinforcement => _beaconReinforcement;

        void Awake()
        {
            if (_light != null) _lightBase = _light.intensity;
            Apply(_hostileColor);
        }

        // ---- 水没の見た目（2026-11-16 試遊 4：「潮が澱の柱を守る」の意味が分からないという声への答え）。
        // 澱の柱が水に沈んでいる間は、光と柱を暗くして（元の 3 割弱）ゆっくり揺らす＝水の底で鈍く光っている絵にする。
        // 潮が引くと元の明るさへ戻る＝「澱の柱が姿を現した」が絵でも分かる。
        bool _submerged;
        float _lightBase = 1f;
        const float SubmergedLevel = 0.28f, SubmergedShimmer = 0.07f;

        /// <summary>澱の柱が水に沈んでいるか（潮の拠点）。true の間は光・柱を暗くして揺らす。</summary>
        public void SetSubmerged(bool submerged)
        {
            if (_submerged == submerged) return;
            _submerged = submerged;
            if (!submerged)
            {
                _shown = default; // 色の書き直しを強制して、暗い色を残さない
                if (_light != null) _light.intensity = _lightBase;
                SetState(_state);
            }
        }

        /// <summary>状態を見た目に反映する（色）。</summary>
        public void SetState(BaseCampState state)
        {
            _state = state;
            if (state == BaseCampState.Captured && _submerged) { _submerged = false; _shown = default; if (_light != null) _light.intensity = _lightBase; } // 制圧したら水没の暗さは解く
            if (state != BaseCampState.CommanderOut && !_submerged) Apply(state == BaseCampState.Captured ? _capturedColor : _hostileColor);
        }

        void Update()
        {
            // 水没中：敵の色のまま暗くして、ゆっくり脈打たせる（光量 0.21〜0.35 倍）。
            if (_submerged && _state != BaseCampState.Captured)
            {
                float dim = SubmergedLevel + SubmergedShimmer * Mathf.Sin(Time.time * 1.6f);
                Apply(_hostileColor * dim);
                if (_light != null) _light.intensity = _lightBase * dim;
                return;
            }
            // 兵長が現れている間だけ、赤く脈打たせる（「今ここに倒すべき相手がいる」の合図）。
            if (_state != BaseCampState.CommanderOut) return;
            float k = 0.65f + 0.35f * Mathf.Sin(Time.time * 6f);
            Apply(_commanderColor * k);
        }

        void Apply(Color c)
        {
            if (c == _shown && _block != null) return;
            _shown = c;
            _block ??= new MaterialPropertyBlock();
            if (_glowRenderers != null)
                foreach (var r in _glowRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_block);
                    _block.SetColor(GlowColorId, c);
                    r.SetPropertyBlock(_block);
                }
            if (_beamRenderers != null)
                foreach (var r in _beamRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_block);
                    // 柱は加算なので少し抑える（芯が白く飛びすぎないように）。
                    _block.SetColor(BeamColorId, c * 0.6f);
                    r.SetPropertyBlock(_block);
                }
            if (_swirl != null)
            {
                // 粒の色も状態に追従（HDR のまま。加算の粒なので少し抑える）。
                var m = _swirl.main;
                m.startColor = new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, 1f);
            }
            if (_light != null)
            {
                float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                _light.color = max > 0f ? c / max : Color.white;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, _radius);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, _aggroRadius);
        }
    }
}

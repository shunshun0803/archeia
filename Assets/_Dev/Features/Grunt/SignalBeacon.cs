using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 狼煙の拠点（倉庫街）の狼煙台（シーンに置く。BaseCamp._beacon に登録）。
    ///
    /// 【決まり】プレイヤーが拠点に踏み込むと火が入り（BeaconTimer）、時間内に壊さないと狼煙が上がって増援が来る
    ///   （兵長までの数と守備隊が増える）。壊せば増援は来ない。燃える前に壊してもよい＝先回りのご褒美。
    ///   時計と結果は GruntHordePresenter が持ち（BaseCampModel と同じく群れの側の決まり）、この部品は「壊せる物」と見た目だけ。
    /// 【壊し方】剣で斬る（子の Hurtbox に IHittable として結び付ける）。雑魚と同じ Hurtbox レイヤーなので、刃・技・薙ぎ払いの
    ///   どれでも当たる。HP は数発ぶん（_maxHp）。当たれば true を返す＝ふつうのヒット演出が出る（手応え）。
    /// 【見た目】石の台座の上の火皿（_flame＝AncientGlow の _Pulse で揺らめく）と、立ち上る狼煙（_smoke＝光の柱。燃えた割合で伸びる）。
    ///   壊れると火が消えて台座が傾く。狼煙が上がると柱が空まで伸びて赤く脈打つ（遠くからでも「増援が来た」と分かる）。
    /// </summary>
    public sealed class SignalBeacon : MonoBehaviour, IHittable
    {
        [SerializeField] float _maxHp = 45f;
        [Tooltip("火皿の光（AncientGlow のマテリアル）")]
        [SerializeField] Renderer[] _flames;
        [Tooltip("狼煙の柱（EnergyLaser の筒）。高さ＝燃えた割合")]
        [SerializeField] Transform _smoke;
        [SerializeField] float _smokeHeight = 30f;
        [Tooltip("柱のメッシュの高さ(m)（拠点の光の柱の筒＝40m）")]
        [SerializeField] float _smokeMeshHeight = 40f;
        [Tooltip("壊れた時に傾ける部分（台座）")]
        [SerializeField] Transform _body;
        [SerializeField] Light _light;

        static readonly int PulseId = Shader.PropertyToID("_Pulse");

        float _hp;
        bool _destroyed;
        bool _destroyedConsumed;
        float _progress;     // 0..1（燃えた割合。Presenter が書く）
        bool _burning;
        bool _raised;
        float _topple;       // 壊れてから倒れる割合 0..1
        MaterialPropertyBlock _mpb;
        float _baseLight = -1f;

        public Vector3 Position => transform.position;
        public bool IsDestroyed => _destroyed;

        void Awake()
        {
            _hp = _maxHp;
            foreach (var hb in GetComponentsInChildren<Hurtbox>(true)) hb.Bind(this);
            if (_light != null) _baseLight = _light.intensity;
            Apply();
        }

        public bool ReceiveHit(in HitInfo hit)
        {
            if (_destroyed) return false;
            _hp -= Mathf.Max(0f, hit.Damage);
            if (_hp <= 0f)
            {
                _destroyed = true;
                foreach (var hb in GetComponentsInChildren<Hurtbox>(true))
                    if (hb.TryGetComponent<Collider>(out var c)) c.enabled = false; // 壊れたら当たり判定を消す（空振りの対象にしない）
            }
            return true;
        }

        /// <summary>壊れた瞬間を 1 回だけ返す（Presenter が BeaconTimer に知らせる）。</summary>
        public bool ConsumeDestroyed()
        {
            if (!_destroyed || _destroyedConsumed) return false;
            _destroyedConsumed = true;
            return true;
        }

        /// <summary>Presenter から：燃えているか・燃えた割合・狼煙が上がったか。</summary>
        public void SetProgress(bool burning, float progress, bool raised)
        {
            _burning = burning;
            _progress = Mathf.Clamp01(progress);
            _raised = raised;
        }

        void Update()
        {
            if (_destroyed) _topple = Mathf.MoveTowards(_topple, 1f, Time.deltaTime * 2.5f);
            Apply();
        }

        void Apply()
        {
            float t = Time.time;
            bool lit = !_destroyed && (_burning || _raised);
            // 火皿：燃えている間は揺らめく。燃える前は種火（弱く）、壊れたら消える。
            float flicker = 0.8f + 0.2f * Mathf.Sin(t * 17f) * Mathf.Sin(t * 7.3f);
            // 明るすぎると Bloom で白い箱に見えたので、燃えている間も 1.3 程度に抑える（琥珀色が残る明るさ）。
            float pulse = _destroyed ? 0f : lit ? 1.3f * flicker * (_raised ? 1.3f : 1f) : 0.3f;
            if (_flames != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                foreach (var r in _flames)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(PulseId, pulse);
                    r.SetPropertyBlock(_mpb);
                    r.enabled = !_destroyed;
                }
            }
            // 狼煙：燃えた割合で伸びる（上がりきったら空まで＋赤く脈打つ＝柱の太さで脈）。
            if (_smoke != null)
            {
                float h = _destroyed ? 0f : _raised ? 1f : _burning ? Mathf.Lerp(0.05f, 0.6f, _progress) : 0f;
                _smoke.gameObject.SetActive(h > 0.001f);
                float w = _raised ? 1f + 0.25f * Mathf.Sin(t * 5f) : 1f;
                // 柱のメッシュ（拠点の光の柱と同じ筒）は根元が原点で高さ _smokeMeshHeight。縦の倍率で伸ばす。
                _smoke.localScale = new Vector3(w, Mathf.Max(0.001f, h * _smokeHeight / _smokeMeshHeight), w);
            }
            if (_light != null && _baseLight >= 0f) _light.intensity = _destroyed ? 0f : _baseLight * (lit ? 1.6f * flicker : 0.4f);
            // 壊れたら台座が傾いて少し沈む。
            if (_body != null) _body.localRotation = Quaternion.Euler(_topple * 28f, 0f, _topple * 9f);
        }
    }
}

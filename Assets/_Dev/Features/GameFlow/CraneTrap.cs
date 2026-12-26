using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 起重機の吊り荷（第 2 章の造船所の拠点。シーンに置く。GameFlowConfig._cranes に登録）。
    ///
    /// 【決まり】造船所の拠点兵長は大盾の重装兵（正面の一撃を全部受け止める）。吊り荷の真下へ誘って、
    ///   起重機の操作台（レバー）で落とすと、下にいる者をまとめて吹き飛ばす＝大盾を崩す（技と吹き飛ばす一撃は大盾を貫く決まり）。
    ///   兵長以外の守備隊も巻き込める。落としたあとは吊り上げ直すまで（_rearmSeconds）使えない。
    /// 【操作】操作台の近くで ↑ / G（GameFlowPresenter.TickCranes）。落ちる所は地面の輪（GroundMarker）でいつも見えている。
    /// 【当たり】着地の瞬間に、輪の中の Hurtbox を集めて相手ごとに 1 回 ReceiveHit（Launch・Technique）。プレイヤー（PlayerPresenter）は巻き込まない
    ///   （操作台は輪の外だが、誘っている最中に自分も輪に入っていることがあるため）。
    /// </summary>
    public sealed class CraneTrap : MonoBehaviour
    {
        enum Phase { Armed, Falling, Landed, Rising }

        [Tooltip("操作台（レバー）。この近くで操作できる")]
        [SerializeField] Transform _lever;
        [Tooltip("レバーの取っ手（落とすと倒れる）")]
        [SerializeField] Transform _leverHandle;
        [Tooltip("吊り荷（木箱と鎖）。吊った高さ↔地面を行き来する")]
        [SerializeField] Transform _load;
        [Tooltip("落ちる所（地面）")]
        [SerializeField] Transform _dropPoint;
        [Tooltip("落ちる所の輪（GroundMarker のマテリアル）。いつも薄く見せ、使える時は明るく")]
        [SerializeField] Renderer _marker;
        [Tooltip("鎖（Cylinder）。腕の先（_chainTop）と吊り荷の間に毎フレーム伸ばす")]
        [SerializeField] Transform _chain;
        [SerializeField] Transform _chainTop;
        [SerializeField] float _hangHeight = 9f;
        [SerializeField] float _radius = 4.5f;
        [SerializeField] float _damage = 80f;
        [SerializeField] float _range = 2.4f;
        [SerializeField] float _fallSeconds = 0.45f;
        [SerializeField] float _rearmSeconds = 14f;

        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        const float LandedHoldSeconds = 1.6f;
        const float LoadHalfHeight = 0.9f; // 木箱の半分の高さ（地面に着いた時の中心の高さ）

        Phase _phase = Phase.Armed;
        float _t;
        int _drops;
        MaterialPropertyBlock _mpb;
        readonly Collider[] _hits = new Collider[48];
        readonly HashSet<IHittable> _done = new();
        CombatEventHub _hub;

        public Vector3 LeverPosition => _lever != null ? _lever.position : transform.position;
        public Vector3 DropPosition => _dropPoint != null ? _dropPoint.position : transform.position;
        public float Range => _range;
        public float Radius => _radius;
        public bool IsArmed => _phase == Phase.Armed;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(Transform lever, Transform handle, Transform load, Transform dropPoint, Renderer marker,
                              Transform chain, Transform chainTop, float hangHeight, float radius)
        {
            _chain = chain;
            _chainTop = chainTop;
            _lever = lever;
            _leverHandle = handle;
            _load = load;
            _dropPoint = dropPoint;
            _marker = marker;
            _hangHeight = hangHeight;
            _radius = radius;
        }

        void Awake() => PlaceLoad(1f);

        /// <summary>吊り荷を落とす（使える時だけ。落とし始めたら true）。hub は着地の衝撃（光の輪・揺れ・音）を流すのに使う。</summary>
        public bool Drop(CombatEventHub hub)
        {
            if (_phase != Phase.Armed) return false;
            _hub = hub;
            _phase = Phase.Falling;
            _t = 0f;
            _drops++;
            if (_leverHandle != null) _leverHandle.localRotation = Quaternion.Euler(-40f, 0f, 0f); // レバーを倒す
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            switch (_phase)
            {
                case Phase.Falling:
                    // 等加速度で落ちる（y = h(1 - t²)）：最初はゆっくり、最後に一気に＝重さが出る。
                    float k = Mathf.Clamp01(_t / Mathf.Max(0.05f, _fallSeconds));
                    PlaceLoad(1f - k * k);
                    if (k >= 1f) { Impact(); _phase = Phase.Landed; _t = 0f; }
                    break;
                case Phase.Landed:
                    if (_t >= LandedHoldSeconds) { _phase = Phase.Rising; _t = 0f; }
                    break;
                case Phase.Rising:
                    // 吊り上げ直す（ゆっくり等速）。上がりきったらまた使える。
                    float r = Mathf.Clamp01(_t / Mathf.Max(0.1f, _rearmSeconds - LandedHoldSeconds));
                    PlaceLoad(r);
                    if (r >= 1f)
                    {
                        _phase = Phase.Armed;
                        if (_leverHandle != null) _leverHandle.localRotation = Quaternion.Euler(40f, 0f, 0f);
                    }
                    break;
            }
            UpdateMarker();
        }

        /// <summary>吊り荷を高さの割合 h01（1＝吊った高さ、0＝地面）に置く。</summary>
        void PlaceLoad(float h01)
        {
            if (_load == null) return;
            Vector3 ground = DropPosition;
            _load.position = ground + Vector3.up * (LoadHalfHeight + _hangHeight * Mathf.Clamp01(h01));
            if (_chain == null || _chainTop == null) return;
            // 鎖：吊り荷の上面から腕の先まで（Cylinder は高さ 2 なので長さの半分を縦の倍率に）。
            Vector3 bottom = _load.position + Vector3.up * LoadHalfHeight;
            Vector3 top = _chainTop.position;
            float len = Mathf.Max(0.01f, (top - bottom).magnitude);
            _chain.position = (top + bottom) * 0.5f;
            _chain.up = (top - bottom) / len;
            _chain.localScale = new Vector3(0.08f, len * 0.5f, 0.08f);
        }

        /// <summary>着地：輪の中の相手に 1 回ずつ重い一撃（吹き飛ばし・技扱い＝大盾も崩す）＋光の輪と揺れ。</summary>
        void Impact()
        {
            Vector3 c = DropPosition;
            int mask = LayerMask.GetMask("Hurtbox");
            int n = Physics.OverlapSphereNonAlloc(c + Vector3.up, _radius, _hits, mask, QueryTriggerInteraction.Collide);
            _done.Clear();
            for (int i = 0; i < n; i++)
            {
                var hb = _hits[i].GetComponent<Hurtbox>();
                if (hb == null || hb.Owner == null || !_done.Add(hb.Owner)) continue;
                if (hb.Owner is TinkerTinker.PlayerController.PlayerPresenter) continue; // プレイヤーは巻き込まない
                Vector3 p = _hits[i].ClosestPoint(c + Vector3.up);
                var hit = new HitInfo
                {
                    Damage = _damage * hb.DamageMultiplier,
                    Point = p,
                    Direction = (Flat(p - c).sqrMagnitude > 1e-4f ? Flat(p - c).normalized : Vector3.forward),
                    AttackerPosition = c,
                    AttackStep = 4,
                    SwingId = -2_000_000 - _drops, // 刃・技の番号と重ならない負の番号
                    Launch = true,
                    Technique = true,
                };
                hb.Owner.ReceiveHit(hit);
            }
            _hub?.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, c, Vector3.forward, _radius, 0f, 0f, 0.55f, false));
        }

        void UpdateMarker()
        {
            if (_marker == null) return;
            _mpb ??= new MaterialPropertyBlock();
            _marker.GetPropertyBlock(_mpb);
            // 使える時は輪の中まで塗って明るく（「ここへ誘え」）、吊り上げ中は上がった割合だけ塗る。
            float fill = _phase == Phase.Armed ? 1f : _phase == Phase.Rising ? Mathf.Clamp01(_t / Mathf.Max(0.1f, _rearmSeconds - LandedHoldSeconds)) : 0f;
            _mpb.SetFloat(ProgressId, fill * 0.35f);
            _mpb.SetColor(ColorId, _phase == Phase.Armed ? new Color(1f, 0.7f, 0.25f, 0.9f) : new Color(0.6f, 0.45f, 0.3f, 0.5f));
            _marker.SetPropertyBlock(_mpb);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f);
            Gizmos.DrawWireSphere(DropPosition, _radius);
            Gizmos.DrawWireSphere(LeverPosition, _range);
        }
    }
}

using System;
using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 射手の光弾（シーンの `GruntHorde` に付ける）。溜め（手の上で光が膨らむ）→ 放つ（まっすぐ飛ぶ・追いかけない）→ 当たる/消える。
    ///
    /// 【当たり】飛んでいる光弾の位置で Hurtbox レイヤーを球で調べ、雑魚（<see cref="ICrowdTarget"/>）以外＝プレイヤーに当てる。
    ///   プレイヤー側の被弾処理（回避の無敵・ガード）はいつも通り効く＝溜めを見て回避すれば抜けられる。パリィはできない（Attacker なし）。
    /// 【見た目】光る球（BossEnergyOrb と同じ Unlit/Afterimage。色は MaterialPropertyBlock の _Color）＋尾を引く TrailRenderer
    ///   （稲妻と同じ Tinker/Lightning＝加算・中心ほど明るい）。プリミティブをプールして使い回す。
    /// 【時間】ゲーム時間で飛ぶ（ヒットストップ・スロー中は光弾も止まって見える＝避ける猶予になる）。
    /// </summary>
    public sealed class GruntProjectiles : MonoBehaviour
    {
        [SerializeField] Material _orbMaterial;
        [SerializeField] Material _trailMaterial;
        [Tooltip("光弾の色（HDR）。射手の赤橙")]
        [SerializeField] Color _color = new Color(2.4f, 0.8f, 0.3f, 1f);
        [SerializeField] float _orbSize = 0.45f;
        [Tooltip("当たりの半径(m)")]
        [SerializeField] float _hitRadius = 0.5f;
        [Tooltip("飛ぶ最大距離(m)。これを越えたら消える")]
        [SerializeField] float _maxDistance = 30f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        sealed class Orb
        {
            public GameObject Go;
            public TrailRenderer Trail;
            public Renderer Renderer;
            public int Owner = -1;       // 溜めている射手の番号（-1＝飛んでいる/使っていない）
            public bool Flying;
            public Vector3 Dir;
            public float Speed, Travelled, Damage;
            public Action<Vector3> OnImpact;
        }

        readonly List<Orb> _orbs = new();
        readonly Collider[] _buffer = new Collider[8];
        MaterialPropertyBlock _mpb;
        Transform _root;
        int _hurtboxMask;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _root = new GameObject("GruntProjectilePool").transform;
            _hurtboxMask = LayerMask.GetMask("Hurtbox");
        }

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }

        /// <summary>射手 owner の手の上で光を溜める（毎フレーム呼ぶ。t01＝溜まり具合 0〜1、大きくなっていく）。</summary>
        public void Charge(int owner, Vector3 handPosition, float t01)
        {
            var orb = Find(owner) ?? Take();
            orb.Owner = owner;
            orb.Flying = false;
            orb.Go.SetActive(true);
            orb.Trail.emitting = false;
            orb.Go.transform.position = handPosition;
            orb.Go.transform.localScale = Vector3.one * _orbSize * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t01));
            SetColor(orb, Mathf.Lerp(0.5f, 1f, t01));
        }

        /// <summary>溜めをやめる（撃つ前に斬られた等）。溜めていた光は消す。</summary>
        public void CancelCharge(int owner)
        {
            var orb = Find(owner);
            if (orb == null) return;
            orb.Owner = -1;
            orb.Go.SetActive(false);
        }

        /// <summary>
        /// 射手 owner の光弾を放つ：from から target の方へまっすぐ飛ぶ（撃った瞬間の狙いのまま＝走っていれば外れる）。
        /// 当たる/消えると onImpact(位置) を呼ぶ。
        /// </summary>
        public void Fire(int owner, Vector3 from, Vector3 target, float speed, float damage, Action<Vector3> onImpact)
        {
            var orb = Find(owner) ?? Take();
            Vector3 dir = target - from;
            orb.Owner = -1;
            orb.Flying = true;
            orb.Dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            orb.Speed = Mathf.Max(1f, speed);
            orb.Travelled = 0f;
            orb.Damage = damage;
            orb.OnImpact = onImpact;
            orb.Go.SetActive(true);
            orb.Go.transform.position = from;
            orb.Go.transform.localScale = Vector3.one * _orbSize;
            SetColor(orb, 1f);
            orb.Trail.Clear();
            orb.Trail.emitting = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var orb in _orbs)
            {
                if (!orb.Flying) continue;
                float step = orb.Speed * dt;
                Vector3 p = orb.Go.transform.position + orb.Dir * step;
                orb.Go.transform.position = p;
                orb.Travelled += step;

                // 当たり：プレイヤー（雑魚以外）の Hurtbox。
                int n = Physics.OverlapSphereNonAlloc(p, _hitRadius, _buffer, _hurtboxMask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                {
                    var hb = _buffer[i].GetComponent<Hurtbox>();
                    if (hb == null || hb.Owner == null || hb.Owner is ICrowdTarget) continue;
                    hb.Owner.ReceiveHit(new HitInfo
                    {
                        Damage = orb.Damage,
                        Point = p,
                        Direction = orb.Dir,
                        AttackerPosition = p - orb.Dir * 2f, // ガードの正面判定は「飛んできた方向」で
                    });
                    Impact(orb, p);
                    break;
                }
                if (!orb.Flying) continue;

                // 地面に当たった・飛びすぎた。
                var terrain = Terrain.activeTerrain;
                bool ground = terrain != null && p.y <= terrain.SampleHeight(p) + terrain.GetPosition().y;
                if (ground || orb.Travelled >= _maxDistance) Impact(orb, p);
            }
        }

        void Impact(Orb orb, Vector3 p)
        {
            orb.Flying = false;
            orb.Trail.emitting = false;
            orb.Go.SetActive(false);
            var cb = orb.OnImpact;
            orb.OnImpact = null;
            cb?.Invoke(p);
        }

        Orb Find(int owner)
        {
            if (owner < 0) return null;
            foreach (var o in _orbs) if (o.Owner == owner) return o;
            return null;
        }

        Orb Take()
        {
            foreach (var o in _orbs) if (!o.Flying && o.Owner < 0) return o;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "GruntOrb";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _orbMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _trailMaterial;
            trail.time = 0.18f;
            trail.widthMultiplier = 0.35f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.startColor = new Color(1f, 0.55f, 0.25f, 1f);
            trail.endColor = new Color(1f, 0.3f, 0.1f, 0f);
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;
            var orb = new Orb { Go = go, Trail = trail, Renderer = r };
            _orbs.Add(orb);
            return orb;
        }

        void SetColor(Orb orb, float alpha)
        {
            orb.Renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, _color);
            _mpb.SetFloat(AlphaId, alpha);
            orb.Renderer.SetPropertyBlock(_mpb);
        }
    }
}

using System;
using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 斬って壊せるフィールド小道具の View（薄い MonoBehaviour）。
    /// <see cref="IBreakableProp"/> を実装し、<see cref="Hurtbox"/> に自身を Bind することで
    /// プレイヤーの通常攻撃・範囲薙ぎ払い・スキル・無双乱舞のすべてで 1 撃破壊できる。
    /// ロックオン対象（LockOnTarget）は付けないため、戦闘中のロックオンを邪魔しない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BreakablePropView : MonoBehaviour, IBreakableProp
    {
        /// <summary>現在シーンに存在する有効な BreakablePropView の一覧（Presenter が FindObjectOfType を使わず参照する）。</summary>
        public static readonly List<BreakablePropView> Active = new();

        [SerializeField] BreakableKind _kind = BreakableKind.Urn;
        [SerializeField] Hurtbox _hurtbox;
        [SerializeField] GameObject _visualRoot;

        bool _broken;
        Collider[] _colliders;
        DebrisPiece[] _debris;
        float _debrisTimer;

        static Mesh _sharedDebrisMesh;
        static readonly Dictionary<BreakableKind, Material> _sharedDebrisMats = new();

        public BreakableKind Kind => _kind;
        public bool IsBroken => _broken;

        /// <summary>破壊された瞬間に発火する（引数: 自身, 当たった座標）。Presenter が購読して報酬と音を処理する。</summary>
        public event Action<BreakablePropView, Vector3> Broken;

        struct DebrisPiece
        {
            public Transform Tf;
            public Vector3 Vel;
            public Vector3 Angular;
            public float BaseScale;
        }

        void Awake()
        {
            if (_hurtbox == null) _hurtbox = GetComponentInChildren<Hurtbox>(true);
            if (_hurtbox != null) _hurtbox.Bind(this);
            _colliders = GetComponentsInChildren<Collider>(true);
        }

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        void OnDisable()
        {
            Active.Remove(this);
        }

        /// <summary>エディタビルダーから種別と参照を設定する。</summary>
        public void Configure(BreakableKind kind, Hurtbox hurtbox, GameObject visualRoot)
        {
            _kind = kind;
            _hurtbox = hurtbox;
            _visualRoot = visualRoot;
        }

        public bool ReceiveHit(in HitInfo hit)
        {
            if (_broken) return false;
            _broken = true;

            SetVisualAndColliders(false);
            SpawnDebris(hit.Direction);
            Broken?.Invoke(this, transform.position + Vector3.up * 0.45f);
            return true;
        }

        /// <summary>灯火台で休む／復活したときに元の状態へ戻す。</summary>
        public void Restore()
        {
            if (!_broken) return;
            _broken = false;
            ClearDebris();
            SetVisualAndColliders(true);
        }

        void SetVisualAndColliders(bool on)
        {
            if (_visualRoot != null) _visualRoot.SetActive(on);
            if (_colliders != null)
            {
                for (int i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = on;
                }
            }
        }

        void SpawnDebris(Vector3 hitDir)
        {
            ClearDebris();
            int count = BreakablePropRules.DebrisCount(_kind);
            var mesh = GetDebrisMesh();
            var mat = GetDebrisMaterial(_kind);
            Vector3 push = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Vector3.forward;
            push.y = 0f;

            _debris = new DebrisPiece[count];
            _debrisTimer = 0.75f;
            Vector3 origin = transform.position + Vector3.up * 0.4f;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Debris");
                go.transform.position = origin + UnityEngine.Random.insideUnitSphere * 0.25f;
                go.transform.rotation = UnityEngine.Random.rotation;
                float scale = UnityEngine.Random.Range(0.09f, 0.19f);
                go.transform.localScale = new Vector3(
                    scale * UnityEngine.Random.Range(0.7f, 1.4f),
                    scale * UnityEngine.Random.Range(0.5f, 1.2f),
                    scale * UnityEngine.Random.Range(0.7f, 1.4f));

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                Vector3 spread = UnityEngine.Random.insideUnitSphere;
                spread.y = Mathf.Abs(spread.y);
                Vector3 vel = push * UnityEngine.Random.Range(2.4f, 5.2f)
                            + spread * UnityEngine.Random.Range(1.6f, 3.6f)
                            + Vector3.up * UnityEngine.Random.Range(2.2f, 4.8f);

                _debris[i] = new DebrisPiece
                {
                    Tf = go.transform,
                    Vel = vel,
                    Angular = UnityEngine.Random.insideUnitSphere * 540f,
                    BaseScale = scale,
                };
            }
        }

        void Update()
        {
            if (_debris == null) return;
            float dt = Time.deltaTime;
            _debrisTimer -= dt;
            if (_debrisTimer <= 0f)
            {
                ClearDebris();
                return;
            }

            float groundY = transform.position.y + 0.05f;
            float shrink = _debrisTimer < 0.25f ? Mathf.Clamp01(_debrisTimer / 0.25f) : 1f;

            for (int i = 0; i < _debris.Length; i++)
            {
                ref var p = ref _debris[i];
                if (p.Tf == null) continue;
                p.Vel.y -= 15f * dt;
                Vector3 next = p.Tf.position + p.Vel * dt;
                if (next.y < groundY)
                {
                    next.y = groundY;
                    p.Vel.y = Mathf.Abs(p.Vel.y) * 0.35f;
                    p.Vel.x *= 0.7f;
                    p.Vel.z *= 0.7f;
                }
                p.Tf.position = next;
                p.Tf.Rotate(p.Angular * dt, Space.Self);
                if (shrink < 1f) p.Tf.localScale = Vector3.one * (p.BaseScale * shrink);
            }
        }

        void ClearDebris()
        {
            if (_debris == null) return;
            for (int i = 0; i < _debris.Length; i++)
            {
                if (_debris[i].Tf != null) Destroy(_debris[i].Tf.gameObject);
            }
            _debris = null;
        }

        void OnDestroy() => ClearDebris();

        static Mesh GetDebrisMesh()
        {
            if (_sharedDebrisMesh != null) return _sharedDebrisMesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _sharedDebrisMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return _sharedDebrisMesh;
        }

        static Material GetDebrisMaterial(BreakableKind kind)
        {
            if (_sharedDebrisMats.TryGetValue(kind, out var m) && m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { color = BreakablePropRules.DebrisColor(kind) };
            if (kind == BreakableKind.EmberCrystal)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.4f, 0.85f, 0.2f, 1f));
            }
            _sharedDebrisMats[kind] = m;
            return m;
        }
    }
}

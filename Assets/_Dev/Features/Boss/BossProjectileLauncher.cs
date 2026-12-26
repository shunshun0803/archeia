using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスのエネルギー弾と爆発・衝撃波の「見た目」を受け持つ部品（BossView の子部品。ボスのルートに付ける）。
    ///
    /// 【役割の線引き】ここは弾を飛ばして光らせるだけで、ダメージは知らない。着弾した瞬間に
    /// 呼び出し元（Presenter）から渡されたコールバックへ着弾点を返し、当たり判定とダメージは Presenter が行う
    /// （近接攻撃と同じく「View は物理と見た目、当てるかどうかは Presenter」）。
    ///
    /// 【弾の軌道】口 → 発射時のプレイヤーの足元へ一直線。追尾しない＝撃たれてから横へ走れば避けられる。
    /// 3 連射は 1 発ずつその時のプレイヤー位置を狙うので、止まっていると全弾もらい、走り続けると後ろに逸れていく。
    ///
    /// 【着弾予告】着弾点の地面に GroundMarker を出し、飛んだ時間の割合で中を塗っていく（塗りが縁に届く＝着弾）。
    ///
    /// 【オブジェクトの使い回し】弾・予告・爆発はプリミティブ（Sphere / Quad）を必要になった時に作ってプールする
    /// （毎発 Instantiate / Destroy しない）。色や透明度は MaterialPropertyBlock で個別に流す。
    /// </summary>
    public sealed class BossProjectileLauncher : MonoBehaviour
    {
        [Header("Materials")]
        [Tooltip("弾・爆発の光（Unlit/Afterimage のマテリアル推奨：輪郭が光る加算シルエット）")]
        [SerializeField] Material _orbMaterial;

        [Tooltip("着弾予告（Unlit/GroundMarker）")]
        [SerializeField] Material _markerMaterial;

        [Header("Look")]
        [ColorUsage(true, true)]
        [SerializeField] Color _orbColor = new Color(3.0f, 0.6f, 0.4f, 1f);

        [ColorUsage(true, true)]
        [SerializeField] Color _markerColor = new Color(1.4f, 0.45f, 0.2f, 1f);

        [Tooltip("弾の直径(m)")]
        [SerializeField] float _orbSize = 0.9f;

        [Tooltip("爆発の広がる時間(秒)")]
        [SerializeField] float _blastDuration = 0.35f;

        [Tooltip("地面の高さを探すレイヤー（着弾点を地面に合わせる）")]
        [SerializeField] LayerMask _groundMask = ~0;

        [Header("AAA 演出（第 2 弾）")]
        [Tooltip("飛行中の煙の尾・着弾の焦げ跡/煙/火花/輪/光を出す共通部品。未設定なら出さない")]
        [SerializeField] TinkerTinker.CombatVfx.ImpactLayersEmitter _fx;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        sealed class Shot
        {
            public GameObject Orb;
            public GameObject Marker;
            public Vector3 From;
            public Vector3 To;
            public float Radius;
            public float Elapsed;
            public float Duration;
            public Action<Vector3> OnImpact;
            public bool Active;
            public float BoltTimer; // 弾の周りの放電の間隔
            public float TrailTimer; // 煙の尾の間隔
            public float Seed;       // 芯のちらつきの位相
        }

        // 稲妻：飛んでいる間は弾の周りで小さく放電、着弾で周りの地面へ弾ける。
        TinkerTinker.CombatVfx.LightningBolts _lightning;
        // 赤い光に侵された番人の色（2026-10-02 にシアンから変更。ドラゴンの Skin3・遺跡の赤い光とそろえる）。
        static readonly Color BoltColor = new Color(2.6f, 0.55f, 0.35f, 1f);

        sealed class Warning
        {
            public GameObject Marker;
            public float Elapsed;
            public float Duration;
            public Color Color;
            public bool Active;
        }

        sealed class Blast
        {
            public Color Color;
            public GameObject Sphere;
            public float Elapsed;
            public float Radius;
            public bool Flat;   // 着地の衝撃波は平たく広げる
            public bool Active;
        }

        readonly List<Shot> _shots = new();
        readonly List<Blast> _blasts = new();
        readonly List<Warning> _warnings = new();
        MaterialPropertyBlock _mpb;
        Transform _poolRoot;

        BossPackFx _packFx;

        public void SetPackFx(BossPackFx packFx) => _packFx = packFx;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _lightning = GetComponentInParent<TinkerTinker.CombatVfx.LightningBolts>();
            _groundMask &= ~LayerMask.GetMask("Hurtbox", "Bounds"); // 食らい判定・見えない壁には着弾点を置かない
            // プールはシーン直下に置く（ボスの子にすると、ボスが動く・回ると飛んでいる弾まで付いて動いてしまう）。
            _poolRoot = new GameObject(name + "_ProjectilePool").transform;
        }

        void OnDestroy()
        {
            if (_poolRoot != null) Destroy(_poolRoot.gameObject);
        }

        /// <summary>地面の高さに合わせた点を返す（地面が見つからなければそのまま）。</summary>
        public Vector3 SnapToGround(Vector3 point)
        {
            // 地形があれば地形の高さを使う。上からの Raycast だと、狙う点（プレイヤーの足元）の真上にいるプレイヤーの体
            // （CharacterController）に先に当たり、着弾予告と爆発が頭の高さに出ていた。
            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                point.y = terrain.SampleHeight(point) + terrain.GetPosition().y;
                return point;
            }
            if (Physics.Raycast(point + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, _groundMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return point;
        }

        /// <summary>
        /// from から to（地面上の点）へ速さ speed で弾を飛ばす。着弾したら onImpact(着弾点) を呼ぶ。
        /// radius は着弾予告と爆発の見た目の半径（＝当たり判定の半径と同じにすると「この円の中は当たる」と読める）。
        /// </summary>
        public void Fire(Vector3 from, Vector3 to, float speed, float radius, Action<Vector3> onImpact)
        {
            Shot shot = null;
            foreach (var s in _shots) if (!s.Active) { shot = s; break; }
            if (shot == null)
            {
                shot = new Shot
                {
                    Orb = CreatePrimitive(PrimitiveType.Sphere, "EnergyOrb", _orbMaterial),
                    Marker = CreateDiscMarker("ImpactMarker", _markerMaterial),
                };
                _shots.Add(shot);
            }

            shot.From = from;
            shot.To = to;
            shot.Radius = radius;
            shot.Elapsed = 0f;
            // 飛行時間 = 距離 / 速さ。極端に近くても予告が一瞬で終わらないよう最低 0.35 秒は見せる。
            shot.Duration = Mathf.Max(0.35f, Vector3.Distance(from, to) / Mathf.Max(0.1f, speed));
            shot.OnImpact = onImpact;
            shot.Active = true;
            shot.TrailTimer = 0f;
            shot.Seed = UnityEngine.Random.value * 100f;

            shot.Orb.transform.position = from;
            shot.Orb.transform.localScale = Vector3.one * _orbSize;
            SetProps(shot.Orb, _orbColor, 1f, 0f);
            shot.Orb.SetActive(true);

            // 予告：地面に水平に寝かせた Quad（Quad は -Z を向いているので X 軸 90° で上向きに）。
            shot.Marker.transform.SetPositionAndRotation(to + Vector3.up * 0.05f, Quaternion.Euler(90f, 0f, 0f));
            shot.Marker.transform.localScale = Vector3.one * radius * 2f;
            SetProps(shot.Marker, _markerColor, 1f, 0f);
            shot.Marker.SetActive(true);
        }

        /// <summary>爆発演出（球体メッシュは使わず、火花・煙・衝撃波パーティクルと雷撃で表現する）。</summary>
        public void PlayBlast(Vector3 center, float radius, bool flat) => PlayBlast(center, radius, flat, _orbColor);

        /// <summary>色を指定した爆発（球体メッシュを廃し、シャープなパーティクル＋雷撃へ）。</summary>
        public void PlayBlast(Vector3 center, float radius, bool flat, Color color)
        {
            _fx?.BossProjectileImpact(center, radius);
            if (!flat) StrikeImpactBolts(center, radius);
        }

        /// <summary>
        /// 地面の予告の円だけを出す（弾なし）。seconds 秒かけて中が塗られ、塗りきった瞬間に消える＝そこで何かが起きる（潮柱）。
        /// </summary>
        public void ShowWarning(Vector3 center, float radius, float seconds, Color color)
        {
            Warning w = null;
            foreach (var x in _warnings) if (!x.Active) { w = x; break; }
            if (w == null)
            {
                w = new Warning { Marker = CreateDiscMarker("GeyserMarker", _markerMaterial) };
                _warnings.Add(w);
            }
            w.Elapsed = 0f;
            w.Duration = Mathf.Max(0.05f, seconds);
            w.Color = color;
            w.Active = true;
            w.Marker.transform.SetPositionAndRotation(center + Vector3.up * 0.05f, Quaternion.Euler(90f, 0f, 0f));
            w.Marker.transform.localScale = Vector3.one * radius * 2f;
            SetProps(w.Marker, color, 1f, 0f);
            w.Marker.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime;

            for (int i = 0; i < _warnings.Count; i++)
            {
                var w = _warnings[i];
                if (!w.Active) continue;
                w.Elapsed += dt;
                float t = Mathf.Clamp01(w.Elapsed / w.Duration);
                SetProps(w.Marker, w.Color, 1f, t);
                if (t < 1f) continue;
                w.Active = false;
                w.Marker.SetActive(false);
            }

            // 着弾のコールバックでさらに Fire / PlayBlast が呼ばれてもリストが壊れないよう、インデックスで回す。
            for (int i = 0; i < _shots.Count; i++)
            {
                var s = _shots[i];
                if (!s.Active) continue;
                s.Elapsed += dt;
                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                s.Orb.transform.position = Vector3.Lerp(s.From, s.To, t);
                SetProps(s.Marker, _markerColor, 1f, t);
                // 芯のちらつき：大きさと明るさを速い 2 つの sin で不規則に揺らす（燃える球に見える）。
                float fl = 1f + 0.12f * Mathf.Sin(Time.time * 41f + s.Seed) + 0.07f * Mathf.Sin(Time.time * 73f + s.Seed * 1.7f);
                s.Orb.transform.localScale = Vector3.one * _orbSize * fl;
                SetProps(s.Orb, _orbColor * Mathf.Lerp(0.85f, 1.25f, Mathf.InverseLerp(0.8f, 1.2f, fl)), 1f, 0f);
                // 煙の尾：0.035 秒おきに 1 粒＋0.1 秒おきに熾火（弾の通った道に煙が残る）。
                if (_fx != null && (s.TrailTimer -= dt) <= 0f)
                {
                    s.TrailTimer = 0.035f;
                    Vector3 pos = s.Orb.transform.position;
                    _fx.Smoke(pos, 1, 0.55f, TinkerTinker.CombatVfx.ImpactLayersEmitter.BossSmoke, 0.25f);
                    if (UnityEngine.Random.value < 0.35f) _fx.Embers(pos, 1, TinkerTinker.CombatVfx.ImpactLayersEmitter.BossEmber, 0.15f, 0.8f);
                }
                // 弾の周りの放電（0.06 秒おきに 1 本、弾の中心から外へ 0.6〜1.4m）。
                if (_lightning != null && (s.BoltTimer -= dt) <= 0f)
                {
                    s.BoltTimer = 0.06f;
                    Vector3 c = s.Orb.transform.position;
                    _lightning.Strike(c, c + UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(0.8f, 1.8f), 0.25f, 0.14f, 0.09f, BoltColor);
                }
                if (t < 1f) continue;

                // 着弾：弾と予告を片付け、爆発を出して、呼び出し元へ着弾点を返す（ダメージは向こうで）。
                s.Active = false;
                s.Orb.SetActive(false);
                s.Marker.SetActive(false);
                var onImpact = s.OnImpact;
                s.OnImpact = null;
                if (_packFx == null || !_packFx.Play(BossFxEvent.ShotImpact, s.To, Quaternion.identity, s.Radius))
                {
                    PlayBlast(s.To, s.Radius, false);
                    StrikeImpactBolts(s.To, s.Radius);
                    _fx?.BossProjectileImpact(s.To, s.Radius);
                }
                onImpact?.Invoke(s.To);
            }

            for (int i = 0; i < _blasts.Count; i++)
            {
                var b = _blasts[i];
                if (!b.Active) continue;
                b.Elapsed += dt;
                float n = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.01f, _blastDuration));
                // 大きさは素早く広がって止まる（1-(1-n)^3 の ease-out）、透明度は (1-n)^2 で消える。
                float grow = 1f - Mathf.Pow(1f - n, 3f);
                float d = b.Radius * 2f * grow;
                b.Sphere.transform.localScale = b.Flat ? new Vector3(d, d * 0.15f, d) : Vector3.one * d;
                SetProps(b.Sphere, b.Color, (1f - n) * (1f - n), 0f);
                if (n >= 1f)
                {
                    b.Active = false;
                    b.Sphere.SetActive(false);
                }
            }
        }

        /// <summary>着弾の稲妻：着弾点から周りの地面へ 6 本（爆発の半径の 0.8〜1.3 倍）＋上へ 2 本。</summary>
        void StrikeImpactBolts(Vector3 center, float radius)
        {
            if (_lightning == null) return;
            Vector3 origin = center + Vector3.up * 0.4f;
            for (int i = 0; i < 6; i++)
            {
                float a = (i + UnityEngine.Random.value * 0.6f) / 6f * Mathf.PI * 2f;
                float r = radius * UnityEngine.Random.Range(0.8f, 1.3f);
                _lightning.Strike(origin, center + new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r), 0.5f, 0.28f, 0.3f, BoltColor);
            }
            for (int i = 0; i < 2; i++)
            {
                Vector3 upDir = (Vector3.up * 2f + UnityEngine.Random.insideUnitSphere).normalized;
                _lightning.Strike(origin, origin + upDir * UnityEngine.Random.Range(2f, 3.5f), 0.4f, 0.2f, 0.25f, BoltColor);
            }
        }

        static Mesh s_discMesh;

        /// <summary>
        /// 地面予告用の真円ディスクを生成する（Quad を使うとシェーダーや角度によって赤い四角□が露出するため、
        /// メッシュ自体を 32 角形の円盤にして四角く見えないようにする）。
        /// </summary>
        GameObject CreateDiscMarker(string objName, Material material)
        {
            if (s_discMesh == null)
            {
                const int segs = 32;
                var m = new Mesh { name = "BossImpactDisc" };
                var verts = new Vector3[segs + 1];
                var uvs = new Vector2[segs + 1];
                var tris = new int[segs * 3];
                verts[0] = Vector3.zero;
                uvs[0] = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < segs; i++)
                {
                    float a = i * Mathf.PI * 2f / segs;
                    float x = Mathf.Cos(a) * 0.5f;
                    float y = Mathf.Sin(a) * 0.5f;
                    verts[i + 1] = new Vector3(x, y, 0f);
                    uvs[i + 1] = new Vector2(0.5f + x, 0.5f + y);
                    tris[i * 3] = 0;
                    tris[i * 3 + 1] = i + 1;
                    tris[i * 3 + 2] = (i + 1) % segs + 1;
                }
                m.vertices = verts;
                m.uv = uvs;
                m.triangles = tris;
                m.RecalculateNormals();
                s_discMesh = m;
            }
            var go = new GameObject(objName);
            go.transform.SetParent(_poolRoot, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = s_discMesh;
            var r = go.AddComponent<MeshRenderer>();
            if (material != null) r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        GameObject CreatePrimitive(PrimitiveType type, string objName, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = objName;
            // 見た目だけなので Collider は要らない（プレイヤーや地面の Raycast に引っかからないように）。
            // Destroy はフレーム末なので、同フレームの Raycast に当たらないよう先に無効化もしておく。
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            go.transform.SetParent(_poolRoot, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        void SetProps(GameObject go, Color color, float alpha, float progress)
        {
            var r = go.GetComponent<MeshRenderer>();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, color);
            _mpb.SetFloat(AlphaId, alpha);
            _mpb.SetFloat(ProgressId, progress);
            r.SetPropertyBlock(_mpb);
        }
    }
}

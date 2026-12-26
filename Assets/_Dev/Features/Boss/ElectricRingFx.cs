using System.Collections.Generic;
using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 電撃の輪の見た目（カニの第 2 形態。ボスのルートに付ける。判定は BossPresenter＋ElectricRing）。
    ///
    /// 【作り】地面に寝かせた Quad に Tinker/SkillFx の「衝撃波の輪」（_Mode 0）を貼り、_Progress を判定と同じ速さで進める
    ///  （シェーダーの輪は _Progress=1 で UV 半径 0.95 → Quad の一辺 = 最大半径×2/0.95＝SkillFxEmitter と同じ）。
    ///  輪の線の上に稲妻（LightningBolts）を 0.05 秒ごとに数本走らせて「水面を伝う電気」にする。色は赤（侵された光）。
    ///  判定と見た目の速さ・半径は同じ値を使う＝光っている線に重なると当たる。
    /// </summary>
    public sealed class ElectricRingFx : MonoBehaviour
    {
        [SerializeField] Material _ringMaterial;
        [SerializeField] LightningBolts _bolts;
        [ColorUsage(false, true)] [SerializeField] Color _color = new Color(3.2f, 0.45f, 0.35f);
        [ColorUsage(false, true)] [SerializeField] Color _coreColor = new Color(3.5f, 2.2f, 2f);
        [SerializeField] Color _boltColor = new Color(1f, 0.35f, 0.3f);
        [Tooltip("輪を地面から浮かせる高さ(m)（水面・草に埋もれないように）")]
        [SerializeField] float _lift = 0.25f;
        [Tooltip("稲妻を走らせる間隔(秒)と、1 回に走らせる本数")]
        [SerializeField] float _boltInterval = 0.05f;
        [SerializeField] int _boltsPerBurst = 4;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int ModeId = Shader.PropertyToID("_Mode");

        sealed class Ring
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Vector3 Center;
            public float Radius, MaxRadius, Speed, Width, BoltTimer;
            public bool Active;
        }

        readonly List<Ring> _rings = new();
        MaterialPropertyBlock _mpb;

        public void Play(Vector3 center, float speed, float maxRadius, float width)
        {
            if (_ringMaterial == null) return;
            _mpb ??= new MaterialPropertyBlock();
            var ring = Get();
            ring.Center = center;
            ring.Radius = 0f;
            ring.MaxRadius = Mathf.Max(0.1f, maxRadius);
            ring.Speed = Mathf.Max(0.1f, speed);
            ring.Width = width;
            ring.BoltTimer = 0f;
            ring.Active = true;
            ring.Go.transform.SetPositionAndRotation(center + Vector3.up * _lift, Quaternion.Euler(90f, 0f, 0f));
            ring.Go.transform.localScale = Vector3.one * (ring.MaxRadius * 2f / 0.95f);
            ring.Go.SetActive(true);
        }

        Ring Get()
        {
            foreach (var r in _rings) if (!r.Active) return r;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "ElectricRing";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(null, true); // ボスと一緒に動かない（叩いた地面に残る）
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _ringMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var ring = new Ring { Go = go, Renderer = mr };
            _rings.Add(ring);
            return ring;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var r in _rings)
            {
                if (!r.Active) continue;
                r.Radius = Mathf.Min(r.MaxRadius, r.Radius + r.Speed * dt);
                float n = r.Radius / r.MaxRadius;
                r.Renderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(ModeId, 0f);
                _mpb.SetColor(ColorId, _color);
                _mpb.SetColor(CoreColorId, _coreColor);
                _mpb.SetFloat(ProgressId, n);
                _mpb.SetFloat(AlphaId, 1f - n * n * n); // 最後の方で消える
                r.Renderer.SetPropertyBlock(_mpb);

                // 輪の線の上を這う稲妻（隣り合う 2 点を結ぶ短い弧）。
                if (_bolts != null && (r.BoltTimer -= dt) <= 0f)
                {
                    r.BoltTimer = _boltInterval;
                    for (int k = 0; k < _boltsPerBurst; k++)
                    {
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        float span = Mathf.Clamp(2.2f / Mathf.Max(0.5f, r.Radius), 0.1f, 0.8f); // 弧の長さ ≒ 2.2m
                        Vector3 p0 = r.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r.Radius + Vector3.up * _lift;
                        Vector3 p1 = r.Center + new Vector3(Mathf.Cos(a + span), 0f, Mathf.Sin(a + span)) * r.Radius + Vector3.up * _lift;
                        _bolts.Strike(p0, p1, 0.35f, 0.16f, 0.1f, _boltColor);
                    }
                }

                if (r.Radius >= r.MaxRadius)
                {
                    r.Active = false;
                    r.Go.SetActive(false);
                }
            }
        }

        void OnDestroy()
        {
            foreach (var r in _rings) if (r.Go != null) Destroy(r.Go);
        }
    }
}

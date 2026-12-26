using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    public enum FortressBarrierStyle
    {
        /// <summary>鉄格子の門：雷を呼ぶと上へ巻き上がる（桟橋の門・内郭の南門）。</summary>
        Rise,
        /// <summary>壊せる壁：呼んだ雷で崩れて瓦礫が飛ぶ（隠し部屋の壁）。</summary>
        Break,
        /// <summary>封印：雷で焼かれて光りながら消える（宝物庫の封印）。</summary>
        Burn,
    }

    /// <summary>
    /// 第 5 章の「通れない物」1 つ。開く／壊れる／焼ける、どれも一度なったら元に戻らない（保存は FortressPresenter が鍵で行い、
    /// シーンの始めに <see cref="Open"/>(instant: true) で開いた状態にする）。
    ///
    /// 【当たり判定】開き始めた瞬間に切る（沈みきる・崩れきるのを待たせない＝ShortcutDoor と同じ）。
    /// 【見た目】Rise は 3 秒かけて上へ（ease-in で重く動き出す）。Break は見た目を消して瓦礫（小さな石片）を放物線で飛ばす。
    ///   Burn は 0.6 秒で白熱して、1 秒かけて縮んで消える。瓦礫・縮みは物理を使わず手で動かす（地面は初期の高さまでで止める）。
    /// </summary>
    public sealed class FortressBarrier : MonoBehaviour
    {
        [SerializeField] string _id;
        [SerializeField] FortressBarrierStyle _style;
        [Tooltip("動かす見た目の根（この子の当たり判定も _colliders に入れる）")]
        [SerializeField] Transform _visual;
        [SerializeField] Collider[] _colliders;
        [SerializeField] float _riseHeight = 9f;
        [Tooltip("開いた瞬間をカメラで見せる所")]
        [SerializeField] Transform _showcase;
        [SerializeField] string _openNotice = "";
        [SerializeField] float _showcaseRadius = 9f;

        static readonly Color HotColor = new Color(3f, 2.4f, 1.6f);
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        struct Piece { public Transform T; public Vector3 V; public Vector3 Spin; public float Floor; }

        readonly List<Piece> _pieces = new List<Piece>();
        float _t = -1f;       // 開く進み 0..1（-1＝閉じている）
        float _debrisLeft;
        Vector3 _closedLocal;
        Vector3 _closedScale;
        MaterialPropertyBlock _mpb;
        Renderer[] _renderers;

        public string Id => _id;
        public bool IsOpen => _t >= 0f;
        public string OpenNotice => _openNotice;
        public FortressBarrierStyle Style => _style;
        public Vector3 ShowcasePoint => _showcase != null ? _showcase.position : transform.position;
        public float ShowcaseRadius => _showcaseRadius;

        public void Configure(string id, FortressBarrierStyle style, Transform visual, Collider[] colliders, float riseHeight,
                              Transform showcase, string openNotice, float showcaseRadius)
        {
            _id = id; _style = style; _visual = visual; _colliders = colliders; _riseHeight = riseHeight;
            _showcase = showcase; _openNotice = openNotice; _showcaseRadius = showcaseRadius;
        }

        void Awake()
        {
            if (_visual != null)
            {
                _closedLocal = _visual.localPosition;
                _closedScale = _visual.localScale;
                _renderers = _visual.GetComponentsInChildren<Renderer>(true);
            }
            _mpb = new MaterialPropertyBlock();
        }

        /// <summary>開ける／壊す／焼く。instant＝シーンの始めに保存から戻す時（演出なしで開いた状態）。</summary>
        public void Open(bool instant)
        {
            if (IsOpen) return;
            _t = instant ? 1f : 0f;
            if (_colliders != null) foreach (var c in _colliders) if (c != null) c.enabled = false;
            if (_style == FortressBarrierStyle.Break && !instant) SpawnDebris();
            Apply();
        }

        void Update()
        {
            TickPieces(Time.deltaTime);
            if (_t < 0f || _t >= 1f) return;
            float seconds = _style == FortressBarrierStyle.Rise ? 3f : _style == FortressBarrierStyle.Burn ? 1.6f : 0.25f;
            _t = Mathf.Min(1f, _t + Time.deltaTime / seconds);
            Apply();
        }

        void Apply()
        {
            if (_visual == null) return;
            switch (_style)
            {
                case FortressBarrierStyle.Rise:
                {
                    float k = _t * _t * (3f - 2f * _t);
                    float shake = _t < 1f ? Mathf.Sin(_t * 90f) * 0.04f * (1f - _t) : 0f;
                    _visual.localPosition = _closedLocal + new Vector3(shake, _riseHeight * k, 0f);
                    if (_t >= 1f) _visual.gameObject.SetActive(false);
                    break;
                }
                case FortressBarrierStyle.Break:
                    _visual.gameObject.SetActive(_t < 0f);
                    break;
                case FortressBarrierStyle.Burn:
                {
                    // 前半 0.4 は白熱、後半で縦に縮んで消える。
                    float hot = Mathf.Clamp01(_t / 0.4f);
                    float shrink = Mathf.Clamp01((_t - 0.4f) / 0.6f);
                    if (_renderers != null && _mpb != null)
                    {
                        Color c = Color.Lerp(new Color(2.2f, 0.35f, 0.25f), HotColor, hot);
                        foreach (var r in _renderers)
                        {
                            if (r == null) continue;
                            r.GetPropertyBlock(_mpb);
                            _mpb.SetColor(GlowColorId, c);
                            _mpb.SetColor(ColorId, c);
                            r.SetPropertyBlock(_mpb);
                        }
                    }
                    _visual.localScale = new Vector3(_closedScale.x, Mathf.Lerp(_closedScale.y, 0.02f, shrink * shrink), _closedScale.z);
                    if (_t >= 1f) _visual.gameObject.SetActive(false);
                    break;
                }
            }
        }

        /// <summary>壊れる時の瓦礫：見た目の外形の箱の中から 14 個の石片を外向き・上向きに飛ばす（見た目の石材の材質を借りる）。</summary>
        void SpawnDebris()
        {
            if (_visual == null) return;
            Material mat = null;
            var bounds = new Bounds(_visual.position, Vector3.zero);
            bool any = false;
            foreach (var r in _renderers ?? System.Array.Empty<Renderer>())
            {
                if (r == null) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                if (mat == null) mat = r.sharedMaterial;
            }
            var rng = new System.Random(_id != null ? _id.GetHashCode() : 7);
            Vector3 center = bounds.center;
            float floor = bounds.min.y;
            for (int i = 0; i < 14; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.name = "Debris";
                float s = 0.35f + (float)rng.NextDouble() * 0.7f;
                go.transform.position = center + new Vector3(((float)rng.NextDouble() - 0.5f) * bounds.size.x,
                                                             ((float)rng.NextDouble() - 0.3f) * bounds.size.y * 0.8f,
                                                             ((float)rng.NextDouble() - 0.5f) * bounds.size.z);
                go.transform.localScale = new Vector3(s, s * 0.8f, s);
                go.transform.rotation = Random.rotation;
                if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                Vector3 outward = go.transform.position - center; outward.y = 0f;
                outward = outward.sqrMagnitude > 1e-3f ? outward.normalized : transform.forward;
                var v = outward * (2f + (float)rng.NextDouble() * 5f) + Vector3.up * (3f + (float)rng.NextDouble() * 5f);
                var spin = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 540f;
                _pieces.Add(new Piece { T = go.transform, V = v, Spin = spin, Floor = floor + s * 0.4f });
            }
            _debrisLeft = 6f;
        }

        void TickPieces(float dt)
        {
            if (_pieces.Count == 0) return;
            _debrisLeft -= dt;
            for (int i = 0; i < _pieces.Count; i++)
            {
                var p = _pieces[i];
                if (p.T == null) continue;
                p.V += Vector3.down * 18f * dt;
                Vector3 pos = p.T.position + p.V * dt;
                if (pos.y < p.Floor) { pos.y = p.Floor; p.V = new Vector3(p.V.x * 0.3f, 0f, p.V.z * 0.3f); p.Spin *= 0.2f; }
                p.T.position = pos;
                p.T.Rotate(p.Spin * dt, Space.Self);
                _pieces[i] = p;
            }
            if (_debrisLeft <= 0f)
            {
                foreach (var p in _pieces) if (p.T != null) Destroy(p.T.gameObject);
                _pieces.Clear();
            }
        }
    }
}

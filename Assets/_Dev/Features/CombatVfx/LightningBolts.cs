using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 稲妻（ギザギザの光の線）を出す部品。ボスのブレス・光弾が使う（ボスのルートに 1 つ付け、子から GetComponentInParent で探す）。
    ///
    /// 【形】始点→終点をいくつかの節に分け、節ごとに線の横方向へランダムにずらす（両端は固定、真ん中ほど大きく＝sin で包む）。
    ///   ずらしは前の節の値を半分残して足す＝ただのノイズより「折れ曲がりながら進む」稲妻らしい形になる。
    /// 【動き】<see cref="_refreshSeconds"/>（0.04 秒）ごとに形を作り直し、明るさもランダムに揺らす＝パチパチ走って見える。
    ///   寿命の間に消えていく。時間は実時間（ヒットストップ・スロー中も走る）。
    /// 【描画】LineRenderer をプールして使い回す。マテリアルは Tinker/Lightning（加算、中心ほど明るい）。
    /// </summary>
    public sealed class LightningBolts : MonoBehaviour
    {
        [SerializeField] Material _material;
        [Tooltip("同時に出せる稲妻の数")]
        [SerializeField] int _poolSize = 48;
        [Tooltip("形を作り直す間隔(秒)。短いほど激しくパチパチする")]
        [SerializeField] float _refreshSeconds = 0.04f;
        [Tooltip("節 1 つの長さ(m)。短いほど細かく折れる")]
        [SerializeField] float _segmentLength = 0.35f;

        sealed class Bolt
        {
            public LineRenderer Line;
            public Vector3 A, B;
            public float Jitter, Width, Life, Age, NextRefresh;
            public Color Color;
            public bool Active;
        }

        readonly List<Bolt> _bolts = new();
        readonly List<Vector3> _points = new();
        int _next;

        void Awake()
        {
            var root = new GameObject("LightningBolts").transform; // ボスの子にしない（動きに引きずられない・拡大率の影響を受けない）
            for (int i = 0; i < _poolSize; i++)
            {
                var go = new GameObject("Bolt");
                go.transform.SetParent(root, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = _material;
                lr.useWorldSpace = true;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.alignment = LineAlignment.View; // カメラの方を向く帯
                lr.enabled = false;
                _bolts.Add(new Bolt { Line = lr });
            }
        }

        void OnDestroy()
        {
            if (_bolts.Count > 0 && _bolts[0].Line != null) Destroy(_bolts[0].Line.transform.parent.gameObject);
        }

        /// <summary>
        /// 稲妻を 1 本出す。jitter＝横へのずれの大きさ(m)、width＝線の太さ(m)、life＝消えるまでの秒数、color＝色（HDR 可、_Color に掛かる）。
        /// 空きが無ければ一番古いものを使い回す。
        /// </summary>
        public void Strike(Vector3 a, Vector3 b, float jitter, float width, float life, Color color)
        {
            if (_bolts.Count == 0) return;
            Bolt bolt = null;
            for (int i = 0; i < _bolts.Count; i++)
            {
                var c = _bolts[(_next + i) % _bolts.Count];
                if (!c.Active) { bolt = c; _next = (_next + i + 1) % _bolts.Count; break; }
            }
            if (bolt == null) { bolt = _bolts[_next]; _next = (_next + 1) % _bolts.Count; }

            bolt.A = a;
            bolt.B = b;
            bolt.Jitter = jitter;
            bolt.Width = width;
            bolt.Life = Mathf.Max(0.02f, life);
            bolt.Age = 0f;
            bolt.NextRefresh = 0f;
            bolt.Color = color;
            bolt.Active = true;
            bolt.Line.enabled = true;
            Rebuild(bolt);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            foreach (var b in _bolts)
            {
                if (!b.Active) continue;
                b.Age += dt;
                if (b.Age >= b.Life)
                {
                    b.Active = false;
                    b.Line.enabled = false;
                    continue;
                }
                if (now >= b.NextRefresh) Rebuild(b);
                // 消え際へ向けて暗く＋ランダムな点滅。
                float fade = 1f - b.Age / b.Life;
                float flicker = Random.Range(0.55f, 1f);
                var c = b.Color;
                c.a = fade * flicker;
                b.Line.startColor = c;
                b.Line.endColor = c;
                b.Line.widthMultiplier = b.Width * Mathf.Lerp(0.6f, 1f, fade);
            }
        }

        void Rebuild(Bolt b)
        {
            b.NextRefresh = Time.unscaledTime + _refreshSeconds;
            Vector3 dir = b.B - b.A;
            float len = dir.magnitude;
            int segs = Mathf.Clamp(Mathf.CeilToInt(len / Mathf.Max(0.05f, _segmentLength)), 3, 32);
            // 線に垂直な 2 方向（この平面の中でずらす）。
            Vector3 fwd = len > 1e-4f ? dir / len : Vector3.up;
            Vector3 side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 up = Vector3.Cross(side, fwd);

            _points.Clear();
            Vector2 off = Vector2.zero;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                // 前の節のずれを半分残して、新しいずれを足す（折れ曲がりながら進む）。両端は 0（sin で包む）。
                off = off * 0.5f + Random.insideUnitCircle * b.Jitter;
                float env = Mathf.Sin(t * Mathf.PI);
                _points.Add(b.A + dir * t + (side * off.x + up * off.y) * env);
            }
            b.Line.positionCount = _points.Count;
            for (int i = 0; i < _points.Count; i++) b.Line.SetPosition(i, _points[i]);
        }
    }
}

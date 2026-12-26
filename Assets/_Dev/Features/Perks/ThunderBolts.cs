using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 雷ビルドの稲妻（ギザギザの光の線）を出す部品。BuildVisuals が実行時に子として作る（シーンには置かない）。
    ///
    /// 【なぜ LightningBolts を使い回さないか】ボスの LightningBolts はシーンのボスに付けた Material の参照を Inspector で持つ＝実行時に作る強化の見た目からは
    /// 材質を渡せない。ここは Resources/BuildAura/ThunderBolt.mat（Tinker/Lightning の紫版）を自分で読み、形の作り方（節ごとに横へずらす）だけ同じにしてある。
    /// 【動き】0.04 秒ごとに形を作り直して点滅（パチパチ）。寿命の間に暗くなって消える。時間は実時間＝ヒットストップ・スロー中も走る。
    /// </summary>
    public sealed class ThunderBolts : MonoBehaviour
    {
        const int PoolSize = 48;
        const float RefreshSeconds = 0.04f;
        const float SegmentLength = 0.4f;

        sealed class Bolt
        {
            public LineRenderer Line;
            public Vector3 A, B;
            public float Jitter, Width, Life, Age, NextRefresh;
            public Color Color;
            public bool Active;
        }

        readonly List<Bolt> _bolts = new List<Bolt>();
        readonly List<Vector3> _points = new List<Vector3>();
        int _next;

        public void Initialize(Material material)
        {
            if (_bolts.Count > 0 || material == null) return;
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("ThunderBolt");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = material;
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

        /// <summary>稲妻を 1 本出す。jitter＝横ずれ(m)、width＝太さ(m)、life＝消えるまでの秒数、color＝明るさの倍率を含む色。空きが無ければ一番古いものを使い回す。</summary>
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

            bolt.A = a; bolt.B = b; bolt.Jitter = jitter; bolt.Width = width;
            bolt.Life = Mathf.Max(0.02f, life); bolt.Age = 0f; bolt.NextRefresh = 0f; bolt.Color = color;
            bolt.Active = true;
            // 最初のフレームから見えるよう、色と太さを今入れる（Update が回るまでの 1 フレームだけ薄く細く見えるのを防ぐ）。
            bolt.Line.startColor = color; bolt.Line.endColor = color; bolt.Line.widthMultiplier = width;
            bolt.Line.enabled = true;
            Rebuild(bolt);
        }

        /// <summary>今出ている稲妻の数（確認用）。</summary>
        public int ActiveCount
        {
            get { int n = 0; foreach (var b in _bolts) if (b.Active) n++; return n; }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            foreach (var b in _bolts)
            {
                if (!b.Active) continue;
                b.Age += dt;
                if (b.Age >= b.Life) { b.Active = false; b.Line.enabled = false; continue; }
                if (now >= b.NextRefresh) Rebuild(b);
                float fade = 1f - b.Age / b.Life;
                var c = b.Color;
                c.a = fade * Random.Range(0.6f, 1f);
                b.Line.startColor = c;
                b.Line.endColor = c;
                b.Line.widthMultiplier = b.Width * Mathf.Lerp(0.6f, 1f, fade);
            }
        }

        void Rebuild(Bolt b)
        {
            b.NextRefresh = Time.unscaledTime + RefreshSeconds;
            Vector3 dir = b.B - b.A;
            float len = dir.magnitude;
            int segs = Mathf.Clamp(Mathf.CeilToInt(len / SegmentLength), 3, 40);
            Vector3 fwd = len > 1e-4f ? dir / len : Vector3.up;
            Vector3 side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 up = Vector3.Cross(side, fwd);

            _points.Clear();
            Vector2 off = Vector2.zero;
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                // 前の節のずれを半分残して新しいずれを足す＝折れ曲がりながら進む。両端は 0（sin で包む）。
                off = off * 0.5f + Random.insideUnitCircle * b.Jitter;
                float env = Mathf.Sin(t * Mathf.PI);
                _points.Add(b.A + dir * t + (side * off.x + up * off.y) * env);
            }
            b.Line.positionCount = _points.Count;
            for (int i = 0; i < _points.Count; i++) b.Line.SetPosition(i, _points[i]);
        }
    }
}

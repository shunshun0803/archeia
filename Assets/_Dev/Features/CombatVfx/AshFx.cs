using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 「灰になって舞う」演出（2026-12-12）。世界観の格言「永遠は澱み、灰のみが清い」を、文字ではなく遊びの中で見せるための部品。
    /// 終われずにいた者（遺兵・聖骸）も、命火の尽きた灯守も、最後は灰白の灰と小さな琥珀の火の粉になって空へ昇る＝「ちゃんと終われた」。
    /// 無双で何千回も見るので、格言の意味を体で覚えてもらう狙い。
    ///
    /// 【作り】シーンに 1 つ置く。ワールド空間の ParticleSystem を Awake で 2 つ作る（何十体同時でも 2 つだけ＝軽い）。
    ///   ・灰：半透明（加算ではない）＝明るい空でも暗い炉でも「灰色」に見える。ゆっくり上へ漂い、横に揺れ、長めに残る。
    ///   ・火の粉：加算の琥珀の小さな点。灰の中に少しだけ混ぜる（燃え尽きた後の名残）。
    /// 【材質】灰は半透明の粒の材質（FootDust と同じ Particles/Unlit・Alpha）、火の粉は加算の材質を Inspector で入れる。
    ///   どちらも未設定なら何も出さない（エラーにしない）。
    /// </summary>
    public sealed class AshFx : MonoBehaviour
    {
        [Tooltip("灰の粒の材質（半透明・Alpha。加算だと灰色に見えない）")]
        [SerializeField] Material _ashMaterial;

        [Tooltip("火の粉の材質（加算）")]
        [SerializeField] Material _emberMaterial;

        [Tooltip("灰の色（灰白。少しだけ暖かく）")]
        [SerializeField] Color _ashColor = new Color(0.78f, 0.76f, 0.72f, 0.85f);

        [Tooltip("火の粉の色（HDR の琥珀＝熾火の色）")]
        [ColorUsage(true, true)]
        [SerializeField] Color _emberColor = new Color(3.2f, 1.6f, 0.4f, 1f);

        [Tooltip("灰のうち火の粉にする割合")]
        [Range(0f, 0.5f)]
        [SerializeField] float _emberRatio = 0.18f;

        ParticleSystem _ash, _ember;
        int _frame = -1, _thisFrame; // 同じフレームの総数の上限（無双で一斉に倒れても粒が爆発しない）
        const int MaxPerFrame = 160;

        public void Configure(Material ash, Material ember)
        {
            _ashMaterial = ash;
            _emberMaterial = ember;
        }

        void Awake()
        {
            _ash = Build("Ash", _ashMaterial, -0.06f, 2.6f);
            _ember = Build("AshEmbers", _emberMaterial, -0.15f, 1.4f);
        }

        /// <summary>
        /// 粒を入れる箱：ワールド空間・自前で Emit するだけ（放出・形は使わない）。gravity がマイナス＝ふわっと浮く。
        /// 灰は横に揺れながら（Noise）、終わりに向けて透けて小さくなる。
        /// </summary>
        ParticleSystem Build(string name, Material mat, float gravity, float maxLife)
        {
            if (mat == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 4000;
            main.startLifetime = maxLife;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.4f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        /// <summary>
        /// 骨の位置から灰を舞い上がらせる。count＝灰の粒の数（火の粉はその _emberRatio 分を足す）。
        /// rise＝上へ昇る速さ（m/秒）。雑魚は小さく速め、灯守・聖骸は多くゆっくり。
        /// </summary>
        public void Burst(Transform[] points, Vector3 fallback, int count, float rise = 1.1f, float spread = 0.22f)
        {
            if (_ash == null || count <= 0) return;
            int f = Time.frameCount;
            if (_frame != f) { _frame = f; _thisFrame = 0; }
            if (_thisFrame >= MaxPerFrame) return;
            count = Mathf.Min(count, MaxPerFrame - _thisFrame);
            _thisFrame += count;

            int n = points != null ? points.Length : 0;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Transform bone = n > 0 ? points[Random.Range(0, n)] : null;
                Vector3 c = bone != null ? bone.position : fallback + Vector3.up * Random.Range(0.2f, 1.6f);
                ep.position = c + Random.insideUnitSphere * spread;
                // 少し外へ崩れ落ちてから、上へ昇る（横へ広がりすぎない）。
                ep.velocity = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(rise * 0.5f, rise * 1.3f), Random.Range(-0.35f, 0.35f));
                ep.startLifetime = Random.Range(1.4f, 2.6f);
                ep.startSize = Random.Range(0.05f, 0.16f);
                ep.rotation = Random.Range(0f, 360f);
                ep.startColor = _ashColor * new Color(Random.Range(0.85f, 1.1f), Random.Range(0.85f, 1.1f), Random.Range(0.85f, 1.1f), 1f);
                _ash.Emit(ep, 1);
            }
            if (_ember == null) return;
            int embers = Mathf.Max(1, Mathf.RoundToInt(count * _emberRatio));
            for (int i = 0; i < embers; i++)
            {
                Transform bone = n > 0 ? points[Random.Range(0, n)] : null;
                Vector3 c = bone != null ? bone.position : fallback + Vector3.up * Random.Range(0.2f, 1.6f);
                ep.position = c + Random.insideUnitSphere * spread;
                ep.velocity = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(rise * 0.9f, rise * 1.8f), Random.Range(-0.25f, 0.25f));
                ep.startLifetime = Random.Range(0.7f, 1.4f);
                ep.startSize = Random.Range(0.025f, 0.06f);
                ep.startColor = _emberColor;
                _ember.Emit(ep, 1);
            }
        }
    }
}

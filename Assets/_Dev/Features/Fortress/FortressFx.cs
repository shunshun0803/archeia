using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章の小さな演出の発生源（火花・煙）。落雷の着弾・電線の火花・大砲の爆発・呼び針の放電が共用する。
    /// 粒の系は 2 つだけ（火花＝加算の細い筋、煙＝暗い半透明）を最初に作り、<see cref="Sparks"/> / <see cref="Smoke"/> で
    /// その場所から Emit するだけ＝呼ぶたびに GameObject を作らない（負荷が一定）。時間は実時間ではなくゲーム時間（ポーズで止まる）。
    /// </summary>
    public sealed class FortressFx : MonoBehaviour
    {
        ParticleSystem _sparks, _smoke;

        public void Init(Material sparkMaterial, Material smokeMaterial)
        {
            _sparks = Make("Sparks", sparkMaterial, 900, true);
            _smoke = Make("Smoke", smokeMaterial, 200, false);
        }

        ParticleSystem Make(string name, Material mat, int max, bool stretched)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.gravityModifier = stretched ? 0.6f : -0.05f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            // 寿命の終わりへ向けて透明にする。
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            if (stretched) { rend.renderMode = ParticleSystemRenderMode.Stretch; rend.velocityScale = 0.04f; rend.lengthScale = 2.2f; }
            ps.Play();
            return ps;
        }

        /// <summary>火花を count 個、pos から全方向（dir があればその向きの円錐）へ。</summary>
        public void Sparks(Vector3 pos, Color color, int count, float speed, float size, float life, Vector3? dir = null)
        {
            if (_sparks == null) return;
            var p = new ParticleSystem.EmitParams { position = pos, startColor = color, startSize = size, startLifetime = life };
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Random.onUnitSphere;
                if (dir.HasValue) d = (dir.Value.normalized + d * 0.55f).normalized;
                else d.y = Mathf.Abs(d.y) * 0.8f + 0.1f;
                p.velocity = d * speed * Random.Range(0.4f, 1f);
                _sparks.Emit(p, 1);
            }
        }

        /// <summary>煙を count 個、pos からふわっと上へ。</summary>
        public void Smoke(Vector3 pos, int count, float size, float life = 3f)
        {
            if (_smoke == null) return;
            var p = new ParticleSystem.EmitParams { position = pos, startColor = new Color(0.12f, 0.13f, 0.17f, 0.7f), startLifetime = life };
            for (int i = 0; i < count; i++)
            {
                p.startSize = size * Random.Range(0.6f, 1.3f);
                p.position = pos + Random.insideUnitSphere * size * 0.3f;
                p.velocity = new Vector3(Random.Range(-1f, 1f), Random.Range(1.2f, 3f), Random.Range(-1f, 1f));
                _smoke.Emit(p, 1);
            }
        }
    }
}

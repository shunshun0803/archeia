using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.LifeFlame
{
    /// <summary>
    /// 乱れの「足元の炎のまとい」（2026-12-06 命火の演出強化）。乱れが積もるほど、プレイヤーの足元から緋の炎と火の粉が強く立つ。
    ///
    /// 【なぜ足元か】HUD と画面の縁は目の端でしか見えない。戦っている最中に目が行くのは自分のキャラなので、
    ///   「今は乱れている＝命火が速く燃えている」をキャラにも出す（研究室の指摘「同じ絵が続く」への状態ごとの変化）。
    /// 【作り】純粋な C# クラスが粒の GameObject を 1 つ持ち、LifeFlamePresenter が毎フレーム位置と乱れの数を渡す。
    ///   粒はワールド空間で出す（走ると炎が後ろへ流れて尾を引く）。材質は種火と同じ Resources/BuildAura（炎の連番絵・加算）。
    /// 【控えめに】乱れ 1 では小さく（ずっと積もったままのことが多い）、3 で大きく。キャラの体を隠さないよう膝下に収める。
    /// </summary>
    public sealed class UnrestAura : IDisposable
    {
        /// <summary>【まといの炎の数】乱れ 1 つあたり、1 秒に出す炎の数（乱れ 3 で 42）。</summary>
        public const float FlamesPerUnrest = 14f;
        /// <summary>【まといの火の粉の数】乱れ 1 つあたり、1 秒に出す火の粉の数。</summary>
        public const float SparksPerUnrest = 8f;
        /// <summary>【まといの半径】足元の輪の半径（m）。体の幅より少し外。</summary>
        public const float Radius = 0.5f;

        /// <summary>乱れの数 → 1 秒に出す炎の数（0 なら出さない）。</summary>
        public static float FlameRate(int unrest) => Mathf.Max(0, unrest) * FlamesPerUnrest;

        readonly GameObject _root;
        readonly ParticleSystem _flames, _sparks;

        public UnrestAura()
        {
            _root = new GameObject("UnrestAura");
            var sheet = Resources.Load<Material>("BuildAura/FlameSheet");
            var add = Resources.Load<Material>("BuildAura/BuildAuraAdd");
            bool useSheet = sheet != null && sheet.mainTexture != null;
            _flames = Make("乱れの炎", useSheet ? sheet : add, 128);
            _sparks = Make("乱れの火の粉", add, 64);

            if (_flames != null)
            {
                var main = _flames.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
                // 炎の連番絵はもともと炎の色を持つので、色は白に近く（濃い赤を掛けると濁った紙切れに見えた 12-06）。少し緋へ寄せるだけ。
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.7f, 1f), new Color(1f, 0.6f, 0.5f, 1f));
                main.gravityModifier = -0.3f; // 炎は昇る
                if (useSheet)
                {
                    var ts = _flames.textureSheetAnimation;
                    ts.enabled = true;
                    ts.mode = ParticleSystemAnimationMode.Grid;
                    ts.numTilesX = 16; // 種火（EmberField）と同じ連番絵の割り方
                    ts.numTilesY = 5;
                    ts.animation = ParticleSystemAnimationType.WholeSheet;
                    ts.cycleCount = 1;
                    ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f)); // 一生で 1 周
                }
                // 小さく始まって膨らみ、消える前に細る。
                var size = _flames.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.2f)));
                FadeOut(_flames);
            }
            if (_sparks != null)
            {
                var main = _sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.3f, 0.08f));
                main.gravityModifier = -0.15f;
                var noise = _sparks.noise; // ふらふら揺れながら昇る
                noise.enabled = true;
                noise.strength = 0.8f;
                noise.frequency = 1.5f;
                FadeOut(_sparks);
            }
        }

        ParticleSystem Make(string label, Material material, int capacity)
        {
            if (material == null) return null;
            var go = new GameObject(label);
            go.transform.SetParent(_root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 走ると後ろへ流れる
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Radius;
            shape.radiusThickness = 0.3f; // 輪の外側寄りから
            shape.rotation = new Vector3(-90f, 0f, 0f); // 円を地面に寝かせ、上へ噴く
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void FadeOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.3f, 0.2f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        /// <summary>毎フレーム：足元へ付いていき、乱れの数で出す量を変える（倒れている間は出さない）。</summary>
        public void Tick(Vector3 feet, int unrest, bool hidden)
        {
            if (_root == null) return;
            _root.transform.position = feet + Vector3.up * 0.05f;
            int u = hidden ? 0 : unrest;
            if (_flames != null) { var e = _flames.emission; e.rateOverTime = FlameRate(u); }
            if (_sparks != null) { var e = _sparks.emission; e.rateOverTime = Mathf.Max(0, u) * SparksPerUnrest; }
        }

        public void Dispose()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }
    }
}

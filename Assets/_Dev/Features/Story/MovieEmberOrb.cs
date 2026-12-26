using UnityEngine;

namespace TinkerTinker.Story
{
    /// <summary>
    /// ムービーの「熾火」の光の玉（琥珀の芯＋尾を引く火の粉＋小さな灯り）。<see cref="OpeningMovie"/> が実行時に作る。
    ///
    /// 【動き】3 つだけ：
    ///   - Hold：決めた点（巫女の胸・少女の胸の骨）に付いていく（毎フレームその点の位置を聞く）。
    ///   - MoveTo：今の位置から目標の点へ、seconds 秒で弧を描いて移る（巫女 → 少女の胸。O6 → O7）。
    ///   - Rise：今の位置から真上へ、seconds 秒で height m 昇り、最後に薄れて消える（E5「胸の熾火が空へ還る」）。
    /// 【見た目】芯は 1 粒の大きな粒（ローカル空間で玉に付いてくる）、尾はワールド空間の小さな火の粉（動いた跡に残る）。
    ///   色は熾火の琥珀（AshFx の火の粉と同じ系統）。灯りは半径 3m の弱い点光源で、周りの顔や手をほのかに照らす。
    /// 【時間】実時間で動く（ムービーの間にスローが残っていても同じ速さ）。
    /// </summary>
    public sealed class MovieEmberOrb : MonoBehaviour
    {
        enum Mode { Hidden, Hold, Move, Rise }

        static readonly Color Amber = new Color(2.2f, 1.2f, 0.35f, 1f); // 強すぎると顔に寄せた時に白く飛んだ（12-12 撮影）

        ParticleSystem _core, _trail;
        Light _light;
        Mode _mode = Mode.Hidden;
        System.Func<Vector3> _target;
        Vector3 _start, _end;
        float _t, _seconds, _height;
        float _brightness;
        // 胸に灯っている間の弱さ（1＝そのまま）。胸は顔のすぐ近くなので、そのままの明るさだとブルームで顔が白く飛んだ（12-12 の通し録画）。
        float _dim = 1f, _dimTarget = 1f;
        const float ChestDim = 0.15f;

        /// <summary>material＝火の粉の粒のマテリアル（加算の粒。AshFx と同じ物を組み立てツールが渡す）。</summary>
        public static MovieEmberOrb Create(Transform parent, Material material)
        {
            var go = new GameObject("EmberOrb");
            go.transform.SetParent(parent, false);
            var orb = go.AddComponent<MovieEmberOrb>();
            orb.Build(material);
            go.SetActive(false);
            return orb;
        }

        void Build(Material material)
        {
            // 芯：大きめの 1 粒をずっと出し続ける（寿命 0.25 秒・毎秒 24 粒＝重なって 1 つの玉に見える）。
            _core = NewSystem("Core", material, ParticleSystemSimulationSpace.Local);
            var m = _core.main;
            m.startLifetime = 0.25f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.18f);
            m.startSpeed = 0f;
            m.startColor = Amber;
            var e = _core.emission;
            e.rateOverTime = 24f;
            var col = _core.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(new Color(1f, 0.85f, 0.6f));

            // 尾：動いた跡に残る小さな火の粉（ワールド空間）。少し上へ浮きながら 0.9 秒で消える。
            _trail = NewSystem("Trail", material, ParticleSystemSimulationSpace.World);
            m = _trail.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            m.gravityModifier = -0.05f;
            m.startColor = Amber;
            e = _trail.emission;
            e.rateOverTime = 26f;
            e.rateOverDistance = 18f; // 速く動くほど尾が濃くなる
            var shape = _trail.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;
            col = _trail.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white);

            var lgo = new GameObject("Light");
            lgo.transform.SetParent(transform, false);
            _light = lgo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.7f, 0.35f);
            _light.range = 3f;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
        }

        ParticleSystem NewSystem(string name, Material material, ParticleSystemSimulationSpace space)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = space;
            main.useUnscaledTime = true;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 200;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static Gradient Fade(Color tint)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>target の点に付いていく（無ければ今の位置に留まる）。初めて出る時は 0.6 秒で灯る。</summary>
        /// <param name="nearFace">顔の近く（少女の胸）に灯る時は true：光も玉も小さくして顔を飛ばさない。</param>
        public void Hold(System.Func<Vector3> target, bool nearFace = false)
        {
            _dimTarget = nearFace ? ChestDim : 1f;
            if (!gameObject.activeSelf) _dim = _dimTarget;
            _target = target;
            if (_target != null) transform.position = _target();
            Show();
            _mode = Mode.Hold;
        }

        /// <summary>今の位置から target の点へ seconds 秒で移り、着いたらそこに付いていく。</summary>
        public void MoveTo(System.Func<Vector3> target, float seconds, bool nearFace = false)
        {
            if (!gameObject.activeSelf) { Hold(target, nearFace); return; }
            _dimTarget = nearFace ? ChestDim : 1f;
            _target = target;
            _start = transform.position;
            _t = 0f;
            _seconds = Mathf.Max(0.1f, seconds);
            _mode = Mode.Move;
        }

        /// <summary>今の位置から真上へ seconds 秒で height m 昇り、最後の 3 割で薄れて消える。</summary>
        public void Rise(float height, float seconds)
        {
            if (!gameObject.activeSelf) Show();
            _dimTarget = 1f; // 胸を離れたら本来の明るさへ戻る
            _start = transform.position;
            _end = _start + Vector3.up * height;
            _height = height;
            _t = 0f;
            _seconds = Mathf.Max(0.1f, seconds);
            _mode = Mode.Rise;
        }

        public void Hide()
        {
            _mode = Mode.Hidden;
            _brightness = 0f;
            if (_core != null) _core.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_trail != null) _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
        }

        void Show()
        {
            if (gameObject.activeSelf) return;
            gameObject.SetActive(true);
            _brightness = 0f;
            _core.Play();
            _trail.Play();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float targetBright = 1f;
            switch (_mode)
            {
                case Mode.Hold:
                    if (_target != null) transform.position = _target();
                    break;
                case Mode.Move:
                {
                    _t += dt;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / _seconds));
                    Vector3 end = _target != null ? _target() : _start;
                    // 弧：中ほどで 0.6m 持ち上げる（まっすぐ滑らせると機械的に見える）。
                    transform.position = Vector3.Lerp(_start, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.6f);
                    if (_t >= _seconds) _mode = Mode.Hold;
                    break;
                }
                case Mode.Rise:
                {
                    _t += dt;
                    float u = Mathf.Clamp01(_t / _seconds);
                    // ゆっくり離れて、だんだん速く昇る（u²）。横に小さく揺らして火の粉らしく。
                    float k = u * u;
                    transform.position = Vector3.Lerp(_start, _end, k) + new Vector3(Mathf.Sin(_t * 1.7f) * 0.15f * u, 0f, Mathf.Cos(_t * 1.3f) * 0.15f * u);
                    targetBright = 1f - Mathf.Clamp01((u - 0.7f) / 0.3f);
                    if (u >= 1f) { Hide(); return; }
                    break;
                }
                default:
                    return;
            }
            _brightness = Mathf.MoveTowards(_brightness, targetBright, dt / 0.6f);
            // 弱まるのは 1.8 秒（胸へ移る 2.5 秒の間に、着く前に弱まり切る）、戻るのは 4 秒（胸を離れて十分遠ざかってから明るくなる）。
            _dim = Mathf.MoveTowards(_dim, _dimTarget, dt / (_dimTarget > _dim ? 4f : 1.8f));
            // 点光源は距離の 2 乗で強くなる。胸の玉は体から 15cm しかないので、弱さも 2 乗で掛けないと体ごと白く飛ぶ。
            _light.intensity = 1.1f * _brightness * _dim * _dim;
            var cm = _core.main;
            cm.startColor = new Color(Amber.r * _dim, Amber.g * _dim, Amber.b * _dim, 1f);
            cm.startSizeMultiplier = 0.18f * Mathf.Lerp(0.5f, 1f, _dim);
            var e = _core.emission;
            e.rateOverTime = 24f * _brightness;
            e = _trail.emission;
            e.rateOverTime = 26f * _brightness;
        }
    }
}

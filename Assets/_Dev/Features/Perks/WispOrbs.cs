using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 灯の精（Wisp）の見た目：金色の光の玉・短い尾・当たりの閃光・極みの光の輪（BuildVisualsPresenter が実行時に作る。シーンには置かない）。
    ///
    /// 【安く作る工夫】精 1 体ごとに GameObject・メッシュ・TrailRenderer を持たず、「玉」「尾」の 2 つの ParticleSystem（世界座標・主人公の子）に
    /// 毎フレーム、精の位置へ短命の粒を 1 つずつ Emit するだけ（12 体でも 1 フレーム 24 粒、プールは粒システムが持つ）。
    /// 玉は寿命 1〜2 フレーム＝毎フレーム置き直される光、尾は寿命 0.22 秒＝動いた跡が自然に細く消える。
    /// 位置と局面は <see cref="WispSwarm"/>（PerkModel.Wisps）を読むだけで、当たりや数の決まりは知らない。
    ///
    /// 【極み（灯の精 4 枚以上）】玉が 2 倍の大きさになり、背中に金の光の輪（halo）が出る（縦の輪が背中の後ろでゆっくり回る）。
    /// 当たりの爆ぜの輪は WispCue.Burst で出す。
    /// </summary>
    public sealed class WispOrbs : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.78f, 0.28f, 1f);
        static readonly Color Ember = new Color(1f, 0.5f, 0.12f, 1f);
        static readonly Color Bright = new Color(1.8f, 1.35f, 0.6f, 1f); // HDR（Bloom で光る）

        WispSwarm _swarm;
        Transform _body;
        CombatVfxConfig _vfx;
        ParticleSystem _core, _tail, _sparks, _halo;
        Material _add;
        bool _mastery;
        float _haloGrow;
        float _haloAngle;

        /// <summary>【確認用】いま描いている玉の大きさ（極みで 2 倍）。</summary>
        public float OrbSize { get; private set; }
        public bool HaloVisible => _haloGrow > 0.01f;

        public void Initialize(WispSwarm swarm, Transform body, CombatVfxConfig vfx)
        {
            _swarm = swarm; _body = body; _vfx = vfx;
            transform.SetParent(body, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            _add = Resources.Load<Material>("BuildAura/BuildAuraAdd");

            _core = NewSystem("WispCore", 64, 0.05f);
            _tail = NewSystem("WispTail", 480, 0.22f);
            _sparks = NewSystem("WispSparks", 160, 0.4f);
            _halo = NewSystem("WispHalo", 96, 0.08f);
        }

        public void SetMastery(bool on) => _mastery = on;

        void LateUpdate()
        {
            if (_swarm == null || _core == null) return;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f); // ヒットストップ中も玉と尾は止めない（実時間）
            float scale = WispScaleNow();
            OrbSize = 0.2f * scale;

            for (int i = 0; i < _swarm.Count; i++)
            {
                if (!_swarm.IsVisible(i)) continue;
                Vector3 p = _swarm.Position(i);
                float grow = Mathf.SmoothStep(0f, 1f, _swarm.Scale(i));
                bool flying = _swarm.PhaseOf(i) != WispPhase.Orbit;
                float size = OrbSize * grow * (flying ? 1.15f : 1f);
                // 核（白に近い金）とやわらかい外光（金）の 2 粒。
                Emit(_core, p, size * 0.8f, Bright, Mathf.Max(dt * 1.5f, 0.03f));
                Emit(_core, p, size * 1.9f, new Color(Gold.r, Gold.g, Gold.b, 0.35f), Mathf.Max(dt * 1.5f, 0.03f));
                // 尾：飛んでいる間は濃く、軌道では薄く。
                Emit(_tail, p, size * (flying ? 1.0f : 0.55f), flying ? Gold : new Color(Ember.r, Ember.g, Ember.b, 0.6f), flying ? 0.22f : 0.16f);
            }

            // 極みの光の輪：背中の後ろで縦に立つ金の輪（ゆっくり回る）。
            _haloGrow = Mathf.MoveTowards(_haloGrow, _mastery && _swarm.Count > 0 ? 1f : 0f, dt * 2f);
            if (_haloGrow > 0.01f) EmitHalo(dt);
        }

        float WispScaleNow() => _mastery ? 2f : 1f;

        void EmitHalo(float dt)
        {
            _haloAngle += dt * 0.7f;
            Vector3 back = -Vector3.ProjectOnPlane(_body.forward, Vector3.up).normalized;
            if (back.sqrMagnitude < 0.5f) back = -_body.forward;
            Vector3 center = _body.position + Vector3.up * 1.35f + back * 0.55f;
            Vector3 side = Vector3.Cross(Vector3.up, back).normalized;
            const int n = 28;
            const float radius = 0.62f;
            for (int k = 0; k < n; k++)
            {
                float a = _haloAngle + k * Mathf.PI * 2f / n;
                // 輪は背中の後ろの縦の面（side と up で張る）。
                Vector3 p = center + (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * radius * _haloGrow;
                Emit(_halo, p, 0.075f * _haloGrow, k % 4 == 0 ? Bright : Gold, Mathf.Max(dt * 1.5f, 0.03f));
            }
        }

        // ---------------------------------------------------------------- 一回きりの光（BuildVisualsPresenter が WispCue から呼ぶ）

        public void PlayCue(WispCue cue)
        {
            var goldHdr = new Color(2.4f, 1.9f, 0.7f, 1f);
            switch (cue.Kind)
            {
                case WispCueKind.Hit:
                    Burst(cue.Position, 10, 3.0f);
                    _vfx?.HitFlash?.PlayFlare(cue.Position, goldHdr, 1.6f, 0.18f);
                    break;
                case WispCueKind.Burst:
                    Ring(cue.Position, cue.Radius, 36);
                    Burst(cue.Position, 18, 4.8f);
                    _vfx?.HitFlash?.PlayFlare(cue.Position, goldHdr, 3.0f, 0.28f);
                    _vfx?.HitFlash?.PlayRing(cue.Position, goldHdr, Mathf.Clamp(cue.Radius * 1.5f, 4.0f, 6.5f), 0.32f);
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position - Vector3.up * 0.6f, 1.2f, 5.2f, 0.30f, goldHdr);
                    break;
                case WispCueKind.Absorb:
                    Burst(cue.Position, 28, 5.2f);
                    Ring(cue.Position, 1.8f, 32);
                    _vfx?.HitFlash?.PlayFlare(cue.Position, goldHdr, 2.8f, 0.26f);
                    _vfx?.HitFlash?.PlayRing(cue.Position, goldHdr, 3.6f, 0.30f);
                    break;
                case WispCueKind.Volley:
                    Ring(cue.Position + Vector3.up * 1.0f, 2.2f, 36);
                    _vfx?.HitFlash?.PlayRing(cue.Position + Vector3.up * 0.8f, goldHdr, 4.2f, 0.28f);
                    _vfx?.HitFlash?.PlayFlare(cue.Position + Vector3.up * 1.1f, goldHdr, 2.4f, 0.22f);
                    break;
            }
        }

        void Burst(Vector3 pos, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.6f + 0.1f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos, velocity = d.normalized * speed * Random.Range(0.4f, 1f),
                    startSize = Random.Range(0.06f, 0.12f), startColor = i % 3 == 0 ? Bright : Gold, startLifetime = Random.Range(0.25f, 0.45f),
                };
                _sparks.Emit(ep, 1);
            }
        }

        void Ring(Vector3 pos, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + dir * radius * 0.25f, velocity = dir * radius * 2.4f,
                    startSize = 0.08f, startColor = Gold, startLifetime = 0.3f,
                };
                _sparks.Emit(ep, 1);
            }
        }

        // ---------------------------------------------------------------- 粒システム

        static void Emit(ParticleSystem ps, Vector3 pos, float size, Color color, float life)
        {
            var ep = new ParticleSystem.EmitParams { position = pos, velocity = Vector3.zero, startSize = size, startColor = color, startLifetime = life };
            ps.Emit(ep, 1);
        }

        ParticleSystem NewSystem(string name, int max, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // AddComponent 直後は再生が始まっているので止めてから設定する
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life; main.startSpeed = 0f;
            main.useUnscaledTime = true; // ヒットストップ・ポーズ演出の間も光は動く
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = _add;
            ps.Play();
            return ps;
        }
    }
}

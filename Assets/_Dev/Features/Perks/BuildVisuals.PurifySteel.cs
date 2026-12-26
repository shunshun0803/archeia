using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// BuildVisuals のうち「祓い（Purify）」と「鋼（Steel）」の見た目（partial）。粒は使う時に初めて作る（持っていないビルドでは何も作らない）。
    ///
    /// 祓い：敵の頭の上に「印の輪」（赤い光点が 5 つの席に並び、付いた数だけ明るい）を毎フレーム出し、弾けると赤い粒が散って灰白（#8FDCE6）の閃光と輪になる。
    ///       極みの浄化の波は大きな灰白の輪、赤い力を剥がした敵には小さな灰白の火花。
    /// 鋼：ガードで受けると鈍い銀の火花に小さな琥珀の火花が混ざる。極みのパリィの衝撃波は銀の輪。不動の構えの間は足元に銀の輪が脈打ち、反撃は大きな輪と火花。
    /// 【安さ】印は 1 敵 1 フレーム 6 粒（上限 24 体＝約 150 粒/フレーム、寿命 0.09 秒）、閃光は 0.03 秒に 1 回まで。
    /// </summary>
    public sealed partial class BuildVisuals
    {
        static readonly Color PaleHdr = new Color(2.4f, 2.1f, 1.7f, 1f); // 12-12：灰白 → 灰白の光（名前は互換のため据え置き）       // 灰白（#8FDCE6 を明るく）
        static readonly Color MarkHdr = new Color(2.4f, 0.32f, 0.42f, 1f);      // 印の赤（#D44856 を明るく）
        static readonly Color SilverHdr = new Color(0.95f, 1.05f, 1.2f, 1f);    // 鈍銀
        static readonly Color AmberHdr = new Color(2.2f, 1.2f, 0.35f, 1f);      // 琥珀の火花

        ParticleSystem _pfMarks;     // 印の輪（毎フレーム Emit する短命の光点）
        ParticleSystem _pfWave;      // 広がる輪（浄化の波・衝撃波・構え）
        float _nextPurifyFlare, _nextSteelFlare;
        bool _stanceOn;
        float _stanceTimer;

        void EnsurePurifySteelSystems()
        {
            if (_pfMarks != null) return;
            _pfMarks = NewSystem("PurifyMarks", true, 400);
            var ms = _pfMarks.shape; ms.enabled = false;
            _pfMarks.GetComponent<ParticleSystemRenderer>().sharedMaterial = _addMat;
            var me = _pfMarks.emission; me.enabled = false;
            var mcol = _pfMarks.colorOverLifetime; mcol.enabled = true;
            var mg = new Gradient();
            mg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
            mcol.color = mg;

            // 広がる輪：円の縁から外へ（startSpeed を出す時に半径÷寿命にして、指定の半径まで広がる）。
            _pfWave = NewSystem("PfWave", true, 260);
            var wm = _pfWave.main;
            wm.startLifetime = 0.6f; wm.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
            var wsh = _pfWave.shape;
            wsh.shapeType = ParticleSystemShapeType.Circle; wsh.radius = 0.4f; wsh.radiusThickness = 0f; wsh.arc = 360f;
            var wcol = _pfWave.colorOverLifetime; wcol.enabled = true;
            var wg = new Gradient();
            wg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            wcol.color = wg;
            var wr = _pfWave.GetComponent<ParticleSystemRenderer>();
            wr.renderMode = ParticleSystemRenderMode.Stretch; wr.lengthScale = 2.2f; wr.velocityScale = 0.08f;
            wr.sharedMaterial = _addMat;
            var we = _pfWave.emission; we.enabled = false;
        }

        // ---------------------------------------------------------------- 祓い

        public void PlayPurify(PurifyCue cue)
        {
            EnsurePurifySteelSystems();
            switch (cue.Kind)
            {
                case PurifyCueKind.Mark: EmitMarkRing(cue.Position, cue.Marks); break;
                case PurifyCueKind.Burst:
                {
                    // 聖印起爆：蒼金の光の柱が天から突き刺さり、二重の衝撃輪と蒼金の破片が弾ける！
                    var holyCyan = new Color(1.2f, 2.8f, 3.0f, 1f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i / 10f * Mathf.PI * 2f;
                        EmitDot(_pfMarks, cue.Position + new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * 0.35f, new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)) * 4.2f, 0.45f, 0.30f, MarkHdr);
                    }
                    EmitShardsColored(cue.Position, 20, 6.2f, holyCyan);
                    EmitWaveRing(cue.Position - Vector3.up * 0.8f, 4.5f, 56, holyCyan);
                    if (Time.unscaledTime >= _nextPurifyFlare && _vfx != null && _vfx.HitFlash != null)
                    {
                        _nextPurifyFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(cue.Position, holyCyan, 4.4f, 0.34f);
                        _vfx.HitFlash.PlayRing(cue.Position - Vector3.up * 0.5f, holyCyan, 6.0f, 0.38f);
                        _vfx.HitFlash.PlayRing(cue.Position - Vector3.up * 0.3f, MarkHdr, 4.2f, 0.30f);
                        _vfx.HitFlash.FlashLight(cue.Position, new Color(0.55f, 0.95f, 1f), 10f, 0.28f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position - Vector3.up * 0.9f, 1.8f, 9.0f, 0.42f, holyCyan);
                    break;
                }
                case PurifyCueKind.Wave:
                    EmitWaveRing(cue.Position + Vector3.up * 0.15f, Mathf.Max(2f, cue.Radius), 90, PaleHdr);
                    if (_vfx != null && _vfx.HitFlash != null) _vfx.HitFlash.FlashLight(cue.Position + Vector3.up, new Color(0.55f, 0.88f, 0.92f), 8f, 0.35f);
                    break;
                case PurifyCueKind.Strip:
                    EmitShardsColored(cue.Position, 5, 1.8f, PaleHdr);
                    break;
            }
        }

        /// <summary>
        /// 聖印の輪：新仕様の 3 印に合わせて 3 つの大きな光玉を敵 HP バーの上へくっきり表示する。
        /// 付いた印は明るい蒼金＋紅のコントラストで大きく輝き、「あと何印で起爆するか」が一目で分かる。
        /// </summary>
        void EmitMarkRing(Vector3 center, int marks)
        {
            const int slots = PerkEffects.PurifyThreshold;
            float spin = Time.time * 2.2f;
            var brightCyan = new Color(1.4f, 3.0f, 3.2f, 1f);
            var dimSlot = new Color(0.45f, 0.7f, 0.8f, 0.45f);
            for (int slot = 0; slot < slots; slot++)
            {
                float a = spin + slot * (Mathf.PI * 2f / slots);
                bool filled = slot < marks;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.62f;
                EmitDot(_pfMarks, p, Vector3.zero, 0.11f, filled ? 0.44f : 0.16f, filled ? brightCyan : dimSlot);
                if (filled)
                    EmitDot(_pfMarks, p, Vector3.zero, 0.11f, 0.24f, MarkHdr);
            }
            // 中心の聖印コア（印が 2 つ以上＝リーチ時は特に大きく明るく光らせる）。
            float coreSize = marks >= 2 ? 0.58f : 0.36f;
            EmitDot(_pfMarks, center, Vector3.zero, 0.11f, coreSize, new Color(brightCyan.r, brightCyan.g, brightCyan.b, 0.45f + 0.25f * marks));
        }

        // ---------------------------------------------------------------- 鋼

        public void PlaySteel(SteelCue cue)
        {
            EnsurePurifySteelSystems();
            bool flare = Time.unscaledTime >= _nextSteelFlare && _vfx != null && _vfx.HitFlash != null;
            switch (cue.Kind)
            {
                case SteelCueKind.GuardSpark:
                    EmitShardsColored(cue.Position, 14, 5.8f, AmberHdr);
                    EmitShardsColored(cue.Position, 10, 4.8f, SilverHdr);
                    if (flare)
                    {
                        _nextSteelFlare = Time.unscaledTime + 0.04f;
                        _vfx.HitFlash.PlayFlare(cue.Position, AmberHdr, 2.8f, 0.22f);
                        _vfx.HitFlash.PlayRing(cue.Position, AmberHdr, 3.4f, 0.25f);
                    }
                    break;
                case SteelCueKind.Wave:
                    EmitWaveRing(cue.Position + Vector3.up * 0.15f, Mathf.Max(4f, cue.Radius), 120, AmberHdr);
                    EmitShardsColored(cue.Position + Vector3.up * 0.6f, 16, 6.5f, AmberHdr);
                    if (_vfx != null && _vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayRing(cue.Position + Vector3.up * 0.25f, AmberHdr, Mathf.Max(5.5f, cue.Radius * 1.4f), 0.38f);
                        _vfx.HitFlash.FlashLight(cue.Position + Vector3.up, new Color(1f, 0.85f, 0.45f), 10f, 0.35f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, 2.2f, 6.8f, 0.45f, AmberHdr);
                    break;
                case SteelCueKind.StanceBegin:
                    _stanceOn = true; _stanceTimer = 0f;
                    EmitWaveRing(cue.Position + Vector3.up * 0.1f, 3.2f, 64, AmberHdr);
                    _vfx?.HitFlash?.PlayRing(cue.Position + Vector3.up * 0.2f, AmberHdr, 4.2f, 0.36f);
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, 1.6f, 5.2f, 0.45f, AmberHdr);
                    break;
                case SteelCueKind.StanceEnd:
                    _stanceOn = false;
                    break;
                case SteelCueKind.Counter:
                    EmitWaveRing(cue.Position + Vector3.up * 0.15f, Mathf.Max(5.2f, cue.Radius * 1.8f), 160, AmberHdr);
                    EmitWaveRing(cue.Position + Vector3.up * 0.25f, Mathf.Max(4.0f, cue.Radius * 1.4f), 120, SilverHdr);
                    EmitShardsColored(cue.Position + Vector3.up * 1f, 26, 8.2f, AmberHdr);
                    EmitShardsColored(cue.Position + Vector3.up * 1f, 18, 6.5f, SilverHdr);
                    if (_vfx != null && _vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayRing(cue.Position + Vector3.up * 0.3f, AmberHdr, 9.5f, 0.46f);
                        _vfx.HitFlash.PlayFlare(cue.Position + Vector3.up * 1f, new Color(2.2f, 1.75f, 0.85f), 5.2f, 0.38f);
                        _vfx.HitFlash.FlashLight(cue.Position + Vector3.up, new Color(1f, 0.86f, 0.45f), 12f, 0.45f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, 3.0f, 9.0f, 0.58f, AmberHdr);
                    break;
                case SteelCueKind.Charge:
                    EmitWaveRing(cue.Position + Vector3.up * 0.1f, 3.8f, 75, AmberHdr);
                    EmitShardsColored(cue.Position + Vector3.up * 0.4f, 18, 5.8f, AmberHdr);
                    _vfx?.HitFlash?.PlayRing(cue.Position + Vector3.up * 0.3f, AmberHdr, 5.8f, 0.35f);
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, 1.8f, 5.8f, 0.4f, AmberHdr);
                    break;
                case SteelCueKind.Bash:
                    EmitShardsColored(cue.Position, 16, 5.6f, AmberHdr);
                    EmitShardsColored(cue.Position, 10, 4.4f, SilverHdr);
                    _vfx?.HitFlash?.PlayRing(cue.Position, AmberHdr, 4.2f, 0.28f);
                    _vfx?.HitFlash?.PlayFlare(cue.Position, AmberHdr, 2.6f, 0.22f);
                    break;
            }
        }

        /// <summary>毎フレーム（BuildVisuals.Update）：不動の構えの間、足元に銀の輪を 0.35 秒おきに脈打たせる。</summary>
        void TickPurifySteel(float dt)
        {
            if (!_stanceOn || _pfWave == null) return;
            _stanceTimer += dt;
            if (_stanceTimer < 0.35f) return;
            _stanceTimer = 0f;
            EmitWaveRing(_body.position + Vector3.up * 0.08f, 1.5f, 26, SilverHdr);
            EmitShardsColored(_body.position + Vector3.up * 1.0f, 2, 1.2f, AmberHdr);
        }

        // ---------------------------------------------------------------- 粒の出し方

        static void EmitDot(ParticleSystem ps, Vector3 position, Vector3 velocity, float life, float size, Color color)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { position = position, velocity = velocity, startLifetime = life, startSize = size, startColor = color };
            ps.Emit(p, 1);
        }

        /// <summary>広がる輪：center から radius まで 0.6 秒で広がる粒の環（count 個）。</summary>
        void EmitWaveRing(Vector3 center, float radius, int count, Color color)
        {
            if (_pfWave == null) return;
            var m = _pfWave.main;
            m.startSpeed = Mathf.Max(0.5f, (radius - 0.4f) / 0.6f);
            m.startColor = color;
            _pfWave.transform.position = center;
            _pfWave.Emit(count);
        }

        /// <summary>色を指定した火花（氷片の系を、重力あり・細長い粒として使う）。</summary>
        void EmitShardsColored(Vector3 position, int count, float speed, Color color)
        {
            if (_shards == null) return;
            var p = new ParticleSystem.EmitParams { position = position, startColor = color };
            for (int i = 0; i < count; i++)
            {
                var dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.8f + 0.25f;
                p.velocity = dir.normalized * speed * Random.Range(0.5f, 1f);
                _shards.Emit(p, 1);
            }
        }
    }
}

using System;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// SkillFxSequence を進捗に合わせて再生する小さな MonoBehaviour（CombatVfxConfig と同じオブジェクトに実行時に付く）。
    ///
    /// 【なぜ MonoBehaviour か】スキルのクリップ進捗は Animator から毎フレーム読む必要があり、Director は純粋 C#（Update を持たない）。
    /// 進捗の読み取りと「越えた手を出す」判定だけをここに分けた。
    ///
    /// 【進捗が取れない間】遷移中（進捗＝負）は待ち、取れた最初のフレームで「それまでに越えた手」をまとめて出す
    /// （PlayerPresenter.ResolveSkillStrikes と同じ考え方＝速い技で手を取りこぼさない）。
    /// 【時間】ヒットストップ中は進捗も止まるので演出も止まる（食い込んで見える）。パーティクルはゲーム時間。
    /// </summary>
    public sealed class SkillFxSequencePlayer : MonoBehaviour
    {
        CombatVfxConfig _config;
        SkillFxSequence _seq;
        Func<float> _progress;
        Func<Vector3> _position;
        Func<Vector3> _forward;
        float _last;
        float _end = 1.5f;
        float _size = 1f;
        bool _playing;
        Color? _buildTint;

        public bool IsPlaying => _playing;

        /// <param name="sizeMul">全体の大きさの倍率（高所からの急降下ほど大きく、など）。</param>
        public void Begin(CombatVfxConfig config, SkillFxSequence seq, Func<float> progress, Func<Vector3> position, Func<Vector3> forward, float sizeMul = 1f, Color? buildTint = null)
        {
            _size = sizeMul;
            _buildTint = buildTint;
            _end = seq != null && seq.Timebase == SkillFxTimebase.Seconds ? 8f : 1.5f; // 秒指定の台本は 8 秒で打ち切り
            _config = config; _seq = seq; _progress = progress; _position = position; _forward = forward;
            _last = -0.001f;
            _playing = seq != null && seq.Steps != null;
        }

        public void End() { _playing = false; }

        void Update()
        {
            if (!_playing) return;
            float nt = _progress();
            if (nt < 0f) return;
            foreach (var step in _seq.Steps)
            {
                if (step.Time > _last && step.Time <= nt) Fire(step);
            }
            _last = nt;
            if (nt > _end) _playing = false; // 安全弁（End が来なかった時）
        }

        void Fire(in SkillFxStep s)
        {
            Vector3 fwd = _forward(); fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            var face = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 basePos = s.Anchor == SkillFxAnchor.Blade && _config.WeaponTrail != null ? _config.WeaponTrail.TipWorld : _position();
            Vector3 pos = basePos + face * (s.Offset * _size);
            float scale = (s.Scale > 0f ? s.Scale : 1f) * _size;

            Color tint = _buildTint.HasValue ? BuildTint.Apply(s.Tint.a > 0f ? s.Tint : Color.white, _buildTint.Value, 1f) : s.Tint;
            switch (s.Kind)
            {
                case SkillFxStepKind.Prefab:
                    _config.PackFx?.SpawnCustom(s.Prefab, tint.a > 0f ? tint : Color.white, pos, face * Quaternion.Euler(s.Euler), scale);
                    break;
                case SkillFxStepKind.GroundDecal:
                    _config.GroundMarks?.Play(pos, scale, GroundMarkStyle.Skill, s.Amount);
                    break;
                case SkillFxStepKind.FlashLight:
                    _config.HitFlash?.FlashLight(pos, tint, scale, s.Amount > 0f ? s.Amount : 0.25f);
                    break;
                case SkillFxStepKind.Embers:
                    _config.ImpactLayers?.Embers(pos, Mathf.RoundToInt(s.Amount), tint, 0.3f * scale, scale);
                    break;
                case SkillFxStepKind.Smoke:
                    _config.ImpactLayers?.Smoke(pos, Mathf.RoundToInt(s.Amount), scale, tint);
                    break;
                case SkillFxStepKind.Pillar:
                    _config.SkillFx?.PlaySmallPillar(pos, scale, s.Height > 0f ? s.Height : 6f, s.Life > 0f ? s.Life : 0.5f, tint.a > 0f ? tint : new Color(0.3f, 1.0f, 2.0f, 1f));
                    break;
                case SkillFxStepKind.Distortion:
                    _config.ImpactLayers?.Distortion(pos, scale, s.Amount > 0f ? s.Amount : 0.5f);
                    break;
                case SkillFxStepKind.GroundRing:
                    _config.ImpactLayers?.GroundRing(pos, scale, tint, s.Amount > 0f ? s.Amount : scale * 3f);
                    break;
                case SkillFxStepKind.Sparks:
                    _config.ImpactLayers?.Sparks(pos, fwd + Vector3.up * 0.4f, Mathf.RoundToInt(s.Amount), tint, 6f * scale);
                    break;
            }
        }
    }
}

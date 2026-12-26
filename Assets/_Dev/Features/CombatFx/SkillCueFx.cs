using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// プレイヤーのスキルの一撃の画面演出レシピ（揺れ・フラッシュ・ブラー）。BossCueFx と同じ形。
    /// 当たった相手ごとの「打撃の衝撃（ヒットストップ）」は PlayerHitLanded 側で出るので、ここは一撃そのものの迫力だけ。
    /// </summary>
    public static class SkillCueFx
    {
        static readonly Color Cyan = new Color(0.6f, 1.6f, 2.2f);
        static readonly Color Gold = new Color(1.3f, 1.0f, 0.5f) /* 2.2,1.6,0.6 では全画面が金一色に潰れた（2026-11-15） */;

        public static bool TryBuild(in SkillCue cue, out ImpactProfile profile)
        {
            profile = default;
            profile.Center = new Vector2(0.5f, 0.5f);
            profile.Shake = cue.Shake;
            profile.ShakeDuration = 0.35f;
            switch (cue.Kind)
            {
                case SkillFxKind.Shockwave:
                    // 2026-11-15：全画面の青緑の靄と虹色のふちが強すぎたので弱めた（Flash 0.25→0.08、Chroma 0.3→0.1、ブラー 0.55→0.35）
                    profile.Duration = 0.35f;
                    profile.RadialBlur = 0.35f;
                    profile.Chroma = 0.1f;
                    profile.Flash = 0.08f;
                    profile.FlashColor = Cyan;
                    return true;

                case SkillFxKind.SlashWave:
                    profile.Duration = 0.35f;
                    profile.RadialBlur = 0.35f;
                    profile.Chroma = 0.5f;
                    profile.Flash = 0.12f;
                    profile.FlashColor = Cyan;
                    return true;

                case SkillFxKind.Pillar:
                    // 無双乱舞の発動：金の光で画面が白み、周りの色が抜ける＝「ここから無双」。
                    profile.Duration = 0.9f;
                    profile.RadialBlur = 0.6f;
                    profile.Chroma = 0.15f;
                    profile.Flash = 0.12f; // 0.55 では画面が金の白で潰れた（2026-11-15）
                    profile.FlashColor = cue.Ultimate ? Gold : Cyan;
                    profile.Vignette = 0.4f;
                    profile.Desaturate = 0.45f;
                    profile.ShakeDuration = 0.6f;
                    profile.ShakeRumble = true;
                    profile.Priority = 1;
                    return true;

                case SkillFxKind.Finale:
                    // 無双乱舞の締め：特大のフラッシュと一瞬のフリーズ（全員が吹き飛ぶ瞬間を見せる）。
                    profile.Duration = 1.0f;
                    profile.RadialBlur = 0.95f;
                    profile.Chroma = 0.7f;
                    profile.Flash = 0.18f; // 0.85→0.3（同上）
                    profile.FlashColor = cue.Ultimate ? Gold : Cyan;
                    profile.Vignette = 0.3f;
                    profile.Desaturate = 0.3f;
                    profile.HitStopDuration = 0.05f;
                    profile.HitStopScale = 0.25f;
                    profile.ShakeDuration = 0.7f;
                    profile.Priority = 1;
                    return true;

                case SkillFxKind.Spin:
                case SkillFxKind.SlashFan:
                    // 回転斬り・追い斬りは軽い揺れだけ（画面を毎回光らせると乱舞がうるさい）。
                    if (cue.Shake <= 0f) return false;
                    profile.Duration = 0.25f;
                    profile.RadialBlur = 0.2f;
                    return true;

                default:
                    return false;
            }
        }
    }
}

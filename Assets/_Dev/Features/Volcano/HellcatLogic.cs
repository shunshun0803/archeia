using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>第 6 章の最終ボス「永遠の鋳造者、アルケウス」（ヘルキャット）の 3 段階。</summary>
    public enum HellcatPhase
    {
        King = 1,      // 第 1 段階（〜65%）：古王の威容（重厚な爪・尾・突進）
        Meltdown = 2,  // 第 2 段階（65% 以下）：炉心暴走（灼熱の炎柱・連撃加速）
        FinalRite = 3, // 第 3 段階（30% 以下）：灰と熾火の終局（白熱・跳躍叩きつけ・最終猛攻）
    }

    /// <summary>HP の割合から 3 段階の移り変わりを追う純粋 C#。</summary>
    public sealed class HellcatPhaseTracker
    {
        public const float MeltdownThreshold = 0.65f;
        public const float FinalRiteThreshold = 0.30f;

        public HellcatPhase Phase { get; private set; } = HellcatPhase.King;

        /// <summary>HP 割合（0..1）を渡す。新しい段階へ入ったら true と入った段階を返す（飛び越しにも対応）。</summary>
        public bool Advance(float hpRatio, out HellcatPhase entered)
        {
            entered = Phase;
            if (Phase == HellcatPhase.King && hpRatio <= MeltdownThreshold)
            {
                Phase = hpRatio <= FinalRiteThreshold ? HellcatPhase.FinalRite : HellcatPhase.Meltdown;
                entered = Phase;
                return true;
            }
            if (Phase == HellcatPhase.Meltdown && hpRatio <= FinalRiteThreshold)
            {
                Phase = HellcatPhase.FinalRite;
                entered = Phase;
                return true;
            }
            return false;
        }

        public void Reset() => Phase = HellcatPhase.King;
    }

    /// <summary>第 3 段階（灰と熾火の終局）でボスの調整値へ重ねる最終決戦チューニング（純粋関数）。</summary>
    public static class HellcatPhase3Tuning
    {
        public static BossSettings Apply(BossSettings baseSettings)
        {
            var s = baseSettings;
            s.Phase2Speed = Mathf.Max(baseSettings.Phase2Speed, 1.42f);
            s.FollowUpChance = Mathf.Min(0.85f, baseSettings.FollowUpChance + 0.15f);
            s.MaxFollowUps = Mathf.Max(baseSettings.MaxFollowUps, 4);
            s.ObserveSeconds = new Vector2(0.10f, 0.30f);
            // 第 3 段階は大跳躍を解禁：高く跳び上がってプレイヤーの足元へ灼熱の叩きつけ＋炎柱の輪。
            s.LeapChance = 0.35f;
            s.LeapPhase = 1;
            s.LeapCooldown = 9f;
            s.LeapChain = 1;
            s.LeapAltitude = 14f;
            s.LeapRiseSeconds = 0.45f;
            s.LeapHangSeconds = 0.55f;
            s.LeapFallSeconds = 0.40f;
            s.LeapDamage = 26f;
            s.LeapBlastRadius = 6.5f;
            s.LeapRecoverySeconds = 1.1f;
            s.GeyserDamage = Mathf.Max(baseSettings.GeyserDamage, 18f);
            return s;
        }
    }
}

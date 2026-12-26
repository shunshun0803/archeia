using System.Collections.Generic;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 「今どの技を出すか」を決める純粋関数（EditMode テストで検証できる）。
    ///
    /// ルール：
    ///  1. 形態・距離・角度・クールダウンの条件を満たす技だけが候補。
    ///  2. 直前と同じ技は、他に候補があれば避ける（連発させない）。
    ///  3. 候補の中から重み付きランダムで 1 つ選ぶ。
    /// 候補が 1 つも無ければ -1（Model は「近づく」「向き直る」を選ぶ）。
    /// </summary>
    public static class BossAttackSelector
    {
        /// <param name="attacks">技一覧。</param>
        /// <param name="phase">今の形態（1 / 2）。</param>
        /// <param name="distance">ボス→プレイヤーの水平距離(m)。</param>
        /// <param name="absAngle">ボスの正面からプレイヤーまでの角度(度, 0..180)。</param>
        /// <param name="lastIndex">直前に出した技の番号（無ければ -1）。</param>
        /// <param name="cooldowns">技ごとの残りクールダウン(秒)。attacks と同じ長さ。</param>
        /// <param name="random01">0..1 の乱数（テストでは固定値を渡す）。</param>
        public static int Select(IReadOnlyList<BossAttackDefinition> attacks, int phase, float distance, float absAngle,
                                 int lastIndex, IReadOnlyList<float> cooldowns, double random01)
        {
            int picked = Pick(attacks, phase, distance, absAngle, lastIndex, cooldowns, random01, excludeLast: true);
            // 直前の技しか候補が無いなら、それを許す（何もしないよりはマシ）。
            return picked >= 0 ? picked : Pick(attacks, phase, distance, absAngle, lastIndex, cooldowns, random01, excludeLast: false);
        }

        /// <summary>この技が今の状況で出せるか。</summary>
        public static bool IsUsable(BossAttackDefinition a, int phase, float distance, float absAngle, float cooldown)
        {
            return a != null
                   && a.MinPhase <= phase
                   && distance >= a.Range.x && distance <= a.Range.y
                   && absAngle >= a.Angle.x && absAngle <= a.Angle.y
                   && cooldown <= 0f
                   && a.Weight > 0f;
        }

        static int Pick(IReadOnlyList<BossAttackDefinition> attacks, int phase, float distance, float absAngle,
                        int lastIndex, IReadOnlyList<float> cooldowns, double random01, bool excludeLast)
        {
            float total = 0f;
            for (int i = 0; i < attacks.Count; i++)
            {
                if (excludeLast && i == lastIndex) continue;
                if (IsUsable(attacks[i], phase, distance, absAngle, cooldowns[i])) total += attacks[i].Weight;
            }
            if (total <= 0f) return -1;

            // 重み付きランダム：0..total の点がどの技の区間に落ちるか。
            double point = random01 * total;
            float acc = 0f;
            int lastUsable = -1;
            for (int i = 0; i < attacks.Count; i++)
            {
                if (excludeLast && i == lastIndex) continue;
                if (!IsUsable(attacks[i], phase, distance, absAngle, cooldowns[i])) continue;
                acc += attacks[i].Weight;
                lastUsable = i;
                if (point < acc) return i;
            }
            return lastUsable; // 浮動小数の誤差で最後を超えたときの保険
        }
    }
}

using System;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// VFX Graph 系の戦闘エフェクト（スラッシュ軌跡・ヒットスパーク等）のチューニング値。
    /// <see cref="CombatVfxConfig"/> に [SerializeField] で持たせ、Inspector から調整する
    /// （CombatFxSettings / PlayerMoveSettings と同じ「ロジックと数値を分離」する流儀）。
    ///
    /// ヒットスパークは実際の当たり点に出すので位置の設定は無い。ここは棚上げ中の SlashTrail(三日月)の配置用。
    /// </summary>
    [Serializable]
    public struct CombatVfxSettings
    {
        [Header("スラッシュ軌跡（斬撃トレイル。攻撃の各段で“振りの弧”を出す）")]
        [Tooltip("スポーンアンカーから前方へずらす距離(m)。0 でアンカー位置＝振りの起点。弧の中心をどれだけ前に置くか")]
        public float SlashTrailForwardOffset;

        [Tooltip("スポーンアンカーから上へずらす高さ(m)。肩〜胸あたりに合わせ、弧の中心を振りの高さに置く")]
        public float SlashTrailHeight;

        [Tooltip("コンボ段(1→4)ごとの三日月の傾き(度)。forward(視線)軸まわりの roll。" +
                 "縦斬り=0 / 横なぎ=90 / 袈裟斜め=45 / 逆袈裟=135 など。要素数<段数なら最後の値を流用")]
        public float[] SlashTrailRollByStep;

        /// <summary>
        /// コンボ段(1..N)に対応する三日月の傾き(度)を返す。
        /// 配列が未設定（既存コンポーネントに後付けした等で null/空）なら既定セットにフォールバックするので、
        /// Inspector 未設定でも「縦→横→斜め→逆斜め」の多様性が出る。
        /// </summary>
        public readonly float SlashRollForStep(int step)
        {
            if (SlashTrailRollByStep == null || SlashTrailRollByStep.Length == 0)
            {
                switch (step)
                {
                    case 1: return 0f;    // 縦斬り
                    case 2: return 90f;   // 横なぎ
                    case 3: return 45f;   // 袈裟斜め
                    default: return 135f; // 逆袈裟／大振り
                }
            }
            int i = Mathf.Clamp(step - 1, 0, SlashTrailRollByStep.Length - 1);
            return SlashTrailRollByStep[i];
        }

        /// <summary>
        /// Inspector 未設定時の初期値。
        /// スラッシュ軌跡は「振りの起点」に近い肩〜胸の高さで、ほんの少し前に弧の中心を置く。
        /// </summary>
        public static CombatVfxSettings Default => new CombatVfxSettings
        {
            SlashTrailForwardOffset = 0.4f, // 弧の中心を少しだけ前へ（振り出しの手元より前に見せる）
            SlashTrailHeight = 1.2f,        // 肩〜胸の高さ（横薙ぎの弧の中心）

            // 段ごとの傾き：縦→横→斜め→逆斜め でコンボに多様性を出す。
            SlashTrailRollByStep = new[] { 0f, 90f, 45f, 135f },
        };
    }
}

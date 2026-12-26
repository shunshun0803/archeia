using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 自動ブリンクと特殊攻撃で、前方の敵を選ぶための純粋関数。
    /// なぜ分けるか：「どの敵を選ぶか」「どれだけ寄るか」は Unity の物理や View に依存せず決められる。
    /// 切り出すと EditMode テストで確かめられる（PlayerPresenter は結果を View に適用するだけ）。
    /// 入力は全て水平（XZ）の相対位置。Y は無視する。
    /// </summary>
    public static class AttackMagnet
    {
        /// <summary>振りかぶりの間に寄る秒数。クリップの出だし（当たり区間の前）に収まる長さ。</summary>
        public const float PullSeconds = 0.12f;

        /// <summary>
        /// 吸い付く相手を選ぶ。offsets はプレイヤーから各敵への相対位置（水平に潰して使う）。
        /// 点数 = 角度/最大角 + 距離/最大距離 が最小の相手の添字を返す（いなければ -1）。
        /// 角度を距離より同じ重みで見る理由：近いが真横の敵より、少し遠くても正面の敵を斬りたいため。
        /// </summary>
        public static int Pick(Vector3 forward, IReadOnlyList<Vector3> offsets, float range, float maxAngle)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f || offsets == null) return -1;
            forward.Normalize();
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < offsets.Count; i++)
            {
                Vector3 d = offsets[i]; d.y = 0f;
                float dist = d.magnitude;
                // 真上/真下（水平距離ほぼ 0）は向きが定まらないので候補にしない。
                if (dist < 1e-3f || dist > range) continue;
                float angle = Vector3.Angle(forward, d);
                if (angle > maxAngle) continue;
                float score = angle / maxAngle + dist / range;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

    }
}


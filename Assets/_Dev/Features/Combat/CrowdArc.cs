using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 範囲攻撃の形の判定（純粋関数）。無双の「一振りで前方の群れをまとめて斬る」用。
    ///
    /// 【なぜ刃の判定だけにしないか】刃のカプセルは剣の実寸（＋少し）なので、見た目の剣閃（大きく光る弧）より当たりが狭く、
    /// 囲まれていても 1〜2 体にしか当たらない＝爽快感が出ない。無双系は「振りの扇形の中は全部当たる」のが定番なので、
    /// 雑魚（ICrowdTarget）にだけ扇形の当たりを足す。ボスは刃の当たりのまま（手応えを残す）。
    /// </summary>
    public static class CrowdArc
    {
        /// <summary>
        /// target が origin から見て水平距離 radius 以内、かつ forward から左右 halfAngle 度以内か。
        /// halfAngle が 180 以上なら全周（回転斬り・スキルの爆発）。
        /// </summary>
        public static bool Contains(Vector3 origin, Vector3 forward, Vector3 target, float radius, float halfAngle)
        {
            Vector3 d = target - origin;
            d.y = 0f;
            if (d.sqrMagnitude > radius * radius) return false;
            if (halfAngle >= 180f || d.sqrMagnitude < 1e-4f) return true;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) return true;
            return Vector3.Angle(forward, d) <= halfAngle;
        }
    }
}

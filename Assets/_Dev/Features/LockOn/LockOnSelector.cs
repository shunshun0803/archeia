using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>ターゲット選択に必要な「今の状況」（プレイヤーとカメラの位置・向き）。</summary>
    public readonly struct LockOnContext
    {
        public readonly Vector3 PlayerPosition;
        public readonly Vector3 CameraPosition;
        public readonly Vector3 CameraForward;

        public LockOnContext(Vector3 playerPosition, Vector3 cameraPosition, Vector3 cameraForward)
        {
            PlayerPosition = playerPosition;
            CameraPosition = cameraPosition;
            CameraForward = cameraForward;
        }
    }

    /// <summary>
    /// 「どの敵にロックオンするか」を決める純粋関数群（Unity の物理やカメラには触らない）。
    /// EditMode テストで、敵の配置パターンごとに期待どおり選ばれるかを検証できる。
    ///
    /// 角度はすべて「水平面に投影して」測る。高低差（段差の上の敵など）で選ばれにくくならないようにするため。
    /// </summary>
    public static class LockOnSelector
    {
        /// <summary>距離をスコアにどれだけ効かせるか（角度 1 に対して）。小さいほど「画面の真ん中」優先。</summary>
        const float DistanceWeight = 0.5f;

        /// <summary>
        /// 最初にロックオンする対象を選ぶ。
        /// ・ロック可能で、プレイヤーから maxDistance 以内、カメラ正面から maxAngleDeg 以内の対象が候補。
        /// ・「カメラ正面からのずれ(角度)」と「距離」の合計スコアが最小のものを選ぶ
        ///   （プレイヤーが見ている方向の、近い敵）。候補が無ければ null。
        /// </summary>
        public static ILockOnTarget SelectBest(
            IReadOnlyList<ILockOnTarget> candidates, in LockOnContext ctx, float maxDistance, float maxAngleDeg)
        {
            Vector3 camForward = Flat(ctx.CameraForward);
            if (camForward.sqrMagnitude < 1e-6f) return null;

            ILockOnTarget best = null;
            float bestScore = float.MaxValue;

            foreach (var c in candidates)
            {
                if (c == null || !c.IsTargetable) continue;

                float distance = Vector3.Distance(ctx.PlayerPosition, c.Position);
                if (distance > maxDistance) continue;

                Vector3 toTarget = Flat(c.Position - ctx.CameraPosition);
                if (toTarget.sqrMagnitude < 1e-6f) continue;
                float angle = Vector3.Angle(camForward, toTarget);
                if (angle > maxAngleDeg) continue;

                // 角度も距離も「最大値に対する割合」にそろえてから足す（単位の違う量を比べるため）。
                // 精鋭やボスは LockOnPriority 分だけスコアを優遇し、群れの中でも狙いやすくする。
                float score = angle / Mathf.Max(1f, maxAngleDeg)
                              + DistanceWeight * distance / Mathf.Max(0.01f, maxDistance)
                              - Mathf.Max(0f, c.LockOnPriority);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>上下の角度差を、左右の角度差に対してどれだけ効かせるか（切り替えの並び順用）。</summary>
        const float VerticalWeight = 0.35f;

        /// <summary>
        /// 今の対象から見て、画面の右(direction=+1) / 左(-1) にいる一番近い対象を選ぶ（ターゲット切り替え）。
        /// 「カメラ→今の対象」を基準に、カメラ→候補 がどれだけ右/左に回っているか（符号付き角度）で判断する。
        /// その方向に誰もいなければ今の対象を返す（切り替えない）。
        ///
        /// 【上下】大きな敵の部位（頭と胸、胸と脚）は左右がほぼ同じで上下だけ違う。そこで
        /// 「左右の角度 ＋ 0.35×上下の角度（上が＋）」を並び順にし、右＝右か上、左＝左か下 へ進む。
        /// 同じ高さの敵同士なら上下の差は 0 なので、今までどおり純粋に左右で選ばれる。
        /// </summary>
        public static ILockOnTarget SelectNeighbor(
            ILockOnTarget current, IReadOnlyList<ILockOnTarget> candidates, in LockOnContext ctx,
            int direction, float maxDistance)
        {
            if (current == null || direction == 0) return current;

            Vector3 reference = Flat(current.Position - ctx.CameraPosition);
            if (reference.sqrMagnitude < 1e-6f) return current;

            ILockOnTarget best = current;
            float bestAngle = float.MaxValue;

            foreach (var c in candidates)
            {
                if (c == null || c == current || !c.IsTargetable) continue;
                if (Vector3.Distance(ctx.PlayerPosition, c.Position) > maxDistance) continue;

                Vector3 toCandidate = Flat(c.Position - ctx.CameraPosition);
                if (toCandidate.sqrMagnitude < 1e-6f) continue;

                // 上から見て時計回り(+)＝画面の右。上下は「見上げる角度」の差（上が＋）。
                float yaw = Vector3.SignedAngle(reference, toCandidate, Vector3.up);
                float pitch = Elevation(c.Position - ctx.CameraPosition) - Elevation(current.Position - ctx.CameraPosition);
                float signed = yaw + VerticalWeight * pitch;
                if (Mathf.Abs(signed) < 0.5f || Mathf.Sign(signed) != Mathf.Sign(direction)) continue;

                // その向きで「一番すぐ隣」＝角度の小さいもの。
                if (Mathf.Abs(signed) < bestAngle)
                {
                    bestAngle = Mathf.Abs(signed);
                    best = c;
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>水平面からの仰角(度)。上を見上げるほど＋。</summary>
        static float Elevation(Vector3 v)
        {
            float flat = new Vector2(v.x, v.z).magnitude;
            return Mathf.Atan2(v.y, Mathf.Max(1e-5f, flat)) * Mathf.Rad2Deg;
        }
    }
}

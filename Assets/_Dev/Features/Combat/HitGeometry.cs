using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 被弾の「向き」に関する純粋計算（プレイヤーと敵の両方で使う）。Unity の物理には触らないので EditMode テストできる。
    /// </summary>
    public static class HitGeometry
    {
        /// <summary>左から殴られた（Hit_L を再生する）。Animator の HitDir と一致させる。</summary>
        public const int FromLeft = 1;

        /// <summary>右から殴られた（Hit_R を再生する）。</summary>
        public const int FromRight = 2;

        /// <summary>
        /// 攻撃者が受け手の「左右どちら側」にいるかを返す（Hit_L / Hit_R の選択）。
        /// 受け手の右ベクトル（up × forward、Unity は左手系なのでこの順で右）と、受け手→攻撃者 の内積の符号で決める。
        /// 真正面・真後ろ（内積≒0）は右扱い。
        /// </summary>
        public static int ResolveSide(Vector3 receiverPosition, Vector3 receiverForward, Vector3 attackerPosition)
        {
            Vector3 fwd = Flat(receiverForward);
            fwd = fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 toAttacker = Flat(attackerPosition - receiverPosition);
            return Vector3.Dot(toAttacker, right) < 0f ? FromLeft : FromRight;
        }

        /// <summary>
        /// 攻撃者が受け手の正面から halfAngleDeg 以内にいるか（盾で受けられる向きか）。水平面で判定する。
        /// 例: halfAngleDeg=70 なら正面 140° の扇に入っていればガード成功。
        /// </summary>
        public static bool IsInFront(Vector3 receiverPosition, Vector3 receiverForward, Vector3 attackerPosition, float halfAngleDeg)
        {
            Vector3 fwd = Flat(receiverForward);
            Vector3 toAttacker = Flat(attackerPosition - receiverPosition);
            // 重なっている（距離ほぼ 0）場合は向きが決まらないので「正面」とみなす（ガードを優先して理不尽な被弾を避ける）。
            if (fwd.sqrMagnitude < 1e-6f || toAttacker.sqrMagnitude < 1e-6f) return true;
            return Vector3.Angle(fwd, toAttacker) <= halfAngleDeg;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

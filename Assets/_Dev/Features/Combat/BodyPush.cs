using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 大きな敵の「体」とプレイヤーの押し合いを計算する純粋関数（EditMode テストできる）。
    ///
    /// 【なぜ物理の Collider ではなく計算で押すか】
    /// ボスは transform をスクリプトで動かしている（ルートモーション無しのアニメ）ので、ボスがプレイヤーへ
    /// 近づくと CharacterController は押し返されず、体にめり込んだまま重なってしまう。
    /// そこで「ボスの胴体＝水平方向のカプセル」とみなし、プレイヤーが中に入っていたら外へ押し出す量を毎フレーム求め、
    /// プレイヤーの CharacterController.Move で動かす（地形との衝突はそのまま効く）。
    /// ボスが歩いて来てもプレイヤーが走り込んでも、同じ計算で押し出されるので両方向の押し合いが成立する。
    /// </summary>
    public static class BodyPush
    {
        /// <summary>
        /// 胴体カプセル（端点 a・b、半径 bodyRadius）に、半径 pointRadius の円柱（プレイヤー）がめり込んでいたら、
        /// 外へ出すための水平方向の移動量を返す。重なっていなければ zero。高さは見ない（水平面の計算）。
        /// </summary>
        public static Vector3 Resolve(Vector3 a, Vector3 b, float bodyRadius, Vector3 point, float pointRadius)
        {
            Vector2 a2 = new Vector2(a.x, a.z);
            Vector2 b2 = new Vector2(b.x, b.z);
            Vector2 p2 = new Vector2(point.x, point.z);

            // 線分 a-b 上で、点に一番近い点を求める（t を 0..1 に丸める）。
            Vector2 ab = b2 - a2;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / ab.sqrMagnitude) : 0f;
            Vector2 closest = a2 + ab * t;

            Vector2 away = p2 - closest;
            float distance = away.magnitude;
            float minDistance = bodyRadius + pointRadius;
            if (distance >= minDistance) return Vector3.zero;

            // 真上に重なって向きが決まらないときは、胴体の軸に直角な方向へ逃がす（左右どちらかに押し出す）。
            Vector2 dir = distance > 1e-4f ? away / distance : (ab.sqrMagnitude > 1e-6f ? new Vector2(-ab.y, ab.x).normalized : Vector2.right);
            Vector2 push = dir * (minDistance - distance);
            return new Vector3(push.x, 0f, push.y);
        }
    }
}

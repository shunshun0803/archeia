using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 水面を伝って広がる電撃の輪（カニの第 2 形態。純粋 C#・テスト `CrabTests`）。
    ///
    /// 【決まり】地面を叩いた所から一定の速さで広がる輪の「線」に、地面に立っているプレイヤーが重なったら 1 回だけ当たる。
    ///  跳んでいれば当たらない（ジャンプで飛び越す）・回避の無敵でもすり抜けられる（プレイヤー側の判定）。
    ///  輪の内側へ入り込んでしまえばもう当たらない（輪は外へ広がるだけ）＝カニの懐に飛び込むのも正解。
    /// </summary>
    public sealed class ElectricRing
    {
        public Vector3 Center { get; }
        public float Radius { get; private set; }
        public float MaxRadius { get; }
        public float Speed { get; }
        public float Width { get; }
        public bool HasHit { get; private set; }
        public bool Finished => Radius >= MaxRadius;

        public ElectricRing(Vector3 center, float speed, float maxRadius, float width)
        {
            Center = center;
            Speed = Mathf.Max(0.1f, speed);
            MaxRadius = Mathf.Max(0.1f, maxRadius);
            Width = Mathf.Max(0.1f, width);
        }

        public void Tick(float deltaTime) => Radius = Mathf.Min(MaxRadius, Radius + Speed * deltaTime);

        /// <summary>
        /// 位置 position（水平距離で見る）が今の輪の線の上か。grounded=false（跳んでいる）なら当たらない。
        /// 当たったら true を返し、この輪ではもう当たらない。
        /// </summary>
        public bool TryHit(Vector3 position, bool grounded)
        {
            if (HasHit || !grounded) return false;
            Vector3 d = position - Center;
            d.y = 0f;
            if (Mathf.Abs(d.magnitude - Radius) > Width * 0.5f) return false;
            HasHit = true;
            return true;
        }

        /// <summary>
        /// 殻で受ける時の HP ダメージの倍率（純粋関数）。攻撃した相手がボスの正面から halfAngle 度以内なら scale、それ以外は 1。
        /// halfAngle が 0 以下（殻なし）なら 1。
        /// </summary>
        public static float ShellScale(Vector3 bossForward, Vector3 toAttacker, float halfAngle, float scale)
        {
            if (halfAngle <= 0f) return 1f;
            bossForward.y = 0f;
            toAttacker.y = 0f;
            if (bossForward.sqrMagnitude < 1e-6f || toAttacker.sqrMagnitude < 1e-6f) return 1f;
            return Vector3.Angle(bossForward, toAttacker) <= halfAngle ? Mathf.Clamp01(scale) : 1f;
        }
    }
}

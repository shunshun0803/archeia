using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 剣の物理判定（View）が拾った「当たりかもしれない相手」1 件。
    /// View は物理で重なりを見つけるだけで、当てるかどうか（多段防止・ダメージ）は Presenter が決める。
    /// Hurtbox(MonoBehaviour) ではなく <see cref="IHittable"/> を渡すので、Presenter は Unity 部品に触れずに済む。
    /// </summary>
    public readonly struct BladeHitCandidate
    {
        /// <summary>被弾を受け取る相手（Hurtbox.Owner）。</summary>
        public readonly IHittable Target;

        /// <summary>おおよその接触点（ワールド）。Collider.ClosestPoint で刃に最も近い表面点を取る。</summary>
        public readonly Vector3 Point;

        /// <summary>当たった部位（Hurtbox）のダメージ倍率。弱点なら 1 より大きい。</summary>
        public readonly float DamageMultiplier;

        /// <summary>当たった部位（頭・脚など。ボスの被弾の反応に使う）。</summary>
        public readonly HurtboxPart Part;

        /// <summary>壊せる部位の鍵（尾・発射台・大爪。壊せなければ null）。</summary>
        public readonly string BreakKey;

        public BladeHitCandidate(IHittable target, Vector3 point, float damageMultiplier = 1f, HurtboxPart part = HurtboxPart.Body,
                                 string breakKey = null)
        {
            Target = target;
            Point = point;
            DamageMultiplier = damageMultiplier;
            Part = part;
            BreakKey = breakKey;
        }
    }
}

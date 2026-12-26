using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 球状の範囲攻撃（爆発・衝撃波）の判定。ボスのエネルギー弾の爆発や着地の衝撃波が使う。
    ///
    /// 【CapsuleSweeper との違い】あちらは「動く部位」を前フレームから補間して判定するが、爆発は
    /// 「その瞬間・その場所」の 1 回きりなので、OverlapSphere を 1 回呼ぶだけでよい。
    ///
    /// 【1 回の爆発で同じ相手に 1 回】プレイヤーは Hurtbox を 1 つしか持たないが、複数の部位を持つ相手
    /// （他の敵）を巻き込んでも二重に当てないよう、Owner 単位で重複を除く。
    /// </summary>
    public static class AreaBlast
    {
        // 結果バッファ（毎回 new しない＝GC 回避）。メインスレッドからしか呼ばないので static で共有してよい。
        static readonly Collider[] Overlap = new Collider[32];

        /// <summary>
        /// center を中心とした半径 radius の球に入っている相手を results に追加する（クリアはしない）。
        /// ignoreRoot の子孫の Hurtbox（撃った本人）は除く。
        /// </summary>
        public static void Query(Vector3 center, float radius, LayerMask mask, Transform ignoreRoot, List<BladeHitCandidate> results)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Overlap, mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider col = Overlap[i];
                if (!col.TryGetComponent(out Hurtbox hurtbox) || hurtbox.Owner == null) continue;
                if (ignoreRoot != null && hurtbox.transform.IsChildOf(ignoreRoot)) continue;

                bool duplicate = false;
                foreach (var r in results)
                {
                    if (ReferenceEquals(r.Target, hurtbox.Owner)) { duplicate = true; break; }
                }
                if (duplicate) continue;

                // 部位倍率は掛けない（爆風は「体のどこに当たったか」を区別しない）→ 1 固定。
                results.Add(new BladeHitCandidate(hurtbox.Owner, col.ClosestPoint(center), 1f));
            }
        }
    }
}

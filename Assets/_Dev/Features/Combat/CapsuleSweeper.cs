using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 動く「カプセル状の攻撃判定」を、前フレームの位置から今の位置まで補間しながら重なり検出する部品。
    /// プレイヤーの剣（PlayerView）と、敵の爪・尻尾・頭突き（AttackHitbox）の両方が使う。
    ///
    /// 【なぜ補間するか】剣先や尻尾の先は 1 フレームに数十 cm〜数 m 動く。今の位置だけで判定すると、
    /// 前フレームは手前・今フレームは奥、と相手の体をすり抜けてしまう。そこで前フレーム位置→今の位置を
    /// 移動量に応じて何分割かして、途中の位置でも判定する（連続衝突判定の簡易版）。
    ///
    /// 【毎フレーム呼ぶこと】当たり区間の外（active=false）でも Sweep を呼んで位置を記録し続ける。
    /// そうしないと区間が開いた最初のフレームで、ずっと前の古い位置との間を補間してしまい、
    /// 振っていない場所まで判定が伸びる。
    ///
    /// MonoBehaviour ではない（位置の記録と検索だけを持つ）ので、1 つの View が複数持つこともできる。
    /// </summary>
    public sealed class CapsuleSweeper
    {
        // 1 フレームの補間分割数の上限。極端に速い動きでも判定回数が暴れないようにする保険。
        const int MaxSweepSteps = 8;

        // OverlapCapsuleNonAlloc の結果バッファ（毎フレーム new しない＝GC 回避）。
        readonly Collider[] _overlap = new Collider[16];

        Vector3 _prevA;
        Vector3 _prevB;
        bool _hasPrev;

        /// <summary>
        /// カプセル（端点 a・b、半径 radius）を前フレーム位置から今の位置まで補間して判定し、
        /// 当たりかもしれない相手（Hurtbox の受け取り先）を results に追加する（クリアはしない＝複数の判定を 1 つのリストに集められる）。
        /// </summary>
        /// <param name="a">カプセルの端点 1（今フレーム、ワールド）。</param>
        /// <param name="b">カプセルの端点 2（今フレーム）。球にしたいなら a と同じ点を渡す。</param>
        /// <param name="radius">半径(m)。</param>
        /// <param name="active">当たり区間中か。false なら位置の記録だけして検索しない。</param>
        /// <param name="mask">検索するレイヤー（Hurtbox）。</param>
        /// <param name="ignoreRoot">この Transform の子孫の Hurtbox は無視する（自分自身に当たらないように）。</param>
        /// <param name="stepDistance">何 m 動くごとに 1 回判定するか。小さいほど取りこぼしにくいが重い。</param>
        /// <param name="results">検出結果の追加先。</param>
        public void Sweep(Vector3 a, Vector3 b, float radius, bool active, LayerMask mask, Transform ignoreRoot,
                          float stepDistance, List<BladeHitCandidate> results)
        {
            if (active)
            {
                Vector3 fromA = _hasPrev ? _prevA : a;
                Vector3 fromB = _hasPrev ? _prevB : b;

                // 分割数は「端点がどれだけ動いたか」で決める（速い動きほど細かく）。
                float travel = Mathf.Max(Vector3.Distance(fromA, a), Vector3.Distance(fromB, b));
                int steps = Mathf.Clamp(Mathf.CeilToInt(travel / Mathf.Max(0.01f, stepDistance)), 1, MaxSweepSteps);

                // i=1 から：t=0（前フレーム位置）は前フレームの判定で既に調べている。
                for (int i = 1; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    Vector3 pa = Vector3.Lerp(fromA, a, t);
                    Vector3 pb = Vector3.Lerp(fromB, b, t);

                    // Trigger の Collider も拾う（Hurtbox は Is Trigger=ON 推奨のため）。
                    int count = Physics.OverlapCapsuleNonAlloc(pa, pb, radius, _overlap, mask, QueryTriggerInteraction.Collide);
                    for (int c = 0; c < count; c++)
                    {
                        Collider col = _overlap[c];
                        if (!col.TryGetComponent(out Hurtbox hurtbox) || hurtbox.Owner == null) continue;
                        if (ignoreRoot != null && hurtbox.transform.IsChildOf(ignoreRoot)) continue;

                        // 接触点 ≒ カプセル中心に最も近い Collider 表面の点（欠片や画面ブラーの中心に使う）。
                        // 非 Convex の MeshCollider では ClosestPoint が使えないので、Hurtbox は Capsule/Box/Sphere 推奨。
                        Vector3 point = col.ClosestPoint((pa + pb) * 0.5f);
                        results.Add(new BladeHitCandidate(hurtbox.Owner, point, hurtbox.DamageMultiplier, hurtbox.Part, hurtbox.BreakKey));
                    }
                }
            }

            _prevA = a;
            _prevB = b;
            _hasPrev = true;
        }

        /// <summary>記録している前フレーム位置を捨てる（ワープ直後などに、古い位置と補間しないように）。</summary>
        public void ResetHistory() => _hasPrev = false;
    }
}

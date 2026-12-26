using System.Collections.Generic;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 「同じ一振りで同じ相手に当たるのは 1 回だけ」を保証する記録係（純粋 C#）。
    ///
    /// 【なぜ必要か】剣の判定は当たり区間の間、毎フレーム行う。何もしないと、剣が敵の体を
    /// 通過する数フレームの間ずっと当たり続け、1 回の振りで何重にもダメージが入ってしまう。
    ///
    /// 【一振りの区別】攻撃側の Model が「振りごとに増える番号(SwingId)」を出す。番号ごとに当てた相手を覚える。
    ///
    /// 【直近のいくつかの一振りを並行して覚える】以前は「今の番号」を 1 つだけ覚え、番号が変わったら記録を捨てていた。
    /// ところが通常コンボ 4 段目は剣（SwingId）と蹴り（SwingId＋100 万）を同じフレームに別々に判定するので、
    /// 剣→蹴り→剣…と番号が交互に来るたびに記録が消え、**同じ一振りが毎フレーム当たり続けた**
    /// （刃の届く距離を伸ばして剣と蹴りが同時にボスへ届くようになり、ボスが一瞬で倒れた）。
    /// そこで最近の番号をいくつか（<see cref="Capacity"/>）並行して覚え、古いものから捨てる。
    /// Unity 非依存なので EditMode テストで検証できる。
    /// </summary>
    public sealed class HitRegistry
    {
        /// <summary>同時に覚えておく一振りの数（剣・蹴り・スキルの一撃が重なっても足りる数）。</summary>
        public const int Capacity = 8;

        // 最近の一振り（古い順）。番号ごとに、当てた相手（参照の同一性で判定＝同じ敵の複数 Hurtbox は同じ Owner）。
        readonly List<(int id, HashSet<IHittable> hit)> _recent = new();
        readonly Stack<HashSet<IHittable>> _pool = new();

        /// <summary>
        /// この振り(swingId)で target に当ててよければ記録して true。この振りで既に当てていれば false。
        /// </summary>
        public bool TryRegister(int swingId, IHittable target) => target != null && SetFor(swingId).Add(target);

        HashSet<IHittable> SetFor(int swingId)
        {
            for (int i = _recent.Count - 1; i >= 0; i--)
            {
                if (_recent[i].id == swingId) return _recent[i].hit;
            }
            // 新しい一振り。いっぱいなら一番古いものを捨てて使い回す。
            if (_recent.Count >= Capacity)
            {
                var oldest = _recent[0].hit;
                oldest.Clear();
                _pool.Push(oldest);
                _recent.RemoveAt(0);
            }
            var set = _pool.Count > 0 ? _pool.Pop() : new HashSet<IHittable>();
            _recent.Add((swingId, set));
            return set;
        }
    }
}

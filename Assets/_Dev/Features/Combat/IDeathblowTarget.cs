namespace TinkerTinker.Combat
{
    /// <summary>
    /// 致命の一撃（ダークソウルの「倒れた相手へのとどめ」）を受けられる相手。ボス・武将の Presenter が実装する。
    ///
    /// 【流れ】プレイヤーがダウン中の相手の近くで攻撃を押す → <see cref="CanDeathblow"/> を確かめて <see cref="BeginDeathblow"/>
    /// （とどめのモーションの間に起き上がってしまわないよう、ダウンを延ばしてもらう）→ 突き下ろした瞬間に
    /// <see cref="IHittable.ReceiveHit"/>（<see cref="HitInfo.Deathblow"/> が true）でダメージ。
    /// 見つけ方は他の攻撃と同じく Hurtbox の Owner から（全体検索はしない）。
    /// </summary>
    public interface IDeathblowTarget : IHittable
    {
        /// <summary>今とどめを刺せるか（ダウン中で、このダウンでまだ受けていない）。</summary>
        bool CanDeathblow { get; }

        /// <summary>とどめのモーションが始まった：seconds 秒は起き上がらずに待つ。</summary>
        void BeginDeathblow(float seconds);
    }
}

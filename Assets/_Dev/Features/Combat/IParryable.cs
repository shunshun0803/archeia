namespace TinkerTinker.Combat
{
    /// <summary>
    /// 攻撃を弾かれる（パリィされる）相手。敵の Presenter などが実装し、近接攻撃の <see cref="HitInfo.Attacker"/> に自分を入れる。
    /// プレイヤーがパリィに成功すると、攻撃を受けた側（プレイヤー）がこれを呼んで攻撃者を崩す。
    ///
    /// 【弾ける攻撃・弾けない攻撃】Attacker が null の攻撃（エネルギー弾・ブレス・着地の衝撃波など）は弾けない（ガードはできる）。
    /// 剣や爪のような近接攻撃だけ Attacker を入れる。
    /// </summary>
    public interface IParryable
    {
        /// <summary>攻撃を弾かれた（崩れる）。hit は弾かれた攻撃。</summary>
        void OnParried(in HitInfo hit);
    }
}

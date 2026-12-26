namespace TinkerTinker.Combat
{
    /// <summary>
    /// 「攻撃を受けられるもの」の抽象。敵の Presenter などが実装する。
    ///
    /// 【なぜ View ではなく Presenter が実装するか】
    /// 「当たったことにするか（死亡中・無敵中なら弾く）」はゲームロジック＝Model の判断。
    /// Hurtbox(MonoBehaviour) → IHittable(Presenter) → Model と一直線に同期で流すと、
    /// 戻り値で「受理されたか」を攻撃側へ即返せる（受理された時だけヒット演出を出せる）。
    /// Observable で流すと戻り値が取れないため、ここは素直なメソッド呼び出しにしている。
    /// </summary>
    public interface IHittable
    {
        /// <summary>
        /// 攻撃を受ける。受理した（ダメージが通った）なら true、死亡中・無敵中などで弾いたなら false。
        /// 攻撃側は true の時だけヒットストップや欠片を出す。
        /// </summary>
        bool ReceiveHit(in HitInfo hit);
    }

    /// <summary>
    /// 雑魚（範囲攻撃の対象）。剣の刃そのものだけでなく、振りの扇形（薙ぎ払い）やスキルの爆発でもまとめて斬られる。
    /// ボスには付けない（範囲で削れるとボス戦の手応えが無くなるため、ボスは刃が当たった時だけ）。
    /// </summary>
    public interface ICrowdTarget : IHittable { }

    /// <summary>
    /// 斬って壊せるフィールド小道具（壺・木箱・灯片の結晶塊など）のマーカー。
    /// ICrowdTarget を継承するため通常斬り・範囲薙ぎ払い・スキルすべてで壊せるが、
    /// 敵ではないため「周囲の敵チェック（パーク自動開閉など）」の対象からは除外する。
    /// </summary>
    public interface IBreakableProp : ICrowdTarget { }

    /// <summary>
    /// 宙にいるか（吹き飛ばされて飛んでいる・打ち上げられている）を答えられる相手。
    /// 強化「跳躍の衝撃」段階 2（宙の敵への空中攻撃 ×1.3）が見る。雑魚だけが実装する（ボスは飛ばないので対象外）。
    /// </summary>
    public interface IAirborneTarget { bool IsAirborne { get; } }
}

namespace TinkerTinker.WeaponPresence
{
    /// <summary>
    /// 武器の出し入れの見た目（武器の表示・光・火の粉・Animator の Armed）と、「近くに敵がいるか」の検索。
    /// Presenter はこの口だけを使うので、EditMode では手書きの偽物に差し替えられる。
    /// </summary>
    public interface IWeaponPresenceView
    {
        /// <summary>武器を出す（true：同じフレームで見せ、琥珀の光を弾けさせる）／しまう（false：火の粉になってほどけて消える）。</summary>
        void SetArmed(bool armed);

        /// <summary>Animator の Armed（0＝武器なしの移動、1＝武器ありの移動）。</summary>
        void SetLocomotionArmed(float weight);

        /// <summary>プレイヤーから radius (m) の内に、狙える敵がいるか。</summary>
        bool IsEnemyNear(float radius);
    }
}

namespace TinkerTinker.Boss
{
    /// <summary>部位に当たった時に起きた反応（BossModel.ApplyPartHit の結果）。</summary>
    public enum BossPartReaction
    {
        None,
        /// <summary>頭への重い一撃が溜まってよろけた。</summary>
        HeadStagger,
        /// <summary>脚を斬り続けて転んだ（ダウン）。</summary>
        LegTrip,
    }
}

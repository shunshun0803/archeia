namespace TinkerTinker.Combat
{
    /// <summary>
    /// 体勢（体幹）を「最大値の何割」という形で直接削れる相手（ボス・機騎士）。鋼の極みのパリィの衝撃波が使う
    /// （一撃の威力から計算する通常の削りとは別。パリィの削りと同じく難度倍率・ボスごとの倍率の対象外）。
    /// </summary>
    public interface IPoiseBreakable
    {
        void BreakPoiseRatio(float ratio);
    }
}

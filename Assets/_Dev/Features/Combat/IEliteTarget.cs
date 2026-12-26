namespace TinkerTinker.Combat
{
    /// <summary>
    /// 精鋭（旧「隊長」・拠点の兵長）かどうかを教える口。祝福「首狩り」（精鋭へのダメージ増し）が見る。
    /// 【なぜ口にするか】攻撃する側（PlayerPresenter）が雑魚の種類の名前（内部の鍵「隊長」）を知らずに済むように。
    /// </summary>
    public interface IEliteTarget
    {
        bool IsElite { get; }
    }
}

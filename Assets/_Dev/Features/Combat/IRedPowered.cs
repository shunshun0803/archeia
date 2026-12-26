using TinkerTinker.Perks;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 「赤い力」（雷槍兵の帯電・霧影兵の霧隠れ・体勢で守る雑魚の体勢）を持ち、祓いの極みの浄化の波で一時的に剥がされる相手。
    /// 雑魚だけが実装する（ボスは対象外）。持っているかの判定と剥がす処理は雑魚側（GruntHordePresenter）が知っていて、
    /// 主人公側は「この力を何秒剥がす」とだけ伝える（IFrostable と同じ方針）。
    /// </summary>
    public interface IRedPowered
    {
        /// <summary>いま持っている赤い力（剥がされている間は含めない）。</summary>
        PurifyRedPower RedPowers { get; }

        /// <summary>指定した赤い力を seconds 秒だけ剥がす（時間が来たら元に戻る）。</summary>
        void SuppressRedPower(PurifyRedPower powers, float seconds);
    }
}

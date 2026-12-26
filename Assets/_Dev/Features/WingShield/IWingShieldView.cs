namespace TinkerTinker.WingShield
{
    /// <summary>
    /// 翼盾の見た目（View の抽象。EditMode テストで手書きのスタブに替えられる）。
    /// 板の形（仮の板 → Blender の羽根の板）が替わってもこの約束は変わらない。
    /// </summary>
    public interface IWingShieldView
    {
        /// <summary>板の角度（度、4 枚：外左・内左・内右・外右）・扇の広がり・板と膜の大きさの倍率・膜の明るさ・波打ちを描く。</summary>
        void Render(float[] bladeAnglesDeg, float spreadDeg, float bladeScale, float membraneIntensity, float membraneRipple);

        /// <summary>パリィの閃き：火の粉を散らす。</summary>
        void PlayParryBurst();
    }
}

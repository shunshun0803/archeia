namespace TinkerTinker.Perks
{
    /// <summary>名前・演出・当たりで共通の L2 スキルの共鳴判定。</summary>
    public static class SkillResonance
    {
        public static bool TryGet(int index, BuildState build, out PerkFamily family, out bool mastery)
        {
            family = PerkFamily.Common;
            mastery = false;
            if (index < 1 || index > 3 || build == null || !build.HasDominant || build.Tier < ResonanceTier.Resonance)
                return false;
            family = build.Dominant;
            mastery = build.Tier == ResonanceTier.Mastery;
            return family != PerkFamily.Common;
        }
    }
}

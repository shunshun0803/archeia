namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 敵を倒した時に入る経験値（PerkRules が使う値）の表（純粋 C#）。
    ///
    /// 【2026-11-17 撤去】以前はここに 能力値 5 つ・レベルの費用・剣と防具の強化・強化石・欠片で買う成長の式が全部あった。
    ///   章ごとに選ぶ「強化（Perks）」に置き換えたので全部やめた（企画は Docs/Perks.md）。
    ///   残したのは「何を倒すと経験値がいくつ入るか」だけ。名前は旧称（Embers＝欠片）のままだが、今は経験値の量として使う
    ///   （CombatEventHub.EmbersGained → PerkPresenter が PerkModel.AddXp へ）。欠片という通貨は無くなった。
    /// </summary>
    public static class GrowthRules
    {
        /// <summary>雑魚の種類ごとの経験値（名前は GruntVariant.Name）。兵長は種類に関係なく 15。</summary>
        public static int GruntEmbers(string variantName, bool commander)
        {
            if (commander) return 15;
            switch (variantName)
            {
                case "盾兵":
                case "射手":
                case "潜り兵": return 2;
                case "重装兵": return 4;
                case "隊長": return 10;
                default: return 1; // 剣兵など
            }
        }

        /// <summary>ボスの経験値（最後のボス 100・中ボスの武将 40）。</summary>
        public static int BossEmbers(bool final) => final ? 100 : 40;

    }
}

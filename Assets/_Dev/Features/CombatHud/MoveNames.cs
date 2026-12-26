using TinkerTinker.PlayerController;
using TinkerTinker.Perks;

namespace TinkerTinker.CombatHud
{
    /// <summary>技名の格。表示の大きさ・色が変わる（通常＜強＜技＜奥義）。</summary>
    public enum MoveTier
    {
        Normal,   // 通常攻撃（□）の各段
        Strong,   // 強攻撃（△）・ダッシュ攻撃・派生攻撃・致命の反撃
        Skill,    // スキル 1〜3
        Ultimate, // 無双乱舞
    }

    /// <summary>
    /// 技名の一覧（純粋 C#・テスト `MoveNameTests`）。攻撃の段・コンボの種類・スキルの番号から、表示する名前と格を返す。
    /// 名前を変えたい時はここだけ直せばよい。
    /// </summary>
    public static class MoveNames
    {
        static readonly string[] ResonantSuffixes = { "レンド", "エッジ", "ダンス" };

        /// <summary>共鳴した系統の L2 スキル名。</summary>
        public static string ResonantSkillName(int index, PerkFamily family)
        {
            if (index < 1 || index > 3) return null;
            string prefix = family switch
            {
                PerkFamily.Sky => "ゲイル",
                PerkFamily.Afterglow => "ミラージュ",
                PerkFamily.Frost => "アイス",
                PerkFamily.Wisp => "ウィスプ",
                PerkFamily.Berserk => "ブラッド",
                PerkFamily.Thunder => "ボルト",
                PerkFamily.Fire => "フレア",
                PerkFamily.Purify => "セイント",
                PerkFamily.Steel => "アイアン",
                _ => null,
            };
            return prefix == null ? null : prefix + ResonantSuffixes[index - 1];
        }

        /// <summary>共鳴した系統の名前を L2 スキルへ適用する。</summary>
        public static bool TryGetSkill(int index, BuildState build, out string name, out MoveTier tier)
        {
            if (!TryGetSkill(index, out name, out tier)) return false;
            if (SkillResonance.TryGet(index, build, out var family, out _))
                name = ResonantSkillName(index, family) ?? name;
            return true;
        }

        static readonly string[] Light = { "スラッシュ", "ツインスラッシュ", "リバースカット", "フィニッシュカット" };         // 通常攻撃（ARPG Attack_Combo1〜4）
        // 特殊攻撃（△）。2026-11-16：強攻撃のコンボ（△△△△）は廃止＝1 段目のヘビースラッシュだけが特殊攻撃として出る
        // （名前は特殊攻撃の組 SpecialSets.Default が持つ）。ブレイクエッジ・クエイクブロウ・ロアクリーブは強攻撃が段を進んでいた頃の名残で今は出ない。
        static readonly string[] Heavy = { SpecialSets.HeavySlashName, "ブレイクエッジ", "クエイクブロウ", "ロアクリーブ" };
        static readonly string[] Skills = { "アースレンド", "スカイエッジ", "スワローダンス" };           // スキル 1〜3
        static readonly string[] Derives = { "スカイフォール", "ライジングエッジ", "スピンエッジ", "ワールウィンド", SpecialSets.LandCrushName, SpecialSets.ShadowThrustName, SpecialSets.MirageName, SpecialSets.FrostEdgeName, SpecialSets.FrostBloomName, SpecialSets.WispShotName, SpecialSets.WispLegionName, SpecialSets.BloodRushName, SpecialSets.LastFuryName, SpecialSets.ThunderThrustName, SpecialSets.ThunderCircleName, SpecialSets.FireSlashName, SpecialSets.FirePillarName, SpecialSets.ShieldChargeName, SpecialSets.SteadfastName }; // 特殊攻撃の枠 C1〜C5 の技名（C1＝天空の強化特殊攻撃スカイフォール、C2＝ライジングエッジ）。番号の枠は特殊攻撃の組が使う

        /// <summary>攻撃の段（1〜4＝コンボ、5＝ダッシュ攻撃、6＝致命の反撃）の技名。段 0 なら false。</summary>
        public static bool TryGetAttack(int step, bool heavyCombo, out string name, out MoveTier tier)
        {
            name = null;
            tier = MoveTier.Normal;
            if (step == PlayerModel.DashAttackStep) { name = "ダッシュスラッシュ"; tier = MoveTier.Strong; return true; }
            if (step == PlayerModel.RiposteStep) { name = "ジャッジメント"; tier = MoveTier.Strong; return true; }
            if (step < 1 || step > 4) return false;
            name = heavyCombo ? Heavy[step - 1] : Light[step - 1];
            tier = heavyCombo ? MoveTier.Strong : MoveTier.Normal;
            return true;
        }

        /// <summary>特殊攻撃の組の 1 つ分の技名と格（表示は MoveNamePresenter が攻撃の段・スキル番号から出す。組から名前を引きたい時用）。</summary>
        public static bool TryGetSpecial(in SpecialMove move, out string name, out MoveTier tier)
        {
            name = move.Name;
            tier = MoveTier.Strong;
            return !string.IsNullOrEmpty(name);
        }

        /// <summary>スキル番号（1〜3＝スキル、4＝無双乱舞、11〜15＝派生攻撃）の技名。0 や範囲外なら false。</summary>
        public static bool TryGetSkill(int index, out string name, out MoveTier tier)
        {
            name = null;
            tier = MoveTier.Skill;
            if (index == PlayerModel.UltimateSkillIndex) { name = "ブレイズストーム"; tier = MoveTier.Ultimate; return true; }
            if (index >= 1 && index <= 3) { name = Skills[index - 1]; return true; }
            if (PlayerModel.IsChargeIndex(index))
            {
                name = Derives[index - PlayerModel.ChargeIndexBase - 1];
                tier = MoveTier.Strong;
                return true;
            }
            return false;
        }
    }
}

using System;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 金の祝福の数値とルール（純粋 C#。仕様：Docs/Notes/GoldBlessing.md。2026-12-06 ユーザー採用 案 A）。
    ///
    /// 【狙い】走るたびに「今回は金が出た／出なかった」で遊び方が変わる。数字を少し上げるだけの物は作らず、1 枚で戦い方が変わる強さにする。
    /// 【出方】選ぶ機会 1 回ごとに【金の出る率】で 1 回だけ引く。当たれば 3 枚のうち最後の 1 枚が金に置き換わる（1 回に 1 枚まで）。
    ///   選び直しでは引き直さない（金はそのまま残る）＝選び直しで金を釣れないように。持っている金は 2 度と出ない。
    /// 【計算の根拠】祝福は 1 回の走りで 8 回。0.06 なら 1 − 0.94⁸ ≈ 0.39 → 4 割の走りで 1 枚以上。
    /// </summary>
    public static class GoldBlessingRules
    {
        /// <summary>【金の出る率】選ぶ機会 1 回あたり（2026-12-09 試遊「レアな祝福が出やすい」：0.06 → 0.03。8 回で約 22%）。</summary>
        public const float Chance = 0.03f;
        /// <summary>【精鋭の祝福での金の出る率】強い精鋭を倒した報酬は少し出やすい（0.15 → 0.08）。</summary>
        public const float EliteChance = 0.08f;

        /// <summary>その機会で金を引く率（宝箱の 2 枚は対象外）。</summary>
        public static float ChanceFor(PickKind kind) => kind switch
        {
            PickKind.MusouCaptain => EliteChance,
            PickKind.Chest => 0f,
            _ => Chance,
        };

        /// <summary>乱数 roll（0..1）で金を引いたか。</summary>
        public static bool Rolled(double roll, float chance) => chance > 0f && roll < chance;

        // ---------------- 熾火の冠：熾火フィーバーの段に届く連撃数が半分（連撃を 2 倍に数えて段を決める）
        public const int CrownFeverHitsScale = 2;

        // ---------------- フェニックス：命火が尽きた時に 1 度だけ満タンで立ち上がり、周りを焼く
        public const float RebirthBlastRadius = 8f;      // 【立ち上がりの炎の広さ】m
        public const float RebirthBlastDamage = 60f;     // 【立ち上がりの炎の威力】雑魚（HP 20〜）はほぼ倒れる
        public const float RebirthInvulnerableSeconds = 2f; // 立ち上がった直後に囲まれて即死しないよう

        // ---------------- 命を燃やせ：命火が 2 倍の速さで燃えるが、与ダメージ 2 倍・撃破で戻る命火 2 倍
        public const float PactBurnScale = 2f;
        public const float PactDamageScale = 2f;
        public const float PactRefillScale = 2f;

        // ---------------- ダブルピック：この先の祝福は 3 枚から 2 枚選べる（取った後の機会から）
        public const int TwinPicks = 2;
    }
}

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 宝箱の中身の種類。どれも「古代の灯火のかけら」＝灯守を強くする物（世界観：灯火台＝古代の灯火）。
    /// ソウルライクの探索のご褒美（回復薬の数・最大 HP を増やす、その章だけの小さな強化）。
    /// </summary>
    public enum TreasureKind
    {
        Vitality, // 体力の欠片：最大 HP が上がる
        Estus,    // 雫の灯片：灯火の雫が 1 つ増える
        Spirit,   // 気の灯片：最大気力が上がる（スキルを多く撃てる）
    }

    /// <summary>
    /// 宝箱の中身の効果（純粋関数・テスト `TreasureTests`）。
    /// 【2026-11-17 変更】以前は数をセーブに残して章をまたいで効く成長だった。今は「その章だけの小さな強化」：
    ///   数は章ごとの強化のセーブ（PerkModel の保存）に入り、別の章へ入ると消える。
    ///   体力の欠片＝最大 HP +15%（基本の最大 HP に対する割合）、回復薬の欠片＝回復薬 +1、気力の欠片＝最大気力 +20。
    /// </summary>
    public static class TreasureRewards
    {
        public const float HpRatioPerShard = 0.15f;
        public const float SpiritPerShard = 20f;
        public const int EstusPerShard = 1;

        /// <summary>最大 HP の上乗せ（基本の最大 HP × 15% × 個数）。</summary>
        public static float HpBonus(float baseMaxHp, int shards) => baseMaxHp * HpRatioPerShard * System.Math.Max(0, shards);
        public static float SpiritBonus(int shards) => SpiritPerShard * System.Math.Max(0, shards);
        public static int EstusBonus(int shards) => EstusPerShard * System.Math.Max(0, shards);

        public static string Name(TreasureKind kind) => kind switch
        {
            TreasureKind.Vitality => "体力の欠片",
            TreasureKind.Estus => "回復薬の欠片",
            TreasureKind.Spirit => "気力の欠片",
            _ => "欠片",
        };

        public static string Effect(TreasureKind kind) => kind switch
        {
            TreasureKind.Vitality => "最大HPが 15% 上がった（この章だけ）",
            TreasureKind.Estus => "回復薬が 1 つ増えた（この章だけ）",
            TreasureKind.Spirit => $"最大気力が {SpiritPerShard:0} 上がった（この章だけ）",
            _ => "",
        };
    }
}

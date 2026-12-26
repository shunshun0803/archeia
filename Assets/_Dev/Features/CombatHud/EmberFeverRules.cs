using UnityEngine;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// コンボ数に応じてプレイヤーの火力と勢いが段階的に跳ね上がる「熾火フィーバー」の純粋 C# ルール。
    /// 雑魚戦を「コンボを切らさず駆け抜けるほど強くなり、ダメージ数値も跳ね上がる」無双体験に変える。
    /// </summary>
    public static class EmberFeverRules
    {
        public const int Tier1Hits = 20;
        public const int Tier2Hits = 50;
        public const int Tier3Hits = 100;

        /// <summary>コンボ数からフィーバー段階（0〜3）を返す。</summary>
        public static int TierOf(int combo)
        {
            if (combo >= Tier3Hits) return 3;
            if (combo >= Tier2Hits) return 2;
            if (combo >= Tier1Hits) return 1;
            return 0;
        }

        /// <summary>フィーバー段階に応じた与ダメージ倍率。</summary>
        public static float DamageMultiplier(int combo) => TierOf(combo) switch
        {
            3 => 1.50f,
            2 => 1.30f,
            1 => 1.15f,
            _ => 1.00f,
        };

        // ---- 段ごとのご褒美（2026-12-06 ユーザー採用「熾火フィーバーの旨味をもっと強く」。表は Docs/Notes/LifeFlame.md）----
        //   昂揚（20）：届いた瞬間 命火 +5 秒分（LifeFlameRules.FeverReachFlameSeconds）／間 ATK +15%・命火の戻り ×1.25
        //   高鳴（50）：届いた瞬間 乱れを全部鎮める・必殺ゲージ +20／間 ATK +30%・戻り ×1.5・振りが 10% 速い
        //   極限（100）：届いた瞬間 雑魚が全員一瞬止まる／間 ATK +50%・命火が燃えない（LifeFlameRules.FlameFreeTier）

        /// <summary>【高鳴に届いた時の必殺ゲージ】（満タン 100 の 2 割）。</summary>
        public const int MusouBonusTier = 2;
        public const float MusouBonus = 20f;

        /// <summary>【振りが速くなる段】と倍率（攻撃アニメの再生速度。1.1＝10% 速い）。</summary>
        public const int SwingTier = 2;
        public const float SwingSpeed = 1.1f;
        public static float SwingSpeedScale(int combo) => TierOf(combo) >= SwingTier ? SwingSpeed : 1f;

        /// <summary>【極限の停止】極限に届いた瞬間、雑魚が止まる秒数（ヒットストップの長いもの。長すぎると遊びが止まるので 1 秒未満）。</summary>
        public const int HaltTier = 3;
        public const float HaltSeconds = 0.6f;

        /// <summary>HUD バッジに表示するタイトルと倍率文言（Tier 0 は空）。</summary>
        public static string BadgeText(int tier) => tier switch
        {
            3 => "熾火極限  ATK +50%",
            2 => "熾火高鳴  ATK +30%",
            1 => "熾火昂揚  ATK +15%",
            _ => "",
        };

        /// <summary>段が上がった瞬間に連撃の表示の後ろへ押す「銘の判」の字（札の名前の後ろ 2 文字。12-06 ユーザー採用 案 C）。</summary>
        public static string SealText(int tier) => tier switch
        {
            3 => "極限",
            2 => "高鳴",
            1 => "昂揚",
            _ => "",
        };

        /// <summary>フィーバー段階ごとのアクセント色。</summary>
        public static Color ColorOf(int tier) => tier switch
        {
            3 => new Color(1f, 0.36f, 0.22f, 1f), // 緋紅
            2 => new Color(1f, 0.72f, 0.26f, 1f), // 灼熱金
            1 => new Color(1f, 0.88f, 0.52f, 1f), // 琥珀
            _ => Color.clear,
        };
    }
}

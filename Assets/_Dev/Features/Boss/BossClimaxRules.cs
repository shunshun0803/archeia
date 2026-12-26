using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>ボス・使徒撃破時の大型バナー内容。</summary>
    public readonly struct BossDefeatBanner
    {
        public readonly string MainTitle;
        public readonly string SubTitle;
        public readonly Color AccentColor;
        public readonly float SlowSeconds;
        public readonly float SlowScale;

        public BossDefeatBanner(string mainTitle, string subTitle, Color accentColor, float slowSeconds, float slowScale)
        {
            MainTitle = mainTitle;
            SubTitle = subTitle;
            AccentColor = accentColor;
            SlowSeconds = slowSeconds;
            SlowScale = slowScale;
        }
    }

    /// <summary>
    /// ボス第 2 形態オーラの色と、撃破時の大型ソウル風バナー文言・フィニッシュスローを決める純粋 C# ルール。
    /// </summary>
    public static class BossClimaxRules
    {
        /// <summary>ボス名と Final フラグから、撃破時の大型バナーと極大フィニッシュスロー仕様を返す。</summary>
        public static BossDefeatBanner DefeatBannerFor(string bossName, bool final)
        {
            string n = bossName ?? "";
            if (n.Contains("アルケウス"))
            {
                return new BossDefeatBanner(
                    "永遠の鋳造者 討滅",
                    "THE FORGER EXTINGUISHED",
                    new Color(1f, 0.78f, 0.36f, 1f),
                    slowSeconds: 1.35f,
                    slowScale: 0.12f);
            }
            if (final || n.Contains("オルトロス") || n.Contains("炉獣")
                || n.Contains("テュポーン") || n.Contains("巨蟹") || n.Contains("大蛙") || n.Contains("大蛇"))
            {
                return new BossDefeatBanner(
                    "聖 骸 撃 破",
                    "RELIC FELLED",
                    new Color(1f, 0.68f, 0.32f, 1f),
                    slowSeconds: 1.05f,
                    slowScale: 0.15f);
            }
            return new BossDefeatBanner(
                "使 徒 討 伐",
                "APOSTLE FELLED",
                new Color(0.68f, 0.90f, 0.96f, 1f),
                slowSeconds: 0.72f,
                slowScale: 0.22f);
        }

        /// <summary>第 2 形態オーラの粒子色（聖骸は深紅〜緋金、使徒は蒼白〜琥珀）。</summary>
        public static Color Phase2AuraColor(string bossName, bool final)
        {
            string n = bossName ?? "";
            if (n.Contains("アルケウス")) return new Color(1f, 0.72f, 0.22f, 0.85f);
            if (final || n.Contains("オルトロス") || n.Contains("炉獣")) return new Color(1f, 0.26f, 0.16f, 0.85f);
            if (n.Contains("テンペスタ") || n.Contains("テュポーン")) return new Color(0.45f, 0.78f, 1f, 0.85f);
            if (n.Contains("ネブラ")) return new Color(0.58f, 0.92f, 0.68f, 0.8f);
            return new Color(1f, 0.56f, 0.22f, 0.85f);
        }
    }
}

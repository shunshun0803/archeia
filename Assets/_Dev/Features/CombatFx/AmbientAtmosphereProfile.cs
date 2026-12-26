using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 章ごとの動的環境パーティクル仕様（純粋 C#）。
    /// プレイヤーの周囲に常時漂う火の粉・砂塵・瘴気・雨粒などの見た目と動きを定義する。
    /// </summary>
    public readonly struct AmbientAtmosphereSpec
    {
        public readonly string Label;
        public readonly Color PrimaryColor;
        public readonly Color SecondaryColor;
        public readonly float EmissionRate;
        public readonly float MinSize;
        public readonly float MaxSize;
        public readonly Vector3 WindVelocity;
        public readonly float UpwardSpeed;
        public readonly bool EnableLavaGeysers;
        public readonly bool AdditiveBlend;

        public AmbientAtmosphereSpec(string label, Color primaryColor, Color secondaryColor,
                                     float emissionRate, float minSize, float maxSize,
                                     Vector3 windVelocity, float upwardSpeed,
                                     bool enableLavaGeysers, bool additiveBlend)
        {
            Label = label;
            PrimaryColor = primaryColor;
            SecondaryColor = secondaryColor;
            EmissionRate = emissionRate;
            MinSize = minSize;
            MaxSize = maxSize;
            WindVelocity = windVelocity;
            UpwardSpeed = upwardSpeed;
            EnableLavaGeysers = enableLavaGeysers;
            AdditiveBlend = additiveBlend;
        }
    }

    /// <summary>
    /// 章の地方 ID（RegionId）から動的環境演出プロファイルを返す純粋 C# テーブル。
    /// </summary>
    public static class AmbientAtmosphereProfile
    {
        public static AmbientAtmosphereSpec ForRegion(string regionId)
        {
            string r = (regionId ?? "").Trim().ToLowerInvariant();
            switch (r)
            {
                case "ch6":
                    // 溶岩の火山炉：舞い上がる熾火の火の粉＋燃えかす＋溶岩面からの間欠泉
                    return new AmbientAtmosphereSpec(
                        "VolcanoEmbers",
                        new Color(1f, 0.52f, 0.14f, 0.92f),
                        new Color(1f, 0.84f, 0.35f, 0.85f),
                        emissionRate: 48f,
                        minSize: 0.08f,
                        maxSize: 0.24f,
                        windVelocity: new Vector3(1.6f, 0f, 0.8f),
                        upwardSpeed: 2.4f,
                        enableLavaGeysers: true,
                        additiveBlend: true);

                case "ch5":
                    // 嵐の要塞：斜めに叩きつける雨粒と蒼白い帯電の粒
                    return new AmbientAtmosphereSpec(
                        "StormRain",
                        new Color(0.72f, 0.86f, 1f, 0.55f),
                        new Color(0.55f, 0.80f, 1f, 0.72f),
                        emissionRate: 75f,
                        minSize: 0.05f,
                        maxSize: 0.12f,
                        windVelocity: new Vector3(4.5f, 0f, 2.2f),
                        upwardSpeed: -11.5f,
                        enableLavaGeysers: false,
                        additiveBlend: true);

                case "ch4":
                    // 砂丘・鏡の遺跡：横殴りの金砂と光の粒
                    return new AmbientAtmosphereSpec(
                        "DesertSand",
                        new Color(0.95f, 0.80f, 0.48f, 0.48f),
                        new Color(1f, 0.90f, 0.65f, 0.65f),
                        emissionRate: 42f,
                        minSize: 0.12f,
                        maxSize: 0.34f,
                        windVelocity: new Vector3(5.8f, 0f, 1.4f),
                        upwardSpeed: 0.35f,
                        enableLavaGeysers: false,
                        additiveBlend: false);

                case "ch3":
                    // 腐沼：立ち昇る翠〜毒紫の瘴気胞子
                    return new AmbientAtmosphereSpec(
                        "SwampMiasma",
                        new Color(0.45f, 0.85f, 0.58f, 0.62f),
                        new Color(0.68f, 0.48f, 0.88f, 0.55f),
                        emissionRate: 34f,
                        minSize: 0.12f,
                        maxSize: 0.30f,
                        windVelocity: new Vector3(0.6f, 0f, 0.4f),
                        upwardSpeed: 0.85f,
                        enableLavaGeysers: false,
                        additiveBlend: true);

                case "ch2":
                    // 潮の海辺：海風に舞う白い潮飛沫と蒼光
                    return new AmbientAtmosphereSpec(
                        "HarborSpray",
                        new Color(0.78f, 0.94f, 1f, 0.52f),
                        new Color(0.92f, 0.97f, 1f, 0.65f),
                        emissionRate: 36f,
                        minSize: 0.08f,
                        maxSize: 0.22f,
                        windVelocity: new Vector3(2.8f, 0f, 1.2f),
                        upwardSpeed: 0.6f,
                        enableLavaGeysers: false,
                        additiveBlend: true);

                default:
                    // 第 1 章（草原・遺跡）ほか：風に舞う淡い光の胞子
                    return new AmbientAtmosphereSpec(
                        "RuinsSpores",
                        new Color(0.82f, 0.94f, 0.98f, 0.58f),
                        new Color(1f, 0.88f, 0.58f, 0.65f),
                        emissionRate: 28f,
                        minSize: 0.07f,
                        maxSize: 0.18f,
                        windVelocity: new Vector3(1.2f, 0f, 0.5f),
                        upwardSpeed: 0.55f,
                        enableLavaGeysers: false,
                        additiveBlend: true);
            }
        }
    }
}

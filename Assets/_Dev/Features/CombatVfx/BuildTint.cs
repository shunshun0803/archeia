using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// ビルドの共鳴の色を、元の色へ「明るさを保ったまま」寄せる小さな純粋関数（Perks の BuildVisuals が使う）。
    ///
    /// 【なぜ明るさを保つか】剣閃・火花・残像は HDR の色（最大成分が 2〜3 など）で Bloom に光らせている。
    /// 単純に Color.Lerp で系統色（最大成分 1）へ寄せると暗くなって光らなくなるので、
    /// 系統色を「最大成分 1」に正規化して、元の色の最大成分を掛けてから寄せる＝色相だけが変わり、光り方は同じ。
    /// </summary>
    public static class BuildTint
    {
        public static Color Apply(Color baseColor, Color tint, float amount)
        {
            if (amount <= 0f) return baseColor;
            float baseMax = Mathf.Max(baseColor.r, Mathf.Max(baseColor.g, baseColor.b));
            float tintMax = Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b));
            if (baseMax <= 1e-4f || tintMax <= 1e-4f) return baseColor;
            float k = baseMax / tintMax;
            var target = new Color(tint.r * k, tint.g * k, tint.b * k, baseColor.a);
            return Color.Lerp(baseColor, target, Mathf.Clamp01(amount));
        }
    }
}

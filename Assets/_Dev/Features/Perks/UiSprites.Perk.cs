using UnityEngine;
using TinkerTinker.Perks;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 強化の画面で使う形（UiSprites の続き）。系統ごとの印（モック mock_Perk.html の svg）・細い枠・やわらかい光。
    /// 画像ファイルは使わず、UiSprites と同じ距離場の描き方でコードから作る（白で描いて Image.color で色を付ける）。
    /// </summary>
    public static partial class UiSprites
    {
        /// <summary>モックの svg の座標（viewBox -32..32、中心が原点、y は下向き）をそのまま渡すと、64px の画像の座標（y は上向き）へ直す。</summary>
        static Vector2 G(float x, float y) => new Vector2(32f + x, 32f - y);

        static Vector2[] Bezier(Vector2 a, Vector2 c, Vector2 b, int steps = 16)
        {
            var pts = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                pts[i] = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
            }
            return pts;
        }

        /// <summary>系統の印（64x64、細い線）。回避＝同心円、通常攻撃＝弧、生存＝入れ子の菱形、防御＝盾、技＝三角と円、必殺＝八方の光、上位＝輪と星。</summary>
        public static Sprite PerkGlyph(PerkFamily category) => Get("perk_" + category, () =>
        {
            const int n = 64;
            var p = new Painter(n, n);
            var faint = new Color(1f, 1f, 1f, 0.45f);
            const float w = 2.2f;
            switch (category)
            {
                case PerkFamily.Afterglow:
                    p.Stroke(Circle(32, 32, 9f, 24), w, Color.white, true);
                    for (int i = 0; i < 12; i++) // 破線の輪（中）：12 本の短い弧
                    {
                        float a0 = i / 12f * Mathf.PI * 2f, a1 = a0 + Mathf.PI * 2f / 12f * 0.55f;
                        p.Stroke(new[] { G(Mathf.Cos(a0) * 20f, Mathf.Sin(a0) * 20f), G(Mathf.Cos((a0 + a1) * 0.5f) * 20f, Mathf.Sin((a0 + a1) * 0.5f) * 20f),
                                         G(Mathf.Cos(a1) * 20f, Mathf.Sin(a1) * 20f) }, w, new Color(1f, 1f, 1f, 0.75f));
                    }
                    p.Stroke(Circle(32, 32, 29f, 48), 1.4f, faint, true);
                    break;
                case PerkFamily.Berserk:
                    p.Stroke(Bezier(G(-26, 18), G(0, -30), G(26, -18)), w, Color.white);
                    p.Stroke(Bezier(G(-18, 24), G(6, -18), G(28, -6)), w, new Color(1f, 1f, 1f, 0.55f));
                    p.Stroke(new[] { G(22, -24), G(28, -18) }, w, Color.white);
                    break;
                case PerkFamily.Thunder:
                    // 稲妻：上から下へ折れる太い線と、短い枝 1 本。
                    p.Stroke(new[] { G(6, 28), G(-6, 6), G(6, 2), G(-8, -28) }, w + 0.4f, Color.white);
                    p.Stroke(new[] { G(-6, 6), G(-20, -4) }, w, new Color(1f, 1f, 1f, 0.6f));
                    break;
                case PerkFamily.Fire:
                    // 炎：しずく形の外炎（下が丸く、上が先端へ細くなって少し曲がる）と、内側の小さな炎。
                    p.Stroke(new[] { G(0, -27), G(-14, -14), G(-16, 0), G(-8, 12), G(-2, 18), G(2, 26), G(10, 14), G(16, 0), G(13, -14) }, w, Color.white, true);
                    p.Stroke(new[] { G(0, -17), G(-6, -8), G(-3, 0), G(2, 6), G(6, -6), G(4, -13) }, w, new Color(1f, 1f, 1f, 0.65f), true);
                    break;
                case PerkFamily.Wisp:
                    p.Stroke(new[] { G(0, 26), G(22, 0), G(0, -26), G(-22, 0) }, w, Color.white, true);
                    p.Stroke(new[] { G(0, 12), G(10, 0), G(0, -12), G(-10, 0) }, w, new Color(1f, 1f, 1f, 0.6f), true);
                    p.Stroke(new[] { G(0, 32), G(0, 28) }, w, Color.white);
                    p.Stroke(new[] { G(0, -28), G(0, -32) }, w, Color.white);
                    break;
                case PerkFamily.Common:
                    // 盾：上が平らで下が尖った形。縦に 1 本、横に 1 本の細い線。
                    p.Stroke(new[] { G(-20, -20), G(20, -20), G(20, 6), G(0, 27), G(-20, 6) }, w, Color.white, true);
                    p.Stroke(new[] { G(0, -20), G(0, 27) }, w, new Color(1f, 1f, 1f, 0.55f));
                    p.Stroke(new[] { G(-20, -6), G(20, -6) }, w, new Color(1f, 1f, 1f, 0.55f));
                    break;
                case PerkFamily.Sky:
                    p.Stroke(new[] { G(0, -25), G(23, 16), G(-23, 16) }, w, Color.white, true);
                    p.Stroke(Circle(32, 32 - 4, 7f, 20), w, new Color(1f, 1f, 1f, 0.75f), true);
                    break;
                case PerkFamily.Frost:
                    p.Stroke(Circle(32, 32, 8f, 20), w, Color.white, true);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i / 8f * Mathf.PI * 2f;
                        float r0 = i % 2 == 0 ? 13f : 14f, r1 = i % 2 == 0 ? 29f : 21f;
                        p.Stroke(new[] { G(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0), G(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1) }, w,
                                 i % 2 == 0 ? Color.white : new Color(1f, 1f, 1f, 0.6f));
                    }
                    break;
                default: // 上位
                    p.Stroke(Circle(32, 32, 27f, 48), 1.6f, new Color(1f, 1f, 1f, 0.6f), true);
                    p.Stroke(new[] { G(0, 20), G(7, 7), G(20, 0), G(7, -7), G(0, -20), G(-7, -7), G(-20, 0), G(-7, 7) }, w, Color.white, true);
                    break;
            }
            return p.ToSprite();
        });

        /// <summary>細い四角の枠（1px、角が欠けない 9 分割用。border 4）。選択中のカード・キーの表示に。</summary>
        public static Sprite Frame() => Get("frame", () =>
        {
            const int n = 16;
            var p = new Painter(n, n);
            p.Stroke(new[] { new Vector2(0.5f, 0.5f), new Vector2(n - 0.5f, 0.5f), new Vector2(n - 0.5f, n - 0.5f), new Vector2(0.5f, n - 0.5f) }, 1.2f, Color.white, true);
            var tex = ToTexture(p);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
        });

        /// <summary>四角のやわらかい光（縁へ向かって薄れる）。選択中のカードの外側のにじみに（9 分割、border 28）。</summary>
        public static Sprite SoftGlow() => Get("softglow", () =>
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // 内側の四角（余白 28px）からの距離で薄れる（2 乗で滑らかに）。
                float dx = Mathf.Max(0f, Mathf.Max(28f - x, x - (n - 1 - 28f)));
                float dy = Mathf.Max(0f, Mathf.Max(28f - y, y - (n - 1 - 28f)));
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 28f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(28, 28, 28, 28));
        });

        static Texture2D ToTexture(Painter p)
        {
            var tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(p.Px);
            tex.Apply();
            return tex;
        }
    }
}

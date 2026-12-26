using System.IO;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.CombatVfx.Editor
{
    /// <summary>
    /// 地面デカール（Tinker/GroundDecal）のテクスチャを手続き生成して PNG に書き出すメニュー。
    /// 出力: Assets/_Dev/ShaderLab/Textures/Decals/Decal_Crack_0.png, Decal_Crack_1.png（種違い 2 枚）
    ///
    /// 【チャンネル】R=ひび割れの線（シャープ）／G=焦げの濃さ（中心 1→縁 0）／B=ひびの光（ぼかした線）。色ではなくデータなので sRGB OFF。
    /// 【ひびの作り方】中心から数本の主ひびをランダムウォークで伸ばし、各区間で確率で枝分かれ（±25〜60°）。
    /// 先へ行くほど細く・短い枝ほど細く。線は距離に応じて滑らかに落ちるスタンプを区間に沿って打って作る（アンチエイリアス込み）。
    /// 種（シード）を固定しているので、何度実行しても同じ画になる（再現性）。
    /// </summary>
    public static class GroundDecalTextureBuilder
    {
        const int Size = 512;
        const string Dir = "Assets/_Dev/ShaderLab/Textures/Decals";

        [MenuItem("Tinker/VFX/Build Ground Decal Textures")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            for (int v = 0; v < 2; v++) BuildOne(v);
            AssetDatabase.Refresh();
            // データテクスチャとしてインポート（sRGB OFF・クランプ・圧縮なしでひびの細い線を保つ）。
            for (int v = 0; v < 2; v++)
            {
                string path = $"{Dir}/Decal_Crack_{v}.png";
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                imp.sRGBTexture = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.alphaSource = TextureImporterAlphaSource.None;
                imp.SaveAndReimport();
            }
            Debug.Log("[GroundDecal] テクスチャを生成した: " + Dir);
        }

        static void BuildOne(int variant)
        {
            var rng = new System.Random(1234 + variant * 977);
            float[] crack = new float[Size * Size];
            float[] glow = new float[Size * Size];
            float[] scorch = new float[Size * Size];
            float half = Size * 0.5f;

            // ---- 焦げ（G）：中心 1 → 縁 0 の塊を、ノイズで輪郭をでこぼこにする ----
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Fbm(x * 0.018f + ox, y * 0.018f + oy) - 0.5f;       // 低周波：輪郭のうねり
                float n2 = Fbm(x * 0.07f + oy, y * 0.07f + ox) - 0.5f;        // 高周波：縁のギザギザ
                float rr = r + n * 0.5f + n2 * 0.12f;
                float s = Mathf.Clamp01(1f - rr / 0.9f);
                scorch[y * Size + x] = Mathf.SmoothStep(0f, 1f, s) * (0.75f + 0.25f * (1f - r));
            }

            // ---- ひび（R と B）----
            int mains = 8 + rng.Next(0, 3);
            float baseAngle = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int i = 0; i < mains; i++)
            {
                float ang = baseAngle + i * (Mathf.PI * 2f / mains) + ((float)rng.NextDouble() - 0.5f) * 0.5f;
                float len = half * (0.55f + (float)rng.NextDouble() * 0.4f);
                Crack(crack, glow, rng, half, half, ang, len, 3.2f, 0);
            }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            var px = new Color32[Size * Size];
            for (int i = 0; i < px.Length; i++)
            {
                px[i] = new Color32(
                    (byte)(Mathf.Clamp01(crack[i]) * 255f),
                    (byte)(Mathf.Clamp01(scorch[i]) * 255f),
                    (byte)(Mathf.Clamp01(glow[i]) * 255f), 255);
            }
            tex.SetPixels32(px);
            File.WriteAllBytes($"{Dir}/Decal_Crack_{variant}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>ランダムウォークで 1 本のひびを伸ばし、一定確率で枝分かれする（再帰）。width は px の半径、先へ行くほど細くなる。</summary>
        static void Crack(float[] crack, float[] glow, System.Random rng, float x, float y, float angle, float length, float width, int depth)
        {
            float step = 6f;
            int steps = Mathf.Max(2, (int)(length / step));
            for (int s = 0; s < steps; s++)
            {
                float t = (float)s / steps;
                float w = width * (1f - t * 0.75f);
                // 進行方向を少しずつ揺らす（まっすぐすぎるとひびに見えない）。
                angle += ((float)rng.NextDouble() - 0.5f) * 0.55f;
                float nx = x + Mathf.Cos(angle) * step;
                float ny = y + Mathf.Sin(angle) * step;
                Stamp(crack, glow, x, y, nx, ny, w);
                x = nx; y = ny;

                // 枝分かれ：深さが浅いほど出やすい。短く細い枝。
                if (depth < 3 && length - s * step > 40f && rng.NextDouble() < 0.16 - depth * 0.03)
                {
                    float sign = rng.NextDouble() < 0.5 ? -1f : 1f;
                    float bAng = angle + sign * Mathf.Deg2Rad * (25f + (float)rng.NextDouble() * 35f);
                    Crack(crack, glow, rng, x, y, bAng, (length - s * step) * (0.35f + (float)rng.NextDouble() * 0.3f), Mathf.Max(1.2f, w * 0.7f), depth + 1);
                }
            }
        }

        /// <summary>線分 (x0,y0)-(x1,y1) に沿ってスタンプ。crack＝半径 w の硬い線、glow＝半径 w*4 の柔らかい光。</summary>
        static void Stamp(float[] crack, float[] glow, float x0, float y0, float x1, float y1, float w)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            int n = Mathf.Max(1, (int)(len / 1f));
            float gr = w * 4f;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                float cx = x0 + dx * t, cy = y0 + dy * t;
                int rad = Mathf.CeilToInt(gr);
                for (int py = (int)cy - rad; py <= (int)cy + rad; py++)
                for (int px = (int)cx - rad; px <= (int)cx + rad; px++)
                {
                    if (px < 0 || py < 0 || px >= Size || py >= Size) continue;
                    float d = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    int idx = py * Size + px;
                    if (d < w + 1f) crack[idx] = Mathf.Max(crack[idx], Mathf.Clamp01((w + 0.5f - d) / 1.2f));
                    if (d < gr) { float g = 1f - d / gr; glow[idx] = Mathf.Max(glow[idx], g * g); }
                }
            }
        }

        // ---- 値ノイズ（fbm）。テクスチャ生成専用の簡易版 ----
        static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
        static float VNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }
        static float Fbm(float x, float y)
        {
            float a = 0.5f, sum = 0f;
            for (int i = 0; i < 4; i++) { sum += VNoise(x, y) * a; x *= 2.03f; y *= 2.03f; a *= 0.5f; }
            return sum / 0.9375f;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// UI の形（細い線・八角形・菱形・王冠・炎・矢印・ロックオンの括弧）をコードで描いたスプライト。
    /// 画像ファイルを用意しない方針（NavigationView の丸・輪・三角と同じ）。1 回描いたら使い回す。
    ///
    /// 【描き方】テクスチャの各ピクセルから「線分までの最短距離」を測り、線の太さの半分との差でアルファを決める
    /// （1px の縁をなめらかにぼかす＝ギザギザを消す距離場の描き方）。塗りは多角形の内外判定＋境界までの距離。
    /// 座標は 0..size の画素単位、y は下が 0（Unity のテクスチャと同じ）。
    /// 色が焼き込まれるのはロックオンの括弧だけ。ほかは白で描いて Image.color で色を付ける。
    /// </summary>
    public static partial class UiSprites
    {
        static readonly Dictionary<string, Sprite> Cache = new();

        static Sprite Get(string key, Func<Sprite> make)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            Cache[key] = s;
            return s;
        }

        // ------------------------------------------------------------ 描画の道具

        sealed class Painter
        {
            public readonly int W, H;
            public readonly Color[] Px;

            public Painter(int w, int h)
            {
                W = w;
                H = h;
                Px = new Color[w * h];
            }

            static float SegDist(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                return Vector2.Distance(p, a + ab * t);
            }

            static bool Inside(Vector2 p, Vector2[] poly)
            {
                bool c = false;
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                {
                    if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                        p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
                }
                return c;
            }

            void Blend(int x, int y, Color c, float a)
            {
                if (a <= 0f) return;
                int i = y * W + x;
                Color d = Px[i];
                float sa = c.a * a;
                float oa = sa + d.a * (1f - sa);
                if (oa <= 0f) return;
                Px[i] = new Color((c.r * sa + d.r * d.a * (1f - sa)) / oa, (c.g * sa + d.g * d.a * (1f - sa)) / oa, (c.b * sa + d.b * d.a * (1f - sa)) / oa, oa);
            }

            /// <summary>折れ線（closed なら閉じる）を太さ width で描く。</summary>
            public void Stroke(Vector2[] pts, float width, Color color, bool closed = false)
            {
                int n = pts.Length, segs = closed ? n : n - 1;
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = float.MaxValue;
                    for (int s = 0; s < segs; s++) d = Mathf.Min(d, SegDist(p, pts[s], pts[(s + 1) % n]));
                    Blend(x, y, color, Mathf.Clamp01(width * 0.5f + 0.5f - d));
                }
            }

            /// <summary>多角形を塗る（縁は 1px ぼかす）。</summary>
            public void Fill(Vector2[] poly, Color color)
            {
                int n = poly.Length;
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = float.MaxValue;
                    for (int s = 0; s < n; s++) d = Mathf.Min(d, SegDist(p, poly[s], poly[(s + 1) % n]));
                    float sd = Inside(p, poly) ? -d : d;
                    Blend(x, y, color, Mathf.Clamp01(0.5f - sd));
                }
            }

            public Sprite ToSprite(float ppu = 100f)
            {
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                tex.SetPixels(Px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), ppu);
            }
        }

        static Vector2[] V(params float[] xy)
        {
            var r = new Vector2[xy.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return r;
        }

        static Vector2[] Circle(float cx, float cy, float r, int steps = 32)
        {
            var pts = new Vector2[steps];
            for (int i = 0; i < steps; i++)
            {
                float a = i / (float)steps * Mathf.PI * 2f;
                pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            return pts;
        }

        // ------------------------------------------------------------ 形

        /// <summary>目盛り：幅 20px 周期で、末尾の 1px だけ暗くなる横長のタイル（Image.type=Tiled で使う）。モックの repeating-linear-gradient。</summary>
        public static Sprite Tick() => Get("tick", () =>
        {
            var tex = new Texture2D(20, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color[20];
            for (int i = 0; i < 20; i++) px[i] = i == 19 ? new Color(0f, 0f, 0f, 0.6f) : Color.clear;
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 20, 1), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); // ppu=100 は Canvas の基準(100)と同じ＝タイルが等倍(20px)
        });

        /// <summary>
        /// 八角形（角を切った四角）。filled=true は塗り（地図の背景・マスク）、false は 1.6px の縁だけ。
        /// 一辺 300 に対し角の切り込み 32（モックの M40 8H260L292 40…）＝ 0.107。
        /// </summary>
        public static Sprite Octagon(bool filled) => Get(filled ? "oct_f" : "oct_o", () =>
        {
            const int n = 256;
            float m = 4f, c = n * 0.107f;
            var pts = V(m + c, m, n - m - c, m, n - m, m + c, n - m, n - m - c, n - m - c, n - m, m + c, n - m, m, n - m - c, m, m + c);
            var p = new Painter(n, n);
            if (filled) p.Fill(pts, Color.white); else p.Stroke(pts, 1.8f, Color.white, true);
            return p.ToSprite();
        });

        /// <summary>八角形の角の飾り（左上と右下の太めの L 字。モックの path M8 60V40L40 8H90…）。地図の枠に重ねる。</summary>
        public static Sprite OctagonCorners() => Get("oct_c", () =>
        {
            const int n = 256;
            float m = 4f, c = n * 0.107f, a = 56f;
            var p = new Painter(n, n);
            p.Stroke(V(m, n - m - c - a * 0.4f, m, n - m - c, m + c, n - m, m + c + a, n - m), 2.6f, Color.white);   // 左上
            p.Stroke(V(n - m, m + c + a * 0.4f, n - m, m + c, n - m - c, m, n - m - c - a, m), 2.6f, Color.white);   // 右下
            return p.ToSprite();
        });

        /// <summary>菱形。filled=false は縁だけ（拠点の ◇／◆）。</summary>
        public static Sprite Diamond(bool filled) => Get(filled ? "dia_f" : "dia_o", () =>
        {
            const int n = 64;
            var pts = V(32, 4, 58, 32, 32, 60, 6, 32);
            var p = new Painter(n, n);
            if (filled) p.Fill(pts, Color.white); else p.Stroke(pts, 5f, Color.white, true);
            return p.ToSprite();
        });

        /// <summary>王冠の山（兵長のしるし。菱形の上に重ねる山形の線）。</summary>
        public static Sprite Crown() => Get("crown", () =>
        {
            const int n = 64;
            var p = new Painter(n, n);
            p.Stroke(V(8, 18, 20, 44, 32, 28, 44, 44, 56, 18), 5f, Color.white);
            return p.ToSprite();
        });

        /// <summary>丸の中のチェック（制圧済みの拠点）。</summary>
        public static Sprite CheckRing() => Get("check", () =>
        {
            const int n = 64;
            var p = new Painter(n, n);
            p.Stroke(Circle(32, 32, 27f, 40), 4f, Color.white, true);
            p.Stroke(V(18, 32, 28, 22, 46, 44), 5f, Color.white); // y は下が 0：左で下って右上へ＝チェック
            return p.ToSprite();
        });

        /// <summary>炎（灯火台）。しずく形の塗り。</summary>
        public static Sprite Flame() => Get("flame", () =>
        {
            const int n = 64;
            var pts = new List<Vector2> { new Vector2(32, 60), new Vector2(46, 36) };
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI, i / 14f);
                pts.Add(new Vector2(32 + Mathf.Cos(a) * 14f, 22 - Mathf.Sin(a) * 14f));
            }
            pts.Add(new Vector2(18, 36));
            var p = new Painter(n, n);
            p.Fill(pts.ToArray(), Color.white);
            return p.ToSprite();
        });

        /// <summary>プレイヤーの矢印（先端が上。底に切り欠き）。</summary>
        public static Sprite Arrow() => Get("arrow", () =>
        {
            const int n = 64;
            var p = new Painter(n, n);
            p.Fill(V(32, 58, 54, 6, 32, 20, 10, 6), Color.white);
            return p.ToSprite();
        });

        /// <summary>画面の端の外向きの矢じり（細い山形の線。先端が上）。</summary>
        public static Sprite Chevron() => Get("chevron", () =>
        {
            const int n = 64;
            var p = new Painter(n, n);
            p.Stroke(V(10, 18, 32, 50, 54, 18), 5f, Color.white);
            return p.ToSprite();
        });

        /// <summary>細い輪（地図のエリアの縁）。128px に 3px 幅で描く＝100px 前後に伸ばして約 2px、数百 px でも太くなりすぎない。</summary>
        public static Sprite ThinRing() => Get("thinring", () =>
        {
            const int n = 128;
            var p = new Painter(n, n);
            p.Stroke(Circle(64, 64, 62f, 64), 2.4f, Color.white, true);
            return p.ToSprite();
        });

        /// <summary>横へ左から右へ薄れる線（技名の下線）。白→透明、32x4。</summary>
        public static Sprite Fade() => Get("fade", () =>
        {
            var tex = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < 32; i++) tex.SetPixel(i, 0, new Color(1f, 1f, 1f, 1f - i / 31f));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 32, 1), new Vector2(0.5f, 0.5f), 100f);
        });

        /// <summary>
        /// ボスバーの下敷き（暗い影）。下ほど濃く上へ薄れ、左右の端も薄れる白→透明の板（色は Image 側で黒にする）。
        /// 明るい演出の上でも名前と HP バーが読めるように、バーの背後へ敷く。128x64。
        /// </summary>
        public static Sprite BottomShade() => Get("bshade", () =>
        {
            const int w = 128, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float v = y / (h - 1f); // 0 = 下
                float vy = Mathf.Pow(1f - v, 0.8f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f);
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.18f)); // 左右 18% で薄れる
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, vy * edge));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        });

        /// <summary>小さな丸（点）。</summary>
        public static Sprite Disc() => Get("disc", () =>
        {
            const int n = 32;
            var p = new Painter(n, n);
            p.Fill(Circle(16, 16, 14f, 24), Color.white);
            return p.ToSprite();
        });

        /// <summary>
        /// 細い回路線（横長。中ほどに小さな段差と節点。モックの svg の "M0 4H…l4-3h22l4 3h…"）。
        /// notchAt は段差の位置（0..1）。512x16 の画像を横に伸ばして使う。
        /// </summary>
        public static Sprite CircuitLine(float notchAt) => Get("line_" + Mathf.RoundToInt(notchAt * 100f), () =>
        {
            const int w = 512, h = 16;
            var p = new Painter(w, h);
            // 2026-11-15 試遊2：段差が「グリッチに見える」ので、まっすぐな 1 本線にした（notchAt は互換のため残すが使わない）。
            // 横に伸ばして使うので、節点の丸を描くと楕円に歪む＝描かない。両端は薄れさせて線の端をやわらかく。
            float cy = 8f;
            p.Stroke(V(0, cy, w, cy), 1.6f, Color.white);
            for (int x = 0; x < w; x++)
            {
                float edge = Mathf.Clamp01(Mathf.Min(x, w - 1 - x) / 24f);
                for (int y = 0; y < h; y++) p.Px[y * w + x].a *= edge;
            }
            return p.ToSprite(1f);
        });

        /// <summary>
        /// ロックオンのマーカー：小さな細い赤の角括弧 4 つ（薄い赤のにじみ付き）＋細いシアンの十字＋外側の 4 本の目盛り。
        /// モックの svg（viewBox -50..50）を 200px に描く。色は焼き込み済み（Image.color は白のまま使う）。
        /// </summary>
        public static Sprite Reticle() => Get("reticle", () =>
        {
            const int n = 200;
            float s = n / 100f;                                                        // モックの 1 単位 = 2px
            Vector2 P(float x, float y) => new Vector2((x + 50f) * s, (50f - y) * s);  // svg は下が +y
            var p = new Painter(n, n);
            Color red = UiTheme.Red, cy = UiTheme.Cyan;
            var corners = new[]
            {
                new[] { P(-28, -14), P(-28, -28), P(-14, -28) },
                new[] { P(14, -28), P(28, -28), P(28, -14) },
                new[] { P(28, 14), P(28, 28), P(14, 28) },
                new[] { P(-14, 28), P(-28, 28), P(-28, 14) },
            };
            foreach (var c in corners) p.Stroke(c, 7f, new Color(red.r, red.g, red.b, 0.22f)); // にじみ（drop-shadow の代わり）
            foreach (var c in corners) p.Stroke(c, 2.8f, red);
            p.Stroke(new[] { P(-8, 0), P(8, 0) }, 2f, cy);
            p.Stroke(new[] { P(0, -8), P(0, 8) }, 2f, cy);
            var tick = new Color(cy.r, cy.g, cy.b, 0.7f);
            p.Stroke(new[] { P(0, -36), P(0, -42) }, 2f, tick);
            p.Stroke(new[] { P(0, 36), P(0, 42) }, 2f, tick);
            p.Stroke(new[] { P(-36, 0), P(-42, 0) }, 2f, tick);
            p.Stroke(new[] { P(36, 0), P(42, 0) }, 2f, tick);
            return p.ToSprite();
        });
    }
}

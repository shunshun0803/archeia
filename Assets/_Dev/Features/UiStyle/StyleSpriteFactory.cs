using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.UiKit
{
    /// <summary>
    /// 方向 F1「古代石碑・紋章」のスプライトを描く。外部画像は使わず、すべて符号つき距離（SDF）から計算する。
    ///
    /// 【描き方の決まり】ゲーム本編のトゥーンに合わせ、
    ///  - 塗りは「暗い面＋明るい面」の 2 階調のベタ塗り（グラデーション・面取りの陰影・ぼかし影は使わない）
    ///  - 外周に細い暗い輪郭（#0A0D12）、内側に鈍銀の細い彫り線 1 本まで
    ///  - 形は水平・垂直の石板（隅が階段状に欠ける）。尖らせるのは先端の槍先・菱形・四芒星だけ
    /// 縁のなめらかさは距離から 1px のアルファで作る。決定的なので、焼いても実行時に生成しても同じ絵になる。
    /// 座標は texture 座標（y が上向き）。
    /// </summary>
    public static class StyleSpriteFactory
    {
        public struct Spec
        {
            public string Name;
            public int W, H;
            public int Border; // 9-slice の枠（0 なら使わない）
            public Action<Canvas> Draw;
        }

        /// <summary>焼く・読むスプライトの一覧（名前＝ファイル名）。</summary>
        public static readonly Spec[] Specs =
        {
            new Spec { Name = "stone_plate",   W = 64,  H = 64,  Border = 16, Draw = c => DrawStonePlate(c) },
            new Spec { Name = "hp_frame",      W = 64,  H = 28,  Border = 10, Draw = c => DrawSlot(c, 2) },
            new Spec { Name = "musou_frame",   W = 64,  H = 20,  Border = 8,  Draw = c => DrawSlot(c, 1) },
            new Spec { Name = "hp_cap_left",   W = 56,  H = 56,  Border = 0,  Draw = c => DrawCapLeft(c) },
            new Spec { Name = "hp_tip_right",  W = 28,  H = 44,  Border = 0,  Draw = c => DrawTipRight(c) },
            new Spec { Name = "pip_full",      W = 24,  H = 32,  Border = 0,  Draw = c => DrawPip(c, true) },
            new Spec { Name = "pip_empty",     W = 24,  H = 32,  Border = 0,  Draw = c => DrawPip(c, false) },
            new Spec { Name = "star4",         W = 40,  H = 40,  Border = 0,  Draw = c => DrawStar4(c) },
            new Spec { Name = "crest_ring",    W = 48,  H = 48,  Border = 24, Draw = c => DrawCrestRing(c) },
            new Spec { Name = "compass_disc",  W = 128, H = 128, Border = 0,  Draw = c => DrawCompassDisc(c) },
            new Spec { Name = "compass_dial",  W = 256, H = 256, Border = 0,  Draw = c => DrawCompassDial(c) },
            new Spec { Name = "compass_tip",   W = 20,  H = 36,  Border = 0,  Draw = c => DrawCompassTip(c) },
            new Spec { Name = "notice_plate",  W = 96,  H = 64,  Border = 28, Draw = c => DrawNoticePlate(c) },
            new Spec { Name = "rule_tip",      W = 20,  H = 12,  Border = 0,  Draw = c => DrawRuleTip(c) },
            new Spec { Name = "flask",         W = 40,  H = 56,  Border = 0,  Draw = c => DrawFlask(c) },
        };

        public static Spec Find(string name)
        {
            foreach (var s in Specs) if (s.Name == name) return s;
            throw new ArgumentException("unknown style sprite: " + name);
        }

        public static Texture2D CreateTexture(string name)
        {
            var spec = Find(name);
            var canvas = new Canvas(spec.W, spec.H);
            spec.Draw(canvas);
            var tex = new Texture2D(spec.W, spec.H, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = name,
            };
            tex.SetPixels(canvas.Px);
            tex.Apply();
            return tex;
        }

        public static Sprite CreateSprite(string name)
        {
            var spec = Find(name);
            var tex = CreateTexture(name);
            var border = spec.Border > 0 ? new Vector4(spec.Border, spec.Border, spec.Border, spec.Border) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, spec.W, spec.H), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        // ------------------------------------------------------------ キャンバス

        public delegate float Sdf(float x, float y);

        public sealed class Canvas
        {
            public readonly int W, H;
            public readonly Color[] Px;
            public Canvas(int w, int h) { W = w; H = h; Px = new Color[w * h]; }

            /// <summary>形（sdf）をベタ塗りする（縁は距離から 1px のアルファ）。陰影は付けない。</summary>
            public void Fill(Sdf sdf, Func<float, float, Color> color)
            {
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float a = Mathf.Clamp01(0.5f - sdf(px, py));
                    if (a <= 0f) continue;
                    Over(x, y, color(px, py), a);
                }
            }

            public void Fill(Sdf sdf, Color color) => Fill(sdf, (x, y) => color);

            /// <summary>輪郭つきで塗る：外側へ outline px 太らせた形を輪郭色で、その上に本体を塗る（本体の形は呼び出し側で内側に取る）。</summary>
            public void Solid(Sdf shape, float outline, Func<float, float, Color> color)
            {
                Fill(Grow(shape, outline), UiStyle.Outline);
                Fill(shape, color);
            }

            public void Solid(Sdf shape, float outline, Color color) => Solid(shape, outline, (x, y) => color);

            /// <summary>形の縁（内側へ offset px の位置）に沿った細い線。</summary>
            public void Line(Sdf shape, float offset, float width, Color color)
                => Fill((x, y) => Mathf.Abs(shape(x, y) + offset) - width * 0.5f, color);

            void Over(int x, int y, Color c, float cover)
            {
                int i = y * W + x;
                Color d = Px[i];
                float sa = c.a * cover;
                float oa = sa + d.a * (1f - sa);
                if (oa <= 0f) return;
                Px[i] = new Color(
                    (c.r * sa + d.r * d.a * (1f - sa)) / oa,
                    (c.g * sa + d.g * d.a * (1f - sa)) / oa,
                    (c.b * sa + d.b * d.a * (1f - sa)) / oa, oa);
            }
        }

        // ------------------------------------------------------------ 形（符号つき距離。内側が負）

        public static Sdf Box(float cx, float cy, float hw, float hh) => (x, y) =>
        {
            float qx = Mathf.Abs(x - cx) - hw, qy = Mathf.Abs(y - cy) - hh;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f);
        };

        public static Sdf Circle(float cx, float cy, float r) => (x, y) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        public static Sdf Union(Sdf a, Sdf b) => (x, y) => Mathf.Min(a(x, y), b(x, y));

        public static Sdf Grow(Sdf s, float by) => (x, y) => s(x, y) - by;

        public static Sdf Inset(Sdf s, float by) => (x, y) => s(x, y) + by;

        /// <summary>多角形（頂点を x,y の順に並べる。凹でもよい）。</summary>
        public static Sdf Poly(params float[] xy) => (x, y) =>
        {
            int n = xy.Length / 2;
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = xy[j * 2], ay = xy[j * 2 + 1], bx = xy[i * 2], by = xy[i * 2 + 1];
                float ex = bx - ax, ey = by - ay, wx = x - ax, wy = y - ay;
                float t = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float dx = wx - ex * t, dy = wy - ey * t;
                d = Mathf.Min(d, dx * dx + dy * dy);
                if (((ay > y) != (by > y)) && (x < (bx - ax) * (y - ay) / (by - ay) + ax)) inside = !inside;
            }
            d = Mathf.Sqrt(d);
            return inside ? -d : d;
        };

        /// <summary>
        /// 隅が階段状に欠けた石板。steps 段ぶん、1 段の大きさ s。
        /// 箱を (steps+1) 枚、水平方向を段ごとに狭めながら重ねた和集合（隅の段落ち＝石造建築の入隅）。
        /// </summary>
        public static Sdf Stepped(float x0, float y0, float x1, float y1, float s, int steps)
        {
            Sdf u = null;
            for (int i = 0; i <= steps; i++)
            {
                float hi = (steps - i) * s, vi = i * s;
                var b = Box((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (x1 - x0) * 0.5f - hi, (y1 - y0) * 0.5f - vi);
                u = u == null ? b : Union(u, b);
            }
            return u;
        }

        static Color Col(int rgb, float a = 1f) { var c = UiStyle.Hex(rgb); c.a = a; return c; }

        // ------------------------------------------------------------ 各スプライト

        /// <summary>HUD の石板（9-slice）。暗い面＋上の明るい面の 2 階調、外周に黒の輪郭、内側に鈍銀の彫り線。隅は 2 段の階段。</summary>
        static void DrawStonePlate(Canvas c)
        {
            var shape = Stepped(2f, 2f, c.W - 2f, c.H - 2f, 3.5f, 2);
            c.Solid(shape, 2f, (x, y) => y > c.H - 12f ? UiStyle.StoneLight : UiStyle.Stone);
            c.Line(shape, 6f, 1.2f, UiStyle.SilverDim);
        }

        /// <summary>ゲージの溝（9-slice）。暗い凹み、細い鈍銀の縁、隅は 1 段。</summary>
        static void DrawSlot(Canvas c, int step)
        {
            var shape = Stepped(2f, 2f, c.W - 2f, c.H - 2f, step * 1.5f, 1);
            c.Solid(shape, 2f, UiStyle.Slot);
            c.Line(shape, 1.2f, 1.1f, UiStyle.SilverDim);
        }

        /// <summary>HP の左端の紋章：灯守の火皿（円環の暗石台座＋火皿＋2 階調の琥珀の火種）。</summary>
        static void DrawCapLeft(Canvas c)
        {
            float cx = c.W * 0.5f, cy = c.H * 0.5f;
            var outer = Circle(cx, cy, 24f);
            c.Solid(outer, 2f, UiStyle.Stone);
            c.Line(outer, 4.5f, 1.2f, UiStyle.Silver);
            // 火皿（受け皿）
            var dish = Poly(cx - 11f, cy - 6f, cx + 11f, cy - 6f, cx + 7f, cy - 12f, cx - 7f, cy - 12f);
            c.Solid(dish, 1.3f, UiStyle.SilverDim);
            c.Fill(Box(cx, cy - 6f, 12.5f, 0.9f), UiStyle.Silver);
            // 火種（2階調の炎・面取りなし）
            var flameOuter = Poly(cx, cy + 16f, cx + 8.5f, cy + 1f, cx + 4.5f, cy - 6f, cx - 4.5f, cy - 6f, cx - 8.5f, cy + 1f);
            c.Solid(flameOuter, 1.2f, (x, y) => y > cy + 2f ? UiStyle.Amber : UiStyle.AmberDark);
            var flameCore = Poly(cx, cy + 9f, cx + 3f, cy - 1f, cx, cy - 4.5f, cx - 3f, cy - 1f);
            c.Fill(flameCore, UiStyle.AmberCore);
        }

        /// <summary>HP の右端の槍先：斜め面取りの板をやめ、細い水平の鈍銀線＋先端の蒼白菱形だけにする。</summary>
        static void DrawTipRight(Canvas c)
        {
            float cy = c.H * 0.5f;
            c.Fill(Box(c.W * 0.35f, cy, c.W * 0.35f, 0.9f), UiStyle.Silver);
            var tip = Poly(c.W - 2.5f, cy, c.W - 10.5f, cy + 5.5f, c.W - 16f, cy, c.W - 10.5f, cy - 5.5f);
            c.Solid(tip, 1.4f, (x, y) => y > cy ? UiStyle.Pale : UiStyle.PaleDark);
        }

        /// <summary>気力の菱形。full＝聖域の淡い光（上半が明るく下半が暗い 2 階調＋中心の芯）、empty＝暗い石の凹みに鈍銀の縁だけ。</summary>
        static void DrawPip(Canvas c, bool full)
        {
            float cx = c.W * 0.5f, cy = c.H * 0.5f;
            var shape = Poly(cx, 2.5f, c.W - 2.5f, cy, cx, c.H - 2.5f, 2.5f, cy);
            if (full)
            {
                c.Solid(shape, 1.8f, (x, y) => y > cy ? UiStyle.Pale : UiStyle.PaleDark);
                c.Fill(Diamond(cx, cy, 3.4f), UiStyle.PaleLight);
            }
            else
            {
                c.Fill(Grow(shape, 1.8f), UiStyle.Outline);
                c.Fill(shape, UiStyle.SlotDeep);
                c.Line(shape, 0.6f, 1.2f, UiStyle.SilverDim);
            }
        }

        /// <summary>四芒星（白の 2 階調＝実行時に Image.color で聖域光の色・琥珀などへ染める）。</summary>
        static void DrawStar4(Canvas c)
        {
            float cx = c.W * 0.5f, cy = c.H * 0.5f;
            var star = Star(cx, cy, 17f, 5.2f);
            c.Solid(star, 1.6f, (x, y) => (x - cx) + (y - cy) > 0f ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f));
        }

        /// <summary>ボタン案内の円環紋章（9-slice：幅を伸ばすと左右が半円のままの丸薬型）。暗い石＋鈍銀の細い輪。</summary>
        static void DrawCrestRing(Canvas c)
        {
            float r = c.W * 0.5f - 2f, cx = c.W * 0.5f, cy = c.H * 0.5f;
            var disc = Circle(cx, cy, r);
            c.Solid(disc, 2f, (x, y) => y > cy + r * 0.35f ? UiStyle.StoneLight : UiStyle.Stone);
            c.Line(disc, 4.5f, 1.2f, UiStyle.Silver);
        }

        /// <summary>地図の地の円盤（暗い石、輪郭だけ）。</summary>
        static void DrawCompassDisc(Canvas c)
        {
            c.Solid(Circle(c.W * 0.5f, c.H * 0.5f, c.W * 0.5f - 2f), 1.8f, UiStyle.MapGround);
        }

        /// <summary>
        /// 古石の羅針盤の外輪。内側の開口は 0.88R（NavigationView の frameR と合わせる）。
        /// 暗い石の輪＋外寄りに明るい石の帯＋鈍銀の細い線 1 本。内円は 1 本だけ（レーダーの格子は描かない）。
        /// </summary>
        static void DrawCompassDial(Canvas c)
        {
            float cx = c.W * 0.5f, cy = c.H * 0.5f, R = c.W * 0.5f - 2.5f;
            var ring = (Sdf)((x, y) =>
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                return Mathf.Max(d - R, 0.88f * (R + 2.5f) - d);
            });
            c.Solid(ring, 2.2f, UiStyle.Stone);
            c.Fill((x, y) =>
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                return Mathf.Abs(d - R * 0.955f) - R * 0.022f;
            }, UiStyle.StoneLight);
            c.Fill((x, y) =>
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                return Mathf.Abs(d - R * 0.915f) - 0.65f;
            }, UiStyle.Silver);
        }

        /// <summary>羅針盤の方位の先端（上向きの凧形。白の 2 階調＝北は聖域光・他は鈍銀に染める）。</summary>
        static void DrawCompassTip(Canvas c)
        {
            float cx = c.W * 0.5f;
            var kite = Poly(cx, c.H - 2.5f, c.W - 2.5f, c.H * 0.30f, cx, 2.5f + 4f, 2.5f, c.H * 0.30f);
            c.Solid(kite, 1.6f, (x, y) => x < cx ? Color.white : new Color(0.7f, 0.7f, 0.7f, 1f));
        }

        /// <summary>知らせの石板（9-slice）。段落ちの隅は 3 段（階段状の入隅）、上の明るい面、鈍銀の二重の彫り線。</summary>
        static void DrawNoticePlate(Canvas c)
        {
            var shape = Stepped(2f, 2f, c.W - 2f, c.H - 2f, 5f, 3);
            c.Solid(shape, 2.2f, (x, y) => y > c.H - 20f ? UiStyle.StoneLight : UiStyle.Stone);
            c.Line(shape, 9f, 1.3f, UiStyle.Silver);
        }

        /// <summary>横罫線の端の菱形（聖域光の 2 階調、輪郭つき）。</summary>
        static void DrawRuleTip(Canvas c)
        {
            float cx = c.W * 0.5f, cy = c.H * 0.5f;
            var d = Poly(2.5f, cy, cx, c.H - 2.5f, c.W - 2.5f, cy, cx, 2.5f);
            c.Solid(d, 1.4f, (x, y) => y > cy ? UiStyle.Pale : UiStyle.PaleDark);
        }

        /// <summary>回復薬：灯守の小灯籠（吊り輪・笠・暗い枠胴・中で灯る 2 階調の琥珀の火種・台座）。</summary>
        static void DrawFlask(Canvas c)
        {
            float cx = c.W * 0.5f;
            // 吊り輪
            c.Line(Circle(cx, 50.5f, 3.6f), 0f, 1.6f, UiStyle.Silver);
            // 笠
            var cap = Poly(cx - 11f, 41f, cx + 11f, 41f, cx + 6f, 47f, cx - 6f, 47f);
            c.Solid(cap, 1.5f, UiStyle.SilverDim);
            // 灯籠の胴（暗い枠）
            var body = Box(cx, 25.5f, 9.5f, 15.5f);
            c.Solid(body, 1.8f, UiStyle.SlotDeep);
            // 中で灯る琥珀の火種（2 階調）
            var flame = Poly(cx, 36.5f, cx + 6.5f, 22f, cx + 3.5f, 13.5f, cx - 3.5f, 13.5f, cx - 6.5f, 22f);
            c.Fill(flame, (x, y) => y > 22f ? UiStyle.Amber : UiStyle.AmberDark);
            var core = Poly(cx, 30f, cx + 2.6f, 20f, cx, 15.5f, cx - 2.6f, 20f);
            c.Fill(core, UiStyle.AmberCore);
            // 左右の縦鉄枠
            c.Fill(Box(cx - 9.2f, 25.5f, 0.9f, 15.5f), UiStyle.Silver);
            c.Fill(Box(cx + 9.2f, 25.5f, 0.9f, 15.5f), UiStyle.Silver);
            // 台座
            var foot = Poly(cx - 12f, 10f, cx + 12f, 10f, cx + 8f, 4.5f, cx - 8f, 4.5f);
            c.Solid(foot, 1.5f, UiStyle.SilverDim);
        }

        // ------------------------------------------------------------ 小さな形

        static Sdf Diamond(float cx, float cy, float r) => Poly(cx, cy - r, cx + r * 0.75f, cy, cx, cy + r, cx - r * 0.75f, cy);

        /// <summary>四芒星（外半径 R、くびれ r）。</summary>
        static Sdf Star(float cx, float cy, float R, float r)
        {
            var pts = new float[16];
            for (int i = 0; i < 8; i++)
            {
                float ang = Mathf.PI * 0.5f + i * Mathf.PI * 0.25f;
                float rad = (i % 2 == 0) ? R : r;
                pts[i * 2] = cx + Mathf.Cos(ang) * rad;
                pts[i * 2 + 1] = cy + Mathf.Sin(ang) * rad;
            }
            return Poly(pts);
        }
    }
}

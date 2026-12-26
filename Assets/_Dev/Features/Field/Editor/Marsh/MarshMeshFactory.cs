using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」の小物のメッシュをコードで作る（枯れ木・大樹・葦・睡蓮・根・巨獣の肋骨・切り株・板の道・水車・朽ちた舟）。
    /// 作ったメッシュは <see cref="Dir"/> にアセットとして保存し、シーンの小物はそれを共有する（同じ形を何百本も置いても軽い）。
    ///
    /// 【なぜコードで作るか】手持ちの ToonScapes は明るい春の島の素材で、白い枯れ木・葦・骨のような「不気味で重い沼」の物が無い。
    ///   購入はしない方針（2026-10-13）なので、形をコードで組み、色は頂点カラーに焼き込む（シェーダー Tinker/MarshProp）。
    /// 【頂点カラーの約束】RGB＝色、A＝揺れの重み（0＝動かない、1＝葦の穂先のように大きく揺れる）。
    /// 【種固定】形は種（seed）で決まる＝何度作り直しても同じ形（シーンの配置もそのまま使える）。
    /// </summary>
    internal static class MarshMeshFactory
    {
        public const string Dir = "Assets/_Dev/Environment/Chapter3/Meshes/";

        // ---------------------------------------------------------------- 色
        static readonly Color Bone = new Color(0.80f, 0.78f, 0.71f);       // 白骨の木・骨
        static readonly Color BoneShade = new Color(0.52f, 0.50f, 0.45f);  // 骨のくすみ
        static readonly Color WaterStain = new Color(0.20f, 0.19f, 0.16f); // 水に浸かっていた所の黒ずみ
        static readonly Color DarkBark = new Color(0.17f, 0.14f, 0.11f);   // 根・切り株
        static readonly Color WetWood = new Color(0.23f, 0.18f, 0.13f);    // 板・舟
        static readonly Color ReedBase = new Color(0.08f, 0.10f, 0.05f);
        static readonly Color ReedTip = new Color(0.34f, 0.30f, 0.18f);    // 枯れた穂先（明るいと霧の中で白く浮いた）
        static readonly Color Cattail = new Color(0.22f, 0.13f, 0.08f);
        static readonly Color LilyDark = new Color(0.09f, 0.16f, 0.09f);
        static readonly Color LilyLight = new Color(0.18f, 0.27f, 0.13f);
        static readonly Color PaleFlower = new Color(0.86f, 0.80f, 0.82f);

        // ---------------------------------------------------------------- 全部作る

        /// <summary>全部の形を作って保存し、名前で引ける表を返す。</summary>
        public static Dictionary<string, Mesh> BuildAll()
        {
            var d = new Dictionary<string, Mesh>();
            void Put(Mesh m) => d[m.name] = Save(m);
            for (int i = 0; i < 6; i++) Put(DeadTree("Marsh_DeadTree_" + i, 100 + i, 7f + i * 0.9f, 4 + i % 3));
            for (int i = 0; i < 3; i++) Put(Snag("Marsh_Snag_" + i, 200 + i, 3.5f + i * 1.6f));
            for (int i = 0; i < 2; i++) Put(GiantTree("Marsh_GiantTree_" + i, 300 + i));
            for (int i = 0; i < 3; i++) Put(Reeds("Marsh_Reeds_" + i, 400 + i, 24 + i * 8));
            for (int i = 0; i < 2; i++) Put(Lilies("Marsh_Lilies_" + i, 500 + i));
            for (int i = 0; i < 3; i++) Put(RootArch("Marsh_Root_" + i, 600 + i));
            Put(Ribcage("Marsh_Ribcage", 700));
            for (int i = 0; i < 2; i++) Put(Stump("Marsh_Stump_" + i, 800 + i));
            for (int i = 0; i < 3; i++) Put(Boardwalk("Marsh_Boardwalk_" + i, 900 + i, i == 2));
            Put(WaterWheel("Marsh_WaterWheel"));
            Put(RuinWall("Marsh_Wall_Full", 1100, 3.6f, 0f));
            Put(RuinWall("Marsh_Wall_Broken", 1101, 3.6f, 0.75f));
            Put(RuinWall("Marsh_Wall_Low", 1102, 1.4f, 0.5f));
            Put(Flume("Marsh_Flume", 1200));
            Put(Chimney("Marsh_Chimney", 1300));
            Put(ChimneyCore("Marsh_ChimneyCore"));
            Put(BoatWreck("Marsh_BoatWreck", 1000));
            AssetDatabase.SaveAssets();
            return d;
        }

        // ---------------------------------------------------------------- 木

        /// <summary>
        /// 白骨のような枯れ木：曲がった幹から上の方で枝が 3〜6 本、枝からさらに小枝。葉は無い。
        /// 幹の根元 1.2m は水に浸かっていた黒ずみ（沼の水位の跡）。
        /// </summary>
        static Mesh DeadTree(string name, int seed, float height, int branches)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            float baseR = height * 0.045f;
            var trunk = Wander(rng, Vector3.zero, Vector3.up, height, 9, 0.22f);
            mb.Tube(trunk, i => Mathf.Lerp(baseR, baseR * 0.18f, i), t => TreeColor(t * height), 7);
            for (int b = 0; b < branches; b++)
            {
                float at = Mathf.Lerp(0.42f, 0.86f, b / (float)Mathf.Max(1, branches - 1)) + Rand(rng, -0.04f, 0.04f);
                Vector3 start = Along(trunk, at);
                float yaw = b * 137.5f + Rand(rng, -25f, 25f);
                // 幹から外へ 35〜60° 倒した向き（真上を、水平な横軸のまわりに回す）。
                Vector3 dir = (Quaternion.AngleAxis(-Rand(rng, 35f, 60f), Vector3.Cross(Vector3.up, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward)) * Vector3.up).normalized;
                float len = height * Rand(rng, 0.28f, 0.45f) * (1.1f - at * 0.5f);
                float r0 = Mathf.Lerp(baseR, baseR * 0.18f, at) * 0.8f;
                Branch(mb, rng, start, dir, len, r0, 2);
            }
            return mb.Build(name);
        }

        /// <summary>枝（再帰）。曲がりながら伸び、先で 1〜2 本に分かれる。上向きに少し反る（枯れ木の指のような形）。</summary>
        static void Branch(Builder mb, System.Random rng, Vector3 start, Vector3 dir, float len, float r0, int depth)
        {
            var pts = Wander(rng, start, dir, len, 6, 0.35f, upBias: 0.12f);
            mb.Tube(pts, i => Mathf.Lerp(r0, r0 * 0.12f, i), t => Bone * Mathf.Lerp(0.95f, 1.05f, t), 5);
            if (depth <= 0) return;
            int kids = 1 + rng.Next(2);
            for (int k = 0; k < kids; k++)
            {
                float at = Rand(rng, 0.45f, 0.85f);
                Vector3 p = Along(pts, at);
                Vector3 d = Quaternion.AngleAxis(Rand(rng, -55f, 55f), Vector3.up) * Quaternion.AngleAxis(Rand(rng, -30f, 30f), Vector3.right) * dir;
                Branch(mb, rng, p, (d + Vector3.up * 0.3f).normalized, len * Rand(rng, 0.4f, 0.6f), r0 * 0.55f, depth - 1);
            }
        }

        /// <summary>折れた幹だけの枯れ木（沼から突き出た杭のような姿）。先はぎざぎざ。</summary>
        static Mesh Snag(string name, int seed, float height)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            float r = height * 0.07f;
            var trunk = Wander(rng, Vector3.zero, Vector3.up, height, 6, 0.18f);
            mb.Tube(trunk, i => Mathf.Lerp(r, r * 0.55f, i), t => TreeColor(t * height), 7, jaggedTop: 0.5f, rng: rng);
            // 折れ残った太い枝の根元 1〜2 本。
            for (int b = 0; b < 2; b++)
            {
                Vector3 s = Along(trunk, Rand(rng, 0.5f, 0.8f));
                Vector3 d = (Quaternion.Euler(0f, rng.Next(360), 0f) * new Vector3(1f, 0.6f, 0f)).normalized;
                mb.Tube(new[] { s, s + d * height * 0.18f }, i => Mathf.Lerp(r * 0.5f, r * 0.3f, i), _ => Bone, 5);
            }
            return mb.Build(name);
        }

        /// <summary>
        /// 白骨の森の目印になる大樹（高さ 22m 前後＝霧の上に梢が出る）。根が地面へ張り出し、太い枝が大きく広がる。
        /// </summary>
        static Mesh GiantTree(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float height = 22f;
            const float baseR = 1.3f;
            var trunk = Wander(rng, Vector3.zero, Vector3.up, height, 12, 0.14f);
            mb.Tube(trunk, i => Mathf.Lerp(baseR, 0.18f, Mathf.Pow(i, 0.8f)), t => TreeColor(t * height), 10);
            // 張り出す根：幹の根元から外へ、地面の下へ潜る弧。
            for (int i = 0; i < 7; i++)
            {
                float a = i * 360f / 7f + Rand(rng, -15f, 15f);
                Vector3 o = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Vector3 p0 = new Vector3(0f, 1.6f, 0f) + o * 0.6f;
                Vector3 p1 = o * Rand(rng, 2.2f, 3.2f) + Vector3.up * Rand(rng, 0.6f, 1.2f);
                Vector3 p2 = o * Rand(rng, 4.5f, 6.5f) + Vector3.down * 0.6f;
                mb.Tube(Bezier(p0, p1, p2, 8), t => Mathf.Lerp(0.55f, 0.12f, t), t => Color.Lerp(BoneShade, WaterStain, t), 6);
            }
            for (int b = 0; b < 7; b++)
            {
                float at = Mathf.Lerp(0.38f, 0.9f, b / 6f);
                Vector3 start = Along(trunk, at);
                float yaw = b * 137.5f;
                Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 dir = (side + Vector3.up * Rand(rng, 0.5f, 1.1f)).normalized;
                Branch(mb, rng, start, dir, Rand(rng, 6f, 9f) * (1.15f - at * 0.4f), Mathf.Lerp(baseR, 0.18f, at) * 0.7f, 3);
            }
            return mb.Build(name);
        }

        static Color TreeColor(float heightM)
        {
            // 根元 1.2m は水の跡で黒ずむ → 1.2〜2m で白骨色へ移る → 上は骨の白（少しくすみを混ぜる）。
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 2.2f, heightM));
            return Color.Lerp(WaterStain, Color.Lerp(BoneShade, Bone, Mathf.Clamp01(heightM / 6f)), k);
        }

        // ---------------------------------------------------------------- 葦・睡蓮

        /// <summary>
        /// 葦の株：半径 0.7m に細い葉を何本も（根元が太く先が細い、外へしなる両面の板）＋ガマの穂を数本。
        /// 頂点カラーの A＝高さの割合（穂先ほど風で揺れる）。
        /// </summary>
        static Mesh Reeds(string name, int seed, int blades)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            for (int i = 0; i < blades; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f);
                float rr = Mathf.Sqrt((float)rng.NextDouble()) * 0.7f;
                Vector3 root = new Vector3(Mathf.Cos(a) * rr, -0.15f, Mathf.Sin(a) * rr);
                Vector3 lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rand(rng, 0.05f, 0.35f) + new Vector3(Rand(rng, -0.1f, 0.1f), 0f, Rand(rng, -0.1f, 0.1f));
                float len = Rand(rng, 1.3f, 2.4f);
                mb.Blade(root, lean, len, Rand(rng, 0.035f, 0.06f), Rand(rng, 0f, 360f), ReedBase, Color.Lerp(ReedTip, ReedBase, Rand(rng, 0f, 0.4f)));
            }
            int tails = 3 + rng.Next(3);
            for (int i = 0; i < tails; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f);
                Vector3 root = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rand(rng, 0f, 0.4f) + Vector3.down * 0.15f;
                float h = Rand(rng, 1.8f, 2.5f);
                Vector3 top = root + new Vector3(Rand(rng, -0.15f, 0.15f), h, Rand(rng, -0.15f, 0.15f));
                mb.Tube(new[] { root, top }, t => Mathf.Lerp(0.018f, 0.01f, t), _ => ReedBase, 4, swayFrom: 0f, swayTo: 1f);
                Vector3 headA = Vector3.Lerp(root, top, 0.72f), headB = Vector3.Lerp(root, top, 0.9f);
                mb.Tube(new[] { headA, headB }, _ => 0.045f, _ => Cattail, 6, swayFrom: 0.72f, swayTo: 0.9f, capEnds: true);
            }
            return mb.Build(name);
        }

        /// <summary>睡蓮の葉のかたまり（切れ込みのある円い葉 6〜10 枚＋白い花 0〜2）。水面の高さ＝原点。</summary>
        static Mesh Lilies(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            int pads = 6 + rng.Next(5);
            for (int i = 0; i < pads; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f);
                Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rand(rng, 0f, 1.8f) + Vector3.up * Rand(rng, 0.01f, 0.04f);
                mb.Pad(c, Rand(rng, 0.3f, 0.7f), Rand(rng, 0f, 360f), Color.Lerp(LilyDark, LilyLight, (float)rng.NextDouble()));
            }
            int flowers = rng.Next(3);
            for (int i = 0; i < flowers; i++)
            {
                Vector3 c = new Vector3(Rand(rng, -1.2f, 1.2f), 0.05f, Rand(rng, -1.2f, 1.2f));
                for (int p = 0; p < 6; p++)
                {
                    float yaw = p * 60f;
                    mb.Blade(c, Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.35f, 0f, 0f), 0.16f, 0.07f, yaw + 90f, PaleFlower, PaleFlower * 1.1f, sway: false, segs: 2);
                }
            }
            return mb.Build(name);
        }

        // ---------------------------------------------------------------- 根・骨・切り株

        /// <summary>沼から突き出てまた潜る太い根の弧（白骨の森の地面・道の脇）。</summary>
        static Mesh RootArch(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            float span = Rand(rng, 3.5f, 6f), h = Rand(rng, 1.2f, 2.6f);
            Vector3 a = new Vector3(-span * 0.5f, -0.6f, 0f), b = new Vector3(span * 0.5f, -0.6f, Rand(rng, -1f, 1f));
            Vector3 mid = (a + b) * 0.5f + Vector3.up * h * 1.6f + Vector3.forward * Rand(rng, -0.8f, 0.8f);
            float r = Rand(rng, 0.22f, 0.34f);
            mb.Tube(Bezier(a, mid, b, 12), t => r * (1f - 0.35f * Mathf.Sin(t * Mathf.PI)), t => Color.Lerp(DarkBark, BoneShade, Mathf.Sin(t * Mathf.PI) * 0.6f), 7);
            // 小さな枝根。
            mb.Tube(Bezier(Vector3.Lerp(a, mid, 0.5f), Vector3.Lerp(a, mid, 0.5f) + new Vector3(-0.6f, 0.4f, 0.8f), new Vector3(a.x - 0.5f, -0.4f, 1.6f), 6), t => Mathf.Lerp(r * 0.5f, r * 0.2f, t), _ => DarkBark, 5);
            return mb.Build(name);
        }

        /// <summary>
        /// 巨獣の肋骨（白骨の森の目印）：背骨が地面すれすれに 16m 伸び、そこから 9 対の肋骨が地面へ弧を描いて刺さる。
        /// 半分埋まった姿で置く（原点＝地面）。間を歩いてくぐれる大きさ（肋骨の頂点 4〜6m）。
        /// </summary>
        static Mesh Ribcage(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float length = 16f;
            var spine = new List<Vector3>();
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                spine.Add(new Vector3(Mathf.Sin(t * 2.4f) * 0.8f, 4.6f + Mathf.Sin(t * Mathf.PI) * 1.4f - t * 2.4f, -length * 0.5f + t * length));
            }
            mb.Tube(spine.ToArray(), t => Mathf.Lerp(0.45f, 0.18f, t), t => Color.Lerp(Bone, BoneShade, t * 0.6f), 8);
            // 背骨の節（ごつごつ）。
            for (int i = 1; i < spine.Count - 1; i += 2)
                mb.Tube(new[] { spine[i] + Vector3.down * 0.1f, spine[i] + Vector3.up * 0.7f }, t => Mathf.Lerp(0.22f, 0.06f, t), _ => Bone, 5);
            for (int i = 0; i < 9; i++)
            {
                float t = Mathf.Lerp(0.08f, 0.82f, i / 8f);
                Vector3 s = Along(spine.ToArray(), t);
                float span = Mathf.Lerp(3.8f, 2.4f, t) * Rand(rng, 0.9f, 1.1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (i == 6 && side == 1) continue; // 1 本折れて欠けている
                    Vector3 mid = s + new Vector3(side * span * 1.15f, 0.6f, -0.6f);
                    Vector3 end = new Vector3(s.x + side * span, -0.8f, s.z - 1.6f + Rand(rng, -0.3f, 0.3f));
                    float rr = Mathf.Lerp(0.26f, 0.16f, t);
                    mb.Tube(Bezier(s, mid, end, 12), u => Mathf.Lerp(rr, rr * 0.45f, u), u => Color.Lerp(Bone, BoneShade, u * 0.8f), 6);
                }
            }
            return mb.Build(name);
        }

        /// <summary>朽ちた切り株（低い幹＋ぎざぎざの上面＋張り出す根）。</summary>
        static Mesh Stump(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            float h = Rand(rng, 0.8f, 1.5f), r = Rand(rng, 0.45f, 0.7f);
            mb.Tube(new[] { Vector3.down * 0.4f, Vector3.up * h * 0.5f, Vector3.up * h }, t => Mathf.Lerp(r * 1.15f, r, t), t => Color.Lerp(WaterStain, BoneShade, t), 9, jaggedTop: 0.45f, rng: rng);
            for (int i = 0; i < 5; i++)
            {
                Vector3 o = Quaternion.Euler(0f, i * 72f + Rand(rng, -20f, 20f), 0f) * Vector3.forward;
                mb.Tube(Bezier(o * r * 0.6f + Vector3.up * 0.35f, o * r * 1.6f + Vector3.up * 0.25f, o * r * 2.6f + Vector3.down * 0.4f, 6), t => Mathf.Lerp(r * 0.32f, r * 0.08f, t), _ => DarkBark, 5);
            }
            return mb.Build(name);
        }

        // ---------------------------------------------------------------- 板の道・水車・舟

        /// <summary>
        /// 板の道の 1 区画（長さ 4m・幅 2.6m）：横板（隙間あり・少しずつ傾く）＋下の桁 2 本＋四隅の杭（下へ 2m、沼の底へ刺さる）。
        /// broken＝板が何枚か抜け、端が落ちかけている（飾りの区画）。原点＝床の上面の中央、+Z が道の向き。
        /// </summary>
        static Mesh Boardwalk(string name, int seed, bool broken)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float len = 4f, width = 2.6f, plank = 0.28f, gap = 0.06f;
            int n = Mathf.FloorToInt(len / (plank + gap));
            for (int i = 0; i < n; i++)
            {
                if (broken && (i == 3 || i == 4 || i == 9)) continue;
                float z = -len * 0.5f + (i + 0.5f) * (plank + gap);
                float w = width * Rand(rng, 0.92f, 1.04f);
                var c = WetWood * Rand(rng, 0.8f, 1.2f);
                var rot = Quaternion.Euler(Rand(rng, -2f, 2f), Rand(rng, -2.5f, 2.5f), Rand(rng, -2.5f, 2.5f) + (broken && i > 8 ? -9f : 0f));
                mb.Box(new Vector3(Rand(rng, -0.06f, 0.06f), -0.04f, z), new Vector3(w, 0.07f, plank), rot, c);
            }
            for (int s = -1; s <= 1; s += 2)
                mb.Box(new Vector3(s * width * 0.36f, -0.16f, 0f), new Vector3(0.16f, 0.16f, len), Quaternion.identity, WetWood * 0.7f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    float top = Rand(rng, 0.0f, 0.5f);
                    mb.Tube(new[] { new Vector3(x * width * 0.46f, -2.2f, z * len * 0.46f), new Vector3(x * width * 0.46f, top, z * len * 0.46f) }, _ => 0.1f, t => Color.Lerp(WaterStain, WetWood, t), 6, jaggedTop: 0.12f, rng: rng);
                }
            return mb.Build(name);
        }

        /// <summary>止水の水車場の水車（直径 8m）：2 枚の輪＋12 本の腕＋16 枚の羽根板＋軸。原点＝軸の中心、軸は X 方向。</summary>
        static Mesh WaterWheel(string name)
        {
            var mb = new Builder();
            const float R = 4f;
            const int ring = 40;
            for (int side = -1; side <= 1; side += 2)
            {
                var pts = new Vector3[ring + 1];
                for (int i = 0; i <= ring; i++)
                {
                    float a = i * Mathf.PI * 2f / ring;
                    pts[i] = new Vector3(side * 0.7f, Mathf.Sin(a) * R, Mathf.Cos(a) * R);
                }
                mb.Tube(pts, _ => 0.13f, _ => WetWood * 0.9f, 6);
                for (int s = 0; s < 12; s++)
                {
                    float a = s * Mathf.PI * 2f / 12f;
                    mb.Box(new Vector3(side * 0.7f, Mathf.Sin(a) * R * 0.5f, Mathf.Cos(a) * R * 0.5f), new Vector3(0.14f, 0.18f, R), Quaternion.Euler(-a * Mathf.Rad2Deg, 0f, 0f), WetWood);
                }
            }
            for (int p = 0; p < 16; p++)
            {
                float a = p * Mathf.PI * 2f / 16f;
                Vector3 c = new Vector3(0f, Mathf.Sin(a) * (R - 0.35f), Mathf.Cos(a) * (R - 0.35f));
                if (p == 5 || p == 11) continue; // 欠けた羽根
                mb.Box(c, new Vector3(1.5f, 0.07f, 0.8f), Quaternion.Euler(-a * Mathf.Rad2Deg, 0f, 0f), WetWood * Mathf.Lerp(0.8f, 1.1f, (p % 3) / 2f));
            }
            mb.Tube(new[] { new Vector3(-1.5f, 0f, 0f), new Vector3(1.5f, 0f, 0f) }, _ => 0.3f, _ => DarkBark, 10, capEnds: true);
            return mb.Build(name);
        }

        /// <summary>朽ちた渡し舟（竜骨＋肋材＋舷側の板 2 枚が残った骨組み）。半分沈めて置く。原点＝竜骨の中央、+Z が舳先。</summary>
        static Mesh BoatWreck(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float L = 7f;
            var keel = new Vector3[9];
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                keel[i] = new Vector3(0f, Mathf.Pow(Mathf.Abs(t - 0.5f) * 2f, 3f) * 1.1f, -L * 0.5f + t * L);
            }
            mb.Tube(keel, _ => 0.14f, _ => WetWood * 0.8f, 6);
            for (int i = 1; i < 8; i++)
            {
                float t = i / 8f;
                float half = Mathf.Sin(t * Mathf.PI) * 1.4f;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (rng.NextDouble() < 0.2) continue; // 抜け落ちた肋材
                    Vector3 k = keel[i];
                    mb.Tube(Bezier(k, k + new Vector3(s * half, 0.2f, 0f), k + new Vector3(s * half * 1.15f, 1.3f, 0f), 7), u => Mathf.Lerp(0.09f, 0.06f, u), u => Color.Lerp(WaterStain, WetWood, u), 5);
                }
            }
            // 残った舷側の板（片側だけ 2 枚）。
            for (int b = 0; b < 2; b++)
                mb.Box(new Vector3(1.45f, 0.75f + b * 0.32f, -0.3f), new Vector3(0.06f, 0.26f, L * 0.62f - b * 1.4f), Quaternion.Euler(0f, 0f, -12f), WetWood);
            return mb.Build(name);
        }

        // ---------------------------------------------------------------- 石垣・樋

        static readonly Color StoneDark = new Color(0.24f, 0.25f, 0.23f);
        static readonly Color StoneLight = new Color(0.36f, 0.37f, 0.33f);
        static readonly Color Moss = new Color(0.16f, 0.22f, 0.11f);

        /// <summary>
        /// 崩れた石垣の 1 区画（長さ 4m・厚さ 0.8m・高さ height）。石を 1 個ずつ箱で積む（大きさ・ずれ・色をばらつかせる）。
        /// broken＞0 で上の縁が崩れる（真ん中あたりが V 字に欠ける）。上の段ほど苔の色。原点＝底の中央、長さは X 方向。
        /// 【なぜ】ToonScapes の石垣は月明かりで青く光り、伸ばすと巨大な積み木に見えた（水車小屋）。暗い苔むした石を自前で積む。
        /// </summary>
        static Mesh RuinWall(string name, int seed, float height, float broken)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float length = 4f, depth = 0.8f, rowH = 0.42f;
            int rows = Mathf.CeilToInt(height / rowH);
            float breachAt = Rand(rng, 0.3f, 0.7f) * length - length * 0.5f;
            for (int r = 0; r < rows; r++)
            {
                float x = -length * 0.5f + (r % 2 == 0 ? 0f : -0.35f); // 段ごとに目地をずらす
                while (x < length * 0.5f)
                {
                    float w = Rand(rng, 0.55f, 1.05f);
                    float x0 = Mathf.Max(x, -length * 0.5f), x1 = Mathf.Min(x + w, length * 0.5f);
                    x += w;
                    if (x1 - x0 < 0.15f) continue;
                    float cx = (x0 + x1) * 0.5f;
                    // 崩れ：その位置の残りの高さ（V 字の欠け＋ばらつき）より上の石は無い。
                    float keep = height * (1f - broken * Mathf.Clamp01(1f - Mathf.Abs(cx - breachAt) / (length * 0.45f))) - Rand(rng, 0f, broken * 0.6f);
                    float y = r * rowH;
                    if (y + rowH * 0.5f > keep) continue;
                    float t = y / Mathf.Max(0.1f, height);
                    var col = Color.Lerp(StoneDark, StoneLight, (float)rng.NextDouble());
                    col = Color.Lerp(col, Moss, Mathf.Clamp01(t * 0.6f + (float)rng.NextDouble() * 0.25f) * 0.7f);
                    var rot = Quaternion.Euler(Rand(rng, -2f, 2f), Rand(rng, -3f, 3f), Rand(rng, -2.5f, 2.5f));
                    mb.Box(new Vector3(cx, y + rowH * 0.5f, Rand(rng, -0.05f, 0.05f)), new Vector3(x1 - x0 - 0.04f, rowH - 0.03f, depth * Rand(rng, 0.9f, 1f)), rot, col);
                }
            }
            return mb.Build(name);
        }

        /// <summary>
        /// 水車へ水を運んでいた木の樋（長さ 14m の U 字の溝＋4 本の脚）。原点＝溝の底の手前端、+Z へ伸びる。脚は下へ 9m（地面・沼底に刺さる）。
        /// 手前（水車の側）の 1.5m は板が落ちて垂れ下がる。
        /// </summary>
        static Mesh Flume(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float len = 14f;
            mb.Box(new Vector3(0f, -0.05f, len * 0.5f + 0.75f), new Vector3(1.1f, 0.1f, len - 1.5f), Quaternion.identity, WetWood);
            for (int s = -1; s <= 1; s += 2)
                mb.Box(new Vector3(s * 0.55f, 0.25f, len * 0.5f + 0.4f), new Vector3(0.1f, 0.6f, len - 0.8f), Quaternion.identity, WetWood * 0.85f);
            mb.Box(new Vector3(0f, -0.45f, 0.6f), new Vector3(1.0f, 0.08f, 1.6f), Quaternion.Euler(28f, 0f, 4f), WetWood * 0.9f); // 垂れ下がった板
            for (int i = 0; i < 4; i++)
            {
                float z = 2.5f + i * 3.6f;
                for (int s = -1; s <= 1; s += 2)
                    mb.Tube(new[] { new Vector3(s * 0.6f, -9f, z), new Vector3(s * 0.6f, -0.1f, z) }, _ => 0.12f, t => Color.Lerp(WaterStain, WetWood, t), 6);
                mb.Box(new Vector3(0f, -1.2f - (i % 2) * 1.5f, z), new Vector3(1.4f, 0.12f, 0.12f), Quaternion.Euler(0f, 0f, Rand(rng, -14f, 14f)), WetWood * 0.8f); // 筋交い
            }
            return mb.Build(name);
        }

        // ---------------------------------------------------------------- 霧の炉の煙突

        const float ChimneyHeight = 30f;

        /// <summary>煙突の外壁の半径（高さ y で）：根元 4.4m → 頂 1.9m、頂の 1.6m は冠として外へ張り出す。</summary>
        static float ChimneyRadius(float y)
        {
            float r = Mathf.Lerp(4.4f, 1.9f, Mathf.Pow(Mathf.Clamp01(y / ChimneyHeight), 0.8f));
            if (y > ChimneyHeight - 1.6f) r += 0.7f;
            return r;
        }

        /// <summary>
        /// 霧の炉の煙突（高さ 30m）：石を 1 個ずつ環に積んだ先細りの塔。南（-Z）の面に縦の裂け目が 3 本あり、
        /// 中の赤い炉の光（<see cref="ChimneyCore"/>）が漏れて見える。根元に 4 本の控え壁、頂に冠と外へ反る 4 本の角。
        /// 上ほど煤で黒い。原点＝底の中心。
        /// 【なぜ】箱を 4 段重ねた形は遠目にただの柱で、何の建物か分からなかった。
        /// </summary>
        static Mesh Chimney(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new Builder();
            const float rowH = 0.62f;
            int rows = Mathf.CeilToInt(ChimneyHeight / rowH);
            for (int row = 0; row < rows; row++)
            {
                float y = row * rowH;
                float r = ChimneyRadius(y + rowH * 0.5f);
                int count = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * r / 0.95f));
                float offset = row % 2 == 0 ? 0f : 0.5f; // 段ごとに目地をずらす
                for (int i = 0; i < count; i++)
                {
                    float a = (i + offset) / count * Mathf.PI * 2f;
                    float deg = a * Mathf.Rad2Deg;
                    // 南（-Z＝270°）の 3 本の縦の裂け目（高さ 4〜26m）。所々は石が欠けただけの穴。
                    float fromSouth = Mathf.Abs(Mathf.DeltaAngle(deg, 270f));
                    bool slit = y > 4f && y < 26f && (fromSouth < 4.5f || Mathf.Abs(fromSouth - 28f) < 3.5f && y > 8f && y < 20f);
                    if (slit || rng.NextDouble() < 0.025) continue;
                    Vector3 pos = new Vector3(Mathf.Cos(a) * r, y + rowH * 0.5f, Mathf.Sin(a) * r);
                    float yaw = Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg; // 箱の X を円の接線へ
                    float w = 2f * Mathf.PI * r / count;
                    float soot = Mathf.Clamp01(y / ChimneyHeight);
                    var col = Color.Lerp(Color.Lerp(StoneDark, StoneLight, (float)rng.NextDouble()), new Color(0.08f, 0.07f, 0.07f), soot * 0.75f);
                    if (y < 2.5f) col = Color.Lerp(col, Moss, 0.5f);
                    mb.Box(pos, new Vector3(w - 0.05f, rowH - 0.04f, 0.9f), Quaternion.Euler(Rand(rng, -1.5f, 1.5f), yaw + Rand(rng, -2f, 2f), Rand(rng, -1.5f, 1.5f)), col);
                }
            }
            // 根元の控え壁（北東・北西・南東・南西、高さ 9m の先細りの壁）。
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int k = 0; k < 6; k++)
                {
                    float y = k * 1.5f;
                    float reach = Mathf.Lerp(2.6f, 0.6f, k / 5f);
                    float yaw = Mathf.Atan2(-o.z, o.x) * Mathf.Rad2Deg;
                    mb.Box(o * (ChimneyRadius(y) + reach * 0.5f) + Vector3.up * (y + 0.75f), new Vector3(reach, 1.46f, 1.3f), Quaternion.Euler(0f, yaw, 0f), Color.Lerp(StoneDark, Moss, k == 0 ? 0.5f : 0.1f));
                }
            }
            // 頂の 4 本の角（外へ反る黒い石の爪）。
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 20f) * Mathf.Deg2Rad;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 b0 = o * ChimneyRadius(ChimneyHeight) + Vector3.up * (ChimneyHeight - 0.4f);
                mb.Tube(Bezier(b0, b0 + o * 0.6f + Vector3.up * 2.2f, b0 + o * 2.0f + Vector3.up * 3.6f, 6), t => Mathf.Lerp(0.42f, 0.05f, t), _ => new Color(0.07f, 0.06f, 0.06f), 6);
            }
            return mb.Build(name);
        }

        /// <summary>煙突の中の炉の光：外壁の内側（半径 0.82 倍）を通る先細りの管。光る材質（MarshEmber.mat）で描く。</summary>
        static Mesh ChimneyCore(string name)
        {
            var mb = new Builder();
            var pts = new Vector3[11];
            for (int i = 0; i <= 10; i++) pts[i] = Vector3.up * (ChimneyHeight - 0.5f) * i / 10f;
            mb.Tube(pts, t => ChimneyRadius(t * ChimneyHeight) * 0.82f - 0.4f, _ => Color.white, 14, capEnds: true);
            return mb.Build(name);
        }

        // ---------------------------------------------------------------- 線の道具

        internal static float Rand(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>start から dir へ length だけ、曲がりながら進む点の列（枝や幹の芯）。upBias で上へ反らせる。</summary>
        internal static Vector3[] Wander(System.Random rng, Vector3 start, Vector3 dir, float length, int segs, float bend, float upBias = 0f)
        {
            var pts = new Vector3[segs + 1];
            pts[0] = start;
            Vector3 d = dir.normalized;
            float step = length / segs;
            for (int i = 1; i <= segs; i++)
            {
                d = (d + new Vector3(Rand(rng, -bend, bend), Rand(rng, -bend, bend) * 0.5f + upBias, Rand(rng, -bend, bend))).normalized;
                pts[i] = pts[i - 1] + d * step;
            }
            return pts;
        }

        internal static Vector3 Along(Vector3[] pts, float t)
        {
            float f = Mathf.Clamp01(t) * (pts.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(f), pts.Length - 2);
            return Vector3.Lerp(pts[i], pts[i + 1], f - i);
        }

        internal static Vector3[] Bezier(Vector3 a, Vector3 b, Vector3 c, int segs)
        {
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                pts[i] = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
            }
            return pts;
        }

        // ---------------------------------------------------------------- 保存

        static Mesh Save(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Environment/Chapter3")) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter3");
            if (!AssetDatabase.IsValidFolder(Dir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter3", "Meshes");
            string path = Dir + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            // 中身だけ入れ替える（GUID を保つ＝シーンの参照が切れない）。
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetColors(mesh.colors);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ---------------------------------------------------------------- 形の組み立て

        /// <summary>頂点・法線・頂点カラー・三角形を積み上げる道具（管・葉・円い葉・箱・塊）。第 4 章の密林（JungleMeshFactory）も使う。</summary>
        internal sealed class Builder
        {
            readonly List<Vector3> _v = new();
            readonly List<Vector3> _n = new();
            readonly List<Color> _c = new();
            readonly List<int> _t = new();

            /// <summary>
            /// 点の列に沿った管（太さ radius(t)・色 color(t)、t は 0..1）。断面の向きは前の断面から少しずつ回して決める
            /// （平行移動の枠＝ねじれない）。jaggedTop＞0 で先端の断面をぎざぎざに（折れた幹）。A＝揺れの重み（swayFrom→swayTo）。
            /// </summary>
            public void Tube(Vector3[] pts, System.Func<float, float> radius, System.Func<float, Color> color, int sides,
                float jaggedTop = 0f, System.Random rng = null, float swayFrom = 0f, float swayTo = 0f, bool capEnds = false)
            {
                int start = _v.Count;
                Vector3 tangent = (pts[1] - pts[0]).normalized;
                Vector3 normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
                for (int i = 0; i < pts.Length; i++)
                {
                    float t = i / (float)(pts.Length - 1);
                    Vector3 tg = i == 0 ? pts[1] - pts[0] : i == pts.Length - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1];
                    tg.Normalize();
                    normal = Vector3.ProjectOnPlane(normal, tg).normalized; // 前の枠をこの接線に合わせて回す
                    Vector3 binormal = Vector3.Cross(tg, normal);
                    float r = Mathf.Max(0.004f, radius(t));
                    var col = color(t);
                    col.a = Mathf.Lerp(swayFrom, swayTo, t);
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                        Vector3 p = pts[i] + dir * r;
                        if (jaggedTop > 0f && i == pts.Length - 1 && rng != null) p += tg * (float)rng.NextDouble() * jaggedTop * (s % 2 == 0 ? 1f : 0.3f);
                        _v.Add(p);
                        _n.Add(dir);
                        _c.Add(col);
                    }
                }
                for (int i = 0; i < pts.Length - 1; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = start + i * sides + s, b = start + i * sides + (s + 1) % sides;
                        int c = a + sides, d = b + sides;
                        _t.Add(a); _t.Add(b); _t.Add(c);
                        _t.Add(b); _t.Add(d); _t.Add(c);
                    }
                if (capEnds || jaggedTop > 0f) Cap(start + (pts.Length - 1) * sides, sides, (pts[^1] - pts[^2]).normalized, pts[^1], color(1f), swayTo);
                if (capEnds) Cap(start, sides, (pts[0] - pts[1]).normalized, pts[0], color(0f), swayFrom);
            }

            void Cap(int ringStart, int sides, Vector3 outward, Vector3 center, Color col, float sway)
            {
                int c = _v.Count;
                col.a = sway;
                _v.Add(center); _n.Add(outward); _c.Add(col);
                int first = _v.Count;
                for (int s = 0; s < sides; s++) { _v.Add(_v[ringStart + s]); _n.Add(outward); _c.Add(col); }
                for (int s = 0; s < sides; s++)
                {
                    int a = first + s, b = first + (s + 1) % sides;
                    // 外から見て時計回りになる向きを法線で選ぶ。
                    if (Vector3.Dot(Vector3.Cross(_v[a] - center, _v[b] - center), outward) > 0f) { _t.Add(c); _t.Add(a); _t.Add(b); }
                    else { _t.Add(c); _t.Add(b); _t.Add(a); }
                }
            }

            /// <summary>
            /// 葉（細長い両面の板）：root から上へ length、lean の向きへしなる。根元の幅 width → 先は 0。
            /// A＝高さの割合（sway＝false なら 0＝揺れない）。両面なので Cull Off のマテリアルで描く。
            /// </summary>
            public void Blade(Vector3 root, Vector3 lean, float length, float width, float yawDeg, Color baseCol, Color tipCol, bool sway = true, int segs = 5)
            {
                Vector3 side = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.right;
                int start = _v.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    Vector3 p = root + Vector3.up * length * t + lean * length * t * t; // 先ほど大きくしなる
                    float w = width * (1f - t * 0.92f);
                    Vector3 fwd = Vector3.Cross(side, (Vector3.up + lean * 2f * t).normalized).normalized;
                    var col = Color.Lerp(baseCol, tipCol, t);
                    col.a = sway ? t : 0f;
                    _v.Add(p - side * w); _n.Add(fwd); _c.Add(col);
                    _v.Add(p + side * w); _n.Add(fwd); _c.Add(col);
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = start + i * 2;
                    _t.Add(a); _t.Add(a + 2); _t.Add(a + 1);
                    _t.Add(a + 1); _t.Add(a + 2); _t.Add(a + 3);
                }
            }

            /// <summary>睡蓮の葉：中心から放射状の円（扇形 1 つ分だけ切れ込み）。上向きの平らな面。</summary>
            public void Pad(Vector3 center, float radius, float yawDeg, Color col)
            {
                const int segs = 14;
                int c = _v.Count;
                col.a = 0f;
                _v.Add(center); _n.Add(Vector3.up); _c.Add(col);
                for (int i = 0; i <= segs; i++)
                {
                    float a = (yawDeg + 22f + i * (316f / segs)) * Mathf.Deg2Rad; // 44° の切れ込み
                    float r = radius * (0.93f + 0.07f * Mathf.Sin(i * 1.7f));
                    _v.Add(center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    _n.Add(Vector3.up);
                    _c.Add(col * (i % 2 == 0 ? 1f : 0.92f));
                }
                for (int i = 0; i < segs; i++) { _t.Add(c); _t.Add(c + i + 2); _t.Add(c + i + 1); }
            }

            /// <summary>箱（板・桁・水車の腕）。面ごとの法線＝角が立つ。</summary>
            public void Box(Vector3 center, Vector3 size, Quaternion rot, Color col)
            {
                col.a = 0f;
                Vector3 h = size * 0.5f;
                Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 n = axes[f / 2] * (f % 2 == 0 ? 1f : -1f);
                    Vector3 u = axes[(f / 2 + 1) % 3], v = axes[(f / 2 + 2) % 3];
                    int s = _v.Count;
                    Vector3 cn = Vector3.Scale(n, h);
                    Vector3 du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                    Vector3[] q = { cn - du - dv, cn + du - dv, cn + du + dv, cn - du + dv };
                    foreach (var p in q) { _v.Add(center + rot * p); _n.Add(rot * n); _c.Add(col); }
                    // Unity は Cross(b-a, c-a) の向きが表。u×v が n と同じ向きならそのままの順。
                    if (Vector3.Dot(Vector3.Cross(u, v), n) > 0f) { _t.Add(s); _t.Add(s + 1); _t.Add(s + 2); _t.Add(s); _t.Add(s + 2); _t.Add(s + 3); }
                    else { _t.Add(s); _t.Add(s + 2); _t.Add(s + 1); _t.Add(s); _t.Add(s + 3); _t.Add(s + 2); }
                }
            }

            /// <summary>
            /// 塊（木の梢・茂み）：緯度経度の球を radii で潰し、表面をノイズで凸凹にする。上ほど明るく（月明かりの当たる梢）。
            /// A＝揺れの重み（sway）。法線は外向き（凸凹の後の向きで計算し直さない＝トゥーンの陰影がまるく出る）。
            /// </summary>
            public void Blob(Vector3 center, Vector3 radii, Color dark, Color light, float bumpiness, int seed, float sway, int lat = 7, int lon = 10)
            {
                var rng = new System.Random(seed);
                int start = _v.Count;
                float ox = (float)rng.NextDouble() * 50f, oy = (float)rng.NextDouble() * 50f;
                for (int i = 0; i <= lat; i++)
                {
                    float phi = Mathf.PI * i / lat; // 0＝上、π＝下
                    for (int j = 0; j < lon; j++)
                    {
                        float th = Mathf.PI * 2f * j / lon;
                        Vector3 n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                        float bump = 1f + (Mathf.PerlinNoise(ox + n.x * 2.3f + n.y * 1.1f, oy + n.z * 2.3f + n.y * 0.7f) - 0.5f) * 2f * bumpiness;
                        Vector3 p = center + Vector3.Scale(n, radii) * bump;
                        _v.Add(p);
                        _n.Add(n);
                        var col = Color.Lerp(dark, light, Mathf.Clamp01(n.y * 0.5f + 0.5f + (bump - 1f)));
                        col.a = sway;
                        _c.Add(col);
                    }
                }
                for (int i = 0; i < lat; i++)
                    for (int j = 0; j < lon; j++)
                    {
                        int a = start + i * lon + j, b = start + i * lon + (j + 1) % lon;
                        int c = a + lon, d = b + lon;
                        _t.Add(a); _t.Add(b); _t.Add(c);
                        _t.Add(b); _t.Add(d); _t.Add(c);
                    }
            }

            public int VertexCount => _v.Count;

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetColors(_c);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}

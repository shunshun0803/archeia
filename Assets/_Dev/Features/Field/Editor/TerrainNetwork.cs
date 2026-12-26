using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 「歩ける所の網」で地形を作る共通部品（章ごとのデータを渡して使う。第 1 章＝ExplorationLayout、第 2 章＝HarborLayout）。
    ///
    /// 【網】エリア（円・床の高さ）と道（折れ線・半幅・点ごとの床の高さ）。床の高さが Keep なら今の地形の高さのまま。
    /// 【網の外】章ごとに決める（<see cref="OutsideHeight"/>）：第 1 章＝今の高さ＋10m の崖、第 2 章＝深い海の底。
    /// 【縁】網の縁から <see cref="EdgeWidth"/> m で外の高さへ移る（狭いほど切り立つ）。縁の線はノイズで ±EdgeJitter/2 m くねらせる。
    /// 【優先】エリアの円の中は床の高さで決まり、道より優先（道の点は「エリアの縁でちょうど床の高さ」に置く）。ただし
    ///   Keep のエリア（平原など）の中を高さを決めた坂道が通る時は道を優先する（縁の丘の斜面で坂が途切れて段差になったため）。
    /// 組み立て後は <see cref="LogSteepPaths"/> が全部の道の傾きを測り、急な所（段差）を警告する。
    /// </summary>
    internal sealed class TerrainNetwork
    {
        internal const float Keep = float.NaN;

        internal readonly struct Area
        {
            public readonly string Name;
            public readonly Vector3 Center; // y は使わない
            public readonly float Radius;
            public readonly float FloorY;   // Keep なら今の高さ
            public Area(string name, float x, float z, float radius, float floorY)
            {
                Name = name; Center = new Vector3(x, 0f, z); Radius = radius; FloorY = floorY;
            }
        }

        internal readonly struct Path
        {
            public readonly string Name;
            public readonly Vector3[] Points; // x, 床の高さ（Keep 可）, z
            public readonly float HalfWidth;
            public Path(string name, float halfWidth, params Vector3[] points)
            {
                Name = name; HalfWidth = halfWidth; Points = points;
            }
        }

        /// <summary>
        /// 掘り込み（長方形の船渠・運河）。中を FloorY まで掘る。辺ごとに壁の幅（m）を決め、幅の分だけかけて底へ下りる
        /// （1m なら切り立った岸壁、12〜16m なら歩いて下りられる坂）。網で作った地形の後から掘る（網より優先）。
        /// </summary>
        internal readonly struct Basin
        {
            public readonly string Name;
            public readonly float XMin, ZMin, XMax, ZMax, FloorY;
            public readonly float WallN, WallS, WallE, WallW; // N＝z の大きい辺、S＝小さい辺、E＝x の大きい辺、W＝小さい辺
            public Basin(string name, float xMin, float zMin, float xMax, float zMax, float floorY,
                         float wallN, float wallS, float wallE, float wallW)
            {
                Name = name; XMin = xMin; ZMin = zMin; XMax = xMax; ZMax = zMax; FloorY = floorY;
                WallN = wallN; WallS = wallS; WallE = wallE; WallW = wallW;
            }

            /// <summary>底へ掘る度合い（0＝外・縁、1＝底）。壁の幅の中は直線＝一定の傾きの坂・壁。</summary>
            public float Weight(Vector3 world)
            {
                if (world.x <= XMin || world.x >= XMax || world.z <= ZMin || world.z >= ZMax) return 0f;
                float n = (ZMax - world.z) / Mathf.Max(0.01f, WallN);
                float sSide = (world.z - ZMin) / Mathf.Max(0.01f, WallS);
                float e = (XMax - world.x) / Mathf.Max(0.01f, WallE);
                float wSide = (world.x - XMin) / Mathf.Max(0.01f, WallW);
                return Mathf.Clamp01(Mathf.Min(Mathf.Min(n, sSide), Mathf.Min(e, wSide)));
            }

            public bool Contains(Vector3 world) => world.x > XMin && world.x < XMax && world.z > ZMin && world.z < ZMax;
        }

        public readonly Area[] Areas;
        public readonly Path[] Paths;
        /// <summary>掘り込み（無ければ空）。</summary>
        public Basin[] Basins = Array.Empty<Basin>();
        /// <summary>網の縁から外の高さへ移るまでの幅(m)。</summary>
        public float EdgeWidth = 2.5f;
        /// <summary>縁の線をくねらせる幅(m)（ノイズ。0 でまっすぐ）。</summary>
        public float EdgeJitter = 2.4f;
        /// <summary>網の外の高さ（ワールド座標の点・今の高さ → 高さ m）。</summary>
        public Func<Vector3, float, float> OutsideHeight;
        /// <summary>警告に出す名前（どの章の網か）。</summary>
        public string Label = "TerrainNetwork";

        public TerrainNetwork(Area[] areas, Path[] paths, Func<Vector3, float, float> outsideHeight)
        {
            Areas = areas ?? Array.Empty<Area>();
            Paths = paths ?? Array.Empty<Path>();
            OutsideHeight = outsideHeight ?? ((_, current) => current);
        }

        // ---------------------------------------------------------------- 地形

        /// <summary>網で地形を削る。heights は 0..1（地形の高さ size.y に対する比）。他の削りが済んだ後に呼ぶ。</summary>
        public void Shape(float[,] heights, Vector3 origin, Vector3 size)
        {
            int res = heights.GetLength(0);
            float[,] src = (float[,])heights.Clone();
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = (float)x / (res - 1), v = (float)z / (res - 1);
                    Vector3 world = origin + new Vector3(u * size.x, 0f, v * size.z);
                    float current = src[z, x] * size.y + origin.y; // ワールドの高さ(m)

                    // 縁を少しずらして線をくねらせる（なめらかな一定の線だと作り物の板に見えた）。ワールド座標のノイズ＝毎回同じ形。
                    float edgeJitter = (Mathf.PerlinNoise(world.x * 0.11f + 31f, world.z * 0.11f + 17f) - 0.5f) * EdgeJitter;
                    Walkability(world, current, out float w, out float floorY, edgeJitter);
                    float outside = OutsideHeight(world, current);
                    // 縁は SmoothStep で丸める（上下の角がギザギザにならないように）。
                    float h = Mathf.Lerp(outside, floorY, Mathf.SmoothStep(0f, 1f, w));
                    // 掘り込み（船渠・運河）：網の地形から底へ。
                    foreach (var b in Basins)
                    {
                        float bw = b.Weight(world);
                        if (bw > 0f) h = Mathf.Lerp(h, b.FloorY, bw);
                    }
                    heights[z, x] = Mathf.Clamp01((h - origin.y) / size.y);
                }
            }
        }

        /// <summary>
        /// ある地点の「歩ける度合い」w（1＝網の中、縁から EdgeWidth 離れると 0）と、その床の高さ。
        /// いちばん歩ける度合いの高いエリア／道の床を採る（エリアと道のつなぎ目は高さをそろえてあるので段差は出ない）。
        /// </summary>
        public void Walkability(Vector3 world, float current, out float w, out float floorY, float edgeJitter = 0f)
        {
            w = 0f;
            floorY = current;
            bool areaKeepsGround = false; // 一番効いているエリアが「今の地面の高さのまま」（平原・中庭・遺跡）か
            foreach (var a in Areas)
            {
                Vector3 d = world - a.Center; d.y = 0f;
                float aw = 1f - Mathf.InverseLerp(a.Radius + edgeJitter, a.Radius + edgeJitter + EdgeWidth, d.magnitude);
                if (aw > w) { w = aw; floorY = float.IsNaN(a.FloorY) ? current : a.FloorY; areaKeepsGround = float.IsNaN(a.FloorY); }
            }
            float areaW = w;
            float bestPathW = 0f, bestDist = float.MaxValue, pathFloor = current;
            foreach (var p in Paths)
            {
                for (int i = 0; i + 1 < p.Points.Length; i++)
                {
                    Vector3 a = p.Points[i], b = p.Points[i + 1];
                    float t = ProjectXZ(world, a, b, out float dist);
                    // 道の縁は半分だけずらす（狭い道が詰まらないように）。
                    float half = p.HalfWidth + edgeJitter * 0.5f;
                    float pw = 1f - Mathf.InverseLerp(half, half + EdgeWidth, dist);
                    // 同じ度合いなら近い方の区間を採る（つなぎ目で前の区間の端が勝つと、平らな所のあとに段差ができた）。
                    if (pw < bestPathW || (pw == bestPathW && dist >= bestDist)) continue;
                    bestPathW = pw;
                    bestDist = dist;
                    // 点の高さが Keep なら今の高さ。区間の中は直線でつなぐ（SmoothStep だと区間の真ん中で傾きが 1.5 倍になった）。
                    float ya = float.IsNaN(a.y) ? current : a.y;
                    float yb = float.IsNaN(b.y) ? current : b.y;
                    pathFloor = Mathf.Lerp(ya, yb, t);
                }
            }
            // エリアと道で度合いが同じならエリアを採る。ただし Keep のエリアの中を高さを決めた坂道が通る時は道（2026-10-02）。
            if (bestPathW > areaW || (areaKeepsGround && bestPathW > 0f && bestPathW >= areaW))
            {
                w = bestPathW;
                floorY = pathFloor;
            }
        }

        /// <summary>水平面で点 p を線分 ab へ投影した位置の割合 t（0..1）と、線分までの距離。</summary>
        public static float ProjectXZ(Vector3 p, Vector3 a, Vector3 b, out float dist)
        {
            Vector2 pp = new Vector2(p.x, p.z), aa = new Vector2(a.x, a.z), bb = new Vector2(b.x, b.z);
            Vector2 ab = bb - aa;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(pp - aa, ab) / ab.sqrMagnitude) : 0f;
            dist = Vector2.Distance(pp, aa + ab * t);
            return t;
        }

        /// <summary>道（エリアを除く）の上か（小物を置かない・塗る判定）。</summary>
        public bool IsOnPath(Vector3 world, float margin)
        {
            foreach (var p in Paths)
                for (int i = 0; i + 1 < p.Points.Length; i++)
                {
                    ProjectXZ(world, p.Points[i], p.Points[i + 1], out float dist);
                    if (dist < p.HalfWidth + margin) return true;
                }
            return false;
        }

        /// <summary>網の中（エリアの円か道の帯）か。</summary>
        public bool IsWalkable(Vector3 world, float margin = 0f)
        {
            foreach (var a in Areas)
            {
                Vector3 d = world - a.Center; d.y = 0f;
                if (d.magnitude < a.Radius + margin) return true;
            }
            return IsOnPath(world, margin);
        }

        /// <summary>道を layer で塗る（道の幅の 6 割、縁はまだら）。エリアの中は塗らない。</summary>
        public void PaintPaths(Terrain terrain, float[,,] alpha, int layer)
        {
            var data = terrain.terrainData;
            int w = data.alphamapWidth, h = data.alphamapHeight;
            Vector3 origin = terrain.GetPosition();
            Vector3 size = data.size;
            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector3 world = origin + new Vector3((x + 0.5f) / w * size.x, 0f, (z + 0.5f) / h * size.z);
                    float best = float.MaxValue;
                    float half = 0f;
                    foreach (var p in Paths)
                        for (int i = 0; i + 1 < p.Points.Length; i++)
                        {
                            ProjectXZ(world, p.Points[i], p.Points[i + 1], out float dist);
                            if (dist < best) { best = dist; half = p.HalfWidth; }
                        }
                    float noise = Mathf.PerlinNoise(world.x * 0.2f + 13f, world.z * 0.2f + 3f);
                    float inner = half * 0.45f, outer = half * 0.6f + noise * 0.9f;
                    float weight = 1f - Mathf.InverseLerp(inner, outer, best);
                    if (weight <= 0f) continue;
                    BossArenaBuilder.PaintCell(alpha, z, x, data.alphamapLayers, layer, weight);
                }
            }
        }

        /// <summary>
        /// 組み立てた地形で、全部の道の傾きを確かめる（道の中心線に沿って 0.5m おきに地形の傾きを測る）。
        /// 登れない・ジャンプが要る急な所（maxDegrees 超え）があれば場所を警告する。
        /// </summary>
        public int LogSteepPaths(Terrain terrain, float maxDegrees = 30f)
        {
            var data = terrain.terrainData;
            Vector3 o = terrain.GetPosition();
            int bad = 0;
            foreach (var p in Paths)
            {
                float worst = 0f;
                Vector3 at = Vector3.zero;
                for (int i = 0; i + 1 < p.Points.Length; i++)
                {
                    Vector3 a = p.Points[i], b = p.Points[i + 1];
                    a.y = b.y = 0f;
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f));
                    for (int k = 0; k <= steps; k++)
                    {
                        Vector3 q = Vector3.Lerp(a, b, (float)k / steps);
                        // 掘り込みの中は測らない（運河を横切る所は浮き橋で渡る＝切り立った岸壁がわざとある）。
                        bool inBasin = false;
                        foreach (var bs in Basins)
                            if (q.x > bs.XMin - 1.5f && q.x < bs.XMax + 1.5f && q.z > bs.ZMin - 1.5f && q.z < bs.ZMax + 1.5f) { inBasin = true; break; } // 岸壁の縁も含む
                        if (inBasin) continue;
                        float s = data.GetSteepness((q.x - o.x) / data.size.x, (q.z - o.z) / data.size.z);
                        if (s > worst) { worst = s; at = q; }
                    }
                }
                if (worst > maxDegrees)
                {
                    bad++;
                    Debug.LogWarning($"[{Label}] 道「{p.Name}」に急な所があります：{worst:0}°（{at.x:0}, {at.z:0}）。エリアの縁と道の高さが合っているか確かめてください。");
                }
            }
            if (bad == 0) Debug.Log($"[{Label}] 全部の道の傾きは {maxDegrees:0}° 以下です。");
            return bad;
        }

        /// <summary>地図に描く道の線分（x0, z0, x1, z1）。</summary>
        public Vector4[] MapSegments()
        {
            var list = new List<Vector4>();
            foreach (var p in Paths)
                for (int i = 0; i + 1 < p.Points.Length; i++)
                    list.Add(new Vector4(p.Points[i].x, p.Points[i].z, p.Points[i + 1].x, p.Points[i + 1].z));
            return list.ToArray();
        }

        /// <summary>地図に描くエリアの輪（x, z, 半径）。</summary>
        public Vector4[] MapAreas()
        {
            var list = new List<Vector4>();
            foreach (var a in Areas) list.Add(new Vector4(a.Center.x, a.Center.z, a.Radius, 0f));
            return list.ToArray();
        }
    }
}

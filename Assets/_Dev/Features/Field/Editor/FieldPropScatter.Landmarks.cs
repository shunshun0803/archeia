using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 名前のある場所の「目印」（FieldPropScatter の続き）。
    ///
    /// 【なぜ】探索型の第 1 章で「囁きの森」「砕けた岩場」「見張りの塔跡」と地名を付けたが、中身は平らな床だけだった。
    ///   しかも森と岩場の真ん中には拠点があり、拠点の周りは木・岩を置かない決まりなので、森なのに木が 1 本も無かった
    ///   （「地名とエリアが合っていない」と言われた。2026-10-02）。名前どおりに見える物をそれぞれに置く。
    ///  ・囁きの森＝周りの崖の上を背の高い木で囲む（崖の上の木が覆いかぶさって森の中に見える）＋床の縁に茂み、
    ///    平原からの脇道・塔跡への坂道の両脇にも木を並べて「森へ入っていく」道にする。
    ///  ・砕けた岩場＝縁と崖の上に大岩・尖った岩の柱、床の縁にも中くらいの岩（拠点の守備隊が立つ所は空ける）。
    ///  ・見張りの塔跡＝崩れた丸い石の塔（壁を小さな輪に並べる）＋残った角の高い石柱＋倒れた石材。灯火台と道はふさがない。
    /// 置く場所の判定（道・拠点・中庭を避ける、傾斜）は Context.IsPlaceable をそのまま使う。
    /// </summary>
    public static partial class FieldPropScatter
    {
        static int PlaceLandmarks(Context ctx)
        {
            int count = 0;
            count += PlaceWhisperingForest(ctx);
            count += PlaceShatteredGorge(ctx);
            count += PlaceWatchtowerRuin(ctx);
            return count;
        }

        /// <summary>中心 center から minR〜maxR の輪の中に、置ける点を探す（何回か試す）。</summary>
        static bool TryPointAround(Context ctx, Vector3 center, float minR, float maxR, float maxSlope, out Vector3 p)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(minR, maxR, Mathf.Sqrt((float)ctx.Rng.NextDouble()));
                p = center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                // clearRadius 0＝遺跡の広場の判定は使わない（どの目印も遺跡から十分離れている）。
                if (ctx.IsPlaceable(p, 0f, maxSlope)) return true;
            }
            p = default;
            return false;
        }

        // ------------------------------------------------------------------ 囁きの森

        static int PlaceWhisperingForest(Context ctx)
        {
            var parent = ctx.Group("Landmark_Forest");
            Vector3 c = ExplorationLayout.ForestCenter;
            int count = 0;

            // 崖の上の木立（床の半径 22m＋崖の幅の外、38m まで）。背を高く（10〜15m）して、床から見上げると囲まれて見えるように。
            for (int i = 0; i < 200 && count < 80; i++)
            {
                if (!TryPointAround(ctx, c, 25f, 38f, 30f, out Vector3 p)) continue;
                if (ctx.TooClose(p, 4.2f)) continue;
                string prefab = ctx.Rng.NextDouble() < 0.12 ? ctx.Pick(AccentTrees) : ctx.Pick(Trees);
                if (ctx.Spawn(prefab, p, 10f, 15f, parent, sink: 0.2f) == null) continue;
                ctx.Remember(p);
                count++;
            }
            // 床の上の木（拠点の守備隊が立つ輪の外、半径 15〜20m）＝森の中で戦う。間隔を広めにして戦いの邪魔をしすぎない。
            int floorTrees = 0;
            for (int i = 0; i < 80 && floorTrees < 16; i++)
            {
                if (!TryPointAround(ctx, c, 15f, 20f, 25f, out Vector3 p)) continue;
                if (ctx.TooClose(p, 5.5f)) continue;
                if (ctx.Spawn(ctx.Pick(Trees), p, 9f, 13f, parent, sink: 0.2f) == null) continue;
                ctx.Remember(p);
                floorTrees++;
                count++;
            }
            // 床の縁に茂みと花。IsPlaceable が拠点の周りを避けるので、置けるのは拠点の外側だけ。
            for (int i = 0; i < 80; i++)
            {
                if (!TryPointAround(ctx, c, 13f, 23f, 35f, out Vector3 p)) continue;
                if (ctx.TooClose(p, 1.6f)) continue;
                bool bush = ctx.Rng.NextDouble() < 0.6;
                if (ctx.Spawn(bush ? ctx.Pick(Shrubs) : ctx.Pick(Flowers), p, bush ? 1.2f : 0.5f, bush ? 2.4f : 0.9f, parent, sink: 0.1f) == null) continue;
                ctx.Remember(p);
                count++;
            }
            // 平原から森への脇道の両脇（道の端の外 3〜9m）に木を並べる＝木のトンネルを抜けて森へ入る。
            count += LinePathWithTrees(ctx, parent, new Vector3(-31f, 0f, -2f), new Vector3(-48f, 0f, 0f), 3f, 9f, 18);
            // 森から塔跡への坂道も同じく（森の中を登っていく）。
            count += LinePathWithTrees(ctx, parent, new Vector3(-66f, 0f, 21.5f), new Vector3(-74f, 0f, 28f), 3f, 9f, 8);
            count += LinePathWithTrees(ctx, parent, new Vector3(-74f, 0f, 28f), new Vector3(-70f, 0f, 35f), 3f, 9f, 8);
            return count;
        }

        /// <summary>a→b の線の両脇（線から near〜far m）に木を置く。道そのものは IsPlaceable が避ける。</summary>
        static int LinePathWithTrees(Context ctx, Transform parent, Vector3 a, Vector3 b, float near, float far, int tries)
        {
            Vector3 dir = b - a;
            dir.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
            int count = 0;
            for (int i = 0; i < tries; i++)
            {
                float t = (i + 0.5f) / tries;
                float s = (i % 2 == 0 ? 1f : -1f) * (Mathf.Lerp(near, far, (float)ctx.Rng.NextDouble()) + 4f); // +4＝道の半幅ぶん
                Vector3 p = a + dir * t + side * s + ctx.RandomInCircle(1.5f);
                if (!ctx.IsPlaceable(p, 0f, 30f) || ctx.TooClose(p, 4f)) continue;
                if (ctx.Spawn(ctx.Pick(Trees), p, 8f, 12f, parent, sink: 0.2f) == null) continue;
                ctx.Remember(p);
                count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ 砕けた岩場

        static int PlaceShatteredGorge(Context ctx)
        {
            var parent = ctx.Group("Landmark_Gorge");
            Vector3 c = ExplorationLayout.GorgeCenter;
            int count = 0;

            // 崖の上と縁に大岩（5〜10m）。岩は斜面に刺さっていてもよいので傾斜は緩く見る。
            for (int i = 0; i < 110 && count < 34; i++)
            {
                if (!TryPointAround(ctx, c, 21f, 35f, 55f, out Vector3 p)) continue;
                if (ctx.TooClose(p, 5f)) continue;
                if (ctx.Spawn(ctx.Pick(LargeRocks), p, 5f, 10f, parent, sink: 0.3f) == null) continue;
                ctx.Remember(p);
                count++;
            }
            // 尖った岩の柱：大岩を縦に引き伸ばして傾ける（「砕けて突き出た岩」）。縁に 8 本ほど。
            int spires = 0;
            for (int i = 0; i < 40 && spires < 8; i++)
            {
                if (!TryPointAround(ctx, c, 15f, 27f, 55f, out Vector3 p)) continue;
                if (ctx.TooClose(p, 4f)) continue;
                var go = ctx.Spawn(ctx.Pick(LargeRocks), p, 9f, 14f, parent, sink: 0.3f);
                if (go == null) continue;
                Vector3 s = go.transform.localScale;
                go.transform.localScale = new Vector3(s.x * 0.45f, s.y, s.z * 0.45f);
                go.transform.rotation = Quaternion.Euler((float)(ctx.Rng.NextDouble() - 0.5) * 24f, (float)ctx.Rng.NextDouble() * 360f,
                                                         (float)(ctx.Rng.NextDouble() - 0.5) * 24f);
                ctx.Remember(p);
                spires++;
                count++;
            }
            // 床の縁に中くらいの岩と小石（守備隊の立つ所は IsPlaceable が避ける）。
            for (int i = 0; i < 60; i++)
            {
                if (!TryPointAround(ctx, c, 13f, 22f, 45f, out Vector3 p)) continue;
                if (ctx.TooClose(p, 2f)) continue;
                if (ctx.Spawn(ctx.Pick(SmallRocks), p, 0.8f, 2.6f, parent, sink: 0.25f) == null) continue;
                ctx.Remember(p);
                count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ 見張りの塔跡

        /// <summary>塔の中心（塔跡の床の北西寄り。南から来る坂道・東へ出る尾根の参道・南東の灯火台をふさがない所）。</summary>
        internal static readonly Vector3 WatchtowerTowerCenter = ExplorationLayout.WatchtowerCenter + new Vector3(-4f, 0f, 5f);
        const float TowerRadius = 3.4f;
        const float TowerHeight = 9f;

        static int PlaceWatchtowerRuin(Context ctx)
        {
            if (!BossArenaBuilder.KitAvailable()) return 0;
            var parent = ctx.Group("Landmark_Watchtower");
            var kit = new BossArenaBuilder.Ctx(ctx.Terrain, new System.Random(4242));
            int envLayer = BossArenaBuilder.EnsureLayer("Environment");

            // 崩れた丸い塔：石の壁を小さな輪に並べる。入口は塔跡の中心を向け（南東）、1 区画は崩れて瓦礫に。
            Vector3 toCenter = ExplorationLayout.WatchtowerCenter - WatchtowerTowerCenter;
            float doorDeg = Mathf.Atan2(toCenter.z, toCenter.x) * Mathf.Rad2Deg;
            var tower = new GameObject("Tower").transform;
            tower.SetParent(parent, true);
            // ボス部屋の BuildWalls は壁の素材を高さに合わせて等倍で縮めるので、9m の高さだと 1 区画が太すぎて半径 3.4m の輪に
            // 並ばなかった（石柱しか残らなかった）。ここでは区画ごとに寸法を指定して（SpawnFit）細い石の壁を 12 枚並べる。
            const int segments = 12;
            float segLen = 2f * Mathf.PI * TowerRadius / segments * 1.08f; // 少し重ねて隙間を作らない
            for (int i = 0; i < segments; i++)
            {
                float deg = doorDeg + (i + 0.5f) * 360f / segments;
                float fromDoor = Mathf.Abs(Mathf.DeltaAngle(deg, doorDeg));
                if (fromDoor < 360f / segments) continue; // 入口
                float a = deg * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = kit.Ground(WatchtowerTowerCenter + outward * TowerRadius);
                // 入口の脇ほど低く崩れ、奥ほど高く残る（0.25〜1.0 倍＋ばらつき）＝上の方が崩れ落ちた塔。
                float keep = Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(30f, 180f, fromDoor)) * (0.8f + (float)kit.Rng.NextDouble() * 0.3f);
                var w = kit.SpawnFit(BossArenaBuilder.Kit + "TSI_Stone_Wall_Straight_01A", p, new Vector3(segLen, Mathf.Max(1.2f, TowerHeight * keep), 0.8f), tower);
                if (w == null) continue;
                // SpawnFit は回転なしの x を幅として伸縮する＝ローカル x を円の接線に向ける（forward を外向き、その右が接線）。
                // 回すと見た目の中心がずれるので、水平だけ中心を p に戻す（高さはそのまま）。
                w.transform.rotation = Quaternion.LookRotation(outward);
                Vector3 off = p - kit.WorldCenter(w);
                off.y = 0f;
                w.transform.position += off;
            }

            // 塔の上の方の名残：入口の反対側に背の高い石柱を 2 本（崩れずに残った角）。遠くからも「塔」とわかる高さ。
            for (int i = -1; i <= 1; i += 2)
            {
                float a = (doorDeg + 180f + i * 30f) * Mathf.Deg2Rad;
                Vector3 p = kit.Ground(WatchtowerTowerCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * TowerRadius);
                kit.SpawnFit(BossArenaBuilder.PillarBlock, p, new Vector3(1.4f, TowerHeight * (i < 0 ? 1.55f : 1.3f), 1.4f), tower);
            }
            // 倒れた塔の上部：入口と反対の外側に、長い石材を横倒しに。
            {
                float a = (doorDeg + 180f) * Mathf.Deg2Rad;
                Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = kit.Ground(WatchtowerTowerCenter + outDir * (TowerRadius + 3.5f));
                var fallen = kit.SpawnFit(BossArenaBuilder.Kit + "TSI_Stone_Wall_Straight_01A", p, new Vector3(5.5f, 1.4f, 1.6f), tower);
                if (fallen != null) fallen.transform.rotation = Quaternion.LookRotation(outDir) * Quaternion.Euler(0f, 90f, 8f);
            }
            // 塔の周りに転がった石材（道は IsPlaceable が避ける。灯火台の周りも空ける）。
            Vector3 bonfire = new Vector3(-56f, 0f, 44f);
            for (int i = 0; i < 14; i++)
            {
                if (!TryPointAround(ctx, WatchtowerTowerCenter, TowerRadius + 1.2f, TowerRadius + 7f, 30f, out Vector3 p)) continue;
                Vector3 d = p - bonfire;
                d.y = 0f;
                if (d.magnitude < 3.5f) continue;
                string block = BossArenaBuilder.Kit + "TSI_Stone_Block_0" + (1 + ctx.Rng.Next(9)) + "A";
                var b = kit.SpawnByHeight(block, kit.Ground(p), 0.5f + (float)ctx.Rng.NextDouble() * 0.9f, tower);
                if (b != null) b.transform.rotation = Quaternion.Euler((float)ctx.Rng.NextDouble() * 20f, (float)ctx.Rng.NextDouble() * 360f, 0f);
            }
            foreach (var t in tower.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            ctx.Remember(WatchtowerTowerCenter);
            return 1;
        }
    }
}

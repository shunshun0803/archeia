using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 第 1 章「灯の草原」の探索型の地形（歩ける所の網＝エリアと道）。FieldAreasBuilder から呼ぶ。
    ///
    /// 【崖で囲む】歩ける所（エリアの円・道の帯）以外の地面を CliffRaise(m) 持ち上げて崖にする。
    /// 崖の斜面は自動で岩肌に塗られ（FieldTerrainBuilder の傾斜の塗り）、CharacterController は登れない（傾斜の上限 45°）。
    /// 見えない壁で囲うより、ダークソウルの「崖の間の道」らしくなる（中庭とボス部屋の石壁の見えない壁だけは残す）。
    ///
    /// 【配置】（北が上）
    ///   中庭（開始）→ 谷道 → 赤光の平原（北の拠点・武将）
    ///   平原の西 → 囁きの森（西の拠点）→ 坂道を登る → 見張りの塔跡（灯火台）→ 尾根の参道 → 番人の遺跡（門は西向き）
    ///   平原の東 → 砕けた岩場（東の拠点）→ 崖沿いの小道 → 中庭の東の裏口（近道）
    /// 遺跡の南の壁は平原に面しているが門は無い＝ボスへは回り込んで探す。
    ///
    /// 【高さ】エリアと道の床の高さは「その場の今の高さのまま（Keep）」か「決めた高さ(m)」。道は点ごとの高さを直線でつなぐ坂。
    /// 中庭・谷道・平原・遺跡は既存の削り（StartAreaBuilder / BossArenaBuilder）のまま使うので Keep。
    /// </summary>
    internal static class ExplorationLayout
    {
        /// <summary>歩ける所の外を持ち上げる高さ(m)。ジャンプ（1.8m）や空中攻撃の浮きでも越えられない。</summary>
        const float CliffRaise = 10f;
        /// <summary>歩ける所の縁から崖の上までの幅(m)。狭いほど切り立つ（2.5m で 10m 上がる≒76°）。</summary>
        const float CliffWidth = 2.5f;

        internal const float Keep = TerrainNetwork.Keep;

        // ---------------------------------------------------------------- 配置

        public static readonly Vector3 ForestCenter = new Vector3(-62f, 0f, 0f);
        public static readonly Vector3 GorgeCenter = new Vector3(60f, 0f, -22f);
        public static readonly Vector3 WatchtowerCenter = new Vector3(-60f, 0f, 48f);

        /// <summary>中庭の東の裏口（近道の扉）の位置。</summary>
        public static readonly Vector3 CourtyardBackDoor = StartAreaBuilder.Center + Vector3.right * StartAreaBuilder.WallRadius;

        // 寄り道の奥（宝箱を置く小さな行き止まり）。本道から細い脇道を入った先＝「探すと見つかる」。
        public static readonly Vector3 ForestNook = new Vector3(-93f, 0f, 12f);   // 森の西の奥
        public static readonly Vector3 GorgeNook = new Vector3(92f, 0f, -6f);     // 岩場の東の奥（少し高い岩棚）
        public static readonly Vector3 PlainNook = new Vector3(42f, 0f, 24f);     // 平原の北東の高台
        public const float NookRadius = 6f;

        /// <summary>2 本目の近道：塔跡から平原へ下りる道の扉（平原の側。塔跡の側＝上から来た時だけ開けられる）。</summary>
        public static readonly Vector3 WatchtowerShortcutDoor = new Vector3(-31f, 0f, 23f);
        public static readonly Vector3 WatchtowerShortcutOpenSide = new Vector3(-19f, 0f, 15f).normalized; // 扉から塔跡の方向

        internal static readonly TerrainNetwork.Area[] Areas =
        {
            new TerrainNetwork.Area("灯守の中庭", StartAreaBuilder.Center.x, StartAreaBuilder.Center.z, StartAreaBuilder.WallRadius + 2f, Keep),
            new TerrainNetwork.Area("赤光の平原", FieldBoundsBuilder.PlainCenter.x, FieldBoundsBuilder.PlainCenter.z, FieldBoundsBuilder.PlainRadius, Keep),
            new TerrainNetwork.Area("番人の遺跡", BossArenaBuilder.Center.x, BossArenaBuilder.Center.z, BossArenaBuilder.WallRadius + 2f, Keep),
            // 2026-10-02：「エリアはもっと広めでも大丈夫」→ 森 15→22m・岩場 15→21m・塔跡 11→15m に広げた
            // （拠点の守備隊と戦う広さ、探索で見回す広さ）。
            new TerrainNetwork.Area("囁きの森", ForestCenter.x, ForestCenter.z, 22f, 3f),
            new TerrainNetwork.Area("砕けた岩場", GorgeCenter.x, GorgeCenter.z, 21f, 2f),
            new TerrainNetwork.Area("見張りの塔跡", WatchtowerCenter.x, WatchtowerCenter.z, 15f, 10f),
            // 寄り道の奥（宝箱）。床は脇道の終わりの高さにそろえる。
            new TerrainNetwork.Area("森の奥", ForestNook.x, ForestNook.z, NookRadius, 3f),
            new TerrainNetwork.Area("岩場の奥", GorgeNook.x, GorgeNook.z, NookRadius, 5f),
            new TerrainNetwork.Area("平原の高台", PlainNook.x, PlainNook.z, NookRadius, 3f),
        };

        /// <summary>全部の道（本道＋寄り道・2 本目の近道）。</summary>
        internal static TerrainNetwork.Path[] Paths => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(MainPaths, ExtraPaths));

        static TerrainNetwork.Path[] MainPaths => new[]
        {
            // 谷道（中庭の門〜平原。高さは StartAreaBuilder の削りのまま）。
            ValleyPath(),
            // 平原の踏み跡（平原の中なので高さはそのまま）：谷道の出口から中央へ、そこから西と東の出口へ。
            new TerrainNetwork.Path("平原の踏み跡（西）", 2.4f, P(FieldBoundsBuilder.RoadX(StartAreaBuilder.ValleyEndZ), Keep, StartAreaBuilder.ValleyEndZ),
                     P(-2f, Keep, -10f), P(-31f, Keep, -2f)),
            new TerrainNetwork.Path("平原の踏み跡（東）", 2.4f, P(-2f, Keep, -10f), P(31f, Keep, -9f)),
            // 【段差の注意】エリアの円の中は床の高さで決まる（道より優先）。道の点は「エリアの縁でちょうどその床の高さ」に
            // なるように置く。エリアを広げた時（森 22m・岩場 21m・塔跡 15m）に円が道の途中まで食い込み、道の途中に 1.5m の
            // 段差ができて、ジャンプしないと拠点へ行けなくなった（2026-10-02）。組み立ての最後に LogSteepPaths が確かめる。
            new TerrainNetwork.Path("平原→森", 6f, P(-29f, 0f, -2.5f), P(-40f, 3f, 1f), P(-48f, 3f, 0f)),          // (-40,1) が森の縁
            new TerrainNetwork.Path("平原→岩場", 6f, P(29f, 0f, -8f), P(39f, 2f, -14f), P(46f, 2f, -18f)),         // (39,-14) が岩場の縁
            // 森の縁（3m）から塔跡の縁（10m）まで 7m 登る。まっすぐだと 12m しかなく 30° になるので、西へ回り込んで 20m で登る。
            new TerrainNetwork.Path("森→塔跡", 5.5f, P(-60f, 3f, 14f), P(-66f, 3f, 21.5f), P(-74f, 6f, 28f), P(-70f, 9.5f, 35f), P(-66f, 10f, 37.5f)),
            // 尾根の参道：塔跡から東へ、遺跡の西の門へ（門の高さは遺跡の床のまま＝Keep）。
            // 塔跡（10m）から遺跡の床（≒3m）まで 7m を 4 区間に分けてゆるく下る。
            new TerrainNetwork.Path("塔跡→遺跡", 5.5f, P(-50f, 10f, 49f), P(-45f, 10f, 52.5f), P(-40f, 8f, 57f), P(-35f, 5.5f, 60f), P(-29f, Keep, 62f)), // (-45,52.5) が塔跡の縁
            // 崖沿いの小道：岩場から南西へ下り、中庭の東の裏口へ（中庭の床の高さ＝Keep）。
            new TerrainNetwork.Path("岩場→中庭の裏口", 4.5f, P(58f, 2f, -36f), P(54f, 2f, -42f), P(48f, 4f, -52f), P(34f, 6f, -66f), P(CourtyardBackDoor.x + 2f, Keep, CourtyardBackDoor.z)),
        };

        /// <summary>
        /// 寄り道と 2 本目の近道（2026-10-02）。寄り道は半幅 2.5m の細い脇道＝本道より目立たない（見回すと気づく）。
        /// </summary>
        static TerrainNetwork.Path[] ExtraPaths => new[]
        {
            // 森の西の奥：森の縁から木立の間を抜ける細道（床 3m のまま）。
            new TerrainNetwork.Path("森→森の奥", 2.5f, P(-80f, 3f, 6f), P(-87f, 3f, 10f), P(-91f, 3f, 12f)),
            // 岩場の東の奥：岩場の縁から岩棚へ少し登る（2m → 5m、勾配 12° ほど）。
            // 岩棚の縁（中心から 6m）で床の 5m に届くように（(86,-9) が縁のすぐ外）。
            new TerrainNetwork.Path("岩場→岩場の奥", 2.5f, P(78f, 2f, -14f), P(86f, 5f, -9f), P(90f, 5f, -7f)),
            // 平原の北東の高台：平原の縁から登る（今の高さ → 3m）。
            new TerrainNetwork.Path("平原→高台", 2.5f, P(27f, Keep, 15f), P(36f, 3f, 20.5f), P(40f, 3f, 23f)), // (36,20.5) が高台の縁
            // 2 本目の近道：塔跡（10m）から南東へ下って平原の北西へ。平原の端の手前に扉（塔跡の側から開ける）。
            // 距離 約 30m で 10m 下る＝勾配 18° ほど（登れる上限 45° より十分ゆるい）。
            new TerrainNetwork.Path("塔跡→平原（近道）", 3f, P(-50f, 10f, 38f), P(-42f, 7f, 31f), P(-35f, 3.5f, 26f), P(-27f, Keep, 20f)),
        };

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        static TerrainNetwork.Path ValleyPath()
        {
            var pts = new List<Vector3>();
            for (float z = StartAreaBuilder.GateZ - 2f; z <= StartAreaBuilder.ValleyEndZ + 2f; z += 4f) pts.Add(P(FieldBoundsBuilder.RoadX(z), Keep, z));
            return new TerrainNetwork.Path("谷道", StartAreaBuilder.ValleyHalfWidth + 0.5f, pts.ToArray());
        }

        // ---------------------------------------------------------------- 地形（共通部品 TerrainNetwork に委ねる）

        /// <summary>
        /// 第 1 章の網。網の外は崖＝今の高さ＋CliffRaise（±3m のばらつき）。縁の幅 CliffWidth・くねり ±1.2m。
        /// 処理は第 2 章と共通（TerrainNetwork）。
        /// </summary>
        internal static TerrainNetwork Network => new TerrainNetwork(Areas, Paths, CliffTop)
        {
            EdgeWidth = CliffWidth,
            EdgeJitter = 2.4f,
            Label = "ExplorationLayout",
        };

        /// <summary>崖の上の高さ：今の高さ＋10m に、大小 2 つのノイズで ±3m のばらつき（一定の高さだと板に見えた）。</summary>
        static float CliffTop(Vector3 world, float current)
        {
            float rough = Mathf.PerlinNoise(world.x * 0.045f + 5f, world.z * 0.045f + 9f) * 0.7f
                        + Mathf.PerlinNoise(world.x * 0.17f + 41f, world.z * 0.17f + 23f) * 0.3f;
            return current + CliffRaise + (rough - 0.5f) * 6f;
        }

        /// <summary>網で地形を削る（中庭・谷道・遺跡の削りが済んだ後に呼ぶ）。</summary>
        internal static void Shape(float[,] heights, Vector3 origin, Vector3 size) => Network.Shape(heights, origin, size);

        /// <summary>道（エリアを除く）の上か（小物を置かない判定）。</summary>
        internal static bool IsOnPath(Vector3 world, float margin) => Network.IsOnPath(world, margin);

        /// <summary>道を土（レイヤー 1）で塗る。</summary>
        internal static void PaintPaths(Terrain terrain, float[,,] alpha) => Network.PaintPaths(terrain, alpha, 1);

        /// <summary>全部の道の傾きを確かめる（30° を超える所を警告）。</summary>
        internal static void LogSteepPaths(Terrain terrain, float maxDegrees = 30f) => Network.LogSteepPaths(terrain, maxDegrees);

        /// <summary>寄り道の奥（宝箱の行き止まり）の中か。</summary>
        internal static bool IsInNook(Vector3 world, float margin)
        {
            foreach (var c in new[] { ForestNook, GorgeNook, PlainNook })
            {
                Vector3 d = world - c;
                d.y = 0f;
                if (d.magnitude < NookRadius + margin) return true;
            }
            return false;
        }

        /// <summary>地図に描く道の線分（x0, z0, x1, z1）。</summary>
        internal static Vector4[] MapSegments() => Network.MapSegments();

        /// <summary>地図に描くエリアの輪（x, z, 半径）。</summary>
        internal static Vector4[] MapAreas() => Network.MapAreas();
    }
}

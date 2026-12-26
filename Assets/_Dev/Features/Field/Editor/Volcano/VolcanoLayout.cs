using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」の地形の網とデータ表（VolcanoBuilder が使う）。溶岩の湖の水面＝0。
    ///
    /// 【世界】古代アルケイアが「赤い光」を生み出していた巨大な炉の火山。炉は千年のあいだ燃え続け、いま暴走している。
    ///   主人公は**火口の縁（山頂）から入り、炉の底へ降りていく**（構想 K）。降りるほど赤い光が濃い（構想 J）。
    /// 【層（上 → 下）】火口の縁（52m・到着・灯火台）→ 灰の斜面＝崩れた外壁（44m）→ 第一層：炉の回廊（34m・拠点候補・灯火台）
    ///   → 第二層：溶鉄の工房（24m・拠点候補・灯火台）→ 第三層：冷えた溶岩の広場（14m）→ 鎖の昇降坑（9m）
    ///   → 炉の底の手前（5m・灯火台）→ 炉心の祭壇（2m・円形のボス部屋・将来の 3 段階戦）。
    ///   南の縁から時計回りに「西 → 北西 → 北 → 東 → 中央」とらせん状に降りる（1 周で 52m 降りる）。
    /// 【寄り道（行き止まり・将来の宝箱）】灰の見晴らし台・冷えた岩棚・溶鉄の坩堝。
    /// 【近道】炉の底の手前から火口の縁の東へ戻る「炉の外周の近道」（一方通行の扉の予約地付き）。
    /// 【網の外】深い溶岩の湖（-9m）。外へ向かって「すり鉢」の壁が立ち上がり（灰の斜面）、一番外は越えられない岩の壁。
    ///   溶岩に落ちたら第 2・5 章の「深み」と同じ仕組み（TideConfig）で最寄りの陸へ戻す（ダメージは ② の TODO）。
    /// 【②〜⑤で使う予約地】溶岩の引き（低い道が沈む）・噴き出し口・炉の火の祭壇と扉・赤い光の深さ帯（データだけ。仕掛けは未実装）。
    /// 【注意】静的な値は書いた順に決まる＝エリアの個別の値は Areas の配列より前に書く（第 2 章で踏んだ）。
    /// </summary>
    internal static class VolcanoLayout
    {
        // ---- 章の表示（LoadingTable・物語のデータと同じ文字にそろえる。VolcanoLayoutTests がずれを検出する）
        public const string ChapterLabel = "第六章";
        public const string ChapterTitle = "溶岩の火山炉";

        public const float LavaLevel = 0f;
        public const float LavaFloor = -9f;          // 網の外（深い溶岩の湖）の基準の高さ
        public const float BoundaryRadius = 155f;    // これより外は越えられない岩の壁（コンパクト凝縮版）
        public const float BowlStart = 92f;          // すり鉢の壁が立ち上がり始める半径
        public const float BowlHeight = 36f;         // すり鉢の壁の高さ（底からの差）

        public static readonly Vector3 TerrainOrigin = new Vector3(-165f, -10f, -165f);
        public static readonly Vector3 TerrainSize = new Vector3(330f, 75f, 330f);

        // ---- 床の高さ（上 → 下。コンパクトに凝縮しつつ 38m の立体降下感を維持）
        public const float RimY = 38f, SlopeY = 33f, CorridorY = 28f, WorkshopY = 18f, PlazaY = 10f;
        public const float LiftY = 6.5f, ApproachY = 4f, AltarY = 2f;
        public const float LookoutY = 37f, LedgeY = 9.5f, CrucibleY = 27.5f;

        /// <summary>道の端をエリアの縁から内側へ入れる距離(m)。エリアの円の中は床の高さで決まるので、端を少し内側に置いて隙間を作らない。</summary>
        const float Inset = 2.5f;

        // ---- エリア（個別。Areas より前に書く。全周約 360m の高密度立体構造）
        static readonly TerrainNetwork.Area RimArea = new TerrainNetwork.Area("火口の縁", 0f, -96f, 14f, RimY);
        static readonly TerrainNetwork.Area SlopeArea = new TerrainNetwork.Area("灰の斜面", -50f, -72f, 11f, SlopeY);
        static readonly TerrainNetwork.Area CorridorArea = new TerrainNetwork.Area("炉の回廊", -74f, -20f, 18f, CorridorY);
        static readonly TerrainNetwork.Area WorkshopArea = new TerrainNetwork.Area("溶鉄の工房", -46f, 56f, 18f, WorkshopY);
        static readonly TerrainNetwork.Area PlazaArea = new TerrainNetwork.Area("冷えた溶岩の広場", 44f, 62f, 19f, PlazaY);
        static readonly TerrainNetwork.Area LiftArea = new TerrainNetwork.Area("鎖の昇降坑", 74f, 16f, 11f, LiftY);
        static readonly TerrainNetwork.Area ApproachArea = new TerrainNetwork.Area("炉の底の手前", 52f, -26f, 13f, ApproachY);
        static readonly TerrainNetwork.Area AltarArea = new TerrainNetwork.Area("炉心の祭壇", 0f, 6f, 26f, AltarY);
        static readonly TerrainNetwork.Area LookoutArea = new TerrainNetwork.Area("灰の見晴らし台", -34f, -112f, 7f, LookoutY);
        static readonly TerrainNetwork.Area LedgeArea = new TerrainNetwork.Area("冷えた岩棚", 56f, 98f, 7f, LedgeY);
        static readonly TerrainNetwork.Area CrucibleArea = new TerrainNetwork.Area("溶鉄の坩堝", -108f, 12f, 7f, CrucibleY);

        public static Vector3 RimCenter => RimArea.Center;
        public static Vector3 AltarCenter => AltarArea.Center;

        /// <summary>始まりの位置（火口の縁の南寄り。北＝眼下の炉心の祭壇を望む構図）。</summary>
        public static readonly Vector3 PlayerStart = new Vector3(0f, RimY, -101f);

        /// <summary>灯火台（最初の 1 基が始まりの復活地点）：火口の縁・炉の回廊・溶鉄の工房・炉の底の手前。</summary>
        internal static readonly (string name, Vector3 pos)[] Bonfires =
        {
            ("Bonfire_Rim", new Vector3(2f, RimY, -88f)),
            ("Bonfire_Corridor", new Vector3(-84f, CorridorY, -24f)),
            ("Bonfire_Workshop", new Vector3(-52f, WorkshopY, 64f)),
            ("Bonfire_FurnaceFloor", new Vector3(48f, ApproachY, -30f)),
        };

        /// <summary>全エリア（地図・地名・テストが使う）。上から下の順（宝箱用の寄り道島は廃止）。</summary>
        internal static readonly TerrainNetwork.Area[] Areas =
        {
            RimArea, SlopeArea, CorridorArea, WorkshopArea, PlazaArea, LiftArea, ApproachArea, AltarArea,
        };

        // ================================================================ 道

        /// <summary>エリアの縁（円の内側 Inset m）で、向こうのエリアの方を向いた点。y は床の高さ。</summary>
        static Vector3 Edge(TerrainNetwork.Area a, Vector3 toward)
        {
            Vector3 d = toward - a.Center; d.y = 0f;
            d = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
            return new Vector3(a.Center.x + d.x * (a.Radius - Inset), a.FloorY, a.Center.z + d.z * (a.Radius - Inset));
        }

        /// <summary>
        /// 2 つのエリアをつなぐ道。端はそれぞれの縁（その島の床の高さ）、間に 2 点を足して横へ少し曲げる（まっすぐの道は作り物に見えるため）。
        /// 高さは端から端へ直線（傾きが一定＝30° 以下かは VolcanoLayoutTests が確認）。
        /// </summary>
        static TerrainNetwork.Path Link(string name, float halfWidth, TerrainNetwork.Area from, TerrainNetwork.Area to, float bend)
        {
            Vector3 a = Edge(from, to.Center);
            Vector3 b = Edge(to, from.Center);
            Vector3 d = b - a; d.y = 0f;
            float len = d.magnitude;
            Vector3 side = len > 0.01f ? new Vector3(-d.z, 0f, d.x) / len : Vector3.right;
            Vector3 p1 = Vector3.Lerp(a, b, 0.33f) + side * bend;
            Vector3 p2 = Vector3.Lerp(a, b, 0.67f) - side * (bend * 0.6f);
            return new TerrainNetwork.Path(name, halfWidth, a, p1, p2, b);
        }

        /// <summary>
        /// 道。主ルートは南の縁から時計回りのらせん（半幅 4.5m → 3.5m）。寄り道は半幅 2.5m の細い行き止まり。
        /// 近道（炉の外周の近道）は炉の底の手前から火口の縁の東へ登る 1 本（一方通行の扉は ② で足す）。
        /// </summary>
        internal static TerrainNetwork.Path[] Paths => new[]
        {
            // ---- 主ルート：火口の縁 → 灰の斜面 → 炉の回廊 → 溶鉄の工房 → 冷えた広場 → 昇降坑 → 炉の底 → 祭壇
            Link("火口の縁から灰の斜面へ", 4.5f, RimArea, SlopeArea, 3f),
            Link("灰の斜面から炉の回廊へ", 4.5f, SlopeArea, CorridorArea, -4f),
            Link("炉の回廊から溶鉄の工房へ", 4.2f, CorridorArea, WorkshopArea, 4f),
            Link("溶鉄の工房から冷えた広場へ", 4.2f, WorkshopArea, PlazaArea, -4f),
            Link("冷えた広場から昇降坑へ", 3.8f, PlazaArea, LiftArea, 3f),
            Link("昇降坑から炉の底へ", 3.8f, LiftArea, ApproachArea, -3f),
            Link("炉心への低い道", 4.0f, ApproachArea, AltarArea, 0f),
            // ---- 近道：炉の底の手前 → 火口の縁の東（一方通行の扉）
            ShortcutPath(),
        };

        const string ShortcutName = "炉の外周の近道";

        static TerrainNetwork.Path ShortcutPath()
        {
            var m1 = new Vector3(64f, 10f, -56f);
            var m2 = new Vector3(56f, 22f, -80f);
            var m3 = new Vector3(34f, 32f, -94f);
            return new TerrainNetwork.Path(ShortcutName, 3.0f, Edge(ApproachArea, m1), m1, m2, m3, Edge(RimArea, m3));
        }

        /// <summary>
        /// 地面の高さ（網の外＝ここで全部決める）：深い溶岩の湖（-9m・小さなうねり）の外へ、すり鉢の壁（灰の斜面）が立ち上がり、
        /// 一番外（BoundaryRadius の外）は越えられない岩の壁。島の縁は TerrainNetwork が EdgeWidth で湖の底へ落とす（切り立った岸壁）。
        /// </summary>
        internal static float Outside(Vector3 world, float current)
        {
            float n = Mathf.PerlinNoise(world.x * 0.02f + 11f, world.z * 0.02f + 3f);
            float n2 = Mathf.PerlinNoise(world.x * 0.08f + 71f, world.z * 0.08f + 29f);
            float floor = LavaFloor + (n - 0.5f) * 3f + (n2 - 0.5f) * 1f;
            float r = new Vector2(world.x, world.z).magnitude;
            // すり鉢の壁：BowlStart から BoundaryRadius-7 までなめらかに BowlHeight だけ立ち上がる（傾きは最大でも 35° 前後）。
            float bowl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BowlStart, BoundaryRadius - 7f, r)) * BowlHeight;
            // 外周の岩の壁（越えられない高さ）。
            float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BoundaryRadius, BoundaryRadius + 14f, r)) * (25f + n * 10f);
            return floor + bowl + rock;
        }

        internal static TerrainNetwork Network => new TerrainNetwork(Areas, Paths, Outside)
        {
            EdgeWidth = 5f,
            EdgeJitter = 2.2f,
            Label = "VolcanoLayout",
        };

        /// <summary>
        /// 溶岩の設定：水面は動かない（0。② で「炉の鼓動」の満ち引きを足す）。深み（深さ 1.3m 超）に落ちたら最寄りの陸へ戻す
        /// （第 2・5 章の深みと同じ仕組み）。潮の水門・満ちる円は使わない。
        /// </summary>
        internal static TinkerTinker.Tide.TideSettings TideSettings()
        {
            var s = TinkerTinker.Tide.TideSettings.Default;
            s.SeaHigh = LavaLevel;
            s.SeaLow = LavaLevel;
            s.BasinHigh = s.BasinLow = LavaLevel;
            s.CanalHigh = s.CanalLow = LavaLevel;
            s.Basin = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            s.Canal = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            s.FloodRadius = 0f; // 満ちる円なし（ボスの 3 段階戦は ④ で）
            return s;
        }

        // ================================================================ 道の上の位置（予約地の置き場所に使う）

        /// <summary>名前の道の、水平距離で t(0..1) の位置（y も折れ線の高さで補間）。</summary>
        internal static Vector3 PathPoint(string pathName, float t)
        {
            foreach (var p in Paths)
                if (p.Name == pathName) return Along(p.Points, t);
            throw new System.ArgumentException("道が見つかりません：" + pathName);
        }

        static Vector3 Along(Vector3[] pts, float t)
        {
            float total = 0f;
            for (int i = 0; i + 1 < pts.Length; i++) total += Horizontal(pts[i], pts[i + 1]);
            float target = Mathf.Clamp01(t) * total, acc = 0f;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                float seg = Horizontal(pts[i], pts[i + 1]);
                if (acc + seg >= target && seg > 0.0001f) return Vector3.Lerp(pts[i], pts[i + 1], (target - acc) / seg);
                acc += seg;
            }
            return pts[pts.Length - 1];
        }

        static float Horizontal(Vector3 a, Vector3 b) => new Vector2(b.x - a.x, b.z - a.z).magnitude;

        // ================================================================ 探索の仕掛けの予約地（② 以降で使う。データだけ・仕掛けは未実装）

        /// <summary>
        /// 【溶岩の引き（② 溶岩の満ち引き）】炉の鼓動で溶岩が上下し、低い道が一定間隔で沈む。沈む道の候補（位置は道の上）。
        /// 溶岩の高さの幅は <see cref="EbbLavaHigh"/>（満ちた時）〜 <see cref="LavaLevel"/>（引いた時）。祭壇のボス部屋は沈めない。
        /// </summary>
        internal static (string name, Vector3 pos, float radius, string note)[] EbbPools => new[]
        {
            ("Hook_Ebb_LiftToFloor", PathPoint("昇降坑から炉の底へ", 0.85f), 5f, "昇降坑 → 炉の底の低い道＝満ちると沈む（引くのを待って渡る）"),
            ("Hook_Ebb_FloorToAltar", PathPoint("炉心への低い道", 0.5f), 5f, "炉の底の手前 → 祭壇の低い道＝満ちると沈む（ボス戦の前の最後の関門）"),
            ("Hook_Ebb_ShortcutLow", PathPoint(ShortcutName, 0.02f), 4f, "近道の登り口＝満ちている間は溶岩に浸かって通れない"),
        };

        /// <summary>
        /// 【② 層ごとの溶岩だまり】その層の祭壇へ向かう道の途中（祭壇より手前）。Layer の祭壇を灯すと低いまま固定される。
        /// 層 1＝灰の斜面→炉の回廊、層 2＝炉の回廊→溶鉄の工房（第 1 の扉の先）、層 3＝溶鉄の工房→冷えた広場（第 2 の扉の先）。
        /// EbbPools（祭壇の無い最後の関門）は layer 0＝常に脈打つ。
        /// </summary>
        internal static (string name, int layer, Vector3 pos, float radius, string note)[] LayerPools => new[]
        {
            ("Hook_Pool_L1", 1, PathPoint("灰の斜面から炉の回廊へ", 0.78f), 4f, "第一層の祭壇へ向かう道の溶岩だまり"),
            ("Hook_Pool_L2", 2, PathPoint("炉の回廊から溶鉄の工房へ", 0.82f), 4f, "第二層の祭壇へ向かう道の溶岩だまり"),
            ("Hook_Pool_L3", 3, PathPoint("溶鉄の工房から冷えた広場へ", 0.82f), 4f, "第三層の祭壇へ向かう道の溶岩だまり"),
        };

        /// <summary>溶岩が満ちた時の高さ(m)。炉の底の手前（5m）より低く、祭壇の低い道・近道の登り口が浸かる高さ。</summary>
        public const float EbbLavaHigh = 3.5f;

        /// <summary>【噴き出し口（D）】乗ると打ち上がる。行き先は高い脇道・隠し部屋・離れた岩棚（② で網にエリアを足して作る）。</summary>
        internal readonly struct Vent
        {
            public readonly string Name;
            public readonly Vector3 Pos;     // 噴き出し口（床の上）
            public readonly Vector3 Target;  // 打ち上がる先（ワールドの点。y は着地先の床の予定）
            public readonly string Note;
            public Vent(string name, Vector3 pos, Vector3 target, string note) { Name = name; Pos = pos; Target = target; Note = note; }
        }

        public static Vector3 CorridorCenter => CorridorArea.Center;
        public static Vector3 WorkshopCenter => WorkshopArea.Center;
        public static Vector3 PlazaCenter => PlazaArea.Center;
        public static Vector3 ApproachCenter => ApproachArea.Center;
        public static Vector3 SlopeCenter => SlopeArea.Center;
        public static Vector3 LiftCenter => LiftArea.Center;

        internal static readonly Vent[] Vents =
        {
            new Vent("Hook_Vent_Corridor", new Vector3(-66f, CorridorY, -30f), new Vector3(-48f, CorridorY + 8f, -52f), "炉の回廊 → 外壁の上の高い脇道"),
            new Vent("Hook_Vent_Workshop", new Vector3(-38f, WorkshopY, 44f), new Vector3(-22f, WorkshopY + 7f, 76f), "溶鉄の工房 → 隠し部屋"),
            new Vent("Hook_Vent_Plaza", new Vector3(54f, PlazaY, 52f), new Vector3(72f, PlazaY + 7f, 72f), "冷えた広場 → 離れた岩棚"),
        };

        /// <summary>
        /// 【炉の火の祭壇と扉（E）】各階の封印の炉台に灯して下への扉を開く。
        /// Layer＝階（1 炉の回廊・2 溶鉄の工房・3 冷えた広場）。Door＝灯すと開く扉＝その階から下へ降りる道の途中。
        /// </summary>
        internal readonly struct FurnaceAltar
        {
            public readonly string Name;
            public readonly int Layer;
            public readonly Vector3 Pos;      // 封印の炉台
            public readonly string DoorName;
            public readonly Vector3 DoorPos;  // 下への扉
            public readonly string Note;
            public FurnaceAltar(string name, int layer, Vector3 pos, string doorName, Vector3 doorPos, string note)
            {
                Name = name; Layer = layer; Pos = pos; DoorName = doorName; DoorPos = doorPos; Note = note;
            }
        }

        internal static FurnaceAltar[] FurnaceAltars => new[]
        {
            new FurnaceAltar("Hook_FurnaceAltar_1", 1, new Vector3(-68f, CorridorY, -8f),
                "Hook_FurnaceDoor_1", PathPoint("炉の回廊から溶鉄の工房へ", 0.45f), "第一層の炉台 → 溶鉄の工房への扉"),
            new FurnaceAltar("Hook_FurnaceAltar_2", 2, new Vector3(-40f, WorkshopY, 68f),
                "Hook_FurnaceDoor_2", PathPoint("溶鉄の工房から冷えた広場へ", 0.45f), "第二層の炉台 → 冷えた広場への扉"),
            new FurnaceAltar("Hook_FurnaceAltar_3", 3, new Vector3(34f, PlazaY, 74f),
                "Hook_FurnaceDoor_3", PathPoint("冷えた広場から昇降坑へ", 0.45f), "第三層の炉台 → 鎖の昇降坑への扉"),
        };

        /// <summary>近道の一方通行の扉（炉の底の手前 → 火口の縁。火口の縁の側からは開かない）。</summary>
        internal static Vector3 ShortcutDoorPos => PathPoint(ShortcutName, 0.55f);

        /// <summary>
        /// 【赤い光の深さ帯（J）】深いほど赤い光が濃く、最大 HP の上限がじわじわ下がる（圧迫感の味付け程度）。
        /// Depth＝0（山頂・薄い）〜 1（炉の底・濃い）。灯火台・浄化の炎で戻る予定。
        /// </summary>
        internal static (string name, Vector3 center, float radius, float depth)[] DepthZones => new[]
        {
            ("火口の縁", RimArea.Center, 22f, DepthAt(RimY)),
            ("灰の斜面", SlopeArea.Center, 18f, DepthAt(SlopeY)),
            ("炉の回廊", CorridorArea.Center, 26f, DepthAt(CorridorY)),
            ("溶鉄の工房", WorkshopArea.Center, 26f, DepthAt(WorkshopY)),
            ("冷えた溶岩の広場", PlazaArea.Center, 28f, DepthAt(PlazaY)),
            ("鎖の昇降坑", LiftArea.Center, 18f, DepthAt(LiftY)),
            ("炉の底の手前", ApproachArea.Center, 20f, DepthAt(ApproachY)),
            ("炉心の祭壇", AltarArea.Center, 32f, DepthAt(AltarY)),
        };

        /// <summary>高さ y の赤い光の濃さ 0..1（火口の縁の高さ＝0、祭壇の高さ＝1。直線）。</summary>
        internal static float DepthAt(float y) => Mathf.Clamp01(Mathf.InverseLerp(RimY, AltarY, y));

        /// <summary>これらの予約地を空のオブジェクトとして置くための一覧（名前・位置・メモ）。VolcanoBuilder が使う。</summary>
        internal static List<(string name, Vector3 pos, string note)> AllHooks()
        {
            var list = new List<(string, Vector3, string)>();
            foreach (var e in EbbPools) list.Add((e.name, e.pos, e.note));
            foreach (var e in LayerPools) list.Add((e.name, e.pos, e.note));
            foreach (var v in Vents) list.Add((v.Name, v.Pos, v.Note + " → 行き先 " + v.Target));
            foreach (var f in FurnaceAltars)
            {
                list.Add((f.Name, f.Pos, f.Note));
                list.Add((f.DoorName, f.DoorPos, f.Note));
            }
            list.Add(("Hook_ShortcutDoor", ShortcutDoorPos, "炉の外周の近道の一方通行の扉（炉の底の手前の側から開く）"));
            list.Add(("Hook_AltarArena", AltarArea.Center + new Vector3(0f, AltarY, 0f), "炉心の祭壇＝ボス部屋（円形の壁・3 段階戦。④）"));
            foreach (var d in DepthZones) list.Add(("Hook_Depth_" + d.name, d.center, "赤い光の深さ " + d.depth.ToString("0.00")));
            return list;
        }

        /// <summary>地図に描く輪＝網のエリアのまま。</summary>
        internal static bool IsLand(Vector3 world) => Network.IsWalkable(world);
    }
}

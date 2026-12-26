using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 第 2 章「水没した港」の歩ける所の網（エリアと道）。処理は第 1 章と共通（TerrainNetwork）、ここはデータだけ。
    ///
    /// 【高さの基準】満潮の水面＝高さ 0（`WaterLevelHigh`）。潮が引くと `WaterLevelLow`（-2.6m）まで下がる（第 2 段で作る潮の仕組み）。
    ///  ・陸（岬・造船所・倉庫街・鐘楼の島・祭殿）は水面より上。
    ///  ・沈んだ市場は -0.4m＝膝下の浅瀬（歩ける。足が少し重い＝第 3 段で）。
    ///  ・防波堤は -1.6m＝満潮では深みの下（泳げないので渡れない）→ 両方の水門を開けて潮が引くと現れる＝ボスへの道。
    /// 【網の外】深い海の底（約 -9m、±1.5m のうねり）。縁は 9m かけて海の底へ下る（岸の斜面）。
    /// 【配置】（北が上・300m 四方）南の岬（到着）→ 中央の市場（拠点・武将）→ 東の造船所／西の倉庫街（拠点・水門の塔）
    ///  → 倉庫街から北の土手道で鐘楼の島（光の謎解き）→ 北の防波堤 → 沖の祭殿（ボス）。
    /// 道の点は「エリアの縁でちょうど床の高さ」に置く（縁の内側の点はエリアの床と同じ高さ）。
    /// </summary>
    internal static class HarborLayout
    {
        public const float WaterLevelHigh = 0f;
        public const float WaterLevelLow = -2.6f;
        const float SeabedY = -9f;
        const float Keep = TerrainNetwork.Keep;

        public static readonly Vector3 CapeCenter = new Vector3(0f, 0f, -116f);
        public static readonly Vector3 MarketCenter = new Vector3(0f, 0f, -38f);
        public static readonly Vector3 ShipyardCenter = new Vector3(78f, 0f, -22f);
        public static readonly Vector3 WarehouseCenter = new Vector3(-78f, 0f, -18f);
        public static readonly Vector3 BellIslandCenter = new Vector3(-82f, 0f, 62f);
        public static readonly Vector3 ShrineCenter = new Vector3(0f, 0f, 108f);
        // 【注意】静的な値は書いた順に決まる。Areas より後ろに書くと、Areas を作る時点ではまだ (0,0,0) になる
        // （運河の岸が港の真ん中に出来て、防波堤に段差ができた）。エリアの中心は必ず Areas より前に書く。
        public static readonly Vector3 CanalShoreCenter = new Vector3(-79f, 0f, 17f);

        /// <summary>到着地点（岬の南寄り。北＝港を向いて目覚める）と最初の灯火台。</summary>
        public static readonly Vector3 PlayerStart = new Vector3(0f, 6f, -122f);
        public static readonly Vector3 FirstBonfire = new Vector3(5f, 6f, -118f);
        public const float CapeFloor = 6f;

        internal static readonly TerrainNetwork.Area[] Areas =
        {
            new TerrainNetwork.Area("灯台跡の岬", CapeCenter.x, CapeCenter.z, 16f, CapeFloor),
            new TerrainNetwork.Area("沈んだ市場", MarketCenter.x, MarketCenter.z, 30f, -0.4f),
            new TerrainNetwork.Area("造船所", ShipyardCenter.x, ShipyardCenter.z, 24f, 1.5f),
            new TerrainNetwork.Area("倉庫街", WarehouseCenter.x, WarehouseCenter.z, 24f, 2f),
            new TerrainNetwork.Area("鐘楼の島", BellIslandCenter.x, BellIslandCenter.z, 16f, 4f),
            // 倉庫街の北の運河の岸（運河を囲む陸。運河はここを Basin で掘る）。
            new TerrainNetwork.Area("運河の岸", CanalShoreCenter.x, CanalShoreCenter.z, 16f, 2f),
            new TerrainNetwork.Area("沖の祭殿", ShrineCenter.x, ShrineCenter.z, 26f, 1f),
        };

        internal static TerrainNetwork.Path[] Paths => new[]
        {
            // 岬から市場へ下る坂（岬の縁 z=-100 → 市場の縁 z=-68）。6m → -0.4m を 32m で（14° と 8°）。
            new TerrainNetwork.Path("岬→市場", 6f, P(0f, CapeFloor, -102f), P(0f, 2f, -86f), P(2f, -0.4f, -70f)),
            // 市場から東の造船所・西の倉庫街へ上がる（浅瀬から陸へ）。
            new TerrainNetwork.Path("市場→造船所", 6f, P(26f, -0.4f, -33f), P(55f, 1.5f, -26f)),
            new TerrainNetwork.Path("市場→倉庫街", 6f, P(-26f, -0.4f, -32f), P(-55f, 2f, -23f)),
            // 倉庫街の北から鐘楼の島への土手道。
            // 運河の岸（2m）を通り、浮き橋で運河を渡って、島の縁（4m）へ登る。
            new TerrainNetwork.Path("倉庫街→鐘楼の島", 4f, P(-78f, 2f, 4f), P(-80f, 2f, 33f), P(-82f, 4f, 47f)),
            // 防波堤：市場の北から沖の祭殿へ。満潮では -1.6m の深みの下（潮が引くと現れる）。
            new TerrainNetwork.Path("防波堤", 4.5f, P(0f, -0.4f, -10f), P(0f, -1.6f, 14f), P(0f, -1.6f, 64f), P(0f, 1f, 83f)),
        };

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        // ---------------------------------------------------------------- 潮の謎解き（第 2 段）

        /// <summary>
        /// 東の船渠：造船所の北の、海に面した縁の長方形の掘り込み（底 -4.4m）。北の辺の向こうは約 3m の堤を挟んで海
        /// （掘り込みの外は網の高さなので、海の際まで掘ると海の底が掘り込みの底まで持ち上がって海とつながってしまう＝堤を必ず残す）。
        /// 南の辺だけ 14m の坂（造船所の床 1.5m から底へ 22°）、他の 3 辺は切り立った岸壁。満潮（東の水門が閉じている）では水位 0 で
        /// 底は深み＝入れない。東の水門を開けると水が抜け、底へ下りられる。
        /// 【2026-10-13】以前は造船所の真ん中に掘った穴で、海ともつながらず水門の塔も遠く、フィールドに変な穴が開いているように見えた。
        /// </summary>
        internal static readonly TerrainNetwork.Basin Dock =
            new TerrainNetwork.Basin("船渠", 71f, -26f, 87f, -3f, -4.4f, wallN: 1.2f, wallS: 14f, wallE: 1.2f, wallW: 1.2f);

        /// <summary>
        /// 西の運河：運河の岸を東西に掘った水路（底 -3.6m）。西の端は約 3m の堤を挟んで海＝水門で海から仕切って水を溜めている。
        /// 東の辺だけ 11m の坂（岸 2m から底へ 27°）、他は岸壁。土手道を横切る所に浮き橋（運河の水面に浮かぶ）。
        /// 運河は海より高く（1.6m）水を溜めていて、浮き橋の上面が土手道とそろう。
        /// 西の水門を開けると水が抜けて浮き橋が底に沈む＝島へ渡れなくなる代わりに、運河の底（西の端＝海の口の手前に宝箱）へ行ける。
        /// 【2026-10-13】水門の塔を運河の口の脇へ移し、坂を東へ（前は西が坂・東の端に宝箱で、海とのつながりが見えなかった）。
        /// </summary>
        internal static readonly TerrainNetwork.Basin Canal =
            new TerrainNetwork.Basin("運河", -91f, 13f, -65f, 21f, -3.6f, wallN: 1f, wallS: 1f, wallE: 11f, wallW: 1f);

        /// <summary>浮き橋（土手道の幅＝8m、運河の幅より少し長い）の中心と大きさ。</summary>
        public static readonly Vector3 BridgeCenter = new Vector3(-79.2f, 0f, 17f);
        public static readonly Vector3 BridgeSize = new Vector3(8f, 0.6f, 9.4f);

        /// <summary>水門の塔（陸の上。船渠・運河の海の口の脇＝堤のたもと）。運河の塔は倉庫街の側（南）＝水を抜いても戻れる側。</summary>
        public static readonly Vector3 EastTower = new Vector3(91f, 0f, -4f);
        public static readonly Vector3 WestTower = new Vector3(-88f, 0f, 9f);

        /// <summary>水を抜いた時だけ行ける宝箱（船渠の底の北の端・運河の底の西の端＝どちらも海の口の手前）。</summary>
        public static readonly Vector3 DockChest = new Vector3(79f, 0f, -5.4f);
        public static readonly Vector3 CanalChest = new Vector3(-88.5f, 0f, 17f);

        // ---------------------------------------------------------------- 拠点と雑魚（第 3 段）

        /// <summary>
        /// 拠点 3 つ：市場の真ん中（岬から下りると最初に見える）・造船所の入口（船渠の西、掘り込みに掛からない）・倉庫街の入口（水門の塔の手前）。
        /// 第 1 章より守備隊が多く（8 体）、兵長が出るまで 10 体倒す。
        /// </summary>
        internal static readonly BaseCampBuilder.CampSpec[] Camps =
        {
            new BaseCampBuilder.CampSpec { Name = "市場の拠点", Position = new Vector3(0f, 0f, -34f), Seed = 41, GarrisonSize = 8, KillsToCommander = 10 },
            new BaseCampBuilder.CampSpec { Name = "造船所の拠点", Position = new Vector3(62f, 0f, -24f), Seed = 53, GarrisonSize = 8, KillsToCommander = 10 },
            new BaseCampBuilder.CampSpec { Name = "倉庫街の拠点", Position = new Vector3(-66f, 0f, -24f), Seed = 67, GarrisonSize = 8, KillsToCommander = 10 },
        };

        /// <summary>港の武将が降りてくる所（市場の南寄り＝岬から下りてきたプレイヤーの正面。市場の拠点 (0,-34) の手前）。</summary>
        public static readonly Vector3 GeneralSpawn = new Vector3(0f, 0f, -48f);

        /// <summary>雑魚の難しさ（第 1 章比）：HP・体幹 1.3 倍、攻撃 1.3 倍、攻撃後の隙 0.85 倍。</summary>
        public const float GruntHp = 1.3f, GruntDamage = 1.3f, GruntRecovery = 0.85f;

        /// <summary>潮の設定（水の区画＝船渠・運河の範囲）。</summary>
        internal static TinkerTinker.Tide.TideSettings TideSettings()
        {
            var s = TinkerTinker.Tide.TideSettings.Default;
            s.SeaHigh = WaterLevelHigh;
            s.SeaLow = WaterLevelLow;
            s.BasinHigh = 0f;
            s.BasinLow = Dock.FloorY - 0.4f;  // 底より下＝乾く
            s.CanalHigh = 1.6f;
            s.CanalLow = Canal.FloorY - 0.3f;
            s.Basin = new TinkerTinker.Tide.TideRegion(Dock.XMin, Dock.ZMin, Dock.XMax, Dock.ZMax);
            s.Canal = new TinkerTinker.Tide.TideRegion(Canal.XMin, Canal.ZMin, Canal.XMax, Canal.ZMax);
            return s;
        }

        /// <summary>第 2 章の網。網の外は深い海の底（うねりつき）、縁は 9m の岸の斜面。</summary>
        internal static TerrainNetwork Network => new TerrainNetwork(Areas, Paths, Seabed)
        {
            EdgeWidth = 9f,
            EdgeJitter = 3f,
            Label = "HarborLayout",
            Basins = new[] { Dock, Canal },
        };

        /// <summary>海の底の高さ：-9m に大きなうねり（±1.5m）。</summary>
        internal static float Seabed(Vector3 world, float current)
        {
            float n = Mathf.PerlinNoise(world.x * 0.03f + 71f, world.z * 0.03f + 19f);
            return SeabedY + (n - 0.5f) * 3f;
        }
    }
}

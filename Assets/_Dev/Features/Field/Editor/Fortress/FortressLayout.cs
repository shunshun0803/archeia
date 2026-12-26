using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章「嵐の海上要塞」の地形の網とデータ表（FortressBuilder が使う）。水面の高さ＝0（海）。
    ///
    /// 【世界】荒れた夜の海に、古代アルケイアの要塞が岩礁の島々として点在する（群島の要塞）。島は石の堤道でつながる。
    ///   網の外は深い海（-9m 前後のうねり）＝落ちたら第 2 章の深みと同じ仕組みで最寄りの陸へ戻す（TideConfig）。
    /// 【配置（南→北）】上陸の桟橋 → 長い外海壁の堤道 → 下の稜堡の中庭（群れの主戦場・将来の拠点）
    ///   ├ 西の砲台（砲・避雷針）  ├ 東の船渠と工房（将来の拠点）  ├ 内郭（高い）→ 東の灯台の岩（最も高い）
    ///   └ 内郭の北から長い堤道 → 嵐の祭壇（ボスの甲板。海面すれすれ＝将来沈む）。
    ///   寄り道：東の岩棚（宝箱）・封印の宝物庫。（西の見張り岩・崩れた東の堤は中身が無いので削った）
    /// 【二層の道】城壁の上（速いが落雷にさらされる）＝稜堡の西・東の城壁歩廊（FortressArchitecture）／
    ///   地下の暗渠（安全だが暗い遠回り）＝西の砲台の足元から桟橋の近くまでの低い屋根つきの通路。
    /// 【電線の滑空（②で実装）】避雷針の塔どうしを太い電線がつなぐ。このファイルに塔と電線の組を**データとして**持つ（<see cref="Rods"/>・<see cref="Cables"/>）。
    ///   ①ではまだ滑れない。見えるのは塔・電線のランドマークだけ。
    /// 【動く嵐の目（②で実装）】島々の間に長い見通しを残してある（嵐の位置が遠くから読めるように）。
    /// </summary>
    internal static class FortressLayout
    {
        public const float WaterLevel = 0f;
        public const float SeaFloor = -9f;           // 網の外（深い海）の基準の高さ
        public const float BoundaryRadius = 205f;    // これより外は遠い岩の影（海の外へ出られない）

        public static readonly Vector3 TerrainOrigin = new Vector3(-220f, -10f, -220f);
        public static readonly Vector3 TerrainSize = new Vector3(440f, 80f, 440f);

        // ---- 島（エリア）。【注意】静的な値は書いた順に決まる＝中心は Areas より前に書く（第 2 章で踏んだ）。
        public static readonly Vector3 PierCenter = new Vector3(0f, 0f, -182f);          // 上陸の桟橋（到着・灯火台）
        public static readonly Vector3 CourtyardCenter = new Vector3(0f, 0f, -85f);      // 下の稜堡の中庭（主戦場・将来の拠点）
        public static readonly Vector3 BatteryCenter = new Vector3(-80f, 0f, -52f);      // 西の砲台
        public static readonly Vector3 DockCenter = new Vector3(88f, 0f, -70f);          // 東の船渠と工房（将来の拠点）
        public static readonly Vector3 KeepCenter = new Vector3(0f, 0f, 15f);            // 内郭（高い）
        public static readonly Vector3 LighthouseCenter = new Vector3(100f, 0f, 12f);    // 灯台の岩（最も高い）
        public static readonly Vector3 AltarGateCenter = new Vector3(0f, 0f, 138f);      // 祭壇の手前の小島（灯火台）
        public static readonly Vector3 AltarCenter = new Vector3(0f, 0f, 182f);          // 嵐の祭壇（ボスの甲板）
        public static readonly Vector3 EastLedgeCenter = new Vector3(150f, 0f, -40f);    // 東の岩棚（寄り道・宝箱）
        public static readonly Vector3 VaultCenter = new Vector3(-52f, 0f, 40f);         // 封印の宝物庫（呼び針の仕掛けの予定地）

        public const float PierY = 2.5f, CourtyardY = 5f, BatteryY = 7.5f, DockY = 3f, KeepY = 14f, LighthouseY = 24f;
        public const float AltarGateY = 3.5f, AltarY = 1.2f, EastLedgeY = 6f, VaultY = 13f, CulvertY = 1.2f;
        /// <summary>祭壇の甲板（四角い板）の上面。海面 0 の少し上＝将来、沈ませる。</summary>
        public const float DeckTop = 1.5f;
        public const float DeckSize = 44f;
        /// <summary>サメ戦の水中の形態（HP 30%）で祭壇に満ちる水：円の半径・水位（甲板の上 0.5m＝膝まで）・満ちる速さ(m/秒。満ちる時は 1.6 倍＝約 3 秒で 2m)。</summary>
        public const float FloodRadius = 26f, FloodLevel = 2.0f, FloodSpeed = 0.42f;

        public static readonly Vector3 PlayerStart = new Vector3(0f, PierY, -190f);
        public static readonly Vector3 FirstBonfire = new Vector3(8f, PierY, -178f);

        /// <summary>灯火台（最初の 1 基が始まりの復活地点）：桟橋・中庭・内郭・祭壇の手前。</summary>
        internal static readonly (string name, Vector3 pos)[] Bonfires =
        {
            ("Bonfire_Pier", FirstBonfire),
            ("Bonfire_Courtyard", new Vector3(-22f, CourtyardY, -78f)),
            ("Bonfire_Keep", new Vector3(10f, KeepY, -8f)),
            ("Bonfire_AltarGate", new Vector3(6f, AltarGateY, 138f)),
        };

        internal static readonly TerrainNetwork.Area[] Areas =
        {
            new TerrainNetwork.Area("上陸の桟橋", PierCenter.x, PierCenter.z, 14f, PierY),
            new TerrainNetwork.Area("下の稜堡の中庭", CourtyardCenter.x, CourtyardCenter.z, 38f, CourtyardY),
            new TerrainNetwork.Area("西の砲台", BatteryCenter.x, BatteryCenter.z, 22f, BatteryY),
            new TerrainNetwork.Area("東の船渠", DockCenter.x, DockCenter.z, 22f, DockY),
            new TerrainNetwork.Area("内郭", KeepCenter.x, KeepCenter.z, 30f, KeepY),
            new TerrainNetwork.Area("灯台の岩", LighthouseCenter.x, LighthouseCenter.z, 14f, LighthouseY),
            new TerrainNetwork.Area("祭壇の手前の小島", AltarGateCenter.x, AltarGateCenter.z, 10f, AltarGateY),
            new TerrainNetwork.Area("嵐の祭壇", AltarCenter.x, AltarCenter.z, 27f, AltarY),
            new TerrainNetwork.Area("東の岩棚", EastLedgeCenter.x, EastLedgeCenter.z, 9f, EastLedgeY),
            new TerrainNetwork.Area("封印の宝物庫", VaultCenter.x, VaultCenter.z, 9f, VaultY),
        };

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>
        /// 道（堤道）。歩ける幅は片側 4.5m（外海壁）〜2.5m（寄り道）。エリアの縁でちょうどその島の床の高さに置く。
        /// 全部の道は 30° 以下（FortressBuilder が確認）。
        /// </summary>
        internal static TerrainNetwork.Path[] Paths => new[]
        {
            // ---- 主ルート：桟橋 → 外海壁 → 中庭 → 内郭 → 祭壇
            new TerrainNetwork.Path("外海壁の堤道", 4.5f, P(0f, PierY, -172f), P(5f, 3.2f, -150f), P(-4f, 4.0f, -132f), P(0f, CourtyardY, -118f)),
            new TerrainNetwork.Path("内郭への大坂", 3.5f, P(0f, CourtyardY, -49f), P(-14f, 8.5f, -36f), P(-12f, 12f, -24f), P(-6f, KeepY, -14f)),
            new TerrainNetwork.Path("祭壇への長い堤道", 3.5f, P(0f, KeepY, 43f), P(8f, 10f, 80f), P(-6f, 6.5f, 112f), P(0f, AltarGateY, 130f)),
            new TerrainNetwork.Path("祭壇の門前の坂", 3.5f, P(0f, AltarGateY, 146f), P(0f, AltarY, 157f)),
            // ---- 西：砲台（どちらの順でもよい）
            new TerrainNetwork.Path("西の砲台への堤道", 3.5f, P(-33.3f, CourtyardY, -71.3f), P(-47f, 6.2f, -66f), P(-60.6f, BatteryY, -60f)),
            // ---- 東：船渠
            new TerrainNetwork.Path("東の船渠への堤道", 3.5f, P(35.5f, CourtyardY, -78.9f), P(51f, 4f, -76f), P(67.3f, DockY, -73.5f)),
            // ---- 灯台の岩へ（内郭の東から）
            new TerrainNetwork.Path("灯台への堤道", 3.5f, P(29f, KeepY, 14f), P(58f, 19f, 13f), P(87f, LighthouseY, 12f)),
            // ---- 寄り道・行き止まり
            new TerrainNetwork.Path("東の岩棚への小道", 2.5f, P(108f, DockY, -68f), P(130f, 5f, -52f), P(144f, EastLedgeY, -43f)),
            new TerrainNetwork.Path("封印の宝物庫への小道", 2.5f, P(-27f, KeepY, 32f), P(-45f, 13.4f, 38f)),
            // ---- 地下の暗渠（屋根つき・暗い・安全な遠回り）：砲台の南の階段の下から桟橋のそばへ。
            new TerrainNetwork.Path("暗渠", 2.6f, P(-90f, CulvertY, -82f), P(-84f, CulvertY, -118f), P(-62f, CulvertY, -152f), P(-38f, CulvertY, -170f), P(-20f, CulvertY, -179f), P(-12f, 2.5f, -180f)),
        };

        /// <summary>
        /// 地面の高さ（網の外＝ここで全部決める）：深い海（-9m・大きなうねり）。外周は遠い岩の影（越えられない）。
        /// 島の周りの縁は TerrainNetwork が EdgeWidth で海の底へ落とす（切り立った岸壁＝堤道の両脇は落ちる）。
        /// </summary>
        internal static float Outside(Vector3 world, float current)
        {
            float n = Mathf.PerlinNoise(world.x * 0.02f + 11f, world.z * 0.02f + 3f);
            float n2 = Mathf.PerlinNoise(world.x * 0.08f + 71f, world.z * 0.08f + 29f);
            float h = SeaFloor + (n - 0.5f) * 4f + (n2 - 0.5f) * 1.2f;
            float r = new Vector2(world.x, world.z).magnitude;
            float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BoundaryRadius, BoundaryRadius + 12f, r)) * (14f + n * 10f);
            return h + rock;
        }

        internal static TerrainNetwork Network => new TerrainNetwork(Areas, Paths, Outside)
        {
            EdgeWidth = 5f,
            EdgeJitter = 2.2f,
            Label = "FortressLayout",
        };

        /// <summary>海の設定：水面は動かない（0）。深み（水深 1.3m 超）に落ちたら最寄りの陸へ戻す（第 2 章の深みと同じ）。</summary>
        internal static TinkerTinker.Tide.TideSettings TideSettings()
        {
            var s = TinkerTinker.Tide.TideSettings.Default;
            s.SeaHigh = WaterLevel;
            s.SeaLow = WaterLevel;
            s.BasinHigh = s.BasinLow = WaterLevel;
            s.CanalHigh = s.CanalLow = WaterLevel;
            s.Basin = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            s.Canal = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            // 嵐の祭壇：サメの水中の形態で甲板が沈むと水が満ちる（形態変化の合図では満ちない＝サメの Presenter が SetFlooded する）。
            s.FloodCenter = new Vector2(AltarCenter.x, AltarCenter.z);
            s.FloodRadius = FloodRadius;
            s.FloodLevel = FloodLevel;
            s.FloodManual = true;
            s.Speed = FloodSpeed;
            return s;
        }

        // ================================================================ 避雷針の塔と電線（②で使うデータ）

        /// <summary>避雷針の塔 1 基。Base＝塔の足元の床の高さ、Mast＝石の台の上へ伸びる鉄の柱の高さ（先端＝電線の端）。</summary>
        internal readonly struct Rod
        {
            public readonly string Id;
            public readonly string Label;
            public readonly Vector3 Pos; // x, 足元の床の高さ, z
            public readonly float Mast;  // 床からの先端の高さ(m)
            public Rod(string id, string label, float x, float baseY, float z, float mast)
            {
                Id = id; Label = label; Pos = new Vector3(x, baseY, z); Mast = mast;
            }
            public Vector3 Top => new Vector3(Pos.x, Pos.y + Mast, Pos.z);
        }

        /// <summary>
        /// 避雷針の塔：灯台・内郭・砲台・中庭（西・南）・外海壁・船渠の 7 基（塔は島の「高い所・金属の上」＝落雷の的）。
        /// 先端の高さ＝床＋Mast。電線の向きは「高い先端 → 低い先端」（滑り降りる）。
        /// </summary>
        internal static readonly Rod[] Rods =
        {
            new Rod("lighthouse_s", "灯台の避雷針", 98f, LighthouseY, -1f, 18f),
            new Rod("dock_n", "船渠の避雷針", 92f, DockY, -50f, 14f),
            new Rod("keep_w", "内郭の避雷針", -22f, KeepY, -1f, 20f),
            new Rod("battery_ne", "砲台の避雷針", -64f, BatteryY, -38f, 20f),
            new Rod("courtyard_w", "中庭の避雷針", -34f, CourtyardY, -86f, 14f),
            new Rod("courtyard_s", "中庭南の避雷針", 10f, CourtyardY, -112f, 14f),
            new Rod("seawall", "外海壁の避雷針", 14f, 3.2f, -150f, 22f),
        };

        /// <summary>電線の組（②の滑空）。from（高い）→ to（低い）。長さ 25〜60m・下り・間に何も無いこと（FortressBuilder が確認して警告する）。</summary>
        internal static readonly (string id, string from, string to, string note)[] Cables =
        {
            ("lighthouse_dock", "lighthouse_s", "dock_n", "灯台 → 東の船渠（海を渡る。地上は内郭から回り道）"),
            ("keep_battery", "keep_w", "battery_ne", "内郭 → 西の砲台（海を渡る）"),
            ("battery_courtyard", "battery_ne", "courtyard_w", "西の砲台 → 下の中庭（城壁の上から降りる）"),
            ("seawall_courtyard", "seawall", "courtyard_s", "外海壁の塔 → 中庭（堤道の上から稜堡へ）"),
        };

        internal static Rod FindRod(string id)
        {
            foreach (var r in Rods) if (r.Id == id) return r;
            throw new System.ArgumentException("避雷針の塔が見つかりません：" + id);
        }

        // ================================================================ 探索の仕掛けの予約地（②〜⑤で使う）

        /// <summary>仕掛けを置くために空けてある場所（目印の空オブジェクトを FortressBuilder が置く）。</summary>
        internal static readonly (string name, Vector3 pos, string note)[] Hooks =
        {
            ("Hook_KeepSouthGate", new Vector3(0f, KeepY, -17f), "内郭の南門"),
            ("Hook_HiddenWallRoom", new Vector3(-30f, CourtyardY, -106f), "中庭の南西の城壁＝壊せる壁の隠し部屋"),
            ("Hook_KeepPierShortcutDoor", new Vector3(-20f, KeepY, 6f), "内郭 → 桟橋の一方通行の近道の扉"),
            ("Hook_LiftShaft", new Vector3(78f, DockY, -56f), "昇降機の縦穴（船渠 → 内郭）"),
            ("Hook_SealedVault", new Vector3(-50f, VaultY, 40f), "封印の宝物庫（横の避雷針で雷を呼ぶ）"),
            ("Hook_LighthouseTop", new Vector3(100f, LighthouseY + 12f, 12f), "灯台の頂＝地図が広がる見晴らし"),
            ("Hook_CulvertWestEntrance", new Vector3(-90f, CulvertY, -81f), "暗渠の西の入口（砲台の階段の下）"),
            ("Hook_CulvertPierExit", new Vector3(-14f, 2.5f, -180f), "暗渠の桟橋側の出口"),
        };

        // ================================================================ 地図・名前

        /// <summary>地図に描く輪＝網のエリアのまま。</summary>
        internal static bool IsLand(Vector3 world) => Network.IsWalkable(world);
    }
}

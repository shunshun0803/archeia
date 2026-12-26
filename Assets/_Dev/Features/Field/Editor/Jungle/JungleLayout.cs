using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」の地形の網（JungleBuilder が使う）。水面の高さ＝0（濠と涸れた水路にだけ見える）。
    ///
    /// 【2026-10-20 に作り直し】岩の崖の谷を段々に登る形にしたら「谷の中に石柱が立っているだけ」で寺院・遺跡らしさが薄く、
    ///   平面を歩くだけだった（ユーザーの感想）。→ アンコール（大樹の根に呑まれた石の寺院）＋密林に散らばる遺跡群、
    ///   高さは**地形の崖ではなく建物**（石積みの基壇・回廊・塔＝TempleKit、当たり判定つき）で作り、立体的に探索させる。
    /// 【地形の役目】開けた密林の床（4m 前後のゆるい起伏）と、東西に横切る**濠**（水面 0・底 -4m＝落ちたら最寄りの陸へ戻す）、
    ///   地方の外周の丘（越えられない）だけ。歩ける床は広く、道は遺跡と木々と建物で作る。
    /// 【配置（南→北）】苔むした参道口 → 密林に散らばる遺跡（大樹に呑まれた小寺院・西の廃塔・東の崩れた僧院・拠点）→
    ///   濠（ナーガの欄干の参道に跳ね橋）→ 外回廊の楼門 → 内の中庭 → 月の回廊の基壇 → 中央の大塔 → 空中の石橋 → 蛇神の祭壇の岩山。
    /// </summary>
    internal static class JungleLayout
    {
        public const float WaterLevel = 0f;
        public const float FloorY = 4f;            // 密林の床（南）
        public const float EnclosureFloorY = 6f;   // 濠の北の寺院の敷地
        const float MoatFloor = -4f;
        public const float MoatZ = 20f;            // 濠の中心線（z）
        public const float MoatHalfWidth = 13f;
        public const float BoundaryRadius = 196f;  // これより外は丘（越えられない）

        // 【注意】静的な値は書いた順に決まる。エリアの中心は Areas より前に書く（第 2 章で踏んだ）。
        public static readonly Vector3 EntranceCenter = new Vector3(0f, 0f, -176f);
        public static readonly Vector3 SmallTempleCenter = new Vector3(-12f, 0f, -118f);   // 大樹に呑まれた小寺院（根の回廊）
        public static readonly Vector3 RuinFieldCenter = new Vector3(0f, 0f, -55f);        // 散らばる遺跡（拠点）
        public static readonly Vector3 GearTowerCenter = new Vector3(-118f, 0f, -45f);     // 西の廃塔（頂に大歯車）
        public static readonly Vector3 MonasteryCenter = new Vector3(118f, 0f, -70f);      // 東の崩れた僧院
        public static readonly Vector3 SluiceCenter = new Vector3(-92f, 0f, 20f);          // 濠の西の端の涸れた水路（底に水車）
        public const float SluiceFloorY = 0.5f;
        public static readonly Vector3 EnclosureCenter = new Vector3(0f, 0f, 96f);         // 外回廊に囲まれた敷地
        public const float EnclosureHalfX = 76f, EnclosureHalfZ = 56f; // 2026-10-21 に東西 66 → 76（回廊の幅 8 → 12、建物を全体に大きく）
        public static readonly Vector3 AltarCenter = new Vector3(0f, 0f, 188f);            // 蛇神の祭壇（岩山の上、④）
        public const float AltarFloorY = 30f;

        // 屋内で戦う大広間（2026-10-21「室内での戦闘」）。雑魚は地形の高さに立つので、広間の床の下の地形をその高さで平らにする（HallPads）。
        public static readonly Vector3 MonasteryHallCenter = new Vector3(116f, 0f, -70f);  // 僧院の大伽藍（44×32m、拠点が中にある）
        public static readonly Vector2 MonasteryHallSize = new Vector2(52f, 38f);
        public static readonly Vector3 ArchiveHallCenter = new Vector3(-52f, 0f, 100f);    // 外回廊の中の経蔵（22×32m、中庭の拠点が中にある。西の回廊の内側の縁に寄せる）
        public static readonly Vector2 ArchiveHallSize = new Vector2(22f, 32f);
        internal static readonly (Vector3 center, Vector2 size, float y)[] HallPads =
        {
            (MonasteryHallCenter, MonasteryHallSize, FloorY),
            (ArchiveHallCenter, ArchiveHallSize, EnclosureFloorY),
        };

        /// <summary>p が大広間の中（外周から margin 内側まで）か。木・茂みを中に立てないために使う。</summary>
        internal static bool InsideHall(Vector3 p, float margin)
        {
            foreach (var (c, size, _) in HallPads)
                if (Mathf.Abs(p.x - c.x) < size.x * 0.5f + margin && Mathf.Abs(p.z - c.z) < size.y * 0.5f + margin) return true;
            return false;
        }

        public static readonly Vector3 PlayerStart = new Vector3(0f, FloorY, -188f);
        public static readonly Vector3 FirstBonfire = new Vector3(8f, FloorY, -178f);

        // 跳ね橋：濠の南の岸（z=6）から北の岸（z=34）へ、ナーガの欄干の参道（床 6m）の途中に架かる。軸は北の岸。
        public static readonly Vector3 BridgeHinge = new Vector3(0f, EnclosureFloorY, 34f);
        public const float BridgeLength = 28f;
        public const float BridgeWidth = 8f;

        /// <summary>灯火台（最初の 1 基が始まりの復活地点）。</summary>
        internal static readonly (string name, Vector3 pos)[] Bonfires =
        {
            ("Bonfire_Entrance", FirstBonfire),
            ("Bonfire_RuinField", new Vector3(-20f, FloorY, -88f)),   // 散らばる遺跡の南
            ("Bonfire_Enclosure", new Vector3(18f, EnclosureFloorY, 56f)), // 楼門をくぐった内の中庭
            ("Bonfire_GearTower", new Vector3(-100f, FloorY, -36f)),  // 西の廃塔の東の足元（登る前）
            ("Bonfire_Monastery", new Vector3(85f, FloorY, -66f)),    // 僧院の大伽藍の西の扉の前（中は拠点）
        };

        internal static readonly TerrainNetwork.Area[] Areas =
        {
            // 南の密林の床（濠より南の全部）。形は外周の丘（Outside）と濠で決まるので、ここでは大きな円で「歩ける」とする。
            new TerrainNetwork.Area("密林の床", 0f, -70f, 150f, TerrainNetwork.Keep),
            // 濠の北の寺院の敷地（外回廊の外周より少し広い）。
            new TerrainNetwork.Area("寺院の敷地", EnclosureCenter.x, EnclosureCenter.z, 92f, TerrainNetwork.Keep),
        };

        // 道は塗り（土の参道）のためだけ。高さは Keep（床のまま）。
        internal static TerrainNetwork.Path[] Paths => new[]
        {
            new TerrainNetwork.Path("参道", 3.5f, P(0f, TerrainNetwork.Keep, -170f), P(-6f, TerrainNetwork.Keep, -140f), P(-4f, TerrainNetwork.Keep, -100f), P(0f, TerrainNetwork.Keep, -40f), P(0f, TerrainNetwork.Keep, -2f)),
            new TerrainNetwork.Path("西の廃塔への小道", 2.5f, P(-20f, TerrainNetwork.Keep, -70f), P(-70f, TerrainNetwork.Keep, -60f), P(-100f, TerrainNetwork.Keep, -48f)),
            new TerrainNetwork.Path("東の僧院への小道", 2.5f, P(20f, TerrainNetwork.Keep, -70f), P(70f, TerrainNetwork.Keep, -78f), P(100f, TerrainNetwork.Keep, -72f)),
            new TerrainNetwork.Path("涸れた水路への小道", 2.5f, P(-60f, TerrainNetwork.Keep, -30f), P(-80f, TerrainNetwork.Keep, -32f), P(-92f, TerrainNetwork.Keep, -26f)), // 底へは南の端の階段から
        };

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>
        /// 地面の高さ（網の外＝ここで全部決める）：南の密林の床 4m（±1.5m のうねり）、濠の北の敷地 6m、
        /// 濠（東西の帯、底 -4m）、北の岩山（祭壇、頂 30m の台地）、外周の丘（中心から 196m より外で 30m 以上に盛り上がる）。
        /// </summary>
        internal static float Outside(Vector3 world, float current)
        {
            float n = Mathf.PerlinNoise(world.x * 0.03f + 41f, world.z * 0.03f + 13f);
            float n2 = Mathf.PerlinNoise(world.x * 0.09f + 5f, world.z * 0.09f + 77f);
            // 南の床 4m → 濠の北 6m（濠の幅の中で切り替え）。
            float north = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MoatZ - 6f, MoatZ + 6f, world.z));
            float floor = Mathf.Lerp(FloorY, EnclosureFloorY, north) + (n - 0.5f) * 3f + (n2 - 0.5f) * 0.6f;
            // 寺院の敷地の中は平らに（建物を置くため）。
            float inEncl = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(world.x - EnclosureCenter.x) - EnclosureHalfX - 6f,
                                                         Mathf.Abs(world.z - EnclosureCenter.z) - EnclosureHalfZ - 6f) / 10f);
            floor = Mathf.Lerp(floor, EnclosureFloorY, Mathf.Clamp01(inEncl));

            // 濠：東西の帯（縁はゆるく蛇行、岸は 4m で切り立つ石の岸＝建物の岸壁は TempleKit で足す）。
            float wobble = (Mathf.PerlinNoise(world.x * 0.01f + 7f, 3f) - 0.5f) * 6f;
            float dz = Mathf.Abs(world.z - (MoatZ + wobble));
            float moat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MoatHalfWidth - 2f, MoatHalfWidth + 2f, dz));
            float h = Mathf.Lerp(floor, MoatFloor + (n - 0.5f) * 0.8f, moat);

            // 濠の西の端の涸れた水路：濠から南へ 30m 伸びる掘り込み（底 0.5m＝水面 0 より上で乾いている、水車はここ）。
            Vector2 s = new Vector2(world.x - SluiceCenter.x, world.z - (SluiceCenter.z - 18f));
            float sluice = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 9f, Mathf.Abs(s.x))))
                         * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16f, 20f, Mathf.Abs(s.y))));
            h = Mathf.Lerp(h, SluiceFloorY, sluice);

            // 北の岩山（祭壇の台地 30m、周りは岩の斜面＝登れない、空中の石橋で渡る）。
            float dA = new Vector2(world.x - AltarCenter.x, world.z - AltarCenter.z).magnitude;
            float mesa = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 34f, dA));
            h = Mathf.Lerp(h, AltarFloorY + (n2 - 0.5f) * 0.4f, mesa);

            // 大広間の床：外周の 2m 外まで床の高さで平らに、そこから 7m でもとの地面へ（壁の足元が浮かない・中が平ら）。
            foreach (var (hc, hs, hy) in HallPads)
            {
                float ex = Mathf.Max(Mathf.Abs(world.x - hc.x) - hs.x * 0.5f, Mathf.Abs(world.z - hc.z) - hs.y * 0.5f);
                float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 9f, ex));
                if (k > 0f) h = Mathf.Lerp(h, hy, k);
            }

            // 外周の丘（越えられない）。
            float r = new Vector2(world.x, world.z).magnitude;
            float hill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BoundaryRadius, BoundaryRadius + 18f, r)) * (26f + n * 14f);
            return Mathf.Max(h, h + hill);
        }

        /// <summary>第 4 章の網：歩ける床（エリアの高さは Keep＝Outside の床のまま）。縁は外周の丘へなだらかに。</summary>
        internal static TerrainNetwork Network => new TerrainNetwork(Areas, Paths, Outside)
        {
            EdgeWidth = 6f,
            EdgeJitter = 2f,
            Label = "JungleLayout",
        };

        /// <summary>
        /// 石畳の量（塗り）：敷地の中は草に呑まれた広場（試作の画で一面の石畳が灰色の板に見えた）＝外回廊の内側の縁 6m と、
        /// 南北の中心の参道（幅 8m）だけ石。残りは草（JungleBuilder の割れ目のノイズでところどころ石がのぞく）。
        /// </summary>
        internal static float StoneAmount(Vector3 world)
        {
            float dx = Mathf.Abs(world.x - EnclosureCenter.x) - EnclosureHalfX, dz = Mathf.Abs(world.z - EnclosureCenter.z) - EnclosureHalfZ;
            float encl = Mathf.Max(dx, dz);
            if (encl > 2f) return 0f;
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-10f, -5f, encl));
            float avenue = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 5f, Mathf.Abs(world.x - EnclosureCenter.x)));
            return Mathf.Max(rim, avenue) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 2f, encl)));
        }

        /// <summary>濠の設定：水面は動かない（0）。濠へ落ちたら最寄りの陸へ戻す。</summary>
        internal static TinkerTinker.Tide.TideSettings TideSettings()
        {
            var s = TinkerTinker.Tide.TideSettings.Default;
            s.SeaHigh = WaterLevel;
            s.SeaLow = WaterLevel;
            s.BasinHigh = s.BasinLow = WaterLevel;
            s.CanalHigh = s.CanalLow = WaterLevel;
            s.Basin = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            s.Canal = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            return s;
        }
    }
}

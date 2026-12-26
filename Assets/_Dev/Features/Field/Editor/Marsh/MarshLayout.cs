using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」の地形の網（MarshBuilder が使う）。水面の高さ＝0。
    ///
    /// 【形】南の渡し場から北へ。中央の「腐れ沼」は網の外の高さ（<see cref="Outside"/>）で作る＝膝下（-0.35m）の浅い沼が
    ///   半径 52m に広がり、どこでも歩ける（足が重い）。ところどころ深い穴（入ると岸へ戻される）。浮島に拠点。
    ///   沼の外は深い沼（-2.5m・入れない）で、地方の端（中心から 150m より外）は枯れた丘が持ち上がって囲む（霧の向こうの影）。
    ///   陸（エリア）と土手道（道）は網で作る。縁は 4m の土手でなだらかに沼へ沈む。
    /// 【配置】南＝沈黙の渡し場（到着）→ 葦原の参道 → 腐れ沼（浮島 3 つ）→ 西＝白骨の森（→ 北西の沼底の墓所）／東＝止水の水車場
    ///   → 坂を登って北東＝見捨てられた灯台（霧の上に出る丘、床 16m）→ 崩れた水道橋の道を下って北＝霧の炉の祭殿。
    ///   沼の北から祭殿への近道（赤い霧の壁で塞がる予定）・森から渡し場への近道（根の洞の予定）。
    /// </summary>
    internal static class MarshLayout
    {
        public const float WaterLevel = 0f;
        public const float ShallowFloor = -0.35f;   // 浅い沼（膝下）
        const float DeepFloor = -2.5f;              // 深い沼（入れない）
        const float Keep = TerrainNetwork.Keep;

        // 【注意】静的な値は書いた順に決まる。エリアの中心は Areas より前に書く（第 2 章で踏んだ）。
        public static readonly Vector3 FerryCenter = new Vector3(0f, 0f, -150f);
        public static readonly Vector3 MarshCenter = new Vector3(0f, 0f, -25f);
        public const float MarshRadius = 52f;
        public static readonly Vector3 IslandWest = new Vector3(-24f, 0f, -42f);
        public static readonly Vector3 IslandEast = new Vector3(28f, 0f, -14f);
        public static readonly Vector3 IslandNorth = new Vector3(-4f, 0f, 16f);
        public static readonly Vector3 ForestCenter = new Vector3(-112f, 0f, -5f);
        public static readonly Vector3 CryptCenter = new Vector3(-112f, 0f, 112f);
        public static readonly Vector3 MillCenter = new Vector3(108f, 0f, -42f);
        public static readonly Vector3 LighthouseCenter = new Vector3(104f, 0f, 100f);
        public static readonly Vector3 FurnaceCenter = new Vector3(0f, 0f, 140f);

        public static readonly Vector3 PlayerStart = new Vector3(0f, 1.2f, -156f);
        public static readonly Vector3 FirstBonfire = new Vector3(6f, 1.2f, -148f);

        internal static readonly TerrainNetwork.Area[] Areas =
        {
            new TerrainNetwork.Area("沈黙の渡し場", FerryCenter.x, FerryCenter.z, 16f, 1.2f),
            new TerrainNetwork.Area("沼の浮島（西）", IslandWest.x, IslandWest.z, 11f, 0.8f),
            new TerrainNetwork.Area("沼の浮島（東）", IslandEast.x, IslandEast.z, 11f, 0.8f),
            new TerrainNetwork.Area("沼の浮島（北）", IslandNorth.x, IslandNorth.z, 11f, 0.8f),
            new TerrainNetwork.Area("白骨の森", ForestCenter.x, ForestCenter.z, 30f, 0.6f),
            new TerrainNetwork.Area("沼底の墓所", CryptCenter.x, CryptCenter.z, 12f, 0.4f),
            new TerrainNetwork.Area("止水の水車場", MillCenter.x, MillCenter.z, 24f, 2f),
            new TerrainNetwork.Area("見捨てられた灯台", LighthouseCenter.x, LighthouseCenter.z, 15f, 16f),
            new TerrainNetwork.Area("霧の炉の祭殿", FurnaceCenter.x, FurnaceCenter.z, 26f, 1.5f),
            // 沈んだ祠の小島：道でつながっていない寄り道（残り火の灯籠で浮かぶ灯の足場でだけ渡れる。LanternBuilder）。
            new TerrainNetwork.Area("沈んだ祠", 54f, 14f, 5.5f, 0.7f),
        };

        internal static TerrainNetwork.Path[] Paths => new[]
        {
            // 渡し場から葦原の参道を北へ、沼の縁まで（土手道）。
            new TerrainNetwork.Path("葦原の参道", 4f, P(0f, 1.2f, -136f), P(-5f, 0.9f, -108f), P(3f, 0.6f, -76f)),
            // 西の浮島から白骨の森へ（土手道）。
            new TerrainNetwork.Path("沼→森", 4f, P(-34f, 0.8f, -38f), P(-60f, 0.7f, -24f), P(-84f, 0.6f, -9f)),
            // 東の浮島から止水の水車場へ（森より高い石の土手へ上がる）。
            new TerrainNetwork.Path("沼→水車場", 4f, P(38f, 0.8f, -18f), P(62f, 1.2f, -32f), P(85f, 2f, -40f)),
            // 水車場から北へ坂を登り、見捨てられた灯台の丘へ（2m → 16m を約 105m で＝8° 前後）。
            new TerrainNetwork.Path("水車場→灯台", 4f, P(112f, 2f, -19f), P(116f, 6f, 20f), P(110f, 12f, 60f), P(106f, 16f, 86f)),
            // 灯台から崩れた水道橋の道を下って祭殿へ（16m → 1.5m を約 75m）。
            new TerrainNetwork.Path("灯台→祭殿", 3.5f, P(90f, 16f, 104f), P(60f, 10f, 120f), P(26f, 1.5f, 136f)),
            // 森の北から沼底の墓所へ（寄り道）。
            new TerrainNetwork.Path("森→墓所", 3f, P(-110f, 0.6f, 24f), P(-114f, 0.5f, 70f), P(-112f, 0.4f, 100f)),
            // 森から渡し場への近道（根の洞の予定）。
            new TerrainNetwork.Path("森→渡し場（近道）", 3f, P(-100f, 0.6f, -34f), P(-60f, 0.9f, -110f), P(-16f, 1.2f, -148f)),
            // 北の浮島から祭殿へまっすぐ（赤い霧の壁で塞がる予定＝大灯籠 3 つで晴れる）。
            new TerrainNetwork.Path("沼→祭殿", 4f, P(-4f, 0.8f, 27f), P(0f, 1f, 75f), P(0f, 1.5f, 114f)),
        };

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>
        /// 網の外の高さ：腐れ沼の中は浅い沼（-0.35m・小さなうねり）にところどころ深い穴、沼の外は深い沼、
        /// 地方の端（中心から 150m より外）は枯れた丘（最大 +14m、南は開けた水面）。
        /// </summary>
        internal static float Outside(Vector3 world, float current)
        {
            float n = Mathf.PerlinNoise(world.x * 0.045f + 11f, world.z * 0.045f + 7f);
            Vector2 d = new Vector2(world.x - MarshCenter.x, world.z - MarshCenter.z);
            // 沼の縁もくねらせる（まん丸の沼は作り物に見える）。
            float edgeNoise = (Mathf.PerlinNoise(world.x * 0.02f + 3f, world.z * 0.02f + 5f) - 0.5f) * 18f;
            float marsh = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MarshRadius - 6f + edgeNoise, MarshRadius + 6f + edgeNoise, d.magnitude));
            // 浅い沼の中の深い穴（ノイズの低い所＝全体の 1 割ほど）。
            float pool = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.26f, 0.18f, n));
            float shallow = Mathf.Lerp(ShallowFloor + (n - 0.5f) * 0.25f, DeepFloor + 0.5f, pool);
            float deep = DeepFloor + (n - 0.5f) * 1.2f;
            float h = Mathf.Lerp(deep, shallow, marsh);
            // 地方の端の枯れた丘（霧の向こうに黒い影として見える）。
            float r = new Vector2(world.x, world.z).magnitude;
            float hill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(150f, 178f, r)) * (8f + n * 6f);
            // 南（渡し場の向こう）は丘を立てない＝舟で渡ってきた開けた水面が霧の中へ続く。
            // 以前は渡し場（中心から 150m）がちょうど丘の輪に掛かり、桟橋の先が丘に突っ込んでいた。
            hill *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-125f, -80f, world.z));
            return h + hill;
        }

        /// <summary>第 3 章の網。縁は 4m の土手（沼へなだらかに沈む）。</summary>
        internal static TerrainNetwork Network => new TerrainNetwork(Areas, Paths, Outside)
        {
            EdgeWidth = 4f,
            EdgeJitter = 2.5f,
            Label = "MarshLayout",
        };

        /// <summary>沼の設定：水面は動かない（0）。浅い沼は足が重い（0.75 倍、2 章の浅瀬より重い）。深い所は 1.3m で押し戻す。</summary>
        internal static TinkerTinker.Tide.TideSettings TideSettings()
        {
            var s = TinkerTinker.Tide.TideSettings.Default;
            s.SeaHigh = WaterLevel;
            s.SeaLow = WaterLevel;
            s.BasinHigh = s.BasinLow = WaterLevel;
            s.CanalHigh = s.CanalLow = WaterLevel;
            s.Basin = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            s.Canal = new TinkerTinker.Tide.TideRegion(0f, 0f, 0f, 0f);
            s.WadeDepth = 0.2f;
            s.WadeSpeedScale = 0.75f;
            return s;
        }
    }
}

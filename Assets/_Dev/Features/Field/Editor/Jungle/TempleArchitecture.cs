using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章の寺院の建物（TempleKit で組む）。シーンの <c>TempleArchitecture</c> を作り直す。メニュー <c>Tinker/Chapter4/Build Temple Architecture</c>。
    ///
    /// 【方針（2026-10-20）】地形の崖ではなく**建物の高さ**で立体的に探索させる（試作の一角を見せて「いいね」をもらってから全体を組んだ）。
    ///   屋根の上と下の通路・根の坂・屋根の穴からの飛び降り・基壇の縁を回り込む階段・空中の石橋。
    /// 【高さの層】（2026-10-21 に全体を大きく）密林の床 4m → 遺跡の基壇 8〜13m → 外回廊の床 8m／屋根の上 17.7m → 月の回廊の基壇 17.7m →
    ///   中央の大塔 25.7 / 33.7 / 41.7m → 頂から下りる空中の石橋（階段の橋）→ 蛇神の祭壇の岩山 30m。
    /// 【道（南→北）】
    ///   参道口 → 根に呑まれた小寺院（基壇を越える・西の翼の屋根へ根の坂）→ 散らばる遺跡 →
    ///   西の廃塔（基壇の縁を回り込んで 2 段登る、頂に大歯車）→ 濠のナーガの参道と跳ね橋 → 楼門 → 外回廊の中庭 →
    ///   根の坂で回廊の屋根へ → 屋根伝いに楼門の上・東の回廊の屋根 → 鐘楼（鐘）／ 涸れた水路の底（水車）→
    ///   月の回廊の大階段（封印の扉）→ 中央の大塔を回り込んで 3 段 → 空中の石橋 → 祭壇。
    ///   東の僧院の大伽藍・外回廊の中の経蔵は屋内の拠点（中で群れと戦う、屋根の上に封石・天窓から飛び降りる、2026-10-21）。
    /// 機構（大歯車・水車・鐘・扉）は TempleMechanismBuilder が下の Anchor に置く。
    /// </summary>
    internal static class TempleArchitecture
    {
        const string RootName = "TempleArchitecture";
        const string MatPath = "Assets/_Dev/ShaderLab/Materials/MarshProp.mat";
        const string PlantMatPath = "Assets/_Dev/ShaderLab/Materials/MarshPlant.mat";

        // 【2026-10-21 に全体を大きく】「全体的に建物はデカくできる？いまはなんだかしょぼい」→ 人の背（1.7m）に対して回廊の天井 5.5m・幅 8m は
        //   小屋の廊下程度で、アンコールの回廊の圧が出ていなかった。天井 9m・幅 12m、楼門・祠堂・大塔を 1.5 倍前後、柱を太く。
        //   配置（どこに何があるか）は同じ。高さが変わった分、階段・根の坂は傾き 30〜35° を保つよう長くした。
        public const float Ground = JungleLayout.EnclosureFloorY;    // 6（外回廊の内外の敷地）
        public const float GalleryFloor = Ground + 2f;               // 8
        public const float GalleryHeight = 9f;
        public const float GalleryWidth = 12f;
        public static float GalleryRoofTop => GalleryFloor + GalleryHeight + 0.7f; // 17.7（屋根の板の上面）

        static float South => JungleLayout.EnclosureCenter.z - JungleLayout.EnclosureHalfZ; // 40
        static float North => JungleLayout.EnclosureCenter.z + JungleLayout.EnclosureHalfZ; // 152
        static float West => JungleLayout.EnclosureCenter.x - JungleLayout.EnclosureHalfX;  // -76
        static float East => JungleLayout.EnclosureCenter.x + JungleLayout.EnclosureHalfX;  // 76

        // ---- 月の回廊の基壇と中央の大塔（基壇の上面 17.7＝回廊の屋根と同じ高さ。ただし屋根からは届かない＝大階段の扉が唯一の道）。
        const float TerraceTop = 17.7f;
        static readonly Vector3 TerraceCenter = new Vector3(0f, 0f, 100f);
        static readonly Vector2 TerraceSize = new Vector2(64f, 40f);   // z 80〜120
        static readonly Vector3 PyramidCenter = new Vector3(0f, 0f, 104f);
        const float Tier1Top = 25.7f, Tier2Top = 33.7f, Tier3Top = 41.7f;

        // ---- 西の廃塔（2 段の基壇、頂 25m に大歯車）。
        static readonly Vector3 GearTowerCenter = JungleLayout.GearTowerCenter;
        const float GearTier1Top = 15f, GearTier2Top = 25f;

        /// <summary>大歯車の部屋の基準（頂の基壇の上。歯車はここから西へ 9m、操作台は西へ 2.5m）。</summary>
        public static Vector3 GearAnchor => new Vector3(GearTowerCenter.x + 4.5f, GearTier2Top, GearTowerCenter.z);
        /// <summary>水車の基準（涸れた水路の底）。</summary>
        public static Vector3 WheelAnchor => new Vector3(JungleLayout.SluiceCenter.x, JungleLayout.SluiceFloorY, -2f);
        /// <summary>鐘楼の台の上（外回廊の東の屋根の上）。</summary>
        public static Vector3 BellAnchor => new Vector3(East - GalleryWidth * 0.5f, BelfryTop, 96f);
        const float BelfryTop = 26f;
        /// <summary>月の回廊の封印の扉（大階段を上りきった基壇の南の縁、+Z 向き）。</summary>
        public static Vector3 MoonGateAnchor => new Vector3(0f, TerraceTop, TerraceCenter.z - TerraceSize.y * 0.5f + 1.5f);

        // 建物の屋根の縁（蔓を垂らす）と、木を立てる所（屋根の上・中庭）。Dress が使う。
        struct RoofLine { public Vector3 A, B, Outward; public float Y, Half; }
        static readonly List<RoofLine> _roofs = new List<RoofLine>();
        static Terrain _terrain;

        [MenuItem("Tinker/Chapter4/Build Temple Architecture")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != JungleBuilder.ScenePath) { Debug.LogWarning("[TempleArchitecture] 第 4 章のシーンを開いてから実行してください。"); return; }
            Build(BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void Build(int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            TempleKit.ClearMeshes();
            _terrain = Terrain.activeTerrain;
            _roofs.Clear();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var kit = new TempleKit(mat, envLayer < 0 ? 0 : envLayer, 4410) { HallMaterial = InteriorMaterial(mat) };
            var root = new GameObject(RootName).transform;

            BuildOuterGallery(kit, Group(root, "OuterGallery"));
            BuildCauseway(kit, Group(root, "NagaCauseway"));
            BuildMoonTerrace(kit, Group(root, "MoonTerrace"));
            BuildSkyBridge(kit, Group(root, "SkyBridge"));
            BuildSmallTemple(kit, Group(root, "SmallTemple"));
            BuildGearTower(kit, Group(root, "GearTower"));
            BuildSluice(kit, Group(root, "Sluice"));
            BuildMonastery(kit, Group(root, "Monastery"));
            BuildArchive(kit, Group(root, "Archive"));
            BuildRuinField(kit, Group(root, "RuinField"));
            BuildAltarRing(kit, Group(root, "AltarRing"));

            Dress(root, envLayer);
            Physics.SyncTransforms(); // 景色の置き場所を当たり判定で調べるため（JungleScenery）
            Debug.Log($"[TempleArchitecture] 寺院の建物を組みました（当たり判定 {root.GetComponentsInChildren<Collider>().Length}・描画部品 {root.GetComponentsInChildren<Renderer>().Length}）。");
        }

        /// <summary>
        /// 屋内の石のマテリアル（MarshProp.mat の複製）：影の面の環境光を 1.6 → 0.35 倍、床を暗く、縁の光を弱く。
        /// 月明かりの当たる外壁の面は普段どおり明るく、屋根の下・柱の陰は暗い＝篝火の暖色と天窓の青白い光が浮かぶ。
        /// </summary>
        static Material InteriorMaterial(Material outdoor)
        {
            const string path = "Assets/_Dev/ShaderLab/Materials/TempleInterior.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(outdoor) { name = "TempleInterior" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_ShadowBoost", 0.35f);
            m.SetColor("_ShadowFloor", new Color(0.018f, 0.02f, 0.024f, 1f));
            m.SetColor("_RimColor", new Color(0.06f, 0.07f, 0.07f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        /// <summary>地面の高さ（地形）。</summary>
        static float G(float x, float z) => _terrain != null ? _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.GetPosition().y : JungleLayout.FloorY;

        /// <summary>回廊を組み、屋根の縁を蔓の置き場所として覚える。</summary>
        static void Gallery(TempleKit kit, Transform root, string name, Vector3 a, Vector3 b, float floor, float width, float height, Vector2[] openings, params Vector2[] gaps)
        {
            kit.Gallery(root, name, a, b, floor, width, height, openings, gaps);
            Vector3 fwd = (b - a); fwd.y = 0f; fwd.Normalize();
            _roofs.Add(new RoofLine { A = a, B = b, Outward = Vector3.Cross(Vector3.up, fwd), Y = floor + height + 0.5f, Half = width * 0.5f });
        }

        /// <summary>
        /// 基壇の面に沿う階段（ソウル系の「塔の外周を回り込んで登る」）：foot から dir へ run の長さで rise 上り、上端に長さ 2m の踊り場。
        /// 階段の内側の縁が面に接するよう、呼ぶ側が foot を面から（幅/2＋0.05）離して置く。踊り場の上面＝上の基壇の上面で、横へ踏み出して乗る。
        /// </summary>
        static void WallStairs(TempleKit kit, Transform root, string name, Vector3 foot, Vector3 dir, float rise, float run, float width = 3.2f)
        {
            kit.Stairs(root, name, foot, dir, width, rise, run, false);
            Vector3 top = foot + dir * run + dir * 1f;
            float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            kit.Platform(root, name + "_Landing", top, new Vector2(width, 2f), foot.y, foot.y + rise, yaw, 0.4f);
        }

        // ---------------------------------------------------------------- 外回廊（屋根の上も歩ける）＋楼門＋鐘楼

        static void BuildOuterGallery(TempleKit kit, Transform root)
        {
            float s = South, n = North, w = West, e = East;
            float half = GalleryWidth * 0.5f;
            float roof = GalleryRoofTop;

            // ---- 南の楼門：通路（幅 10m・高さ 9m）の両脇の塊＋上の梁。上面は回廊の屋根とそろえる（17.7）。奥行き 12m（z 34〜46）。
            kit.Platform(root, "Gate_PylonW", new Vector3(-9.5f, 0f, s), new Vector2(9f, 12f), Ground - 1f, roof);
            kit.Platform(root, "Gate_PylonE", new Vector3(9.5f, 0f, s), new Vector2(9f, 12f), Ground - 1f, roof);
            kit.Platform(root, "Gate_Lintel", new Vector3(0f, 0f, s), new Vector2(10.2f, 12f), Ground + 9f, roof);
            kit.Tower(root, "Gate_Tower", new Vector3(0f, 0f, s + 1.5f), roof, 10f, 4, 4.6f);
            kit.Stairs(root, "Gate_TowerStairs", new Vector3(-12.5f, roof, s + 1.5f), Vector3.right, 3.2f, 4.6f, 7.5f, false);

            // ---- 南の回廊（西の翼・東の翼）。a→b の左＝外側（南）。内側の胸壁を開ける所＝角（横の回廊の屋根とつながる）・根の坂。
            float lenW = -14f - w;
            System.Func<float, float> tSW = x => (x - w) / lenW;
            Gallery(kit, root, "Gallery_SouthW", new Vector3(w, 0f, s), new Vector3(-14f, 0f, s), GalleryFloor, GalleryWidth, GalleryHeight,
                    new[] { new Vector2(0f, tSW(w + GalleryWidth + 0.2f)), new Vector2(tSW(-42.5f), tSW(-37.5f)) },
                    new Vector2(tSW(-26f), tSW(-21f)));
            float lenE = e - 14f;
            System.Func<float, float> tSE = x => (x - 14f) / lenE;
            Gallery(kit, root, "Gallery_SouthE", new Vector3(14f, 0f, s), new Vector3(e, 0f, s), GalleryFloor, GalleryWidth, GalleryHeight,
                    new[] { new Vector2(tSE(e - GalleryWidth - 0.2f), 1f) },
                    new Vector2(tSE(30f), tSE(35f)));
            // ---- 西の回廊（北→南、外側＝西）・東の回廊（南→北、外側＝東）：南北の回廊の内側の縁の間。
            float zN = n - half, zS = s + half;
            System.Func<float, float> tW = z => (zN - z) / (zN - zS);
            Gallery(kit, root, "Gallery_West", new Vector3(w + half, 0f, zN), new Vector3(w + half, 0f, zS), GalleryFloor, GalleryWidth, GalleryHeight,
                    new[] { new Vector2(tW(110.2f), tW(105.8f)) }, // 経蔵の屋根へ渡る段の所（BuildArchive）
                    new Vector2(tW(75f), tW(70f)), new Vector2(tW(126f), tW(121f)));
            Gallery(kit, root, "Gallery_East", new Vector3(e - half, 0f, zS), new Vector3(e - half, 0f, zN), GalleryFloor, GalleryWidth, GalleryHeight, null);
            // ---- 北の回廊（東→西、外側＝北）。両端の角の内側の胸壁を開ける。屋根の穴＝x 20〜26。
            float lenN = e - w;
            System.Func<float, float> tN = x => (e - x) / lenN;
            Gallery(kit, root, "Gallery_North", new Vector3(e, 0f, n), new Vector3(w, 0f, n), GalleryFloor, GalleryWidth, GalleryHeight,
                    new[] { new Vector2(0f, tN(e - GalleryWidth - 0.2f)), new Vector2(tN(w + GalleryWidth + 0.2f), 1f) },
                    new Vector2(tN(26f), tN(20f)));
            // 角の外の面（南北の回廊の端の口）を壁で塞ぐ。
            foreach (float x in new[] { w, e })
            {
                kit.Wall(root, "CornerWall", new Vector3(x, 0f, s - half), new Vector3(x, 0f, s + half), GalleryFloor, GalleryHeight, 0.8f, 0f, 1);
                kit.Wall(root, "CornerWall", new Vector3(x, 0f, n - half), new Vector3(x, 0f, n + half), GalleryFloor, GalleryHeight, 0.8f, 0f, 1);
            }

            // ---- 中庭から回廊の中へ上がる短い階段（地面 6 → 回廊の床 8）。柱（4m おき）の間に置く。
            foreach (float x in new[] { -48f, -28f, 28f, 48f })
                kit.Stairs(root, "Stairs_GallerySouth", new Vector3(x, Ground, s + half + 3.2f), Vector3.back, 3.2f, 2f, 3f);
            foreach (float x in new[] { -20f, 20f })
                kit.Stairs(root, "Stairs_GalleryNorth", new Vector3(x, Ground, n - half - 3.2f), Vector3.forward, 3.2f, 2f, 3f);
            kit.Stairs(root, "Stairs_GalleryWest", new Vector3(w + GalleryWidth + 3.2f, Ground, 62f), Vector3.left, 3.2f, 2f, 3f);
            kit.Stairs(root, "Stairs_GalleryEast", new Vector3(e - GalleryWidth - 3.2f, Ground, 62f), Vector3.right, 3.2f, 2f, 3f);

            // ---- 根の坂：中庭から南の回廊（西の翼）の屋根の内側の縁へ（大樹の根が回廊にのしかかる、29°）。屋根に上がる唯一の道。
            kit.RootRamp(root, "RootRamp_ToRoof", new Vector3(-40f, Ground, s + half + 20f), new Vector3(-40f, roof, s + half), 3.4f);

            // ---- 鐘楼：東の回廊の屋根の上（z 96）に石の台（上面 20m）、屋根から階段で登る。屋根伝い＝南西の根の坂 → 楼門の上 → 東の翼 → 東の回廊。
            float bx = e - half;
            kit.Platform(root, "Belfry_Base", new Vector3(bx, 0f, 96f), new Vector2(12f, 12f), roof - 0.3f, BelfryTop);
            kit.Stairs(root, "Belfry_Stairs", new Vector3(bx, roof, 90f - 12.5f), Vector3.forward, 3.2f, BelfryTop - roof, 12.5f, false);

            // ---- 中庭の参道（楼門 → 大階段）の両脇の石柱（3 割は折れる）。
            for (float z = s + 9f; z <= 58f; z += 4.5f)
                foreach (int sx in new[] { -1, 1 })
                    kit.Pillar(root, "AvenuePillar", new Vector3(sx * 7.5f, 0f, z), Ground, 7f, 1.4f, ((int)z + sx) % 3 == 0);
        }

        // ---------------------------------------------------------------- 濠のナーガの参道（跳ね橋の南の受け）

        static void BuildCauseway(TempleKit kit, Transform root)
        {
            // 跳ね橋（TempleMechanismBuilder）は北の付け根 z=34 から南へ 28m＝z 6 まで。参道はその南（z -12〜6）、上面 6m。
            const float top = 6f, z0 = -12f, z1 = 6f;
            kit.Platform(root, "Causeway", new Vector3(0f, 0f, (z0 + z1) * 0.5f), new Vector2(10f, z1 - z0), -2f, top);
            float g = G(0f, z0 - 4f);
            float rise = Mathf.Max(0.6f, top - g);
            float run = rise / Mathf.Tan(28f * Mathf.Deg2Rad);
            kit.Stairs(root, "Causeway_Stairs", new Vector3(0f, g, z0 - run), Vector3.forward, 8f, rise, run);
            // ナーガの欄干（低い壁）と、南の端の頭（太い石柱）。
            foreach (int sx in new[] { -1, 1 })
            {
                kit.Wall(root, "NagaRail", new Vector3(sx * 4.6f, 0f, z0 + 1f), new Vector3(sx * 4.6f, 0f, z1), top, 0.9f, 0.6f);
                kit.Pillar(root, "NagaHead", new Vector3(sx * 4.6f, 0f, z0 + 0.5f), top, 2.6f, 1.3f);
            }
            // 北の橋台（跳ね橋の付け根 z 34 〜 楼門 z 35 の間の岸の段差を埋める）。
            kit.Platform(root, "NorthAbutment", new Vector3(0f, 0f, 33.5f), new Vector2(10f, 3f), Ground - 4f, Ground);
        }

        // ---------------------------------------------------------------- 月の回廊の基壇・四隅の塔・中央の大塔

        static void BuildMoonTerrace(TempleKit kit, Transform root)
        {
            var c = TerraceCenter;
            float zSouth = c.z - TerraceSize.y * 0.5f; // 80
            kit.Platform(root, "Terrace", c, TerraceSize, Ground - 1f, TerraceTop, 0f, 0.45f);
            // 中庭からの大階段（扉は TempleMechanismBuilder が上に置く）。
            float rise = TerraceTop - Ground, run = 20f;
            kit.Stairs(root, "Terrace_GrandStairs", new Vector3(0f, Ground, zSouth - run), Vector3.forward, 10f, rise, run);
            // 四隅の祠堂（アンコールの五点形の四隅）。
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    kit.Tower(root, "CornerShrine", new Vector3(sx * 25f, 0f, c.z + sz * 13f), TerraceTop, 9.5f, 4, 4.2f);
            // 縁の石柱の列（外側を向いた回廊の名残）。
            for (float x = -28f; x <= 28f; x += 5f)
                if (Mathf.Abs(x) > 7.5f) kit.Pillar(root, "TerracePillar", new Vector3(x, 0f, zSouth + 1.5f), TerraceTop, 5.5f, 1.2f, ((int)x / 5) % 3 == 0);

            // ---- 中央の大塔：3 段の基壇（段ごとに 4〜5m の縁）を、縁に沿う階段で回り込んで登る。
            var p = PyramidCenter;
            kit.Platform(root, "Pyramid_T1", p, new Vector2(34f, 30f), TerraceTop - 0.5f, Tier1Top, 0f, 0.5f);     // x ±17, z 89〜119
            kit.Platform(root, "Pyramid_T2", p, new Vector2(24f, 22f), Tier1Top - 0.5f, Tier2Top, 0f, 0.5f);       // x ±12, z 93〜115
            kit.Platform(root, "Pyramid_T3", p, new Vector2(14f, 14f), Tier2Top - 0.5f, Tier3Top, 0f, 0.5f);       // x ±7,  z 97〜111
            float off = 3.2f * 0.5f + 0.05f;
            // 1 段目：南の面に沿って東へ（基壇の上 17.7 → 25.7、約 33°）。
            WallStairs(kit, root, "Pyramid_Stairs1", new Vector3(-14f, TerraceTop, p.z - 15f - off), Vector3.right, Tier1Top - TerraceTop, 12.5f);
            // 2 段目：東の縁に沿って北へ（25.7 → 33.7）。
            WallStairs(kit, root, "Pyramid_Stairs2", new Vector3(p.x + 12f + off, Tier1Top, p.z - 10f), Vector3.forward, Tier2Top - Tier1Top, 12.5f);
            // 3 段目：西の縁に沿って北へ（33.7 → 41.7）。上りきると頂の北の縁＝空中の石橋の付け根。
            WallStairs(kit, root, "Pyramid_Stairs3", new Vector3(p.x - 7f - off, Tier2Top, p.z - 7f), Vector3.forward, Tier3Top - Tier2Top, 11.6f);
            // 頂の祠（南寄り、北は石橋のために空ける）。
            kit.Tower(root, "Pyramid_Shrine", new Vector3(p.x, 0f, p.z - 3f), Tier3Top, 6.5f, 3, 3.6f);
        }

        // ---------------------------------------------------------------- 空中の石橋（大塔の頂 → 祭壇の岩山）

        static void BuildSkyBridge(TempleKit kit, Transform root)
        {
            // 大塔が高くなった（頂 41.7）ので、石橋は頂から祭壇の岩山（30）へ下りる長い階段の橋にした（約 12°）。
            float z0 = PyramidCenter.z + 7f, z1 = JungleLayout.AltarCenter.z - 24f; // 111 → 164
            float top = Tier3Top, low = JungleLayout.AltarFloorY;
            float run = z1 - z0;
            kit.Stairs(root, "Bridge_Deck", new Vector3(0f, low, z1), Vector3.back, 7f, top - low, run);
            // 橋脚（北の回廊 z 146〜158 は避ける）：橋の床（階段の高さ）の 1.6m 下まで。
            foreach (float z in new[] { 124f, 136f, 162f })
            {
                float g = G(0f, z);
                float deck = Mathf.Lerp(top, low, (z - z0) / run);
                kit.Platform(root, "Bridge_Pier", new Vector3(0f, 0f, z), new Vector2(4.4f, 4.4f), g - 1f, deck - 1.6f, 0f, 0.6f);
            }
        }

        // ---------------------------------------------------------------- 根に呑まれた小寺院（参道の途中）

        static void BuildSmallTemple(TempleKit kit, Transform root)
        {
            Vector3 c = JungleLayout.SmallTempleCenter + new Vector3(6f, 0f, 0f); // (-6, -118)：参道（x≒-5）が基壇の真ん中を通る
            float g = G(c.x, c.z);
            const float top = 9f;
            kit.Platform(root, "Base", c, new Vector2(34f, 38f), g - 1.5f, top, 0f, 0.5f);       // z -137〜-99
            foreach (int dz in new[] { -1, 1 })
            {
                float zEdge = c.z + dz * 19f;
                float gf = G(c.x, zEdge + dz * 6f);
                float rise = Mathf.Max(0.6f, top - gf), run = rise / Mathf.Tan(30f * Mathf.Deg2Rad);
                kit.Stairs(root, "Base_Stairs", new Vector3(c.x, gf, zEdge + dz * run), dz < 0 ? Vector3.forward : Vector3.back, 8f, rise, run);
            }
            // 東西の翼の回廊（床 9・天井 7・幅 8、屋根の上 16.7）。西の翼の屋根へは中の通路から根の坂。
            float zA = c.z + 17f, zB = c.z - 17f; // -101, -135
            System.Func<float, float> tWest = z => (zA - z) / (zA - zB);
            Gallery(kit, root, "Wing_West", new Vector3(c.x - 13f, 0f, zA), new Vector3(c.x - 13f, 0f, zB), top, 8f, 7f,
                    new[] { new Vector2(tWest(c.z + 13.5f), tWest(c.z + 8.5f)) }, new Vector2(tWest(c.z - 3f), tWest(c.z - 8f)));
            Gallery(kit, root, "Wing_East", new Vector3(c.x + 13f, 0f, zB), new Vector3(c.x + 13f, 0f, zA), top, 8f, 7f, null, new Vector2(0.55f, 0.66f));
            // 根の坂：中の通路から西の翼の屋根の内側の縁へ（7.7m を 12m で、約 33°）。
            kit.RootRamp(root, "RootRamp_Wing", new Vector3(c.x + 3f, top, c.z + 11f), new Vector3(c.x - 9f, top + 7f + 0.7f, c.z + 11f), 3f);
            // 中央の祠堂（参道はその脇を抜ける）。
            kit.Tower(root, "Shrine", new Vector3(c.x - 5.5f, 0f, c.z - 5f), top, 5.5f, 4, 3.4f); // 参道（x -8.6〜-1.6）の西脇
            for (int i = 0; i < 6; i++)
                kit.Pillar(root, "Pillar", new Vector3(c.x + (i % 2 == 0 ? -7f : 7f), 0f, c.z - 13f + i * 5f), top, 6f, 1.1f, i % 3 == 1);
        }

        // ---------------------------------------------------------------- 西の廃塔（頂に大歯車）

        static void BuildGearTower(TempleKit kit, Transform root)
        {
            Vector3 c = GearTowerCenter;
            float g = G(c.x, c.z);
            kit.Platform(root, "Tier1", c, new Vector2(26f, 26f), g - 1.5f, GearTier1Top, 0f, 0.55f); // x -131〜-105, z -58〜-32
            kit.Platform(root, "Tier2", c, new Vector2(16f, 16f), GearTier1Top - 0.5f, GearTier2Top, 0f, 0.5f); // x -126〜-110, z -53〜-37
            float off = 3.2f * 0.5f + 0.05f;
            // 1 段目：南の面に沿って東へ（地面 → 11.5）。
            float fz = c.z - 13f - off;
            float gf = G(c.x - 10f, fz);
            float rise1 = GearTier1Top - gf;
            float run1 = rise1 / Mathf.Tan(30f * Mathf.Deg2Rad);
            WallStairs(kit, root, "Stairs1", new Vector3(c.x + 7f - run1, gf, fz), Vector3.right, rise1, run1);
            // 2 段目：東の縁に沿って南へ（15 → 25、約 34°）。
            WallStairs(kit, root, "Stairs2", new Vector3(c.x + 8f + off, GearTier1Top, c.z + 9f), Vector3.back, GearTier2Top - GearTier1Top, 14.5f);
            // 1 段目の縁の崩れた欄干と、頂の四隅の折れた柱。
            kit.Wall(root, "Parapet", new Vector3(c.x - 13f, 0f, c.z + 12.6f), new Vector3(c.x + 3f, 0f, c.z + 12.6f), GearTier1Top, 1.1f, 0.6f, 0.5f);
            kit.Pillar(root, "TopPillar", new Vector3(c.x + 7.2f, 0f, c.z + 7.2f), GearTier2Top, 6f, 1.2f, true); // 西側は大歯車の枠
        }

        // ---------------------------------------------------------------- 涸れた水路（底に水車）

        static void BuildSluice(TempleKit kit, Transform root)
        {
            Vector3 c = JungleLayout.SluiceCenter;
            float floor = JungleLayout.SluiceFloorY;
            // 両脇の石の護岸（掘り込みの縁の斜面に沿う、上の地面まで）。
            foreach (int sx in new[] { -1, 1 })
                kit.Wall(root, "Revetment", new Vector3(c.x + sx * 7f, 0f, -14f), new Vector3(c.x + sx * 7f, 0f, 5f), floor - 0.5f, 4.6f, 1.6f, 0.25f);
            // 南の端から底へ下りる階段（底 0.5 → 地面）。
            float gTop = G(c.x, -24f);
            float rise = Mathf.Max(1f, gTop - floor), run = rise / Mathf.Tan(30f * Mathf.Deg2Rad);
            kit.Stairs(root, "Stairs_Down", new Vector3(c.x, floor, -13f), Vector3.back, 4f, rise, run);
        }

        // ---------------------------------------------------------------- 東の僧院の大伽藍（屋内の拠点）

        /// <summary>
        /// 僧院の大伽藍（44×32m・天井 11m）。中に「僧院の拠点」がまるごと入る＝柱の林の中で群れと戦う。
        /// 【2026-10-21 に作り直し】3 方の回廊と小さな堂の「中庭」だったが、「もっと室内での戦闘とか見たいから建物を大きくして中を探索したい」
        ///   → 屋根で覆われた大広間に。西の大扉（正面）・南と北の通用口から入る。柱は 2 列（6m おき）＝身廊 20m・側廊 6m。
        ///   拠点の真上は天窓（楔の光の柱が抜け、月の光が落ちる）。東の奥は一段高い壇と本尊の祠堂（その上にも天窓）。
        ///   屋根は歩ける：北の外の根の坂から上がり、封石は屋根の上（中で戦う前に上で解く）、天窓から飛び降りて中へ。
        /// </summary>
        static void BuildMonastery(TempleKit kit, Transform root)
        {
            Vector3 c = JungleLayout.MonasteryHallCenter; // (116, -70)
            Vector2 size = JungleLayout.MonasteryHallSize;
            float floor = JungleLayout.FloorY, height = 15f;
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            var doors = new[]
            {
                new TempleKit.Opening(3, 0f, 10f, 9f),    // 西の大扉（小道から正面に入る）
                new TempleKit.Opening(0, -12f, 6f, 6.5f), // 南の通用口
                new TempleKit.Opening(2, 8f, 6f, 6.5f),   // 北の通用口
            };
            var skylights = new[]
            {
                new Rect(-12f, -6f, 12f, 12f),            // 拠点（ローカル x -6）の真上
                new Rect(14f, -4f, 8f, 8f),               // 東の壇の本尊の上
            };
            var roofEntries = new[] { new TempleKit.Opening(2, -16f, 3.6f) }; // 北の根の坂が着く所
            kit.Hall(root, "GreatHall", c, size, floor, height, 0f, doors, skylights, roofEntries, new[] { -11.5f, 11.5f }, 7f, 1.8f);
            HallLighting(root, c, size, floor, height, skylights, new[]
            {
                new Vector2(-19f, -7.5f), new Vector2(-19f, 7.5f), new Vector2(7f, -7.5f), new Vector2(7f, 7.5f), new Vector2(-6f, -15.5f), new Vector2(-6f, 15.5f),
            });

            // 東の奥の壇（高さ 1.5m）と本尊の祠堂。
            float daisTop = floor + 1.5f;
            kit.Platform(root, "Dais", new Vector3(c.x + hx - 6f, 0f, c.z), new Vector2(10f, 26f), floor - 1f, daisTop, 0f, 0.3f);
            float drun = 1.5f / Mathf.Tan(28f * Mathf.Deg2Rad);
            kit.Stairs(root, "Dais_Stairs", new Vector3(c.x + hx - 11f - drun, floor, c.z), Vector3.right, 10f, 1.5f, drun);
            kit.Tower(root, "Dais_Shrine", new Vector3(c.x + hx - 4.5f, 0f, c.z), daisTop, 5.6f, 4, 2.9f);

            // 北の外の根の坂（地面 → 屋根の上 floor+15.9、約 31°）。根元に絞め殺しの大樹（Dress）。
            float roofTop = floor + height + 0.9f;
            float rx = c.x - 16f;
            kit.RootRamp(root, "RootRamp_Roof", new Vector3(rx, G(rx, c.z + hz + 26f) - 0.15f, c.z + hz + 26f), new Vector3(rx, roofTop + 0.05f, c.z + hz + 0.3f), 3.2f); // 外壁の手前で屋根の面の高さに着く（壁の上端が屋根の縁まであり、手前で低いと壁に当たって登れなかった）

            // 西の扉の前の前庭：崩れた外壁の切れ端と石柱の並び（参道の続き）。
            foreach (int sz in new[] { -1, 1 })
            {
                kit.Wall(root, "ForecourtWall", new Vector3(c.x - hx - 14f, 0f, c.z + sz * 14f), new Vector3(c.x - hx - 2f, 0f, c.z + sz * 14f), G(c.x - hx - 8f, c.z + sz * 14f) - 0.5f, 4.5f, 1.1f, 0.55f);
                for (int i = 0; i < 3; i++)
                {
                    float px = c.x - hx - 3f - i * 4.5f;
                    kit.Pillar(root, "ForecourtPillar", new Vector3(px, 0f, c.z + sz * 7.5f), G(px, c.z + sz * 7.5f) - 0.2f, 7f, 1.3f, (i + sz + 3) % 3 == 0);
                }
            }
        }

        // ---------------------------------------------------------------- 外回廊の中の経蔵（屋内の拠点）

        /// <summary>
        /// 経蔵（22×30m・天井 8.5m）：外回廊の北西、西の回廊と月の回廊の基壇の間に建つ屋内の広間。中に「中庭の拠点」。
        /// 東と南の扉、北の通用口。屋根（15.4m）へは西の回廊の屋根（14.2m）から短い段で渡る（縁の胸壁を開ける）。天窓から飛び降りて中へ入れる。
        /// </summary>
        static void BuildArchive(TempleKit kit, Transform root)
        {
            Vector3 c = JungleLayout.ArchiveHallCenter; // (-46, 100)
            Vector2 size = JungleLayout.ArchiveHallSize;
            float floor = Ground, height = 12f;
            var doors = new[]
            {
                new TempleKit.Opening(1, 0f, 8f, 7.5f),   // 東の扉（月の回廊の基壇との間の通り）
                new TempleKit.Opening(0, 2f, 7f, 7f),     // 南の扉（中庭から）
                new TempleKit.Opening(2, -3f, 5f, 6f),    // 北の通用口
            };
            var skylights = new[] { new Rect(-5f, -6f, 10f, 12f) }; // 拠点の真上
            var roofEntries = new[] { new TempleKit.Opening(3, 8f, 4f) }; // 西の回廊の屋根から渡る所
            kit.Hall(root, "Archive", c, size, floor, height, 0f, doors, skylights, roofEntries, new[] { -8.5f, 8.5f }, 5.5f, 1.6f);
            HallLighting(root, c, size, floor, height, skylights, new[]
            {
                new Vector2(-7.5f, -12f), new Vector2(7.5f, -12f), new Vector2(-7.5f, 12f), new Vector2(7.5f, 12f),
            });
            // 西の回廊の屋根（17.7）→ 経蔵の屋根（Ground+12+0.9＝18.9）へ上がる短い段（間の 1m の隙間も埋める）。
            float roofTop = floor + height + 0.9f;
            kit.Stairs(root, "Archive_RoofStep", new Vector3(West + GalleryWidth - 1.2f, GalleryRoofTop, c.z + 8f), Vector3.right, 3.6f, roofTop + 0.05f - GalleryRoofTop, 2.1f, false); // 経蔵の外壁の手前で屋根の高さに着く
        }

        /// <summary>
        /// 広間の灯り：篝火（石の台＋琥珀の火の玉＋暖色の点光源）と、天窓から落ちる月の光（青白いスポット）。
        /// 夜の屋内は月明かりが届かず真っ暗で、群れも柱も見えないため。
        /// </summary>
        static void HallLighting(Transform root, Vector3 c, Vector2 size, float floor, float height, Rect[] skylights, Vector2[] braziers)
        {
            var amber = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/AncientGlowAmber.mat");
            var stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/TempleInterior.mat");
            foreach (var b in braziers)
            {
                Vector3 p = new Vector3(c.x + b.x, floor, c.z + b.y);
                var go = new GameObject("Brazier");
                go.transform.SetParent(root, false);
                go.transform.position = p;
                var bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bowl.name = "Bowl";
                bowl.transform.SetParent(go.transform, false);
                bowl.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                bowl.transform.localScale = new Vector3(0.9f, 0.55f, 0.9f);
                if (stone != null) bowl.GetComponent<MeshRenderer>().sharedMaterial = stone;
                var fire = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fire.name = "Fire";
                Object.DestroyImmediate(fire.GetComponent<Collider>());
                fire.transform.SetParent(go.transform, false);
                fire.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                fire.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
                var fr = fire.GetComponent<MeshRenderer>();
                if (amber != null) fr.sharedMaterial = amber;
                fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lgo = new GameObject("Light");
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.localPosition = new Vector3(0f, 2f, 0f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.58f, 0.28f);
                l.range = 15f;
                l.intensity = 4.5f;
                l.shadows = LightShadows.None;
            }
            if (skylights == null) return;
            foreach (var r in skylights)
            {
                var lgo = new GameObject("MoonShaft");
                lgo.transform.SetParent(root, false);
                lgo.transform.SetPositionAndRotation(new Vector3(c.x + r.center.x, floor + height + 6f, c.z + r.center.y), Quaternion.Euler(90f, 0f, 0f));
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(0.62f, 0.75f, 1f);
                l.range = height + 12f;
                l.spotAngle = 2f * Mathf.Atan(Mathf.Max(r.width, r.height) * 0.6f / (height + 6f)) * Mathf.Rad2Deg + 10f;
                l.innerSpotAngle = l.spotAngle * 0.6f;
                l.intensity = 9f;
                l.shadows = LightShadows.None;
            }
        }

        // ---------------------------------------------------------------- 散らばる遺跡（参道の脇）

        static void BuildRuinField(TempleKit kit, Transform root)
        {
            // R1：基壇＋祠堂、根の坂で祠堂の 1 段目へ。
            {
                var c = new Vector3(-34f, 0f, -40f);
                float g = G(c.x, c.z), top = g + 4.5f;
                kit.Platform(root, "R1_Base", c, new Vector2(16f, 14f), g - 1.5f, top, 0f, 0.55f);
                float run = 4.5f / Mathf.Tan(30f * Mathf.Deg2Rad);
                kit.Stairs(root, "R1_Stairs", new Vector3(c.x, G(c.x, c.z - 10f), c.z - 7f - run), Vector3.forward, 5f, top - G(c.x, c.z - 10f), run);
                kit.Tower(root, "R1_Shrine", new Vector3(c.x + 2f, 0f, c.z + 2f), top, 7.5f, 4, 3.8f);
                kit.RootRamp(root, "R1_Roots", new Vector3(c.x - 6f, top, c.z - 3.5f), new Vector3(c.x - 1.5f, top + 3.8f, c.z + 1.5f), 2.4f);
            }
            // R2：高さの違う 2 つの基壇を根の坂でつなぐ。
            {
                var a = new Vector3(34f, 0f, -58f);
                var b = new Vector3(45f, 0f, -45f);
                float ga = G(a.x, a.z), gb = G(b.x, b.z);
                kit.Platform(root, "R2_LowBase", a, new Vector2(10f, 10f), ga - 1.5f, ga + 3f, 0f, 0.55f);
                kit.Platform(root, "R2_HighBase", b, new Vector2(9f, 9f), gb - 1.5f, gb + 9f, 15f, 0.55f);
                float run = 3f / Mathf.Tan(30f * Mathf.Deg2Rad);
                kit.Stairs(root, "R2_Stairs", new Vector3(a.x - 5f - run, ga, a.z), Vector3.right, 3.5f, 3f, run);
                kit.RootRamp(root, "R2_Roots", new Vector3(a.x + 3f, ga + 3f, a.z + 3f), new Vector3(b.x - 3f, gb + 9f, b.z - 3f), 2.6f);
                kit.Pillar(root, "R2_Pillar", new Vector3(b.x + 3f, 0f, b.z + 3f), gb + 9f, 5f, 1.1f, true);
            }
            // R3：崩れた回廊の切れ端（屋根の上も歩ける、端の階段から）。
            {
                var a = new Vector3(12f, 0f, -92f);
                var b = new Vector3(30f, 0f, -84f);
                float g = Mathf.Min(G(a.x, a.z), G(b.x, b.z));
                Gallery(kit, root, "R3_Gallery", a, b, g + 1f, 8f, 6.5f, null, new Vector2(0.4f, 0.55f));
                Vector3 dir = (b - a).normalized;
                // 上り口の高さは地面（以前は高さ 0 から始めていて、上の端が 8m で止まり屋根（11.5m）に届かなかった＝屋根の射手が倒せなかった。2026-10-21）。
                float roofTop = g + 1f + 6.5f + 0.7f;
                float run = (roofTop - G(b.x, b.z)) / Mathf.Tan(30f * Mathf.Deg2Rad);
                Vector3 foot = b + dir * (run + 0.2f);
                foot.y = G(foot.x, foot.z);
                float rise = roofTop + 0.05f - foot.y;
                run = rise / Mathf.Tan(30f * Mathf.Deg2Rad);
                foot = b + dir * (run + 0.2f);
                foot.y = G(foot.x, foot.z);
                kit.Stairs(root, "R3_Stairs", foot, -dir, 3.2f, roofTop + 0.05f - foot.y, run, false);
            }
        }

        // ---------------------------------------------------------------- 祭壇の岩山の石柱の輪（④のボス部屋の下書き）

        static void BuildAltarRing(TempleKit kit, Transform root)
        {
            var c = JungleLayout.AltarCenter;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 20f;
                if (p.z < c.z - 16f && Mathf.Abs(p.x) < 6f) continue; // 石橋の着く所は空ける
                kit.Pillar(root, "AltarPillar", p, G(p.x, p.z) - 0.3f, i % 3 == 0 ? 4.5f : 10f, 1.8f, i % 3 == 0);
            }
        }

        // ---------------------------------------------------------------- 密林に呑まれた見た目

        static System.Random _rng;
        static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>
        /// タ・プローム風に：根の坂の根元に絞め殺しの大樹、屋根の上に根を垂らす木、屋根の縁から蔓の幕、回廊の足元と屋根の上に羊歯・茂み、
        /// 中庭に椰子と低い木。建物の外の森は JungleScenery。形は JungleMeshFactory の物（無ければ作る）。
        /// </summary>
        static void Dress(Transform root, int envLayer)
        {
            _rng = new System.Random(4420);
            Physics.SyncTransforms(); // 組んだばかりの建物の当たり判定で、草花がめり込まないか調べるため
            var dress = new GameObject("Overgrowth").transform;
            dress.SetParent(root, false);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(JungleMeshFactory.Dir + "Jungle_Tree_0_Wood.asset") == null) JungleMeshFactory.BuildAll();
            var prop = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var plant = AssetDatabase.LoadAssetAtPath<Material>(PlantMatPath);

            System.Action<string, Vector3, float, float, bool> put = (mesh, pos, yaw, scale, isPlant) =>
            {
                var m = AssetDatabase.LoadAssetAtPath<Mesh>(JungleMeshFactory.Dir + mesh + ".asset");
                if (m == null) { Debug.LogWarning("[TempleArchitecture] 形がありません: " + mesh); return; }
                var go = new GameObject(mesh);
                go.transform.SetParent(dress, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = Vector3.one * scale;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = isPlant ? plant : prop;
                if (isPlant) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // 建物にめり込んだら置かない（2026-10-21 の点検：回廊を大きくした後、足元の葉・茂みが回廊の床や基壇に埋まっていた）。
                if (!mesh.Contains("_Leaf") && !mesh.Contains("_Wood") && !mesh.Contains("Vines") && PropAudit.OverlapsBuilding(r, go.transform)) Object.DestroyImmediate(go);
            };
            System.Action<string, Vector3, float, float, bool> tree = (kind, pos, yaw, scale, collide) =>
            {
                put(kind + "_Wood", pos + Vector3.down * 0.3f, yaw, scale, false);
                put(kind + "_Leaf", pos + Vector3.down * 0.3f, yaw, scale, true);
                if (!collide) return;
                var c = new GameObject("TrunkCollider");
                c.transform.SetParent(dress, false);
                c.transform.position = pos + Vector3.up * 3f;
                var cap = c.AddComponent<CapsuleCollider>();
                cap.radius = 0.9f * scale;
                cap.height = 6f;
            };

            float s = South, w = West, e = East, n = North, half = GalleryWidth * 0.5f, roof = GalleryRoofTop;
            // ---- 根の坂の根元の絞め殺しの大樹（外回廊・僧院・小寺院）。
            tree("Jungle_Tree_4", new Vector3(-40f, Ground, s + half + 22.5f), 200f, 1.4f, true);
            put("Jungle_Roots_0", new Vector3(-40f, Ground, s + half + 20.5f), 180f, 1.8f, false);
            var mc = JungleLayout.MonasteryHallCenter;
            float mrz = mc.z + JungleLayout.MonasteryHallSize.y * 0.5f + 28.5f; // 大伽藍の北の根の坂の根元
            tree("Jungle_Tree_3", new Vector3(mc.x - 16f, G(mc.x - 16f, mrz), mrz), 180f, 1.25f, true);
            var sc = JungleLayout.SmallTempleCenter + new Vector3(6f, 0f, 0f);
            tree("Jungle_Tree_2", new Vector3(sc.x + 4f, 9f, sc.z + 13f), 30f, 1f, true);

            // ---- 屋根の上の木（外寄り）：根が外壁を伝って地面まで垂れる。
            var roofTrees = new[]
            {
                (new Vector3(w + 1.6f, roof, s + 30f), new Vector3(-1f, 0f, 0f)),
                (new Vector3(w + 1.6f, roof, 118f), new Vector3(-1f, 0f, 0f)),
                (new Vector3(-16f, roof, s - 2.2f), new Vector3(0f, 0f, -1f)),
                (new Vector3(44f, roof, s - 2.2f), new Vector3(0f, 0f, -1f)),
                (new Vector3(e - 1.6f, roof, 128f), new Vector3(1f, 0f, 0f)),
                (new Vector3(-36f, roof, n + 2.2f), new Vector3(0f, 0f, 1f)),
                (new Vector3(38f, roof, n + 2.2f), new Vector3(0f, 0f, 1f)),
            };
            foreach (var (p, o) in roofTrees)
            {
                tree("Jungle_Tree_" + _rng.Next(1, 4), p, Quaternion.LookRotation(o).eulerAngles.y + R(-30f, 30f), R(0.75f, 0.95f), true);
                // 根は壁の外の足元から這い上がる（屋根の高さに置くと、回廊を高くした後は壁の外で 10m 宙に浮いた）。
                Vector3 foot = p + o * 1.8f;
                foot.y = G(foot.x, foot.z);
                put("Jungle_Roots_" + _rng.Next(2), foot, Quaternion.LookRotation(o).eulerAngles.y, R(1.8f, 2.3f), false);
            }

            // ---- 屋根の縁の蔓の幕（外側と内側、5m おきに 5 割）。
            foreach (var rl in _roofs)
            {
                float len = Vector3.Distance(new Vector3(rl.A.x, 0f, rl.A.z), new Vector3(rl.B.x, 0f, rl.B.z));
                foreach (int sgn in new[] { -1, 1 })
                    for (float t = 2f; t < len - 1f; t += 5f)
                    {
                        if (_rng.NextDouble() > 0.5) continue;
                        Vector3 o = rl.Outward * sgn;
                        Vector3 p = Vector3.Lerp(rl.A, rl.B, t / len) + o * (rl.Half + 0.55f);
                        put("Jungle_Vines_" + _rng.Next(0, 3), new Vector3(p.x, rl.Y - 0.6f, p.z), Quaternion.LookRotation(o).eulerAngles.y + R(-20f, 20f), R(0.45f, 0.7f), true);
                    }
                // 回廊の足元の羊歯・茂み（外側と内側）と屋根の上の草。
                string[] low = { "Jungle_Fern_0", "Jungle_Fern_1", "Jungle_Fern_2", "Jungle_BigLeaf_0", "Jungle_BigLeaf_1", "Jungle_Bush_0", "Jungle_Bush_1" };
                for (float t = 1.5f; t < len; t += 3.5f)
                {
                    if (_rng.NextDouble() > 0.55) continue;
                    int sgn = _rng.NextDouble() < 0.5 ? -1 : 1;
                    Vector3 p = Vector3.Lerp(rl.A, rl.B, t / len) + rl.Outward * sgn * (rl.Half + R(1.2f, 3.2f));
                    p.y = G(p.x, p.z);
                    if (p.y < JungleLayout.WaterLevel + 0.5f) continue;
                    put(low[_rng.Next(low.Length)], p, R(0f, 360f), R(0.8f, 1.5f), true);
                }
                for (float t = 3f; t < len; t += 9f)
                {
                    if (_rng.NextDouble() > 0.5) continue;
                    int sgn = _rng.NextDouble() < 0.5 ? -1 : 1;
                    Vector3 p = Vector3.Lerp(rl.A, rl.B, t / len) + rl.Outward * sgn * (rl.Half - 0.9f);
                    put(low[_rng.Next(3)], new Vector3(p.x, rl.Y + 0.2f, p.z), R(0f, 360f), R(0.6f, 1f), true);
                }
            }

            // ---- 外回廊の中庭の椰子・低い木（参道・大階段・基壇・大樹の根元は避ける）。
            int placed = 0;
            for (int i = 0; i < 80 && placed < 22; i++)
            {
                Vector3 p = new Vector3(R(w + 12f, e - 12f), Ground, R(s + 10f, n - 10f));
                if (Mathf.Abs(p.x) < 11f && p.z < 82f) continue;                          // 参道・大階段
                if (Mathf.Abs(p.x) < 35f && p.z > 76f && p.z < 124f) continue;            // 月の回廊の基壇
                if (Mathf.Abs(p.x + 40f) < 6f && p.z < 74f) continue;                     // 根の坂
                if (Mathf.Abs(p.x - 18f) < 5f && Mathf.Abs(p.z - 56f) < 5f) continue;     // 灯火台
                if (p.x > e - 20f && p.z > 70f && p.z < 110f) continue;                   // 鐘楼の下
                if (JungleEncounterBuilder.IsReserved(p, 0f)) continue;                   // 中庭の拠点
                if (JungleLayout.InsideHall(p, 4f)) continue;                             // 経蔵の中・扉の前
                placed++;
                tree(_rng.NextDouble() < 0.5 ? "Jungle_Palm_" + _rng.Next(0, 2) : "Jungle_SmallTree_" + _rng.Next(0, 3), p, R(0f, 360f), R(0.9f, 1.25f), true);
            }

            foreach (var t in dress.GetComponentsInChildren<Transform>(true))
                if (envLayer >= 0) t.gameObject.layer = envLayer;
        }
    }
}

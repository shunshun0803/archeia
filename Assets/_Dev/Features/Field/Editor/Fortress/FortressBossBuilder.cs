using System.Collections.Generic;
using TinkerTinker.Boss;
using TinkerTinker.Boss.EditorTools;
using TinkerTinker.Field.Editor.Jungle;
using TinkerTinker.Fortress;
using TinkerTinker.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章④：嵐の祭壇（ボス部屋）と、最後のボス「嵐牙の番人テュポーン」（サメ、Boss/Editor/SharkBuilder）を置く。
    /// 要塞の組み立て（FortressBuilder）の最後に呼ぶ。メニュー <c>Tinker/Chapter5/Build Fortress Boss</c>（何度でも同じ結果）。
    ///
    /// 【部屋】祭壇の甲板（44m 角・上面 1.5m、FortressArchitecture の StormDeck）の上。入口は南の堤道の端だけ＝霧の門（拠点を全部制圧するまで施錠）。
    ///  縁（半径 25.5m）は見えない壁で囲む（入口の南だけ空ける）。床に光る回路の輪＝撃破で赤から水色へ祓われる。紫白の灯り。
    /// 【祭壇の避雷針と島】甲板の四隅寄りに 4 基（(±15, ±11)）。石の台座（7.2m 角・上面 3.0m）の上に避雷針を立てる。
    ///  台座は階段で上がれる＝水中の形態で甲板が沈んで水が満ちても、水面（2.0m）の上に残る**島**になる。嵐の目が祭壇に居座ると雷はここへ集まり、
    ///  避雷針に落ちた時、近く（6m）のサメが痺れる（SharkPresenter）。避雷針は FortressConfig.Rods へ足す（ふつうの避雷針と同じ仕組みで充電）。
    /// 【呼び針】祭壇の中央の左右（(±9, 0)）に 2 つ（FortressConfig.Lures へ足す）。サメの近くに立てて雷を落とせば痺れさせられる。
    /// 【水】FloodWater（円盤）。TideConfig に満ちる円（中心＝祭壇・半径 26m・水位 2.0m・手動）を書く。サメが HP 30% で TideModel.SetFlooded(true)。
    /// 【配線】サメのルートに SharkConfig を付け、BossScope._shark に入れる（SharkPresenter が動く）。道しるべに門を渡す。
    /// 【やり直し方】祭壇の物はシーンの SharkArena の下に全部ある（作り直しで消える）。FortressConfig の祭壇用の避雷針と呼び針も入れ替える。
    /// </summary>
    public static class FortressBossBuilder
    {
        const string RootName = "SharkArena";
        const string MeshFolder = "Assets/_Dev/Environment/Chapter5/Boss";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string StagePath = "Assets/_Dev/Features/Story/Data/Chapter5_StormFortress.asset";
        const float ArenaRadius = 21f;       // 中に入ったとみなす半径（門は半径 23.5m の外）
        const float WallRadius = 25.5f;
        const float GateOffset = 23.5f;      // 中心から門までの距離（南）
        const float IslandTop = 3.0f;        // 島（避雷針の台座）の上面
        const float IslandHalf = 3.6f;       // 台座の一辺の半分
        const float RodMast = 12f;           // 台座の上から避雷針の先端まで
        static readonly Color StoneTint = new Color(0.82f, 0.95f, 1.18f);

        /// <summary>祭壇の避雷針 4 基：id・名前・中心からのずれ。</summary>
        static readonly (string id, string label, Vector2 offset)[] AltarRods =
        {
            ("altar_sw", "祭壇の避雷針（南西）", new Vector2(-15f, -11f)),
            ("altar_se", "祭壇の避雷針（南東）", new Vector2(15f, -11f)),
            ("altar_nw", "祭壇の避雷針（北西）", new Vector2(-15f, 11f)),
            ("altar_ne", "祭壇の避雷針（北東）", new Vector2(15f, 11f)),
        };

        /// <summary>祭壇の呼び針 2 つ：id・名前・中心からのずれ。</summary>
        static readonly (string id, string label, Vector2 offset)[] AltarLures =
        {
            ("lure_altar_w", "祭壇の呼び針（西）", new Vector2(-9f, 0f)),
            ("lure_altar_e", "祭壇の呼び針（東）", new Vector2(9f, 0f)),
        };

        /// <summary>第 5 章の結末（第 6 章への手がかり：赤い光は南の火山から流れている）。FortressBuilder の物語も同じ文を使う。</summary>
        internal static readonly string[] EndingLines =
        {
            "雷は止み、嵐の海に静かな月が戻った。",
            "避雷針の塔の光は、赤から水色へと変わっていく。",
            "沈んだ甲板の底から、最後の赤い光が一筋、南へ流れていった。",
            "海のはるか南、火を噴く山が赤く脈打っている。赤い光の本当の源は、そこだ。",
            "草原も、港も、湿地も、密林も、海の要塞も。五つの地の赤い光は祓われた。",
            "灯守は次の灯を求め、祠へと還る。",
            "つづく",
        };

        [MenuItem("Tinker/Chapter5/Build Fortress Boss")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FortressBuilder.ScenePath) { Debug.LogWarning("[FortressBossBuilder] 第 5 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            if (terrain == null) { Debug.LogWarning("[FortressBossBuilder] 地形がありません。"); return; }
            envLayer = envLayer < 0 ? 0 : envLayer;
            Physics.SyncTransforms();

            var cfg = Object.FindFirstObjectByType<FortressConfig>();
            if (cfg == null) { Debug.LogWarning("[FortressBossBuilder] FortressConfig がありません（Build Fortress Mechanisms を先に）。"); return; }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder);
            AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter5", "Boss");
            BossFxSequenceBuilder.Build(); // ボスの素材演出の台本（Typhon を含む）

            Vector3 c = FortressLayout.AltarCenter;
            c.y = FortressLayout.DeckTop;
            var root = new GameObject(RootName).transform;
            root.position = new Vector3(c.x, 0f, c.z);

            var stone = AssetDatabase.LoadAssetAtPath<Material>(Mat + "MarshProp.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>(Mat + "FortressIron.mat");
            var glowRed = AssetDatabase.LoadAssetAtPath<Material>(Mat + "AncientGlowRed.mat");
            var kit = new TempleKit(stone, envLayer, 5540) { MeshFolder = MeshFolder, Tint = StoneTint };

            // ---- 霧の門：南の堤道の端（甲板の手前）。北＝部屋の中を向く。拠点を全部制圧するまで施錠（BossArena 既定）。
            var gate = BossArenaBuilder.BuildFogGate(root, new Vector3(c.x, 0f, c.z - GateOffset), 6.6f, 10f);
            gate.transform.rotation = Quaternion.LookRotation(Vector3.forward);

            // ---- 縁の見えない壁（堤道の着く南だけ空ける）。
            int boundsLayer = BossArenaBuilder.EnsureLayer(FieldBoundsBuilder.BoundsLayer);
            var walls = new GameObject("EdgeWalls").transform;
            walls.SetParent(root, false);
            int n = Mathf.CeilToInt(2f * Mathf.PI * WallRadius / 3f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = c + dir * WallRadius;
                if (p.z < c.z && Mathf.Abs(p.x - c.x) < 4.6f) continue; // 堤道の着く所
                var w = new GameObject("Wall");
                w.transform.SetParent(walls, false);
                w.transform.SetPositionAndRotation(new Vector3(p.x, c.y + 5f, p.z), Quaternion.LookRotation(dir));
                w.layer = boundsLayer;
                w.AddComponent<BoxCollider>().size = new Vector3(3.3f, 14f, 0.6f);
            }

            // ---- 光る回路の輪（撃破で赤から水色へ祓われる＝BossArena._glows）。
            var glows = new List<Renderer>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var strip = BossArenaBuilder.AddGlowStrip(root, new Vector3(c.x + Mathf.Cos(a) * 9f, c.y + 0.06f, c.z + Mathf.Sin(a) * 9f), new Vector3(0.25f, 0.04f, 3.4f));
                strip.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                glows.Add(strip);
            }
            for (int i = 0; i < 24; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 24f;
                if (Mathf.Sin(a) < -0.8f && Mathf.Abs(Mathf.Cos(a)) < 0.35f) continue; // 入口の通り道
                var strip = BossArenaBuilder.AddGlowStrip(root, new Vector3(c.x + Mathf.Cos(a) * 22f, c.y + 0.06f, c.z + Mathf.Sin(a) * 22f), new Vector3(0.2f, 0.04f, 2.6f));
                strip.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                glows.Add(strip);
            }

            // ---- 祭壇の灯り（夜の甲板は月明かりだけで、サメの姿が沈んで見えた＝ヘビの祭壇と同じ対策）。紫白の点光源。
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 6f;
                AddLight(root, c + new Vector3(Mathf.Cos(a) * 16f, 6f, Mathf.Sin(a) * 16f), new Color(0.72f, 0.66f, 1f), 20f, 2.6f);
            }
            AddLight(root, c + Vector3.up * 9f, new Color(0.8f, 0.78f, 1f), 28f, 2.2f);

            // ---- 避雷針の島 4 つ（石の台座＋階段＋避雷針）。
            var islandsRoot = new GameObject("Islands").transform;
            islandsRoot.SetParent(root, false);
            var islandCenters = new List<Transform>();
            var newRods = new List<FortressRodTower>();
            foreach (var (id, label, off) in AltarRods)
            {
                Vector3 ic = new Vector3(c.x + off.x, 0f, c.z + off.y);
                var g = new GameObject("Island_" + id).transform;
                g.SetParent(islandsRoot, false);
                kit.Platform(g, "IslandBase", ic, new Vector2(IslandHalf * 2f, IslandHalf * 2f), -4f, IslandTop, 0f, 0.15f);
                // 中心へ向かう側に階段（甲板 1.5m → 台座 3.0m）。
                Vector3 toCenter = new Vector3(c.x - ic.x, 0f, c.z - ic.z).normalized;
                Vector3 foot = new Vector3(ic.x + toCenter.x * (IslandHalf + 5f), c.y, ic.z + toCenter.z * (IslandHalf + 5f));
                kit.Stairs(g, "IslandStairs", foot, -toCenter, 3.2f, IslandTop - c.y, 5f);
                var rod = BuildRod(g, id, label, new Vector3(ic.x, IslandTop, ic.z), iron, glowRed);
                newRods.Add(rod);
                var centerMarker = new GameObject("IslandCenter").transform;
                centerMarker.SetParent(g, false);
                centerMarker.position = new Vector3(ic.x, IslandTop, ic.z);
                islandCenters.Add(centerMarker);
            }

            // ---- 呼び針 2 つ（サメの近くに立てて雷を落とす）。
            var newLures = new List<FortressLureSpot>();
            foreach (var (id, label, off) in AltarLures)
                newLures.Add(BuildLure(root, kit, id, label, new Vector3(c.x + off.x, c.y, c.z + off.y), iron, glowRed));

            foreach (var col in islandsRoot.GetComponentsInChildren<Collider>(true)) col.gameObject.layer = envLayer;
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                if (col.gameObject.layer == 0 && col.GetComponentInParent<FogGate>() == null && !col.isTrigger) col.gameObject.layer = envLayer;
            Physics.SyncTransforms();

            // ---- 水（甲板が沈む時に満ちる）。TideConfig に満ちる円を書く。
            var flood = BuildFloodWater(root, c);

            // ---- 判定（BossArena）：拠点の制圧を条件にする（BossArena 既定）。
            var arena = root.gameObject.AddComponent<BossArena>();
            var aso = new SerializedObject(arena);
            aso.FindProperty("_radius").floatValue = ArenaRadius;
            var gp = aso.FindProperty("_gates");
            gp.arraySize = 1;
            gp.GetArrayElementAtIndex(0).objectReferenceValue = gate;
            var gl = aso.FindProperty("_glows");
            gl.arraySize = glows.Count;
            for (int i = 0; i < glows.Count; i++) gl.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            aso.ApplyModifiedPropertiesWithoutUndo();

            // ---- 祭壇の避雷針・呼び針を FortressConfig へ足す（前の祭壇の物は取り除く）。
            var rods = new List<FortressRodTower>();
            foreach (var r in cfg.Rods ?? new FortressRodTower[0]) if (r != null && !r.Id.StartsWith("altar_")) rods.Add(r);
            rods.AddRange(newRods);
            cfg.Rods = rods.ToArray();
            cfg.Lures = newLures.ToArray();
            EditorUtility.SetDirty(cfg);

            // ---- サメ：祭壇の奥から南（入口）を向いて水の下で待つ。
            Vector3 spot = new Vector3(c.x, c.y, c.z + 6f);
            var view = SharkBuilder.Build(spot, Quaternion.LookRotation(Vector3.back), arena);
            if (view != null) WireShark(view, cfg, arena, c, islandCenters, flood);

            // ---- 道しるべ：ボスの門を地図・画面の端の矢印に。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var nso = new SerializedObject(nav);
                var bg = nso.FindProperty("_bossGate");
                if (bg != null) bg.objectReferenceValue = gate.transform;
                nso.ApplyModifiedPropertiesWithoutUndo();
            }

            UpdateStory();
            Physics.SyncTransforms();
            Debug.Log($"[FortressBossBuilder] 嵐の祭壇を組みました（避雷針 {newRods.Count}・呼び針 {newLures.Count}・島 {islandCenters.Count}・光の溝 {glows.Count}）。");
        }

        // ================================================================ 部品

        /// <summary>避雷針 1 基：台座の上に鉄の柱・光るコイル 4 つ・先端の玉・点光源（FortressArchitecture の塔と同じ作り）。</summary>
        static FortressRodTower BuildRod(Transform parent, string id, string label, Vector3 basePos, Material iron, Material glowRed)
        {
            var g = new GameObject("Rod_" + id).transform;
            g.SetParent(parent, false);
            Vector3 top = basePos + Vector3.up * RodMast;
            var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mast.name = "RodMast";
            mast.transform.SetParent(g, false);
            mast.transform.position = basePos + Vector3.up * (RodMast * 0.5f);
            mast.transform.localScale = new Vector3(0.45f, RodMast * 0.5f, 0.45f);
            mast.GetComponent<MeshRenderer>().sharedMaterial = iron;
            Object.DestroyImmediate(mast.GetComponent<Collider>());
            for (int i = 0; i < 4; i++)
            {
                var coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                coil.name = "RodCoil";
                coil.transform.SetParent(g, false);
                coil.transform.position = top - Vector3.up * (1.2f + i * 1.1f);
                coil.transform.localScale = new Vector3(1.5f - i * 0.12f, 0.1f, 1.5f - i * 0.12f);
                coil.GetComponent<MeshRenderer>().sharedMaterial = glowRed;
                Object.DestroyImmediate(coil.GetComponent<Collider>());
            }
            var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.name = "RodTip";
            tip.transform.SetParent(g, false);
            tip.transform.position = top;
            tip.transform.localScale = Vector3.one * 0.9f;
            tip.GetComponent<MeshRenderer>().sharedMaterial = glowRed;
            Object.DestroyImmediate(tip.GetComponent<Collider>());
            var light = new GameObject("RodLight").AddComponent<Light>();
            light.transform.SetParent(g, false);
            light.transform.position = top - Vector3.up * 1.5f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.3f, 0.25f);
            light.range = 14f;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
            var comp = g.gameObject.AddComponent<FortressRodTower>();
            comp.Configure(id, label, top);
            return comp;
        }

        /// <summary>呼び針 1 つ（FortressMechanismBuilder.BuildLure と同じ作り。置く高さは決め打ち＝甲板の上）。</summary>
        static FortressLureSpot BuildLure(Transform parent, TempleKit kit, string id, string label, Vector3 floor, Material iron, Material glowRed)
        {
            var root = new GameObject("Lure_" + id).transform;
            root.SetParent(parent, false);
            float y = floor.y + 0.6f; // 台座の上面（甲板の 0.6m 上）
            kit.Platform(root, "Base", new Vector3(floor.x, 0f, floor.z), new Vector2(2.6f, 2.6f), floor.y - 3f, y, 0f, 0.2f);
            var needle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            needle.name = "Needle";
            needle.transform.SetParent(root, false);
            needle.transform.position = new Vector3(floor.x, y + 2.7f, floor.z);
            needle.transform.localScale = new Vector3(0.22f, 2.7f, 0.22f);
            needle.GetComponent<MeshRenderer>().sharedMaterial = iron;
            Object.DestroyImmediate(needle.GetComponent<Collider>());
            var glows = new List<Renderer>();
            for (int i = 0; i < 3; i++)
            {
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "LureRing";
                ring.transform.SetParent(root, false);
                ring.transform.position = new Vector3(floor.x, y + 1.3f + i * 1.2f, floor.z);
                ring.transform.localScale = new Vector3(0.9f - i * 0.18f, 0.05f, 0.9f - i * 0.18f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = glowRed;
                Object.DestroyImmediate(ring.GetComponent<Collider>());
                glows.Add(ring.GetComponent<MeshRenderer>());
            }
            var tipGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tipGo.name = "Tip";
            tipGo.transform.SetParent(root, false);
            tipGo.transform.position = new Vector3(floor.x, y + 6f, floor.z);
            tipGo.transform.localScale = Vector3.one * 0.5f;
            tipGo.GetComponent<MeshRenderer>().sharedMaterial = glowRed;
            Object.DestroyImmediate(tipGo.GetComponent<Collider>());
            glows.Add(tipGo.GetComponent<MeshRenderer>());
            var lg = new GameObject("Light");
            lg.transform.SetParent(root, false);
            lg.transform.position = tipGo.transform.position;
            var light = lg.AddComponent<Light>();
            light.type = LightType.Point; light.range = 12f; light.intensity = 0.3f; light.shadows = LightShadows.None;
            var spotGo = new GameObject("Spot");
            spotGo.transform.SetParent(root, false);
            spotGo.transform.position = new Vector3(floor.x, y, floor.z);
            var spot = spotGo.AddComponent<FortressLureSpot>();
            spot.Configure(id, label, tipGo.transform, glows.ToArray(), light, null);
            return spot;
        }

        /// <summary>
        /// 祭壇に満ちる水の材質（嵐の海 ToonWaterStorm の複製）。海の材質のままだと泡の距離 1.6m が浅い水（約 0.8m）全体に効き、
        /// 水面が白いまだらになって雪に見えた。泡は島・柱の縁だけ（0.25m）に絞り、波も低くする。
        /// </summary>
        static Material FloodMaterial()
        {
            string path = Mat + "ToonWaterStormFlood.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "ToonWaterStorm.mat");
            if (m == null)
            {
                if (src == null) return null;
                m = new Material(src);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (src != null) m.CopyPropertiesFromMaterial(src);
            m.SetFloat("_FoamDistance", 0.25f);
            if (m.HasProperty("_WaveHeight")) m.SetFloat("_WaveHeight", m.GetFloat("_WaveHeight") * 0.4f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>水の円盤（平たくした円柱）。TideConfig に渡して、満ちる水位（SetFlooded）に合わせて上がる。</summary>
        static Transform BuildFloodWater(Transform parent, Vector3 c)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "FloodWater";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(parent, true);
            disc.transform.position = new Vector3(c.x, 0f, c.z);
            disc.transform.localScale = new Vector3(FortressLayout.FloodRadius * 2f, 0.002f, FortressLayout.FloodRadius * 2f);
            var r = disc.GetComponent<MeshRenderer>();
            r.sharedMaterial = FloodMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            disc.SetActive(false);

            var tide = Object.FindFirstObjectByType<TinkerTinker.Tide.TideConfig>();
            if (tide != null)
            {
                tide.ConfigureFlood(disc.transform, FortressLayout.WaterLevel);
                tide.SetFlood(new Vector2(c.x, c.z), FortressLayout.FloodRadius, FortressLayout.FloodLevel, manual: true, speed: FortressLayout.FloodSpeed);
                EditorUtility.SetDirty(tide);
            }
            else Debug.LogWarning("[FortressBossBuilder] TideConfig がありません（Build Fortress Scene を先に）。水は満ちません。");
            return disc.transform;
        }

        static void AddLight(Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        // ================================================================ サメとの配線

        static void WireShark(BossView view, FortressConfig fortress, BossArena arena, Vector3 center,
                              List<Transform> islands, Transform flood)
        {
            var config = view.gameObject.AddComponent<SharkConfig>();
            config.Fortress = fortress;
            config.AltarCenter = center;
            var deck = GameObject.Find("FortressArchitecture/StormAltar/StormDeck");
            if (deck == null) Debug.LogWarning("[FortressBossBuilder] StormDeck が見つかりません（Build Fortress Scene を先に）。甲板は沈みません。");
            config.Deck = deck != null ? deck.transform : null;
            config.Islands = islands.ToArray();
            config.IslandHalfSize = IslandHalf;
            config.ChargeAttacks = SharkBuilder.ChargeAttacks;
            config.CallStrikeAttacks = SharkBuilder.CallStrikeAttacks;
            config.BaseGlow = SharkBuilder.BaseGlow;
            config.StormGlow = SharkBuilder.StormGlow;
            config.Bolts = view.GetComponent<TinkerTinker.CombatVfx.LightningBolts>();
            config.FinMaterial = FinMaterial();
            var body = new List<Renderer>();
            foreach (var r in view.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name == SharkBuilder.BodyMaterialName) { body.Add(r); break; }
            config.BodyRenderers = body.ToArray();
            EditorUtility.SetDirty(config);

            var scope = view.GetComponent<BossScope>();
            var so = new SerializedObject(scope);
            so.FindProperty("_shark").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(scope);
        }

        /// <summary>背びれの材質：暗い鋼＋紫白の発光（両面描画＝薄い鰭が裏から見えても消えない）。</summary>
        static Material FinMaterial()
        {
            const string path = "Assets/_Dev/Features/Boss/Materials/SharkFin.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", new Color(0.12f, 0.14f, 0.2f, 1f));
            m.SetFloat("_Metallic", 0.8f);
            m.SetFloat("_Smoothness", 0.7f);
            m.SetFloat("_Cull", 0f);
            m.SetColor("_EmissionColor", new Color(1.2f, 1.1f, 2.6f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================ 物語

        /// <summary>第 5 章の結末に第 6 章への手がかりを書く（既存の StageDefinition の EndingLines だけ書き換える）。</summary>
        static void UpdateStory()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(StagePath);
            if (s == null) return;
            s.EndingLines = (string[])EndingLines.Clone();
            EditorUtility.SetDirty(s);
        }
    }
}

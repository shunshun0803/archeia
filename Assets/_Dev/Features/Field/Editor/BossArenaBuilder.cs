using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// ボス部屋（フロムゲー風の「霧の門の向こうの闘技場」）を組み立てるエディタツール。メニュー <c>Tinker/Field/Build Boss Arena</c>。
    /// 素材は ToonScapes - Spring Isles の Stone Kit（石のブロック・壁・床。git 対象外のパック）＋自作の光（Tinker/AncientGlow）。
    ///
    /// 【世界観：西洋の石の遺跡 × 古代の機械文明】
    /// 主人公は西洋の騎士、ボスは SF の機械のドラゴン。和風の小物（鳥居・石灯籠・石像・丸い月門）を置くと 3 つの様式が混ざって
    /// ごちゃついたので、BotW のシーカー文明のように「石の遺跡に古代技術の青い光が埋め込まれている」路線に統一する。
    /// ドラゴンはこの遺跡の番人（光の色をドラゴンの結晶と同じシアンにそろえる）。
    ///
    /// 【構成】（南＝プレイヤー側から北へ）
    ///  ・参道：初期位置から門まで、光の溝が入った石のオベリスクが左右に並ぶ土の坂道。途中に崩れた石の門（柱 2 本と落ちた梁）。
    ///  ・門　：石の柱 2 本＋梁の四角い門。柱に光の溝。中に「エネルギーの障壁」（Unlit/FogWall をシアン＋走査線で）。
    ///  ・広場：中央に丸い石畳＋床に光る回路の円盤。石の壁で囲み、数か所は崩れて瓦礫（でも越えられない高さ）。
    ///          内側にオベリスクとシアンの灯り。戦闘が始まると遺跡の光が強く脈打つ（BossArena._glows）。
    ///  ・判定：<see cref="TinkerTinker.Boss.BossArena"/>（中に入ったら戦闘開始・霧で閉じる）。ボスの BossScope に登録する。
    ///
    /// 【場所となじませ方】フィールドの真ん中に置くと「ポン置き」で浮くので、北の丘に食い込ませる。
    ///  ・地形を削って平らな段（広場）を作り、奥と左右の丘をさらに盛り上げる＝丘のくぼみに抱かれた遺跡に見せる。
    ///    手前（南）は元の地形へなだらかにつなぎ、フィールドから参道で登っていく。
    ///  ・元の高さは初回に <see cref="BaseHeightsPath"/> へ保存し、毎回そこから作り直す（再実行で削りが重ならない）。
    ///  ・石畳は中央だけ（直径 FloorDiameter）。壁まではすり減った土、壁の外にも崩れた壁・瓦礫・茂み・花を散らして
    ///    「遺跡が周りの自然に飲み込まれかけている」ようにする。
    /// 【地形の塗り】地形の基本の塗り（FieldTerrainBuilder の Repaint）をやり直してから、石畳の下＝岩（草なし）、
    ///         壁まで＝土（まだら）、参道＝土を上から塗る。最後に草と小物（FieldPropScatter）を作り直す。
    /// 【レイヤー】組み立てた物は "Environment" レイヤー（無ければ作る）。ボスの接地判定は Default（地形）だけにして、
    ///         壁の上にボスが乗り上げないようにする。ロックオンカメラは Environment も避ける（壁にめり込まない）。
    ///
    /// 大きさはすべて「目標の寸法(m)」で指定し、各プレハブの実寸を測って倍率を掛ける（パックは巨大な島向けの縮尺）。
    /// 地形の削り・塗り・プレイヤーの配置・小物の置き直しは、初期エリアと合わせて <see cref="FieldAreasBuilder"/> が 1 回で行う。
    /// ここにある道具（Ctx・オベリスク・光の溝・障壁）は初期エリア（StartAreaBuilder）でも使う。
    /// </summary>
    public static class BossArenaBuilder
    {
        const string RootName = "BossArena";
        internal const string Kit = "Assets/ToonScapes/Spring Isles/Prefabs/Building Props/Stone Kit/";
        const string FogMaterialPath = "Assets/_Dev/ShaderLab/Materials/FogWall.mat";
        internal const string GlowMaterialPath = "Assets/_Dev/ShaderLab/Materials/AncientGlow.mat";
        internal const string CircuitMaterialPath = "Assets/_Dev/ShaderLab/Materials/AncientCircuit.mat";
        internal const string PillarBlock = Kit + "TSI_Stone_Block_01A";
        static readonly Color GlowColor = new Color(0.3f, 1.6f, 2.4f, 1f); // ドラゴンの結晶と同じシアン（HDR）
        internal const string EnvironmentLayer = "Environment";

        // 広場の中心と壁の半径。北の丘（z=36〜88）に食い込ませる。フィールドの中央は雑魚戦用に空ける。
        public static readonly Vector3 Center = new Vector3(0f, 0f, 62f);
        public const float WallRadius = 26f;
        /// <summary>
        /// 門の向き（度。0=東、90=北、180=西、270=南）。探索型にした第 1 章では西＝見張りの塔跡からの尾根の参道に門を開く
        /// （南は平原に面した壁＝平原から直接は入れない。ボスへは回り込んで探す）。
        /// </summary>
        internal const float GateDeg = 180f;
        internal static Vector3 GateDir => new Vector3(Mathf.Cos(GateDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(GateDeg * Mathf.Deg2Rad));
        /// <summary>門から見て右（参道の左右に物を並べる向き）。</summary>
        static Vector3 GateSide => Vector3.Cross(Vector3.up, GateDir);
        public static Vector3 GatePosition => Center + GateDir * WallRadius;
        const float TriggerRadius = 21f;     // この内側に入ったら戦闘開始（門をくぐって数歩）
        const float FloorDiameter = 30f;     // 石畳は中央だけ。壁まではすり減った土
        const float RidgeHeight = 7f;        // 広場の奥の丘をどれだけ盛るか(m)
        const string BaseHeightsPath = "Assets/_Dev/Environment/FieldTerrainBaseHeights.bytes";
        const float WallHeight = 4.5f;
        const float RubbleHeight = 1.6f;     // 崩れた所の瓦礫の高さ（CharacterController では越えられない）
        const float ArchHeight = 7f;        // 門の高さ
        const float GateWidth = 6f;          // 門の内側の幅（柱と柱の間）
        const int Seed = 7;

        /// <summary>
        /// ボス部屋だけ作り直すメニュー。地形の削り・塗りは初期エリアと共通の 1 回の処理なので、実際はフィールドの全エリアを作り直す
        /// （片方だけ作り直すと、もう片方の削り・塗りが元に戻ってしまうため）。
        /// </summary>
        [MenuItem("Tinker/Field/Build Boss Arena")]
        public static void Build() => FieldAreasBuilder.BuildAll();

        /// <summary>素材のパック（ToonScapes）が入っているか。</summary>
        internal static bool KitAvailable() =>
            AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "TSI_Stone_Wall_Straight_01A.prefab") != null;

        /// <summary>ボス部屋の物（床・門・壁・オベリスク・遺跡・判定）を組み立てる。地形は削り終わっている前提。門の位置を返す。</summary>
        internal static Vector3 BuildObjects(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var ctx = new Ctx(terrain, new System.Random(Seed));
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Boss Arena");
            root.transform.position = ctx.Ground(Center);

            Vector3 gatePos = ctx.Ground(GatePosition); // 門は GateDeg の向き（第 1 章は西）

            // --- 広場の床 ---
            var floor = ctx.SpawnByWidth(Kit + "TSI_Round_Stone_Floor_01A", ctx.Ground(Center) + Vector3.up * 0.03f, FloorDiameter, root.transform);
            if (floor != null) floor.name = "Floor";

            var glows = new List<Renderer>();

            // --- 床の回路（石畳の上に光る円盤）---
            var circuit = GameObject.CreatePrimitive(PrimitiveType.Quad);
            circuit.name = "FloorCircuit";
            Object.DestroyImmediate(circuit.GetComponent<MeshCollider>());
            circuit.transform.SetParent(root.transform, true);
            circuit.transform.SetPositionAndRotation(ctx.Ground(Center) + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f));
            circuit.transform.localScale = new Vector3(FloorDiameter * 0.95f, FloorDiameter * 0.95f, 1f);
            SetupGlowRenderer(circuit.GetComponent<MeshRenderer>(), GlowMaterial(CircuitMaterialPath, 1f));
            glows.Add(circuit.GetComponent<MeshRenderer>());

            // --- 門（石の柱 2 本＋梁。柱に光の溝）と障壁 ---
            float archWidth = GateWidth + 1.6f * 2f; // 柱込みの外幅
            // BuildGate は門の面が Z（南北に通る）向きで組むので、原点で組んでから門の位置へ移し、通る向きを GateDir に回す。
            var gateRoot = new GameObject("GateRoot").transform;
            gateRoot.SetParent(root.transform, true);
            var fog = BuildGate(ctx, gateRoot, Vector3.zero, GateWidth, ArchHeight, glows);
            gateRoot.SetPositionAndRotation(gatePos, Quaternion.LookRotation(GateDir));

            // --- 壁（門の所は空ける。数か所は崩れて瓦礫） ---
            BuildWalls(ctx, root.transform, archWidth);

            // --- オベリスク（光の溝が入った石柱）と灯り ---
            var lights = new List<Vector3>();
            // 参道：門から外へ 5m おきに左右。
            for (int i = 1; i <= 4; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = ctx.Ground(gatePos + GateDir * (2.5f + i * 5f) + GateSide * side * 3.4f);
                    glows.Add(BuildObelisk(ctx, root.transform, p, 3.2f));
                    if (i == 1) lights.Add(p + Vector3.up * 2.8f);
                }
            }
            // 広場の内側：壁沿いに 8 基（門の近くは空ける）。
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.Deg2Rad * (GateDeg + 30f + i * 42.8f); // 門の両脇 30° を避けて一周
                Vector3 p = ctx.Ground(Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (WallRadius - 2.5f));
                glows.Add(BuildObelisk(ctx, root.transform, p, 4f));
                if (i % 2 == 0) lights.Add(p + Vector3.up * 3.4f);
            }
            foreach (var lp in lights) AddLanternLight(root.transform, lp);

            // --- 壁の外：崩れた遺跡と、足元の緑（自然に飲み込まれかけている感じ） ---
            ScatterRuins(ctx, root.transform);

            // --- 参道の途中の崩れた石の門（柱 2 本。片方は折れて、梁は地面に落ちている）＝かつての外門 ---
            Vector3 outer = ctx.Ground(gatePos + GateDir * 16f); // 尾根の参道の途中（塔跡寄り）
            ctx.SpawnFit(PillarBlock, ctx.Ground(outer - GateSide * 4.2f), new Vector3(1.3f, 5.5f, 1.3f), root.transform);
            ctx.SpawnFit(PillarBlock, ctx.Ground(outer + GateSide * 4.2f), new Vector3(1.3f, 2.4f, 1.3f), root.transform);
            var fallen = ctx.SpawnFit(Kit + "TSI_Stone_Wall_Straight_01A", ctx.Ground(outer + GateSide * 6.5f - GateDir * 1.5f), new Vector3(7f, 1.1f, 1.5f), root.transform);
            if (fallen != null)
            {
                fallen.transform.rotation = Quaternion.LookRotation(GateDir) * Quaternion.Euler(0f, 70f, 8f);
                fallen.transform.position -= Vector3.up * 0.3f;
            }

            // --- 判定（BossArena）---
            var arena = root.AddComponent<TinkerTinker.Boss.BossArena>();
            var so = new SerializedObject(arena);
            so.FindProperty("_radius").floatValue = TriggerRadius;
            var gates = so.FindProperty("_gates");
            gates.arraySize = 1;
            gates.GetArrayElementAtIndex(0).objectReferenceValue = fog;
            var glowProp = so.FindProperty("_glows");
            glowProp.arraySize = glows.Count;
            for (int i = 0; i < glows.Count; i++) glowProp.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            so.ApplyModifiedProperties();

            // --- レイヤー ---
            if (envLayer >= 0)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            }

            // --- ボスの配置と配線 ---
            WireBoss(arena, envLayer);
            return gatePos;
        }

        /// <summary>
        /// 地形を整える：広場を平らに削り、奥と左右の丘を盛り上げ、手前は元の地形へなだらかにつなぐ。
        /// 元の高さは初回に保存し、毎回そこから計算する（再実行しても削り・盛りが重ならない）。
        /// </summary>
        internal static void Shape(float[,] heights, Vector3 origin, Vector3 size)
        {
            int res = heights.GetLength(0);
            float[,] baseHeights = (float[,])heights.Clone();
            // 広場の高さ＝中心の元の高さ（丘の中腹。手前から少し登り、奥はさらに高い）。
            float level = SampleBase(baseHeights, res, (Center.x - origin.x) / size.x, (Center.z - origin.z) / size.z);
            float ridge = RidgeHeight / size.y;

            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = (float)x / (res - 1), v = (float)z / (res - 1);
                    Vector3 world = origin + new Vector3(u * size.x, 0f, v * size.z);
                    Vector3 d = world - Center; d.y = 0f;
                    float r = d.magnitude;
                    float h0 = baseHeights[z, x];

                    // 奥ほど高く盛る（北＝1、横＝0.35、手前＝0）。丘に抱かれて見えるように。
                    float north = r > 0.01f ? d.z / r : 0f;
                    float facing = Mathf.Clamp01((north + 0.35f) / 1.35f);
                    // 盛りの帯：壁のすぐ外から立ち上がり、遠くで元の地形へ戻る。
                    float bell = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRadius + 3f, WallRadius + 18f, r))
                               * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRadius + 24f, WallRadius + 38f, r)));
                    float target = h0 + ridge * facing * bell;

                    // 広場（壁の少し外まで）は平ら、そこから外へなだらかにつなぐ。
                    // 手前（参道側）は長い坂にして歩いて登れる勾配に（奥は短く急＝崖っぽく）。
                    // 奥も急すぎると一面が岩肌（急斜面の塗り）になってクレーターに見えたので、15m かけて上げる。
                    float blendEnd = WallRadius + 18f + 6f * (1f - facing);
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRadius + 3f, blendEnd, r));
                    heights[z, x] = Mathf.Lerp(level, target, t);
                }
            }
        }

        internal static float SampleBase(float[,] h, int res, float u, float v)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(u * (res - 1)), 0, res - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt(v * (res - 1)), 0, res - 1);
            return h[z, x];
        }

        /// <summary>元の高さを読む。無ければ今の高さを元として保存する（生の float 配列）。</summary>
        internal static float[,] LoadOrSaveBaseHeights(TerrainData data)
        {
            int res = data.heightmapResolution;
            string full = System.IO.Path.GetFullPath(BaseHeightsPath);
            if (System.IO.File.Exists(full))
            {
                var bytes = System.IO.File.ReadAllBytes(full);
                if (bytes.Length == res * res * 4)
                {
                    var h = new float[res, res];
                    System.Buffer.BlockCopy(bytes, 0, h, 0, bytes.Length);
                    return h;
                }
                Debug.LogWarning("[BossArenaBuilder] 元の高さの保存ファイルの解像度が違うので作り直します。");
            }
            var current = data.GetHeights(0, 0, res, res);
            var outBytes = new byte[res * res * 4];
            System.Buffer.BlockCopy(current, 0, outBytes, 0, outBytes.Length);
            System.IO.File.WriteAllBytes(full, outBytes);
            AssetDatabase.ImportAsset(BaseHeightsPath);
            return current;
        }

        /// <summary>
        /// 壁の外に崩れた遺跡（倒れた壁・瓦礫・踏み石）と、壁の足元の茂み・花を散らす。
        /// 遺跡が周りの自然と地続きに見えるように（壁の円だけがきれいに立っていると「置いた物」に見える）。
        /// </summary>
        static void ScatterRuins(Ctx ctx, Transform root)
        {
            var parent = new GameObject("Ruins").transform;
            parent.SetParent(root, true);
            string plants = "Assets/ToonScapes/Spring Isles/Prefabs/Vegetation/Plants & Flowers/";

            // 崩れた石：壁の外 2〜12m。門の前（参道）は空ける。少し傾けて半分埋める。
            for (int i = 0; i < 26; i++)
            {
                float deg = (float)ctx.Rng.NextDouble() * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, GateDeg)) < 16f) continue;
                float a = deg * Mathf.Deg2Rad;
                float r = WallRadius + 2f + (float)ctx.Rng.NextDouble() * 10f;
                Vector3 p = ctx.Ground(Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                string path = ctx.Rng.NextDouble() < 0.3
                    ? Kit + "TSI_Stone_Wall_Straight_0" + (1 + ctx.Rng.Next(3)) + "A"
                    : Kit + "TSI_Stone_Block_0" + (1 + ctx.Rng.Next(9)) + (ctx.Rng.NextDouble() < 0.5 ? "A" : "B");
                float height = path.Contains("Wall") ? 1.2f + (float)ctx.Rng.NextDouble() * 1.5f : 0.6f + (float)ctx.Rng.NextDouble() * 1.4f;
                var go = ctx.SpawnByHeight(path, p, height, parent);
                if (go == null) continue;
                go.transform.rotation = Quaternion.Euler((float)ctx.Rng.NextDouble() * 20f - 10f, (float)ctx.Rng.NextDouble() * 360f, (float)ctx.Rng.NextDouble() * 20f - 10f);
                go.transform.position -= Vector3.up * height * 0.25f; // 半分埋めて「崩れて年月が経った」感じ
            }

            // 奥の丘の木立：広場の背後（北側 150° の扇）を林で縁取る＝「森の外れの遺跡」。傾斜があっても植える。
            string trees = "Assets/ToonScapes/Spring Isles/Prefabs/Vegetation/Trees/";
            string[] treeNames = { "TSI_Broadleaf_Tree_01A", "TSI_Broadleaf_Tree_02A", "TSI_Springleaf_Tree_01A", "TSI_Springleaf_Tree_02A", "TSI_Amberleaf_Tree_01A", "TSI_Broadleaf_Shrub_01A" };
            for (int i = 0; i < 26; i++)
            {
                float deg = 15f + (float)ctx.Rng.NextDouble() * 150f; // 北側（0°=東、90°=北）
                float a = deg * Mathf.Deg2Rad;
                float r = WallRadius + 6f + (float)ctx.Rng.NextDouble() * 18f;
                Vector3 p = ctx.Ground(Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                string name = treeNames[ctx.Rng.Next(treeNames.Length)];
                float height = name.Contains("Shrub") ? 3f + (float)ctx.Rng.NextDouble() * 2f : 8f + (float)ctx.Rng.NextDouble() * 5f;
                var go = ctx.SpawnByHeight(trees + name, p - Vector3.up * 0.3f, height, parent);
                if (go != null) go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
            }

            // 壁の足元（内外）の茂みと花：石と地面の境目をぼかす。
            string[] greens = { "TSI_Bush_01A", "TSI_Bush_02A", "TSI_Plant_01A", "TSI_Plant_03A", "TSI_Plant_05A", "TSI_Flower_Patch_01A", "TSI_Flower_Patch_02A", "TSI_Grass_Patch_01A", "TSI_Grass_Patch_02A" };
            for (int i = 0; i < 70; i++)
            {
                float deg = (float)ctx.Rng.NextDouble() * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, GateDeg)) < 10f) continue;
                float a = deg * Mathf.Deg2Rad;
                float side = ctx.Rng.NextDouble() < 0.35 ? -1f : 1f; // 3 割は壁の内側
                float r = WallRadius + side * (0.8f + (float)ctx.Rng.NextDouble() * 1.8f);
                Vector3 p = ctx.Ground(Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                string name = greens[ctx.Rng.Next(greens.Length)];
                float height = name.Contains("Bush") ? 1f + (float)ctx.Rng.NextDouble() * 0.8f : 0.4f + (float)ctx.Rng.NextDouble() * 0.5f;
                var go = ctx.SpawnByHeight(plants + name, p, height, parent);
                if (go != null) go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
            }
        }

        /// <summary>オベリスク：細長い石柱＋2 面に光の溝＋頂上に光る石。光の Renderer（溝）を 1 つ返す。</summary>
        internal static Renderer BuildObelisk(Ctx ctx, Transform parent, Vector3 p, float height)
        {
            var go = new GameObject("Obelisk").transform;
            go.SetParent(parent, true);
            go.position = p;
            ctx.SpawnFit(PillarBlock, p, new Vector3(0.9f, height, 0.9f), go);
            Renderer first = null;
            for (int face = -1; face <= 1; face += 2)
            {
                var r = AddGlowStrip(go, p + Vector3.up * height * 0.5f + Vector3.forward * face * 0.47f, new Vector3(0.12f, height * 0.65f, 0.04f));
                if (first == null) first = r;
            }
            return first;
        }

        /// <summary>光の溝（細い Cube に AncientGlow の帯モード）。石の表面から少しだけ浮かせて置く。</summary>
        internal static Renderer AddGlowStrip(Transform parent, Vector3 center, Vector3 size)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "GlowStrip";
            Object.DestroyImmediate(strip.GetComponent<BoxCollider>());
            strip.transform.SetParent(parent, true);
            strip.transform.position = center;
            strip.transform.localScale = size;
            var r = strip.GetComponent<MeshRenderer>();
            SetupGlowRenderer(r, GlowMaterial(GlowMaterialPath, 0f));
            return r;
        }

        internal static void SetupGlowRenderer(Renderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>AncientGlow のマテリアル（無ければ作る）。mode 0=帯、1=回路の円盤。</summary>
        internal static Material GlowMaterial(string path, float mode)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Tinker/AncientGlow"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Mode", mode);
            mat.SetColor("_Color", GlowColor);
            return mat;
        }

        /// <summary>
        /// 門（石の柱 2 本＋梁、柱と梁に光の溝）と、柱の間いっぱいのエネルギー障壁を作る。門は東西に開く（南北に通る）向き。
        /// 光の溝の Renderer は glows に足す。障壁を返す。
        /// </summary>
        internal static TinkerTinker.Boss.FogGate BuildGate(Ctx ctx, Transform root, Vector3 gatePos, float gateWidth, float archHeight,
                                                            List<Renderer> glows)
        {
            float archWidth = gateWidth + 1.6f * 2f; // 柱込みの外幅
            var gate = new GameObject("Gate").transform;
            gate.SetParent(root, true);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = gatePos + Vector3.right * side * (gateWidth * 0.5f + 0.8f);
                ctx.SpawnFit(PillarBlock, p, new Vector3(1.6f, archHeight, 1.6f), gate);
                // 柱の正面と裏に光の溝。
                for (int face = -1; face <= 1; face += 2)
                {
                    glows.Add(AddGlowStrip(gate, p + Vector3.up * archHeight * 0.45f + Vector3.forward * face * 0.82f,
                                           new Vector3(0.18f, archHeight * 0.7f, 0.05f)));
                }
            }
            // 梁（柱の上に渡す石）。中央に光の溝を横に 1 本（両面）。
            ctx.SpawnFit(Kit + "TSI_Stone_Wall_Straight_01A", gatePos + Vector3.up * archHeight, new Vector3(archWidth + 0.6f, 1.3f, 1.9f), gate);
            glows.Add(AddGlowStrip(gate, gatePos + Vector3.up * (archHeight + 0.65f) + Vector3.back * 0.97f, new Vector3(archWidth * 0.7f, 0.16f, 0.05f)));
            glows.Add(AddGlowStrip(gate, gatePos + Vector3.up * (archHeight + 0.65f) + Vector3.forward * 0.97f, new Vector3(archWidth * 0.7f, 0.16f, 0.05f)));

            // 障壁（霧の門をシアンのエネルギー障壁に）：柱と柱の間いっぱい。
            var fog = BuildFogGate(root, gatePos, gateWidth + 0.2f, archHeight);
            var blocker = fog.GetComponent<BoxCollider>();
            blocker.size = new Vector3(1f, 1f, 1.2f); // 板いっぱい（柱の間・高さいっぱい）
            return fog;
        }

        internal static TinkerTinker.Boss.FogGate BuildFogGate(Transform parent, Vector3 gatePos, float width, float height)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(FogMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Unlit/FogWall"));
                AssetDatabase.CreateAsset(mat, FogMaterialPath);
                // 色は作った時だけ（あとで手で調整した色を再実行で上書きしない）。
                mat.SetColor("_Color", new Color(0.55f, 1.3f, 1.8f, 1f));
            }
            // 古代技術の「エネルギー障壁」：シアン＋走査線、四角い門いっぱい。
            mat.SetFloat("_CircleMask", 0f);
            mat.DisableKeyword("_CIRCLEMASK_ON");
            mat.SetFloat("_EdgeFade", 0.08f);
            mat.SetFloat("_Scanlines", 1f);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FogGate";
            quad.transform.SetParent(parent, true);
            quad.transform.position = gatePos + Vector3.up * height * 0.5f;
            quad.transform.localScale = new Vector3(width, height, 1f);
            Object.DestroyImmediate(quad.GetComponent<MeshCollider>());
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // 見えない壁（戦闘中だけ有効）。板の前後に厚みを持たせる。
            var box = quad.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, 1f, 1.2f / Mathf.Max(0.01f, quad.transform.localScale.z));
            box.enabled = false;
            var gate = quad.AddComponent<TinkerTinker.Boss.FogGate>();
            return gate;
        }

        static void BuildWalls(Ctx ctx, Transform root, float archWidth) =>
            BuildWalls(ctx, root, Center, WallRadius, WallHeight, GateDeg, archWidth, 5);

        /// <summary>
        /// 石の壁を円く並べる。gateDeg の方向（0°=東、90°=北、270°=南）は門のために空け、brokenCount か所は崩れて瓦礫にする。
        /// </summary>
        internal static void BuildWalls(Ctx ctx, Transform root, Vector3 center, float radius, float wallHeight, float gateDeg,
                                        float archWidth, int brokenCount, float secondGateDeg = float.NaN, float secondWidth = 0f)
        {
            var parent = new GameObject("Walls").transform;
            parent.SetParent(root, true);

            string wallPath = Kit + "TSI_Stone_Wall_Straight_01A";
            var probe = ctx.SpawnByHeight(wallPath, Vector3.zero, wallHeight, parent);
            if (probe == null) return;
            Vector3 probeSize = ctx.WorldSize(probe);
            bool alongX = probeSize.x >= probeSize.z;
            float segLength = Mathf.Max(probeSize.x, probeSize.z) * 0.96f; // 少し重ねて隙間を作らない
            Object.DestroyImmediate(probe);

            int count = Mathf.CeilToInt(2f * Mathf.PI * radius / segLength);
            float gateHalfAngle = Mathf.Rad2Deg * (archWidth * 0.5f + 0.3f) / radius + (180f / count);
            // 崩れた区画（瓦礫にする）：門から離れた所。
            var broken = new HashSet<int>();
            while (broken.Count < Mathf.Min(brokenCount, count / 2)) broken.Add(ctx.Rng.Next(count));

            for (int i = 0; i < count; i++)
            {
                float deg = i * 360f / count;                           // 0° = +X（東）、反時計回り
                float fromGate = Mathf.Abs(Mathf.DeltaAngle(deg, gateDeg));
                if (fromGate < gateHalfAngle) continue;
                // 2 つ目の出入口（中庭の東の裏口など）。
                if (!float.IsNaN(secondGateDeg) &&
                    Mathf.Abs(Mathf.DeltaAngle(deg, secondGateDeg)) < Mathf.Rad2Deg * (secondWidth * 0.5f + 0.3f) / radius + (180f / count))
                    continue;
                if (!float.IsNaN(secondGateDeg)) fromGate = Mathf.Min(fromGate, Mathf.Abs(Mathf.DeltaAngle(deg, secondGateDeg)));

                float a = deg * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = ctx.Ground(center + outward * radius);
                Quaternion face = Quaternion.LookRotation(outward);                   // Z が外向き
                Quaternion rot = alongX ? face : face * Quaternion.Euler(0f, 90f, 0f); // 壁の長手を円の接線に

                if (broken.Contains(i) && fromGate > 40f)
                {
                    // 崩れた区画：低い瓦礫を 2〜3 個（越えられない高さで、でも「崩れている」に見える）。
                    int n = ctx.Rng.Next(2, 4);
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 tangent = Vector3.Cross(Vector3.up, outward);
                        Vector3 q = p + tangent * ((k - (n - 1) * 0.5f) * segLength / n) + outward * ((float)ctx.Rng.NextDouble() - 0.5f);
                        string block = Kit + "TSI_Stone_Block_0" + (1 + ctx.Rng.Next(9)) + "A";
                        var b = ctx.SpawnByHeight(block, ctx.Ground(q), RubbleHeight + (float)ctx.Rng.NextDouble() * 0.6f, parent);
                        if (b != null) b.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
                    }
                    continue;
                }

                // 高さをばらつかせる（0.7〜1.15 倍）＝崩れかけの遺跡。低くても 2.3m 以上なので越えられない。
                var w = ctx.SpawnByHeight(wallPath, p, wallHeight * (0.7f + (float)ctx.Rng.NextDouble() * 0.45f), parent);
                if (w != null) w.transform.rotation = rot;
            }
        }

        internal static void AddLanternLight(Transform parent, Vector3 position)
        {
            var go = new GameObject("LanternLight");
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.35f, 0.85f, 1f); // 古代技術のシアン（ドラゴンの結晶と同じ色味）
            light.intensity = 3f;
            light.range = 7f;
            light.shadows = LightShadows.None;
        }

        /// <summary>広場の中は岩の塗り（＝草が生えない）、参道は土の塗りにする（基本の塗りの上から）。</summary>
        internal static void PaintOver(Terrain terrain, float[,,] alpha, Vector3 gatePos)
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
                    Vector3 fromCenter = world - Center; fromCenter.y = 0f;
                    int layer = -1;
                    float weight = 0f;
                    float r = fromCenter.magnitude;
                    // 塗りのまだら（すり減った土の縁を不揃いに）。
                    float noise = Mathf.PerlinNoise(world.x * 0.15f + 11f, world.z * 0.15f + 7f);
                    if (r < FloorDiameter * 0.5f + 0.5f)
                    {
                        layer = 2; weight = 1f; // 石畳の下は岩＝草なし（石畳から草が突き抜けないように）
                    }
                    else if (r < WallRadius + 1.5f)
                    {
                        // 壁の内側はすり減った土。ところどころ草が残る（ノイズで重みを下げる）。
                        layer = 1; weight = Mathf.Lerp(0.55f, 1f, noise);
                    }
                    else if (r < WallRadius + 5f)
                    {
                        // 壁の外は土から草へなだらかに戻す。
                        layer = 1; weight = (1f - Mathf.InverseLerp(WallRadius + 1.5f, WallRadius + 5f, r)) * Mathf.Lerp(0.3f, 0.9f, noise);
                    }
                    else
                    {
                        // 参道（門から外へ 32m）＝土。門の向きに沿った距離（along）と横のずれ（lateral）で判定。
                        Vector3 fromGate = world - gatePos; fromGate.y = 0f;
                        float along = Vector3.Dot(fromGate, GateDir);
                        float lateral = Mathf.Abs(Vector3.Dot(fromGate, GateSide));
                        if (along > 0f && along < 32f && lateral < 2.4f)
                        {
                            layer = 1; weight = 1f - Mathf.InverseLerp(1.6f, 2.4f, lateral);
                        }
                    }
                    // 広場を囲む盛り土は、よほど急（48°超）でなければ草に戻す（一面の岩肌はクレーターに見えた）。
                    if (layer < 0 && r < WallRadius + 40f && alpha[z, x, 2] > 0f)
                    {
                        float steep = data.GetSteepness((x + 0.5f) / w, (z + 0.5f) / h);
                        if (steep < 48f) { layer = 0; weight = 1f - Mathf.InverseLerp(40f, 48f, steep); }
                    }
                    if (layer < 0 || weight <= 0f) continue;
                    PaintCell(alpha, z, x, data.alphamapLayers, layer, weight);
                }
            }
        }

        /// <summary>塗りの 1 マスを layer へ weight だけ寄せる。</summary>
        internal static void PaintCell(float[,,] alpha, int z, int x, int layers, int layer, float weight)
        {
            for (int l = 0; l < layers; l++)
            {
                float target = l == layer ? 1f : 0f;
                alpha[z, x, l] = Mathf.Lerp(alpha[z, x, l], target, weight);
            }
        }

        /// <summary>ボスを広場の奥へ置き、ボスに部屋を登録する。</summary>
        static void WireBoss(TinkerTinker.Boss.BossArena arena, int envLayer)
        {
            // 部屋のボス＝最後のボス（平原の武将＝中ボスを掴まないように）。
            TinkerTinker.Boss.BossView boss = null;
            foreach (var v in Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.IsFinalBoss) { boss = v; break; }
            if (boss != null)
            {
                Undo.RecordObject(boss.transform, "Move Boss");
                // 門の反対側（奥）に、門の方を向いて待つ。
                boss.transform.position = Center - GateDir * 10f;
                boss.transform.rotation = Quaternion.LookRotation(GateDir);
                var bso = new SerializedObject(boss);
                // 近づくだけでは始まらない（部屋に入ったら始まる）。接地は地形だけ（壁に乗り上げない）。
                bso.FindProperty("_settings").FindPropertyRelative("EngageDistance").floatValue = 0f;
                bso.FindProperty("_groundMask").intValue = 1 << 0;
                bso.ApplyModifiedProperties();

                var scope = boss.GetComponent<TinkerTinker.Boss.BossScope>();
                if (scope != null)
                {
                    var sso = new SerializedObject(scope);
                    sso.FindProperty("_arena").objectReferenceValue = arena;
                    sso.ApplyModifiedProperties();
                }
            }

            // ロックオンカメラは壁も避ける（壁の向こうへ回り込んで何も見えなくならないように）。
            var tpType = System.Type.GetType("Unity.Cinemachine.CinemachineThirdPersonFollow, Unity.Cinemachine");
            if (tpType != null && envLayer >= 0)
            {
                foreach (var c in Object.FindObjectsByType(tpType, FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var cso = new SerializedObject(c);
                    var mask = cso.FindProperty("AvoidObstacles.CollisionFilter");
                    if (mask != null) mask.intValue |= 1 << envLayer;
                    cso.ApplyModifiedProperties();
                }
            }
        }

        /// <summary>レイヤーが無ければ空いている枠（8 番以降）に作る。作れなければ -1。</summary>
        internal static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var sp = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = name;
                    tagManager.ApplyModifiedProperties();
                    return i;
                }
            }
            return -1;
        }

        // ------------------------------------------------------------------ 共通の道具

        internal sealed class Ctx
        {
            public readonly Terrain Terrain;
            public readonly System.Random Rng;
            readonly Dictionary<string, (GameObject prefab, Vector3 size)> _cache = new();

            public Ctx(Terrain terrain, System.Random rng) { Terrain = terrain; Rng = rng; }

            public Vector3 Ground(Vector3 p)
            {
                p.y = Terrain.SampleHeight(p) + Terrain.GetPosition().y;
                return p;
            }

            public GameObject SpawnByHeight(string path, Vector3 p, float height, Transform parent)
            {
                var (prefab, size) = Measure(path);
                if (prefab == null || size.y < 0.01f) return null;
                return Place(prefab, p, height / size.y, parent);
            }

            /// <summary>
            /// 見た目の外形が size(幅, 高さ, 奥行き)(m) の箱にぴったり収まるよう、軸ごとに伸縮して置く（柱・梁など）。
            /// 石材は伸ばしても違和感が少ないので、既製の大きさに縛られず形を作れる。
            /// </summary>
            public GameObject SpawnFit(string path, Vector3 p, Vector3 size, Transform parent)
            {
                var (prefab, s) = Measure(path);
                if (prefab == null || s.x < 0.01f || s.y < 0.01f || s.z < 0.01f) return null;
                var go = Place(prefab, p, 1f, parent);
                go.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, size.z / s.z);
                // 伸縮で底の位置が変わるので、もう一度見た目の底を p に合わせ、見た目の中心を p の真上に。
                var b = GetBounds(go);
                go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);
                return go;
            }

            static Bounds GetBounds(GameObject go)
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }

            public GameObject SpawnByWidth(string path, Vector3 p, float width, Transform parent)
            {
                var (prefab, size) = Measure(path);
                float w = Mathf.Max(size.x, size.z);
                if (prefab == null || w < 0.01f) return null;
                return Place(prefab, p, width / w, parent);
            }

            GameObject Place(GameObject prefab, Vector3 p, float scale, Transform parent)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.position = p;
                go.transform.localScale = Vector3.one * scale;
                // モデルの原点が底面とは限らない（中心が原点で半分埋まる物がある）ので、見た目の底を p の高さに合わせる。
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    go.transform.position += Vector3.up * (p.y - b.min.y);
                }
                return go;
            }

            public Vector3 WorldCenter(GameObject go)
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return go.transform.position;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b.center;
            }

            public Vector3 WorldSize(GameObject go)
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return Vector3.zero;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b.size;
            }

            (GameObject prefab, Vector3 size) Measure(string path)
            {
                if (_cache.TryGetValue(path, out var hit)) return hit;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
                Vector3 size = Vector3.zero;
                if (prefab != null)
                {
                    var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    temp.transform.position = Vector3.zero;
                    size = WorldSize(temp);
                    Object.DestroyImmediate(temp);
                }
                var result = (prefab, size);
                _cache[path] = result;
                return result;
            }
        }
    }
}

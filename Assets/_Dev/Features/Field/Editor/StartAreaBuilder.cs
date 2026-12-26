using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 初期エリア（チュートリアルの中庭）と、平原へ下りる谷道を組み立てるエディタの部品。
    /// 実行は <see cref="FieldAreasBuilder"/>（メニュー <c>Tinker/Field/Build Field Areas</c>）から。
    ///
    /// 【フィールドの 3 エリア】南から北へ一本道で進む：
    ///   初期エリア（ここ・z≒-74 の丘の上）→ 谷道を下りる → 雑魚エリア（中央の平原・z=0）→ 参道を登る → ボスエリア（北の丘・z=62）。
    /// 【見た目】ボス部屋と同じ「西洋の石の遺跡 × 古代の機械文明」。ボス部屋より小さく低い壁の中庭で、
    ///   出口（北）に同じ形の門とエネルギー障壁。チュートリアルが終わるまで障壁は閉じている（TutorialArea）。
    ///   中庭には練習用の木人（シーンにある非表示の木人＝Enemy を複製）を 3 体。
    /// 【地形】ボス部屋と同じ作り方：中庭を平らにし、後ろ（南）と左右を盛って丘に抱かせ、前（北）は谷道で平原へつなぐ。
    ///   谷道は中庭の高さ（元の丘の高さ≒8m）から平原の高さへ、なめらかに下る幅 10m の道。
    /// </summary>
    public static class StartAreaBuilder
    {
        const string RootName = "StartArea";
        const string Kit = BossArenaBuilder.Kit;

        public static readonly Vector3 Center = new Vector3(0f, 0f, -74f);
        public const float WallRadius = 17f;
        const float TriggerRadius = 16f;     // この中から始めるとチュートリアル
        const float FloorDiameter = 14f;
        const float RidgeHeight = 5f;        // 後ろと左右の丘をどれだけ盛るか(m)
        const float WallHeight = 3.8f;       // ボス部屋（4.5m）より低い
        const float GateWidth = 5f;
        const float BackDoorWidth = 3.2f;    // 東の裏口（近道の扉）の幅
        const float ArchHeight = 6f;
        const int Seed = 11;

        // 谷道：門の少し外から平原の南の縁まで。
        public const float ValleyEndZ = -28f;
        internal const float ValleyHalfWidth = 5f;    // 平らな道の半幅(m)
        const float ValleyBlend = 7f;        // 道の脇を元の地形へつなぐ幅(m)

        /// <summary>出口の門の位置（北）。</summary>
        public static Vector3 GatePosition => Center + Vector3.forward * WallRadius;

        internal static float GateZ => Center.z + WallRadius;

        /// <summary>谷道の中心の x（ゆるく蛇行させて一直線の溝に見せない）。</summary>
        internal static float PathX(float z) => 2.5f * Mathf.Sin((z - GateZ) * 0.09f);

        /// <summary>地形を整える（heights を書き換える）：中庭を平らに、後ろと左右を盛り、北へ谷道を通す。</summary>
        internal static void Shape(float[,] heights, Vector3 origin, Vector3 size)
        {
            int res = heights.GetLength(0);
            float[,] src = (float[,])heights.Clone();
            float level = BossArenaBuilder.SampleBase(src, res, (Center.x - origin.x) / size.x, (Center.z - origin.z) / size.z);
            float fieldLevel = BossArenaBuilder.SampleBase(src, res, (0f - origin.x) / size.x, (ValleyEndZ + 4f - origin.z) / size.z);
            float ridge = RidgeHeight / size.y;

            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = (float)x / (res - 1), v = (float)z / (res - 1);
                    Vector3 world = origin + new Vector3(u * size.x, 0f, v * size.z);
                    Vector3 d = world - Center; d.y = 0f;
                    float r = d.magnitude;
                    float h0 = src[z, x];

                    // --- 中庭：ボス部屋と同じ形（向きは逆：後ろ＝南を高く、前＝北は開ける） ---
                    float south = r > 0.01f ? -d.z / r : 0f;
                    float facing = Mathf.Clamp01((south + 0.35f) / 1.35f);
                    float bell = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRadius + 3f, WallRadius + 14f, r))
                               * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRadius + 20f, WallRadius + 32f, r)));
                    float target = h0 + ridge * facing * bell;
                    float blendEnd = WallRadius + 14f + 6f * (1f - facing);
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WallRadius + 3f, blendEnd, r));
                    float h = Mathf.Lerp(level, target, t);

                    // --- 谷道：門から平原の縁まで、中庭の高さ→平原の高さへなめらかに下る ---
                    float along = Mathf.InverseLerp(GateZ - 2f, ValleyEndZ, world.z);
                    if (world.z > GateZ - 4f && world.z < ValleyEndZ + 12f)
                    {
                        float pathH = Mathf.Lerp(level, fieldLevel, Mathf.SmoothStep(0f, 1f, along));
                        float dx = Mathf.Abs(world.x - PathX(world.z));
                        float mask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ValleyHalfWidth, ValleyHalfWidth + ValleyBlend, dx));
                        // 平原側の端は元の地形（平地）へ溶かす。
                        mask *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ValleyEndZ, ValleyEndZ + 12f, world.z));
                        h = Mathf.Lerp(h, pathH, mask);
                    }
                    heights[z, x] = h;
                }
            }
        }

        /// <summary>中庭の物（床・門・壁・オベリスク・木人・判定）と谷道の目印を組み立てる。門の位置を返す。</summary>
        internal static Vector3 BuildObjects(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(Seed));
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Start Area");
            root.transform.position = ctx.Ground(Center);
            Vector3 gatePos = ctx.Ground(GatePosition);
            var glows = new List<Renderer>();

            // --- 床（中央の丸い石畳）と光る回路 ---
            var floor = ctx.SpawnByWidth(Kit + "TSI_Round_Stone_Floor_01A", ctx.Ground(Center) + Vector3.up * 0.03f, FloorDiameter, root.transform);
            if (floor != null) floor.name = "Floor";
            var circuit = GameObject.CreatePrimitive(PrimitiveType.Quad);
            circuit.name = "FloorCircuit";
            Object.DestroyImmediate(circuit.GetComponent<MeshCollider>());
            circuit.transform.SetParent(root.transform, true);
            circuit.transform.SetPositionAndRotation(ctx.Ground(Center) + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f));
            circuit.transform.localScale = new Vector3(FloorDiameter * 0.95f, FloorDiameter * 0.95f, 1f);
            BossArenaBuilder.SetupGlowRenderer(circuit.GetComponent<MeshRenderer>(), BossArenaBuilder.GlowMaterial(BossArenaBuilder.CircuitMaterialPath, 1f));

            // --- 出口の門と障壁（北） ---
            var fog = BossArenaBuilder.BuildGate(ctx, root.transform, gatePos, GateWidth, ArchHeight, glows);
            float archWidth = GateWidth + 1.6f * 2f;

            // --- 壁（北＝90° に門、東＝0° に裏口。崩れは 3 か所） ---
            BossArenaBuilder.BuildWalls(ctx, root.transform, Center, WallRadius, WallHeight, 90f, archWidth, 3, 0f, BackDoorWidth + 1.6f * 2f);

            // --- 東の裏口：岩場からの崖沿いの小道の終わり。外（東）からしか開かない近道の扉 ---
            ShortcutDoorBuilder.Build(ctx, root.transform, ctx.Ground(ExplorationLayout.CourtyardBackDoor), Vector3.right, BackDoorWidth,
                                      "courtyard_backdoor", envLayer);

            // --- オベリスクと灯り：中庭の内側に 6 基（北の門・東の裏口・西の「祠へ戻る門」の前は空ける） ---
            var lights = new List<Vector3>();
            float[] obeliskDeg = { 45f, 135f, 165f, 250f, 290f, 320f };
            for (int i = 0; i < obeliskDeg.Length; i++)
            {
                float a = Mathf.Deg2Rad * obeliskDeg[i];
                Vector3 p = ctx.Ground(Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (WallRadius - 2.2f));
                glows.Add(BossArenaBuilder.BuildObelisk(ctx, root.transform, p, 3.4f));
                if (i % 2 == 0) lights.Add(p + Vector3.up * 3f);
            }

            // --- 谷道：門の外から平原まで、6m おきに左右のオベリスク（道しるべ） ---
            for (float z = GateZ + 5f; z < ValleyEndZ - 2f; z += 6f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = ctx.Ground(new Vector3(PathX(z) + side * 3.6f, 0f, z));
                    glows.Add(BossArenaBuilder.BuildObelisk(ctx, root.transform, p, 2.6f));
                }
            }
            foreach (var lp in lights) BossArenaBuilder.AddLanternLight(root.transform, lp);

            // --- レイヤー（木人を足す前に。木人は Hurtbox などのレイヤーを持つので上書きしない） ---
            if (envLayer >= 0)
            {
                foreach (var tr in root.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = envLayer;
            }

            // --- 練習用の木人：シーンの非表示の木人（Enemy）を複製して中庭の奥に 3 体 ---
            PlaceDummies(ctx, root.transform);

            // --- 判定（チュートリアルの中庭と出口） ---
            var area = root.AddComponent<TinkerTinker.Tutorial.TutorialArea>();
            var so = new SerializedObject(area);
            so.FindProperty("_radius").floatValue = TriggerRadius;
            so.FindProperty("_exitGate").objectReferenceValue = fog;
            so.ApplyModifiedProperties();
            return gatePos;
        }

        static void PlaceDummies(BossArenaBuilder.Ctx ctx, Transform root)
        {
            // 元の木人（EnemyScope）は非表示のまま残し、複製を置く。
            TinkerTinker.Enemy.EnemyScope source = null;
            foreach (var s in Object.FindObjectsByType<TinkerTinker.Enemy.EnemyScope>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (s.transform.IsChildOf(root)) continue;
                if (!s.gameObject.activeSelf) { source = s; break; }
                if (source == null) source = s;
            }
            if (source == null) { Debug.LogWarning("[StartAreaBuilder] 木人（EnemyScope）がシーンに無いので置きません。"); return; }

            var parent = new GameObject("Dummies").transform;
            parent.SetParent(root, true);
            Vector3[] offsets = { new Vector3(-4f, 0f, 3f), new Vector3(0f, 0f, 5f), new Vector3(4f, 0f, 3f) };
            Vector3 start = PlayerStart;
            for (int i = 0; i < offsets.Length; i++)
            {
                var go = Object.Instantiate(source.gameObject, parent);
                go.name = $"TrainingDummy_{i + 1}";
                Vector3 p = ctx.Ground(Center + offsets[i]);
                Vector3 look = start - p; look.y = 0f;
                go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look));
                go.SetActive(true);
            }
        }

        /// <summary>プレイヤーの初期位置（中庭の南寄り、門の方＝北を向く）。</summary>
        public static Vector3 PlayerStart => Center + Vector3.back * 7f;

        internal static void PlacePlayer(Terrain terrain)
        {
            var player = GameObject.Find("Player");
            if (player == null) return;
            Undo.RecordObject(player.transform, "Move Player");
            Vector3 p = PlayerStart;
            p.y = terrain.SampleHeight(p) + terrain.GetPosition().y;
            // 地形より上に石畳などの床があれば、その上面に立たせる（床の当たり判定は地形より 3cm 高く、地形の高さに置くと
            // CharacterController が床にめり込み、押し出されて 3.4m 上へ飛ばされた＝開始時に上から降ってくるように見えた）。
            int mask = ~(1 << player.layer);
            if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 10f, mask, QueryTriggerInteraction.Ignore))
                p.y = Mathf.Max(p.y, hit.point.y);
            p.y += 0.05f;
            player.transform.SetPositionAndRotation(p, Quaternion.identity);
        }

        /// <summary>中庭は石畳の下＝岩（草なし）・壁まで＝土、谷道＝土に塗る（基本の塗りの上から）。</summary>
        internal static void PaintOver(Terrain terrain, float[,,] alpha)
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
                    float r = fromCenter.magnitude;
                    float noise = Mathf.PerlinNoise(world.x * 0.15f + 31f, world.z * 0.15f + 5f);
                    int layer = -1;
                    float weight = 0f;
                    if (r < FloorDiameter * 0.5f + 0.5f) { layer = 2; weight = 1f; }
                    else if (r < WallRadius + 1.5f) { layer = 1; weight = Mathf.Lerp(0.45f, 1f, noise); }
                    else if (r < WallRadius + 5f)
                    {
                        layer = 1; weight = (1f - Mathf.InverseLerp(WallRadius + 1.5f, WallRadius + 5f, r)) * Mathf.Lerp(0.3f, 0.9f, noise);
                    }
                    else if (world.z > GateZ && world.z < ValleyEndZ + 4f)
                    {
                        // 谷道の土の道（幅 3.6m、縁はまだら）。
                        float dx = Mathf.Abs(world.x - PathX(world.z));
                        layer = 1; weight = 1f - Mathf.InverseLerp(1.8f, 2.8f + noise, dx);
                    }
                    // 盛った丘の斜面は、よほど急でなければ草に戻す（ボス部屋と同じ理由）。
                    if (layer < 0 && r < WallRadius + 34f && alpha[z, x, 2] > 0f)
                    {
                        float steep = data.GetSteepness((x + 0.5f) / w, (z + 0.5f) / h);
                        if (steep < 48f) { layer = 0; weight = 1f - Mathf.InverseLerp(40f, 48f, steep); }
                    }
                    if (layer < 0 || weight <= 0f) continue;
                    BossArenaBuilder.PaintCell(alpha, z, x, data.alphamapLayers, layer, weight);
                }
            }
        }

        /// <summary>小物（木・岩・花）を置かない場所か：中庭の壁の外 margin まで、谷道の両脇。</summary>
        public static bool IsReserved(Vector3 p, float margin)
        {
            Vector3 d = p - Center; d.y = 0f;
            if (d.magnitude < WallRadius + margin) return true;
            if (p.z > GateZ - 2f && p.z < ValleyEndZ + 4f && Mathf.Abs(p.x - PathX(p.z)) < 4.5f + margin * 0.5f) return true;
            return false;
        }
    }
}

using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Puzzle;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 鐘楼の島の「光の導管」の謎解きを組む（HarborBuilder から呼ぶ。シーンの <c>LightPuzzle_Bell</c> を作り直す）。
    ///
    /// 【配置】（島の中心 (-82,62)・床 4m。土手道は南から来る）
    ///  ・北の塔 (-82,74) の結晶から光が南へ。
    ///  ・鏡の台 4 つ：P0 (-82,66)・P1 (-90,66)・P2 (-90,56)・P3 (-74,66)。
    ///  ・封印の結晶 (-74.5,56)：西から東へ進む光（向き 1）で当たった時だけ解ける。後ろ（東）に障壁で囲った宝箱（気の灯片）。
    /// 【答え】P0 を西 → P1 を南 → P2 を東 → 結晶（P0 東 → P3 南 の近道は結晶に北から当たるので解けない）。
    /// 【始めの向き】P0 南（光は土手道の方へ素通り）・P1 北・P2 西・P3 西＝どれも外れ。
    /// </summary>
    internal static class LightPuzzleBuilder
    {
        const string RootName = "LightPuzzle_Bell";
        const float BeamHeight = 1.6f;

        static readonly Vector3 SourcePos = new Vector3(-82f, 0f, 74f);
        static readonly (Vector3 pos, int dir)[] Mirrors =
        {
            (new Vector3(-82f, 0f, 66f), 2),
            (new Vector3(-90f, 0f, 66f), 0),
            (new Vector3(-90f, 0f, 56f), 3),
            (new Vector3(-74f, 0f, 66f), 3),
        };
        static readonly Vector3 ReceiverPos = new Vector3(-74.5f, 0f, 56f);
        static readonly Vector3 VaultPos = new Vector3(-70.5f, 0f, 56f);

        /// <summary>謎解きを組む。謎解きと、封印の中の宝箱を返す。</summary>
        public static LightPuzzle Build(Terrain terrain, int envLayer, out TreasureChest chest)
        {
            chest = null;
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(31));
            var root = new GameObject(RootName).transform;
            bool kit = BossArenaBuilder.KitAvailable();

            // --- 光の源：石の塔＋光の溝＋光を放つ結晶 ---
            // 鐘楼：四隅の石柱＋屋根の石板、真ん中に吊られた金の鐘（鳴らぬ鐘）。光の源の結晶は鐘楼の正面（南）の足元。
            Vector3 towerBase = ctx.Ground(SourcePos + Vector3.forward * 2.6f);
            if (kit) BuildBellTower(ctx, root, towerBase);
            var source = new GameObject("Source").transform;
            source.SetParent(root, true);
            source.position = ctx.Ground(SourcePos) + Vector3.up * BeamHeight;
            var emitter = Crystal(root, "SourceCrystal", source.position, 0.6f);
            emitter.transform.rotation = Quaternion.Euler(45f, 0f, 45f);

            // --- 鏡の台 ---
            var mirrors = new List<MirrorPedestal>();
            for (int i = 0; i < Mirrors.Length; i++)
            {
                var (pos, dir) = Mirrors[i];
                mirrors.Add(BuildMirror(ctx, root, i, ctx.Ground(pos), dir, kit));
            }

            // --- 封印の結晶（石の台座の上）---
            Vector3 recvGround = ctx.Ground(ReceiverPos);
            if (kit) ctx.SpawnFit(BossArenaBuilder.PillarBlock, recvGround, new Vector3(1.2f, BeamHeight - 0.4f, 1.2f), root);
            var receiver = new GameObject("Receiver").transform;
            receiver.SetParent(root, true);
            receiver.position = recvGround + Vector3.up * BeamHeight;
            var recvCrystal = Crystal(root, "ReceiverCrystal", receiver.position, 0.7f);

            // --- 封印の中の宝箱（気の灯片）と、それを囲む障壁（解けると消える）---
            Vector3 vault = ctx.Ground(VaultPos);
            chest = TreasureBuilder.BuildChest(ctx, root, "ch2_bell_vault", TreasureKind.Spirit, vault, Vector3.left, TreasureBuilder.GoldMaterial(), envLayer);
            var seal = BuildSeal(root, vault);

            if (kit) Decorate(ctx, root);

            // --- 光の線 ---
            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(root, false);
            var beam = beamGo.AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.widthMultiplier = 0.22f;
            beam.numCapVertices = 2;
            beam.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/Lightning.mat");
            beam.startColor = beam.endColor = new Color(0.6f, 1.6f, 2.2f, 1f);
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var puzzle = root.gameObject.AddComponent<LightPuzzle>();
            puzzle.Configure("bell", source, 2, mirrors.ToArray(), receiver, 1, new[] { seal },
                             new[] { recvCrystal.GetComponent<Renderer>() }, beam, BeamHeight);
            EditorUtility.SetDirty(puzzle);

            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.gameObject != beamGo) t.gameObject.layer = envLayer;
            return puzzle;
        }

        const float TowerHalf = 2.1f, TowerHeight = 9f;

        /// <summary>鐘楼：土台・四隅の石柱（光の溝つき）・屋根の石板・吊られた金の鐘。</summary>
        static void BuildBellTower(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 basePos)
        {
            var tower = new GameObject("BellTower").transform;
            tower.SetParent(parent, true);
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, basePos, new Vector3(TowerHalf * 2f + 1.4f, 0.6f, TowerHalf * 2f + 1.4f), tower);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 c = basePos + new Vector3(x * TowerHalf, 0.6f, z * TowerHalf);
                    ctx.SpawnFit(BossArenaBuilder.PillarBlock, c, new Vector3(0.9f, TowerHeight, 0.9f), tower);
                    // 外を向いた面に縦の光の溝。
                    Vector3 outward = new Vector3(x, 0f, z).normalized;
                    BossArenaBuilder.AddGlowStrip(tower, c + Vector3.up * TowerHeight * 0.5f + outward * 0.47f, new Vector3(0.12f, TowerHeight * 0.7f, 0.12f));
                }
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, basePos + Vector3.up * (TowerHeight + 0.6f), new Vector3(TowerHalf * 2f + 1.6f, 1.1f, TowerHalf * 2f + 1.6f), tower);
            // 鐘：金の円柱（すそを広げた筒の代わりに、太い円柱＋細い頭）。
            var gold = TreasureBuilder.GoldMaterial();
            var bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bell.name = "Bell";
            Object.DestroyImmediate(bell.GetComponent<Collider>());
            bell.transform.SetParent(tower, true);
            bell.transform.position = basePos + Vector3.up * (TowerHeight - 1.6f);
            bell.transform.localScale = new Vector3(1.7f, 0.9f, 1.7f);
            bell.GetComponent<MeshRenderer>().sharedMaterial = gold;
            var crown = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            crown.name = "BellCrown";
            Object.DestroyImmediate(crown.GetComponent<Collider>());
            crown.transform.SetParent(tower, true);
            crown.transform.position = basePos + Vector3.up * (TowerHeight - 0.4f);
            crown.transform.localScale = new Vector3(0.9f, 0.45f, 0.9f);
            crown.GetComponent<MeshRenderer>().sharedMaterial = gold;
        }

        const string Plants = "Assets/ToonScapes/Spring Isles/Prefabs/Vegetation/Plants & Flowers/";
        static readonly Vector3 IslandCenter = new Vector3(-82f, 0f, 62f);

        /// <summary>
        /// 島の飾り：崩れた石材と、縁の茂み・草。謎解きの台・結晶・宝箱・光の通り道・南の土手道の入口は空ける。
        /// </summary>
        static void Decorate(BossArenaBuilder.Ctx ctx, Transform parent)
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(parent, true);
            var keep = new List<Vector3> { SourcePos, ReceiverPos, VaultPos };
            foreach (var m in Mirrors) keep.Add(m.pos);
            bool Blocked(Vector3 p)
            {
                foreach (var k in keep) if (Flat(p - k).magnitude < 3.5f) return true;
                // 光の通り道（答えの線：x=-82 の南北・z=66 の東西・x=-90 の南北・z=56 の東西）の近く。
                if (Mathf.Abs(p.x + 82f) < 1.6f && p.z > 63f) return true;
                if (Mathf.Abs(p.z - 66f) < 1.6f && p.x < -80f && p.x > -92f) return true;
                if (Mathf.Abs(p.x + 90f) < 1.6f && p.z > 54f && p.z < 68f) return true;
                if (Mathf.Abs(p.z - 56f) < 1.6f && p.x > -92f && p.x < -68f) return true;
                Vector3 d = p - IslandCenter;
                return d.z < -9f && Mathf.Abs(d.x) < 5f; // 南の土手道の入口
            }

            for (int i = 0; i < 40 && decor.childCount < 18; i++)
            {
                float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                float r = 6f + (float)ctx.Rng.NextDouble() * 8.5f;
                Vector3 p = IslandCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (Blocked(p)) continue;
                string path = BossArenaBuilder.Kit + "TSI_Stone_Block_0" + (1 + ctx.Rng.Next(9)) + (ctx.Rng.NextDouble() < 0.5 ? "A" : "B");
                float h = 0.5f + (float)ctx.Rng.NextDouble() * 1.2f;
                var go = ctx.SpawnByHeight(path, ctx.Ground(p), h, decor);
                if (go == null) continue;
                go.transform.rotation = Quaternion.Euler((float)ctx.Rng.NextDouble() * 20f - 10f, (float)ctx.Rng.NextDouble() * 360f, (float)ctx.Rng.NextDouble() * 20f - 10f);
                go.transform.position -= Vector3.up * h * 0.25f;
            }
            string[] greens = { "TSI_Bush_01A", "TSI_Bush_02A", "TSI_Plant_01A", "TSI_Plant_03A", "TSI_Grass_Patch_01A", "TSI_Grass_Patch_02A", "TSI_Flower_Patch_01A" };
            for (int i = 0; i < 60; i++)
            {
                float a = (float)ctx.Rng.NextDouble() * Mathf.PI * 2f;
                float r = 11.5f + (float)ctx.Rng.NextDouble() * 3.5f; // 島の縁（半径 16m）寄り
                Vector3 p = IslandCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (Blocked(p)) continue;
                string name = greens[ctx.Rng.Next(greens.Length)];
                float h = name.Contains("Bush") ? 0.9f + (float)ctx.Rng.NextDouble() * 0.7f : 0.35f + (float)ctx.Rng.NextDouble() * 0.4f;
                var go = ctx.SpawnByHeight(Plants + name, ctx.Ground(p), h, decor);
                if (go != null) go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static MirrorPedestal BuildMirror(BossArenaBuilder.Ctx ctx, Transform parent, int index, Vector3 ground, int dir, bool kit)
        {
            var go = new GameObject("Mirror_" + index);
            go.transform.SetParent(parent, true);
            go.transform.position = ground;
            if (kit) ctx.SpawnFit(BossArenaBuilder.PillarBlock, ground, new Vector3(1.3f, 1.1f, 1.3f), go.transform);
            var glows = new List<Renderer>();
            // 回る頭：光を送る向き（+Z）へ伸びた光の溝と、真ん中の結晶。
            var head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.position = ground + Vector3.up * BeamHeight;
            glows.Add(BossArenaBuilder.AddGlowStrip(head, head.position + Vector3.forward * 0.55f, new Vector3(0.14f, 0.14f, 1.1f)));
            glows.Add(BossArenaBuilder.AddGlowStrip(head, head.position + Vector3.up * -0.35f, new Vector3(0.9f, 0.08f, 0.9f)));
            glows.Add(Crystal(head, "Lens", head.position, 0.35f).GetComponent<Renderer>());
            var mirror = go.AddComponent<MirrorPedestal>();
            mirror.Configure(head, glows.ToArray(), dir);
            EditorUtility.SetDirty(mirror);
            return mirror;
        }

        /// <summary>光る結晶（立方体を 45° 傾けた物、AncientGlow）。</summary>
        static GameObject Crystal(Transform parent, string name, Vector3 pos, float size)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name;
            Object.DestroyImmediate(c.GetComponent<BoxCollider>());
            c.transform.SetParent(parent, true);
            c.transform.SetPositionAndRotation(pos, Quaternion.Euler(45f, 0f, 45f));
            c.transform.localScale = new Vector3(size, size * 1.4f, size);
            BossArenaBuilder.SetupGlowRenderer(c.GetComponent<MeshRenderer>(),
                BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f));
            return c;
        }

        /// <summary>宝箱を囲む障壁：エネルギー障壁の板 4 枚と、通れない箱の当たり判定。</summary>
        static GameObject BuildSeal(Transform parent, Vector3 center)
        {
            var seal = new GameObject("Seal");
            seal.transform.SetParent(parent, true);
            seal.transform.position = center;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/FogWall.mat");
            const float half = 1.6f, height = 2.6f;
            for (int k = 0; k < 4; k++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "SealWall_" + k;
                Object.DestroyImmediate(q.GetComponent<MeshCollider>());
                q.transform.SetParent(seal.transform, false);
                float a = k * 90f;
                Vector3 n = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                q.transform.localPosition = n * half + Vector3.up * height * 0.5f;
                q.transform.localRotation = Quaternion.LookRotation(-n); // Quad は -Z 側から見える面＝外へ向ける
                q.transform.localScale = new Vector3(half * 2f, height, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var box = seal.AddComponent<BoxCollider>();
            box.center = Vector3.up * height * 0.5f;
            box.size = new Vector3(half * 2f, height, half * 2f);
            return seal;
        }
    }
}

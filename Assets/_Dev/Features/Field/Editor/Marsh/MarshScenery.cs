using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」の場所ごとの作り込み（②）。シーンの <c>MarshScenery</c> を作り直す。
    /// 沼の組み立て（MarshBuilder）の中で呼ばれるほか、メニュー <c>Tinker/Chapter3/Build Marsh Scenery</c> で景色だけ作り直せる。
    ///
    /// 【方針】見た目は「不気味で重い」（ダクソの病み村・エルデンの腐れ湖）。どこにいても霧の上に何かの影が見える＝迷わない。
    ///   ・高さの層：沼面（葦・睡蓮・切り株）／人の背丈（枯れ木・根・墓石・板の道）／霧の上（大樹の梢・灯台・水道橋・炉の煙突）。
    ///   ・霧の上に出る目印 4 つで方角が分かる：西＝白骨の森の大樹、北東＝見捨てられた灯台、北東→北＝崩れた水道橋の線、
    ///     北＝霧の炉の煙突（頂が赤く光る＝目指す所）。
    ///   ・場所ごとに形を変える：渡し場＝桟橋と朽ちた舟／参道＝両脇の葦の壁／腐れ沼＝睡蓮と水に立つ枯れ木／
    ///     白骨の森＝白い枯れ木の林・巨獣の肋骨・張り出す根／墓所＝傾いた墓石と崩れた霊廟／水車場＝石の小屋と止まった水車／
    ///     灯台＝丘の上の高い塔（灯は消えている＝③で灯す）／祭殿＝赤く光る煙突と柱の輪。
    /// 【素材】形はコード（MarshMeshFactory＋シェーダー Tinker/MarshProp）、石材・岩は ToonScapes（git 対象外）。
    /// 【空ける所】灯火台・始まり・道の上・浮島の中央（③で拠点）・祭殿の中央（④でボス）。種固定＝毎回同じ配置。
    /// </summary>
    internal static class MarshScenery
    {
        const string RootName = "MarshScenery";
        const string Kit = BossArenaBuilder.Kit;
        const string Rocks = "Assets/ToonScapes/Spring Isles/Prefabs/Rocks/";
        const string Wood = "Assets/ToonScapes/Spring Isles/Prefabs/Props/Wood Props/";
        const string Wall = Kit + "TSI_Stone_Wall_Straight_01A";
        const string Pillar = BossArenaBuilder.PillarBlock;
        const string PropMatPath = "Assets/_Dev/ShaderLab/Materials/MarshProp.mat";
        const string PlantMatPath = "Assets/_Dev/ShaderLab/Materials/MarshPlant.mat";

        // 霧の炉の煙突・灯台の位置（③④で灯・ボス部屋が参照する）。
        public static readonly Vector3 LighthouseTower = MarshLayout.LighthouseCenter + new Vector3(4f, 0f, 5f);
        public static readonly Vector3 FurnaceChimney = MarshLayout.FurnaceCenter + new Vector3(0f, 0f, 19f);

        static Dictionary<string, Mesh> _meshes;
        static Material _prop, _plant;
        static BossArenaBuilder.Ctx _ctx;
        static int _count;
        static System.Random _wallRng;

        [MenuItem("Tinker/Chapter3/Build Marsh Scenery")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MarshBuilder.ScenePath) { Debug.LogWarning("[MarshScenery] 沼のシーン（Chapter3_Marsh）を開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>景色を置く（シーンの MarshScenery を作り直す）。</summary>
        public static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) { Debug.LogWarning("[MarshScenery] 地形がありません。"); return; }
            bool kit = BossArenaBuilder.KitAvailable();
            if (!kit) Debug.LogWarning("[MarshScenery] ToonScapes の素材が無いので、石材・岩は置きません（THIRDPARTY_ASSETS.md 参照）。");

            _meshes = MarshMeshFactory.BuildAll();
            _prop = Materials(PropMatPath, false);
            _plant = Materials(PlantMatPath, true);
            _ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(3303));
            _count = 0;
            Occupied.Clear();
            _wallRng = new System.Random(77);
            var root = new GameObject(RootName).transform;

            Ferry(Group(root, "Ferry"), kit);
            ReedPath(Group(root, "ReedPath"));
            RotMarsh(Group(root, "RotMarsh"), kit);
            BoneForest(Group(root, "BoneForest"));
            Crypt(Group(root, "Crypt"), kit);
            Mill(Group(root, "Mill"), kit);
            if (kit) Lighthouse(Group(root, "Lighthouse"));
            if (kit) Aqueduct(Group(root, "Aqueduct"));
            if (kit) Furnace(Group(root, "Furnace"));
            Wilds(Group(root, "Wilds"));

            // 石の建物（灯台・水道橋・小屋・霊廟・煙突）だけ Environment レイヤー（ロックオンのカメラがめり込まない）。
            // 葦・睡蓮はカメラを押さないよう Default のまま（当たり判定も無い）。
            if (envLayer >= 0)
                foreach (var g in new[] { "Lighthouse", "Aqueduct", "Furnace", "Mill", "Crypt" })
                {
                    var t = root.Find(g);
                    if (t == null) continue;
                    foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = envLayer;
                }
            Debug.Log($"[MarshScenery] 霧の湿地の景色を置きました（物 {_count}・描画部品 {root.GetComponentsInChildren<Renderer>(true).Length}）。");
        }

        static Material Materials(string path, bool twoSided)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Tinker/MarshProp"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("Tinker/MarshProp");
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            m.SetFloat("_WindStrength", twoSided ? 0.22f : 0f);
            // 葦の細い葉は縁の光が葉全体に乗って白く浮いたので、植物は縁の光を弱く。
            m.SetColor("_RimColor", twoSided ? new Color(0.05f, 0.06f, 0.05f) : new Color(0.20f, 0.24f, 0.24f));
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>炉の中の赤い光（MarshProp に発光を足した複製）。</summary>
        static Material EmberMaterial()
        {
            const string path = "Assets/_Dev/ShaderLab/Materials/MarshEmber.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Tinker/MarshProp"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_Color", Color.black);
            m.SetColor("_EmissionColor", new Color(4.2f, 0.55f, 0.25f));
            m.SetColor("_RimColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // ---------------------------------------------------------------- 空ける所

        static readonly (Vector3 c, float r)[] KeepOut =
        {
            (MarshLayout.PlayerStart, 4f), (MarshLayout.FirstBonfire, 4.5f),
            (MarshLayout.IslandWest, 9.5f), (MarshLayout.IslandEast, 9.5f), (MarshLayout.IslandNorth, 9.5f), // 霧の拠点（石柱の輪 7m＋台座）
            (MarshLayout.ForestCenter, 7f),                                                               // ③で拠点・灯籠
            (new Vector3(2f, 0f, -12f), 8f),                                                              // 武将の降りる所
            (MarshLayout.FurnaceCenter, 19f),                                                             // ④でボス
            (MarshLayout.CryptCenter, 4f), (MarshLayout.MillCenter, 5f), (MarshLayout.LighthouseCenter, 4f), // ③で灯籠
        };

        static readonly List<(Vector3 c, float r)> Occupied = new();

        static bool Blocked(Vector3 p, float margin)
        {
            foreach (var (c, r) in KeepOut) if (Flat(p - c).magnitude < r + margin) return true;
            foreach (var (c, r) in Occupied) if (Flat(p - c).magnitude < r + margin) return true;
            if (LanternBuilder.IsReserved(p, margin)) return true; // 灯籠・灯の足場の線・沈んだ祠の小島・赤い霧の壁
            if (MarshExtrasBuilder.IsReserved(p, margin)) return true; // ⑤の灯火台・近道の扉・宝箱
            foreach (var path in MarshLayout.Paths)
                if (DistanceToPath(p, path) < path.HalfWidth + 0.6f + margin) return true;
            return false;
        }

        static float DistanceToPath(Vector3 p, TerrainNetwork.Path path)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < path.Points.Length; i++)
            {
                Vector2 a = XZ(path.Points[i]), b = XZ(path.Points[i + 1]), q = XZ(p);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, (q - (a + ab * t)).magnitude);
            }
            return best;
        }

        /// <summary>場所の高さ（地形）。水面は 0。</summary>
        static float H(Vector3 p) => _ctx.Ground(p).y;

        // ---------------------------------------------------------------- 置く道具

        static GameObject Put(string mesh, Transform parent, Vector3 pos, float yaw, float scale, bool plant = false, float tilt = 0f)
        {
            if (!_meshes.TryGetValue(mesh, out var m)) { Debug.LogWarning("[MarshScenery] 形がありません: " + mesh); return null; }
            var go = new GameObject(mesh);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f));
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = plant ? _plant : _prop;
            if (plant) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 葦・睡蓮の影は細かすぎてちらつく
            _count++;
            return go;
        }

        /// <summary>枯れ木を置き、幹に当たり判定（カプセル）を付ける（すり抜けない）。</summary>
        static GameObject Tree(Transform parent, Vector3 p, float scale, System.Random rng, bool snag = false)
        {
            string name = snag ? "Marsh_Snag_" + rng.Next(3) : "Marsh_DeadTree_" + rng.Next(6);
            var go = Put(name, parent, p + Vector3.down * 0.3f, (float)rng.NextDouble() * 360f, scale, tilt: Rand(rng, -6f, 6f));
            if (go == null) return null;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.35f;
            col.height = 4f;
            col.center = new Vector3(0f, 2f, 0f);
            return go;
        }

        static void Reed(Transform parent, Vector3 p, System.Random rng, float scale = 1f)
            => Put("Marsh_Reeds_" + rng.Next(3), parent, p, (float)rng.NextDouble() * 360f, scale * Rand(rng, 0.8f, 1.25f), plant: true);

        static void Lily(Transform parent, Vector3 p, System.Random rng)
            => Put("Marsh_Lilies_" + rng.Next(2), parent, new Vector3(p.x, MarshLayout.WaterLevel + 0.02f, p.z), (float)rng.NextDouble() * 360f, Rand(rng, 0.8f, 1.4f), plant: true);

        /// <summary>中心 c・半径 r の中にランダムな点を count 個試す（ok が true の所だけ act）。</summary>
        static void Scatter(System.Random rng, Vector3 c, float rMin, float rMax, int tries, int want, float margin, System.Func<Vector3, bool> ok, System.Action<Vector3> act)
        {
            int placed = 0;
            for (int i = 0; i < tries && placed < want; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(rMin, rMax, Mathf.Sqrt((float)rng.NextDouble()));
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (Blocked(p, margin)) continue;
                p = _ctx.Ground(p);
                if (ok != null && !ok(p)) continue;
                act(p);
                placed++;
            }
        }

        static GameObject Stone(string prefab, Transform parent, Vector3 p, Vector3 size, float yaw, float tiltX = 0f, float tiltZ = 0f)
        {
            var go = _ctx.SpawnFit(prefab, p, size, parent);
            if (go == null) return null;
            go.transform.RotateAround(p, Vector3.up, yaw);
            if (tiltX != 0f || tiltZ != 0f) go.transform.RotateAround(p, Quaternion.Euler(0f, yaw, 0f) * Vector3.right, tiltX);
            if (tiltZ != 0f) go.transform.RotateAround(p, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, tiltZ);
            _count++;
            return go;
        }

        static GameObject Rock(Transform parent, Vector3 p, float height, System.Random rng, bool large = false)
        {
            string name = large
                ? $"TSI_Rock_Large_0{1 + rng.Next(5)}{(char)('A' + rng.Next(3))}"
                : $"TSI_Rock_Medium_0{1 + rng.Next(3)}{(char)('A' + rng.Next(3))}";
            var go = _ctx.SpawnByHeight(Rocks + name, p + Vector3.down * height * 0.25f, height, parent);
            if (go != null) { go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f); _count++; }
            return go;
        }

        static void PointLight(Transform parent, Vector3 pos, Color color, float range, float intensity)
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

        /// <summary>光る結晶（遺跡の光の材質を借りる）。color は HDR。</summary>
        static Renderer Crystal(Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "GlowCrystal";
            Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(45f, 0f, 45f));
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            BossArenaBuilder.SetupGlowRenderer(r, BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f));
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Color", color);
            r.SetPropertyBlock(mpb);
            return r;
        }

        // ---------------------------------------------------------------- 沈黙の渡し場（南・到着）

        /// <summary>
        /// 渡し場：南の深みへ突き出た古い桟橋（板の道 4 区画＋先端の杭）、桟橋の脇に半分沈んだ渡し舟、
        /// 岸の崩れた石垣、縁の葦と枯れ木。ここから北を見ると葦の参道が霧の中へ消えていく。
        /// </summary>
        static void Ferry(Transform parent, bool kit)
        {
            var rng = new System.Random(11);
            Vector3 c = MarshLayout.FerryCenter;
            // 桟橋：南の岸（z = -164）から南へ。床の上面は渡し場の床（1.2m）にそろえる＝歩いて先端まで出られる。
            float deck = 1.25f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(c.x - 2f, deck, c.z - 15f - i * 4f);
                var seg = Put("Marsh_Boardwalk_" + (i == 3 ? 2 : i % 2), parent, p, 0f, 1f);
                if (seg != null && i < 3)
                {
                    var box = seg.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, -0.05f, 0f);
                    box.size = new Vector3(2.6f, 0.12f, 4f);
                }
            }
            Occupied.Add((new Vector3(c.x - 2f, 0f, c.z - 21f), 3f));
            // 先端の係留の杭と、桟橋の脇に半分沈んだ渡し舟。
            for (int i = 0; i < 3; i++) Put("Marsh_Snag_" + (i % 3), parent, new Vector3(c.x - 4.5f + i * 2.5f, H(new Vector3(c.x, 0, c.z - 32f)), c.z - 32f), i * 70f, 0.35f);
            var boat = Put("Marsh_BoatWreck", parent, new Vector3(c.x + 3.2f, -0.55f, c.z - 24f), 18f, 1f);
            if (boat != null) boat.transform.rotation = Quaternion.Euler(-6f, 18f, 14f);
            Occupied.Add((new Vector3(c.x + 3.2f, 0f, c.z - 24f), 4f));
            // 二艘目は遠くで舳先だけ水から突き出る。
            var boat2 = Put("Marsh_BoatWreck", parent, new Vector3(c.x - 16f, -1.2f, c.z - 26f), -40f, 0.9f);
            if (boat2 != null) boat2.transform.rotation = Quaternion.Euler(-24f, -40f, -8f);

            // 岸の崩れた石垣（渡し場の縁の南半分を囲む低い壁の名残）。
            if (kit)
                for (int i = 0; i < 9; i++)
                {
                    float deg = 200f + i * 18f + Rand(rng, -4f, 4f);
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, 263f)) < 12f) continue; // 桟橋の付け根は空ける
                    float a = deg * Mathf.Deg2Rad;
                    Vector3 p = _ctx.Ground(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 14.5f);
                    if (Blocked(p, 0.5f)) continue;
                    WallSeg(parent, p, YawAlong(Vector3.Cross(Vector3.up, Flat(p - c))), 3.4f, Rand(rng, 0.6f, 1.4f), "Marsh_Wall_Low");
                }
            // 縁の葦と枯れ木。
            Scatter(rng, c, 12f, 24f, 200, 40, 1f, p => p.y < 1.0f && p.y > -1.2f, p => Reed(parent, p, rng));
            Scatter(rng, c, 10f, 26f, 120, 7, 2f, p => p.y < 1.4f, p => Tree(parent, p, Rand(rng, 0.8f, 1.1f), rng));
            Scatter(rng, c, 4f, 14f, 60, 3, 2f, p => p.y > 0.8f, p => Put("Marsh_Stump_" + rng.Next(2), parent, p, rng.Next(360), 1f));
        }

        // ---------------------------------------------------------------- 葦原の参道

        /// <summary>参道の両脇を葦の壁で埋め（背丈より高い）、所々に傾いた枯れ杭と、水に沈んだ古い板の道の名残。</summary>
        static void ReedPath(Transform parent)
        {
            var rng = new System.Random(12);
            var path = MarshLayout.Paths[0];
            for (int i = 0; i + 1 < path.Points.Length; i++)
            {
                Vector3 a = path.Points[i], b = path.Points[i + 1];
                Vector3 dir = Flat(b - a).normalized, side = Vector3.Cross(Vector3.up, dir);
                float len = Flat(b - a).magnitude;
                for (float d = 0f; d < len; d += 0.7f)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        // 道のすぐ脇（1〜3m）は必ず、その外（3〜7m）にもう一列＝道の両側が葦の壁になる。
                        float off = path.HalfWidth + 1.0f + (rng.NextDouble() < 0.6 ? Rand(rng, 0f, 2f) : Rand(rng, 2f, 6f));
                        Vector3 p = Flat(a) + dir * (d + Rand(rng, -0.5f, 0.5f)) + side * s * off;
                        if (Blocked(p, 0.2f)) continue;
                        p = _ctx.Ground(p);
                        if (p.y > 0.9f || p.y < -1.8f) continue;
                        Reed(parent, p, rng, Rand(rng, 1.1f, 1.45f)); // 参道の葦は高い（背丈より上）
                        if (rng.NextDouble() < 0.08) Put("Marsh_Snag_" + rng.Next(3), parent, p + side * s * 1.5f, rng.Next(360), Rand(rng, 0.3f, 0.6f), tilt: Rand(rng, -18f, 18f));
                    }
                // 道の脇の水に沈んだ古い板の道（1 区間に 1 つ、傾いて半分沈む）。
                Vector3 q = _ctx.Ground(Flat(a) + dir * len * 0.5f + side * (path.HalfWidth + 6f) * (i % 2 == 0 ? 1 : -1));
                var bw = Put("Marsh_Boardwalk_2", parent, new Vector3(q.x, -0.15f, q.z), Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 8f, 1f);
                if (bw != null) bw.transform.rotation *= Quaternion.Euler(0f, 0f, 7f);
            }
        }

        // ---------------------------------------------------------------- 腐れ沼

        /// <summary>
        /// 腐れ沼：浅い水に睡蓮のかたまり、葦の島、水に立つ枯れ木と折れた幹、切り株。浮島には崩れた石の土台（③で拠点の楔を置く）。
        /// 深い穴（入ると戻される）の周りには何も置かない＝水面の暗さだけで分かる。
        /// </summary>
        static void RotMarsh(Transform parent, bool kit)
        {
            var rng = new System.Random(13);
            Vector3 c = MarshLayout.MarshCenter;
            float R = MarshLayout.MarshRadius;
            bool Shallow(Vector3 p) => p.y < -0.1f && p.y > -0.9f;
            Scatter(rng, c, 0f, R, 600, 90, 1.5f, Shallow, p => Lily(parent, p, rng));
            Scatter(rng, c, 0f, R + 4f, 600, 110, 0.8f, p => p.y < 0.6f && p.y > -0.9f, p =>
            {
                // 葦は 3〜6 株のかたまりで（一面に均すと草原に見える）。
                int n = 3 + rng.Next(4);
                for (int i = 0; i < n; i++) Reed(parent, _ctx.Ground(p + new Vector3(Rand(rng, -1.6f, 1.6f), 0f, Rand(rng, -1.6f, 1.6f))), rng);
            });
            Scatter(rng, c, 6f, R, 400, 26, 3f, p => p.y < 0.4f && p.y > -1f, p => Tree(parent, p, Rand(rng, 0.75f, 1.15f), rng));
            Scatter(rng, c, 6f, R, 400, 22, 2f, p => p.y < 0.2f && p.y > -1f, p => Tree(parent, p, Rand(rng, 0.7f, 1.2f), rng, snag: true));
            Scatter(rng, c, 6f, R, 300, 14, 1.5f, Shallow, p => Put("Marsh_Stump_" + rng.Next(2), parent, p, rng.Next(360), Rand(rng, 0.8f, 1.2f)));

            // 浮島：崩れた石の土台（低い壁の四角が半分残る）と、島ごとに 1 本の大きめの枯れ木。
            foreach (var island in new[] { MarshLayout.IslandWest, MarshLayout.IslandEast, MarshLayout.IslandNorth })
            {
                Vector3 g = _ctx.Ground(island);
                if (kit)
                    for (int s = 0; s < 4; s++)
                    {
                        if (rng.NextDouble() < 0.35) continue;
                        float yaw = s * 90f + 45f;
                        Vector3 p = _ctx.Ground(island + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 10.2f); // 拠点の石柱の輪（7m）の外
                        WallSeg(parent, p, YawAlong(Vector3.Cross(Vector3.up, Flat(p - island))), Rand(rng, 4f, 7f), Rand(rng, 0.6f, 1.4f), "Marsh_Wall_Low");
                    }
                Vector3 tp = _ctx.Ground(island + Quaternion.Euler(0f, rng.Next(360), 0f) * Vector3.forward * 7f);
                if (!Blocked(tp, 0.5f)) Tree(parent, tp, 1.35f, rng);
                for (int i = 0; i < 10; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    Vector3 p = island + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rand(rng, 9f, 12f);
                    if (!Blocked(p, 0.2f)) Reed(parent, _ctx.Ground(p), rng);
                }
                _ = g;
            }
        }

        // ---------------------------------------------------------------- 白骨の森（西）

        /// <summary>
        /// 白骨の森：白い枯れ木の林（床の上も周りの水にも）、霧の上に梢が出る大樹 2 本（森の目印）、
        /// 巨獣の肋骨（くぐれる）、沼から突き出ては潜る太い根。森の中央は③の拠点のために空ける。
        /// </summary>
        static void BoneForest(Transform parent)
        {
            var rng = new System.Random(14);
            Vector3 c = MarshLayout.ForestCenter;
            // 目印の大樹（北西の奥と南の縁）。霧の上へ梢が出る高さ 22m×1.1。
            var g1 = Put("Marsh_GiantTree_0", parent, _ctx.Ground(c + new Vector3(-18f, 0f, 16f)) + Vector3.down * 0.5f, 30f, 1.15f);
            var g2 = Put("Marsh_GiantTree_1", parent, _ctx.Ground(c + new Vector3(14f, 0f, -22f)) + Vector3.down * 0.5f, 200f, 0.95f);
            foreach (var g in new[] { g1, g2 })
            {
                if (g == null) continue;
                var col = g.AddComponent<CapsuleCollider>();
                col.radius = 1.3f; col.height = 10f; col.center = new Vector3(0f, 5f, 0f);
                Occupied.Add((g.transform.position, 6.5f));
            }
            // 巨獣の肋骨：森の東寄り、道から外れた所に斜めに横たわる。
            Vector3 rib = _ctx.Ground(c + new Vector3(10f, 0f, 10f));
            var ribs = Put("Marsh_Ribcage", parent, rib + Vector3.down * 0.4f, -35f, 1f);
            if (ribs != null)
            {
                // 背骨にだけ当たり判定（肋骨の間はくぐれる）。
                var col = ribs.AddComponent<CapsuleCollider>();
                col.direction = 2; col.radius = 0.6f; col.height = 16f; col.center = new Vector3(0f, 4.6f, 0f);
                Occupied.Add((rib, 7f));
            }
            // 林：床の上（中央 7m は空ける）と、森の周りの水の中。
            Scatter(rng, c, 7f, 36f, 900, 85, 1.8f, p => p.y > -1.2f, p => Tree(parent, p, Rand(rng, 0.8f, 1.35f), rng, snag: rng.NextDouble() < 0.18));
            Scatter(rng, c, 8f, 34f, 500, 26, 1f, null, p => Put("Marsh_Root_" + rng.Next(3), parent, p, rng.Next(360), Rand(rng, 0.9f, 1.4f)));
            Scatter(rng, c, 8f, 34f, 300, 12, 1f, null, p => Put("Marsh_Stump_" + rng.Next(2), parent, p, rng.Next(360), Rand(rng, 0.9f, 1.3f)));
            Scatter(rng, c, 26f, 42f, 400, 40, 0.6f, p => p.y < 0.4f && p.y > -1.4f, p => Reed(parent, p, rng));
            // 墓所への道の両脇も白い木で挟む（寄り道の奥に何かある予感）。
            var crypt = MarshLayout.Paths[5];
            for (int i = 0; i + 1 < crypt.Points.Length; i++)
            {
                Vector3 a = crypt.Points[i], b = crypt.Points[i + 1];
                Vector3 dir = Flat(b - a).normalized, side = Vector3.Cross(Vector3.up, dir);
                for (float d = 4f; d < Flat(b - a).magnitude; d += 6f)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 p = Flat(a) + dir * d + side * s * (crypt.HalfWidth + Rand(rng, 2f, 5f));
                        if (!Blocked(p, 1f)) Tree(parent, _ctx.Ground(p), Rand(rng, 0.7f, 1.1f), rng);
                    }
            }
        }

        // ---------------------------------------------------------------- 沼底の墓所（北西の寄り道）

        /// <summary>墓所：傾いて沈みかけた墓石の列、奥に崩れた霊廟（四角い石の部屋・北の壁は崩れて低い・入口は南）、枯れ木。</summary>
        static void Crypt(Transform parent, bool kit)
        {
            var rng = new System.Random(15);
            Vector3 c = MarshLayout.CryptCenter;
            if (kit)
            {
                // 霊廟（中心の北 6m・6×6m・高さ 3.5m）。
                Vector3 m = _ctx.Ground(c + new Vector3(0f, 0f, 6.5f));
                Occupied.Add((m, 5f));
                WallRun(parent, m + new Vector3(-3f, 0f, 3f), m + new Vector3(3f, 0f, 3f), 1.8f, "Marsh_Wall_Broken");   // 北（崩れて低い）
                WallRun(parent, m + new Vector3(-3f, 0f, -3f), m + new Vector3(-3f, 0f, 3f), 3.6f, "Marsh_Wall_Full");   // 西
                WallRun(parent, m + new Vector3(3f, 0f, 3f), m + new Vector3(3f, 0f, -3f), 3.2f, "Marsh_Wall_Broken");   // 東
                WallRun(parent, m + new Vector3(-3f, 0f, -3f), m + new Vector3(-1.1f, 0f, -3f), 3.6f, "Marsh_Wall_Full"); // 南（入口の両脇）
                WallRun(parent, m + new Vector3(1.1f, 0f, -3f), m + new Vector3(3f, 0f, -3f), 3.6f, "Marsh_Wall_Full");
                Stone(Pillar, parent, _ctx.Ground(m + new Vector3(-1.1f, 0f, -3.6f)), new Vector3(0.7f, 4.4f, 0.7f), 0f);
                Stone(Pillar, parent, _ctx.Ground(m + new Vector3(1.1f, 0f, -3.6f)), new Vector3(0.7f, 2.2f, 0.7f), 0f);       // 折れた柱
                var lintel = Stone(Wall, parent, m + new Vector3(0f, 3.6f, -3f), new Vector3(3.4f, 0.6f, 0.9f), 0f, 0f, -9f);  // 落ちかけた梁
                _ = lintel;
                // 墓石：南向きの列、傾き・沈み方をばらばらに。
                for (int row = 0; row < 4; row++)
                    for (int col = -3; col <= 3; col++)
                    {
                        if (rng.NextDouble() < 0.25) continue;
                        Vector3 p = c + new Vector3(col * 2.2f + Rand(rng, -0.4f, 0.4f), 0f, -2f - row * 2.6f + Rand(rng, -0.3f, 0.3f));
                        if (Blocked(p, 0.3f)) continue;
                        p = _ctx.Ground(p) + Vector3.down * Rand(rng, 0.1f, 0.5f);
                        var stone = Stone(Kit + "TSI_Stone_Block_0" + (1 + rng.Next(2)) + "A", parent, p,
                            new Vector3(Rand(rng, 0.6f, 0.9f), Rand(rng, 1.0f, 1.7f), 0.25f), Rand(rng, -8f, 8f), Rand(rng, -14f, 14f), Rand(rng, -10f, 10f));
                        _ = stone;
                    }
            }
            Scatter(rng, c, 6f, 18f, 200, 10, 1.5f, null, p => Tree(parent, p, Rand(rng, 0.8f, 1.2f), rng));
            Scatter(rng, c, 10f, 20f, 200, 26, 0.5f, p => p.y < 0.5f && p.y > -1.2f, p => Reed(parent, p, rng));
            Scatter(rng, c, 6f, 16f, 120, 6, 1f, null, p => Put("Marsh_Root_" + rng.Next(3), parent, p, rng.Next(360), 1f));
        }

        // ---------------------------------------------------------------- 止水の水車場（東）

        /// <summary>
        /// 水車場：東の岸に石の小屋（屋根は落ちた）、小屋の東の水面に止まった大きな水車（半分水に沈む）、
        /// 北から水車へ水を運んでいた木の樋（脚の上・途中で途切れる）、木箱・荷車。
        /// </summary>
        static void Mill(Transform parent, bool kit)
        {
            var rng = new System.Random(16);
            Vector3 c = MarshLayout.MillCenter;
            // 小屋は東の岸に掛ける（9×7m・西が入口）＝東の壁のすぐ外が水の中で、そこに水車が半分沈む。
            Vector3 house = _ctx.Ground(c + new Vector3(18f, 0f, -2f));
            Occupied.Add((house, 7f));
            Vector3 H0 = house;
            WallRun(parent, H0 + new Vector3(-4.5f, 0f, 3.5f), H0 + new Vector3(4.5f, 0f, 3.5f), 4.4f, "Marsh_Wall_Broken");   // 北（崩れ）
            WallRun(parent, H0 + new Vector3(4.5f, 0f, 3.5f), H0 + new Vector3(4.5f, 0f, -3.5f), 4.6f, "Marsh_Wall_Full");     // 東（水車の側）
            WallRun(parent, H0 + new Vector3(4.5f, 0f, -3.5f), H0 + new Vector3(-4.5f, 0f, -3.5f), 3.4f, "Marsh_Wall_Broken"); // 南（崩れ）
            WallRun(parent, H0 + new Vector3(-4.5f, 0f, -3.5f), H0 + new Vector3(-4.5f, 0f, -1f), 4.2f, "Marsh_Wall_Full");    // 西（入口の両脇）
            WallRun(parent, H0 + new Vector3(-4.5f, 0f, 1f), H0 + new Vector3(-4.5f, 0f, 3.5f), 4.2f, "Marsh_Wall_Full");
            // 落ちた屋根：棟木 1 本と垂木（板）が内側へ傾いて崩れている。
            var ridge = Put("Marsh_Boardwalk_2", parent, H0 + new Vector3(0f, 2.6f, 0f), 90f, 1.6f);
            if (ridge != null) ridge.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 24f);
            // 水車：東の壁の外の水の中（軸は東西＝メッシュの X、小屋の壁へ向かう）。止まっている＝止水。
            Vector3 wheel = new Vector3(house.x + 7.5f, 0.8f, house.z);
            var wg = Put("Marsh_WaterWheel", parent, wheel, 0f, 1f);
            if (wg != null) wg.transform.rotation = Quaternion.Euler(14f, 0f, 0f); // 軸まわりに少し回った位置で止まっている
            Occupied.Add((wheel, 5f));
            // 木の樋：北の丘から水車の頂へ。手前の板は落ちて垂れ下がる。
            Put("Marsh_Flume", parent, new Vector3(wheel.x, 5.1f, wheel.z + 4.3f), 0f, 1f);
            Occupied.Add((new Vector3(wheel.x, 0f, wheel.z + 11f), 2f));
            if (kit)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = _ctx.Ground(house + new Vector3(Rand(rng, -9f, -6f), 0f, Rand(rng, -6f, 6f)));
                    if (Blocked(p, 0.5f)) continue;
                    var crate = _ctx.SpawnByHeight(Wood + "TSI_Wood_Crate_0" + (1 + rng.Next(3)) + "A", p, Rand(rng, 0.7f, 1f), parent);
                    if (crate != null) crate.transform.rotation = Quaternion.Euler(Rand(rng, -6f, 6f), rng.Next(360), Rand(rng, -8f, 8f));
                }
                var cart = _ctx.SpawnByHeight(Wood + "TSI_Wood_Cart_01A", _ctx.Ground(c + new Vector3(-6f, 0f, 12f)), 1.6f, parent);
                if (cart != null) cart.transform.rotation = Quaternion.Euler(0f, 120f, 9f);
            }
            // 崩れた石垣の囲い（水車場の敷地の名残）。
            for (int i = 0; i < 5; i++)
            {
                float deg = 110f + i * 40f + Rand(rng, -8f, 8f);
                Vector3 p = _ctx.Ground(c + Quaternion.Euler(0f, -deg, 0f) * Vector3.right * 21f);
                if (Blocked(p, 1f)) continue;
                WallSeg(parent, p, YawAlong(Vector3.Cross(Vector3.up, Flat(p - c))), Rand(rng, 3f, 5f), Rand(rng, 0.8f, 1.6f), "Marsh_Wall_Low"); // 円の接線の向き
            }
            Scatter(rng, c, 6f, 28f, 300, 8, 2f, null, p => Tree(parent, p, Rand(rng, 0.8f, 1.1f), rng));
            Scatter(rng, c, 18f, 32f, 300, 40, 0.5f, p => p.y < 0.8f && p.y > -1.2f, p => Reed(parent, p, rng));
            Scatter(rng, c, 22f, 40f, 300, 18, 0.5f, p => p.y < -0.1f && p.y > -1.2f, p => Lily(parent, p, rng));
        }

        /// <summary>石垣の 1 区画を置く（中心の底 p・向き yaw・長さ・高さ）。高い壁には当たり判定。</summary>
        static GameObject WallSeg(Transform parent, Vector3 p, float yaw, float length, float height, string kind)
        {
            float meshH = kind == "Marsh_Wall_Low" ? 1.4f : 3.6f;
            var go = Put(kind, parent, p + Vector3.down * 0.15f, yaw, 1f);
            if (go == null) return null;
            go.transform.localScale = new Vector3(length / 4f, height / meshH, 1f);
            if (height > 1.2f)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, meshH * 0.45f, 0f);
                box.size = new Vector3(4f, meshH * 0.9f, 0.8f);
            }
            return go;
        }

        /// <summary>メッシュの X（長さの向き）を水平な向き d へ回す Y の角度。</summary>
        static float YawAlong(Vector3 d) => Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg; // Euler(0,yaw,0)×右 = (cos, 0, -sin)

        /// <summary>a→b に石垣を並べる（4m 前後の区画に分け、区画ごとに地面の高さへ）。</summary>
        static void WallRun(Transform parent, Vector3 a, Vector3 b, float height, string kind)
        {
            Vector3 d = Flat(b - a);
            float len = d.magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
            float yaw = YawAlong(d); // メッシュの長さは X 方向 → X を d に向ける
            for (int i = 0; i < n; i++)
            {
                Vector3 m = _ctx.Ground(Flat(a) + d * ((i + 0.5f) / n));
                // 区画ごとに高さを ±12% ばらつかせ、4 割は崩れた区画に替える（同じ高さの区画が並ぶとただの長方形に見えた）。
                string k = kind == "Marsh_Wall_Full" && _wallRng.NextDouble() < 0.4 ? "Marsh_Wall_Broken" : kind;
                WallSeg(parent, m, yaw, len / n + 0.1f, height * Rand(_wallRng, 0.88f, 1.12f), k);
            }
        }

        // ---------------------------------------------------------------- 見捨てられた灯台（北東の丘）

        /// <summary>
        /// 灯台：丘の上（床 16m）の円い石の塔、高さ 22m＝頂は 38m で霧の上に出る（どこからでも見える目印）。
        /// 灯は消えている（暗い結晶）＝③でここを灯すと北の霧が晴れる。塔の周りに崩れた石材と枯れ木。
        /// </summary>
        static void Lighthouse(Transform parent)
        {
            var rng = new System.Random(17);
            Vector3 c = _ctx.Ground(LighthouseTower);
            Occupied.Add((c, 6f));
            const int pieces = 12;
            const float radius = 3.2f;
            for (int tier = 0; tier < 2; tier++)
                for (int i = 0; i < pieces; i++)
                {
                    float deg = i * 360f / pieces;
                    if (tier == 0 && Mathf.Abs(Mathf.DeltaAngle(deg, 225f)) < 16f) continue; // 南西＝入口
                    float a = deg * Mathf.Deg2Rad;
                    float r = radius - tier * 0.35f;
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r + Vector3.up * tier * 11f;
                    float h = tier == 0 ? 11f : 11f - Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(deg, 60f)) / 50f) * 4f; // 上の段は北東が欠ける
                    Stone(Wall, parent, p, new Vector3(r * 0.56f, h, 0.7f), 90f - deg);
                }
            // 頂の灯室：4 本の柱と屋根の石板、中に消えた（暗い）結晶。
            Vector3 top = c + Vector3.up * 22f;
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                Stone(Pillar, parent, top + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.1f, new Vector3(0.5f, 3.2f, 0.5f), 0f);
            }
            Stone(Kit + "TSI_Stone_Floor_01A", parent, top, new Vector3(5.6f, 0.4f, 5.6f), 0f);
            Stone(Kit + "TSI_Stone_Floor_01A", parent, top + Vector3.up * 3.2f, new Vector3(5.2f, 0.5f, 5.2f), 15f, 0f, 6f);
            var lamp = Crystal(parent, top + Vector3.up * 1.6f, new Vector3(1.1f, 1.6f, 1.1f), new Color(0.25f, 0.18f, 0.12f));
            lamp.gameObject.name = "LighthouseLamp_Unlit";
            // 転がった石材と、丘の枯れ木。
            for (int i = 0; i < 8; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f);
                Vector3 p = _ctx.Ground(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rand(rng, 4.5f, 9f));
                if (Blocked(p, 0.4f)) continue;
                Stone(Kit + "TSI_Stone_Block_0" + (1 + rng.Next(9)) + "A", parent, p, Vector3.one * Rand(rng, 0.6f, 1.2f), rng.Next(360), Rand(rng, -15f, 15f));
            }
            Scatter(rng, MarshLayout.LighthouseCenter, 8f, 20f, 200, 7, 2f, null, p => Tree(parent, p, Rand(rng, 0.8f, 1.2f), rng));
            // 坂道の両脇の枯れ木（水車場から登る道）。
            var climb = MarshLayout.Paths[3];
            for (int i = 0; i + 1 < climb.Points.Length; i++)
            {
                Vector3 a = climb.Points[i], b = climb.Points[i + 1];
                Vector3 dir = Flat(b - a).normalized, side = Vector3.Cross(Vector3.up, dir);
                for (float d = 3f; d < Flat(b - a).magnitude; d += 9f)
                {
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    Vector3 p = Flat(a) + dir * d + side * s * (climb.HalfWidth + Rand(rng, 2.5f, 6f));
                    if (!Blocked(p, 1f)) Tree(parent, _ctx.Ground(p), Rand(rng, 0.8f, 1.2f), rng);
                }
            }
        }

        // ---------------------------------------------------------------- 崩れた水道橋（灯台→祭殿）

        /// <summary>
        /// 水道橋：灯台の丘から霧の炉の祭殿まで、道の北側に沿って石の脚と桁の列。桁の上面は高さ 18m でそろう＝
        /// 霧の上に一本の線として見え、灯台と炉をつなぐ（道しるべ）。2 か所で桁が落ち、1 本の脚は折れている。
        /// </summary>
        static void Aqueduct(Transform parent)
        {
            var path = MarshLayout.Paths[4];
            const float deckY = 18f, spacing = 8f;
            var pts = new List<Vector3>();
            // 道の折れ線に沿って、道の外（北東側）9m に脚を並べる。
            for (int i = 0; i + 1 < path.Points.Length; i++)
            {
                Vector3 a = path.Points[i], b = path.Points[i + 1];
                Vector3 dir = Flat(b - a).normalized, side = Vector3.Cross(dir, Vector3.up); // 進行方向の左＝北側
                float len = Flat(b - a).magnitude;
                for (float d = 0f; d < len; d += spacing) pts.Add(Flat(a) + dir * d + side * 9f);
            }
            pts.Add(Flat(path.Points[^1]) + Vector3.left * 2f + Vector3.forward * 6f);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 g = _ctx.Ground(pts[i]);
                bool broken = i == 5;
                float h = broken ? (deckY - g.y) * 0.45f : deckY - g.y;
                if (h < 1f) continue;
                Stone(Pillar, parent, g + Vector3.down * 0.5f, new Vector3(2.2f, h + 0.5f, 2.2f), 0f);
                Occupied.Add((g, 1.5f));
                if (i + 1 >= pts.Count || broken || i == 4 || i == 10) continue; // 落ちた桁
                Vector3 n = pts[i + 1];
                Vector3 mid = (Flat(pts[i]) + Flat(n)) * 0.5f;
                float span = Flat(n - pts[i]).magnitude;
                float yaw = Mathf.Atan2(n.x - pts[i].x, n.z - pts[i].z) * Mathf.Rad2Deg;
                // 桁は水路の箱（高さ 2.4m）＝細い梁だと遠目に柵に見えた。
                Stone(Wall, parent, new Vector3(mid.x, deckY - 1.2f, mid.z), new Vector3(2.6f, 2.4f, span + 0.4f), yaw);
            }
            // 落ちた桁は脚の根元の水に斜めに沈んでいる。
            foreach (int i in new[] { 4, 10 })
            {
                if (i + 1 >= pts.Count) continue;
                Vector3 mid = (pts[i] + pts[i + 1]) * 0.5f;
                Vector3 g = _ctx.Ground(mid);
                float yaw = Mathf.Atan2(pts[i + 1].x - pts[i].x, pts[i + 1].z - pts[i].z) * Mathf.Rad2Deg;
                Stone(Wall, parent, g + Vector3.down * 0.6f, new Vector3(2.6f, 2.4f, spacing * 0.9f), yaw, 28f, 8f);
            }
        }

        // ---------------------------------------------------------------- 霧の炉の祭殿（北）

        /// <summary>
        /// 祭殿：奥（北）に巨大な炉の煙突（4 段で細くなる石の塔・高さ 30m・頂が赤く光る＝霧の向こうに見える目的地）、
        /// 煙突の根元の赤い炉口、祭殿の縁に柱の輪（いくつか折れる）。中央は④のボス部屋のために空ける。
        /// </summary>
        static void Furnace(Transform parent)
        {
            var rng = new System.Random(18);
            Vector3 b = _ctx.Ground(FurnaceChimney);
            Occupied.Add((b, 6f));
            // 煙突：石を 1 個ずつ積んだ先細りの塔（高さ 30m）。南の面に縦の裂け目があり、中の赤い炉の光が漏れる。
            var chimney = Put("Marsh_Chimney", parent, b + Vector3.down * 0.5f, 0f, 1f);
            if (chimney != null)
            {
                var col = chimney.AddComponent<CapsuleCollider>();
                col.radius = 4f; col.height = 30f; col.center = new Vector3(0f, 15f, 0f);
            }
            var core = Put("Marsh_ChimneyCore", parent, b + Vector3.down * 0.5f, 0f, 1f);
            if (core != null)
            {
                var r = core.GetComponent<MeshRenderer>();
                r.sharedMaterial = EmberMaterial();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float y = b.y + 29.5f;
            // 頂の赤い光（霧の上に出る）と、根元の炉口（南を向く赤い口）の光。
            Crystal(parent, new Vector3(b.x, y + 1.4f, b.z), new Vector3(1.8f, 2.2f, 1.8f), new Color(4.5f, 0.6f, 0.35f));
            PointLight(parent, new Vector3(b.x, y + 2f, b.z), new Color(1f, 0.25f, 0.18f), 45f, 3.5f);
            PointLight(parent, new Vector3(b.x, b.y + 2f, b.z - 6f), new Color(1f, 0.3f, 0.2f), 16f, 2.2f);
            // 柱の輪（半径 23m、南＝入口は空ける）。
            for (int i = 0; i < 12; i++)
            {
                float deg = i * 30f;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 270f)) < 20f) continue; // 南の入口
                float a = deg * Mathf.Deg2Rad;
                Vector3 p = _ctx.Ground(MarshLayout.FurnaceCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 23f);
                if (Flat(p - b).magnitude < 6f) continue;
                if (Blocked(p, 0.8f)) continue; // 東の水道橋の道の入口・赤い霧の壁を塞がない
                float h = rng.NextDouble() < 0.35 ? Rand(rng, 1.5f, 3.5f) : Rand(rng, 6.5f, 8f);
                Stone(Pillar, parent, p + Vector3.down * 0.3f, new Vector3(1.1f, h, 1.1f), deg, 0f, Rand(rng, -4f, 4f));
            }
            // 赤く染まった枯れ木と、縁の葦（赤い霧の中の影）。
            Scatter(rng, MarshLayout.FurnaceCenter, 24f, 34f, 300, 10, 2f, null, p => Tree(parent, p, Rand(rng, 0.9f, 1.3f), rng));
            Scatter(rng, MarshLayout.FurnaceCenter, 26f, 40f, 300, 30, 0.5f, p => p.y < 0.8f && p.y > -1.4f, p => Reed(parent, p, rng));
        }

        // ---------------------------------------------------------------- 網の外（深い沼・端の丘）

        /// <summary>
        /// 網の外：深い沼に立ち枯れの木と折れた幹（霧の中の影）、端の丘の上に背の高い枯れ木の並び（霧の向こうの稜線）。
        /// 歩ける所の外なので当たり判定は付けない（付けても届かない）。
        /// </summary>
        static void Wilds(Transform parent)
        {
            var rng = new System.Random(19);
            int placed = 0;
            for (int i = 0; i < 1600 && placed < 140; i++)
            {
                Vector3 p = new Vector3(Rand(rng, -165f, 165f), 0f, Rand(rng, -165f, 165f));
                if (Blocked(p, 3f)) continue;
                if (InsideWalkable(p, 4f)) continue;
                p = _ctx.Ground(p);
                if (p.y > 1.5f) continue; // 丘は別に置く
                bool snag = rng.NextDouble() < 0.4;
                var go = Put(snag ? "Marsh_Snag_" + rng.Next(3) : "Marsh_DeadTree_" + rng.Next(6), parent, p + Vector3.down * 0.3f, rng.Next(360), Rand(rng, 0.8f, 1.4f), tilt: Rand(rng, -12f, 12f));
                if (go != null) placed++;
                if (rng.NextDouble() < 0.5) Reed(parent, _ctx.Ground(p + new Vector3(2f, 0f, 1f)), rng);
            }
            // 端の丘の稜線：中心から 158〜172m の輪に背の高い枯れ木。
            for (int i = 0; i < 70; i++)
            {
                float a = i / 70f * Mathf.PI * 2f + Rand(rng, -0.03f, 0.03f);
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Rand(rng, 156f, 172f);
                if (Mathf.Abs(p.x) > 178f || Mathf.Abs(p.z) > 178f) continue;
                Put("Marsh_DeadTree_" + rng.Next(6), parent, _ctx.Ground(p) + Vector3.down * 0.3f, rng.Next(360), Rand(rng, 1.4f, 2.1f), tilt: Rand(rng, -8f, 8f));
            }
        }

        /// <summary>エリアの円か道の上（margin の内）か。</summary>
        static bool InsideWalkable(Vector3 p, float margin)
        {
            foreach (var a in MarshLayout.Areas)
                if (Flat(p - a.Center).magnitude < a.Radius + margin) return true;
            if (Flat(p - MarshLayout.MarshCenter).magnitude < MarshLayout.MarshRadius + margin) return true;
            foreach (var path in MarshLayout.Paths)
                if (DistanceToPath(p, path) < path.HalfWidth + margin) return true;
            return false;
        }

        static float Rand(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
    }
}

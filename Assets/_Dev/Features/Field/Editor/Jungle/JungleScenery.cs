using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」の建物の外の景色（森・下草・夜の明かり）。シーンの <c>JungleScenery</c> を作り直す。
    /// 密林の組み立て（JungleBuilder）の中で、寺院の建物（TempleArchitecture）・機構の後に呼ぶ。メニュー <c>Tinker/Chapter4/Build Jungle Scenery</c>。
    ///
    /// 【2026-10-20 に作り直し】地形を「開けた密林の床＋濠」にしたので、崖の上の森・崖の蔓はやめ、
    ///   **密林の床いっぱいに木を茂らせ、道と建物と開けた場所だけを空ける**＝遺跡が密林に散らばって見える。
    ///   建物の中・上には置かない（当たり判定を Physics.CheckBox で調べる）。建物に付いた木・蔓・下草は TempleArchitecture.Dress。
    /// 【素材】形はコード（JungleMeshFactory＋シェーダー Tinker/MarshProp）。種固定＝毎回同じ配置。
    /// </summary>
    internal static class JungleScenery
    {
        const string RootName = "JungleScenery";
        const string PropMatPath = "Assets/_Dev/ShaderLab/Materials/MarshProp.mat";
        const string PlantMatPath = "Assets/_Dev/ShaderLab/Materials/MarshPlant.mat";

        static Dictionary<string, Mesh> _meshes;
        static Material _prop, _plant;
        static TerrainNetwork _net;
        static Terrain _terrain;
        static int _count;
        static readonly List<Vector3> _mechanisms = new(); // 寺院の機構・封石（周りに木を立てない）
        static int _envMask;

        [MenuItem("Tinker/Chapter4/Build Jungle Scenery")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != JungleBuilder.ScenePath) { Debug.LogWarning("[JungleScenery] 第 4 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) return;
            _terrain = terrain;
            _meshes = JungleMeshFactory.BuildAll();
            _prop = AssetDatabase.LoadAssetAtPath<Material>(PropMatPath);
            _plant = AssetDatabase.LoadAssetAtPath<Material>(PlantMatPath);
            if (_prop == null || _plant == null) { Debug.LogWarning("[JungleScenery] MarshProp / MarshPlant のマテリアルがありません（第 3 章を先に組み立てる）。"); return; }
            _net = JungleLayout.Network;
            _count = 0;
            _mechanisms.Clear();
            foreach (var m in Object.FindObjectsByType<TinkerTinker.Temple.TempleMechanism>(FindObjectsSortMode.None)) _mechanisms.Add(m.transform.position);
            _envMask = envLayer >= 0 ? 1 << envLayer : ~0;
            Physics.SyncTransforms();
            var root = new GameObject(RootName).transform;

            Forest(Group(root, "Forest"));
            Undergrowth(Group(root, "Undergrowth"));
            NightGlow(Group(root, "NightGlow"));
            Debug.Log($"[JungleScenery] 密林の景色を置きました（物 {_count}・描画部品 {root.GetComponentsInChildren<Renderer>(true).Length}）。");
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // ---------------------------------------------------------------- 空ける所

        /// <summary>開けておく所：灯火台・始まり・濠と参道・外回廊の内側（中庭は Dress）・涸れた水路・祭殿の岩山・低い所（濠の底）。</summary>
        static bool Blocked(Vector3 p, float margin)
        {
            foreach (var (_, pos) in JungleLayout.Bonfires) if (Flat(p - pos) < 6f + margin) return true;
            if (Flat(p - JungleLayout.PlayerStart) < 6f + margin) return true;
            if (Mathf.Abs(p.x) < 9f + margin && p.z > -26f - margin && p.z < 36f + margin) return true; // ナーガの参道・跳ね橋
            var ec = JungleLayout.EnclosureCenter;
            if (Mathf.Abs(p.x - ec.x) < JungleLayout.EnclosureHalfX + 6f + margin && Mathf.Abs(p.z - ec.z) < JungleLayout.EnclosureHalfZ + 6f + margin) return true;
            var sl = JungleLayout.SluiceCenter;
            if (Mathf.Abs(p.x - sl.x) < 11f + margin && p.z > -30f - margin && p.z < 22f) return true;
            if (Flat(p - JungleLayout.AltarCenter) < 30f + margin) return true; // ④のボス部屋
            if (JungleEncounterBuilder.IsReserved(p, margin)) return true;      // 拠点・武将の降りる所
            if (JungleExtrasBuilder.IsReserved(p, margin)) return true;         // 宝箱
            // 言伝・灯火台・機構の周り（点検で言伝・宝箱のすぐ脇に木が立っていた。景色は言伝より先に置くので、置き場所の表で避ける）。
            foreach (var h in JungleExtrasBuilder.Hints) if (new Vector2(p.x - h.X, p.z - h.Z).magnitude < 4f + margin) return true;
            foreach (var (_, bp) in JungleLayout.Bonfires) if (new Vector2(p.x - bp.x, p.z - bp.z).magnitude < 4f + margin) return true;
            foreach (var m in _mechanisms) if (new Vector2(p.x - m.x, p.z - m.z).magnitude < 4f + margin) return true;
            if (JungleLayout.InsideHall(p, margin + 3f)) return true;           // 大広間の中（屋根の下に木が生えないよう）
            return false;
        }

        /// <summary>建物（Environment レイヤーの当たり判定）に重なる・すぐ近いか。</summary>
        static bool HitsBuilding(Vector3 p, float radius, float height) =>
            Physics.CheckBox(p + Vector3.up * (height * 0.5f + 0.3f), new Vector3(radius, height * 0.5f, radius), Quaternion.identity, _envMask, QueryTriggerInteraction.Ignore);

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        static float H(Vector3 p) => _terrain.SampleHeight(p) + _terrain.GetPosition().y;
        static float Rand(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---------------------------------------------------------------- 置く道具

        static GameObject Put(string mesh, Transform parent, Vector3 pos, Quaternion rot, float scale, bool plant)
        {
            if (!_meshes.TryGetValue(mesh, out var m)) { Debug.LogWarning("[JungleScenery] 形がありません: " + mesh); return null; }
            var go = new GameObject(mesh);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = plant ? _plant : _prop;
            if (plant) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _count++;
            return go;
        }

        /// <summary>木（幹＋葉の 2 つの部品）。collide なら幹にカプセル（歩ける所の木だけ）。</summary>
        static void Tree(Transform parent, string kind, Vector3 p, float yaw, float scale, bool collide)
        {
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var wood = Put(kind + "_Wood", parent, p + Vector3.down * 0.3f, rot, scale, false);
            if (wood == null) return;
            var leaf = Put(kind + "_Leaf", wood.transform, wood.transform.position, rot, scale, true);
            if (leaf != null) { leaf.transform.localPosition = Vector3.zero; leaf.transform.localRotation = Quaternion.identity; leaf.transform.localScale = Vector3.one; }
            _count--; // 1 本として数える
            if (!collide) return;
            var col = wood.AddComponent<CapsuleCollider>();
            col.radius = 0.6f;
            col.height = 5f;
            col.center = new Vector3(0f, 2.5f, 0f);
        }

        // ---------------------------------------------------------------- 森

        /// <summary>
        /// 密林の床の森：7m おき（ずらし）に、道から 5m・建物から 3m 離して木を立てる。道に近い所（道から 12m 以内）は 5 割を空けて開けた感じを残す。
        /// 大木 40%・低い木 25%・椰子 12%・大きな茂み 23%。歩ける所の木だけ幹に当たり判定、外周の丘の木は無し。
        /// </summary>
        static void Forest(Transform parent)
        {
            var rng = new System.Random(11);
            const float step = 7f;
            for (float z = -214f; z <= 214f; z += step)
                for (float x = -214f; x <= 214f; x += step)
                {
                    Vector3 p = new Vector3(x + Rand(rng, -2.5f, 2.5f), 0f, z + Rand(rng, -2.5f, 2.5f));
                    double roll = rng.NextDouble();
                    if (Blocked(p, 0f) || _net.IsOnPath(p, 5f)) continue;
                    if (_net.IsOnPath(p, 12f) && roll < 0.5) continue;
                    p.y = H(p);
                    if (p.y < JungleLayout.WaterLevel + 1f) continue; // 濠・涸れた水路の底
                    if (HitsBuilding(p, 3f, 6f)) continue;
                    bool walkable = Flat(p) < JungleLayout.BoundaryRadius;
                    double k = rng.NextDouble();
                    float yaw = Rand(rng, 0f, 360f);
                    if (k < 0.40) Tree(parent, "Jungle_Tree_" + rng.Next(5), p, yaw, Rand(rng, 0.85f, 1.3f), walkable);
                    else if (k < 0.65) Tree(parent, "Jungle_SmallTree_" + rng.Next(3), p, yaw, Rand(rng, 0.9f, 1.3f), walkable);
                    else if (k < 0.77) Tree(parent, "Jungle_Palm_" + rng.Next(2), p, yaw, Rand(rng, 0.9f, 1.2f), walkable);
                    else Put("Jungle_Bush_" + rng.Next(3), parent, p, Quaternion.Euler(0f, yaw, 0f), Rand(rng, 1.6f, 2.6f), true);
                    DropIfInBuilding(parent);
                }
        }

        /// <summary>
        /// 今置いた小物（parent の最後の子）が建物にめり込んでいたら消す（2026-10-21 の点検：建物を大きくした後、木の枝が大伽藍の壁に、
        /// 大きな葉・茂みが小寺院の基壇や回廊の床に刺さっていた。置く前の当たり判定の確認は根元の小さな範囲だけだったため）。
        /// </summary>
        static void DropIfInBuilding(Transform parent)
        {
            if (parent.childCount == 0) return;
            var go = parent.GetChild(parent.childCount - 1).gameObject;
            Physics.SyncTransforms();
            if (PropAudit.OverlapsBuilding(go.GetComponent<Renderer>(), go.transform)) { Object.DestroyImmediate(go); _count--; }
        }

        // ---------------------------------------------------------------- 下草

        /// <summary>道の縁（道の外 0〜3m）と森の中に羊歯・大きな葉・茂み・根のからまり。建物の中には置かない。</summary>
        static void Undergrowth(Transform parent)
        {
            var rng = new System.Random(13);
            const float step = 3.5f;
            for (float z = -200f; z <= 200f; z += step)
                for (float x = -200f; x <= 200f; x += step)
                {
                    Vector3 p = new Vector3(x + Rand(rng, -1.5f, 1.5f), 0f, z + Rand(rng, -1.5f, 1.5f));
                    if (Blocked(p, -4f) || _net.IsOnPath(p, -0.5f)) continue;
                    bool edge = _net.IsOnPath(p, 3f);
                    if (rng.NextDouble() > (edge ? 0.6 : 0.18)) continue;
                    p.y = H(p);
                    if (p.y < JungleLayout.WaterLevel + 0.8f || HitsBuilding(p, 0.8f, 1.5f)) continue;
                    float yaw = Rand(rng, 0f, 360f);
                    double k = rng.NextDouble();
                    if (k < 0.40) Put("Jungle_Fern_" + rng.Next(3), parent, p, Quaternion.Euler(0f, yaw, 0f), Rand(rng, 0.9f, 1.5f), true);
                    else if (k < 0.65) Put("Jungle_BigLeaf_" + rng.Next(2), parent, p, Quaternion.Euler(0f, yaw, 0f), Rand(rng, 0.9f, 1.4f), true);
                    else if (k < 0.90) Put("Jungle_Bush_" + rng.Next(3), parent, p, Quaternion.Euler(0f, yaw, 0f), Rand(rng, 0.8f, 1.4f), true);
                    else Put("Jungle_Roots_" + rng.Next(2), parent, p, Quaternion.Euler(0f, yaw, 0f), Rand(rng, 0.8f, 1.2f), false);
                    DropIfInBuilding(parent);
                }
        }

        // ---------------------------------------------------------------- 夜の密林の明かり

        /// <summary>
        /// 光る茸と蛍（夜の密林は月明かりだけでは暗い）：道の両脇に 4.5m おき・4 割で光る茸、22m おきに青緑の点光源。
        /// 遺跡ごとに蛍（漂う光の粒）。色は青緑（遺跡の祓った光の水色・機構の赤と見分ける）。
        /// </summary>
        static void NightGlow(Transform parent)
        {
            var rng = new System.Random(15);
            var glow = GlowMaterial();
            float sinceLight = 0f;
            foreach (var path in JungleLayout.Paths)
                for (int i = 0; i + 1 < path.Points.Length; i++)
                {
                    Vector3 a = path.Points[i], b = path.Points[i + 1];
                    Vector3 d = b - a; d.y = 0f;
                    float len = d.magnitude;
                    if (len < 0.1f) continue;
                    d /= len;
                    Vector3 side = new Vector3(-d.z, 0f, d.x);
                    for (float s = 0f; s < len; s += 4.5f)
                    {
                        Vector3 c = a + d * s;
                        sinceLight += 4.5f;
                        foreach (int sgn in new[] { -1, 1 })
                        {
                            if (rng.NextDouble() > 0.4) continue;
                            Vector3 p = c + side * sgn * (path.HalfWidth + 0.4f);
                            p.y = H(p);
                            if (HitsBuilding(p, 0.4f, 0.8f) || JungleLayout.InsideHall(p, 1f)) continue;
                            Shroom(parent, p, rng, glow);
                        }
                        if (sinceLight >= 22f)
                        {
                            sinceLight = 0f;
                            Vector3 lp = c + side * (rng.NextDouble() < 0.5 ? -1f : 1f) * (path.HalfWidth + 1f);
                            lp.y = H(lp) + 0.8f;
                            AddLight(parent, lp, new Color(0.35f, 1f, 0.75f), 10f, 1.4f);
                        }
                    }
                }
            var spots = new (Vector3 c, float r)[]
            {
                (JungleLayout.EntranceCenter, 18f), (JungleLayout.SmallTempleCenter, 22f), (JungleLayout.RuinFieldCenter, 35f),
                (JungleLayout.GearTowerCenter, 20f), (JungleLayout.MonasteryCenter, 22f), (JungleLayout.SluiceCenter + new Vector3(0f, 0f, -12f), 14f),
                (JungleLayout.EnclosureCenter + new Vector3(-30f, 0f, -30f), 22f), (JungleLayout.EnclosureCenter + new Vector3(30f, 0f, -30f), 22f),
            };
            foreach (var (c, r) in spots)
            {
                Vector3 fc = c;
                fc.y = H(fc) + 1.5f;
                Fireflies(parent, fc, r);
            }
        }

        static void Shroom(Transform parent, Vector3 p, System.Random rng, Material glow)
        {
            int k = rng.Next(3);
            var stems = Put("Jungle_Shroom_" + k + "_Wood", parent, p, Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f), Rand(rng, 0.8f, 1.5f), true);
            if (stems == null) return;
            var caps = Put("Jungle_Shroom_" + k + "_Glow", stems.transform, p, stems.transform.rotation, 1f, true);
            if (caps == null) return;
            caps.transform.localPosition = Vector3.zero;
            caps.transform.localRotation = Quaternion.identity;
            caps.transform.localScale = Vector3.one;
            caps.GetComponent<MeshRenderer>().sharedMaterial = glow;
            _count--;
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

        /// <summary>蛍：ゆっくり漂って明滅する光の粒（ParticleSystem・ワールド空間、SparkParticle.mat を青緑で）。</summary>
        static void Fireflies(Transform parent, Vector3 center, float radius)
        {
            var go = new GameObject("Fireflies");
            go.transform.SetParent(parent, true);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startColor = new Color(0.6f, 1f, 0.55f, 1f);
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = Mathf.Clamp(radius * 0.8f, 6f, 30f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 2f, 3f, radius * 2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/SparkParticle.mat");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>光る茸の傘（MarshProp に発光を足した複製。青緑）。</summary>
        static Material GlowMaterial()
        {
            const string path = "Assets/_Dev/ShaderLab/Materials/JungleGlow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Tinker/MarshProp"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_Color", Color.black);
            m.SetColor("_EmissionColor", new Color(0.4f, 2.4f, 1.7f));
            m.SetColor("_RimColor", Color.black);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

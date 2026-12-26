using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 第 1 章（Dev.unity）の「大気の奥行き」（2026-11-15）を作る／作り直すエディタ専用ツール。
    /// メニュー: Tinker/Field/Build Chapter 1 Atmosphere。シーンの "Atmosphere_Ch1" を丸ごと作り直す。
    ///
    /// 【何を足すか】（どれも当たり判定・影なしの安い板／筒。ボリュメトリックのレイマーチは使わない）
    ///  1. 光芒（Tinker/LightShaft）：
    ///     ・月明かりの筋＝森・遺跡の広場・中庭・塔跡・岩場に、月の光の向き（Directional Light の向き）に沿った斜めの筒。
    ///     ・シアンの光柱＝遺跡のオベリスク（BossArena の子）と、遺跡の門の柱・門の中の薄い筋。
    ///  2. 霧の層（Tinker/MistLayer）：
    ///     ・地を這う低い霧＝谷道・平原の外周（中心から 22m 以内は空ける＝戦う場所の視界を濁さない）・森・岩場。
    ///     ・遠景の霞み＝平原の周りの遠い丘に、縦の板を 2 層（円筒ビルボード）。奥行きの面を分ける。
    ///  3. ちり（ParticleSystem＋Tinker/AtmoMote）：光芒の近くに少数の粒をゆっくり漂わせる。
    ///
    /// 【決定的な配置】乱数は固定シード。再実行しても同じ配置になる。
    /// 【性能】板・筒は合計 80 枚ほど。深度ソフト・距離フェード付きで、重なりは小さい（実測は CLAUDE.md の項）。
    /// 【他章への影響】Dev.unity のシーン内オブジェクトとシェーダー／マテリアルを足すだけ。共有の Volume や
    /// レンダラーアセットは触らない。
    /// </summary>
    public static class AtmosphereBuilder
    {
        const string RootName = "Atmosphere_Ch1";
        const string MatDir = "Assets/_Dev/ShaderLab/Materials";
        const string MeshDir = "Assets/_Dev/Environment/Atmosphere";

        // 平原の中心（戦う場所）。この半径の中には霧の板を置かない。
        static readonly Vector2 PlainCenter = new Vector2(0f, -2f);
        const float PlainClearRadius = 22f;

        static Terrain _terrain;
        static Vector3 _moonAxis;          // 地面から月へ向かう単位ベクトル（光の進む向きの逆）
        static Material _moon, _cyan, _mistGround, _mistHaze, _mote;
        static Mesh _tube;

        [MenuItem("Tinker/Field/Build Chapter 1 Atmosphere")]
        public static void Build()
        {
            _terrain = Terrain.activeTerrain;
            if (_terrain == null) { Debug.LogError("[Atmosphere] Terrain が無い（Dev.unity を開いて実行）"); return; }

            // 月の向き：シーンの主光源（Directional）。なければ既定の斜め。
            Light sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
            _moonAxis = sun != null ? -sun.transform.forward : new Vector3(0.3f, 0.6f, 0.5f).normalized;

            _tube = EnsureTubeMesh();
            EnsureMaterials();

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            root.AddComponent<AtmosphereDriver>();

            BuildShafts(root.transform);
            BuildBeams(root.transform);
            BuildMist(root.transform);
            BuildHaze(root.transform);
            BuildMotes(root.transform);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Atmosphere] 第 1 章の光芒・霧・ちりを作り直した: 子 " + root.transform.childCount + " グループ");
        }

        // ------------------------------------------------------------------ 光芒（月明かり）
        static void BuildShafts(Transform root)
        {
            var g = Group(root, "MoonShafts");
            var rng = new System.Random(1101);

            // 森（西の拠点 (-62,2)、床 3m）：樹冠の隙間から差す筋。拠点の石柱のすぐ側は避けて輪で散らす。
            Ring(g, rng, "Forest", new Vector2(-62f, 2f), 7f, 21f, 8, 24f, 1.0f, 2.2f);
            // 遺跡の広場（中心 (0,62)、半径 26）：崩れた壁の隙間から差す光。
            Ring(g, rng, "Ruins", new Vector2(0f, 62f), 9f, 21f, 6, 26f, 1.2f, 2.4f);
            // 中庭（(0,-81)）：開始位置のカメラに入る。控えめに 2 本。
            Spot(g, "Courtyard_A", new Vector2(-7f, -87f), 22f, 1.5f, 11f);
            Spot(g, "Courtyard_B", new Vector2(9f, -77f), 22f, 1.3f, 47f);
            // 見張りの塔跡（(-60,48)、床 10m）：高所から見下ろす視点に差す。
            Spot(g, "Watchtower_A", new Vector2(-67f, 44f), 22f, 1.6f, 80f);
            Spot(g, "Watchtower_B", new Vector2(-52f, 55f), 22f, 1.3f, 130f);
            // 砕けた岩場（(60,-22)）
            Ring(g, rng, "Rocky", new Vector2(60f, -22f), 8f, 17f, 3, 22f, 1.2f, 2.0f);
        }

        static void Ring(Transform parent, System.Random rng, string tag, Vector2 center, float rMin, float rMax,
                         int count, float length, float radMin, float radMax)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i + (float)rng.NextDouble() * 0.6f) / count * Mathf.PI * 2f;
                float r = Mathf.Lerp(rMin, rMax, (float)rng.NextDouble());
                var p = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                float rad = Mathf.Lerp(radMin, radMax, (float)rng.NextDouble());
                Spot(parent, tag + "_" + i, p, length * Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble()), rad,
                     (float)rng.NextDouble() * 360f);
            }
        }

        // 月の向きに沿った斜めの筒を、地面の点 p に立てる。
        static void Spot(Transform parent, string name, Vector2 p, float length, float radius, float twist)
        {
            Vector3 ground = new Vector3(p.x, Ground(p.x, p.y), p.y);
            Vector3 pos = ground - _moonAxis * 1.5f;   // 地面の少し下から始める（根元は深度ソフトで消える）
            var go = MakeShaft(parent, name, _moon, pos, Quaternion.FromToRotation(Vector3.up, _moonAxis) * Quaternion.Euler(0, twist, 0),
                               radius, length);
            go.transform.localScale = new Vector3(radius, length, radius);
        }

        // ------------------------------------------------------------------ 光芒（シアンの柱）
        static void BuildBeams(Transform root)
        {
            var g = Group(root, "CyanBeams");
            // 遺跡のオベリスク（BossArena の子の "Obelisk"）。名前順で決定的に。
            var arena = GameObject.Find("BossArena");
            if (arena != null)
            {
                var list = new List<Transform>();
                foreach (var t in arena.GetComponentsInChildren<Transform>())
                    if (t.name == "Obelisk") list.Add(t);
                list.Sort((a, b) => a.position.x != b.position.x ? a.position.x.CompareTo(b.position.x) : a.position.z.CompareTo(b.position.z));
                int i = 0;
                foreach (var t in list)
                {
                    float h = 12f + (i % 3) * 3f;
                    MakeShaft(g.transform, "Obelisk_" + i++, _cyan, t.position + Vector3.down * 0.3f, Quaternion.identity, 0.5f, h)
                        .transform.localScale = new Vector3(0.5f, h, 0.5f);
                }
            }
            // 遺跡の門（GateRoot、西向き）：柱の根元 2 本と、門の中の薄い筋 3 本（バリアの足元から立ち上る光）。
            var gate = GameObject.Find("GateRoot");
            if (gate != null)
            {
                Vector3 c = gate.transform.position;           // 門の中心（x=-26, y=2.95, z=62）
                float[] pillarZ = { 58.2f, 65.8f };
                for (int i = 0; i < pillarZ.Length; i++)
                    MakeShaft(g.transform, "GatePillar_" + i, _cyan, new Vector3(c.x, c.y - 0.2f, pillarZ[i]), Quaternion.identity, 0.6f, 13f)
                        .transform.localScale = new Vector3(0.6f, 13f, 0.6f);
                float[] innerZ = { 60.2f, 62f, 63.8f };
                for (int i = 0; i < innerZ.Length; i++)
                    MakeShaft(g.transform, "GateInner_" + i, _cyan, new Vector3(c.x, c.y - 0.2f, innerZ[i]), Quaternion.identity, 0.35f, 7f)
                        .transform.localScale = new Vector3(0.35f, 7f, 0.35f);
            }
        }

        static GameObject MakeShaft(Transform parent, string name, Material mat, Vector3 pos, Quaternion rot, float radius, float length)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = new Vector3(radius, length, radius);
            go.AddComponent<MeshFilter>().sharedMesh = _tube;
            Setup(go.AddComponent<MeshRenderer>(), mat);
            return go;
        }

        // ------------------------------------------------------------------ 地を這う霧
        static void BuildMist(Transform root)
        {
            var g = Group(root, "GroundMist");
            var rng = new System.Random(2202);

            // 谷道（中庭 (0,-74) → 平原の入口 (5.8,-37)）：谷の底に溜まる霧。
            for (int i = 0; i < 8; i++)
            {
                float t = (i + 0.5f) / 8f;
                float x = Mathf.Lerp(0f, 5.8f, t) + ((float)rng.NextDouble() - 0.5f) * 5f;
                float z = Mathf.Lerp(-72f, -38f, t);
                MistPatch(g, "Valley_" + i, new Vector2(x, z), 13f + (float)rng.NextDouble() * 4f, rng);
            }
            // 平原の外周：中心から 24〜34m。戦う中心 22m は空ける。
            for (int i = 0; i < 11; i++)
            {
                float ang = (i + (float)rng.NextDouble() * 0.7f) / 11f * Mathf.PI * 2f;
                float r = Mathf.Lerp(24f, 34f, (float)rng.NextDouble());
                var p = PlainCenter + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                if ((p - PlainCenter).magnitude < PlainClearRadius) continue;
                MistPatch(g, "Plain_" + i, p, 16f + (float)rng.NextDouble() * 6f, rng);
            }
            // 平原の北、遺跡へ続く窪み（z 30〜46）
            MistPatch(g, "North_A", new Vector2(-13f, 38f), 16f, rng);
            MistPatch(g, "North_B", new Vector2(14f, 44f), 16f, rng);
            // 森・岩場
            for (int i = 0; i < 5; i++)
            {
                float ang = i * 1.256f + 0.4f;
                MistPatch(g, "Forest_" + i, new Vector2(-62f, 2f) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Mathf.Lerp(6f, 17f, (float)rng.NextDouble()), 13f, rng);
            }
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 1.57f + 0.9f;
                MistPatch(g, "Rocky_" + i, new Vector2(60f, -22f) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Mathf.Lerp(5f, 15f, (float)rng.NextDouble()), 12f, rng);
            }
        }

        static void MistPatch(Transform parent, string name, Vector2 p, float size, System.Random rng)
        {
            float y = Ground(p.x, p.y) + 0.55f;
            // 地形の傾きに板を沿わせる（斜面でも片側だけ埋まらない）
            Vector3 n = _terrain.terrainData.GetInterpolatedNormal(
                Mathf.InverseLerp(_terrain.transform.position.x, _terrain.transform.position.x + _terrain.terrainData.size.x, p.x),
                Mathf.InverseLerp(_terrain.transform.position.z, _terrain.transform.position.z + _terrain.terrainData.size.z, p.y));
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(p.x, y, p.y);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale = new Vector3(size, size, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Setup(go.AddComponent<MeshRenderer>(), _mistGround);
        }

        // ------------------------------------------------------------------ 遠景の霞み
        static void BuildHaze(Transform root)
        {
            var g = Group(root, "DistantHaze");
            var rng = new System.Random(3303);
            // 平原の周りの遠い丘。内側の層（半径 88）と外側の層（半径 112）を互い違いに。
            for (int layer = 0; layer < 2; layer++)
            {
                int count = layer == 0 ? 9 : 11;
                float radius = layer == 0 ? 88f : 112f;
                for (int i = 0; i < count; i++)
                {
                    float ang = (i + (float)rng.NextDouble() * 0.5f + layer * 0.5f) / count * Mathf.PI * 2f;
                    var p = PlainCenter + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (radius + ((float)rng.NextDouble() - 0.5f) * 8f);
                    float gy = Ground(Mathf.Clamp(p.x, -118f, 118f), Mathf.Clamp(p.y, -118f, 118f));
                    float w = layer == 0 ? 62f : 80f;
                    float h = layer == 0 ? 24f : 32f;
                    var go = new GameObject("Haze_" + layer + "_" + i);
                    go.transform.SetParent(g, false);
                    go.transform.position = new Vector3(p.x, gy + h * 0.38f, p.y);
                    go.transform.localScale = new Vector3(w, h, 1f);
                    go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                    Setup(go.AddComponent<MeshRenderer>(), _mistHaze);
                }
            }
        }

        // ------------------------------------------------------------------ ちり（粒子）
        static void BuildMotes(Transform root)
        {
            var g = Group(root, "Motes");
            Motes(g, "Forest", new Vector3(-62f, Ground(-62f, 8f) + 4f, 8f), new Vector3(34f, 8f, 34f), 18);
            Motes(g, "Ruins", new Vector3(0f, Ground(0f, 62f) + 4f, 62f), new Vector3(38f, 8f, 38f), 18);
            Motes(g, "Courtyard", new Vector3(0f, Ground(0f, -82f) + 3.5f, -82f), new Vector3(22f, 6f, 22f), 12);
            Motes(g, "Gate", new Vector3(-28f, Ground(-28f, 62f) + 3.5f, 62f), new Vector3(8f, 6f, 16f), 8);
            Motes(g, "Watchtower", new Vector3(-60f, Ground(-60f, 48f) + 3.5f, 48f), new Vector3(20f, 6f, 20f), 10);
        }

        static void Motes(Transform parent, string name, Vector3 center, Vector3 box, int count)
        {
            var go = new GameObject("Motes_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = 10f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(0.75f, 0.85f, 1f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 4;
            main.gravityModifier = 0f;

            var em = ps.emission;
            em.rateOverTime = count / 10f;   // 寿命 10 秒 → 常時およそ count 個

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = box;

            // ふわふわ漂う：ノイズで不規則に、わずかに上へ。
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.1f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.y = 0.08f;
            vel.x = 0f; vel.z = 0f;

            // 出現・消滅はアルファで滑らかに。
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = _mote;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;

            ps.Play(true);
        }

        // ------------------------------------------------------------------ 共通の道具
        static Transform Group(Transform root, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            return go.transform;
        }

        static void Setup(MeshRenderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        static float Ground(float x, float z)
            => _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;

        /// <summary>
        /// 光の筒メッシュ：局所 Y 軸に沿って 0（根元）→1（先端）、半径は根元 0.85 → 先端 1.15（わずかに末広がり）。
        /// 16 角形・外向き法線・UV=(周方向, 軸方向)。Cull Back の前面が外側になる巻き順（Unity は cross(b-a, c-a) が表の向き。逆だと筒が丸ごと見えなくなる）。
        /// </summary>
        static Mesh EnsureTubeMesh()
        {
            Directory.Create(MeshDir);
            string path = MeshDir + "/ShaftTube.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "ShaftTube" };
            mesh.Clear();

            const int seg = 16;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            for (int ring = 0; ring < 2; ring++)
            {
                float y = ring, rad = ring == 0 ? 0.85f : 1.15f;
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(dir * rad + Vector3.up * y);
                    n.Add(dir);
                    uv.Add(new Vector2(s / (float)seg, y));
                }
            }
            var tris = new List<int>();
            for (int s = 0; s < seg; s++)
            {
                int b0 = s, b1 = s + 1, t0 = s + seg + 1, t1 = s + seg + 2;
                tris.Add(b0); tris.Add(t0); tris.Add(t1);
                tris.Add(b0); tris.Add(t1); tris.Add(b1);
            }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(new Vector3(0, 0.5f, 0), new Vector3(2.4f, 1f, 2.4f));
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        static void EnsureMaterials()
        {
            _moon = Mat("AtmoShaftMoon", "Tinker/LightShaft", m =>
            {
                m.SetColor("_Color", new Color(0.55f, 0.68f, 1.0f, 1f));
                m.SetFloat("_Intensity", 0.15f);
                m.SetFloat("_NoiseScale", 0.3f);
                m.SetFloat("_ScrollSpeed", 0.22f);
                m.SetFloat("_EdgePower", 3.0f);
                m.SetVector("_EndFade", new Vector4(0.08f, 0.5f, 0, 0));
            });
            _cyan = Mat("AtmoShaftCyan", "Tinker/LightShaft", m =>
            {
                m.SetColor("_Color", new Color(0.15f, 0.85f, 1.0f, 1f));
                m.SetFloat("_Intensity", 0.15f);
                m.SetFloat("_NoiseScale", 0.5f);
                m.SetFloat("_ScrollSpeed", 0.35f);
                m.SetFloat("_EdgePower", 2.6f);
                m.SetVector("_EndFade", new Vector4(0.03f, 0.25f, 0, 0));   // 根元が一番強く、上へ消える
            });
            _mistGround = Mat("AtmoMistGround", "Tinker/MistLayer", m =>
            {
                m.SetFloat("_Billboard", 0f);
                m.SetFloat("_Brightness", 1.3f);
                m.SetFloat("_Density", 0.2f);
                m.SetFloat("_NoiseScale", 0.07f);
                m.SetVector("_NearFade", new Vector4(8f, 26f, 0, 0));
                m.SetVector("_FarFade", new Vector4(110f, 190f, 0, 0));
            });
            _mistHaze = Mat("AtmoMistHaze", "Tinker/MistLayer", m =>
            {
                m.SetFloat("_Billboard", 1f);
                m.SetFloat("_Brightness", 2.0f);
                m.SetFloat("_Density", 0.5f);
                m.SetFloat("_NoiseScale", 0.08f);
                m.SetFloat("_SoftDepth", 6f);
                m.SetVector("_NearFade", new Vector4(45f, 85f, 0, 0));   // 手前の景色を覆わない
                m.SetVector("_FarFade", new Vector4(260f, 400f, 0, 0));
            });
            _mote = Mat("AtmoMote", "Tinker/AtmoMote", m =>
            {
                m.SetColor("_Color", new Color(0.75f, 0.85f, 1f, 1f));
                m.SetFloat("_Intensity", 1.0f);
            });
        }

        static Material Mat(string name, string shaderName, System.Action<Material> init)
        {
            string path = MatDir + "/" + name + ".mat";
            var sh = Shader.Find(shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            init(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        // System.IO.Directory の簡易ラッパー（AssetDatabase 用に親フォルダを用意）
        static class Directory
        {
            public static void Create(string assetPath)
            {
                if (!System.IO.Directory.Exists(assetPath)) System.IO.Directory.CreateDirectory(assetPath);
                AssetDatabase.Refresh();
            }
        }
    }
}

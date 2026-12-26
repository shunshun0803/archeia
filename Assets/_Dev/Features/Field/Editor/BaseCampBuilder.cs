using System.Collections.Generic;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 平原の拠点を組み立てるエディタツール。メニュー <c>Tinker/Field/Build Base Camps</c>。何度実行しても同じ結果になる
    /// （シーンの <c>BaseCamps</c> を作り直し、GruntHordeConfig の拠点の一覧に登録する）。
    ///
    /// 【配置】平原（中心 (0,0,-2)・半径 34m）に 3 つ。谷道から平原に入ると最初に見える西 → 東 → ボスの参道に近い北 の順に攻める想定。
    ///  一本道（FieldBoundsBuilder.RoadX）から 8m 以上離し、拠点同士の襲ってくる範囲（半径 14m）が重ならない間隔にしてある。
    ///
    /// 【見た目】素材パックに頼らず、雑魚の装甲と同じコード生成のメッシュ（MachineMeshFactory）＋ AncientMachine シェーダーで作る
    ///  （遺跡の機械兵が守る「古代の楔」。ボス部屋・オベリスクと同じ石と光の意匠）。
    ///   ・台座（石の段）＋浮かぶ結晶（楔）＋空へ伸びる光の柱（遠くからでも拠点の場所と状態がわかる）
    ///   ・縁の低い石柱の輪（ところどころ欠けた遺跡）＋地面に光る輪（拠点の範囲）
    ///  光の色は BaseCamp が状態で書き換える（敵＝赤橙／兵長出現＝赤く脈打つ／制圧＝シアン）。
    /// </summary>
    public static class BaseCampBuilder
    {
        const string RootName = "BaseCamps";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";

        /// <summary>拠点 1 つの配置（名前・位置・種）と難しさ（守備隊の数・兵長が出るまでの撃破数）。章ごとに組み立てツールが渡す。</summary>
        internal struct CampSpec
        {
            public string Name;
            public Vector3 Position;
            public int Seed;
            /// <summary>守備隊の数（0 以下なら BaseCamp の既定 6）。</summary>
            public int GarrisonSize;
            /// <summary>兵長が出るまでに倒す守備隊の数（0 以下なら既定 8）。</summary>
            public int KillsToCommander;
        }

        static readonly CampSpec[] Camps =
        {
            // 探索型の第 1 章：西は囁きの森、東は砕けた岩場（平原から脇道を進んだ先）、北は平原の北（遺跡の壁の手前）。
            new CampSpec { Name = "西の拠点", Position = new Vector3(-62f, 0f, 2f), Seed = 11 },
            new CampSpec { Name = "東の拠点", Position = new Vector3(60f, 0f, -22f), Seed = 23 },
            new CampSpec { Name = "北の拠点", Position = new Vector3(-10f, 0f, 17f), Seed = 37 },
        };

        const float CampRadius = 7f;
        const float AggroRadius = 11f; // 2026-10-21 に 14 → 11（「敵の追って来る範囲は狭めに」）
        const float BeamHeight = 40f;

        /// <summary>
        /// 位置 p が拠点（石柱の輪＋margin）の中か。小物の配置（FieldPropScatter）が拠点を避けるのに使う
        /// （木が生えていると、楔が隠れ・守備隊が木にめり込んだ）。
        /// </summary>
        internal static bool IsReserved(Vector3 p, float margin)
        {
            foreach (var c in Camps)
            {
                Vector3 d = p - c.Position;
                d.y = 0f;
                if (d.magnitude < CampRadius + 1f + margin) return true;
            }
            return false;
        }

        [MenuItem("Tinker/Field/Build Base Camps")]
        public static void Build() => Build(Camps);

        /// <summary>
        /// 拠点を specs の配置で組み立てる（シーンの BaseCamps を作り直し、GruntHordeConfig に登録）。組んだ拠点を返す。
        /// 第 1 章はメニューから既定の配置（Camps）、第 2 章以降は各章の組み立てツールが自分の配置を渡す。
        /// </summary>
        internal static BaseCamp[] Build(IReadOnlyList<CampSpec> specs)
        {
            var terrain = Terrain.activeTerrain;
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            var stone = MakeStoneMaterial();
            var glow = MakeGlowMaterial("BaseCampGlow");
            var beam = MakeBeamMaterial();
            var meshes = BuildMeshes();

            var camps = new List<BaseCamp>();
            foreach (var spec in specs)
            {
                Vector3 p = spec.Position;
                if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.GetPosition().y;
                camps.Add(BuildCamp(root.transform, spec, p, terrain, envLayer, stone, glow, beam, meshes));
            }

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (config != null)
            {
                Undo.RecordObject(config, "Build Base Camps");
                config.SetBases(camps.ToArray());
                EditorUtility.SetDirty(config);
            }
            else Debug.LogWarning("[BaseCampBuilder] シーンに GruntHordeConfig がありません（拠点だけ作りました）。");

            EditorSceneManager.MarkSceneDirty(root.scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BaseCampBuilder] 拠点を {camps.Count} つ組み立てました。シーンを保存してください。");
            return camps.ToArray();
        }

        sealed class Meshes
        {
            public Mesh PedestalBase, PedestalColumn, Crystal, Beam, Ring, Post;
        }

        static Meshes BuildMeshes()
        {
            return new Meshes
            {
                PedestalBase = MachineMeshFactory.Save(Named(MachineMeshFactory.TaperedBox("", new Vector3(2.4f, 0.5f, 2.4f), new Vector2(0.85f, 0.85f)), "Camp_PedestalBase")),
                PedestalColumn = MachineMeshFactory.Save(Named(MachineMeshFactory.TaperedBox("", new Vector3(1.1f, 1.6f, 1.1f), new Vector2(0.7f, 0.7f)), "Camp_PedestalColumn")),
                Crystal = MachineMeshFactory.Save(Named(MachineMeshFactory.Crystal("", 0.38f, 1.2f), "Camp_Crystal")),
                Beam = MachineMeshFactory.Save(Named(MachineMeshFactory.Tube("", 0.32f, BeamHeight), "Camp_Beam")),
                Ring = MachineMeshFactory.Save(Named(MachineMeshFactory.Torus("", CampRadius, 0.07f, 96, 6), "Camp_Ring")),
                Post = MachineMeshFactory.Save(Named(MachineMeshFactory.TaperedBox("", new Vector3(0.5f, 1f, 0.5f), new Vector2(0.75f, 0.75f)), "Camp_Post")),
            };
        }

        static Mesh Named(Mesh m, string name)
        {
            m.name = name;
            return m;
        }

        static BaseCamp BuildCamp(Transform parent, CampSpec spec, Vector3 p, Terrain terrain, int envLayer,
                                  Material stone, Material glow, Material beam, Meshes meshes)
        {
            var go = new GameObject(spec.Name);
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            var glowRenderers = new List<Renderer>();

            // 台座（2 段の石）。プレイヤーが通り抜けないよう当たり判定を付ける（雑魚はスクリプト移動なので影響しない）。
            var pedestal = Part(go.transform, "Pedestal", meshes.PedestalBase, stone, Vector3.zero, Quaternion.identity, envLayer);
            glowRenderers.Add(pedestal);
            glowRenderers.Add(Part(go.transform, "Column", meshes.PedestalColumn, stone, new Vector3(0f, 0.5f, 0f), Quaternion.Euler(0f, 45f, 0f), envLayer));
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.05f, 0f);
            col.size = new Vector3(2f, 2.1f, 2f);

            // 浮かぶ結晶（楔）。ゆっくり回って漂う。
            var crystal = Part(go.transform, "Keystone", meshes.Crystal, glow, new Vector3(0f, 3.1f, 0f), Quaternion.identity, envLayer);
            glowRenderers.Add(crystal);
            var f = crystal.gameObject.AddComponent<MachineFloat>();
            f.Configure(Vector3.up, 40f, 0.12f, 0.35f);

            // 光の柱：台座の上から空へ。影は落とさない。
            var beamR = Part(go.transform, "Beam", meshes.Beam, beam, new Vector3(0f, 2.1f, 0f), Quaternion.identity, 0);
            beamR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamR.receiveShadows = false;

            // 地面に光る輪（拠点の範囲）。輪のメッシュは XY 平面なので寝かせる。地面の起伏に埋もれないよう少し浮かせる。
            var ring = Part(go.transform, "Ring", meshes.Ring, glow, new Vector3(0f, 0.12f, 0f), Quaternion.Euler(90f, 0f, 0f), 0);
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glowRenderers.Add(ring);

            // 縁の石柱：輪の少し外に 14 本、ところどころ欠けさせる（崩れた遺跡）。高さ・傾きは種で固定＝毎回同じ。
            var rnd = new System.Random(spec.Seed);
            const int posts = 14;
            for (int k = 0; k < posts; k++)
            {
                if (rnd.NextDouble() < 0.28) continue;
                float a = (k + (float)rnd.NextDouble() * 0.3f) / posts * Mathf.PI * 2f;
                Vector3 local = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (CampRadius + 0.8f);
                Vector3 world = p + local;
                if (terrain != null) local.y = terrain.SampleHeight(world) + terrain.GetPosition().y - p.y - 0.15f;
                float h = Mathf.Lerp(0.6f, 1.6f, (float)rnd.NextDouble());
                var rot = Quaternion.Euler((float)(rnd.NextDouble() * 10 - 5), (float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 10 - 5));
                var post = Part(go.transform, $"Post_{k:00}", meshes.Post, stone, local, rot, envLayer);
                post.transform.localScale = new Vector3(1f, h, 1f);
                glowRenderers.Add(post);
            }

            // 楔の光（点光源）。夜のフィールドで拠点の周りを色で照らす。
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 14f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;

            var camp = go.AddComponent<BaseCamp>();
            var so = new SerializedObject(camp);
            so.FindProperty("_displayName").stringValue = spec.Name;
            so.FindProperty("_radius").floatValue = CampRadius;
            so.FindProperty("_aggroRadius").floatValue = AggroRadius;
            if (spec.GarrisonSize > 0) so.FindProperty("_garrisonSize").intValue = spec.GarrisonSize;
            if (spec.KillsToCommander > 0) so.FindProperty("_killsToCommander").intValue = spec.KillsToCommander;
            SetArray(so.FindProperty("_glowRenderers"), glowRenderers);
            SetArray(so.FindProperty("_beamRenderers"), new List<Renderer> { beamR });
            so.FindProperty("_light").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();
            return camp;
        }

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot, int layer)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.layer = layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        static void SetArray(SerializedProperty prop, List<Renderer> items)
        {
            prop.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // ---------------------------------------------------------------- マテリアル

        static Material LoadOrCreate(string name, string shaderName)
        {
            string path = Mat + name + ".mat";
            var shader = Shader.Find(shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            return m;
        }

        /// <summary>台座・石柱：古い石（大きな目地・苔・光る刻線）。雑魚の装甲部品と同じ作り。</summary>
        static Material MakeStoneMaterial()
        {
            var m = LoadOrCreate("BaseCampStone", "Tinker/AncientMachine");
            m.SetColor("_BaseColor", new Color(0.5f, 0.49f, 0.45f));
            m.SetColor("_PatinaColor", new Color(0.36f, 0.44f, 0.34f));
            m.SetFloat("_PatinaAmount", 0.6f);
            m.SetFloat("_GrimeAmount", 0.5f);
            m.SetFloat("_BlockScale", 2.5f);
            m.SetFloat("_CircuitScale", 12f);
            m.SetFloat("_CircuitDensity", 0.4f);
            m.SetFloat("_CircuitGlow", 1.4f);
            m.SetFloat("_SpecStrength", 0.05f);
            m.SetFloat("_OutlineUseTangent", 1f);
            m.SetFloat("_OutlineWidth", 0.0015f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>楔の結晶・地面の輪：全面発光。</summary>
        static Material MakeGlowMaterial(string name)
        {
            var m = LoadOrCreate(name, "Tinker/AncientMachine");
            m.SetFloat("_SelfGlow", 1f);
            m.SetFloat("_OutlineWidth", 0f);
            m.SetFloat("_CircuitDensity", 0f);
            m.SetColor("_GlowColor", new Color(2.6f, 0.55f, 0.18f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>光の柱：ボスのブレスと同じ EnergyLaser（加算・中央ほど明るい・先端は長めに消える）。</summary>
        static Material MakeBeamMaterial()
        {
            var m = LoadOrCreate("BaseCampBeam", "Unlit/EnergyLaser");
            m.SetColor("_Color", new Color(1.5f, 0.35f, 0.1f, 1f));
            m.SetFloat("_Length", BeamHeight);
            m.SetFloat("_FlowSpeed", 4f);
            m.SetFloat("_CorePower", 2f);
            m.SetFloat("_WhiteCore", 0.8f);
            m.SetFloat("_Opacity", 1f);
            m.SetFloat("_Alpha", 0.8f);
            m.SetFloat("_Additive", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System.Collections.Generic;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 灯火台（古代の灯火）3 基と、1 周の流れの窓口 `GameFlow`（GameFlowConfig＋GameFlowView）を組み立てるエディタの部品。
    /// メニュー <c>Tinker/Field/Build Bonfires</c>（Build Field Areas の最後にも自動で実行）。
    ///
    /// 【置き場所】一本道の脇（道の中心から +x 側）：
    ///   0 = 中庭の南東の隅（最初の復活地点。木人は北側）/ 1 = 谷道を下りきった平原の入口 / 2 = 平原の北＝ボス部屋の参道の手前。
    /// 【見た目】世界観（西洋の石の遺跡 × 古代の機械文明）に合わせ、焚き火ではなく「石の台座に浮かぶ光の結晶」。
    ///   台座と柱は Stone Kit、光は AncientGlow（帯）、結晶は AncientGlow の Cube を 45° 傾けて浮かせ、シアンの粒が立ち上る。
    /// 【向き】灯火台の forward は道から離れる向き（+x）。休む位置は灯火台の手前 1.3m（Bonfire.RestPose）＝道の側で灯火台を向いて座る。
    /// </summary>
    public static class BonfireBuilder
    {
        const string RootName = "Bonfires";
        const string FlowName = "GameFlow";
        const string SparkMaterialPath = "Assets/_Dev/ShaderLab/Materials/SparkParticle.mat";

        /// <summary>灯火台の場所（x, z。y は地面に合わせる）。0 番が最初の復活地点（中庭）。</summary>
        static readonly (string name, float x, float z)[] Sites =
        {
            ("Bonfire_Courtyard", 5f, -82f),
            ("Bonfire_PlainEntrance", FieldBoundsBuilder.RoadX(-37f) + 3.4f, -37f),
            ("Bonfire_Plain", 3.2f, 24f),            // 平原の北（遺跡の壁の手前。武将との戦いの拠り所）
            ("Bonfire_Watchtower", -56f, 44f),        // 見張りの塔跡（ボスの手前）
        };

        [MenuItem("Tinker/Field/Build Bonfires")]
        public static void BuildMenu()
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null) { Debug.LogWarning("[BonfireBuilder] Terrain がありません。"); return; }
            Build(terrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Bonfires");

            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(7));
            var list = new List<Bonfire>();
            foreach (var (name, x, z) in Sites)
            {
                Vector3 p = ctx.Ground(new Vector3(x, 0f, z));
                list.Add(BuildOne(ctx, root, name, p, envLayer));
            }

            // 1 周の流れの窓口（無ければ作る）。灯火台の一覧を登録する。
            var flow = GameObject.Find(FlowName);
            if (flow == null)
            {
                flow = new GameObject(FlowName);
                Undo.RegisterCreatedObjectUndo(flow, "Build Bonfires");
            }
            var config = flow.GetComponent<GameFlowConfig>();
            if (config == null) config = flow.AddComponent<GameFlowConfig>();
            if (flow.GetComponent<GameFlowView>() == null) flow.AddComponent<GameFlowView>();
            var so = new SerializedObject(config);
            var arr = so.FindProperty("_bonfires");
            arr.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            so.ApplyModifiedProperties();

            Debug.Log($"[BonfireBuilder] 灯火台を {list.Count} 基置きました。");
        }

        internal static Bonfire BuildOne(BossArenaBuilder.Ctx ctx, Transform parent, string name, Vector3 p, int envLayer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.right)); // 道から離れる向き

            // 台座（低い石の円卓風の角ブロック）と、結晶を支える短い柱 4 本。
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, p, new Vector3(1.6f, 0.35f, 1.6f), go.transform);
            var glows = new List<Renderer>();
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.55f + Vector3.up * 0.35f;
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, q, new Vector3(0.2f, 0.75f, 0.2f), go.transform);
                // 柱の内側に光の溝
                Vector3 inward = (p - q); inward.y = 0f; inward.Normalize();
                glows.Add(BossArenaBuilder.AddGlowStrip(go.transform, q + Vector3.up * 0.4f + inward * 0.11f, new Vector3(0.05f, 0.5f, 0.05f)));
            }

            // 浮かぶ結晶（Cube を 45° 傾けて縦に伸ばす）。
            var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crystal.name = "Crystal";
            Object.DestroyImmediate(crystal.GetComponent<BoxCollider>());
            crystal.transform.SetParent(go.transform, true);
            crystal.transform.position = p + Vector3.up * 1.15f;
            crystal.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            crystal.transform.localScale = new Vector3(0.28f, 0.5f, 0.28f);
            var cr = crystal.GetComponent<MeshRenderer>();
            BossArenaBuilder.SetupGlowRenderer(cr, BossArenaBuilder.GlowMaterial(BossArenaBuilder.GlowMaterialPath, 0f));
            glows.Add(cr);

            // 光（灯ると明るくなる）。
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, true);
            lightGo.transform.position = p + Vector3.up * 1.3f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.4f, 0.85f, 1f);
            light.range = 8f;
            light.shadows = LightShadows.None;

            // 立ち上る光の粒（灯っている間だけ）。
            var flame = BuildSparks(go.transform, p + Vector3.up * 0.9f);

            if (envLayer >= 0)
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            }

            var bonfire = go.AddComponent<Bonfire>();
            var so = new SerializedObject(bonfire);
            so.FindProperty("_light").objectReferenceValue = light;
            so.FindProperty("_flame").objectReferenceValue = flame;
            var g = so.FindProperty("_glows");
            g.arraySize = glows.Count;
            for (int i = 0; i < glows.Count; i++) g.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            so.ApplyModifiedProperties();
            return bonfire;
        }

        static ParticleSystem BuildSparks(Transform parent, Vector3 position)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // 上向きに放出
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.95f, 1f), new Color(1f, 1f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var emission = ps.emission;
            emission.rateOverTime = 18f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.8f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SparkMaterialPath);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }
    }
}

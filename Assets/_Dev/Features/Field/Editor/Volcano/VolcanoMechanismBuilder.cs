using System.Collections.Generic;
using TinkerTinker.Volcano;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章② の仕掛けの組み立て（決定的・何度実行しても同じ結果）：炉の火の祭壇 3 基と下への扉 3 枚、炉の鼓動で上下する溶岩だまり 6 つ
    /// （層 1〜3 の祭壇の手前＋祭壇の無い最後の関門 3 つ）、炉心の祭壇の目印、言伝。メニュー <c>Tinker/Chapter6/Build Volcano Scene</c> の最後にも呼ばれる。
    ///
    /// 【扉が道をふさぐ理由】扉の当たり判定は道の幅より 12m 広い見えない壁。道の外は 5m の縁で溶岩の湖へ落ちる崖なので、回り込めない。
    ///   層ごとの扉は「その層から下へ降りる道」の中ほど（VolcanoLayout.FurnaceAltars の DoorPos）にある。
    /// </summary>
    public static class VolcanoMechanismBuilder
    {
        public const string RootName = "VolcanoMechanisms";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";

        static Material _stone, _iron, _glow, _lava, _spark, _flameSheet;
        static int _envLayer;

        [MenuItem("Tinker/Chapter6/Build Volcano Mechanisms")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != VolcanoBuilder.ScenePath) { Debug.LogWarning("[VolcanoMechanismBuilder] 第 6 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>言伝（置き場所の xz と本文）。ルールは 1 つだけ（祭壇で ↑ / G → 溶岩が引いたまま・扉が開く）を平易に。</summary>
        internal static HintMessageBuilder.Spec[] Hints()
        {
            var altar1 = VolcanoLayout.FurnaceAltars[0].Pos;
            var altar2 = VolcanoLayout.FurnaceAltars[1].Pos;
            var hints = new List<HintMessageBuilder.Spec>
            {
                new HintMessageBuilder.Spec(altar1.x - 4.5f, altar1.z + 5f, "各層の拠点を制圧すると、下層への封印の門が自動で開く"),
                new HintMessageBuilder.Spec(altar2.x + 4.5f, altar2.z - 5f, "敵を薙ぎ払って強化を重ね、最深部の炉心の祭壇へ降りよう"),
            };
            // どの組み立てメニューから作り直しても、第6章の言伝を同じ一覧で残す。
            hints.AddRange(VolcanoExtrasBuilder.EncounterHints());
            return hints.ToArray();
        }

        public static void Build(Terrain terrain, int envLayer)
        {
            _envLayer = envLayer < 0 ? 0 : envLayer;
            Physics.SyncTransforms();
            _stone = ToonProp("VolcanoBasalt", new Color(0.096f, 0.075f, 0.080f), new Color(0.055f, 0.028f, 0.027f));
            _iron = ToonProp("VolcanoFurnaceIron", new Color(0.21f, 0.16f, 0.14f), new Color(0.09f, 0.05f, 0.036f));
            _glow = MaterialAsset("VolcanoFurnaceGlow", "Tinker/AncientGlow");
            _glow.SetColor("_Color", new Color(2.3f, 0.85f, 0.18f));
            AssetDatabase.SaveAssetIfDirty(_glow);
            _lava = LavaMaterial(pool: true);
            _spark = AssetDatabase.LoadAssetAtPath<Material>(Mat + "SparkParticle.mat");
            _flameSheet = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/Features/Perks/Resources/BuildAura/FlameSheet.mat");

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            var cfg = root.gameObject.AddComponent<VolcanoConfig>();

            // 祭壇の 2 秒溜めギミックは廃止し、各層の拠点制圧で自動で下層門が開くノンストップ進行へ統一。
            var doors = new List<VolcanoDoor>();
            foreach (var f in VolcanoLayout.FurnaceAltars)
            {
                doors.Add(BuildDoor(Group(root, "Door_" + f.Layer), f.Layer, f.DoorName));
            }
            cfg.Altars = System.Array.Empty<VolcanoAltar>();
            cfg.Doors = doors.ToArray();

            // 道の途中の円盤溶岩だまりは分かりにくくテンポを削ぐため撤去し、炉の底の溶岩湖と祭壇・扉のシンプルな進行に整理。
            cfg.Pools = System.Array.Empty<VolcanoLavaPool>();

            var core = new GameObject("CoreAltar").transform;
            core.SetParent(root, false);
            core.position = VolcanoLayout.AltarCenter + new Vector3(0f, VolcanoLayout.AltarY, 0f);
            cfg.CoreAltar = core;
            cfg.CoreRadius = 24f;
            cfg.LakeLevel = VolcanoLayout.LavaLevel;
            var sea = GameObject.Find("LavaSea");
            if (sea != null && sea.TryGetComponent<Renderer>(out var seaRenderer))
            {
                seaRenderer.sharedMaterial = LavaMaterial(pool: false);
                cfg.LakeVisual = seaRenderer;
            }

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = _envLayer;
            // 扉の当たり判定は Default のままでよい（プレイヤーの CharacterController はどの層とも当たる）が、他の物と同じく Environment に統一した。

            RegisterInScope(cfg);
            HintMessageBuilder.Build(Hints());
            Physics.SyncTransforms();
            Debug.Log($"[VolcanoMechanismBuilder] 祭壇 {cfg.Altars.Length}・扉 {doors.Count}・溶岩だまり {cfg.Pools.Length} を組みました。");
        }

        // 章専用の材質だけを作成・更新する。再実行しても参照先の GUID は維持される。
        static Material MaterialAsset(string name, string shaderName)
        {
            string path = Mat + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.InvalidOperationException("シェーダーが見つかりません：" + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material ToonProp(string name, Color color, Color rim)
        {
            var material = MaterialAsset(name, "Tinker/MarshProp");
            material.SetColor("_Color", color);
            material.SetColor("_RimColor", rim);
            material.SetColor("_ShadowFloor", new Color(0.13f, 0.10f, 0.10f));
            material.SetFloat("_RampSoftness", 0.035f);
            material.SetFloat("_WindStrength", 0f);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        internal static Material LavaMaterial(bool pool)
        {
            var material = MaterialAsset(pool ? "VolcanoBasinToonLava" : "VolcanoSeaToonLava", "Tinker/ToonLava");
            material.SetFloat("_RimMask", pool ? 1f : 0f);
            material.SetFloat("_NoiseScale", pool ? 0.75f : 0.34f);
            material.SetFloat("_EdgeDepth", pool ? 0.24f : 0.7f);
            material.SetFloat("_WaveHeight", pool ? 0.035f : 0.09f);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        /// <summary>真上から光線を落として一番上の面（地形・建物）の高さ。</summary>
        static float Top(float x, float z)
        {
            int mask = LayerMask.GetMask("Default", "Environment");
            if (Physics.Raycast(new Vector3(x, 120f, z), Vector3.down, out var hit, 300f, mask, QueryTriggerInteraction.Ignore)) return hit.point.y;
            var t = Terrain.activeTerrain;
            return t != null ? t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y : 0f;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material m, bool keepCollider = false)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static Renderer LocalBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material material)
        {
            var obj = Prim(PrimitiveType.Cube, parent, name, parent.TransformPoint(localPos), size, material);
            obj.transform.localRotation = Quaternion.identity;
            return obj.GetComponent<Renderer>();
        }

        // ================================================================ 炉の火の祭壇

        static VolcanoAltar BuildAltar(Transform root, int layer, Vector3 want)
        {
            float y = Top(want.x, want.z);
            var p = new Vector3(want.x, y, want.z);
            // 当たり判定を持つ最下段は従来と同じ大きさと高さ。上は石組みと、内側がくぼんだ鉄の火皿。
            Prim(PrimitiveType.Cylinder, root, "Base", p + Vector3.up * 0.3f, new Vector3(3.2f, 0.3f, 3.2f), _stone, keepCollider: true);
            Prim(PrimitiveType.Cube, root, "StoneStep", p + Vector3.up * 0.8f, new Vector3(2.1f, 0.42f, 2.1f), _stone);
            Prim(PrimitiveType.Cube, root, "StonePier", p + Vector3.up * 1.48f, new Vector3(1.18f, 1.2f, 1.18f), _stone);
            Prim(PrimitiveType.Cylinder, root, "IronFoot", p + Vector3.up * 2.08f, new Vector3(1.25f, 0.17f, 1.25f), _iron);
            Prim(PrimitiveType.Cylinder, root, "Bowl", p + Vector3.up * 2.30f, new Vector3(1.86f, 0.13f, 1.86f), _iron);
            for (int i = 0; i < 12; i++)
            {
                var rot = Quaternion.Euler(0f, i * 30f, 0f);
                var lip = Prim(PrimitiveType.Cube, root, "BowlLip", p + Vector3.up * 2.53f + rot * Vector3.forward * 0.91f,
                    new Vector3(0.50f, 0.28f, 0.18f), _iron);
                lip.transform.rotation = rot;
            }
            var glows = new List<Renderer>();
            for (int i = 0; i < 3; i++)
            {
                var coal = Prim(PrimitiveType.Sphere, root, "Ember", p + new Vector3((i - 1) * 0.33f, 2.48f, i % 2 * 0.24f - 0.12f),
                    new Vector3(0.44f, 0.24f, 0.38f), _glow);
                glows.Add(coal.GetComponent<MeshRenderer>());
            }
            var lg = new GameObject("Light").transform;
            lg.SetParent(root, false);
            lg.position = p + Vector3.up * 3.3f;
            var light = lg.gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.range = 10f; light.intensity = 0.5f; light.shadows = LightShadows.None;
            light.color = new Color(1f, 0.5f, 0.2f);

            // 既存の炎のコマ絵を使う。素材がない場合は火の粉で状態を伝える。
            var fg = new GameObject("Flames");
            fg.transform.SetParent(root, false);
            fg.transform.position = p + Vector3.up * 2.6f;
            var ps = fg.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = 1.1f; main.startSpeed = 1.6f; main.startSize = 0.55f;
            main.startColor = new Color(1f, 0.55f, 0.15f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = 0f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 14f; shape.radius = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(1f, 0.1f)));
            var pr = fg.GetComponent<ParticleSystemRenderer>();
            bool hasFlame = _flameSheet != null && _flameSheet.mainTexture != null
                && _flameSheet.mainTexture != Texture2D.whiteTexture;
            if (hasFlame)
            {
                pr.sharedMaterial = _flameSheet;
                pr.pivot = new Vector3(0f, 0.44f, 0f);
                main.startSpeed = 0.55f;
                main.startSize3D = true;
                main.startColor = Color.white;
                shape.radius = 0.32f;
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 16;
                sheet.numTilesY = 5;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            }
            else if (_spark != null) pr.sharedMaterial = _spark;
            ps.Play();

            var altar = root.gameObject.AddComponent<VolcanoAltar>();
            altar.Configure(layer, glows.ToArray(), light, ps, hasFlame);
            MoveRootKeepingChildren(root, p); // 位置は台座の中心（Interact の距離判定に使う）
            return altar;
        }

        /// <summary>子のワールド位置を保ったままルートを動かす（子は絶対位置で置いてあるため）。</summary>
        static void MoveRootKeepingChildren(Transform root, Vector3 p)
        {
            var kids = new List<Transform>();
            foreach (Transform t in root) kids.Add(t);
            var saved = new List<(Vector3 pos, Quaternion rot)>();
            foreach (var k in kids) saved.Add((k.position, k.rotation));
            root.position = p;
            for (int i = 0; i < kids.Count; i++) kids[i].SetPositionAndRotation(saved[i].pos, saved[i].rot);
        }

        // ================================================================ 下への扉

        static VolcanoDoor BuildDoor(Transform root, int layer, string hookName)
        {
            // 位置と向きは道の上の点（FurnaceAltars の DoorPos）と、その前後の点から決める。
            var f = VolcanoLayout.FurnaceAltars[layer - 1];
            string pathName = layer == 1 ? "炉の回廊から溶鉄の工房へ" : layer == 2 ? "溶鉄の工房から冷えた広場へ" : "冷えた広場から昇降坑へ";
            float halfWidth = layer == 3 ? 3.5f : 4f;
            Vector3 ahead = VolcanoLayout.PathPoint(pathName, 0.52f) - VolcanoLayout.PathPoint(pathName, 0.48f);
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(ahead, Vector3.up);
            float y = Top(f.DoorPos.x, f.DoorPos.z);
            Vector3 c = new Vector3(f.DoorPos.x, y, f.DoorPos.z);
            float w = halfWidth * 2f + 0.8f;
            var frame = Group(root, "BasaltFrame");
            frame.SetPositionAndRotation(c, rot);

            // 柱は石の目地と段を見せ、梁の下を一段内側へ出して角を落とす。
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (w * 0.5f + 0.63f);
                LocalBox(frame, "Foot", new Vector3(x, 0.45f, 0f), new Vector3(2.1f, 0.9f, 2.5f), _stone);
                for (int row = 0; row < 5; row++)
                    LocalBox(frame, "BasaltBlock", new Vector3(x, 1.55f + row * 1.32f, 0f),
                        new Vector3(row % 2 == 0 ? 1.58f : 1.40f, 1.29f, 2.05f), _stone);
                LocalBox(frame, "Shoulder", new Vector3(x - side * 0.24f, 7.30f, 0f), new Vector3(2.0f, 0.75f, 2.3f), _stone);
                LocalBox(frame, "Capital", new Vector3(x - side * 0.48f, 7.92f, 0f), new Vector3(2.25f, 0.55f, 2.5f), _stone);
            }
            LocalBox(frame, "Lintel", new Vector3(0f, 8.57f, 0f), new Vector3(w + 3f, 1.05f, 2.6f), _stone);
            LocalBox(frame, "Crown", new Vector3(0f, 9.22f, 0f), new Vector3(w + 2.1f, 0.32f, 2.25f), _stone);

            // 沈むのは鉄の戸板だけ。溝は黒い下地を見せ、鉄の補強板で細く縁取る。
            var visual = Group(root, "Visual");
            visual.SetPositionAndRotation(c, rot);
            LocalBox(visual, "IronSlab", new Vector3(0f, 3.6f, 0f), new Vector3(w, 7.2f, 1.24f), _iron);
            var grooves = new List<Renderer>();
            foreach (float face in new[] { -1f, 1f })
            {
                foreach (float height in new[] { 0.65f, 6.55f })
                    LocalBox(visual, "IronBrace", new Vector3(0f, height, face * 0.70f), new Vector3(w, 0.52f, 0.26f), _stone);
                for (int i = -2; i <= 2; i++)
                {
                    float x = i * w / 6f;
                    float h = 4.9f - 0.58f * Mathf.Abs(i);
                    LocalBox(visual, "GrooveBed", new Vector3(x, 3.6f, face * 0.642f), new Vector3(0.36f, h + 0.28f, 0.05f), _stone);
                    grooves.Add(LocalBox(visual, "HeatGroove", new Vector3(x, 3.6f, face * 0.68f), new Vector3(0.12f, h, 0.02f), _glow));
                }
            }

            // 見えない壁：道の幅より 12m 広い（崖の縁の細い所を回り込まれない）。床の 2m 下から 12m 上まで。
            var blockGo = new GameObject("Blocker");
            blockGo.transform.SetParent(root, false);
            blockGo.transform.SetPositionAndRotation(c + Vector3.up * 5f, rot);
            var box = blockGo.AddComponent<BoxCollider>();
            box.size = new Vector3(halfWidth * 2f + 12f, 14f, 1.6f);

            var show = new GameObject("Showcase").transform;
            show.SetParent(root, false);
            show.position = c + Vector3.up * 3.5f;
            var door = root.gameObject.AddComponent<VolcanoDoor>();
            door.Configure(layer, visual, new Collider[] { box }, show, 11f, grooves.ToArray());
            return door;
        }

        // ================================================================ 溶岩だまり

        static VolcanoLavaPool BuildPool(Transform root, int layer, Vector3 want, float radius)
        {
            float y = Top(want.x, want.z);
            root.position = new Vector3(want.x, y, want.z);
            var surface = VolcanoPoolMesh.Build(root, radius, _lava, _stone, Top);
            surface.gameObject.SetActive(false);
            var lg = new GameObject("Light").transform;
            lg.SetParent(root, false);
            var light = lg.gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.range = 14f; light.intensity = 0f; light.shadows = LightShadows.None;
            light.color = new Color(1f, 0.45f, 0.15f);
            light.enabled = false;
            var pool = root.gameObject.AddComponent<VolcanoLavaPool>();
            pool.Configure(layer, radius, y, surface, light, surface.GetComponent<Renderer>());
            return pool;
        }

        static void RegisterInScope(VolcanoConfig cfg)
        {
            var scope = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerControllerScope>();
            if (scope == null) { Debug.LogWarning("[VolcanoMechanismBuilder] PlayerControllerScope が見つかりません。"); return; }
            var so = new SerializedObject(scope);
            so.FindProperty("_volcano").objectReferenceValue = cfg;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(scope);
        }
    }
}

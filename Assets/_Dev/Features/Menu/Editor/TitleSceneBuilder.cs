using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TinkerTinker.Menu.EditorTools
{
    /// <summary>
    /// タイトル画面のシーン（Title.unity）を組み立て、ゲームのシーン（第 1 章・祠）にポーズメニューを足す。
    /// メニュー <c>Tinker/Menu/Build Title And Pause</c>。何度実行しても同じ結果（タイトルのシーンは作り直す）。
    ///
    /// 【タイトルの背景】「夜空の下の灯火の祭壇」：拠点の楔と同じ部品（2 段の台座・浮かぶ結晶・空への光の柱・地面の光る輪・
    ///   欠けた石柱の輪）をシアン（祓われた青い光）で。空・霧・環境光・月明かり・ポスト（Bloom など）は第 1 章のシーンの今の
    ///   設定を写す＝時間帯を変えればタイトルも同じ空になる（作り直しで反映）。カメラ（TitleCamera）は祭壇の周りをゆっくり回る。
    /// 【ポーズメニュー】第 1 章（Dev.unity）と祠（Hub.unity）に `PauseMenu`（PauseMenuView）が無ければ足す。
    /// 【ビルド設定】タイトルを 0 番目に（ビルドしたゲームはタイトルから始まる）。エディタでは今まで通り好きなシーンから Play できる。
    /// </summary>
    public static class TitleSceneBuilder
    {
        const string DevScene = "Assets/_Dev/Scenes/Dev.unity";
        const string HubScene = "Assets/_Dev/Scenes/Hub.unity";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string Meshes = "Assets/_Dev/Features/Grunt/Meshes/";
        const string LibraryPath = "Assets/_Dev/Features/Audio/Data/SoundLibrary.asset";
        static readonly Color Cyan = new Color(0.3f, 1.6f, 2.4f);

        [MenuItem("Tinker/Menu/Build Title And Pause")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // 1. 第 1 章のシーンから空・霧・環境光・月明かり・ポストの設定を写し取る。
            EditorSceneManager.OpenScene(DevScene, OpenSceneMode.Single);
            var look = CaptureLook();
            AddPauseMenu();
            EditorSceneManager.SaveOpenScenes();

            if (System.IO.File.Exists(HubScene))
            {
                EditorSceneManager.OpenScene(HubScene, OpenSceneMode.Single);
                AddPauseMenu();
                EditorSceneManager.SaveOpenScenes();
            }

            // 2. タイトルのシーンを作る。
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ApplyLook(look);
            BuildBackdrop();
            BuildSystems();
            EditorSceneManager.SaveScene(scene, MenuTexts.TitleScenePath);

            // 3. ビルド設定：タイトルを先頭に。
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(MenuTexts.TitleScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != MenuTexts.TitleScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();

            EditorSceneManager.OpenScene(DevScene, OpenSceneMode.Single);
            Debug.Log("[TitleSceneBuilder] タイトル画面（Title.unity）を作り、第 1 章・祠にポーズメニューを足しました。");
        }

        // ---------------------------------------------------------------- 第 1 章の見た目を写す

        sealed class Look
        {
            public Material Skybox;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogDensity;
            public AmbientMode AmbientMode;
            public Color Sky, Equator, Ground;
            public Quaternion SunRotation = Quaternion.Euler(35f, 200f, 0f);
            public Color SunColor = new Color(0.7f, 0.8f, 1f);
            public float SunIntensity = 0.55f;
            public VolumeProfile Profile;
        }

        static Look CaptureLook()
        {
            var l = new Look
            {
                Skybox = RenderSettings.skybox,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogDensity = RenderSettings.fogDensity,
                AmbientMode = RenderSettings.ambientMode,
                Sky = RenderSettings.ambientSkyColor,
                Equator = RenderSettings.ambientEquatorColor,
                Ground = RenderSettings.ambientGroundColor,
            };
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                l.SunRotation = light.transform.rotation;
                l.SunColor = light.color;
                l.SunIntensity = light.intensity;
                break;
            }
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isGlobal && v.sharedProfile != null && AssetDatabase.Contains(v.sharedProfile)) { l.Profile = v.sharedProfile; break; }
            return l;
        }

        static void ApplyLook(Look l)
        {
            RenderSettings.skybox = l.Skybox;
            RenderSettings.fog = l.Fog;
            RenderSettings.fogMode = l.FogMode;
            RenderSettings.fogColor = l.FogColor;
            RenderSettings.fogDensity = l.FogDensity * 1.6f; // 祭壇の外の地面の端を霧で隠す
            RenderSettings.ambientMode = l.AmbientMode;
            RenderSettings.ambientSkyColor = l.Sky;
            RenderSettings.ambientEquatorColor = l.Equator;
            RenderSettings.ambientGroundColor = l.Ground;

            var sun = new GameObject("Moon").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = l.SunRotation;
            sun.color = l.SunColor;
            sun.intensity = l.SunIntensity;
            sun.shadows = LightShadows.Soft;

            if (l.Profile != null)
            {
                var vol = new GameObject("Global Volume").AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = l.Profile;
            }
        }

        // ---------------------------------------------------------------- 背景（灯火の祭壇）

        static void BuildBackdrop()
        {
            var root = new GameObject("Altar").transform;
            var stone = CopyMaterial("BaseCampStone", "TitleStone", "_GlowColor", Cyan);
            var glow = CopyMaterial("BaseCampGlow", "TitleGlow", "_GlowColor", Cyan);
            var beam = CopyMaterial("BaseCampBeam", "TitleBeam", "_Color", new Color(0.35f, 1.1f, 1.8f));

            // 地面：暗い石の円盤（祭壇の床）＋外の暗い地面（霧で消える）。
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(root, false);
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            floor.transform.SetParent(root, false);
            floor.transform.localScale = new Vector3(19f, 0.08f, 19f);
            floor.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = stone;

            Part(root, "Pedestal", Mesh("Camp_PedestalBase"), stone, new Vector3(0f, 0.08f, 0f), Quaternion.identity);
            Part(root, "Column", Mesh("Camp_PedestalColumn"), stone, new Vector3(0f, 0.58f, 0f), Quaternion.Euler(0f, 45f, 0f));
            var crystal = Part(root, "Keystone", Mesh("Camp_Crystal"), glow, new Vector3(0f, 3.2f, 0f), Quaternion.identity);
            crystal.transform.localScale = Vector3.one * 1.4f;
            crystal.gameObject.AddComponent<MachineFloat>().Configure(Vector3.up, 25f, 0.15f, 0.3f);
            var beamR = Part(root, "Beam", Mesh("Camp_Beam"), beam, new Vector3(0f, 2.2f, 0f), Quaternion.identity);
            beamR.shadowCastingMode = ShadowCastingMode.Off;
            var ring = Part(root, "Ring", Mesh("Camp_Ring"), glow, new Vector3(0f, 0.14f, 0f), Quaternion.Euler(90f, 0f, 0f));
            ring.shadowCastingMode = ShadowCastingMode.Off;

            // 欠けた石柱の輪（2 重）。外側ほど高い＝祭壇を囲む遺跡。
            var rnd = new System.Random(7);
            for (int ringIndex = 0; ringIndex < 2; ringIndex++)
            {
                int count = ringIndex == 0 ? 12 : 16;
                float radius = ringIndex == 0 ? 8f : 13f;
                for (int k = 0; k < count; k++)
                {
                    if (rnd.NextDouble() < 0.25) continue;
                    float a = (k + (float)rnd.NextDouble() * 0.3f) / count * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    var rot = Quaternion.Euler((float)(rnd.NextDouble() * 8 - 4), (float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 8 - 4));
                    var post = Part(root, $"Post_{ringIndex}_{k:00}", Mesh("Camp_Post"), stone, p, rot);
                    float h = ringIndex == 0 ? Mathf.Lerp(0.8f, 1.8f, (float)rnd.NextDouble()) : Mathf.Lerp(2.5f, 5.5f, (float)rnd.NextDouble());
                    post.transform.localScale = new Vector3(ringIndex == 0 ? 1f : 1.6f, h, ringIndex == 0 ? 1f : 1.6f);
                }
            }

            // 結晶の灯り。
            var light = new GameObject("CrystalLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = new Vector3(0f, 3.4f, 0f);
            light.type = LightType.Point;
            light.color = new Color(0.4f, 0.85f, 1f);
            light.range = 18f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;

            // 舞い上がる光の粒（灯火の粉）。
            var embersGo = new GameObject("Embers");
            embersGo.transform.SetParent(root, false);
            embersGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            var ps = embersGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.9f, 1f, 0.9f), new Color(1f, 0.85f, 0.5f, 0.8f));
            main.gravityModifier = -0.03f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 9f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = embersGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mat + "SparkParticle.mat");
        }

        static void BuildSystems()
        {
            var camGo = new GameObject("TitleCamera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.farClipPlane = 600f;
            cam.allowHDR = true;
            var urp = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            camGo.AddComponent<TitleCamera>();
            camGo.transform.position = new Vector3(0f, 6f, 14f);
            camGo.transform.LookAt(new Vector3(0f, 6f, 0f));

            var audio = new GameObject("Audio");
            var sound = audio.AddComponent<TinkerTinker.Audio.SoundSystem>();
            var so = new SerializedObject(sound);
            so.FindProperty("_library").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TinkerTinker.Audio.SoundLibrary>(LibraryPath);
            so.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("Title").AddComponent<TitleView>();
            new GameObject("TitleScope").AddComponent<TitleScope>();
        }

        // ---------------------------------------------------------------- ポーズメニュー

        static void AddPauseMenu()
        {
            if (Object.FindAnyObjectByType<PauseMenuView>(FindObjectsInactive.Include) != null) return;
            new GameObject("PauseMenu").AddComponent<PauseMenuView>();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        // ---------------------------------------------------------------- 道具

        static Mesh Mesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(Meshes + name + ".asset");

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>拠点のマテリアルを複製して、光の色だけシアンに（拠点は状態で色を変えるので、元は触らない）。</summary>
        static Material CopyMaterial(string source, string name, string colorProperty, Color color)
        {
            string path = Mat + name + ".mat";
            var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + source + ".mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            else if (src != null) m.CopyPropertiesFromMaterial(src);
            if (m.HasProperty(colorProperty)) m.SetColor(colorProperty, color);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GroundMaterial()
        {
            string path = Mat + "TitleGround.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.05f, 0.08f, 0.07f));
            m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

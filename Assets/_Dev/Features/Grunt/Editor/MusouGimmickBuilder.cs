using TinkerTinker.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 第 2〜6 章のシーンへ「無双・戦場ギミック（MusouGimmickProp）」を決定的に配置するエディタツール。
    /// 既存の ToonScapes プロップ（石灯籠・木箱・壺・石鉢・木柱）を組み合わせて世界観へ馴染ませ、
    /// 足元に「斬って発動」を示す薄い光の輪を添える。何度実行しても同じ結果になる。
    /// </summary>
    public static class MusouGimmickBuilder
    {
        const string RootName = "MusouGimmicks";
        const string Props = "Assets/ToonScapes/Spring Isles/Prefabs/Props/";
        const string PotPrefab = Props + "Ornamental Props/TSI_Pot_01A.prefab";
        const string CratePrefab = Props + "Wood Props/TSI_Wood_Crate_02A.prefab";
        const string LanternPrefab = Props + "Ornamental Props/TSI_Stone_Lantern_01A_Rope.prefab";
        const string PillarPrefab = Props + "Wood Props/TSI_Wood_Pillar_01A.prefab";
        const string BasinPrefab = Props + "Zen Garden Props/TSI_Stone_Basin_01A.prefab";

        static readonly Vector2[] Ch4BellSpots =
        {
            new Vector2(-10f, -142f), new Vector2(10f, -154f), // エリア 1（南の密林参道）
            new Vector2(-74f, -44f), new Vector2(-90f, -60f),  // エリア 2（西の廃塔前の広場）
            new Vector2(56f, -62f), new Vector2(72f, -78f),    // エリア 3（東の僧院・大伽藍前庭）
        };

        static readonly Vector2[] Ch4GuideLanternSpots =
        {
            new Vector2(-35f, -108f), new Vector2(-62f, -78f), // 参道→西の廃塔前
            new Vector2(-40f, -64f), new Vector2(0f, -66f), new Vector2(36f, -70f), // 西の廃塔→東の僧院前庭
            new Vector2(32f, -38f), new Vector2(0f, -12f), new Vector2(0f, 10f), new Vector2(0f, 42f), // 東の僧院→跳ね橋→中庭
            new Vector2(-18f, 74f), new Vector2(0f, 88f), new Vector2(0f, 112f),
            new Vector2(0f, 136f), new Vector2(0f, 160f),
        };

        [MenuItem("Tinker/Musou/Setup Chapter 4 Gimmicks")]
        public static void SetupChapter4Only()
        {
            string start = EditorSceneManager.GetActiveScene().path;
            PlaceInScene("Assets/_Dev/Scenes/Chapter4_Jungle.unity", MusouGimmickKind.TempleBell, Ch4BellSpots);
            PlaceGuideLanterns("Assets/_Dev/Scenes/Chapter4_Jungle.unity", Ch4GuideLanternSpots);
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        [MenuItem("Tinker/Musou/Setup Chapter Gimmicks (Ch2-Ch6)")]
        public static void SetupAll()
        {
            string start = EditorSceneManager.GetActiveScene().path;

            // 第 2 章：各広場（埠頭・造船所・倉庫街）のど真ん中と動線上に 9 基配置し、戦っているだけで自然に目に入るようにする。
            PlaceInScene("Assets/_Dev/Scenes/Chapter2_Harbor.unity", MusouGimmickKind.HarborBarrel, new[]
            {
                new Vector2(-2f, -34f), new Vector2(5f, -27f), new Vector2(-7f, -40f),
                new Vector2(58f, -24f), new Vector2(66f, -19f), new Vector2(55f, -30f),
                new Vector2(-62f, -24f), new Vector2(-70f, -19f), new Vector2(-59f, -30f),
            });

            PlaceInScene("Assets/_Dev/Scenes/Chapter3_Marsh.unity", MusouGimmickKind.MarshLantern, new[]
            {
                new Vector2(-18f, -36f), new Vector2(20f, -18f), new Vector2(-4f, 6f),
                new Vector2(-104f, -12f), new Vector2(-118f, 4f), // エリア 2（白骨の森）の霧払いの灯
                new Vector2(44f, -22f), new Vector2(64f, -32f),   // エリア 3（東の浮島〜水車場前）の霧払いの灯
            });

            PlaceInScene("Assets/_Dev/Scenes/Chapter4_Jungle.unity", MusouGimmickKind.TempleBell, Ch4BellSpots);

            PlaceInScene("Assets/_Dev/Scenes/Chapter5_Fortress.unity", MusouGimmickKind.FortressRod, new[]
            {
                new Vector2(10f, -90f), new Vector2(28f, -100f),
                new Vector2(-82f, -48f), new Vector2(-96f, -60f),
                new Vector2(92f, -62f), new Vector2(106f, -72f),
            });

            PlaceInScene("Assets/_Dev/Scenes/Chapter6_Volcano.unity", MusouGimmickKind.VolcanoGeyser, new[]
            {
                new Vector2(-66f, -16f), new Vector2(-76f, -32f),
                new Vector2(-34f, 46f), new Vector2(-48f, 58f),
                new Vector2(46f, 54f), new Vector2(60f, 64f),
            });

            // 第 3 章（霧の湿地）と第 4 章（中ボス→祭壇の長い道中）へ「導きの灯列」を配置して迷子を防ぐ。
            PlaceGuideLanterns("Assets/_Dev/Scenes/Chapter3_Marsh.unity", new[]
            {
                new Vector2(-4f, -112f), new Vector2(2f, -84f), new Vector2(-8f, -54f),
                new Vector2(-44f, -32f), new Vector2(-72f, -16f), new Vector2(-96f, -8f), // 白骨の森への導き灯列
                new Vector2(24f, -22f), new Vector2(54f, -28f), new Vector2(82f, -38f),
                new Vector2(111f, -18f), new Vector2(115f, 12f), new Vector2(112f, 44f), new Vector2(107f, 76f),
                new Vector2(84f, 108f), new Vector2(56f, 122f), new Vector2(26f, 134f),
            });
            PlaceGuideLanterns("Assets/_Dev/Scenes/Chapter4_Jungle.unity", Ch4GuideLanternSpots);

            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
            Debug.Log("[MusouGimmickBuilder] 第 2〜6 章の戦場ギミック配置＋第 3・4 章の導き灯列をすべて完了しました。");
        }

        static void PlaceGuideLanterns(string scenePath, Vector2[] points)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return;

            const string guideRootName = "MusouGuideLanterns";
            var old = GameObject.Find(guideRootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(guideRootName);

            var lanternPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LanternPrefab);
            var glowMat = SaveOrLoadMat("Assets/_Dev/Features/Grunt/Data/GimmickMats/GuideLantern_Glow.mat", new Color(2.6f, 1.9f, 0.55f), true);
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 pos = new Vector3(points[i].x, 0f, points[i].y);
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;
                var go = new GameObject($"GuideLantern_{i + 1}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;

                if (lanternPrefab != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(lanternPrefab, go.transform);
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localScale = Vector3.one * 0.9f;
                    foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                }

                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "FlameOrb";
                orb.transform.SetParent(go.transform, false);
                orb.transform.localPosition = new Vector3(0f, 1.85f, 0f);
                orb.transform.localScale = Vector3.one * 0.42f;
                Object.DestroyImmediate(orb.GetComponent<Collider>());
                orb.GetComponent<MeshRenderer>().sharedMaterial = glowMat;

                var lightGo = new GameObject("GuideLight");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.78f, 0.32f);
                light.intensity = 4.5f;
                light.range = 14f;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[MusouGimmickBuilder] {scene.name} に導き灯列を {points.Length} 基配置・保存しました。");
        }

        static void PlaceInScene(string scenePath, MusouGimmickKind kind, Vector2[] spots)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return;

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            if (hurtLayer < 0) hurtLayer = 0;

            (Color baseCol, Color readyCol, Color warnCol) = kind switch
            {
                MusouGimmickKind.HarborBarrel => (new Color(0.28f, 0.18f, 0.12f), new Color(2.4f, 0.45f, 0.18f), new Color(3.5f, 0.9f, 0.2f)),
                MusouGimmickKind.MarshLantern => (new Color(0.24f, 0.25f, 0.22f), new Color(2.2f, 1.45f, 0.4f), new Color(3.2f, 2.2f, 0.8f)),
                MusouGimmickKind.TempleBell => (new Color(0.38f, 0.34f, 0.22f), new Color(0.45f, 1.75f, 2.2f), new Color(1.2f, 2.6f, 3.0f)),
                MusouGimmickKind.FortressRod => (new Color(0.20f, 0.24f, 0.30f), new Color(1.1f, 0.65f, 2.6f), new Color(2.5f, 1.4f, 3.5f)),
                MusouGimmickKind.VolcanoGeyser => (new Color(0.16f, 0.14f, 0.14f), new Color(2.6f, 0.55f, 0.15f), new Color(3.8f, 1.1f, 0.2f)),
                _ => (Color.gray, Color.white, Color.red),
            };

            string matDir = "Assets/_Dev/Features/Grunt/Data/GimmickMats";
            if (!AssetDatabase.IsValidFolder(matDir))
            {
                System.IO.Directory.CreateDirectory(matDir);
                AssetDatabase.Refresh();
            }
            var baseMat = SaveOrLoadMat(matDir + $"/{kind}_Base.mat", baseCol, false);
            var glowMat = SaveOrLoadMat(matDir + $"/{kind}_Glow.mat", readyCol, true);

            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 pos = new Vector3(spots[i].x, 0f, spots[i].y);
                pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;
                BuildOne(root.transform, kind, $"{kind}_{i + 1}", pos, hurtLayer, baseMat, glowMat, readyCol, warnCol, i * 4.5f);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[MusouGimmickBuilder] {scene.name} に {kind} を {spots.Length} 基配置・保存しました。");
        }

        static Material SaveOrLoadMat(string path, Color color, bool emissive)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.color = color;
                if (emissive)
                {
                    existing.EnableKeyword("_EMISSION");
                    if (existing.HasProperty("_EmissionColor")) existing.SetColor("_EmissionColor", color);
                }
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = color;
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color);
            }
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static void BuildOne(Transform parent, MusouGimmickKind kind, string name, Vector3 pos, int hurtLayer,
            Material baseMat, Material glowMat, Color readyCol, Color warnCol, float phaseOffset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);

            Renderer glowRenderer;
            switch (kind)
            {
                case MusouGimmickKind.HarborBarrel:
                    // 木箱の上に火薬壺を載せ、赤く脈打つ導火結晶を添える（港の係留爆薬樽）
                    SpawnProp(body, CratePrefab, Vector3.zero, Vector3.one * 0.9f, 15f);
                    SpawnProp(body, PotPrefab, new Vector3(0f, 0.92f, 0f), Vector3.one * 1.15f, 0f);
                    glowRenderer = Part(body, PrimitiveType.Sphere, "VolatileCore", new Vector3(0f, 1.55f, 0f), new Vector3(0.45f, 0.45f, 0.45f), glowMat);
                    break;
                case MusouGimmickKind.MarshLantern:
                    // しめ縄つき石灯籠の中に琥珀の火種を灯す（斬って灯す火種灯籠）
                    SpawnProp(body, LanternPrefab, Vector3.zero, Vector3.one * 1.15f, 0f);
                    glowRenderer = Part(body, PrimitiveType.Sphere, "EmberOrb", new Vector3(0f, 1.85f, 0f), new Vector3(0.55f, 0.55f, 0.55f), glowMat);
                    break;
                case MusouGimmickKind.TempleBell:
                    // 2 本の柱と梁の門枠に吊るした古代の共振鐘＋シアン発光コア
                    SpawnProp(body, PillarPrefab, new Vector3(-0.85f, 0f, 0f), new Vector3(0.55f, 0.85f, 0.55f), 0f);
                    SpawnProp(body, PillarPrefab, new Vector3(0.85f, 0f, 0f), new Vector3(0.55f, 0.85f, 0.55f), 0f);
                    Part(body, PrimitiveType.Cube, "CrossBeam", new Vector3(0f, 2.55f, 0f), new Vector3(2.1f, 0.24f, 0.34f), baseMat);
                    glowRenderer = Part(body, PrimitiveType.Cylinder, "BellCore", new Vector3(0f, 1.55f, 0f), new Vector3(0.85f, 0.65f, 0.85f), glowMat);
                    break;
                case MusouGimmickKind.FortressRod:
                    // 石鉢の台座から伸びる避雷針＋3 段コイル＋紫白の放電球
                    SpawnProp(body, BasinPrefab, Vector3.zero, Vector3.one * 1.1f, 0f);
                    Part(body, PrimitiveType.Cylinder, "Mast", new Vector3(0f, 1.65f, 0f), new Vector3(0.18f, 1.55f, 0.18f), baseMat);
                    Part(body, PrimitiveType.Cylinder, "Coil1", new Vector3(0f, 1.4f, 0f), new Vector3(0.55f, 0.08f, 0.55f), glowMat);
                    Part(body, PrimitiveType.Cylinder, "Coil2", new Vector3(0f, 2.0f, 0f), new Vector3(0.45f, 0.08f, 0.45f), glowMat);
                    glowRenderer = Part(body, PrimitiveType.Sphere, "CoilTip", new Vector3(0f, 3.25f, 0f), new Vector3(0.55f, 0.55f, 0.55f), glowMat);
                    break;
                default: // VolcanoGeyser
                    // 石鉢の火口＋中に赤橙に脈打つマグマ盤
                    SpawnProp(body, BasinPrefab, Vector3.zero, new Vector3(2.0f, 0.6f, 2.0f), 0f);
                    glowRenderer = Part(body, PrimitiveType.Cylinder, "MagmaPool", new Vector3(0f, 0.32f, 0f), new Vector3(1.55f, 0.08f, 1.55f), glowMat);
                    break;
            }

            // 足元に「斬って発動」を知らせる薄い光のリング（地面から 0.08m 浮かせる）
            Part(body, PrimitiveType.Cylinder, "VisualRing", new Vector3(0f, 0.08f, 0f), new Vector3(2.8f, 0.02f, 2.8f), glowMat);

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = Vector3.up * 1.6f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = readyCol;
            light.range = 7.5f;
            light.intensity = 2.4f;

            var hitGo = new GameObject("Hurtbox");
            hitGo.transform.SetParent(go.transform, false);
            hitGo.layer = hurtLayer;
            hitGo.transform.localPosition = Vector3.up * 1.0f;
            var col = hitGo.AddComponent<SphereCollider>();
            col.radius = 1.45f;
            col.isTrigger = true;
            hitGo.AddComponent<Hurtbox>();

            var prop = go.AddComponent<MusouGimmickProp>();
            prop.Configure(kind, body, glowRenderer, light, readyCol, warnCol, phaseOffset);
        }

        static void SpawnProp(Transform parent, string prefabPath, Vector3 localPos, Vector3 scale, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = scale;
            // 戦場の移動やカメラの引っかかりを防ぐため、プロップ側の物理コライダーは外す（判定は Hurtbox のみ）。
            foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
        }

        static Renderer Part(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = scale;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            return r;
        }
    }
}

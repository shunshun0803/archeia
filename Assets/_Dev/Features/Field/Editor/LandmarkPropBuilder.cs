using System.Collections.Generic;
using TinkerTinker.Boss;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// フィールドのスカスカ感を埋め、疾走感と戦場の空気感を高める環境オブジェクト
    /// （折れた古代石柱・鉄篝火台・王国の戦旗・道標の積み石）を全 6 章へ自動配置するエディタツール。
    /// メニュー <c>Tinker/Field/Build Landmark Props (All Chapters)</c> で一括配置できる。
    /// 何度実行しても <c>LandmarkProps</c> ルートを作り直す（冪等）。
    /// </summary>
    public static class LandmarkPropBuilder
    {
        const string RootName = "LandmarkProps";
        const string AssetDir = "Assets/_Dev/Environment/Landmarks";

        enum LandmarkKind { RuinedPillar, Brazier, WarBanner, StoneCairn }

        static readonly string[] ScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        [MenuItem("Tinker/Field/Build Landmark Props (Active Scene)")]
        public static void BuildActiveScene()
        {
            int count = BuildInActiveScene();
            if (count > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[LandmarkPropBuilder] {EditorSceneManager.GetActiveScene().name}: 環境オブジェクトを {count} 個配置しました。");
            }
        }

        [MenuItem("Tinker/Field/Build Landmark Props (All Chapters)")]
        public static void BuildAllChapters()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = EditorSceneManager.GetActiveScene().path;
            foreach (var path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int count = BuildInActiveScene();
                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[LandmarkPropBuilder] {scene.name}: {count} 個配置して保存しました。");
                }
            }
            if (!string.IsNullOrEmpty(start) && System.IO.File.Exists(start))
            {
                EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
            }
        }

        public static int BuildInActiveScene()
        {
            var pillarMesh = LoadMesh($"{AssetDir}/Env_RuinedPillar.fbx");
            var brazierMesh = LoadMesh($"{AssetDir}/Env_Brazier.fbx");
            var bannerMesh = LoadMesh($"{AssetDir}/Env_WarBanner.fbx");
            var cairnMesh = LoadMesh($"{AssetDir}/Env_StoneCairn.fbx");
            if (pillarMesh == null || brazierMesh == null || bannerMesh == null || cairnMesh == null)
            {
                Debug.LogWarning("[LandmarkPropBuilder] Landmarks FBX が見つかりません。インポート後に再実行してください。");
                return 0;
            }

            var stoneMat = EnsureMaterial($"{AssetDir}/Mat_Landmark_Stone.mat", new Color(0.46f, 0.44f, 0.41f), 0.05f, 0.2f, Color.black);
            var ironMat = EnsureMaterial($"{AssetDir}/Mat_Landmark_Iron.mat", new Color(0.24f, 0.22f, 0.21f), 0.72f, 0.42f, Color.black);
            var bannerMat = EnsureMaterial($"{AssetDir}/Mat_Landmark_Banner.mat", new Color(0.58f, 0.16f, 0.14f), 0.15f, 0.25f, Color.black);
            var emberMat = EnsureMaterial($"{AssetDir}/Mat_Landmark_Ember.mat", new Color(1.0f, 0.45f, 0.12f), 0.0f, 0.4f, new Color(2.2f, 0.85f, 0.15f));
            AssetDatabase.SaveAssets();

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject(RootName);
            var arenas = Object.FindObjectsByType<BossArena>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var camps = Object.FindObjectsByType<BaseCamp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var bonfires = Object.FindObjectsByType<Bonfire>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var squads = Object.FindObjectsByType<GruntSquad>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            int seed = EditorSceneManager.GetActiveScene().name.GetHashCode() ^ 7772026;
            var rng = new System.Random(seed);
            var placed = new List<Vector3>();

            // 既存の壊せる小道具とも重ならないように距離チェック用に収集する。
            var avoid = new List<Vector3>();
            var breakables = Object.FindObjectsByType<BreakablePropView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < breakables.Length; i++) avoid.Add(breakables[i].transform.position);

            var ctx = new PlaceContext
            {
                Root = root.transform,
                Arenas = arenas,
                Rng = rng,
                Placed = placed,
                Avoid = avoid,
                PillarMesh = pillarMesh,
                BrazierMesh = brazierMesh,
                BannerMesh = bannerMesh,
                CairnMesh = cairnMesh,
                StoneMat = stoneMat,
                IronMat = ironMat,
                BannerMat = bannerMat,
                EmberMat = emberMat,
            };

            // 1. 拠点の外周：戦旗・篝火台・折れた石柱で戦場のランドマークを形成。
            foreach (var c in camps)
            {
                Vector3 pos = c.transform.position;
                for (int i = 0; i < 6; i++)
                {
                    float ang = (i * 60f + (float)rng.NextDouble() * 25f) * Mathf.Deg2Rad;
                    float dist = 11.5f + (float)rng.NextDouble() * 4.5f;
                    Vector3 p = pos + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    var kind = (i % 3) switch
                    {
                        0 => LandmarkKind.WarBanner,
                        1 => LandmarkKind.Brazier,
                        _ => LandmarkKind.RuinedPillar,
                    };
                    TryPlace(ctx, p, kind, minDist: 4.5f);
                }
            }

            // 2. 灯火台の周辺：道標の積み石と篝火台。
            foreach (var b in bonfires)
            {
                Vector3 pos = b.transform.position;
                for (int i = 0; i < 2; i++)
                {
                    float ang = (i * 180f + 40f + (float)rng.NextDouble() * 50f) * Mathf.Deg2Rad;
                    float dist = 7.5f + (float)rng.NextDouble() * 3f;
                    Vector3 p = pos + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    TryPlace(ctx, p, i == 0 ? LandmarkKind.Brazier : LandmarkKind.StoneCairn, minDist: 4.5f);
                }
            }

            // 3. 道中の部隊の脇：戦旗や折れた石柱を 1 基ずつ立てて「そこに部隊がいる」視認性を上げる。
            for (int i = 0; i < squads.Length; i++)
            {
                Vector3 pos = squads[i].transform.position;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 p = pos + new Vector3(Mathf.Cos(ang) * 7f, 0f, Mathf.Sin(ang) * 7f);
                var kind = (i % 2 == 0) ? LandmarkKind.WarBanner : LandmarkKind.RuinedPillar;
                TryPlace(ctx, p, kind, minDist: 5.5f);
            }

            // 4. 拠点・灯火台間を結ぶ沿道の両脇：疾走時に景色が気持ちよく流れるランドマーク列。
            var anchors = new List<Vector3>();
            foreach (var c in camps) anchors.Add(c.transform.position);
            foreach (var b in bonfires) anchors.Add(b.transform.position);
            for (int i = 0; i < anchors.Count; i++)
            {
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    float d = Vector3.Distance(anchors[i], anchors[j]);
                    if (d < 32f || d > 140f) continue;
                    Vector3 dir = (anchors[j] - anchors[i]);
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1f) continue;
                    dir.Normalize();
                    Vector3 right = new Vector3(-dir.z, 0f, dir.x);

                    int steps = Mathf.Clamp(Mathf.FloorToInt(d / 24f), 2, 5);
                    for (int s = 1; s < steps; s++)
                    {
                        float t = (float)s / steps;
                        float side = (s % 2 == 0 ? 1f : -1f) * (5.5f + (float)rng.NextDouble() * 4.5f);
                        Vector3 p = Vector3.Lerp(anchors[i], anchors[j], t) + right * side;
                        var kind = (LandmarkKind)rng.Next(4);
                        TryPlace(ctx, p, kind, minDist: 6.5f);
                    }
                }
            }

            return ctx.Placed.Count;
        }

        sealed class PlaceContext
        {
            public Transform Root;
            public BossArena[] Arenas;
            public System.Random Rng;
            public List<Vector3> Placed;
            public List<Vector3> Avoid;
            public Mesh PillarMesh, BrazierMesh, BannerMesh, CairnMesh;
            public Material StoneMat, IronMat, BannerMat, EmberMat;
        }

        static bool TryPlace(PlaceContext ctx, Vector3 candidate, LandmarkKind kind, float minDist)
        {
            if (!TrySampleGround(candidate, out Vector3 groundPos, out Vector3 normal)) return false;
            if (normal.y < 0.80f) return false;
            if (InsideAnyArena(ctx.Arenas, groundPos)) return false;
            if (TooClose(ctx.Placed, groundPos, minDist)) return false;
            if (TooClose(ctx.Avoid, groundPos, 2.2f)) return false;

            SpawnOne(ctx, groundPos, kind);
            ctx.Placed.Add(groundPos);
            return true;
        }

        static void SpawnOne(PlaceContext ctx, Vector3 pos, LandmarkKind kind)
        {
            var go = new GameObject($"Landmark_{kind}_{ctx.Placed.Count + 1}");
            go.transform.SetParent(ctx.Root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
            float scale = 0.9f + (float)ctx.Rng.NextDouble() * 0.28f;
            go.transform.localScale = Vector3.one * scale;
            go.isStatic = true;

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            switch (kind)
            {
                case LandmarkKind.RuinedPillar:
                    mf.sharedMesh = ctx.PillarMesh;
                    mr.sharedMaterial = ctx.StoneMat;
                    var pc = go.AddComponent<CapsuleCollider>();
                    pc.center = new Vector3(0f, 1.5f, 0f);
                    pc.radius = 0.55f;
                    pc.height = 3.0f;
                    break;

                case LandmarkKind.Brazier:
                    mf.sharedMesh = ctx.BrazierMesh;
                    mr.sharedMaterial = ctx.IronMat;
                    var bc = go.AddComponent<CapsuleCollider>();
                    bc.center = new Vector3(0f, 0.85f, 0f);
                    bc.radius = 0.48f;
                    bc.height = 1.7f;
                    // 火皿の上の熾火グロー（暗い章でも道標として視認できる）
                    var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    glow.name = "EmberGlow";
                    Object.DestroyImmediate(glow.GetComponent<Collider>());
                    glow.transform.SetParent(go.transform, false);
                    glow.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                    glow.transform.localScale = new Vector3(0.56f, 0.28f, 0.56f);
                    var gmr = glow.GetComponent<MeshRenderer>();
                    gmr.sharedMaterial = ctx.EmberMat;
                    gmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    break;

                case LandmarkKind.WarBanner:
                    mf.sharedMesh = ctx.BannerMesh;
                    mr.sharedMaterial = ctx.BannerMat;
                    var wc = go.AddComponent<CapsuleCollider>();
                    wc.center = new Vector3(0f, 1.8f, 0f);
                    wc.radius = 0.25f;
                    wc.height = 3.6f;
                    break;

                case LandmarkKind.StoneCairn:
                    mf.sharedMesh = ctx.CairnMesh;
                    mr.sharedMaterial = ctx.StoneMat;
                    var sc = go.AddComponent<CapsuleCollider>();
                    sc.center = new Vector3(0f, 0.7f, 0f);
                    sc.radius = 0.45f;
                    sc.height = 1.4f;
                    break;
            }
        }

        static bool TrySampleGround(Vector3 p, out Vector3 groundPos, out Vector3 normal)
        {
            int mask = ~(LayerMask.GetMask("Hurtbox", "Ignore Raycast", "Water"));
            Vector3 origin = new Vector3(p.x, p.y + 45f, p.z);
            if (Physics.Raycast(origin, Vector3.down, out var hit, 120f, mask, QueryTriggerInteraction.Ignore))
            {
                string n = hit.collider.name.ToLowerInvariant();
                if (n.Contains("lava") || n.Contains("water") || n.Contains("sea") || n.Contains("magma"))
                {
                    groundPos = default;
                    normal = default;
                    return false;
                }
                groundPos = hit.point;
                normal = hit.normal;
                return true;
            }
            groundPos = default;
            normal = default;
            return false;
        }

        static bool InsideAnyArena(BossArena[] arenas, Vector3 pos)
        {
            for (int i = 0; i < arenas.Length; i++)
            {
                if (arenas[i] == null) continue;
                Vector3 d = pos - arenas[i].transform.position;
                d.y = 0f;
                if (d.sqrMagnitude < 32f * 32f) return true;
            }
            return false;
        }

        static bool TooClose(List<Vector3> list, Vector3 pos, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i] - pos).sqrMagnitude < sq) return true;
            }
            return false;
        }

        static Mesh LoadMesh(string fbxPath)
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < objs.Length; i++)
            {
                if (objs[i] is Mesh m) return m;
            }
            return null;
        }

        static Material EnsureMaterial(string path, Color baseColor, float metallic, float smoothness, Color emission)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}

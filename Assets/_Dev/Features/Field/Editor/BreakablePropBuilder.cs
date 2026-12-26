using System.Collections.Generic;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 斬って壊せるフィールド小道具（壺・木箱・灯片の結晶塊）を拠点・灯火台・部隊の周囲および道中に
    /// 自動配置するエディタツール。
    /// メニュー <c>Tinker/Field/Build Breakable Props (All Chapters)</c> で全 6 章へ一括配置できる。
    /// 何度実行しても <c>BreakableProps</c> ルートを作り直す（冪等）。
    /// </summary>
    public static class BreakablePropBuilder
    {
        const string RootName = "BreakableProps";
        const string AssetDir = "Assets/_Dev/Environment/Breakables";

        static readonly string[] ScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        [MenuItem("Tinker/Field/Build Breakable Props (Active Scene)")]
        public static void BuildActiveScene()
        {
            int count = BuildInActiveScene();
            if (count > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[BreakablePropBuilder] {EditorSceneManager.GetActiveScene().name}: 壊せる小道具を {count} 個配置しました。");
            }
        }

        [MenuItem("Tinker/Field/Build Breakable Props (All Chapters)")]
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
                    Debug.Log($"[BreakablePropBuilder] {scene.name}: {count} 個配置して保存しました。");
                }
            }
            if (!string.IsNullOrEmpty(start) && System.IO.File.Exists(start))
            {
                EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
            }
        }

        public static int BuildInActiveScene()
        {
            var urnMesh = LoadMesh($"{AssetDir}/Breakable_Urn.fbx");
            var crateMesh = LoadMesh($"{AssetDir}/Breakable_Crate.fbx");
            var crystalMesh = LoadMesh($"{AssetDir}/Breakable_EmberCrystal.fbx");
            if (urnMesh == null || crateMesh == null || crystalMesh == null)
            {
                Debug.LogWarning("[BreakablePropBuilder] Breakables FBX が見つかりません。インポート後に再実行してください。");
                return 0;
            }

            var urnMat = EnsureMaterial($"{AssetDir}/Mat_Breakable_Urn.mat", new Color(0.64f, 0.39f, 0.26f), 0.15f, 0.25f, Color.black);
            var crateMat = EnsureMaterial($"{AssetDir}/Mat_Breakable_Crate.mat", new Color(0.48f, 0.33f, 0.20f), 0.1f, 0.2f, Color.black);
            var crystalMat = EnsureMaterial($"{AssetDir}/Mat_Breakable_Crystal.mat", new Color(0.95f, 0.68f, 0.22f), 0.25f, 0.85f, new Color(1.5f, 0.85f, 0.18f));
            AssetDatabase.SaveAssets();

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            var root = new GameObject(RootName);
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            if (hurtLayer < 0) hurtLayer = 0;

            // ボスアリーナ内は戦闘の邪魔をしないよう避ける。
            var arenas = Object.FindObjectsByType<BossArena>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var camps = Object.FindObjectsByType<BaseCamp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var bonfires = Object.FindObjectsByType<Bonfire>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var squads = Object.FindObjectsByType<GruntSquad>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            int seed = EditorSceneManager.GetActiveScene().name.GetHashCode() ^ 20261129;
            var rng = new System.Random(seed);
            var placed = new List<Vector3>();

            // 配置用のローカルヘルパ代わりにメソッドで処理する。
            var ctx = new PlaceContext
            {
                Root = root.transform,
                HurtLayer = hurtLayer,
                Arenas = arenas,
                Rng = rng,
                Placed = placed,
                UrnMesh = urnMesh,
                CrateMesh = crateMesh,
                CrystalMesh = crystalMesh,
                UrnMat = urnMat,
                CrateMat = crateMat,
                CrystalMat = crystalMat,
            };

            // 1. 拠点の外周：木箱と壺のクラスターを 3 方向へ（拠点戦の周りが賑やかになる）。
            foreach (var c in camps)
            {
                Vector3 pos = c.transform.position;
                for (int i = 0; i < 3; i++)
                {
                    float ang = (i * 120f + (float)rng.NextDouble() * 45f) * Mathf.Deg2Rad;
                    float dist = 7.5f + (float)rng.NextDouble() * 3.5f;
                    Vector3 center = pos + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    var kind = i == 2 ? BreakableKind.EmberCrystal : (i == 0 ? BreakableKind.Crate : BreakableKind.Urn);
                    PlaceCluster(ctx, center, kind, i == 2 ? 2 : 4);
                }
            }

            // 2. 灯火台の少し脇：壺と木箱を 1 クラスター（出発直後にすぐ斬れる）。
            foreach (var b in bonfires)
            {
                Vector3 pos = b.transform.position;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 center = pos + new Vector3(Mathf.Cos(ang) * 6.5f, 0f, Mathf.Sin(ang) * 6.5f);
                PlaceCluster(ctx, center, BreakableKind.Urn, 3);
            }

            // 3. 道中の部隊の周辺：待ち伏せ・見回りの脇に木箱・壺・結晶を配置（道中の目印＋戦闘のオマケ）。
            for (int i = 0; i < squads.Length; i++)
            {
                Vector3 pos = squads[i].transform.position;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = 4.5f + (float)rng.NextDouble() * 3.5f;
                Vector3 center = pos + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                var kind = (i % 3 == 0) ? BreakableKind.EmberCrystal : ((i % 2 == 0) ? BreakableKind.Crate : BreakableKind.Urn);
                PlaceCluster(ctx, center, kind, kind == BreakableKind.EmberCrystal ? 2 : 3);
            }

            // 4. 拠点と灯火台を結ぶ中点（道中）：移動中のスカスカ感を埋めるクラスターを追加。
            var anchors = new List<Vector3>();
            foreach (var c in camps) anchors.Add(c.transform.position);
            foreach (var b in bonfires) anchors.Add(b.transform.position);
            for (int i = 0; i < anchors.Count; i++)
            {
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    float d = Vector3.Distance(anchors[i], anchors[j]);
                    if (d < 28f || d > 130f) continue;
                    Vector3 mid = Vector3.Lerp(anchors[i], anchors[j], 0.35f + (float)rng.NextDouble() * 0.3f);
                    mid += new Vector3(((float)rng.NextDouble() - 0.5f) * 8f, 0f, ((float)rng.NextDouble() - 0.5f) * 8f);
                    var kind = rng.Next(3) == 0 ? BreakableKind.EmberCrystal : (rng.Next(2) == 0 ? BreakableKind.Urn : BreakableKind.Crate);
                    PlaceCluster(ctx, mid, kind, kind == BreakableKind.EmberCrystal ? 3 : 4);
                }
            }

            return ctx.Placed.Count;
        }

        sealed class PlaceContext
        {
            public Transform Root;
            public int HurtLayer;
            public BossArena[] Arenas;
            public System.Random Rng;
            public List<Vector3> Placed;
            public Mesh UrnMesh, CrateMesh, CrystalMesh;
            public Material UrnMat, CrateMat, CrystalMat;
        }

        static void PlaceCluster(PlaceContext ctx, Vector3 center, BreakableKind mainKind, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (i * (360f / Mathf.Max(1, count)) + (float)ctx.Rng.NextDouble() * 45f) * Mathf.Deg2Rad;
                float r = i == 0 ? 0f : (0.85f + (float)ctx.Rng.NextDouble() * 0.85f);
                Vector3 candidate = center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                if (!TrySampleGround(candidate, out Vector3 groundPos, out Vector3 normal)) continue;
                if (normal.y < 0.78f) continue; // 急斜面は避ける
                if (InsideAnyArena(ctx.Arenas, groundPos)) continue;
                if (TooCloseToExisting(ctx.Placed, groundPos, 0.78f)) continue;

                // クラスター内に時々別種（壺＋木箱など）を混ぜて自然に見せる。
                var kind = mainKind;
                if (mainKind != BreakableKind.EmberCrystal && i == count - 1 && ctx.Rng.Next(3) == 0)
                {
                    kind = mainKind == BreakableKind.Urn ? BreakableKind.Crate : BreakableKind.Urn;
                }

                SpawnOne(ctx, groundPos, kind);
                ctx.Placed.Add(groundPos);
            }
        }

        static void SpawnOne(PlaceContext ctx, Vector3 pos, BreakableKind kind)
        {
            var go = new GameObject($"Breakable_{kind}_{ctx.Placed.Count + 1}");
            go.transform.SetParent(ctx.Root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, (float)ctx.Rng.NextDouble() * 360f, 0f);
            float scale = 0.92f + (float)ctx.Rng.NextDouble() * 0.22f;
            go.transform.localScale = Vector3.one * scale;

            // 表示メッシュ（子オブジェクト）
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var mf = visual.AddComponent<MeshFilter>();
            mf.sharedMesh = kind switch
            {
                BreakableKind.Crate => ctx.CrateMesh,
                BreakableKind.EmberCrystal => ctx.CrystalMesh,
                _ => ctx.UrnMesh,
            };
            var mr = visual.AddComponent<MeshRenderer>();
            mr.sharedMaterial = kind switch
            {
                BreakableKind.Crate => ctx.CrateMat,
                BreakableKind.EmberCrystal => ctx.CrystalMat,
                _ => ctx.UrnMat,
            };

            // 物理的な押し出し防止＆攻撃受け用の Hurtbox（IsTrigger=true・Hurtbox レイヤー）
            var hurtGo = new GameObject("Hurtbox");
            hurtGo.transform.SetParent(go.transform, false);
            hurtGo.layer = ctx.HurtLayer;
            var col = hurtGo.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.45f, 0f);
            col.radius = 0.48f;
            col.height = 1.05f;
            var hb = hurtGo.AddComponent<Hurtbox>();

            var view = go.AddComponent<BreakablePropView>();
            view.Configure(kind, hb, visual);
        }

        static bool TrySampleGround(Vector3 p, out Vector3 groundPos, out Vector3 normal)
        {
            // 上空から地面へレイキャスト（Hurtbox やトリガーは無視）。
            int mask = ~(LayerMask.GetMask("Hurtbox", "Ignore Raycast", "Water"));
            Vector3 origin = new Vector3(p.x, p.y + 45f, p.z);
            if (Physics.Raycast(origin, Vector3.down, out var hit, 120f, mask, QueryTriggerInteraction.Ignore))
            {
                // 溶岩や水面の真上は避ける（名前に Lava / Water を含むオブジェクトは除外）。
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
                if (d.sqrMagnitude < 30f * 30f) return true;
            }
            return false;
        }

        static bool TooCloseToExisting(List<Vector3> placed, Vector3 pos, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < placed.Count; i++)
            {
                if ((placed[i] - pos).sqrMagnitude < sq) return true;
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

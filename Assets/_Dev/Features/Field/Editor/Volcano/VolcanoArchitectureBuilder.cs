using TinkerTinker.Combat;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」の大建築モジュール（黒曜の巨門・列柱城壁・溶岩架橋・巨大吊り坩堝・
    /// 決戦巨柱・補給所架台＋壊せる補給セット）を空間設計に沿って配置するビルダー。
    /// 単体小物のランダム撒きを廃し、建築と視界のまとまりで高密度な火山要塞を構築する。
    /// </summary>
    internal static class VolcanoArchitectureBuilder
    {
        const string RootName = "VolcanoArchitecture";
        const string ArchDir = "Assets/_Dev/Environment/VolcanoArch";
        const string BreakDir = "Assets/_Dev/Environment/Breakables";
        const string LandDir = "Assets/_Dev/Environment/Landmarks";

        public static void Build(Terrain terrain, int envLayer)
        {
            // 旧ポン置きルートが残っていれば掃除して二重配置を防ぐ。
            foreach (var oldName in new[] { RootName, "BreakableProps", "LandmarkProps" })
            {
                var old = GameObject.Find(oldName);
                if (old != null) Object.DestroyImmediate(old);
            }

            var gateMesh = LoadMesh($"{ArchDir}/Volcano_ArchGate.fbx");
            var wallMesh = LoadMesh($"{ArchDir}/Volcano_ColonnadeWall.fbx");
            var bridgeMesh = LoadMesh($"{ArchDir}/Volcano_LavaBridge.fbx");
            var crucibleMesh = LoadMesh($"{ArchDir}/Volcano_GiantCrucible.fbx");
            var rackMesh = LoadMesh($"{ArchDir}/Volcano_SupplyRack.fbx");
            var arenaPillarMesh = LoadMesh($"{ArchDir}/Volcano_ArenaPillar.fbx");
            var brazierMesh = LoadMesh($"{LandDir}/Env_Brazier.fbx");
            var bannerMesh = LoadMesh($"{LandDir}/Env_WarBanner.fbx");
            var urnMesh = LoadMesh($"{BreakDir}/Breakable_Urn.fbx");
            var crateMesh = LoadMesh($"{BreakDir}/Breakable_Crate.fbx");
            var crystalMesh = LoadMesh($"{BreakDir}/Breakable_EmberCrystal.fbx");

            if (gateMesh == null || wallMesh == null || crucibleMesh == null || arenaPillarMesh == null)
            {
                Debug.LogWarning("[VolcanoArchitectureBuilder] VolcanoArch FBX が見つかりません。インポート後に再実行してください。");
                return;
            }

            var obsidianMat = EnsureMat($"{ArchDir}/Mat_Volcano_Obsidian.mat", new Color(0.18f, 0.16f, 0.17f), 0.18f, 0.32f, Color.black);
            var ironMat = EnsureMat($"{ArchDir}/Mat_Volcano_DarkIron.mat", new Color(0.24f, 0.20f, 0.19f), 0.78f, 0.45f, Color.black);
            var magmaMat = EnsureMat($"{ArchDir}/Mat_Volcano_MagmaGlow.mat", new Color(1.0f, 0.42f, 0.10f), 0.0f, 0.4f, new Color(2.6f, 0.85f, 0.14f));
            var bannerMat = AssetDatabase.LoadAssetAtPath<Material>($"{LandDir}/Mat_Landmark_Banner.mat")
                ?? EnsureMat($"{ArchDir}/Mat_Volcano_Banner.mat", new Color(0.56f, 0.13f, 0.12f), 0.15f, 0.25f, Color.black);
            var urnMat = AssetDatabase.LoadAssetAtPath<Material>($"{BreakDir}/Mat_Breakable_Urn.mat") ?? obsidianMat;
            var crateMat = AssetDatabase.LoadAssetAtPath<Material>($"{BreakDir}/Mat_Breakable_Crate.mat") ?? ironMat;
            var crystalMat = AssetDatabase.LoadAssetAtPath<Material>($"{BreakDir}/Mat_Breakable_Crystal.mat") ?? magmaMat;
            AssetDatabase.SaveAssets();

            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            if (hurtLayer < 0) hurtLayer = 0;

            var root = new GameObject(RootName);

            Vector3 Ground(Vector3 p)
            {
                float y = terrain != null ? terrain.SampleHeight(p) + terrain.GetPosition().y : p.y;
                return new Vector3(p.x, y, p.z);
            }

            // ============================================================
            // 1. 火口の縁（スタート地点）：背後の黒曜巨門＋前方の大篝火 2 基＋補給所 1 基
            // ============================================================
            PlaceMesh(root.transform, "Gate_RimBack", gateMesh, obsidianMat,
                Ground(VolcanoLayout.RimCenter + new Vector3(0f, 0f, -11.5f)), Quaternion.identity, 0.95f, envLayer, collider: true);
            PlaceBrazier(root.transform, "Brazier_RimL", brazierMesh, ironMat, magmaMat,
                Ground(VolcanoLayout.RimCenter + new Vector3(-5.5f, 0f, 7.5f)), 1.25f, envLayer);
            PlaceBrazier(root.transform, "Brazier_RimR", brazierMesh, ironMat, magmaMat,
                Ground(VolcanoLayout.RimCenter + new Vector3(5.5f, 0f, 7.5f)), 1.25f, envLayer);
            PlaceSupplySet(root.transform, "Supply_Rim", rackMesh, crateMesh, urnMesh, crystalMesh,
                ironMat, crateMat, urnMat, crystalMat,
                Ground(VolcanoLayout.RimCenter + new Vector3(-9.5f, 0f, -2f)), Quaternion.Euler(0f, 80f, 0f),
                envLayer, hurtLayer, withCrystal: false);

            // ============================================================
            // 2. 各エリアの巨門（道筋と境界をひと目で分からせる 6 基）
            // ============================================================
            PlaceGateOnPath(root.transform, "Gate_ToLayer1", gateMesh, obsidianMat, terrain, "灰の斜面から炉の回廊へ", 0.35f, envLayer);
            PlaceGateOnPath(root.transform, "Gate_ToLayer2", gateMesh, obsidianMat, terrain, "炉の回廊から溶鉄の工房へ", 0.72f, envLayer);
            PlaceGateOnPath(root.transform, "Gate_ToLayer3", gateMesh, obsidianMat, terrain, "溶鉄の工房から冷えた広場へ", 0.72f, envLayer);
            PlaceGateOnPath(root.transform, "Gate_ToLift", gateMesh, obsidianMat, terrain, "冷えた広場から昇降坑へ", 0.65f, envLayer);
            PlaceGateOnPath(root.transform, "Gate_ToBoss", gateMesh, obsidianMat, terrain, "炉心への低い道", 0.25f, envLayer);

            // ============================================================
            // 3. 第 1 層「炉の回廊」：外周を列柱城壁で囲った要塞中庭＋補給所 2 箇所
            // ============================================================
            PlaceWallArc(root.transform, "Wall_L1", wallMesh, obsidianMat, terrain, VolcanoLayout.CorridorCenter, 17.5f,
                new[] { 150f, 195f, 240f }, envLayer);
            PlaceBrazier(root.transform, "Brazier_L1_A", brazierMesh, ironMat, magmaMat,
                Ground(VolcanoLayout.CorridorCenter + new Vector3(-11f, 0f, 9f)), 1.15f, envLayer);
            PlaceBrazier(root.transform, "Brazier_L1_B", brazierMesh, ironMat, magmaMat,
                Ground(VolcanoLayout.CorridorCenter + new Vector3(11f, 0f, -8f)), 1.15f, envLayer);
            PlaceSupplySet(root.transform, "Supply_L1_West", rackMesh, crateMesh, urnMesh, crystalMesh,
                ironMat, crateMat, urnMat, crystalMat,
                Ground(VolcanoLayout.CorridorCenter + new Vector3(-13.5f, 0f, 3f)), Quaternion.Euler(0f, 100f, 0f),
                envLayer, hurtLayer, withCrystal: false);
            PlaceSupplySet(root.transform, "Supply_L1_East", rackMesh, crateMesh, urnMesh, crystalMesh,
                ironMat, crateMat, urnMat, crystalMat,
                Ground(VolcanoLayout.CorridorCenter + new Vector3(12f, 0f, -10f)), Quaternion.Euler(0f, -40f, 0f),
                envLayer, hurtLayer, withCrystal: true);

            // ============================================================
            // 4. 第 2 層「溶鉄の工房」：象徴ランドマーク・巨大吊り坩堝＋列柱城壁＋鉱脈結晶
            // ============================================================
            Vector3 cruciblePos = Ground(VolcanoLayout.WorkshopCenter + new Vector3(-4f, 0f, -2f));
            PlaceMesh(root.transform, "GiantCrucible_L2", crucibleMesh, ironMat, cruciblePos, Quaternion.Euler(0f, 25f, 0f), 1.0f, envLayer, collider: false);

            PlaceWallArc(root.transform, "Wall_L2", wallMesh, obsidianMat, terrain, VolcanoLayout.WorkshopCenter, 17.5f,
                new[] { 105f, 150f, 195f }, envLayer);
            PlaceSupplySet(root.transform, "Supply_L2_Forge", rackMesh, crateMesh, urnMesh, crystalMesh,
                ironMat, crateMat, urnMat, crystalMat,
                Ground(VolcanoLayout.WorkshopCenter + new Vector3(12f, 0f, 8f)), Quaternion.Euler(0f, -125f, 0f),
                envLayer, hurtLayer, withCrystal: true);

            // ============================================================
            // 5. 第 3 層「冷えた溶岩の広場（古王の鋳造間）」：列柱城壁＋戦旗＋補給所
            // ============================================================
            PlaceWallArc(root.transform, "Wall_L3", wallMesh, obsidianMat, terrain, VolcanoLayout.PlazaCenter, 18.5f,
                new[] { 15f, 60f, 105f }, envLayer);
            for (int i = 0; i < 4; i++)
            {
                float a = (20f + i * 35f) * Mathf.Deg2Rad;
                Vector3 bp = Ground(VolcanoLayout.PlazaCenter + new Vector3(Mathf.Cos(a) * 15f, 0f, Mathf.Sin(a) * 15f));
                PlaceMesh(root.transform, $"Banner_L3_{i + 1}", bannerMesh, bannerMat, bp, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), 1.15f, envLayer, collider: false);
            }
            PlaceSupplySet(root.transform, "Supply_L3_Armory", rackMesh, crateMesh, urnMesh, crystalMesh,
                ironMat, crateMat, urnMat, crystalMat,
                Ground(VolcanoLayout.PlazaCenter + new Vector3(-13f, 0f, 11f)), Quaternion.Euler(0f, 140f, 0f),
                envLayer, hurtLayer, withCrystal: true);

            // ============================================================
            // 6. 溶岩を跨ぐ欄干付き石橋（3 本：視界と導線の主役）
            // ============================================================
            if (bridgeMesh != null)
            {
                PlaceBridgeOnPath(root.transform, "Bridge_L1toL2", bridgeMesh, obsidianMat, terrain, "炉の回廊から溶鉄の工房へ", 0.50f, envLayer);
                PlaceBridgeOnPath(root.transform, "Bridge_L2toL3", bridgeMesh, obsidianMat, terrain, "溶鉄の工房から冷えた広場へ", 0.50f, envLayer);
                PlaceBridgeOnPath(root.transform, "Bridge_ToBoss", bridgeMesh, obsidianMat, terrain, "炉心への低い道", 0.52f, envLayer);
            }

            // ============================================================
            // 7. 炉の底の前室（決戦前の静寂）：参道の大篝火 4 基＋決戦前補給所
            // ============================================================
            Vector3 app = VolcanoLayout.ApproachCenter;
            PlaceBrazier(root.transform, "Brazier_App1", brazierMesh, ironMat, magmaMat, Ground(app + new Vector3(-7f, 0f, 6f)), 1.3f, envLayer);
            PlaceBrazier(root.transform, "Brazier_App2", brazierMesh, ironMat, magmaMat, Ground(app + new Vector3(-7f, 0f, -6f)), 1.3f, envLayer);
            PlaceBrazier(root.transform, "Brazier_App3", brazierMesh, ironMat, magmaMat, Ground(app + new Vector3(7f, 0f, 5f)), 1.2f, envLayer);
            PlaceBrazier(root.transform, "Brazier_App4", brazierMesh, ironMat, magmaMat, Ground(app + new Vector3(7f, 0f, -5f)), 1.2f, envLayer);
            PlaceSupplySet(root.transform, "Supply_PreBoss", rackMesh, crateMesh, urnMesh, crystalMesh,
                ironMat, crateMat, urnMat, crystalMat,
                Ground(app + new Vector3(8.5f, 0f, -1f)), Quaternion.Euler(0f, -90f, 0f),
                envLayer, hurtLayer, withCrystal: true);

            // ============================================================
            // 8. 炉心の祭壇（ボス専用アリーナ）：外周を囲む 12 本の巨大黒曜石柱＋戦旗
            // ============================================================
            Vector3 altar = VolcanoLayout.AltarCenter;
            for (int i = 0; i < 12; i++)
            {
                // 東南の入口（Approach 側：角度 -35° 付近）は開けて視界と導線を確保する。
                float deg = i * 30f;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, -32f)) < 22f) continue;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pp = Ground(altar + new Vector3(Mathf.Cos(rad) * 25.5f, 0f, Mathf.Sin(rad) * 25.5f));
                pp.y -= 0.4f;
                Quaternion rot = Quaternion.LookRotation(altar - pp, Vector3.up);
                float sc = (i % 2 == 0) ? 1.05f : 0.90f;
                PlaceMesh(root.transform, $"ArenaPillar_{i + 1}", arenaPillarMesh, obsidianMat, pp, rot, sc, envLayer, collider: true);

                if (i % 2 == 0)
                {
                    Vector3 bp = Ground(altar + new Vector3(Mathf.Cos(rad) * 22.8f, 0f, Mathf.Sin(rad) * 22.8f));
                    PlaceBrazier(root.transform, $"ArenaBrazier_{i + 1}", brazierMesh, ironMat, magmaMat, bp, 1.25f, envLayer);
                }
            }
        }

        static void PlaceGateOnPath(Transform parent, string name, Mesh mesh, Material mat, Terrain terrain, string pathName, float t, int layer)
        {
            Vector3 p0 = VolcanoLayout.PathPoint(pathName, Mathf.Max(0f, t - 0.04f));
            Vector3 p1 = VolcanoLayout.PathPoint(pathName, Mathf.Min(1f, t + 0.04f));
            Vector3 pos = VolcanoLayout.PathPoint(pathName, t);
            if (terrain != null) pos.y = terrain.SampleHeight(pos) + terrain.GetPosition().y;
            Vector3 dir = p1 - p0; dir.y = 0f;
            Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
            PlaceMesh(parent, name, mesh, mat, pos, rot, 0.92f, layer, collider: false);
        }

        static void PlaceBridgeOnPath(Transform parent, string name, Mesh mesh, Material mat, Terrain terrain, string pathName, float t, int layer)
        {
            Vector3 p0 = VolcanoLayout.PathPoint(pathName, Mathf.Max(0f, t - 0.12f));
            Vector3 p1 = VolcanoLayout.PathPoint(pathName, Mathf.Min(1f, t + 0.12f));
            Vector3 pos = VolcanoLayout.PathPoint(pathName, t);
            if (terrain != null) pos.y = terrain.SampleHeight(pos) + terrain.GetPosition().y - 0.15f;
            Vector3 dir = p1 - p0;
            Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;
            PlaceMesh(parent, name, mesh, mat, pos, rot, 1.0f, layer, collider: false);
        }

        static void PlaceWallArc(Transform parent, string prefix, Mesh wallMesh, Material mat, Terrain terrain, Vector3 center, float radius, float[] degrees, int layer)
        {
            for (int i = 0; i < degrees.Length; i++)
            {
                float rad = degrees[i] * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius);
                if (terrain != null) pos.y = terrain.SampleHeight(pos) + terrain.GetPosition().y - 0.5f;
                Vector3 inward = center - pos; inward.y = 0f;
                Quaternion rot = inward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(inward, Vector3.up) : Quaternion.identity;
                PlaceMesh(parent, $"{prefix}_{i + 1}", wallMesh, mat, pos, rot, 0.95f, layer, collider: true);
            }
        }

        static void PlaceBrazier(Transform parent, string name, Mesh mesh, Material ironMat, Material magmaMat, Vector3 pos, float scale, int layer)
        {
            if (mesh == null) return;
            var go = PlaceMesh(parent, name, mesh, ironMat, pos, Quaternion.identity, scale, layer, collider: true);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = "EmberGlow";
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            glow.transform.localScale = new Vector3(0.58f, 0.30f, 0.58f);
            var mr = glow.GetComponent<MeshRenderer>();
            mr.sharedMaterial = magmaMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>補給所架台＋壊せる木箱・壺・（任意で光る結晶）を意味のある塊としてまとめる。</summary>
        static void PlaceSupplySet(Transform parent, string name, Mesh rackMesh, Mesh crateMesh, Mesh urnMesh, Mesh crystalMesh,
            Material ironMat, Material crateMat, Material urnMat, Material crystalMat,
            Vector3 pos, Quaternion rot, int envLayer, int hurtLayer, bool withCrystal)
        {
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.transform.SetPositionAndRotation(pos, rot);

            if (rackMesh != null)
            {
                PlaceMesh(group.transform, "Rack", rackMesh, ironMat, pos, rot, 1.0f, envLayer, collider: false);
            }

            // 架台の前後にまとまり良く壊せるオブジェクトを 4〜5 個配置（一振りでガシャンとまとめて砕ける距離感）
            Vector3[] crateOffsets = { new Vector3(-1.1f, 0.25f, 0.1f), new Vector3(0.0f, 0.25f, 0.2f), new Vector3(1.1f, 0.25f, 0.1f) };
            for (int i = 0; i < crateOffsets.Length; i++)
            {
                SpawnBreakable(group.transform, $"Crate_{i + 1}", BreakableKind.Crate, crateMesh, crateMat,
                    pos + rot * crateOffsets[i], rot * Quaternion.Euler(0f, i * 18f, 0f), hurtLayer);
            }
            SpawnBreakable(group.transform, "Urn_L", BreakableKind.Urn, urnMesh, urnMat,
                pos + rot * new Vector3(-1.8f, 0f, 0.85f), Quaternion.identity, hurtLayer);
            SpawnBreakable(group.transform, "Urn_R", BreakableKind.Urn, urnMesh, urnMat,
                pos + rot * new Vector3(1.75f, 0f, 0.85f), Quaternion.identity, hurtLayer);

            if (withCrystal && crystalMesh != null)
            {
                SpawnBreakable(group.transform, "Crystal", BreakableKind.EmberCrystal, crystalMesh, crystalMat,
                    pos + rot * new Vector3(0f, 0f, 1.45f), Quaternion.identity, hurtLayer);
            }
        }

        static void SpawnBreakable(Transform parent, string name, BreakableKind kind, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, int hurtLayer)
        {
            if (mesh == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.AddComponent<MeshRenderer>().sharedMaterial = mat;

            var hurtGo = new GameObject("Hurtbox");
            hurtGo.transform.SetParent(go.transform, false);
            hurtGo.layer = hurtLayer;
            var col = hurtGo.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.45f, 0f);
            col.radius = 0.48f;
            col.height = 1.05f;
            var hb = hurtGo.AddComponent<Hurtbox>();

            var view = go.AddComponent<BreakablePropView>();
            view.Configure(kind, hb, visual);
        }

        static GameObject PlaceMesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, float scale, int layer, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * scale;
            go.layer = layer;
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            return go;
        }

        static Mesh LoadMesh(string fbxPath)
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < objs.Length; i++) if (objs[i] is Mesh m) return m;
            return null;
        }

        static Material EnsureMat(string path, Color baseColor, float metallic, float smoothness, Color emission)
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

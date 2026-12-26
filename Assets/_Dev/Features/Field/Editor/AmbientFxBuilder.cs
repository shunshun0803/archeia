using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 第 1 章の「環境の生き物らしさ」を決まった配置で作り直す組み立てツール（AAA 演出 第 2 弾 2026-11-15）。
    /// メニュー <c>Tinker/Field/Build Chapter 1 Ambient FX</c>（Dev.unity を開いて実行）。何度実行しても同じ結果（並び固定・親ごと作り直し）。
    ///
    /// 【作る物（シーンの AmbientFx 以下）】
    ///  ・灯火台（Bonfire）ごと：上へ昇る熾火の粒＋立ちのぼる陽炎の板（Tinker/ImpactDistort _Mode 2）。灯っている間だけ動く。
    ///    灯りのちらつきは Bonfire 自身がすでに 2 つの sin で揺らしているので足さない（光を増やすと URP の追加ライト上限を食う）。
    ///  ・遺跡のオベリスク：近くにあるものを 24m 角でまとめ、まとまりごとにシアンの光の粒（ゆっくり漂う）。
    ///  ・拠点（BaseCamp）の柱：楔の周りを渦巻いて昇る粒。色は BaseCamp.SetState が追従（敵＝赤橙 / 兵長＝赤 / 制圧＝シアン）。
    ///  ・囁きの森の蛍：黄緑の点がゆっくり明滅しながら漂う。
    ///  ・落ち葉：木の多い所（秋の赤い広葉樹のある所を優先）6 か所で、小さな葉がゆっくり舞い落ちる。
    ///    以前却下された「空を横切る長い茶色い筋」にならないよう、メッシュは 0.16m の小さな葉・落下は秒速 0.5m・数は 1 か所 14 枚まで。
    ///
    /// 【予算】すべての系は <see cref="AmbientFxController"/> が距離でまとめて止める（0.5ms 未満が目標）。
    /// </summary>
    public static class AmbientFxBuilder
    {
        const string RootName = "AmbientFx";
        const string MatDir = "Assets/_Dev/ShaderLab/Materials/";
        const string MeshDir = "Assets/_Dev/Environment/AmbientFx";

        static Terrain _terrain;
        static Material _spark, _mote, _haze, _leaf;
        static Mesh _leafMesh, _quad;

        [MenuItem("Tinker/Field/Build Chapter 1 Ambient FX")]
        public static void Build()
        {
            _terrain = Terrain.activeTerrain;
            if (_terrain == null) { Debug.LogError("[AmbientFx] Terrain が無い（Dev.unity を開いて実行）"); return; }
            EnsureAssets();

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            var entries = new List<AmbientFxController.Entry>();

            BuildBonfires(root.transform, entries);
            BuildObeliskMotes(root.transform, entries);
            BuildCampSwirls(root.transform, entries);
            BuildFireflies(root.transform, entries);
            BuildLeaves(root.transform, entries);

            var ctl = root.AddComponent<AmbientFxController>();
            ctl.Entries = entries.ToArray();
            EditorUtility.SetDirty(ctl);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[AmbientFx] 第 1 章の環境演出を作り直した: 系 " + entries.Count + " 個");
        }

        // ------------------------------------------------------------------ 灯火台
        static void BuildBonfires(Transform root, List<AmbientFxController.Entry> entries)
        {
            var bonfires = Object.FindObjectsByType<Bonfire>(FindObjectsSortMode.None);
            System.Array.Sort(bonfires, (a, b) => string.CompareOrdinal(a.name, b.name)); // 並びを固定
            foreach (var b in bonfires)
            {
                var so = new SerializedObject(b);
                // 結晶の高さ：光る部品（_glows）の中心。無ければ台座の 1.2m 上。
                Vector3 pos = b.transform.position + Vector3.up * 1.2f;
                var glows = so.FindProperty("_glows");
                if (glows != null && glows.arraySize > 0 && glows.GetArrayElementAtIndex(0).objectReferenceValue is Renderer gr)
                    pos = gr.bounds.center;
                var lightProp = so.FindProperty("_light");
                Color c = lightProp != null && lightProp.objectReferenceValue is Light l ? l.color : new Color(0.5f, 0.9f, 1f);

                var go = new GameObject("Bonfire_" + b.name);
                go.transform.SetParent(root, false);
                go.transform.position = pos;

                // 熾火：灯の色の細かい粒が、ゆらぎながら昇って消える。
                var ps = MakePs(go.transform, "Embers", _spark, 40, ParticleSystemSimulationSpace.World);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
                main.startColor = new Color(c.r * 3.2f, c.g * 3.2f, c.b * 3.2f, 1f);
                main.gravityModifier = -0.02f;
                var em = ps.emission; em.rateOverTime = 12f;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.28f;
                sh.rotation = new Vector3(-90f, 0f, 0f); // 円錐を上向きに
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.4f; noise.scrollSpeed = 0.4f;
                FadeAlpha(ps, true);

                // 陽炎：結晶の少し下から上へ 3.2m の縦長の板。カメラへ向ける。
                var haze = new GameObject("Heat");
                haze.transform.SetParent(go.transform, false);
                haze.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                haze.transform.localScale = new Vector3(1.5f, 3.2f, 1f);
                haze.AddComponent<MeshFilter>().sharedMesh = _quad;
                var mr = haze.AddComponent<MeshRenderer>();
                SetupRenderer(mr, _haze);

                entries.Add(new AmbientFxController.Entry { Root = go, Center = pos, CullDistance = 55f, Bonfire = b, Billboard = haze.transform });
            }
        }

        // ------------------------------------------------------------------ オベリスクの光の粒
        static void BuildObeliskMotes(Transform root, List<AmbientFxController.Entry> entries)
        {
            // 24m 角のセルごとにオベリスクをまとめる（30 本を 30 系にしない）。
            var cells = new SortedDictionary<(int, int), List<Vector3>>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Obelisk") || t.GetComponent<MeshRenderer>() != null) continue;
                var key = (Mathf.FloorToInt(t.position.x / 24f), Mathf.FloorToInt(t.position.z / 24f));
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<Vector3>();
                list.Add(t.position);
            }
            int idx = 0;
            foreach (var kv in cells)
            {
                var pts = kv.Value;
                Vector3 min = pts[0], max = pts[0], sum = Vector3.zero;
                foreach (var p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); sum += p; }
                Vector3 center = sum / pts.Count + Vector3.up * 2.2f;
                Vector3 box = (max - min) + new Vector3(8f, 3f, 8f);
                int count = Mathf.Clamp(5 * pts.Count, 6, 14);

                var go = new GameObject("ObeliskMotes_" + idx++);
                go.transform.SetParent(root, false);
                go.transform.position = center;
                var ps = MakePs(go.transform, "Motes", _mote, count + 2, ParticleSystemSimulationSpace.World);
                var main = ps.main;
                main.duration = 10f; main.prewarm = true;
                main.startLifetime = 10f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
                main.startColor = new Color(0.3f, 1.0f, 1.5f, 0.9f); // 遺跡の光＝シアン
                var em = ps.emission; em.rateOverTime = count / 10f;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.22f; noise.frequency = 0.15f; noise.scrollSpeed = 0.1f;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.y = 0.1f; vel.x = 0f; vel.z = 0f;
                FadeAlpha(ps, false);
                entries.Add(new AmbientFxController.Entry { Root = go, Center = center, CullDistance = 70f });
            }
        }

        // ------------------------------------------------------------------ 拠点の柱の渦
        static void BuildCampSwirls(Transform root, List<AmbientFxController.Entry> entries)
        {
            var camps = Object.FindObjectsByType<BaseCamp>(FindObjectsSortMode.None);
            System.Array.Sort(camps, (a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var camp in camps)
            {
                var go = new GameObject("CampSwirl_" + camp.name);
                go.transform.SetParent(root, false);
                go.transform.position = camp.transform.position + Vector3.up * 0.3f;
                var ps = MakePs(go.transform, "Swirl", _spark, 70, ParticleSystemSimulationSpace.Local);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.0f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
                main.startColor = new Color(1.8f, 0.4f, 0.12f, 1f); // 敵の拠点の赤橙。BaseCamp.Apply が状態の色へ書き換える
                var em = ps.emission; em.rateOverTime = 24f;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.4f; sh.radiusThickness = 0.3f;
                sh.rotation = new Vector3(-90f, 0f, 0f); // 円を水平に
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = 0f; vel.z = 0f;
                vel.y = 1.2f;                // 上へ
                vel.orbitalY = 1.9f;         // 柱のまわりを回る（渦）
                vel.radial = -0.35f;         // 少しずつ中心へ巻き込まれる
                FadeAlpha(ps, true);

                var so = new SerializedObject(camp);
                var p = so.FindProperty("_swirl");
                if (p != null) { p.objectReferenceValue = ps; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(camp); }
                entries.Add(new AmbientFxController.Entry { Root = go, Center = camp.transform.position, CullDistance = 85f });
            }
        }

        // ------------------------------------------------------------------ 森の蛍
        static void BuildFireflies(Transform root, List<AmbientFxController.Entry> entries)
        {
            // 囁きの森（西の拠点 (-62,2)、床 3m）。木立に囲まれた床の上 1〜4m を漂う。
            var c = new Vector3(-62f, Ground(-62f, 2f) + 2.2f, 2f);
            var go = new GameObject("Fireflies_Forest");
            go.transform.SetParent(root, false);
            go.transform.position = c;
            var ps = MakePs(go.transform, "Fireflies", _spark, 46, ParticleSystemSimulationSpace.World);
            var main = ps.main;
            main.duration = 10f; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.32f);
            main.startColor = new Color(0.8f, 2.4f, 0.15f, 1f); // 黄緑
            var em = ps.emission; em.rateOverTime = 4.6f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(38f, 3.5f, 38f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.9f; noise.frequency = 0.25f; noise.scrollSpeed = 0.3f;
            // 明滅：アルファが何度か落ちる（蛍の点滅）。
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.1f, 0.28f), new GradientAlphaKey(1f, 0.42f),
                              new GradientAlphaKey(0.08f, 0.6f), new GradientAlphaKey(1f, 0.76f), new GradientAlphaKey(0.2f, 0.9f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            entries.Add(new AmbientFxController.Entry { Root = go, Center = c, CullDistance = 75f });
        }

        // ------------------------------------------------------------------ 落ち葉
        static void BuildLeaves(Transform root, List<AmbientFxController.Entry> entries)
        {
            var fp = GameObject.Find("FieldProps");
            if (fp == null) return;
            // 木（TSI_*_Tree_NN の本体。LOD・コライダーの子は除く）を 22m 角でまとめる。
            var cells = new SortedDictionary<(int, int), (int n, int amber, Vector3 sum)>();
            foreach (var t in fp.GetComponentsInChildren<Transform>())
            {
                string n = t.name;
                if (!n.StartsWith("TSI_") || !n.Contains("_Tree_") || n.Contains("LOD") || n.Contains("MeshCollider") || n.Contains("Shadow")) continue;
                var key = (Mathf.FloorToInt(t.position.x / 22f), Mathf.FloorToInt(t.position.z / 22f));
                cells.TryGetValue(key, out var cell);
                cell.n++; cell.sum += t.position; if (n.Contains("Amberleaf")) cell.amber++;
                cells[key] = cell;
            }
            var list = new List<(int n, int amber, Vector3 center)>();
            foreach (var kv in cells) if (kv.Value.n >= 3) list.Add((kv.Value.n, kv.Value.amber, kv.Value.sum / kv.Value.n));
            // 秋の赤い広葉樹のある所 → 木の多い所の順（同数は座標で固定）。
            list.Sort((a, b) =>
            {
                int c = b.amber.CompareTo(a.amber); if (c != 0) return c;
                c = b.n.CompareTo(a.n); if (c != 0) return c;
                c = a.center.x.CompareTo(b.center.x); return c != 0 ? c : a.center.z.CompareTo(b.center.z);
            });
            for (int i = 0; i < Mathf.Min(6, list.Count); i++)
            {
                var (n, amber, center) = list[i];
                bool autumn = amber > 0;
                float gy = Ground(center.x, center.z);
                Vector3 pos = new Vector3(center.x, gy + 6f, center.z);
                var go = new GameObject("Leaves_" + i + (autumn ? "_amber" : "_green"));
                go.transform.SetParent(root, false);
                go.transform.position = pos;
                var ps = MakePs(go.transform, "Leaves", _leaf, 14, ParticleSystemSimulationSpace.World, mesh: true);
                var main = ps.main;
                main.duration = 10f; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 12f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = autumn
                    ? new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.12f, 0.04f), new Color(0.75f, 0.34f, 0.08f))
                    : new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.32f, 0.08f), new Color(0.4f, 0.48f, 0.14f));
                var em = ps.emission; em.rateOverTime = 1.3f;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16f, 1f, 16f);
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = 0.15f; vel.z = 0.05f; vel.y = -0.5f; // 秒速 0.5m でゆっくり落ちる（風でわずかに流れる）
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.7f; noise.frequency = 0.2f; noise.scrollSpeed = 0.2f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(60f * Mathf.Deg2Rad, 200f * Mathf.Deg2Rad);
                rot.y = new ParticleSystem.MinMaxCurve(40f * Mathf.Deg2Rad, 160f * Mathf.Deg2Rad);
                rot.z = new ParticleSystem.MinMaxCurve(30f * Mathf.Deg2Rad, 120f * Mathf.Deg2Rad);
                // 出る時と消える時は縮める（足元で急に消えないように）。
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0f)));
                entries.Add(new AmbientFxController.Entry { Root = go, Center = pos, CullDistance = 55f });
            }
        }

        // ------------------------------------------------------------------ 共通の道具
        static ParticleSystem MakePs(Transform parent, string name, Material mat, int max, ParticleSystemSimulationSpace space, bool mesh = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.simulationSpace = space;
            main.maxParticles = max;
            main.prewarm = true;
            main.duration = 6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (mesh) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = _leafMesh; }
            ps.Play(true);
            return ps;
        }

        /// <summary>出現・消滅をアルファでなめらかに（shrink=true なら最後に小さくもする）。</summary>
        static void FadeAlpha(ParticleSystem ps, bool shrink)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (shrink)
            {
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.2f)));
            }
        }

        static void SetupRenderer(MeshRenderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        static float Ground(float x, float z) => _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;

        static void EnsureAssets()
        {
            _spark = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "SparkParticle.mat");
            _mote = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "AtmoMote.mat");
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            _haze = GetOrCreate("HazeColumn", "Tinker/ImpactDistort", m =>
            {
                m.SetFloat("_Mode", 2f);
                m.SetFloat("_Strength", 0.014f);
                m.SetFloat("_NoiseScale", 4.5f);
                m.SetFloat("_FlowSpeed", 1.3f);
                m.SetFloat("_Alpha", 0.55f);
            });
            _leaf = GetOrCreate("AmbientLeaf", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Cull", 0f);                      // 両面
                m.SetColor("_BaseColor", Color.white);        // 色は粒の頂点色（startColor）で決まる
                m.SetFloat("_Surface", 0f);
            });

            if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "AmbientFx");
            string meshPath = MeshDir + "/AmbientLeaf.asset";
            _leafMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (_leafMesh == null)
            {
                // 小さな葉（長さ 0.16m・幅 0.09m）。中央で少し折れて立体に見える。
                _leafMesh = new Mesh { name = "AmbientLeaf" };
                _leafMesh.vertices = new[]
                {
                    new Vector3(0f, 0f, -0.08f), new Vector3(-0.04f, 0.012f, -0.02f), new Vector3(0.04f, 0.012f, -0.02f),
                    new Vector3(-0.045f, 0.012f, 0.03f), new Vector3(0.045f, 0.012f, 0.03f), new Vector3(0f, 0f, 0.08f),
                };
                _leafMesh.uv = new Vector2[6];
                _leafMesh.triangles = new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4, 3, 5, 4 };
                _leafMesh.RecalculateNormals(); _leafMesh.RecalculateBounds();
                AssetDatabase.CreateAsset(_leafMesh, meshPath);
            }
            AssetDatabase.SaveAssets();
        }

        static Material GetOrCreate(string name, string shader, System.Action<Material> init)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var sh = Shader.Find(shader);
                if (sh == null) { Debug.LogError("[AmbientFx] シェーダーが無い: " + shader); return null; }
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            init?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// フィールドに木・茂み・花・岩・舞う花びらを自動で並べるエディタツール。
    /// メニュー <c>Tinker/Field/Scatter Props</c>。素材は ToonScapes - Spring Isles（git 対象外のパック）。
    ///
    /// 【並べ方の考え方】
    ///  ・戦う場所は空ける：中央の平地（プレイヤーの初期位置〜ボスの降りてくる所）には木や大岩を置かない。
    ///    花や小石だけは縁まで置いて、殺風景にならないようにする。
    ///  ・道は空ける：地形の塗り分け（土＝レイヤー1）の重みが高い所には何も置かない。
    ///  ・木は「かたまり」で置く：均一にばらまくと人工的に見えるので、林の中心を先に決めてその周りに数本ずつ。
    ///    林の足元には茂みを添える（木の根元が地面から唐突に生えて見えないように）。
    ///  ・大きさは「目標の高さ(m)」で決める：パックの素材は巨大な島向けの縮尺（木が 20m 超）なので、
    ///    各プレハブの実寸を測ってから、目標の高さになる倍率を掛ける。
    ///  ・遠景（TSI_BG_*）は使わない：パックの島の地形前提の「360° を囲む輪」で、この地形では空に半透明の山や
    ///    破片が浮いて見えた。地形の外周の山とフォグで端は十分隠れる。
    ///  ・毎回同じ配置：乱数の種を固定（やり直しても同じ景色。種を変えれば別の配置）。
    ///
    /// 【再実行】既存の FieldProps を消して作り直す（手で置いた物は FieldProps の外に置けば消えない）。
    /// パックが無い環境ではプレハブが見つからず、何も置かずに警告を出すだけ（コンパイルはパックに依存しない）。
    /// </summary>
    public static partial class FieldPropScatter
    {
        const string RootName = "FieldProps";
        const string Pack = "Assets/ToonScapes/Spring Isles/Prefabs/";
        const int Seed = 20260925;

        // 戦う場所＝ボス部屋（BossArenaBuilder の広場。壁の半径 17m）。木・大岩は壁の外側にも少し余白を取る。
        static readonly Vector3 ArenaCenter = BossArenaBuilder.Center;
        const float ArenaClearRadius = BossArenaBuilder.WallRadius + 7f; // 木・大岩を置かない半径
        const float SmallClearRadius = BossArenaBuilder.WallRadius + 2.5f; // 花・小石も置かない半径（広場の中には置かない）
        const float PathDirtThreshold = 0.25f; // これ以上「土」が塗られていたら道とみなす

        static readonly string[] Trees =
        {
            "Vegetation/Trees/TSI_Broadleaf_Tree_01A", "Vegetation/Trees/TSI_Broadleaf_Tree_02A", "Vegetation/Trees/TSI_Broadleaf_Tree_03A",
            "Vegetation/Trees/TSI_Broadleaf_Tree_04A", "Vegetation/Trees/TSI_Springleaf_Tree_01A", "Vegetation/Trees/TSI_Springleaf_Tree_02A",
            "Vegetation/Trees/TSI_Springleaf_Tree_03A", "Vegetation/Trees/TSI_Springleaf_Tree_04A",
        };
        // 差し色の木（秋の赤い広葉樹）。多すぎると派手すぎるので 2 割ほど。
        // 桜（Blossom）は和の印象が強く、西洋の遺跡＋古代技術の世界観と混ざるので使わない。
        static readonly string[] AccentTrees =
        {
            "Vegetation/Trees/TSI_Amberleaf_Tree_01A", "Vegetation/Trees/TSI_Amberleaf_Tree_02A",
        };
        static readonly string[] Shrubs =
        {
            "Vegetation/Trees/TSI_Broadleaf_Shrub_01A", "Vegetation/Trees/TSI_Springleaf_Shrub_01A",
            "Vegetation/Plants & Flowers/TSI_Bush_01A", "Vegetation/Plants & Flowers/TSI_Bush_01B",
            "Vegetation/Plants & Flowers/TSI_Bush_02A", "Vegetation/Plants & Flowers/TSI_Bush_02B",
            "Vegetation/Plants & Flowers/TSI_Flower_Bush_01A", "Vegetation/Plants & Flowers/TSI_Flower_Bush_02A",
        };
        static readonly string[] Flowers =
        {
            "Vegetation/Plants & Flowers/TSI_Flower_Patch_01A", "Vegetation/Plants & Flowers/TSI_Flower_Patch_01B",
            "Vegetation/Plants & Flowers/TSI_Flower_Patch_02A", "Vegetation/Plants & Flowers/TSI_Flower_Patch_02B",
            "Vegetation/Plants & Flowers/TSI_Flower_Patch_03A", "Vegetation/Plants & Flowers/TSI_Flower_Patch_03B",
            "Vegetation/Plants & Flowers/TSI_Flower_01A", "Vegetation/Plants & Flowers/TSI_Flower_02A",
            "Vegetation/Plants & Flowers/TSI_Flower_03A", "Vegetation/Plants & Flowers/TSI_Flower_04A",
        };
        static readonly string[] SmallRocks =
        {
            "Rocks/TSI_Rock_Small_01A", "Rocks/TSI_Rock_Small_02A", "Rocks/TSI_Rock_Small_03A", "Rocks/TSI_Rock_Small_04A",
            "Rocks/TSI_Rock_Small_05A", "Rocks/TSI_Rock_Small_06A", "Rocks/TSI_Rock_Small_07A",
            "Rocks/TSI_Rock_Medium_01A", "Rocks/TSI_Rock_Medium_02A", "Rocks/TSI_Rock_Medium_03A",
        };
        static readonly string[] LargeRocks =
        {
            "Rocks/TSI_Rock_Large_01A", "Rocks/TSI_Rock_Large_02A", "Rocks/TSI_Rock_Large_03A",
            "Rocks/TSI_Rock_Large_04A", "Rocks/TSI_Rock_Large_05A",
        };
        const string WindTypeName = "ToonScapes.tools.WindSettings, Assembly-CSharp";
        const string WindNoiseGuid = "ad4821d50f811bc40b13df16e1912c53"; // デモシーンの風ノイズ

        [MenuItem("Tinker/Field/Scatter Props")]
        public static void Scatter()
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null)
            {
                Debug.LogWarning("[FieldPropScatter] Terrain がありません。先に Tinker/Field/Build Terrain を実行してください。");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Pack + Trees[0] + ".prefab") == null)
            {
                Debug.LogWarning("[FieldPropScatter] ToonScapes - Spring Isles が見つかりません（git 対象外のパック。THIRDPARTY_ASSETS.md 参照）。");
                return;
            }

            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Scatter Props");

            var ctx = new Context(terrain, new System.Random(Seed), root.transform);
            // 名前のある場所の目印（森の木立・岩場の岩・塔跡の塔）を先に置く（後のばらまきが重ならないように位置を覚える）。
            int landmarks = PlaceLandmarks(ctx);
            int trees = PlaceForest(ctx);
            int flowers = PlaceScattered(ctx, "Flowers", Flowers, 220, SmallClearRadius, 100f, 0.5f, 0.9f, 30f, 1.2f);
            int smallRocks = PlaceScattered(ctx, "Rocks", SmallRocks, 60, 18f, 110f, 0.6f, 2.2f, 90f, 3f);
            int largeRocks = PlaceScattered(ctx, "LargeRocks", LargeRocks, 40, 55f, 112f, 5f, 9f, 90f, 16f);
            // 舞う花びら（パックの桜）は和の印象が強く、西洋の遺跡＋古代技術の世界観と混ざるので置かない。
            EnsureWind();

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[FieldPropScatter] 目印 {landmarks} / 木 {trees} / 花 {flowers} / 小岩 {smallRocks} / 大岩 {largeRocks} を配置しました。");
        }

        // ------------------------------------------------------------------ 配置

        /// <summary>林：中心を先に決めて、その周りに数本の木と茂みを置く。</summary>
        static int PlaceForest(Context ctx)
        {
            var parent = ctx.Group("Trees");
            int count = 0;
            for (int cluster = 0; cluster < 28; cluster++)
            {
                if (!ctx.TryRandomPoint(ArenaClearRadius + 8f, 108f, 25f, out Vector3 center)) continue;
                int n = ctx.Rng.Next(3, 7);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = center + ctx.RandomInCircle(12f);
                    if (!ctx.IsPlaceable(p, ArenaClearRadius, 25f)) continue;
                    if (ctx.TooClose(p, 7f)) continue;
                    string prefab = ctx.Rng.NextDouble() < 0.2 ? ctx.Pick(AccentTrees) : ctx.Pick(Trees);
                    if (ctx.Spawn(prefab, p, 7f, 11f, parent, sink: 0.2f) == null) continue;
                    ctx.Remember(p);
                    count++;

                    // 足元の茂み（木の根元を地面になじませる）。
                    int shrubs = ctx.Rng.Next(1, 3);
                    for (int s = 0; s < shrubs; s++)
                    {
                        Vector3 sp = p + ctx.RandomInCircle(4f);
                        if (ctx.IsPlaceable(sp, ArenaClearRadius - 4f, 30f)) ctx.Spawn(ctx.Pick(Shrubs), sp, 1.2f, 2.6f, parent, sink: 0.1f);
                    }
                }
            }
            return count;
        }

        /// <summary>範囲内にばらまく（花・岩）。targetHeight は min〜max(m)、maxSlope は置ける傾斜の上限。</summary>
        static int PlaceScattered(Context ctx, string group, string[] prefabs, int attempts, float minR, float maxR,
                                  float minHeight, float maxHeight, float maxSlope, float spacing)
        {
            var parent = ctx.Group(group);
            int count = 0;
            for (int i = 0; i < attempts; i++)
            {
                if (!ctx.TryRandomPoint(minR, maxR, maxSlope, out Vector3 p)) continue;
                if (ctx.TooClose(p, spacing)) continue;
                // 岩は少し埋める（置いただけだと浮いて見える）。
                float sink = group.Contains("Rock") ? 0.25f : 0f;
                if (ctx.Spawn(ctx.Pick(prefabs), p, minHeight, maxHeight, parent, sink) == null) continue;
                ctx.Remember(p);
                count++;
            }
            return count;
        }

        /// <summary>ToonScapes の植物を風で揺らすための設定（グローバルなシェーダー変数を流すコンポーネント）を用意する。</summary>
        static void EnsureWind()
        {
            var type = Type.GetType(WindTypeName);
            if (type == null) return;
            var existing = UnityEngine.Object.FindAnyObjectByType(type);
            Component wind = existing as Component;
            if (wind == null)
            {
                var go = new GameObject("ToonScapesWind");
                Undo.RegisterCreatedObjectUndo(go, "Wind");
                wind = go.AddComponent(type);
            }
            var so = new SerializedObject(wind);
            // デモの値は大きな島向けで強すぎるので、半分ほどに（そよ風）。
            so.FindProperty("windDirection").vector3Value = new Vector3(0.1f, 0f, 0.1f);
            so.FindProperty("windStrength").floatValue = 5f;
            so.FindProperty("windScale").floatValue = 2f;
            so.FindProperty("windSpeed").floatValue = 3f;
            so.FindProperty("windJitter").floatValue = 1.5f;
            var noise = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath(WindNoiseGuid));
            if (noise != null) so.FindProperty("noiseTexture").objectReferenceValue = noise;
            so.ApplyModifiedProperties();
        }

        // ------------------------------------------------------------------ 共通の道具

        sealed class Context
        {
            public readonly Terrain Terrain;
            public readonly System.Random Rng;
            readonly Transform _root;
            readonly TerrainData _data;
            readonly float[,,] _alpha;
            readonly List<Vector3> _placed = new();
            readonly Dictionary<string, (GameObject prefab, float height)> _cache = new();

            public Context(Terrain terrain, System.Random rng, Transform root)
            {
                Terrain = terrain;
                Rng = rng;
                _root = root;
                _data = terrain.terrainData;
                _alpha = _data.GetAlphamaps(0, 0, _data.alphamapWidth, _data.alphamapHeight);
            }

            public Transform Group(string name)
            {
                var t = _root.Find(name);
                if (t != null) return t;
                var go = new GameObject(name);
                go.transform.SetParent(_root, false);
                return go.transform;
            }

            public string Pick(string[] list) => list[Rng.Next(list.Length)];

            public Vector3 RandomInCircle(float radius)
            {
                float a = (float)Rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt((float)Rng.NextDouble()) * radius; // √ で面積あたり均一に
                return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }

            /// <summary>中心(原点)から minR〜maxR の輪の中で、置ける点を探す（数回試す）。</summary>
            public bool TryRandomPoint(float minR, float maxR, float maxSlope, out Vector3 p)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = (float)Rng.NextDouble() * Mathf.PI * 2f;
                    float r = Mathf.Lerp(minR, maxR, Mathf.Sqrt((float)Rng.NextDouble()));
                    p = ArenaCenter + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    if (IsPlaceable(p, minR, maxSlope)) return true;
                }
                p = default;
                return false;
            }

            /// <summary>地形の内側・闘技場の外・道の外・傾斜が緩い、のすべてを満たすか。</summary>
            public bool IsPlaceable(Vector3 p, float clearRadius, float maxSlope)
            {
                Vector3 local = p - Terrain.GetPosition();
                Vector3 size = _data.size;
                const float margin = 4f;
                if (local.x < margin || local.z < margin || local.x > size.x - margin || local.z > size.z - margin) return false;

                Vector3 flat = p - ArenaCenter; flat.y = 0f;
                if (flat.magnitude < clearRadius) return false;

                // 道（谷道・脇道・尾根の参道・崖沿いの小道）の上と両脇も空ける。
                if (ExplorationLayout.IsOnPath(p, 2f)) return false;

                // 初期エリア（チュートリアルの中庭）と、平原へ下りる谷道も空ける。
                if (StartAreaBuilder.IsReserved(p, 6f)) return false;

                // 平原の拠点（楔・石柱の輪と、守備隊が立つ広さ）も空ける。
                if (BaseCampBuilder.IsReserved(p, 5f)) return false;

                // 寄り道の奥（宝箱の行き止まり）と宝箱の周りも空ける（木や岩で宝箱が隠れない・ふさがれないように）。
                if (ExplorationLayout.IsInNook(p, 1f) || TreasureBuilder.IsReserved(p, 1.5f)) return false;

                float u = local.x / size.x, v = local.z / size.z;
                if (_data.GetSteepness(u, v) > maxSlope) return false;

                int ax = Mathf.Clamp(Mathf.RoundToInt(u * (_data.alphamapWidth - 1)), 0, _data.alphamapWidth - 1);
                int az = Mathf.Clamp(Mathf.RoundToInt(v * (_data.alphamapHeight - 1)), 0, _data.alphamapHeight - 1);
                if (_data.alphamapLayers > 1 && _alpha[az, ax, 1] > PathDirtThreshold) return false; // 土＝道
                return true;
            }

            public bool TooClose(Vector3 p, float spacing)
            {
                float sq = spacing * spacing;
                foreach (var q in _placed)
                {
                    float dx = p.x - q.x, dz = p.z - q.z;
                    if (dx * dx + dz * dz < sq) return true;
                }
                return false;
            }

            public void Remember(Vector3 p) => _placed.Add(p);

            public float GroundHeight(Vector3 p) => Terrain.SampleHeight(p) + Terrain.GetPosition().y;

            /// <summary>地面に置いて、目標の高さ(m)になるよう縮める。sink = 高さに対する埋める割合。</summary>
            public GameObject Spawn(string path, Vector3 p, float minHeight, float maxHeight, Transform parent, float sink)
            {
                p.y = GroundHeight(p);
                var go = SpawnRaw(path, p, minHeight, maxHeight, parent);
                if (go == null) return null;
                go.transform.rotation = Quaternion.Euler(0f, (float)Rng.NextDouble() * 360f, 0f);
                if (sink > 0f)
                {
                    float h = go.transform.localScale.y * Measure(path).height;
                    go.transform.position -= Vector3.up * h * sink * 0.1f;
                }
                return go;
            }

            public GameObject SpawnRaw(string path, Vector3 p, float minHeight, float maxHeight, Transform parent)
            {
                var (prefab, height) = Measure(path);
                if (prefab == null || height <= 0.01f) return null;
                float target = Mathf.Lerp(minHeight, maxHeight, (float)Rng.NextDouble());
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.position = p;
                go.transform.localScale = Vector3.one * (target / height);
                return go;
            }

            /// <summary>プレハブの実寸の高さ(m)を測る（一度だけ仮に置いて Renderer の範囲を合わせる）。</summary>
            (GameObject prefab, float height) Measure(string path)
            {
                if (_cache.TryGetValue(path, out var hit)) return hit;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + path + ".prefab");
                float height = 0f;
                if (prefab != null)
                {
                    var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    temp.transform.position = Vector3.zero;
                    var renderers = temp.GetComponentsInChildren<Renderer>();
                    if (renderers.Length > 0)
                    {
                        var b = renderers[0].bounds;
                        foreach (var r in renderers) b.Encapsulate(r.bounds);
                        height = b.size.y;
                    }
                    UnityEngine.Object.DestroyImmediate(temp);
                }
                var result = (prefab, height);
                _cache[path] = result;
                return result;
            }
        }
    }
}

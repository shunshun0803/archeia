using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>道の中心線から、溶岩の面と冷えた縁を作る。どちらも描画専用で、歩ける地形はそのまま使う。</summary>
    internal static class VolcanoPoolMesh
    {
        const string Folder = "Assets/_Dev/Environment/Chapter6";
        const int Segments = 20;
        const int Columns = 4;

        internal static Transform Build(Transform root, float radius, Material lava, Material crust, System.Func<float, float, float> top)
        {
            var path = ClosestPath(root.position, out float center, out float total);
            var points = path.Points;
            float start = Mathf.Max(0f, center - radius);
            float end = Mathf.Min(total, center + radius);
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var left = new List<Vector3>();
            var right = new List<Vector3>();

            for (int row = 0; row <= Segments; row++)
            {
                float distance = Mathf.Lerp(start, end, row / (float)Segments);
                Vector3 along = At(points, distance);
                Vector3 tangent = At(points, Mathf.Min(total, distance + 0.25f)) - At(points, Mathf.Max(0f, distance - 0.25f));
                Vector3 side = Vector3.Cross(Vector3.up, new Vector3(tangent.x, 0f, tangent.z)).normalized;

                // 道幅と従来の円形範囲の小さい方を取り、端へ向かってすぼめる。
                float offset = distance - center;
                float half = Mathf.Min(path.HalfWidth - 0.38f, Mathf.Sqrt(Mathf.Max(0.04f, radius * radius - offset * offset)) * 0.93f);
                Vector3 mid = new Vector3(along.x - root.position.x, 0f, along.z - root.position.z);
                left.Add(mid - side * half);
                right.Add(mid + side * half);
                for (int col = 0; col <= Columns; col++)
                {
                    float across = col * 2f / Columns - 1f;
                    vertices.Add(mid + side * (half * across));
                    uv.Add(new Vector2(0f, row == 0 || row == Segments ? 1f : Mathf.Abs(across)));
                    if (row > 0 && col > 0)
                    {
                        int d = vertices.Count - 1;
                        Quad(triangles, d - Columns - 2, d - 1, d, d - Columns - 1);
                    }
                }
            }

            // 閉じた外周を作り、地表に沿わせた黒い岩の帯で窪みの縁を出す。
            var boundary = new List<Vector3>(left);
            right.Reverse();
            boundary.AddRange(right);
            // 水面の下へ側面を伸ばし、満ちても斜面の上に板だけが浮かないようにする。
            int edge = vertices.Count;
            for (int i = 0; i < boundary.Count; i++)
            {
                vertices.Add(boundary[i]);
                vertices.Add(boundary[i] - Vector3.up * 5f);
                uv.Add(new Vector2(0f, 1f));
                uv.Add(new Vector2(0f, 1f));
                int a = edge + i * 2;
                int b = edge + ((i + 1) % boundary.Count) * 2;
                Quad(triangles, a, a + 1, b + 1, b);
            }
            var surface = AddMesh(root, "Lava", vertices, triangles, uv, lava, 0.14f);
            vertices.Clear();
            triangles.Clear();
            for (int i = 0; i < boundary.Count; i++)
            {
                var inner = boundary[i];
                var prev = boundary[(i + boundary.Count - 1) % boundary.Count];
                var next = boundary[(i + 1) % boundary.Count];
                Vector3 outward = Vector3.Cross(next - prev, Vector3.up).normalized;
                float roughness = 0.5f + 0.5f * Mathf.Sin(i * 2.37f);
                AddBankPoint(vertices, root, inner - outward * 0.15f, -0.08f, top);
                AddBankPoint(vertices, root, inner + outward * 0.12f, 0.22f + 0.14f * roughness, top);
                AddBankPoint(vertices, root, inner + outward * (0.48f + 0.15f * roughness), 0.04f, top);
                int a = i * 3;
                int b = ((i + 1) % boundary.Count) * 3;
                Quad(triangles, a, a + 1, b + 1, b);
                Quad(triangles, a + 1, a + 2, b + 2, b + 1);
            }
            AddMesh(root, "BasaltRim", vertices, triangles, null, crust, 0f);
            return surface;
        }

        static void AddBankPoint(List<Vector3> vertices, Transform root, Vector3 local, float lift, System.Func<float, float, float> top)
        {
            Vector3 world = root.position + local;
            local.y = top(world.x, world.z) - root.position.y + lift;
            vertices.Add(local);
        }

        static void Quad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        static Transform AddMesh(Transform root, string name, List<Vector3> vertices, List<int> triangles,
            List<Vector2> uv, Material material, float extraHeight)
        {
            string path = $"{Folder}/{root.name}_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = root.name + "_" + name };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            if (uv != null) mesh.SetUVs(0, uv);
            else
            {
                // 玄武岩の頂点色を帯の断面で変え、黒い内側と冷えた外側を塗り分ける。
                var colors = new Color[vertices.Count];
                for (int i = 0; i < colors.Length; i++)
                {
                    float shade = i % 3 == 0 ? 0.58f : i % 3 == 1 ? 1f : 0.78f;
                    colors[i] = new Color(shade, shade, shade, 1f);
                }
                mesh.colors = colors;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, extraHeight, 0f));
            mesh.bounds = bounds;
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }

            var obj = new GameObject(name);
            obj.transform.SetParent(root, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj.transform;
        }

        static TerrainNetwork.Path ClosestPath(Vector3 point, out float at, out float total)
        {
            var bestPath = default(TerrainNetwork.Path);
            float best = float.PositiveInfinity;
            at = total = 0f;
            foreach (var path in VolcanoLayout.Paths)
            {
                float length = 0f;
                float previous = best;
                for (int i = 1; i < path.Points.Length; i++)
                {
                    var a = Xz(path.Points[i - 1]);
                    var line = Xz(path.Points[i]) - a;
                    float square = line.sqrMagnitude;
                    if (square < 0.0001f) continue;
                    float segment = Mathf.Sqrt(square);
                    float t = Mathf.Clamp01(Vector2.Dot(Xz(point) - a, line) / square);
                    float error = (Xz(point) - a - line * t).sqrMagnitude;
                    if (error < best)
                    {
                        best = error;
                        bestPath = path;
                        at = length + segment * t;
                    }
                    length += segment;
                }
                if (best < previous) total = length;
            }
            return bestPath;
        }

        static Vector3 At(Vector3[] points, float distance)
        {
            for (int i = 1; i < points.Length; i++)
            {
                float segment = (Xz(points[i]) - Xz(points[i - 1])).magnitude;
                if (segment < 0.0001f) continue;
                if (distance <= segment) return Vector3.Lerp(points[i - 1], points[i], distance / segment);
                distance -= segment;
            }
            return points[points.Length - 1];
        }

        static Vector2 Xz(Vector3 p) => new Vector2(p.x, p.z);
    }
}

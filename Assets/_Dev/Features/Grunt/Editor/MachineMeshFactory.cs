using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 機械兵の装甲部品のメッシュをコードで作ってアセットに保存する（外部のモデルを使わない＝素材パックに依存しない）。
    ///
    /// 【形の種類】
    ///  ・TaperedBox：上へ行くほど細くなる箱（装甲板・肩当て・前腕とすねの当て物）。角の立った石のブロック。
    ///  ・Extrude：YZ 平面の凸多角形を X 方向へ厚みを付けて押し出す（兜のヒレ・角・肩の突起）。
    ///  ・Torus：輪（射手・隊長の背中に浮かぶ光輪）。
    ///  ・Crystal：上下に伸ばした八面体（胸の核の結晶）。
    ///
    /// 【シェーダーとの約束（AncientMachine.shader）】
    ///  ・UV は「実寸(m) ÷ UVMeters」。体の UV とだいたい同じ細かさになり、回路の溝の大きさがそろう。
    ///  ・平らな面ごとに法線を分ける（角が立ったトゥーンの陰影）。代わりに輪郭線用の「滑らかな法線」を tangent に入れる
    ///    （面ごとの法線で押し出すと角で輪郭線が割れるため。部品のマテリアルは _OutlineUseTangent = 1）。
    ///    部品は凸な形なので、滑らかな法線は「中心から頂点への向き」で十分。
    /// </summary>
    public static class MachineMeshFactory
    {
        /// <summary>UV 1 が何 m か。体（身長 1.68m）の UV の実寸に合わせた値。</summary>
        public const float UVMeters = 1.2f;

        const string Dir = "Assets/_Dev/Features/Grunt/Meshes/";

        // ---------------------------------------------------------------- 形

        /// <summary>
        /// 先細りの箱。底面 size.x × size.z、高さ size.y（原点は底面の中心、+Y が上）。
        /// 上面は底面を topScale 倍に縮め、topShiftZ だけ前後にずらす（肩当ての“かぶさる”形などに）。
        /// </summary>
        public static Mesh TaperedBox(string name, Vector3 size, Vector2 topScale, float topShiftZ = 0f)
        {
            float hx = size.x * 0.5f, hz = size.z * 0.5f, h = size.y;
            float tx = hx * topScale.x, tz = hz * topScale.y;
            var b = new[] // 底面 4 点（反時計回り：上から見て）
            {
                new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz),
            };
            var t = new[]
            {
                new Vector3(-tx, h, -tz + topShiftZ), new Vector3(tx, h, -tz + topShiftZ), new Vector3(tx, h, tz + topShiftZ), new Vector3(-tx, h, tz + topShiftZ),
            };
            var mb = new MeshBuilder(new Vector3(0, h * 0.5f, topShiftZ * 0.5f));
            mb.Quad(t[0], t[3], t[2], t[1]); // 上
            mb.Quad(b[0], b[1], b[2], b[3]); // 下
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                mb.Quad(b[i], t[i], t[j], b[j]); // 側面
            }
            return mb.Build(name);
        }

        /// <summary>
        /// YZ 平面の凸多角形（反時計回り：+X 側から見て）を、X 方向へ厚み thickness で押し出す（中心は X=0）。
        /// ヒレ・角・突起に使う。
        /// </summary>
        public static Mesh Extrude(string name, Vector2[] polyYZ, float thickness)
        {
            float hx = thickness * 0.5f;
            int n = polyYZ.Length;
            var center = Vector3.zero;
            for (int i = 0; i < n; i++) center += new Vector3(0, polyYZ[i].x, polyYZ[i].y);
            center /= n;
            var mb = new MeshBuilder(center);
            // 表（+X）と裏（-X）の面を扇形に三角形分割（凸なので中心からの扇で良い）。
            for (int i = 1; i < n - 1; i++)
            {
                mb.Tri(P(polyYZ[0], hx), P(polyYZ[i], hx), P(polyYZ[i + 1], hx));
                mb.Tri(P(polyYZ[0], -hx), P(polyYZ[i + 1], -hx), P(polyYZ[i], -hx));
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                mb.Quad(P(polyYZ[i], -hx), P(polyYZ[i], hx), P(polyYZ[j], hx), P(polyYZ[j], -hx));
            }
            return mb.Build(name);

            static Vector3 P(Vector2 yz, float x) => new Vector3(x, yz.x, yz.y);
        }

        /// <summary>輪（XY 平面、中心は原点、Z が輪の軸）。majorRadius＝輪の半径、minorRadius＝太さの半径。滑らかな法線。</summary>
        public static Mesh Torus(string name, float majorRadius, float minorRadius, int segments = 48, int sides = 8)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float circumference = 2f * Mathf.PI * majorRadius;
            float tube = 2f * Mathf.PI * minorRadius;
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = u * Mathf.PI * 2f;
                var ringDir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= sides; j++)
                {
                    float v = j / (float)sides;
                    float b = v * Mathf.PI * 2f;
                    var n = ringDir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(ringDir * majorRadius + n * minorRadius);
                    normals.Add(n);
                    // v 方向（光の脈が流れる向き）を輪の周に沿わせる＝光が輪を回って見える。
                    uvs.Add(new Vector2(v * tube / UVMeters, u * circumference / UVMeters));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < segments; i++)
            for (int j = 0; j < sides; j++)
            {
                int a0 = i * row + j, a1 = a0 + 1, b0 = a0 + row, b1 = b0 + 1;
                tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            // 輪郭線用の tangent＝法線そのまま（もともと滑らか）。
            var tangents = new List<Vector4>(normals.Count);
            foreach (var n in normals) tangents.Add(new Vector4(n.x, n.y, n.z, 1f));
            mesh.SetTangents(tangents);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// ふた無しの筒（光の柱用）。底面の中心が原点、+Y へ height、半径 radius。
        /// UV は x=周方向、y=長さ方向 0..1（EnergyLaser シェーダーの約束。ボスのブレスの筒と同じ）。
        /// </summary>
        public static Mesh Tube(string name, float radius, float height, int segments = 24)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(n * radius);
                verts.Add(n * radius + Vector3.up * height);
                normals.Add(n);
                normals.Add(n);
                uvs.Add(new Vector2((float)i / segments, 0f));
                uvs.Add(new Vector2((float)i / segments, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                tris.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            var tangents = new List<Vector4>(normals.Count);
            foreach (var n in normals) tangents.Add(new Vector4(n.x, n.y, n.z, 1f));
            mesh.SetTangents(tangents);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>上下に伸ばした八面体（原点中心、+Y が上）。radius＝腰の半径、height＝全高。</summary>
        public static Mesh Crystal(string name, float radius, float height)
        {
            var top = new Vector3(0, height * 0.5f, 0);
            var bottom = new Vector3(0, -height * 0.5f, 0);
            var ring = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                ring[i] = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
            }
            var mb = new MeshBuilder(Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                mb.Tri(top, ring[j], ring[i]);
                mb.Tri(bottom, ring[i], ring[j]);
            }
            return mb.Build(name);
        }

        // ---------------------------------------------------------------- 保存

        /// <summary>メッシュをアセットとして保存する。既にあれば中身だけ入れ替える（GUID を保つ＝プレハブの参照が切れない）。</summary>
        public static Mesh Save(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder(Dir.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/_Dev/Features/Grunt", "Meshes");
            string path = Dir + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetTangents(mesh.tangents);
            existing.SetUVs(0, mesh.uv);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ---------------------------------------------------------------- 平らな面の組み立て

        /// <summary>平らな面（三角形・四角形）を、面ごとの法線と実寸の UV で積み上げる小さな道具。</summary>
        sealed class MeshBuilder
        {
            readonly List<Vector3> _v = new();
            readonly List<Vector3> _n = new();
            readonly List<Vector2> _uv = new();
            readonly List<int> _t = new();
            readonly Vector3 _center;

            /// <param name="center">形の中心。凸な形なので「面の法線が中心を向いていたら裏返し」で表裏をそろえられる
            /// （頂点の並び順を気にせず書ける）。輪郭線用の滑らかな法線の基準にも使う。</param>
            public MeshBuilder(Vector3 center) => _center = center;

            public void Tri(Vector3 a, Vector3 b, Vector3 c) => Face(new[] { a, b, c }, new[] { 0, 1, 2 });
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Face(new[] { a, b, c, d }, new[] { 0, 1, 2, 0, 2, 3 });

            void Face(Vector3[] p, int[] idx)
            {
                var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                if (Vector3.Dot(n, p[0] - _center) < 0f)
                {
                    // 内向きだった：並びを逆にする（Unity は時計回りが表。法線も外向きに）。
                    System.Array.Reverse(p);
                    n = -n;
                }
                // 面の上に 2 軸を取り、実寸(m) を UV にする（どの面も同じ細かさの模様になる）。
                // 面の「上」方向をなるべく世界の +Y に合わせる＝光の脈が部品の上下方向へ流れる。
                var up = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
                var ax = Vector3.Cross(up, n).normalized;
                var ay = Vector3.Cross(n, ax);
                int start = _v.Count;
                foreach (var q in p)
                {
                    _v.Add(q);
                    _n.Add(n);
                    _uv.Add(new Vector2(Vector3.Dot(q, ax), Vector3.Dot(q, ay)) / UVMeters);
                }
                foreach (int i in idx) _t.Add(start + i);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_t, 0);
                // 輪郭線用の滑らかな法線（中心→頂点の向き）を tangent に入れる。
                var tangents = new List<Vector4>(_v.Count);
                foreach (var v in _v)
                {
                    var s = (v - _center).normalized;
                    tangents.Add(new Vector4(s.x, s.y, s.z, 1f));
                }
                mesh.SetTangents(tangents);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}

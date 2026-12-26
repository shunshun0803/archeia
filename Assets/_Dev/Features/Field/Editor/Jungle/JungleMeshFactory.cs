using System.Collections.Generic;
using TinkerTinker.Field.Editor.Marsh;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」の小物の形をコードで作る（第 3 章の MarshMeshFactory.Builder を使う。保存先 Environment/Chapter4/Meshes）。
    /// 色は頂点カラー（A＝風の揺れの重み）で、シェーダーは第 3 章と同じ Tinker/MarshProp（MarshProp.mat＝幹・岩、MarshPlant.mat＝両面の葉）。
    ///
    /// 【形の方向＝夜の密林】湿地の白骨とは逆に、深い緑の重なり。高い木の梢（14〜22m）が段の崖の上に壁のように茂り、
    ///   板根（根元の張り出し）と垂れる蔓で「古い」密林に。月明かりで沈みすぎないよう、梢の上面は明るめの緑。
    /// </summary>
    internal static class JungleMeshFactory
    {
        public const string Dir = "Assets/_Dev/Environment/Chapter4/Meshes/";

        static readonly Color Bark = new Color(0.20f, 0.16f, 0.12f);
        static readonly Color BarkMoss = new Color(0.16f, 0.22f, 0.12f);
        static readonly Color LeafDark = new Color(0.06f, 0.14f, 0.07f);
        static readonly Color LeafMid = new Color(0.12f, 0.26f, 0.11f);
        static readonly Color LeafLight = new Color(0.24f, 0.42f, 0.17f);
        static readonly Color PalmLeaf = new Color(0.20f, 0.36f, 0.14f);
        static readonly Color Vine = new Color(0.10f, 0.19f, 0.09f);
        static readonly Color Fern = new Color(0.13f, 0.30f, 0.12f);
        static readonly Color FernTip = new Color(0.30f, 0.48f, 0.20f);

        /// <summary>幹・枝・根（片面、MarshProp.mat）と葉（両面、MarshPlant.mat）を分けて保存する（名前の末尾 _Wood / _Leaf）。</summary>
        public static Dictionary<string, Mesh> BuildAll()
        {
            var d = new Dictionary<string, Mesh>();
            void Put(Mesh m) => d[m.name] = Save(m);
            for (int i = 0; i < 5; i++) { var (w, l) = JungleTree("Jungle_Tree_" + i, 100 + i, 14f + i * 2f); Put(w); Put(l); }
            for (int i = 0; i < 3; i++) { var (w, l) = SmallTree("Jungle_SmallTree_" + i, 200 + i, 6f + i * 1.5f); Put(w); Put(l); }
            for (int i = 0; i < 2; i++) { var (w, l) = Palm("Jungle_Palm_" + i, 300 + i, 8f + i * 2.5f); Put(w); Put(l); }
            for (int i = 0; i < 3; i++) Put(FernClump("Jungle_Fern_" + i, 400 + i));
            for (int i = 0; i < 2; i++) Put(BigLeaves("Jungle_BigLeaf_" + i, 500 + i));
            for (int i = 0; i < 3; i++) Put(Bush("Jungle_Bush_" + i, 600 + i));
            for (int i = 0; i < 3; i++) Put(VineCurtain("Jungle_Vines_" + i, 700 + i, 6f + i * 3f));
            for (int i = 0; i < 2; i++) Put(RootTangle("Jungle_Roots_" + i, 800 + i));
            for (int i = 0; i < 3; i++) { var (w, g) = GlowShrooms("Jungle_Shroom_" + i, 900 + i); Put(w); Put(g); }
            AssetDatabase.SaveAssets();
            return d;
        }

        static float R(System.Random rng, float a, float b) => MarshMeshFactory.Rand(rng, a, b);

        // ---------------------------------------------------------------- 木

        /// <summary>
        /// 密林の大木：少し曲がった幹（根元に板根 5〜7 枚）、上の方で 3〜5 本の太い枝、枝先と幹の先に梢の塊、梢から垂れる蔓。
        /// </summary>
        static (Mesh wood, Mesh leaf) JungleTree(string name, int seed, float height)
        {
            var rng = new System.Random(seed);
            var wood = new MarshMeshFactory.Builder();
            var leaf = new MarshMeshFactory.Builder();
            float baseR = height * 0.04f;
            var trunk = MarshMeshFactory.Wander(rng, Vector3.zero, Vector3.up, height, 10, 0.08f);
            wood.Tube(trunk, i => Mathf.Lerp(baseR, baseR * 0.35f, i), t => Color.Lerp(BarkMoss, Bark, t), 9);
            // 板根：幹の根元から外へ、地面へ潜る薄い弧（太い管を 2 本重ねて板っぽく）。
            int fins = 5 + rng.Next(3);
            for (int f = 0; f < fins; f++)
            {
                Vector3 o = Quaternion.Euler(0f, f * 360f / fins + R(rng, -15f, 15f), 0f) * Vector3.forward;
                Vector3 p0 = Vector3.up * R(rng, 1.8f, 2.6f) + o * baseR * 0.8f;
                Vector3 p1 = o * R(rng, 1.4f, 2.2f) + Vector3.up * 0.7f;
                Vector3 p2 = o * R(rng, 2.6f, 3.6f) + Vector3.down * 0.4f;
                wood.Tube(MarshMeshFactory.Bezier(p0, p1, p2, 7), t => Mathf.Lerp(baseR * 0.45f, 0.08f, t), _ => BarkMoss, 5);
            }
            var crowns = new List<Vector3> { trunk[trunk.Length - 1] };
            int branches = 3 + rng.Next(3);
            for (int b = 0; b < branches; b++)
            {
                float at = R(rng, 0.62f, 0.9f);
                Vector3 s = MarshMeshFactory.Along(trunk, at);
                Vector3 side = Quaternion.Euler(0f, b * 137.5f + R(rng, -20f, 20f), 0f) * Vector3.forward;
                var pts = MarshMeshFactory.Wander(rng, s, (side + Vector3.up * R(rng, 0.5f, 0.9f)).normalized, height * R(rng, 0.25f, 0.38f), 5, 0.2f, 0.05f);
                wood.Tube(pts, i => Mathf.Lerp(baseR * 0.45f, baseR * 0.12f, i), _ => Bark, 6);
                crowns.Add(pts[pts.Length - 1]);
            }
            foreach (var c in crowns)
            {
                float r = R(rng, 2.8f, 4.4f) * height / 18f;
                leaf.Blob(c + Vector3.up * r * 0.25f, new Vector3(r, r * 0.55f, r), LeafDark, LeafLight, 0.28f, rng.Next(), 0.25f);
                // 梢から垂れる蔓（2〜4 本）。
                int vines = 2 + rng.Next(3);
                for (int v = 0; v < vines; v++)
                {
                    Vector3 top = c + new Vector3(R(rng, -r, r) * 0.7f, -r * 0.3f, R(rng, -r, r) * 0.7f);
                    float len = R(rng, 3f, Mathf.Min(9f, height * 0.5f));
                    leaf.Tube(new[] { top, top + new Vector3(R(rng, -0.3f, 0.3f), -len * 0.5f, R(rng, -0.3f, 0.3f)), top + Vector3.down * len },
                              _ => 0.05f, _ => Vine, 4, swayFrom: 0.2f, swayTo: 1f);
                }
            }
            return (wood.Build(name + "_Wood"), leaf.Build(name + "_Leaf"));
        }

        /// <summary>低い木（下層の木）：細い幹と丸い梢 2〜3 つ。</summary>
        static (Mesh wood, Mesh leaf) SmallTree(string name, int seed, float height)
        {
            var rng = new System.Random(seed);
            var wood = new MarshMeshFactory.Builder();
            var leaf = new MarshMeshFactory.Builder();
            var trunk = MarshMeshFactory.Wander(rng, Vector3.zero, Vector3.up, height * 0.75f, 6, 0.15f);
            wood.Tube(trunk, i => Mathf.Lerp(0.22f, 0.08f, i), t => Color.Lerp(BarkMoss, Bark, t), 6);
            Vector3 top = trunk[trunk.Length - 1];
            int blobs = 2 + rng.Next(2);
            for (int b = 0; b < blobs; b++)
            {
                float r = R(rng, 1.6f, 2.4f) * height / 7f;
                Vector3 c = top + new Vector3(R(rng, -1f, 1f), R(rng, -0.4f, 0.8f), R(rng, -1f, 1f));
                leaf.Blob(c, new Vector3(r, r * 0.7f, r), LeafDark, LeafMid, 0.25f, rng.Next(), 0.3f);
            }
            return (wood.Build(name + "_Wood"), leaf.Build(name + "_Leaf"));
        }

        /// <summary>椰子に似た木：大きく反った細い幹（節の色の縞）、先に長い葉 8〜10 枚が垂れる。</summary>
        static (Mesh wood, Mesh leaf) Palm(string name, int seed, float height)
        {
            var rng = new System.Random(seed);
            var wood = new MarshMeshFactory.Builder();
            var leaf = new MarshMeshFactory.Builder();
            Vector3 lean = new Vector3(R(rng, 0.6f, 1.2f), 0f, R(rng, -0.4f, 0.4f));
            var trunk = MarshMeshFactory.Bezier(Vector3.zero, Vector3.up * height * 0.55f, Vector3.up * height + lean * height * 0.25f, 10);
            wood.Tube(trunk, i => Mathf.Lerp(0.3f, 0.17f, i), t => (Mathf.FloorToInt(t * 14f) % 2 == 0 ? Bark : Bark * 1.25f), 7);
            Vector3 top = trunk[trunk.Length - 1];
            int fronds = 8 + rng.Next(3);
            for (int f = 0; f < fronds; f++)
            {
                float yaw = f * 360f / fronds + R(rng, -10f, 10f);
                Vector3 o = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                // 外へ伸びてから垂れる：Blade の lean を外向き＋下向きに。
                leaf.Blade(top, o * 1.2f + Vector3.down * 0.9f, R(rng, 3.2f, 4.4f), 0.42f, yaw + 90f, PalmLeaf * 0.8f, PalmLeaf, segs: 6);
            }
            return (wood.Build(name + "_Wood"), leaf.Build(name + "_Leaf"));
        }

        // ---------------------------------------------------------------- 下草

        /// <summary>羊歯の株：根元から 12〜18 枚の細い葉が外へ大きく反る（両面）。</summary>
        static Mesh FernClump(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new MarshMeshFactory.Builder();
            int n = 12 + rng.Next(7);
            for (int i = 0; i < n; i++)
            {
                float yaw = i * 360f / n + R(rng, -12f, 12f);
                Vector3 o = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                mb.Blade(Vector3.down * 0.05f, o * R(rng, 0.9f, 1.4f), R(rng, 0.9f, 1.5f), R(rng, 0.12f, 0.18f), yaw + 90f, Fern, FernTip, segs: 5);
            }
            return mb.Build(name);
        }

        /// <summary>大きな葉の草（クワズイモのような）：茎の先に幅の広い葉 5〜7 枚。</summary>
        static Mesh BigLeaves(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new MarshMeshFactory.Builder();
            int n = 5 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float yaw = i * 360f / n + R(rng, -20f, 20f);
                Vector3 o = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float h = R(rng, 0.8f, 1.5f);
                Vector3 tip = o * R(rng, 0.3f, 0.6f) + Vector3.up * h;
                mb.Tube(new[] { Vector3.zero, tip }, _ => 0.03f, _ => Fern, 4, swayFrom: 0f, swayTo: 0.6f);
                mb.Blade(tip, o * 1.1f + Vector3.down * 0.5f, R(rng, 1.1f, 1.6f), R(rng, 0.38f, 0.52f), yaw + 90f, LeafMid, LeafLight, segs: 4);
            }
            return mb.Build(name);
        }

        /// <summary>茂み：低い塊 2〜4 つ。</summary>
        static Mesh Bush(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new MarshMeshFactory.Builder();
            int n = 2 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float r = R(rng, 0.8f, 1.5f);
                mb.Blob(new Vector3(R(rng, -1f, 1f), r * 0.45f, R(rng, -1f, 1f)), new Vector3(r, r * 0.65f, r), LeafDark, LeafMid, 0.3f, rng.Next(), 0.15f, 6, 9);
            }
            return mb.Build(name);
        }

        /// <summary>
        /// 崖から垂れる蔓の幕：原点（崖の縁の上）から幅 6m に 10〜16 本、下へ length まで（-Z 側＝崖の外へ少し膨らむ）。
        /// 蔓に沿って小さな葉。置く時は -Z を歩ける側（崖の外）へ向ける。
        /// </summary>
        static Mesh VineCurtain(string name, int seed, float length)
        {
            var rng = new System.Random(seed);
            var mb = new MarshMeshFactory.Builder();
            int n = 10 + rng.Next(7);
            for (int i = 0; i < n; i++)
            {
                Vector3 top = new Vector3(R(rng, -3f, 3f), 0.2f, R(rng, -0.3f, 0.6f));
                float len = length * R(rng, 0.5f, 1f);
                Vector3 mid = top + new Vector3(R(rng, -0.4f, 0.4f), -len * 0.45f, -R(rng, 0.4f, 1.0f));
                Vector3 end = top + new Vector3(R(rng, -0.6f, 0.6f), -len, -R(rng, 0.1f, 0.5f));
                var pts = MarshMeshFactory.Bezier(top, mid, end, 8);
                mb.Tube(pts, t => Mathf.Lerp(0.07f, 0.03f, t), _ => Vine, 4, swayFrom: 0f, swayTo: 0.6f);
                int leaves = 3 + rng.Next(4);
                for (int l = 0; l < leaves; l++)
                {
                    Vector3 p = MarshMeshFactory.Along(pts, R(rng, 0.15f, 0.95f));
                    float yaw = R(rng, 0f, 360f);
                    mb.Blade(p, (Quaternion.Euler(0f, yaw, 0f) * Vector3.forward) * 0.6f + Vector3.down * 0.3f, R(rng, 0.25f, 0.4f), 0.11f, yaw + 90f, LeafMid, LeafLight, segs: 2);
                }
            }
            return mb.Build(name);
        }

        /// <summary>石を抱く大きな根のからまり：地面から出て弧を描いてまた潜る太い根 4〜6 本（寺院の柱や壁に絡ませて置く）。</summary>
        static Mesh RootTangle(string name, int seed)
        {
            var rng = new System.Random(seed);
            var mb = new MarshMeshFactory.Builder();
            int n = 4 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                float yaw = R(rng, 0f, 360f);
                Vector3 o = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float span = R(rng, 3f, 6f), h = R(rng, 1.5f, 3.5f);
                Vector3 a = -o * span * 0.5f + Vector3.down * 0.5f, b = o * span * 0.5f + Vector3.down * 0.5f;
                Vector3 mid = Vector3.up * h * 1.6f + new Vector3(R(rng, -0.8f, 0.8f), 0f, R(rng, -0.8f, 0.8f));
                float r = R(rng, 0.18f, 0.32f);
                mb.Tube(MarshMeshFactory.Bezier(a, mid, b, 12), t => r * (1f - 0.3f * Mathf.Sin(t * Mathf.PI)), t => Color.Lerp(Bark, BarkMoss, Mathf.Sin(t * Mathf.PI)), 6);
            }
            return mb.Build(name);
        }

        /// <summary>
        /// 光る茸の群れ（夜の密林の明かり）：細い柄 4〜8 本（_Wood）と、その上の平たい傘（_Glow＝発光のマテリアル）。
        /// 道の縁に並べて、暗い夜でも道筋と崖の足元が見えるように。
        /// </summary>
        static (Mesh wood, Mesh glow) GlowShrooms(string name, int seed)
        {
            var rng = new System.Random(seed);
            var stems = new MarshMeshFactory.Builder();
            var caps = new MarshMeshFactory.Builder();
            int n = 4 + rng.Next(5);
            for (int i = 0; i < n; i++)
            {
                Vector3 b = new Vector3(R(rng, -0.6f, 0.6f), -0.05f, R(rng, -0.6f, 0.6f));
                float h = R(rng, 0.15f, 0.55f);
                Vector3 top = b + new Vector3(R(rng, -0.06f, 0.06f), h, R(rng, -0.06f, 0.06f));
                stems.Tube(new[] { b, top }, _ => 0.025f, _ => new Color(0.55f, 0.6f, 0.55f), 4);
                float r = R(rng, 0.08f, 0.2f);
                caps.Blob(top, new Vector3(r, r * 0.45f, r), Color.white * 0.8f, Color.white, 0.1f, rng.Next(), 0f, 4, 7);
            }
            return (stems.Build(name + "_Wood"), caps.Build(name + "_Glow"));
        }

        // ---------------------------------------------------------------- 保存

        static Mesh Save(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Environment/Chapter4")) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter4");
            if (!AssetDatabase.IsValidFolder(Dir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter4", "Meshes");
            string path = Dir + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetColors(mesh.colors);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
    }
}

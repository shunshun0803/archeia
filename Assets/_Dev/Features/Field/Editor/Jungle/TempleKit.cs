using System.Collections.Generic;
using TinkerTinker.Field.Editor.Marsh;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 密林の寺院の建物の部品（第 4 章）。石積みの基壇・階段・壁・柱・回廊・塔・根の坂を、当たり判定つきで組む。
    ///
    /// 【なぜ地形でなく建物で高さを作るか】地形（高さの地図）は 1 つの場所に 1 つの高さしか持てない＝上下に重なる道
    ///   （回廊の屋根の上と下の通路・塔の外階段・空中の石橋）が作れない。立体的な探索（2026-10-20 のユーザーの要望）のため、
    ///   寺院は全部この部品で作り、当たり判定（BoxCollider、Environment レイヤー）を自前で付ける。
    /// 【見た目】形はコード（MarshMeshFactory.Builder の箱）で、石を 1 個ずつ積んだ「石積み」＝段ごとに石の長さと色を少しずつ変える。
    ///   上を向く面は苔の緑を混ぜる。シェーダーは第 3 章の Tinker/MarshProp（頂点カラー）。
    /// 【使い方】部品は親（Transform）の下に「見た目のメッシュ 1 つ＋当たり判定の箱いくつか」の GameObject を作る。座標はワールド。
    /// </summary>
    internal sealed class TempleKit
    {
        // 石の色：アンコールの砂岩（灰褐色）。白い試作の画が「プラスチックの積み木」に見えたので、暗めの地＋黒い地衣の筋＋足元から這う苔で古びさせる。
        static readonly Color Stone = new Color(0.36f, 0.38f, 0.30f); // 月明かり（青紫）の下で紫に寄らないよう緑寄り
        static readonly Color StoneDark = new Color(0.22f, 0.24f, 0.19f);
        static readonly Color Lichen = new Color(0.15f, 0.16f, 0.14f);
        static readonly Color Moss = new Color(0.17f, 0.30f, 0.12f);
        static readonly Color Bark = new Color(0.22f, 0.18f, 0.13f);
        static readonly Color BarkMoss = new Color(0.18f, 0.25f, 0.13f);

        public const string MeshDir = "Assets/_Dev/Environment/Chapter4/Temple";

        Material _material;

        /// <summary>
        /// 大広間（Hall）に使うマテリアル（null なら普段の物）。影の面の環境光を弱めた複製（TempleInterior.mat）＝屋内が暗く、篝火と天窓の光が効く。
        /// 普段の物は第 4 章の環境光 2.0×影の倍率 1.6 で、屋根の下でも外と同じ明るさの平たい薄紫になった（2026-10-21）。
        /// </summary>
        public Material HallMaterial;
        readonly int _layer;
        readonly System.Random _rng;

        /// <summary>メッシュの保存先（既定は第 4 章。第 5 章の要塞は別のフォルダを指定して、第 4 章のメッシュを消さない）。</summary>
        public string MeshFolder = MeshDir;

        /// <summary>石の色への乗算（既定は白＝第 4 章のまま。第 5 章は雨に濡れた灰青の石へ寄せる）。</summary>
        public Color Tint = Color.white;
        public bool ReuseMeshAssets;
        int _serial;

        /// <summary>作り直しの始めに、前回の建物のメッシュ（Environment/Chapter4/Temple）を消す。</summary>
        public static void ClearMeshes()
        {
            if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Environment/Chapter4")) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter4");
            AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter4", "Temple");
        }

        public TempleKit(Material material, int layer, int seed)
        {
            _material = material;
            _layer = layer;
            _rng = new System.Random(seed);
        }

        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        // ---------------------------------------------------------------- 部品

        /// <summary>
        /// 石積みの基壇：底 bottom から上面 top までの直方体（中心 center・幅 size.x・奥行き size.y、向き yaw）。
        /// 側面は石積み、上面は敷石。当たり判定は箱 1 つ（上に乗れる・横からは壁）。
        /// </summary>
        public GameObject Platform(Transform parent, string name, Vector3 center, Vector2 size, float bottom, float top, float yaw = 0f, float moss = 0.35f)
        {
            var mb = new MarshMeshFactory.Builder();
            var rot = Quaternion.Euler(0f, yaw, 0f);
            float h = top - bottom;
            Vector3 c = new Vector3(center.x, bottom, center.z);
            // 四方の側面：石積み（外側の厚さ 0.8m の殻）＋中身の箱（見えない面を減らすため上面の敷石で蓋）。
            MasonryFace(mb, c, rot, new Vector3(0f, 0f, size.y * 0.5f - 0.4f), Vector3.right, size.x, h, 0.8f, moss);
            MasonryFace(mb, c, rot, new Vector3(0f, 0f, -size.y * 0.5f + 0.4f), Vector3.right, size.x, h, 0.8f, moss);
            MasonryFace(mb, c, rot, new Vector3(size.x * 0.5f - 0.4f, 0f, 0f), Vector3.forward, size.y - 1.6f, h, 0.8f, moss);
            MasonryFace(mb, c, rot, new Vector3(-size.x * 0.5f + 0.4f, 0f, 0f), Vector3.forward, size.y - 1.6f, h, 0.8f, moss);
            Paving(mb, c + Vector3.up * h, rot, size - new Vector2(1.6f, 1.6f), moss);
            var go = Make(parent, name, mb);
            AddBox(go, new Vector3(center.x, bottom + h * 0.5f, center.z), new Vector3(size.x, h, size.y), rot);
            return go;
        }

        /// <summary>
        /// 階段：下の段の真ん中 foot から dir の向きへ、高さ rise を run の長さで登る（幅 width）。
        /// 見た目は段（1 段 0.3m）、当たり判定は斜めの板 1 枚（段差に引っかからず滑らかに登れる）。両脇に低い袖壁。
        /// </summary>
        public GameObject Stairs(Transform parent, string name, Vector3 foot, Vector3 dir, float width, float rise, float run, bool sideWalls = true)
        {
            dir.y = 0f;
            dir.Normalize();
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var mb = new MarshMeshFactory.Builder();
            int steps = Mathf.Max(2, Mathf.RoundToInt(rise / 0.3f));
            float stepH = rise / steps, stepD = run / steps;
            for (int i = 0; i < steps; i++)
            {
                // 段 i：上面の高さ (i+1)*stepH、手前の辺が i*stepD。下まで埋めた箱（中身の詰まった階段）。
                float top = (i + 1) * stepH;
                Vector3 local = new Vector3(0f, top * 0.5f, i * stepD + stepD * 0.5f);
                var col = Vary(i % 3 == 0 ? Stone * 0.95f : Stone, 0.05f);
                mb.Box(foot + rot * local, new Vector3(width, top, stepD), rot, col);
                // 段の上面に苔の帯（端だけ）。
                if (_rng.NextDouble() < 0.4)
                    mb.Box(foot + rot * new Vector3(R(-width * 0.4f, width * 0.4f), top + 0.01f, i * stepD + stepD * 0.5f), new Vector3(R(0.4f, 1.2f), 0.02f, stepD * 0.9f), rot, Moss);
            }
            if (sideWalls)
                foreach (int s in new[] { -1, 1 })
                {
                    // 袖壁：階段の傾きに沿った斜めの低い壁（段々の箱で）。
                    for (int i = 0; i < steps; i += 2)
                    {
                        float top = (i + 2) * stepH + 0.5f;
                        mb.Box(foot + rot * new Vector3(s * (width * 0.5f + 0.3f), top * 0.5f, i * stepD + stepD), new Vector3(0.6f, top, stepD * 2f), rot, Vary(StoneDark, 0.04f));
                    }
                }
            var go = Make(parent, name, mb);
            // 斜めの当たり判定：段の角を結ぶ面（中心は高さの半分・奥行きの半分、傾き＝atan(rise/run)）。
            float len = Mathf.Sqrt(rise * rise + run * run);
            float pitch = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(go.transform, false);
            ramp.transform.SetPositionAndRotation(foot + rot * new Vector3(0f, rise * 0.5f, run * 0.5f), rot * Quaternion.Euler(-pitch, 0f, 0f));
            ramp.layer = _layer;
            var box = ramp.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.15f, 0f);
            box.size = new Vector3(width, 0.3f, len);
            if (sideWalls)
                foreach (int s in new[] { -1, 1 })
                    AddBox(go, foot + rot * new Vector3(s * (width * 0.5f + 0.3f), rise * 0.5f + 0.3f, run * 0.5f), new Vector3(0.6f, rise + 1.2f, run), rot);
            return go;
        }

        /// <summary>
        /// 石積みの壁：a→b（底 baseY・高さ height・厚さ thick）。broken（0..1）の割合で上の段が崩れて欠ける。
        /// 当たり判定は箱 1 つ（崩れても高さは残す＝越えられない）。windows＞0 なら等間隔に窓（回廊の外壁）。
        /// </summary>
        public GameObject Wall(Transform parent, string name, Vector3 a, Vector3 b, float baseY, float height, float thick, float broken = 0f, int windows = 0)
        {
            Vector3 d = b - a; d.y = 0f;
            float len = d.magnitude;
            var rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, d.normalized), Vector3.up); // +Z＝壁の面の向き、+X＝a→b
            Vector3 mid = (a + b) * 0.5f; mid.y = baseY;
            var mb = new MarshMeshFactory.Builder();
            MasonryFace(mb, mid, rot, Vector3.zero, Vector3.right, len, height, thick, 0.3f, broken, windows);
            // 窓の欄干（アンコールの回廊の窓＝ろくろで挽いた石の小柱が 5 本並ぶ）。窓の高さは MasonryFace と同じ 0.35〜0.75。
            if (windows > 0)
            {
                Vector3 along = d.normalized;
                float cell = len / windows, y0 = baseY + height * 0.35f, y1 = baseY + height * 0.75f;
                for (int k = 0; k < windows; k++)
                {
                    Vector3 wc = mid + along * (-len * 0.5f + cell * (k + 0.5f));
                    for (int j = 0; j < 5; j++)
                    {
                        Vector3 bp = wc + along * (-0.48f + j * 0.24f);
                        var pts = new[] { new Vector3(bp.x, y0, bp.z), new Vector3(bp.x, (y0 + y1) * 0.5f, bp.z), new Vector3(bp.x, y1, bp.z) };
                        mb.Tube(pts, u => 0.07f + 0.035f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 4f)), _ => Vary(Stone, 0.05f), 6);
                    }
                }
            }
            var go = Make(parent, name, mb);
            AddBox(go, mid + Vector3.up * height * 0.5f, new Vector3(len, height, thick), rot);
            return go;
        }

        /// <summary>角柱：底 baseY から height、太さ size。上に柱頭（少し太い板）。broken なら途中で折れて上が無い。</summary>
        public GameObject Pillar(Transform parent, string name, Vector3 pos, float baseY, float height, float size, bool broken = false)
        {
            var mb = new MarshMeshFactory.Builder();
            float h = broken ? height * R(0.3f, 0.6f) : height;
            int drums = Mathf.Max(1, Mathf.RoundToInt(h / 0.9f));
            for (int i = 0; i < drums; i++)
            {
                float y0 = baseY + i * h / drums;
                mb.Box(new Vector3(pos.x, y0 + h / drums * 0.5f, pos.z), new Vector3(size, h / drums - 0.03f, size), Quaternion.Euler(0f, R(-2f, 2f), 0f), Vary(Stone, 0.06f));
            }
            mb.Box(new Vector3(pos.x, baseY + 0.15f, pos.z), new Vector3(size + 0.3f, 0.3f, size + 0.3f), Quaternion.identity, StoneDark);
            if (!broken) mb.Box(new Vector3(pos.x, baseY + h - 0.12f, pos.z), new Vector3(size + 0.35f, 0.25f, size + 0.35f), Quaternion.identity, Stone);
            var go = Make(parent, name, mb);
            AddBox(go, new Vector3(pos.x, baseY + h * 0.5f, pos.z), new Vector3(size, h, size), Quaternion.identity);
            return go;
        }

        /// <summary>
        /// 回廊（屋根つきの通路）：a→b（床 floorY・幅 width・天井の高さ height）。外側（a→b の左）は窓のある石の壁、内側は柱の列、
        /// 上は**歩ける屋根**（敷石＋縁の低い胸壁）。gaps の区間（a→b の 0..1）は屋根の内側の半分が崩れて抜けている（下から見上げる・上から飛び降りる。外側の縁は残る）。
        /// 当たり判定：床・外壁・柱・屋根（抜けた所を除く）・屋根の胸壁。innerOpenings の区間は内側の胸壁を開ける（根の坂・角のつなぎ）。
        /// </summary>
        public GameObject Gallery(Transform parent, string name, Vector3 a, Vector3 b, float floorY, float width, float height, Vector2[] innerOpenings, params Vector2[] gaps)
        {
            Vector3 d = b - a; d.y = 0f;
            float len = d.magnitude;
            Vector3 fwd = d / len;
            Vector3 outSide = Vector3.Cross(Vector3.up, fwd); // a→b の左＝外側
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var rot = Quaternion.LookRotation(outSide, Vector3.up);

            // 床の基壇（地面から floorY まで）。
            Vector3 mid = (a + b) * 0.5f;
            Platform(root, "Floor", new Vector3(mid.x, 0f, mid.z), new Vector2(width, len), floorY - 4.5f, floorY, Quaternion.LookRotation(fwd).eulerAngles.y, 0.2f);

            // 外壁（窓つき）。
            Vector3 wa = a + outSide * (width * 0.5f - 0.4f), wb = b + outSide * (width * 0.5f - 0.4f);
            Wall(root, "OuterWall", wa, wb, floorY, height, 0.8f, 0f, Mathf.Max(1, Mathf.RoundToInt(len / 6f)));
            // 内側の柱の列（4m おき）。
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 4f));
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)n) - outSide * (width * 0.5f - 0.6f);
                Pillar(root, "Pillar", p, floorY, height, width * 0.1f); // 幅 8m で 0.8、12m で 1.2
            }
            // 屋根（区間ごとに、抜けた所を飛ばす）。屋根の上は歩ける＝上の層の道。
            var segs = Subtract(new Vector2(0f, 1f), gaps);
            float roofY = floorY + height;
            foreach (var s in segs)
            {
                Vector3 ra = Vector3.Lerp(a, b, s.x), rb = Vector3.Lerp(a, b, s.y);
                Vector3 rm = (ra + rb) * 0.5f;
                float rl = (s.y - s.x) * len;
                var mb = new MarshMeshFactory.Builder();
                var rrot = Quaternion.LookRotation(fwd);
                mb.Box(new Vector3(rm.x, roofY + 0.35f, rm.z), new Vector3(width + 0.4f, 0.7f, rl), rrot, Vary(StoneDark, 0.03f));
                // 軒の段（持ち送りの帯）：屋根の下に張り出す 2 段の帯＝石の屋根の厚み。
                mb.Box(new Vector3(rm.x, roofY - 0.15f, rm.z), new Vector3(width + 1.1f, 0.3f, rl), rrot, Vary(Lichen, 0.1f));
                mb.Box(new Vector3(rm.x, roofY - 0.5f, rm.z), new Vector3(width + 0.6f, 0.4f, rl), rrot, Vary(Stone * 0.85f, 0.06f));
                Paving(mb, new Vector3(rm.x, roofY + 0.7f, rm.z), rrot, new Vector2(width, rl), 0.45f);
                // 屋根の縁の低い胸壁（外側＝+1 と内側＝-1、区間の端は開ける。内側は innerOpenings の所も開ける）。
                var parapets = new List<(Vector3 c, float l)>();
                foreach (int sgn in new[] { -1, 1 })
                    foreach (var piece in Subtract(s, sgn < 0 ? innerOpenings : null))
                    {
                        Vector3 pm = Vector3.Lerp(a, b, (piece.x + piece.y) * 0.5f);
                        parapets.Add((new Vector3(pm.x, roofY + 1.05f, pm.z) + outSide * sgn * (width * 0.5f - 0.15f), (piece.y - piece.x) * len));
                    }
                foreach (var (pc, pl) in parapets) mb.Box(pc, new Vector3(0.35f, 0.7f, pl), rrot, Vary(Stone, 0.05f));
                var roof = Make(root, "Roof", mb);
                AddBox(roof, new Vector3(rm.x, roofY + 0.35f, rm.z), new Vector3(width + 0.4f, 0.7f, rl), rrot);
                foreach (var (pc, pl) in parapets) AddBox(roof, pc, new Vector3(0.35f, 0.7f, pl), rrot);
            }
            // 崩れた所は内側の半分だけ抜ける：外側に幅 0.42 の縁が残る（屋根伝いの道を切らない。穴から下の回廊へ飛び降りられる）。
            if (gaps != null)
                foreach (var g in gaps)
                {
                    float g0 = Mathf.Clamp01(g.x), g1 = Mathf.Clamp01(g.y);
                    if (g1 - g0 < 0.001f) continue;
                    Vector3 ga = Vector3.Lerp(a, b, g0), gb = Vector3.Lerp(a, b, g1);
                    float gl = (g1 - g0) * len, ledge = width * 0.42f;
                    Vector3 gm = (ga + gb) * 0.5f + outSide * (width * 0.5f + 0.2f - ledge * 0.5f);
                    var rrot = Quaternion.LookRotation(fwd);
                    var mb = new MarshMeshFactory.Builder();
                    mb.Box(new Vector3(gm.x, roofY + 0.35f, gm.z), new Vector3(ledge, 0.7f, gl), rrot, Vary(StoneDark, 0.03f));
                    Paving(mb, new Vector3(gm.x, roofY + 0.7f, gm.z), rrot, new Vector2(ledge, gl), 0.5f);
                    // 崩れた縁の石（穴の縁にぎざぎざに残る）。
                    for (float t = 0.5f; t < gl; t += 1.2f)
                        mb.Box(Vector3.Lerp(ga, gb, t / gl) + outSide * (width * 0.5f + 0.2f - ledge - R(0.1f, 0.6f)) + Vector3.up * (roofY + 0.35f),
                               new Vector3(R(0.5f, 1.1f), 0.7f, R(0.6f, 1.1f)), rrot * Quaternion.Euler(0f, R(-20f, 20f), 0f), Vary(StoneDark, 0.06f));
                    var gr = Make(root, "RoofLedge", mb);
                    AddBox(gr, new Vector3(gm.x, roofY + 0.35f, gm.z), new Vector3(ledge, 0.7f, gl), rrot);
                    Vector3 pc = (ga + gb) * 0.5f + outSide * (width * 0.5f - 0.15f) + Vector3.up * (roofY + 1.05f);
                    mb = new MarshMeshFactory.Builder();
                    mb.Box(pc, new Vector3(0.35f, 0.7f, gl), rrot, Vary(Stone, 0.05f));
                    var pr = Make(root, "RoofLedgeParapet", mb);
                    AddBox(pr, pc, new Vector3(0.35f, 0.7f, gl), rrot);
                }
            return root.gameObject;
        }

        /// <summary>
        /// 塔（祠堂）：底 baseY・一辺 baseSize から、tiers 段ずつ細くなる石の塔（段ごとに張り出しの帯）＋頂の蕾形。
        /// 当たり判定は段ごとの箱（外階段・屋根から登った先の頂に乗れる）。topSize で頂の平らな所の広さを返す。
        /// </summary>
        public GameObject Tower(Transform parent, string name, Vector3 center, float baseY, float baseSize, int tiers, float tierHeight, float shrink = 0.78f, bool bud = true)
        {
            var mb = new MarshMeshFactory.Builder();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            float size = baseSize, y = baseY;
            var boxes = new List<(Vector3, Vector3)>();
            for (int t = 0; t < tiers; t++)
            {
                Vector3 c = new Vector3(center.x, y, center.z);
                for (int s = 0; s < 4; s++)
                {
                    var rot = Quaternion.Euler(0f, s * 90f, 0f);
                    MasonryFace(mb, c, rot, new Vector3(0f, 0f, size * 0.5f - 0.4f), Vector3.right, size, tierHeight, 0.8f, 0.4f);
                }
                Paving(mb, c + Vector3.up * tierHeight, Quaternion.identity, new Vector2(size, size), 0.5f);
                // 段の張り出しの帯（軒）。
                mb.Box(c + Vector3.up * (tierHeight - 0.2f), new Vector3(size + 0.6f, 0.4f, size + 0.6f), Quaternion.identity, Vary(StoneDark, 0.03f));
                boxes.Add((c + Vector3.up * tierHeight * 0.5f, new Vector3(size, tierHeight, size)));
                y += tierHeight;
                size *= shrink;
            }
            if (bud)
            {
                // 頂の蕾（ずんぐりした八角の重なり＝アンコールの祠堂の頂のつもり）。
                for (int i = 0; i < 4; i++)
                {
                    float s = size * (0.8f - i * 0.17f);
                    mb.Box(new Vector3(center.x, y + i * 0.9f + 0.45f, center.z), new Vector3(s, 0.9f, s), Quaternion.Euler(0f, 45f * (i % 2), 0f), Vary(Stone, 0.05f));
                }
            }
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mb.Build(name), go.transform);
            go.AddComponent<MeshRenderer>().sharedMaterial = _material;
            go.layer = _layer;
            foreach (var (c, s) in boxes) AddBox(go, c, s, Quaternion.identity);
            return go;
        }

        /// <summary>
        /// 根の坂：from（下）→ to（上）へ大樹の根がのしかかる（太い根 3 本の束）。根の上を歩いて登れる（当たり判定は斜めの板、幅 width）。
        /// アンコールのタ・プロームの「建物を呑み込む根」を、そのまま上の層への道にする。
        /// </summary>
        public GameObject RootRamp(Transform parent, string name, Vector3 from, Vector3 to, float width)
        {
            var mb = new MarshMeshFactory.Builder();
            Vector3 d = to - from;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            Vector3 side = Vector3.Cross(Vector3.up, flat.normalized);
            // 太い根 5 本：うねりながら絡み合う（中央の 2 本が太い）。上の縁を越えて垂れ、先は細くなる。細い根を周りに這わせる。
            for (int k = 0; k < 5; k++)
            {
                float lateral = (k - 2f) / 2f;
                Vector3 off = side * lateral * width * 0.38f;
                float r = (Mathf.Abs(lateral) < 0.6f ? R(0.55f, 0.75f) : R(0.32f, 0.48f));
                // 根の芯は「太さの分だけ歩く面（当たり判定の線）より下」を通す＝根の上面が歩く面とそろう。
                // 以前は芯が線より最大 0.7m 上を通り、太さ 0.6〜0.9m と合わせて見た目の上面が 1m 以上高く、足が根に埋まって見えた（2026-10-21）。
                Vector3 a = from + off + Vector3.down * (r * 1.05f + 0.15f), c = to + off + Vector3.down * (r * 0.75f);
                Vector3 m1 = Vector3.Lerp(a, c, 0.33f) + Vector3.up * R(-0.05f, 0.12f) + side * R(-0.6f, 0.6f);
                Vector3 m2 = Vector3.Lerp(a, c, 0.66f) + Vector3.up * R(-0.05f, 0.12f) + side * R(-0.6f, 0.6f);
                var pts = new Vector3[14];
                for (int i = 0; i < pts.Length; i++)
                {
                    float t = i / (pts.Length - 1f), u = 1f - t;
                    pts[i] = u * u * u * a + 3f * u * u * t * m1 + 3f * u * t * t * m2 + t * t * t * c;
                }
                mb.Tube(pts, t => Mathf.Lerp(r * 1.25f, r * 0.75f, t) * (1f + 0.12f * Mathf.Sin(t * 19f + k)), t => Color.Lerp(BarkMoss, Bark, t + 0.2f * Mathf.Sin(t * 7f + k)), 9);
                mb.Tube(MarshMeshFactory.Bezier(c, c + flat.normalized * 2f + Vector3.up * 0.3f, c + flat.normalized * R(2.8f, 4f) + Vector3.down * R(0.8f, 2.2f), 6),
                        t => Mathf.Lerp(r * 0.75f, 0.06f, t), _ => Bark, 6);
            }
            for (int k = 0; k < 6; k++)
            {
                Vector3 a = from + side * R(-width, width) + flat.normalized * R(-1.5f, 0f) + Vector3.down * 0.2f;
                Vector3 c = Vector3.Lerp(from, to, R(0.4f, 1f)) + side * R(-width * 0.6f, width * 0.6f);
                mb.Tube(MarshMeshFactory.Bezier(a, (a + c) * 0.5f + Vector3.up * R(0f, 0.2f), c + Vector3.down * 0.15f, 8), t => Mathf.Lerp(0.18f, 0.06f, t), _ => BarkMoss, 5);
            }
            var go = Make(parent, name, mb);
            float len = d.magnitude;
            var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(go.transform, false);
            ramp.transform.SetPositionAndRotation((from + to) * 0.5f, rot);
            ramp.layer = _layer;
            var box = ramp.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.25f, 0f); // 上面＝from→to の線（上に出すと根元が 0.45m の段差になり登れなかった）
            box.size = new Vector3(width, 0.5f, len);
            return go;
        }

        /// <summary>広間の開口（扉・屋根の胸壁の切れ目）。Side：0=南(-Z) 1=東(+X) 2=北(+Z) 3=西(-X)（広間のローカル）。Offset＝辺の真ん中からのずれ(m)。</summary>
        public struct Opening
        {
            public int Side;
            public float Offset, Width, Height;
            public Opening(int side, float offset, float width, float height = 0f) { Side = side; Offset = offset; Width = width; Height = height; }
        }

        /// <summary>
        /// 大広間（中で戦える屋内）：床 floorY（＝地形の高さ。雑魚は地形の高さに立つので、床は地形を平らにして作る＝JungleLayout.HallPads）、
        /// 外周 size（x・z）、天井の高さ height。四方の石積みの壁（doors の所に扉口＋上の楣石）、中の柱の列（pillarRows のずれ・pillarSpacing おき）、
        /// 歩ける石の屋根（skylights＝ローカルの矩形の天窓は抜く＝月の光が落ち、屋根から飛び降りて中へ入れる）、屋根の縁の胸壁（roofEntries は開ける）。
        /// 【2026-10-21「もっと室内での戦闘とか見たいから建物を大きくして中を探索したい」】回廊（幅 8m）は通路で、戦う広さが無かった。
        ///   → 拠点がまるごと入る広さ（30〜44m）の広間。床の当たり判定は付けない（地形がそのまま床＝プレイヤーも雑魚も同じ高さに立つ）。
        /// </summary>
        public GameObject Hall(Transform parent, string name, Vector3 center, Vector2 size, float floorY, float height, float yaw,
                               Opening[] doors, Rect[] skylights, Opening[] roofEntries, float[] pillarRows, float pillarSpacing, float wallThick = 1.4f)
        {
            var outdoor = _material;
            if (HallMaterial != null) _material = HallMaterial;
            try { return HallBody(parent, name, center, size, floorY, height, yaw, doors, skylights, roofEntries, pillarRows, pillarSpacing, wallThick); }
            finally { _material = outdoor; }
        }

        GameObject HallBody(Transform parent, string name, Vector3 center, Vector2 size, float floorY, float height, float yaw,
                            Opening[] doors, Rect[] skylights, Opening[] roofEntries, float[] pillarRows, float pillarSpacing, float wallThick)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 c = new Vector3(center.x, floorY, center.z);
            System.Func<float, float, Vector3> L = (x, z) => c + rot * new Vector3(x, 0f, z); // ローカル (x, z) → ワールド（高さは床）
            float hx = size.x * 0.5f, hz = size.y * 0.5f;

            // ---- 四方の壁：辺ごとに、扉口で区切った区間を壁にし、扉口の上に楣石（扉の高さ〜天井）。壁は床の 0.6m 下から（地形のうねりに浮かない）。
            for (int side = 0; side < 4; side++)
            {
                // 辺の両端（ローカル）と、辺に沿う長さ。壁の中心線は外周から厚さの半分だけ内側。
                float inset = wallThick * 0.5f;
                Vector2 a, b;
                switch (side)
                {
                    case 0: a = new Vector2(-hx, -hz + inset); b = new Vector2(hx, -hz + inset); break;
                    case 1: a = new Vector2(hx - inset, -hz); b = new Vector2(hx - inset, hz); break;
                    case 2: a = new Vector2(hx, hz - inset); b = new Vector2(-hx, hz - inset); break;
                    default: a = new Vector2(-hx + inset, hz); b = new Vector2(-hx + inset, -hz); break;
                }
                float len = Vector2.Distance(a, b);
                var cuts = new List<Vector2>();
                if (doors != null)
                    foreach (var d in doors)
                        if (d.Side == side)
                        {
                            // 辺の真ん中からのずれ → 区間（0..1）。辺の向き a→b に対して offset は「東・北が正」になるようそろえる。
                            float sign = (side == 0 || side == 1) ? 1f : -1f;
                            float mid = 0.5f + sign * d.Offset / len;
                            cuts.Add(new Vector2(mid - d.Width * 0.5f / len, mid + d.Width * 0.5f / len));
                        }
                foreach (var s in Subtract(new Vector2(0f, 1f), cuts.ToArray()))
                {
                    Vector2 pa = Vector2.Lerp(a, b, s.x), pb = Vector2.Lerp(a, b, s.y);
                    float segLen = (s.y - s.x) * len;
                    Wall(root, "Wall", L(pa.x, pa.y), L(pb.x, pb.y), floorY - 0.6f, height + 0.6f, wallThick, 0f, segLen > 9f ? Mathf.RoundToInt(segLen / 7f) : 0);
                }
                if (doors != null)
                    foreach (var d in doors)
                        if (d.Side == side)
                        {
                            float sign = (side == 0 || side == 1) ? 1f : -1f;
                            float mid = 0.5f + sign * d.Offset / len;
                            Vector2 pa = Vector2.Lerp(a, b, mid - d.Width * 0.5f / len), pb = Vector2.Lerp(a, b, mid + d.Width * 0.5f / len);
                            Wall(root, "Lintel", L(pa.x, pa.y), L(pb.x, pb.y), floorY + d.Height, height - d.Height, wallThick + 0.3f);
                            // 扉口の両脇の太い柱（入口が遠くから分かるように）。
                            foreach (var pp in new[] { pa, pb })
                                Pillar(root, "DoorPost", L(pp.x, pp.y), floorY - 0.3f, d.Height + 0.6f, wallThick + 0.5f);
                        }
            }

            // ---- 中の柱の列：天井まで届く太い角柱（扉口の正面と天窓の真下は空ける）。
            if (pillarRows != null)
                foreach (float rowZ in pillarRows)
                    for (float x = -hx + pillarSpacing; x < hx - pillarSpacing * 0.5f; x += pillarSpacing)
                    {
                        bool skip = false;
                        if (skylights != null)
                            foreach (var r in skylights) if (r.Contains(new Vector2(x, rowZ))) skip = true;
                        if (!skip) Pillar(root, "HallPillar", L(x, rowZ), floorY - 0.3f, height + 0.3f, Mathf.Max(1.3f, height * 0.11f)); // 天井 15m で 1.65
                    }

            // ---- 屋根：4m 角の升目で敷き、天窓の矩形に入る升を抜く。升目ごとに当たり判定（上を歩ける）。
            float roofBottom = floorY + height, roofT = 0.9f;
            var mb = new MarshMeshFactory.Builder();
            var roofBoxes = new List<(Vector3, Vector3)>();
            int nx = Mathf.Max(1, Mathf.RoundToInt(size.x / 4f)), nz = Mathf.Max(1, Mathf.RoundToInt(size.y / 4f));
            float cx = size.x / nx, cz = size.y / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector2 cell = new Vector2(-hx + (i + 0.5f) * cx, -hz + (j + 0.5f) * cz);
                    bool hole = false;
                    if (skylights != null) foreach (var r in skylights) if (r.Contains(cell)) hole = true;
                    if (hole) continue;
                    Vector3 wc = L(cell.x, cell.y) + Vector3.up * (height + roofT * 0.5f);
                    var cs = new Vector3(cx + 0.02f, roofT, cz + 0.02f);
                    mb.Box(wc, cs, rot, Vary(StoneDark, 0.04f));
                    Paving(mb, wc + Vector3.up * (roofT * 0.5f + 0.1f), rot, new Vector2(cx, cz), 0.5f);
                    // 天井の裏（中から見上げた面）に格子の梁：升の縁に沿う暗い帯。
                    mb.Box(wc + Vector3.down * (roofT * 0.5f + 0.2f) + rot * new Vector3(cx * 0.5f - 0.2f, 0f, 0f), new Vector3(0.4f, 0.4f, cz), rot, Vary(Lichen, 0.1f));
                    mb.Box(wc + Vector3.down * (roofT * 0.5f + 0.2f) + rot * new Vector3(0f, 0f, cz * 0.5f - 0.2f), new Vector3(cx, 0.4f, 0.4f), rot, Vary(Lichen, 0.1f));
                    roofBoxes.Add((wc, cs));
                }
            // 軒の帯（外周に張り出す 2 段）。
            foreach (var (o, w2) in new[] { (0.7f, 0.35f), (0.35f, 0.5f) })
            {
                mb.Box(L(0f, -hz) + Vector3.up * (height - w2), new Vector3(size.x + o * 2f, 0.4f, o * 2f), rot, Vary(Stone * 0.85f, 0.05f));
                mb.Box(L(0f, hz) + Vector3.up * (height - w2), new Vector3(size.x + o * 2f, 0.4f, o * 2f), rot, Vary(Stone * 0.85f, 0.05f));
                mb.Box(L(-hx, 0f) + Vector3.up * (height - w2), new Vector3(o * 2f, 0.4f, size.y), rot, Vary(Stone * 0.85f, 0.05f));
                mb.Box(L(hx, 0f) + Vector3.up * (height - w2), new Vector3(o * 2f, 0.4f, size.y), rot, Vary(Stone * 0.85f, 0.05f));
            }
            // 天窓の縁の崩れた石（穴の周りにぎざぎざ）。
            if (skylights != null)
                foreach (var r in skylights)
                    for (int k = 0; k < 10; k++)
                    {
                        float t = k / 10f;
                        Vector2 e = k % 4 == 0 ? new Vector2(Mathf.Lerp(r.xMin, r.xMax, t), r.yMin) : k % 4 == 1 ? new Vector2(Mathf.Lerp(r.xMin, r.xMax, t), r.yMax)
                                  : k % 4 == 2 ? new Vector2(r.xMin, Mathf.Lerp(r.yMin, r.yMax, t)) : new Vector2(r.xMax, Mathf.Lerp(r.yMin, r.yMax, t));
                        mb.Box(L(e.x, e.y) + Vector3.up * (height + roofT + 0.15f), new Vector3(R(0.5f, 1.2f), R(0.2f, 0.5f), R(0.5f, 1.1f)), rot * Quaternion.Euler(0f, R(0f, 90f), R(-8f, 8f)), Vary(StoneDark, 0.06f));
                    }
            var roof = Make(root, "Roof", mb);
            foreach (var (wc, cs) in roofBoxes) AddBox(roof, wc, cs, rot);

            // ---- 屋根の縁の胸壁（roofEntries の所は開ける＝外の根の坂から上がる口）。
            for (int side = 0; side < 4; side++)
            {
                Vector2 a, b;
                switch (side)
                {
                    case 0: a = new Vector2(-hx, -hz + 0.2f); b = new Vector2(hx, -hz + 0.2f); break;
                    case 1: a = new Vector2(hx - 0.2f, -hz); b = new Vector2(hx - 0.2f, hz); break;
                    case 2: a = new Vector2(hx, hz - 0.2f); b = new Vector2(-hx, hz - 0.2f); break;
                    default: a = new Vector2(-hx + 0.2f, hz); b = new Vector2(-hx + 0.2f, -hz); break;
                }
                float len = Vector2.Distance(a, b);
                var cuts = new List<Vector2>();
                if (roofEntries != null)
                    foreach (var d in roofEntries)
                        if (d.Side == side)
                        {
                            float sign = (side == 0 || side == 1) ? 1f : -1f;
                            float mid = 0.5f + sign * d.Offset / len;
                            cuts.Add(new Vector2(mid - d.Width * 0.5f / len, mid + d.Width * 0.5f / len));
                        }
                foreach (var s in Subtract(new Vector2(0f, 1f), cuts.ToArray()))
                {
                    Vector2 pa = Vector2.Lerp(a, b, s.x), pb = Vector2.Lerp(a, b, s.y);
                    Wall(root, "RoofParapet", L(pa.x, pa.y), L(pb.x, pb.y), roofBottom + roofT, 0.8f, 0.4f, 0.3f);
                }
            }
            return root.gameObject;
        }

        /// <summary>区間 range（0..1）から cuts の区間を除いた残り（短すぎる切れ端は捨てる）。</summary>
        static List<Vector2> Subtract(Vector2 range, Vector2[] cuts)
        {
            var segs = new List<Vector2> { range };
            if (cuts == null) return segs;
            foreach (var g in cuts)
            {
                var next = new List<Vector2>();
                foreach (var s in segs)
                {
                    if (g.y <= s.x || g.x >= s.y) { next.Add(s); continue; }
                    if (g.x > s.x) next.Add(new Vector2(s.x, g.x));
                    if (g.y < s.y) next.Add(new Vector2(g.y, s.y));
                }
                segs = next;
            }
            segs.RemoveAll(v => v.y - v.x < 0.005f);
            return segs;
        }

        // ---------------------------------------------------------------- 石積み・敷石

        /// <summary>
        /// 石積みの面：中心 c＋rot*offset、along（ローカルの軸）の向きに長さ len・高さ h・厚さ thick。段ごとに石の長さ 1.0〜2.0m。
        /// 上の段ほど苔、最下段は暗く。broken＞0 なら上の段ほど石が抜ける（崩れた壁）。windows＞0 なら中ほどの高さに窓を空ける。
        /// </summary>
        void MasonryFace(MarshMeshFactory.Builder mb, Vector3 c, Quaternion rot, Vector3 offset, Vector3 along, float len, float h, float thick, float moss,
                         float broken = 0f, int windows = 0)
        {
            Vector3 alongW = rot * along;
            Quaternion blockRot = Quaternion.LookRotation(Vector3.Cross(alongW, Vector3.up) * -1f, Vector3.up);
            Vector3 origin = c + rot * offset;
            int rows = Mathf.Max(1, Mathf.RoundToInt(h / 0.75f));
            float rowH = h / rows;
            for (int r = 0; r < rows; r++)
            {
                float y = r * rowH;
                float t = r / (float)Mathf.Max(1, rows - 1);
                float x = -len * 0.5f + (r % 2 == 0 ? 0f : R(0.3f, 0.8f));
                // 行の頭の端数の石。
                if (x > -len * 0.5f)
                    Block(mb, origin, alongW, blockRot, -len * 0.5f, x, y, rowH, thick, r, rows, t, moss, broken, windows, len, h);
                while (x < len * 0.5f - 0.01f)
                {
                    float w = Mathf.Min(R(1.0f, 2.0f), len * 0.5f - x);
                    Block(mb, origin, alongW, blockRot, x, x + w, y, rowH, thick, r, rows, t, moss, broken, windows, len, h);
                    x += w;
                }
            }
        }

        void Block(MarshMeshFactory.Builder mb, Vector3 origin, Vector3 alongW, Quaternion blockRot, float x0, float x1, float y, float rowH, float thick,
                   int r, int rows, float t, float moss, float broken, int windows, float len, float h)
        {
            float cx = (x0 + x1) * 0.5f;
            // 崩れ：上の段ほど抜けやすい。
            if (broken > 0f && t > 1f - broken && _rng.NextDouble() < (t - (1f - broken)) / Mathf.Max(0.01f, broken) * 0.9f) return;
            // 窓：中ほどの高さ（0.35〜0.75）で等間隔に 1.2m 幅を抜く。
            if (windows > 0 && y > h * 0.35f && y < h * 0.75f)
            {
                float cell = len / windows;
                float local = (cx + len * 0.5f) % cell - cell * 0.5f;
                if (Mathf.Abs(local) < 0.6f) return;
            }
            Color col = r == 0 ? Vary(StoneDark, 0.06f) : Vary(Stone, 0.13f);
            // 黒い地衣の筋：石ごとに 15%、上の段ほど雨だれで多い。
            if (_rng.NextDouble() < 0.10 + 0.12 * t) col = Color.Lerp(col, Lichen, R(0.5f, 0.85f));
            // 苔：上の縁（雨の溜まる所）と足元（湿った地面から這い上がる）に多い。
            float damp = Mathf.Max(t * t, (1f - t) * (1f - t) * 1.2f);
            if (_rng.NextDouble() < moss * damp * 1.6f) col = Color.Lerp(col, Moss, R(0.45f, 0.9f));
            Vector3 center = origin + alongW * cx + Vector3.up * (y + rowH * 0.5f);
            mb.Box(center, new Vector3(Mathf.Max(0.05f, x1 - x0 - 0.05f), rowH - 0.05f, thick + R(-0.04f, 0.06f)), blockRot, col);
        }

        /// <summary>敷石：上面 top（中心）に size の範囲を 1.6m 角前後の石で敷く（隙間と高さのずれ、苔）。</summary>
        void Paving(MarshMeshFactory.Builder mb, Vector3 top, Quaternion rot, Vector2 size, float moss)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(size.x / 1.6f)), nz = Mathf.Max(1, Mathf.RoundToInt(size.y / 1.6f));
            float sx = size.x / nx, sz = size.y / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    Vector3 local = new Vector3(-size.x * 0.5f + (i + 0.5f) * sx, -0.1f + R(-0.02f, 0.03f), -size.y * 0.5f + (j + 0.5f) * sz);
                    Color col = Vary(Stone * 1.05f, 0.12f);
                    if (_rng.NextDouble() < 0.12) col = Color.Lerp(col, Lichen, R(0.4f, 0.7f));
                    if (_rng.NextDouble() < moss) col = Color.Lerp(col, Moss, R(0.4f, 0.85f));
                    mb.Box(top + rot * local, new Vector3(sx - 0.06f, 0.2f, sz - 0.06f), rot, col);
                }
        }

        // ---------------------------------------------------------------- 道具

        Color Vary(Color c, float amount)
        {
            float k = 1f + R(-amount, amount);
            return new Color(c.r * k * Tint.r, c.g * k * Tint.g, c.b * k * Tint.b, 0f);
        }

        GameObject Make(Transform parent, string name, MarshMeshFactory.Builder mb)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mb.Build(name), go.transform);
            go.AddComponent<MeshRenderer>().sharedMaterial = _material;
            go.layer = _layer;
            return go;
        }

        /// <summary>メッシュをアセットに保存（シーンに埋め込むとシーンのファイルが巨大になる）。要塞では同じ部品のアセットを更新する。</summary>
        Mesh SaveMesh(Mesh mesh, Transform part)
        {
            if (ReuseMeshAssets)
            {
                // 部品の階層と同名の兄弟内での順番から、組み立て直しても同じ保存先を求める。
                string key = "";
                for (var current = part; current != null; current = current.parent)
                {
                    int occurrence = 0;
                    if (current.parent != null)
                        for (int i = 0; i < current.GetSiblingIndex(); i++)
                            if (current.parent.GetChild(i).name == current.name) occurrence++;
                    key = $"{current.name.Length}:{current.name}:{occurrence}/{key}";
                }
                mesh.name = $"{mesh.name}_{Hash128.Compute(key)}";
                string path = $"{MeshFolder}/{mesh.name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(mesh, path);
                    return mesh;
                }

                // 参照先のアセットを差し替えずに、頂点や面などのメッシュデータを更新する。
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }

            // 第 4 章など、従来の組み立てでは通し番号を使う。
            _serial++;
            mesh.name = $"{mesh.name}_{_serial:D4}";
            AssetDatabase.CreateAsset(mesh, $"{MeshFolder}/{mesh.name}.asset");
            return mesh;
        }

        void AddBox(GameObject go, Vector3 worldCenter, Vector3 size, Quaternion rot)
        {
            var c = new GameObject("Collider");
            c.transform.SetParent(go.transform, false);
            c.transform.SetPositionAndRotation(worldCenter, rot);
            c.layer = _layer;
            c.AddComponent<BoxCollider>().size = size;
        }
    }
}

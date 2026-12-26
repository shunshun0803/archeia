using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// フィールドの小物の置き方のミスを自動で洗い出す（2026-10-21「フィールドのオブジェクトの配置で所々ミスってる」→「自動で洗い出して」）。
    /// メニュー <c>Tinker/Field/Audit Props</c>（開いているシーン）。結果は Console と <c>Captures/prop_audit_[シーン名].md</c>。
    ///
    /// 【調べること】景色の親（JungleScenery・FieldProps・HarborScenery・MarshScenery・建物の Overgrowth）の下の、形を持つ物 1 つずつ：
    ///   ①浮いている：物の底が、真下の地面・床（地形と建物の当たり判定）より 0.6m 以上高い。
    ///   ②埋まっている：物の上端が地面より下（見えない）、または高さの 6 割以上が地面の下。
    ///   ③建物にめり込んでいる：物の真ん中のあたり（大きさの 4 割の箱）が、建物（Environment レイヤー）の当たり判定と重なる。
    ///   ④道・大事な物を塞いでいる：当たり判定を持つ物が、道（地形の網の道）の上、または灯火台・宝箱・言伝・扉・機構の 2.5m 以内。
    /// 【調べないこと】葉・発光の傘・蔓（垂れ下がるのが正しい）、草・羊歯（当たり判定が無く、少し浮いても目立たない）は ①② の対象外。
    /// </summary>
    public static class PropAudit
    {
        static readonly string[] Roots = { "JungleScenery", "FieldProps", "HarborScenery", "MarshScenery", "TempleArchitecture/Overgrowth" };

        public enum Issue { Floating, Buried, Embedded, Blocking }

        public struct Finding
        {
            public Issue Kind;
            public GameObject Target;
            public float Amount; // 浮き・埋まり(m)、重なっている物の名前は Note
            public string Note;
        }

        [MenuItem("Tinker/Field/Audit Props")]
        static void AuditMenu()
        {
            var list = Audit();
            Report(list);
        }

        /// <summary>開いているシーンを調べて、見つかった物の一覧を返す。</summary>
        public static List<Finding> Audit()
        {
            Physics.SyncTransforms();
            var results = new List<Finding>();
            int env = LayerMask.NameToLayer("Environment");
            int groundMask = (env >= 0 ? 1 << env : 0) | LayerMask.GetMask("Default");
            int envMask = env >= 0 ? 1 << env : 0;

            // 道と大事な物。
            var paths = PathsForScene(EditorSceneManager.GetActiveScene().name);
            var pois = new List<Vector3>();
            foreach (var b in Object.FindObjectsByType<TinkerTinker.GameFlow.Bonfire>(FindObjectsSortMode.None)) pois.Add(b.transform.position);
            foreach (var c in Object.FindObjectsByType<TinkerTinker.GameFlow.TreasureChest>(FindObjectsSortMode.None)) pois.Add(c.transform.position);
            foreach (var h in Object.FindObjectsByType<TinkerTinker.GameFlow.HintMessage>(FindObjectsSortMode.None)) pois.Add(h.transform.position);
            foreach (var d in Object.FindObjectsByType<TinkerTinker.Travel.ShortcutDoor>(FindObjectsSortMode.None)) pois.Add(d.transform.position);
            foreach (var m in Object.FindObjectsByType<TinkerTinker.Temple.TempleMechanism>(FindObjectsSortMode.None)) pois.Add(m.transform.position);

            var overlaps = new Collider[16];
            // 支えの候補：景色の小物すべての形の箱（積み上げた石・支柱の上の板・台の上のランプは、当たり判定の無い部品の上に乗っている）。
            var all = new List<Bounds>();
            foreach (var rootName in Roots)
            {
                var root = Find(rootName);
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) all.Add(r.bounds);
            }
            float water = WaterLevelForScene(EditorSceneManager.GetActiveScene().name);
            foreach (var rootName in Roots)
            {
                var root = Find(rootName);
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var go = r.gameObject;
                    string n = go.name;
                    // 見た目の段階違い（LOD1・LOD2）は LOD0 と同じ物なので数えない。
                    if (n.Contains("_LOD") && !n.EndsWith("_LOD0")) continue;
                    var b = r.bounds;
                    bool soft = n.Contains("_Leaf") || n.Contains("_Glow") || n.Contains("Vines") || n.Contains("Grass") || n.Contains("Fern")
                                || n.Contains("Reed") || n.Contains("Lily") || n.Contains("Flower") || n.Contains("Petal");
                    var own = go.GetComponentsInChildren<Collider>(true);
                    Transform rootT = go.transform.parent != null && go.transform.parent.name.StartsWith("Jungle_") ? go.transform.parent : go.transform;

                    // 真下の地面（自分の当たり判定は飛ばす）。
                    Vector3 pivot = go.transform.position;
                    float ground = GroundBelow(new Vector3(pivot.x, b.max.y + 0.5f, pivot.z), b.max.y + 200f, groundMask, rootT, out bool found);
                    if (found && !soft)
                    {
                        float gap = b.min.y - ground;
                        float height = Mathf.Max(0.01f, b.size.y);
                        // この桟橋のメッシュは板面から下へ伸びる杭を含む。歩く板の当たり判定が地表に出ていれば、杭の埋まりは正常。
                        var deck = n.StartsWith("Marsh_Boardwalk_") ? go.GetComponent<BoxCollider>() : null;
                        bool exposedDeck = deck != null && deck.bounds.max.y >= ground - 0.05f;
                        // 水の上は浮いていてよい（桟橋・板の道・睡蓮・沈んだ舟）。真下に別の部品があれば支えられている。
                        if (gap > 0.6f && b.min.y > water + 0.4f && !Supported(b, all))
                            results.Add(new Finding { Kind = Issue.Floating, Target = go, Amount = gap });
                        else if (b.max.y < ground - 0.05f) results.Add(new Finding { Kind = Issue.Buried, Target = go, Amount = ground - b.max.y, Note = "全部が地面の下" });
                        else if (height > 1f && ground - b.min.y > height * 0.6f && !exposedDeck) results.Add(new Finding { Kind = Issue.Buried, Target = go, Amount = ground - b.min.y, Note = "6 割以上が地面の下" });
                    }

                    // 建物にめり込む：真ん中の 4 割の箱（地面から 0.3m 上より上）が建物の当たり判定と重なる。
                    if (!soft && envMask != 0)
                    {
                        Vector3 half = new Vector3(b.extents.x * 0.4f, b.extents.y * 0.4f, b.extents.z * 0.4f);
                        Vector3 center = b.center;
                        if (center.y - half.y < ground + 0.3f) center.y = ground + 0.3f + half.y;
                        int hits = Physics.OverlapBoxNonAlloc(center, half, overlaps, Quaternion.identity, envMask, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < hits; i++)
                        {
                            var c = overlaps[i];
                            if (c.transform.IsChildOf(rootT) || IsProp(c.transform)) continue;
                            results.Add(new Finding { Kind = Issue.Embedded, Target = go, Note = PathOf(c.transform) });
                            break;
                        }
                    }

                    // 道・大事な物を塞ぐ：当たり判定を持つ物だけ（葉は枝先が広がるだけで塞がない＝幹（_Wood）の側で調べる）。
                    if (soft) continue;
                    bool solid = false;
                    foreach (var c in own) if (c != null && !c.isTrigger) solid = true;
                    if (!solid && rootT != go.transform) foreach (var c in rootT.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) solid = true;
                    if (solid)
                    {
                        Vector2 p2 = new Vector2(pivot.x, pivot.z);
                        float reach = Mathf.Min(b.extents.x, b.extents.z) * 0.5f;
                        foreach (var path in paths)
                        {
                            float d = DistanceToPath(p2, path.Points);
                            if (d < path.HalfWidth * 0.8f + reach) { results.Add(new Finding { Kind = Issue.Blocking, Target = go, Amount = d, Note = "道「" + path.Name + "」の上" }); goto next; }
                        }
                        foreach (var poi in pois)
                            if (new Vector2(poi.x - pivot.x, poi.z - pivot.z).magnitude < 2.5f + reach && Mathf.Abs(poi.y - pivot.y) < 4f)
                            { results.Add(new Finding { Kind = Issue.Blocking, Target = go, Amount = 0f, Note = "灯火台・宝箱・言伝・扉・機構の近く" }); break; }
                    }
                    next:;
                }
            }
            return results;
        }

        /// <summary>
        /// 置いた小物（renderer）が建物（Environment レイヤー、景色の小物は除く）にめり込んでいるか。点検の③と同じ判定。
        /// 景色を置く処理が置いた直後に呼び、めり込んでいたら置かない（建物を作り直して寸法が変わっても崩れないように）。
        /// </summary>
        public static bool OverlapsBuilding(Renderer r, Transform self)
        {
            int env = LayerMask.NameToLayer("Environment");
            if (env < 0 || r == null) return false;
            var b = r.bounds;
            Vector3 half = new Vector3(b.extents.x * 0.4f, b.extents.y * 0.4f, b.extents.z * 0.4f);
            Vector3 center = b.center;
            if (center.y - half.y < b.min.y + 0.3f) center.y = b.min.y + 0.3f + half.y;
            var hits = Physics.OverlapBox(center, half, Quaternion.identity, 1 << env, QueryTriggerInteraction.Ignore);
            foreach (var c in hits)
                if (!c.transform.IsChildOf(self) && !IsProp(c.transform)) return true;
            return false;
        }

        static void Report(List<Finding> list)
        {
            string scene = EditorSceneManager.GetActiveScene().name;
            var sb = new StringBuilder();
            sb.AppendLine($"# 小物の置き方の点検：{scene}");
            sb.AppendLine();
            var counts = new Dictionary<Issue, int>();
            foreach (var f in list) counts[f.Kind] = (counts.TryGetValue(f.Kind, out int c) ? c : 0) + 1;
            foreach (Issue k in System.Enum.GetValues(typeof(Issue)))
                sb.AppendLine($"- {Label(k)}：{(counts.TryGetValue(k, out int c) ? c : 0)} 個");
            sb.AppendLine();
            foreach (Issue k in System.Enum.GetValues(typeof(Issue)))
            {
                sb.AppendLine($"## {Label(k)}");
                foreach (var f in list)
                {
                    if (f.Kind != k || f.Target == null) continue;
                    var p = f.Target.transform.position;
                    sb.AppendLine($"- {PathOf(f.Target.transform)} @ ({p.x:F1}, {p.y:F1}, {p.z:F1}) {(f.Amount != 0f ? f.Amount.ToString("F2") + "m " : "")}{f.Note}");
                }
                sb.AppendLine();
            }
            System.IO.Directory.CreateDirectory("Captures");
            string path = $"Captures/prop_audit_{scene}.md";
            System.IO.File.WriteAllText(path, sb.ToString());
            Debug.Log($"[PropAudit] {scene}：浮き {Get(counts, Issue.Floating)}・埋まり {Get(counts, Issue.Buried)}・めり込み {Get(counts, Issue.Embedded)}・塞ぎ {Get(counts, Issue.Blocking)}（{path}）");
        }

        /// <summary>
        /// 支えられているか：形の箱が足元と横に重なり、高さが足元（の 0.6m 下〜0.3m 上）をまたぐ別の部品があれば支えられている
        /// （積み石・柱に渡した梁・柱の側面の光の帯・台の上のランプ・橋脚に載った橋桁）。
        /// </summary>
        static bool Supported(Bounds b, List<Bounds> all)
        {
            foreach (var o in all)
            {
                if (o.center == b.center && o.size == b.size) continue;
                if (o.min.y > b.min.y + 0.3f || o.max.y < b.min.y - 0.6f) continue;
                // 光の溝はちらつきを防ぐため石の表面から少し離してある。数 cm の隙間も側面の支えとして扱う。
                const float contactMargin = 0.05f;
                if (o.max.x + contactMargin < b.min.x || o.min.x - contactMargin > b.max.x
                    || o.max.z + contactMargin < b.min.z || o.min.z - contactMargin > b.max.z) continue;
                return true;
            }
            return false;
        }

        /// <summary>水面の高さ（満潮・沼・濠＝0）。水の無い章はとても低く。</summary>
        static float WaterLevelForScene(string scene) => scene == "Dev" ? -1000f : 0f;

        static int Get(Dictionary<Issue, int> d, Issue k) => d.TryGetValue(k, out int v) ? v : 0;

        static string Label(Issue k) => k switch
        {
            Issue.Floating => "浮いている",
            Issue.Buried => "埋まっている",
            Issue.Embedded => "建物にめり込んでいる",
            _ => "道・大事な物を塞いでいる",
        };

        /// <summary>真下の一番上の地面・床（自分の当たり判定と小物の当たり判定は飛ばす）。</summary>
        static float GroundBelow(Vector3 from, float distance, int mask, Transform self, out bool found)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, distance, mask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(self) || IsProp(h.collider.transform)) continue;
                found = true;
                return h.point.y;
            }
            var t = Terrain.activeTerrain;
            found = t != null;
            return t != null ? t.SampleHeight(from) + t.GetPosition().y : 0f;
        }

        /// <summary>景色の小物の当たり判定か（建物ではない）。</summary>
        static bool IsProp(Transform t)
        {
            foreach (var r in Roots)
            {
                var root = Find(r);
                if (root != null && t.IsChildOf(root)) return true;
            }
            return false;
        }

        static readonly Dictionary<string, Transform> _rootCache = new();
        static Transform Find(string path)
        {
            if (_rootCache.TryGetValue(path, out var t) && t != null) return t;
            string[] parts = path.Split('/');
            var go = GameObject.Find(parts[0]);
            t = go != null ? go.transform : null;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            _rootCache[path] = t;
            return t;
        }

        static string PathOf(Transform t)
        {
            string s = t.name;
            for (var p = t.parent; p != null && s.Length < 80; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        static float DistanceToPath(Vector2 p, Vector3[] pts)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                Vector2 a = new Vector2(pts[i].x, pts[i].z), b = new Vector2(pts[i + 1].x, pts[i + 1].z);
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        static TerrainNetwork.Path[] PathsForScene(string scene) => scene switch
        {
            "Chapter4_Jungle" => Jungle.JungleLayout.Paths,
            "Chapter3_Marsh" => Marsh.MarshLayout.Paths,
            "Chapter2_Harbor" => Harbor.HarborLayout.Paths,
            "Dev" => ExplorationLayout.Paths,
            _ => new TerrainNetwork.Path[0],
        };
    }
}

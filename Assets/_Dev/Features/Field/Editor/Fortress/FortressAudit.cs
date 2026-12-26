using System.Collections.Generic;
using System.Text;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章の「置き場所の間違い」を自動で洗い出す（試遊の指摘：言伝が海の中・急に階段・海側に登れない階段）。
    /// メニュー <c>Tinker/Chapter5/Audit Fortress Placement</c>。結果は Console と <c>Captures/ch5_map/audit.md</c>。
    ///
    /// 【調べること】
    ///  ①置き物（言伝・宝箱・灯火台・避雷針の塔・電線の足場）：足元の地面が水面（0m）より上か／真下 1.5m 以内に歩ける面があるか。
    ///  ②階段（名前に Stairs を含み、Ramp の当たり判定を持つ物）：下端の手前・上端の先に「歩ける面」が段差 0.3m 以内でつながっているか。
    ///     下端が水の中・段差が大きい＝「海側で登れない／急に始まる階段」、上端の先に床が無い＝「どこにも続かない階段」。
    /// 【前提】CharacterController の stepOffset 0.3m。階段の当たり判定は斜めの板なので、端点の前後 0.7m を調べる。
    /// </summary>
    public static class FortressAudit
    {
        const float WaterY = FortressLayout.WaterLevel;
        const float StepTol = 0.35f;

        public struct Finding { public string Kind; public string Name; public Vector3 Pos; public string Note; }

        [MenuItem("Tinker/Chapter5/Audit Fortress Placement")]
        static void Menu()
        {
            var list = Audit();
            Report(list);
        }

        public static List<Finding> Audit()
        {
            Physics.SyncTransforms();
            var res = new List<Finding>();
            // ---- ①置き物
            foreach (var h in Object.FindObjectsByType<HintMessage>(FindObjectsSortMode.None)) CheckPoint(res, "言伝", h.gameObject, h.transform.position);
            foreach (var c in Object.FindObjectsByType<TreasureChest>(FindObjectsSortMode.None)) CheckPoint(res, "宝箱", c.gameObject, c.transform.position);
            foreach (var b in Object.FindObjectsByType<Bonfire>(FindObjectsSortMode.None)) CheckPoint(res, "灯火台", b.gameObject, b.transform.position);
            foreach (var r in Object.FindObjectsByType<TinkerTinker.Fortress.FortressRodTower>(FindObjectsSortMode.None)) CheckPoint(res, "避雷針", r.gameObject, r.transform.position);
            foreach (var cb in Object.FindObjectsByType<TinkerTinker.Fortress.FortressCable>(FindObjectsSortMode.None)) CheckPoint(res, "電線の足場", cb.gameObject, cb.StandPosition - Vector3.up * 0.1f, true, true);

            // ---- ②階段
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.Contains("Stairs")) continue;
                var ramp = t.Find("Ramp");
                if (ramp == null) continue;
                var box = ramp.GetComponent<BoxCollider>();
                if (box == null) continue;
                CheckStairs(res, t.gameObject, ramp, box);
            }
            return res;
        }

        static void CheckPoint(List<Finding> res, string kind, GameObject go, Vector3 p, bool allowAir = false, bool includeSelf = false)
        {
            if (!Ground(p + Vector3.up * 1.2f, 6f, includeSelf ? null : go.transform, out float gy))
            { res.Add(new Finding { Kind = kind + "：足場なし", Name = go.name, Pos = p, Note = "真下に歩ける面が無い" }); return; }
            if (gy < WaterY + 0.15f)
                res.Add(new Finding { Kind = kind + "：水中", Name = go.name, Pos = p, Note = "足元の高さ " + gy.ToString("F2") + "m（水面 " + WaterY + "m）" });
            else if (!allowAir && p.y - gy > 1.5f)
                res.Add(new Finding { Kind = kind + "：浮き", Name = go.name, Pos = p, Note = "地面より " + (p.y - gy).ToString("F2") + "m 高い" });
        }

        static void CheckStairs(List<Finding> res, GameObject go, Transform ramp, BoxCollider box)
        {
            float len = box.size.z;
            // 斜めの板の中心から前後へ len/2：下端・上端（面の上側）。
            Vector3 dirAlong = ramp.rotation * Vector3.forward;
            Vector3 center = ramp.TransformPoint(box.center + new Vector3(0f, box.size.y * 0.5f, 0f));
            Vector3 bottom = center - dirAlong * (len * 0.5f);
            Vector3 top = center + dirAlong * (len * 0.5f);
            if (top.y < bottom.y) { var tmp = top; top = bottom; bottom = tmp; dirAlong = -dirAlong; }
            Vector3 flat = new Vector3(dirAlong.x, 0f, dirAlong.z).normalized;
            // 下端：手前 0.8m の地面が下端の高さと段差 0.3m 以内か。
            Vector3 beforeBottom = bottom - flat * 0.8f;
            Vector3 left = Vector3.Cross(Vector3.up, flat);
            bool lateralOk = go.name.StartsWith("Lighthouse"); // 横へ踏み出して次の面へ乗る設計は灯台の外階段だけ
            // 前だけでなく横 1.6m も調べる（灯台の外階段のように、端から横へ踏み出して次の面へ乗る階段がある）。
            bool okB = false, okT = false;
            foreach (var pt in lateralOk ? new[] { beforeBottom, bottom + flat * 0.6f + left * 1.6f, bottom + flat * 0.6f - left * 1.6f } : new[] { beforeBottom })
                if (Ground(pt + Vector3.up * 1.2f, 6f, go.transform, out float gg) && gg > WaterY + 0.15f && Mathf.Abs(gg - bottom.y) <= StepTol) { okB = true; break; }
            foreach (var pt in lateralOk ? new[] { top + flat * 0.8f, top - flat * 0.6f + left * 1.6f, top - flat * 0.6f - left * 1.6f } : new[] { top + flat * 0.8f })
                if (Ground(pt + Vector3.up * 1.2f, 6f, go.transform, out float gg) && gg > WaterY + 0.15f && Mathf.Abs(gg - top.y) <= StepTol) { okT = true; break; }
            // 到達できるか：下端の手前が地形の上なのに、歩ける島・道の網の外（崖の斜面・海側）なら、そこから登れない。
            if (okB && OnTerrain(beforeBottom + Vector3.up * 1.2f, go.transform) && !FortressLayout.Network.IsWalkable(beforeBottom, -0.5f)
                && !OnTerrain(bottom - flat * 0.2f + left * 1.6f + Vector3.up * 1.2f, go.transform))
                res.Add(new Finding { Kind = "階段：下端が歩ける網の外", Name = Path(go.transform), Pos = bottom, Note = "下端の手前は網の外の地形（到達できない可能性）" });
            if (!Ground(beforeBottom + Vector3.up * 1.2f, 6f, go.transform, out float gb))
                res.Add(new Finding { Kind = "階段：下端が宙", Name = Path(go.transform), Pos = bottom, Note = "手前に地面が無い（海へ落ちる）" });
            else if (gb < WaterY + 0.15f && !okB)
                res.Add(new Finding { Kind = "階段：下端が水中", Name = Path(go.transform), Pos = bottom, Note = "下端の手前の地面 " + gb.ToString("F2") + "m" });
            else if (!okB)
                res.Add(new Finding { Kind = "階段：下端の段差", Name = Path(go.transform), Pos = bottom, Note = "下端 " + bottom.y.ToString("F2") + " と手前の地面 " + gb.ToString("F2") + " の差 " + (gb - bottom.y).ToString("F2") });
            // 上端：先 0.8m の地面が上端の高さと 0.3m 以内か。
            Vector3 afterTop = top + flat * 0.8f;
            if (!Ground(afterTop + Vector3.up * 1.2f, 6f, go.transform, out float gt))
                res.Add(new Finding { Kind = "階段：上端が宙", Name = Path(go.transform), Pos = top, Note = "先に床が無い（どこにも続かない）" });
            else if (gt < WaterY + 0.15f && !okT)
                res.Add(new Finding { Kind = "階段：上端が水中", Name = Path(go.transform), Pos = top, Note = "上端の先の地面 " + gt.ToString("F2") + "m" });
            else if (!okT)
                res.Add(new Finding { Kind = "階段：上端の段差", Name = Path(go.transform), Pos = top, Note = "上端 " + top.y.ToString("F2") + " と先の地面 " + gt.ToString("F2") + " の差 " + (gt - top.y).ToString("F2") });
        }

        static bool OnTerrain(Vector3 from, Transform self)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (self != null && h.collider.transform.IsChildOf(self)) continue;
                return h.collider is TerrainCollider;
            }
            return false;
        }

        /// <summary>from から真下へ、自分の当たり判定以外の一番上の面（地形を含む）。</summary>
        static bool Ground(Vector3 from, float dist, Transform self, out float y)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, dist, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (self != null && h.collider.transform.IsChildOf(self)) continue;
                y = h.point.y;
                return true;
            }
            y = 0f;
            return false;
        }

        static string Path(Transform t)
        {
            string s = t.name;
            if (t.parent != null) s = t.parent.name + "/" + s;
            return s;
        }

        static void Report(List<Finding> list)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# 第 5 章の置き場所の点検");
            sb.AppendLine();
            sb.AppendLine("合計 " + list.Count + " 件");
            var groups = new SortedDictionary<string, List<Finding>>();
            foreach (var f in list) { if (!groups.TryGetValue(f.Kind, out var l)) groups[f.Kind] = l = new List<Finding>(); l.Add(f); }
            foreach (var kv in groups)
            {
                sb.AppendLine();
                sb.AppendLine("## " + kv.Key + "（" + kv.Value.Count + "）");
                foreach (var f in kv.Value)
                    sb.AppendLine("- " + f.Name + " @ (" + f.Pos.x.ToString("F1") + ", " + f.Pos.y.ToString("F1") + ", " + f.Pos.z.ToString("F1") + ") " + f.Note);
            }
            System.IO.Directory.CreateDirectory("Captures/ch5_map");
            System.IO.File.WriteAllText("Captures/ch5_map/audit.md", sb.ToString());
            Debug.Log("[FortressAudit] " + list.Count + " 件（Captures/ch5_map/audit.md）\n" + sb);
        }
    }
}

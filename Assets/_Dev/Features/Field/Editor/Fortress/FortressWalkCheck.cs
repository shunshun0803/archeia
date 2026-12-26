using System.Collections.Generic;
using System.Text;
using TinkerTinker.Fortress;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章の全部の道を、プレイヤーと同じ寸法の CharacterController（半径 0.3・段差 0.3・坂 45°）で実際に歩かせて確かめる（編集モードで可）。
    /// メニュー <c>Tinker/Chapter5/Walk Fortress Paths</c>。結果は Console と <c>Captures/ch5_map/walk.md</c>。
    /// 経路ごとに「着いた通過点の数・引っかかった回数・海へ落ちた回数・最後の高さ」を出す。
    /// 経路：主ルート（桟橋→祭壇の甲板）・砲台・船渠＋東の岩棚・灯台の外階段（頂まで）・宝物庫・暗渠・西/東の城壁の歩廊・祭壇・全部の電線の足場の階段。
    /// </summary>
    public static class FortressWalkCheck
    {
        struct Route { public string Name; public List<Vector3> Points; }

        [MenuItem("Tinker/Chapter5/Walk Fortress Paths")]
        static void Menu()
        {
            var sb = new StringBuilder("# 第 5 章の経路の歩行確認（CharacterController 半径 0.3・段差 0.3・坂 45°）\n\n");
            int failed = 0;
            var gatesOff = DisableGates();
            foreach (var r in Routes())
            {
                string line = Walk(r, out bool ok);
                if (!ok) failed++;
                sb.AppendLine("- " + line);
            }
            sb.AppendLine();
            foreach (var c in gatesOff) if (c != null) c.enabled = true;
            Physics.SyncTransforms();
            sb.AppendLine("失敗した経路：" + failed + "（雷で開く仕掛けの当たり判定は切って歩いた）");
            System.IO.Directory.CreateDirectory("Captures/ch5_map");
            System.IO.File.WriteAllText("Captures/ch5_map/walk.md", sb.ToString());
            Debug.Log("[FortressWalk] 失敗 " + failed + "\n" + sb);
        }

        /// <summary>雷を呼ぶと開く仕掛け（桟橋の門・暗渠の格子・内郭の南門・隠し壁・封印）の当たり判定は、歩行確認の間だけ切る。</summary>
        static List<Collider> DisableGates()
        {
            var off = new List<Collider>();
            var root = GameObject.Find("FortressMechanisms");
            if (root == null) return off;
            foreach (var g in new[] { "PierGate", "KeepGate", "HiddenRoom", "Vault" })
            {
                var t = root.transform.Find(g);
                if (t == null) continue;
                foreach (var c in t.GetComponentsInChildren<Collider>(false))
                    if (c.enabled && !c.isTrigger) { c.enabled = false; off.Add(c); }
            }
            Physics.SyncTransforms();
            return off;
        }

        static Vector3 V(float x, float z) => new Vector3(x, 0f, z);

        static List<Route> Routes()
        {
            var list = new List<Route>();
            void Add(string name, params Vector3[] pts) => list.Add(new Route { Name = name, Points = new List<Vector3>(pts) });
            // 背骨の鎖（FortressDressing.Chains）をつなげて歩く＝背骨の線（敷石と灯籠の線）が必ず歩けることの確認。
            Vector3[] Ch(params string[] names)
            {
                var pts = new List<Vector3>();
                foreach (var n in names)
                    foreach (var ch in FortressDressing.Chains)
                        if (ch.name == n) foreach (var p in ch.pts) pts.Add(V(p.x, p.y));
                return pts.ToArray();
            }
            Vector3[] Cat(params Vector3[][] parts)
            {
                var all = new List<Vector3>();
                foreach (var a in parts) all.AddRange(a);
                return all.ToArray();
            }
            Add("主ルート：桟橋→外海壁→中庭→大坂→内郭→長い堤道→祭壇の甲板",
                Cat(Ch("桟橋", "外海壁", "中庭", "大坂", "内郭の北へ", "長い堤道", "祭壇の門前"), new[] { V(0, 172), V(0, 182) }));
            Add("西の砲台（中庭の門→堤道→砲台の中→暗渠の階段の上）",
                Cat(new[] { V(0, -118) }, Ch("砲台への門", "砲台への堤道", "砲台の中")));
            Add("東の船渠→東の岩棚", Cat(new[] { V(0, -118) }, Ch("船渠への門", "船渠への堤道", "船渠の中"), new[] { V(130, -52), V(144, -43), V(150, -40) }));
            Add("灯台への堤道", Cat(Ch("大坂"), Ch("灯台への門", "灯台への堤道"), new[] { V(95, 3), V(107, 3) }));
            Add("宝物庫", Cat(Ch("大坂"), new[] { V(-4.5f, -8), V(-4.5f, 3), V(-15, 5), V(-15, 26) }, Ch("宝物庫への道", "宝物庫の入口"), new[] { V(-52, 40) }));
            Add("暗渠（階段→桟橋）", V(-90, -70), V(-90, -81), V(-84, -118), V(-62, -152), V(-38, -170), V(-20, -179), V(-12, -180), V(0, -180));
            Add("西の城壁の歩廊（中庭→砲台）", V(0, -85), V(-22, -96), V(-45, -80), V(-68, -63), V(-80, -52));
            Add("東の城壁の歩廊（中庭→船渠）", V(0, -85), V(24, -96), V(50, -88), V(76, -80), V(88, -70));

            // 灯台の外階段：段ごとに 脚の下→上→上面へ踏み出す。
            var c = FortressLayout.LighthouseCenter;
            var lh = new List<Vector3> { V(87, 12), V(95, 3), V(107, 3) };
            for (int t = 0; t < 3; t++)
            {
                float s = 12f * Mathf.Pow(0.7f, t), ang = t * 90f * Mathf.Deg2Rad;
                var n = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var tau = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                const float run = 7.5f;
                var foot = c + n * (s * 0.5f + 1f) + tau * (s * 0.5f - run);
                lh.Add(foot - tau * 1.5f);
                lh.Add(foot + tau * (run - 0.3f));
                lh.Add(foot + tau * (run - 0.3f) - n * 1.8f);
            }
            lh.Add(V(100, 12));
            Add("灯台の外階段（頂まで）", lh.ToArray());

            Add("祭壇", V(0, 157), V(0, 172), V(0, 182), V(-8, 184));

            // 全部の電線の足場の階段：下端の手前から階段→足場の上まで。
            foreach (var cb in Object.FindObjectsByType<FortressCable>(FindObjectsSortMode.None))
            {
                foreach (var st in new[] { "Start", "End" })
                {
                    var g = cb.transform.Find(st);
                    if (g == null) continue;
                    var stairs = g.Find("Stairs");
                    if (stairs == null) continue;
                    var ramp = stairs.Find("Ramp");
                    var box = ramp != null ? ramp.GetComponent<BoxCollider>() : null;
                    if (box == null) continue;
                    Vector3 along = ramp.rotation * Vector3.forward;
                    Vector3 mid = ramp.TransformPoint(box.center);
                    Vector3 bot = mid - along * (box.size.z * 0.5f), top = mid + along * (box.size.z * 0.5f);
                    if (top.y < bot.y) { var tmp = top; top = bot; bot = tmp; along = -along; }
                    Vector3 flat = new Vector3(along.x, 0f, along.z).normalized;
                    var standT = g.Find("Stand");
                    var pts = new List<Vector3> { bot - flat * 2f, bot, top };
                    if (standT != null) pts.Add(standT.position);
                    Add("電線 " + cb.Id + " の " + st + " 足場の階段", pts.ToArray());
                }
            }
            return list;
        }

        static string Walk(Route r, out bool ok)
        {
            var go = new GameObject("WalkCheck");
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.stepOffset = 0.3f; cc.slopeLimit = 45f; cc.skinWidth = 0.04f; cc.center = new Vector3(0f, 0.9f, 0f);
            int reached = 0, stuck = 0, falls = 0;
            // 開始：最初の点の真上から、真下の面へ。
            Vector3 p0 = r.Points[0];
            float y0 = TopAt(p0, p0.y + 40f);
            go.transform.position = new Vector3(p0.x, float.IsNaN(y0) ? 0f : y0 + 0.1f, p0.z);
            Physics.SyncTransforms();
            string failAt = "";
            for (int w = 1; w < r.Points.Count; w++)
            {
                Vector3 target = r.Points[w];
                int stall = 0;
                float lastD = float.MaxValue;
                bool got = false;
                for (int step = 0; step < 900; step++)
                {
                    Vector3 pos = go.transform.position;
                    Vector3 d = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
                    float dist = d.magnitude;
                    if (dist < 0.8f) { got = true; break; }
                    Vector3 move = d.normalized * Mathf.Min(0.2f, dist);
                    cc.Move(move + Vector3.down * 0.25f);
                    Physics.SyncTransforms();
                    if (go.transform.position.y < FortressLayout.WaterLevel - 1.2f) { falls++; failAt = "落下 (" + go.transform.position.x.ToString("F0") + "," + go.transform.position.z.ToString("F0") + ")"; break; }
                    float nd = new Vector2(target.x - go.transform.position.x, target.z - go.transform.position.z).magnitude;
                    if (nd > lastD - 0.03f) { stall++; stuck++; } else stall = 0;
                    lastD = Mathf.Min(lastD, nd);
                    if (stall > 25) { failAt = "引っかかり (" + go.transform.position.x.ToString("F1") + "," + go.transform.position.y.ToString("F1") + "," + go.transform.position.z.ToString("F1") + ") 通過点 " + w; break; }
                }
                if (!got) break;
                reached++;
            }
            ok = reached == r.Points.Count - 1;
            Vector3 fp = go.transform.position;
            Object.DestroyImmediate(go);
            return (ok ? "OK　" : "失敗　") + r.Name + "：通過点 " + reached + "/" + (r.Points.Count - 1) + "・引っかかり " + stuck + "・落下 " + falls + "・最後の高さ " + fp.y.ToString("F1") + "m" + (failAt != "" ? "・" + failAt : "");
        }

        static float TopAt(Vector3 p, float fromY)
        {
            return Physics.Raycast(new Vector3(p.x, fromY, p.z), Vector3.down, out var h, 200f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : float.NaN;
        }
    }
}

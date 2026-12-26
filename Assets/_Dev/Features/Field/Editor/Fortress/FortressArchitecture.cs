using System.Collections.Generic;
using TinkerTinker.Field.Editor.Jungle;
using TinkerTinker.Fortress;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章の要塞の建物（TempleKit を流用して組む）。シーンの <c>FortressArchitecture</c> を作り直す。
    ///
    /// 【方針】第 4 章と同じく、高さは地形でなく建物で作る（立体的な探索）。違いは石の色（雨に濡れた灰青）と、
    ///   「城壁の歩廊（速いが落雷にさらされる）」と「暗渠（暗い安全な遠回り）」の二層、そして避雷針の塔と電線。
    /// 【TempleKit の流用】石積み・階段・柱・塔・回廊の部品をそのまま使う。保存先のメッシュは第 4 章と別のフォルダ（MeshFolder）、
    ///   色は Tint で灰青へ寄せ、要塞では部品ごとに同じメッシュアセットを更新する。
    /// 【当たり判定】すべて部品が付ける（Environment レイヤー）。壁・柱は越えられず、階段・歩廊は歩ける。
    /// </summary>
    internal static class FortressArchitecture
    {
        const string RootName = "FortressArchitecture";
        const string MeshFolder = "Assets/_Dev/Environment/Chapter5/Fortress";
        const string MatDir = "Assets/_Dev/ShaderLab/Materials/";
        const string StoneMatPath = MatDir + "MarshProp.mat";

        static Terrain _terrain;
        static Material _iron, _glowRed;

        /// <summary>塔の頂（先端）の位置の記録（FortressBuilder が電線の確認に使う）。</summary>
        internal static readonly Dictionary<string, Vector3> RodTops = new Dictionary<string, Vector3>();

        static float G(float x, float z) => _terrain != null ? _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.GetPosition().y : 0f;

        // ================================================================ 入口

        public static void Build(Terrain terrain, int envLayer)
        {
            _terrain = terrain;
            RodTops.Clear();
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Environment/Chapter5")) AssetDatabase.CreateFolder("Assets/_Dev/Environment", "Chapter5");
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter5", "Fortress");

            var stone = AssetDatabase.LoadAssetAtPath<Material>(StoneMatPath);
            _iron = IronMaterial();
            _glowRed = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "AncientGlowRed.mat");
            // 雨に濡れた灰青の石へ（TempleKit の石は緑寄りの砂岩）。
            var kit = new TempleKit(stone, envLayer < 0 ? 0 : envLayer, 5510) { MeshFolder = MeshFolder, ReuseMeshAssets = true, Tint = new Color(0.82f, 0.95f, 1.18f) };
            var root = new GameObject(RootName).transform;

            BuildPier(kit, Group(root, "Pier"));
            BuildSeawall(kit, Group(root, "Seawall"));
            BuildCourtyard(kit, Group(root, "Courtyard"));
            BuildRamparts(kit, Group(root, "Ramparts"));
            BuildBattery(kit, Group(root, "WestBattery"));
            BuildDock(kit, Group(root, "EastDock"));
            BuildKeep(kit, Group(root, "Keep"));
            BuildLighthouse(kit, Group(root, "Lighthouse"));
            BuildAltar(kit, Group(root, "StormAltar"));
            BuildSideIslets(kit, Group(root, "SideIslets"));
            BuildCulvert(kit, Group(root, "Culvert"));
            BuildRodTowers(kit, Group(root, "RodTowers"));
            BuildCables(Group(root, "Cables"));
            BuildHooks(Group(root, "Hooks"));

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = envLayer < 0 ? 0 : envLayer;
            Physics.SyncTransforms();
            Debug.Log($"[FortressArchitecture] 要塞の建物を組みました（当たり判定 {root.GetComponentsInChildren<Collider>().Length}・描画部品 {root.GetComponentsInChildren<Renderer>().Length}）。");
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        static Material IronMaterial()
        {
            const string path = MatDir + "FortressIron.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FortressIron" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.10f, 0.11f, 0.13f));
            m.SetFloat("_Metallic", 0.85f);
            m.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float YawOf(Vector3 dir) => Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)).eulerAngles.y;

        // ================================================================ 桟橋・外海壁

        /// <summary>桟橋：南の海に向かって開いた石の船着き場。堤道の入口に 2 基の門柱の塔。</summary>
        static void BuildPier(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.PierCenter;
            // 船着き場の縁の石積み（海側＝南を開けて船が着く）。
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-100f, 100f, i / 6f) * Mathf.Deg2Rad; // 北側の半円
                Vector3 p = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 12f;
                kit.Pillar(root, "PierPost", p, FortressLayout.PierY, i % 2 == 0 ? 3.2f : 2.2f, 0.9f, i == 3 || i == 5);
            }
            // 堤道の入口の門塔（北）。
            kit.Tower(root, "PierGate_W", new Vector3(-8.5f, 0f, -170f), FortressLayout.PierY - 1f, 5.2f, 3, 3f, 0.8f, false);
            kit.Tower(root, "PierGate_E", new Vector3(8.5f, 0f, -170f), FortressLayout.PierY - 1f, 5.2f, 3, 3f, 0.8f, false);
        }

        /// <summary>外海壁の堤道：両側に折れた柱（海へ落ちる縁の目印）。壁の下の海は荒れる＝波しぶきは水面側で表現。</summary>
        static void BuildSeawall(TempleKit kit, Transform root)
        {
            var pts = new[] { new Vector3(0f, 0f, -172f), new Vector3(5f, 0f, -150f), new Vector3(-4f, 0f, -132f), new Vector3(0f, 0f, -118f) };
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 d = (b - a); d.y = 0f;
                float len = d.magnitude;
                Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
                for (float t = 4f; t < len; t += 9f)
                {
                    Vector3 m = a + d.normalized * t;
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector3 p = m + side * s * 4.7f;
                        kit.Pillar(root, "SeawallPost", p, G(p.x, p.z) - 0.1f, 2.4f, 0.8f, ((int)(t / 9f) + s) % 3 == 0);
                    }
                }
            }
            // 外海壁の途中の避雷針の塔の台（隣接する小さな足場）。塔本体は BuildRodTowers。
            var seawall = FortressLayout.FindRod("seawall");
            kit.Platform(root, "SeawallRodPad", new Vector3(seawall.Pos.x, 0f, seawall.Pos.z), new Vector2(11f, 11f), -9f, seawall.Pos.y, 0f, 0.15f);
        }

        // ================================================================ 中庭

        /// <summary>下の稜堡の中庭：外周の城壁（出入口の門を空ける）と 2 つの隅塔。</summary>
        static void BuildCourtyard(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.CourtyardCenter;
            // 開ける向き（度）：南（堤道）・北（内郭への大坂）・西（砲台）・東（船渠）。城壁の歩廊の根元（-150〜-200／-30〜+30）も含めて広めに。
            var gaps = new[] { new Vector2(255f, 285f), new Vector2(75f, 105f), new Vector2(150f, 210f), new Vector2(-30f, 30f),
                                  new Vector2(219f, 220f) }; // 最後は南西の 1 区画＝壊せる壁の隠し部屋（FortressMechanismBuilder が壁を立てる）
            Ring(kit, root, "CourtyardWall", c, 36.5f, FortressLayout.CourtyardY - 0.5f, 6f, 1.4f, 32, gaps, 0.25f);
            kit.Tower(root, "CourtyardTower_NW", c + new Vector3(-25f, 0f, 27f), FortressLayout.CourtyardY - 0.5f, 8f, 3, 3.6f, 0.78f, false);
            kit.Tower(root, "CourtyardTower_NE", c + new Vector3(25f, 0f, 27f), FortressLayout.CourtyardY - 0.5f, 8f, 3, 3.6f, 0.78f, false);
            // 中庭の中の崩れた柱（戦いの遮蔽物・見た目）。
            var rng = new System.Random(77);
            for (int i = 0; i < 9; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f, r = 8f + (float)rng.NextDouble() * 18f;
                Vector3 p = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                if (Mathf.Abs(p.x) < 6f && p.z < c.z + 38f) continue; // 大坂の道は空ける
                kit.Pillar(root, "CourtyardPillar", p, FortressLayout.CourtyardY, 5.5f, 1.2f, (i % 2) == 0);
            }
        }

        /// <summary>円周に沿った城壁（gaps＝壁を作らない角度の範囲 [deg]）。</summary>
        static void Ring(TempleKit kit, Transform root, string name, Vector3 c, float radius, float baseY, float height, float thick, int segments, Vector2[] gaps, float broken)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * 360f / segments, a1 = (i + 1) * 360f / segments, mid = (a0 + a1) * 0.5f;
                if (InGap(mid, gaps) || InGap(a0, gaps) || InGap(a1, gaps)) continue;
                Vector3 p0 = c + new Vector3(Mathf.Cos(a0 * Mathf.Deg2Rad), 0f, Mathf.Sin(a0 * Mathf.Deg2Rad)) * radius;
                Vector3 p1 = c + new Vector3(Mathf.Cos(a1 * Mathf.Deg2Rad), 0f, Mathf.Sin(a1 * Mathf.Deg2Rad)) * radius;
                kit.Wall(root, name, p0, p1, baseY, height * (0.8f + 0.2f * Mathf.Sin(i * 1.7f)), thick, broken, 0);
            }
        }

        static bool InGap(float deg, Vector2[] gaps)
        {
            if (gaps == null) return false;
            foreach (var g in gaps)
                for (int k = -1; k <= 1; k++)
                {
                    float d = deg + 360f * k;
                    if (d >= g.x && d <= g.y) return true;
                }
            return false;
        }

        // ================================================================ 城壁の歩廊（上の層）

        /// <summary>
        /// 城壁の歩廊：島と島を結ぶ高い細い壁（速いが雷にさらされる）。両端は階段で床の高さへ。
        /// 軸は footA→footB（水平の線）。階段の足元 footA/footB はそれぞれの島の床の中、壁の上面は top。
        /// </summary>
        static void WallWalk(TempleKit kit, Transform root, string name, Vector3 footA, float floorA, Vector3 footB, float floorB, float top, float width)
        {
            Vector3 dir = (Flat(footB) - Flat(footA)).normalized;
            float runA = (top - floorA) / Mathf.Tan(28f * Mathf.Deg2Rad);
            float runB = (top - floorB) / Mathf.Tan(28f * Mathf.Deg2Rad);
            Vector3 a = Flat(footA) + dir * runA;
            Vector3 b = Flat(footB) - dir * runB;
            Vector3 mid = (a + b) * 0.5f;
            float len = Vector3.Distance(a, b);
            kit.Platform(root, name + "_Wall", mid, new Vector2(width, len), -8f, top, YawOf(dir), 0.2f);
            // 胸壁（歩廊の縁の低い壁。ところどころ欠ける）。
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            for (float t = 2f; t < len - 2f; t += 5f)
                foreach (int s in new[] { -1, 1 })
                    kit.Pillar(root, name + "_Merlon", a + dir * t + side * s * (width * 0.5f - 0.3f), top, 1.1f, 0.6f, ((int)t + s) % 4 == 0);
            kit.Stairs(root, name + "_StairsA", new Vector3(footA.x, floorA, footA.z), dir, 3.2f, top - floorA, runA, false);
            kit.Stairs(root, name + "_StairsB", new Vector3(footB.x, floorB, footB.z), -dir, 3.2f, top - floorB, runB, false);
        }

        static void BuildRamparts(TempleKit kit, Transform root)
        {
            // 西の歩廊：中庭 → 西の砲台（高さ 11）。東の歩廊：中庭 → 東の船渠（高さ 9）。
            WallWalk(kit, root, "RampartWest", new Vector3(-22f, 0f, -96f), FortressLayout.CourtyardY, new Vector3(-68f, 0f, -63f), FortressLayout.BatteryY, 11f, 5f);
            WallWalk(kit, root, "RampartEast", new Vector3(24f, 0f, -96f), FortressLayout.CourtyardY, new Vector3(76f, 0f, -80f), FortressLayout.DockY, 9f, 5f); // 堤道（z≈-76）の南側を通す＝地上の道を塞がない
        }

        // ================================================================ 西の砲台

        static void BuildBattery(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.BatteryCenter;
            float y = FortressLayout.BatteryY;
            // 海側（西・北・南西）の胸壁。東（中庭側）と、暗渠の階段（南）・見張り岩への小道（西北）を開ける。
            var gaps = new[] { new Vector2(-30f, 50f), new Vector2(240f, 300f), new Vector2(140f, 170f) };
            Ring(kit, root, "BatteryParapet", c, 20.5f, y - 0.3f, 2.2f, 1.2f, 28, gaps, 0.3f);
            // 暗渠への階段：砲台の南の縁から海面近くの暗渠の入口へ（foot＝低い方）。
            kit.Stairs(root, "CulvertStairs", new Vector3(-90f, FortressLayout.CulvertY, -81f), Vector3.forward, 3.2f, y - FortressLayout.CulvertY, 14f, true);
        }

        // ================================================================ 東の船渠と工房

        static void BuildDock(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.DockCenter;
            float y = FortressLayout.DockY;
            // 工房：東に面した 3 方の壁（屋根は崩れ落ちている）。南北に長い石の倉庫。
            kit.Wall(root, "Workshop_N", c + new Vector3(2f, 0f, 16f), c + new Vector3(18f, 0f, 16f), y, 5.5f, 1.2f, 0.3f, 2);
            kit.Wall(root, "Workshop_E", c + new Vector3(18f, 0f, 16f), c + new Vector3(18f, 0f, 2f), y, 5.5f, 1.2f, 0.35f, 2);
            kit.Wall(root, "Workshop_S", c + new Vector3(18f, 0f, 2f), c + new Vector3(6f, 0f, 2f), y, 5.5f, 1.2f, 0.2f, 0);
            // 起重機（柱＋腕木＋吊り下げの鎖）。
            Vector3 crane = c + new Vector3(-12f, 0f, 8f);
            kit.Pillar(root, "CranePost", crane, y, 12f, 1.0f, false);
            kit.Platform(root, "CraneArm", crane + new Vector3(-3.5f, 0f, 0f), new Vector2(1f, 9f), y + 11.2f, y + 12f, 90f, 0.1f);
            // 船渠の縁の係船柱と、海へ突き出す桟橋の骨組み（船渠は将来の拠点）。
            for (int i = 0; i < 6; i++)
                kit.Pillar(root, "Bollard", c + new Vector3(22f, 0f, -12f + i * 5f) * 0.92f, y, 1.4f, 0.8f, i == 4);
            // 昇降機の縦穴の予約地（石の枠だけ。②で昇降機を付ける）。
            Vector3 lift = FortressLayout.Hooks[3].pos;
            kit.Pillar(root, "LiftFrame_A", lift + new Vector3(-2.5f, 0f, -2.5f), y, 6f, 0.9f, false);
            kit.Pillar(root, "LiftFrame_B", lift + new Vector3(2.5f, 0f, -2.5f), y, 6f, 0.9f, false);
            kit.Pillar(root, "LiftFrame_C", lift + new Vector3(-2.5f, 0f, 2.5f), y, 6f, 0.9f, false);
            kit.Pillar(root, "LiftFrame_D", lift + new Vector3(2.5f, 0f, 2.5f), y, 6f, 0.9f, false);
        }

        // ================================================================ 内郭

        static void BuildKeep(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.KeepCenter;
            float y = FortressLayout.KeepY;
            // 外周の城壁（南＝大坂の入口、東＝灯台への堤道、北＝祭壇への堤道、北西＝宝物庫の小道を開ける）。
            var gaps = new[] { new Vector2(250f, 290f), new Vector2(-14f, 14f), new Vector2(76f, 104f), new Vector2(128f, 152f),
                                  new Vector2(171f, 189f) }; // 最後は西の切れ目＝秘密の通路の扉（FortressMechanismBuilder）
            Ring(kit, root, "KeepWall", c, 29f, y - 0.5f, 7f, 1.6f, 36, gaps, 0.25f);
            // 本丸の館（上面 y+8＝見晴らし台）と南の正面階段。
            kit.Platform(root, "KeepHall", new Vector3(c.x, 0f, c.z + 2f), new Vector2(18f, 16f), y - 0.5f, y + 8f, 0f, 0.3f);
            kit.Stairs(root, "KeepHallStairs", new Vector3(c.x, y, c.z - 18f), Vector3.forward, 4f, 8f, 14f, true);
            // 館の上の主塔（見張り）。
            kit.Tower(root, "Donjon", new Vector3(c.x, 0f, c.z + 4f), y + 8f, 9f, 3, 4.4f, 0.76f, false);
            // 四隅の小塔。
            foreach (var o in new[] { new Vector2(-22f, 20f), new Vector2(22f, 20f), new Vector2(-24f, -10f) })
                kit.Tower(root, "KeepTurret", new Vector3(c.x + o.x, 0f, c.z + o.y), y - 0.5f, 6f, 3, 3.2f, 0.8f, false);
            // 内郭の南門の門柱。
            Vector3 gate = FortressLayout.Hooks[0].pos;
            kit.Pillar(root, "GatePost_W", gate + new Vector3(-5.5f, 0f, 0f), y, 6.5f, 1.6f, false);
            kit.Pillar(root, "GatePost_E", gate + new Vector3(5.5f, 0f, 0f), y, 6.5f, 1.6f, false);
        }

        // ================================================================ 灯台（最も高い所）

        static void BuildLighthouse(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.LighthouseCenter;
            float y0 = FortressLayout.LighthouseY;
            const int tiers = 3;
            const float tierH = 4f, baseSize = 12f, shrink = 0.7f;
            kit.Tower(root, "LighthouseTower", c, y0, baseSize, tiers, tierH, shrink, false);

            // 外階段：段ごとに東・南・西…と反時計回りに回り込んで登る（TempleArchitecture の WallStairs と同じ考え）。
            // 階段 t は段 t の面の外側に沿い、上の端が面の「反時計回りの端」（τ=+s/2）に来る＝そこから横（-n）へ踏み出すと段 t の上面に乗れる。
            // 次の階段の足元は段 t の上面（上の段の周りの輪）に置く＝前の階段の上の端のすぐ隣。傾きは 4m を 7.5m で登る＝約 28°。
            for (int t = 0; t < tiers; t++)
            {
                float s = baseSize * Mathf.Pow(shrink, t);
                float footY = y0 + t * tierH;
                float ang = t * 90f * Mathf.Deg2Rad;
                Vector3 n = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 tau = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)); // n を反時計回りに 90°
                const float width = 2f, run = 7.5f;
                Vector3 foot = c + n * (s * 0.5f + 1.0f) + tau * (s * 0.5f - run);
                foot.y = footY;
                kit.Stairs(root, "LighthouseStairs_" + t, foot, tau, width, tierH + 0.2f, run, false); // 上端を面より 0.2m 高く＝横へ踏み出す時の段差を「下り」にする（ぴったり同じ高さだと段差 0.3m の境で引っかかる）
            }
            // 頂のランタン（嵐の中で光る灯台の灯。赤＝まだ侵された光）。
            float topY = y0 + tiers * tierH;
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "LighthouseLamp";
            lamp.transform.SetParent(root, false);
            lamp.transform.position = new Vector3(c.x, topY + 1.4f, c.z);
            lamp.transform.localScale = Vector3.one * 1.8f;
            lamp.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            var light = new GameObject("LighthouseLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = lamp.transform.position;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.25f, 0.2f);
            light.range = 28f;
            light.intensity = 3.5f;
        }

        // ================================================================ 祭壇

        static void BuildAltar(TempleKit kit, Transform root)
        {
            Vector3 c = FortressLayout.AltarCenter;
            // 甲板：海面すれすれの四角い石の板（将来、沈む）。名前は後から探せるように固定。
            kit.Platform(root, "StormDeck", c, new Vector2(FortressLayout.DeckSize, FortressLayout.DeckSize), -4f, FortressLayout.DeckTop, 0f, 0.1f);
            // 甲板の縁に折れた柱の輪（8 本）と、南の入口を挟む門柱。
            for (int i = 0; i < 12; i++)
            {
                float a = (i * 30f + 15f) * Mathf.Deg2Rad;
                if (a * Mathf.Rad2Deg > 245f && a * Mathf.Rad2Deg < 295f) continue; // 南の入口
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 19f;
                kit.Pillar(root, "DeckPillar", p, FortressLayout.DeckTop, 6f + (i % 3) * 2f, 1.5f, i % 2 == 0);
            }
            // 祭壇の手前の門（小島）：2 本の太い柱＋梁。
            Vector3 g = FortressLayout.AltarGateCenter + new Vector3(0f, 0f, 9f);
            kit.Pillar(root, "AltarGate_W", g + new Vector3(-5f, 0f, 0f), FortressLayout.AltarGateY - 0.2f, 9f, 1.8f, false);
            kit.Pillar(root, "AltarGate_E", g + new Vector3(5f, 0f, 0f), FortressLayout.AltarGateY - 0.2f, 9f, 1.8f, false);
            kit.Platform(root, "AltarGate_Lintel", g + new Vector3(0f, 0f, 0f), new Vector2(13f, 1.8f), FortressLayout.AltarGateY + 8.6f, FortressLayout.AltarGateY + 9.6f, 0f, 0.2f);
        }

        // ================================================================ 寄り道の島

        static void BuildSideIslets(TempleKit kit, Transform root)
        {
            // 東の岩棚（宝箱の予定地）：崩れた石の輪。
            Vector3 e = FortressLayout.EastLedgeCenter;
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 20f) * Mathf.Deg2Rad;
                kit.Pillar(root, "LedgePillar", e + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6.5f, FortressLayout.EastLedgeY, 2.5f + (i % 3), 0.9f, i % 2 == 0);
            }
            // 封印の宝物庫：四方の壁（南に入口＝②で封印を張る）。呼び針の台座の予約地（石の円盤）。
            Vector3 v = FortressLayout.VaultCenter;
            float vy = FortressLayout.VaultY;
            kit.Wall(root, "Vault_N", v + new Vector3(-6f, 0f, 6f), v + new Vector3(6f, 0f, 6f), vy, 5f, 1.2f, 0.1f, 0);
            kit.Wall(root, "Vault_E", v + new Vector3(6f, 0f, 6f), v + new Vector3(6f, 0f, -6f), vy, 5f, 1.2f, 0.1f, 0);
            kit.Wall(root, "Vault_W", v + new Vector3(-6f, 0f, -6f), v + new Vector3(-6f, 0f, 6f), vy, 5f, 1.2f, 0.1f, 0);
            kit.Wall(root, "Vault_S_E", v + new Vector3(6f, 0f, -6f), v + new Vector3(2f, 0f, -6f), vy, 5f, 1.2f, 0.1f, 0);
            kit.Wall(root, "Vault_S_W", v + new Vector3(-2f, 0f, -6f), v + new Vector3(-6f, 0f, -6f), vy, 5f, 1.2f, 0.1f, 0);
        }

        // ================================================================ 暗渠

        static void BuildCulvert(TempleKit kit, Transform root)
        {
            var pts = new[]
            {
                new Vector3(-90f, 0f, -82f), new Vector3(-84f, 0f, -118f), new Vector3(-62f, 0f, -152f),
                new Vector3(-38f, 0f, -170f), new Vector3(-20f, 0f, -179f),
            };
            for (int i = 0; i + 1 < pts.Length; i++)
                kit.Gallery(root, "Culvert_" + i, pts[i], pts[i + 1], FortressLayout.CulvertY, 6f, 4.5f, null);
            // 桟橋側の出口：暗渠の床（1.2）から桟橋の床（2.5）へ短い階段。
            kit.Stairs(root, "CulvertExitStairs", new Vector3(-17.5f, FortressLayout.CulvertY, -180f), Vector3.right, 3.2f, 2.5f - FortressLayout.CulvertY, 4.5f, false);
        }

        // ================================================================ 避雷針の塔と電線（②の的）

        static void BuildRodTowers(TempleKit kit, Transform root)
        {
            foreach (var rod in FortressLayout.Rods)
            {
                var g = new GameObject("Rod_" + rod.Id).transform;
                g.SetParent(root, false);
                g.position = rod.Pos;
                // 石の台：2 段の基壇（上 3m）。
                kit.Platform(g, "RodBase", new Vector3(rod.Pos.x, 0f, rod.Pos.z), new Vector2(5.2f, 5.2f), rod.Pos.y - 1.2f, rod.Pos.y + 2.4f, 0f, 0.2f);
                kit.Platform(g, "RodBase2", new Vector3(rod.Pos.x, 0f, rod.Pos.z), new Vector2(3.4f, 3.4f), rod.Pos.y + 2.2f, rod.Pos.y + 3.6f, 45f, 0.2f);
                // 鉄の柱（先端まで）。
                float mastBase = rod.Pos.y + 3.6f;
                float mastLen = rod.Mast - 3.6f;
                var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                mast.name = "RodMast";
                mast.transform.SetParent(g, false);
                mast.transform.position = new Vector3(rod.Pos.x, mastBase + mastLen * 0.5f, rod.Pos.z);
                mast.transform.localScale = new Vector3(0.45f, mastLen * 0.5f, 0.45f);
                mast.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(mast.GetComponent<Collider>());
                // コイル：柱に巻いた光る輪を 4 つ＋先端の玉（赤＝まだ電気が通っていない。②で水色へ）。
                for (int i = 0; i < 4; i++)
                {
                    var coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    coil.name = "RodCoil";
                    coil.transform.SetParent(g, false);
                    coil.transform.position = new Vector3(rod.Pos.x, rod.Pos.y + rod.Mast - 1.2f - i * 1.1f, rod.Pos.z);
                    coil.transform.localScale = new Vector3(1.5f - i * 0.12f, 0.1f, 1.5f - i * 0.12f);
                    coil.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
                    Object.DestroyImmediate(coil.GetComponent<Collider>());
                }
                var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                tip.name = "RodTip";
                tip.transform.SetParent(g, false);
                tip.transform.position = rod.Top;
                tip.transform.localScale = Vector3.one * 0.9f;
                tip.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
                Object.DestroyImmediate(tip.GetComponent<Collider>());
                var light = new GameObject("RodLight").AddComponent<Light>();
                light.transform.SetParent(g, false);
                light.transform.position = rod.Top - Vector3.up * 1.5f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.3f, 0.25f);
                light.range = 14f;
                light.intensity = 1.8f;
                var comp = g.gameObject.AddComponent<FortressRodTower>();
                comp.Configure(rod.Id, rod.Label, rod.Top);
                RodTops[rod.Id] = rod.Top;
            }
        }

        /// <summary>電線：塔の先端どうしを細い鉄の線でつなぐ（少したるませる）。滑れるのは②から。長さ・下り・間の障害を確認して警告する。</summary>
        static void BuildCables(Transform root)
        {
            var plan = ScriptableObject.CreateInstance<FortressCablePlan>();
            var list = new List<FortressCablePlan.Cable>();
            foreach (var (id, from, to, note) in FortressLayout.Cables)
            {
                Vector3 a = RodTops[from], b = RodTops[to];
                float horiz = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                float drop = a.y - b.y;
                if (horiz < 25f || horiz > 60f) Debug.LogWarning($"[FortressArchitecture] 電線「{id}」の水平の長さ {horiz:0.#}m が 25〜60m の外です。");
                if (drop <= 0f) Debug.LogWarning($"[FortressArchitecture] 電線「{id}」は下りではありません（落差 {drop:0.#}m）。");
                // 間に何も無いか：先端の線を少し下げた高さで、柱の根元を除いて調べる。
                int hits = 0;
                for (int i = 2; i < 38; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / 40f);
                    if (Physics.CheckSphere(p, 0.6f, ~0, QueryTriggerInteraction.Ignore)) hits++;
                }
                if (hits > 0) Debug.LogWarning($"[FortressArchitecture] 電線「{id}」の途中に物が {hits} か所あります（建物・地形に触れる）。");

                var go = new GameObject("Cable_" + id);
                go.transform.SetParent(root, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.sharedMaterial = _iron;
                lr.widthMultiplier = 0.16f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.numCapVertices = 2;
                const int n = 16;
                lr.positionCount = n + 1;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    p.y -= Mathf.Sin(t * Mathf.PI) * Mathf.Min(1.6f, horiz * 0.03f); // たるみ
                    lr.SetPosition(i, p);
                }
                list.Add(new FortressCablePlan.Cable
                {
                    Id = id, FromRod = from, ToRod = to, From = a, To = b, HorizontalLength = horiz, Drop = drop, Note = note,
                });
                Debug.Log($"[FortressArchitecture] 電線 {id}：水平 {horiz:0.#}m・落差 {drop:0.#}m・障害 {hits}");
            }
            plan.Cables = list.ToArray();
            const string path = "Assets/_Dev/Features/Fortress/Data/FortressCablePlan.asset";
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Features/Fortress/Data")) AssetDatabase.CreateFolder("Assets/_Dev/Features/Fortress", "Data");
            var existing = AssetDatabase.LoadAssetAtPath<FortressCablePlan>(path);
            if (existing == null) AssetDatabase.CreateAsset(plan, path);
            else { existing.Cables = plan.Cables; EditorUtility.SetDirty(existing); Object.DestroyImmediate(plan); }
            AssetDatabase.SaveAssets();
        }

        // ================================================================ 予約地の目印

        static void BuildHooks(Transform root)
        {
            foreach (var (name, pos, note) in FortressLayout.Hooks)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.position = pos;
                // 説明は名前の子に（Inspector で読める）。
                var n = new GameObject("// " + note);
                n.transform.SetParent(go.transform, false);
            }
        }
    }
}

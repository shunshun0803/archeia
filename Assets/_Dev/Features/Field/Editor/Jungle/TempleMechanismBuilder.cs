using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Temple;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章②「寺院の機構」を組む（JungleBuilder から呼ぶ。メニュー <c>Tinker/Chapter4/Build Temple Mechanisms</c> で単独でも）。
    /// シーンの <c>TempleMechanisms</c> を作り直し、GameFlowConfig に登録する。
    ///
    /// 【道の組み立て】
    ///  ・大河の跳ね橋：中庭の北の縁から向こう岸の橋台へ架かる石の橋。最初は向こう岸に跳ね上がって立っている（中庭から見える目標）。
    ///    西の行き止まり「歯車の塔」の大歯車を回すと下りる＝寺院の奥（第一の段）へ渡れる。
    ///  ・月の回廊の封印の扉：第一の段から上の段への坂の上を塞ぐ。水の神殿の水車と鐘の楼閣の鐘、ふたつの機構を動かすと開く
    ///    （第一の段から西と東へ寄り道させる＝寺院を見て回る）。
    /// 【光の色】止まっている機構は赤（赤い光に軋む）、動かすと水色（祓った）＝第 1 章の楔・遺跡の光と同じ意味。
    /// 【回る床】は蛇神の祭壇（④のボス部屋）で使う予定。
    /// </summary>
    internal static class TempleMechanismBuilder
    {
        const string RootName = "TempleMechanisms";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        static string Kit => BossArenaBuilder.Kit;
        const string Wall = "TSI_Stone_Wall_Straight_01A";

        [MenuItem("Tinker/Chapter4/Build Temple Mechanisms")]
        public static void BuildMenu()
        {
            if (EditorSceneManager.GetActiveScene().path != JungleBuilder.ScenePath)
            {
                Debug.LogWarning("[TempleMechanismBuilder] 第 4 章のシーンを開いてから実行してください。");
                return;
            }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) return;
            var root = new GameObject(RootName).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(4401));

            var bridge = BuildBridge(ctx, root);
            var gear = BuildGearRoom(ctx, root, bridge);
            var wheel = BuildWaterWheel(ctx, root);
            var bell = BuildBell(ctx, root);
            var gate = BuildGate(ctx, root, new[] { wheel, bell });

            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;

            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                flow.SetTemple(new[] { gear, wheel, bell }, new[] { gate });
                EditorUtility.SetDirty(flow);
            }
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log("[TempleMechanismBuilder] 跳ね橋・大歯車・水車・鐘・月の回廊の扉を組みました。");
        }

        // ---------------------------------------------------------------- 大河の跳ね橋

        static TempleBridge BuildBridge(BossArenaBuilder.Ctx ctx, Transform root)
        {
            var bridgeRoot = new GameObject("Bridge").transform;
            bridgeRoot.SetParent(root, false);
            Vector3 hingePos = JungleLayout.BridgeHinge;
            hingePos.y = JungleLayout.EnclosureFloorY; // 楼門の前の橋台・南のナーガの参道の上面と同じ 6m
            float w = JungleLayout.BridgeWidth, len = JungleLayout.BridgeLength;

            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(bridgeRoot, false);
            hinge.position = hingePos;

            // 橋板（-Z へ伸びる）・欄干・中央の光の帯。橋板の部品の当たり判定は外し、橋板全体を 1 つの箱で受ける。
            var deck = ctx.SpawnFit(Kit + Wall, hingePos + new Vector3(0f, -0.9f, -len * 0.5f), new Vector3(w, 0.9f, len), hinge);
            for (int side = -1; side <= 1; side += 2)
                ctx.SpawnFit(Kit + Wall, hingePos + new Vector3(side * (w * 0.5f - 0.3f), 0f, -len * 0.5f), new Vector3(0.6f, 0.9f, len - 1f), hinge);
            var glows = new List<Renderer>
            {
                BossArenaBuilder.AddGlowStrip(hinge, hingePos + new Vector3(0f, 0.02f, -len * 0.5f), new Vector3(0.25f, 0.04f, len - 2f)),
            };
            foreach (var c in hinge.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var deckBox = new GameObject("DeckCollider").AddComponent<BoxCollider>();
            deckBox.transform.SetParent(hinge, false);
            deckBox.center = new Vector3(0f, -0.45f, -len * 0.5f);
            deckBox.size = new Vector3(w, 0.9f, len);

            // 向こう岸の橋の塔（軸の両脇）と梁。こちら岸に橋板を受ける低い台。
            for (int side = -1; side <= 1; side += 2)
            {
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, hingePos + new Vector3(side * (w * 0.5f + 1.2f), -0.2f, 0.6f), new Vector3(2f, 10f, 2f), bridgeRoot);
                glows.Add(BossArenaBuilder.AddGlowStrip(bridgeRoot, hingePos + new Vector3(side * (w * 0.5f + 1.2f), 5f, -0.45f), new Vector3(0.18f, 7f, 0.05f)));
                Vector3 south = hingePos + new Vector3(side * (w * 0.5f + 0.9f), 0f, -len - 1.5f); // ナーガの参道の上
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, south, new Vector3(1.3f, 2.2f, 1.3f), bridgeRoot);
            }
            ctx.SpawnFit(Kit + Wall, hingePos + new Vector3(0f, 9.8f, 0.6f), new Vector3(w + 5f, 1.1f, 2.2f), bridgeRoot);

            var bridge = bridgeRoot.gameObject.AddComponent<TempleBridge>();
            bridge.Configure(hinge, deckBox, 80f);
            // 跳ね橋の光も機構の色に合わせる（大歯車の機構の _glows に入れる）。
            _bridgeGlows = glows.ToArray();
            EditorUtility.SetDirty(bridge);
            return bridge;
        }

        static Renderer[] _bridgeGlows = new Renderer[0];

        // ---------------------------------------------------------------- 歯車の塔（大歯車＝跳ね橋を下ろす）

        static TempleMechanism BuildGearRoom(BossArenaBuilder.Ctx ctx, Transform root, TempleBridge bridge)
        {
            var room = new GameObject("GearRoom").transform;
            room.SetParent(root, false);
            Vector3 c = TempleArchitecture.GearAnchor; // 西の廃塔の頂（TempleArchitecture が組んだ石の基壇の上）
            // 大歯車は西の奥に、東（登ってきた階段の側）を向けて立てる。
            Vector3 gearPos = c + new Vector3(-9f, 5.5f, 0f);
            var glows = new List<Renderer>(_bridgeGlows);
            var gear = BuildGear(room, gearPos, Quaternion.LookRotation(Vector3.right), 4.6f, 18, glows);

            // 枠：柱 2 本＋梁、背中の壁。
            for (int side = -1; side <= 1; side += 2)
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, c + new Vector3(-9f, 0f, side * 6.2f), new Vector3(1.8f, 12f, 1.8f), room);
            ctx.SpawnFit(Kit + Wall, c + new Vector3(-9f, 12f, 0f), new Vector3(1.8f, 1.4f, 15f), room);
            ctx.SpawnFit(Kit + Wall, c + new Vector3(-11.5f, 0f, 0f), new Vector3(1.2f, 11f, 14f), room);

            var lever = BuildLever(ctx, room, c + new Vector3(-2.5f, 0f, 0f), glows);
            var m = room.gameObject.AddComponent<TempleMechanism>();
            m.Configure("gear", "大歯車を回す", "大歯車が回りだした\n大河の跳ね橋が下りていく", lever, new[] { gear }, null, glows.ToArray(), bridge);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 歯車：円盤（Cylinder を寝かせる）＋歯（Cube を外周に）＋軸。回る部品（自分の Z 軸＝回転軸）を返す。
        /// 円盤の面に光の輪（AncientGlow の帯を放射状に）。
        /// </summary>
        static Transform BuildGear(Transform parent, Vector3 pos, Quaternion facing, float radius, int teeth, List<Renderer> glows)
        {
            var pivot = new GameObject("Gear").transform;
            pivot.SetParent(parent, false);
            pivot.SetPositionAndRotation(pos, facing);
            var bronze = BronzeMaterial();
            var disk = Prim(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(radius * 2f, 0.45f, radius * 2f), bronze);
            disk.localRotation = Quaternion.Euler(90f, 0f, 0f); // Cylinder の Y 軸を回転軸（Z）へ
            Prim(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(1.2f, 0.9f, 1.2f), bronze).localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < teeth; i++)
            {
                float a = i * Mathf.PI * 2f / teeth;
                var t = Prim(PrimitiveType.Cube, pivot, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius + 0.35f),
                             new Vector3(0.7f, 0.9f, 0.85f), bronze);
                t.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            }
            // 光の帯：中心から 6 本、面の手前に。
            // 歯車の青銅の回路も機構の色に（止まっている間は赤、回すと水色。MPB の _GlowColor）。
            foreach (var r in pivot.GetComponentsInChildren<Renderer>()) glows.Add(r);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var g = BossArenaBuilder.AddGlowStrip(pivot, pivot.TransformPoint(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * 0.5f + Vector3.forward * 0.26f),
                                                      new Vector3(radius * 0.85f, 0.14f, 0.04f));
                g.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                glows.Add(g);
            }
            return pivot;
        }

        /// <summary>操作台：低い石の台＋上面の光の帯。操作する所（_lever）を返す。</summary>
        static Transform BuildLever(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 ground, List<Renderer> glows)
        {
            var lever = new GameObject("Lever").transform;
            lever.SetParent(parent, false);
            lever.position = ground;
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, ground, new Vector3(1.3f, 1.1f, 1.3f), lever);
            glows.Add(BossArenaBuilder.AddGlowStrip(lever, ground + new Vector3(0f, 1.12f, 0f), new Vector3(0.9f, 0.05f, 0.18f)));
            glows.Add(BossArenaBuilder.AddGlowStrip(lever, ground + new Vector3(0f, 1.12f, 0f), new Vector3(0.18f, 0.05f, 0.9f)));
            return lever;
        }

        // ---------------------------------------------------------------- 水の神殿（水車）

        static TempleMechanism BuildWaterWheel(BossArenaBuilder.Ctx ctx, Transform root)
        {
            var shrine = new GameObject("WaterShrine").transform;
            shrine.SetParent(root, false);
            Vector3 c = TempleArchitecture.WheelAnchor; // 涸れた水路の底（両脇は石の護岸）
            Vector3 hub = c + new Vector3(0f, 4.8f, 3f);
            var glows = new List<Renderer>();

            // 水車：軸と 12 枚の羽根と外輪（細い Cube を円に）。北西の奥、南東（来た道）を向く。
            var pivot = new GameObject("Wheel").transform;
            pivot.SetParent(shrine, false);
            pivot.SetPositionAndRotation(hub, Quaternion.LookRotation(new Vector3(1f, 0f, -0.3f).normalized));
            var wood = WoodMaterial();
            Prim(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(1f, 1.4f, 1f), BronzeMaterial()).localRotation = Quaternion.Euler(90f, 0f, 0f);
            const float r = 4.2f;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                var spoke = Prim(PrimitiveType.Cube, pivot, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r * 0.5f, new Vector3(r, 0.25f, 0.25f), wood);
                spoke.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                var paddle = Prim(PrimitiveType.Cube, pivot, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r, new Vector3(0.25f, 1.3f, 1.6f), wood);
                paddle.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                float a2 = (i + 0.5f) * Mathf.PI * 2f / 12f;
                var rim = Prim(PrimitiveType.Cube, pivot, new Vector3(Mathf.Cos(a2), Mathf.Sin(a2), 0f) * (r - 0.1f), new Vector3(0.22f, 2.3f, 0.3f), wood);
                rim.localRotation = Quaternion.Euler(0f, 0f, a2 * Mathf.Rad2Deg);
            }
            glows.Add(BossArenaBuilder.AddGlowStrip(pivot, pivot.TransformPoint(new Vector3(0f, 0f, 0.75f)), new Vector3(0.7f, 0.7f, 0.04f)));
            // 水車を支える 2 本の石柱と、水を受ける石の水路（溝の光＝水の代わり）。
            Vector3 side = pivot.right;
            foreach (int s in new[] { -1, 1 })
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, ctx.Ground(hub + pivot.forward * s * 1.3f), new Vector3(1.1f, 5.4f, 1.1f), shrine);
            var channel = ctx.SpawnFit(Kit + Wall, ctx.Ground(hub + side * 0f) + Vector3.down * 0.2f, new Vector3(2.6f, 0.8f, 9.5f), shrine);
            if (channel != null) channel.transform.rotation = pivot.rotation;
            glows.Add(BossArenaBuilder.AddGlowStrip(shrine, ctx.Ground(hub) + new Vector3(0f, 0.65f, 0f), new Vector3(1.2f, 0.04f, 8f)));
            glows[glows.Count - 1].transform.rotation = pivot.rotation;

            var lever = BuildLever(ctx, shrine, c + new Vector3(3.5f, 0f, -4f), glows);
            var m = shrine.gameObject.AddComponent<TempleMechanism>();
            m.Configure("waterwheel", "水車の留め金を外す", "水車が回りだした\n水の神殿の機構が目を覚ます", lever, new[] { pivot }, null, glows.ToArray(), null);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 鐘の楼閣（鐘）

        static TempleMechanism BuildBell(BossArenaBuilder.Ctx ctx, Transform root)
        {
            var tower = new GameObject("BellTower").transform;
            tower.SetParent(root, false);
            Vector3 c = TempleArchitecture.BellAnchor; // 外回廊の東の屋根の上の鐘楼の台（屋根から階段で登る）
            const float h = 9f;
            var glows = new List<Renderer>();
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    ctx.SpawnFit(BossArenaBuilder.PillarBlock, c + new Vector3(x * 2.6f, 0f, z * 2.6f), new Vector3(1.1f, h, 1.1f), tower);
                    glows.Add(BossArenaBuilder.AddGlowStrip(tower, c + new Vector3(x * 2.6f, h * 0.5f, z * 2.6f - z * 0.57f), new Vector3(0.14f, h * 0.7f, 0.04f)));
                }
            ctx.SpawnFit(Kit + Wall, c + new Vector3(0f, h, 0f), new Vector3(7.2f, 0.9f, 7.2f), tower);

            // 鐘：梁から吊る（揺れる軸＝吊り元）。金の円柱を少しすぼめて重ねる。
            var swing = new GameObject("BellPivot").transform;
            swing.SetParent(tower, false);
            swing.position = c + Vector3.up * (h - 0.1f);
            swing.rotation = Quaternion.LookRotation(Vector3.forward);
            var gold = TreasureBuilder.GoldMaterial();
            Prim(PrimitiveType.Cylinder, swing, new Vector3(0f, -1.0f, 0f), new Vector3(1.4f, 0.6f, 1.4f), gold);
            Prim(PrimitiveType.Cylinder, swing, new Vector3(0f, -2.0f, 0f), new Vector3(2.1f, 0.65f, 2.1f), gold);
            Prim(PrimitiveType.Cylinder, swing, new Vector3(0f, -2.8f, 0f), new Vector3(2.5f, 0.2f, 2.5f), gold);
            Prim(PrimitiveType.Cube, swing, new Vector3(0f, -0.3f, 0f), new Vector3(0.18f, 0.8f, 0.18f), BronzeMaterial());

            var lever = BuildLever(ctx, tower, c + new Vector3(-3.2f, 0f, -3.2f), glows);
            var m = tower.gameObject.AddComponent<TempleMechanism>();
            m.Configure("bell", "鐘を鳴らす", "鐘の音が寺院に響いた\n鐘の楼閣の機構が目を覚ます", lever, new Transform[0], swing, glows.ToArray(), null);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- 月の回廊の封印の扉

        static TempleGate BuildGate(BossArenaBuilder.Ctx ctx, Transform root, TempleMechanism[] required)
        {
            // 中庭→月の回廊の基壇へ上がる大階段の上（基壇の南の縁）。向き（月の回廊へ）を +Z に。
            Vector3 dir = Vector3.forward;
            Vector3 pos = TempleArchitecture.MoonGateAnchor;
            const float width = 10.5f, height = 8f; // 2026-10-21 に 9.5×5 → 10.5×8（建物を全体に大きく、大階段の幅 10m に合わせる）

            var gateRoot = new GameObject("MoonGate").transform;
            gateRoot.SetParent(root, false);
            for (int side = -1; side <= 1; side += 2)
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, new Vector3(side * (width * 0.5f + 0.8f), 0f, 0f), new Vector3(1.6f, height + 1f, 1.6f), gateRoot);
            ctx.SpawnFit(Kit + Wall, new Vector3(0f, height + 1f, 0f), new Vector3(width + 3.4f, 1.1f, 1.8f), gateRoot);

            var slab = new GameObject("Slab").transform;
            slab.SetParent(gateRoot, false);
            ctx.SpawnFit(Kit + Wall, Vector3.zero, new Vector3(width + 0.3f, height, 0.8f), slab);
            var glows = new List<Renderer>
            {
                BossArenaBuilder.AddGlowStrip(slab, new Vector3(0f, height * 0.5f, -0.42f), new Vector3(0.16f, height * 0.75f, 0.04f)),
                BossArenaBuilder.AddGlowStrip(slab, new Vector3(-width * 0.22f, height * 0.5f, -0.42f), new Vector3(0.12f, height * 0.5f, 0.04f)),
                BossArenaBuilder.AddGlowStrip(slab, new Vector3(width * 0.22f, height * 0.5f, -0.42f), new Vector3(0.12f, height * 0.5f, 0.04f)),
            };
            var blocker = new GameObject("Blocker").AddComponent<BoxCollider>();
            blocker.transform.SetParent(gateRoot, false);
            blocker.center = new Vector3(0f, height * 0.5f + 1f, 0f);
            blocker.size = new Vector3(width + 0.6f, height + 3f, 1.2f);

            gateRoot.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
            // 扉の光は赤いまま（封印）。開くと沈んで見えなくなる。
            // MaterialPropertyBlock はシーンに保存されず Play で元の水色に戻った → 赤い光のマテリアルの複製に差し替える。
            var red = RedGlowMaterial(glows[0].sharedMaterial);
            foreach (var g in glows) g.sharedMaterial = red;

            var gate = gateRoot.gameObject.AddComponent<TempleGate>();
            gate.Configure(required, slab, blocker, height + 0.6f, "月の回廊の扉", "水車と鐘がそろった\n月の回廊への封印が解けた");
            EditorUtility.SetDirty(gate);
            return gate;
        }

        // ---------------------------------------------------------------- 道具

        static Transform Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // ---------------------------------------------------------------- 拠点の封石（③：封印の拠点）

        /// <summary>
        /// 封石：高い所（遺跡の基壇・塔の段・回廊の屋根）に置く操作台＋その上に浮かぶ光の結晶。解くと結晶が回り、光が赤→水色に。
        /// 拠点（BaseCampRule.SealGuarded）はこれが解けるまで守られる。top は台を置く床の上面（呼ぶ側が当たり判定で測る）。
        /// </summary>
        internal static TempleMechanism BuildSeal(Transform parent, string id, string campName, Vector3 top, int envLayer)
        {
            var ctx = new BossArenaBuilder.Ctx(Terrain.activeTerrain, new System.Random(id.GetHashCode()));
            var seal = new GameObject("Seal_" + id).transform;
            seal.SetParent(parent, false);
            var glows = new List<Renderer>();
            var lever = BuildLever(ctx, seal, top, glows);
            // 結晶：縦長の光の箱を 45° 傾けて 2 つ重ね、ゆっくり浮かぶ（解くと回る＝spinner）。
            var crystal = new GameObject("Crystal").transform;
            crystal.SetParent(seal, false);
            crystal.position = top + Vector3.up * 2.4f;
            crystal.rotation = Quaternion.Euler(-90f, 0f, 0f); // 自分の Z＝真上（TempleMechanism は spinner を Z まわりに回す）
            var a = BossArenaBuilder.AddGlowStrip(crystal, crystal.position, new Vector3(0.5f, 0.5f, 1.1f));
            a.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var b = BossArenaBuilder.AddGlowStrip(crystal, crystal.position, new Vector3(0.35f, 0.35f, 0.35f));
            b.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            glows.Add(a);
            glows.Add(b);
            // 結晶の足元の 4 本の短い石柱（封石の目印）。
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * 1.6f;
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, top + o, new Vector3(0.45f, 1.4f, 0.45f), seal);
            }
            var m = seal.gameObject.AddComponent<TempleMechanism>();
            m.Configure("seal_" + id, "封石を解く", campName + "の封石が解けた", lever, new[] { crystal }, null, glows.ToArray(), null);
            if (envLayer >= 0)
                foreach (var t in seal.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>封印の赤い光（AncientGlow の複製、_Color を赤に）。</summary>
        static Material RedGlowMaterial(Material src)
        {
            string path = Mat + "AncientGlowRed.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(src);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_Color", new Color(2.2f, 0.35f, 0.25f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>寺院の機構の青銅（雑魚の鎧と同じ AncientMachine の複製。回路の光は機構の色が MPB で上書きする）。</summary>
        static Material BronzeMaterial()
        {
            string path = Mat + "TempleBronze.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "GruntArmor.mat");
            m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/AncientMachine"));
            m.name = "TempleBronze";
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>水車の古い木（AncientMachine の複製を暗い茶色に、回路の光は消す）。</summary>
        static Material WoodMaterial()
        {
            string path = Mat + "TempleWood.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Mat + "GruntArmor.mat");
                m = src != null ? new Material(src) : new Material(Shader.Find("Tinker/AncientMachine"));
                m.name = "TempleWood";
                AssetDatabase.CreateAsset(m, path);
            }
            // 古い木：茶色・苔の緑・回路の光なし（木に光る溝があると機械に見えた）・金属の照り返しも弱く。
            m.SetColor("_BaseColor", new Color(0.30f, 0.21f, 0.13f));
            m.SetColor("_PatinaColor", new Color(0.20f, 0.30f, 0.16f));
            m.SetFloat("_CircuitDensity", 0f);
            m.SetFloat("_CircuitGlow", 0f);
            m.SetFloat("_PulseStrength", 0f);
            m.SetFloat("_BlockScale", 0f);
            m.SetFloat("_SpecStrength", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System.Collections.Generic;
using TinkerTinker.CombatVfx;
using TinkerTinker.Fortress;
using TinkerTinker.GameFlow;
using TinkerTinker.Travel;
using TinkerTinker.Field.Editor.Jungle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章②の仕掛けを組み立てる（メニュー <c>Tinker/Chapter5/Build Fortress Mechanisms</c>。FortressBuilder.Build の最後にも呼ばれる）。
    /// シーンの <c>FortressMechanisms</c> を作り直す：電線の足場と電線 6 本・昇降機と高い桟道・桟橋の門と暗渠の格子・内郭の南門・隠し部屋・
    /// 封印の宝物庫・雷を呼ぶ避雷針 5 つ・秘密の通路・灯台の見晴らし・宝箱 3 つ・言伝・嵐の部品（雲の材質・予告の円）の登録。何度実行しても同じ結果。
    /// 【ルールは 1 つ（2026-11-27）】仕掛けの横の避雷針で雷を呼ぶ → 動いたまま。大砲・フィールドの呼び針は廃止（祭壇の呼び針は FortressBossBuilder）。
    ///
    /// 【置き場所の決め方】電線の足場・呼び針は「ここに置きたい」場所を指定し、建物・地形とぶつかる時や床の高さが合わない時は
    ///   近くの空いた平らな場所へ自動でずらす（FindSpot）。階段の向きも空いている向きを自動で選ぶ（PickClimb）。
    ///   組み立ての最後に、全部の電線で「ぶら下がった体の通り道」に物が無いか測って警告する。
    /// 【電線の足場】塔の上へは登らない：塔の近くの高い所に小さな石の足場（階段つき）と門形の掛け金を作り、電線は掛け金の間に張る。
    ///   塔は動力源（どの塔が電気を送るか）で、足場から塔の先端へ細い給電線を引いて見えるようにする。
    /// </summary>
    public static class FortressMechanismBuilder
    {
        const string RootName = "FortressMechanisms";
        const string MeshFolder = "Assets/_Dev/Environment/Chapter5/Mechanisms";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const float ArchHeight = 3.2f;   // 床から線までの高さ
        static readonly Color StoneTint = new Color(0.82f, 0.95f, 1.18f);

        static Terrain _terrain;
        static Material _iron, _glowRed, _glowCyan, _lightning, _stone;
        static TempleKit _kit;
        static int _envLayer;
        static int _stairCount;

        /// <summary>電線 1 本の指定。S/E＝掛け金を置きたい位置（水平）、Floor＝そこの島の床の高さの目安、H＝始点の足場の高さ（終点は 0）。</summary>
        struct CableSpec
        {
            public string Id, Label, RodA, RodB;
            public Vector2 S, E;
            public float SFloor, EFloor, SHeight;
            public CableSpec(string id, string label, string rodA, string rodB, Vector2 s, float sFloor, float sh, Vector2 e, float eFloor)
            {
                Id = id; Label = label; RodA = rodA; RodB = rodB; S = s; SFloor = sFloor; SHeight = sh; E = e; EFloor = eFloor;
            }
        }

        static readonly CableSpec[] Cables =
        {
            new CableSpec("lighthouse_dock", "灯台 → 東の船渠の電線", "lighthouse_s", "dock_n", new Vector2(102f, 3.6f), 24f, 3f, new Vector2(98f, -51f), 3f),
            new CableSpec("keep_battery", "内郭 → 西の砲台の電線", "keep_w", "battery_ne", new Vector2(-18f, -4f), 14f, 5f, new Vector2(-62f, -42f), 7.5f),
            new CableSpec("battery_courtyard", "西の砲台 → 中庭の電線", "battery_ne", "courtyard_w", new Vector2(-56f, -47f), 7.5f, 4f, new Vector2(-30f, -80f), 5f),
            new CableSpec("seawall_courtyard", "外海壁 → 中庭の電線", "seawall", "courtyard_s", new Vector2(7.5f, -146f), 3.4f, 6f, new Vector2(4f, -108f), 5f),
        };

        /// <summary>
        /// 内郭 → 桟橋の近道の電線 2 本（扉 keep_pier を内郭の側から開くと、電気が無くても永続で使える）。
        /// 長い 1 本ではなく中庭で中継する 2 本＝①内郭の西のバルコニー → 中庭の南寄り（約 118m）②中庭の南 → 桟橋（約 62m）。
        /// 以前は扉の外の光の輪に入ると暗転して桟橋へ移る瞬間移動だった（2026-11-25 に電線へ置き換え）。
        /// </summary>
        static readonly CableSpec[] ShortcutCables =
        {
            new CableSpec("keep_pier_a", "内郭 → 中庭の近道の電線", "keep_w", "courtyard_w", new Vector2(-37f, 12f), 14f, 2.5f, new Vector2(-2f, -100f), 5f),
            new CableSpec("keep_pier_b", "中庭 → 桟橋の近道の電線", "courtyard_s", "seawall", new Vector2(-6f, -110f), 5f, 4f, new Vector2(-7f, -172f), 2.5f),
        };

        /// <summary>言伝（平易な言い方・灯火台から 10m 以上離す）。ギミックは「横の避雷針で雷を呼ぶ」1 つだけ（2026-11-27）。</summary>
        internal static readonly HintMessageBuilder.Spec[] Hints =
        {
            // 最初の門のすぐ手前（桟橋）：第 5 章でいちばん先に覚える決まり。
            new HintMessageBuilder.Spec(-3f, -176.5f, "門の横の避雷針の前で ↑ / G\n雷が落ちて、門が開く\nこの章の仕掛けは、どれも同じやり方だ"),
            new HintMessageBuilder.Spec(-4f, -138f, "空の暗い渦が嵐の目\n下には雷が落ちる　地面の青白い円が合図\n屋根の下にいれば狙われない"),
            new HintMessageBuilder.Spec(-3f, -128f, "電線は足場で ↑ / G　いつでも滑れる\n途中で □ か ○ を押すと飛び降りて\n斬り下ろしにつなげられる"),
            new HintMessageBuilder.Spec(25f, -68f, "地面の青白い円は 1 秒後に落ちる雷\n屋根の下にいれば狙われない\n暗渠は屋根があるので安全だ"),
            new HintMessageBuilder.Spec(-24f, 30f, "宝物庫の封印も、横の避雷針で\n雷を呼べば焼け落ちる"),
            new HintMessageBuilder.Spec(-88f, -95f, "暗渠は屋根があるので雷が落ちない\n遠回りだが安全な道だ"),
            new HintMessageBuilder.Spec(-34f, 20f, "扉の外の電線は内郭 → 中庭 → 桟橋へ\n一気に降りられる近道だ\n（扉は内郭の側からだけ開く）"),
            new HintMessageBuilder.Spec(6f, -76f, "中庭の拠点は嵐が近いと守備隊が雷をまとう\n嵐の目が遠いうちに戦おう\n（空の暗い渦が目だ）"),
            new HintMessageBuilder.Spec(82f, -60f, "船渠の縁は海だ　海に落ちた敵は倒れる\n強攻撃・技・ガード崩しで\n敵を縁まで吹き飛ばそう"),
            new HintMessageBuilder.Spec(8f, -98f, "雷槍兵は嵐の目の下で帯電して速くなる\n触れると痺れるが　近くに雷が落ちると一撃で倒れる\n嵐の目が遠ければ、ふつうの敵だ"),
            new HintMessageBuilder.Spec(72f, -62f, "昇降機は横の避雷針で雷を呼ぶと動く\n台に乗って ↑ / G で上へ　一度動かせば上からも呼べる\n上の橋は内郭の東の入口へ続いている"),
            new HintMessageBuilder.Spec(-8f, -60f, "二刀の使徒は連撃が速い\n回避で間合いを取って、振り終わりを狙おう\n雷の道は横へ避ければ当たらない"),
            new HintMessageBuilder.Spec(90f, 8f, "灯台の頂まで登ると要塞の全体が地図に載る\n外階段を回り込んで上へ\n頂には宝箱もある"),
            // 嵐の祭壇（最後のボス）。堤道の門前の坂の上（祭壇の入口の霧の門の手前）。
            new HintMessageBuilder.Spec(-2.5f, 149f, "祭壇の主は嵐を呼ぶサメだ\n弱ると嵐が祭壇に居座り\n最後は甲板が沈む　高い島へ上がれ"),
            new HintMessageBuilder.Spec(2.5f, 152f, "祭壇の避雷針に雷が落ちる時\n近くにいるサメは痺れて倒れる\n誘い込んで、雷の瞬間に離れろ"),
            new HintMessageBuilder.Spec(-2.5f, 155f, "突進の跡には雷の道が残る\n水の中では背びれが近づいたら\n泡の輪から離れろ　島の上は届きにくい"),
        };

        [MenuItem("Tinker/Chapter5/Build Fortress Mechanisms")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FortressBuilder.ScenePath) { Debug.LogWarning("[FortressMechanismBuilder] 第 5 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ================================================================ 入口

        internal static void Build(Terrain terrain, int envLayer)
        {
            _terrain = terrain;
            _envLayer = envLayer < 0 ? 0 : envLayer;
            Physics.SyncTransforms();
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder);
            AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter5", "Mechanisms");

            _iron = AssetDatabase.LoadAssetAtPath<Material>(Mat + "FortressIron.mat");
            _glowRed = AssetDatabase.LoadAssetAtPath<Material>(Mat + "AncientGlowRed.mat");
            _glowCyan = AssetDatabase.LoadAssetAtPath<Material>(Mat + "AncientGlow.mat");
            _lightning = AssetDatabase.LoadAssetAtPath<Material>(Mat + "Lightning.mat");
            _stone = AssetDatabase.LoadAssetAtPath<Material>(Mat + "MarshProp.mat");
            _kit = new TempleKit(_stone, _envLayer, 5520) { MeshFolder = MeshFolder, Tint = StoneTint };

            // 建物の組み立て（FortressArchitecture）が作った細い電線の線は、足場つきの電線に置き換える。
            var oldCables = GameObject.Find("FortressArchitecture/Cables");
            if (oldCables != null) Object.DestroyImmediate(oldCables);

            var root = new GameObject(RootName).transform;
            var cfg = root.gameObject.AddComponent<FortressConfig>();
            var rods = Object.FindObjectsByType<FortressRodTower>(FindObjectsSortMode.None);
            System.Array.Sort(rods, (a, b) => string.CompareOrdinal(a.Id, b.Id));
            cfg.Rods = rods;
            // 仕掛けだけを組み直した時も、既存のサメ戦の呼び針を引き継ぐ。
            var arena = GameObject.Find("SharkArena");
            if (arena != null) cfg.Lures = arena.GetComponentsInChildren<FortressLureSpot>(true);

            BuildPassage(Group(root, "SecretPassage"), cfg, out var passageDoor);
            var cableList = new List<FortressCable>();
            foreach (var spec in Cables) cableList.Add(BuildCable(Group(root, "Cable_" + spec.Id), spec, rods));
            foreach (var spec in ShortcutCables)
            {
                var sc = BuildCable(Group(root, "Cable_" + spec.Id), spec, rods);
                sc.SetUnlockDoor("keep_pier");
                cableList.Add(sc);
            }
            cfg.Cables = cableList.ToArray();
            ExtendPlan(cfg);

            // 呼んだ雷で動く仕掛け：桟橋の門（最初に覚える）・暗渠の格子（同時に開く）・内郭の南門・隠し壁・封印・昇降機。
            var callRods = new List<FortressCallRod>();
            BuildPierGates(Group(root, "PierGate"), cfg);
            BuildKeepGate(Group(root, "KeepGate"), cfg);
            BuildHiddenRoom(Group(root, "HiddenRoom"), cfg, out var hiddenChest);
            BuildLift(Group(root, "Lift"), cfg);
            BuildVault(Group(root, "Vault"), cfg, out var vaultChest);
            // 雷を呼ぶ避雷針：どれも仕掛けのすぐ横（プレイヤーが来る側）。
            BuildCallRod(Group(root, "Call_Pier"), FortressPower.CallPier, "桟橋の門の避雷針", new Vector2(-3.5f, -172f), FortressLayout.PierY, callRods);
            BuildCallRod(Group(root, "Call_Keep"), FortressPower.CallKeep, "内郭の南門の避雷針", new Vector2(-5f, -17.5f), FortressLayout.KeepY, callRods);
            BuildCallRod(Group(root, "Call_Lift"), FortressPower.CallLift, "昇降機の避雷針", new Vector2(73.5f, -61f), FortressLayout.DockY, callRods);
            BuildCallRod(Group(root, "Call_Wall"), FortressPower.CallWall, "中庭の隠し壁の避雷針", new Vector2(-24f, -104f), FortressLayout.CourtyardY, callRods);
            BuildCallRod(Group(root, "Call_Vault"), FortressPower.CallVault, "宝物庫の封印の避雷針", new Vector2(-38.5f, 34.5f), FortressLayout.VaultY, callRods);
            cfg.CallRods = callRods.ToArray();
            BuildVista(Group(root, "Vista"), cfg);

            WireStorm(cfg);
            RegisterWithGameFlow(new[] { vaultChest, hiddenChest }, passageDoor);
            HintMessageBuilder.Build(Hints, 0.08f);
            RegisterInScope(cfg);

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = _envLayer;
            Physics.SyncTransforms();
            ClearDecor(cfg);
            ValidateCables(cfg);
            Debug.Log($"[FortressMechanismBuilder] 仕掛けを組みました（電線 {cfg.Cables.Length}・雷を呼ぶ避雷針 {callRods.Count}・避雷針 {rods.Length}）。");
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ================================================================ 地面の測り方・置き場所の探索

        static bool RayDown(float x, float z, float fromY, out RaycastHit hit)
            => Physics.Raycast(new Vector3(x, fromY, z), Vector3.down, out hit, 400f, ~0, QueryTriggerInteraction.Ignore);

        /// <summary>真上からの当たり判定で一番上の面の高さ（建物＋地形）。</summary>
        static float Top(float x, float z, float fromY = 130f)
        {
            if (RayDown(x, z, fromY, out var hit)) return hit.point.y;
            return _terrain != null ? _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.GetPosition().y : 0f;
        }

        static bool GroundOk(Vector2 p, float floorRef)
            => RayDown(p.x, p.y, floorRef + 8f, out var hit) && Mathf.Abs(hit.point.y - floorRef) <= 1.2f;

        static bool FootprintFree(Vector2 p, float floorRef, float half, float height)
        {
            var center = new Vector3(p.x, floorRef + 1.0f + height * 0.5f, p.y); // 坂で地面の端に触れないよう 1m 上から
            return !Physics.CheckBox(center, new Vector3(half, Mathf.Max(0.3f, height * 0.5f), half), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>置きたい場所の近く（輪を広げながら）で、床の高さが合い物とぶつからない所を探す。</summary>
        static Vector2 FindSpot(Vector2 want, float floorRef, float half, float height, string what)
        {
            foreach (float radius in new[] { 0f, 1.5f, 3f, 4.5f, 6f, 8f, 10f, 12f })
                for (int a = 0; a < (radius < 0.1f ? 1 : 8); a++)
                {
                    float ang = a * 45f * Mathf.Deg2Rad;
                    var p = want + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
                    if (GroundOk(p, floorRef) && FootprintFree(p, floorRef, half, height)) return p;
                }
            string why = GroundOk(want, floorRef) ? "物とぶつかる" : (RayDown(want.x, want.y, floorRef + 8f, out var h) ? $"床の高さが合わない（{h.point.y:0.0}・{h.collider.name}）" : "地面が無い");
            Debug.LogWarning($"[FortressMechanismBuilder] {what}：空いた平らな場所が見つかりません（{want}・床 {floorRef}・{why}）。指定の位置のまま置きます。");
            return want;
        }

        /// <summary>階段を置ける向き（上る向き）を、cableDir と逆（足場の後ろから上る）を優先して 8 方向から選ぶ。</summary>
        static Vector3 PickClimb(Vector2 center, float floorRef, float height, Vector3 preferred, float half, out float run, string what = "")
        {
            run = height / Mathf.Tan(30f * Mathf.Deg2Rad);
            var best = Vector3.zero;
            float bestDot = -2f;
            for (int a = 0; a < 8; a++)
            {
                float ang = a * 45f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var mid = center - new Vector2(dir.x, dir.z) * (half + run * 0.5f);
                var foot = center - new Vector2(dir.x, dir.z) * (half + run);
                if (!GroundOk(foot, floorRef) || !GroundOk(mid, floorRef) || !GroundOk(foot - new Vector2(dir.x, dir.z) * 1.5f, floorRef)) continue; // 下端の手前にも地面が要る（崖の縁・海側から始まる階段にしない）
                // 階段の箱（幅 2.6）が空いているか：進行方向に長い箱を、向きを合わせて調べる。
                var box = new Vector3(1.2f, height * 0.5f, Mathf.Max(0.5f, run * 0.5f - 0.5f));
                var rot = Quaternion.LookRotation(dir, Vector3.up);
                if (Physics.CheckBox(new Vector3(mid.x, floorRef + 1.0f + box.y, mid.y), new Vector3(box.x, box.y, box.z), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                float d = Vector3.Dot(dir, preferred);
                if (d > bestDot) { bestDot = d; best = dir; }
            }
            if (bestDot < -1.5f) { Debug.LogWarning($"[FortressMechanismBuilder] {what} の階段を置ける向きが見つかりません（{center}）。"); return preferred; }
            return best;
        }

        // ================================================================ 電線と足場

        static FortressCable BuildCable(Transform root, CableSpec spec, FortressRodTower[] rods)
        {
            // 向き（始点→終点）は置きたい位置から。ずらした後の位置で作り直す。
            Vector3 want = new Vector3(spec.E.x - spec.S.x, 0f, spec.E.y - spec.S.y).normalized;
            Vector2 s = FindSpot(spec.S, spec.SFloor, 2.2f, spec.SHeight + 1f, spec.Id + " の始点");
            Vector2 e = FindSpot(spec.E, spec.EFloor, 1.8f, 1.5f, spec.Id + " の終点");
            Vector3 dir = new Vector3(e.x - s.x, 0f, e.y - s.y).normalized;

            var start = Station(root, "Start", s, spec.SFloor, spec.SHeight, dir, true, out var stand);
            var end = Station(root, "End", e, spec.EFloor, 0f, dir, false, out _);

            var cable = root.gameObject.AddComponent<FortressCable>();
            var lineGo = new GameObject("Line");
            lineGo.transform.SetParent(root, false);
            var line = lineGo.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = _iron;
            line.widthMultiplier = 0.16f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.numCapVertices = 2;
            float horiz = Vector2.Distance(s, e);
            float sag = Mathf.Min(1.4f, horiz * 0.03f);
            const int n = 20;
            line.positionCount = n + 1;
            for (int i = 0; i <= n; i++) line.SetPosition(i, CableMath.PointOn(start.position, end.position, i / (float)n, sag));

            // 給電線：両端の足場の掛け金から、そのすぐ近くの電源の塔の先端へ（遠すぎる塔へは引かない）。
            var feeders = new List<LineRenderer>();
            foreach (var anchor in new[] { start, end })
                foreach (var rod in rods)
                {
                    if (rod.Id != spec.RodA && rod.Id != spec.RodB) continue;
                    if (Vector3.Distance(anchor.position, rod.Top) > 48f) continue;
                    var f = new GameObject("Feeder_" + rod.Id).AddComponent<LineRenderer>();
                    f.transform.SetParent(root, false);
                    f.useWorldSpace = true;
                    f.sharedMaterial = _iron;
                    f.widthMultiplier = 0.07f;
                    f.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    f.positionCount = 6;
                    for (int i = 0; i < 6; i++) f.SetPosition(i, CableMath.PointOn(anchor.position, rod.Top, i / 5f, 0.5f));
                    feeders.Add(f);
                    break;
                }
            cable.Configure(spec.Id, spec.Label, spec.RodA, spec.RodB, start, end, stand, line, feeders.ToArray(), _iron, _lightning, sag);
            return cable;
        }

        /// <summary>
        /// 足場 1 つ：高さ height の石の台（階段つき）の上に、門形の掛け金（鉄の柱 2 本＋横木）。anchor＝線の端（床＋3.2m の中央）。
        /// withStand＝電線を始める足場（立つ位置 stand を返す）。height 0 は台なしの地面の掛け金。
        /// </summary>
        static Transform Station(Transform root, string name, Vector2 pos, float floorRef, float height, Vector3 cableDir, bool withStand, out Transform stand)
        {
            var g = Group(root, name);
            float top = floorRef;
            if (height > 0.01f)
            {
                _kit.Platform(g, "Platform", new Vector3(pos.x, 0f, pos.y), new Vector2(4f, 4f), floorRef - 1.5f, floorRef + height, 0f, 0.2f);
                var climb = PickClimb(pos, floorRef, height, cableDir, 2f, out float run, root.name); // 階段は足場の後ろ（電線と逆側）から上る＝上る向きは電線の向き
                Vector3 foot = new Vector3(pos.x, floorRef, pos.y) - climb * (2f + run);
                // 足元は実際の地面の高さに合わせる（目安の床の高さとずれると下端に段差ができる）。
                float footY = Top(foot.x, foot.z, floorRef + 8f);
                if (Mathf.Abs(footY - floorRef) > 1.2f) footY = floorRef;
                foot.y = footY;
                _kit.Stairs(g, "Stairs", foot, climb, 2.4f, floorRef + height - footY, run, true);
                top = floorRef + height;
                _stairCount++;
            }
            Vector3 center = new Vector3(pos.x, top, pos.y);
            Vector3 side = Vector3.Cross(Vector3.up, cableDir).normalized;
            for (int k = -1; k <= 1; k += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "Post";
                post.transform.SetParent(g, false);
                post.transform.position = center + side * (1.5f * k) + Vector3.up * (ArchHeight * 0.5f);
                post.transform.localScale = new Vector3(0.28f, ArchHeight * 0.5f, 0.28f);
                post.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(post.GetComponent<Collider>());
            }
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Beam";
            beam.transform.SetParent(g, false);
            beam.transform.position = center + Vector3.up * ArchHeight;
            beam.transform.rotation = Quaternion.LookRotation(cableDir, Vector3.up) * Quaternion.Euler(0f, 0f, 90f);
            beam.transform.localScale = new Vector3(0.22f, 1.7f, 0.22f);
            beam.GetComponent<MeshRenderer>().sharedMaterial = _iron;
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = "HookGlow";
            glow.transform.SetParent(g, false);
            glow.transform.position = center + Vector3.up * ArchHeight;
            glow.transform.localScale = Vector3.one * 0.5f;
            glow.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            Object.DestroyImmediate(glow.GetComponent<Collider>());

            var anchor = new GameObject("Anchor").transform;
            anchor.SetParent(g, false);
            anchor.position = center + Vector3.up * ArchHeight;
            var st = new GameObject("Stand").transform;
            st.SetParent(g, false);
            st.position = center;
            stand = st;
            Physics.SyncTransforms();
            return anchor;
        }

        /// <summary>電線の計画データに、②で足した電線（崩れた堤）の行を足す（建物の組み立てが作った計画は上書きしない）。</summary>
        static void ExtendPlan(FortressConfig cfg)
        {
            var plan = AssetDatabase.LoadAssetAtPath<FortressCablePlan>("Assets/_Dev/Features/Fortress/Data/FortressCablePlan.asset");
            if (plan == null) return;
            var list = new List<FortressCablePlan.Cable>(plan.Cables);
            foreach (var c in cfg.Cables)
            {
                if (list.Exists(x => x.Id == c.Id)) continue;
                list.Add(new FortressCablePlan.Cable
                {
                    Id = c.Id, FromRod = c.RodA, ToRod = c.RodB, From = c.Start, To = c.End, HorizontalLength = c.HorizontalLength,
                    Drop = c.Start.y - c.End.y, Note = c.Label,
                });
            }
            plan.Cables = list.ToArray();
            EditorUtility.SetDirty(plan);
            cfg.Plan = plan;
        }

        // ================================================================ 内郭の南門（横の避雷針で雷を呼ぶと開く）

        static void BuildKeepGate(Transform root, FortressConfig cfg)
        {
            var c = FortressLayout.KeepCenter;
            float y = FortressLayout.KeepY;
            // 城壁の南の切れ目（250〜290°）の弦：x が ±9.9、z が中心から -29*sin(70°)＝約 -12.3。
            float z = c.z - 27.3f;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);
            visual.position = new Vector3(0f, y, z);
            const float width = 20.6f, height = 7f;
            // 鉄格子：縦棒 26 本＋上下の梁。
            for (int i = 0; i < 26; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "Bar";
                bar.transform.SetParent(visual, false);
                bar.transform.position = new Vector3(-width * 0.5f + 0.4f + i * (width - 0.8f) / 25f, y + height * 0.5f, z);
                bar.transform.localScale = new Vector3(0.22f, height, 0.22f);
                bar.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(bar.GetComponent<Collider>());
            }
            foreach (float by in new[] { 0.3f, height * 0.5f, height - 0.3f })
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = "Beam";
                beam.transform.SetParent(visual, false);
                beam.transform.position = new Vector3(0f, y + by, z);
                beam.transform.localScale = new Vector3(width, 0.45f, 0.5f);
                beam.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(beam.GetComponent<Collider>());
            }
            var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glow.name = "Seal";
            glow.transform.SetParent(visual, false);
            glow.transform.position = new Vector3(0f, y + height * 0.5f, z - 0.35f);
            glow.transform.localScale = new Vector3(0.3f, 3.2f, 0.12f);
            glow.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            var colGo = new GameObject("Blocker");
            colGo.transform.SetParent(visual, false);
            var box = colGo.AddComponent<BoxCollider>();
            colGo.transform.position = new Vector3(0f, y + height * 0.5f + 1f, z);
            box.size = new Vector3(width, height + 2f, 1f);

            var target = new GameObject("Showcase").transform;
            target.SetParent(root, false);
            target.position = new Vector3(0f, y + 4.5f, z);
            var barrier = root.gameObject.AddComponent<FortressBarrier>();
            barrier.Configure("keep_gate", FortressBarrierStyle.Rise, visual, new Collider[] { box }, 9f, target, "", 14f);
            cfg.KeepGate = barrier;
        }

        // ================================================================ 中庭の隠し部屋（横の避雷針の雷で壁が崩れる）

        static void BuildHiddenRoom(Transform root, FortressConfig cfg, out TreasureChest chest)
        {
            var c = FortressLayout.CourtyardCenter;
            float y = FortressLayout.CourtyardY;
            const float radius = 36.5f;
            // 壁の区画（FortressArchitecture の中庭の城壁の 213.75°〜225° を空けてある）と同じ弧を石の壁で塞ぐ。
            float a0 = 213.75f * Mathf.Deg2Rad, a1 = 225f * Mathf.Deg2Rad, am = 219.375f * Mathf.Deg2Rad;
            Vector3 p0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
            Vector3 p1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
            Vector3 outward = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);
            var wall = _kit.Wall(visual, "BreakableWall", p0, p1, y - 0.5f, 5.6f, 1.5f, 0f, 0);
            var cols = wall.GetComponentsInChildren<Collider>(true);
            var target = new GameObject("Showcase").transform;
            target.SetParent(root, false);
            target.position = (p0 + p1) * 0.5f + Vector3.up * (y + 2.5f);
            var barrier = root.gameObject.AddComponent<FortressBarrier>();
            barrier.Configure("hidden_wall", FortressBarrierStyle.Break, visual, cols, 0f, target, "", 10f);
            cfg.HiddenWall = barrier;

            // 壁の向こう（海側）の小部屋：石の床＋三方の壁＋屋根。
            Vector3 roomC = c + outward * 43.5f; roomC.y = 0f;
            float yaw = Quaternion.LookRotation(outward, Vector3.up).eulerAngles.y;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 fwd = outward;
            _kit.Platform(root, "RoomFloor", roomC, new Vector2(9f, 9f), -9f, y, yaw, 0.2f);
            float h = 4.4f;
            _kit.Wall(root, "RoomWall_Out", roomC + fwd * 4f - right * 4.5f, roomC + fwd * 4f + right * 4.5f, y, h, 1f, 0.1f, 0);
            _kit.Wall(root, "RoomWall_L", roomC - right * 4f - fwd * 4.5f, roomC - right * 4f + fwd * 4.5f, y, h, 1f, 0.1f, 0);
            _kit.Wall(root, "RoomWall_R", roomC + right * 4f - fwd * 4.5f, roomC + right * 4f + fwd * 4.5f, y, h, 1f, 0.1f, 0);
            _kit.Platform(root, "RoomRoof", roomC, new Vector2(9f, 9f), y + h, y + h + 0.8f, yaw, 0.2f);
            // 室内の灯り（暗い所の宝箱が見つかるように）。
            var lg = new GameObject("RoomLight");
            lg.transform.SetParent(root, false);
            lg.transform.position = roomC + Vector3.up * (y + 2.4f);
            var light = lg.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.7f, 0.4f); light.range = 9f; light.intensity = 1.6f; light.shadows = LightShadows.None;
            Physics.SyncTransforms();

            var ctx = new BossArenaBuilder.Ctx(_terrain, new System.Random(5521));
            chest = TreasureBuilder.BuildChest(ctx, root, "ch5_hidden_room", TreasureKind.Estus, new Vector3(roomC.x, y, roomC.z) + fwd * 1.5f,
                                               -fwd, TreasureBuilder.GoldMaterial(), _envLayer);
        }

        // ================================================================ 昇降機と高い桟道

        static void BuildLift(Transform root, FortressConfig cfg)
        {
            Vector3 shaft = FortressLayout.Hooks[3].pos; // (78, 3, -56)
            float y = FortressLayout.DockY;
            const float travel = 11f;
            float top = y + travel;
            // 動く床（上面が船渠の床と同じ高さ）。
            var pl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pl.name = "LiftPlatform";
            pl.transform.SetParent(root, false);
            pl.transform.position = new Vector3(shaft.x, y - 0.3f, shaft.z);
            pl.transform.localScale = new Vector3(4.4f, 0.6f, 4.4f);
            pl.GetComponent<MeshRenderer>().sharedMaterial = _iron;
            // 縁の光る線（赤＝止まっている目印）。
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rim.name = "Rim";
            rim.transform.SetParent(pl.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            rim.transform.localScale = new Vector3(1.02f, 0.06f, 1.02f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            Object.DestroyImmediate(rim.GetComponent<Collider>());
            // 縦穴の枠（既存の低い石の柱の上へ鉄の柱を伸ばす＝遠くから昇降機の高さが読める）。
            foreach (var o in new[] { new Vector2(-2.5f, -2.5f), new Vector2(2.5f, -2.5f), new Vector2(-2.5f, 2.5f), new Vector2(2.5f, 2.5f) })
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                m.name = "ShaftMast";
                m.transform.SetParent(root, false);
                m.transform.position = new Vector3(shaft.x + o.x, y + (travel + 3.4f) * 0.5f, shaft.z + o.y);
                m.transform.localScale = new Vector3(0.3f, (travel + 3.4f) * 0.5f, 0.3f);
                m.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(m.GetComponent<Collider>());
            }
            // 上の桟道：縦穴のすぐ北に高い台、そこから内郭の東の入口へ細い石の橋（長さ約 77m）。
            Vector3 galleryC = new Vector3(shaft.x, 0f, shaft.z + 5.1f);
            _kit.Platform(root, "LiftGallery", galleryC, new Vector2(4.6f, 5.6f), y, top, 0f, 0.2f);
            Vector3 from = new Vector3(shaft.x, 0f, shaft.z + 7.9f);
            Vector3 to = new Vector3(31f, 0f, 12f);
            Vector3 dirCat = (to - from); dirCat.y = 0f;
            float len = dirCat.magnitude;
            float yaw = Mathf.Atan2(dirCat.x, dirCat.z) * Mathf.Rad2Deg;
            Vector3 mid = (from + to) * 0.5f;
            _kit.Platform(root, "LiftCatwalk", mid, new Vector2(3.4f, len), top - 1.2f, top, yaw, 0.1f);
            // 橋の支柱（海から立つ石の柱を 14m おき）。
            Vector3 dn = dirCat.normalized;
            for (float t = 10f; t < len - 6f; t += 14f)
            {
                var pp = from + dn * t;
                _kit.Pillar(root, "CatwalkPier", new Vector3(pp.x, 0f, pp.z), -9f, top - 1.2f + 9f, 1.8f, false);
            }

            var bottom = new GameObject("BottomStand").transform;
            bottom.SetParent(root, false);
            bottom.position = new Vector3(shaft.x, y, shaft.z - 4.2f);
            var topStand = new GameObject("TopStand").transform;
            topStand.SetParent(root, false);
            topStand.position = new Vector3(shaft.x, top, shaft.z + 4.8f);
            var lift = root.gameObject.AddComponent<FortressLift>();
            lift.Configure(pl.transform, bottom, topStand, travel);
            cfg.Lift = lift;
            _liftPlatform = pl.transform;
            Physics.SyncTransforms();
        }

        static Transform _liftPlatform;

        // ================================================================ 呼び針・宝物庫

        /// <summary>
        /// 雷を呼ぶ避雷針 1 本（石の台＋鉄の針＋赤く脈打つ輪＋先端の玉）。置きたい場所の近くの空いた平らな所へ自動でずらす。
        /// 部品の位置（案内の距離・予告の円）は針の根元の子 Spot。
        /// </summary>
        static void BuildCallRod(Transform root, string id, string label, Vector2 want, float floorRef, List<FortressCallRod> list)
        {
            Vector2 p = FindSpot(want, floorRef, 1.6f, 6f, label);
            float y = Top(p.x, p.y, floorRef + 8f);
            _kit.Platform(root, "Base", new Vector3(p.x, 0f, p.y), new Vector2(2.6f, 2.6f), y - 1f, y + 0.45f, 0f, 0.2f);
            var needle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            needle.name = "Needle";
            needle.transform.SetParent(root, false);
            needle.transform.position = new Vector3(p.x, y + 0.45f + 2.7f, p.y);
            needle.transform.localScale = new Vector3(0.22f, 2.7f, 0.22f);
            needle.GetComponent<MeshRenderer>().sharedMaterial = _iron;
            Object.DestroyImmediate(needle.GetComponent<Collider>());
            var glows = new List<Renderer>();
            for (int i = 0; i < 3; i++)
            {
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "RodRing";
                ring.transform.SetParent(root, false);
                ring.transform.position = new Vector3(p.x, y + 1.3f + i * 1.2f, p.y);
                ring.transform.localScale = new Vector3(0.9f - i * 0.18f, 0.05f, 0.9f - i * 0.18f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
                Object.DestroyImmediate(ring.GetComponent<Collider>());
                glows.Add(ring.GetComponent<MeshRenderer>());
            }
            var tipGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tipGo.name = "Tip";
            tipGo.transform.SetParent(root, false);
            tipGo.transform.position = new Vector3(p.x, y + 6.0f, p.y);
            tipGo.transform.localScale = Vector3.one * 0.55f;
            tipGo.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            Object.DestroyImmediate(tipGo.GetComponent<Collider>());
            glows.Add(tipGo.GetComponent<MeshRenderer>());
            var lg = new GameObject("Light");
            lg.transform.SetParent(root, false);
            lg.transform.position = tipGo.transform.position;
            var light = lg.AddComponent<Light>();
            light.type = LightType.Point; light.range = 14f; light.intensity = 1.2f; light.shadows = LightShadows.None;
            var spotGo = new GameObject("Spot");
            spotGo.transform.SetParent(root, false);
            spotGo.transform.position = new Vector3(p.x, y, p.y);
            var rod = spotGo.AddComponent<FortressCallRod>();
            rod.Configure(id, label, tipGo.transform, glows.ToArray(), light);
            list.Add(rod);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// 鉄格子の門 1 つ（縦棒 ＋ 3 本の横梁 ＋ 赤い封印の光、BoxCollider の見えない壁）。side＝横幅の向き（水平の単位ベクトル）、
        /// floorY＝床の高さ。開くと上へ巻き上がる（FortressBarrier の Rise）。
        /// </summary>
        static FortressBarrier BuildGrate(Transform root, string id, Vector3 center, Vector3 side, float width, float height, float riseHeight, float colliderWidth)
        {
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(side, Vector3.up), Vector3.up); // 横幅方向が local X
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);
            visual.position = center;
            int bars = Mathf.Max(8, Mathf.RoundToInt(width * 1.25f));
            for (int i = 0; i < bars; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "Bar";
                bar.transform.SetParent(visual, false);
                bar.transform.position = center + side * (-width * 0.5f + 0.4f + i * (width - 0.8f) / (bars - 1)) + Vector3.up * (height * 0.5f);
                bar.transform.rotation = rot;
                bar.transform.localScale = new Vector3(0.22f, height, 0.22f);
                bar.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(bar.GetComponent<Collider>());
            }
            foreach (float by in new[] { 0.3f, height * 0.5f, height - 0.3f })
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = "Beam";
                beam.transform.SetParent(visual, false);
                beam.transform.position = center + Vector3.up * by;
                beam.transform.rotation = rot;
                beam.transform.localScale = new Vector3(width, 0.45f, 0.5f);
                beam.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                Object.DestroyImmediate(beam.GetComponent<Collider>());
            }
            var seal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seal.name = "Seal";
            seal.transform.SetParent(visual, false);
            seal.transform.position = center + Vector3.up * (height * 0.5f) - rot * Vector3.forward * 0.35f;
            seal.transform.rotation = rot;
            seal.transform.localScale = new Vector3(0.3f, Mathf.Min(3.2f, height * 0.6f), 0.12f);
            seal.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            Object.DestroyImmediate(seal.GetComponent<Collider>());
            var colGo = new GameObject("Blocker");
            colGo.transform.SetParent(visual, false);
            colGo.transform.SetPositionAndRotation(center + Vector3.up * (height * 0.5f + 1f), rot);
            var box = colGo.AddComponent<BoxCollider>();
            box.size = new Vector3(colliderWidth, height + 2f, 1f);
            var target = new GameObject("Showcase").transform;
            target.SetParent(root, false);
            target.position = center + Vector3.up * (height * 0.5f);
            var barrier = root.gameObject.AddComponent<FortressBarrier>();
            barrier.Configure(id, FortressBarrierStyle.Rise, visual, new Collider[] { box }, riseHeight, target, "", 12f);
            return barrier;
        }

        /// <summary>
        /// 桟橋の門：最初に覚える仕掛け。①堤道の入口（桟橋の門柱の塔のすぐ北）の鉄格子 ②暗渠の桟橋側の鉄格子（暗渠は砲台からの遠回りの道＝
        /// 堤道だけ塞ぐと素通りできるため）。1 本の避雷針（call_pier）で両方開く。
        /// </summary>
        static void BuildPierGates(Transform root, FortressConfig cfg)
        {
            var gates = new List<FortressBarrier>();
            // ①堤道：外海壁の堤道は (0,-172)→(5,-150) へ伸びる。z=-165.5 の道の中心 x は約 1.8。
            float gx = 2.4f, gz = -165.5f;
            float gy = Top(gx, gz, 30f);
            gates.Add(BuildGrate(Group(root, "Causeway"), "pier_gate", new Vector3(gx, gy, gz), Vector3.right, 10f, 6f, 8f, 11f));
            // ②暗渠：(-38,-170)→(-20,-179) の区間の中ほど。通路の幅 6・天井 4.5。
            Vector3 a = new Vector3(-38f, 0f, -170f), b = new Vector3(-20f, 0f, -179f);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = (b - a).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            gates.Add(BuildGrate(Group(root, "Culvert"), "pier_culvert_gate", new Vector3(mid.x, FortressLayout.CulvertY, mid.z), side, 5f, 4.2f, 6f, 6.6f));
            cfg.PierGates = gates.ToArray();
            Physics.SyncTransforms();
        }

        static void BuildVault(Transform root, FortressConfig cfg, out TreasureChest chest)
        {
            Vector3 c = FortressLayout.VaultCenter;
            float y = FortressLayout.VaultY;
                        // 周りの壁は建物の組み立て（FortressArchitecture.BuildSideIslets）が作ってある：四角い壁で、南の壁の真ん中（幅 4m）が入口。
            // 封印（燃える板）。切れ目の中央（東）に立てる。
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);
            Vector3 sealPos = c + new Vector3(0f, 0f, -6f); // 南の壁の入口
            visual.position = new Vector3(sealPos.x, y + 2.3f, sealPos.z); // 縮む時に板の中心を基準にする
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "SealPlate";
            plate.transform.SetParent(visual, false);
            plate.transform.position = new Vector3(sealPos.x, y + 2.3f, sealPos.z);
            plate.transform.localScale = new Vector3(4.3f, 4.6f, 0.6f);
            plate.GetComponent<MeshRenderer>().sharedMaterial = _glowRed;
            var box = plate.GetComponent<BoxCollider>();
            var target = new GameObject("Showcase").transform;
            target.SetParent(root, false);
            target.position = new Vector3(sealPos.x, y + 2.5f, sealPos.z);
            var barrier = root.gameObject.AddComponent<FortressBarrier>();
            barrier.Configure("vault_seal", FortressBarrierStyle.Burn, visual, new Collider[] { box }, 0f, target, "", 9f);
            cfg.VaultSeal = barrier;
            Physics.SyncTransforms();

            var ctx = new BossArenaBuilder.Ctx(_terrain, new System.Random(5522));
            chest = TreasureBuilder.BuildChest(ctx, root, "ch5_vault", TreasureKind.Vitality, new Vector3(c.x - 1f, Top(c.x - 1f, c.z, y + 8f), c.z),
                                               Vector3.right, TreasureBuilder.GoldMaterial(), _envLayer);
        }

        // ================================================================ 秘密の通路（内郭 → 桟橋）

        static void BuildPassage(Transform root, FortressConfig cfg, out ShortcutDoor door)
        {
            Vector3 c = FortressLayout.KeepCenter;
            float y = FortressLayout.KeepY;
            // 内郭の城壁の西の切れ目（FortressArchitecture が 170〜190° を空けてある）：弦の中央＝城壁の半径 29m。
            Vector3 doorPos = new Vector3(c.x - 28.6f, y, c.z);
            var ctx = new BossArenaBuilder.Ctx(_terrain, new System.Random(5524));
            door = ShortcutDoorBuilder.Build(ctx, root, doorPos, Vector3.right, 6f, "keep_pier", _envLayer);
            // 切れ目の残り（扉の両脇）を石の柱でふさぐ。
            foreach (int s in new[] { -1, 1 })
                _kit.Pillar(root, "DoorFlank", doorPos + new Vector3(0f, 0f, s * 4.3f), y - 0.5f, 6.5f, 1.8f, false);
            // 扉の外：海へ突き出た石のバルコニー。近道の電線の足場（階段つき）を置く広さ（北に 10m の階段の余白）。
            Vector3 balc = new Vector3(c.x - 36f, 0f, c.z + 1f);
            _kit.Platform(root, "PassageBalcony", balc, new Vector2(10f, 16f), -9f, y, 0f, 0.2f);
            cfg.PassageDoorId = "keep_pier";
            Physics.SyncTransforms();
        }

        // ================================================================ 灯台の見晴らし

        static void BuildVista(Transform root, FortressConfig cfg)
        {
            var hook = FortressLayout.Hooks[5].pos; // (100, 36, 12)
            var v = new GameObject("Vista").transform;
            v.SetParent(root, false);
            v.position = hook;
            cfg.Vista = v;
            // 頂の目印：光る輪（見晴らしに着いた印）。
            var mark = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mark.name = "VistaMark";
            mark.transform.SetParent(root, false);
            mark.transform.position = hook + Vector3.up * 0.05f;
            mark.transform.localScale = new Vector3(2.6f, 0.03f, 2.6f);
            mark.GetComponent<MeshRenderer>().sharedMaterial = _glowCyan;
            Object.DestroyImmediate(mark.GetComponent<Collider>());
        }

        // ================================================================ 嵐の部品・登録

        static void WireStorm(FortressConfig cfg)
        {
            cfg.Rain = Object.FindFirstObjectByType<StormRain>();
            cfg.Lightning = Object.FindFirstObjectByType<StormLightning>();
            if (cfg.Lightning != null)
            {
                var so = new SerializedObject(cfg.Lightning);
                cfg.Bolts = so.FindProperty("_bolts").objectReferenceValue as LightningBolts;
            }
            cfg.MapCenter = Vector2.zero;
            cfg.EyeCloudMaterial = CloudMaterial();
            cfg.SparkMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mat + "SparkParticle.mat");
            cfg.WarningMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mat + "GroundMarker.mat");
            var metals = new List<Transform>();
            if (_liftPlatform != null) metals.Add(_liftPlatform);
            cfg.MetalPoints = metals.ToArray();
            EditorUtility.SetDirty(cfg);
        }

        static Material CloudMaterial()
        {
            const string path = Mat + "StormCloud.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Tinker/StormCloud"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_Color", new Color(0.045f, 0.05f, 0.085f, 0.7f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static void RegisterWithGameFlow(TreasureChest[] chests, ShortcutDoor door)
        {
            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow == null) return;
            var so = new SerializedObject(flow);
            var list = new List<TreasureChest>();
            foreach (var c in chests) if (c != null) list.Add(c);
            var arr = so.FindProperty("_chests");
            arr.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            var doors = so.FindProperty("_doors");
            doors.arraySize = door != null ? 1 : 0;
            if (door != null) doors.GetArrayElementAtIndex(0).objectReferenceValue = door;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(flow);
        }

        static void RegisterInScope(FortressConfig cfg)
        {
            var scope = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerControllerScope>();
            if (scope == null) { Debug.LogWarning("[FortressMechanismBuilder] PlayerControllerScope が見つかりません。"); return; }
            var so = new SerializedObject(scope);
            so.FindProperty("_fortress").objectReferenceValue = cfg;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(scope);
        }

        // ================================================================ 確認

        /// <summary>
        /// 電線の通り道（ぶら下がった体）に触れる飾りの石柱（外海壁の縁の柱・折れた柱）は取り除く（飾りなので）。
        /// 建物の壁・床・塔などの本体には触らない＝そちらは ValidateCables が警告する。
        /// </summary>
        static void ClearDecor(FortressConfig cfg)
        {
            foreach (var c in cfg.Cables)
                for (int i = 2; i <= 38; i++)
                {
                    Vector3 p = c.PointAt(i / 40f);
                    foreach (var col in Physics.OverlapCapsule(p + Vector3.down * 0.4f, p + Vector3.down * 1.8f, 0.5f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var go = col.transform.parent != null ? col.transform.parent.gameObject : null; // 当たり判定は「Collider」という子に付いている
                        if (go != null && (go.name == "SeawallPost" || go.name == "CourtyardPillar")) { Object.DestroyImmediate(go); Physics.SyncTransforms(); }
                    }
                }
        }

        /// <summary>全部の電線で、ぶら下がった体（半径 0.3m・線の 0.3〜1.9m 下）が物に触れないか測って警告する。</summary>
        static void ValidateCables(FortressConfig cfg)
        {
            foreach (var c in cfg.Cables)
            {
                int hits = 0;
                float firstAt = -1f;
                string firstName = ""; Vector3 firstPos = default;
                for (int i = 2; i <= 38; i++)
                {
                    float f = i / 40f;
                    Vector3 p = c.PointAt(f);
                    var cols = Physics.OverlapCapsule(p + Vector3.down * 0.5f, p + Vector3.down * 1.7f, 0.32f, ~0, QueryTriggerInteraction.Ignore);
                    if (cols.Length > 0)
                    {
                        hits++;
                        if (firstAt < 0f) { firstAt = f; firstPos = p; firstName = cols[0].transform.parent != null ? cols[0].transform.parent.name + "/" + cols[0].name : cols[0].name; }
                    }
                }
                float horiz = c.HorizontalLength;
                string msg = $"[FortressMechanismBuilder] 電線 {c.Id}：水平 {horiz:0.#}m・落差 {c.Start.y - c.End.y:0.#}m・障害 {hits}" + (hits > 0 ? $"（最初は {firstAt:0.00} の所 {firstPos:0.#}：{firstName}）" : "");
                if (hits > 0 || c.Start.y <= c.End.y) Debug.LogWarning(msg); else Debug.Log(msg);
            }
        }
    }
}

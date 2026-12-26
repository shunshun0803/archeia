using System.Collections.Generic;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章⑤（仕上げ）で足す物を組み立てる（メニュー <c>Tinker/Chapter5/Build Fortress Extras</c>。FortressBuilder.Build の最後にも呼ばれる）。
    /// シーンの <c>FortressExtras</c> を作り直す：灯火台 3 基・宝箱 2 つ。物語（地名・語りかけ）と言伝もこのメニューで更新する。何度実行しても同じ結果。
    ///
    /// 【なぜ別の組み立てか】①〜④の組み立ては大きく、物の置き場所も複雑。⑤で足す物は「既存の物を壊さず、空いた所を探して置く」だけなので、
    ///   最後に重ねる形にした。置きたい場所は候補を並べ、床の高さが合って物とぶつからない所へ自動でずらす（<see cref="FindSpot"/>）。
    /// 【灯火台】最初の 4 基（桟橋・中庭・内郭・祭壇の手前）の間が遠い所へ：西の砲台・東の船渠・内郭の北（祭壇への長い堤道の手前）。
    ///   拠点の襲いかかる範囲（約 11〜14m）の外に置く。**配列の末尾へ足す**＝既存の番号（復活地点の保存）を変えない。
    /// 【宝箱】灯台の頂・東の岩棚・西の砲台の縁（削った寄り道の宝箱を主ルートの近くへ移した）。これで宝箱は 5 つ。
    /// 【近道の扉】内郭 → 桟橋の扉（keep_pier）と昇降機・電線が既に長い往復を短くしているので、新しい扉は足さない。
    /// </summary>
    public static class FortressExtrasBuilder
    {
        const string RootName = "FortressExtras";

        /// <summary>灯火台の候補（先頭が第一候補。ずらす時は輪を広げて探す）。名前・置きたい場所の候補・島の床の高さ。</summary>
        internal static readonly (string name, Vector2[] candidates, float floor)[] ExtraBonfires =
        {
            ("Bonfire_Battery", new[] { new Vector2(-72f, -42f), new Vector2(-76f, -36f), new Vector2(-70f, -46f) }, FortressLayout.BatteryY),
            ("Bonfire_Dock", new[] { new Vector2(74f, -76f), new Vector2(72f, -82f), new Vector2(76f, -66f) }, FortressLayout.DockY),
            ("Bonfire_KeepNorth", new[] { new Vector2(-9f, 36f), new Vector2(-12f, 34f), new Vector2(9f, 38f) }, FortressLayout.KeepY),
        };

        [MenuItem("Tinker/Chapter5/Build Fortress Extras")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FortressBuilder.ScenePath) { Debug.LogWarning("[FortressExtrasBuilder] 第 5 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            FortressBuilder.Stage();                                         // 物語（地名・語りかけ）
            HintMessageBuilder.Build(FortressMechanismBuilder.Hints, 0.08f); // 言伝（表に足した分）
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            if (terrain == null) { Debug.LogWarning("[FortressExtrasBuilder] 地形が見つかりません。"); return; }
            Physics.SyncTransforms();
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            Physics.SyncTransforms();
            var root = new GameObject(RootName).transform;
            int layer = envLayer < 0 ? 0 : envLayer;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(5560));

            // ---- 灯火台
            var bonfireRoot = new GameObject("Bonfires").transform;
            bonfireRoot.SetParent(root, false);
            var bonfires = new List<Bonfire>();
            foreach (var (name, cands, floor) in ExtraBonfires)
            {
                if (!FindSpot(cands, floor, 1.5f, 3f, out Vector3 p))
                {
                    Debug.LogWarning($"[FortressExtrasBuilder] 灯火台 {name} を置ける所が見つかりませんでした（候補 {cands[0]} の近く）。");
                    continue;
                }
                bonfires.Add(BonfireBuilder.BuildOne(ctx, bonfireRoot, name, p, layer));
            }

            // ---- 宝箱
            var chestRoot = new GameObject("Chests").transform;
            chestRoot.SetParent(root, false);
            var chests = new List<TreasureChest>();
            // 灯台の頂：見晴らしの輪のすぐ隣（頂の上面 5.9m 四方のうち、中心から 2m 北）。
            Vector3 lh = FortressLayout.Hooks[5].pos; // (100, 36, 12)
            AddChest(ctx, chestRoot, chests, "ch5_lighthouse_top", TreasureKind.Vitality,
                     new[] { new Vector2(lh.x, lh.z + 2f), new Vector2(lh.x, lh.z - 2f) }, lh.y, Vector3.back, layer, 0.4f);
            // 東の岩棚（船渠から小道を登った寄り道の奥）：気力の欠片。崩れた東の堤の先の宝箱（ch5_east_ledge）をここへ移した（保存の鍵は同じ）。
            Vector3 el = FortressLayout.EastLedgeCenter;
            AddChest(ctx, chestRoot, chests, "ch5_east_ledge", TreasureKind.Spirit,
                     new[] { new Vector2(el.x + 3f, el.z + 1f), new Vector2(el.x + 3f, el.z - 2f), new Vector2(el.x, el.z + 3f) },
                     FortressLayout.EastLedgeY, Vector3.left, layer, 1.5f);
            // 西の砲台の西の縁（海を睨む大砲の脇）：回復薬。削った西の見張り岩の宝箱（ch5_west_lookout）をここへ移した。
            Vector3 bc = FortressLayout.BatteryCenter;
            AddChest(ctx, chestRoot, chests, "ch5_west_lookout", TreasureKind.Estus,
                     new[] { new Vector2(bc.x - 16f, bc.z - 6f), new Vector2(bc.x - 15f, bc.z + 8f), new Vector2(bc.x - 13f, bc.z - 12f) },
                     FortressLayout.BatteryY, Vector3.right, layer, 1.5f);

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = layer;
            Physics.SyncTransforms();
            Register(bonfires, chests);
            Debug.Log($"[FortressExtrasBuilder] 灯火台 {bonfires.Count}・宝箱 {chests.Count} を足しました。");
        }

        // ================================================================ 置き場所の探索

        static bool RayDown(float x, float z, float fromY, out RaycastHit hit)
            => Physics.Raycast(new Vector3(x, fromY, z), Vector3.down, out hit, 400f, ~0, QueryTriggerInteraction.Ignore);

        /// <summary>
        /// 候補の近く（輪を広げながら）で、床の高さが floor に合い・平らで・物とぶつからない所を探す。
        /// half＝足元の半幅、height＝必要な空きの高さ。見つからなければ false。
        /// </summary>
        internal static bool FindSpot(Vector2[] candidates, float floor, float half, float height, out Vector3 spot)
        {
            foreach (var c in candidates)
                foreach (float r in new[] { 0f, 2f, 4f, 6f })
                {
                    int n = r <= 0f ? 1 : 8;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n;
                        var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                        if (!SpotOk(p, floor, half, height, out float y)) continue;
                        spot = new Vector3(p.x, y, p.y);
                        return true;
                    }
                }
            spot = default;
            return false;
        }

        static bool SpotOk(Vector2 p, float floor, float half, float height, out float y)
        {
            y = 0f;
            if (!RayDown(p.x, p.y, floor + 8f, out var hit) || Mathf.Abs(hit.point.y - floor) > 1.2f) return false;
            y = hit.point.y;
            // 四隅も同じ高さ（坂や縁にまたがない）。
            foreach (var o in new[] { new Vector2(half, half), new Vector2(-half, half), new Vector2(half, -half), new Vector2(-half, -half) })
                if (!RayDown(p.x + o.x, p.y + o.y, floor + 8f, out var h2) || Mathf.Abs(h2.point.y - y) > 0.6f) return false;
            // 1m 上から height の空きに何も無い（足元の床は含めない）。
            var center = new Vector3(p.x, y + 1.0f + height * 0.5f, p.y);
            return !Physics.CheckBox(center, new Vector3(half, Mathf.Max(0.3f, height * 0.5f), half), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        }

        static void AddChest(BossArenaBuilder.Ctx ctx, Transform root, List<TreasureChest> list, string id, TreasureKind kind,
                             Vector2[] candidates, float floor, Vector3 facing, int layer, float half)
        {
            if (!FindSpot(candidates, floor, half + 0.6f, 1.5f, out Vector3 p))
            {
                Debug.LogWarning($"[FortressExtrasBuilder] 宝箱 {id} を置ける所が見つかりませんでした（候補 {candidates[0]} の近く）。");
                return;
            }
            list.Add(TreasureBuilder.BuildChest(ctx, root, id, kind, p, facing, TreasureBuilder.GoldMaterial(), layer));
        }

        // ================================================================ 登録

        /// <summary>
        /// 灯火台・宝箱の一覧へ足す。前回の足し分は壊れた参照（null）になっているので詰めてから足す＝何度実行しても増えない。
        /// 既存の並びは変えない（灯火台の番号は復活地点の保存に使う）。
        /// </summary>
        static void Register(List<Bonfire> bonfires, List<TreasureChest> chests)
        {
            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                Append(so.FindProperty("_bonfires"), bonfires);
                Append(so.FindProperty("_chests"), chests);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flow);
            }
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                Append(so.FindProperty("_bonfires"), bonfires);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(nav);
            }
            WriteSafeSpots(flow);
        }

        /// <summary>
        /// 雷にプレイヤーを狙わせない場所（FortressConfig.SafeSpots）＝全部の灯火台＋ボスの霧の門。
        /// 休んでいる・門の前で待つ・復活した直後に、立っているだけで雷に削られ続けた（試遊で 2 回力尽きた）ため。
        /// </summary>
        static void WriteSafeSpots(GameFlowConfig flow)
        {
            var cfg = Object.FindFirstObjectByType<TinkerTinker.Fortress.FortressConfig>();
            if (cfg == null) return;
            var spots = new List<Transform>();
            if (flow != null) foreach (var b in flow.Bonfires) if (b != null) spots.Add(b.transform);
            foreach (var g in Object.FindObjectsByType<TinkerTinker.Boss.FogGate>(FindObjectsSortMode.None))
                if (g != null && g.transform.root.name == "SharkArena") spots.Add(g.transform);
            cfg.SafeSpots = spots.ToArray();
            EditorUtility.SetDirty(cfg);
            Debug.Log($"[FortressExtrasBuilder] 雷の安全な場所を {spots.Count} か所に設定しました。");
        }

        static void Append<T>(SerializedProperty array, List<T> add) where T : Object
        {
            if (array == null || !array.isArray) return;
            var keep = new List<Object>();
            for (int i = 0; i < array.arraySize; i++)
            {
                var o = array.GetArrayElementAtIndex(i).objectReferenceValue;
                if (o != null) keep.Add(o);
            }
            foreach (var a in add) if (a != null && !keep.Contains(a)) keep.Add(a);
            array.arraySize = keep.Count;
            for (int i = 0; i < keep.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
        }
    }
}

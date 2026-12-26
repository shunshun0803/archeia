using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 第 1 章の宝箱と 2 本目の近道（塔跡 → 平原の扉）を組み立てる。メニュー <c>Tinker/Field/Build Treasures</c>
    /// （Build Field Areas の中でも実行）。シーンの <c>ExplorationExtras</c> を作り直し、GameFlowConfig に宝箱と扉を登録する。
    ///
    /// 【宝箱の置き場所】本道から細い脇道を入った行き止まり（寄り道の奥）と、見張りの塔跡の崩れた塔の中。
    ///   「探すと見つかる」ダークソウルの探索のご褒美。中身は灯片（最大 HP・灯火の雫・最大気力が増える）。
    ///   ・森の奥（命の灯片）・岩場の奥（雫の灯片）・平原の高台（気の灯片）・塔の中（命の灯片）
    /// 【宝箱の形】古代の石の箱（石材を寸法指定で伸縮）＋金色に光る合わせ目と錠＋小さな灯り。蓋は後ろの辺を軸に開く。
    /// 【近道】塔跡から平原へ下りる道の、平原の側に扉。塔跡の側（上から下りてきた時）だけ開けられる＝開けると
    ///   灯火台（平原の北）から塔跡・遺跡へすぐ行ける。
    /// </summary>
    public static class TreasureBuilder
    {
        const string RootName = "ExplorationExtras";
        const string GoldGlowPath = "Assets/_Dev/ShaderLab/Materials/TreasureGlow.mat";
        static readonly Color GoldGlow = new Color(2.4f, 1.6f, 0.5f);

        /// <summary>宝箱の置き場所・向き（中身）。向きは箱の正面が向く方向（近づいて来る道の方）。</summary>
        internal static (string id, TreasureKind kind, Vector3 pos, Vector3 facing)[] Chests => new[]
        {
            ("forest_nook", TreasureKind.Vitality, ExplorationLayout.ForestNook, Vector3.right),
            ("gorge_nook", TreasureKind.Estus, ExplorationLayout.GorgeNook, Vector3.left),
            ("plain_nook", TreasureKind.Spirit, ExplorationLayout.PlainNook, new Vector3(-8f, 0f, -5f)),
            ("watchtower_tower", TreasureKind.Vitality, FieldPropScatter.WatchtowerTowerCenter,
             ExplorationLayout.WatchtowerCenter - FieldPropScatter.WatchtowerTowerCenter),
        };

        /// <summary>宝箱の周り（小物のばらまきで木や岩を置かない）。</summary>
        internal static bool IsReserved(Vector3 p, float margin)
        {
            foreach (var c in Chests)
            {
                Vector3 d = p - c.pos;
                d.y = 0f;
                if (d.magnitude < 2.5f + margin) return true;
            }
            return false;
        }

        [MenuItem("Tinker/Field/Build Treasures")]
        public static void BuildMenu()
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null || !BossArenaBuilder.KitAvailable()) { Debug.LogWarning("[TreasureBuilder] Terrain か ToonScapes が見つかりません。"); return; }
            Build(terrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(777));

            // 2 本目の近道の扉（塔跡の側から開く）。道の半幅 3m＋崖の縁を覆う幅。
            ShortcutDoorBuilder.Build(ctx, root, ctx.Ground(ExplorationLayout.WatchtowerShortcutDoor), ExplorationLayout.WatchtowerShortcutOpenSide,
                                      6.5f, "watchtower_shortcut", envLayer);

            var gold = GoldMaterial();
            var chests = new System.Collections.Generic.List<TreasureChest>();
            foreach (var c in Chests)
            {
                var chest = BuildChest(ctx, root, c.id, c.kind, ctx.Ground(c.pos), c.facing, gold, envLayer);
                if (chest != null) chests.Add(chest);
            }

            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                var arr = so.FindProperty("_chests");
                arr.arraySize = chests.Count;
                for (int i = 0; i < chests.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = chests[i];
                so.ApplyModifiedProperties();
            }
            Debug.Log($"[TreasureBuilder] 宝箱 {chests.Count} 個と塔跡の近道の扉を置きました。");
        }

        internal static Material GoldMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(GoldGlowPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Tinker/AncientGlow"));
                AssetDatabase.CreateAsset(mat, GoldGlowPath);
            }
            mat.SetFloat("_Mode", 0f);
            mat.SetColor("_Color", GoldGlow);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 宝箱 1 つ。原点で組んでから位置へ移す（+Z が正面）。寸法は幅 1.2・高さ 0.86（蓋込み）・奥行き 0.8m。
        /// </summary>
        internal static TreasureChest BuildChest(BossArenaBuilder.Ctx ctx, Transform parent, string id, TreasureKind kind, Vector3 position,
                                        Vector3 facing, Material gold, int envLayer)
        {
            const float w = 1.2f, h = 0.62f, d = 0.8f;
            var root = new GameObject("Chest_" + id).transform;
            root.SetParent(parent, true);

            // 箱（石）。少し大きめの台座の上に置く（地面の草に埋もれないように）。
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, new Vector3(0f, 0f, 0f), new Vector3(w + 0.5f, 0.14f, d + 0.5f), root);
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, new Vector3(0f, 0.14f, 0f), new Vector3(w, h, d), root);

            // 蓋：後ろの上の辺が回転の軸（ローカル x まわりに開く）。
            var lid = new GameObject("Lid").transform;
            lid.SetParent(root, false);
            lid.localPosition = new Vector3(0f, 0.14f + h, -d * 0.5f);
            ctx.SpawnFit(BossArenaBuilder.PillarBlock, new Vector3(0f, 0.14f + h, -d * 0.5f + (d + 0.06f) * 0.5f), new Vector3(w + 0.06f, 0.24f, d + 0.06f), lid);

            // 金色の光：箱の合わせ目（正面の横線）と蓋の錠（蓋と一緒に動く）。
            var glows = new[]
            {
                BossArenaBuilder.AddGlowStrip(root, new Vector3(0f, 0.14f + h - 0.04f, d * 0.5f + 0.015f), new Vector3(w * 0.85f, 0.05f, 0.03f)),
                BossArenaBuilder.AddGlowStrip(lid, new Vector3(0f, 0.14f + h + 0.1f, d * 0.5f + 0.045f), new Vector3(0.14f, 0.16f, 0.03f)),
            };
            foreach (var g in glows) BossArenaBuilder.SetupGlowRenderer(g, gold);

            // 小さな金色の灯り（暗い寄り道の奥でも見つけやすい）。
            var lightGo = new GameObject("ChestLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.3f, 0.5f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.42f);
            light.range = 5.5f;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;

            // 箱の当たり判定（乗り越えられない低い箱）。
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (0.14f + h + 0.24f) * 0.5f, 0f);
            box.size = new Vector3(w, 0.14f + h + 0.24f, d);

            facing.y = 0f;
            root.SetPositionAndRotation(position, Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward));
            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;

            var chest = root.gameObject.AddComponent<TreasureChest>();
            chest.Configure(id, kind, lid, glows, light);
            EditorUtility.SetDirty(chest);
            return chest;
        }
    }
}

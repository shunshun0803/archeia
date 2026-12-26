using System.Collections.Generic;
using TinkerTinker.Field.Editor;
using TinkerTinker.GameFlow;
using TinkerTinker.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Travel.EditorTools
{
    /// <summary>
    /// 拠点「灯守の祠」のシーンを組み立てる（メニュー <c>Tinker/Hub/Build Hub Scene</c>）。
    ///
    /// 【作り方】第 1 章のシーン（Dev.unity）を Hub.unity へ複製し、フィールド固有の物（地形・草・ボス・拠点・壁…）を消して、
    /// 夜空に浮かぶ石の祠を組む。プレイヤー・カメラ・HUD・音・演出などの仕組みは複製のまま使う
    /// （PlayerControllerScope は RegisterComponentInHierarchy で多くの部品を探すので、要る物は中身を空にして残す：
    ///  雑魚の群れの設定は種類を空に＝湧かない、チュートリアルは無効、地図は出さない）。
    /// 祠：中央に大きな灯火台、周りに 6 つの渡りの門（第 1 章〜第 6 章）。まだ作っていない章の門は行き先が空＝「まだ渡れない」。
    /// 最後に第 1 章のシーンへ「祠へ戻る門」を足す（第 1 章を祓うまでは閉じている＝チュートリアルを飛ばせない）。
    ///
    /// 何度実行してもよい：Hub.unity が既にあれば複製はせず、祠の組み物（HubShrine）だけ作り直す。
    /// </summary>
    public static class HubBuilder
    {
        public const string HubScenePath = "Assets/_Dev/Scenes/Hub.unity";
        public const string Chapter1ScenePath = "Assets/_Dev/Scenes/Dev.unity";
        const string HubStagePath = "Assets/_Dev/Features/Story/Data/Hub_Shrine.asset";
        const string Chapter1StagePath = "Assets/_Dev/Features/Story/Data/Chapter1_EmberPlain.asset";
        const string ShrineRoot = "HubShrine";
        const string ReturnGateName = "ReturnGate_Hub";

        /// <summary>6 つの門：(章の名前, 地方, 行き先のシーン, 渡るために祓っておく地方)。行き先が空の章はまだ作っていない。</summary>
        static readonly (string label, string region, string scene, string required)[] Gates =
        {
            ("第一章　灯の草原", "ch1", Chapter1ScenePath, ""),
            ("第二章　水没した港", "ch2", TinkerTinker.Field.Editor.Harbor.HarborBuilder.ScenePath, "ch1"),
            ("第三章　霧の湿地", "ch3", TinkerTinker.Field.Editor.Marsh.MarshBuilder.ScenePath, "ch2"),
            ("第四章　密林の寺院", "ch4", TinkerTinker.Field.Editor.Jungle.JungleBuilder.ScenePath, "ch3"),
            ("第五章　嵐の海上要塞", "ch5", TinkerTinker.Field.Editor.Fortress.FortressBuilder.ScenePath, "ch4"),
            ("第六章　溶岩の火山炉", "ch6", TinkerTinker.Field.Editor.Volcano.VolcanoBuilder.ScenePath, "ch5"),
        };

        const float FloorDiameter = 36f;
        const float GateRingRadius = 13.5f;
        const float BoundsRadius = 17.5f;

        /// <summary>フィールド固有で、祠では消す物（シーンの直下の名前）。</summary>
        static readonly string[] StripNames =
        {
            "Plane", "Humanoid_Fe_Sword_Shield", "FieldTerrain", "GrassField", "Boss_SciFiDragon", "BossArena",
            "FieldBounds", "BaseCamps", "FieldProps", "General_Varga",
        };

        [MenuItem("Tinker/Hub/Build Hub Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(HubScenePath) == null;
            if (fresh && !AssetDatabase.CopyAsset(Chapter1ScenePath, HubScenePath))
            {
                Debug.LogError("[HubBuilder] 第 1 章のシーンを複製できませんでした。");
                return;
            }
            var scene = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            if (fresh) Strip();
            BuildShrine();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 第 1 章へ「祠へ戻る門」と、結末のあとの行き先（祠）を足す。
            var ch1 = EditorSceneManager.OpenScene(Chapter1ScenePath, OpenSceneMode.Single);
            AddReturnGate();
            ConfigureChapter1Story();
            EditorSceneManager.MarkSceneDirty(ch1);
            EditorSceneManager.SaveScene(ch1);

            AddToBuildSettings(Chapter1ScenePath, HubScenePath);
            Debug.Log("[HubBuilder] 灯守の祠（Hub.unity）を組み立て、第 1 章に祠へ戻る門を足しました。");
        }

        // ---------------------------------------------------------------- フィールドの物を消す

        static void Strip()
        {
            foreach (var name in StripNames)
            {
                var go = GameObject.Find(name);
                if (go != null) Object.DestroyImmediate(go);
            }
            // 非表示の物は GameObject.Find で見つからないので、直下を名前で探して消す。
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (System.Array.IndexOf(StripNames, root.name) >= 0) Object.DestroyImmediate(root);

            // 灯火台は祠の 1 基だけにする（組み物の中で作り直す）。
            var bonfires = GameObject.Find("Bonfires");
            if (bonfires != null) Object.DestroyImmediate(bonfires);

            // チュートリアル：部品は残して無効（PlayerControllerScope が探すため）。中の組み物は消す。
            var start = Object.FindFirstObjectByType<TinkerTinker.Tutorial.TutorialArea>();
            if (start != null)
            {
                for (int i = start.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(start.transform.GetChild(i).gameObject);
                var so = new SerializedObject(start);
                so.FindProperty("_tutorialEnabled").boolValue = false;
                so.FindProperty("_exitGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                start.transform.position = new Vector3(0f, -200f, 0f); // 祠の外（プレイヤーは中にいない＝チュートリアルを飛ばす）
            }

            // 雑魚の群れ：種類と拠点を空に＝湧かない（設定の部品は残す）。
            var horde = Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>();
            if (horde != null)
            {
                var so = new SerializedObject(horde);
                so.FindProperty("_variants").arraySize = 0;
                so.FindProperty("_bases").arraySize = 0;
                so.FindProperty("_prefab").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 道しるべ：地図を出さず、フィールドの物の参照を外す。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                so.FindProperty("_showMap").boolValue = false;
                so.FindProperty("_hasPlain").boolValue = false; // 「平原」を指さない
                so.FindProperty("_bases").arraySize = 0;
                so.FindProperty("_bonfires").arraySize = 0;
                so.FindProperty("_general").objectReferenceValue = null;
                so.FindProperty("_bossGate").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 物語：祠のデータ（あらすじ無し、入った時に「灯守の祠」）。
            var stageConfig = Object.FindFirstObjectByType<StageConfig>();
            if (stageConfig != null)
            {
                var so = new SerializedObject(stageConfig);
                so.FindProperty("_stage").objectReferenceValue = HubStage();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // プレイヤーは灯火台の南に、北（灯火台）を向いて立つ。
            var player = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            if (player != null) player.transform.SetPositionAndRotation(new Vector3(0f, 0.1f, -5f), Quaternion.identity);
        }

        static StageDefinition HubStage()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(HubStagePath);
            bool created = s == null;
            if (created) s = ScriptableObject.CreateInstance<StageDefinition>();
            s.RegionId = "hub";
            s.ChapterLabel = "";
            s.Title = "";
            s.OpeningLines = System.Array.Empty<string>();
            s.Areas = new[] { new StoryArea { Name = "灯守の祠", Subtitle = "古の灯火が眠る場所", Center = Vector3.zero, Radius = 30f } };
            s.ClearTitle = "";
            s.EndingLines = System.Array.Empty<string>();
            if (created) AssetDatabase.CreateAsset(s, HubStagePath);
            else EditorUtility.SetDirty(s);
            return s;
        }

        // ---------------------------------------------------------------- 祠

        static void BuildShrine()
        {
            var old = GameObject.Find(ShrineRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(ShrineRoot).transform;
            int envLayer = BossArenaBuilder.EnsureLayer("Environment");
            var ctx = new BossArenaBuilder.Ctx(null, new System.Random(11));
            var glows = new List<Renderer>();

            // 床：丸い石畳を 3 段に重ねて、下へ行くほど小さく＝夜空に浮かぶ島の土台。
            float[] tiers = { FloorDiameter, FloorDiameter * 0.78f, FloorDiameter * 0.5f };
            for (int i = 0; i < tiers.Length; i++)
            {
                var tier = ctx.SpawnByWidth(BossArenaBuilder.Kit + "TSI_Round_Stone_Floor_01A", new Vector3(0f, -1.6f * i, 0f), tiers[i], root);
                if (tier != null) tier.name = "Floor" + i;
            }
            // 歩ける床（見えない円柱。丸い石畳のモデルに当たり判定が無い物があるため自前で持つ）。
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "Ground";
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(root, true);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(FloorDiameter, 0.5f, FloorDiameter); // 円柱は高さ 2 なので上面が y=0
            var mc = ground.AddComponent<MeshCollider>();
            mc.sharedMesh = ground.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(ground.GetComponent<MeshRenderer>());

            // 床の回路（光る円盤）。
            var circuit = GameObject.CreatePrimitive(PrimitiveType.Quad);
            circuit.name = "FloorCircuit";
            Object.DestroyImmediate(circuit.GetComponent<MeshCollider>());
            circuit.transform.SetParent(root, true);
            circuit.transform.SetPositionAndRotation(new Vector3(0f, 0.06f, 0f), Quaternion.Euler(90f, 0f, 0f));
            circuit.transform.localScale = new Vector3(FloorDiameter * 0.92f, FloorDiameter * 0.92f, 1f);
            BossArenaBuilder.SetupGlowRenderer(circuit.GetComponent<MeshRenderer>(), BossArenaBuilder.GlowMaterial(BossArenaBuilder.CircuitMaterialPath, 1f));

            // 中央の大きな灯火台（古代の灯火）。
            var bonfireRoot = new GameObject("Bonfires").transform;
            bonfireRoot.SetParent(root, true); // 作り直しで祠ごと消えるように
            var bonfire = BonfireBuilder.BuildOne(ctx, bonfireRoot, "Bonfire_Shrine", Vector3.zero, envLayer);
            bonfire.transform.localScale = Vector3.one * 1.6f;

            // 6 つの渡りの門：北（第 1 章）から時計回りに、祠の中心を向けて並べる。
            var gates = new List<TravelGate>();
            for (int i = 0; i < Gates.Length; i++)
            {
                float deg = 90f - i * 60f;
                float a = deg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                gates.Add(BuildGateAt(ctx, root, dir * GateRingRadius, -dir, Gates[i].label, Gates[i].scene, Gates[i].region, Gates[i].required, glows));
            }
            // 門と門の間にオベリスク（光の溝入りの石柱）。
            for (int i = 0; i < Gates.Length; i++)
            {
                float a = (90f - i * 60f - 30f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (GateRingRadius + 1.5f);
                glows.Add(BossArenaBuilder.BuildObelisk(ctx, root, p, 4.5f));
                BossArenaBuilder.AddLanternLight(root, p + Vector3.up * 3f);
            }

            // 見えない壁（祠の縁から落ちないように）。
            int boundsLayer = BossArenaBuilder.EnsureLayer("Bounds");
            var bounds = new GameObject("ShrineBounds").transform;
            bounds.SetParent(root, true);
            int count = 40;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var wall = new GameObject("Wall");
                wall.transform.SetParent(bounds, true);
                wall.transform.SetPositionAndRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * BoundsRadius + Vector3.up * 3f,
                                                      Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))));
                var box = wall.AddComponent<BoxCollider>();
                box.size = new Vector3(2f * Mathf.PI * BoundsRadius / count + 0.4f, 6f, 0.6f);
                if (boundsLayer >= 0) wall.layer = boundsLayer;
            }

            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.gameObject.layer == 0) t.gameObject.layer = envLayer;

            // 灯火台と門を 1 周の流れに登録する。
            var config = Object.FindFirstObjectByType<GameFlowConfig>();
            if (config != null)
            {
                var so = new SerializedObject(config);
                var b = so.FindProperty("_bonfires");
                b.arraySize = 1;
                b.GetArrayElementAtIndex(0).objectReferenceValue = bonfire;
                var g = so.FindProperty("_gates");
                g.arraySize = gates.Count;
                for (int i = 0; i < gates.Count; i++) g.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// 門を 1 つ作る：石の門（柱 2 本＋梁）と間の障壁を原点で組み、position へ移して障壁の面を facing へ向ける。
        /// 障壁は TravelGate が色と濃さを決める（ボス部屋の FogGate の部品と当たり判定は外す）。
        /// </summary>
        internal static TravelGate BuildGateAt(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 position, Vector3 facing,
                                               string label, string scene, string region, string requiredCleared, List<Renderer> glows)
        {
            var gateRoot = new GameObject("TravelGate_" + region).transform;
            gateRoot.SetParent(parent, true);
            var fog = BossArenaBuilder.BuildGate(ctx, gateRoot, Vector3.zero, 3.2f, 4.2f, glows);
            var veil = fog.GetComponent<Renderer>();
            Object.DestroyImmediate(fog.GetComponent<BoxCollider>());
            Object.DestroyImmediate(fog);
            // BuildGate は門の面が Z（南北に通る）向き。Z を facing へ向ける。
            gateRoot.SetPositionAndRotation(position, Quaternion.LookRotation(facing, Vector3.up));
            var gate = gateRoot.gameObject.AddComponent<TravelGate>();
            gate.Configure(label, scene, region, requiredCleared, veil);
            return gate;
        }

        // ---------------------------------------------------------------- 第 1 章

        /// <summary>第 1 章の中庭に「祠へ戻る門」を足す（第 1 章を祓うまで閉じている）。</summary>
        static void AddReturnGate()
        {
            var old = GameObject.Find(ReturnGateName);
            if (old != null) Object.DestroyImmediate(old);
            var terrain = Terrain.activeTerrain;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(13));
            var root = new GameObject(ReturnGateName).transform;
            // 中庭の西寄り（灯火台は南東）。門の面を中庭の中心へ向ける。
            Vector3 center = new Vector3(0f, 0f, -74f);
            Vector3 p = new Vector3(-11f, 0f, -80f);
            if (terrain != null) p = ctx.Ground(p);
            Vector3 facing = center - p; facing.y = 0f;
            var gate = BuildGateAt(ctx, root, p, facing.normalized, "灯守の祠", HubScenePath, "hub", "ch1", new List<Renderer>());
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer >= 0) foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;

            var config = Object.FindFirstObjectByType<GameFlowConfig>();
            if (config != null)
            {
                var so = new SerializedObject(config);
                var g = so.FindProperty("_gates");
                g.arraySize = 1;
                g.GetArrayElementAtIndex(0).objectReferenceValue = gate;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>第 1 章の物語：地方の名前と、結末のあとの行き先（祠）。</summary>
        static void ConfigureChapter1Story()
        {
            var s = AssetDatabase.LoadAssetAtPath<StageDefinition>(Chapter1StagePath);
            if (s == null) return;
            s.RegionId = "ch1";
            s.NextScenePath = HubScenePath;
            // 結末の最後の行：続きは祠から。
            if (s.EndingLines.Length > 0 && s.EndingLines[s.EndingLines.Length - 1].StartsWith("（"))
                s.EndingLines[s.EndingLines.Length - 1] = "灯守は、古の灯火が眠る祠へと向かう。";
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
        }

        static void AddToBuildSettings(params string[] paths)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var path in paths)
            {
                if (list.Exists(s => s.path == path)) continue;
                list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}

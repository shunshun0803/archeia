using System.Collections.Generic;
using TinkerTinker.Grunt;
using TinkerTinker.Temple;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」③：雑魚の群れ・4 つの拠点（封印の拠点）・封石・刀の武将。
    /// 密林の組み立て（JungleBuilder）の中で、寺院の建物・機構の後、景色の前に呼ぶ（封石の置き場所を建物の当たり判定で測り、
    /// 景色は拠点の周りを空けるため）。メニュー <c>Tinker/Chapter4/Build Jungle Encounters</c>。
    ///
    /// 【封印の拠点】どの拠点も楔が封印に守られていて、倒しても数えない（BaseCampRule.SealGuarded）。
    ///   拠点を見下ろす**高い所**（遺跡の高い基壇・西の廃塔の 1 段目・僧院の屋根・外回廊の屋根）にある封石を解くと普通の拠点になる
    ///   ＝寺院を立体的に登らせる理由（第 2 章の潮・第 3 章の霧と同じく、章の仕掛けを戦いに通す）。
    /// 【群れ】散らばる遺跡で動き出す。剣兵 4 : 盾兵 2 : 射手 2.5 : 重装兵 1.2（射手を多め＝高い所から撃たれる）。
    ///   全体を第 3 章よりさらに重く（HP 1.6 倍・攻撃 1.4 倍・隙 0.78 倍）＝「広く難しく」。
    /// 【武将】静刃将シラヌイ（刀・居合の構え）。拠点を 2 つ制圧すると散らばる遺跡へ跳び降りてくる。
    /// </summary>
    internal static class JungleEncounterBuilder
    {
        const float GruntHp = 1.6f, GruntDamage = 1.4f, GruntRecovery = 0.78f;
        const string ExtrasRoot = "JungleSeals";

        /// <summary>拠点と、その封石を置く所（x, z。高さは当たり判定の一番上の面を測る）。</summary>
        internal static readonly (BaseCampBuilder.CampSpec camp, Vector2 seal, string commander, float commanderHp)[] Camps =
        {
            (new BaseCampBuilder.CampSpec { Name = "遺跡の拠点", Position = new Vector3(18f, 0f, -66f), Seed = 401, GarrisonSize = 8, KillsToCommander = 10 },
             new Vector2(43.5f, -46.5f), "", 1.4f),          // 封石＝高さの違う 2 つの基壇の高い方（根の坂で登る）
            (new BaseCampBuilder.CampSpec { Name = "廃塔の拠点", Position = new Vector3(-92f, 0f, -72f), Seed = 402, GarrisonSize = 9, KillsToCommander = 11 },
             new Vector2(-127f, -35.5f), "重装兵", 3f),       // 封石＝西の廃塔の 1 段目の北西の角（塔を回り込む途中）
            (new BaseCampBuilder.CampSpec { Name = "僧院の拠点", Position = new Vector3(112f, 0f, -70f), Seed = 403, GarrisonSize = 9, KillsToCommander = 11 },
             new Vector2(128f, -79f), "", 1.6f),             // 封石＝大伽藍の屋根の上（北の根の坂から。中の拠点は天窓の真下）
            (new BaseCampBuilder.CampSpec { Name = "中庭の拠点", Position = new Vector3(-52f, 0f, 100f), Seed = 404, GarrisonSize = 10, KillsToCommander = 12 },
             new Vector2(-62f, 150f), "重装兵", 3.5f),        // 封石＝外回廊の北西の角の屋根（根の坂 → 屋根伝い）
        };

        /// <summary>武将が降りてくる所：散らばる遺跡の真ん中（参道の東脇）。</summary>
        static readonly Vector3 GeneralSpawn = new Vector3(4f, 0f, -50f);

        [MenuItem("Tinker/Chapter4/Build Jungle Encounters")]
        static void BuildMenu()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (scene.path != JungleBuilder.ScenePath) { Debug.LogWarning("[JungleEncounterBuilder] 第 4 章のシーンを開いてから実行してください。"); return; }
            Build(BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        /// <summary>景色（JungleScenery）が木を立てない所：拠点の周り。</summary>
        internal static bool IsReserved(Vector3 p, float margin)
        {
            foreach (var c in Camps)
                if (new Vector2(p.x - c.camp.Position.x, p.z - c.camp.Position.z).magnitude < 12f + margin) return true;
            return new Vector2(p.x - GeneralSpawn.x, p.z - GeneralSpawn.z).magnitude < 8f + margin;
        }

        public static void Build(int envLayer)
        {
            Physics.SyncTransforms();
            var specs = new BaseCampBuilder.CampSpec[Camps.Length];
            for (int i = 0; i < Camps.Length; i++) specs[i] = Camps[i].camp;
            var camps = BaseCampBuilder.Build(specs);

            // ---- 封石（高い所の機構）を置いて、拠点に結び付ける。
            var old = GameObject.Find(ExtrasRoot);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(ExtrasRoot).transform;
            var seals = new List<TempleMechanism>();
            for (int i = 0; i < camps.Length; i++)
            {
                var (spec, sp, commander, hp) = Camps[i];
                Vector3 top = TopSurface(sp.x, sp.y, envLayer);
                var seal = TempleMechanismBuilder.BuildSeal(root, "camp" + i, spec.Name, top, envLayer);
                seals.Add(seal);
                var cso = new SerializedObject(camps[i]);
                cso.FindProperty("_rule").enumValueIndex = (int)BaseCampRule.SealGuarded;
                cso.FindProperty("_tideVariant").stringValue = ""; // 守られている間もふつうの顔ぶれ
                cso.FindProperty("_seal").objectReferenceValue = seal;
                cso.FindProperty("_commanderVariant").stringValue = commander;
                cso.FindProperty("_commanderHpScale").floatValue = hp;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }
            RegisterSeals(seals);

            // ---- 雑魚の群れ。
            var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (horde == null) { Debug.LogWarning("[JungleEncounterBuilder] GruntHordeConfig がありません。"); return; }
            var soldier = Load("GruntSoldier");
            if (soldier == null) { Debug.LogWarning("[JungleEncounterBuilder] 雑魚のプレハブがありません（Tinker/Grunt/Build Variants を先に）。"); return; }
            static GruntSettings Hard(GruntSettings s) => s.Harder(GruntHp, GruntDamage, GruntRecovery);
            var variants = new List<GruntVariant>
            {
                new GruntVariant { Name = "剣兵", Prefab = soldier, Settings = Hard(GruntSettings.Default), PoolSize = 26, MaxAlive = 16, Weight = 4f },
            };
            void Add(string prefab, string name, GruntSettings s, int pool, int max, float weight, bool bar = false)
            {
                var p = Load(prefab);
                if (p != null) variants.Add(new GruntVariant { Name = name, Prefab = p, Settings = Hard(s), PoolSize = pool, MaxAlive = max, Weight = weight, ShowHealthBar = bar });
            }
            Add("GruntShield", "盾兵", GruntSettings.Shield, 10, 6, 2f);
            Add("GruntArcher", "射手", GruntSettings.Archer, 10, 6, 2.5f);
            Add("GruntHeavy", "重装兵", GruntSettings.Heavy, 7, 4, 1.2f, true);
            var captain = Load("GruntCaptain");
            if (captain != null)
                variants.Add(new GruntVariant { Name = "隊長", Prefab = captain, Settings = Hard(GruntSettings.Captain), PoolSize = 4, MaxAlive = 4, Weight = 0f, ShowHealthBar = true, Commander = true });
            horde.SetVariants(variants.ToArray());
            horde.SetBases(camps);

            var so = new SerializedObject(horde);
            Vector3 c = JungleLayout.RuinFieldCenter;
            so.FindProperty("_fog").objectReferenceValue = null;
            so.FindProperty("_spawnCenter").vector3Value = new Vector3(c.x, 0f, c.z - 5f);
            so.FindProperty("_spawnRadius").floatValue = 34f;
            so.FindProperty("_activationRadius").floatValue = 62f; // 小寺院を抜けて散らばる遺跡に入った所で動き出す
            so.FindProperty("_leashRadius").floatValue = 80f;
            so.FindProperty("_minSpawnDistance").floatValue = 14f;
            so.FindProperty("_fieldMaxAlive").intValue = 8;
            so.FindProperty("_maxAlive").intValue = 32;
            so.FindProperty("_initialWave").intValue = 10;
            so.FindProperty("_killQuota").intValue = 0;
            so.FindProperty("_maxAttackers").intValue = 3;
            so.FindProperty("_maxShooters").intValue = 2;
            so.FindProperty("_grantInterval").floatValue = 0.7f;
            so.FindProperty("_shooterGrantInterval").floatValue = 1.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(horde);
            TinkerTinker.Grunt.EditorTools.HordeDensity.ApplyToActiveScene(); // 群れの濃さ（同時の数・守備隊）は章ごとの表で上書き

            // 道しるべ：拠点を地図・画面の端の矢印に（見つけてから出る）。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var nso = new SerializedObject(nav);
                var arr = nso.FindProperty("_bases");
                arr.arraySize = camps.Length;
                for (int i = 0; i < camps.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = camps[i];
                nso.ApplyModifiedPropertiesWithoutUndo();
            }
            Debug.Log($"[JungleEncounterBuilder] 封印の拠点 {camps.Length}・封石 {seals.Count}・雑魚の種類 {variants.Count} を設定しました。");
            BuildGeneral();
            // 拠点の外の部隊（道・屋根・基壇・塔・石橋の見張り）と武将の親衛隊（武将を組んだ後に結びつける）。
            Physics.SyncTransforms();
            SquadBuilder.Build(SquadBuilder.Chapter4, null, SquadBuilder.Chapter4GeneralGuard);
        }

        /// <summary>(x, z) の真上から下へ当たり判定を調べ、一番上の面（建物・地形）を返す。</summary>
        static Vector3 TopSurface(float x, float z, int envLayer)
        {
            var origin = new Vector3(x, 80f, z);
            int mask = (envLayer >= 0 ? 1 << envLayer : 0) | 1; // Environment＋Default（地形）
            if (Physics.Raycast(origin, Vector3.down, out var hit, 120f, mask, QueryTriggerInteraction.Ignore)) return hit.point;
            var t = Terrain.activeTerrain;
            return new Vector3(x, t != null ? t.SampleHeight(origin) + t.GetPosition().y : 0f, z);
        }

        /// <summary>寺院の機構（大歯車・水車・鐘）の一覧に封石を足して GameFlowConfig へ登録し直す（扉はそのまま）。</summary>
        static void RegisterSeals(List<TempleMechanism> seals)
        {
            var flow = Object.FindFirstObjectByType<TinkerTinker.GameFlow.GameFlowConfig>();
            if (flow == null) return;
            var so = new SerializedObject(flow);
            var mechs = new List<TempleMechanism>();
            var mp = so.FindProperty("_mechanisms");
            for (int i = 0; i < mp.arraySize; i++)
            {
                var m = mp.GetArrayElementAtIndex(i).objectReferenceValue as TempleMechanism;
                if (m != null && !m.Id.StartsWith("seal_")) mechs.Add(m);
            }
            mechs.AddRange(seals);
            var gates = new List<TempleGate>();
            var gp = so.FindProperty("_templeGates");
            for (int i = 0; i < gp.arraySize; i++)
                if (gp.GetArrayElementAtIndex(i).objectReferenceValue is TempleGate g) gates.Add(g);
            flow.SetTemple(mechs.ToArray(), gates.ToArray());
            EditorUtility.SetDirty(flow);
        }

        /// <summary>
        /// 武将「静刃将シラヌイ」（刀）：拠点を 2 つ制圧すると散らばる遺跡へ跳び降りてくる。
        /// 居合の構え（BossSettings.Stance*）。部品（軌跡・衝撃波）は第 1 章のドラゴンから借りる（GeneralBuilder）。
        /// </summary>
        static void BuildGeneral()
        {
            var t = Terrain.activeTerrain;
            Vector3 p = GeneralSpawn;
            if (t != null) p.y = t.SampleHeight(p) + t.GetPosition().y;
            var view = TinkerTinker.Boss.EditorTools.GeneralBuilder.Build(TinkerTinker.Boss.EditorTools.KatanaGeneral.Spec(p));
            if (view == null) return;
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                so.FindProperty("_general").objectReferenceValue = view.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static GruntView Load(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dev/Features/Grunt/" + name + ".prefab")?.GetComponent<GruntView>();
    }
}

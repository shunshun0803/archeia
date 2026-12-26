using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章「嵐の海上要塞」③：雑魚の群れ・3 つの拠点（それぞれ違う決まり）・雷槍兵・二刀の機騎士・拠点の外の部隊。
    /// 要塞の組み立て（FortressBuilder）の最後に呼ぶ。メニュー <c>Tinker/Chapter5/Build Fortress Encounters</c>（何度でも同じ結果）。
    ///
    /// 【拠点の決まり（第 2〜4 章の「拠点ごとに違う」と同じ考え方で、嵐と落雷の章らしく）】
    ///  ・中庭の拠点＝<b>嵐の拠点</b>（BaseCampRule.StormEmpowered）：嵐の目が 70m 以内にいる間は守備隊が雷をまとって速く・痛い。
    ///    目が遠い時に戦う（帯電した者は近くに雷が落ちると連鎖で一撃で倒れる）。
    ///  ・西の砲台の拠点＝ふつうの拠点（2026-11-27：避雷針の拠点を廃止。決まりは「嵐の拠点」と「水際の拠点」の 2 つだけ）。
    ///  ・東の船渠の拠点＝<b>水際の拠点</b>（DockWater）：島の縁の深い水（海）に落ちた雑魚は即死する。強攻撃・技・ガード崩しで吹き飛ばして海へ落とす。
    ///  兵長：中庭＝隊長、砲台＝重装兵（HP ×3）、船渠＝隊長（HP ×1.5）。
    /// 【群れ】剣兵 4 : 盾兵 2 : 射手 2.5 : 重装兵 1.2 : 雷槍兵 2。群れの出現数は保ち、攻撃倍率は 1.05 に抑える。
    /// 【機騎士】嵐刃将テンペスタ（二刀）。拠点を 2 つ制圧すると中庭へ跳び降りてくる。第 2 形態の親衛隊は雷槍兵 3＋盾兵 1。
    /// </summary>
    internal static class FortressEncounterBuilder
    {
        // 2026-11-27 の試遊で「敵強くね？」：1.7 / 1.45 / 0.76 から第 3 章並みへ下げた（章をまたいで祝福がリセットされるので、上げ続けると後半ほど苦しい）。
        const float GruntHp = 1.4f, GruntDamage = 1.05f, GruntRecovery = 0.85f;

        /// <summary>既存の部隊の攻撃値だけを、組み立てと同じ基準から決定的に更新する。</summary>
        internal static bool ApplyDamageBalance(GruntHordeConfig horde)
        {
            if (horde == null) return false;
            var serialized = new SerializedObject(horde);
            var variants = serialized.FindProperty("_variants");
            for (int i = 0; i < variants.arraySize; i++)
            {
                var variant = variants.GetArrayElementAtIndex(i);
                string name = variant.FindPropertyRelative("Name").stringValue;
                float damage = name switch
                {
                    "剣兵" => GruntSettings.Default.Damage,
                    "盾兵" => GruntSettings.Shield.Damage,
                    "射手" => GruntSettings.Archer.Damage,
                    "重装兵" => GruntSettings.Heavy.Damage,
                    "雷槍兵" => GruntSettings.StormSpear.Damage,
                    "隊長" => GruntSettings.Captain.Damage,
                    _ => -1f,
                };
                if (damage >= 0f) variant.FindPropertyRelative("Settings").FindPropertyRelative("Damage").floatValue = damage * GruntDamage;
            }
            return serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>拠点の配置・決まり・避雷針・兵長（置きたい位置は FreeSpot で物とぶつからない所へずらす）。</summary>
        internal static readonly (string name, Vector3 want, int seed, int garrison, int kills, BaseCampRule rule, string commander, float hp)[] Camps =
        {
            ("中庭の拠点", new Vector3(14f, 0f, -92f), 501, 9, 11, BaseCampRule.StormEmpowered, "", 1f),
            ("砲台の拠点", new Vector3(-90f, 0f, -58f), 502, 10, 12, BaseCampRule.None, "重装兵", 3f), // 2026-11-27：決まりは 2 つに整理（砲台は兵長が重装兵なだけの普通の拠点）
            ("船渠の拠点", new Vector3(100f, 0f, -66f), 503, 10, 12, BaseCampRule.DockWater, "", 1.5f),
        };

        /// <summary>機騎士が降りてくる所：中庭の中央寄り。</summary>
        static readonly Vector3 GeneralSpawn = new Vector3(-6f, 0f, -84f);

        [MenuItem("Tinker/Chapter5/Build Fortress Encounters")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FortressBuilder.ScenePath) { Debug.LogWarning("[FortressEncounterBuilder] 第 5 章のシーンを開いてから実行してください。"); return; }
            Build();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void Build()
        {
            Physics.SyncTransforms();
            var specs = new BaseCampBuilder.CampSpec[Camps.Length];
            for (int i = 0; i < Camps.Length; i++)
                specs[i] = new BaseCampBuilder.CampSpec
                {
                    Name = Camps[i].name, Position = FreeSpot(Camps[i].want, 6.5f), Seed = Camps[i].seed,
                    GarrisonSize = Camps[i].garrison, KillsToCommander = Camps[i].kills,
                };
            var camps = BaseCampBuilder.Build(specs);
            for (int i = 0; i < camps.Length; i++)
            {
                var so = new SerializedObject(camps[i]);
                so.FindProperty("_rule").intValue = (int)Camps[i].rule;
                so.FindProperty("_tideVariant").stringValue = "";
                so.FindProperty("_commanderVariant").stringValue = Camps[i].commander;
                so.FindProperty("_commanderHpScale").floatValue = Camps[i].hp;
                so.FindProperty("_stormRange").floatValue = 70f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (horde == null) { Debug.LogWarning("[FortressEncounterBuilder] GruntHordeConfig がありません。"); return; }
            var soldier = Load("GruntSoldier");
            if (soldier == null) { Debug.LogWarning("[FortressEncounterBuilder] 雑魚のプレハブがありません（Tinker/Grunt/Build Variants を先に）。"); return; }
            static GruntSettings Hard(GruntSettings s) => s.Harder(GruntHp, GruntDamage, GruntRecovery);
            var variants = new List<GruntVariant>
            {
                new GruntVariant { Name = "剣兵", Prefab = soldier, Settings = Hard(GruntSettings.Default), PoolSize = 26, MaxAlive = 16, Weight = 4f },
            };
            void Add(string prefab, string name, GruntSettings s, int pool, int max, float weight, bool bar = false)
            {
                var p = Load(prefab);
                if (p != null) variants.Add(new GruntVariant { Name = name, Prefab = p, Settings = Hard(s), PoolSize = pool, MaxAlive = max, Weight = weight, ShowHealthBar = bar });
                else Debug.LogWarning($"[FortressEncounterBuilder] {prefab} がありません（Tinker/Grunt/Build Storm Spear など）。");
            }
            Add("GruntShield", "盾兵", GruntSettings.Shield, 10, 6, 2f);
            Add("GruntArcher", "射手", GruntSettings.Archer, 10, 6, 2.5f);
            Add("GruntHeavy", "重装兵", GruntSettings.Heavy, 7, 4, 1.2f, true);
            Add("GruntStormSpear", "雷槍兵", GruntSettings.StormSpear, 12, 8, 2f);
            var captain = Load("GruntCaptain");
            if (captain != null)
                variants.Add(new GruntVariant { Name = "隊長", Prefab = captain, Settings = Hard(GruntSettings.Captain), PoolSize = 4, MaxAlive = 4, Weight = 0f, ShowHealthBar = true, Commander = true });
            horde.SetVariants(variants.ToArray());
            horde.SetBases(camps);

            var hso = new SerializedObject(horde);
            Vector3 c = FortressLayout.CourtyardCenter;
            hso.FindProperty("_fog").objectReferenceValue = null;
            hso.FindProperty("_spawnCenter").vector3Value = new Vector3(c.x, 0f, c.z);
            hso.FindProperty("_spawnRadius").floatValue = 30f;
            hso.FindProperty("_activationRadius").floatValue = 52f; // 外海壁の堤道を抜けて中庭に入った所で動き出す
            hso.FindProperty("_leashRadius").floatValue = 60f;
            hso.FindProperty("_minSpawnDistance").floatValue = 12f;
            hso.FindProperty("_fieldMaxAlive").intValue = 8;
            hso.FindProperty("_maxAlive").intValue = 34;
            hso.FindProperty("_initialWave").intValue = 10;
            hso.FindProperty("_killQuota").intValue = 0;
            hso.FindProperty("_maxAttackers").intValue = 3;
            hso.FindProperty("_maxShooters").intValue = 2;
            hso.FindProperty("_grantInterval").floatValue = 0.7f;
            hso.FindProperty("_shooterGrantInterval").floatValue = 1.5f;
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(horde);
            TinkerTinker.Grunt.EditorTools.HordeDensity.ApplyToActiveScene();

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
            Debug.Log($"[FortressEncounterBuilder] 拠点 {camps.Length}（嵐・避雷針・水際）・雑魚の種類 {variants.Count} を設定しました。");
            BuildGeneral();
            Physics.SyncTransforms();
            SquadBuilder.Build(SquadBuilder.Chapter5, null, SquadBuilder.Chapter5GeneralGuard);
        }

        /// <summary>機騎士「嵐刃将テンペスタ」：中庭へ上空から跳び降りる。部品（軌跡・衝撃波）は第 1 章のドラゴンから借りる（GeneralBuilder）。</summary>
        static void BuildGeneral()
        {
            Vector3 p = FreeSpot(GeneralSpawn, 2.5f);
            var view = TinkerTinker.Boss.EditorTools.GeneralBuilder.Build(TinkerTinker.Boss.EditorTools.DualGeneral.Spec(p));
            if (view == null) return;
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                so.FindProperty("_general").objectReferenceValue = view.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// 置きたい位置の近く（輪を広げながら）で、陸（0.8m 以上）で平らで、建物・柱とぶつからない所を探す（拠点・降下地点用）。
        /// 地形そのものとトリガーは物と数えない。見つからなければ置きたい位置のまま。
        /// </summary>
        internal static Vector3 FreeSpot(Vector3 want, float radius)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return want;
            float Height(Vector3 p) => terrain.SampleHeight(p) + terrain.GetPosition().y;
            for (float r = 0f; r <= 24f; r += 2f)
                for (int a = 0; a < (r < 0.1f ? 1 : 12); a++)
                {
                    float ang = a * Mathf.PI * 2f / 12f;
                    var p = want + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                    float h = Height(p);
                    if (h < 0.8f) continue;
                    bool flat = true;
                    for (int k = 0; k < 8 && flat; k++)
                    {
                        float ka = k * Mathf.PI * 0.25f;
                        var q = p + new Vector3(Mathf.Cos(ka), 0f, Mathf.Sin(ka)) * radius;
                        if (Mathf.Abs(Height(q) - h) > 0.9f) flat = false;
                    }
                    if (!flat) continue;
                    bool clear = true;
                    foreach (var col in Physics.OverlapSphere(new Vector3(p.x, h + radius * 0.5f + 1.4f, p.z), radius * 0.8f, ~0, QueryTriggerInteraction.Ignore))
                        if (!(col is TerrainCollider)) { clear = false; break; }
                    if (clear) { p.y = h; return p; }
                }
            Debug.LogWarning($"[FortressEncounterBuilder] {want} の近くに空いた平らな陸が見つかりません。そのまま置きます。");
            want.y = Height(want);
            return want;
        }

        static GruntView Load(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dev/Features/Grunt/" + name + ".prefab")?.GetComponent<GruntView>();
    }
}

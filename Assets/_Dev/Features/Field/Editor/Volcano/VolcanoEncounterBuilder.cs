using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」③：雑魚の群れ・3 つの拠点（炉の回廊・溶鉄の工房・冷えた広場）・両手斧の使徒ヴルカン・拠点外の部隊。
    /// 火山炉の組み立て（VolcanoBuilder）の最後にも呼ぶ。メニュー <c>Tinker/Chapter6/Build Volcano Encounters</c>（決定的）。
    ///
    /// 【拠点】火山の 3 つの広い層に 1 つずつ（各層の炉の火の祭壇とぶつからない位置を FreeSpot で探す）。
    ///  ・第一層「炉の回廊の拠点」：隊長（HP ×1.2）
    ///  ・第二層「溶鉄の工房の拠点」：重装兵（HP ×3.2）
    ///  ・第三層「冷えた広場の拠点」：隊長（HP ×1.6）
    /// 【群れ】剣兵・盾兵・射手・重装兵・霧影兵・雷槍兵の精鋭混成。強さは第 5 章と同等水準（祝福リセット前提）。
    /// 【使徒】灰炉の使徒ヴルカン（両手斧）。拠点を 2 つ制圧すると最寄りへ跳び降りてくる。
    /// </summary>
    internal static class VolcanoEncounterBuilder
    {
        // 手応えと無双感の両立：柔らかすぎず 1 コンボで気持ちよく斬り伏せられる硬さ（0.88 倍）。
        const float GruntHp = 0.88f, GruntDamage = 0.95f, GruntRecovery = 0.90f;

        internal static readonly (string name, Vector3 want, int seed, int garrison, int kills, string commander, float hp)[] Camps =
        {
            ("炉の回廊の拠点", new Vector3(-76f, VolcanoLayout.CorridorY, -24f), 601, 22, 28, "", 1.2f),
            ("溶鉄の工房の拠点", new Vector3(-46f, VolcanoLayout.WorkshopY, 52f), 602, 24, 32, "重装兵", 2.4f),
            ("冷えた広場の拠点", new Vector3(48f, VolcanoLayout.PlazaY, 58f), 603, 26, 36, "", 1.4f),
        };

        /// <summary>使徒ヴルカンの基準降下地点（第三層・冷えた広場の中央。SummonAtCapturedBase で 2 つ目制圧拠点付近へ降りる）。</summary>
        static readonly Vector3 GeneralSpawn = new Vector3(44f, VolcanoLayout.PlazaY, 60f);

        [MenuItem("Tinker/Chapter6/Build Volcano Encounters")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != VolcanoBuilder.ScenePath)
            {
                Debug.LogWarning("[VolcanoEncounterBuilder] 第 6 章のシーンを開いてから実行してください。");
                return;
            }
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
                    Name = Camps[i].name,
                    Position = FreeSpot(Camps[i].want, 6.0f),
                    Seed = Camps[i].seed,
                    GarrisonSize = Camps[i].garrison,
                    KillsToCommander = Camps[i].kills,
                };
            var camps = BaseCampBuilder.Build(specs);
            for (int i = 0; i < camps.Length; i++)
            {
                var so = new SerializedObject(camps[i]);
                so.FindProperty("_rule").intValue = (int)BaseCampRule.None;
                so.FindProperty("_tideVariant").stringValue = "";
                so.FindProperty("_commanderVariant").stringValue = Camps[i].commander;
                so.FindProperty("_commanderHpScale").floatValue = Camps[i].hp;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (horde == null) { Debug.LogWarning("[VolcanoEncounterBuilder] GruntHordeConfig がありません。"); return; }
            var soldier = Load("GruntSoldier");
            if (soldier == null) { Debug.LogWarning("[VolcanoEncounterBuilder] 雑魚のプレハブがありません（Tinker/Grunt/Build Variants を先に）。"); return; }

            static GruntSettings Hard(GruntSettings s) => s.Harder(GruntHp, GruntDamage, GruntRecovery);
            var variants = new List<GruntVariant>
            {
                new GruntVariant { Name = "剣兵", Prefab = soldier, Settings = Hard(GruntSettings.Default), PoolSize = 26, MaxAlive = 16, Weight = 3.5f },
            };
            void Add(string prefab, string name, GruntSettings s, int pool, int max, float weight, bool bar = false)
            {
                var p = Load(prefab);
                if (p != null) variants.Add(new GruntVariant { Name = name, Prefab = p, Settings = Hard(s), PoolSize = pool, MaxAlive = max, Weight = weight, ShowHealthBar = bar });
                else Debug.LogWarning($"[VolcanoEncounterBuilder] {prefab} がありません。");
            }
            Add("GruntShield", "盾兵", GruntSettings.Shield, 10, 6, 2.0f);
            Add("GruntArcher", "射手", GruntSettings.Archer, 10, 6, 2.0f);
            Add("GruntHeavy", "重装兵", GruntSettings.Heavy, 8, 5, 1.5f, true);
            Add("GruntShade", "霧影兵", GruntSettings.Shade, 10, 6, 1.5f);
            Add("GruntStormSpear", "雷槍兵", GruntSettings.StormSpear, 10, 6, 1.5f);
            var captain = Load("GruntCaptain");
            if (captain != null)
                variants.Add(new GruntVariant { Name = "隊長", Prefab = captain, Settings = Hard(GruntSettings.Captain), PoolSize = 4, MaxAlive = 4, Weight = 0f, ShowHealthBar = true, Commander = true });

            horde.SetVariants(variants.ToArray());
            horde.SetBases(camps);

            var hso = new SerializedObject(horde);
            Vector3 center = new Vector3(0f, 0f, 10f);
            hso.FindProperty("_fog").objectReferenceValue = null;
            hso.FindProperty("_spawnCenter").vector3Value = center;
            hso.FindProperty("_spawnRadius").floatValue = 105f;
            hso.FindProperty("_excludeCenter").vector3Value = VolcanoLayout.AltarCenter;
            hso.FindProperty("_excludeRadius").floatValue = 42f;
            hso.FindProperty("_activationRadius").floatValue = 150f;
            hso.FindProperty("_leashRadius").floatValue = 165f;
            hso.FindProperty("_minSpawnDistance").floatValue = 11f;
            hso.FindProperty("_fieldMaxAlive").intValue = 34;
            hso.FindProperty("_maxAlive").intValue = 84;
            hso.FindProperty("_initialWave").intValue = 46;
            hso.FindProperty("_killQuota").intValue = 0;
            hso.FindProperty("_maxAttackers").intValue = 3;
            hso.FindProperty("_maxShooters").intValue = 2;
            hso.FindProperty("_grantInterval").floatValue = 0.7f;
            hso.FindProperty("_shooterGrantInterval").floatValue = 1.5f;
            hso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(horde);
            TinkerTinker.Grunt.EditorTools.HordeDensity.ApplyToActiveScene();

            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var nso = new SerializedObject(nav);
                var arr = nso.FindProperty("_bases");
                arr.arraySize = camps.Length;
                for (int i = 0; i < camps.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = camps[i];
                nso.ApplyModifiedPropertiesWithoutUndo();
            }

            BuildGeneral();
            Physics.SyncTransforms();
            SquadBuilder.Build(SquadBuilder.Chapter6, null, SquadBuilder.Chapter6GeneralGuard);
            Debug.Log($"[VolcanoEncounterBuilder] 第 6 章の拠点 {camps.Length}・雑魚 {variants.Count} 種・使徒ヴルカン・拠点外の部隊を設定しました。");
        }

        static void BuildGeneral()
        {
            Vector3 p = FreeSpot(GeneralSpawn, 2.5f);
            var view = TinkerTinker.Boss.EditorTools.GeneralBuilder.Build(TinkerTinker.Boss.EditorTools.TwoHandGeneral.Spec(p));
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
        /// 置きたい位置の近く（輪を広げながら）で、溶岩より上（0.8m 以上）の平らで障害物のない陸を探す。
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
                        if (Mathf.Abs(Height(q) - h) > 1.1f) flat = false;
                    }
                    if (!flat) continue;
                    bool clear = true;
                    foreach (var col in Physics.OverlapSphere(new Vector3(p.x, h + radius * 0.5f + 1.4f, p.z), radius * 0.8f, ~0, QueryTriggerInteraction.Ignore))
                        if (!(col is TerrainCollider)) { clear = false; break; }
                    if (clear) { p.y = h; return p; }
                }
            Debug.LogWarning($"[VolcanoEncounterBuilder] {want} の近くに空いた平らな陸が見つかりません。そのまま置きます。");
            want.y = Height(want);
            return want;
        }

        static GruntView Load(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dev/Features/Grunt/" + name + ".prefab")?.GetComponent<GruntView>();
    }
}

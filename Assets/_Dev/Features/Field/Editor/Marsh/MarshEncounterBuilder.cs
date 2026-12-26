using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章「霧の湿地」③b：雑魚の群れ（霧影兵が主役）と、浮島の 3 つの拠点（霧の拠点）。
    /// 沼の組み立て（MarshBuilder）の中で灯籠の後に呼ばれる（霧の拠点の判定が灯籠の光を使うため）。
    ///
    /// 【群れ】腐れ沼（中心 (0,*,-25)）で動き出す。霧影兵 5 : 剣兵 3 : 盾兵 1.5 : 射手 1.5 : 重装兵 1。
    ///   全体を第 2 章より重く（HP 1.45 倍・攻撃 1.35 倍・隙 0.8 倍）＝「広く、難しく」。
    /// 【拠点】西・東・北の浮島に 1 つずつ。どれも「霧の拠点」（BaseCampRule.FogGuarded）＝楔が霧に覆われている間は
    ///   守備隊が霧影兵ばかりで、倒しても数えない。島の灯籠を灯すと楔が光の中に入り、普通の拠点になる。
    ///   兵長：西＝隊長、東＝大盾の重装兵、北＝隊長（HP 1.5 倍）。
    /// </summary>
    internal static class MarshEncounterBuilder
    {
        const float GruntHp = 1.45f, GruntDamage = 1.35f, GruntRecovery = 0.8f;

        static readonly BaseCampBuilder.CampSpec[] Camps =
        {
            new BaseCampBuilder.CampSpec { Name = "西の浮島の拠点", Position = MarshLayout.IslandWest, Seed = 301, GarrisonSize = 8, KillsToCommander = 10 },
            new BaseCampBuilder.CampSpec { Name = "東の浮島の拠点", Position = MarshLayout.IslandEast, Seed = 302, GarrisonSize = 8, KillsToCommander = 10 },
            new BaseCampBuilder.CampSpec { Name = "北の浮島の拠点", Position = MarshLayout.IslandNorth, Seed = 303, GarrisonSize = 9, KillsToCommander = 12 },
        };

        public static void Build(MarshFogController fog)
        {
            var camps = BaseCampBuilder.Build(Camps);
            string[] commanders = { "", "重装兵", "" };
            float[] commanderHp = { 1f, 3f, 1.5f };
            for (int i = 0; i < camps.Length; i++)
            {
                var cso = new SerializedObject(camps[i]);
                cso.FindProperty("_rule").enumValueIndex = (int)BaseCampRule.FogGuarded;
                cso.FindProperty("_tideVariant").stringValue = "霧影兵"; // 霧に守られている間に湧く種類
                SetIfExists(cso, "_commanderVariant", commanders[i]);
                SetIfExists(cso, "_commanderHpScale", commanderHp[i]);
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (horde == null) { Debug.LogWarning("[MarshEncounterBuilder] GruntHordeConfig がありません。"); return; }
            var shade = Load("GruntShade");
            var soldier = Load("GruntSoldier");
            if (shade == null || soldier == null) { Debug.LogWarning("[MarshEncounterBuilder] 雑魚のプレハブがありません（Tinker/Grunt/Build Variants を先に）。"); return; }
            static GruntSettings Hard(GruntSettings s) => s.Harder(GruntHp, GruntDamage, GruntRecovery);
            var variants = new List<GruntVariant>
            {
                new GruntVariant { Name = "霧影兵", Prefab = shade, Settings = Hard(GruntSettings.Shade), PoolSize = 30, MaxAlive = 16, Weight = 5f },
                new GruntVariant { Name = "剣兵", Prefab = soldier, Settings = Hard(GruntSettings.Default), PoolSize = 14, MaxAlive = 8, Weight = 3f },
            };
            void Add(string prefab, string name, GruntSettings s, int pool, int max, float weight, bool bar = false)
            {
                var p = Load(prefab);
                if (p != null) variants.Add(new GruntVariant { Name = name, Prefab = p, Settings = Hard(s), PoolSize = pool, MaxAlive = max, Weight = weight, ShowHealthBar = bar });
            }
            Add("GruntShield", "盾兵", GruntSettings.Shield, 6, 4, 1.5f);
            Add("GruntArcher", "射手", GruntSettings.Archer, 6, 4, 1.5f);
            Add("GruntHeavy", "重装兵", GruntSettings.Heavy, 5, 3, 1f, true);
            var captain = Load("GruntCaptain");
            if (captain != null)
                variants.Add(new GruntVariant { Name = "隊長", Prefab = captain, Settings = Hard(GruntSettings.Captain), PoolSize = 3, MaxAlive = 3, Weight = 0f, ShowHealthBar = true, Commander = true });
            horde.SetVariants(variants.ToArray());
            horde.SetBases(camps);

            var so = new SerializedObject(horde);
            Vector3 c = MarshLayout.MarshCenter;
            so.FindProperty("_fog").objectReferenceValue = fog;
            so.FindProperty("_spawnCenter").vector3Value = new Vector3(c.x, 0f, c.z);
            so.FindProperty("_spawnRadius").floatValue = 38f;
            so.FindProperty("_activationRadius").floatValue = 58f; // 葦原の参道を抜けて沼に入った所で動き出す
            so.FindProperty("_leashRadius").floatValue = 62f;
            so.FindProperty("_minSpawnDistance").floatValue = 10f; // 霧が濃いので近くに湧いても見えない（霧影兵は溶けている）
            so.FindProperty("_fieldMaxAlive").intValue = 8;
            so.FindProperty("_maxAlive").intValue = 30;
            so.FindProperty("_initialWave").intValue = 10;
            so.FindProperty("_killQuota").intValue = 0;
            so.FindProperty("_maxAttackers").intValue = 3;
            so.FindProperty("_maxShooters").intValue = 2;
            so.FindProperty("_grantInterval").floatValue = 0.7f;
            so.FindProperty("_shooterGrantInterval").floatValue = 1.6f;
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
            Debug.Log($"[MarshEncounterBuilder] 霧の拠点 {camps.Length}・雑魚の種類 {variants.Count} を設定しました。");
            BuildGeneral();
        }

        /// <summary>沼の武将が降りてくる所：腐れ沼の中央の北寄り（3 つの浮島の間）。</summary>
        static readonly Vector3 GeneralSpawn = new Vector3(2f, 0f, -12f);

        /// <summary>
        /// 武将「影刃将ネブラ」（暗殺者）：拠点を 2 つ制圧すると腐れ沼へ霧の上から跳び降りてくる。
        /// 霧に消えて背後から斬る（BossSettings.Vanish*）。部品（軌跡・衝撃波）は第 1 章のドラゴンから借りる（GeneralBuilder）。
        /// </summary>
        static void BuildGeneral()
        {
            var view = TinkerTinker.Boss.EditorTools.GeneralBuilder.Build(TinkerTinker.Boss.EditorTools.AssassinGeneral.Spec(GeneralSpawn));
            if (view == null) return;
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var so = new SerializedObject(nav);
                so.FindProperty("_general").objectReferenceValue = view.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void SetIfExists(SerializedObject so, string name, string value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.stringValue = value;
        }

        static void SetIfExists(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        static GruntView Load(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dev/Features/Grunt/" + name + ".prefab")?.GetComponent<GruntView>();
    }
}

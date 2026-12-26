using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 群れの濃さ（同時に出る雑魚の数・拠点の守備隊の数・最初の一斉の湧き）を章ごとに決めて、シーンの GruntHordeConfig と拠点へ書く。
    ///
    /// 【2026-10-21「最近敵の数が少なくて無双ゲー感が薄い」】章を重ねるごとに雑魚を 1 体ずつ硬く・重くした一方、数は第 1 章（同時 24 体）から
    ///   28〜32 体どまりで、拠点の守備隊も 8〜10 体＝広い地方に散らばると目の前には数体しかいなかった。
    ///   → 同時に 40〜52 体、平原（拠点に属さない雑魚）12〜16 体、守備隊 11〜14 体、最初の一斉の湧き 22〜26 体、補充の間隔も短く。
    ///   1 体ずつの硬さはそのまま（数で押す＝薙ぎ払う手応え）。攻撃の番（同時に殴りかかる数）は増やさない＝囲まれても理不尽にはしない。
    /// 【値の決め方】種類ごとの同時の上限は「重み÷重みの合計×全体の上限×1.3」（ばらつきの余裕）、プールは上限＋6。
    ///   毎回この表から計算し直す（何度実行しても同じ）。各章の組み立ての最後にも呼ぶ（作り直しても濃さが戻らないように）。
    /// メニュー <c>Tinker/Grunt/Apply Horde Density (All Chapters)</c> で 4 つの章のシーンへまとめて書く。
    /// </summary>
    public static class HordeDensity
    {
        public struct Density
        {
            public int MaxAlive, FieldMaxAlive, InitialWave, Garrison;
            public float SpawnInterval, ReinforceInterval;
            /// <summary>雑魚の基準 MaxHp に掛ける倍率（1 未満で柔らかく＝無双の薙ぎ払い感）。</summary>
            public float HpScale;
        }

        /// <summary>シーンの名前 → 濃さと硬さ。全章を通して「柔らかく・大群で押す」爽快な無双バランスに統一。</summary>
        static readonly Dictionary<string, Density> Table = new()
        {
            ["Dev"] = new Density { MaxAlive = 76, FieldMaxAlive = 32, InitialWave = 44, Garrison = 18, SpawnInterval = 0.28f, ReinforceInterval = 0.90f, HpScale = 0.72f },
            ["Chapter2_Harbor"] = new Density { MaxAlive = 80, FieldMaxAlive = 34, InitialWave = 46, Garrison = 18, SpawnInterval = 0.28f, ReinforceInterval = 0.90f, HpScale = 0.74f },
            ["Chapter3_Marsh"] = new Density { MaxAlive = 84, FieldMaxAlive = 36, InitialWave = 48, Garrison = 19, SpawnInterval = 0.26f, ReinforceInterval = 0.85f, HpScale = 0.74f },
            ["Chapter4_Jungle"] = new Density { MaxAlive = 88, FieldMaxAlive = 38, InitialWave = 50, Garrison = 20, SpawnInterval = 0.25f, ReinforceInterval = 0.85f, HpScale = 0.76f },
            ["Chapter5_Fortress"] = new Density { MaxAlive = 92, FieldMaxAlive = 40, InitialWave = 52, Garrison = 20, SpawnInterval = 0.25f, ReinforceInterval = 0.85f, HpScale = 0.76f },
            ["Chapter6_Volcano"] = new Density { MaxAlive = 92, FieldMaxAlive = 36, InitialWave = 50, Garrison = 24, SpawnInterval = 0.24f, ReinforceInterval = 0.80f, HpScale = 0.88f },
        };

        // 追ってくる範囲（2026-10-21「敵の追って来る範囲は狭めにしたい」）：拠点の守備隊は楔から 11m（以前 14m）に入ると襲い、出ると戻る。
        // 平原の雑魚は 1 体ずつ、15m で気づき 20m 離れると諦める（以前は平原の範囲＝半径 36〜80m のどこまでも追ってきた）。
        const float CampAggroRadius = 11f, ChaseNotice = 15f, ChaseGiveUp = 20f;

        static readonly string[] ScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        [MenuItem("Tinker/Grunt/Apply Horde Density (All Chapters)")]
        static void ApplyAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = EditorSceneManager.GetActiveScene().path;
            foreach (var path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (ApplyToActiveScene()) EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        /// <summary>
        /// 動きの幅（避ける・下がる・飛び込み斬り。2026-10-21「雑魚の動きも増やして」）を、種類の名前から決まる設定の値で書く。
        /// 後から足した項目は既存のシーンでは 0（＝しない）なので、章を作り直さなくても入るようにここで書く。
        /// </summary>
        static void WriteMoveVariety(SerializedProperty variant, float hpScale)
        {
            string name = variant.FindPropertyRelative("Name").stringValue;
            GruntSettings src = name switch
            {
                "盾兵" => GruntSettings.Shield,
                "重装兵" => GruntSettings.Heavy,
                "射手" => GruntSettings.Archer,
                "隊長" => GruntSettings.Captain,
                "潜り兵" => GruntSettings.Diver,
                "霧影兵" => GruntSettings.Shade,
                "雷槍兵" => GruntSettings.StormSpear,
                _ => GruntSettings.Default,
            };
            var st = variant.FindPropertyRelative("Settings");
            if (hpScale > 0f) st.FindPropertyRelative("MaxHp").floatValue = Mathf.Max(8f, Mathf.Round(src.MaxHp * hpScale));
            st.FindPropertyRelative("DodgeChance").floatValue = src.DodgeChance;
            st.FindPropertyRelative("BackstepChance").floatValue = src.BackstepChance;
            st.FindPropertyRelative("DodgeSpeed").floatValue = src.DodgeSpeed;
            st.FindPropertyRelative("DodgeSeconds").floatValue = src.DodgeSeconds;
            st.FindPropertyRelative("DodgeCooldown").floatValue = src.DodgeCooldown;
            st.FindPropertyRelative("LungeChance").floatValue = src.LungeChance;
            st.FindPropertyRelative("LungeRange").vector2Value = src.LungeRange;
            st.FindPropertyRelative("LungeSpeed").floatValue = src.LungeSpeed;
            st.FindPropertyRelative("LungeHitWindow").vector2Value = src.LungeHitWindow;
            st.FindPropertyRelative("LungeEndPoint").floatValue = src.LungeEndPoint;
            st.FindPropertyRelative("DropChance").floatValue = src.DropChance;
            st.FindPropertyRelative("DropMinHeight").floatValue = src.DropMinHeight;
            st.FindPropertyRelative("DropRange").floatValue = src.DropRange;
            st.FindPropertyRelative("DropSeconds").floatValue = src.DropSeconds;
            st.FindPropertyRelative("DropDamageScale").floatValue = src.DropDamageScale;
            st.FindPropertyRelative("DropRadius").floatValue = src.DropRadius;
            // 2026-11-16 試遊「分隊長とかの体幹はいらない」：隊長（拠点兵長もこの種類）は体幹ゲージ無し＋スーパーアーマー。
            // 作り直しのたびに（各章の組み立ての最後にここが呼ばれる）元の体幹へ戻らないよう、ここでも書く。
            if (src.SuperArmor)
            {
                st.FindPropertyRelative("Poise").floatValue = 0f;
                st.FindPropertyRelative("SuperArmor").boolValue = true;
            }
        }

        static readonly string[] CaptainScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
        };

        /// <summary>
        /// 隊長・拠点兵長（種類「隊長」）の体幹を全シーンの保存済みの設定から消す（2026-11-16）。重装兵の体幹・大盾は触らない。
        /// </summary>
        [MenuItem("Tinker/Grunt/Remove Captain Poise (All Scenes)")]
        static void RemoveCaptainPoiseAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = EditorSceneManager.GetActiveScene().path;
            foreach (var path in CaptainScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0;
                foreach (var horde in Object.FindObjectsByType<GruntHordeConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var so = new SerializedObject(horde);
                    var variants = so.FindProperty("_variants");
                    for (int i = 0; i < variants.arraySize; i++)
                    {
                        var v = variants.GetArrayElementAtIndex(i);
                        if (v.FindPropertyRelative("Name").stringValue != "隊長") continue;
                        var st = v.FindPropertyRelative("Settings");
                        st.FindPropertyRelative("Poise").floatValue = 0f;
                        st.FindPropertyRelative("SuperArmor").boolValue = true;
                        n++;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(horde);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[HordeDensity] {scene.name}：隊長 {n} 種類の体幹を 0・SuperArmor ON にしました。");
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        /// <summary>開いているシーンの群れと拠点に、この章の濃さを書く（表に無いシーンは何もしない）。書いたら true。</summary>
        public static bool ApplyToActiveScene()
        {
            string name = EditorSceneManager.GetActiveScene().name;
            if (!Table.TryGetValue(name, out var d)) return false;
            var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (horde == null) return false;
            var so = new SerializedObject(horde);
            so.FindProperty("_maxAlive").intValue = d.MaxAlive;
            so.FindProperty("_fieldMaxAlive").intValue = d.FieldMaxAlive;
            so.FindProperty("_initialWave").intValue = d.InitialWave;
            so.FindProperty("_spawnInterval").floatValue = d.SpawnInterval;
            so.FindProperty("_chaseNotice").floatValue = ChaseNotice;
            so.FindProperty("_chaseGiveUp").floatValue = ChaseGiveUp;
            so.FindProperty("_poolSize").intValue = Mathf.Max(so.FindProperty("_poolSize").intValue, d.MaxAlive + 6);

            // 種類ごとの上限とプール：重みの割合で配る（隊長など重み 0 の種類はそのまま）。
            var variants = so.FindProperty("_variants");
            float total = 0f;
            for (int i = 0; i < variants.arraySize; i++) total += Mathf.Max(0f, variants.GetArrayElementAtIndex(i).FindPropertyRelative("Weight").floatValue);
            for (int i = 0; i < variants.arraySize && total > 0f; i++)
            {
                var v = variants.GetArrayElementAtIndex(i);
                float w = v.FindPropertyRelative("Weight").floatValue;
                if (w <= 0f) continue;
                int max = Mathf.Max(3, Mathf.CeilToInt(w / total * d.MaxAlive * 1.3f));
                WriteMoveVariety(v, d.HpScale);
                v.FindPropertyRelative("MaxAlive").intValue = max;
                var pool = v.FindPropertyRelative("PoolSize");
                pool.intValue = Mathf.Max(pool.intValue, max + 6);
            }
            // 重み 0 の種類（隊長）も動きの幅・硬さを書く。
            for (int i = 0; i < variants.arraySize; i++)
                if (variants.GetArrayElementAtIndex(i).FindPropertyRelative("Weight").floatValue <= 0f) WriteMoveVariety(variants.GetArrayElementAtIndex(i), d.HpScale);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(horde);

            // 拠点の守備隊（多い拠点は多いまま＝表の値より少ない所だけ上げる）と補充の間隔。
            int camps = 0;
            foreach (var camp in Object.FindObjectsByType<BaseCamp>(FindObjectsSortMode.None))
            {
                var cso = new SerializedObject(camp);
                var g = cso.FindProperty("_garrisonSize");
                g.intValue = Mathf.Max(g.intValue, d.Garrison);
                cso.FindProperty("_reinforceInterval").floatValue = d.ReinforceInterval;
                cso.FindProperty("_aggroRadius").floatValue = CampAggroRadius;
                cso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(camp);
                camps++;
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[HordeDensity] {name}：同時 {d.MaxAlive}・平原 {d.FieldMaxAlive}・最初の湧き {d.InitialWave}・守備隊 {d.Garrison}（拠点 {camps}）を書きました。");
            return true;
        }
    }
}

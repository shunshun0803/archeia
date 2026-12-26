using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// ボス・機騎士の「動きの大きさ」の表（2026-10-21「ボスと機騎士はもっと動くように。攻撃での移動や間合いを取るため・避けるための移動を
    /// もっと大げさにした方が、カメラも動くし迫力ある戦いになる」）。
    ///
    /// 【変えること】
    ///   ①技の踏み込み（LungeDistance）を LungeScale 倍：機騎士 1.6〜1.8・大きなボス 1.4〜1.6。
    ///   ②ステップ（間合いを取り直す跳び）を大きく・多く：機騎士は後ろ・横へ 4〜5m、大きなボスは横っ飛び（横歩きのアニメを 1.8 倍速）で 6〜7m。
    ///   ③振られたら跳んで避ける（DodgeChance）：プレイヤーが近くで振りかぶった瞬間、様子見・横歩き・追う間なら跳ぶ（技の後の隙では避けない）。
    ///   ④回り込み（横歩き）を多く・速く。
    /// 【どこで当てるか】各ボスの組み立て（GeneralBuilder・CrabBuilder・FrogBuilder・SnakeBuilder）の最後と、メニュー
    ///   <c>Tinker/Boss/Apply Boss Mobility (All Chapters)</c>（4 つの章のシーンのボスへまとめて）。作り直しても値が戻らないよう、ここを唯一の表にする。
    /// 大きなボスの Animator にステップのステートが無ければ、横歩きのクリップで Step_L/R（Step_B は後ろ歩き＝無ければ横歩き）を足す。
    /// 竜は飛ぶので跳ばない（踏み込みと回り込みだけ）。
    /// </summary>
    public static class BossMobility
    {
        struct Row
        {
            public float LungeScale, DodgeChance, DodgeRange, MinLunge, LungeMinRatio;
            public float StepChance, StepRange, StepDistance, StepSeconds, StepSideRatio, StepAttackChance, StepCooldown;
            public float StrafeChance, StrafeSpeedScale;
            public float PoiseDamageScaleOverride;
            public bool NeedsStepStates; // 横歩きのクリップで Step_L/R を足す（大きなボス）
            // 被弾の反応（2026-10-27）：のけぞる一撃の威力・次にのけぞれるまで・押し戻される距離。0 ならのけぞらない（大きなボス）。
            public float FlinchDamage, FlinchCooldown, FlinchPush;
        }

        /// <summary>名前（BossView の表示名の後ろの部分）→ 動きの大きさ。拡大率（大きさ）は BossView の大きさから掛ける。</summary>
        static readonly Dictionary<string, Row> Table = new()
        {
            // 機騎士（人型）：ステップのクリップを持つ。踏み込み 1.8 倍、跳んで避ける 35%。
            // 【同日 2 回目「シラヌイを試したけど攻撃での移動とかまだ足りない。少し強すぎるくらいがいい」】踏み込み 1.8 → 2.4 倍（シラヌイ 2.6）、
            //   踏み込みの無い技にも最低 2.5m、近くても最大の 55% は前へ出る（体ごとぶつかって押し込む）、避ける 45〜50%、ステップの後すぐ斬る 80%。
            ["ヴァルガ"] = new Row { FlinchDamage = 18f, FlinchCooldown = 2.2f, FlinchPush = 0.6f, LungeScale = 2.4f, MinLunge = 2.5f, LungeMinRatio = 0.55f, DodgeChance = 0.45f, DodgeRange = 4.5f, StepChance = 0.5f, StepRange = 3.4f, StepDistance = 5f, StepSeconds = 0.4f, StepSideRatio = 0.45f, StepAttackChance = 0.8f, StepCooldown = 1.8f, StrafeChance = 0.45f, StrafeSpeedScale = 1.6f },
            ["グラウコス"] = new Row { FlinchDamage = 18f, FlinchCooldown = 2.2f, FlinchPush = 0.6f, LungeScale = 2.4f, MinLunge = 2.5f, LungeMinRatio = 0.55f, DodgeChance = 0.45f, DodgeRange = 4.5f, StepChance = 0.55f, StepRange = 3.4f, StepDistance = 5.2f, StepSeconds = 0.4f, StepSideRatio = 0.4f, StepAttackChance = 0.85f, StepCooldown = 1.6f, StrafeChance = 0.5f, StrafeSpeedScale = 1.6f },
            ["ネブラ"] = new Row { FlinchDamage = 18f, FlinchCooldown = 2.2f, FlinchPush = 0.6f, LungeScale = 2.2f, MinLunge = 2.5f, LungeMinRatio = 0.55f, DodgeChance = 0.5f, DodgeRange = 4.5f, StepChance = 0.5f, StepRange = 3.4f, StepDistance = 5f, StepSeconds = 0.36f, StepSideRatio = 0.55f, StepAttackChance = 0.8f, StepCooldown = 1.5f, StrafeChance = 0.5f, StrafeSpeedScale = 1.7f },
            // 嵐刃将（二刀）：手数と速さで押す。踏み込み 2.0 倍・跳んで避ける 50%・ステップ多め（5m）・回り込み多め。
            // 2026-11-27「移動しながら攻撃してくるけど滑らないでほしい」：踏み込み 2.0 倍・最低 2.4m は足が止まったまま前へ滑って見えた。
            ["テンペスタ"] = new Row { FlinchDamage = 18f, FlinchCooldown = 2.2f, FlinchPush = 0.6f, LungeScale = 1.2f, MinLunge = 0.8f, LungeMinRatio = 0.3f, DodgeChance = 0.5f, DodgeRange = 4.8f, StepChance = 0.55f, StepRange = 3.4f, StepDistance = 5f, StepSeconds = 0.36f, StepSideRatio = 0.6f, StepAttackChance = 0.8f, StepCooldown = 1.4f, StrafeChance = 0.5f, StrafeSpeedScale = 1.7f },
            ["シラヌイ"] = new Row { FlinchDamage = 18f, FlinchCooldown = 2.2f, FlinchPush = 0.6f, LungeScale = 2.6f, MinLunge = 2.8f, LungeMinRatio = 0.6f, DodgeChance = 0.5f, DodgeRange = 5f, StepChance = 0.5f, StepRange = 3.4f, StepDistance = 5.5f, StepSeconds = 0.38f, StepSideRatio = 0.5f, StepAttackChance = 0.85f, StepCooldown = 1.5f, StrafeChance = 0.5f, StrafeSpeedScale = 1.7f },
            // 大きなボス：横っ飛び（横歩きのアニメを速回し）で避ける。
            ["カルキノス"] = new Row { LungeScale = 1.6f, DodgeChance = 0.3f, DodgeRange = 7f, StepChance = 0.3f, StepRange = 5f, StepDistance = 7f, StepSeconds = 0.5f, StepSideRatio = 1f, StepAttackChance = 0.5f, StepCooldown = 3f, StrafeChance = 0.6f, StrafeSpeedScale = 1.8f, NeedsStepStates = true },
            ["バトラクス"] = new Row { LungeScale = 1.5f, DodgeChance = 0.3f, DodgeRange = 7f, StepChance = 0.25f, StepRange = 5f, StepDistance = 6.5f, StepSeconds = 0.45f, StepSideRatio = 1f, StepAttackChance = 0.5f, StepCooldown = 3f, StrafeChance = 0.45f, StrafeSpeedScale = 1.6f, NeedsStepStates = true },
            ["ナーガラジャ"] = new Row { LungeScale = 1.6f, DodgeChance = 0.3f, DodgeRange = 7f, StepChance = 0.3f, StepRange = 5f, StepDistance = 7f, StepSeconds = 0.45f, StepSideRatio = 1f, StepAttackChance = 0.55f, StepCooldown = 2.6f, StrafeChance = 0.5f, StrafeSpeedScale = 1.7f, NeedsStepStates = true },
            // 嵐牙の番人（サメ）：突進型の最後のボス。横っ飛びで避け、ステップで間合いを取り直し、すぐ詰める。
            ["テュポーン"] = new Row { LungeScale = 1.0f, // 1.3 は滑って見えた（2026-11-27）
                 DodgeChance = 0.3f, DodgeRange = 7f, StepChance = 0.3f, StepRange = 5f, StepDistance = 5f, StepSeconds = 0.4f, StepSideRatio = 1f, StepAttackChance = 0.65f, StepCooldown = 2.6f, StrafeChance = 0.3f, StrafeSpeedScale = 1.6f, NeedsStepStates = true },
            // 竜：飛ぶので跳ばない。踏み込みと回り込みだけ。
            // 飛行中に体勢が回復するため、地上の第1形態で初回のダウンを狙える削りにする。
            ["ウラノス"] = new Row { LungeScale = 1.4f, StrafeChance = 0.4f, StrafeSpeedScale = 1.5f, PoiseDamageScaleOverride = 0.70f },
        };

        public const float PoiseDamageScale = 0.55f, PoiseRegenDelay = 3f, PoiseRegenMultiplier = 2.5f, PostKnockdownSeconds = 12f, PostKnockdownPoiseScale = 0.5f;

        static readonly string[] ScenePaths =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
        };

        [MenuItem("Tinker/Boss/Apply Boss Mobility (All Chapters)")]
        public static void ApplyAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = EditorSceneManager.GetActiveScene().path;
            foreach (var path in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = ApplyToActiveScene();
                if (n > 0) EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        [MenuItem("Tinker/Boss/Apply Chapter Combat Balance (Active Scene)")]
        public static void ApplyChapterBalance()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || EditorSceneManager.sceneCount != 1)
            {
                Debug.LogWarning("[BossMobility] 保存済みの対象章を単独で開いてください。");
                return;
            }
            bool fortress = scene.path == TinkerTinker.Field.Editor.Fortress.FortressBuilder.ScenePath;
            if (!fortress && scene.path != "Assets/_Dev/Scenes/Chapter4_Jungle.unity") return;
            string bossName = fortress ? "テュポーン" : "ナーガラジャ";
            BossView target = null;
            foreach (var view in Object.FindObjectsByType<BossView>(FindObjectsSortMode.None))
            {
                if (!view.IsFinalBoss || !view.DisplayName.Contains(bossName)) continue;
                if (target != null)
                {
                    Debug.LogError("[BossMobility] 対象の聖骸が複数あります。");
                    return;
                }
                target = view;
            }
            if (target == null)
            {
                Debug.LogError("[BossMobility] 対象の聖骸が見つかりません。");
                return;
            }
            var so = new SerializedObject(target);
            var settings = so.FindProperty("_settings");
            settings.FindPropertyRelative("MaxHp").floatValue = fortress ? SharkBuilder.BalanceHp : SnakeBuilder.BalanceHp;
            settings.FindPropertyRelative("AttackPower").floatValue = fortress ? SharkBuilder.BalanceAttack : SnakeBuilder.BalanceAttack;
            bool changed = so.ApplyModifiedPropertiesWithoutUndo();
            if (fortress)
                changed |= TinkerTinker.Field.Editor.Fortress.FortressEncounterBuilder.ApplyDamageBalance(
                    Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>());
            if (!changed) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>開いているシーンのボス・機騎士全部に当てる。当てた数。</summary>
        public static int ApplyToActiveScene()
        {
            int n = 0;
            foreach (var view in Object.FindObjectsByType<BossView>(FindObjectsSortMode.None))
                if (Apply(view)) n++;
            if (n > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return n;
        }

        /// <summary>1 体に当てる（表に無ければ何もしない）。組み立ての最後からも呼ぶ。</summary>
        public static bool Apply(BossView view)
        {
            var so = new SerializedObject(view);
            string name = so.FindProperty("_displayName").stringValue;
            Row row = default;
            bool found = false;
            foreach (var kv in Table)
                if (name.Contains(kv.Key)) { row = kv.Value; found = true; break; }
            if (!found) return false;
            // 距離は大きさ（拡大率）に比例させる（大きなボスは歩幅も大きい）。
            float scale = Mathf.Max(0.5f, view.transform.lossyScale.x);
            var st = so.FindProperty("_settings");
            st.FindPropertyRelative("LungeScale").floatValue = row.LungeScale;
            st.FindPropertyRelative("MinLunge").floatValue = row.MinLunge * scale;
            st.FindPropertyRelative("LungeMinRatio").floatValue = row.LungeMinRatio;
            st.FindPropertyRelative("DodgeChance").floatValue = row.DodgeChance;
            st.FindPropertyRelative("DodgeRange").floatValue = row.DodgeRange * scale;
            if (row.StepDistance > 0f)
            {
                st.FindPropertyRelative("StepChance").floatValue = row.StepChance;
                st.FindPropertyRelative("StepRange").floatValue = row.StepRange * scale;
                st.FindPropertyRelative("StepDistance").floatValue = row.StepDistance * scale;
                st.FindPropertyRelative("StepSeconds").floatValue = row.StepSeconds;
                st.FindPropertyRelative("StepEndPoint").floatValue = 0.85f;
                st.FindPropertyRelative("StepSideRatio").floatValue = row.StepSideRatio;
                st.FindPropertyRelative("StepAttackChance").floatValue = row.StepAttackChance;
                st.FindPropertyRelative("StepCooldown").floatValue = row.StepCooldown;
            }
            st.FindPropertyRelative("StrafeChance").floatValue = row.StrafeChance;
            // 体勢の溜まりにくさ（目標はラストライツが 1 戦に 1〜2 回）。通常は共通値で、個別指定があるボスだけ上書きする。
            // 回復の遅延は 3 秒に延ばし、その後の戻りは 2.5 倍（遅れてから一気に戻す）、ダウン明け 12 秒は削れが半分。
            st.FindPropertyRelative("PoiseDamageScale").floatValue =
                row.PoiseDamageScaleOverride > 0f ? row.PoiseDamageScaleOverride : PoiseDamageScale;
            st.FindPropertyRelative("PoiseRegenDelay").floatValue = PoiseRegenDelay;
            st.FindPropertyRelative("PoiseRegenMultiplier").floatValue = PoiseRegenMultiplier;
            st.FindPropertyRelative("PostKnockdownSeconds").floatValue = PostKnockdownSeconds;
            st.FindPropertyRelative("PostKnockdownPoiseScale").floatValue = PostKnockdownPoiseScale;
            // 被弾の反応（機騎士だけ）。のけぞりのモーションは雑魚と同じ被弾パック（R_*）を Animator に足す。
            st.FindPropertyRelative("FlinchDamage").floatValue = row.FlinchDamage;
            st.FindPropertyRelative("FlinchCooldown").floatValue = row.FlinchCooldown;
            st.FindPropertyRelative("FlinchPush").floatValue = row.FlinchPush * scale;
            // 横歩きの速さは、表を当てる前の値（初回に覚える）に倍率を掛ける＝何度当てても膨らまない。
            var baseStrafe = so.FindProperty("_baseStrafeSpeed");
            float strafe = st.FindPropertyRelative("StrafeSpeed").floatValue;
            if (baseStrafe != null)
            {
                if (baseStrafe.floatValue <= 0f) baseStrafe.floatValue = strafe;
                st.FindPropertyRelative("StrafeSpeed").floatValue = baseStrafe.floatValue * row.StrafeSpeedScale;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            if (row.NeedsStepStates) EnsureStepStates(view);
            if (row.FlinchDamage > 0f) EnsureReactionStates(view);
            Debug.Log($"[BossMobility] {name}：踏み込み ×{row.LungeScale}・避ける {row.DodgeChance:P0}・ステップ {row.StepDistance * scale:F1}m");
            return true;
        }

        /// <summary>
        /// 機騎士の Animator に被弾の反応のステート（R_*）を足す。クリップは人型（Frank の被弾パック）なので Frank の体の機騎士にそのまま使える。
        /// 先に <c>Tinker/Grunt/Build Reaction Clips</c> でクリップを取り出しておく。
        /// </summary>
        static void EnsureReactionStates(BossView view)
        {
            var animator = view.GetComponentInChildren<Animator>();
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) return;
            var clips = TinkerTinker.Grunt.EditorTools.ReactionClipBuilder.LoadClips();
            if (clips.Count == 0) { Debug.LogWarning("[BossMobility] 被弾の反応のクリップがありません（Tinker/Grunt/Build Reaction Clips を先に）。"); return; }
            TinkerTinker.Grunt.EditorTools.ReactionClipBuilder.AddStates(AssetDatabase.GetAssetPath(controller), clips);
        }

        /// <summary>大きなボスの Animator に Step_L/R/B が無ければ、横歩き（Step_B は後ろ歩き、無ければ横歩き）のクリップで足す（1.8 倍速）。</summary>
        static void EnsureStepStates(BossView view)
        {
            var animator = view.GetComponentInChildren<Animator>();
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) return;
            var sm = controller.layers[0].stateMachine;
            Motion Find(string state)
            {
                foreach (var cs in sm.states) if (cs.state.name == state) return cs.state.motion;
                return null;
            }
            bool Has(string state) => Find(state) != null || System.Array.Exists(sm.states, cs => cs.state.name == state);
            void Add(string state, Motion motion, Vector3 pos)
            {
                if (Has(state) || motion == null) return;
                var st = sm.AddState(state, pos);
                st.motion = motion;
                st.speed = 1.8f;
            }
            var left = Find(BossModel.AnimStrafeL);
            var right = Find(BossModel.AnimStrafeR);
            Add(BossModel.AnimStepL, left, new Vector3(900, 300, 0));
            Add(BossModel.AnimStepR, right, new Vector3(900, 360, 0));
            Add(BossModel.AnimStepB, Find("Walk_B") ?? left, new Vector3(900, 420, 0));
            EditorUtility.SetDirty(controller);
        }
    }
}

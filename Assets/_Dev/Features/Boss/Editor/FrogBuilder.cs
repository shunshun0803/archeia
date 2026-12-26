using System.Collections.Generic;
using System.Reflection;
using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using TinkerTinker.LockOn;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 3 章のボス「霧喰らいのバトラクス」（Sci-Fi Frog）を組み立てる。沼の組み立て（MarshBuilder → MarshBossBuilder）が霧の炉の祭殿に置く。
    /// 何度実行しても同じ結果になる（開いているシーンの RootName を作り直す）。作りはカニ（CrabBuilder）と同じ。
    ///
    /// 【見た目】パックの色違い 3（鎧が赤く光る）。体の光は黄色いので、発光の色を赤橙に掛けて侵された番人にそろえる。
    ///  パックのマテリアルは Standard（URP では描けない）→ 同じテクスチャで URP/Lit の複製 `Boss/Materials/FrogCorrupted_*.mat`。
    ///  背中にロケットの発射台、口から 7m 伸びる鎖の舌。素の高さ 3.5m を 1.3 倍。
    /// 【クリップ】Generic・アバター無し。跳びのしかかり（Attack3）は root ごと 8.3m、舌の引き寄せ（Attack4）は 4.2m 前へ出るので、
    ///  .anim に複製して root の前後左右を固定し（上下は残す）、移動は踏み込み（LungeDistance）で付ける（カニと同じ）。
    ///  複製は `_Dev/Animation/Frog/*.anim`（git 対象外・.meta はコミット）。
    /// 【戦い方】第 1 形態：噛みつき・両手の叩きつけ・左右の払い・舌の鞭（7m 届く）・ロケットの斉射・跳びのしかかり（8m）。
    ///  ときどき霧への大跳躍（BossSettings.Leap*）＝高く跳んで霧の上へ消え、プレイヤーのいた所へ落ちてくる（着地点に赤い予告の円）。
    ///  第 2 形態（HP 60%）：祭殿に霧が満ち（BossArena.OnPhaseShift → MarshFogController.SetBoost）、大跳躍を 3 回続ける。
    ///  濃い霧の中では予告の円も見えない＝祭殿の四隅の残り火の灯籠を灯すと、その光の中だけ晴れて見える（灯守の戦い）。
    /// 【登場】霧の上から落ちてきて（着地＝JumpEnd の衝撃波）、咆哮＝名乗り。
    /// </summary>
    public static class FrogBuilder
    {
        public const string RootName = "Boss_SciFiFrog";
        const string PrefabPath = "Assets/Sci-Fi Boss pack/Prefab/Sci-Fi Frog Skin3.prefab";
        const string PackClipFolder = "Assets/Sci-Fi Boss pack/Sci-Fi Frog/Animations/Anim_SciFi_Frog@";
        const string PackMatFolder = "Assets/Sci-Fi Boss pack/Sci-Fi Frog/Materials/Skin3/Mat_SciFi_Frog_";
        const string ClipFolder = "Assets/_Dev/Animation/Frog/";
        const string ControllerPath = "Assets/_Dev/Animation/BossFrog.controller";
        const string MovesetPath = "Assets/_Dev/Features/Boss/Data/FrogMoveset.asset";
        const string MatFolder = "Assets/_Dev/Features/Boss/Materials/";
        const string DonorScene = "Assets/_Dev/Scenes/Dev.unity";
        const float S = 1.3f;

        /// <summary>カエルを組む（spot に facing で置き、arena を部屋にする）。組んだ BossView を返す。</summary>
        public static BossView Build(Vector3 spot, Quaternion facing, BossArena arena)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogWarning("[FrogBuilder] Sci-Fi Boss pack のカエルが見つかりません（THIRDPARTY_ASSETS.md 参照）。"); return null; }
            var scene = EditorSceneManager.GetActiveScene();
            UnityEngine.SceneManagement.Scene donorScene = default;
            BossView dragon = FindDragon();
            if (dragon == null && scene.path != DonorScene)
            {
                donorScene = EditorSceneManager.OpenScene(DonorScene, OpenSceneMode.Additive);
                dragon = FindDragon();
            }
            try
            {
                if (dragon == null) { Debug.LogWarning("[FrogBuilder] ドラゴンが見つかりません（部品を借ります）。"); return null; }
                return BuildWith(prefab, dragon, scene, spot, facing, arena);
            }
            finally
            {
                if (donorScene.IsValid()) EditorSceneManager.CloseScene(donorScene, true);
                EditorSceneManager.SetActiveScene(scene);
            }
        }

        /// <summary>部品を借りるドラゴン（第 1 章の最後のボス）。カエル自身・カニは除く。</summary>
        static BossView FindDragon()
        {
            foreach (var v in Object.FindObjectsByType<BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.IsFinalBoss && v.gameObject.name.Contains("Dragon")) return v;
            return null;
        }

        static BossView BuildWith(GameObject prefab, BossView dragon, UnityEngine.SceneManagement.Scene scene, Vector3 spot, Quaternion facing, BossArena arena)
        {
            var controller = BuildController();
            var moveset = BuildMoveset();

            foreach (var r in scene.GetRootGameObjects()) if (r.name == RootName) Object.DestroyImmediate(r);
            var root = new GameObject(RootName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetPositionAndRotation(spot, facing);
            root.transform.localScale = Vector3.one * S;

            // --- 見た目 ---
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Dress(model);

            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;

            // --- 食らい判定（頭と背中の発射台が弱点、手は硬い）---
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            Hurt("Hurt_Body", B("pelvis"), Vector3.zero, 1.7f * S, 1f, hurtLayer);
            Hurt("Hurt_Chest", B("spine_03"), Vector3.zero, 1.4f * S, 1f, hurtLayer);
            Hurt("Hurt_Head", B("head"), Vector3.zero, 0.9f * S, 1.3f, hurtLayer);
            Hurt("Hurt_Launcher", B("RocketLauncherJoint"), Vector3.zero, 0.9f * S, 1.4f, hurtLayer);
            Hurt("Hurt_ThighL", B("thigh_l"), Vector3.zero, 0.8f * S, 1f, hurtLayer);
            Hurt("Hurt_ThighR", B("thigh_r"), Vector3.zero, 0.8f * S, 1f, hurtLayer);
            Hurt("Hurt_HandL", B("hand_l"), Vector3.zero, 0.6f * S, 0.6f, hurtLayer);
            Hurt("Hurt_HandR", B("hand_r"), Vector3.zero, 0.6f * S, 0.6f, hurtLayer);

            // --- 攻撃の当たり判定（舌・両手・頭・体）と軌跡 ---
            var dragonTrail = dragon.GetComponentInChildren<WeaponTrail>(true);
            Hitbox(root.transform, "Tongue", B("JawJoint"), B("Chain41"), 0.6f * S, dragonTrail);
            Hitbox(root.transform, "HandL", B("lowerarm_l"), B("hand_l"), 0.8f * S, dragonTrail);
            Hitbox(root.transform, "HandR", B("lowerarm_r"), B("hand_r"), 0.8f * S, dragonTrail);
            Hitbox(root.transform, "Head", B("head"), null, 1.1f * S, null);
            Hitbox(root.transform, "Body", B("pelvis"), null, 2.2f * S, null);

            // --- ロックオン（胸、部位＝頭・背中の発射台・左右の腿）---
            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("_point").objectReferenceValue = B("spine_03");
            lso.FindProperty("_heightOffset").floatValue = 0.3f;
            lso.FindProperty("_framingRadius").floatValue = 3.5f;
            var parts = lso.FindProperty("_parts");
            var partBones = new[] { B("head"), B("RocketLauncherJoint"), B("thigh_l"), B("thigh_r") };
            parts.arraySize = partBones.Length;
            for (int i = 0; i < partBones.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = partBones[i];
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- ロケット（ドラゴンの光弾の部品を写して赤橙に）・衝撃波・稲妻 ---
            var launcher = root.AddComponent<BossProjectileLauncher>();
            var dl = dragon.GetComponent<BossProjectileLauncher>();
            if (dl != null) EditorUtility.CopySerialized(dl, launcher);
            var lso2 = new SerializedObject(launcher);
            lso2.FindProperty("_orbColor").colorValue = new Color(3f, 0.9f, 0.3f, 1f);
            lso2.FindProperty("_orbSize").floatValue = 0.8f;
            lso2.ApplyModifiedPropertiesWithoutUndo();
            var bolts = root.AddComponent<LightningBolts>();
            var db = dragon.GetComponent<LightningBolts>();
            if (db != null) EditorUtility.CopySerialized(db, bolts);

            // --- 頭脳の View ---
            var view = root.AddComponent<BossView>();
            var vso = new SerializedObject(view);
            vso.FindProperty("_animator").objectReferenceValue = animator;
            vso.FindProperty("_moveset").objectReferenceValue = moveset;
            vso.FindProperty("_lockOnTarget").objectReferenceValue = lockOn;
            vso.FindProperty("_launcher").objectReferenceValue = launcher;
            vso.FindProperty("_muzzle").objectReferenceValue = B("Rocket_l1") ?? B("head");
            vso.FindProperty("_displayName").stringValue = "澱み呑みの聖骸バトラクス";
            vso.FindProperty("_epithet").stringValue = "霧炉の聖骸";
            vso.FindProperty("_introLine").stringValue = "";
            vso.FindProperty("_finalBoss").boolValue = true;
            vso.FindProperty("_voice").enumValueIndex = (int)BossVoice.Frog; // 音の鳴らし分け（水の生き物のうなり・カエルの鳴き声）
            vso.FindProperty("_crossFade").floatValue = 0.25f;
            vso.FindProperty("_groundMask").intValue = 1 << 0; // 地形だけ
            vso.FindProperty("_bodyStart").vector3Value = new Vector3(0f, 0f, -1.4f);
            vso.FindProperty("_bodyEnd").vector3Value = new Vector3(0f, 0f, 1.2f);
            vso.FindProperty("_bodyRadius").floatValue = 1.6f * S;
            vso.FindProperty("_geyserWarningColor").colorValue = new Color(1.6f, 0.25f, 0.15f, 1f); // 大跳躍の着地点の予告（赤）
            vso.ApplyModifiedPropertiesWithoutUndo();
            typeof(BossView).GetField("_settings", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, Settings());

            // --- DI（プレイヤーのスコープの子）と部屋 ---
            var scope = root.AddComponent<BossScope>();
            var sso = new SerializedObject(scope);
            sso.FindProperty("parentReference.TypeName").stringValue = "TinkerTinker.PlayerController.PlayerControllerScope";
            sso.FindProperty("_arena").objectReferenceValue = arena;
            sso.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            BossMobility.Apply(view); // 動きの大きさ（踏み込み・ステップ・跳んで避ける・回り込み）は表で当てる
            Debug.Log($"[FrogBuilder] ボス「霧喰らいのバトラクス」を組み立てました（{spot}）。");
            return view;
        }

        static void Hurt(string name, Transform bone, Vector3 localOffset, float worldRadius, float multiplier, int layer)
        {
            if (bone == null) { Debug.LogWarning($"[FrogBuilder] 骨が見つかりません: {name}"); return; }
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            go.transform.localPosition = localOffset;
            Vector3 ls = bone.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, ls.x), 1f / Mathf.Max(1e-4f, ls.y), 1f / Mathf.Max(1e-4f, ls.z));
            go.layer = layer;
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = worldRadius;
            var h = go.AddComponent<Hurtbox>();
            var so = new SerializedObject(h);
            so.FindProperty("_damageMultiplier").floatValue = multiplier;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Hitbox(Transform root, string part, Transform start, Transform end, float radius, WeaponTrail donorTrail)
        {
            if (start == null) { Debug.LogWarning($"[FrogBuilder] 骨が見つかりません: {part}"); return; }
            var go = new GameObject("Hitbox_" + part);
            go.transform.SetParent(start, false);
            var hb = go.AddComponent<AttackHitbox>();
            var so = new SerializedObject(hb);
            so.FindProperty("_partName").stringValue = part;
            so.FindProperty("_start").objectReferenceValue = start;
            so.FindProperty("_end").objectReferenceValue = end;
            so.FindProperty("_radius").floatValue = radius;
            if (donorTrail != null && end != null)
            {
                var trail = Object.Instantiate(donorTrail.gameObject, root).GetComponent<WeaponTrail>();
                trail.name = "Trail_" + part;
                var tso = new SerializedObject(trail);
                tso.FindProperty("_bladeBase").objectReferenceValue = start;
                tso.FindProperty("_bladeTip").objectReferenceValue = end;
                tso.FindProperty("_tipExtension").floatValue = 0.3f;
                tso.ApplyModifiedPropertiesWithoutUndo();
                so.FindProperty("_trail").objectReferenceValue = trail;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- 調整値

        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 1100f;
            s.MaxPoise = 180f;
            s.KnockdownSeconds = 4f;
            s.AttackPower = 1.05f;
            s.Phase2Threshold = 0.6f;
            s.BaseSpeed = 1f;
            s.Phase2Speed = 1.2f;
            s.EngageDistance = 0f;        // 祭殿に入ったら始まる
            s.WalkSpeed = 3f * S;
            s.TurnSpeed = 90f;
            s.IdleTurnSpeed = 60f;
            s.TurnThreshold = 181f;       // 旋回のクリップは使わない（滑らかに向き直る）
            s.StopDistance = 4f * S;
            s.StrafeChance = 0.3f;
            s.StrafeSeconds = new Vector2(0.8f, 1.6f);
            s.StrafeSpeed = 2f * S;
            s.StrafeRange = new Vector2(4f, 12f);
            s.FollowUpChance = 0.45f;
            s.Phase2FollowUpBonus = 0.25f;
            s.MaxFollowUps = 2;
            s.ObserveSeconds = new Vector2(0.4f, 0.9f);
            s.FlightChance = 0f;
            // 霧への大跳躍：第 1 形態からときどき、第 2 形態は 3 回続ける（霧が満ちて予告が見えにくい＝灯籠の光の中で戦う）。
            s.LeapChance = 0.22f;
            s.LeapPhase = 1;
            s.LeapCooldown = 10f;
            s.LeapChain = 3;
            s.LeapTakeOffPoint = 0.8f;    // JumpStart で地面を蹴る所（手足の速さの山 0.77〜0.93）
            s.LeapAltitude = 22f;
            s.LeapRiseSeconds = 0.5f;
            s.LeapHangSeconds = 1.5f;
            s.LeapFallSeconds = 0.4f;
            s.LeapDamage = 26f;
            s.LeapBlastRadius = 6f;
            s.LeapRecoverySeconds = 1.8f;
            // 登場：霧の上から落ちてくる。
            s.EntranceFromSky = true;
            s.EntranceAltitude = 22f;
            s.EntranceSeconds = 1.2f;
            s.LandingImpactPoint = 0.25f; // JumpEnd で地面を叩く所
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 16f;
            s.LandingBlastRadius = 6f;
            s.RoarPeakPoint = 0.3f;
            s.RoarDamage = 0f;
            s.ProjectileDamage = 12f;     // ロケット
            s.ProjectileSpeed = 16f;
            s.ProjectileBlastRadius = 2.5f;
            // 頭脳：プレイヤーの行動（回復・ガード・回避・空振り・距離）を読んで技を選ぶ（Brain/FrogBrain）。
            s.Brain = BossBrainKind.Frog;
            return s;
        }

        // ---------------------------------------------------------------- 技データ

        static BossHitWindow Hit(string part, float from, float to, float damage, bool ground = false) =>
            GeneralBuilder.Hit(part, from, to, damage, ground);

        static BossAttackDefinition Def(string name, string state, float clipLength, float minRange, float maxRange, float maxAngle,
                                        float weight, float cooldown, float trackUntil, float endPoint, float recovery,
                                        float lunge, Vector2 lungeWindow, BossHitWindow[] hits, int[] follow = null, int phase = 1, float delay = 0f)
        {
            var d = GeneralBuilder.Def(S, name, state, clipLength, minRange, maxRange, maxAngle, weight, cooldown, trackUntil, endPoint,
                                       recovery, lunge, lungeWindow, hits, follow, phase, delay);
            d.RecoverySeconds = recovery;
            d.TrackTurnSpeed = 110f;
            return d;
        }

        /// <summary>
        /// 技データ。当たり区間は部位（頭・手・舌の先 Chain41）の速さの山（実測）から決めた。
        ///  0 噛みつき（Attack1：頭 0.47〜0.50、届き 1.5m）
        ///  1 両手の叩きつけ（Attack2：両手を 4.3m の高さへ振り上げ 0.52〜0.55 に前 2.5m の地面を叩く＝衝撃波。溜めあり）
        ///  2 跳びのしかかり（Attack3：root ごと 8.3m 跳んで 0.40〜0.52 に両手と体で押しつぶす＝衝撃波）
        ///  3 舌の引き寄せ（Attack4：舌が 0.48〜0.57 に 7m 伸び、0.73〜0.78 に 4m 踏み込んで両手）
        ///  4 舌の二連鞭（Attack5：舌 7m を 0.48〜0.53 と 0.72〜0.75。溜めあり）
        ///  5 ロケットの斉射（Attack6Shoot：背中の発射台から 4 発）
        ///  6 左の払い（Attack7：左手 0.55〜0.63、届き 3.1m）→ 7 右の払い（Attack9：右手 0.55〜0.63）
        ///  8 噛み砕き（Attack8：頭 0.48〜0.52）
        ///  9 舌の薙ぎ（Attack10、第 2 形態：舌 7.4m を 0.60〜0.65 と 0.85〜0.92）
        /// </summary>
        static BossMoveset BuildMoveset()
        {
            var ms = AssetDatabase.LoadAssetAtPath<BossMoveset>(MovesetPath);
            if (ms == null)
            {
                ms = ScriptableObject.CreateInstance<BossMoveset>();
                AssetDatabase.CreateAsset(ms, MovesetPath);
            }
            var rockets = Def("ロケットの斉射", "FR_Attack6Shoot", 1.5f, 6f, 24f, 70f, 1.2f, 6f, 0.6f, 0.9f, 0.8f, 0f, Vector2.zero,
                              new BossHitWindow[0]);
            rockets.ProjectileCount = 4;
            rockets.ProjectileWindow = new Vector2(0.3f, 0.8f);
            ms.Attacks = new List<BossAttackDefinition>
            {
                Def("噛みつき", "FR_Attack1", 2.13f, 0f, 4.5f, 45f, 2f, 0f, 0.4f, 0.8f, 0.9f, 1.2f, new Vector2(0.35f, 0.48f),
                    new[] { Hit("Head", 0.44f, 0.53f, 18f) }),
                Def("両手の叩きつけ", "FR_Attack2", 3.0f, 0f, 5.5f, 45f, 1.5f, 3f, 0.45f, 0.8f, 1.2f, 1f, new Vector2(0.45f, 0.52f),
                    new[] { Hit("HandL", 0.50f, 0.58f, 24f, ground: true), Hit("HandR", 0.50f, 0.58f, 24f) }, delay: 0.3f),
                Def("跳びのしかかり", "FR_Attack3", 2.33f, 5f, 14f, 35f, 1.3f, 6f, 0.3f, 0.8f, 1.4f, 8f, new Vector2(0.2f, 0.45f),
                    new[] { Hit("Body", 0.40f, 0.54f, 28f, ground: true), Hit("HandL", 0.40f, 0.54f, 22f), Hit("HandR", 0.40f, 0.54f, 22f) }),
                Def("舌の引き寄せ", "FR_Attack4", 2.83f, 3f, 9f, 30f, 1.2f, 4f, 0.45f, 0.85f, 1.2f, 4f, new Vector2(0.6f, 0.75f),
                    new[] { Hit("Tongue", 0.46f, 0.58f, 14f), Hit("HandL", 0.71f, 0.80f, 18f), Hit("HandR", 0.71f, 0.80f, 18f) }),
                Def("舌の二連鞭", "FR_Attack5", 2.83f, 2f, 8.5f, 30f, 1.5f, 3f, 0.45f, 0.85f, 1.0f, 0f, Vector2.zero,
                    new[] { Hit("Tongue", 0.46f, 0.55f, 12f), Hit("Tongue", 0.70f, 0.77f, 12f) }, delay: 0.3f),
                rockets,
                Def("左の払い", "FR_Attack7", 1.83f, 0f, 5f, 70f, 1.5f, 0f, 0.5f, 0.8f, 0.8f, 1.2f, new Vector2(0.45f, 0.6f),
                    new[] { Hit("HandL", 0.53f, 0.65f, 15f) }, follow: new[] { 7 }),
                Def("右の払い", "FR_Attack9", 1.87f, 0f, 5f, 70f, 1.5f, 0f, 0.5f, 0.8f, 0.8f, 1.2f, new Vector2(0.45f, 0.6f),
                    new[] { Hit("HandR", 0.53f, 0.65f, 15f) }),
                Def("噛み砕き", "FR_Attack8", 2.17f, 0f, 4.5f, 45f, 1f, 2f, 0.42f, 0.8f, 0.9f, 1.2f, new Vector2(0.38f, 0.5f),
                    new[] { Hit("Head", 0.46f, 0.55f, 20f) }),
                Def("舌の薙ぎ", "FR_Attack10", 2.0f, 2f, 9f, 60f, 1.5f, 3f, 0.55f, 0.95f, 1.0f, 0f, Vector2.zero,
                    new[] { Hit("Tongue", 0.58f, 0.67f, 16f), Hit("Tongue", 0.83f, 0.93f, 14f) }, phase: 2),
            };
            // 技の性格（頭脳が場面に合う技を選ぶ手がかり。並びは上の技の順）。
            var tags = new[]
            {
                BossMoveTags.Fast,                              // 0 噛みつき
                BossMoveTags.GuardBreak,                        // 1 両手の叩きつけ（衝撃波）
                BossMoveTags.GapCloser | BossMoveTags.GuardBreak, // 2 跳びのしかかり（8m）
                BossMoveTags.GapCloser,                         // 3 舌の引き寄せ
                BossMoveTags.MultiHit,                          // 4 舌の二連鞭
                BossMoveTags.Ranged,                            // 5 ロケットの斉射
                BossMoveTags.Fast | BossMoveTags.Sweep,         // 6 左の払い
                BossMoveTags.Fast | BossMoveTags.Sweep,         // 7 右の払い
                BossMoveTags.Fast,                              // 8 噛み砕き
                BossMoveTags.MultiHit | BossMoveTags.Sweep,     // 9 舌の薙ぎ（第 2 形態）
            };
            for (int i = 0; i < ms.Attacks.Count && i < tags.Length; i++) ms.Attacks[i].Tags = tags[i];
            EditorUtility.SetDirty(ms);
            return ms;
        }

        // ---------------------------------------------------------------- クリップと Animator

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle1"),
            (BossModel.AnimWalk, "Walk_F"),
            (BossModel.AnimStrafeL, "Walk_L"),
            (BossModel.AnimStrafeR, "Walk_R"),
            (BossModel.AnimTurnL, "Walk_L"),
            (BossModel.AnimTurnR, "Walk_R"),
            (BossModel.AnimTurn180, "Walk_L"),
            (BossModel.AnimRoar, "Roar"),
            (BossModel.AnimKnockStart, "KnockOutStart"),
            (BossModel.AnimKnockLoop, "KnockOutLoop"),
            (BossModel.AnimKnockEnd, "KnockOutEnd"),
            (BossModel.AnimDeath, "Death1"),
            (BossModel.AnimStagger, "GetHit_F"),
            (BossModel.AnimHover, "JumpLoop"),           // 登場：霧の上から落ちてくる間
            (BossModel.AnimFly, "JumpLoop"),
            (BossModel.AnimAirRoar, "Roar"),
            (BossModel.AnimTakeOff, "JumpStart"),
            (BossModel.AnimLanding, "JumpEnd"),          // 登場の着地
            (BossModel.AnimLeapStart, "JumpStart"),
            (BossModel.AnimLeapAir, "JumpLoop"),
            (BossModel.AnimLeapLand, "JumpEnd"),
            ("FR_Attack1", "Attack1"), ("FR_Attack2", "Attack2"), ("FR_Attack3", "Attack3"), ("FR_Attack4", "Attack4"),
            ("FR_Attack5", "Attack5"), ("FR_Attack6Shoot", "Attack6Shoot"), ("FR_Attack7", "Attack7"), ("FR_Attack8", "Attack8"),
            ("FR_Attack9", "Attack9"), ("FR_Attack10", "Attack10"),
        };

        static readonly HashSet<string> LoopClips = new() { "Idle1", "Walk_F", "Walk_L", "Walk_R", "JumpLoop", "KnockOutLoop" };

        /// <summary>パックのクリップを .anim に複製し、ループを付け、root の前後左右を最初の値で固定する（上下は残す）。</summary>
        static Dictionary<string, AnimationClip> PrepareClips()
        {
            if (!AssetDatabase.IsValidFolder(ClipFolder.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Frog");
            var result = new Dictionary<string, AnimationClip>();
            var names = new HashSet<string>();
            foreach (var (_, clip) in StateMap) names.Add(clip);
            foreach (var name in names)
            {
                string dst = ClipFolder + "Frog_" + name + ".anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null) { result[name] = existing; continue; }
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(PackClipFolder + name + ".fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) src = c;
                if (src == null) { Debug.LogWarning($"[FrogBuilder] クリップが見つかりません: {name}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = "Frog_" + name;
                foreach (var b in AnimationUtility.GetCurveBindings(copy))
                {
                    if (b.path != "root" || (b.propertyName != "m_LocalPosition.x" && b.propertyName != "m_LocalPosition.z")) continue;
                    var curve = AnimationUtility.GetEditorCurve(copy, b);
                    float v = curve.length > 0 ? curve.keys[0].value : 0f;
                    AnimationUtility.SetEditorCurve(copy, b, AnimationCurve.Constant(0f, copy.length, v));
                }
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = LoopClips.Contains(name);
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                AssetDatabase.CreateAsset(copy, dst);
                result[name] = copy;
            }
            return result;
        }

        static AnimatorController BuildController()
        {
            var clips = PrepareClips();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = controller.layers[0].stateMachine;
            foreach (var cs in sm.states) sm.RemoveState(cs.state);
            int i = 0;
            foreach (var (state, clip) in StateMap)
            {
                var st = sm.AddState(state, new Vector3(300 + (i % 4) * 220, (i / 4) * 70, 0));
                clips.TryGetValue(clip, out var c);
                st.motion = c;
                st.writeDefaultValues = true;
                if (state == BossModel.AnimIdle) sm.defaultState = st;
                i++;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------------------------------------------------------- 見た目

        /// <summary>色違い 3（鎧が赤）のテクスチャで URP/Lit の複製を作り、発光を強める。体の黄色い光は赤橙に掛け合わせる。</summary>
        static void Dress(GameObject model)
        {
            var mats = new Dictionary<string, Material>
            {
                ["Armor"] = MakeMaterial("Armor", new Color(5f, 1.2f, 0.8f)),
                ["Body"] = MakeMaterial("Body", new Color(5f, 0.9f, 0.4f)),
            };
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    foreach (var kv in mats) if (ms[i].name.Contains("_" + kv.Key + "_")) ms[i] = kv.Value;
                }
                r.sharedMaterials = ms;
            }
        }

        static Material MakeMaterial(string part, Color emission)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(PackMatFolder + part + "_Skin3.mat");
            string path = MatFolder + "FrogCorrupted_" + part + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            if (src != null)
            {
                m.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
                m.SetColor("_BaseColor", Color.white);
                if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); }
                if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap") != null)
                {
                    m.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                m.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
            }
            m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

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
    /// 第 5 章の最後のボス「嵐牙の番人テュポーン」（Sci-Fi Shark）を組み立てる。嵐の祭壇の組み立て（FortressBossBuilder）が置く。
    /// 何度実行しても同じ結果になる（開いているシーンの RootName を作り直す）。作りはヘビ（SnakeBuilder）・カニ（CrabBuilder）と同じ。
    ///
    /// 【見た目】パックの色違い 4（Body の発光テクスチャが青白い）の材質を URP/Lit の複製にして、発光色を乗算で赤へ寄せる（侵された番人）。
    ///  発光テクスチャが青白＝乗算の色で赤にも紫白にもなる（嵐の形態で SharkPresenter が MaterialPropertyBlock で紫白へ）。鎧には発光が無い。
    ///  素の背丈は 2.5m ほど（人型に近い二足の鮫）を 1.4 倍＝約 3.5m。44m の甲板で戦うので大きめ。
    /// 【クリップ】Generic・アバター無し。突進（Attack4）だけ root ごと 6.4m 前へ出るので、.anim に複製して root の前後左右を固定し、
    ///  移動は踏み込み（LungeDistance）で付ける（カニ・カエルと同じ）。複製は `_Dev/Animation/Shark/*.anim`（git 対象外・.meta はコミット）。
    /// 【当たり区間】頭・顎・両手・尾の先の速さの山を実測（Tinker/Boss/Measure Shark Moves、Captures/shark_measure.txt）して決めた。コメントは BuildMoveset。
    /// 【登場】祭壇の地面（水）の下から飛び出す（EntranceAltitude が負＝カニ・ヘビと同じ）。咆哮＝名乗り。
    /// 【形態】HP 60% 以下＝嵐（SharkPresenter が嵐の目を祭壇へ・雷の道・雷を呼ぶ・避雷針の痺れ）／HP 30% 以下＝甲板が沈み、大跳躍（LeapAltitude 負）で
    ///  潜って足元から飛び出す水中の形態（SharkSwimTuning）。第 3 形態の調整値は BossView.OverrideSettings で戦闘中に差し替える。
    /// </summary>
    public static class SharkBuilder
    {
        public const string RootName = "Boss_SciFiShark";
        public const string DisplayName = "嵐牙の聖骸テュポーン";
        public const string Epithet = "嵐壁の聖骸";
        public const string IntroLine = "……終わらぬ嵐の海へ沈め、灯守";

        const string PrefabPath = "Assets/Sci-Fi Boss pack/Prefab/Sci-Fi Shark Skin4.prefab";
        const string PackClipFolder = "Assets/Sci-Fi Boss pack/Sci-Fi Shark/Animations/Anim_SciFi_Shark@";
        const string PackMatFolder = "Assets/Sci-Fi Boss pack/Sci-Fi Shark/Materials/Skin4/Mat_Sci-Fi Shark_";
        const string ClipFolder = "Assets/_Dev/Animation/Shark/";
        const string ControllerPath = "Assets/_Dev/Animation/BossShark.controller";
        const string MovesetPath = "Assets/_Dev/Features/Boss/Data/SharkMoveset.asset";
        const string MatFolder = "Assets/_Dev/Features/Boss/Materials/";
        const string DonorScene = "Assets/_Dev/Scenes/Dev.unity";
        public const float S = 1.4f;

        /// <summary>技の番号（BuildMoveset の並びと同じ）。SharkConfig に書く：突進（雷の道）・技の始まりで雷を呼ぶ技。</summary>
        public static readonly int[] ChargeAttacks = { 6, 9 };
        public static readonly int[] CallStrikeAttacks = { 8, 2 };

        /// <summary>発光する材質（体）の名前。SharkPresenter が嵐の形態でこの材質の描画の発光色を紫白へ書き換える。</summary>
        public const string BodyMaterialName = "SharkCorrupted_Body";
        public static readonly Color BaseGlow = new Color(8f, 0.6f, 0.5f);   // 赤（発光テクスチャが青白いので乗算で赤へ）
        public static readonly Color StormGlow = new Color(4.5f, 3.2f, 6f);  // 嵐の紫白

        /// <summary>サメを組む（spot に facing で置き、arena を部屋にする）。組んだ BossView を返す。</summary>
        public static BossView Build(Vector3 spot, Quaternion facing, BossArena arena)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogWarning("[SharkBuilder] Sci-Fi Boss pack のサメが見つかりません（THIRDPARTY_ASSETS.md 参照）。"); return null; }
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
                if (dragon == null) { Debug.LogWarning("[SharkBuilder] ドラゴンが見つかりません（部品を借ります）。"); return null; }
                return BuildWith(prefab, dragon, scene, spot, facing, arena);
            }
            finally
            {
                if (donorScene.IsValid()) EditorSceneManager.CloseScene(donorScene, true);
                EditorSceneManager.SetActiveScene(scene);
            }
        }

        /// <summary>部品（軌跡・光弾・稲妻）を借りるドラゴン：名前に Dragon を含む最後のボス。</summary>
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

            // --- 食らい判定（頭が弱点、背びれの根元も通りやすい、腕・尾は少し硬い）---
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            Hurt("Hurt_Head", B("head"), Vector3.zero, 0.62f * S, 1.4f, hurtLayer);
            Hurt("Hurt_Jaw", B("Jaw"), Vector3.zero, 0.45f * S, 1.2f, hurtLayer);
            Hurt("Hurt_Neck", B("neck_01"), Vector3.zero, 0.5f * S, 1.1f, hurtLayer);
            Hurt("Hurt_Chest", B("spine_03"), Vector3.zero, 0.75f * S, 1f, hurtLayer);
            Hurt("Hurt_Spine", B("spine_02"), Vector3.zero, 0.75f * S, 1f, hurtLayer);
            Hurt("Hurt_Pelvis", B("pelvis"), Vector3.zero, 0.7f * S, 1f, hurtLayer);
            Hurt("Hurt_FinSpine", B("Fin_Spine1"), Vector3.zero, 0.5f * S, 1.3f, hurtLayer);     // 背びれの根元＝弱点
            Hurt("Hurt_UpperArmR", B("upperarm_r"), Vector3.zero, 0.4f * S, 0.6f, hurtLayer);
            Hurt("Hurt_UpperArmL", B("upperarm_l"), Vector3.zero, 0.4f * S, 0.6f, hurtLayer);
            Hurt("Hurt_LowerArmR", B("lowerarm_r"), Vector3.zero, 0.4f * S, 0.6f, hurtLayer);
            Hurt("Hurt_LowerArmL", B("lowerarm_l"), Vector3.zero, 0.4f * S, 0.6f, hurtLayer);
            Hurt("Hurt_ThighR", B("thigh_r"), Vector3.zero, 0.45f * S, 0.9f, hurtLayer);
            Hurt("Hurt_ThighL", B("thigh_l"), Vector3.zero, 0.45f * S, 0.9f, hurtLayer);
            Hurt("Hurt_CalfR", B("calf_r"), Vector3.zero, 0.4f * S, 0.9f, hurtLayer);
            Hurt("Hurt_CalfL", B("calf_l"), Vector3.zero, 0.4f * S, 0.9f, hurtLayer);
            foreach (var n in new[] { "Tail", "Tail1", "Tail2", "Tail3" }) Hurt("Hurt_" + n, B(n), Vector3.zero, 0.45f * S, 0.8f, hurtLayer);

            // --- 攻撃の当たり判定（頭・両手・尾・体）と軌跡 ---
            var dragonTrail = dragon.GetComponentInChildren<WeaponTrail>(true);
            Hitbox(root.transform, "Head", B("head"), B("Jaw"), 0.62f * S, dragonTrail);
            Hitbox(root.transform, "ClawR", B("hand_r"), B("middle_02_r"), 0.55f * S, dragonTrail);
            Hitbox(root.transform, "ClawL", B("hand_l"), B("middle_02_l"), 0.55f * S, dragonTrail);
            Hitbox(root.transform, "Tail", B("Tail1"), B("Tail3"), 0.5f * S, dragonTrail);
            Hitbox(root.transform, "TailTip", B("Tail2"), B("Tail3"), 0.45f * S, null);
            Hitbox(root.transform, "Body", B("spine_02"), null, 1.1f * S, null);

            // --- ロックオン（胸、部位＝頭・尾・背びれ）---
            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("_point").objectReferenceValue = B("spine_03");
            lso.FindProperty("_heightOffset").floatValue = 0.2f;
            lso.FindProperty("_framingRadius").floatValue = 3.2f;
            var parts = lso.FindProperty("_parts");
            var partBones = new[] { B("head"), B("Tail2"), B("Fin_Spine1") };
            parts.arraySize = partBones.Length;
            for (int i = 0; i < partBones.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = partBones[i];
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- 衝撃波の部品（ドラゴンの光弾を写して紫白に）・稲妻 ---
            var launcher = root.AddComponent<BossProjectileLauncher>();
            var dl = dragon.GetComponent<BossProjectileLauncher>();
            if (dl != null) EditorUtility.CopySerialized(dl, launcher);
            var lso2 = new SerializedObject(launcher);
            lso2.FindProperty("_orbColor").colorValue = new Color(1.6f, 1.4f, 3.4f, 1f);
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
            vso.FindProperty("_muzzle").objectReferenceValue = B("Jaw") ?? B("head");
            vso.FindProperty("_displayName").stringValue = DisplayName;
            vso.FindProperty("_epithet").stringValue = Epithet;
            vso.FindProperty("_introLine").stringValue = IntroLine;
            vso.FindProperty("_finalBoss").boolValue = true;
            vso.FindProperty("_voice").enumValueIndex = (int)BossVoice.Shark; // 低い唸りの咆哮・水を切る牙
            vso.FindProperty("_crossFade").floatValue = 0.2f;
            vso.FindProperty("_groundMask").intValue = 1 << 0; // 地形だけ（甲板・島の石に乗り上げない）
            vso.FindProperty("_bodyStart").vector3Value = new Vector3(0f, 0f, -1.2f);
            vso.FindProperty("_bodyEnd").vector3Value = new Vector3(0f, 0f, 0.5f);
            vso.FindProperty("_bodyRadius").floatValue = 0.9f * S;
            vso.FindProperty("_geyserColor").colorValue = new Color(1.3f, 1.5f, 2.6f, 1f);           // 水しぶきの柱（青白）
            vso.FindProperty("_geyserWarningColor").colorValue = new Color(0.6f, 0.75f, 1.8f, 1f);   // 足元から飛び出す所の予告（青白い泡の輪）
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
            Debug.Log($"[SharkBuilder] ボス「{DisplayName}」を組み立てました（{spot}）。");
            return view;
        }

        static void Hurt(string name, Transform bone, Vector3 localOffset, float worldRadius, float multiplier, int layer)
        {
            if (bone == null) { Debug.LogWarning($"[SharkBuilder] 骨が見つかりません: {name}"); return; }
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
            if (start == null) { Debug.LogWarning($"[SharkBuilder] 骨が見つかりません: {part}"); return; }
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

        /// <summary>
        /// 調整値。要塞では聖骸と遺兵の圧が重なるため、体勢を保ちながら HP と一撃の重さを抑える。
        /// 第 2 形態（HP 60%）＝嵐の形態は BossModel の形態 2（速さ・連携が上がる）に SharkPresenter の仕掛けが乗る。
        /// 大跳躍は第 1〜2 形態では使わない（LeapChance 0）。HP 30% で SharkPresenter が SharkSwimTuning を重ねて「泳ぐサメ」にする。
        /// </summary>
        internal const float BalanceHp = 1050f, BalanceAttack = 0.85f;

        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = BalanceHp;
            s.MaxPoise = 300f;
            s.KnockdownSeconds = 3.2f;
            s.AttackPower = BalanceAttack;
            s.Phase2Threshold = 0.6f;     // SharkRules.StormThreshold と同じ（嵐の形態）
            s.BaseSpeed = 1.18f;
            s.Phase2Speed = 1.38f;
            s.EngageDistance = 0f;        // 祭壇に入ったら始まる
            s.WalkSpeed = 5.2f * S;       // Run のクリップで詰める（突進型）
            s.TurnSpeed = 130f;
            s.IdleTurnSpeed = 80f;
            s.TurnThreshold = 181f;       // 旋回のクリップは使わない（滑らかに向き直る）
            s.StopDistance = 3.6f * S;
            s.StrafeChance = 0.2f;
            s.StrafeSeconds = new Vector2(0.7f, 1.4f);
            s.StrafeSpeed = 2.8f * S;
            s.StrafeRange = new Vector2(4f, 11f);
            s.FollowUpChance = 0.6f;
            s.Phase2FollowUpBonus = 0.25f;
            s.MaxFollowUps = 3;
            s.ObserveSeconds = new Vector2(0.15f, 0.45f);
            s.FlightChance = 0f;
            // 大跳躍（水中の形態）の土台：第 3 形態に入るまでは使わない。LeapPhase 以外の値は SharkSwimTuning が重ねる。
            s.LeapChance = 0f;
            s.LeapPhase = 1;
            // 登場：水の下から飛び出す（カニ・ヘビと同じ。名乗りの咆哮へ）。
            s.EntranceFromSky = true;
            s.EntranceAltitude = -8f;
            s.EntranceSeconds = 0.4f;
            s.EntranceGeysers = 8;        // 飛び出した足元を 2 重の輪の水柱が囲む
            s.LandingImpactPoint = 0.35f; // 噛み上げ（Attack6）の頭が上がりきる所
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 18f;
            s.LandingBlastRadius = 6f;
            s.RoarPeakPoint = 0.4f;
            s.RoarDamage = 0f;
            s.Brain = BossBrainKind.Shark; // 攻めっ気の強い頭脳（BrainProfile.Shark）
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
            d.RecoverySeconds = recovery * 0.75f; // 隙を詰める（攻めっ気の強いボス）
            d.TrackTurnSpeed = 150f;
            return d;
        }

        /// <summary>
        /// 技データ。当たり区間は頭・顎・両手・尾の先の速さの山（実測、Captures/shark_measure.txt の [進捗区間 最高速度 m/s]）から決めた。
        ///  0 噛みつき・右（Attack1：頭 0.37〜0.45 16m/s、右手 0.38〜0.50 48m/s）  1 噛みつき・左（Attack6：頭 0.38〜0.47、左手 0.40〜0.52 48m/s）
        ///  2 叩きつけ（Attack2：両手 0.53〜0.57 55〜65m/s・尾 0.50〜0.57。体ごと沈んで地面を叩く＝衝撃波。溜めあり）
        ///  3 尾の薙ぎ・右（Attack3：尾 0.43〜0.50 14m/s、頭 0.42〜0.47）  4 尾の薙ぎ・左（Attack7：尾 0.45〜0.52）  ＝横・後ろの相手へ
        ///  5 尾の回転（Attack5：尾 0.52〜0.68 22m/s、両手 0.58〜0.77）＝後ろ・横の相手へ
        ///  6 突進（Attack4：root が 6.4m 前へ。頭 0.37〜0.48 27m/s、両手 0.35〜0.48 31m/s。まっすぐで読める）
        ///  7 飛びかかり（Attack8：両手が地面すれすれを 0.35〜0.38 に 30m/s ＝地面を叩く → 頭 0.43〜0.48）＝間合いを詰める
        ///  8 挑発（Provoke：両手を掲げる 0.30〜0.37、顎 0.38〜0.45）＝予告。必ず大技（突進・飛びかかり・叩きつけ）へつなぐ
        ///  9 二連突進（第 2 形態：突進の後にもう一度。嵐の形態は雷の道を 2 本残す）
        /// </summary>
        static BossMoveset BuildMoveset()
        {
            var ms = AssetDatabase.LoadAssetAtPath<BossMoveset>(MovesetPath);
            if (ms == null)
            {
                ms = ScriptableObject.CreateInstance<BossMoveset>();
                AssetDatabase.CreateAsset(ms, MovesetPath);
            }
            var provoke = Def("挑発", "SH_Provoke", 2.5f, 0f, 24f, 100f, 1.4f, 7f, 0.7f, 0.9f, 0f, 0f, Vector2.zero,
                              new BossHitWindow[0], follow: new[] { 6, 7, 2 });
            provoke.ForceFollowUp = true; // 必ず大技へ（予告）
            var tailR = Def("尾の薙ぎ・右", "SH_Attack3", 2f, 0f, 8f, 150f, 1.2f, 2f, 0.3f, 0.75f, 0.9f, 0f, Vector2.zero,
                            new[] { Hit("Tail", 0.42f, 0.53f, 20f), Hit("TailTip", 0.42f, 0.53f, 20f), Hit("Head", 0.42f, 0.48f, 12f) });
            tailR.Angle = new Vector2(30f, 150f);
            var tailL = Def("尾の薙ぎ・左", "SH_Attack7", 2f, 0f, 8f, 150f, 1.2f, 2f, 0.3f, 0.75f, 0.9f, 0f, Vector2.zero,
                            new[] { Hit("Tail", 0.44f, 0.54f, 20f), Hit("TailTip", 0.44f, 0.54f, 20f), Hit("Head", 0.43f, 0.49f, 12f) });
            tailL.Angle = new Vector2(30f, 150f);
            var spin = Def("尾の回転", "SH_Attack5", 1.33f, 0f, 9f, 180f, 1.2f, 3f, 0.3f, 0.8f, 1.0f, 0f, Vector2.zero,
                           new[] { Hit("Tail", 0.50f, 0.70f, 22f, ground: true), Hit("ClawL", 0.58f, 0.74f, 12f), Hit("ClawR", 0.62f, 0.78f, 12f) });
            spin.Angle = new Vector2(60f, 180f); // 横から後ろの相手に
            ms.Attacks = new List<BossAttackDefinition>
            {
                Def("噛みつき・右", "SH_Attack1", 2f, 0f, 5.5f, 45f, 2f, 0f, 0.3f, 0.7f, 0.8f, 1f, new Vector2(0.22f, 0.38f),
                    new[] { Hit("Head", 0.37f, 0.46f, 22f), Hit("ClawR", 0.40f, 0.50f, 14f) }, follow: new[] { 1 }),
                Def("噛みつき・左", "SH_Attack6", 2f, 0f, 5.5f, 45f, 1.3f, 0f, 0.3f, 0.7f, 0.8f, 1f, new Vector2(0.22f, 0.38f),
                    new[] { Hit("Head", 0.38f, 0.47f, 22f), Hit("ClawL", 0.40f, 0.52f, 14f) }),
                Def("叩きつけ", "SH_Attack2", 2f, 0f, 6.5f, 70f, 1.4f, 3f, 0.35f, 0.75f, 1.1f, 0.8f, new Vector2(0.35f, 0.5f),
                    new[] { Hit("ClawR", 0.50f, 0.58f, 26f, ground: true), Hit("ClawL", 0.50f, 0.58f, 26f, ground: true), Hit("Tail", 0.50f, 0.60f, 14f) },
                    delay: 0.35f),
                tailR,
                tailL,
                spin,
                Def("突進", "SH_Attack4", 2.5f, 6f, 20f, 25f, 1.6f, 5f, 0.28f, 0.8f, 1.3f, 6.4f, new Vector2(0.22f, 0.5f),
                    new[] { Hit("Head", 0.36f, 0.50f, 28f), Hit("Body", 0.36f, 0.50f, 24f), Hit("ClawL", 0.35f, 0.48f, 20f), Hit("ClawR", 0.35f, 0.48f, 20f) },
                    follow: new[] { 9 }),
                Def("飛びかかり", "SH_Attack8", 2.5f, 3.5f, 13f, 45f, 1.3f, 6f, 0.25f, 0.78f, 1.2f, 5f, new Vector2(0.15f, 0.38f),
                    new[] { Hit("ClawR", 0.33f, 0.40f, 24f, ground: true), Hit("ClawL", 0.33f, 0.40f, 24f, ground: true), Hit("Head", 0.42f, 0.50f, 22f) }),
                provoke,
                Def("二連突進", "SH_Attack4", 2.5f, 3f, 20f, 60f, 0f, 0f, 0.4f, 0.8f, 1.5f, 6.4f, new Vector2(0.22f, 0.5f),
                    new[] { Hit("Head", 0.36f, 0.50f, 28f), Hit("Body", 0.36f, 0.50f, 24f), Hit("ClawL", 0.35f, 0.48f, 20f), Hit("ClawR", 0.35f, 0.48f, 20f) },
                    phase: 2),
            };
            BossBrainSetup.ApplyTags(ms); // 技の性格（頭脳が技を選ぶ手がかり。表は BossBrainSetup）
            EditorUtility.SetDirty(ms);
            return ms;
        }

        // ---------------------------------------------------------------- クリップと Animator

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle1"),
            (BossModel.AnimWalk, "Run"),                // 詰める＝走る
            (BossModel.AnimStrafeL, "Walk_L"),
            (BossModel.AnimStrafeR, "Walk_R"),
            (BossModel.AnimTurnL, "Walk_L"),
            (BossModel.AnimTurnR, "Walk_R"),
            (BossModel.AnimTurn180, "Turn180"),
            (BossModel.AnimRoar, "Roar"),
            (BossModel.AnimKnockStart, "KnockStart"),
            (BossModel.AnimKnockLoop, "KnockLoop"),
            (BossModel.AnimKnockEnd, "KnockEnd"),
            (BossModel.AnimDeath, "Death1"),
            (BossModel.AnimStagger, "GetHit_F2"),
            (BossModel.AnimHover, "Idle1"),
            (BossModel.AnimFly, "Run"),
            (BossModel.AnimAirRoar, "Roar"),
            (BossModel.AnimTakeOff, "Idle1"),
            (BossModel.AnimLanding, "Attack6"),         // 登場：水から飛び出して噛み上げる
            (BossModel.AnimLeapStart, "Run"),           // 水へ潜る：走りながら沈む
            (BossModel.AnimLeapAir, "Run"),
            (BossModel.AnimLeapLand, "Attack1"),        // 足元から飛び出して噛みつく
            ("Walk_B", "Walk_B"),                       // 後ろへ下がる（BossMobility のステップ B が使う）
            ("SH_Attack1", "Attack1"), ("SH_Attack2", "Attack2"), ("SH_Attack3", "Attack3"), ("SH_Attack4", "Attack4"),
            ("SH_Attack5", "Attack5"), ("SH_Attack6", "Attack6"), ("SH_Attack7", "Attack7"), ("SH_Attack8", "Attack8"),
            ("SH_Provoke", "Provoke"),
        };

        static readonly HashSet<string> LoopClips = new() { "Idle1", "Run", "Walk_L", "Walk_R", "Walk_B", "KnockLoop" };

        /// <summary>
        /// パックのクリップを .anim に複製し、ループを付け、`root` の前後左右の曲線を最初の値で固定する（上下は残す）。
        /// 実測：突進（Attack4）だけ root が 6.4m 前へ出る。ほかは動かない（固定しても同じ）。既にあれば作り直さない（GUID を保つ）。
        /// </summary>
        static Dictionary<string, AnimationClip> PrepareClips()
        {
            string folder = ClipFolder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Shark");
            var result = new Dictionary<string, AnimationClip>();
            var names = new HashSet<string>();
            foreach (var (_, clip) in StateMap) names.Add(clip);
            foreach (var name in names)
            {
                string dst = ClipFolder + "Shark_" + name + ".anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null) { result[name] = existing; continue; }
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(PackClipFolder + name + ".fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) src = c;
                if (src == null) { Debug.LogWarning($"[SharkBuilder] クリップが見つかりません: {name}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = "Shark_" + name;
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

        /// <summary>色違い 4（発光テクスチャが青白い）で URP/Lit の複製を作る。体の発光は乗算で赤へ、鎧は発光なし。</summary>
        static void Dress(GameObject model)
        {
            var mats = new Dictionary<string, Material>
            {
                ["Armor"] = MakeMaterial("Armor", Color.black),
                ["Body"] = MakeMaterial("Body", BaseGlow),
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
            var src = AssetDatabase.LoadAssetAtPath<Material>(PackMatFolder + part + "_Skin4.mat");
            string path = MatFolder + "SharkCorrupted_" + part + ".mat";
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

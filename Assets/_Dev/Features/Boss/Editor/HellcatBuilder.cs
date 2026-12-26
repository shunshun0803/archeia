using System.Collections.Generic;
using System.Reflection;
using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using TinkerTinker.LockOn;
using TinkerTinker.Volcano;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 6 章・炉心の祭壇 2 連戦の第 1 戦「炉獣の聖骸、オルトロス」（SciFi HellCat）を組み立てる。
    /// 古王アルケウスが炉の門を守らせるために鍛えた番獣。2 連戦の前座としてやや弱めに調整し、
    /// 撃破しても霧の門を解かず、直後に人型の真ラスボス「永遠の鋳造者、アルケウス」が降り立つ。
    /// </summary>
    public static class HellcatBuilder
    {
        public const string RootName = "Boss_SciFiHellCat";
        public const string DisplayName = "炉獣の聖骸、オルトロス";
        public const string Epithet = "始原炉の番獣";
        public const string IntroLine = "……炉の門は通さぬ。王の火を消しに来た火種よ、ここで噛み砕く";

        const string PrefabPath = "Assets/Sci-Fi Boss pack/Prefab/SciFi HellCat Skin1.prefab";
        const string PackClipFolder = "Assets/Sci-Fi Boss pack/SciFi HellCat/Animations/Anim_SciFi_HellCat@";
        const string PackMatFolder = "Assets/Sci-Fi Boss pack/SciFi HellCat/Materials/Skin1/M_SciFi_HellCat_";
        const string ClipFolder = "Assets/_Dev/Animation/Hellcat/";
        const string ControllerPath = "Assets/_Dev/Animation/BossHellcat.controller";
        const string MovesetPath = "Assets/_Dev/Features/Boss/Data/HellcatMoveset.asset";
        const string MatFolder = "Assets/_Dev/Features/Boss/Materials/";
        const string DonorScene = "Assets/_Dev/Scenes/Dev.unity";
        public const float S = 1.90f;

        public const string BodyMaterialName = "HellcatCorrupted_Body";
        public static readonly Color BaseGlow = new Color(5.5f, 0.7f, 0.35f);

        public static BossView Build(Vector3 spot, Quaternion facing, BossArena arena)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[HellcatBuilder] Sci-Fi Boss pack のヘルキャットが見つかりません。");
                return null;
            }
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
                if (dragon == null) { Debug.LogWarning("[HellcatBuilder] ドラゴンが見つかりません（部品を借ります）。"); return null; }
                return BuildWith(prefab, dragon, scene, spot, facing, arena);
            }
            finally
            {
                if (donorScene.IsValid()) EditorSceneManager.CloseScene(donorScene, true);
                EditorSceneManager.SetActiveScene(scene);
            }
        }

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

            // --- 食らい判定（頭・顎が弱点、胴・脚・尾）---
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            Hurt("Hurt_Head", B("head"), Vector3.zero, 0.58f * S, 1.35f, hurtLayer);
            Hurt("Hurt_Jaw", B("jaw"), Vector3.zero, 0.42f * S, 1.25f, hurtLayer);
            Hurt("Hurt_Neck", B("neck_01"), Vector3.zero, 0.5f * S, 1.1f, hurtLayer);
            Hurt("Hurt_Chest", B("spine_03"), Vector3.zero, 0.78f * S, 1f, hurtLayer);
            Hurt("Hurt_Spine", B("spine_02"), Vector3.zero, 0.72f * S, 1f, hurtLayer);
            Hurt("Hurt_Pelvis", B("pelvis"), Vector3.zero, 0.68f * S, 1f, hurtLayer);
            Hurt("Hurt_ArmR", B("lowerarm_r"), Vector3.zero, 0.42f * S, 0.85f, hurtLayer);
            Hurt("Hurt_ArmL", B("lowerarm_l"), Vector3.zero, 0.42f * S, 0.85f, hurtLayer);
            Hurt("Hurt_ThighR", B("thigh_r"), Vector3.zero, 0.45f * S, 0.9f, hurtLayer);
            Hurt("Hurt_ThighL", B("thigh_l"), Vector3.zero, 0.45f * S, 0.9f, hurtLayer);
            foreach (var n in new[] { "Tail_joint1", "Tail_joint2", "Tail_joint3", "Tail_joint4" })
                Hurt("Hurt_" + n, B(n), Vector3.zero, 0.4f * S, 0.85f, hurtLayer);

            // --- 攻撃の当たり判定（頭・両前脚・尾・体）と軌跡 ---
            var dragonTrail = dragon.GetComponentInChildren<WeaponTrail>(true);
            Hitbox(root.transform, "Head", B("head"), B("jaw"), 0.58f * S, dragonTrail);
            Hitbox(root.transform, "ClawR", B("lowerarm_r"), B("hand_r"), 0.58f * S, dragonTrail);
            Hitbox(root.transform, "ClawL", B("lowerarm_l"), B("hand_l"), 0.58f * S, dragonTrail);
            Hitbox(root.transform, "Tail", B("Tail_joint2"), B("Tail_joint4"), 0.52f * S, dragonTrail);
            Hitbox(root.transform, "Body", B("spine_02"), null, 1.05f * S, null);

            // --- ロックオン（胸、部位＝頭・尾先）---
            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("_point").objectReferenceValue = B("spine_03");
            lso.FindProperty("_heightOffset").floatValue = 0.25f;
            lso.FindProperty("_framingRadius").floatValue = 4.8f;
            var parts = lso.FindProperty("_parts");
            var partBones = new[] { B("head"), B("Tail_joint4") };
            parts.arraySize = partBones.Length;
            for (int i = 0; i < partBones.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = partBones[i];
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- 衝撃波・光弾（溶岩の赤橙）---
            var launcher = root.AddComponent<BossProjectileLauncher>();
            var dl = dragon.GetComponent<BossProjectileLauncher>();
            if (dl != null) EditorUtility.CopySerialized(dl, launcher);
            var lso2 = new SerializedObject(launcher);
            lso2.FindProperty("_orbColor").colorValue = new Color(3.0f, 0.72f, 0.18f, 1f);
            lso2.FindProperty("_orbSize").floatValue = 0.9f;
            lso2.ApplyModifiedPropertiesWithoutUndo();
            var bolts = root.AddComponent<LightningBolts>();
            var db = dragon.GetComponent<LightningBolts>();
            if (db != null) EditorUtility.CopySerialized(db, bolts);

            // --- BossView ---
            var view = root.AddComponent<BossView>();
            var vso = new SerializedObject(view);
            vso.FindProperty("_animator").objectReferenceValue = animator;
            vso.FindProperty("_moveset").objectReferenceValue = moveset;
            vso.FindProperty("_lockOnTarget").objectReferenceValue = lockOn;
            vso.FindProperty("_launcher").objectReferenceValue = launcher;
            vso.FindProperty("_muzzle").objectReferenceValue = B("jaw") ?? B("head");
            vso.FindProperty("_displayName").stringValue = DisplayName;
            vso.FindProperty("_epithet").stringValue = Epithet;
            vso.FindProperty("_introLine").stringValue = IntroLine;
            vso.FindProperty("_finalBoss").boolValue = false; // 2 連戦の前座（撃破で古王アルケウスへ繋ぐ）
            vso.FindProperty("_voice").enumValueIndex = (int)BossVoice.Dragon;
            vso.FindProperty("_crossFade").floatValue = 0.2f;
            vso.FindProperty("_groundMask").intValue = 1 << 0;
            vso.FindProperty("_bodyStart").vector3Value = new Vector3(0f, 0f, -1.4f);
            vso.FindProperty("_bodyEnd").vector3Value = new Vector3(0f, 0f, 0.9f);
            vso.FindProperty("_bodyRadius").floatValue = 0.85f * S;
            vso.FindProperty("_geyserColor").colorValue = new Color(3.2f, 0.78f, 0.18f, 1f);
            vso.FindProperty("_geyserWarningColor").colorValue = new Color(1.6f, 0.35f, 0.10f, 1f);
            vso.ApplyModifiedPropertiesWithoutUndo();
            typeof(BossView).GetField("_settings", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, Settings());

            // --- BossScope（子スコープ＋アリーナ。HellcatConfig は VolcanoBossBuilder が繋ぐ）---
            var scope = root.AddComponent<BossScope>();
            var sso = new SerializedObject(scope);
            sso.FindProperty("parentReference.TypeName").stringValue = "TinkerTinker.PlayerController.PlayerControllerScope";
            sso.FindProperty("_arena").objectReferenceValue = arena;
            sso.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            BossMobility.Apply(view);
            Debug.Log($"[HellcatBuilder] 最終ボス「{DisplayName}」を組み立てました（{spot}）。");
            return view;
        }

        static void Hurt(string name, Transform bone, Vector3 localOffset, float worldRadius, float multiplier, int layer)
        {
            if (bone == null) { Debug.LogWarning($"[HellcatBuilder] 骨が見つかりません: {name}"); return; }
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
            if (start == null) { Debug.LogWarning($"[HellcatBuilder] 骨が見つかりません: {part}"); return; }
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
                tso.FindProperty("_tipExtension").floatValue = 0.25f;
                tso.ApplyModifiedPropertiesWithoutUndo();
                so.FindProperty("_trail").objectReferenceValue = trail;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static BossSettings Settings()
        {
            // 2 連戦の前座（炉獣の聖骸、オルトロス）：弱め・テンポよく倒せる調整。撃破しても霧の門を解かない。
            var s = BossSettings.Default;
            s.MaxHp = 780f;
            s.MaxPoise = 180f;
            s.KnockdownSeconds = 3.0f;
            s.AttackPower = 0.95f;
            s.Phase2Threshold = 0.50f;
            s.BaseSpeed = 1.05f;
            s.Phase2Speed = 1.18f;
            s.EngageDistance = 0f;
            s.KeepArenaSealedOnDeath = true;
            s.WalkSpeed = 5.6f * S;
            s.TurnSpeed = 145f;
            s.IdleTurnSpeed = 95f;
            s.TurnThreshold = 181f;
            s.StopDistance = 3.5f * S;
            s.StrafeChance = 0.28f;
            s.StrafeSeconds = new Vector2(0.6f, 1.2f);
            s.StrafeSpeed = 3.0f * S;
            s.StrafeRange = new Vector2(4f, 11f);
            s.FollowUpChance = 0.60f;
            s.Phase2FollowUpBonus = 0.20f;
            s.MaxFollowUps = 3;
            s.ObserveSeconds = new Vector2(0.18f, 0.48f);
            s.FlightChance = 0f;
            s.LeapChance = 0f;            // 第 3 段階（HP 30%）で HellcatPhase3Tuning が解禁
            s.LeapPhase = 1;
            s.GeyserDamage = 15f;
            s.GeyserRadius = 1.8f;
            s.GeyserWarning = 0.65f;
            s.EntranceFromSky = true;
            s.EntranceAltitude = 16f;
            s.EntranceSeconds = 1.8f;
            s.EntranceGeysers = 10;
            s.LandingImpactPoint = 0.52f; // Attack6（両前脚叩きつけ）
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 20f;
            s.LandingBlastRadius = 6.5f;
            s.RoarPeakPoint = 0.28f;
            s.RoarDamage = 0f;
            s.Brain = BossBrainKind.Shark; // 攻めっ気の強い最終ボス頭脳
            return s;
        }

        static BossHitWindow Hit(string part, float from, float to, float damage, bool ground = false) =>
            GeneralBuilder.Hit(part, from, to, damage, ground);

        static BossAttackDefinition Def(string name, string state, float clipLength, float minRange, float maxRange, float maxAngle,
                                        float weight, float cooldown, float trackUntil, float endPoint, float recovery,
                                        float lunge, Vector2 lungeWindow, BossHitWindow[] hits, int[] follow = null, int phase = 1, float delay = 0f)
        {
            var d = GeneralBuilder.Def(S, name, state, clipLength, minRange, maxRange, maxAngle, weight, cooldown, trackUntil, endPoint,
                                       recovery, lunge, lungeWindow, hits, follow, phase, delay);
            d.RecoverySeconds = recovery * 0.78f;
            d.TrackTurnSpeed = 160f;
            return d;
        }

        /// <summary>
        /// 技データ（50 分割実測値に基づく）。
        ///  0 右爪の薙ぎ     Attack1 1.83s : hand_r [0.52-0.58 63] head [0.50-0.58]
        ///  1 左爪の薙ぎ     Attack5 1.87s : hand_l [0.52-0.60 70] head [0.52-0.60]
        ///  2 尾の連撃       Attack2 2.17s : Tail4 [0.44-0.78 18] head [0.44-0.50][0.60-0.68]
        ///  3 炉獣の二連爪   Attack4 2.33s : hand_l/r [0.36-0.52 29] Tail4 [0.28-0.58]
        ///  4 灼熱の猛突進   Attack3 2.33s : root +6.58m、hand/head/Tail [0.34-0.56 32]
        ///  5 炉心叩き割り   Attack6 2.50s : hand_l/r [0.46-0.60 40] head [0.50-0.60]（地面衝撃波）
        ///  6 古王の威圧     Provoke 2.60s : 予告 → 猛突進 / 炉心叩き割りへ確定連携
        ///  7 溶岩破・直線   Attack3（第 2 段階）: 猛突進＋炎柱直線
        ///  8 溶岩破・円環   Attack6（第 2 段階）: 叩き割り＋炎柱円環
        /// </summary>
        static BossMoveset BuildMoveset()
        {
            var ms = AssetDatabase.LoadAssetAtPath<BossMoveset>(MovesetPath);
            if (ms == null)
            {
                ms = ScriptableObject.CreateInstance<BossMoveset>();
                AssetDatabase.CreateAsset(ms, MovesetPath);
            }

            var provoke = Def("古王の威圧", "HC_Provoke", 2.6f, 0f, 24f, 110f, 1.2f, 8f, 0.65f, 0.55f, 0f, 0f, Vector2.zero,
                              new BossHitWindow[0], follow: new[] { 4, 5, 7, 8 });
            provoke.ForceFollowUp = true;

            var tailSweep = Def("尾の連撃", "HC_Attack2", 2.17f, 0f, 9f, 175f, 1.3f, 2.5f, 0.35f, 0.84f, 0.95f, 0.6f, new Vector2(0.25f, 0.45f),
                                new[] { Hit("Tail", 0.44f, 0.78f, 20f), Hit("Head", 0.44f, 0.52f, 14f), Hit("Head", 0.60f, 0.69f, 16f) });
            tailSweep.Angle = new Vector2(35f, 175f);

            var magmaCharge = GeneralBuilder.Geysers(
                Def("溶岩破・直線", "HC_Attack3", 2.33f, 5f, 20f, 35f, 1.4f, 5.5f, 0.30f, 0.82f, 1.2f, 6.6f, new Vector2(0.22f, 0.55f),
                    new[] { Hit("Head", 0.38f, 0.54f, 24f), Hit("ClawL", 0.36f, 0.54f, 20f), Hit("ClawR", 0.36f, 0.54f, 20f), Hit("Body", 0.36f, 0.54f, 18f, ground: true) },
                    phase: 2),
                GeyserPattern.Line, 8);

            var magmaSlam = GeneralBuilder.Geysers(
                Def("溶岩破・円環", "HC_Attack6", 2.50f, 0f, 9f, 75f, 1.4f, 5.0f, 0.38f, 0.84f, 1.25f, 1.8f, new Vector2(0.30f, 0.52f),
                    new[] { Hit("ClawL", 0.46f, 0.60f, 26f, ground: true), Hit("ClawR", 0.46f, 0.60f, 26f, ground: true), Hit("Head", 0.50f, 0.60f, 20f) },
                    phase: 2, delay: 0.35f),
                GeyserPattern.Rings, 10);

            ms.Attacks = new List<BossAttackDefinition>
            {
                Def("右爪の薙ぎ", "HC_Attack1", 1.83f, 0f, 6.2f, 55f, 2.0f, 0f, 0.40f, 0.78f, 0.85f, 1.2f, new Vector2(0.35f, 0.55f),
                    new[] { Hit("ClawR", 0.50f, 0.60f, 20f), Hit("Head", 0.50f, 0.59f, 16f) }, follow: new[] { 1, 3 }),
                Def("左爪の薙ぎ", "HC_Attack5", 1.87f, 0f, 6.2f, 55f, 1.6f, 0f, 0.40f, 0.78f, 0.85f, 1.2f, new Vector2(0.35f, 0.56f),
                    new[] { Hit("ClawL", 0.50f, 0.62f, 20f), Hit("Head", 0.50f, 0.60f, 16f) }, follow: new[] { 5, 2 }),
                tailSweep,
                Def("炉獣の二連爪", "HC_Attack4", 2.33f, 0f, 7.2f, 65f, 1.4f, 2.5f, 0.32f, 0.82f, 1.0f, 2.0f, new Vector2(0.25f, 0.52f),
                    new[] { Hit("ClawL", 0.35f, 0.45f, 14f), Hit("ClawR", 0.44f, 0.54f, 18f), Hit("Tail", 0.46f, 0.58f, 14f) }),
                Def("灼熱の猛突進", "HC_Attack3", 2.33f, 5.5f, 20f, 30f, 1.6f, 5.0f, 0.28f, 0.82f, 1.2f, 6.6f, new Vector2(0.22f, 0.55f),
                    new[] { Hit("Head", 0.38f, 0.54f, 26f), Hit("Body", 0.36f, 0.54f, 22f), Hit("ClawL", 0.36f, 0.54f, 18f), Hit("ClawR", 0.36f, 0.54f, 18f) },
                    follow: new[] { 5 }),
                Def("炉心叩き割り", "HC_Attack6", 2.50f, 0f, 7.8f, 70f, 1.4f, 3.5f, 0.38f, 0.84f, 1.15f, 1.6f, new Vector2(0.30f, 0.52f),
                    new[] { Hit("ClawL", 0.46f, 0.60f, 25f, ground: true), Hit("ClawR", 0.46f, 0.60f, 25f, ground: true), Hit("Head", 0.50f, 0.60f, 18f) },
                    delay: 0.3f),
                provoke,
                magmaCharge,
                magmaSlam,
            };
            BossBrainSetup.ApplyTags(ms);
            EditorUtility.SetDirty(ms);
            return ms;
        }

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle1"),
            (BossModel.AnimWalk, "Run"),
            (BossModel.AnimStrafeL, "Walk_L"),
            (BossModel.AnimStrafeR, "Walk_R"),
            (BossModel.AnimTurnL, "Walk_L"),
            (BossModel.AnimTurnR, "Walk_R"),
            (BossModel.AnimTurn180, "Turn180"),
            (BossModel.AnimRoar, "Roar"),
            (BossModel.AnimKnockStart, "KnockOut"),
            (BossModel.AnimKnockLoop, "KnockOutLoop"),
            (BossModel.AnimKnockEnd, "KnockOutEnd"),
            (BossModel.AnimDeath, "Death1"),
            (BossModel.AnimStagger, "GetHit_F2"),
            (BossModel.AnimHover, "Idle2"),
            (BossModel.AnimFly, "Run"),
            (BossModel.AnimAirRoar, "Roar"),
            (BossModel.AnimTakeOff, "Idle1"),
            (BossModel.AnimLanding, "Attack6"),
            (BossModel.AnimLeapStart, "Run"),
            (BossModel.AnimLeapAir, "Idle2"),
            (BossModel.AnimLeapLand, "Attack6"),
            ("HC_Attack1", "Attack1"), ("HC_Attack2", "Attack2"), ("HC_Attack3", "Attack3"),
            ("HC_Attack4", "Attack4"), ("HC_Attack5", "Attack5"), ("HC_Attack6", "Attack6"),
            ("HC_Provoke", "Provoke"),
        };

        static readonly HashSet<string> LoopClips = new() { "Idle1", "Idle2", "Run", "Walk_F", "Walk_L", "Walk_R", "KnockOutLoop" };

        static Dictionary<string, AnimationClip> PrepareClips()
        {
            string folder = ClipFolder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Hellcat");
            var result = new Dictionary<string, AnimationClip>();
            var names = new HashSet<string>();
            foreach (var (_, clip) in StateMap) names.Add(clip);
            foreach (var name in names)
            {
                string dst = ClipFolder + "Hellcat_" + name + ".anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null) { result[name] = existing; continue; }
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(PackClipFolder + name + ".fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) src = c;
                if (src == null) { Debug.LogWarning($"[HellcatBuilder] クリップが見つかりません: {name}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = "Hellcat_" + name;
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

        static void Dress(GameObject model)
        {
            var mats = new Dictionary<string, Material>
            {
                ["Armor"] = MakeMaterial("Armor", new Color(0.8f, 0.12f, 0.05f)),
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
            var src = AssetDatabase.LoadAssetAtPath<Material>(PackMatFolder + part + "_Skin1.mat");
            string path = MatFolder + "HellcatCorrupted_" + part + ".mat";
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
                if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
                {
                    m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                    m.EnableKeyword("_NORMALMAP");
                }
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

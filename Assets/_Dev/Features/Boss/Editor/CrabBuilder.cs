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
    /// 第 2 章のボス「潮鎧の番人カルキノス」（Sci-Fi Crab）を組み立てる。港の組み立て（HarborBuilder）が沖の祭殿に置く。
    /// 何度実行しても同じ結果になる（開いているシーンの RootName を作り直す）。
    ///
    /// 【見た目】パックの色違い 2（体と爪が赤く光る＝赤い光に侵された番人）。パックのマテリアルは Standard（URP では描けない）なので、
    ///  同じテクスチャで URP/Lit の複製 `Boss/Materials/CrabCorrupted_*.mat` を作り、発光を強める（甲羅は橙を赤寄りに）。
    ///  素の大きさは爪を広げた幅 10m（実測）だが、見た目の胴は 5m ほどで祭殿（直径 42m）では小さく見えたので 1.2 倍。
    /// 【クリップ】パックのクリップは Generic・アバター無しで、突進（Attack5）・跳びかかり（Attack4）は `root` の骨ごと 2.6m / 4.5m 前へ出て
    ///  そのまま終わる（実測）。待機へ戻ると元の位置へ跳ね戻るので、.anim に複製して `root` の前後左右の曲線を 0 に固定し
    ///  （上下＝跳ぶ動きは残す）、移動は技データの踏み込み（LungeDistance）でスクリプトが付ける＝体と当たり判定の位置が一致する。
    ///  複製は `_Dev/Animation/Crab/*.anim`（git 対象外・.meta はコミット）。旋回・咆哮のクリップは無い（横歩き・挑発で代わり）。
    /// 【戦い方】正面 ±60° は殻（HP ダメージ 2 割・体幹は全部）。脚・背中・後ろが弱点。挑発（Provokes）で泡の弾を吐いたあと必ず大技
    ///  （跳びかかり・突進・叩きつけ）＝予告。体幹を削るとひっくり返って腹がむき出し（殻が効かない）。
    ///  第 2 形態（HP 50%）で祭殿に潮が満ち（TidePresenter）、地面を叩く技から赤い電撃の輪が水面を伝う（跳べば避けられる）。
    /// 【登場】海の中（高さ -7m）で待ち、プレイヤーが祭殿に入ると浮かび上がって（水しぶきの衝撃波）挑発＝名乗り。
    /// </summary>
    public static class CrabBuilder
    {
        public const string RootName = "Boss_SciFiCrab";
        const string PrefabPath = "Assets/Sci-Fi Boss pack/Prefab/SciFI_Crab_Skin2.prefab";
        const string PackClipFolder = "Assets/Sci-Fi Boss pack/SciFi_Crab/Animations/Anim_SciFi_Crab@";
        const string PackMatFolder = "Assets/Sci-Fi Boss pack/SciFi_Crab/Materials/Skin2/SciFi_Crab_";
        const string ClipFolder = "Assets/_Dev/Animation/Crab/";
        const string ControllerPath = "Assets/_Dev/Animation/BossCrab.controller";
        const string MovesetPath = "Assets/_Dev/Features/Boss/Data/CrabMoveset.asset";
        const string MatFolder = "Assets/_Dev/Features/Boss/Materials/";
        const string DonorScene = "Assets/_Dev/Scenes/Dev.unity";
        const float S = 1.2f;

        /// <summary>カニを組む（spot に facing で置き、arena を部屋にする）。組んだ BossView を返す。</summary>
        public static BossView Build(Vector3 spot, Quaternion facing, BossArena arena)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogWarning("[CrabBuilder] Sci-Fi Boss pack のカニが見つかりません（THIRDPARTY_ASSETS.md 参照）。"); return null; }
            var scene = EditorSceneManager.GetActiveScene();

            // 部品（軌跡・光弾と衝撃波・稲妻）を借りるドラゴン。開いているシーンに無ければ第 1 章のシーンを一時的に重ねて開く。
            UnityEngine.SceneManagement.Scene donorScene = default;
            BossView dragon = FindDragon();
            if (dragon == null && scene.path != DonorScene)
            {
                donorScene = EditorSceneManager.OpenScene(DonorScene, OpenSceneMode.Additive);
                dragon = FindDragon();
            }
            try
            {
                if (dragon == null) { Debug.LogWarning("[CrabBuilder] ドラゴンが見つかりません（部品を借ります）。"); return null; }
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
                if (v.IsFinalBoss && v.gameObject.name != RootName) return v;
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
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Dress(model);

            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;

            // --- 食らい判定（部位ごとの倍率）。半径はワールド(m)、骨の拡大率を打ち消して置く ---
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            Hurt("Hurt_Body", B("BodyJoint"), Vector3.zero, 2.0f * S, 1f, hurtLayer);
            Hurt("Hurt_Back", B("PannelJoint"), new Vector3(0f, 0f, -0.6f), 1.1f * S, 1.3f, hurtLayer);  // 背中の発光部
            Hurt("Hurt_Rear", B("MainJoint"), new Vector3(0f, 0f, -1.9f), 1.3f * S, 1.3f, hurtLayer);    // 後ろ（腹の付け根）
            foreach (var leg in new[] { "Claws_l1", "Claws_l5", "Claws_l9", "Claws_l13", "Claws_r1", "Claws_r5", "Claws_r9", "Claws_r13" })
                Hurt("Hurt_" + leg, B(leg), Vector3.zero, 0.75f * S, 1.4f, hurtLayer);                // 脚の付け根（弱点）
            Hurt("Hurt_ClawR", B("BigClaw_LowerArm_r"), Vector3.zero, 1.0f * S, 0.5f, hurtLayer);       // 爪は硬い
            Hurt("Hurt_ClawL", B("SmallClaw_lowerArm_l"), Vector3.zero, 0.8f * S, 0.5f, hurtLayer);

            // --- 攻撃の当たり判定（大爪・小爪・体）と軌跡 ---
            var dragonTrail = dragon.GetComponentInChildren<WeaponTrail>(true);
            Hitbox(root.transform, "ClawR", B("BigClaw_LowerArm_r"), B("BigClaw_Hand_r"), 1.1f * S, dragonTrail);
            Hitbox(root.transform, "ClawL", B("SmallClaw_lowerArm_l"), B("SmallClaw_Hand_l"), 0.8f * S, dragonTrail);
            Hitbox(root.transform, "Body", B("MainJoint"), null, 2.6f * S, null);

            // --- ロックオン（胴、部位＝目・左右の脚・背中）---
            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("_point").objectReferenceValue = B("BodyJoint");
            lso.FindProperty("_heightOffset").floatValue = 0.4f;
            lso.FindProperty("_framingRadius").floatValue = 4f;
            var parts = lso.FindProperty("_parts");
            var partBones = new[] { B("eye_l"), B("Claws_l9"), B("Claws_r9"), B("PannelJoint") };
            parts.arraySize = partBones.Length;
            for (int i = 0; i < partBones.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = partBones[i];
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- 泡の弾・衝撃波（ドラゴンの光弾の部品を写して水色に）・稲妻・電撃の輪 ---
            var launcher = root.AddComponent<BossProjectileLauncher>();
            var dl = dragon.GetComponent<BossProjectileLauncher>();
            if (dl != null) EditorUtility.CopySerialized(dl, launcher);
            var lso2 = new SerializedObject(launcher);
            lso2.FindProperty("_orbColor").colorValue = new Color(0.9f, 1.9f, 2.6f, 1f);
            lso2.FindProperty("_orbSize").floatValue = 1.1f;
            lso2.ApplyModifiedPropertiesWithoutUndo();
            var bolts = root.AddComponent<LightningBolts>();
            var db = dragon.GetComponent<LightningBolts>();
            if (db != null) EditorUtility.CopySerialized(db, bolts);
            var ringFx = root.AddComponent<ElectricRingFx>();
            var rso = new SerializedObject(ringFx);
            rso.FindProperty("_ringMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/SkillFx.mat");
            rso.FindProperty("_bolts").objectReferenceValue = bolts;
            rso.ApplyModifiedPropertiesWithoutUndo();

            // --- 頭脳の View ---
            var view = root.AddComponent<BossView>();
            var vso = new SerializedObject(view);
            vso.FindProperty("_animator").objectReferenceValue = animator;
            vso.FindProperty("_moveset").objectReferenceValue = moveset;
            vso.FindProperty("_lockOnTarget").objectReferenceValue = lockOn;
            vso.FindProperty("_launcher").objectReferenceValue = launcher;
            vso.FindProperty("_muzzle").objectReferenceValue = B("Jaw_l") ?? B("BodyJoint");
            vso.FindProperty("_displayName").stringValue = "満潮の聖骸カルキノス";
            vso.FindProperty("_epithet").stringValue = "沈港の聖骸";
            vso.FindProperty("_introLine").stringValue = "";
            vso.FindProperty("_finalBoss").boolValue = true;
            vso.FindProperty("_voice").enumValueIndex = (int)BossVoice.Crab; // 音の鳴らし分け（海の怪物＋機械）
            vso.FindProperty("_crossFade").floatValue = 0.25f;
            vso.FindProperty("_groundMask").intValue = 1 << 0; // 地形だけ（壁・床の石に乗り上げない）
            vso.FindProperty("_bodyStart").vector3Value = new Vector3(0f, 0f, -1.6f);
            vso.FindProperty("_bodyEnd").vector3Value = new Vector3(0f, 0f, 1.4f);
            vso.FindProperty("_bodyRadius").floatValue = 2.4f * S;
            vso.FindProperty("_electricRingFx").objectReferenceValue = ringFx;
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
            Debug.Log($"[CrabBuilder] ボス「潮鎧の番人カルキノス」を組み立てました（{spot}）。");
            return view;
        }

        static void Hurt(string name, Transform bone, Vector3 localOffset, float worldRadius, float multiplier, int layer)
        {
            if (bone == null) { Debug.LogWarning($"[CrabBuilder] 骨が見つかりません: {name}"); return; }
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
            if (start == null) { Debug.LogWarning($"[CrabBuilder] 骨が見つかりません: {part}"); return; }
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
                tso.FindProperty("_tipExtension").floatValue = 0.4f;
                tso.ApplyModifiedPropertiesWithoutUndo();
                so.FindProperty("_trail").objectReferenceValue = trail;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- 調整値

        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            // 2026-10-05「ボスが固い・単調な第 1 形態が長い」→ HP 1300→950・体幹 220→170・殻 2 割→4 割・第 2 形態を 65% から。
            s.MaxHp = 950f;
            s.MaxPoise = 170f;
            s.KnockdownSeconds = 4f;      // ひっくり返っている間（腹がむき出し＝殻が効かない）
            s.AttackPower = 1f;
            s.Phase2Threshold = 0.65f;    // 早めに第 2 形態（潮が満ちる・電撃の輪）へ
            s.BaseSpeed = 1f;
            s.Phase2Speed = 1.2f;
            s.EngageDistance = 0f;        // 祭殿に入ったら始まる
            s.WalkSpeed = 2.4f * S;
            s.TurnSpeed = 70f;            // 向き直りは遅い（回り込める）。代わりに横歩きで付いてくる
            s.IdleTurnSpeed = 40f;
            s.TurnThreshold = 181f;       // 旋回のクリップは無い
            s.StopDistance = 5.5f * S;
            s.StrafeChance = 0.55f;       // カニ歩き
            s.StrafeSeconds = new Vector2(1f, 2f);
            s.StrafeSpeed = 2.4f * S;
            s.StrafeRange = new Vector2(3f, 12f);
            s.FollowUpChance = 0.5f;
            s.Phase2FollowUpBonus = 0.3f;
            s.MaxFollowUps = 2;
            s.ObserveSeconds = new Vector2(0.3f, 0.7f);
            s.FlightChance = 0f;
            s.EntranceFromSky = true;     // 「空から」の仕組みを高さマイナスで使う＝海の中から浮かび上がる
            s.EntranceAltitude = -7f;
            s.EntranceSeconds = 0.35f;    // 一瞬で浮上して水柱で隠す（3 秒かけると床からぬるっと生えて見えた）
            s.EntranceGeysers = 8;        // 着地の後、足元を 2 重の輪の潮柱が囲む
            s.LandingImpactPoint = 0.1f;  // 浮かび上がって身を起こし始めた所で水しぶき
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 10f;
            s.LandingBlastRadius = 6f;
            s.RoarPeakPoint = 0.35f;      // 挑発で爪を掲げる所
            s.RoarDamage = 0f;
            s.ProjectileDamage = 10f;     // 泡の弾
            s.ProjectileSpeed = 14f;
            s.ProjectileBlastRadius = 2.2f;
            s.ShellHalfAngle = 60f;
            s.ShellDamageScale = 0.4f;    // 2 割では正面から斬った手応えが無さすぎた
            s.ElectricRingPhase = 2;
            s.ElectricRingDamage = 16f;
            s.ElectricRingSpeed = 9f;
            s.ElectricRingRadius = 16f;
            s.ElectricRingWidth = 1.4f;
            // 頭脳：プレイヤーの行動を読んで技を選ぶ（Brain/ReadingBrain、技の性格は BossBrainSetup の表）。
            s.Brain = BossBrainKind.Crab;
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
            d.RecoverySeconds = recovery; // GeneralBuilder の一律 +0.3 秒は使わない
            d.TrackTurnSpeed = 90f;       // 巨体なので予備動作の向き直りも遅め
            return d;
        }

        /// <summary>
        /// 技データ。当たり区間は部位（大爪の手・小爪の手・前脚の先・胴）の速さの山（実測）から決めた。
        ///  0 大鋏の振り下ろし（Attack1：大爪 0.42〜0.55・小爪 0.50〜0.57）
        ///  1 叩き潰し（Attack2：大爪 0.45〜0.48 で地面を叩く＝衝撃波・第 2 形態で電撃の輪、0.82〜0.85 に小爪。溜めあり）
        ///  2 全身の叩きつけ（Attack3：全身が 0.48〜0.55 に沈み込んで地面を打つ。周り全部）
        ///  3 跳びかかり（Attack4：0.25 に跳び上がって 0.47〜0.52 に 4.5m 先へ着地＝衝撃波）
        ///  4 突進（Attack5：0.36〜0.55 に体ごと突っ込む。クリップの 2.6m を 9m に伸ばしたまっすぐの体当たり＝横へ逃げる）
        ///  5 三連の鋏（Attack6：0.17〜0.24 / 0.42〜0.50 / 0.70〜0.75）
        ///  6 挑発（Provokes）：泡の弾を 5 発吐き、必ず大技（跳びかかり・突進・叩きつけ）へつなぐ＝予告
        ///  7 二連突進（第 2 形態：突進の後にもう一度）
        /// </summary>
        static BossMoveset BuildMoveset()
        {
            var ms = AssetDatabase.LoadAssetAtPath<BossMoveset>(MovesetPath);
            if (ms == null)
            {
                ms = ScriptableObject.CreateInstance<BossMoveset>();
                AssetDatabase.CreateAsset(ms, MovesetPath);
            }
            var provoke = Def("挑発", "CR_Provokes", 2.67f, 0f, 22f, 90f, 1.5f, 6f, 0.75f, 0.85f, 0f, 0f, Vector2.zero,
                              new BossHitWindow[0], follow: new[] { 3, 4, 2 });
            provoke.ProjectileCount = 5;
            provoke.ProjectileWindow = new Vector2(0.3f, 0.75f);
            provoke.ForceFollowUp = true;
            ms.Attacks = new List<BossAttackDefinition>
            {
                Def("大鋏の振り下ろし", "CR_Attack1", 1.83f, 0f, 7f, 50f, 3f, 0f, 0.35f, 0.75f, 0.9f, 1.2f, new Vector2(0.3f, 0.45f),
                    new[] { Hit("ClawR", 0.40f, 0.56f, 22f), Hit("ClawL", 0.48f, 0.58f, 14f) }, follow: new[] { 5 }),
                Def("叩き潰し", "CR_Attack2", 2.17f, 0f, 6.5f, 45f, 2f, 3f, 0.35f, 0.9f, 1.2f, 0f, Vector2.zero,
                    new[] { Hit("ClawR", 0.43f, 0.51f, 26f, ground: true), Hit("ClawL", 0.80f, 0.87f, 14f) }, delay: 0.35f),
                Def("全身の叩きつけ", "CR_Attack3", 2.83f, 0f, 6f, 180f, 1.5f, 6f, 0.3f, 0.8f, 1.4f, 0f, Vector2.zero,
                    new[] { Hit("Body", 0.46f, 0.56f, 28f, ground: true) }),
                Def("跳びかかり", "CR_Attack4", 3.0f, 4f, 13f, 40f, 1.2f, 7f, 0.25f, 0.85f, 1.6f, 6f, new Vector2(0.25f, 0.48f),
                    new[] { Hit("Body", 0.46f, 0.54f, 30f, ground: true), Hit("ClawR", 0.46f, 0.54f, 30f), Hit("ClawL", 0.46f, 0.54f, 30f) }),
                Def("突進", "CR_Attack5", 1.5f, 6f, 18f, 30f, 1.5f, 6f, 0.25f, 0.8f, 1.4f, 9f, new Vector2(0.28f, 0.6f),
                    new[] { Hit("Body", 0.34f, 0.58f, 22f), Hit("ClawR", 0.34f, 0.58f, 22f), Hit("ClawL", 0.34f, 0.58f, 22f) }, follow: new[] { 7 }),
                Def("三連の鋏", "CR_Attack6", 3.67f, 0f, 6.5f, 60f, 2f, 3f, 0.15f, 0.85f, 1.0f, 1.5f, new Vector2(0.1f, 0.4f),
                    new[]
                    {
                        Hit("ClawR", 0.16f, 0.25f, 12f), Hit("ClawL", 0.16f, 0.25f, 12f),
                        Hit("ClawR", 0.41f, 0.50f, 12f), Hit("ClawL", 0.41f, 0.50f, 12f),
                        Hit("ClawR", 0.68f, 0.76f, 16f),
                    }),
                provoke,
                Def("二連突進", "CR_Attack5", 1.5f, 3f, 18f, 60f, 0f, 0f, 0.4f, 0.8f, 1.6f, 9f, new Vector2(0.28f, 0.6f),
                    new[] { Hit("Body", 0.34f, 0.58f, 22f), Hit("ClawR", 0.34f, 0.58f, 22f), Hit("ClawL", 0.34f, 0.58f, 22f) }, phase: 2),
            };
            BossBrainSetup.ApplyTags(ms); // 技の性格（頭脳が技を選ぶ手がかり）
            EditorUtility.SetDirty(ms);
            return ms;
        }

        // ---------------------------------------------------------------- クリップと Animator

        /// <summary>ステート名 → パックのクリップ名（ループ, 前後左右の移動を消すか）。</summary>
        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle1"),
            (BossModel.AnimWalk, "Walk_F"),
            (BossModel.AnimStrafeL, "Walk_L"),
            (BossModel.AnimStrafeR, "Walk_R"),
            (BossModel.AnimTurnL, "Walk_L"),
            (BossModel.AnimTurnR, "Walk_R"),
            (BossModel.AnimTurn180, "Walk_L"),
            (BossModel.AnimRoar, "Provokes"),            // 名乗り・形態変化＝爪を掲げて挑発
            (BossModel.AnimKnockStart, "KnockOut"),
            (BossModel.AnimKnockLoop, "KnockOut"),       // 最後の姿勢のまま止める（下で速度 0・終わりから）
            (BossModel.AnimKnockEnd, "WakeUp"),
            (BossModel.AnimDeath, "Death1"),
            (BossModel.AnimStagger, "GetHit_F"),
            (BossModel.AnimHover, "Idle1"),              // 海から浮かび上がる間
            (BossModel.AnimFly, "Walk_F"),
            (BossModel.AnimAirRoar, "Provokes"),
            (BossModel.AnimTakeOff, "Idle1"),
            (BossModel.AnimLanding, "WakeUp"),           // 浮かび上がりきって身を起こす（1.7 秒。待機 6.7 秒を当てると着地が長引いた）
            ("CR_Attack1", "Attack1"),
            ("CR_Attack2", "Attack2"),
            ("CR_Attack3", "Attack3"),
            ("CR_Attack4", "Attack4"),
            ("CR_Attack5", "Attack5"),
            ("CR_Attack6", "Attack6"),
            ("CR_Provokes", "Provokes"),
        };

        static readonly HashSet<string> LoopClips = new() { "Idle1", "Walk_F", "Walk_L", "Walk_R" };

        /// <summary>
        /// パックのクリップを .anim に複製し、ループを付け、`root` の前後左右の曲線を最初の値で固定する（上下は残す）。
        /// 既にあれば作り直さない（GUID を保つ＝Animator の参照が切れない）。
        /// </summary>
        static Dictionary<string, AnimationClip> PrepareClips()
        {
            string folder = ClipFolder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Crab");
            var result = new Dictionary<string, AnimationClip>();
            var names = new HashSet<string>();
            foreach (var (_, clip) in StateMap) names.Add(clip);
            foreach (var name in names)
            {
                string dst = ClipFolder + "Crab_" + name + ".anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null) { result[name] = existing; continue; }
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(PackClipFolder + name + ".fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) src = c;
                if (src == null) { Debug.LogWarning($"[CrabBuilder] クリップが見つかりません: {name}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = "Crab_" + name;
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
                if (state == BossModel.AnimKnockLoop)
                {
                    // ひっくり返ったまま：倒れ込みのクリップの最後の姿勢で止める。
                    st.speed = 0f;
                    st.cycleOffset = 0.99f;
                }
                if (state == BossModel.AnimIdle) sm.defaultState = st;
                i++;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------------------------------------------------------- 見た目

        /// <summary>パックの色違い 2（赤）のテクスチャで URP/Lit の複製を作り、発光を強める。</summary>
        static void Dress(GameObject model)
        {
            var mats = new Dictionary<string, Material>
            {
                // 夜の祭殿で赤い光が小さな点にしか見えなかったので強め（ドラゴンの 3.2 倍より上）。
                ["Armor"] = MakeMaterial("Armor", new Color(5.5f, 1.4f, 0.8f)),   // 甲羅の橙を赤寄りに
                ["Body"] = MakeMaterial("Body", new Color(6f, 6f, 6f)),
                ["Claw"] = MakeMaterial("Claw", new Color(6f, 6f, 6f)),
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
            var src = AssetDatabase.LoadAssetAtPath<Material>(PackMatFolder + part + "_Skin2.mat");
            string path = MatFolder + "CrabCorrupted_" + part + ".mat";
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
                if (src.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); }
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

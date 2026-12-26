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
    /// 第 4 章のボス「蛇神ナーガラジャ」（SciFi Snake）を組み立てる。密林の組み立て（JungleBuilder → JungleBossBuilder）が祭壇の岩山に置く。
    /// 何度実行しても同じ結果になる（開いているシーンの RootName を作り直す）。作りはカエル（FrogBuilder）と同じ。
    ///
    /// 【見た目】パックの色違い 2（橙に光る）の発光を赤へ掛けて、侵された番人にそろえる（Standard → URP/Lit の複製 `Boss/Materials/SnakeCorrupted_*.mat`）。
    ///  素の全長 16m・頭の高さ 3.3m を 1.15 倍。
    /// 【クリップ】Generic・アバター無し・どのクリップも root は動かない（実測）。倒れ込み（KnockOut）のクリップが無いので、
    ///  ダウン＝Death1（頭が地面へ落ちる）→ その最後の姿勢で止めたステート → Roar2 で起き上がる。複製は `_Dev/Animation/Snake/*.anim`（git 対象外・.meta はコミット）。
    /// 【戦い方】第 1 形態：噛みつき 2 種・左右の尾払い（横）・尾の叩きつけ（後ろ）・尾の薙ぎ→噛みつき・毒の礫（頭から 3 発）。
    ///  16m の体の頭と尾の両方が武器＝正面にいても後ろにいても安全ではない（後ろへ回ると尾の叩きつけ）。
    ///  第 2 形態（HP 60%）：**地中を潜って襲う**（BossSettings.Leap* を地中向き＝LeapAltitude が負）。潜る（姿が地面へ沈む）→ 地中を進む間は姿も
    ///  食らい判定も無く、プレイヤーの足元に赤い予告の円 → 足元から飛び出して噛み上げる（衝撃波）。2 回続ける。
    /// 【登場】祭壇の地面の下から飛び出して（土煙と揺れ）、咆哮＝名乗り。
    /// </summary>
    public static class SnakeBuilder
    {
        public const string RootName = "Boss_SciFiSnake";
        const string PrefabPath = "Assets/Sci-Fi Boss pack/Prefab/SciFi_Snake_Skin2.prefab";
        const string PackClipFolder = "Assets/Sci-Fi Boss pack/SciFi_Snake/Animations/Anim_SciFi_Snake@";
        const string PackMatFolder = "Assets/Sci-Fi Boss pack/SciFi_Snake/Materials/Skin2/M_SciFi_Snake_";
        const string ClipFolder = "Assets/_Dev/Animation/Snake/";
        const string ControllerPath = "Assets/_Dev/Animation/BossSnake.controller";
        const string MovesetPath = "Assets/_Dev/Features/Boss/Data/SnakeMoveset.asset";
        const string MatFolder = "Assets/_Dev/Features/Boss/Materials/";
        const string DonorScene = "Assets/_Dev/Scenes/Dev.unity";
        const float S = 1.15f;

        /// <summary>ヘビを組む（spot に facing で置き、arena を部屋にする）。組んだ BossView を返す。</summary>
        public static BossView Build(Vector3 spot, Quaternion facing, BossArena arena)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogWarning("[SnakeBuilder] Sci-Fi Boss pack のヘビが見つかりません（THIRDPARTY_ASSETS.md 参照）。"); return null; }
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
                if (dragon == null) { Debug.LogWarning("[SnakeBuilder] ドラゴンが見つかりません（部品を借ります）。"); return null; }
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

            // --- 食らい判定（頭が弱点、首・胴、尾は少し硬い）---
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            Hurt("Hurt_Head", B("head"), Vector3.zero, 0.9f * S, 1.4f, hurtLayer);
            Hurt("Hurt_Neck", B("neck_1"), Vector3.zero, 0.8f * S, 1.1f, hurtLayer);
            Hurt("Hurt_Chest", B("spine5"), Vector3.zero, 0.9f * S, 1f, hurtLayer);
            Hurt("Hurt_Spine", B("spine2"), Vector3.zero, 0.9f * S, 1f, hurtLayer);
            Hurt("Hurt_Base", B("spine"), Vector3.zero, 0.9f * S, 1f, hurtLayer);
            foreach (var n in new[] { "tail_main3", "tail_main6", "tail_main9", "tail_main12", "tail_main15", "tail_main18" })
                Hurt("Hurt_" + n, B(n), Vector3.zero, 0.75f * S, 0.8f, hurtLayer);

            // --- 攻撃の当たり判定（頭・尾の先・尾の中ほど）と軌跡 ---
            var dragonTrail = dragon.GetComponentInChildren<WeaponTrail>(true);
            Hitbox(root.transform, "Head", B("neck_2"), B("jaw_upper"), 0.9f * S, dragonTrail);
            Hitbox(root.transform, "TailTip", B("tail_main16"), B("tail_main23"), 0.75f * S, dragonTrail);
            Hitbox(root.transform, "TailMid", B("tail_main8"), B("tail_main16"), 0.8f * S, null);
            Hitbox(root.transform, "Body", B("spine3"), null, 1.6f * S, null);

            // --- ロックオン（胸、部位＝頭・尾の中ほど・尾の先）---
            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("_point").objectReferenceValue = B("spine5");
            lso.FindProperty("_heightOffset").floatValue = 0.3f;
            lso.FindProperty("_framingRadius").floatValue = 3.5f;
            var parts = lso.FindProperty("_parts");
            var partBones = new[] { B("head"), B("tail_main9"), B("tail_main18") };
            parts.arraySize = partBones.Length;
            for (int i = 0; i < partBones.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = partBones[i];
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- 毒の礫（ドラゴンの光弾の部品を写して紫がかった赤に）・衝撃波・稲妻 ---
            var launcher = root.AddComponent<BossProjectileLauncher>();
            var dl = dragon.GetComponent<BossProjectileLauncher>();
            if (dl != null) EditorUtility.CopySerialized(dl, launcher);
            var lso2 = new SerializedObject(launcher);
            lso2.FindProperty("_orbColor").colorValue = new Color(2.6f, 0.4f, 1.2f, 1f);
            lso2.FindProperty("_orbSize").floatValue = 0.7f;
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
            vso.FindProperty("_muzzle").objectReferenceValue = B("jaw_joint") ?? B("head");
            vso.FindProperty("_displayName").stringValue = "古蛇の聖骸ナーガラジャ";
            vso.FindProperty("_epithet").stringValue = "古寺の聖骸";
            vso.FindProperty("_introLine").stringValue = "";
            vso.FindProperty("_finalBoss").boolValue = true;
            vso.FindProperty("_voice").enumValueIndex = (int)BossVoice.Snake; // 爬虫類の叫び・金属の鱗（シャーという威嚇の素材は手持ちに無い）
            vso.FindProperty("_crossFade").floatValue = 0.25f;
            vso.FindProperty("_groundMask").intValue = 1 << 0; // 地形だけ
            vso.FindProperty("_bodyStart").vector3Value = new Vector3(0f, 0f, -2f);
            vso.FindProperty("_bodyEnd").vector3Value = new Vector3(0f, 0f, 0.8f);
            vso.FindProperty("_bodyRadius").floatValue = 1.3f * S;
            vso.FindProperty("_geyserColor").colorValue = new Color(1.6f, 1.1f, 0.6f, 1f);           // 土煙（飛び出す時の見た目）
            vso.FindProperty("_geyserWarningColor").colorValue = new Color(1.6f, 0.25f, 0.15f, 1f); // 足元から飛び出す所の予告（赤）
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
            Debug.Log($"[SnakeBuilder] ボス「蛇神ナーガラジャ」を組み立てました（{spot}）。");
            return view;
        }

        static void Hurt(string name, Transform bone, Vector3 localOffset, float worldRadius, float multiplier, int layer)
        {
            if (bone == null) { Debug.LogWarning($"[SnakeBuilder] 骨が見つかりません: {name}"); return; }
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
            if (start == null) { Debug.LogWarning($"[SnakeBuilder] 骨が見つかりません: {part}"); return; }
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

        internal const float BalanceHp = 1800f, BalanceAttack = 1.15f;

        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            // 【2026-10-21 に強化】「蛇ボス一番弱く気がする」：HP 1300・攻撃 1.1 倍・速さ 1.0 は第 3 章のカエル（HP 1100）と大差なく、
            //   様子見と隙も長くて一方的に斬れた。→ HP・体幹・攻撃・速さを上げ、様子見と隙を詰め、向き直りを速く（背後に回りにくい）、
            //   連携を増やし、地中を潜る技を第 1 形態から。拘束攻撃（締めつけ）も足した。
            s.MaxHp = BalanceHp;
            s.MaxPoise = 280f;
            s.KnockdownSeconds = 3f;
            s.AttackPower = BalanceAttack;
            s.Phase2Threshold = 0.65f;
            s.BaseSpeed = 1.15f;
            s.Phase2Speed = 1.35f;
            s.EngageDistance = 0f;        // 祭壇に入ったら始まる
            s.WalkSpeed = 3.4f * S;
            s.TurnSpeed = 125f;
            s.IdleTurnSpeed = 80f;
            s.TurnThreshold = 181f;       // 旋回のクリップは使わない（滑らかに向き直る）
            s.StopDistance = 4.5f * S;
            s.StrafeChance = 0.3f;        // 這い回って間合いを測る
            s.StrafeSeconds = new Vector2(0.8f, 1.6f);
            s.StrafeSpeed = 2.4f * S;
            s.StrafeRange = new Vector2(5f, 14f);
            s.FollowUpChance = 0.6f;
            s.Phase2FollowUpBonus = 0.25f;
            s.MaxFollowUps = 3;
            s.ObserveSeconds = new Vector2(0.2f, 0.55f);
            s.FlightChance = 0f;
            // 地中を潜って襲う（第 2 形態だけ）：大跳躍の仕組みを地中向きに（LeapAltitude が負）。
            //  潜る 0.9 秒（姿が沈む）→ 地中を進む 1.6 秒（姿も食らい判定も無い・足元に予告の円）→ 0.35 秒で飛び出す（衝撃波）。2 回続ける。
            s.LeapChance = 0.3f;
            s.LeapPhase = 1;              // 第 1 形態から潜る（第 2 形態は頭脳がより多く選ぶ）
            s.LeapCooldown = 8f;
            s.LeapChain = 2;
            s.LeapTakeOffPoint = 0.15f;   // 這い始めてすぐ潜る
            s.LeapAltitude = -9f;
            s.LeapRiseSeconds = 0.9f;
            s.LeapHangSeconds = 1.3f;
            s.LeapFallSeconds = 0.35f;
            s.LeapDamage = 30f;
            s.LeapBlastRadius = 5.5f;
            s.LeapRecoverySeconds = 1.2f;
            // 登場：祭壇の地面の下から飛び出す（カニの海からの浮上と同じ仕組み）。
            s.EntranceFromSky = true;
            s.EntranceAltitude = -10f;
            s.EntranceSeconds = 0.5f;
            s.LandingImpactPoint = 0.35f; // 噛み上げ（Attack6）の頭が上がりきる所
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 16f;
            s.LandingBlastRadius = 6f;
            s.RoarPeakPoint = 0.45f;
            s.RoarDamage = 0f;
            s.ProjectileDamage = 16f;     // 毒の礫
            s.ProjectileSpeed = 15f;
            s.ProjectileBlastRadius = 2.4f;
            s.Brain = BossBrainKind.Frog; // プレイヤーを読む頭脳（数値はカエルと同じ。大跳躍＝ここでは地中へ潜る）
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
            d.RecoverySeconds = recovery * 0.7f; // 隙を 3 割詰める（2026-10-21 の強化）
            d.TrackTurnSpeed = 100f;
            return d;
        }

        /// <summary>
        /// 技データ。当たり区間は頭と尾の先（tail_main23）の速さの山（実測）から決めた。どのクリップも root は動かない。
        ///  0 噛みつき（Attack1：頭 0.35〜0.38、届き 3.3m）  1 噛み砕き（Attack6：頭 0.35〜0.38）
        ///  2 右の尾払い（Attack2：頭が右へ 0.45〜0.57 → 尾の先が右側を 0.62〜0.70 に 209m/s で払う）  3 左の尾払い（Attack7：左右反対）
        ///  4 尾の叩きつけ（Attack4：尾の先が後ろの地面を 0.38〜0.47 に叩く＝衝撃波。後ろに回った相手に）  5 尾の叩きつけ・左（Attack8：0.40〜0.48）
        ///  6 尾の巻きつけ（Attack5：尾 0.18〜0.28 で巻き取る＝拘束 → 外したら頭 0.48〜0.53）  7 尾の大巻きつけ（Attack9：尾が横 8.7m まで 0.20〜0.23 → 頭 0.50〜0.53）
        ///  8 毒の礫（Attack3：頭から 3 発 0.3〜0.6 → 尾 0.83〜0.93 の払い）
        /// </summary>
        static BossMoveset BuildMoveset()
        {
            var ms = AssetDatabase.LoadAssetAtPath<BossMoveset>(MovesetPath);
            if (ms == null)
            {
                ms = ScriptableObject.CreateInstance<BossMoveset>();
                AssetDatabase.CreateAsset(ms, MovesetPath);
            }
            var spit = Def("毒の礫", "SN_Attack3", 5f, 6f, 22f, 60f, 1.2f, 6f, 0.3f, 0.95f, 0.8f, 0f, Vector2.zero,
                           new[] { Hit("TailTip", 0.82f, 0.94f, 14f), Hit("TailMid", 0.82f, 0.94f, 12f) });
            spit.ProjectileCount = 3;
            spit.ProjectileWindow = new Vector2(0.3f, 0.6f);
            var slamR = Def("尾の叩きつけ", "SN_Attack4", 3f, 0f, 16f, 180f, 1.4f, 3f, 0.2f, 0.75f, 1.0f, 0f, Vector2.zero,
                            new[] { Hit("TailTip", 0.36f, 0.50f, 22f, ground: true), Hit("TailMid", 0.36f, 0.50f, 16f) });
            slamR.Angle = new Vector2(100f, 180f); // 後ろに回った相手だけ
            var slamL = Def("尾の叩きつけ・左", "SN_Attack8", 2.87f, 0f, 16f, 180f, 1.4f, 3f, 0.2f, 0.75f, 1.0f, 0f, Vector2.zero,
                            new[] { Hit("TailTip", 0.38f, 0.51f, 22f, ground: true), Hit("TailMid", 0.38f, 0.51f, 16f) });
            slamL.Angle = new Vector2(100f, 180f);
            var sweepR = Def("右の尾払い", "SN_Attack2", 2.83f, 0f, 13f, 150f, 1.3f, 2f, 0.4f, 0.85f, 0.9f, 0f, Vector2.zero,
                             new[] { Hit("Head", 0.45f, 0.58f, 14f), Hit("TailTip", 0.60f, 0.72f, 18f), Hit("TailMid", 0.60f, 0.72f, 14f) });
            sweepR.Angle = new Vector2(30f, 150f); // 横にいる相手
            var sweepL = Def("左の尾払い", "SN_Attack7", 2.87f, 0f, 13f, 150f, 1.3f, 2f, 0.4f, 0.85f, 0.9f, 0f, Vector2.zero,
                             new[] { Hit("Head", 0.45f, 0.58f, 14f), Hit("TailTip", 0.61f, 0.72f, 18f), Hit("TailMid", 0.61f, 0.72f, 14f) });
            sweepL.Angle = new Vector2(30f, 150f);
            // 9 締めつけ（拘束攻撃、2026-10-21「ボスなんか地味だな。拘束攻撃とかあってもいいかも」）：
            //   噛みつき（Attack1）を溜めてから突っ込み、頭が当たったらそのまま咥えて持ち上げ（Roar＝頭をもたげて吼える）、締め上げてから投げ捨てる。
            //   ガード・パリィ不可（避けるしかない）。溜めの間に頭が赤く光る（ディレイの予告）。連打で早く抜けられる。
            var grabHit = Hit("Head", 0.32f, 0.43f, 10f);
            grabHit.Grab = true;
            var grab = Def("締めつけ", "SN_Attack1", 2.33f, 0f, 5.5f, 35f, 1.4f, 9f, 0.3f, 0.75f, 1.3f, 3f, new Vector2(0.25f, 0.37f),
                           new[] { grabHit }, delay: 0.6f);
            grab.GrabHoldState = GrabHoldState;
            grab.GrabSeconds = 2.8f;
            grab.GrabTickDamage = 7f;
            grab.GrabThrowDamage = 24f;

            // 6・7 尾の巻きつけ（2026-10-21「つかみを入れてほしかったのは Attack5 と Attack9。尻尾でつかむ感じ」）：
            //   尾で薙ぐ区間が当たったら、尾でプレイヤーを巻き取って持ち上げ（掴む部位＝尾の先 TailTip）、頭をもたげて吼えながら締め上げ、投げ捨てる。
            //   後半の噛みつきは、巻き取れなかった時（避けられた・ガードされた）だけ出る。ガード・パリィ不可（尾を見て跳ぶか転がって避ける）。
            BossAttackDefinition TailWrap(string name, string state, float maxRange, float maxAngle, float weight, float cooldown, float trackUntil,
                                          Vector2 lungeWindow, Vector2 tail, float tipDamage, float midDamage, Vector2 head, int phase, float delay)
            {
                var tip = Hit("TailTip", tail.x, tail.y, tipDamage);
                tip.Grab = true;
                var mid = Hit("TailMid", tail.x, tail.y, midDamage);
                mid.Grab = true;
                var d = Def(name, state, 4f, 0f, maxRange, maxAngle, weight, cooldown, trackUntil, 0.8f, 1.0f, 2f, lungeWindow,
                            new[] { tip, mid, Hit("Head", head.x, head.y, 18f) }, phase: phase, delay: delay);
                d.GrabHoldState = GrabHoldState;
                d.GrabSeconds = 2.4f;
                d.GrabTickDamage = 6f;
                d.GrabThrowDamage = 20f;
                return d;
            }
            ms.Attacks = new List<BossAttackDefinition>
            {
                Def("噛みつき", "SN_Attack1", 2.33f, 0f, 5.5f, 40f, 2f, 0f, 0.3f, 0.75f, 0.9f, 2f, new Vector2(0.25f, 0.37f),
                    new[] { Hit("Head", 0.32f, 0.43f, 18f) }, follow: new[] { 1 }),
                Def("噛み砕き", "SN_Attack6", 2.4f, 0f, 5.5f, 40f, 1.5f, 0f, 0.3f, 0.75f, 0.9f, 2f, new Vector2(0.25f, 0.37f),
                    new[] { Hit("Head", 0.32f, 0.43f, 20f) }),
                sweepR,
                sweepL,
                slamR,
                slamL,
                TailWrap("尾の巻きつけ", "SN_Attack5", 9f, 70f, 1.3f, 3f, 0.42f, new Vector2(0.42f, 0.5f),
                         new Vector2(0.16f, 0.30f), 12f, 10f, new Vector2(0.46f, 0.56f), 1, 0.25f),
                TailWrap("尾の大巻きつけ", "SN_Attack9", 11f, 90f, 1.2f, 4f, 0.44f, new Vector2(0.44f, 0.52f),
                         new Vector2(0.17f, 0.27f), 14f, 11f, new Vector2(0.48f, 0.56f), 2, 0f),
                spit,
                grab,
            };
            var tags = new[]
            {
                BossMoveTags.Fast,                                  // 0 噛みつき
                BossMoveTags.Fast,                                  // 1 噛み砕き
                BossMoveTags.Sweep | BossMoveTags.MultiHit,         // 2 右の尾払い
                BossMoveTags.Sweep | BossMoveTags.MultiHit,         // 3 左の尾払い
                BossMoveTags.GuardBreak,                            // 4 尾の叩きつけ（衝撃波）
                BossMoveTags.GuardBreak,                            // 5 尾の叩きつけ・左
                BossMoveTags.Sweep | BossMoveTags.GuardBreak,       // 6 尾の巻きつけ（拘束・ガード不能）
                BossMoveTags.Sweep | BossMoveTags.GuardBreak,       // 7 尾の大巻きつけ（拘束・ガード不能、第 2 形態）
                BossMoveTags.Ranged,                                // 8 毒の礫
                BossMoveTags.GuardBreak | BossMoveTags.GapCloser,   // 9 締めつけ（拘束攻撃・ガード不能）
            };
            for (int i = 0; i < ms.Attacks.Count && i < tags.Length; i++) ms.Attacks[i].Tags = tags[i];
            EditorUtility.SetDirty(ms);
            return ms;
        }

        // ---------------------------------------------------------------- クリップと Animator

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle1"),
            (BossModel.AnimWalk, "Creeping_F"),
            (BossModel.AnimStrafeL, "Creeping_L"),
            (BossModel.AnimStrafeR, "Creeping_R"),
            (BossModel.AnimTurnL, "Creeping_L"),
            (BossModel.AnimTurnR, "Creeping_R"),
            (BossModel.AnimTurn180, "Turn180"),
            (BossModel.AnimRoar, "Roar"),
            (BossModel.AnimKnockStart, "Death1"),
            (BossModel.AnimKnockLoop, "Death1"),        // 最後の姿勢で止める（BuildController）
            (BossModel.AnimKnockEnd, "Roar2"),          // 頭をもたげて起き上がる
            (BossModel.AnimDeath, "Death2"),
            (BossModel.AnimStagger, "GetHit_F2"),
            (BossModel.AnimHover, "Creeping_F"),
            (BossModel.AnimFly, "Creeping_F"),
            (BossModel.AnimAirRoar, "Roar"),
            (BossModel.AnimTakeOff, "Creeping_F"),
            (BossModel.AnimLanding, "Attack6"),         // 登場：地面から飛び出して噛み上げる
            (BossModel.AnimLeapStart, "Creeping_F"),    // 地中へ潜る：這いながら沈む
            (BossModel.AnimLeapAir, "Creeping_F"),
            (BossModel.AnimLeapLand, "Attack6"),        // 足元から飛び出して噛み上げる
            ("SN_Attack1", "Attack1"), ("SN_Attack2", "Attack2"), ("SN_Attack3", "Attack3"), ("SN_Attack4", "Attack4"),
            ("SN_Attack5", "Attack5"), ("SN_Attack6", "Attack6"), ("SN_Attack7", "Attack7"), ("SN_Attack8", "Attack8"),
            ("SN_Attack9", "Attack9"),
            (GrabHoldState, "Roar"),                    // 締めつけ：咥えたまま頭をもたげて吼える
        };

        /// <summary>締めつけ（拘束攻撃）で咥えたまま締め上げるステート。</summary>
        const string GrabHoldState = "SN_GrabHold";

        static readonly HashSet<string> LoopClips = new() { "Idle1", "Creeping_F", "Creeping_L", "Creeping_R" };

        /// <summary>パックのクリップを .anim に複製してループを付ける（root は動かないので固定しない）。</summary>
        static Dictionary<string, AnimationClip> PrepareClips()
        {
            if (!AssetDatabase.IsValidFolder(ClipFolder.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Snake");
            var result = new Dictionary<string, AnimationClip>();
            var names = new HashSet<string>();
            foreach (var (_, clip) in StateMap) names.Add(clip);
            foreach (var name in names)
            {
                string dst = ClipFolder + "Snake_" + name + ".anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null) { result[name] = existing; continue; }
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(PackClipFolder + name + ".fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) src = c;
                if (src == null) { Debug.LogWarning($"[SnakeBuilder] クリップが見つかりません: {name}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = "Snake_" + name;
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
                    // 倒れたまま：頭が地面へ落ちきった最後の姿勢で止める。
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

        /// <summary>色違い 2（橙に光る）のテクスチャで URP/Lit の複製を作り、発光を赤へ寄せて強める。</summary>
        static void Dress(GameObject model)
        {
            var mats = new Dictionary<string, Material>
            {
                ["Armor"] = MakeMaterial("Armor", new Color(5.5f, 0.8f, 0.5f)),
                ["Body"] = MakeMaterial("Body", new Color(5f, 0.7f, 0.4f)),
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
            string path = MatFolder + "SnakeCorrupted_" + part + ".mat";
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

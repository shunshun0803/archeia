using System.Collections.Generic;
using TinkerTinker.LockOn;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 雑魚の種類（盾兵・射手・隊長）を組み立てるエディタツール。メニュー <c>Tinker/Grunt/Build Variants</c>。何度実行しても同じ結果になる。
    ///
    /// 【やること】
    ///  1. Animator（GruntSoldier.controller）に射手の「Cast」（SS_Put＝右手を掲げる）と盾兵の「Stun」（SS_Stun＝よろめく）を足す。
    ///  2. 盾兵の構えた待機・歩き・走り＝AnimatorOverrideController（Idle/Walk/Run の SS_* を SS_SP_* に差し替えるだけ）。
    ///  3. 見た目（GruntArmorBuilder）：AncientMachine シェーダーのマテリアル（光の色で見分ける：剣兵＝シアン、盾兵＝青、
    ///     射手＝赤橙、隊長＝金）と、骨に付ける石と青銅の装甲部品（種類ごとに頭と肩の形を変える）。
    ///  4. 剣兵のプレハブから派生プレハブ（Prefab Variant）を作る：武器の表示・マテリアル・大きさ・体の半径。
    ///     盾兵＝丸盾＋剣、射手＝素手（光弾を撃つ）、隊長＝1.6 倍・斧＋丸盾・頭上のバー。
    ///  5. シーンの GruntHorde に種類の一覧と光弾（GruntProjectiles）を設定する。
    /// 【なぜ派生プレハブか】剣兵のプレハブ（当たり判定・食らい判定・ロックオンの配置）を直せば全種類に反映される。
    /// </summary>
    public static partial class GruntVariantBuilder
    {
        const string Dir = "Assets/_Dev/Features/Grunt/";
        const string SoldierPath = Dir + "GruntSoldier.prefab";
        const string ControllerPath = "Assets/_Dev/Animation/GruntSoldier.controller";
        const string ShieldControllerPath = "Assets/_Dev/Animation/GruntShield.overrideController";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string ClipRoot = "Assets/ThirdParty/CombatGirlsCharacterPack";
        const string FirstChapterScene = "Assets/_Dev/Scenes/Dev.unity";

        [MenuItem("Tinker/Grunt/Build Variants")]
        public static void Build()
        {
            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (soldier == null || controller == null) { Debug.LogWarning("[GruntVariantBuilder] 剣兵のプレハブか Animator が見つかりません。"); return; }

            var clips = LoadClips();
            EnsureState(controller, GruntModel.AnimCast, clips, "SS_Put", new Vector3(500, 300, 0));
            EnsureState(controller, GruntModel.AnimStun, clips, "SS_Stun", new Vector3(500, 360, 0));
            EnsureMoveStates(controller, clips);
            var shieldController = BuildShieldOverride(controller, clips);

            // --- 見た目：遺跡の機械兵のマテリアル（AncientMachine）と装甲部品（GruntArmorBuilder）---
            GruntArmorBuilder.ResetMeshCache();
            var mats = GruntArmorBuilder.PrepareMaterials();
            using (var scope = new PrefabUtility.EditPrefabContentsScope(SoldierPath))
            {
                // 剣兵のプレハブ本体に共通部品＋剣兵専用の部品を付ける（派生プレハブへ引き継がれる）。
                GruntArmorBuilder.ApplyBody(scope.prefabContentsRoot, mats[GruntArmorBuilder.Kind.Soldier]);
                GruntArmorBuilder.BuildSoldierParts(scope.prefabContentsRoot, mats[GruntArmorBuilder.Kind.Soldier]);
                // CombatGirls 以外のモーション再生中も剣・盾が手に付いてくるようにする（派生プレハブへ引き継がれる）。
                EnsureWeaponGrip(scope.prefabContentsRoot);
            }
            soldier = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPath);

            // --- 派生プレハブ ---
            var shield = MakeVariant(soldier, "GruntShield", go =>
            {
                SetWeapons(go, sword: true, kite: false, round: true, axe: false);
                Dress(go, GruntArmorBuilder.Kind.Shield, mats);
                var anim = go.GetComponentInChildren<Animator>();
                if (anim != null) anim.runtimeAnimatorController = shieldController;
            });
            var archer = MakeVariant(soldier, "GruntArcher", go =>
            {
                SetWeapons(go, sword: false, kite: false, round: false, axe: false);
                Dress(go, GruntArmorBuilder.Kind.Archer, mats);
            });
            var captain = MakeVariant(soldier, "GruntCaptain", go =>
            {
                go.transform.localScale = Vector3.one * 1.6f;
                SetWeapons(go, sword: false, kite: false, round: true, axe: true);
                Dress(go, GruntArmorBuilder.Kind.Captain, mats);
                var view = go.GetComponent<GruntView>();
                var so = new SerializedObject(view);
                so.FindProperty("_bodyRadius").floatValue = 0.75f;
                so.FindProperty("_barHeight").floatValue = 3.4f;
                so.ApplyModifiedPropertiesWithoutUndo();
                var lockOn = go.GetComponentInChildren<LockOnTarget>();
                if (lockOn != null)
                {
                    var lso = new SerializedObject(lockOn);
                    lso.FindProperty("_framingRadius").floatValue = 1.6f;
                    lso.ApplyModifiedPropertiesWithoutUndo();
                }
            });

            // 重装兵（第 2 章〜）：1.25 倍の体に凧形の大盾と剣。盾兵と同じ構え歩き。第 1 章の群れには入れない（港の組み立てが使う）。
            MakeVariant(soldier, "GruntHeavy", go =>
            {
                go.transform.localScale = Vector3.one * 1.25f;
                SetWeapons(go, sword: true, kite: true, round: false, axe: false);
                // 凧形の盾は素のままだと高さ 0.9m（体の陰に隠れて見えなかった）→ 1.5 倍の「大盾」に。持ち手が原点なので握りはずれない。
                var kite = Find(go.transform, "Weapon_Shiled");
                if (kite != null) kite.localScale = Vector3.one * 1.5f;
                Dress(go, GruntArmorBuilder.Kind.Heavy, mats);
                var anim = go.GetComponentInChildren<Animator>();
                if (anim != null) anim.runtimeAnimatorController = shieldController;
                var view = go.GetComponent<GruntView>();
                var so = new SerializedObject(view);
                so.FindProperty("_bodyRadius").floatValue = 0.55f;
                so.FindProperty("_barHeight").floatValue = 3.46f; // ローカルの高さ = これ÷1.6、拡大率 1.25 を掛けて頭（2.1m）の 0.6m 上
                so.ApplyModifiedPropertiesWithoutUndo();
                var lockOn = go.GetComponentInChildren<LockOnTarget>();
                if (lockOn != null)
                {
                    var lso = new SerializedObject(lockOn);
                    lso.FindProperty("_framingRadius").floatValue = 1.25f;
                    lso.ApplyModifiedPropertiesWithoutUndo();
                }
            });

            // 潜り兵（第 2 章だけ）：剣だけの細身。背びれと海緑の光。港の組み立てが使う。
            MakeVariant(soldier, "GruntDiver", go =>
            {
                SetWeapons(go, sword: true, kite: false, round: false, axe: false);
                Dress(go, GruntArmorBuilder.Kind.Diver, mats);
            });

            // 霧影兵（第 3 章だけ）：剣だけの細身。尖った頭巾・赤い目・垂れ帯。沼の組み立てが使う。
            MakeVariant(soldier, "GruntShade", go =>
            {
                SetWeapons(go, sword: true, kite: false, round: false, axe: false);
                Dress(go, GruntArmorBuilder.Kind.Shade, mats);
            });

            // 雷槍兵（第 5 章だけ）：長い槍と避雷針の冠。砦の組み立てが使う。
            BuildStormSpear(soldier, mats);

            // --- シーン：種類の一覧と光弾（第 1 章のシーンだけ。第 2 章以降の一覧は各章の組み立てツールが書く）---
            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (config != null && config.gameObject.scene.path != FirstChapterScene)
            {
                Debug.Log($"[GruntVariantBuilder] 開いているシーン（{config.gameObject.scene.path}）は第 1 章ではないので、雑魚の一覧は書き換えません（プレハブだけ作りました）。");
                config = null;
                AssetDatabase.SaveAssets();
                return;
            }
            if (config != null)
            {
                var cso = new SerializedObject(config);
                var soldierSettings = GruntSettings.Default;
                var variants = new[]
                {
                    new GruntVariant { Name = "剣兵", Prefab = soldier.GetComponent<GruntView>(), Settings = soldierSettings, PoolSize = 30, MaxAlive = 18, Weight = 6f },
                    new GruntVariant { Name = "盾兵", Prefab = shield, Settings = GruntSettings.Shield, PoolSize = 8, MaxAlive = 5, Weight = 2f },
                    new GruntVariant { Name = "射手", Prefab = archer, Settings = GruntSettings.Archer, PoolSize = 6, MaxAlive = 4, Weight = 1.5f },
                    // 隊長＝拠点兵長（拠点があるシーンでは拠点ごとに 1 体＝3 体まで）。拠点が無いシーンでは撃破 15 ごとに出る。
                    new GruntVariant { Name = "隊長", Prefab = captain, Settings = GruntSettings.Captain, PoolSize = 3, MaxAlive = 3, Weight = 0f, EveryKills = 15, ShowHealthBar = true, Commander = true },
                };
                Undo.RecordObject(config, "Build Grunt Variants");
                config.SetVariants(variants);
                TinkerTinker.Field.Editor.SquadBuilder.EnsurePools(config); // 拠点の外の部隊の分のプール
                HordeDensity.ApplyToActiveScene(); // 章ごとの群れの濃さ（同時の数・守備隊）を表から書き直す

                var projectiles = config.GetComponent<GruntProjectiles>();
                if (projectiles == null) projectiles = Undo.AddComponent<GruntProjectiles>(config.gameObject);
                var pso = new SerializedObject(projectiles);
                pso.FindProperty("_orbMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Mat + "BossEnergyOrb.mat");
                pso.FindProperty("_trailMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Mat + "Lightning.mat");
                pso.ApplyModifiedProperties();
                cso.Update();
                cso.FindProperty("_projectiles").objectReferenceValue = projectiles;
                cso.ApplyModifiedProperties();
                EditorUtility.SetDirty(config);
                EditorSceneManager.MarkSceneDirty(config.gameObject.scene);
            }
            else Debug.LogWarning("[GruntVariantBuilder] シーンに GruntHordeConfig がありません（プレハブだけ作りました）。");

            AssetDatabase.SaveAssets();
            Debug.Log("[GruntVariantBuilder] 盾兵・射手・隊長・重装兵を組み立てました。シーンを保存してください。");
        }

        static Dictionary<string, AnimationClip> LoadClips()
        {
            var map = new Dictionary<string, AnimationClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipRoot }))
            {
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                {
                    if (o is AnimationClip c && !map.ContainsKey(c.name)) map[c.name] = c;
                }
            }
            return map;
        }

        /// <summary>
        /// 動きの幅のステート（2026-10-21「雑魚の動きも増やして」）：避ける・下がる＝主人公のクイックシフト（後ろ・左・右）、
        /// 飛び込み斬り＝主人公のダッシュ攻撃（Frank の Running_Attack01、_Dev/Animation/Frank/DashAttack.anim）。どちらも人型なので流用できる。
        /// メニュー <c>Tinker/Grunt/Add Move States</c> でも足せる（Build Variants の中でも呼ぶ）。
        /// </summary>
        [MenuItem("Tinker/Grunt/Add Move States")]
        static void EnsureMoveStatesMenu()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) return;
            EnsureMoveStates(controller, LoadClips());
            AssetDatabase.SaveAssets();
        }

        static void EnsureMoveStates(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            EnsureState(controller, GruntModel.AnimDodgeB, clips, "SS_Quickshift_B", new Vector3(750, 300, 0));
            EnsureState(controller, GruntModel.AnimDodgeL, clips, "SS_Quickshift_L", new Vector3(750, 360, 0));
            EnsureState(controller, GruntModel.AnimDodgeR, clips, "SS_Quickshift_R", new Vector3(750, 420, 0));
            var dash = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Dev/Animation/Frank/DashAttack.anim");
            if (dash != null) clips["DashAttack"] = dash;
            EnsureState(controller, GruntModel.AnimLunge, clips, "DashAttack", new Vector3(750, 480, 0));
            // 飛び降り（屋根から）：空中の斬り下ろし（AirAttack2）→ 着地（JumpLand）。
            var air = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Dev/Animation/Frank/AirAttack2.anim");
            if (air != null) clips["AirAttack2"] = air;
            var land = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Dev/Animation/Frank/JumpLand.anim");
            if (land != null) clips["JumpLand"] = land;
            EnsureState(controller, GruntModel.AnimDrop, clips, "AirAttack2", new Vector3(750, 540, 0));
            EnsureState(controller, GruntModel.AnimDropLand, clips, "JumpLand", new Vector3(750, 600, 0));
            // 避けるクリップは速めに（0.36 秒で跳び終える）。
            foreach (var cs in controller.layers[0].stateMachine.states)
                if (cs.state.name.StartsWith("Dodge_")) cs.state.speed = 1.4f;
            EditorUtility.SetDirty(controller);
        }

        /// <summary>ステートが無ければ足す（遷移は配線しない＝コードが CrossFadeInFixedTime で直接再生する）。</summary>
        static void EnsureState(AnimatorController controller, string name, Dictionary<string, AnimationClip> clips, string clip, Vector3 pos)
        {
            var sm = controller.layers[0].stateMachine;
            foreach (var cs in sm.states) if (cs.state.name == name) return;
            var st = sm.AddState(name, pos);
            clips.TryGetValue(clip, out var c);
            st.motion = c;
            EditorUtility.SetDirty(controller);
        }

        static AnimatorOverrideController BuildShieldOverride(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ShieldControllerPath);
            if (oc == null)
            {
                oc = new AnimatorOverrideController(controller);
                AssetDatabase.CreateAsset(oc, ShieldControllerPath);
            }
            oc.runtimeAnimatorController = controller;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            oc.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                string swap = pairs[i].Key.name switch { "SS_Idle" => "SS_SP_Idle", "SS_Walk" => "SS_SP_Walk", "SS_Run" => "SS_SP_Run", _ => null };
                if (swap != null && clips.TryGetValue(swap, out var c)) pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, c);
            }
            oc.ApplyOverrides(pairs);
            EditorUtility.SetDirty(oc);
            return oc;
        }

        /// <summary>派生プレハブに種類の色と装甲部品を着せる。</summary>
        static void Dress(GameObject go, GruntArmorBuilder.Kind kind, Dictionary<GruntArmorBuilder.Kind, GruntArmorBuilder.MatSet> mats)
        {
            GruntArmorBuilder.ApplyBody(go, mats[kind]);
            GruntArmorBuilder.BuildVariantParts(go, kind, mats[kind]);
        }

        /// <summary>
        /// 雑魚のプレハブのルートに <see cref="GruntWeaponGrip"/> を付ける（既にあれば何もしない）。
        /// 剣兵のプレハブに付ければ派生プレハブ（盾兵・射手・隊長・重装兵・潜り兵・霧影兵）へ引き継がれる。
        /// </summary>
        public static void EnsureWeaponGrip(GameObject root)
        {
            if (root.GetComponent<GruntWeaponGrip>() == null) root.AddComponent<GruntWeaponGrip>();
        }

        /// <summary>剣兵のプレハブに武器の握りを付ける（Build Variants を回さずに足したい時）。</summary>
        [MenuItem("Tinker/Grunt/Add Weapon Grip")]
        public static void AddWeaponGripToSoldier()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(SoldierPath)) EnsureWeaponGrip(scope.prefabContentsRoot);
            Debug.Log("[GruntVariantBuilder] 剣兵のプレハブに GruntWeaponGrip を付けました（派生プレハブへ引き継がれます）。");
        }

        /// <summary>剣兵のプレハブから派生プレハブを作り直す（edit で見た目・設定を変える）。GruntView を返す。</summary>
        static GruntView MakeVariant(GameObject soldier, string name, System.Action<GameObject> edit)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(soldier);
            go.name = name;
            edit(go);
            var saved = PrefabUtility.SaveAsPrefabAsset(go, Dir + name + ".prefab");
            Object.DestroyImmediate(go);
            return saved.GetComponent<GruntView>();
        }

        static void SetWeapons(GameObject go, bool sword, bool kite, bool round, bool axe)
        {
            // 剣は当たり判定（SwordHitbox）の基準の骨でもあるので、GameObject は残して見た目（Renderer）だけ切る。
            SetRenderer(go, "Weapon_Sword", sword);
            SetActive(go, "Weapon_Shiled", kite);
            SetActive(go, "Weapon_Round_Shield", round);
            SetActive(go, "Weapon_Axe", axe);
        }

        static void SetRenderer(GameObject go, string name, bool on)
        {
            var t = Find(go.transform, name);
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r != null) r.enabled = on;
        }

        static void SetActive(GameObject go, string name, bool on)
        {
            var t = Find(go.transform, name);
            if (t != null) t.gameObject.SetActive(on);
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}

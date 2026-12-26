using System.Collections.Generic;
using System.Reflection;
using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using TinkerTinker.Grunt;
using TinkerTinker.Grunt.EditorTools;
using TinkerTinker.LockOn;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 武将 1 人分の仕様（モデル・クリップ・技・調整値・武器の当たり判定・色）。GeneralBuilder.Build に渡す。
    /// 第 1 章の大剣「守護将ヴァルガ」は GeneralBuilder.Varga、第 2 章の槍の武将は SpearGeneral.Spec。
    /// </summary>
    public sealed class GeneralSpec
    {
        public string RootName, DisplayName, Epithet, IntroLine;
        public string ModelPath;
        /// <summary>パックのアニメの FBX がある所と、ファイル名の頭（例 "Frank_RPG@GreatSword_"）。</summary>
        public string PackAnimFolder, PackClipPrefix;
        /// <summary>
        /// クリップ名 → パックの FBX のパス（null なら PackAnimFolder＋PackClipPrefix＋名前＋".FBX"）。
        /// 暗殺者のパックのように、技（Root_Motion）と横歩き（In_Place）が別のフォルダにある時に使う。
        /// </summary>
        public System.Func<string, string> SourceOf;
        /// <summary>複製した FBX を置く所（_Dev/Animation/〜/）と、複製のファイル名の頭（例 "GreatSword_"）。</summary>
        public string ClipFolder, ClipPrefix;
        public string ControllerPath, MovesetPath;
        /// <summary>マテリアル名の頭（"General" → GeneralArmor.mat …）。</summary>
        public string MaterialPrefix = "General";
        public Vector3 SpawnPoint;
        /// <summary>待っている時の向き（Y 回転）。</summary>
        public float FacingY = 180f;
        public float Scale = 1f;
        /// <summary>モデルを下げる量(m、ワールド)。上下をポーズに焼き込むと立ち姿勢の足が浮く分。</summary>
        public float ModelDrop = 0.1f;
        public Color Glow = new Color(2.8f, 0.3f, 0.35f);
        /// <summary>ボスの頭脳が呼ぶステート名 → クリップ名（ClipList の名前）。</summary>
        public (string state, string clip)[] StateMap;
        /// <summary>使うクリップ（名前, ループするか）。</summary>
        public (string name, bool loop)[] ClipList;
        public System.Func<BossSettings> Settings;
        /// <summary>技の一覧（GeneralBuilder.Def / Hit で作る）。</summary>
        public System.Func<List<BossAttackDefinition>> Attacks;

        public struct WeaponSetup
        {
            /// <summary>当たり判定の始点の骨（武器の根元）。</summary>
            public string RootBone;
            /// <summary>先端の目印の骨。空なら RootBone の座標で TipLocal。</summary>
            public string TipBone;
            public Vector3 TipLocal;
            /// <summary>技データの部位名（"Sword" / "Spear"）。</summary>
            public string PartName;
            public float Radius;
            public float TrailTipExtension;
        }
        public WeaponSetup Weapon;
        /// <summary>二刀流の左の刀（当たり判定・軌跡を足す。片手の武将は null）。</summary>
        public WeaponSetup? Weapon2;
        /// <summary>崖・海へ進まない（BossView._avoidCliffs）。群島の要塞の機騎士だけ true。</summary>
        public bool AvoidCliffs;
        /// <summary>最終ボスとして組むか（撃破で章クリア・エンディングへ）。</summary>
        public bool IsFinalBoss;
        /// <summary>ボス部屋（指定があれば BossScope._arena へ接続する）。</summary>
        public BossArena Arena;

        /// <summary>描画部品の扱い：名前 → "cape" / "weapon" / "hide" / "armor"。</summary>
        public System.Func<string, string> RendererRole = n => "armor";

        /// <summary>胴の食らい判定（ルート座標・拡大前）。</summary>
        public Vector3 BodyCenter = new Vector3(0f, 1.15f, 0f);
        public float BodyHeight = 2.2f, BodyRadius = 0.45f, HeadRadius = 0.22f;
        public float LockOnFraming = 1.5f;
        /// <summary>地面を叩いた時の衝撃波の色（null ならドラゴンのまま）。</summary>
        public Color? BlastColor;
        /// <summary>地面から噴く柱（潮柱・地走り）の色と予告の円の色（null なら BossView の既定＝水色）。</summary>
        public Color? GeyserColor;
        public Color? GeyserWarningColor;
        /// <summary>鎧・マントの下地の色。</summary>
        public Color ArmorColor = new Color(0.44f, 0.38f, 0.28f);
        public Color CapeColor = new Color(0.42f, 0.08f, 0.1f);
    }

    /// <summary>
    /// 武将（中ボス）を組み立てるエディタツール。メニュー <c>Tinker/Boss/Build General</c>（第 1 章の「守護将ヴァルガ」）。
    /// 第 2 章の槍の武将は港の組み立て（HarborBuilder）が <see cref="Build(GeneralSpec)"/> に SpearGeneral.Spec を渡して組む。
    /// 何度実行しても同じ結果になる（シーンの RootName を作り直す）。クリップは FBX ごと複製して読み込む（PrepareClips）。
    ///
    /// 【なぜボスの仕組みを流用するか】ボスの頭脳（BossModel）は、技データ（距離・角度・予備動作で向き直る・当たり区間・連携・
    ///  ディレイ・踏み込み）・体幹とダウン・第 2 形態・パリィ・HUD のボスバーまで揃っている。頭脳は Animator のステートを
    ///  固定の名前（Idle1 / Walk_F / Roar / KnockOutStart …）で呼ぶだけなので、武将用の Animator に同じ名前のステートを作って
    ///  武器のモーションを割り当てれば、そのまま「人型の強敵」として動く。飛行は FlightChance 0 で使わない。
    ///
    /// 【見た目】Frank Slash Pack のキャラを、雑魚と同じ AncientMachine シェーダーで塗り直す（鎧・マント・光る武器）。
    /// 【登場】拠点を 2 つ制圧し、プレイヤーが近くにいると、上空から飛び降りて叩きつけ（衝撃波）→ 構え（名乗り）で戦闘開始。
    /// 【技】武器の先端の速さを実測して当たり区間を決める（技データの各関数のコメント）。
    /// </summary>
    public static class GeneralBuilder
    {
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        /// <summary>部品（軌跡・衝撃波）を借りるドラゴンがいるシーン。</summary>
        const string DonorScene = "Assets/_Dev/Scenes/Dev.unity";

        /// <summary>組み立て中の武将（マテリアル・部品の大きさで使う）。</summary>
        static GeneralSpec _spec;

        const float VargaScale = 1.1f;

        /// <summary>第 1 章の平原の武将「守護将ヴァルガ」（大剣）。</summary>
        public static GeneralSpec Varga => new GeneralSpec
        {
            RootName = "General_Varga",
            DisplayName = "使徒ヴァルガ",
            Epithet = "空門を閉ざす使徒",
            IntroLine = "……灯守か。王が戻られるまで、空の門は開かせぬ",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_RPG_GreatSword.FBX",
            PackAnimFolder = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_GreatSword/FBX_Animation/",
            PackClipPrefix = "Frank_RPG@GreatSword_",
            ClipFolder = "Assets/_Dev/Animation/General/",
            ClipPrefix = "GreatSword_",
            ControllerPath = "Assets/_Dev/Animation/GeneralGreatSword.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/GeneralMoveset.asset",
            MaterialPrefix = "General",
            SpawnPoint = new Vector3(0f, 0f, 4f), // 平原の中央（拠点に囲まれた広場）
            FacingY = 180f,                        // 南（谷道の方）を向いて待つ
            Scale = VargaScale,
            // 上下の動きをポーズに焼き込むと、立ち姿勢の足首が焼き込まない時より 10cm 浮く（実測 0.13m 対 0.03m）。
            ModelDrop = 0.1f,
            Glow = new Color(2.8f, 0.3f, 0.35f), // 深紅（雑魚のシアン・隊長の金と見分ける）
            // 紅蓮の地走り：大剣を叩きつけた所から深紅の光の柱が走る（港の武将の潮柱と同じ仕組みで色だけ違う）。
            GeyserColor = new Color(3.0f, 0.45f, 0.3f, 1f),
            GeyserWarningColor = new Color(1.1f, 0.18f, 0.14f, 1f),
            StateMap = VargaStateMap,
            ClipList = VargaClipList,
            Settings = VargaSettings,
            Attacks = VargaAttacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "GreatSword_Root",
                TipBone = "R_Slash_FX_Bone", // 刃先側の骨（根元から約 1.2m）
                TipLocal = new Vector3(0f, 0f, 1.2f),
                PartName = "Sword",
                Radius = 0.45f,
                TrailTipExtension = 0.3f,
            },
            // 背中に背負った鞘の剣（手の剣と二重になる）は隠す。
            RendererRole = n => n.Contains("Cape") ? "cape" : n.Contains("weapon_Back") ? "hide" : n.Contains("weapon") ? "weapon" : "armor",
        };

        [MenuItem("Tinker/Boss/Build General")]
        public static void Build() => Build(Varga);

        /// <summary>
        /// 武将を spec のとおりに組み立てる（開いているシーンの spec.RootName を作り直す）。組んだ BossView を返す（失敗は null）。
        /// 【部品を借りる】攻撃の軌跡（WeaponTrail）と衝撃波の見た目（BossProjectileLauncher）はドラゴンの物を写す。
        ///  開いているシーンにドラゴンがいなければ（第 2 章など）、第 1 章のシーンを一時的に重ねて開いて写し、閉じる
        ///  （写す部品は素材と数値だけでシーンの物を参照しないので、閉じても切れない）。
        /// </summary>
        public static BossView Build(GeneralSpec spec)
        {
            _spec = spec;
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath);
            if (modelAsset == null) { Debug.LogWarning($"[GeneralBuilder] Frank_Slash_Pack のモデルが見つかりません: {spec.ModelPath}（THIRDPARTY_ASSETS.md 参照）。"); return null; }
            var scene = EditorSceneManager.GetActiveScene();
            UnityEngine.SceneManagement.Scene donorScene = default;
            BossView dragon = FindDonor(spec.RootName);
            if (dragon == null && scene.path != DonorScene)
            {
                donorScene = EditorSceneManager.OpenScene(DonorScene, OpenSceneMode.Additive);
                dragon = FindDonor(spec.RootName);
            }
            try
            {
                if (dragon == null) { Debug.LogWarning("[GeneralBuilder] ドラゴンが見つかりません（衝撃波・軌跡の設定を借ります）。"); return null; }
                return BuildWith(spec, modelAsset, dragon, scene);
            }
            finally
            {
                if (donorScene.IsValid()) EditorSceneManager.CloseScene(donorScene, true);
                EditorSceneManager.SetActiveScene(scene);
            }
        }

        /// <summary>部品を借りる相手＝最後のボス（ドラゴン）。武将（中ボス）は除く（前に組んだ武将自身を掴むと、作り直しで消える）。</summary>
        static BossView FindDonor(string exclude)
        {
            foreach (var v in Object.FindObjectsByType<BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.gameObject.name != exclude && v.IsFinalBoss) return v;
            return null;
        }

        static BossView BuildWith(GeneralSpec spec, GameObject modelAsset, BossView dragon, UnityEngine.SceneManagement.Scene scene)
        {
            float scale = spec.Scale;
            var controller = BuildController(spec);
            var moveset = BuildMoveset(spec);

            foreach (var r in scene.GetRootGameObjects())
                if (r.name == spec.RootName) Object.DestroyImmediate(r);

            // --- ルート（位置・大きさ・DI・頭脳の View）---
            var root = new GameObject(spec.RootName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var t = Terrain.activeTerrain;
            Vector3 p = spec.SpawnPoint;
            if (t != null) p.y = t.SampleHeight(p) + t.GetPosition().y;
            root.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, spec.FacingY, 0f));
            root.transform.localScale = Vector3.one * scale;

            // --- 見た目 ---
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";
            // 上下の動きを焼き込んだ分だけ足が浮くので、モデルを下げて足を地面に着ける（ルートの拡大率の中なので ÷scale）。
            model.transform.localPosition = new Vector3(0f, -spec.ModelDrop / scale, 0f);
            model.transform.localRotation = Quaternion.identity;
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Dress(model, spec);

            Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
            AddGlowParts(root.transform, Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest), Bone(HumanBodyBones.Head));
            Transform Find(string name)
            {
                foreach (var tr in model.GetComponentsInChildren<Transform>(true)) if (tr.name == name) return tr;
                return null;
            }

            // --- 食らい判定（胴体のカプセル＋頭の球）---
            int hurtLayer = LayerMask.NameToLayer("Hurtbox");
            var body = new GameObject("Hurtbox_Body");
            body.transform.SetParent(root.transform, false);
            body.layer = hurtLayer;
            var cap = body.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.center = spec.BodyCenter;
            cap.height = spec.BodyHeight;
            cap.radius = spec.BodyRadius;
            body.AddComponent<Hurtbox>();
            var head = new GameObject("Hurtbox_Head");
            head.transform.SetParent(Bone(HumanBodyBones.Head), false);
            head.layer = hurtLayer;
            var sphere = head.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = spec.HeadRadius;
            var headHurt = head.AddComponent<Hurtbox>();
            SetFloat(headHurt, "_damageMultiplier", 1.2f);

            // --- 武器の当たり判定と軌跡（二刀流は右の刀＋左の刀）---
            var weapons = spec.Weapon2.HasValue ? new[] { spec.Weapon, spec.Weapon2.Value } : new[] { spec.Weapon };
            foreach (var w in weapons)
            {
                var weaponRoot = Find(w.RootBone);
                if (weaponRoot == null) { Debug.LogWarning($"[GeneralBuilder] 武器の骨が見つかりません: {w.RootBone}"); return null; }
                var tipBone = string.IsNullOrEmpty(w.TipBone) ? null : Find(w.TipBone);
                var tip = new GameObject("WeaponTip_" + w.PartName).transform;
                tip.SetParent(weaponRoot, false);
                if (tipBone != null) tip.position = tipBone.position;
                else tip.localPosition = w.TipLocal;
                var hitboxGo = new GameObject("Hitbox_" + w.PartName);
                hitboxGo.transform.SetParent(weaponRoot, false);
                var hitbox = hitboxGo.AddComponent<AttackHitbox>();
                var hso = new SerializedObject(hitbox);
                hso.FindProperty("_partName").stringValue = w.PartName;
                hso.FindProperty("_start").objectReferenceValue = weaponRoot;
                hso.FindProperty("_end").objectReferenceValue = tip;
                hso.FindProperty("_radius").floatValue = w.Radius;
                var dragonTrail = dragon.GetComponentInChildren<WeaponTrail>(true);
                if (dragonTrail != null)
                {
                    var trail = Object.Instantiate(dragonTrail.gameObject, root.transform).GetComponent<WeaponTrail>();
                    trail.name = "Trail_" + w.PartName;
                    var tso = new SerializedObject(trail);
                    tso.FindProperty("_bladeBase").objectReferenceValue = weaponRoot;
                    tso.FindProperty("_bladeTip").objectReferenceValue = tip;
                    tso.FindProperty("_tipExtension").floatValue = w.TrailTipExtension;
                    tso.ApplyModifiedPropertiesWithoutUndo();
                    hso.FindProperty("_trail").objectReferenceValue = trail;
                }
                hso.ApplyModifiedPropertiesWithoutUndo();
            }

            // --- ロックオンの的（胸）---
            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("_point").objectReferenceValue = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            lso.FindProperty("_heightOffset").floatValue = 0.3f;
            lso.FindProperty("_framingRadius").floatValue = spec.LockOnFraming;
            lso.ApplyModifiedPropertiesWithoutUndo();

            // --- 衝撃波の見た目（ドラゴンの光弾の部品を借りる：PlayBlast と地面合わせ）---
            var dragonLauncher = dragon.GetComponent<BossProjectileLauncher>();
            if (dragonLauncher != null)
            {
                var launcher = root.AddComponent<BossProjectileLauncher>();
                EditorUtility.CopySerialized(dragonLauncher, launcher);
                if (spec.BlastColor.HasValue)
                {
                    var bso = new SerializedObject(launcher);
                    bso.FindProperty("_orbColor").colorValue = spec.BlastColor.Value;
                    bso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // --- 頭脳の View ---
            var view = root.AddComponent<BossView>();
            var vso = new SerializedObject(view);
            vso.FindProperty("_animator").objectReferenceValue = animator;
            vso.FindProperty("_moveset").objectReferenceValue = moveset;
            vso.FindProperty("_lockOnTarget").objectReferenceValue = lockOn;
            vso.FindProperty("_launcher").objectReferenceValue = root.GetComponent<BossProjectileLauncher>();
            vso.FindProperty("_muzzle").objectReferenceValue = Bone(HumanBodyBones.Head);
            vso.FindProperty("_displayName").stringValue = spec.DisplayName;
            vso.FindProperty("_epithet").stringValue = spec.Epithet;
            vso.FindProperty("_introLine").stringValue = spec.IntroLine;
            vso.FindProperty("_finalBoss").boolValue = spec.IsFinalBoss;
            vso.FindProperty("_avoidCliffs").boolValue = spec.AvoidCliffs;
            if (spec.GeyserColor.HasValue) vso.FindProperty("_geyserColor").colorValue = spec.GeyserColor.Value;
            if (spec.GeyserWarningColor.HasValue) vso.FindProperty("_geyserWarningColor").colorValue = spec.GeyserWarningColor.Value;
            vso.FindProperty("_crossFade").floatValue = 0.15f;
            vso.FindProperty("_groundMask").intValue = new SerializedObject(dragon).FindProperty("_groundMask").intValue;
            vso.FindProperty("_bodyStart").vector3Value = new Vector3(0f, 0f, -0.15f);
            vso.FindProperty("_bodyEnd").vector3Value = new Vector3(0f, 0f, 0.25f);
            vso.FindProperty("_bodyRadius").floatValue = 0.55f;
            vso.ApplyModifiedPropertiesWithoutUndo();
            var settings = spec.Settings();
            settings.Brain = BossBrainKind.General; // 頭脳：プレイヤーの行動を読んで技を選ぶ（技の性格は BossBrainSetup の表）
            typeof(BossView).GetField("_settings", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, settings);

            // --- DI（プレイヤーのスコープの子）---
            var scope = root.AddComponent<BossScope>();
            var sso = new SerializedObject(scope);
            sso.FindProperty("parentReference.TypeName").stringValue = "TinkerTinker.PlayerController.PlayerControllerScope";
            if (spec.Arena != null) sso.FindProperty("_arena").objectReferenceValue = spec.Arena;
            sso.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            BossMobility.Apply(view); // 動きの大きさ（踏み込み・ステップ・跳んで避ける・回り込み）は表で当てる
            Debug.Log($"[GeneralBuilder] 武将「{spec.DisplayName}」を組み立てました（{p}）。シーンを保存してください。");
            return view;
        }

        /// <summary>
        /// ヴァルガの調整値。ボスの既定値から、人型の強敵として変えるところだけ上書きする。
        /// </summary>
        static BossSettings VargaSettings()
        {
            const float Scale = VargaScale;
            var s = BossSettings.Default;
            s.MaxHp = 900f;               // 2026-12-06 無双で 450→900（覚醒の刃・連撃の倍率で火力が上がり、すぐ倒れて弱く感じた。戦いは雑魚なしの 1 対 1）
            // 紅蓮の地走り（「武将が地味」2026-10-06）：叩きつけから深紅の柱が走る。登場の着地で足元を 2 重の輪が囲む。
            s.GeyserDamage = 12f;
            s.GeyserRadius = 1.5f;
            s.GeyserWarning = 0.65f;
            s.EntranceGeysers = 8;
            s.MaxPoise = 90f;             // パリィ 2 回（55% ずつ）でダウン
            s.KnockdownSeconds = 2.5f;
            s.AttackPower = 0.75f;        // 技データのダメージを 0.75 倍（難しすぎたため）
            s.Phase2Threshold = 0.5f;
            s.BaseSpeed = 1f;
            s.Phase2Speed = 1.15f;
            s.EngageDistance = 0f;        // 近づいても始まらない（拠点の制圧で呼ぶ）
            s.WalkSpeed = 4.2f * Scale;   // 走りのクリップで追う（接地した足の速さの実測 2.3 より速め。3.0 ではプレイヤーが歩いて離れるだけで追いつけず、動かない敵に見えた）
            s.TurnSpeed = 240f;           // 人型はその場でくるっと向き直れる
            s.StopDistance = 2.8f * Scale;
            s.TurnThreshold = 181f;       // 旋回アニメ（ドラゴンの左右 90°）は使わない＝常に滑らかに向き直る
            s.IdleTurnSpeed = 220f;
            s.StrafeChance = 0.35f;       // 間合いを測る時間を多めに（反撃の余地）
            s.StrafeSeconds = new Vector2(0.8f, 1.6f);
            s.StrafeSpeed = 1.7f * Scale; // 横歩きのクリップ（実測 1.2m/s より少し速く＝間合いを測る動きを見せる）
            s.StrafeRange = new Vector2(3f, 9f);
            s.FollowUpChance = 0.45f;     // 3 段コンボはつながることもある（0.65 では毎回つながり息をつく暇がなかった）
            s.Phase2FollowUpBonus = 0.25f;
            s.MaxFollowUps = 2;
            s.ObserveSeconds = new Vector2(0.4f, 0.9f); // 技と技の間（0.7〜1.3 では棒立ちの時間が長すぎた。隙は技ごとの Recovery で残す）
            s.EntranceFromSky = true;     // 上空から平原の中央へ飛び降りる
            s.EntranceAltitude = 16f;
            s.EntranceSeconds = 2.0f;     // 見せ場のカメラで降りてくる姿が見えるように（1.4 秒では一瞬で着地していた）
            s.RoarPeakPoint = 0.55f;      // 抜刀（Equip）の剣を構えきる所
            s.FlightChance = 0f;          // 飛ばない
            s.LandingImpactPoint = 0.33f; // 着地のクリップ＝跳び斬り（Attack04）の叩きつけ（実測 0.33）
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 18f;
            s.LandingBlastRadius = 5f;
            s.RoarDamage = 0f;            // 名乗り（抜刀）は衝撃波なし
            s.SummonOnBasesCaptured = 2;
            s.SummonRadius = 16f;         // 降りてくる所の 16m 以内に近づいた時だけ（2026-10-21 に 34 → 16「武将の登場が早い」）
            return s;
        }

        // ---------------------------------------------------------------- Animator

        /// <summary>
        /// ボスの頭脳が呼ぶステート名 → 大剣のクリップ。攻撃は GS_ で始まる名前（技データの StateName）。
        /// ドラゴンだけの動き（旋回・飛行）にも一応割り当てておく（呼ばれても破綻しないように）。
        /// </summary>
        static readonly (string state, string clip)[] VargaStateMap =
        {
            (BossModel.AnimIdle, "Equip_Idle"),
            (BossModel.AnimWalk, "8Way_Run_F"),
            (BossModel.AnimStrafeL, "8Way_Walk_L"),
            (BossModel.AnimStrafeR, "8Way_Walk_R"),
            (BossModel.AnimTurnL, "8Way_Walk_L"),
            (BossModel.AnimTurnR, "8Way_Walk_R"),
            (BossModel.AnimTurn180, "8Way_Walk_L"),
            (BossModel.AnimStepB, "Step_B"),                // 間合いを取り直す・跳んで避ける（2026-10-21 に足した）
            (BossModel.AnimStepL, "Step_L"),
            (BossModel.AnimStepR, "Step_R"),
            (BossModel.AnimRoar, "Equip"),                  // 名乗り＝抜刀して構える
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup01"),
            (BossModel.AnimDeath, "Die01"),
            (BossModel.AnimStagger, "Hit_Knockback"),       // パリィされてよろける
            (BossModel.AnimHover, "Jump"),                  // 登場：上空から落ちてくる間
            (BossModel.AnimFly, "Jump"),
            (BossModel.AnimAirRoar, "Equip"),
            (BossModel.AnimTakeOff, "Jump"),
            (BossModel.AnimLanding, "Attack04"),            // 登場の着地＝跳び斬りの叩きつけ（衝撃波）
            ("GS_Combo1", "Combo01_1"),
            ("GS_Combo2", "Combo01_2"),
            ("GS_Combo3", "Combo01_3"),
            ("GS_Combo4", "Combo01_4"),
            ("GS_Attack02", "Attack02"),
            ("GS_Attack03", "Attack03"),
            ("GS_Attack04", "Attack04"),
            ("GS_Skill01", "Skill01"),
            ("GS_Skill02", "Skill02"),
            ("GS_Skill03", "Skill03"),
        };

        /// <summary>使う大剣のクリップ（名前, ループするか）。待機・走り・横歩き・倒れている間・落ちてくる間はループ。</summary>
        static readonly (string name, bool loop)[] VargaClipList =
        {
            ("Equip_Idle", true), ("8Way_Run_F", true), ("8Way_Walk_L", true), ("8Way_Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false),
            ("Equip", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup01", false), ("Die01", false), ("Hit_Knockback", false),
            ("Jump", true), ("Attack02", false), ("Attack03", false), ("Attack04", false),
            ("Combo01_1", false), ("Combo01_2", false), ("Combo01_3", false), ("Combo01_4", false),
            ("Skill01", false), ("Skill02", false), ("Skill03", false),
        };

        /// <summary>
        /// パックのアニメの FBX を <c>spec.ClipFolder</c> へ複製し、複製だけ読み込み設定を変えてクリップを取り出す。
        ///
        /// 【なぜ FBX ごと複製するか】武将はルートの動きを使わずスクリプトで動かす（ボスと同じ）。ところがパックのクリップは
        ///  上下の動き・回転まですべて「ルートの動き」として抜き出す設定で、そのままだと倒れる・起き上がる・跳ぶの上下の動きが消えた
        ///  （倒れ込みで腰が持ち上がり、起き上がりで地面へ沈んでから急に立つ＝実測）。上下・回転は「ポーズに焼き込む」必要があるが、
        ///  焼き込みは FBX の読み込み時にしか効かず、複製した .anim に付けても効かない。パック本体の設定は触らない方針なので複製する。
        ///  前後左右の移動は焼き込まない（焼き込むと技の終わりに元の位置へ戻って見える）＝踏み込みは技データの LungeDistance で動かす。
        /// 【git】複製した FBX は素材なので git 対象外、.meta（読み込み設定と GUID）はコミットする。既にあれば上書きしない＝GUID を保つ。
        /// </summary>
        [MenuItem("Tinker/Animation/Restore Chapter 6 Frank Clips")]
        static void RestoreChapter6FrankClips()
        {
            PrepareClips(TwoHandGeneral.Spec(Vector3.zero));
            PrepareClips(ArcheusGeneral.Spec(Vector3.zero, 0f, null));
        }

        static Dictionary<string, AnimationClip> PrepareClips(GeneralSpec spec)
        {
            string folder = spec.ClipFolder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                int slash = folder.LastIndexOf('/');
                AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
            }
            Avatar avatar = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(spec.ModelPath)) if (o is Avatar a) avatar = a;

            var clips = new Dictionary<string, AnimationClip>();
            string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
            foreach (var (name, loop) in spec.ClipList)
            {
                string src = spec.SourceOf?.Invoke(name) ?? spec.PackAnimFolder + spec.PackClipPrefix + name + ".FBX";
                string dst = spec.ClipFolder + spec.ClipPrefix + name + ".FBX";
                string dstFull = System.IO.Path.Combine(projectRoot, dst);
                if (!System.IO.File.Exists(dstFull))
                {
                    // ファイルだけ複製する（既に .meta があればその GUID で読み込まれる＝Animator の参照が切れない）。
                    System.IO.File.Copy(System.IO.Path.Combine(projectRoot, src), dstFull);
                    AssetDatabase.ImportAsset(dst);
                }
                var mi = (ModelImporter)AssetImporter.GetAtPath(dst);
                if (mi == null) { Debug.LogWarning($"[GeneralBuilder] 読み込めません: {dst}"); continue; }
                if (IsConfigured(mi, loop))
                {
                    // 設定済み：読み込み直さない（20 本を毎回読み込み直すと時間がかかり、エディタの再読み込みで組み立てが途切れた）。
                    foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(dst))
                        if (o is AnimationClip done && !done.name.StartsWith("__preview")) clips[name] = done;
                    continue;
                }
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = avatar;
                mi.importAnimation = true;
                var settings = mi.defaultClipAnimations;
                foreach (var c in settings)
                {
                    c.loopTime = loop;
                    c.lockRootRotation = true;        // 回転はポーズに焼き込む（体のひねり・向き直りを見せる）
                    c.lockRootHeightY = true;         // 上下もポーズに焼き込む（倒れる・起き上がる・跳ぶ）
                    c.lockRootPositionXZ = false;     // 前後左右は抜き出す（捨てる）＝踏み込みはスクリプト
                    c.keepOriginalOrientation = true; // 元の向き・高さを基準に（足が地面に着いた高さのまま）
                    c.keepOriginalPositionY = true;
                }
                mi.clipAnimations = settings;
                mi.SaveAndReimport();
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(dst))
                    if (o is AnimationClip clip && !clip.name.StartsWith("__preview")) clips[name] = clip;
            }
            return clips;
        }

        /// <summary>複製した FBX の読み込み設定が済んでいるか（人型・上下と回転を焼き込み・ループの有無）。</summary>
        static bool IsConfigured(ModelImporter mi, bool loop)
        {
            if (mi.animationType != ModelImporterAnimationType.Human) return false;
            var clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0) return false;
            foreach (var c in clips)
                if (!c.lockRootHeightY || !c.lockRootRotation || c.lockRootPositionXZ || c.loopTime != loop) return false;
            return true;
        }

        static AnimatorController BuildController(GeneralSpec spec)
        {
            var clips = PrepareClips(spec);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(spec.ControllerPath);
            var sm = controller.layers[0].stateMachine;
            // 作り直す（ステートは全部コードが CrossFadeInFixedTime で直接呼ぶので、遷移は張らない）。
            foreach (var cs in sm.states) sm.RemoveState(cs.state);
            int i = 0;
            foreach (var (state, clip) in spec.StateMap)
            {
                var st = sm.AddState(state, new Vector3(300 + (i % 4) * 220, (i / 4) * 70, 0));
                clips.TryGetValue(clip, out var c);
                if (c == null) Debug.LogWarning($"[GeneralBuilder] クリップが見つかりません: {clip}");
                st.motion = c;
                st.writeDefaultValues = true;
                if (state == BossModel.AnimIdle) sm.defaultState = st;
                i++;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------------------------------------------------------- 技データ

        static BossMoveset BuildMoveset(GeneralSpec spec)
        {
            var ms = AssetDatabase.LoadAssetAtPath<BossMoveset>(spec.MovesetPath);
            if (ms == null)
            {
                ms = ScriptableObject.CreateInstance<BossMoveset>();
                AssetDatabase.CreateAsset(ms, spec.MovesetPath);
            }
            ms.Attacks = spec.Attacks();
            BossBrainSetup.ApplyTags(ms); // 技の性格（頭脳が技を選ぶ手がかり）
            EditorUtility.SetDirty(ms);
            return ms;
        }

        /// <summary>
        /// ヴァルガの技データ。当たり区間は大剣のクリップの剣先の速さの山（実測）から決めた。
        ///  0-3 : 3 段コンボ（横薙ぎ 0.44〜0.56 → 踏み込み薙ぎ 0.31〜0.46（1.9m）→ 斬り上げ 0.38〜0.53 → 叩きつけ 0.27〜0.38）。連携でつながる
        ///  4 : 大上段の叩きつけ（Attack02、0.29〜0.38、地面に衝撃波。溜め＝ディレイあり）
        ///  5 : 薙ぎ払い → 斬り上げの 2 連撃（Attack03、0.34〜0.46 / 0.62〜0.75、1.8m 踏み込む）
        ///  6 : 跳び斬り（Attack04、0.28〜0.37 の叩きつけ。5m 跳び込む＝間合いを詰める）
        ///  7 : 突進斬り（Skill01、0.54〜0.64。7m 突っ込む大技）
        ///  8 : 大地割り（Skill02、第 2 形態。0.54〜0.61 の叩きつけ）
        ///  9 : 回転斬り（Skill03、第 2 形態。0.56〜0.66、全周）
        /// 【踏み込み】技は 4〜5m 先から振り始めるので、踏み込みが 0.5〜2m だと剣が届かずに空振りし、その場に立ったまま
        ///  隙と様子見を過ごす＝「その場から動かない」ように見えた（2026-10-02）。踏み込みを 1.6〜2.8m に伸ばした
        ///  （実際の踏み込みは BossModel が「プレイヤーの 2.5m 手前まで」に縮めるので、近い時に飛び越すことはない）。
        /// </summary>
        static List<BossAttackDefinition> VargaAttacks()
        {
            const float S = VargaScale;
            return new List<BossAttackDefinition>
            {
                Def(S, "横薙ぎ", "GS_Combo1", 1.33f, 0f, 4f, 60f, 3f, 0f, 0.4f, 0.8f, 0.5f, 2.2f, new Vector2(0.3f, 0.5f),
                    new[] { Hit(0.44f, 0.56f, 12f) }, follow: new[] { 1 }),
                Def(S, "踏み込み薙ぎ", "GS_Combo2", 1.28f, 0f, 5f, 60f, 0.6f, 0f, 0.3f, 0.75f, 0.5f, 2.8f, new Vector2(0.2f, 0.42f),
                    new[] { Hit(0.31f, 0.46f, 12f) }, follow: new[] { 2 }),
                Def(S, "斬り上げ", "GS_Combo3", 1.25f, 0f, 4.5f, 60f, 0.4f, 0f, 0.35f, 0.8f, 0.8f, 1.6f, new Vector2(0.25f, 0.45f),
                    new[] { Hit(0.38f, 0.53f, 14f) }, follow: new[] { 3 }),
                Def(S, "叩きつけ", "GS_Combo4", 1.7f, 0f, 4f, 60f, 0.3f, 0f, 0.25f, 0.8f, 1.2f, 1.0f, new Vector2(0.12f, 0.26f),
                    new[] { Hit(0.27f, 0.38f, 20f, ground: true) }),
                // 紅蓮の地走り：大上段＝正面へ 4 本、跳び斬り＝着地点から 3 本、大地割り＝正面へ 7 本の長い列、回転斬り＝足元を囲む 2 重の輪。
                Geysers(Def(S, "大上段", "GS_Attack02", 2.08f, 0f, 4.5f, 50f, 2f, 3f, 0.25f, 0.7f, 1.3f, 2.0f, new Vector2(0.2f, 0.3f),
                    new[] { Hit(0.29f, 0.38f, 24f, ground: true) }, delay: 0.25f), GeyserPattern.Line, 4),
                Def(S, "薙ぎ払い連撃", "GS_Attack03", 1.83f, 0f, 5f, 70f, 2f, 2f, 0.3f, 0.85f, 0.9f, 2.8f, new Vector2(0.2f, 0.4f),
                    new[] { Hit(0.34f, 0.46f, 14f), Hit(0.62f, 0.75f, 16f) }),
                Geysers(Def(S, "跳び斬り", "GS_Attack04", 2.17f, 3f, 9f, 40f, 1.5f, 4f, 0.2f, 0.75f, 1.1f, 5f, new Vector2(0.1f, 0.32f),
                    new[] { Hit(0.28f, 0.37f, 22f, ground: true) }), GeyserPattern.Line, 3),
                Def(S, "突進斬り", "GS_Skill01", 3f, 4f, 12f, 40f, 1f, 10f, 0.5f, 0.8f, 1.5f, 7f, new Vector2(0.35f, 0.58f),
                    new[] { Hit(0.54f, 0.64f, 28f) }),
                Geysers(Def(S, "大地割り", "GS_Skill02", 3.67f, 0f, 6f, 60f, 1.2f, 12f, 0.45f, 0.75f, 1.6f, 1.8f, new Vector2(0.4f, 0.55f),
                    new[] { Hit(0.54f, 0.61f, 30f, ground: true) }, phase: 2, delay: 0.2f), GeyserPattern.Line, 7),
                // 回転斬りは地面を払う一撃として扱い（ground）、足元から輪を走らせる。
                Geysers(Def(S, "回転斬り", "GS_Skill03", 3.67f, 0f, 5f, 180f, 1.2f, 12f, 0.45f, 0.8f, 1.5f, 2.0f, new Vector2(0.4f, 0.6f),
                    new[] { Hit(0.56f, 0.66f, 26f, ground: true) }, phase: 2), GeyserPattern.Rings, 8),
            };
        }

        static BossHitWindow Hit(float from, float to, float damage, bool ground = false) => Hit("Sword", from, to, damage, ground);

        /// <summary>技に地面から噴く柱を付ける（並び方と本数）。</summary>
        public static BossAttackDefinition Geysers(BossAttackDefinition d, GeyserPattern pattern, int count)
        {
            d.Geysers = pattern;
            d.GeyserCount = count;
            return d;
        }

        /// <summary>当たり区間 1 つ（部位名・クリップ進捗の区間・ダメージ・地面を叩くか）。</summary>
        public static BossHitWindow Hit(string part, float from, float to, float damage, bool ground = false) =>
            new BossHitWindow { Part = part, Window = new Vector2(from, to), Damage = damage, GroundImpact = ground };

        /// <summary>技 1 つ。距離・踏み込みは拡大前の値（scale を掛ける）。技の後の隙は一律 +0.3 秒（難しすぎたため）。</summary>
        public static BossAttackDefinition Def(float scale, string name, string state, float clipLength, float minRange, float maxRange, float maxAngle,
                                               float weight, float cooldown, float trackUntil, float endPoint, float recovery,
                                               float lunge, Vector2 lungeWindow, BossHitWindow[] hits,
                                               int[] follow = null, int phase = 1, float delay = 0f)
        {
            return new BossAttackDefinition
            {
                Name = name,
                StateName = state,
                ClipLength = clipLength,
                MinPhase = phase,
                Range = new Vector2(minRange * scale, maxRange * scale),
                Angle = new Vector2(0f, maxAngle),
                Weight = weight,
                Cooldown = cooldown,
                TrackUntil = trackUntil,
                TrackTurnSpeed = 200f,
                EndPoint = endPoint,
                RecoverySeconds = recovery + 0.3f,
                LungeDistance = lunge * scale,
                LungeWindow = lungeWindow,
                Hits = new List<BossHitWindow>(hits),
                FollowUps = follow != null ? new List<int>(follow) : new List<int>(),
                DelayChance = delay,
                RecoveryAnimation = "",
            };
        }

        // ---------------------------------------------------------------- 見た目

        /// <summary>AncientMachine のマテリアルで塗り直す（部品の名前で鎧・マント・武器・隠す物を決める）。</summary>
        static void Dress(GameObject model, GeneralSpec spec)
        {
            // 夜の平原で「遠目に茶色い人影」に見えたので、鎧を明るい青銅に・回路を多く強く光らせ、刃はほぼ全面が光るようにした。
            // 体の UV は島が小さく、マントと同じ細かさ（22）では胴に回路がほとんど出なかったので 3 倍細かく。
            string pre = spec.MaterialPrefix;
            var armor = MakeMaterial(pre + "Armor", spec.ArmorColor, 0.6f, 0.35f, 66f, 0.55f, 2.2f, 0f);
            var cape = MakeMaterial(pre + "Cape", spec.CapeColor, 0.1f, 0.4f, 16f, 0.3f, 1.6f, 0f);
            var blade = MakeMaterial(pre + "Blade", new Color(0.35f, 0.3f, 0.3f), 0.05f, 0.15f, 32f, 0.85f, 3.2f, 0.25f);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string role = spec.RendererRole(r.name);
                if (role == "hide") { Silence(r); continue; }
                Material m = role == "cape" ? cape : role == "weapon" ? blade : armor;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// 隠す部品（元のモデルの斬撃エフェクト用のメッシュ・鞘の剣など）を、何も描けない状態にする。
        /// 【enabled を切るだけでは足りない】Frank のアニメーションは斬撃エフェクトのメッシュの表示（m_Enabled）を動かしていて、
        /// 再生中に ON へ戻された＝ネブラの武器のまわりに緑のエフェクト（FX_Slash_R・R_Shash_FX）が出たままになった（2026-10-14）。
        /// メッシュとマテリアルも外せば、アニメーションが表示を ON にしても何も描かれない。
        /// </summary>
        internal static void Silence(Renderer r)
        {
            r.enabled = false;
            r.sharedMaterials = new Material[0];
            if (r is SkinnedMeshRenderer smr) smr.sharedMesh = null;
            else if (r.TryGetComponent<MeshFilter>(out var mf)) mf.sharedMesh = null;
        }

        /// <summary>
        /// 武将の目印の光る部品（骨の子に置く＝体と一緒に動く）：
        ///  ・背中の二重の光輪（隊長の金の光輪より大きい＝群れの中でも一目で武将とわかる。外輪と内輪が逆に回る）
        ///  ・胸の前に浮かぶ核の結晶・頭の左右の角の結晶（光の色で全面発光）
        ///  ・胸の点光源（夜のフィールドで周りの地面を照らし、遠くからでも居場所がわかる）
        /// 位置は組み立て時（モデルの立ち姿勢）の骨のワールド位置から、ルートの前・上・右の向きで決める。
        /// </summary>
        static void AddGlowParts(Transform root, Transform chest, Transform head)
        {
            if (chest == null || head == null) return;
            var core = MakeMaterial(_spec.MaterialPrefix + "Core", Color.black, 0f, 0f, 22f, 0f, 0f, 1f);
            core.SetFloat("_OutlineWidth", 0f); // 光る結晶に黒い線は付けない
            var plate = MakeMaterial(_spec.MaterialPrefix + "Plate", new Color(0.5f, 0.46f, 0.4f), 0.5f, 0.4f, 18f, 0.6f, 2.4f, 0f);
            plate.SetFloat("_OutlineUseTangent", 1f);

            Vector3 fwd = root.forward, up = root.up, right = root.right;
            float s = root.lossyScale.x;

            // 背中の光輪：輪の軸（メッシュの Z）をルートの前へ向ける＝背中側から見て丸い輪。
            var haloOuter = Part("Glow_Halo", chest, Save("GeneralHalo", MachineMeshFactory.Torus("Machine_GeneralHalo", 0.5f, 0.03f)), plate,
                chest.position - fwd * 0.38f * s + up * 0.2f * s, Quaternion.LookRotation(fwd, up));
            haloOuter.AddComponent<MachineFloat>().Configure(Vector3.forward, 18f, 0.015f, 0.35f);
            var haloInner = Part("Glow_HaloInner", chest, Save("GeneralHaloInner", MachineMeshFactory.Torus("Machine_GeneralHaloInner", 0.36f, 0.014f)), core,
                chest.position - fwd * 0.36f * s + up * 0.2f * s, Quaternion.LookRotation(fwd, up));
            haloInner.AddComponent<MachineFloat>().Configure(Vector3.forward, -32f, 0.015f, 0.35f);

            // 胸の核（前に浮かんで回る）。
            var gem = Save("GeneralCore", MachineMeshFactory.Crystal("Machine_GeneralCore", 0.07f, 0.2f));
            var coreGo = Part("Glow_Core", chest, gem, core, chest.position + fwd * 0.3f * s, Quaternion.LookRotation(fwd, up));
            coreGo.AddComponent<MachineFloat>().Configure(Vector3.up, 60f, 0.01f, 0.8f);

            // 頭の左右の角（外側・後ろへ傾けた細長い結晶）。
            var horn = Save("GeneralHorn", MachineMeshFactory.Crystal("Machine_GeneralHorn", 0.035f, 0.32f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pos = head.position + right * side * 0.13f * s + up * 0.12f * s - fwd * 0.03f * s;
                Quaternion rot = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(-25f, 0f, -side * 30f);
                Part(side < 0 ? "Glow_HornL" : "Glow_HornR", head, horn, core, pos, rot);
            }

            // 胸の点光源（光の色に合わせる）。
            var lightGo = new GameObject("Glow_Light");
            lightGo.transform.SetParent(chest, false);
            // 体から少し離して弱めに（近く強いと胴が一色に飛んで、のっぺりした人形に見えた）。主に足元の地面を照らす役。
            lightGo.transform.position = chest.position + fwd * 0.9f * s;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            Color g = _spec.Glow;
            float max = Mathf.Max(g.r, Mathf.Max(g.g, g.b));
            light.color = new Color(Mathf.Max(0.25f, g.r / max), Mathf.Max(0.25f, g.g / max), Mathf.Max(0.25f, g.b / max));
            light.range = 6f;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;
        }

        static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            // 骨の拡大率を打ち消して、部品の大きさはルートの拡大率だけに従わせる。
            Vector3 ls = parent.lossyScale;
            float rootScale = _spec.Scale;
            go.transform.localScale = new Vector3(rootScale / Mathf.Max(1e-4f, ls.x), rootScale / Mathf.Max(1e-4f, ls.y), rootScale / Mathf.Max(1e-4f, ls.z));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Mesh Save(string name, Mesh mesh)
        {
            mesh.name = "Machine_" + name;
            return MachineMeshFactory.Save(mesh);
        }

        static Material MakeMaterial(string name, Color baseColor, float patina, float grime, float circuitScale, float density,
                                     float circuitGlow, float selfGlow)
        {
            string path = Mat + name + ".mat";
            var shader = Shader.Find("Tinker/AncientMachine");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_GlowColor", _spec.Glow);
            m.SetColor("_PatinaColor", new Color(0.3f, 0.46f, 0.4f));
            m.SetFloat("_PatinaAmount", patina);
            m.SetFloat("_GrimeAmount", grime);
            m.SetFloat("_BlockScale", 0f);
            m.SetFloat("_CircuitScale", circuitScale);
            m.SetFloat("_CircuitDensity", density);
            m.SetFloat("_CircuitGlow", circuitGlow);
            m.SetFloat("_SelfGlow", selfGlow);
            m.SetFloat("_OutlineWidth", 0.0025f);
            m.SetFloat("_OutlineUseTangent", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

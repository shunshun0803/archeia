using System.Collections.Generic;
using TinkerTinker.Volcano;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 6 章・炉心の祭壇 2 連戦の第 2 戦（真の最終ボス）「永遠の鋳造者、アルケウス」（人型・王剣）の仕様。
    /// 炉獣オルトロスを葬った直後、炉心の奥から空を裂いて降り立つ古王。
    ///
    /// 【見た目】Frank_Warrior_Skin.FBX（身長 1.83m）を 1.25 倍（約 2.3m の威厳ある古王）。
    ///   盾は隠し、右手の王剣（Sword_R）一本で戦う。白銀と古金の鎧＋深紅の王マント＋溶岩と蒼白の光を帯びる王剣。
    /// 【3 段階決戦】HellcatPresenter が HP 65%（炉心暴走：溶岩の炎柱解禁）→ 30%（灰と熾火の終局：白熱＋大跳躍＆最終猛攻）へ進行。
    /// 【技】Frank_RPG_Warrior の王剣先端（R_Slash_FX_Bone）の 50 分割実測値に基づく。
    /// </summary>
    public static class ArcheusGeneral
    {
        const float S = 1.72f; // 身長約 3.15m（主人公の約 2 倍の威容ある古王）
        public const string RootName = "Boss_Archeus";
        const string Pack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Warrior/FBX Animation/";
        const string MeshDir = "Assets/_Dev/Characters/Archeus/";
        const string MatDir = "Assets/_Dev/Features/Boss/Materials/";

        static readonly HashSet<string> InPlace = new()
        {
            "Idle", "8Way_Run_F", "8Way_Walk_L", "8Way_Walk_R", "Hit_Knockdown_Loop", "Getup", "Die01", "Jump_ZeroHeight", "Equip",
        };

        internal static string SourceOf(string name) =>
            Pack + (InPlace.Contains(name) ? "In_Place/" : "Root_Motion/") + "Frank_RPG_Warrior_" + name + ".FBX";

        public static GeneralSpec Spec(Vector3 spawnPoint, float facingY, BossArena arena) => new GeneralSpec
        {
            RootName = RootName,
            DisplayName = "永遠の鋳造者、アルケウス",
            Epithet = "始原炉の古王",
            IntroLine = "……あの巫女の火を継ぐ者か。永遠を終わらせると言うなら、この王剣を越えてみせよ",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_Warrior_Skin.FBX",
            SourceOf = SourceOf,
            ClipFolder = "Assets/_Dev/Animation/BossArcheus/",
            ClipPrefix = "Archeus_",
            ControllerPath = "Assets/_Dev/Animation/BossArcheus.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/ArcheusMoveset.asset",
            MaterialPrefix = "Archeus",
            SpawnPoint = spawnPoint,
            FacingY = facingY,
            Scale = S,
            ModelDrop = 0.1f,
            Glow = new Color(3.6f, 0.9f, 0.25f),               // 王剣の熾火光（第 3 段階で蒼白へ）
            GeyserColor = new Color(3.2f, 0.78f, 0.18f, 1f),   // 溶岩の炎柱
            GeyserWarningColor = new Color(1.6f, 0.35f, 0.10f, 1f),
            ArmorColor = new Color(0.11f, 0.12f, 0.15f),       // 漆黒の古鉄素体（金冠・黒鉄鎧・発光コアが映える）
            CapeColor = new Color(0.42f, 0.08f, 0.08f),        // 深紅の王マント
            StateMap = StateMap,
            ClipList = ClipList,
            Settings = Settings,
            Attacks = Attacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "Sword_R_Bone",
                TipBone = "",
                TipLocal = new Vector3(0f, 0f, 1.68f),
                PartName = "RoyalSword",
                Radius = 0.55f,
                TrailTipExtension = 0.35f,
            },
            // 盾・元の細い剣・パック内蔵 FX は隠し、Blender 製の大王剣・鉄仮面王冠・重層肩鎧・回転光背で古王を構築
            RendererRole = n => n == "Cloak" ? "cape"
                : n == "Sword_R" || n == "Shield" || n.Contains("FX") || n.Contains("Shash") || n.Contains("Slash") || n.Contains("Star") ? "hide" : "armor",
            BodyCenter = new Vector3(0f, 0.95f, 0f),
            BodyHeight = 1.85f,
            BodyRadius = 0.42f,
            HeadRadius = 0.22f,
            LockOnFraming = 2.4f,
            BlastColor = new Color(3.0f, 0.72f, 0.20f, 1f),
            AvoidCliffs = true,
            IsFinalBoss = true,
            Arena = arena,
        };

        /// <summary>調整値。2 連戦の真の最終ボス（HP 1550・体勢 250・第 2 段階 65%・第 3 段階 30% は HellcatPresenter が重畳）。</summary>
        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 1550f;
            s.MaxPoise = 250f;
            s.KnockdownSeconds = 3.0f;
            s.AttackPower = 1.2f;
            s.Phase2Threshold = HellcatPhaseTracker.MeltdownThreshold; // 65%
            s.BaseSpeed = 1.12f;
            s.Phase2Speed = 1.28f;
            s.EngageDistance = 0f;
            s.WaitForExternalSummon = true; // 第 1 戦オルトロス撃破後に HellcatPresenter が Summon()
            s.WalkSpeed = 5.4f * S;
            s.TurnSpeed = 300f;
            s.StopDistance = 2.6f * S;
            s.TurnThreshold = 181f;
            s.IdleTurnSpeed = 260f;
            s.StrafeChance = 0.42f;
            s.StrafeSeconds = new Vector2(0.6f, 1.2f);
            s.StrafeSpeed = 2.0f * S;
            s.StrafeRange = new Vector2(3.2f, 10f);
            s.StepChance = 0.38f;
            s.StepRange = 2.4f * S;
            s.StepDistance = 3.0f * S;
            s.StepSeconds = 0.42f;
            s.StepEndPoint = 0.8f;
            s.StepCooldown = 2.3f;
            s.StepAttackChance = 0.7f;
            s.StepSideRatio = 0.5f;
            s.FollowUpChance = 0.62f;
            s.Phase2FollowUpBonus = 0.20f;
            s.MaxFollowUps = 4;
            s.ObserveSeconds = new Vector2(0.22f, 0.55f);
            s.GeyserDamage = 16f;
            s.GeyserRadius = 1.7f;
            s.GeyserWarning = 0.62f;
            s.EntranceGeysers = 10;
            s.EntranceFromSky = true;
            s.EntranceAltitude = 18f;
            s.EntranceSeconds = 1.8f;
            s.RoarPeakPoint = 0.48f;
            s.FlightChance = 0f;
            s.LeapChance = 0f;            // 第 3 段階（HP 30%）で HellcatPhase3Tuning が解禁
            s.LeapPhase = 1;
            s.LandingImpactPoint = 0.55f; // 着地＝Skill02（王剣叩きつけ）
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 20f;
            s.LandingBlastRadius = 6.0f;
            s.RoarDamage = 0f;
            return s;
        }

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle"),
            (BossModel.AnimWalk, "8Way_Run_F"),
            (BossModel.AnimStrafeL, "8Way_Walk_L"),
            (BossModel.AnimStrafeR, "8Way_Walk_R"),
            (BossModel.AnimTurnL, "8Way_Walk_L"),
            (BossModel.AnimTurnR, "8Way_Walk_R"),
            (BossModel.AnimTurn180, "8Way_Walk_L"),
            (BossModel.AnimStepB, "Step_B"),
            (BossModel.AnimStepL, "Step_L"),
            (BossModel.AnimStepR, "Step_R"),
            (BossModel.AnimRoar, "Equip"),
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup"),
            (BossModel.AnimDeath, "Die01"),
            (BossModel.AnimStagger, "Hit_Knockback"),
            (BossModel.AnimHover, "Jump_ZeroHeight"),
            (BossModel.AnimFly, "Jump_ZeroHeight"),
            (BossModel.AnimAirRoar, "Equip"),
            (BossModel.AnimTakeOff, "Jump_ZeroHeight"),
            (BossModel.AnimLanding, "Skill02"),
            (BossModel.AnimLeapStart, "Jump_ZeroHeight"),
            (BossModel.AnimLeapAir, "Jump_ZeroHeight"),
            (BossModel.AnimLeapLand, "Skill02"),
            ("AR_C1_1", "Combo01_1"), ("AR_C1_2", "Combo01_2"), ("AR_C1_3", "Combo01_3"), ("AR_C1_4", "Combo01_4"),
            ("AR_C3_1", "Combo03_1"), ("AR_C3_2", "Combo03_2"), ("AR_C3_3", "Combo03_3"),
            ("AR_C5_2", "Combo05_2"), ("AR_C5_3", "Combo05_3"),
            ("AR_C6_1", "Combo06_1"), ("AR_C6_2", "Combo06_2"), ("AR_C6_3", "Combo06_3"),
            ("AR_Skill1", "Skill01"), ("AR_Skill2", "Skill02"), ("AR_Skill3", "Skill03"), ("AR_Skill5", "Skill05"),
        };

        internal static readonly (string name, bool loop)[] ClipList =
        {
            ("Idle", true), ("8Way_Run_F", true), ("8Way_Walk_L", true), ("8Way_Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false),
            ("Equip", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup", false), ("Die01", false), ("Hit_Knockback", false),
            ("Jump_ZeroHeight", true),
            ("Combo01_1", false), ("Combo01_2", false), ("Combo01_3", false), ("Combo01_4", false),
            ("Combo03_1", false), ("Combo03_2", false), ("Combo03_3", false),
            ("Combo05_2", false), ("Combo05_3", false),
            ("Combo06_1", false), ("Combo06_2", false), ("Combo06_3", false),
            ("Skill01", false), ("Skill02", false), ("Skill03", false), ("Skill05", false),
        };

        static BossHitWindow H(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("RoyalSword", from, to, damage, ground);

        /// <summary>
        /// 技データ（Frank_RPG_Warrior 王剣先端 50 分割実測値に基づく）。
        /// </summary>
        static List<BossAttackDefinition> Attacks()
        {
            var magmaLine = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "始原の炎斬・直線", "AR_Skill1", 2.17f, 2f, 11f, 45f, 1.1f, 4.5f, 0.45f, 0.86f, 0.9f, 4.2f, new Vector2(0.35f, 0.72f),
                    new[] { H(0.60f, 0.72f, 22f, ground: true) }, phase: 2, delay: 0.30f),
                GeyserPattern.Line, 8);

            var magmaRing = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "炉心の裁き・円環", "AR_Skill2", 2.67f, 0f, 9f, 65f, 1.1f, 5.0f, 0.42f, 0.86f, 1.0f, 3.0f, new Vector2(0.35f, 0.58f),
                    new[] { H(0.50f, 0.59f, 24f, ground: true) }, phase: 2, delay: 0.35f),
                GeyserPattern.Rings, 10);

            var magmaRush = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "王剣・業火閃", "AR_Skill5", 2.50f, 3f, 13f, 40f, 1.0f, 5.5f, 0.38f, 0.88f, 1.0f, 6.4f, new Vector2(0.28f, 0.82f),
                    new[] { H(0.48f, 0.62f, 16f), H(0.75f, 0.85f, 20f, ground: true) }, phase: 2),
                GeyserPattern.Line, 7);

            return new List<BossAttackDefinition>
            {
                GeneralBuilder.Def(S, "王剣の初撃", "AR_C1_1", 1.08f, 0f, 4.8f, 55f, 1.3f, 0f, 0.20f, 0.65f, 0.30f, 1.4f, new Vector2(0.14f, 0.42f),
                    new[] { H(0.24f, 0.46f, 14f) }, follow: new[] { 1 }),
                GeneralBuilder.Def(S, "王剣の返し", "AR_C1_2", 1.10f, 0f, 5.0f, 60f, 0.35f, 0f, 0.14f, 0.66f, 0.30f, 1.6f, new Vector2(0.12f, 0.40f),
                    new[] { H(0.24f, 0.42f, 15f) }, follow: new[] { 2 }),
                GeneralBuilder.Def(S, "王剣の三連", "AR_C1_3", 1.17f, 0f, 5.2f, 60f, 0.35f, 0f, 0.16f, 0.70f, 0.38f, 1.8f, new Vector2(0.18f, 0.48f),
                    new[] { H(0.32f, 0.50f, 16f) }, follow: new[] { 3 }),
                GeneralBuilder.Def(S, "古王の断罪", "AR_C1_4", 1.62f, 0f, 5.8f, 55f, 0.4f, 1.5f, 0.20f, 0.78f, 0.75f, 2.4f, new Vector2(0.16f, 0.42f),
                    new[] { H(0.27f, 0.42f, 20f, ground: true) }),
                GeneralBuilder.Def(S, "迅雷の横薙ぎ", "AR_C6_1", 1.25f, 0f, 5.0f, 60f, 1.1f, 1.5f, 0.22f, 0.65f, 0.32f, 1.8f, new Vector2(0.15f, 0.40f),
                    new[] { H(0.29f, 0.42f, 15f) }, follow: new[] { 5 }),
                GeneralBuilder.Def(S, "迅雷の連閃", "AR_C6_2", 1.10f, 0f, 5.2f, 60f, 0.35f, 0f, 0.18f, 0.66f, 0.35f, 2.0f, new Vector2(0.16f, 0.42f),
                    new[] { H(0.32f, 0.43f, 16f) }, follow: new[] { 6 }),
                GeneralBuilder.Def(S, "迅雷の締め", "AR_C6_3", 1.62f, 0f, 5.8f, 60f, 0.35f, 0f, 0.20f, 0.78f, 0.72f, 2.4f, new Vector2(0.18f, 0.44f),
                    new[] { H(0.32f, 0.44f, 19f, ground: true) }),
                GeneralBuilder.Def(S, "古王の二連閃", "AR_C5_2", 1.38f, 2f, 7.5f, 50f, 1.0f, 3.0f, 0.16f, 0.78f, 0.65f, 3.2f, new Vector2(0.12f, 0.50f),
                    new[] { H(0.19f, 0.30f, 12f), H(0.40f, 0.52f, 16f) }, follow: new[] { 8 }),
                GeneralBuilder.Def(S, "王剣・天衝", "AR_C5_3", 1.75f, 0f, 6.2f, 55f, 0.45f, 2.0f, 0.26f, 0.80f, 0.80f, 2.6f, new Vector2(0.20f, 0.46f),
                    new[] { H(0.36f, 0.46f, 21f, ground: true) }),
                GeneralBuilder.Def(S, "王剣・踏み込み斬り", "AR_Skill3", 2.75f, 3.5f, 12.5f, 40f, 0.95f, 4.5f, 0.40f, 0.86f, 0.90f, 6.0f, new Vector2(0.28f, 0.66f),
                    new[] { H(0.54f, 0.66f, 22f, ground: true) }, delay: 0.25f),
                magmaLine,
                magmaRing,
                magmaRush,
            };
        }

        // ================================================================ Blender 製 古王装備の装着

        /// <summary>
        /// Blender 5.2 で造形した古王アルケウスの専用装備（鉄仮面王冠・重層肩鎧・胸甲・回転光背・大王剣）を
        /// 各ボーンへ装着し、3 段階発光（HellcatPresenter）と連動するマテリアルを割り当てる。
        /// </summary>
        public static void DressArcheus(BossView view)
        {
            if (view == null) return;
            var root = view.transform;
            var model = root.Find("Model");
            if (model == null) return;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;

            var mArmor = MakeMat("ArcheusArmor", new Color(0.24f, 0.22f, 0.21f), 0.85f, 0.55f, null);
            var mGold = MakeMat("ArcheusGold", new Color(0.76f, 0.58f, 0.26f), 0.90f, 0.68f, null);
            var mBlade = MakeMat("ArcheusBlade", new Color(0.76f, 0.80f, 0.86f), 0.92f, 0.78f, null);
            var mGlow = MakeMat("ArcheusGlow", new Color(1.0f, 0.45f, 0.20f), 0.1f, 0.8f, new Color(3.6f, 0.9f, 0.25f));

            void Attach(string fbx, string objName, Transform bone, Vector3 localInModel, Quaternion worldRot, float extraScale = 1f, float spinSpeed = 0f)
            {
                if (bone == null) { Debug.LogWarning("[ArcheusGeneral] 装着先ボーンが見つかりません: " + objName); return; }
                var old = bone.Find(objName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(MeshDir + fbx);
                if (asset == null) { Debug.LogWarning("[ArcheusGeneral] FBX が見つかりません: " + fbx); return; }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                inst.name = objName;
                inst.transform.position = model.TransformPoint(localInModel);
                inst.transform.rotation = worldRot;
                inst.transform.localScale = Vector3.one * (S * extraScale);
                inst.transform.SetParent(bone, true);

                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        string mn = ms[i] != null ? ms[i].name : r.name;
                        if (mn.Contains("Glow")) ms[i] = mGlow;
                        else if (mn.Contains("Gold")) ms[i] = mGold;
                        else if (mn.Contains("Blade")) ms[i] = mBlade;
                        else ms[i] = mArmor;
                    }
                    r.sharedMaterials = ms;
                }
                if (Mathf.Abs(spinSpeed) > 0.01f)
                {
                    var spin = inst.AddComponent<ArcheusHaloSpin>();
                    var sso = new SerializedObject(spin);
                    sso.FindProperty("_degreesPerSecond").floatValue = spinSpeed;
                    sso.FindProperty("_axis").vector3Value = Vector3.forward;
                    sso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Quaternion bodyRot = model.rotation;
            Attach("Archeus_CrownHelm.fbx", "Equip_CrownHelm", B("head"), new Vector3(0f, 1.66f, -0.02f), bodyRot, 1.08f);
            Attach("Archeus_Breastplate.fbx", "Equip_Breastplate", B("spine_03"), new Vector3(0f, 1.36f, -0.01f), bodyRot, 1.08f);
            Attach("Archeus_PauldronL.fbx", "Equip_PauldronL", B("upperarm_l"), new Vector3(-0.26f, 1.48f, -0.05f), bodyRot, 1.15f);
            Attach("Archeus_PauldronR.fbx", "Equip_PauldronR", B("upperarm_r"), new Vector3(0.26f, 1.48f, -0.05f), bodyRot, 1.15f);

            // 背後の二重回転光背「始原の律の光輪」
            Attach("Archeus_HaloOuter.fbx", "Equip_HaloOuter", B("spine_03"), new Vector3(0f, 1.72f, -0.34f), bodyRot, 1.15f, spinSpeed: 16f);
            Attach("Archeus_HaloInner.fbx", "Equip_HaloInner", B("spine_03"), new Vector3(0f, 1.72f, -0.30f), bodyRot, 1.15f, spinSpeed: -28f);

            // 始原の王剣（Sword_R_Bone の前方向へ刃を伸ばす）
            var swordBone = B("Sword_R_Bone");
            if (swordBone != null)
            {
                Quaternion swordRot = Quaternion.LookRotation(swordBone.forward, swordBone.up);
                Attach("Archeus_RoyalSword.fbx", "Equip_RoyalSword", swordBone, model.InverseTransformPoint(swordBone.position), swordRot, 1.08f);
            }
            EditorUtility.SetDirty(view);
        }

        static Material MakeMat(string name, Color baseColor, float metallic, float smoothness, Color? emission)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」の中ボス「使徒ヴルカン」（両手斧）の仕様。
    /// 火山の遭遇組み立て（VolcanoEncounterBuilder）が GeneralBuilder.Build に渡す。
    ///
    /// 【性格】大剣（重撃）・槍（間合い）・暗殺者（霧隠れ）・刀（居合）・二刀（手数）に続く、最後の使徒「大斧の粉砕者」。
    ///  ・重い両手斧の広い薙ぎ払いと叩き割り（連撃は 3〜4 段で 1 撃が重く、踏み込みと旋風斧で詰めてくる）。
    ///  ・第 2 形態（HP 50%）では炉の熱を帯び、叩き割りや旋風のあとに**溶岩の炎柱**が地面から噴き上がる（GeyserPattern）。
    ///  ・パリィされるとよろけて体勢を大きく削られる（2〜3 回弾けばダウン＝ラストライツの好機）。
    /// 【見た目】Frank の 2Handed（身長 1.83m）を 1.15 倍、黒鉄と焦げた青銅の鎧に溶岩の赤橙の光。
    /// 【技】Frank_Unity_Axe の先端（R_Weapon_Bone から (0.02, -0.28, 1.39)）の速さを 60 分割で実測して当たり区間を決めた。
    /// </summary>
    public static class TwoHandGeneral
    {
        const float S = 1.15f;
        public const string RootName = "General_Vulcan";
        const string Pack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_2Handed/FBX_Animation/";

        static readonly HashSet<string> InPlace = new()
        {
            "Idle", "8Way_Run_F", "Walk_L", "Walk_R", "Hit_Knockdown_Loop", "Getup", "Death01", "Jump_In_Place", "Guard",
        };

        internal static string SourceOf(string name) =>
            Pack + (InPlace.Contains(name) ? "In_Place/" : "Root_Motion/") + "Frank_RPG_2Hand_" + name + ".FBX";

        public static GeneralSpec Spec(Vector3 spawnPoint) => new GeneralSpec
        {
            RootName = RootName,
            DisplayName = "使徒ヴルカン",
            Epithet = "灰炉の使徒",
            IntroLine = "……炉の火は絶やさぬ。王の火を消しに来た者よ、ここで果てよ",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_2Handed_Skin.FBX",
            SourceOf = SourceOf,
            ClipFolder = "Assets/_Dev/Animation/General2Hand/",
            ClipPrefix = "TwoHand_",
            ControllerPath = "Assets/_Dev/Animation/General2Hand.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/TwoHandGeneralMoveset.asset",
            MaterialPrefix = "TwoHandGeneral",
            SpawnPoint = spawnPoint,
            FacingY = 180f,
            Scale = S,
            ModelDrop = 0.1f,
            Glow = new Color(3.2f, 0.65f, 0.18f),             // 溶岩の赤橙
            GeyserColor = new Color(3.0f, 0.72f, 0.18f, 1f),  // 噴き上がる溶岩柱
            GeyserWarningColor = new Color(1.6f, 0.35f, 0.1f, 1f),
            ArmorColor = new Color(0.22f, 0.18f, 0.17f),      // 煤けた黒鉄と青銅
            CapeColor = new Color(0.14f, 0.08f, 0.08f),       // 焦げた深紅のマント
            StateMap = StateMap,
            ClipList = ClipList,
            Settings = Settings,
            Attacks = Attacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "R_Weapon_Bone",
                TipBone = "",
                TipLocal = new Vector3(0.02f, -0.28f, 1.39f), // 実測：Frank_Unity_Axe 先端（長さ 1.42m）
                PartName = "Axe",
                Radius = 0.45f,
                TrailTipExtension = 0.22f,
            },
            RendererRole = n => n.Contains("Axe") || n.Contains("Weapon") ? "weapon"
                : n == "Cloak" ? "cape"
                : n.Contains("FX") || n.Contains("Slash") ? "hide" : "armor",
            BodyCenter = new Vector3(0f, 0.95f, 0f),
            BodyHeight = 1.85f,
            BodyRadius = 0.42f,
            HeadRadius = 0.21f,
            LockOnFraming = 1.45f,
            BlastColor = new Color(2.8f, 0.68f, 0.18f, 1f),
            AvoidCliffs = true, // 火山の層・崖から溶岩湖へ落ちない
        };

        /// <summary>調整値。第 5 章のテンペスタ（HP 680・体勢 125）よりやや重厚な最終使徒（HP 740・体勢 135）。</summary>
        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 740f;
            s.MaxPoise = 135f;
            s.KnockdownSeconds = 2.5f;
            s.AttackPower = 1.05f;
            s.Phase2Threshold = 0.5f;
            s.BaseSpeed = 1.05f;
            s.Phase2Speed = 1.2f;
            s.EngageDistance = 0f;
            s.WalkSpeed = 4.6f * S;
            s.TurnSpeed = 280f;
            s.StopDistance = 2.8f * S;
            s.TurnThreshold = 181f;
            s.IdleTurnSpeed = 240f;
            s.StrafeChance = 0.35f;
            s.StrafeSeconds = new Vector2(0.7f, 1.3f);
            s.StrafeSpeed = 1.6f * S;
            s.StrafeRange = new Vector2(3.2f, 9.5f);
            s.StepChance = 0.3f;
            s.StepRange = 2.4f * S;
            s.StepDistance = 2.6f * S;
            s.StepSeconds = 0.45f;
            s.StepEndPoint = 0.8f;
            s.StepCooldown = 2.8f;
            s.StepAttackChance = 0.65f;
            s.StepSideRatio = 0.45f;
            s.FollowUpChance = 0.55f;
            s.Phase2FollowUpBonus = 0.2f;
            s.MaxFollowUps = 3;
            s.ObserveSeconds = new Vector2(0.35f, 0.75f);
            s.GeyserDamage = 14f;
            s.GeyserRadius = 1.6f;
            s.GeyserWarning = 0.62f;
            s.EntranceGeysers = 8;
            s.EntranceFromSky = true;
            s.EntranceAltitude = 16f;
            s.EntranceSeconds = 1.9f;
            s.RoarPeakPoint = 0.45f;
            s.FlightChance = 0f;
            s.LandingImpactPoint = 0.35f; // 着地＝Combo01_4（叩き割り、実測 0.27-0.32）
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 20f;
            s.LandingBlastRadius = 5.2f;
            s.RoarDamage = 0f;
            s.SummonOnBasesCaptured = 2;
            s.SummonRadius = 18f;
            s.SummonAtCapturedBase = true;
            return s;
        }

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle"),
            (BossModel.AnimWalk, "8Way_Run_F"),
            (BossModel.AnimStrafeL, "Walk_L"),
            (BossModel.AnimStrafeR, "Walk_R"),
            (BossModel.AnimTurnL, "Walk_L"),
            (BossModel.AnimTurnR, "Walk_R"),
            (BossModel.AnimTurn180, "Walk_L"),
            (BossModel.AnimStepB, "Step_B"),
            (BossModel.AnimStepL, "Step_L"),
            (BossModel.AnimStepR, "Step_R"),
            (BossModel.AnimRoar, "Guard"),
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup"),
            (BossModel.AnimDeath, "Death01"),
            (BossModel.AnimStagger, "Hit_Knockback"),
            (BossModel.AnimHover, "Jump_In_Place"),
            (BossModel.AnimFly, "Jump_In_Place"),
            (BossModel.AnimAirRoar, "Guard"),
            (BossModel.AnimTakeOff, "Jump_In_Place"),
            (BossModel.AnimLanding, "Combo01_4"),
            ("TH_C1_1", "Combo01_1"), ("TH_C1_2", "Combo01_2"), ("TH_C1_3", "Combo01_3"), ("TH_C1_4", "Combo01_4"),
            ("TH_C2_2", "Combo02_2"),
            ("TH_C3_1", "Combo03_1"), ("TH_C3_2", "Combo03_2"), ("TH_C3_3", "Combo03_3"),
            ("TH_C4_4", "Combo04_4"),
            ("TH_C5_1", "Combo05_1"), ("TH_C5_2", "Combo05_2"),
            ("TH_Whirl", "Skill01_WhirlWind"), ("TH_Roll", "Skill02_Rolling"),
        };

        internal static readonly (string name, bool loop)[] ClipList =
        {
            ("Idle", true), ("8Way_Run_F", true), ("Walk_L", true), ("Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false),
            ("Guard", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup", false), ("Death01", false), ("Hit_Knockback", false),
            ("Jump_In_Place", true),
            ("Combo01_1", false), ("Combo01_2", false), ("Combo01_3", false), ("Combo01_4", false),
            ("Combo02_2", false),
            ("Combo03_1", false), ("Combo03_2", false), ("Combo03_3", false),
            ("Combo04_4", false),
            ("Combo05_1", false), ("Combo05_2", false),
            ("Skill01_WhirlWind", false), ("Skill02_Rolling", false),
        };

        static BossHitWindow H(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("Axe", from, to, damage, ground);

        /// <summary>
        /// 技データ（Frank_Unity_Axe 先端速度 60 分割実測値に基づく）。
        ///  0 炉斧の横薙ぎ     Combo01_1 1.33s : [0.30-0.43 85]
        ///  1 返し割り         Combo01_2 1.58s : [0.33-0.43 127]
        ///  2 重斧の振り抜き   Combo01_3 1.67s : [0.40-0.47 115]
        ///  3 灰砕きの叩き割り Combo01_4 2.23s : [0.27-0.32 114]（地面衝撃波）
        ///  4 炉断ち           Combo03_1 1.67s : [0.28-0.38 102]
        ///  5 連斧の払い       Combo03_2 1.17s : [0.20-0.30 101]
        ///  6 連斧の締め       Combo03_3 1.82s : [0.12-0.22 95]
        ///  7 旋風斧           Skill01_WhirlWind 2.95s : [0.28-0.62 73]
        ///  8 跳躍砕き         Skill02_Rolling 3.08s : [0.28-0.52 96]（地面衝撃波）
        ///  9 溶岩裂き・直線   Combo02_2 2.70s : [0.33-0.38 120]（第 2 形態・炎柱直線）
        /// 10 溶岩裂き・円環   Combo05_2 2.12s : [0.32-0.42 87]（第 2 形態・炎柱円環）
        /// 11 業火の二連割り   Combo05_1 2.33s : [0.25-0.32][0.57-0.63 69]（第 2 形態・炎柱直線）
        /// </summary>
        static List<BossAttackDefinition> Attacks()
        {
            var magmaLine = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "溶岩裂き・直線", "TH_C2_2", 2.70f, 1.5f, 8.5f, 45f, 1.0f, 5f, 0.30f, 0.85f, 1.0f, 2.2f, new Vector2(0.25f, 0.42f),
                    new[] { H(0.32f, 0.42f, 22f, ground: true) }, phase: 2, delay: 0.35f),
                GeyserPattern.Line, 7);
            var magmaRing = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "溶岩裂き・円環", "TH_C5_2", 2.12f, 0f, 7.5f, 60f, 0.9f, 6f, 0.28f, 0.85f, 1.0f, 1.8f, new Vector2(0.22f, 0.45f),
                    new[] { H(0.30f, 0.45f, 20f, ground: true) }, phase: 2, delay: 0.3f),
                GeyserPattern.Rings, 8);
            var magmaTwin = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "業火の二連割り", "TH_C5_1", 2.33f, 2f, 10f, 50f, 0.85f, 6f, 0.25f, 0.86f, 1.0f, 3.6f, new Vector2(0.2f, 0.65f),
                    new[] { H(0.24f, 0.34f, 12f), H(0.55f, 0.66f, 18f, ground: true) }, phase: 2),
                GeyserPattern.Line, 6);

            return new List<BossAttackDefinition>
            {
                GeneralBuilder.Def(S, "炉斧の横薙ぎ", "TH_C1_1", 1.33f, 0f, 4.8f, 55f, 1.2f, 0f, 0.22f, 0.65f, 0.35f, 1.2f, new Vector2(0.15f, 0.38f),
                    new[] { H(0.29f, 0.44f, 14f) }, follow: new[] { 1 }),
                GeneralBuilder.Def(S, "返し割り", "TH_C1_2", 1.58f, 0f, 5.0f, 60f, 0.35f, 0f, 0.12f, 0.68f, 0.35f, 1.6f, new Vector2(0.10f, 0.38f),
                    new[] { H(0.32f, 0.45f, 15f) }, follow: new[] { 2 }),
                GeneralBuilder.Def(S, "重斧の振り抜き", "TH_C1_3", 1.67f, 0f, 5.2f, 60f, 0.3f, 0f, 0.12f, 0.72f, 0.45f, 1.8f, new Vector2(0.12f, 0.44f),
                    new[] { H(0.38f, 0.49f, 16f) }, follow: new[] { 3 }),
                GeneralBuilder.Def(S, "灰砕きの叩き割り", "TH_C1_4", 2.23f, 0f, 5.8f, 55f, 0.4f, 2f, 0.22f, 0.80f, 0.85f, 2.2f, new Vector2(0.15f, 0.35f),
                    new[] { H(0.26f, 0.36f, 20f, ground: true) }),
                GeneralBuilder.Def(S, "炉断ち", "TH_C3_1", 1.67f, 0f, 5.0f, 50f, 1.0f, 1.5f, 0.22f, 0.66f, 0.4f, 1.4f, new Vector2(0.15f, 0.36f),
                    new[] { H(0.27f, 0.40f, 14f) }, follow: new[] { 5 }),
                GeneralBuilder.Def(S, "連斧の払い", "TH_C3_2", 1.17f, 0f, 5.0f, 65f, 0.35f, 0f, 0.12f, 0.65f, 0.35f, 1.2f, new Vector2(0.08f, 0.28f),
                    new[] { H(0.19f, 0.32f, 14f) }, follow: new[] { 6 }),
                GeneralBuilder.Def(S, "連斧の締め", "TH_C3_3", 1.82f, 0f, 5.4f, 65f, 0.3f, 0f, 0.10f, 0.75f, 0.75f, 1.6f, new Vector2(0.06f, 0.24f),
                    new[] { H(0.11f, 0.25f, 17f) }),
                GeneralBuilder.Def(S, "旋風斧", "TH_Whirl", 2.95f, 3.0f, 11.5f, 45f, 0.95f, 5f, 0.25f, 0.84f, 0.95f, 6.2f, new Vector2(0.20f, 0.64f),
                    new[] { H(0.28f, 0.42f, 10f), H(0.44f, 0.56f, 10f), H(0.56f, 0.65f, 13f) }, delay: 0.25f),
                GeneralBuilder.Def(S, "跳躍砕き", "TH_Roll", 3.08f, 3.5f, 12.0f, 40f, 0.95f, 4.5f, 0.24f, 0.82f, 1.0f, 6.8f, new Vector2(0.18f, 0.54f),
                    new[] { H(0.28f, 0.40f, 12f), H(0.42f, 0.54f, 18f, ground: true) }),
                magmaLine,
                magmaRing,
                magmaTwin,
            };
        }
    }
}

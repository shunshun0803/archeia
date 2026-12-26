using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 3 章「霧の湿地」の武将「影刃将ネブラ」（暗殺者・逆手の長い刃）の仕様。沼の組み立て（MarshEncounterBuilder）が GeneralBuilder.Build に渡す。
    ///
    /// 【性格】大剣のヴァルガ（重い一撃）・槍のグラウコス（遠い間合い）と違い、「速く、消える」相手。
    ///  ・振りが速い（剣先の速さはヴァルガの 2 倍近い）。3 段の連撃が 2 系統、間合いを詰める跳び斬り・瞬影斬（9m 踏み込みの居合）。
    ///  ・霧隠れ（BossSettings.Vanish*）：後ろへ跳んで霧に消え（姿・食らい判定・ロックオン無し）、1.2 秒後にプレイヤーの背後へ現れて
    ///    背刺し（重み 0＝霧隠れ専用の技）。現れた瞬間に頭が赤く光る（ディレイの予告と同じ）＝振り向いて避ける・弾く。
    ///  ・第 2 形態で影の乱舞（5 連撃）が加わる。
    /// 【見た目】Frank の暗殺者（身長 1.83m、マント・逆手の刃）を 1.1 倍、煤けた黒い鎧に毒々しい緑の光（ヴァルガの深紅・グラウコスの赤紫と見分ける）。
    /// 【技】剣先（Sword_R_Bone から +Z 0.72m、実測）の速さの山から当たり区間を決めた（下の Attacks のコメント）。
    /// </summary>
    public static class AssassinGeneral
    {
        const float S = 1.1f;
        public const string RootName = "General_Nebula";
        const string Pack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Assassin/FBX Animation/";

        /// <summary>
        /// クリップの元：技・ステップ・回避・構えは Root_Motion（前後左右は読み込みで捨てる＝踏み込みは LungeDistance）、
        /// 走り・横歩き・起き上がり・宙の姿勢は In_Place（Root_Motion には無い／名前が違う）。
        /// </summary>
        static readonly HashSet<string> InPlace = new() { "8Way_Run_F", "8Way_Walk_L", "8Way_Walk_R", "Getup01", "Jump_ZeroHeight" };

        internal static string SourceOf(string name) =>
            Pack + (InPlace.Contains(name) ? "In_Place/" : "Root_Motion/") + "Frank_RPG_Assassin_" + name + ".FBX";

        public static GeneralSpec Spec(Vector3 spawnPoint) => new GeneralSpec
        {
            RootName = RootName,
            DisplayName = "使徒ネブラ",
            Epithet = "名無き霧影の使徒",
            IntroLine = "……名も記憶も霧に溶けた。ただ、その火だけは許さぬ",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_Assassin_Skin.FBX",
            SourceOf = SourceOf,
            ClipFolder = "Assets/_Dev/Animation/GeneralAssassin/",
            ClipPrefix = "Assassin_",
            ControllerPath = "Assets/_Dev/Animation/GeneralAssassin.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/AssassinGeneralMoveset.asset",
            MaterialPrefix = "AssassinGeneral",
            SpawnPoint = spawnPoint,
            FacingY = 180f,
            Scale = S,
            ModelDrop = 0.1f,
            Glow = new Color(0.8f, 2.8f, 0.5f),          // 毒々しい緑（霧の灰と赤の中で目立つ）
            ArmorColor = new Color(0.2f, 0.22f, 0.2f),   // 煤けた黒い鎧
            CapeColor = new Color(0.12f, 0.15f, 0.12f),
            StateMap = StateMap,
            ClipList = ClipList,
            Settings = Settings,
            Attacks = Attacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "Sword_R_Bone",
                TipBone = "",
                TipLocal = new Vector3(0f, 0f, 0.72f),   // 刃先（実測：骨から +Z に 0.72m、柄頭は -0.18m）
                PartName = "Blade",
                Radius = 0.3f,
                TrailTipExtension = 0.15f,
            },
            RendererRole = n => n == "Cape" ? "cape" : n == "Sword" ? "weapon"
                : n.Contains("FX") || n.Contains("Shash") || n.Contains("Treak") ? "hide" : "armor",
            BodyCenter = new Vector3(0f, 0.95f, 0f),
            BodyHeight = 1.85f,
            BodyRadius = 0.38f,
            HeadRadius = 0.2f,
            LockOnFraming = 1.4f,
            BlastColor = new Color(0.8f, 2.2f, 0.6f, 1f),
        };

        /// <summary>調整値。グラウコス（HP 580）より少し硬く速い。第 3 章は群れも重いので攻撃力は抑えめ。</summary>
        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 650f;
            s.MaxPoise = 110f;
            s.KnockdownSeconds = 2.5f;
            s.AttackPower = 0.95f;
            s.Phase2Threshold = 0.5f;
            s.BaseSpeed = 1.15f;
            s.Phase2Speed = 1.3f;
            s.EngageDistance = 0f;        // 拠点の制圧で呼ぶ
            s.WalkSpeed = 4.8f * S;
            s.TurnSpeed = 320f;
            s.StopDistance = 2.4f * S;
            s.TurnThreshold = 181f;
            s.IdleTurnSpeed = 280f;
            s.StrafeChance = 0.35f;
            s.StrafeSeconds = new Vector2(0.6f, 1.2f);
            s.StrafeSpeed = 1.8f * S;
            s.StrafeRange = new Vector2(3f, 9f);
            s.StepChance = 0.3f;          // 懐では軽く跳んで間合いを外す
            s.StepRange = 2f * S;
            s.StepDistance = 2.6f * S;
            s.StepSeconds = 0.4f;
            s.StepEndPoint = 0.8f;
            s.StepCooldown = 2.5f;
            s.StepAttackChance = 0.6f;
            s.StepSideRatio = 0.5f;
            // 霧隠れ：消える 0.3 秒＋消えている 1.2 秒 → 背後 2.6m に現れて背刺し（技 11）。8 秒に 1 回まで。
            s.VanishChance = 0.4f;
            s.VanishRange = new Vector2(2f, 14f);
            s.VanishCooldown = 8f;
            s.VanishSeconds = 1.2f;
            s.VanishOutSeconds = 0.3f;
            s.VanishBehindDistance = 2.4f * S;
            s.VanishAttack = 11;
            s.FollowUpChance = 0.55f;
            s.Phase2FollowUpBonus = 0.25f;
            s.MaxFollowUps = 2;
            s.ObserveSeconds = new Vector2(0.3f, 0.7f);
            s.EntranceFromSky = true;     // 霧の上から跳び降りて、着地は跳び斬り
            s.EntranceAltitude = 12f;
            s.EntranceSeconds = 1.6f;
            s.RoarPeakPoint = 0.4f;       // 刃を抜いて構えきる所（Equip）
            s.FlightChance = 0f;
            s.LandingImpactPoint = 0.18f; // 跳び斬り（Combo03_3）の刃が地面を払う所
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 16f;
            s.LandingBlastRadius = 4f;
            s.RoarDamage = 0f;
            s.SummonOnBasesCaptured = 2;
            s.SummonRadius = 16f;         // 降りてくる所の 16m 以内に近づいた時だけ（2026-10-21 に 56 → 16「武将の登場が早い」）
            return s;
        }

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Equip_Idle"),
            (BossModel.AnimWalk, "8Way_Run_F"),
            (BossModel.AnimStrafeL, "8Way_Walk_L"),
            (BossModel.AnimStrafeR, "8Way_Walk_R"),
            (BossModel.AnimTurnL, "8Way_Walk_L"),
            (BossModel.AnimTurnR, "8Way_Walk_R"),
            (BossModel.AnimTurn180, "8Way_Walk_L"),
            (BossModel.AnimStepB, "Step_B"),
            (BossModel.AnimStepL, "Step_L"),
            (BossModel.AnimStepR, "Step_R"),
            (BossModel.AnimVanish, "Evade_B"),            // 霧隠れ：後ろへ跳んで消える
            (BossModel.AnimRoar, "Equip"),                 // 名乗り＝刃を抜いて構える
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup01"),
            (BossModel.AnimDeath, "Die01"),
            (BossModel.AnimStagger, "Hit_Knockback"),
            (BossModel.AnimHover, "Jump_ZeroHeight"),
            (BossModel.AnimFly, "Jump_ZeroHeight"),
            (BossModel.AnimAirRoar, "Equip"),
            (BossModel.AnimTakeOff, "Jump_ZeroHeight"),
            (BossModel.AnimLanding, "Combo03_3"),          // 登場の着地＝跳び斬り
            ("AS_C1_1", "Combo01_1"), ("AS_C1_2", "Combo01_2"), ("AS_C1_3", "Combo01_3"),
            ("AS_C2_1", "Combo02_1"), ("AS_C2_2", "Combo02_2"), ("AS_C2_3", "Combo02_3"),
            ("AS_C3_3", "Combo03_3"),
            ("AS_Attack01", "Attack01"), ("AS_Attack02", "Attack02"), ("AS_Attack03", "Attack03"),
            ("AS_Skill01", "Skill01"), ("AS_Skill02", "Skill02"), ("AS_Skill04", "Skill04"),
        };

        internal static readonly (string name, bool loop)[] ClipList =
        {
            ("Equip_Idle", true), ("8Way_Run_F", true), ("8Way_Walk_L", true), ("8Way_Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false), ("Evade_B", false),
            ("Equip", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup01", false), ("Die01", false), ("Hit_Knockback", false),
            ("Jump_ZeroHeight", true),
            ("Combo01_1", false), ("Combo01_2", false), ("Combo01_3", false),
            ("Combo02_1", false), ("Combo02_2", false), ("Combo02_3", false), ("Combo03_3", false),
            ("Attack01", false), ("Attack02", false), ("Attack03", false),
            ("Skill01", false), ("Skill02", false), ("Skill04", false),
        };

        static BossHitWindow Hit(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("Blade", from, to, damage, ground);

        /// <summary>
        /// 技データ。当たり区間は剣先の速さの山（実測、[進捗 区間] 届き）を少し広げた。
        ///  0-2 : 斬り払い（Combo01_1 0.25〜0.38 届き 1.6m）→ 返し斬り（01_2 0.34〜0.43）→ 逆手突き（01_3 0.26〜0.29、低い）
        ///  3-5 : 二連（Combo02_1 0.26 / 0.42）→ 三連（02_2 0.09 / 0.22 / 0.42）→ 斬り上げ（02_3 0.23〜0.29、届き 1.7m）
        ///  6 : 跳び斬り（Combo03_3 0.15〜0.20、腰が 1.9m 上がる跳躍）＝6m 間合いを詰める
        ///  7 : 影刺し（Attack01 0.33〜0.46、溜めあり） 8 : 足払い（Attack03 0.33〜0.35、刃が地面すれすれ）
        ///  9 : 瞬影斬（Skill01 0.51〜0.54、届き 1.7m＋9m の踏み込み）＝離れた所からの居合
        ///  10 : 影縫い（Skill02 0.46〜0.48、地面へ突き下ろす＝衝撃波、溜めあり）
        ///  11 : 背刺し（Attack02 0.31〜0.41）＝霧隠れから現れた瞬間だけ（重み 0・全方向）
        ///  12 : 影の乱舞（Skill04、第 2 形態。0.31 / 0.38 / 0.43 / 0.61 / 0.70 の 5 連撃）
        /// </summary>
        static List<BossAttackDefinition> Attacks()
        {
            return new List<BossAttackDefinition>
            {
                GeneralBuilder.Def(S, "斬り払い", "AS_C1_1", 0.58f, 0f, 4.2f, 50f, 2.5f, 0f, 0.18f, 0.6f, 0.4f, 1.4f, new Vector2(0.1f, 0.3f),
                    new[] { Hit(0.22f, 0.41f, 10f) }, follow: new[] { 1 }),
                GeneralBuilder.Def(S, "返し斬り", "AS_C1_2", 0.70f, 0f, 4.5f, 60f, 0.5f, 0f, 0.25f, 0.62f, 0.4f, 1.2f, new Vector2(0.2f, 0.4f),
                    new[] { Hit(0.30f, 0.46f, 11f) }, follow: new[] { 2 }),
                GeneralBuilder.Def(S, "逆手突き", "AS_C1_3", 1.07f, 0f, 5f, 50f, 0.5f, 0f, 0.18f, 0.55f, 0.7f, 1.8f, new Vector2(0.15f, 0.3f),
                    new[] { Hit(0.22f, 0.34f, 15f) }),
                GeneralBuilder.Def(S, "二連", "AS_C2_1", 0.88f, 0f, 4.5f, 50f, 2f, 0f, 0.2f, 0.6f, 0.4f, 1.2f, new Vector2(0.15f, 0.45f),
                    new[] { Hit(0.22f, 0.31f, 8f), Hit(0.38f, 0.47f, 9f) }, follow: new[] { 4 }),
                GeneralBuilder.Def(S, "三連", "AS_C2_2", 1.0f, 0f, 4.5f, 60f, 0.5f, 0f, 0.05f, 0.6f, 0.4f, 1.5f, new Vector2(0.05f, 0.45f),
                    new[] { Hit(0.06f, 0.13f, 7f), Hit(0.18f, 0.27f, 7f), Hit(0.38f, 0.47f, 9f) }, follow: new[] { 5 }),
                GeneralBuilder.Def(S, "斬り上げ", "AS_C2_3", 0.9f, 0f, 4.5f, 50f, 0.5f, 0f, 0.18f, 0.55f, 0.8f, 1.2f, new Vector2(0.15f, 0.3f),
                    new[] { Hit(0.20f, 0.32f, 14f) }),
                GeneralBuilder.Def(S, "跳び斬り", "AS_C3_3", 1.08f, 3f, 9f, 40f, 1.5f, 3f, 0.12f, 0.55f, 0.9f, 6f, new Vector2(0f, 0.2f),
                    new[] { Hit(0.12f, 0.24f, 16f, ground: true) }),
                GeneralBuilder.Def(S, "影刺し", "AS_Attack01", 0.77f, 0f, 5f, 40f, 1.2f, 2f, 0.28f, 0.65f, 0.7f, 2f, new Vector2(0.2f, 0.45f),
                    new[] { Hit(0.30f, 0.48f, 15f) }, delay: 0.35f),
                GeneralBuilder.Def(S, "足払い", "AS_Attack03", 1.17f, 0f, 4.5f, 60f, 1f, 2f, 0.28f, 0.55f, 0.8f, 1.5f, new Vector2(0.2f, 0.35f),
                    new[] { Hit(0.30f, 0.39f, 13f) }),
                GeneralBuilder.Def(S, "瞬影斬", "AS_Skill01", 1.33f, 5f, 13f, 35f, 1.5f, 6f, 0.45f, 0.75f, 1.2f, 9f, new Vector2(0.45f, 0.56f),
                    new[] { Hit(0.48f, 0.58f, 22f) }),
                GeneralBuilder.Def(S, "影縫い", "AS_Skill02", 1.92f, 0f, 6f, 50f, 1f, 5f, 0.4f, 0.7f, 1.2f, 2f, new Vector2(0.35f, 0.48f),
                    new[] { Hit(0.43f, 0.51f, 20f, ground: true) }, delay: 0.3f),
                // 霧隠れ専用（重み 0＝ふつうには選ばれない。全方向＝現れた時の向きに関係なく出せる）。
                GeneralBuilder.Def(S, "背刺し", "AS_Attack02", 0.73f, 0f, 6f, 180f, 0f, 0f, 0.26f, 0.62f, 0.9f, 1.5f, new Vector2(0.2f, 0.4f),
                    new[] { Hit(0.28f, 0.44f, 20f) }),
                GeneralBuilder.Def(S, "影の乱舞", "AS_Skill04", 2.83f, 0f, 5.5f, 60f, 1.4f, 8f, 0.25f, 0.8f, 1.4f, 3f, new Vector2(0.28f, 0.65f),
                    new[] { Hit(0.29f, 0.34f, 7f), Hit(0.36f, 0.40f, 7f), Hit(0.41f, 0.45f, 7f), Hit(0.60f, 0.64f, 8f), Hit(0.68f, 0.72f, 12f) }, phase: 2),
            };
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 4 章「密林の寺院」の武将「静刃将シラヌイ」（刀・居合）の仕様。密林の組み立て（JungleEncounterBuilder）が GeneralBuilder.Build に渡す。
    ///
    /// 【性格】大剣のヴァルガ（重い一撃）・槍のグラウコス（遠い間合い）・暗殺者のネブラ（速く消える）と違い、「待つ・読み合う」相手。
    ///  ・居合の構え（BossSettings.Stance*）：刀を納めて腰を落とし、頭が光る（予告）。
    ///    構えに斬りかかると刀で受け流され（弾かれる金属音・ダメージ 1 割・体幹は削れない）、すぐ返しの居合（技 11）。
    ///    斬りかからずに待つと、時間切れで踏み込みの居合「瞬閃」（技 12、9m 踏み込む）＝避けるか弾く。弾けばよろけて致命の反撃の好機。
    ///  ・ふだんは 3 系統の連撃（二連 → 袈裟二連 → 大薙ぎ など、連携 0.55）・雷閃（溜めあり）・地擦り（地面を払う衝撃波）・飛燕落とし。
    ///  ・第 2 形態で百花繚乱（7m 突っ込みながら 6 連撃）と居合連斬（構えたまま 5 連撃）が加わる。
    /// 【見た目】Frank の刀（身長 1.83m）を 1.1 倍、漆の赤黒い鎧に琥珀の光（深紅・赤紫・緑の将と見分ける）。腰の鞘はそのまま、鞘に納めた刀（Sword_Dummy）と斬撃の板は隠す。
    /// 【技】刀の刃先（Weapon_Sword から -X に 0.94m、実測）の速さの山から当たり区間を決めた（下の Attacks のコメント）。
    /// </summary>
    public static class KatanaGeneral
    {
        const float S = 1.1f;
        public const string RootName = "General_Shiranui";
        const string Pack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Katana/FBX_Animation/";

        /// <summary>
        /// クリップの元：技・ステップ・抜刀・倒れ込み・のけぞりは Root_Motion（前後左右は読み込みで捨てる＝踏み込みは LungeDistance）、
        /// 構え・走り・横歩き・倒れている姿勢・起き上がり・死・宙の姿勢は In_Place（Root_Motion には無い）。
        /// </summary>
        static readonly HashSet<string> InPlace = new()
        {
            "Stance1_Idle", "Stance3_Idle", "8Way_Run_F", "8Way_Walk_L", "8Way_Walk_R", "Hit_Knockdown_Loop", "Getup01", "Die01", "Jump_ZeroHeight",
        };

        internal static string SourceOf(string name) =>
            Pack + (InPlace.Contains(name) ? "In_Place/" : "Root_Motion/") + "Frank_RPG_Katana_" + name + ".FBX";

        public static GeneralSpec Spec(Vector3 spawnPoint) => new GeneralSpec
        {
            RootName = RootName,
            DisplayName = "使徒シラヌイ",
            Epithet = "千年の研ぎ手",
            IntroLine = "……千年の刃、いま試す。来い、灯守",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_Katana_Skin.FBX",
            SourceOf = SourceOf,
            ClipFolder = "Assets/_Dev/Animation/GeneralKatana/",
            ClipPrefix = "Katana_",
            ControllerPath = "Assets/_Dev/Animation/GeneralKatana.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/KatanaGeneralMoveset.asset",
            MaterialPrefix = "KatanaGeneral",
            SpawnPoint = spawnPoint,
            FacingY = 180f,
            Scale = S,
            ModelDrop = 0.1f,
            Glow = new Color(2.9f, 1.55f, 0.3f),          // 琥珀（密林の青緑の茸・赤い機構の光と見分ける）
            ArmorColor = new Color(0.34f, 0.15f, 0.12f),  // 漆の赤黒い鎧
            CapeColor = new Color(0.14f, 0.12f, 0.11f),
            StateMap = StateMap,
            ClipList = ClipList,
            Settings = Settings,
            Attacks = Attacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "Weapon_Sword",
                TipBone = "",
                TipLocal = new Vector3(-0.94f, 0f, -0.08f), // 刃先（実測：骨から -X に 0.94m、柄頭は +0.4m）
                PartName = "Blade",
                Radius = 0.3f,
                TrailTipExtension = 0.2f,
            },
            RendererRole = n => n == "Sword_Mesh" ? "weapon" : n == "Mesh_Pants" ? "cape"
                : n == "Sword_Dummy" || n.Contains("FX") || n.Contains("Shash") || n.Contains("Slash") ? "hide" : "armor",
            BodyCenter = new Vector3(0f, 0.95f, 0f),
            BodyHeight = 1.85f,
            BodyRadius = 0.38f,
            HeadRadius = 0.2f,
            LockOnFraming = 1.4f,
            BlastColor = new Color(2.6f, 1.5f, 0.4f, 1f),
        };

        /// <summary>調整値。ネブラ（HP 650）より硬い。第 4 章は「広く難しく」＝攻撃力は 1 倍、隙は短め。</summary>
        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 760f;
            s.MaxPoise = 120f;
            s.KnockdownSeconds = 2.5f;
            s.AttackPower = 1f;
            s.Phase2Threshold = 0.5f;
            s.BaseSpeed = 1.1f;
            s.Phase2Speed = 1.25f;
            s.EngageDistance = 0f;        // 拠点の制圧で呼ぶ
            s.WalkSpeed = 4.6f * S;
            s.TurnSpeed = 300f;
            s.StopDistance = 2.6f * S;
            s.TurnThreshold = 181f;
            s.IdleTurnSpeed = 260f;
            s.StrafeChance = 0.4f;        // 間合いを測る（刀を構えたまま横へ）
            s.StrafeSeconds = new Vector2(0.8f, 1.5f);
            s.StrafeSpeed = 1.6f * S;
            s.StrafeRange = new Vector2(3f, 10f);
            s.StepChance = 0.25f;
            s.StepRange = 2f * S;
            s.StepDistance = 2.4f * S;
            s.StepSeconds = 0.4f;
            s.StepEndPoint = 0.8f;
            s.StepCooldown = 3f;
            s.StepAttackChance = 0.5f;
            s.StepSideRatio = 0.5f;
            // 居合の構え：構えに斬りかかると返しの居合（技 11）、待てば 2.4 秒で踏み込みの居合（技 12）。7 秒に 1 回まで。
            s.StanceChance = 0.35f;
            s.StanceRange = new Vector2(2.5f, 10f);
            s.StanceSeconds = 2.4f;
            s.StanceCooldown = 7f;
            s.StanceCounterAttack = 11;
            s.StanceReleaseAttack = 12;
            s.StanceDamageScale = 0.1f;
            s.FollowUpChance = 0.55f;
            s.Phase2FollowUpBonus = 0.2f;
            s.MaxFollowUps = 2;
            s.ObserveSeconds = new Vector2(0.35f, 0.8f);
            s.EntranceFromSky = true;     // 寺院の上から跳び降りて、着地は地擦り
            s.EntranceAltitude = 14f;
            s.EntranceSeconds = 1.8f;
            s.RoarPeakPoint = 0.42f;      // 刀を抜ききる所（Stance1_Equip）
            s.FlightChance = 0f;
            s.LandingImpactPoint = 0.55f; // 地擦り（S1_Skill01）の刃が地面を払う所
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 16f;
            s.LandingBlastRadius = 4.5f;
            s.RoarDamage = 0f;
            s.SummonOnBasesCaptured = 2;
            s.SummonRadius = 16f;         // 降りてくる所の 16m 以内に近づいた時だけ（2026-10-21 に 70 → 16「武将の登場が早い」）
            return s;
        }

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Stance1_Idle"),
            (BossModel.AnimWalk, "8Way_Run_F"),
            (BossModel.AnimStrafeL, "8Way_Walk_L"),
            (BossModel.AnimStrafeR, "8Way_Walk_R"),
            (BossModel.AnimTurnL, "8Way_Walk_L"),
            (BossModel.AnimTurnR, "8Way_Walk_R"),
            (BossModel.AnimTurn180, "8Way_Walk_L"),
            (BossModel.AnimStepB, "Step_B"),
            (BossModel.AnimStepL, "Step_L"),
            (BossModel.AnimStepR, "Step_R"),
            (BossModel.AnimStance, "Stance3_Idle"),       // 居合の構え
            (BossModel.AnimRoar, "Stance1_Equip"),         // 名乗り＝抜刀
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup01"),
            (BossModel.AnimDeath, "Die01"),
            (BossModel.AnimStagger, "Hit_Knockback"),
            (BossModel.AnimHover, "Jump_ZeroHeight"),
            (BossModel.AnimFly, "Jump_ZeroHeight"),
            (BossModel.AnimAirRoar, "Stance1_Equip"),
            (BossModel.AnimTakeOff, "Jump_ZeroHeight"),
            (BossModel.AnimLanding, "S1_Skill01"),         // 登場の着地＝地擦り
            ("KT_C1_1", "S1_Combo01_01"), ("KT_C1_2", "S1_Combo01_02"), ("KT_C1_3", "S1_Combo01_03"),
            ("KT_C2_1", "S1_Combo02_01"), ("KT_C2_2", "S1_Combo02_02"), ("KT_C2_3", "S1_Combo02_03"),
            ("KT_C3_2", "S1_Combo03_02"), ("KT_C3_3", "S1_Combo03_03"),
            ("KT_Skill1", "S1_Skill01"), ("KT_Skill2", "S1_Skill02"), ("KT_Rush", "S2_Skill01"),
            ("KT_Counter", "S3_Attack02"), ("KT_Flash", "S3_Combo01_02"), ("KT_Flurry", "S3_Skill02"),
        };

        internal static readonly (string name, bool loop)[] ClipList =
        {
            ("Stance1_Idle", true), ("Stance3_Idle", true), ("8Way_Run_F", true), ("8Way_Walk_L", true), ("8Way_Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false),
            ("Stance1_Equip", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup01", false), ("Die01", false), ("Hit_Knockback", false),
            ("Jump_ZeroHeight", true),
            ("S1_Combo01_01", false), ("S1_Combo01_02", false), ("S1_Combo01_03", false),
            ("S1_Combo02_01", false), ("S1_Combo02_02", false), ("S1_Combo02_03", false),
            ("S1_Combo03_02", false), ("S1_Combo03_03", false),
            ("S1_Skill01", false), ("S1_Skill02", false), ("S2_Skill01", false),
            ("S3_Attack02", false), ("S3_Combo01_02", false), ("S3_Skill02", false),
        };

        static BossHitWindow Hit(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("Blade", from, to, damage, ground);

        /// <summary>
        /// 技データ。当たり区間は刃先の速さの山（実測、[進捗 区間] 届き）を少し広げた。
        ///  0-2 : 一閃（S1_Combo01_01 0.32〜0.40 届き 1.6m）→ 返し（01_02 0.15〜0.22）→ 踏み込み斬り（01_03 0.13〜0.22 届き 2.3m）
        ///  3-5 : 二段斬り（S1_Combo02_01 0.22 / 0.40）→ 袈裟二連（02_02 0.22 / 0.40）→ 大薙ぎ（02_03 0.23〜0.32 届き 2.6m）
        ///  6 : 三連閃（S1_Combo03_02 0.13 / 0.27 / 0.38）  7 : 雷閃（S1_Combo03_03 0.20〜0.23、最速 121m/s、溜めあり）
        ///  8 : 地擦り（S1_Skill01 0.53〜0.58、刃が地面を払う＝衝撃波）  9 : 飛燕落とし（S1_Skill02 跳んで 0.37 → 0.57 で地面へ）
        ///  10 : 百花繚乱（S2_Skill01、第 2 形態。7m 突っ込みながら 0.17〜0.72 の 6 連撃）
        ///  11 : 返しの居合（S3_Attack02 0.00〜0.03、最速 181m/s）＝構えに斬りかかった時だけ（重み 0・全方向）
        ///  12 : 瞬閃（S3_Combo01_02 0.15〜0.18、最速 168m/s＋9m 踏み込み）＝構えの時間切れ・離れた相手への居合
        ///  13 : 居合連斬（S3_Skill02、第 2 形態。0.38〜0.58 の 4 連撃 → 0.78 の納刀の一閃）
        /// </summary>
        static List<BossAttackDefinition> Attacks()
        {
            return new List<BossAttackDefinition>
            {
                GeneralBuilder.Def(S, "一閃", "KT_C1_1", 1.0f, 0f, 4.4f, 50f, 2.5f, 0f, 0.26f, 0.6f, 0.4f, 1.2f, new Vector2(0.15f, 0.35f),
                    new[] { Hit(0.28f, 0.43f, 11f) }, follow: new[] { 1 }),
                GeneralBuilder.Def(S, "返し", "KT_C1_2", 1.13f, 0f, 4.4f, 60f, 0.5f, 0f, 0.1f, 0.5f, 0.4f, 1f, new Vector2(0.05f, 0.2f),
                    new[] { Hit(0.12f, 0.26f, 11f) }, follow: new[] { 2 }),
                GeneralBuilder.Def(S, "踏み込み斬り", "KT_C1_3", 1.05f, 0f, 5f, 50f, 0.5f, 0f, 0.1f, 0.5f, 0.7f, 2.4f, new Vector2(0.05f, 0.22f),
                    new[] { Hit(0.10f, 0.26f, 15f) }),
                GeneralBuilder.Def(S, "二段斬り", "KT_C2_1", 1.42f, 0f, 4.4f, 50f, 2f, 0f, 0.18f, 0.55f, 0.4f, 1.2f, new Vector2(0.15f, 0.42f),
                    new[] { Hit(0.19f, 0.31f, 9f), Hit(0.37f, 0.48f, 9f) }, follow: new[] { 4 }),
                GeneralBuilder.Def(S, "袈裟二連", "KT_C2_2", 1.33f, 0f, 4.6f, 60f, 0.5f, 0f, 0.18f, 0.55f, 0.4f, 1.6f, new Vector2(0.15f, 0.42f),
                    new[] { Hit(0.19f, 0.30f, 9f), Hit(0.37f, 0.48f, 10f) }, follow: new[] { 5 }),
                GeneralBuilder.Def(S, "大薙ぎ", "KT_C2_3", 1.37f, 0f, 5.2f, 70f, 0.5f, 0f, 0.2f, 0.55f, 0.8f, 1.2f, new Vector2(0.15f, 0.3f),
                    new[] { Hit(0.20f, 0.35f, 16f) }),
                GeneralBuilder.Def(S, "三連閃", "KT_C3_2", 1.83f, 0f, 4.4f, 60f, 1.2f, 2f, 0.1f, 0.55f, 0.6f, 1.5f, new Vector2(0.08f, 0.42f),
                    new[] { Hit(0.11f, 0.21f, 7f), Hit(0.25f, 0.35f, 7f), Hit(0.36f, 0.46f, 9f) }, follow: new[] { 7 }),
                GeneralBuilder.Def(S, "雷閃", "KT_C3_3", 1.47f, 0f, 4.6f, 50f, 1f, 3f, 0.17f, 0.5f, 0.9f, 2f, new Vector2(0.12f, 0.25f),
                    new[] { Hit(0.17f, 0.27f, 18f) }, delay: 0.4f),
                GeneralBuilder.Def(S, "地擦り", "KT_Skill1", 2.4f, 0f, 5.5f, 50f, 1f, 5f, 0.45f, 0.72f, 1f, 2f, new Vector2(0.4f, 0.56f),
                    new[] { Hit(0.50f, 0.61f, 18f, ground: true) }, delay: 0.3f),
                GeneralBuilder.Def(S, "飛燕落とし", "KT_Skill2", 2.58f, 3f, 9f, 40f, 1f, 5f, 0.3f, 0.72f, 1f, 4f, new Vector2(0.25f, 0.55f),
                    new[] { Hit(0.34f, 0.42f, 10f), Hit(0.54f, 0.62f, 16f, ground: true) }),
                GeneralBuilder.Def(S, "百花繚乱", "KT_Rush", 3.77f, 3f, 12f, 40f, 1.4f, 9f, 0.12f, 0.8f, 1.5f, 7f, new Vector2(0.15f, 0.72f),
                    new[] { Hit(0.15f, 0.21f, 6f), Hit(0.22f, 0.29f, 6f), Hit(0.33f, 0.39f, 7f), Hit(0.44f, 0.50f, 7f), Hit(0.56f, 0.62f, 8f), Hit(0.68f, 0.75f, 12f) }, phase: 2),
                // 構え専用（重み 0＝ふつうには選ばれない）。返しの居合は全方向＝構えた向きに関係なく出せる。
                GeneralBuilder.Def(S, "返しの居合", "KT_Counter", 0.92f, 0f, 6f, 180f, 0f, 0f, 0f, 0.55f, 0.7f, 1.2f, new Vector2(0f, 0.08f),
                    new[] { Hit(0f, 0.08f, 16f) }),
                GeneralBuilder.Def(S, "瞬閃", "KT_Flash", 1.1f, 4f, 13f, 35f, 0.6f, 6f, 0.12f, 0.55f, 1.1f, 9f, new Vector2(0.1f, 0.2f),
                    new[] { Hit(0.12f, 0.23f, 22f) }),
                GeneralBuilder.Def(S, "居合連斬", "KT_Flurry", 3.45f, 0f, 5f, 60f, 1.2f, 9f, 0.3f, 0.86f, 1.3f, 2f, new Vector2(0.35f, 0.6f),
                    new[] { Hit(0.36f, 0.45f, 6f), Hit(0.45f, 0.53f, 6f), Hit(0.53f, 0.57f, 6f), Hit(0.57f, 0.61f, 7f), Hit(0.77f, 0.83f, 12f) }, phase: 2),
            };
        }
    }
}

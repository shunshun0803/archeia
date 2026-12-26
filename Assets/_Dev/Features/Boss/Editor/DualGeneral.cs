using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 5 章「嵐の海上要塞」の機騎士「嵐刃将テンペスタ」（二刀流）の仕様。要塞の組み立て（FortressEncounterBuilder）が GeneralBuilder.Build に渡す。
    ///
    /// 【性格】大剣（重い一撃）・槍（遠い間合い）・暗殺者（霧隠れ）・刀（居合の構え）と違い、「手数で押してくる速い相手」。
    ///  ・ふだんは 5〜6 発の連斬（二刀の連斬 → 交差の返し → 三連・払い → 五連・締め → 六連・斬り上げ。連携 0.6、最大 4 回つながる）。
    ///  ・交差斬り（両手を同時に交差させる）・旋刃（回りながら 6.6m 詰める）・跳び斬り（4m 跳んで叩き下ろす）・十字の大交差（溜めあり）。
    ///  ・第 2 形態（HP 50%）は雷をまとい、斬撃のあとに**地面を雷の道が走る**（GeyserPattern：雷刃・走り＝正面へ一直線、雷刃・落とし＝足元を囲む輪、雷迅の連撃）。
    ///    紫白の柱が順に噴き上がる（予告の円→噴く、回避の無敵で抜けられる。ネブラ・グラウコスと同じ仕組みで色だけ違う）。
    ///  ・パリィされると技が止まってよろけ、体勢を大きく削られる（2 回弾けばダウン＝ラストライツの好機）。
    /// 【見た目】Frank の Dual（身長 1.8m）を 1.1 倍、青灰の鎧に嵐の紫白の光（深紅・赤紫・緑・琥珀の将と見分ける）。斬撃のエフェクトの板は隠す。
    /// 【二刀の当たり】右の刀＝部位 Blade（Sword_R_Bone → R_Slash_FX_Bone）、左の刀＝部位 BladeL（Sword_L_Bone → L_Slash_FX_Bone）。
    ///  GeneralSpec.Weapon2 が左の刀の当たり判定と軌跡を足す（片手の武将は Weapon だけ）。
    /// 【技】両手の刃先（FX の骨）の速さを 60 分割で実測して当たり区間を決めた（下の Attacks のコメント。[進捗区間 最高速度 m/s]）。
    /// </summary>
    public static class DualGeneral
    {
        const float S = 1.1f;
        public const string RootName = "General_Tempesta";
        const string Pack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Dual/FBX Animation/";

        /// <summary>クリップの元：技・ステップ・倒れ込み・のけぞりは Root_Motion、構え・走り・歩き・倒れている姿勢・起き上がり・死・宙の姿勢は In_Place。</summary>
        static readonly HashSet<string> InPlace = new()
        {
            "Idle", "8Way_Run_F", "4Way_Walk_L", "4Way_Walk_R", "Hit_Knockdown_Loop", "Getup", "Die", "Jump_ZeroHeight", "Equip",
        };

        internal static string SourceOf(string name) =>
            Pack + (InPlace.Contains(name) ? "In_Place/" : "Root_Motion/") + "Frank_RPG_Dual_" + name + ".FBX";

        public static GeneralSpec Spec(Vector3 spawnPoint) => new GeneralSpec
        {
            RootName = RootName,
            DisplayName = "使徒テンペスタ",
            Epithet = "嵐壁の使徒",
            IntroLine = "……戦はまだ終わらぬ。嵐に呑まれろ、灯守",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_Dual_Skin.FBX",
            SourceOf = SourceOf,
            ClipFolder = "Assets/_Dev/Animation/GeneralDual/",
            ClipPrefix = "Dual_",
            ControllerPath = "Assets/_Dev/Animation/GeneralDual.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/DualGeneralMoveset.asset",
            MaterialPrefix = "DualGeneral",
            SpawnPoint = spawnPoint,
            FacingY = 180f,
            Scale = S,
            ModelDrop = 0.1f,
            Glow = new Color(1.9f, 1.5f, 3.4f),            // 嵐の紫白（深紅・赤紫・緑・琥珀と見分ける。雷槍兵の光と同系）
            GeyserColor = new Color(1.8f, 1.5f, 3.6f, 1f), // 雷の道（噴く柱）
            GeyserWarningColor = new Color(0.8f, 0.6f, 1.6f, 1f),
            ArmorColor = new Color(0.2f, 0.24f, 0.34f),    // 濡れた青灰の鎧
            CapeColor = new Color(0.13f, 0.12f, 0.2f),
            StateMap = StateMap,
            ClipList = ClipList,
            Settings = Settings,
            Attacks = Attacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "Sword_R_Bone",
                TipBone = "R_Slash_FX_Bone", // 刃先側の骨（根元から約 1.1m）
                TipLocal = Vector3.zero,
                PartName = "Blade",
                Radius = 0.3f,
                TrailTipExtension = 0.2f,
            },
            Weapon2 = new GeneralSpec.WeaponSetup
            {
                RootBone = "Sword_L_Bone",
                TipBone = "L_Slash_FX_Bone",
                TipLocal = Vector3.zero,
                PartName = "BladeL",
                Radius = 0.3f,
                TrailTipExtension = 0.2f,
            },
            RendererRole = n => n == "Sword_R" || n == "Sword_L" ? "weapon" : n == "Cloak" ? "cape"
                : n.Contains("FX") || n.Contains("Shash") || n.Contains("Slash") ? "hide" : "armor",
            BodyCenter = new Vector3(0f, 0.95f, 0f),
            BodyHeight = 1.85f,
            BodyRadius = 0.38f,
            HeadRadius = 0.2f,
            LockOnFraming = 1.4f,
            BlastColor = new Color(1.8f, 1.5f, 3.6f, 1f),
            AvoidCliffs = true,                            // 群島の要塞：島の縁（崖・海）へ進まない
        };

        /// <summary>調整値。手数が多く速い＝一撃は軽め。HP 820・体勢 125（刀の 760/120 よりやや硬い）。</summary>
        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 680f;               // 820 は固すぎた（2026-11-27 の試遊）
            s.MaxPoise = 125f;
            s.KnockdownSeconds = 2.5f;
            s.AttackPower = 1f;
            s.Phase2Threshold = 0.5f;
            s.BaseSpeed = 1.15f;
            s.Phase2Speed = 1.3f;
            s.EngageDistance = 0f;        // 拠点の制圧で呼ぶ
            s.WalkSpeed = 5.4f * S;       // 速い（走りのクリップ）
            s.TurnSpeed = 340f;
            s.StopDistance = 2.4f * S;
            s.TurnThreshold = 181f;
            s.IdleTurnSpeed = 280f;
            s.StrafeChance = 0.45f;
            s.StrafeSeconds = new Vector2(0.7f, 1.3f);
            s.StrafeSpeed = 1.8f * S;
            s.StrafeRange = new Vector2(3f, 10f);
            s.StepChance = 0.35f;
            s.StepRange = 2.2f * S;
            s.StepDistance = 2.6f * S;
            s.StepSeconds = 0.4f;
            s.StepEndPoint = 0.8f;
            s.StepCooldown = 2.5f;
            s.StepAttackChance = 0.6f;
            s.StepSideRatio = 0.5f;
            s.FollowUpChance = 0.6f;      // 連斬がつながりやすい（手数で押す）
            s.Phase2FollowUpBonus = 0.2f;
            s.MaxFollowUps = 4;           // 5〜6 発の連斬（最大 5 つの技がつながる）
            s.ObserveSeconds = new Vector2(0.3f, 0.7f);
            s.GeyserDamage = 12f;         // 雷の道（第 2 形態）
            s.GeyserRadius = 1.5f;
            s.GeyserWarning = 0.6f;
            s.EntranceGeysers = 8;        // 着地で足元を雷の輪が囲む
            s.EntranceFromSky = true;     // 中庭の上から跳び降りる
            s.EntranceAltitude = 16f;
            s.EntranceSeconds = 1.8f;
            s.RoarPeakPoint = 0.5f;       // 二刀を抜ききる所（Equip）
            s.FlightChance = 0f;
            s.LandingImpactPoint = 0.33f; // 着地＝跳び斬り（Combo04_3）の叩きつけ（実測 0.30〜0.37）
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 18f;
            s.LandingBlastRadius = 5f;
            s.RoarDamage = 0f;
            s.SummonOnBasesCaptured = 2;
            s.SummonRadius = 16f;
            s.SummonAtCapturedBase = true; // 2 つ目に制圧した拠点の近くへ降りる（中庭で待ち続けて現れなかった）
            return s;
        }

        static readonly (string state, string clip)[] StateMap =
        {
            (BossModel.AnimIdle, "Idle"),
            (BossModel.AnimWalk, "8Way_Run_F"),
            (BossModel.AnimStrafeL, "4Way_Walk_L"),
            (BossModel.AnimStrafeR, "4Way_Walk_R"),
            (BossModel.AnimTurnL, "4Way_Walk_L"),
            (BossModel.AnimTurnR, "4Way_Walk_R"),
            (BossModel.AnimTurn180, "4Way_Walk_L"),
            (BossModel.AnimStepB, "Step_B"),
            (BossModel.AnimStepL, "Step_L"),
            (BossModel.AnimStepR, "Step_R"),
            (BossModel.AnimRoar, "Equip"),                 // 名乗り＝二刀を抜く
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup"),
            (BossModel.AnimDeath, "Die"),
            (BossModel.AnimStagger, "Hit_Knockback"),      // パリィされてよろける
            (BossModel.AnimHover, "Jump_ZeroHeight"),
            (BossModel.AnimFly, "Jump_ZeroHeight"),
            (BossModel.AnimAirRoar, "Equip"),
            (BossModel.AnimTakeOff, "Jump_ZeroHeight"),
            (BossModel.AnimLanding, "Combo04_3"),          // 登場の着地＝跳び斬りの叩きつけ
            ("DL_C1_1", "Combo01_1"), ("DL_C1_2", "Combo01_2"), ("DL_C1_3", "Combo01_3"), ("DL_C1_4", "Combo01_4"),
            ("DL_C2_1", "Combo02_1"), ("DL_C2_2", "Combo02_2"),
            ("DL_Leap", "Combo04_3"), ("DL_Cross", "Combo07_4"), ("DL_Drop", "Combo05_4"),
            ("DL_Whirl", "Skill01_WhirlWind"), ("DL_Roll", "Skill02_Rolling"), ("DL_Power", "Skill03_PowerAttack"), ("DL_Infinity", "Skill04_InfinitySlash"),
        };

        internal static readonly (string name, bool loop)[] ClipList =
        {
            ("Idle", true), ("8Way_Run_F", true), ("4Way_Walk_L", true), ("4Way_Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false),
            ("Equip", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup", false), ("Die", false), ("Hit_Knockback", false),
            ("Jump_ZeroHeight", true),
            ("Combo01_1", false), ("Combo01_2", false), ("Combo01_3", false), ("Combo01_4", false),
            ("Combo02_1", false), ("Combo02_2", false), ("Combo04_3", false), ("Combo07_4", false), ("Combo05_4", false),
            ("Skill01_WhirlWind", false), ("Skill02_Rolling", false), ("Skill03_PowerAttack", false), ("Skill04_InfinitySlash", false),
        };

        static BossHitWindow R(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("Blade", from, to, damage, ground);
        static BossHitWindow L(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("BladeL", from, to, damage, ground);

        /// <summary>
        /// 技データ。当たり区間は両手の刃先（FX の骨）の速さの山（実測、[進捗区間 最高速度 m/s]）を少し広げた。R＝右の刀・L＝左の刀。
        ///  0 二刀の連斬   Combo01_1 1.27s : R [0.27-0.43 57]  L [0.28-0.37 94]（前へ 0.7m）
        ///  1 交差の返し   Combo01_2 1.00s : R [0.18-0.33 75]  L [0.23-0.38 54]（前へ 1.5m）
        ///  2 三連・払い   Combo01_3 1.07s : R [0.18-0.27 71]  L [0.13-0.27 76]（前へ 1.5m）
        ///  3 五連・締め   Combo01_4 1.05s : R [0.17-0.25 100] L [0.03-0.25 44]（前へ 2.1m）
        ///  4 六連・斬り上げ Combo02_2 0.97s : R [0.13-0.18 80] L [0.13-0.18 83][0.25-0.40 50]
        ///  5 交差斬り     Combo02_1 1.00s : R [0.28-0.38 92]  L [0.32-0.38 71]＝両手が同時に交差する
        ///  6 旋刃（回りながら詰める）Skill01_WhirlWind 2.00s : R/L [0.28-0.67 69]（前へ 6.6m）
        ///  7 跳び斬り     Combo04_3 1.17s : R [0.30-0.37 148] L [0.30-0.37 160]（前へ 4.0m・下へ 2.6m）＝叩き下ろし
        ///  8 十字の大交差 Combo07_4 1.78s : R [0.37-0.53 83]  L [0.32-0.53 92]（前へ 4.4m）
        ///  9 雷刃・走り   Skill03_PowerAttack 1.93s : R [0.43-0.57 52] L [0.43-0.52 52]（第 2 形態）→ 雷の道が正面へ走る
        ///  10 雷刃・落とし Combo05_4 2.03s : R/L [0.22-0.25 57][0.38-0.42 100]（第 2 形態）→ 足元を雷の輪が囲む
        ///  11 雷迅の連撃  Skill02_Rolling 2.47s : R [0.27-0.58 55] L [0.30-0.58 64]（前へ 7.5m、第 2 形態）→ 雷の道
        ///  12 無限の刃    Skill04_InfinitySlash 2.47s : R [0.32-0.67 51] L [0.32-0.65 60]（第 2 形態。6 連）
        /// </summary>
        static List<BossAttackDefinition> Attacks()
        {
            var thunderPath = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "雷刃・走り", "DL_Power", 1.93f, 0f, 7.5f, 50f, 1.0f, 4f, 0.3f, 0.85f, 0.9f, 1.7f, new Vector2(0.3f, 0.55f),
                    new[] { R(0.43f, 0.57f, 10f, ground: true), L(0.43f, 0.52f, 10f, ground: true) }, phase: 2, delay: 0.3f),
                GeyserPattern.Line, 7);
            var thunderDrop = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "雷刃・落とし", "DL_Drop", 2.03f, 2f, 9f, 60f, 0.8f, 7f, 0.3f, 0.85f, 1.0f, 1.5f, new Vector2(0.3f, 0.45f),
                    new[] { R(0.22f, 0.27f, 6f), R(0.38f, 0.46f, 14f, ground: true), L(0.38f, 0.46f, 14f, ground: true) }, phase: 2, delay: 0.4f),
                GeyserPattern.Rings, 8);
            var thunderRush = GeneralBuilder.Geysers(
                GeneralBuilder.Def(S, "雷迅の連撃", "DL_Roll", 2.47f, 4f, 12f, 40f, 0.9f, 6f, 0.25f, 0.85f, 1.1f, 7.5f, new Vector2(0.2f, 0.6f),
                    new[] { R(0.27f, 0.40f, 6f), L(0.30f, 0.44f, 6f), R(0.44f, 0.58f, 8f, ground: true), L(0.44f, 0.58f, 8f, ground: true) }, phase: 2),
                GeyserPattern.Line, 6);
            return new List<BossAttackDefinition>
            {
                GeneralBuilder.Def(S, "二刀の連斬", "DL_C1_1", 1.27f, 0f, 4.6f, 50f, 1.2f, 0f, 0.2f, 0.62f, 0.3f, 1.2f, new Vector2(0.15f, 0.35f),
                    new[] { R(0.27f, 0.43f, 7f), L(0.28f, 0.37f, 7f) }, follow: new[] { 1 }),
                GeneralBuilder.Def(S, "交差の返し", "DL_C1_2", 1.0f, 0f, 4.6f, 60f, 0.3f, 0f, 0.1f, 0.62f, 0.25f, 1.5f, new Vector2(0.08f, 0.35f),
                    new[] { R(0.18f, 0.33f, 8f), L(0.23f, 0.38f, 7f) }, follow: new[] { 2 }),
                GeneralBuilder.Def(S, "三連・払い", "DL_C1_3", 1.07f, 0f, 4.8f, 60f, 0.3f, 0f, 0.1f, 0.62f, 0.25f, 1.5f, new Vector2(0.08f, 0.3f),
                    new[] { R(0.18f, 0.27f, 8f), L(0.13f, 0.27f, 8f) }, follow: new[] { 3 }),
                GeneralBuilder.Def(S, "五連・締め", "DL_C1_4", 1.05f, 0f, 5.2f, 60f, 0.3f, 0f, 0.1f, 0.7f, 0.5f, 2.1f, new Vector2(0.08f, 0.28f),
                    new[] { R(0.17f, 0.25f, 11f), L(0.05f, 0.25f, 5f) }, follow: new[] { 4 }),
                GeneralBuilder.Def(S, "六連・斬り上げ", "DL_C2_2", 0.97f, 0f, 4.4f, 70f, 0.2f, 0f, 0.05f, 0.7f, 0.7f, 0f, new Vector2(0f, 0.2f),
                    new[] { R(0.12f, 0.19f, 7f), L(0.12f, 0.19f, 7f), L(0.25f, 0.40f, 8f) }),
                GeneralBuilder.Def(S, "交差斬り", "DL_C2_1", 1.0f, 0f, 4.6f, 45f, 1.0f, 2f, 0.2f, 0.65f, 0.5f, 0.8f, new Vector2(0.1f, 0.35f),
                    new[] { R(0.28f, 0.40f, 9f), L(0.30f, 0.40f, 9f) }),
                GeneralBuilder.Def(S, "旋刃", "DL_Whirl", 2.0f, 3.5f, 11f, 40f, 1.0f, 4f, 0.25f, 0.82f, 0.8f, 6.6f, new Vector2(0.2f, 0.65f),
                    new[] { R(0.30f, 0.45f, 6f), L(0.42f, 0.55f, 6f), R(0.55f, 0.68f, 9f) }, delay: 0.2f),
                GeneralBuilder.Def(S, "跳び斬り", "DL_Leap", 1.17f, 3.5f, 10f, 40f, 1.0f, 3f, 0.22f, 0.78f, 0.9f, 4f, new Vector2(0.08f, 0.32f),
                    new[] { R(0.28f, 0.41f, 12f, ground: true), L(0.28f, 0.41f, 12f, ground: true) }),
                GeneralBuilder.Def(S, "十字の大交差", "DL_Cross", 1.78f, 2f, 8f, 40f, 0.8f, 5f, 0.3f, 0.86f, 1.0f, 4.4f, new Vector2(0.2f, 0.5f),
                    new[] { R(0.35f, 0.55f, 12f), L(0.32f, 0.55f, 12f) }, delay: 0.35f),
                thunderPath,
                thunderDrop,
                thunderRush,
                GeneralBuilder.Def(S, "無限の刃", "DL_Infinity", 2.47f, 0f, 5f, 60f, 0.8f, 6f, 0.28f, 0.88f, 1.1f, 0.8f, new Vector2(0.2f, 0.5f),
                    new[] { R(0.32f, 0.42f, 5f), L(0.32f, 0.45f, 5f), R(0.43f, 0.55f, 5f), L(0.50f, 0.65f, 5f), R(0.55f, 0.67f, 7f) }, phase: 2),
            };
        }
    }
}

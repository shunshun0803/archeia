using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 2 章「水没した港」の武将「潮槍将グラウコス」（槍）の仕様。港の組み立て（HarborBuilder）が GeneralBuilder.Build に渡す。
    ///
    /// 【性格】大剣のヴァルガ（近くで重い一撃）と逆の「間合いが遠く、手数が多い」相手。
    ///  ・突きは 4〜5m 先まで届く（穂先は持ち手から 1.57m×拡大率 1.15、踏み込みも乗る）＝剣の間合いの外から攻めてくる。
    ///  ・懐に潜り込まれるとステップで下がり（BossSettings.Step*）、作った間合いからすぐ突き直す＝回避して潜り込むのが課題。
    ///  ・浅瀬を一直線に駆ける突進突き（10m）、跳び突き下ろし・乱れ突きの締めは地面を叩いて水しぶきの衝撃波（水色）。
    ///  ・第 2 形態で乱れ突き・天槍落とし・連突きが加わり、速くなる。
    /// 【見た目】Frank の槍のキャラ（身長 1.83m）を 1.15 倍、くすんだ青銅の鎧に赤紫の光（赤い光に侵された番人。ヴァルガの深紅と見分ける）。
    /// 【技】槍のクリップの穂先の速さの山（実測、下の Attacks のコメント）から当たり区間を決めた。
    /// </summary>
    public static class SpearGeneral
    {
        const float S = 1.15f;
        public const string RootName = "General_Glaucus";

        /// <summary>港の市場の南寄り（岬から下りてきたプレイヤーを迎える）。市場の拠点（z=-34）の手前。</summary>
        public static GeneralSpec Spec(Vector3 spawnPoint) => new GeneralSpec
        {
            RootName = RootName,
            DisplayName = "使徒グラウコス",
            Epithet = "沈鐘の使徒",
            IntroLine = "……鳴らぬ鐘を待つは我が誓い。灯守よ、潮の底へ沈め",
            ModelPath = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_RPG_Spear_Unity.FBX",
            PackAnimFolder = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Spear/FBX_Animation/",
            PackClipPrefix = "Frank_RPG_Spear_",
            ClipFolder = "Assets/_Dev/Animation/GeneralSpear/",
            ClipPrefix = "Spear_",
            ControllerPath = "Assets/_Dev/Animation/GeneralSpear.controller",
            MovesetPath = "Assets/_Dev/Features/Boss/Data/SpearGeneralMoveset.asset",
            MaterialPrefix = "SpearGeneral",
            SpawnPoint = spawnPoint,
            FacingY = 180f, // 南＝岬から下りてくる方を向いて待つ
            Scale = S,
            ModelDrop = 0.1f,
            Glow = new Color(2.6f, 0.25f, 1.1f),          // 赤紫（ヴァルガの深紅・隊長の金・重装兵の紫と見分ける）
            ArmorColor = new Color(0.36f, 0.42f, 0.38f),  // 潮に洗われたくすんだ青銅
            CapeColor = new Color(0.1f, 0.22f, 0.3f),
            StateMap = StateMap,
            ClipList = ClipList,
            Settings = Settings,
            Attacks = Attacks,
            Weapon = new GeneralSpec.WeaponSetup
            {
                RootBone = "Spear_Root",                 // 右手の持ち手（槍の骨の根元）
                TipBone = "",
                TipLocal = new Vector3(0f, 0f, 1.57f),   // 穂先（実測：持ち手から +Z に 1.57m、石突きは -0.98m）
                PartName = "Spear",
                Radius = 0.35f,                          // 細い槍（剣の 0.45 より細く）
                TrailTipExtension = 0.2f,
            },
            RendererRole = n => n.Contains("Weapon") ? "weapon" : "armor",
            BodyCenter = new Vector3(0f, 0.95f, 0f),     // 身長 1.83m（大剣のキャラより小さい）
            BodyHeight = 1.85f,
            BodyRadius = 0.4f,
            HeadRadius = 0.2f,
            LockOnFraming = 1.4f,
            BlastColor = new Color(2.8f, 0.75f, 2.0f, 1f), // 桃紫（2026-12-07 ユーザー指定：演出の台本 Glaukos と同じ色にそろえる）
        };

        /// <summary>調整値。ヴァルガ（HP 450・攻撃 0.75 倍）の約 1.3 倍の強さ＋ステップ。</summary>
        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.MaxHp = 580f;
            s.MaxPoise = 100f;            // パリィ 2 回（55% ずつ）でダウン
            s.KnockdownSeconds = 2.5f;
            s.AttackPower = 0.9f;
            s.Phase2Threshold = 0.5f;
            s.BaseSpeed = 1.05f;
            s.Phase2Speed = 1.2f;
            s.EngageDistance = 0f;        // 拠点の制圧で呼ぶ
            s.WalkSpeed = 4.4f * S;
            s.TurnSpeed = 260f;
            s.StopDistance = 3.4f * S;    // 槍の間合いで止まる（ヴァルガの 2.8 より遠い）
            s.TurnThreshold = 181f;       // 旋回アニメは使わない
            s.IdleTurnSpeed = 240f;
            s.StrafeChance = 0.4f;
            s.StrafeSeconds = new Vector2(0.7f, 1.4f);
            s.StrafeSpeed = 1.7f * S;
            s.StrafeRange = new Vector2(3.5f, 9f);
            // 懐に入られたら下がる：Step_B/L/R は 0.5 秒のクリップで、その場で 1.5m 跳ぶ（実測）。少し大きめに 3m。
            s.StepChance = 0.5f;
            s.StepRange = 2.6f * S;
            s.StepDistance = 3f * S;
            s.StepSeconds = 0.45f;
            s.StepEndPoint = 0.8f;
            s.StepCooldown = 2.2f;
            s.StepAttackChance = 0.7f;    // 下がったらすぐ突く
            s.StepSideRatio = 0.35f;
            s.FollowUpChance = 0.5f;
            s.Phase2FollowUpBonus = 0.25f;
            s.MaxFollowUps = 3;           // 4 段の三段突き＋跳び突き下ろしまでつながることもある
            s.ObserveSeconds = new Vector2(0.35f, 0.8f);
            // 潮柱（地面を突く技から海水の柱が噴き上がる）と、登場の着地で足元を囲む 2 重の輪（1 周 10 本）。
            s.GeyserDamage = 13f;
            s.GeyserRadius = 1.6f;
            s.GeyserWarning = 0.6f;
            s.EntranceGeysers = 10;
            s.EntranceFromSky = true;
            s.EntranceAltitude = 16f;
            s.EntranceSeconds = 2.0f;
            s.RoarPeakPoint = 0.5f;       // 槍を回して構えきる所（Equip）
            s.FlightChance = 0f;
            s.LandingImpactPoint = 0.45f; // 着地＝跳び突き下ろし（Combo04_4、穂先が地面を突く 0.42〜0.47）
            s.LandingRecoverySeconds = 0f;
            s.LandingDamage = 20f;
            s.LandingBlastRadius = 5f;
            s.RoarDamage = 0f;
            s.SummonOnBasesCaptured = 2;
            s.SummonRadius = 16f;         // 降りてくる所の 16m 以内に近づいた時だけ（2026-10-21 に 32 → 16「武将の登場が早い」）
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
            (BossModel.AnimRoar, "Equip"),                 // 名乗り＝槍を回して構える
            (BossModel.AnimKnockStart, "Hit_Knockdown"),
            (BossModel.AnimKnockLoop, "Hit_Knockdown_Loop"),
            (BossModel.AnimKnockEnd, "Getup01"),
            (BossModel.AnimDeath, "Die01"),
            (BossModel.AnimStagger, "Hit_Knockback"),
            (BossModel.AnimHover, "Jump_ZeroHeight"),      // 登場：上空から落ちてくる間
            (BossModel.AnimFly, "Jump_ZeroHeight"),
            (BossModel.AnimAirRoar, "Equip"),
            (BossModel.AnimTakeOff, "Jump_ZeroHeight"),
            (BossModel.AnimLanding, "Combo04_4"),          // 登場の着地＝跳び突き下ろし（水しぶき）
            ("SP_C4_1", "Combo04_1"),
            ("SP_C4_2", "Combo04_2"),
            ("SP_C4_3", "Combo04_3"),
            ("SP_C4_4", "Combo04_4"),
            ("SP_C1_1", "Combo01_1"),
            ("SP_C1_2", "Combo01_2"),
            ("SP_Attack02", "Attack02"),
            ("SP_Attack05", "Attack05"),
            ("SP_Skill01", "Skill01"),
            ("SP_C3_2", "Combo03_2"),
            ("SP_C3_3", "Combo03_3"),
            ("SP_Skill03", "Skill03"),
            ("SP_Skill02", "Skill02"),
            ("SP_C5_2", "Combo05_2"),
            ("SP_C5_3", "Combo05_3"),
        };

        static readonly (string name, bool loop)[] ClipList =
        {
            ("Equip_Idle", true), ("8Way_Run_F", true), ("8Way_Walk_L", true), ("8Way_Walk_R", true),
            ("Step_B", false), ("Step_L", false), ("Step_R", false),
            ("Equip", false), ("Hit_Knockdown", false), ("Hit_Knockdown_Loop", true), ("Getup01", false), ("Die01", false), ("Hit_Knockback", false),
            ("Jump_ZeroHeight", true),
            ("Combo04_1", false), ("Combo04_2", false), ("Combo04_3", false), ("Combo04_4", false),
            ("Combo01_1", false), ("Combo01_2", false), ("Attack02", false), ("Attack05", false),
            ("Combo03_2", false), ("Combo03_3", false), ("Combo05_2", false), ("Combo05_3", false),
            ("Skill01", false), ("Skill02", false), ("Skill03", false),
        };

        static BossHitWindow Hit(float from, float to, float damage, bool ground = false) => GeneralBuilder.Hit("Spear", from, to, damage, ground);

        /// <summary>
        /// 技データ。当たり区間は穂先の速さの山（実測、[進捗 区間] 穂先の前への届き）を少し広げた。
        ///  0-3 : 三段突き＋跳び突き下ろし（Combo04_1 突き 0.28〜0.37 → 04_2 薙ぎ返し 0.62〜0.75 → 04_3 踏み込み突き 0.30〜0.42（体が 1.3m 出る）
        ///        → 04_4 跳び突き下ろし 0.42〜0.47（跳び上がって地面を突く＝水しぶき）。連携でつながる
        ///  4-5 : 二段突き（Combo01_1 0.18〜0.23 / 0.43〜0.47）→ 突き上げ（Combo01_2 0.37〜0.43、届き 2.8m）
        ///  6 : 遠間突き（Attack02 0.25〜0.45、届き 3.4m＋体が 1.4m 出る。溜めあり）＝離れた所からの一突き
        ///  7 : 大突き（Attack05 0.38〜0.42、届き 3.1m。溜めあり）
        ///  8 : 突進突き（Skill01 0.42〜0.52 届き 4.1m → 0.78〜0.85 払い。10m 突っ込む）＝浅瀬を一直線に駆ける大技
        ///  9-10 : 旋槍（Combo03_2 0.28〜0.33 / 0.55〜0.62）→ 穿天（Combo03_3 0.33〜0.38、届き 3.9m）
        ///  11 : 乱れ突き（Skill03、第 2 形態。0.28〜0.57 の連続突き → 0.68〜0.70 締めの突き下ろし＝水しぶき）
        ///  12 : 天槍落とし（Skill02、第 2 形態。高さ 4.9m まで跳んで 0.40〜0.43 に突き下ろす＝6m 間合いを詰める・水しぶき）
        ///  13-14 : 連突き（Combo05_2、第 2 形態。0.27〜0.57 の三連突き）→ 払い突き（Combo05_3 0.33〜0.37）
        /// </summary>
        static BossAttackDefinition Geysers(BossAttackDefinition d, GeyserPattern pattern, int count) => GeneralBuilder.Geysers(d, pattern, count);

        static List<BossAttackDefinition> Attacks()
        {
            return new List<BossAttackDefinition>
            {
                GeneralBuilder.Def(S, "穿ち突き", "SP_C4_1", 1.0f, 0f, 5f, 50f, 3f, 0f, 0.22f, 0.6f, 0.5f, 1.6f, new Vector2(0.15f, 0.32f),
                    new[] { Hit(0.26f, 0.40f, 11f) }, follow: new[] { 1 }),
                GeneralBuilder.Def(S, "薙ぎ返し", "SP_C4_2", 1.17f, 0f, 5f, 60f, 0.5f, 0f, 0.5f, 0.82f, 0.5f, 1.2f, new Vector2(0.4f, 0.62f),
                    new[] { Hit(0.60f, 0.77f, 12f) }, follow: new[] { 2 }),
                GeneralBuilder.Def(S, "踏み込み突き", "SP_C4_3", 1.08f, 0f, 6f, 50f, 0.5f, 0f, 0.25f, 0.62f, 0.6f, 2.2f, new Vector2(0.15f, 0.4f),
                    new[] { Hit(0.28f, 0.44f, 13f) }, follow: new[] { 3 }),
                // 潮柱：跳び突き下ろし＝正面へ 5 本の列、乱れ突き＝締めの突き下ろしで 3 列の扇、天槍落とし＝着地点を囲む 2 重の輪。
                Geysers(GeneralBuilder.Def(S, "跳び突き下ろし", "SP_C4_4", 1.33f, 0f, 6f, 50f, 0.4f, 2f, 0.35f, 0.7f, 1.1f, 2.5f, new Vector2(0.2f, 0.45f),
                    new[] { Hit(0.40f, 0.50f, 18f, ground: true) }), GeyserPattern.Line, 5),
                GeneralBuilder.Def(S, "二段突き", "SP_C1_1", 1.17f, 0f, 5f, 50f, 2.5f, 0f, 0.15f, 0.62f, 0.5f, 1.4f, new Vector2(0.1f, 0.45f),
                    new[] { Hit(0.16f, 0.25f, 9f), Hit(0.41f, 0.49f, 10f) }, follow: new[] { 5 }),
                GeneralBuilder.Def(S, "突き上げ", "SP_C1_2", 1.4f, 0f, 6f, 50f, 0.5f, 0f, 0.3f, 0.62f, 0.8f, 2.2f, new Vector2(0.2f, 0.42f),
                    new[] { Hit(0.10f, 0.17f, 9f), Hit(0.35f, 0.45f, 14f) }),
                GeneralBuilder.Def(S, "遠間突き", "SP_Attack02", 1.0f, 3f, 7.5f, 35f, 2f, 2f, 0.22f, 0.7f, 0.9f, 2.4f, new Vector2(0.2f, 0.45f),
                    new[] { Hit(0.23f, 0.46f, 16f) }, delay: 0.35f),
                GeneralBuilder.Def(S, "大突き", "SP_Attack05", 1.25f, 2f, 6.5f, 40f, 1.5f, 3f, 0.3f, 0.7f, 1.0f, 1.6f, new Vector2(0.25f, 0.42f),
                    new[] { Hit(0.36f, 0.45f, 18f) }, delay: 0.3f),
                GeneralBuilder.Def(S, "突進突き", "SP_Skill01", 2.0f, 6f, 15f, 35f, 1.5f, 8f, 0.38f, 0.9f, 1.4f, 10f, new Vector2(0.35f, 0.55f),
                    new[] { Hit(0.40f, 0.55f, 22f), Hit(0.76f, 0.87f, 14f) }),
                GeneralBuilder.Def(S, "旋槍", "SP_C3_2", 1.75f, 0f, 6f, 70f, 1.5f, 2f, 0.25f, 0.7f, 0.6f, 2f, new Vector2(0.2f, 0.55f),
                    new[] { Hit(0.26f, 0.35f, 12f), Hit(0.53f, 0.64f, 13f) }, follow: new[] { 10 }),
                GeneralBuilder.Def(S, "穿天", "SP_C3_3", 1.68f, 0f, 6.5f, 50f, 0.4f, 0f, 0.3f, 0.6f, 1.0f, 1.5f, new Vector2(0.2f, 0.38f),
                    new[] { Hit(0.31f, 0.41f, 18f) }),
                Geysers(GeneralBuilder.Def(S, "乱れ突き", "SP_Skill03", 3.0f, 0f, 6f, 50f, 1.6f, 10f, 0.25f, 0.85f, 1.4f, 2.6f, new Vector2(0.25f, 0.6f),
                    new[] { Hit(0.27f, 0.34f, 8f), Hit(0.37f, 0.45f, 8f), Hit(0.47f, 0.58f, 9f), Hit(0.66f, 0.72f, 20f, ground: true) },
                    phase: 2, delay: 0.2f), GeyserPattern.Fan, 4),
                Geysers(GeneralBuilder.Def(S, "天槍落とし", "SP_Skill02", 2.67f, 4f, 11f, 40f, 1.2f, 10f, 0.38f, 0.75f, 1.4f, 6f, new Vector2(0.1f, 0.4f),
                    new[] { Hit(0.40f, 0.45f, 24f, ground: true) }, phase: 2), GeyserPattern.Rings, 8),
                GeneralBuilder.Def(S, "連突き", "SP_C5_2", 1.83f, 0f, 6f, 50f, 1.2f, 3f, 0.2f, 0.66f, 0.6f, 2.4f, new Vector2(0.2f, 0.55f),
                    new[] { Hit(0.26f, 0.34f, 9f), Hit(0.37f, 0.44f, 9f), Hit(0.49f, 0.58f, 10f) }, follow: new[] { 14 }, phase: 2),
                GeneralBuilder.Def(S, "払い突き", "SP_C5_3", 1.17f, 0f, 6.5f, 50f, 0.3f, 0f, 0.3f, 0.6f, 1.0f, 1.4f, new Vector2(0.2f, 0.36f),
                    new[] { Hit(0.32f, 0.40f, 16f) }, phase: 2),
            };
        }
    }
}

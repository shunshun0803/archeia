using System.Collections.Generic;

namespace TinkerTinker.Perks
{
    /// <summary>強化カードの番号（セーブの鍵）。効果を入れたカードだけ名前を付ける。</summary>
    public static class PerkIds
    {
        // 共通
        public const int FlyingBlade = 4;       // 飛ぶ刃
        public const int Breaker = 5;           // 崩しの一撃
        public const int ChainLightning = 6;    // 雷の連なり
        public const int QuickHands = 7;        // 速い手
        public const int SpareEstus = 17;       // 予備の回復薬（2026-12-06 ユーザー「いらない」→ Implemented から外して抽選に出さない。番号はセーブの鍵なので残す）
        public const int Triumph = 18;          // 勝鬨
        // 残光
        public const int AfterimageBlast = 1;   // 残光の衝撃
        public const int Foresight = 2;         // 見切り
        public const int DoubleWarp = 3;        // 二段ワープ
        public const int AfterglowSet = 111;    // 特殊攻撃：シャドウスラスト
        public const int AfterimageBlade = 114; // 残像の刃
        public const int Acceleration = 115;    // 加速
        // 氷
        public const int FrostSet = 121;        // 特殊攻撃：フロストエッジ
        public const int FrostBlade = 122;      // 霜の刃
        public const int Shatterice = 123;      // 砕氷
        public const int Permafrost = 124;      // 永久凍土
        public const int ColdEvade = 125;       // 冷気の回避
        public const int IceArmor = 126;        // 氷の鎧
        // 灯の精
        public const int WispSet = 131;         // 特殊攻撃：ウィスプショット
        public const int CallSpirit = 132;      // 精を呼ぶ
        public const int SpiritRage = 133;      // 精の怒り
        public const int GuardSpirit = 134;     // 守りの精
        public const int SpiritFeast = 135;     // 精の宴
        public const int LampGuide = 136;       // 灯の導き
        // 狂戦士
        public const int BerserkSet = 141;      // 特殊攻撃：ブラッドラッシュ
        public const int BloodThirst = 142;     // 血の渇き
        public const int Tenacity = 19;         // しぶとさ
        public const int Rage = 144;            // 怒り
        public const int PainPower = 145;       // 痛みの力
        public const int LastStand = 146;       // 背水の構え
        // 雷
        public const int ThunderSet = 161;      // 特殊攻撃：雷突き
        public const int Chargeable = 162;      // 帯電しやすい
        public const int ChainSpread = 163;     // 連鎖の広がり
        public const int ThunderMomentum = 164; // 雷の勢い
        public const int ForesightBolt = 165;   // 見切りの雷
        // 炎
        public const int FireSet = 171;         // 特殊攻撃：ブレイズスラッシュ
        public const int LongBurn = 172;        // 長い炎上
        public const int BurstSpread = 173;     // 爆ぜる広がり
        public const int BurningSpirit = 174;   // 燃える気力
        public const int EmberDance = 175;      // 残り火の舞
        public const int FireMomentum = 176;    // 火の勢い
        // 共通
        public const int SpecialMastery = 151;  // 特殊の心得
        // 共通（無双の第 1 章だけで効く 5 枚。2026-12-06 ユーザー承認「共通が少ない」）
        public const int EmberMagnet = 152;     // 火寄せ：種火を吸い寄せる距離
        public const int SlowBurn = 153;        // とろ火：命火の燃える速さ
        public const int ComboBreath = 154;     // 息継ぎ：連撃が途切れるまでの猶予
        public const int LingeringAwakening = 155; // 名残火：覚醒の長さ
        public const int EliteHunter = 156;     // 首狩り：精鋭へのダメージ
        public const int ParryMastery = 157;    // 返し火：パリィ報酬強化＆受付延長
        public const int SwiftStride = 158;     // 風足：移動・ダッシュ速度上昇
        public const int BossSlayer = 159;      // 大物狩り：使徒・聖骸への与ダメージ・体勢削り増加
        public const int IronBody = 160;        // 鉄身：受けるダメージ軽減
        public const int SwiftCharge = 166;     // 気迫：覚醒ゲージ上昇量アップ
        public const int EmberBurst = 167;      // 熾火返し：種火を拾った時の命火回復アップ
        public const int AwakeningFinale = 168; // 残火の覇気：覚醒終了時に周囲 7m 大衝撃波
        public const int FinisherMastery = 169; // 一閃の極意：通常攻撃 4 段目の威力アップ
        public const int StaggerCrusher = 170;  // 体幹砕き：ブレイク中ダメージ増＆ブレイク時命火回復
        public const int FeverRush = 177;       // 疾風連撃：熾火フィーバー中の移動・攻撃速度アップ
        /// <summary>無双（命火・覚醒・精鋭）が無い章では効果が無いので出さない共通の祝福。</summary>
        public static readonly int[] MusouOnly = { EmberMagnet, SlowBurn, ComboBreath, LingeringAwakening, EliteHunter, AwakeningFinale, FeverRush };
        // 金の祝福（無双の第 1 章だけ。2026-12-06 ユーザーが gold_blessings.html で採用した 5 枚＋2026-12-13 追加 3 枚）
        public const int GoldCrown = 901;       // 熾火の冠
        public const int GoldRebirth = 902;     // フェニックス
        public const int GoldPact = 903;        // 命を燃やせ
        public const int GoldTwin = 904;        // ダブルピック
        public const int GoldenFamily = 905;    // 黄金の系統
        public const int GoldEndlessAwakening = 906; // 不滅の覚醒
        public const int GoldTwinBlade = 907;        // 双刃の誓い
        public const int GoldEmberDesperation = 908; // 背水の熾火
        // 祓い
        public const int PurifyInscription = 182, PurifyChain = 183, PurifyGrace = 184, PurifyJudgment = 185, PurifyFinisher = 186;
        // 鋼
        public const int SteelSet = 191, SteelWall = 192, SteelTiming = 193, SteelRiposte = 194, SteelMemory = 195, SteelResolve = 196;
        // 天空
        public const int SkySet = 101;          // 特殊攻撃：ライジングエッジ
        public const int LongHang = 102;        // 長い滞空
        public const int StormLanding = 103;    // 嵐の着地
        public const int AirDodge = 104;        // 空中回避
        public const int WindBlade = 105;       // 風の刃
        public const int JumpImpact = 106;      // 跳躍の衝撃

        /// <summary>効果を入れたカード（Implemented=true にする）。特殊攻撃のカードは「組が実装済みか」で決まるので別（PerkCatalog）。</summary>
        public static readonly int[] Implemented = { 1, 2, 3, 4, 5, 6, 7, 18, 19, 102, 103, 104, 105, 106, 114, 115, 122, 123, 124, 125, 126, 132, 133, 134, 135, 136, 142, 144, 145, 146, 151, 152, 153, 154, 155, 156, 157, 158, 159, 160, 162, 163, 164, 165, 166, 167, 168, 169, 170, 172, 173, 174, 175, 176, 177, 182, 183, 184, 185, 186, 192, 193, 194, 195, 196 };
    }

    /// <summary>
    /// 強化カード 59 枚の正本。
    ///
    /// 【なぜ資料の Markdown を読まないか】表の書き方（「旧」の注記・段階 2 が差分の書き方）に引きずられて壊れやすく、
    /// 決定的に作りたいので、データはこちらが正本にして資料と同期する。Tinker/Perks/Build Perk Table が PerkTable.asset へ書く。
    /// 【カードの文】段階 1・段階 2 とも、そのカードだけで読める文（「3 段目でも」のような差分にしない）。
    /// 【構成】祓い 5 枚・他の 8 ビルド × 6 枚・共通 6 枚。
    /// </summary>
    public static class PerkCatalog
    {
        static List<PerkDefinition> _all;

        public static IReadOnlyList<PerkDefinition> All => _all ??= Build();

        /// <summary>毎回新しく作る（Build Perk Table・テストが使う。決定的）。</summary>
        public static List<PerkDefinition> Build()
        {
            var l = new List<PerkDefinition>();
            void Perk(int id, PerkFamily fam, string name, string l1, string l2)
            {
                l.Add(new PerkDefinition
                {
                    Id = id, Family = fam, Kind = PerkKind.Perk, Name = name, Level1Text = l1, Level2Text = l2,
                    Implemented = System.Array.IndexOf(PerkIds.Implemented, id) >= 0,
                });
            }
            void Gold(int id, string name, string text)
            {
                l.Add(new PerkDefinition
                {
                    Id = id, Family = PerkFamily.Common, Kind = PerkKind.Gold, Name = name, Level1Text = text, Level2Text = "",
                    Implemented = true,
                });
            }
            void Set(int id, PerkFamily fam, string setId, string name, string text)
            {
                l.Add(new PerkDefinition
                {
                    Id = id, Family = fam, Kind = PerkKind.SpecialSet, Name = "特殊攻撃：" + name, Level1Text = text, Level2Text = "",
                    SpecialSetId = setId,
                    Implemented = TinkerTinker.PlayerController.SpecialSets.IsImplemented(setId),
                });
            }

            // ---------------- 飛翔（Sky）
            Set(PerkIds.SkySet, PerkFamily.Sky, "sky", "蒼穹昇撃",
                "△ の特殊攻撃が、敵を打ち上げて自分も跳ぶ蒼穹昇撃になる。続けて □ で空中攻撃へ。長押しの強化特殊攻撃はスカイフォールに変わる。");
            Perk(PerkIds.LongHang, PerkFamily.Sky, "浮雲", "空中攻撃を振っている間、落ちにくくなる（重力 0.35 倍 → 0.15 倍）。", "空中攻撃を振っている間さらに落ちにくく、空中攻撃が 4 段まで続く。");
            Perk(PerkIds.StormLanding, PerkFamily.Sky, "天墜", "ダイブスラッシュの着地の衝撃波が 2 倍の広さ・威力になる。", "ダイブスラッシュの着地の衝撃波が 2 倍の広さ・威力になり、少し遅れてもう 1 回衝撃波が出る。");
            Perk(PerkIds.AirDodge, PerkFamily.Sky, "空歩", "空中で 1 回、回避できる。", "空中で 2 回、回避できる。回避すると少し上がる。");
            Perk(PerkIds.WindBlade, PerkFamily.Sky, "風刃連", "空中攻撃で風の斬撃が飛び、地上 4 段目では扇状に 3 本の風刃が走る（8m・16 ダメージ）。", "空中攻撃で 2 本、地上 4 段目で扇状に 3 本の風刃が走る（8m・16 ダメージ）。");
            Perk(PerkIds.JumpImpact, PerkFamily.Sky, "昇龍衝", "ジャンプの踏み切りで周り 5.5m の敵を浮かせ、浮いた敵への空中攻撃が 1.5 倍になる。", "ジャンプの踏み切りで周り 5.5m の敵を浮かせ、浮いた敵への空中攻撃が 2 倍になる。");

            // ---------------- 残光（Afterglow）
            Set(PerkIds.AfterglowSet, PerkFamily.Afterglow, "afterglow", "影閃", "△ の特殊攻撃が、敵の間を駆け抜けて斬る影閃になる。△ 長押しの強化特殊攻撃もミラージュに変わる。");
            Perk(PerkIds.AfterimageBlast, PerkFamily.Afterglow, "後光", "ワープ（回避）の終わりに、半径 3m の衝撃波が出る。雑魚を吹き飛ばす。", "ワープの終わりの衝撃波が、半径 4.5m・14 ダメージに広がる。");
            Perk(PerkIds.Foresight, PerkFamily.Afterglow, "見切り", "攻撃をすり抜けると、覚醒ゲージ +8・特殊ゲージ +15。", "すり抜けると覚醒ゲージ +15・特殊ゲージ +15。直後の最初の一撃が 1.5 倍になる。");
            Perk(PerkIds.DoubleWarp, PerkFamily.Afterglow, "影継ぎ", "回避の途中で、もう 1 回回避できる（続けて 2 回）。", "回避を続けて 3 回までできる。");
            Perk(PerkIds.AfterimageBlade, PerkFamily.Afterglow, "残影", "回避で残した残像が、0.3 秒後に周囲 4.5m を円弧斬りで薙ぎ払う（14 ダメージ）。", "回避の残像が 2 体になり、どちらも 0.3 秒後に周囲 4.5m を薙ぎ払う（14 ダメージ）。");
            Perk(PerkIds.Acceleration, PerkFamily.Afterglow, "早駆け", "攻撃をすり抜けた後 3 秒間、移動と攻撃が 15% 速くなる。", "攻撃をすり抜けた後 5 秒間、移動と攻撃が 25% 速くなる。");

            // ---------------- 氷華（Frost）
            Set(PerkIds.FrostSet, PerkFamily.Frost, "frost", "凍刃", "△ の特殊攻撃が、周囲を一撃で凍らせる凍刃になる（ボスは減速＆被ダメ +30%）。△ 長押しの強化特殊攻撃もフロストブルームに変わる。");
            Perk(PerkIds.FrostBlade, PerkFamily.Frost, "霜の刃", "□ の通常攻撃にも、敵を冷やす力が付く（冷え 15）。", "□ の通常攻撃が敵を冷やす力が強くなる（冷え 25）。");
            Perk(PerkIds.Shatterice, PerkFamily.Frost, "砕氷", "凍った敵が砕けた時の破片が、周り 4.5m まで届く（今は 3m）。", "砕けた時の破片が周り 4.5m まで届き、破片のダメージが 2 倍になる。");
            Perk(PerkIds.Permafrost, PerkFamily.Frost, "永久凍土", "敵が凍る時間が 4 秒に伸びる（今は 2.5 秒）。", "敵が凍る時間が 4 秒に伸び、凍った敵が近くの敵にも冷えを移す。");
            Perk(PerkIds.ColdEvade, PerkFamily.Frost, "霜踏み", "回避の終わりに足元から氷晶の衝撃波が弾け、冷気（40）とダメージを与え、凍った敵は即砕く。", "回避の終わりの氷晶衝撃波が強まり（冷え 70）、凍った敵を即砕いて連鎖を起こす。");
            Perk(PerkIds.IceArmor, PerkFamily.Frost, "氷殻", "凍った敵の近く 5m にいる間、受けるダメージが 25% 減る。", "凍った敵の近く 5m で受けるダメージが 25% 減り、凍った敵が 3 体以上いると被弾でひるまない。");

            // ---------------- 光翼（Wisp）
            Set(PerkIds.WispSet, PerkFamily.Wisp, "wisp", "光翼斉射", "△ の特殊攻撃が、光翼を前へ放つ光翼斉射になる。光翼が 1 対付く。長押しの強化特殊攻撃は光翼乱舞に変わる。");
            Perk(PerkIds.CallSpirit, PerkFamily.Wisp, "増翼", "周りを巡る光翼が 1 対増え、光翼の弾が着弾時に周囲 3m へ小爆発する。", "周りを巡る光翼が 2 対増え、着弾時に周囲 3m へ小爆発する。");
            Perk(PerkIds.SpiritRage, PerkFamily.Wisp, "翼の共鳴", "光翼の攻撃が敵に当たると、特殊ゲージ +2。", "光翼の攻撃が当たると、特殊ゲージ +2・覚醒ゲージ +1。");
            Perk(PerkIds.GuardSpirit, PerkFamily.Wisp, "守護翼", "受けるはずの一撃を、光翼 1 対が肩代わりする（光翼は 8 秒で戻る・12 秒に 1 回）。", "光翼が一撃を肩代わりする間隔が 6 秒に 1 回になる（光翼は 8 秒で戻る）。");
            Perk(PerkIds.SpiritFeast, PerkFamily.Wisp, "翼の宴", "雑魚を倒すと 6 秒間だけ光翼が 1 対増える（最大 +3）。", "雑魚を倒すと 6 秒間だけ光翼が 1 対増える（最大 +5）。");
            Perk(PerkIds.LampGuide, PerkFamily.Wisp, "迅翼", "光翼が攻撃する間隔が 0.75 秒になる（今は 0.95 秒）。", "光翼が攻撃する間隔が 0.60 秒になる。");

            // ---------------- 修羅（Berserk。無双の命火に合わせて「命火」表記へ統一）
            Set(PerkIds.BerserkSet, PerkFamily.Berserk, "berserk", "修羅旋", "△ が命火 5% を払う回転斬り「修羅旋」（威力 2 倍）、長押しが「ラストフューリー」になる。さらに「背水」（命火 50% 以下から攻撃力・攻撃速度上昇、10% で最大 +40% / +20%）が付く。");
            Perk(PerkIds.BloodThirst, PerkFamily.Berserk, "紅の渇き", "雑魚を倒すと命火が最大の 1.5% 回復。3 体倒すごとに周囲 4.8m へ紅の衝撃波。", "雑魚を倒すと命火が最大の 3% 回復。3 体倒すごとに周囲 4.8m へ紅の衝撃波。");
            Perk(PerkIds.Tenacity, PerkFamily.Berserk, "不屈の残り火", "倒れる一撃を、1 度だけ命火わずかで耐える。", "耐えた瞬間に周りを吹き飛ばし、2 秒間無敵になる。");
            Perk(PerkIds.Rage, PerkFamily.Berserk, "激昂", "被弾すると特殊ゲージ +20 し、周囲 4.8m へ紅の衝撃波で反撃する。", "被弾すると特殊ゲージ +35、2 秒間攻撃 1.3 倍＆周囲 4.8m へ紅の衝撃波。");
            Perk(PerkIds.PainPower, PerkFamily.Berserk, "鬼身", "命火が 50% 以下の間、被弾でひるまない。", "命火が 70% 以下の間、被弾でひるまない。");
            Perk(PerkIds.LastStand, PerkFamily.Berserk, "背水の陣", "命火 50% 以下で発動する「背水」の上がり幅が 1.5 倍になる（命火 10% で攻撃力 +60%・攻撃速度 +30%）。", "「背水」の上がり幅が 2 倍になる（命火 10% で攻撃力 +80%・攻撃速度 +40%）。");


            // ---------------- 紫電（Thunder：□ の連なりで戦う。帯電→落雷→連鎖）
            Set(PerkIds.ThunderSet, PerkFamily.Thunder, "thunder", "雷閃",
                "△ の特殊攻撃が、踏み込んで突く雷閃（大きな帯電）になる。長押しの強化特殊攻撃は、落雷の雨を降らせるサンダーサークルに変わる。");
            Perk(PerkIds.ChainLightning, PerkFamily.Thunder, "鳴神", "ヒット数が 50 の倍数になるたび、周り 8m へ落雷する。", "30 ヒットごとに、周り 8m へ落雷する。");
            Perk(PerkIds.Chargeable, PerkFamily.Thunder, "蓄雷", "□ の帯電が 1.5 倍になり、4 段目で周囲 5m へ放電リングを放つ。", "□ の帯電が 2 倍になり、4 段目で周囲 5m へ放電リングを放つ。");
            Perk(PerkIds.ChainSpread, PerkFamily.Thunder, "連雷", "落雷が飛び移る距離が 5m から 7.5m に伸びる。", "落雷が飛び移る距離が 7.5m に伸び、飛び移れる敵が 1 体増える（3 体から 4 体）。");
            Perk(PerkIds.ThunderMomentum, PerkFamily.Thunder, "迅雷", "落雷のダメージが、今のヒット数に応じて増える（100 ヒットで +50%）。", "落雷のダメージが、今のヒット数に応じて増える（100 ヒットで +100%）。");
            Perk(PerkIds.ForesightBolt, PerkFamily.Thunder, "瞬雷", "攻撃をすり抜けた後の最初の 1 振りが、当たれば必ず落雷になる。", "すり抜けた後の最初の 2 振りが、当たれば必ず落雷になる。");
            // ---------------- 業火（Fire：スキルと特殊攻撃で敵を燃やす。炎上→継続ダメージ→倒れて爆発）
            Set(PerkIds.FireSet, PerkFamily.Fire, "fire", "紅蓮三連波",
                "△ で前方 3 方向へ貫通火炎波を放つ「紅蓮三連波」に、長押しで周囲 5 連火柱＋大炎爆の「業火連爆」になる。スキルと特殊攻撃が敵を燃やす。");
            Perk(PerkIds.LongBurn, PerkFamily.Fire, "延焼", "敵が燃える時間が 1.5 倍になる（4 秒 → 6 秒）。", "敵が燃える時間が 2 倍になる（4 秒 → 8 秒）。");
            Perk(PerkIds.BurstSpread, PerkFamily.Fire, "爆炎", "炎上撃破の爆発が 5.2m に広がり、□ 4 段目でも周囲 4.5m へ炎の波を放つ。", "炎上撃破の爆発が 5.2m・威力 1.5 倍になり、□ 4 段目でも周囲 4.5m へ炎の波を放つ。");
            Perk(PerkIds.BurningSpirit, PerkFamily.Fire, "気炎", "スキルが燃えている敵に当たるたびに、特殊ゲージ +3（1 つの技で最大 +12）。", "スキルが燃えている敵に当たるたびに、特殊ゲージ +5（1 つの技で最大 +20）。");
            Perk(PerkIds.EmberDance, PerkFamily.Fire, "熾火舞", "覚醒（灯の刃）の後、周りに残り火が 6 秒残り、近づく敵を燃やす。", "残り火が 10 秒残る。");
            Perk(PerkIds.FireMomentum, PerkFamily.Fire, "火勢", "燃えている敵がいる間、特殊ゲージの溜まりが 1.3 倍になる。", "燃えている敵がいる間、特殊ゲージの溜まりが 1.6 倍になる。");
            // ---------------- 聖印（Purify：3 印で起爆し、周囲へドミノ連鎖）
            Perk(PerkIds.PurifyInscription, PerkFamily.Purify, "灯印", "□ で刻む聖印が 1 つ → 2 つに増え、3 印起爆が格段に速くなる。", "□ で聖印を 2 つ刻み、さらに 4 段目の聖印波動の範囲が 6.5m に広がる。");
            Perk(PerkIds.PurifyChain, PerkFamily.Purify, "連印", "聖印が起爆すると周り 4.5m へ印を 1 つ移す（最大 2 連鎖）。", "聖印が起爆すると周り 4.5m へ印を 2 つ移す（既に印のある敵が最大 2 連鎖で起爆）。");
            Perk(PerkIds.PurifyGrace, PerkFamily.Purify, "澱の還り", "聖印が起爆するたびに最大命火の 2% を回復。", "聖印が起爆するたびに最大命火の 3% を回復。");
            Perk(PerkIds.PurifyJudgment, PerkFamily.Purify, "断罪", "聖印が刻まれた敵へのダメージが 25% 増える。", "聖印が刻まれた敵へのダメージが 45% 増える。");
            Perk(PerkIds.PurifyFinisher, PerkFamily.Purify, "聖印解放", "△ 長押しで範囲の聖印を一斉起爆させ、敵 1 体ごとに特殊ゲージが 5 戻る。", "△ 長押しで範囲の聖印を一斉起爆させ、敵 1 体ごとに特殊ゲージが 8 戻る。");
            // ---------------- 金剛（Steel：ガード・パリィ・不動の構え）
            Set(PerkIds.SteelSet, PerkFamily.Steel, "steel", "金剛地割れ",
                "△ で前方扇 8m へ黄金の地割れ衝撃波を放つ「金剛地割れ」に、長押しで 8m 大衝撃波＋3 秒間移動・攻撃中も自動パリィする「金剛領域」になる。");
            Perk(PerkIds.SteelWall, PerkFamily.Steel, "鉄壁", "ガード時の被ダメージを 2 割にし半分を特殊ゲージへ。パリィ成功時に周囲 5.5m へ黄金の衝撃波。", "ガード時の被ダメージを 1 割にし半分を特殊ゲージへ。パリィ成功時に周囲 5.5m へ黄金の衝撃波。");
            Perk(PerkIds.SteelTiming, PerkFamily.Steel, "紙一重", "パリィ受付が 0.4 秒になり、パリィ成功時に周囲 5.5m へ黄金の衝撃波を放つ。", "パリィ受付が 0.5 秒になり、パリィ成功時に周囲 5.5m へ黄金の衝撃波を放つ。");
            Perk(PerkIds.SteelRiposte, PerkFamily.Steel, "金剛返し", "パリィ直後の反撃（□）の威力が 30% 増え、周り 5.5m へ黄金の衝撃波を放つ。", "パリィ直後の反撃（□）の威力が 60% 増え、周り 5.5m へ黄金の衝撃波を放つ。");
            Perk(PerkIds.SteelMemory, PerkFamily.Steel, "蓄剛", "ガード・パリィで剛気を 1 つ貯める（最大 3）。次の □ が盾打ち（威力 +35%・周囲 5.5m 黄金衝撃波）になる。", "ガード・パリィで剛気を 1 つ貯める（最大 3）。次の □ が盾打ち（威力 +60%・周囲 5.5m 黄金衝撃波）になり、剛気を 1 つ残す。");
            Perk(PerkIds.SteelResolve, PerkFamily.Steel, "不動心", "ガード中の歩きが 30% 速くなる。", "ガード中の歩きが 30% 速くなり、ひるまない。");
            // ---------------- 共通
            Perk(PerkIds.QuickHands, PerkFamily.Common, "早業", "□ と △（特殊攻撃）の振りが 12% 速くなる。", "□ と △（特殊攻撃）の振りが 22% 速くなる。");
            Perk(PerkIds.FlyingBlade, PerkFamily.Common, "風刃", "□ の 4 段目で、前へ斬撃が飛ぶ。", "□ の 4 段目に加えて、3 段目でも前へ斬撃が飛ぶ。");
            Perk(PerkIds.Breaker, PerkFamily.Common, "鎧砕き", "△ の特殊攻撃が、盾・大盾を崩す。", "特殊攻撃が盾を崩し、ボスの体勢を 30% 多く削る。");
            Perk(PerkIds.SpareEstus, PerkFamily.Common, "予備の回復薬", "回復薬が 1 本増える。", "回復薬が合計 2 本増える。");
            Perk(PerkIds.Triumph, PerkFamily.Common, "勝鬨", "エリア制圧または精鋭撃破で、命火が 35% 回復し覚醒ゲージ +25%。", "エリア制圧または精鋭撃破で、命火が 60% 回復し覚醒ゲージ +40%。");
            Perk(PerkIds.SpecialMastery, PerkFamily.Common, "熟練", "特殊ゲージの溜まりが 1.3 倍になる。", "特殊ゲージを 3 本まで溜められる。");
            // 共通（無双向け）
            Perk(PerkIds.EmberMagnet, PerkFamily.Common, "火寄せ", "種火を吸い寄せる距離が 1.5 倍になる（4m → 6m）。", "種火を吸い寄せる距離が 2 倍になる（4m → 8m）。");
            Perk(PerkIds.SlowBurn, PerkFamily.Common, "常世の灯", "命火が時間で燃える速さが 15% 遅くなる。", "命火が時間で燃える速さが 30% 遅くなる。");
            Perk(PerkIds.ComboBreath, PerkFamily.Common, "連環", "連撃が途切れるまでの猶予が 0.5 秒長くなる（2 秒 → 2.5 秒）。", "連撃が途切れるまでの猶予が 1 秒長くなる（2 秒 → 3 秒）。");
            Perk(PerkIds.LingeringAwakening, PerkFamily.Common, "名残火", "覚醒が 2 秒長く続く（6 秒 → 8 秒）。", "覚醒が 4 秒長く続く（6 秒 → 10 秒）。");
            Perk(PerkIds.EliteHunter, PerkFamily.Common, "首狩り", "精鋭へのダメージが 30% 増える。", "精鋭へのダメージが 60% 増える。");
            Perk(PerkIds.ParryMastery, PerkFamily.Common, "返し火", "パリィ成功時の命火回復と覚醒ゲージ上昇が 1.4 倍になる。", "パリィ成功時の命火回復と覚醒ゲージ上昇が 1.8 倍になり、受付も少し広がる。");
            Perk(PerkIds.SwiftStride, PerkFamily.Common, "風足", "移動とダッシュの速度が 12% 上がる。", "移動とダッシュの速度が 22% 上がる。");
            Perk(PerkIds.BossSlayer, PerkFamily.Common, "大物狩り", "使徒・聖骸へのダメージと体勢削りが 15% 増える。", "使徒・聖骸へのダメージと体勢削りが 30% 増える。");
            Perk(PerkIds.IronBody, PerkFamily.Common, "鉄身", "敵から受けるダメージが 12% 減る。", "敵から受けるダメージが 22% 減る。");
            Perk(PerkIds.SwiftCharge, PerkFamily.Common, "気迫", "覚醒ゲージの溜まりが 20% 速くなる。", "覚醒ゲージの溜まりが 40% 速くなる。");
            Perk(PerkIds.EmberBurst, PerkFamily.Common, "熾火返し", "種火を拾った時の命火回復が 25% 増える。", "種火を拾った時の命火回復が 50% 増える。");
            Perk(PerkIds.AwakeningFinale, PerkFamily.Common, "残火の覇気", "覚醒が終わった瞬間に周囲 7m へ大衝撃波を放ち敵を吹き飛ばす。", "覚醒終了時の大衝撃波の威力が 2 倍になり、命火が 15% 回復する。");
            Perk(PerkIds.FinisherMastery, PerkFamily.Common, "一閃の極意", "通常攻撃 4 段目（締めの一撃）のダメージが 25% 増える。", "通常攻撃 4 段目（締めの一撃）のダメージが 50% 増える。");
            Perk(PerkIds.StaggerCrusher, PerkFamily.Common, "体幹砕き", "ボス・精鋭の体勢を崩した時、ダウン中ダメージ +30%＆命火 10% 回復。", "ボス・精鋭の体勢を崩した時、ダウン中ダメージ +60%＆命火 10% 回復。");
            Perk(PerkIds.FeverRush, PerkFamily.Common, "疾風連撃", "熾火フィーバー中、移動と攻撃の速度がさらに 10% 上がる。", "熾火フィーバー中、移動と攻撃の速度がさらに 20% 上がる。");

            // ---------------- 金の祝福（3 枚のうち 1 枚がまれに金に置き換わる。GoldBlessingRules）
            Gold(PerkIds.GoldCrown, "熾火の冠", "熾火フィーバーの段に届く連撃数が半分になる（昂揚 10・高鳴 25・極限 50）。");
            Gold(PerkIds.GoldRebirth, "フェニックス", "命火が尽きた時、1 度だけその場で満タンに燃え上がって立ち上がり、周り 8m を焼き払う。");
            Gold(PerkIds.GoldPact, "命を燃やせ", "命火が 2 倍の速さで燃える。そのかわり与えるダメージと、倒して戻る命火が 2 倍になる。");
            Gold(PerkIds.GoldTwin, "ダブルピック", "この先の祝福は、3 枚から 2 枚選べる。");
            Gold(PerkIds.GoldenFamily, "黄金の系統", "今一番多い系統の祝福がすべて段階 2 になる。この先その系統のカードも段階 2 で手に入る。");
            Gold(PerkIds.GoldEndlessAwakening, "不滅の覚醒", "覚醒中、敵を倒すたびに覚醒時間が 0.25 秒延長される（最大 +8 秒）。");
            Gold(PerkIds.GoldTwinBlade, "双刃の誓い", "通常攻撃が当たるたび、追加の追撃斬撃（威力 45%）が発生し連撃も +1 される。");
            Gold(PerkIds.GoldEmberDesperation, "背水の熾火", "命火が 35% 以下の間、与ダメージ 1.5 倍・移動速度 1.25 倍・攻撃速度 1.15 倍になる。");
            return l;
        }
    }
}

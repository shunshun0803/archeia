using System;
using System.Collections.Generic;
using R3;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>ボスのチューニング値。BossView に [SerializeField] で持たせる。</summary>
    [Serializable]
    public struct BossSettings
    {
        [Header("体力")]
        public float MaxHp;

        [Tooltip("体幹（ひるみ値）の最大。攻撃を当てると削れ、0 でダウン")]
        public float MaxPoise;

        [Tooltip("被弾が止んでからこの秒数たつと体幹が回復し始める")]
        public float PoiseRegenDelay;

        [Tooltip("体幹の回復速度（1 秒あたり）")]
        public float PoiseRegenPerSecond;

        // --- 体勢（体幹）の溜まりにくさ（2026-11-16 試遊 4「ラストライツが 1 戦に 3〜4 回出る。1〜2 回に」）---
        // 後から足したフィールドはシーン保存済みの値が 0 になるので、0 以下は「既定（1 倍・12 秒）」として扱う。
        [Tooltip("プレイヤーの攻撃が削る体勢（体幹）の倍率。1 で従来、0.55 なら 5 割強だけ削れる（章のボスと機騎士は 0.55）。0 以下は 1。パリィの削りには掛けない")]
        public float PoiseDamageScale;

        [Tooltip("体勢の回復速度の倍率（回復が始まる遅延が過ぎた後の速さに掛ける）。0 以下は 1")]
        public float PoiseRegenMultiplier;

        [Tooltip("ダウンから起き上がった後、この秒数のあいだ体勢の削れを PostKnockdownPoiseScale 倍にする（連続ダウンを防ぐ）。0 以下は無効")]
        public float PostKnockdownSeconds;

        [Range(0f, 1f)]
        [Tooltip("ダウン明けの体勢の削れの倍率（0.5＝半分）。PostKnockdownSeconds の間だけ。0 以下は 1")]
        public float PostKnockdownPoiseScale;

        [Header("ダウン")]
        [Tooltip("ダウン中（倒れている間）のループ秒数")]
        public float KnockdownSeconds;

        [Tooltip("ダウン中に受けるダメージの倍率（大チャンス）")]
        public float KnockdownDamageMultiplier;

        [Tooltip("与えるダメージの倍率（技データ・ブレス・弾・衝撃波すべてに掛かる）。技ごとの数値を崩さずに全体の強さを上げ下げする。" +
                 "0 以下は 1（後から足したフィールドの 0 初期化対策）")]
        public float AttackPower;

        [Header("形態")]
        [Range(0f, 1f)]
        [Tooltip("HP がこの割合以下で第 2 形態へ（咆哮してから）")]
        public float Phase2Threshold;

        [Tooltip("第 1 形態の速度倍率（アニメ・移動とも）。1 より上げると全体の動きが激しくなる。0 以下は 1")]
        public float BaseSpeed;

        [Tooltip("第 2 形態の速度倍率（アニメ・移動とも）")]
        public float Phase2Speed;

        [Header("移動と間合い")]
        [Tooltip("この距離まで近づかれたら戦闘開始（咆哮）。空から登場する設定なら、この距離で呼び寄せる。0 なら近づいても始まらない（雑魚の全滅などで外から Summon する）")]
        public float EngageDistance;

        [Tooltip("歩いて近づく速さ(m/s)")]
        public float WalkSpeed;

        [Tooltip("様子見・追跡中に向き直る速さ(度/秒)")]
        public float TurnSpeed;

        [Tooltip("これより近ければ歩かず、その場で向き直るだけ")]
        public float StopDistance;

        [Header("向き直り・様子見の動き")]
        [Tooltip("プレイヤーがこの角度(度)より横・後ろに回ったら、旋回アニメ（左右 90° / 180°）で向き直る。それ以下は小さく向きを合わせるだけ")]
        public float TurnThreshold;

        [Tooltip("待機中に小さく向きを合わせる速さ(度/秒)。速いと足が滑って見えるので控えめに")]
        public float IdleTurnSpeed;

        [Range(0f, 1f)]
        [Tooltip("様子見のあと、プレイヤーの周りを横歩きで回る確率（間合いを測る＝ソウルライクのボスらしい間）")]
        public float StrafeChance;

        [Tooltip("横歩きする時間(秒)（x=最小, y=最大）")]
        public Vector2 StrafeSeconds;

        [Tooltip("横歩きの速さ(m/s)。Walk_L/R のアニメの足の速さ（2.66）に合わせると滑らない")]
        public float StrafeSpeed;

        [Tooltip("横歩きする距離の範囲(m)")]
        public Vector2 StrafeRange;

        [Header("間合いの取り直し（ステップ）")]
        [Range(0f, 1f)]
        [Tooltip("様子見のあと、プレイヤーが StepRange より近ければステップで下がる確率（0 なら使わない＝ドラゴン・大剣の武将）。" +
                 "槍の武将：懐に潜り込まれたら下がって、得意な間合いから突き直す")]
        public float StepChance;
        [Tooltip("これより近い時にステップする(m)")]
        public float StepRange;
        [Tooltip("1 回のステップで動く距離(m)")]
        public float StepDistance;
        [Tooltip("ステップの長さ(秒)。この間に StepDistance を等速で動く（クリップの進捗 StepEndPoint で終わる）")]
        public float StepSeconds;
        [Tooltip("ステップのクリップのどこで終わるか（進捗）")]
        public float StepEndPoint;
        [Tooltip("次にステップできるまで(秒)")]
        public float StepCooldown;
        [Range(0f, 1f)]
        [Tooltip("ステップの直後に、隙なしで技を出す確率（下がって間合いを作り、すぐ突く）")]
        public float StepAttackChance;
        [Range(0f, 1f)]
        [Tooltip("ステップのうち横（左右）へ跳ぶ割合（残りは後ろ）")]
        public float StepSideRatio;

        [Header("動きの大きさ（2026-10-21「ボスと機騎士はもっと動くように。攻撃での移動や間合いを取る・避ける移動を大げさに」）")]
        [Tooltip("技の踏み込み（LungeDistance）に掛ける倍率。0 以下なら 1。機騎士 1.8・大きなボス 1.4〜1.6")]
        public float LungeScale;

        // 以下は難度調整が BossView.Settings で実行時に入れる値（シーンには保存しない＝元の値は変わらない）。0 は「等倍／加算なし」。
        /// <summary>技の後の隙の倍率。0 以下は 1。</summary>
        [NonSerialized] public float RecoveryScale;
        /// <summary>技ごとのクールダウンの倍率。0 以下は 1。</summary>
        [NonSerialized] public float CooldownScale;
        /// <summary>連携確率への加算（0＝なし）。加算した時は FollowUpCap で頭打ち。</summary>
        [NonSerialized] public float FollowUpBonus;
        /// <summary>連携確率の上限（FollowUpBonus が正の時だけ使う）。</summary>
        [NonSerialized] public float FollowUpCap;
        /// <summary>ディレイ攻撃（溜め→高速振り下ろし）の追加発生率（0＝技定義どおり）。</summary>
        [NonSerialized] public float DelayBonus;
        /// <summary>遠距離から距離を詰める急接近ダッシュ倍率（0 以下は等倍）。</summary>
        [NonSerialized] public float ChaseDashScale;
        /// <summary>攻撃後の硬直明けに、至近距離のプレイヤーからステップで距離を取る確率（0＝無し）。</summary>
        [NonSerialized] public float PostAttackRetreatChance;
        [Tooltip("プレイヤーが振りかぶった瞬間、DodgeRange 以内なら、この確率でステップ（StepDistance）で跳んで避ける。0 で避けない。" +
                 "様子見・横歩き・追う間だけ（技の後の隙には避けない＝反撃のご褒美は残す）")]
        public float DodgeChance;
        public float DodgeRange;
        [Tooltip("踏み込みの最低の距離(m)。技データで踏み込み 0 の技も、振りかぶりから当たるまでの間にこれだけ前へ出る（0 なら付けない）")]
        public float MinLunge;
        [Tooltip("プレイヤーが近い時でも、踏み込みの最大のこの割合は必ず前へ出る（0 以下なら 0.3）。大きいほど体ごとぶつかって押し込む")]
        public float LungeMinRatio;

        [Header("被弾の反応（機騎士、2026-10-27「同じ絵が続く」）")]
        [Tooltip("一撃のダメージがこれ以上ならのけぞる（強攻撃・技・吹き飛ばす一撃は威力に関係なくのけぞる）。0 ならのけぞらない（大きなボス）")]
        public float FlinchDamage;
        [Tooltip("のけぞった後、次にのけぞれるまで(秒)＝ハメ防止")]
        public float FlinchCooldown;
        [Tooltip("のけぞりで押し戻される距離(m)。重い一撃はこの 1.6 倍")]
        public float FlinchPush;

        [Header("霧隠れ（第 3 章の暗殺者の武将）")]
        [Range(0f, 1f)]
        [Tooltip("様子見のあと、霧に紛れて消え、プレイヤーの背後に現れて斬る確率（0 なら使わない）")]
        public float VanishChance;
        [Tooltip("霧隠れを使うプレイヤーとの距離(m)（x 以上 y 以下）")]
        public Vector2 VanishRange;
        [Tooltip("次に霧隠れできるまで(秒)")]
        public float VanishCooldown;
        [Tooltip("消えている時間(秒)。消える動き（VanishOutSeconds）のあと、この間は姿も食らい判定も無い")]
        public float VanishSeconds;
        [Tooltip("消える動き（後ろへ跳ぶ）の長さ(秒)")]
        public float VanishOutSeconds;
        [Tooltip("現れる位置＝プレイヤーの背後この距離(m)")]
        public float VanishBehindDistance;
        [Tooltip("現れた瞬間に出す技（技データの番号。重み 0 にしておけば霧隠れ専用の技になる）")]
        public int VanishAttack;

        [Header("構え（第 4 章の刀の武将）")]
        [Range(0f, 1f)]
        [Tooltip("様子見のあと、刀を納めて居合の構えに入る確率（0 なら使わない）。構えに斬りかかると居合で返される")]
        public float StanceChance;
        [Tooltip("構えに入るプレイヤーとの距離(m)（x 以上 y 以下）")]
        public Vector2 StanceRange;
        [Tooltip("構えている時間(秒)。斬りかかられなければ、時間切れで踏み込みの居合（StanceReleaseAttack）")]
        public float StanceSeconds;
        [Tooltip("次に構えられるまで(秒)")]
        public float StanceCooldown;
        [Tooltip("構えに斬りかかられた瞬間に出す返しの居合（技データの番号。重み 0 で構え専用）。-1 なら返さない")]
        public int StanceCounterAttack;
        [Tooltip("構えの時間切れで出す踏み込みの居合（技データの番号）。-1 なら様子見へ")]
        public int StanceReleaseAttack;
        [Range(0f, 1f)]
        [Tooltip("構えの最中に受けたダメージの倍率（刀で受け流す。体幹は削れない）")]
        public float StanceDamageScale;

        [Header("霧への大跳躍（第 3 章のカエル）")]
        [Range(0f, 1f)]
        [Tooltip("様子見のあと、高く跳んで霧の中へ消え、プレイヤーのいた所へ落ちてくる確率（0 なら使わない）")]
        public float LeapChance;
        [Tooltip("この形態から跳ぶ（1＝最初から、2＝第 2 形態から）")]
        public int LeapPhase;
        [Tooltip("次に跳べるまで(秒)")]
        public float LeapCooldown;
        [Tooltip("続けて跳ぶ回数（第 2 形態。1 回目に着地したらすぐ次を跳ぶ）")]
        public int LeapChain;
        [Tooltip("踏み切りのクリップのどこで地面を離れるか（進捗）")]
        public float LeapTakeOffPoint;
        [Tooltip("跳び上がる高さ(m)。霧の上（雲海 9m）より高い所＝下からは見えない")]
        public float LeapAltitude;
        [Tooltip("上がる秒数")]
        public float LeapRiseSeconds;
        [Tooltip("霧の上で姿を消している秒数（この間に着地点の予告が地面に出る）")]
        public float LeapHangSeconds;
        [Tooltip("落ちてくる秒数")]
        public float LeapFallSeconds;
        [Tooltip("着地の衝撃波のダメージと半径(m)")]
        public float LeapDamage;
        public float LeapBlastRadius;
        [Tooltip("着地の後の隙(秒)")]
        public float LeapRecoverySeconds;

        [Header("頭脳（ビヘイビアツリー＋点数づけ）")]
        [Tooltip("技の選び方。None は今までどおり（重み付きランダム）。Frog はプレイヤーの行動（回復・ガード・回避・空振り・距離）を読んで選ぶ（Brain/FrogBrain）")]
        public BossBrainKind Brain;

        [Header("殻（カニ）")]
        [Tooltip("攻撃してきた相手がボスの正面からこの角度(度)以内なら殻で受ける（0 なら殻なし）")]
        public float ShellHalfAngle;
        [Tooltip("殻で受けた時の HP ダメージの倍率（体幹は全部削れる）")]
        public float ShellDamageScale;

        [Header("電撃の輪（カニの第 2 形態）")]
        [Tooltip("この形態以上で、地面を叩く一撃（GroundImpact）から水面を伝う電撃の輪が広がる（0 なら出ない）")]
        public int ElectricRingPhase;
        [Tooltip("電撃の輪のダメージ（地面に立っている時だけ。跳んでいれば当たらない）")]
        public float ElectricRingDamage;
        [Tooltip("電撃の輪が広がる速さ(m/s)と最大の半径(m)")]
        public float ElectricRingSpeed;
        public float ElectricRingRadius;
        [Tooltip("電撃の輪の幅(m)。輪の線からこの半分以内にいると当たる")]
        public float ElectricRingWidth;

        [Header("潮柱（港の武将）")]
        [Tooltip("潮柱 1 本のダメージ・半径(m)・予告が出てから噴くまで(秒)")]
        public float GeyserDamage;
        public float GeyserRadius;
        public float GeyserWarning;
        [Tooltip("登場の着地で足元を囲む潮柱の輪の 1 周の本数（0 なら出ない）＝海が割れて降り立つ")]
        public int EntranceGeysers;

        [Header("連携")]
        [Range(0f, 1f)]
        [Tooltip("技の終わりに連携技へつなぐ確率（第 1 形態）")]
        public float FollowUpChance;

        [Range(0f, 1f)]
        [Tooltip("第 2 形態で連携の確率に足す値")]
        public float Phase2FollowUpBonus;

        [Tooltip("1 回の攻撃から何回まで連携するか")]
        public int MaxFollowUps;

        [Tooltip("様子見の時間(秒)（x=最小, y=最大 のランダム）。第 2 形態では半分")]
        public Vector2 ObserveSeconds;

        [Tooltip("安全弁：ステートの進捗が取れない誤設定でも、この秒数で必ず次へ進む")]
        public float MaxStateSeconds;

        [Header("登場（空から降りてくる）")]
        [Tooltip("ON なら最初は姿を隠して上空に待機し、呼ばれたら降りてきて着地→咆哮で戦闘開始。OFF なら最初からその場で眠っている")]
        public bool EntranceFromSky;

        [Tooltip("登場前に待機する高さ(m)")]
        public float EntranceAltitude;

        [Tooltip("上空から着地まで降りてくる秒数")]
        public float EntranceSeconds;

        [Range(0f, 1f)]
        [Tooltip("咆哮クリップのこの進捗で「声が出る」（画面の揺れ・ブラーのタイミング）")]
        public float RoarPeakPoint;

        [Tooltip("中ボス（武将）用：拠点をこの数だけ制圧し、プレイヤーが近く（SummonRadius 以内）にいたら呼び寄せる。0 なら使わない（ボス部屋・EngageDistance で呼ぶ）")]
        public int SummonOnBasesCaptured;

        [Tooltip("SummonOnBasesCaptured で呼ぶ時、プレイヤーが最初の位置からこの距離(m)以内にいること（遠くの灯火台にいる間に降りてこないように）")]
        public float SummonRadius;

        [Tooltip("SummonOnBasesCaptured の中ボスを、最後に制圧した拠点の近くへ降ろす（プレイヤーが最初の位置から遠い時）。" +
                 "第 5 章の機騎士は中庭で待っていて、2 つ目の拠点が砲台・船渠だと一度も現れなかった（2026-11-27）")]
        public bool SummonAtCapturedBase;

        [Tooltip("ON ならボス部屋に入っても自動で登場せず、外部の合図（2 連戦の前座撃破など）で Summon されるのを待つ")]
        public bool WaitForExternalSummon;

        [Tooltip("ON なら撃破してもボス部屋の霧の門を解かない（2 連戦の前座ボス用）")]
        public bool KeepArenaSealedOnDeath;

        [Header("飛行（第 2 形態）")]
        [Range(0f, 1f)]
        [Tooltip("様子見のあとに飛び立つ確率（第 2 形態・クールダウン明けのみ）。0 なら飛ばない")]
        public float FlightChance;

        [Tooltip("着地してから次に飛べるまでの秒数")]
        public float FlightCooldown;

        [Tooltip("スクリプトで持ち上げる高さ(m)。飛行アニメ自体も体を 1〜3m 持ち上げるので、その上に足す")]
        public float FlightAltitude;

        [Tooltip("1 回の飛行で撃つ弾の斉射回数")]
        public int VolleysPerFlight;

        [Tooltip("1 回の斉射で撃つ弾の数")]
        public int ShotsPerVolley;

        [Tooltip("斉射と斉射の間の滞空時間(秒)。旋回飛行が 0 のときだけ使う")]
        public float AirHoverSeconds;

        [Tooltip("空中の行動の合間に、プレイヤーの周りを旋回飛行する速さ(m/s)。0 ならその場で滞空")]
        public float AirCircleSpeed;

        [Tooltip("旋回飛行の半径(m)（プレイヤーからの距離をこの辺りに保つ）")]
        public float AirCircleRadius;

        [Tooltip("旋回飛行の時間(秒)（x=最小, y=最大）")]
        public Vector2 AirCircleSeconds;

        [Tooltip("1 回の飛行で行う低空の急襲（プレイヤーの上をかすめて爪で薙ぐ）の回数")]
        public int AirSwoops;

        [Tooltip("急襲の速さ(m/s)")]
        public float SwoopSpeed;

        [Tooltip("急襲でかすめる高さ(m)")]
        public float SwoopAltitude;

        [Tooltip("急襲のダメージ")]
        public float SwoopDamage;

        [Tooltip("1 回の飛行で行う空中ブレス（地面を薙ぎ払う）の回数")]
        public int AirBreaths;

        [Tooltip("ブレス 1 区間のダメージ（ブレスは 3 区間に分かれていて、浴び続けると 3 回当たる）")]
        public float BreathDamage;

        [Tooltip("急降下の速さ(m/s)")]
        public float DiveSpeed;

        [Tooltip("急降下をやめて着地に入る距離(m)（プレイヤーとの水平距離）")]
        public float DiveEndDistance;

        [Tooltip("安全弁：急降下の最長秒数")]
        public float DiveMaxSeconds;

        [Range(0f, 1f)]
        [Tooltip("着地クリップのこの進捗で地面を叩く（衝撃波の発生）")]
        public float LandingImpactPoint;

        [Tooltip("着地後の隙(秒)。飛行フェーズを避けきったご褒美の大きな反撃チャンス")]
        public float LandingRecoverySeconds;

        [Header("エネルギー弾・着地の衝撃波")]
        public float ProjectileDamage;
        public float ProjectileSpeed;
        [Tooltip("弾の爆発半径(m)")]
        public float ProjectileBlastRadius;
        public float LandingDamage;
        [Tooltip("着地の衝撃波の半径(m)")]
        public float LandingBlastRadius;

        [Header("最初の咆哮の衝撃波")]
        [Tooltip("登場時の咆哮で足元から広がる衝撃波のダメージ（0 で見た目だけ）。回避の無敵で抜けるかガードで受ける")]
        public float RoarDamage;
        [Tooltip("咆哮の衝撃波の半径(m)")]
        public float RoarBlastRadius;

        public static BossSettings Default => new BossSettings
        {
            MaxHp = 1000f,                // プレイヤーの 4 段コンボ(約 52)で 19 セット強＝数分の戦い
            MaxPoise = 120f,
            PoiseRegenDelay = 2f, // 2026-11-15 試遊：体幹の回復が始まるまで 3 → 2 秒
            PoiseRegenPerSecond = 12f,
            KnockdownSeconds = 3f,
            KnockdownDamageMultiplier = 1.5f,
            AttackPower = 1.2f,           // 無双フェイズを楽にした分、ボスは少し重く（2026-09-30 の調整）
            Phase2Threshold = 0.5f,
            BaseSpeed = 1.2f,
            Phase2Speed = 1.35f,
            EngageDistance = 22f,
            WalkSpeed = 2.78f,       // Walk_F の接地した足の速さ（実測）に合わせる＝足が滑らない
            TurnSpeed = 90f,
            StopDistance = 4f,
            ObserveSeconds = new Vector2(0.25f, 0.65f), // 様子見は短く＝手数が多い
            MaxStateSeconds = 8f,
            TurnThreshold = 45f,
            IdleTurnSpeed = 60f,
            StrafeChance = 0.25f,
            StrafeSeconds = new Vector2(1.2f, 2.4f),
            StrafeSpeed = 2.66f,     // Walk_L/R の接地した足の速さ（実測）
            StrafeRange = new Vector2(5f, 13f),
            StepChance = 0f,         // ドラゴンは使わない（槍の武将だけ）
            StepRange = 3f,
            StepDistance = 3.5f,
            StepSeconds = 0.45f,
            StepEndPoint = 0.75f,
            StepCooldown = 3f,
            StepAttackChance = 0.6f,
            StepSideRatio = 0.35f,
            LungeScale = 1f,
            DodgeChance = 0f,
            DodgeRange = 4f,
            VanishChance = 0f,       // 暗殺者の武将だけ
            VanishRange = new Vector2(2f, 14f),
            VanishCooldown = 8f,
            VanishSeconds = 1.2f,
            VanishOutSeconds = 0.3f,
            VanishBehindDistance = 2.4f,
            VanishAttack = -1,
            StanceChance = 0f,       // 刀の武将だけ
            StanceRange = new Vector2(2f, 9f),
            StanceSeconds = 2.2f,
            StanceCooldown = 9f,
            StanceCounterAttack = -1,
            StanceReleaseAttack = -1,
            StanceDamageScale = 0.15f,
            LeapChance = 0f,         // カエルだけ
            LeapPhase = 1,
            LeapCooldown = 9f,
            LeapChain = 1,
            LeapTakeOffPoint = 0.8f,
            LeapAltitude = 20f,
            LeapRiseSeconds = 0.5f,
            LeapHangSeconds = 1.4f,
            LeapFallSeconds = 0.4f,
            LeapDamage = 26f,
            LeapBlastRadius = 6f,
            LeapRecoverySeconds = 1.6f,
            ShellHalfAngle = 0f,     // ドラゴン・武将は殻なし
            ShellDamageScale = 0.2f,
            ElectricRingPhase = 0,   // 電撃の輪はカニだけ
            ElectricRingDamage = 14f,
            ElectricRingSpeed = 9f,
            ElectricRingRadius = 14f,
            ElectricRingWidth = 1.4f,
            GeyserDamage = 14f,
            GeyserRadius = 1.7f,
            GeyserWarning = 0.6f,
            EntranceGeysers = 0,     // 登場の潮柱は港の武将だけ
            FollowUpChance = 0.5f,
            Phase2FollowUpBonus = 0.25f,
            MaxFollowUps = 2,

            EntranceFromSky = true,
            EntranceAltitude = 25f,
            EntranceSeconds = 2.5f,
            RoarPeakPoint = 0.3f,

            FlightChance = 0.35f,
            FlightCooldown = 20f,
            FlightAltitude = 6f,      // 飛び立ちの跳躍の頂点(アニメで 10.6m)から降りてきて、この高さで滞空
            VolleysPerFlight = 2,
            ShotsPerVolley = 3,
            AirHoverSeconds = 0.8f,
            AirCircleSpeed = 9f,
            AirCircleRadius = 14f,
            AirCircleSeconds = new Vector2(1.4f, 2.4f),
            AirSwoops = 1,
            SwoopSpeed = 17f,
            SwoopAltitude = 0.8f,
            SwoopDamage = 22f,
            AirBreaths = 1,
            BreathDamage = 12f,
            DiveSpeed = 12f,
            DiveEndDistance = 3.5f,
            DiveMaxSeconds = 3f,
            LandingImpactPoint = 0.35f,
            LandingRecoverySeconds = 2.5f,   // 通常の技の隙(0.7〜1.4)より長い＝大チャンス
            ProjectileDamage = 18f,
            ProjectileSpeed = 18f,
            ProjectileBlastRadius = 2.5f,
            LandingDamage = 28f,
            LandingBlastRadius = 6f,
            RoarDamage = 15f,
            RoarBlastRadius = 9f,  // 拡大率 1 のとき。シーンのドラゴン（1.25 倍）は 11m
        };
    }

    /// <summary>ボスの状態。</summary>
    public enum BossState
    {
        Hidden,         // 登場前：姿を隠して上空で待機（空から登場する設定のとき）
        Arrive,         // 登場：上空から降りてくる
        Dormant,        // 眠っている（まだ戦闘前）
        Intro,          // 戦闘開始の咆哮
        Observe,        // 様子見（向き直りながら次の行動を考える）
        Turn,           // 旋回アニメで向き直る（左右 90° / 180°）
        Strafe,         // プレイヤーの周りを横歩きで回る（間合いを測る）
        Step,           // 後ろ・横へ素早く跳んで間合いを取り直す（槍の武将）
        Chase,          // 歩いて近づく
        Attack,         // 技の最中
        Recover,        // 技の後の隙（反撃のチャンス）
        KnockdownStart, // ダウン：倒れ込み
        KnockdownLoop,  // ダウン：倒れている
        KnockdownEnd,   // ダウン：起き上がり
        PhaseShift,     // 第 2 形態への咆哮
        TakeOff,        // 飛び立ち
        AirHover,       // 滞空（プレイヤーの方を向いて次の斉射を待つ）
        AirAttack,      // 空中からエネルギー弾を斉射
        Swoop,          // 低空でプレイヤーの上をかすめて爪で薙ぐ（急襲）
        AirBreath,      // 空中から地面をブレスで薙ぎ払う
        Dive,           // プレイヤーめがけて急降下
        Landing,        // 着地（衝撃波）
        Vanish,         // 霧隠れ：後ろへ跳んで霧に消え、プレイヤーの背後に現れて斬る（暗殺者の武将）
        Stance,         // 居合の構え：斬りかかられたら返しの居合、時間切れなら踏み込みの居合（刀の武将）
        Leap,           // 霧への大跳躍：高く跳んで霧の上へ消え、プレイヤーのいた所へ落ちてくる（カエル）
        Grab,           // 拘束：捕まえたプレイヤーを締め上げる（ヘビ）。プレイヤーが離されたら隙へ
        Dead,           // 撃破
    }

    /// <summary>ボスが毎フレーム受け取る「状況」。View と Presenter が集めて渡す。</summary>
    public readonly struct BossSenses
    {
        /// <summary>ボス→プレイヤーの水平距離(m)。</summary>
        public readonly float Distance;

        /// <summary>ボスの正面からプレイヤーまでの角度(度, 0..180)。</summary>
        public readonly float AbsAngle;

        /// <summary>今再生すべきステートのクリップ進捗(0..1)。遷移中・未入場は -1。</summary>
        public readonly float StateNormalizedTime;

        /// <summary>ボスの正面からプレイヤーまでの左右つきの角度(度, -180..180)。＋が右。旋回・横歩きの向きに使う。</summary>
        public readonly float SignedAngle;

        /// <summary>プレイヤーの行動の要約（PlayerActivity.Read）。頭脳を持つボスだけが使う。無い場面では Known=false。</summary>
        public readonly TinkerTinker.Combat.PlayerRead Player;

        public BossSenses(float distance, float absAngle, float stateNormalizedTime, float signedAngle = float.NaN,
                          TinkerTinker.Combat.PlayerRead player = default)
        {
            Player = player;
            Distance = distance;
            AbsAngle = absAngle;
            StateNormalizedTime = stateNormalizedTime;
            SignedAngle = float.IsNaN(signedAngle) ? absAngle : signedAngle;
        }
    }

    /// <summary>
    /// ボスの頭脳（純粋 C#）。状態遷移・技の選択・HP / 体幹 / 形態を持つ。Unity の物理やアニメには触らない。
    ///
    /// 【出力】毎フレーム Tick の後、Presenter が次を読んで View に反映する：
    ///  ・<see cref="Animation"/>（再生すべきステート名）と <see cref="AnimationSerial"/>（同じ名前でも再生し直す合図）
    ///  ・<see cref="MoveSpeed"/>（前進の速さ m/s）と <see cref="TurnSpeed"/>（プレイヤーへ向き直る速さ 度/s。0 なら固定）
    ///  ・<see cref="ActiveHits"/>（今フレーム当たり判定を出す部位とダメージ）と <see cref="AttackSerial"/>（多段防止の一振り番号）
    ///  ・<see cref="AnimationSpeed"/>（第 2 形態で速くなる）
    ///
    /// 【ソウルライクの流れ】様子見 → 技の選択（距離・角度）→ 予備動作中だけ向き直る → 攻撃 → 隙 → 様子見…
    /// 体幹を削りきるとダウン（攻撃中でも中断）。HP が閾値以下になると、次の区切りで咆哮して第 2 形態へ。
    /// </summary>
    public sealed class BossModel : IDisposable
    {
        // ステート名（BossDragon.controller のステート名と一致させる）。
        public const string AnimIdle = "Idle1";
        public const string AnimWalk = "Walk_F";
        public const string AnimRoar = "Roar";
        public const string AnimKnockStart = "KnockOutStart";
        public const string AnimKnockLoop = "KnockOutLoop";
        public const string AnimKnockEnd = "KnockOutEnd";
        public const string AnimDeath = "Death1";
        /// <summary>パリィされてよろける（ドラゴン＝GetHit_F、武将＝GreatSword_Hit_Knockback）。</summary>
        public const string AnimStagger = "Staggered";
        public const string AnimTakeOff = "TransitionIdle1ToFlying";
        public const string AnimHover = "FlyingIdle2";
        public const string AnimFly = "Flying";
        public const string AnimAirRoar = "Flying_Roar";
        public const string AnimLanding = "TransitionFlyingToIdle1";
        public const string AnimTurnL = "TurnL90";
        public const string AnimTurnR = "TurnR90";
        public const string AnimTurn180 = "Turn180";
        public const string AnimStrafeL = "Walk_L";
        public const string AnimStrafeR = "Walk_R";
        public const string AnimStepB = "Step_B";
        public const string AnimStepL = "Step_L";
        public const string AnimStepR = "Step_R";
        /// <summary>霧隠れの消える動き（暗殺者＝後ろへ跳ぶ Evade_B）。</summary>
        public const string AnimVanish = "Vanish";
        /// <summary>居合の構え（刀の武将＝刀を鞘に納めて腰を落とす）。</summary>
        public const string AnimStance = "Stance";
        /// <summary>大跳躍の踏み切り・宙・着地（カエル＝JumpStart / JumpLoop / JumpEnd）。</summary>
        public const string AnimLeapStart = "LeapStart";
        public const string AnimLeapAir = "LeapAir";
        public const string AnimLeapLand = "LeapLand";

        /// <summary>既定のクロスフェード(秒)。短いと切り替わりがカクっと見えるので、巨体らしく少し長め。</summary>
        const float DefaultFade = 0.3f;

        /// <summary>旋回アニメの再生倍率（見た目だけ）。</summary>
        const float TurnPlaybackSpeed = 1.8f;

        /// <summary>
        /// 飛び立ちクリップ（4 秒）の再生倍率。速めると地上→空中が慌ただしく見えたので、形態の速度倍率を少し打ち消す程度に。
        /// </summary>
        const float TakeOffPlaybackSpeed = 1f;

        /// <summary>空に上がってすぐ攻撃すると「地上から空中攻撃へ一気につながる」ように見えたので、まずこの秒数その場で滞空して見下ろす。</summary>
        const float AirIntroHoverSeconds = 1.2f;

        /// <summary>
        /// スクリプトで持ち上げている高さ(m)。View はこれを地面の高さに足してボスを置く。
        /// 目標の高さへ一定の速さで近づける（飛び立ちで上がり、急降下・撃破で下がる）。
        /// </summary>
        public float CurrentAltitude { get; private set; }

        /// <summary>弾を 1 発撃つたびに増える番号。Presenter はこの変化で弾を発射する。</summary>
        public int ProjectileSerial { get; private set; }

        /// <summary>咆哮の「声が出た」瞬間ごとに増える番号（戦闘開始・形態変化）。Presenter はこの変化で揺れ・画面演出を出す。</summary>
        public int RoarSerial { get; private set; }

        /// <summary>姿を隠している（登場前）か。View は描画と食らい判定を切る。</summary>
        public bool IsHidden => _state.Value == BossState.Hidden;

        /// <summary>霧隠れで消えている最中か（姿・食らい判定・ロックオン・押し合い無し。体力バーは出したまま）。</summary>
        public bool IsVanished => (_state.Value == BossState.Vanish && _vanishHidden) || (_state.Value == BossState.Leap && _leapStage == 2);

        /// <summary>大跳躍で霧の上へ消えた瞬間に増える番号。Presenter はこの時のプレイヤーの位置を着地点にして予告を出す。</summary>
        public int LeapAimSerial { get; private set; }
        /// <summary>大跳躍で落ち始める瞬間に増える番号。Presenter は着地点の真上へ移す。</summary>
        public int LeapDropSerial { get; private set; }
        /// <summary>大跳躍の着地（衝撃波）ごとに増える番号。</summary>
        public int LeapImpactSerial { get; private set; }
        /// <summary>大跳躍で消えている＋落ちてくる時間(秒)＝着地点の予告を出しておく長さ。</summary>
        public float LeapWarningSeconds => _settings.LeapHangSeconds + _settings.LeapFallSeconds;

        /// <summary>霧隠れから現れる瞬間ごとに増える番号。Presenter はこの変化でプレイヤーの背後へ移す。</summary>
        public int ReappearSerial { get; private set; }

        /// <summary>着地で地面を叩くたびに増える番号。Presenter はこの変化で衝撃波を出す。</summary>
        public int LandingSerial { get; private set; }

        /// <summary>空を飛んでいる最中か（押し合いをしない・体幹が削れない）。</summary>
        public bool IsAirborne =>
            _state.Value == BossState.TakeOff || _state.Value == BossState.AirHover ||
            _state.Value == BossState.AirAttack || _state.Value == BossState.Dive ||
            _state.Value == BossState.Swoop || _state.Value == BossState.AirBreath ||
            _state.Value == BossState.Arrive || (_state.Value == BossState.Leap && _leapStage >= 1 && _leapStage <= 3);

        public ReadOnlyReactiveProperty<BossState> State => _state;
        public ReadOnlyReactiveProperty<float> Hp => _hp;
        public ReadOnlyReactiveProperty<float> Poise => _poise;
        public ReadOnlyReactiveProperty<int> Phase => _phase;

        /// <summary>再生すべき Animator のステート名。</summary>
        public string Animation { get; private set; } = AnimIdle;

        /// <summary>再生要求の通し番号。同じ技を 2 回続けても再生し直せるよう、要求のたびに増える。</summary>
        public int AnimationSerial { get; private set; }

        /// <summary>今フレームの前進速度(m/s)。</summary>
        public float MoveSpeed { get; private set; }

        /// <summary>今フレームの向き直りの速さ(度/s)。0 なら向きを変えない。</summary>
        public float TurnSpeed { get; private set; }

        /// <summary>アニメ・移動の速度倍率（第 2 形態で上がる）。</summary>
        float PhaseSpeed => _phase.Value >= 2 ? _settings.Phase2Speed : (_settings.BaseSpeed > 0f ? _settings.BaseSpeed : 1f);
        public float AnimationSpeed => PhaseSpeed * SlowSpeedScale;

        float _slowRemaining;
        float _slowScale = 1f;
        public bool IsSlowed => _slowRemaining > 0f && _state.Value != BossState.Dead;
        public float SlowSpeedScale => IsSlowed ? _slowScale : 1f;

        /// <summary>当て直しで効果を最後の命中から延長する。倍率を重ね掛けしない。</summary>
        public void ApplySlow(float seconds, float speedScale)
        {
            if (seconds <= 0f || speedScale <= 0f || speedScale >= 1f || IsHidden || _state.Value == BossState.Dead) return;
            _slowRemaining = Mathf.Max(_slowRemaining, seconds);
            _slowScale = speedScale;
        }

        /// <summary>今再生を要求したアニメへのクロスフェード時間(秒)。動作ごとに変える（旋回の終わりは 0＝姿勢がそのままつながる）。</summary>
        public float AnimationFade { get; private set; } = DefaultFade;

        /// <summary>
        /// アニメの再生速度に掛ける今フレームの倍率（ディレイ攻撃の「溜め」で遅く、振り出しで速く）。
        /// 時間の計算（隙の長さなど）には影響しない見た目だけの倍率。
        /// </summary>
        public float AnimationSpeedScale { get; private set; } = 1f;

        /// <summary>
        /// 今フレーム、ボスの向きに一気に足す角度(度)。旋回アニメは骨格ごと 90° / 180° 回るので、
        /// 終わった瞬間にその分だけ本体の向きを回し、同時に待機アニメへ切り替える（見た目は動かず、向きだけ確定する）。
        /// </summary>
        public float TurnCommitDegrees { get; private set; }

        /// <summary>今フレームの横移動の速さ(m/s)。＋が右。横歩き中だけ。</summary>
        public float StrafeSpeed { get; private set; }

        /// <summary>
        /// 向き直りの目標：プレイヤーを正面から何度の方向に置きたいか（＋が右）。NaN なら「プレイヤーを正面に」。
        /// 旋回飛行では ±90° 付近（プレイヤーを横に見ながら周りを回る）。
        /// </summary>
        public float DesiredPlayerAngle { get; private set; } = float.NaN;

        /// <summary>ブレスをどれだけプレイヤーへ向けるか（0=頭の向きのまま / 1=プレイヤーへ）。空中は地面を狙うので強め。</summary>
        public float BreathAimWeight { get; private set; }

        /// <summary>飛び立ちで地面を蹴った瞬間に増える番号（砂煙の衝撃波・揺れの合図）。</summary>
        public int TakeOffSerial { get; private set; }

        /// <summary>ディレイ攻撃の「溜め」が始まった瞬間に増える番号（目が光る予告の合図）。</summary>
        public int TelegraphSerial { get; private set; }

        // ---------------------------------------------------------------- 読みやすい予備動作と、フェイント（2026-10-29、TASKS.md C）
        // 研究室の指摘「ボスの挙動」：技の出だしが見分けにくく（いつ当たるかが分からない）、一度見た技は同じ間合い・同じ間で来るだけだった。
        //   ①光り（Glint）：どの技も、最初の当たり区間が開く GlintLeadSeconds 前に、当てる部位が一瞬光る＝回避・パリィの合図。
        //     ディレイ攻撃の溜めの間は光らず、溜めを放つ直前に光る（溜めで焦らして、光ったら来る）。
        //   ②フェイント：振りかぶりの途中で技を止めて、別の技へ切り替える（最初の構えを見て早めに避けると、本命が後から来る）。
        //     機騎士は常に、大きなボスは第 2 形態から。フェイントした技は光らない（光らない振りかぶり＝見せかけ）。

        /// <summary>当てる部位が光った回数（Presenter が GlintPart の位置に光芒を出す）。</summary>
        public int GlintSerial { get; private set; }
        /// <summary>光った技の当てる部位（最初の当たり区間の部位名）。</summary>
        public string GlintPart { get; private set; }

        /// <summary>
        /// 予告の扇・光の玉に使う：今の技の最初の当たり区間が開くまでの実時間（秒）。予告できない時（フェイント予定・ディレイの溜め・
        /// 当たり区間の後・技の外）は -1。技の状態（BossState.Attack）の間だけ意味がある。
        /// </summary>
        public float FirstHitIn { get; private set; } = -1f;
        /// <summary>最初の当たり区間の部位名（予告を出す場所を決める。"Breath" なら口）。</summary>
        public string FirstHitPart { get; private set; }

        /// <summary>
        /// 光ってから当たり区間が開くまでの実時間（秒）。人が見て反応できる長さ。
        /// 2026-12-06 試遊「ヴァルガ・アルケイオンはいつ当たるか分からない」：撮影で光→当たりが 0.2〜0.4 秒しかなく、
        /// 赤い画面に赤い光で見落としていた。0.32→0.45 秒に延ばす（人の単純反応 0.2〜0.25 秒＋回避の入力の余裕）。全ボス共通。
        /// </summary>
        public const float GlintLeadSeconds = 0.45f;
        /// <summary>フェイントの確率：機騎士（のけぞる＝人型）と、大きなボスの第 2 形態。</summary>
        public const float KnightFeintChance = 0.28f, BossPhase2FeintChance = 0.26f, BossPhase1FeintChance = 0.12f;
        /// <summary>振りかぶり（向き直る区間 TrackUntil）のどこで止めるか。</summary>
        const float FeintPoint = 0.6f;

        bool _glintFired;
        bool _feintPlanned;

        /// <summary>今の技がフェイント（途中で止めて別の技へ切り替える）か。テスト用。</summary>
        public bool IsFeintPlanned => _feintPlanned;

        /// <summary>今の技の最初の当たり区間の始まりと、その部位（当たり区間が無ければ -1）。</summary>
        static float FirstHit(BossAttackDefinition def, out string part)
        {
            float first = -1f;
            part = null;
            if (def.Hits == null) return first;
            foreach (var h in def.Hits)
                if (first < 0f || h.Window.x < first) { first = h.Window.x; part = h.Part; }
            return first;
        }

        /// <summary>
        /// 地面を叩く当たり区間（BossHitWindow.GroundImpact）が開いた瞬間に増える番号と、その部位名。
        /// Presenter はこの変化で、部位の足元に衝撃波と揺れを出す。
        /// </summary>
        public int ImpactSerial { get; private set; }
        public string ImpactPart { get; private set; } = "";

        /// <summary>今フレーム有効な当たり判定（部位とダメージ）。</summary>
        public IReadOnlyList<BossHitWindow> ActiveHits => _activeHits;

        /// <summary>技の通し番号（技を出すたびに増える）。攻撃側の多段ヒット防止（HitRegistry）の「一振り」に使う。</summary>
        public int AttackSerial { get; private set; }

        /// <summary>
        /// 多段ヒット防止に使う「一振り」の番号。技の番号(AttackSerial)と当たり区間の番号を組み合わせる。
        /// 噛みつき→尻尾のように 1 つの技に区間が 2 つある連携では、区間ごとに別の「一振り」として当てられる。
        /// </summary>
        public int HitSwingId => AttackSerial * 16 + Mathf.Max(0, _activeWindowIndex);

        /// <summary>今出している技の番号（技以外は -1）。</summary>
        public int CurrentAttackIndex { get; private set; } = -1;

        /// <summary>今の技がガード不能か（頭脳が「固いガードを崩す」時に付ける）。Presenter が HitInfo.Unblockable に写す。</summary>
        public bool CurrentAttackUnblockable { get; private set; }

        /// <summary>頭脳が最後に決めた理由（デバッグ表示・ログ用。頭脳を持たないボスは空）。</summary>
        public string BrainReason { get; private set; } = "";

        /// <summary>頭脳へ渡す材料を組み立てる（毎フレーム・決める時）。</summary>
        BossBrainInput BrainInput(in BossSenses senses)
        {
            bool canLeap = _settings.LeapChance > 0f && _phase.Value >= Mathf.Max(1, _settings.LeapPhase) && _leapCooldown <= 0f;
            bool canTakeOff = _phase.Value >= 2 && _settings.FlightChance > 0f && _flightCooldown <= 0f;
            bool canVanish = _settings.VanishChance > 0f && _vanishCooldown <= 0f
                             && senses.Distance >= _settings.VanishRange.x && senses.Distance <= _settings.VanishRange.y;
            bool canStep = _settings.StepChance > 0f && _stepCooldown <= 0f && senses.Distance < _settings.StepRange;
            bool canStance = CanStance(senses);
            float maxHp = Mathf.Max(1f, _settings.MaxHp);
            return new BossBrainInput(senses.Distance, senses.AbsAngle, senses.Player, _phase.Value, _hp.Value / maxHp,
                                      _recentDamage / maxHp, canLeap, _lastWasStrafe, _lastAttackIndex, _attacks, _cooldowns, _random,
                                      canTakeOff, canVanish, canStep, canStance);
        }

        /// <summary>様子見・横歩き・追う途中で、頭脳が見逃せない隙に割り込むか。</summary>
        bool TryBrainInterrupt(in BossSenses senses)
        {
            if (_brain == null) return false;
            return ExecuteIntent(_brain.Interrupt(BrainInput(senses)), senses);
        }

        /// <summary>頭脳の決めた行動を体（状態遷移）で実行する。実行できなければ false（今までの決まりへ）。</summary>
        bool ExecuteIntent(in BossIntent intent, in BossSenses senses)
        {
            switch (intent.Kind)
            {
                case BossIntentKind.Attack:
                    if (intent.AttackIndex < 0 || intent.AttackIndex >= _attacks.Count) return false;
                    _lastWasStrafe = false;
                    _followUpsLeft = Mathf.Max(0, _settings.MaxFollowUps);
                    StartAttack(intent.AttackIndex, 0.2f, senses.Distance, intent.ForceDelay, intent.Unblockable);
                    break;
                case BossIntentKind.Leap:
                    if (_settings.LeapChance <= 0f || _leapCooldown > 0f) return false;
                    _lastWasStrafe = false;
                    _leapsLeft = _phase.Value >= 2 ? Mathf.Max(0, _settings.LeapChain - 1) : 0;
                    EnterLeap();
                    break;
                case BossIntentKind.Strafe:
                    EnterStrafe();
                    break;
                case BossIntentKind.TakeOff:
                    if (_phase.Value < 2 || _settings.FlightChance <= 0f || _flightCooldown > 0f) return false;
                    _lastWasStrafe = false;
                    EnterTakeOff();
                    break;
                case BossIntentKind.Vanish:
                    if (_settings.VanishChance <= 0f || _vanishCooldown > 0f) return false;
                    _lastWasStrafe = false;
                    EnterVanish();
                    break;
                case BossIntentKind.Stance:
                    if (_settings.StanceChance <= 0f || _stanceCooldown > 0f) return false;
                    EnterStance();
                    break;
                case BossIntentKind.Step:
                    if (_settings.StepChance <= 0f || _stepCooldown > 0f) return false;
                    _lastWasStrafe = false;
                    EnterStep();
                    break;
                default:
                    return false;
            }
            BrainReason = intent.Reason ?? "";
            BrainDecisionSerial++;
            return true;
        }

        /// <summary>頭脳が何かを決めるたびに増える番号（ログ用）。</summary>
        public int BrainDecisionSerial { get; private set; }

        readonly ReactiveProperty<BossState> _state = new(BossState.Dormant);
        readonly ReactiveProperty<float> _hp = new(0f);
        readonly ReactiveProperty<float> _poise = new(0f);
        readonly ReactiveProperty<int> _phase = new(1);
        readonly List<BossHitWindow> _activeHits = new();

        BossSettings _settings;
        IReadOnlyList<BossAttackDefinition> _attacks = Array.Empty<BossAttackDefinition>();
        float[] _cooldowns = Array.Empty<float>();
        System.Random _random = new(0);

        float _stateTimer;        // 様子見・隙・ダウンの残り時間、または安全弁の経過時間
        float _sinceLastHit;      // 最後に被弾してからの時間（体幹回復の待ち）
        int _lastAttackIndex = -1;
        bool _pendingPhaseShift;  // 第 2 形態へ移る予約（技の途中では変身しない）
        bool _phaseShiftStarted;  // 第 2 形態の咆哮を 1 度始めたら二度と予約しない（咆哮中の被弾による 2 重発生防止）
        int _activeWindowIndex = -1; // 今フレーム有効な最初の当たり区間の番号

        // --- 旋回・横歩き・連携・ディレイ ---
        float _turnDegrees;        // 今の旋回アニメで回る角度
        float _strafeDir;          // 横歩きの向き（+1 右 / -1 左）
        bool _lastWasStrafe;       // 直前に横歩きした（続けて横歩きしない）
        float _stepCooldown;       // 次にステップできるまで
        float _flinchCooldown;     // 次にのけぞれるまで
        float _headBuild, _legBuild;   // 頭・脚に溜まったダメージ（部位の反応、ApplyPartHit）
        float _headCooldown;           // 次に頭でよろけられるまで
        float _sinceLegHit = 99f;      // 最後に脚を斬られてからの秒（脚の溜まりは斬られ続けている間だけ残る）
        float _flinchPushSpeed;    // のけぞりで後ろへ押される速さ(m/s)。減速しながら 0 へ
        int _reactionRoll;         // のけぞりのモーションを毎回変えるくじ
        float _lastAttackNt = -1f; // 今の技の進捗（振りかぶりの判定）
        Vector2 _stepVelocity;     // ステップ中の速さ（x=右 / y=前、m/s。後ろへは負）
        float _vanishCooldown;     // 次に霧隠れできるまで
        bool _vanishHidden;        // 霧隠れ：消える動きが終わり、姿を消している
        float _stanceCooldown;     // 次に構えられるまで
        bool _stanceCounterPending; // 構えに斬りかかられた（次のフレームで返しの居合）
        bool _lastHitDeflected;    // 直前の被弾を構えで受け流した（Presenter が弾きの演出を出す）
        float _leapCooldown;       // 次に大跳躍できるまで
        int _leapStage;            // 大跳躍：0 踏み切り / 1 上昇 / 2 霧の上（消えている）/ 3 落下 / 4 着地
        int _leapsLeft;            // この後に続けて跳ぶ回数
        IBossBrain _brain;         // 頭脳（null なら今までの決まり）
        float _recentDamage;       // 最近受けたダメージ（数秒で減る＝押されているかの目安）
        int _followUpsLeft;        // この攻撃からあと何回連携できるか
        int _delayState;           // ディレイ攻撃：0 なし / 1 溜め待ち / 2 溜め中 / 3 振り出し
        float _delayTimer;         // 溜めの残り時間
        bool _recoverWaitsForAnim; // 隙のアニメ（立ち姿勢→待機など）が終わるまで待つ
        bool _takeOffGustDone;     // 飛び立ちの衝撃波を出したか
        float _lungeThisAttack;
        Vector2 _lungeWindow;      // この技で前へ出る区間（技データの区間、無ければ振りかぶり〜最初の当たり）    // この技で実際に踏み込む距離（プレイヤーとの距離に合わせて縮める）

        // --- 空中の行動 ---
        enum AirAction { Volley, Swoop, Breath }
        readonly List<AirAction> _airPlan = new();
        float _circleDir = 1f;     // 旋回飛行の向き（+1 / -1）
        bool _airIntro;            // 飛び立ち直後の「見下ろし」の滞空中
        int _swoopPhase;           // 急襲：0 接近 / 1 かすめる / 2 上昇
        float _swoopTimer;
        int _impactWindowsFired;   // この技で衝撃波を出した当たり区間（ビット）
        int _attackShotsFired;     // この技で撃った弾の数（地上で撃つ技）

        // --- 飛行 ---
        float _targetAltitude;     // 目標の高さ
        float _altitudeSpeed;      // 高さを変える速さ(m/s)
        float _flightCooldown;     // 次に飛べるまでの残り時間
        int _shotsFired;           // 今の斉射で撃った数
        bool _landingImpactDone;   // 着地の衝撃波を出したか
        bool _arriving;            // 今の着地は「登場」の着地か（終わったら隙ではなく咆哮へ）
        bool _roarDone;            // 今の咆哮で声を出したか

        /// <summary>設定と技一覧を入れて眠った状態から始める（Presenter が Start で呼ぶ）。</summary>
        /// <summary>今の調整値（水中の形態などで差し替えた後の値）。</summary>
        public BossSettings CurrentSettings => _settings;

        /// <summary>
        /// 戦闘の途中で調整値を差し替える（第 5 章のサメ：HP 30% で甲板が沈み、大跳躍を「水へ潜って足元から飛び出す」に使い回す）。
        /// HP・体勢・今の状態・クールダウンは保つ。次に何かを決める時から新しい値で動く。
        /// </summary>
        public void ReplaceSettings(in BossSettings settings) => _settings = settings;

        public void Initialize(in BossSettings settings, IReadOnlyList<BossAttackDefinition> attacks, int seed)
        {
            _slowRemaining = 0f;
            _settings = settings;
            _attacks = attacks ?? Array.Empty<BossAttackDefinition>();
            _cooldowns = new float[_attacks.Count];
            _random = new System.Random(seed);
            _brain = BossBrains.Create(settings.Brain);
            _recentDamage = 0f;
            BrainReason = "";
            _hp.Value = settings.MaxHp;
            _knockdownCount = 0;
            _poise.Value = CurrentMaxPoise;
            _phase.Value = 1;
            _pendingPhaseShift = false;
            _phaseShiftStarted = false;
            _lastAttackIndex = -1;
            CurrentAltitude = 0f;
            _targetAltitude = 0f;
            _flightCooldown = 0f;
            _arriving = false;
            if (settings.EntranceFromSky)
            {
                // 上空で待機（見えない）。Summon で降りてくる。
                CurrentAltitude = settings.EntranceAltitude;
                _targetAltitude = settings.EntranceAltitude;
                Enter(BossState.Hidden, AnimHover);
            }
            else
            {
                Enter(BossState.Dormant, AnimIdle);
            }
        }

        /// <summary>
        /// 登場させる（上空から降りてくる）。雑魚の全滅などゲームの進行側が呼ぶ。
        /// 登場前（Hidden）以外では何もしない。EngageDistance が 0 より大きければ、近づくだけでも自動で呼ばれる。
        /// </summary>
        public void Summon()
        {
            if (_state.Value != BossState.Hidden) return;
            Enter(BossState.Arrive, AnimHover);
            // 羽ばたきながら一定の速さで降りる。着地の手前で Landing（地面を叩く）に切り替える。
            SetAltitude(0f, Mathf.Max(0.1f, _settings.EntranceSeconds));
        }

        /// <summary>毎フレームの思考。</summary>
        bool _prevPlayerAttacking;

        public void Tick(in BossSenses senses, float deltaTime)
        {
            // 効果時間はゲーム時間。動作速度を掛ける前の dt で数え、減速で効果自体が長引かないようにする。
            _slowRemaining = Mathf.Max(0f, _slowRemaining - deltaTime);
            // 出力は毎フレーム作り直す（前フレームの移動・当たり判定を持ち越さない）。
            MoveSpeed = 0f;
            TurnSpeed = 0f;
            StrafeSpeed = 0f;
            // 振られたら跳んで避ける：プレイヤーが振りかぶった瞬間、近くで様子見・横歩き・追う間なら、ときどきステップ。
            bool playerAttackStart = senses.Player.Known && senses.Player.IsAttacking && !_prevPlayerAttacking;
            _prevPlayerAttacking = senses.Player.Known && senses.Player.IsAttacking;
            if (playerAttackStart && _settings.DodgeChance > 0f && _settings.StepDistance > 0f && _stepCooldown <= 0f
                && senses.Distance < _settings.DodgeRange
                && (_state.Value == BossState.Observe || _state.Value == BossState.Strafe || _state.Value == BossState.Chase)
                && _random.NextDouble() < _settings.DodgeChance)
                EnterStep();
            DesiredPlayerAngle = float.NaN;
            BreathAimWeight = 0.6f;
            TurnCommitDegrees = 0f;
            AnimationSpeedScale = 1f;
            _activeHits.Clear();
            _activeWindowIndex = -1;

            for (int i = 0; i < _cooldowns.Length; i++) _cooldowns[i] = Mathf.Max(0f, _cooldowns[i] - deltaTime);
            _stepCooldown = Mathf.Max(0f, _stepCooldown - deltaTime);
            _flinchCooldown = Mathf.Max(0f, _flinchCooldown - deltaTime);
            // 部位の溜まりは時間で抜ける（頭はすぐ、脚は斬られ続けていれば残る）。
            _headCooldown = Mathf.Max(0f, _headCooldown - deltaTime);
            _headBuild = Mathf.Max(0f, _headBuild - _settings.MaxHp * HeadBuildDecay * deltaTime);
            _sinceLegHit += deltaTime;
            if (_sinceLegHit > LegBuildHoldSeconds) _legBuild = Mathf.Max(0f, _legBuild - _settings.MaxHp * LegBuildDecay * deltaTime);
            _vanishCooldown = Mathf.Max(0f, _vanishCooldown - deltaTime);
            _stanceCooldown = Mathf.Max(0f, _stanceCooldown - deltaTime);
            _leapCooldown = Mathf.Max(0f, _leapCooldown - deltaTime);
            // 最近受けたダメージは指数で減らす（e^(-t/3)＝3 秒で約 37% に。「この数秒で押されたか」を見る）。
            _recentDamage *= Mathf.Exp(-deltaTime / 3f);
            _brain?.Observe(BrainInput(senses), deltaTime);
            TickPoiseRegen(deltaTime);
            if (!IsAirborne && _state.Value != BossState.Landing) _flightCooldown = Mathf.Max(0f, _flightCooldown - deltaTime);
            // 高さは目標へ一定速度で近づける（どの状態でも。撃破時に空中にいたら落ちてくる）。
            CurrentAltitude = Mathf.MoveTowards(CurrentAltitude, _targetAltitude, _altitudeSpeed * SlowSpeedScale * deltaTime);

            float nt = senses.StateNormalizedTime;
            switch (_state.Value)
            {
                case BossState.Hidden:
                    if (_settings.EngageDistance > 0f && senses.Distance <= _settings.EngageDistance) Summon();
                    break;

                case BossState.Arrive:
                    TurnSpeed = _settings.TurnSpeed * AnimationSpeed; // 降りながらプレイヤーの方を向く
                    // 残り 1.5m で着地のアニメへ（着地クリップの叩きつけまでに、残りの高さを降りきる）。
                    // 高さがマイナス（海から浮かび上がる登場＝カニ）でも同じ：地面との差が 1.5m 以内になったら。
                    if (Mathf.Abs(CurrentAltitude) <= 1.5f)
                    {
                        _arriving = true;
                        EnterLanding();
                    }
                    break;

                case BossState.Dormant:
                    if (senses.Distance <= _settings.EngageDistance) EnterRoar(BossState.Intro);
                    break;

                case BossState.Intro:
                case BossState.PhaseShift:
                    // 咆哮の「声が出る」瞬間を 1 回だけ知らせる（揺れ・画面演出のタイミング）。
                    if (!_roarDone && nt >= _settings.RoarPeakPoint)
                    {
                        _roarDone = true;
                        RoarSerial++;
                    }
                    if (FinishedOrTimedOut(nt, 0.9f, deltaTime))
                    {
                        if (_state.Value == BossState.PhaseShift)
                        {
                            _phase.Value = 2;
                            // 飛べるボス（古竜）は、第 2 形態の咆哮の後に必ず 1 回飛び立つ。
                            // 2026-12-06 試遊「飛んだりしてくれない」：確率（35%）任せだと、無双の火力で第 2 形態が短く終わり、
                            // 一度も飛ばずに倒せてしまった。「空の竜」の見せ場を毎回見せる。
                            if (_settings.FlightChance > 0f && _flightCooldown <= 0f) { EnterTakeOff(); break; }
                        }
                        EnterObserve();
                    }
                    break;

                case BossState.Observe:
                    if (_pendingPhaseShift) { EnterPhaseShift(); break; }
                    if (TryBrainInterrupt(senses)) break; // 頭脳：回復・長い攻撃の隙には様子見を切り上げて咎める
                    // 大きく回り込まれたら、その場で回るのではなく旋回アニメで向き直る（足が滑らない）。
                    if (Mathf.Abs(senses.SignedAngle) > _settings.TurnThreshold) { EnterTurn(senses.SignedAngle); break; }
                    // 小さなずれは、待機しながら控えめな速さで合わせる。
                    TurnSpeed = _settings.IdleTurnSpeed * AnimationSpeed;
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) Decide(senses);
                    break;

                case BossState.Turn:
                    // 旋回クリップは 2〜3.3 秒と長く、そのままだと鈍重に見えるので 1.5 倍速で回す（進捗で判定するので終わりは合う）。
                    AnimationSpeedScale = TurnPlaybackSpeed;
                    // 旋回アニメが終わったら、その分だけ本体の向きを回して待機へ（フェード 0＝姿勢がそのままつながる）。
                    if (FinishedOrTimedOut(nt, 0.97f, deltaTime))
                    {
                        TurnCommitDegrees = _turnDegrees;
                        EnterObserve(0.15f, fade: 0f);
                    }
                    break;

                case BossState.Strafe:
                    if (_pendingPhaseShift) { EnterPhaseShift(); break; }
                    if (TryBrainInterrupt(senses)) break;
                    if (Mathf.Abs(senses.SignedAngle) > _settings.TurnThreshold + 20f) { EnterTurn(senses.SignedAngle); break; }
                    // 横に歩きながらプレイヤーの方を向き続ける＝プレイヤーの周りを回る。
                    StrafeSpeed = _strafeDir * _settings.StrafeSpeed * AnimationSpeed;
                    TurnSpeed = _settings.IdleTurnSpeed * 2f * AnimationSpeed;
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) Decide(senses);
                    break;

                case BossState.Step:
                    // 跳んでいる間もプレイヤーを向いたまま（下がりながら構えを向ける）。動きは等速（StepSeconds で StepDistance）。
                    TurnSpeed = _settings.TurnSpeed * AnimationSpeed;
                    MoveSpeed = _stepVelocity.y * AnimationSpeed;
                    StrafeSpeed = _stepVelocity.x * AnimationSpeed;
                    _stateTimer -= deltaTime * AnimationSpeed;
                    if (_stateTimer <= 0f || (nt >= 0f && nt >= _settings.StepEndPoint))
                    {
                        MoveSpeed = 0f;
                        StrafeSpeed = 0f;
                        // 下がって作った間合いから、そのまま突く（隙なし）。届く技が無ければ様子見へ。
                        if (_pendingPhaseShift) { EnterPhaseShift(); break; }
                        if (_random.NextDouble() < _settings.StepAttackChance && TryStartAttack(senses)) break;
                        EnterObserve(0.15f);
                    }
                    break;

                case BossState.Vanish:
                    _stateTimer -= deltaTime;
                    if (!_vanishHidden)
                    {
                        // 後ろへ跳んで霧に紛れる（等速で下がる）。
                        MoveSpeed = -_settings.StepDistance / Mathf.Max(0.1f, _settings.VanishOutSeconds) * SlowSpeedScale;
                        if (_stateTimer <= 0f)
                        {
                            _vanishHidden = true;
                            _stateTimer = Mathf.Max(0.1f, _settings.VanishSeconds);
                        }
                        break;
                    }
                    if (_stateTimer > 0f) break;
                    // 現れる：Presenter が番号の変化を見て背後へ移し、プレイヤーへ向ける。そのまま霧隠れの技へ（隙なし）。
                    _vanishHidden = false;
                    ReappearSerial++;
                    if (_settings.VanishAttack >= 0 && _settings.VanishAttack < _attacks.Count)
                    {
                        _followUpsLeft = 0;
                        StartAttack(_settings.VanishAttack, 0f, _settings.VanishBehindDistance);
                    }
                    else EnterObserve(0.2f);
                    break;

                case BossState.Grab:
                    // 締め上げ：動かず・向きを変えず・当たり判定なし。プレイヤーが離されるのを待つ（安全弁で隙へ）。
                    TurnSpeed = 0f;
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) EndGrabHold();
                    break;

                case BossState.Stance:
                    // 構え：動かずにプレイヤーへ向き続ける。斬りかかられたら即座に返しの居合（隙なし）、時間切れなら踏み込みの居合。
                    TurnSpeed = _settings.TurnSpeed * AnimationSpeed;
                    if (_stanceCounterPending)
                    {
                        _stanceCounterPending = false;
                        CounterSerial++;
                        _followUpsLeft = 0;
                        if (_settings.StanceCounterAttack >= 0 && _settings.StanceCounterAttack < _attacks.Count)
                            StartAttack(_settings.StanceCounterAttack, 0f, senses.Distance);
                        else EnterObserve(0.1f);
                        break;
                    }
                    _stateTimer -= deltaTime;
                    if (_stateTimer > 0f) break;
                    if (_pendingPhaseShift) { EnterPhaseShift(); break; }
                    if (_settings.StanceReleaseAttack >= 0 && _settings.StanceReleaseAttack < _attacks.Count)
                    {
                        _followUpsLeft = 0;
                        StartAttack(_settings.StanceReleaseAttack, 0f, senses.Distance);
                    }
                    else EnterObserve(0.2f);
                    break;

                case BossState.Leap:
                    TickLeap(nt, deltaTime);
                    break;

                case BossState.Chase:
                    // 歩いている間の向き直りは、足が動いているので自然に見える（通常の速さ）。
                    TurnSpeed = _settings.TurnSpeed * AnimationSpeed;
                    if (_pendingPhaseShift) { EnterPhaseShift(); break; }
                    if (TryBrainInterrupt(senses)) break;
                    if (TryStartAttack(senses)) break;
                    if (Mathf.Abs(senses.SignedAngle) > 100f) { EnterTurn(senses.SignedAngle); break; }
                    if (senses.Distance > _settings.StopDistance)
                    {
                        // 距離が離れている時は急接近ダッシュで一気に間合いを詰める（アニメ速度も同期して滑らない）。
                        float dash = _settings.ChaseDashScale > 1f && senses.Distance > Mathf.Max(_settings.StopDistance * 2.0f, 8.5f)
                            ? _settings.ChaseDashScale : 1f;
                        MoveSpeed = _settings.WalkSpeed * AnimationSpeed * dash;
                        AnimationSpeedScale = dash;
                    }
                    else
                    {
                        // 近いのに出せる技が無い（角度が合わない）→ 様子見に戻って向き直る。
                        EnterObserve();
                    }
                    break;

                case BossState.Attack:
                    TickAttack(nt, deltaTime, senses);
                    break;

                case BossState.Recover:
                    // 隙：向き直らない・動かない（プレイヤーの反撃のチャンス）。のけぞりの間だけ後ろへ押される。
                    _stateTimer -= deltaTime;
                    if (_flinchPushSpeed > 0f)
                    {
                            MoveSpeed = -_flinchPushSpeed * SlowSpeedScale;
                        _flinchPushSpeed = Mathf.Max(0f, _flinchPushSpeed - FlinchPushDecel * deltaTime);
                    }
                    // 戻りアニメ（立ち姿勢→待機など）は最後まで見せる（途中で待機へ切ると滑って見える）。
                    bool animDone = !_recoverWaitsForAnim || nt >= 0.95f || _stateTimer < -_settings.MaxStateSeconds;
                    if (_stateTimer <= 0f && animDone)
                    {
                        if (_pendingPhaseShift)
                            EnterPhaseShift();
                        else if (_settings.PostAttackRetreatChance > 0f && _settings.StepChance > 0f && _stepCooldown <= 0f
                                 && senses.Distance <= Mathf.Max(_settings.StepRange, 6.5f)
                                 && _random.NextDouble() < _settings.PostAttackRetreatChance)
                            EnterStep();
                        else
                            EnterObserve(fade: _recoverWaitsForAnim ? 0.1f : DefaultFade);
                    }
                    break;

                case BossState.KnockdownStart:
                    if (FinishedOrTimedOut(nt, 0.95f, deltaTime))
                    {
                        Enter(BossState.KnockdownLoop, AnimKnockLoop);
                        // 倒れ込みの途中で致命の一撃を受けていたら、倒れたら少しだけで起き上がる（とどめの後は仕切り直し）。
                        _stateTimer = _deathblowTaken ? DeathblowRiseDelay : _settings.KnockdownSeconds;
                    }
                    break;

                case BossState.KnockdownLoop:
                    _stateTimer -= deltaTime;
                    _deathblowHold -= deltaTime;
                    // とどめのモーションの途中は起き上がらない（突き下ろす前に立たれると空振りになる）。
                    if (_stateTimer <= 0f && _deathblowHold <= 0f) Enter(BossState.KnockdownEnd, AnimKnockEnd);
                    break;

                case BossState.TakeOff:
                    TurnSpeed = _settings.TurnSpeed * AnimationSpeed;
                    // 形態の速度倍率（1.15〜1.35）を打ち消して等速で見せる（飛び立ちは溜めと跳躍の重さを見せたい）。
                    AnimationSpeedScale = TakeOffPlaybackSpeed / Mathf.Max(0.01f, PhaseSpeed);
                    // 飛び立ちクリップは「しゃがむ → 高さ 10.6m まで跳ぶ → 2.5m の滞空姿勢へ降りる」動き（実測）。
                    // 跳躍の頂点（進捗 0.78〜0.92）で高さを足して、降りてくる分を打ち消す＝跳び上がってそのまま空に留まる。
                    // 以前は途中から一定速度で持ち上げていて、跳躍と持ち上げがずれて「落ちてくる」ように見えた。
                    if (nt >= 0f)
                    {
                        float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 0.92f, nt));
                        CurrentAltitude = _settings.FlightAltitude * lift;
                        _targetAltitude = CurrentAltitude;
                        _altitudeSpeed = 0f;
                        if (!_takeOffGustDone && nt >= 0.8f) { _takeOffGustDone = true; TakeOffSerial++; }
                    }
                    if (FinishedOrTimedOut(nt, 0.95f, deltaTime))
                    {
                        CurrentAltitude = _targetAltitude = _settings.FlightAltitude;
                        // まずその場で滞空して見下ろす（間を作る）→ 長めの旋回飛行 → 最初の攻撃。
                        _airIntro = true;
                        Enter(BossState.AirHover, AnimHover, 0.4f);
                        _stateTimer = AirIntroHoverSeconds;
                    }
                    break;

                case BossState.AirHover:
                    TurnSpeed = _settings.TurnSpeed * 1.5f * AnimationSpeed; // 空中では素早くプレイヤーを捉える
                    if (_settings.AirCircleSpeed > 0f && Animation == AnimFly)
                    {
                        // 旋回飛行：プレイヤーを横（±90°）に見ながら前へ飛ぶ＝周りを回る。
                        // 半径より遠ければ内側へ、近ければ外側へ角度を寄せて、だいたい半径を保つ。
                        float correction = Mathf.Clamp((senses.Distance - _settings.AirCircleRadius) * 4f, -50f, 50f);
                        DesiredPlayerAngle = _circleDir * (90f - correction);
                        MoveSpeed = _settings.AirCircleSpeed * AnimationSpeed;
                        TurnSpeed = 120f * AnimationSpeed;
                    }
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        if (_airIntro)
                        {
                            // 見下ろしの滞空が終わったら、最初だけ長めに旋回してから攻撃に入る。
                            _airIntro = false;
                            EnterAirHover();
                            _stateTimer += 1f;
                        }
                        else NextAirAction();
                    }
                    break;

                case BossState.Swoop:
                    TickSwoop(senses, deltaTime);
                    break;

                case BossState.AirBreath:
                    TickAirBreath(nt, deltaTime);
                    break;

                case BossState.AirAttack:
                    TickAirAttack(nt, deltaTime);
                    break;

                case BossState.Dive:
                    TurnSpeed = 180f * AnimationSpeed;
                    MoveSpeed = _settings.DiveSpeed * AnimationSpeed;
                    _stateTimer += deltaTime;
                    if (senses.Distance <= _settings.DiveEndDistance || _stateTimer >= _settings.DiveMaxSeconds) EnterLanding();
                    break;

                case BossState.Landing:
                    // 着地クリップの途中で地面を叩く（衝撃波）。その瞬間に高さも 0 に着いている。
                    if (!_landingImpactDone && nt >= _settings.LandingImpactPoint)
                    {
                        _landingImpactDone = true;
                        LandingSerial++;
                        CurrentAltitude = 0f; // 叩いた瞬間は必ず地面に着いている（低空から素早く降りてきた場合も）
                        _targetAltitude = 0f;
                    }
                    if (FinishedOrTimedOut(nt, 0.95f, deltaTime))
                    {
                        if (!_landingImpactDone) { _landingImpactDone = true; LandingSerial++; } // 安全弁で抜けても衝撃波は出す
                        CurrentAltitude = 0f;
                        if (_arriving)
                        {
                            // 登場の着地 → そのまま咆哮して戦闘開始。
                            _arriving = false;
                            EnterRoar(BossState.Intro);
                            break;
                        }
                        _flightCooldown = _settings.FlightCooldown;
                        Enter(BossState.Recover, AnimIdle);
                        _stateTimer = _settings.LandingRecoverySeconds / AnimationSpeed;
                    }
                    break;

                case BossState.KnockdownEnd:
                    if (FinishedOrTimedOut(nt, 0.95f, deltaTime))
                    {
                        // 起き上がったらブレイク回数に応じて増えた最大体幹へ満タン復帰（2 回目以降はすぐブレイクさせない）。
                        _poise.Value = CurrentMaxPoise;
                        _postKnockdownTimer = Mathf.Max(0f, _settings.PostKnockdownSeconds); // ダウン明けは削れにくい期間
                        if (_pendingPhaseShift) EnterPhaseShift(); else EnterObserve();
                    }
                    break;
            }
        }

        /// <summary>
        /// ダメージを受ける。受理したら true（死亡後は false）。
        /// ダウン中はダメージ倍率が上がる。体幹が尽きたら技の途中でもダウンさせる。
        /// 眠っている時に殴られたら、その場で目を覚まして咆哮する。
        /// </summary>
        public bool ApplyDamage(float damage, float poiseDamage) => ApplyDamage(damage, poiseDamage, true);

        /// <summary>体勢を最大値の ratio だけ直接削る（鋼の極み。パリィの削りと同じく倍率は掛けない。空中・咆哮中・ダウン中は ApplyDamage の決まりどおり削れない）。</summary>
        public void ApplyPoiseRatio(float ratio) => ApplyDamage(0f, _settings.MaxPoise * Mathf.Max(0f, ratio), false);

        bool ApplyDamage(float damage, float poiseDamage, bool scalePoise)
        {
            // 撃破後と登場前（姿が無い）は受け付けない。
            if (_state.Value == BossState.Dead || _state.Value == BossState.Hidden) return false;
            if (IsVanished) return false; // 霧に消えている間は斬れない
            _lastHitDeflected = false;
            // 居合の構え：刀で受け流す（ダメージは少しだけ・体幹は削れない）→ 次のフレームで返しの居合。
            if (_state.Value == BossState.Stance && _settings.StanceCounterAttack >= 0)
            {
                _hp.Value = Mathf.Max(1f, _hp.Value - Mathf.Max(0f, damage) * _settings.StanceDamageScale);
                _stanceCounterPending = true;
                _lastHitDeflected = true;
                _sinceLastHit = 0f;
                return true;
            }

            bool knockedDown = IsKnockedDown;
            float amount = Mathf.Max(0f, damage) * (knockedDown ? _settings.KnockdownDamageMultiplier : 1f);
            _hp.Value = Mathf.Max(0f, _hp.Value - amount);
            _recentDamage += amount;
            _sinceLastHit = 0f;

            if (_hp.Value <= 0f)
            {
                Enter(BossState.Dead, AnimDeath);
                SetAltitude(0f, 0.4f); // 空中で倒されたら落ちてくる
                return true;
            }

            if (_phase.Value == 1 && !_phaseShiftStarted && _hp.Value <= _settings.MaxHp * _settings.Phase2Threshold)
            {
                _pendingPhaseShift = true;
            }

            if (_state.Value == BossState.Dormant)
            {
                EnterRoar(BossState.Intro);
                return true;
            }

            // 体幹：ダウン中・咆哮中は削れない（起き上がり直後の即ダウンや演出中の中断を避ける）。
            // 飛行中・着地中も削れない（空中では剣が届かず、着地の演出を途中で切らないため）。
            if (!knockedDown && _state.Value != BossState.Intro && _state.Value != BossState.PhaseShift
                && !IsAirborne && _state.Value != BossState.Landing)
            {
                // 通常の攻撃の削りだけ倍率を掛ける（パリィの削りは ApplyParried が scalePoise=false で呼ぶ）。
                float scaled = Mathf.Max(0f, poiseDamage);
                if (scalePoise)
                {
                    scaled *= _settings.PoiseDamageScale > 0f ? _settings.PoiseDamageScale : 1f;
                    // ダウン明け（起き上がり直後の PostKnockdownSeconds）は半分など軽くして、連続でダウンさせにくくする。
                    if (_postKnockdownTimer > 0f && _settings.PostKnockdownPoiseScale > 0f) scaled *= _settings.PostKnockdownPoiseScale;
                }
                _poise.Value = Mathf.Max(0f, _poise.Value - scaled);
                if (_poise.Value <= 0f) Enter(BossState.KnockdownStart, AnimKnockStart);
            }
            return true;
        }

        /// <summary>
        /// 攻撃をパリィされた：体幹を最大値の ParryPoiseRatio だけ削る（2 回弾けばダウン＝致命の反撃のチャンス）。
        /// 体幹の削れ方の条件（空中・咆哮中などは削れない）は通常の被弾と同じ。
        /// </summary>
        public void ApplyParried()
        {
            // 弾かれた技はそこで止まり、よろける（ParryStaggerSeconds）＝致命の反撃を確実に入れられる隙。
            // 以前は体幹が削れるだけで技がそのまま続き、次の当たり区間に斬られて「弱い」と言われた（2026-10-02）。
            bool interrupt = _state.Value == BossState.Attack && !IsAirborne;
            ApplyDamage(0f, _settings.MaxPoise * ParryPoiseRatio, false);
            if (!interrupt || _state.Value != BossState.Attack) return; // 体幹が尽きてダウンした時はダウンを優先
            _followUpsLeft = 0;
            Enter(BossState.Recover, AnimStagger, 0.08f);
            _stateTimer = ParryStaggerSeconds;
            _recoverWaitsForAnim = false;
        }

        // ---------------------------------------------------------------- 被弾の反応（機騎士、2026-10-27）

        /// <summary>のけぞりの押し戻しの減速(m/s²)。押される距離 d から初速 = √(2·減速·d)（雑魚と同じ）。</summary>
        const float FlinchPushDecel = 18f;

        /// <summary>
        /// 機騎士がのけぞる（雑魚と同じ被弾パックのモーション：一撃の形・当たった向きで上段/中段/下段・突き刺し・大きなのけぞり）。
        /// 【いつ】<see cref="BossSettings.FlinchDamage"/> 以上の一撃か、強攻撃・技・吹き飛ばす一撃。様子見・横歩き・追う・ステップ・隙の間と、
        /// 技の振りかぶり（最初の当たり区間の前）は吹き飛ばす一撃だけ。振っている最中・ダウン・咆哮・霧隠れ・構えではのけぞらない（スーパーアーマー）。
        /// のけぞったら <see cref="BossSettings.FlinchCooldown"/> 秒はのけぞらない（ハメ防止）。
        /// 倒れ込む反応（足払い・叩きつけ）はダウンと紛らわしいので、大きなのけぞりに置き換える。のけぞったら true。
        /// </summary>
        public bool ApplyFlinch(float damage, TinkerTinker.Combat.HitShape shape, TinkerTinker.Combat.HitSide side, bool heavy, bool technique, bool launch)
        {
            if (_settings.FlinchDamage <= 0f || _flinchCooldown > 0f || IsAirborne || IsVanished) return false;
            var s = _state.Value;
            bool open = s == BossState.Observe || s == BossState.Strafe || s == BossState.Chase || s == BossState.Step || s == BossState.Recover;
            // 振りかぶり＝予備動作（向き直っている間）。ここで吹き飛ばす一撃を受けたら技を潰してのけぞる。
            bool windup = s == BossState.Attack && launch && CurrentAttackIndex >= 0 && CurrentAttackIndex < _attacks.Count
                          && _lastAttackNt < _attacks[CurrentAttackIndex].TrackUntil;
            if (!open && !windup) return false;
            bool strong = heavy || technique || launch;
            if (!strong && damage < _settings.FlinchDamage) return false;

            _reactionRoll++;
            var input = new TinkerTinker.Combat.ReactionInput(shape, strong, false, false, false, side, false, false, _reactionRoll);
            var r = TinkerTinker.Combat.EnemyReactions.Choose(input);
            if (r.Kind != TinkerTinker.Combat.ReactionKind.Flinch)
                r = TinkerTinker.Combat.EnemyReactions.Choose(new TinkerTinker.Combat.ReactionInput(
                    TinkerTinker.Combat.HitShape.Slash, true, false, false, false, side, false, false, _reactionRoll));
            _followUpsLeft = 0;
            Enter(BossState.Recover, r.Anim, 0.06f);
            _stateTimer = r.Seconds;
            _recoverWaitsForAnim = false;
            float push = Mathf.Max(0f, _settings.FlinchPush) * (strong ? 1.6f : 1f);
            // 後ろからの一撃は前へ押されるが、ここでは「後ろへ下がる」だけで表す（押し戻しは向きに関係なく体を離す）。
            _flinchPushSpeed = side == TinkerTinker.Combat.HitSide.Back ? 0f : Mathf.Sqrt(2f * FlinchPushDecel * push);
            _flinchCooldown = Mathf.Max(0.5f, _settings.FlinchCooldown);
            return true;
        }

        // ---------------------------------------------------------------- 部位の反応（2026-10-29、TASKS.md C）
        // 研究室の指摘「ボスの挙動」：大きなボスは何をされても同じ（体幹が尽きればダウン、それ以外は無反応）だった。
        //   頭：重い一撃（強攻撃・技・吹き飛ばす一撃は 1.6 倍で数える）が溜まると、技の途中でもよろける（パリィと同じ Staggered、1.3 秒）。
        //   脚：斬り続けると溜まり、一定を超えると転ぶ（ダウン＝灯葬の好機）。脚を狙う意味ができる。
        // 量は最大 HP に対する割合（ボスごとの硬さに合わせて同じ手数で起きる）。空中・ダウン中・咆哮などの演出中は溜まらない。

        /// <summary>頭のよろけ：最大 HP のこの割合が溜まったら（約 4〜5 発の強攻撃）。抜ける速さ（毎秒・最大 HP 比）。よろける秒・次までの間。</summary>
        public const float HeadStaggerRatio = 0.05f, HeadBuildDecay = 0.01f, HeadStaggerSeconds = 1.3f, HeadStaggerCooldown = 7f;
        /// <summary>脚の転倒：最大 HP のこの割合が溜まったら。斬られなくなってから抜け始めるまでの秒と、抜ける速さ。</summary>
        public const float LegTripRatio = 0.09f, LegBuildHoldSeconds = 2.5f, LegBuildDecay = 0.006f;
        /// <summary>重い一撃の数え方の倍率。</summary>
        const float StrongPartScale = 1.6f;

        /// <summary>今の頭・脚の溜まり（0..1、HUD・テスト用）。</summary>
        public float HeadBuildRatio => _settings.MaxHp > 0f ? Mathf.Clamp01(_headBuild / (_settings.MaxHp * HeadStaggerRatio)) : 0f;
        public float LegBuildRatio => _settings.MaxHp > 0f ? Mathf.Clamp01(_legBuild / (_settings.MaxHp * LegTripRatio)) : 0f;

        /// <summary>
        /// 部位に当たった（ApplyDamage が受理した後に Presenter が呼ぶ）。頭・脚の溜まりを足し、超えたらよろける／転ぶ。起きた反応を返す。
        /// </summary>
        public BossPartReaction ApplyPartHit(TinkerTinker.Combat.HurtboxPart part, float damage, bool strong)
        {
            if (part != TinkerTinker.Combat.HurtboxPart.Head && part != TinkerTinker.Combat.HurtboxPart.Leg) return BossPartReaction.None;
            if (!CanPartReact) return BossPartReaction.None;
            float amount = Mathf.Max(0f, damage) * (strong ? StrongPartScale : 1f);
            if (part == TinkerTinker.Combat.HurtboxPart.Head)
            {
                _headBuild += amount;
                if (_headCooldown > 0f || _headBuild < _settings.MaxHp * HeadStaggerRatio) return BossPartReaction.None;
                _headBuild = 0f;
                _headCooldown = HeadStaggerCooldown;
                _followUpsLeft = 0;
                Enter(BossState.Recover, AnimStagger, 0.08f);
                _stateTimer = HeadStaggerSeconds;
                _recoverWaitsForAnim = false;
                return BossPartReaction.HeadStagger;
            }
            _legBuild += amount;
            _sinceLegHit = 0f;
            if (_legBuild < _settings.MaxHp * LegTripRatio) return BossPartReaction.None;
            _legBuild = 0f;
            _followUpsLeft = 0;
            Enter(BossState.KnockdownStart, AnimKnockStart);
            return BossPartReaction.LegTrip;
        }

        /// <summary>
        /// 部位が壊れた：その部位を使う技を封じ（クールダウンを無限に＝選ばれない・連携でも出ない）、地上なら転ぶ（ダウン）。
        /// 全部の技が封じられてしまう時は封じない（何もできないボスにしない）。封じた技の数を返す。
        /// </summary>
        public int BreakPart(string key)
        {
            int usable = 0, toDisable = 0;
            for (int i = 0; i < _attacks.Count; i++)
            {
                if (float.IsPositiveInfinity(_cooldowns[i])) continue;
                if (BossPartBreak.UsesPart(_attacks[i], key)) toDisable++;
                else usable++;
            }
            if (usable == 0) toDisable = 0;
            if (toDisable > 0)
                for (int i = 0; i < _attacks.Count; i++)
                    if (BossPartBreak.UsesPart(_attacks[i], key)) _cooldowns[i] = float.PositiveInfinity;
            if (!IsAirborne && !IsVanished && !IsKnockedDown && _state.Value != BossState.Dead)
            {
                _followUpsLeft = 0;
                Enter(BossState.KnockdownStart, AnimKnockStart);
            }
            return toDisable;
        }

        /// <summary>
        /// 外部の仕掛けからボスを転ばせる。ダウンの入り方は体幹が尽きた時・脚の溜まりと同じ（KnockdownStart）。
        /// 空中・霧隠れ・ダウン中・登場前・撃破後は転ばせない（false）。体幹も 0 にして HUD の帯と合わせる。
        /// </summary>
        public bool ForceKnockdown()
        {
            if (IsAirborne || IsVanished || IsKnockedDown) return false;
            var s = _state.Value;
            if (s == BossState.Dead || s == BossState.Hidden || s == BossState.Dormant || s == BossState.Intro || s == BossState.PhaseShift) return false;
            _followUpsLeft = 0;
            _poise.Value = 0f;
            Enter(BossState.KnockdownStart, AnimKnockStart);
            return true;
        }

        /// <summary>この技が部位の破壊で封じられているか。</summary>
        public bool IsAttackSealed(int index) => index >= 0 && index < _cooldowns.Length && float.IsPositiveInfinity(_cooldowns[index]);

        /// <summary>部位の反応が起きてよい状態か：地上で戦っている間（登場・咆哮・形態変化・ダウン・空中・霧隠れ・構え・締め上げ・撃破は除く）。</summary>
        bool CanPartReact
        {
            get
            {
                var s = _state.Value;
                if (IsAirborne || IsVanished || IsKnockedDown) return false;
                return s == BossState.Observe || s == BossState.Strafe || s == BossState.Chase || s == BossState.Step
                       || s == BossState.Recover || s == BossState.Attack || s == BossState.Turn;
            }
        }

        /// <summary>弾かれた後によろける秒数（プレイヤーの弾くモーション 約 0.7 秒の後、反撃の受付 1.5 秒のうちに斬り込める長さ）。</summary>
        public const float ParryStaggerSeconds = 0.9f; // 2026-11-15 試遊「パリィが強い」：1.6 → 0.9

        /// <summary>パリィ 1 回で削る体幹の割合。</summary>
        public const float ParryPoiseRatio = 0.30f; // 2026-11-15 試遊「パリィが強い」：0.55 → 0.30（4 回弾いてダウン）

        // ---------------------------------------------------------------- 致命の一撃

        bool _deathblowTaken;
        float _deathblowHold;

        /// <summary>今とどめ（致命の一撃）を刺せるか：倒れ込み〜倒れている間で、このダウンでまだ受けていない（起き上がり中は不可）。</summary>
        public bool CanDeathblow =>
            !_deathblowTaken && (_state.Value == BossState.KnockdownStart || _state.Value == BossState.KnockdownLoop);

        /// <summary>とどめのモーションが始まった：seconds 秒は倒れたまま待つ（倒れ込みの途中なら倒れてから数える）。</summary>
        public void BeginDeathblow(float seconds)
        {
            if (!CanDeathblow) return;
            _deathblowHold = Mathf.Max(_deathblowHold, seconds);
        }

        /// <summary>
        /// 致命の一撃を受ける（ダウン中の倍率は通常の被弾と同じく掛かる）。受けたら true。
        /// 刺された後は少しだけ倒れたまま（DeathblowRiseDelay）で起き上がる＝ダークソウルと同じく、とどめの後は仕切り直し。
        /// </summary>
        public bool ApplyDeathblow(float damage)
        {
            if (!CanDeathblow) return false;
            _deathblowTaken = true;
            _deathblowHold = 0f;
            bool accepted = ApplyDamage(damage, 0f);
            if (accepted && _state.Value == BossState.KnockdownLoop) _stateTimer = Mathf.Min(_stateTimer, DeathblowRiseDelay);
            return accepted;
        }

        /// <summary>致命の一撃の後、起き上がり始めるまでの秒数（剣を引き抜くモーションの分）。</summary>
        public const float DeathblowRiseDelay = 0.7f;

        /// <summary>ダウン中か（被ダメージ倍率が上がる）。</summary>
        public bool IsKnockedDown =>
            _state.Value == BossState.KnockdownStart || _state.Value == BossState.KnockdownLoop || _state.Value == BossState.KnockdownEnd;

        // ---------------------------------------------------------------- 内部

        void TickAttack(float nt, float deltaTime, in BossSenses senses)
        {
            var def = _attacks[CurrentAttackIndex];
            _lastAttackNt = nt;

            if (nt < 0f)
            {
                // まだ技のステートに入っていない（遷移中）。入るまでは予備動作扱いで向き直る。安全弁つき。
                TurnSpeed = def.TrackTurnSpeed * AnimationSpeed;
                _stateTimer += deltaTime;
                if (_stateTimer >= _settings.MaxStateSeconds) EnterRecover(def);
                return;
            }
            _stateTimer = 0f;

            // ディレイ攻撃：予備動作の終わり際で一瞬「溜め」（ほぼ止まってプレイヤーを見つめる）、
            // そのあと少し速く振り抜く。ボタン連打の回避を空振りさせる、ソウルライクの定番の揺さぶり。
            if (_delayState == 1 && nt >= def.TrackUntil * 0.8f)
            {
                _delayState = 2;
                // ゆっくり溜めてから一気に振り抜く（0.28 倍で 0.28〜0.62 秒溜め → 1.55 倍で高速振り抜き）。
                _delayTimer = Mathf.Lerp(0.28f, 0.62f, (float)_random.NextDouble());
                TelegraphSerial++;
            }
            if (_delayState == 2)
            {
                AnimationSpeedScale = 0.28f;
                TurnSpeed = def.TrackTurnSpeed * AnimationSpeed; // 溜めている間は見つめ続ける
                _delayTimer -= deltaTime;
                if (_delayTimer <= 0f) _delayState = 3;
            }
            else if (_delayState == 3 && nt < def.EndPoint)
            {
                AnimationSpeedScale = 1.55f; // 溜めから一気に高速振り抜き
            }

            // フェイント：振りかぶりの途中で別の技へ切り替える（今の技は当てずに止める）。
            float firstHit = FirstHit(def, out string firstPart);
            if (_feintPlanned && nt >= def.TrackUntil * FeintPoint && (firstHit < 0f || nt < firstHit))
            {
                _feintPlanned = false;
                int next = BossAttackSelector.Select(_attacks, _phase.Value, senses.Distance, senses.AbsAngle, CurrentAttackIndex, _cooldowns,
                                                     _random.NextDouble());
                if (next >= 0 && next != CurrentAttackIndex)
                {
                    StartAttack(next, 0.15f, senses.Distance, allowFeint: false);
                    return;
                }
            }

            // 予告（扇・溜めの光の玉）用：最初の当たり区間が開くまでの実時間（秒）。
            // 【出さない時】フェイント予定（見せかけの振り＝嘘の予告になる）・ディレイの溜めの前と溜めの間（溜めの長さが乱数で、
            // 残り時間が読めない）・当たり区間の後。溜めを放った後（_delayState 3）は残りが決まるので出す。
            {
                float speedNow = Mathf.Max(0.05f, AnimationSpeed * AnimationSpeedScale);
                bool readable = !_feintPlanned && firstHit >= 0f && _delayState != 1 && _delayState != 2 && nt < firstHit;
                FirstHitIn = readable ? (firstHit - nt) * def.ClipLength / speedNow : -1f;
                FirstHitPart = firstPart;
            }

            // 光り：最初の当たり区間が開く少し前に、当てる部位が一瞬光る（溜めている間は待つ。フェイントの技は光らない）。
            if (!_glintFired && !_feintPlanned && firstHit >= 0f && _delayState != 1 && _delayState != 2 && nt < firstHit)
            {
                float speed = Mathf.Max(0.05f, AnimationSpeed * AnimationSpeedScale);
                float lead = GlintLeadSeconds * speed / Mathf.Max(0.05f, def.ClipLength);
                if (nt >= firstHit - lead)
                {
                    _glintFired = true;
                    GlintPart = firstPart;
                    GlintSerial++;
                }
            }

            // 予備動作の間だけプレイヤーへ向き直る（ここを過ぎたら向きを固定＝横に避けられる）。
            if (nt < def.TrackUntil) TurnSpeed = def.TrackTurnSpeed * AnimationSpeed;

            // 踏み込み：アニメがその場で動くので、区間中は距離÷区間の実時間で前進させる。
            if (_lungeThisAttack > 0f && nt >= _lungeWindow.x && nt <= _lungeWindow.y)
            {
                float windowSeconds = Mathf.Max(0.05f, (_lungeWindow.y - _lungeWindow.x) * def.ClipLength / (AnimationSpeed * AnimationSpeedScale));
                MoveSpeed = _lungeThisAttack / windowSeconds;
            }

            // 当たり区間に入っている部位を出力する。
            for (int i = 0; i < def.Hits.Count; i++)
            {
                var hit = def.Hits[i];
                if (nt < hit.Window.x || nt > hit.Window.y) continue;
                _activeHits.Add(hit);
                if (_activeWindowIndex < 0) _activeWindowIndex = i;
                // 地面を叩く区間は、開いた瞬間に 1 回だけ衝撃波の合図を出す。
                if (hit.GroundImpact && (_impactWindowsFired & (1 << i)) == 0)
                {
                    _impactWindowsFired |= 1 << i;
                    ImpactPart = hit.Part;
                    ImpactSerial++;
                }
            }

            // 地上で撃つ技（カニの泡など）：区間の中に等間隔で ProjectileCount 発。番号を増やすだけで、撃つのは Presenter。
            while (_attackShotsFired < def.ProjectileCount && nt >= ShotTime(def, _attackShotsFired))
            {
                _attackShotsFired++;
                ProjectileSerial++;
            }

            if (nt >= def.EndPoint)
            {
                // 連携：条件に合う続きの技があれば、隙を作らずそのまま次の技へ。
                if (TryFollowUp(def, senses)) return;
                EnterRecover(def);
            }
        }

        /// <summary>地上で撃つ技の k 発目を撃つ進捗（区間の中に等間隔。1 発なら区間の真ん中）。</summary>
        static float ShotTime(BossAttackDefinition def, int k)
        {
            if (def.ProjectileCount <= 1) return (def.ProjectileWindow.x + def.ProjectileWindow.y) * 0.5f;
            return Mathf.Lerp(def.ProjectileWindow.x, def.ProjectileWindow.y, k / (float)(def.ProjectileCount - 1));
        }

        /// <summary>技の終わりに、定義された連携技の中から条件（形態・距離・角度・クールダウン）に合う物を選んで続ける。</summary>
        bool TryFollowUp(BossAttackDefinition def, in BossSenses senses)
        {
            if (def.FollowUps == null || def.FollowUps.Count == 0) return false;
            if (!def.ForceFollowUp)
            {
                if (_followUpsLeft <= 0) return false;
                float chance = _settings.FollowUpChance + (_phase.Value >= 2 ? _settings.Phase2FollowUpBonus : 0f);
                // 難度調整：連携の確率を足す（上限あり。加算が無ければ従来どおり）。
                if (_settings.FollowUpBonus > 0f) chance = Mathf.Min(_settings.FollowUpCap, chance + _settings.FollowUpBonus);
                if (_random.NextDouble() >= chance) return false;
            }

            int picked = -1, seen = 0;
            foreach (int i in def.FollowUps)
            {
                if (i < 0 || i >= _attacks.Count) continue;
                var f = _attacks[i];
                if (f.MinPhase > _phase.Value || (!def.ForceFollowUp && _cooldowns[i] > 0f)) continue; // 予告からの大技はクールダウン中でも出す
                if (float.IsPositiveInfinity(_cooldowns[i])) continue; // 部位の破壊で封じた技は予告からでも出さない
                if (senses.Distance < f.Range.x || senses.Distance > f.Range.y) continue;
                if (senses.AbsAngle < f.Angle.x || senses.AbsAngle > f.Angle.y) continue;
                // 条件に合う物から等確率で 1 つ（リザーバーサンプリング）。
                seen++;
                if (_random.Next(seen) == 0) picked = i;
            }
            if (picked < 0) return false;
            if (!def.ForceFollowUp) _followUpsLeft--;
            StartAttack(picked, 0.15f, senses.Distance);
            return true;
        }

        void Decide(in BossSenses senses)
        {
            // 頭脳を持つボスは、まず頭脳に聞く（None なら下の今までの決まりへ）。
            if (_brain != null && ExecuteIntent(_brain.Decide(BrainInput(senses)), senses)) return;
            // 第 2 形態で、クールダウンが明けていれば一定の確率で飛び立つ。
            if (_phase.Value >= 2 && _flightCooldown <= 0f && _settings.FlightChance > 0f
                && _random.NextDouble() < _settings.FlightChance)
            {
                EnterTakeOff();
                return;
            }
            // 霧への大跳躍（カエル。LeapChance 0 の敵は使わない）。第 2 形態では続けて跳ぶ。
            if (_settings.LeapChance > 0f && _phase.Value >= Mathf.Max(1, _settings.LeapPhase) && _leapCooldown <= 0f
                && _random.NextDouble() < _settings.LeapChance)
            {
                _leapsLeft = _phase.Value >= 2 ? Mathf.Max(0, _settings.LeapChain - 1) : 0;
                EnterLeap();
                return;
            }
            // 居合の構え（刀の武将。StanceChance 0 の敵は使わない）。
            if (CanStance(senses) && _random.NextDouble() < _settings.StanceChance)
            {
                EnterStance();
                return;
            }
            // 霧隠れ：後ろへ跳んで霧に消え、背後に現れて斬る（暗殺者の武将。VanishChance 0 の敵は使わない）。
            if (_settings.VanishChance > 0f && _vanishCooldown <= 0f
                && senses.Distance >= _settings.VanishRange.x && senses.Distance <= _settings.VanishRange.y
                && _random.NextDouble() < _settings.VanishChance)
            {
                EnterVanish();
                return;
            }
            // 懐に潜り込まれた：ステップで下がって間合いを取り直す（槍の武将。StepChance 0 の敵は使わない）。
            if (_settings.StepChance > 0f && _stepCooldown <= 0f && senses.Distance < _settings.StepRange
                && _random.NextDouble() < _settings.StepChance)
            {
                EnterStep();
                return;
            }
            // 間合いを測る：中距離なら、ときどきプレイヤーの周りを横歩きで回る（続けては回らない）。
            if (!_lastWasStrafe && _settings.StrafeChance > 0f
                && senses.Distance >= _settings.StrafeRange.x && senses.Distance <= _settings.StrafeRange.y
                && _random.NextDouble() < _settings.StrafeChance)
            {
                EnterStrafe();
                return;
            }
            _lastWasStrafe = false;
            if (TryStartAttack(senses)) return;
            if (senses.Distance > _settings.StopDistance)
            {
                Enter(BossState.Chase, AnimWalk);
                return;
            }
            // 近いが角度の合う技が無い：大きくずれていれば旋回、そうでなければ少し合わせて考え直す。
            if (Mathf.Abs(senses.SignedAngle) > _settings.TurnThreshold) { EnterTurn(senses.SignedAngle); return; }
            EnterObserve(0.3f);
        }

        bool TryStartAttack(in BossSenses senses)
        {
            int index = BossAttackSelector.Select(_attacks, _phase.Value, senses.Distance, senses.AbsAngle,
                                                  _lastAttackIndex, _cooldowns, _random.NextDouble());
            if (index < 0) return false;

            _followUpsLeft = Mathf.Max(0, _settings.MaxFollowUps);
            StartAttack(index, 0.2f, senses.Distance);
            return true;
        }

        /// <summary>技を始める（最初の技・連携技の共通処理）。ディレイにするかはここで決める。</summary>
        void StartAttack(int index, float fade, float distance, bool forceDelay = false, bool unblockable = false, bool allowFeint = true)
        {
            var def = _attacks[index];
            // 踏み込みは「プレイヤーの 2.5m 手前まで」に縮める（遠ければ最大距離まで、近ければ最大の 3 割は必ず踏み込む）。
            // 飛びかかりが目の前のプレイヤーを大きく飛び越してしまわないように。
            // 踏み込みを大きく（LungeScale）。踏み込みの無い技にも最低の踏み込み（MinLunge）を付け、振りかぶりから当たるまでの間に前へ出る。
            float baseLunge = Mathf.Max(def.LungeDistance, _settings.MinLunge);
            float lunge = baseLunge * (_settings.LungeScale > 0f ? _settings.LungeScale : 1f);
            float minRatio = _settings.LungeMinRatio > 0f ? _settings.LungeMinRatio : 0.3f;
            _lungeThisAttack = lunge > 0f
                ? Mathf.Clamp(distance - 2.5f, lunge * minRatio, lunge)
                : 0f;
            if (def.LungeDistance > 0f) _lungeWindow = def.LungeWindow;
            else
            {
                // 技データに踏み込みの区間が無い：振りかぶり（予備動作）の間から最初の当たり区間の始まりまで。
                float firstHit = 1f;
                foreach (var h in def.Hits) firstHit = Mathf.Min(firstHit, h.Window.x);
                _lungeWindow = new Vector2(Mathf.Min(0.08f, firstHit * 0.3f), Mathf.Max(0.1f, firstHit));
            }
            CurrentAttackIndex = index;
            _lastAttackIndex = index;
            if (!float.IsPositiveInfinity(_cooldowns[index])) _cooldowns[index] = def.Cooldown * (_settings.CooldownScale > 0f ? _settings.CooldownScale : 1f); // 難度調整でクールダウン短縮
            float delayChance = def.DelayChance > 0f
                ? Mathf.Min(0.75f, def.DelayChance + _settings.DelayBonus)
                : (_settings.DelayBonus > 0f && def.TrackUntil > 0.1f && def.Hits != null && def.Hits.Count > 0
                    ? _settings.DelayBonus * (_phase.Value >= 2 ? 1.2f : 0.8f) : 0f);
            _delayState = forceDelay || (delayChance > 0f && _random.NextDouble() < delayChance) ? 1 : 0;
            // ガード不能：頭の赤い光芒で予告（ディレイの溜めと同じ合図）。連携で続く技は普通に戻す。
            CurrentAttackUnblockable = unblockable;
            if (unblockable) TelegraphSerial++;
            // 光りとフェイント：溜め・ガード不能の技・予告からの大技はフェイントしない（合図を出した技は本当に来る）。
            _glintFired = false;
            float feintChance = _settings.FlinchDamage > 0f ? KnightFeintChance
                : _phase.Value >= 2 ? BossPhase2FeintChance
                : (_settings.DelayBonus > 0f ? BossPhase1FeintChance : 0f);
            _feintPlanned = allowFeint && _delayState == 0 && !unblockable && !def.ForceFollowUp && def.Hits != null && def.Hits.Count > 0
                            && def.TrackUntil > 0.05f && _random.NextDouble() < feintChance;
            _impactWindowsFired = 0;
            _attackShotsFired = 0;
            AttackSerial++;
            Enter(BossState.Attack, def.StateName, fade);
        }

        /// <summary>旋回アニメで向き直る。プレイヤーが後ろ寄り（135° 超）なら 180°、そうでなければ左右 90°。</summary>
        void EnterTurn(float signedAngle)
        {
            if (Mathf.Abs(signedAngle) > 135f)
            {
                _turnDegrees = 180f;
                Enter(BossState.Turn, AnimTurn180, 0.25f);
            }
            else if (signedAngle > 0f)
            {
                _turnDegrees = 90f;
                Enter(BossState.Turn, AnimTurnR, 0.25f);
            }
            else
            {
                _turnDegrees = -90f;
                Enter(BossState.Turn, AnimTurnL, 0.25f);
            }
        }

        void EnterStrafe()
        {
            _lastWasStrafe = true;
            _strafeDir = _random.NextDouble() < 0.5 ? -1f : 1f;
            Enter(BossState.Strafe, _strafeDir > 0f ? AnimStrafeR : AnimStrafeL, 0.35f);
            _stateTimer = Mathf.Lerp(_settings.StrafeSeconds.x, _settings.StrafeSeconds.y, (float)_random.NextDouble());
        }

        /// <summary>
        /// ステップ：後ろ（Step_B）か左右（Step_L/R）へ素早く跳ぶ。クリップはその場で跳ぶ（ルートの前後左右は捨てている）ので、
        /// 動きは StepDistance を StepSeconds で割った等速で付ける。
        /// </summary>
        void EnterStep()
        {
            _stepCooldown = _settings.StepCooldown;
            _lastWasStrafe = false;
            float seconds = Mathf.Max(0.1f, _settings.StepSeconds);
            float speed = _settings.StepDistance / seconds;
            string anim;
            if (_random.NextDouble() < _settings.StepSideRatio)
            {
                float dir = _random.NextDouble() < 0.5 ? -1f : 1f;
                // 横へ跳ぶ時も少し下がる（真横だと間合いが変わらない）。
                _stepVelocity = new Vector2(dir * speed * 0.85f, -speed * 0.5f);
                anim = dir > 0f ? AnimStepR : AnimStepL;
            }
            else
            {
                _stepVelocity = new Vector2(0f, -speed);
                anim = AnimStepB;
            }
            Enter(BossState.Step, anim, 0.1f);
            _stateTimer = seconds;
        }

        /// <summary>
        /// 霧隠れ：後ろへ跳び（AnimVanish）、VanishOutSeconds で姿を消す → VanishSeconds 後にプレイヤーの背後へ現れて VanishAttack を出す。
        /// 消えている間は ApplyDamage を受け付けない（Presenter が姿と食らい判定も切る）。
        /// </summary>
        bool CanStance(in BossSenses senses) =>
            _settings.StanceChance > 0f && _stanceCooldown <= 0f
            && senses.Distance >= _settings.StanceRange.x && senses.Distance <= _settings.StanceRange.y;

        /// <summary>
        /// 居合の構え：刀を納めて腰を落とし（AnimStance）、StanceSeconds 待つ。頭が光る予告（TelegraphSerial）。
        /// 斬りかかられたら受け流して返しの居合（StanceCounterAttack）、斬りかかられなければ踏み込みの居合（StanceReleaseAttack）。
        /// プレイヤーの答え：構えには斬りかからず、踏み込みの居合を避ける・弾く（返しの居合もジャストガードで弾ける）。
        /// </summary>
        void EnterStance()
        {
            _stanceCooldown = _settings.StanceCooldown;
            _lastWasStrafe = false;
            _stanceCounterPending = false;
            Enter(BossState.Stance, AnimStance, 0.15f);
            _stateTimer = Mathf.Max(0.3f, _settings.StanceSeconds);
            StanceSerial++;
            TelegraphSerial++;
        }

        /// <summary>構えに入るたびに増える番号（Presenter が刀の光・音を出す）。</summary>
        public int StanceSerial { get; private set; }
        /// <summary>構えに斬りかかられて返しの居合を出すたびに増える番号。</summary>
        public int CounterSerial { get; private set; }
        /// <summary>今構えているか。</summary>
        public bool IsInStance => _state.Value == BossState.Stance;

        /// <summary>直前の ApplyDamage を構えで受け流したか（1 回読んだら消える）。Presenter はヒット演出の代わりに弾きの演出を出す。</summary>
        public bool ConsumeDeflected()
        {
            bool d = _lastHitDeflected;
            _lastHitDeflected = false;
            return d;
        }

        void EnterVanish()
        {
            _vanishCooldown = _settings.VanishCooldown;
            _lastWasStrafe = false;
            _vanishHidden = false;
            Enter(BossState.Vanish, AnimVanish, 0.1f);
            _stateTimer = Mathf.Max(0.05f, _settings.VanishOutSeconds);
        }

        /// <summary>
        /// 霧への大跳躍：踏み切り（AnimLeapStart）→ 進捗 LeapTakeOffPoint で高く上がり → 霧の上で消える（LeapAimSerial＝着地点を決める）
        /// → LeapHangSeconds 後に着地点の真上から落ちる（LeapDropSerial）→ 着地（AnimLeapLand、LeapImpactSerial＝衝撃波）→ 隙。
        /// 跳んでいる間は向き直らない・押し合いなし・体幹が削れない（IsAirborne）、消えている間は斬れない（IsVanished）。
        /// </summary>
        void EnterLeap()
        {
            _leapCooldown = _settings.LeapCooldown;
            _lastWasStrafe = false;
            _leapStage = 0;
            Enter(BossState.Leap, AnimLeapStart, 0.15f);
            _stateTimer = 3f; // 安全弁（踏み切りのクリップの進捗が取れない時）
        }

        void TickLeap(float nt, float deltaTime)
        {
            if (_leapStage < 4) _stateTimer -= deltaTime; // 着地の姿勢は FinishedOrTimedOut が自分で数える
            switch (_leapStage)
            {
                case 0: // 踏み切り：しゃがんで跳ぶ瞬間まで
                    if ((nt >= 0f && nt >= _settings.LeapTakeOffPoint) || _stateTimer <= 0f)
                    {
                        _leapStage = 1;
                        SetAltitude(_settings.LeapAltitude, Mathf.Max(0.05f, _settings.LeapRiseSeconds));
                        Enter(BossState.Leap, AnimLeapAir, 0.1f);
                        _stateTimer = _settings.LeapRiseSeconds;
                    }
                    break;
                case 1: // 上昇
                    if (_stateTimer <= 0f)
                    {
                        _leapStage = 2;
                        LeapAimSerial++;
                        _stateTimer = Mathf.Max(0.1f, _settings.LeapHangSeconds);
                    }
                    break;
                case 2: // 霧の上で消えている（着地点の予告が出ている）
                    if (_stateTimer <= 0f)
                    {
                        _leapStage = 3;
                        LeapDropSerial++;
                        SetAltitude(0f, Mathf.Max(0.05f, _settings.LeapFallSeconds));
                        _stateTimer = _settings.LeapFallSeconds + 0.5f;
                    }
                    break;
                case 3: // 落下（潜ったヘビは浮上）：地面に着いた（地上へ出た）瞬間に衝撃波。LeapAltitude が負＝地中へ潜る大跳躍
                    if (Mathf.Abs(CurrentAltitude) <= 0.3f || _stateTimer <= 0f)
                    {
                        _leapStage = 4;
                        CurrentAltitude = 0f;
                        _targetAltitude = 0f;
                        LeapImpactSerial++;
                        Enter(BossState.Leap, AnimLeapLand, 0.05f);
                    }
                    break;
                default: // 着地の姿勢 → 続けて跳ぶか、隙
                    if (FinishedOrTimedOut(nt, 0.9f, deltaTime))
                    {
                        if (_pendingPhaseShift) { EnterPhaseShift(); break; }
                        if (_leapsLeft > 0)
                        {
                            _leapsLeft--;
                            _leapStage = 0;
                            Enter(BossState.Leap, AnimLeapStart, 0.1f);
                            _stateTimer = 3f;
                            break;
                        }
                        Enter(BossState.Recover, AnimIdle);
                        _stateTimer = _settings.LeapRecoverySeconds / AnimationSpeed;
                    }
                    break;
            }
        }

        BossAttackDefinition _grabDef;

        /// <summary>
        /// 捕まえた（プレイヤー側で捕まったと決まった）：締め上げのステートへ。技の最中で、その技に GrabHoldState があれば true。
        /// 締め上げの間は当たり判定を出さず、向きも変えない。終わり（EndGrabHold・安全弁）で技の隙へ。
        /// </summary>
        public bool BeginGrabHold()
        {
            if (_state.Value != BossState.Attack || CurrentAttackIndex < 0 || CurrentAttackIndex >= _attacks.Count) return false;
            var def = _attacks[CurrentAttackIndex];
            if (string.IsNullOrEmpty(def.GrabHoldState)) return false;
            _grabDef = def;
            Enter(BossState.Grab, def.GrabHoldState, 0.12f);
            _stateTimer = def.GrabSeconds + 1.5f; // 安全弁（ふつうはプレイヤーが離された知らせで終わる）
            return true;
        }

        /// <summary>締め上げを終える（投げ捨てた・振りほどかれた）。技の隙へ（振りほどかれた時は少し長く崩れる）。</summary>
        public void EndGrabHold(bool brokenFree = false)
        {
            if (_state.Value != BossState.Grab || _grabDef == null) return;
            EnterRecover(_grabDef);
            if (brokenFree) _stateTimer += 0.8f / Mathf.Max(0.1f, AnimationSpeed);
        }

        void EnterRecover(BossAttackDefinition def)
        {
            // 立ち姿勢で終わる技は、その姿勢から待機へ戻るクリップを再生する（待機へ直接フェードすると体が滑る）。
            _recoverWaitsForAnim = !string.IsNullOrEmpty(def.RecoveryAnimation);
            Enter(BossState.Recover, _recoverWaitsForAnim ? def.RecoveryAnimation : AnimIdle, _recoverWaitsForAnim ? 0.25f : 0.35f);
            _stateTimer = def.RecoverySeconds * (_settings.RecoveryScale > 0f ? _settings.RecoveryScale : 1f) / AnimationSpeed; // 難度調整で隙を短縮
        }

        void EnterObserve(float? seconds = null, float fade = DefaultFade)
        {
            Enter(BossState.Observe, AnimIdle, fade);
            float min = _settings.ObserveSeconds.x, max = _settings.ObserveSeconds.y;
            float t = seconds ?? Mathf.Lerp(min, max, (float)_random.NextDouble());
            // 第 2 形態は様子見が短い（攻撃の間隔が詰まって苛烈になる）。
            _stateTimer = _phase.Value >= 2 ? t * 0.5f : t;
        }

        void EnterTakeOff()
        {
            _takeOffGustDone = false;
            BuildAirPlan();
            Enter(BossState.TakeOff, AnimTakeOff);
        }

        void EnterAirHover()
        {
            if (_settings.AirCircleSpeed > 0f)
            {
                // 旋回飛行（前へ飛ぶアニメ）。高さは滞空の高さへ戻す（急襲のあとなど）。
                Enter(BossState.AirHover, AnimFly, 0.4f);
                _stateTimer = Mathf.Lerp(_settings.AirCircleSeconds.x, _settings.AirCircleSeconds.y, (float)_random.NextDouble());
                if (_targetAltitude < _settings.FlightAltitude) SetAltitude(_settings.FlightAltitude, 1.2f);
            }
            else
            {
                Enter(BossState.AirHover, AnimHover);
                _stateTimer = _settings.AirHoverSeconds / AnimationSpeed;
            }
        }

        /// <summary>空中の次の行動へ（予定表の先頭）。予定を使い切ったら急降下して着地。</summary>
        void NextAirAction()
        {
            if (_airPlan.Count == 0) { EnterDive(); return; }
            var action = _airPlan[0];
            _airPlan.RemoveAt(0);
            switch (action)
            {
                case AirAction.Volley: EnterAirAttack(); break;
                case AirAction.Swoop: EnterSwoop(); break;
                default: EnterAirBreath(); break;
            }
        }

        /// <summary>飛行の予定表を作る：斉射・急襲・ブレスを混ぜる（最初は斉射）。</summary>
        void BuildAirPlan()
        {
            _airPlan.Clear();
            for (int i = 0; i < _settings.VolleysPerFlight; i++) _airPlan.Add(AirAction.Volley);
            for (int i = 0; i < _settings.AirSwoops; i++) _airPlan.Add(AirAction.Swoop);
            for (int i = 0; i < _settings.AirBreaths; i++) _airPlan.Add(AirAction.Breath);
            // 2 番目以降をシャッフル（毎回違う順番で来る）。
            for (int i = _airPlan.Count - 1; i > 1; i--)
            {
                int j = 1 + _random.Next(i);
                (_airPlan[i], _airPlan[j]) = (_airPlan[j], _airPlan[i]);
            }
            _circleDir = _random.NextDouble() < 0.5 ? -1f : 1f;
        }

        void EnterSwoop()
        {
            _swoopPhase = 0;
            _swoopTimer = 0f;
            AttackSerial++; // 新しい一振り（多段防止）
            Enter(BossState.Swoop, AnimFly, 0.3f);
            SetAltitude(_settings.SwoopAltitude, 1.3f);
        }

        /// <summary>
        /// 急襲：プレイヤーへ向かって低空で突っ込み（接近）、近づいたら向きを固定して爪と顎でかすめ（かすめる）、
        /// そのまま飛び抜けて上昇する（上昇）。向きを固定するので、横へ避ければかわせる。
        /// </summary>
        void TickSwoop(in BossSenses senses, float deltaTime)
        {
            _swoopTimer += deltaTime;
            MoveSpeed = _settings.SwoopSpeed * AnimationSpeed;
            switch (_swoopPhase)
            {
                case 0: // 接近：プレイヤーへ向き直りながら突っ込む
                    TurnSpeed = 150f * AnimationSpeed;
                    if (senses.Distance < 8f || _swoopTimer > 4f) { _swoopPhase = 1; _swoopTimer = 0f; }
                    break;
                case 1: // かすめる：向き固定・爪と顎が当たる
                    _activeHits.Add(new BossHitWindow { Part = "ClawR", Window = Vector2.up, Damage = _settings.SwoopDamage });
                    _activeHits.Add(new BossHitWindow { Part = "ClawL", Window = Vector2.up, Damage = _settings.SwoopDamage });
                    _activeHits.Add(new BossHitWindow { Part = "Head", Window = Vector2.up, Damage = _settings.SwoopDamage });
                    _activeWindowIndex = 0;
                    if (_swoopTimer > 0.9f) { _swoopPhase = 2; _swoopTimer = 0f; SetAltitude(_settings.FlightAltitude, 1.2f); }
                    break;
                default: // 上昇：飛び抜けて高度を戻す
                    MoveSpeed *= 0.6f;
                    if (_swoopTimer > 1.1f) EnterAirHover();
                    break;
            }
        }

        void EnterAirBreath()
        {
            AttackSerial++;
            Enter(BossState.AirBreath, AnimAirRoar, 0.3f);
        }

        /// <summary>
        /// 空中ブレス：咆哮クリップ（口を大きく開ける 0.3〜0.7）の間、地面のプレイヤーへ向けてブレスを吐く。
        /// 3 区間に分けて当てる（浴び続けると 3 回。横へ抜ければ 1 回で済む）。溜めの間はプレイヤーへ向き直る。
        /// </summary>
        void TickAirBreath(float nt, float deltaTime)
        {
            BreathAimWeight = 1f; // 空中からは地面のプレイヤーを狙う
            if (nt < 0f)
            {
                TurnSpeed = _settings.TurnSpeed * 1.5f * AnimationSpeed;
                _stateTimer += deltaTime;
                if (_stateTimer >= _settings.MaxStateSeconds) EnterAirHover();
                return;
            }
            _stateTimer = 0f;
            // 吐いている間もゆっくり追う＝薙ぎ払い。
            TurnSpeed = (nt < 0.3f ? 120f : 45f) * AnimationSpeed;
            for (int i = 0; i < 3; i++)
            {
                float from = 0.3f + i * 0.135f, to = from + 0.135f;
                if (nt < from || nt > to) continue;
                _activeHits.Add(new BossHitWindow { Part = "Breath", Window = new Vector2(from, to), Damage = _settings.BreathDamage });
                _activeWindowIndex = i;
            }
            if (nt >= 0.9f) EnterAirHover();
        }

        void EnterAirAttack()
        {
            _shotsFired = 0;
            Enter(BossState.AirAttack, AnimAirRoar);
        }

        void EnterDive()
        {
            Enter(BossState.Dive, AnimFly);
            // 急降下は短時間で低空へ（アニメが体を持ち上げているので、高さ 0 でも「低空を滑空」に見える）。
            SetAltitude(0f, 0.8f);
        }

        void EnterLanding()
        {
            _landingImpactDone = false;
            Enter(BossState.Landing, AnimLanding);
            SetAltitude(0f, 0.3f);
        }

        /// <summary>
        /// 空中からエネルギー弾を斉射する。咆哮クリップを「溜め→発射」に見立て、進捗 0.35〜0.7 の間に
        /// ShotsPerVolley 発を等間隔で撃つ（撃つ瞬間は ProjectileSerial を増やすだけ。狙いと発射は Presenter）。
        /// 溜めの間（0.3 まで）はプレイヤーの方を向き続ける。
        /// </summary>
        void TickAirAttack(float nt, float deltaTime)
        {
            if (nt < 0f)
            {
                TurnSpeed = _settings.TurnSpeed * 1.5f * AnimationSpeed;
                _stateTimer += deltaTime;
                if (_stateTimer >= _settings.MaxStateSeconds) EnterAirHover();
                return;
            }
            _stateTimer = 0f;
            if (nt < 0.3f) TurnSpeed = _settings.TurnSpeed * 1.5f * AnimationSpeed;

            int shots = Mathf.Max(1, _settings.ShotsPerVolley);
            while (_shotsFired < shots)
            {
                float shotTime = shots == 1 ? 0.5f : 0.35f + 0.35f * _shotsFired / (shots - 1);
                if (nt < shotTime) break;
                _shotsFired++;
                ProjectileSerial++;
            }

            if (nt >= 0.9f)
            {
                // 予定がまだあれば旋回飛行へ。最後なら間を空けず、そのまま急降下（一時停止して見えないように）。
                if (_airPlan.Count > 0) EnterAirHover(); else EnterDive();
            }
        }

        /// <summary>目標の高さと、そこへ到達するまでの秒数を設定する（速さは距離÷秒数）。</summary>
        void SetAltitude(float target, float seconds)
        {
            _targetAltitude = target;
            _altitudeSpeed = Mathf.Abs(target - CurrentAltitude) / Mathf.Max(0.05f, seconds);
        }

        void EnterPhaseShift()
        {
            _pendingPhaseShift = false;
            _phaseShiftStarted = true;
            EnterRoar(BossState.PhaseShift);
        }

        /// <summary>咆哮（戦闘開始・形態変化）に入る。声の瞬間の通知をリセットしておく。</summary>
        void EnterRoar(BossState state)
        {
            _roarDone = false;
            Enter(state, AnimRoar);
        }

        void Enter(BossState state, string animation, float fade = DefaultFade)
        {
            if (state == BossState.KnockdownStart)
            {
                _deathblowTaken = false;
                _deathblowHold = 0f;
                _knockdownCount++; // ブレイク回数を記録し、2 回目以降の最大体幹を底上げする
            }
            _state.Value = state;
            if (state != BossState.Attack) CurrentAttackIndex = -1;
            _stateTimer = 0f;
            Animation = animation;
            AnimationFade = fade;
            AnimationSerial++;
        }

        /// <summary>咆哮・ダウンなど「クリップを最後まで見せる」ステートの終了判定（進捗 or 安全弁）。</summary>
        bool FinishedOrTimedOut(float nt, float endPoint, float deltaTime)
        {
            if (nt >= endPoint) return true;
            _stateTimer += deltaTime;
            // 進捗が取れている間は安全弁を進めない（長いクリップを途中で切らないように）。
            if (nt >= 0f) _stateTimer = 0f;
            return _stateTimer >= _settings.MaxStateSeconds;
        }

        void TickPoiseRegen(float deltaTime)
        {
            _sinceLastHit += deltaTime;
            if (_postKnockdownTimer > 0f) _postKnockdownTimer -= deltaTime;
            if (IsKnockedDown || _state.Value == BossState.Dead) return;
            if (_sinceLastHit < _settings.PoiseRegenDelay) return;
            float mul = _settings.PoiseRegenMultiplier > 0f ? _settings.PoiseRegenMultiplier : 1f; // 遅延が過ぎた後は速く戻す
            _poise.Value = Mathf.Min(CurrentMaxPoise, _poise.Value + _settings.PoiseRegenPerSecond * mul * deltaTime);
        }

        int _knockdownCount;       // これまでに体幹ブレイク（ダウン）した回数
        float _postKnockdownTimer; // ダウン明けの「削れにくい期間」の残り秒

        /// <summary>1 回の体幹ブレイクごとに増える体幹耐性の倍率（+45%/回、最大 5 回分＝3.25 倍まで）。</summary>
        public const float PoiseGrowthPerBreak = 0.45f;

        /// <summary>現在の最大体幹（ブレイクされるたびに増え、2 回目以降の連続ブレイクを防ぐ）。</summary>
        public float CurrentMaxPoise => _settings.MaxPoise * (1f + Mathf.Min(_knockdownCount, 5) * PoiseGrowthPerBreak);

        /// <summary>これまでに体幹ブレイク（ダウン）した回数。</summary>
        public int KnockdownCount => _knockdownCount;

        public void Dispose()
        {
            _state.Dispose();
            _hp.Dispose();
            _poise.Dispose();
            _phase.Dispose();
        }
    }
}

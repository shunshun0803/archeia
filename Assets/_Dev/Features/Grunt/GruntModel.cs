using System;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>雑魚（遺跡の機械兵）の調整値。1 種類の雑魚につき 1 つ（Inspector で調整）。</summary>
    [Serializable]
    public struct GruntSettings
    {
        [Header("体力")]
        public float MaxHp;

        [Header("移動")]
        [Tooltip("遠くから近づく速さ(m/s)。走りアニメ")]
        public float RunSpeed;
        [Tooltip("輪の中で位置を合わせる速さ(m/s)。歩きアニメ")]
        public float WalkSpeed;
        [Tooltip("これより遠ければ走る(m)")]
        public float RunDistance;
        [Tooltip("向き直る速さ(度/秒)")]
        public float TurnSpeed;

        [Header("攻撃")]
        [Tooltip("攻撃を出す距離(m)。攻撃の番が来たら、ここまで詰めてから振る")]
        public float AttackRange;
        [Tooltip("振りかぶりの間にここまで踏み込む(m、プレイヤーとの中心間の水平距離)。0 以下なら AttackRange×0.5。" +
                 "攻撃クリップはその場で振る（Root Motion OFF）ので、AttackRange の位置のままだと剣先が届かない")]
        public float StrikeDistance;
        [Tooltip("振りかぶりの間だけ向き直る（クリップ進捗）。ここを過ぎたら向き固定＝避けられる")]
        public float TrackUntil;
        [Tooltip("当たり区間（クリップ進捗）")]
        public Vector2 HitWindow;
        [Tooltip("攻撃の終わり（クリップ進捗）。ここで隙へ")]
        public float EndPoint;
        [Tooltip("攻撃後の隙(秒)")]
        public float RecoverySeconds;
        public float Damage;

        [Header("被弾")]
        [Tooltip("のけぞりの長さ(秒)")]
        public float FlinchSeconds;
        [Tooltip("普通の被弾で押される距離(m)")]
        public float KnockbackDistance;
        [Tooltip("この威力以上の一撃で吹き飛ぶ（コンボの締め・スキルなど）")]
        public float LaunchDamage;
        [Tooltip("吹き飛ぶ初速（x=後ろへ m/s, y=上へ m/s）")]
        public Vector2 LaunchVelocity;
        [Tooltip("起き上がりが終わる（クリップ進捗）。起き上がりクリップ Getting Up は 0.63 付近で立ち上がりきる")]
        public float GetUpEndPoint;
        [Tooltip("倒れ〜起き上がりの最長(秒)。アニメの進捗が取れない時の安全弁")]
        public float DownSeconds;
        [Tooltip("撃破されてから消えるまで(秒)")]
        public float CorpseSeconds;

        [Header("盾（盾兵）")]
        [Tooltip("正面のこの半角(度)以内から来た攻撃を盾で弾く。0 なら盾なし")]
        public float GuardHalfAngle;
        [Tooltip("この威力以上の一撃（または吹き飛ばす一撃）は盾ごと崩す")]
        public float GuardBreakDamage;
        [Tooltip("盾を崩されてよろめく時間(秒)。この間は無防備")]
        public float GuardBrokenSeconds;
        [Tooltip("大盾（重装兵）：正面の一撃は威力に関係なく受け止める。貫けるのは技（スキル・派生・無双乱舞）と吹き飛ばす一撃だけ。" +
                 "受け止めるたびに体幹が削れ、削り切ると盾ごと崩れてよろめく（GuardBrokenSeconds の間、被ダメ倍率）")]
        public bool GuardAll;
        [Tooltip("大盾で受け止めた時に体幹を削る割合（受けた威力×これ）")]
        public float BlockPoiseRatio;

        [Header("遠距離（射手）")]
        [Tooltip("ON なら剣で斬りかからず、離れた所から光弾を撃つ")]
        public bool Ranged;
        [Tooltip("撃つ距離（x=これより近いと撃たない＝輪の外で待つ、y=これより遠いと近づく）(m)")]
        public Vector2 FireRange;
        [Tooltip("撃つ動作（Cast）の中で光弾を放つ進捗")]
        public float FirePoint;
        [Tooltip("撃つ動作の終わり（進捗）")]
        public float CastEndPoint;
        [Tooltip("光弾の速さ(m/s)")]
        public float ProjectileSpeed;

        [Header("体幹（隊長）")]
        [Tooltip("体幹。0 なら無し。あると普通の被弾ではのけぞらず（スーパーアーマー）、削り切るとダウン")]
        public float Poise;
        [Tooltip("体幹が崩れてダウンしている間のダメージ倍率")]
        public float DownDamageMultiplier;
        [Tooltip("【2026-11-16 試遊「分隊長の体幹はいらない、ラストライトやりやすすぎる」】軽い一撃でのけぞらない（スーパーアーマー）。" +
                 "体幹ゲージを廃止した隊長・拠点兵長の代わりの単純なルール：強攻撃・技・吹き飛ばす一撃だけがのけぞらせる（ダメージは普通に入る）。" +
                 "体幹（Poise）が 0 でもこれが ON ならこの扱い。体幹が崩れる仕組み＝とどめの組みの機会は無くなる")]
        public bool SuperArmor;
        [Tooltip("無双アーマー制：盾の完全無効ブロックを廃止し、Poise をアーマーゲージとして扱う（残存中は HP 被ダメ軽減、通常でも削れ、特殊攻撃・スキルで 2.5 倍粉砕）")]
        public bool ArmorMode;

        [Header("潜り兵（第 2 章）")]
        [Tooltip("浅瀬に潜って背後から現れる")]
        public bool Dives;
        [Tooltip("潜ってから次に潜れるまで(秒)")]
        public float DiveCooldown;
        [Tooltip("水の中にいる時間(秒)＝背後へ回り込む時間")]
        public float SubmergedSeconds;
        [Tooltip("プレイヤーがこの距離(m)以内の時だけ潜る")]
        public float DiveRange;

        [Header("霧影兵（第 3 章）")]
        [Tooltip("霧の中では姿が溶けて見えず、刃もロックオンも通らない。灯籠の光の中かプレイヤーのすぐ近くで実体化する")]
        public bool FogShade;
        [Tooltip("霧に溶けている間の移動の速さの倍率（霧の中を素早く回り込む）")]
        public float VeilSpeedScale;

        [Header("動きの幅（2026-10-21「雑魚の動きも増やして」）")]
        [Tooltip("プレイヤーが近くで振りかぶった時に、後ろ・横へ跳んで避ける確率（0 で避けない）")]
        public float DodgeChance;
        [Tooltip("斬った後に後ろへ跳んで間合いを取る確率")]
        public float BackstepChance;
        [Tooltip("避ける・下がる跳びの速さ(m/s)と長さ(秒)、次に跳べるまで(秒)")]
        public float DodgeSpeed;
        public float DodgeSeconds;
        public float DodgeCooldown;
        [Tooltip("攻撃の番が来た時、少し離れた所（LungeRange）から一気に突っ込んで斬る確率（0 でしない）")]
        public float LungeChance;
        public Vector2 LungeRange;
        [Tooltip("飛び込み斬りの突っ込む速さ(m/s)")]
        public float LungeSpeed;
        [Tooltip("飛び込み斬りの当たり区間・終わり（クリップ進捗。主人公のダッシュ攻撃と同じクリップ）")]
        public Vector2 LungeHitWindow;
        public float LungeEndPoint;
        [Tooltip("屋根・基壇の上から、下を通るプレイヤーへ飛び降りて斬りかかる確率（0 でしない）。2026-10-21「屋根から飛び降りて襲ってくる雑魚も」")]
        public float DropChance;
        [Tooltip("飛び降りるのは、プレイヤーよりこれ以上高い所にいて、DropRange 以内の時(m)")]
        public float DropMinHeight;
        public float DropRange;
        [Tooltip("飛び降りの滞空(秒)。この時間でプレイヤーの手前へ落ちるよう初速を決める")]
        public float DropSeconds;
        [Tooltip("着地の一撃のダメージ（Damage に掛ける倍率）と範囲(m)")]
        public float DropDamageScale;
        public float DropRadius;

        [Header("雷槍兵（第 5 章）")]
        [Tooltip("嵐の目が近い間は帯電する（速い・痛い・触れると痺れる）。帯電中に近くへ落ちた雷が連鎖して即死する")]
        public bool IsStormSpear;
        [Tooltip("帯電中の移動の速さの倍率")]
        public float ChargedSpeedScale;
        [Tooltip("帯電中の攻撃力の倍率")]
        public float ChargedDamageScale;

        public static GruntSettings Default => new GruntSettings
        {
            DodgeChance = 0.22f,
            BackstepChance = 0.3f,
            DodgeSpeed = 7.5f,
            DodgeSeconds = 0.36f,
            DodgeCooldown = 3f,
            LungeChance = 0.35f,
            LungeRange = new Vector2(3.5f, 7.5f),
            LungeSpeed = 11f,
            LungeHitWindow = new Vector2(0.22f, 0.34f),
            LungeEndPoint = 0.62f,
            DropChance = 0.9f,
            DropMinHeight = 2.2f,
            DropRange = 11f,
            DropSeconds = 0.75f,
            DropDamageScale = 2.5f,
            DropRadius = 2.4f,
            // 無双の雑魚：通常攻撃 2 発で倒れる。1 発 = 10 × DifficultyTuning.PlayerDamageScale(0.85) = 8.5 なので 2 発で 17。
            // 20 だと 3 発かかって「無双できない」（2026-11-28 試遊）→ 16。
            MaxHp = 16f,
            RunSpeed = 4.5f,
            WalkSpeed = 1.6f,
            RunDistance = 7f,
            TurnSpeed = 360f,
            AttackRange = 2.1f,
            StrikeDistance = 1.0f, // 実測：2.08m で振ると剣先が食らい判定まで 1.3m 足りなかった
            TrackUntil = 0.3f,
            HitWindow = new Vector2(0.32f, 0.48f),
            EndPoint = 0.75f,
            RecoverySeconds = 0.8f,
            Damage = 3f,           // 囲まれても削られすぎない（同時に殴るのは 2 体まで）。近接が当たるようになって 5 では強すぎた
            FlinchSeconds = 0.35f,
            KnockbackDistance = 1.2f,
            LaunchDamage = 25f,
            LaunchVelocity = new Vector2(11f, 8f), // 派手に飛ばす（滞空 ≒ 2×8/20 = 0.8 秒・約 9m）
            GetUpEndPoint = 0.62f,
            DownSeconds = 4f,
            CorpseSeconds = 1.2f,  // 倒れてすぐ光の粒になって散る（無双はテンポ優先）
            DownDamageMultiplier = 1f,
        };

        /// <summary>
        /// 章ごとの難しさ：HP・体幹に hp 倍、攻撃に damage 倍、攻撃後の隙に recovery 倍を掛けた設定（第 2 章は 1.3 / 1.3 / 0.85）。
        /// 種類ごとの性格（盾・射手・体幹）はそのまま、全体だけ重くする。
        /// </summary>
        public GruntSettings Harder(float hp, float damage, float recovery)
        {
            var s = this;
            // 【2026-11-28 試遊「雑魚敵に対して無双できない」】ふつうの雑魚（剣兵・盾兵・射手・潜り兵・霧影兵・雷槍兵）は
            // どの章でも通常攻撃 2 発で倒れる＝HP は章で増やさない。硬さを章ごとに足すのは強い種類（隊長・兵長・重装兵）だけ。
            if (IsStrongType)
            {
                s.MaxHp *= hp;
                s.Poise *= hp;
            }
            // 攻撃力の上げ幅は上限 MaxChapterDamageScale（1.2 倍）まで。章を重ねても雑魚の一撃が重くなりすぎない。
            s.Damage *= Mathf.Min(damage, MaxChapterDamageScale);
            s.RecoverySeconds *= recovery;
            return s;
        }

        /// <summary>章の難しさで攻撃力に掛けられる倍率の上限（ふつうの雑魚も強い種類も共通）。</summary>
        public const float MaxChapterDamageScale = 1.2f;

        /// <summary>強い種類（隊長・拠点兵長・重装兵）か：体幹・スーパーアーマー・大盾のどれかを持つ、または HP が 60 以上。</summary>
        public bool IsStrongType => Poise > 0f || SuperArmor || GuardAll || MaxHp >= 60f;

        /// <summary>
        /// 雷槍兵（第 5 章「嵐の海上要塞」）：長い槍を持つ。ふだんは間合いの長いふつうの槍兵だが、嵐の目が近い間（または拠点が嵐の拠点の間）は
        /// 帯電して 1.3 倍速く・1.4 倍痛く、当たると痺れてひるむ。触れるだけでも小さく痺れる。
        /// 【遊び】帯電中に近くへ雷が落ちると連鎖して一撃で倒れる＝呼び針で雷を誘って群れごと一掃できる。嵐が遠い間に戦っても良い。
        /// </summary>
        public static GruntSettings StormSpear
        {
            get
            {
                var s = Default;
                s.MaxHp = 16f;            // ふつうの雑魚＝通常攻撃 2 発（22 → 16、2026-11-28）
                s.RunSpeed = 4.8f;
                s.AttackRange = 2.9f;     // 槍の穂先は柄の先から約 1.9m。剣兵より 0.8m 遠くから突く
                s.StrikeDistance = 1.7f;
                s.HitWindow = new Vector2(0.34f, 0.5f);
                s.Damage = 4f;
                s.RecoverySeconds = 0.9f;
                s.LungeChance = 0.2f;     // 槍は突っ込みより間合いで戦う
                s.IsStormSpear = true;
                s.ChargedSpeedScale = 1.3f;
                s.ChargedDamageScale = 1.15f; // 1.4 → 1.15（2026-11-28 無双しやすく）
                return s;
            }
        }

        /// <summary>
        /// 潜り兵（第 2 章「水没した港」だけ）：浅瀬（足元の水が 0.15m 以上）にいる時、プレイヤーが近いと水に潜り、
        /// 1.1 秒かけて背後へ回り込んで飛び出しざまに斬る（攻撃の番を待たない＝不意打ち）。潜っている間は斬れない。
        /// 細身で HP は少なめ・足が速い。潮を引かせて市場を乾かすと潜れなくなる＝謎解きが戦いを楽にする。
        /// 【見分け】背びれと海緑の光。水しぶきと水面の光で潜る・現れる場所がわかる（背後を見れば避けられる）。
        /// </summary>
        public static GruntSettings Diver
        {
            get
            {
                var s = Default;
                s.MaxHp = 16f;
                s.RunSpeed = 5.2f;
                s.Dives = true;
                s.DiveCooldown = 5.5f;
                s.SubmergedSeconds = 1.1f;
                s.DiveRange = 11f;
                s.Damage = 4f;
                return s;
            }
        }

        /// <summary>
        /// 霧影兵（第 3 章「霧の湿地」だけ）：霧の中では体が溶けて赤い目だけが浮かび、刃もロックオンも通らない（FogVeil）。
        /// プレイヤーの周り（晴れている 4m）か灯籠の光の中に入ると実体化する＝斬りかかってくる瞬間に姿が現れる。
        /// 霧に溶けている間は 1.35 倍の速さで回り込む。細身で HP は少なめ、一撃は重め（霧から現れた一撃が痛い）。
        /// 【遊び】灯籠を灯して光の中で戦えば、遠くから姿が見え、ロックオンもスキルも当たる＝霧払いが戦いを楽にする。
        /// </summary>
        public static GruntSettings Shade
        {
            get
            {
                var s = Default;
                s.MaxHp = 16f;            // 18 → 16（通常攻撃 2 発、2026-11-28）
                s.RunSpeed = 5f;
                s.Damage = 5f;
                s.RecoverySeconds = 0.65f;
                s.FogShade = true;
                s.VeilSpeedScale = 1.35f;
                return s;
            }
        }

        /// <summary>
        /// 盾兵：正面 70° の通常攻撃（□、10〜12 ダメージ）を弾く。強攻撃・派生・蹴り・スキル（14 以上か吹き飛ばす一撃）で崩れ、
        /// 1.2 秒よろめいて無防備に。攻撃中（振っている間）は盾を下ろしている＝隙。少し硬く、少し遅い。
        /// </summary>
        public static GruntSettings Shield
        {
            get
            {
                var s = Default;
                s.DropChance = 0.6f;
                s.DodgeChance = 0f;      // 盾で受ける（避けない）
                s.BackstepChance = 0.2f;
                s.LungeChance = 0.2f;
                s.MaxHp = 16f;            // 30 → 16（盾を崩す・背後から＝通常攻撃 2 発。2026-11-28）
                s.RunSpeed = 3.8f;
                s.GuardHalfAngle = 70f;
                s.GuardBreakDamage = 14f;
                s.GuardBrokenSeconds = 1.2f;
                return s;
            }
        }

        /// <summary>
        /// 重装兵（第 2 章〜）：1.25 倍の体に凧形の大盾。正面からは通常攻撃も強攻撃も受け止める（体幹が削れる）。
        /// 技か吹き飛ばす一撃・横や後ろからなら通る。体幹は隊長の半分＝通常攻撃 4〜5 回受け止めさせると盾ごと崩れる。
        /// 振りが遅く重い（威力 8＝プレイヤーがひるむ）、向き直りも遅い＝回り込めば背中を取れる。
        /// カニのボス（正面は殻・横と後ろが弱点）の予習になる敵。
        /// </summary>
        public static GruntSettings Heavy
        {
            get
            {
                var s = Default;
                s.DropChance = 0f;       // 重い鎧は飛び降りない
                s.DodgeChance = 0f;      // 重い鎧は跳ばない（大盾で受けて押してくる）
                s.BackstepChance = 0f;
                s.LungeChance = 0f;
                s.MaxHp = 55f;
                s.RunSpeed = 3f;
                s.WalkSpeed = 1.2f;
                s.TurnSpeed = 150f;        // 向き直りが遅い（360 の雑魚より回り込みやすい）
                s.AttackRange = 2.6f;
                s.StrikeDistance = 1.3f;   // 1.25 倍の体（剣先も遠い）
                s.Damage = 8f;             // PlayerDamageSettings.FlinchDamageThreshold(8) 以上＝プレイヤーがひるむ
                s.RecoverySeconds = 1.3f;  // 振った後は盾が下りたまま長めに隙
                s.KnockbackDistance = 0.15f;
                s.GuardHalfAngle = 75f;
                s.GuardBreakDamage = 9999f; // 大盾は威力では崩れない（GuardAll）
                s.GuardBrokenSeconds = 2.2f;
                s.GuardAll = true;
                s.BlockPoiseRatio = 1f;
                s.Poise = 45f;             // 隊長(90)の半分
                s.DownDamageMultiplier = 1.5f;
                s.LaunchVelocity = new Vector2(4f, 5f); // 重い：少し浮いて倒れるだけ
                s.DownSeconds = 3.5f;
                s.CorpseSeconds = 1.6f;
                return s;
            }
        }

        /// <summary>射手：群れの外側（10〜16m）から、手に溜めた光弾を撃つ。打たれ弱い（通常攻撃 1 発半）。</summary>
        public static GruntSettings Archer
        {
            get
            {
                var s = Default;
                s.DropChance = 0f;       // 射手は高い所から撃ち続ける
                s.DodgeChance = 0.4f;    // 近寄られたら後ろへ跳んで撃つ間合いを取り直す
                s.BackstepChance = 0f;
                s.LungeChance = 0f;
                s.MaxHp = 14f;
                s.Ranged = true;
                s.FireRange = new Vector2(7f, 17f);
                s.FirePoint = 0.55f;       // SS_Put：右手が一番上に来る所（実測 0.6 付近）で放つ
                s.CastEndPoint = 0.8f;
                s.ProjectileSpeed = 16f;
                s.Damage = 5f;
                s.RecoverySeconds = 2.4f;  // 撃った後は長めに休む（弾幕にしない）
                return s;
            }
        }

        /// <summary>
        /// 隊長（大型）：体が大きく HP 大。体幹があるうちは普通の攻撃ではのけぞらず・吹き飛ばない（スーパーアーマー）。
        /// 体幹を削り切るとダウン（被ダメ 1.5 倍）、起き上がると体幹は満タンに戻る。一撃が重く、間合いも広い。
        /// </summary>
        public static GruntSettings Captain
        {
            get
            {
                var s = Default;
                s.DodgeChance = 0.1f;
                s.LungeChance = 0.3f;
                s.LungeRange = new Vector2(4f, 9f);
                s.MaxHp = 130f;
                s.RunSpeed = 3.6f;
                s.WalkSpeed = 1.4f;
                s.TurnSpeed = 200f;
                s.AttackRange = 3.2f;
                s.StrikeDistance = 1.6f; // 1.6 倍の体（腕と斧も長い）
                s.Damage = 10f;
                s.RecoverySeconds = 1.4f;
                // 2026-11-16 試遊「分隊長とかの体幹はいらないな、ラストライトやりやすすぎる」：体幹ゲージ（崩す→ダウン→とどめの組み）を廃止。
                // 代わりに SuperArmor：軽い一撃ではのけぞらず、強攻撃・技・吹き飛ばす一撃だけがのけぞらせる（ダメージは普通に入る）。
                s.Poise = 0f;
                s.SuperArmor = true;
                s.DownDamageMultiplier = 1.5f;
                s.LaunchVelocity = new Vector2(3f, 5f); // 崩れた時は少し浮いて倒れるだけ（重い）
                s.DownSeconds = 3.5f;
                s.CorpseSeconds = 2f;
                return s;
            }
        }
    }

    /// <summary>被弾の結果（盾で弾いた・盾を崩した を区別して、演出と「当たった」扱いを分ける）。</summary>
    public enum GruntHitResult
    {
        Ignored,    // 受け付けない（倒れて消える途中・出ていない）
        Hit,        // 当たった
        Blocked,    // 盾で弾いた（ダメージ無し。攻撃側には当たらなかった扱い）
        GuardBreak, // 盾を崩した（当たった扱い＋よろめき）
    }

    public enum GruntState
    {
        Inactive,   // プールに入っている（出ていない）
        Move,       // 輪の自分の場所へ向かう／待つ（群れの監督が決めた目標へ）
        Attack,     // 攻撃（番が来た者だけ）
        Recover,    // 攻撃後の隙
        Flinch,     // のけぞり（普通の被弾）
        Launched,   // 吹き飛び中（空中）
        Down,       // 倒れている
        Dead,       // 撃破（倒れて消えるのを待つ）
        Cast,       // 光弾を撃つ動作（射手）
        GuardBroken,// 盾を崩されてよろめいている（盾兵）
        Submerged,  // 水に潜っている（潜り兵。斬れない。Presenter が水の下を背後へ運ぶ）
        Dodge,      // 後ろ・横へ素早く跳ぶ（プレイヤーの振りかぶりを避ける・斬った後に間合いを取る）
        Lunge,      // 飛び込み斬り：少し離れた所から一気に突っ込んで斬る
        Drop,       // 屋根・基壇の上から、下のプレイヤーへ飛び降りて斬りかかる（空中。着地で周りに一撃）
        Executed,   // とどめの組みで斬られている（斬られる側のモーション。動かない・ほかの一撃は受けない。最後の一撃で倒れる）
    }

    /// <summary>雑魚の動かし方（Presenter が向きを決める）。</summary>
    public enum GruntMoveMode
    {
        Default,   // 番があればプレイヤーへ、なければ輪の自分の場所へ
        Away,      // プレイヤーから離れる（下がる）
        Left,      // プレイヤーを向いたまま左へ
        Right,     // 右へ
    }

    /// <summary>1 フレーム分の雑魚の入力（群れの監督と Presenter が集めて渡す）。</summary>
    public readonly struct GruntSenses
    {
        /// <summary>プレイヤーまでの水平距離(m)。</summary>
        public readonly float DistanceToPlayer;
        /// <summary>行き先（輪の自分の場所）までの水平距離(m)。</summary>
        public readonly float DistanceToSlot;
        /// <summary>攻撃の番（トークン）を持っているか。</summary>
        public readonly bool HasAttackToken;
        /// <summary>今再生すべきクリップの進捗(0..1)。遷移中・不一致は -1。</summary>
        public readonly float StateNormalizedTime;
        /// <summary>行き先が自分の右(+1)・左(-1)のどちら寄りか（行き先への向きと自分の right の内積）。横歩きの判定に使う。</summary>
        public readonly float SlotSide;
        /// <summary>足元が浅瀬か（潜れる深さの水がある）。潜り兵だけが使う。</summary>
        public readonly bool InWater;
        /// <summary>プレイヤーに襲いかかっているか（襲っていない時は潜らない）。</summary>
        public readonly bool Engaged;
        /// <summary>プレイヤーがこちらを向いて、近くで振りかぶった瞬間か（避ける合図）。</summary>
        public readonly bool Threatened;
        /// <summary>このフレームのくじ（0..1）。確率で決める動き（避ける・下がる・飛び込む）に使う。テストでは固定できる。</summary>
        public readonly float Roll;
        /// <summary>プレイヤーより何 m 高い所にいるか（屋根の上の雑魚が飛び降りる判定）。</summary>
        public readonly float HeightAbovePlayer;
        /// <summary>プレイヤーへの水平のずれ（自分→プレイヤー、m）。飛び降りの初速を決める。</summary>
        public readonly Vector3 ToPlayer;

        public GruntSenses(float distanceToPlayer, float distanceToSlot, bool hasAttackToken, float stateNormalizedTime, float slotSide = 0f,
                           bool inWater = false, bool engaged = true, bool threatened = false, float roll = 1f,
                           float heightAbovePlayer = 0f, Vector3 toPlayer = default)
        {
            HeightAbovePlayer = heightAbovePlayer;
            ToPlayer = toPlayer;
            Threatened = threatened;
            Roll = roll;
            InWater = inWater;
            Engaged = engaged;
            SlotSide = slotSide;
            DistanceToPlayer = distanceToPlayer;
            DistanceToSlot = distanceToSlot;
            HasAttackToken = hasAttackToken;
            StateNormalizedTime = stateNormalizedTime;
        }
    }

    /// <summary>
    /// 雑魚 1 体の頭脳（純粋 C#）。何十体も同時に動かすので、ReactiveProperty は使わず、
    /// 値を毎フレーム読む「出力」だけを持つ軽い作り（ボスの BossModel と同じ考え方の簡易版）。
    ///
    /// 【行動】
    ///  ・Move：群れの監督（HordeDirector）が決めた「プレイヤーを囲む輪の自分の場所」へ向かう。遠ければ走り、近ければ歩く。
    ///          プレイヤーの方は常に向く。攻撃の番（トークン）をもらったら、攻撃距離まで詰めて Attack へ。
    ///  ・Attack：振りかぶりの間だけ向き直り、当たり区間で剣が当たる。終わったら隙（Recover）→ Move。
    ///  ・被弾：普通の一撃はのけぞり（Flinch）＋少し押される。強い一撃（コンボの締め・スキル）は吹き飛ぶ（Launched）→ 倒れる（Down）→ 起き上がる。
    ///          HP が 0 なら吹き飛んで撃破（Dead）→ 一定時間で消える（プールへ戻る）。
    /// 【無双らしさ】同時に攻撃するのは番を持つ数体だけ（残りは囲んで待つ）。プレイヤーは囲まれても一度に全員からは殴られない。
    /// </summary>
    public sealed class GruntModel
    {
        public const string AnimIdle = "Idle";
        public const string AnimWalk = "Walk";
        public const string AnimStrafeL = "Strafe_L";
        public const string AnimStrafeR = "Strafe_R";
        public const string AnimRun = "Run";
        public const string AnimAttack = "Attack";
        public const string AnimHitL = "Hit_L";
        public const string AnimHitR = "Hit_R";
        public const string AnimLaunched = "Launched";
        public const string AnimDown = "Down";
        public const string AnimDie = "Die";
        public const string AnimCast = "Cast";   // 射手：右手を掲げて光弾を放つ（SS_Put）
        public const string AnimStun = "Stun";   // 盾兵：盾を崩されてよろめく（SS_Stun）
        public const string AnimDodgeB = "Dodge_B"; // 後ろへ跳ぶ（SS_Quickshift_B）
        public const string AnimDodgeL = "Dodge_L"; // 左へ跳ぶ（SS_Quickshift_L）
        public const string AnimDodgeR = "Dodge_R"; // 右へ跳ぶ（SS_Quickshift_R）
        public const string AnimLunge = "Lunge";    // 飛び込み斬り（主人公のダッシュ攻撃 Running_Attack01）
        public const string AnimDrop = "Drop";      // 飛び降り（主人公の空中の斬り下ろし AirAttack2）
        public const string AnimDropLand = "DropLand"; // 着地（主人公の JumpLand）
        /// <summary>とどめの組みの斬られる側（Frank の Critical_Warrior_Hit。主人公の Execution と同じ 2 倍速）。</summary>
        public const string AnimExecuted = EnemyReactions.Prefix + "Critical_Warrior_Hit";

        /// <summary>今の動かし方（避ける・下がる間は離れる／横へ）。</summary>
        public GruntMoveMode MoveMode { get; private set; }
        float _dodgeCooldown;

        GruntSettings _s;
        float _stateTimer;
        float _diveTimer;     // 潜り兵：次に潜れるまで
        bool _diveStarted;    // 潜った（Presenter への合図）
        bool _surfaced;       // 飛び出した（Presenter への合図）
        bool _corpseFalling; // 撃破で吹き飛んだ体が、まだ空中にいる

        public GruntState State { get; private set; } = GruntState.Inactive;
        public float Hp { get; private set; }
        public bool IsAlive => State != GruntState.Inactive && State != GruntState.Dead;
        /// <summary>
        /// 飛び降り斬りを今は始めない（群れの監督が決める）。飛び降りは攻撃の番を待たないので、無双の試作で追ってくる数が増えると
        /// 斜面の上から何体も同時に飛びかかり、番の上限（同時に殴る数）を超えてしまった。
        /// </summary>
        public bool DropSuppressed { get; set; }

        /// <summary>ボス戦開始や除外エリア侵入時に即座に消去する。</summary>
        public void ForceDespawn()
        {
            State = GruntState.Inactive;
            Hp = 0f;
            KnockVelocity = Vector3.zero;
            JustDespawned = false;
        }

        /// <summary>再生すべきアニメのステート名と、再生要求の通し番号（同じ名前でも再生し直す）。</summary>
        public string Animation { get; private set; } = AnimIdle;
        public int AnimationSerial { get; private set; }

        /// <summary>今フレーム、行き先（輪の場所）へ向かう速さ(m/s)。0 なら止まる。</summary>
        public float MoveSpeed { get; private set; }
        /// <summary>今フレーム、プレイヤーの方へ向き直る速さ(度/秒)。0 なら向きを変えない。</summary>
        public float TurnSpeed { get; private set; }
        /// <summary>今フレーム、剣が当たる区間か。</summary>
        public bool HitActive { get; private set; }
        /// <summary>攻撃の通し番号（多段防止の一振り）。</summary>
        public int AttackSerial { get; private set; }
        // 被弾（ApplyHit）はプレイヤーの処理の中で呼ばれるので、合図は「読まれるまで残す」（次の Tick で消さない）。
        bool _releaseToken;
        bool _died;

        /// <summary>攻撃の番（トークン）を返すべきか（攻撃が終わった・被弾で潰された）。読んだら消える。</summary>
        public bool ConsumeReleaseToken() { bool r = _releaseToken; _releaseToken = false; return r; }

        /// <summary>撃破されたか（撃破数を数える合図）。読んだら消える。</summary>
        public bool ConsumeDied() { bool r = _died; _died = false; return r; }

        /// <summary>吹き飛び・押され中の速度（水平＝被弾方向、上下＝重力で減る）。View が位置に足す。</summary>
        public Vector3 KnockVelocity { get; private set; }

        /// <summary>一撃の向きが空だった時の飛ぶ向き（攻撃者→自分の水平）。Presenter が被弾の直前に入れる。</summary>
        public Vector3 FallbackAway { get; set; }
        /// <summary>飛ぶ向きの先の壁までの空き(m)。Presenter が被弾の直前に入れる。既定は無限大（壁なし）。</summary>
        public float WallClearance { get; set; } = float.PositiveInfinity;
        /// <summary>空中にいるか（吹き飛び中）。View は地面に貼り付けない。</summary>
        public bool Airborne => State == GruntState.Launched || State == GruntState.Drop || (State == GruntState.Dead && _corpseFalling);

        bool _dropLanded;
        float _dropCooldown;
        /// <summary>飛び降りて着地した瞬間なら true（読んだら消える）。Presenter が周りに着地の一撃を入れる。</summary>
        public bool ConsumeDropLanded() { bool r = _dropLanded; _dropLanded = false; return r; }

        /// <summary>消えてプールに戻る瞬間に true（1 フレームだけ）。</summary>
        public bool JustDespawned { get; private set; }

        /// <summary>光弾を撃つ動作中（手に光を溜めている〜放つまで）か。見た目の「溜め」に使う。</summary>
        public bool Charging => State == GruntState.Cast && !_fired;
        bool _fired;
        bool _fireRequested;

        /// <summary>光弾を放つ瞬間か（射手）。読んだら消える。</summary>
        public bool ConsumeFire() { bool r = _fireRequested; _fireRequested = false; return r; }

        /// <summary>今の体幹（0〜Poise）。体幹の無い雑魚は 0。</summary>
        public float PoiseValue { get; private set; }
        public float MaxPoise => _s.Poise;
        /// <summary>軽い一撃でのけぞらない種類か（体幹ゲージを持たない隊長・拠点兵長。2026-11-16）。</summary>
        public bool IsSuperArmored => _s.SuperArmor && _s.Poise <= 0f;
        /// <summary>プレイヤーの攻撃が体勢を削る倍率（ボスの PlayerPoiseDamageScale と同じ考え方。2026-11-15 試遊2）。</summary>
        public const float PoiseDamageScale = 0.6f;
        bool _poiseBroken; // 体幹が崩れてダウンしている（被ダメ倍率がかかる）

        /// <summary>祓いの極み：浄化の波で体勢の守りを一時的に剥がされている（体勢を持つ雑魚が、体勢の無い雑魚と同じようにのけぞる）。GruntHordePresenter が毎フレーム入れる。</summary>
        public bool PoiseGuardStripped;
        /// <summary>体勢の守り（体勢が残っていてまだ崩れていない）を持っているか。浄化の波が剥がせるかの判定。</summary>
        public bool HasPoiseGuard => IsAlive && _s.Poise > 0f && !_poiseBroken && !PoiseGuardStripped;
        /// <summary>この雑魚が霧影兵か（浄化の波が霧隠れを剥がせるかの判定）。</summary>
        public bool IsFogShade => _s.FogShade;

        /// <summary>攻撃の振りかぶりで踏み込んで止まる距離(m)。未設定（0 以下＝後から足したフィールドの 0 初期化）なら AttackRange×0.5。</summary>
        public float StrikeStopDistance => _s.StrikeDistance > 0f ? _s.StrikeDistance : _s.AttackRange * 0.5f;

        /// <summary>遠距離の雑魚か（群れの監督が外側の輪に並べ、撃つ番を別に配る）。</summary>
        public bool IsRanged => _s.Ranged;

        const float Gravity = 20f;

        /// <summary>
        /// お手玉で浮き直す上向きの速さ(m/s)。滞空 ≒ 2×4/20 = 0.4 秒＝空中攻撃 1 振り分。
        /// 6 では 1 振りごとに 1m 近く昇り、3 段目でプレイヤーより 3m も上へ逃げた（実測）。
        /// </summary>
        public const float JuggleUpSpeed = 4f;
        /// <summary>お手玉の打ち上げ（昇竜斬）の上向きの速さ(m/s)。頂点 ≒ 10²/(2×20) = 2.5m（プレイヤーの跳び上がり 2.1m と揃う）。</summary>
        public const float JuggleLaunchUpSpeed = 13.5f;
        /// <summary>お手玉の横の押し(m/s)。小さく＝プレイヤーの前に留まる。</summary>
        public const float JuggleHorizontalSpeed = 1.5f;

        /// <summary>出現させる（プールから出す）。</summary>
        public void Spawn(in GruntSettings settings)
        {
            _s = settings;
            Hp = settings.MaxHp;
            KnockVelocity = Vector3.zero;
            _corpseFalling = false;
            _releaseToken = false;
            _dodgeCooldown = 0f;     // プールから出直したら、避けたあとの待ち時間は残さない
            _dropCooldown = 0f;
            _dropLanded = false;
            _backstepPending = false;
            _died = false;
            _fired = false;
            _fireRequested = false;
            PoiseValue = settings.Poise;
            _poiseBroken = false;
            _diveTimer = settings.DiveCooldown * 0.5f; // 出てすぐは潜らない
            _diveStarted = false;
            _surfaced = false;
            _downStage = 0;
            _groundStabHold = 0f;
            _staggerStage = 0;
            _wallHit = false;
            Enter(GruntState.Move, AnimIdle);
        }

        /// <summary>潜った瞬間（水しぶき・沈める合図）。</summary>
        public bool ConsumeDive() { bool r = _diveStarted; _diveStarted = false; return r; }
        /// <summary>飛び出した瞬間（水しぶき・浮かせる合図）。</summary>
        public bool ConsumeSurface() { bool r = _surfaced; _surfaced = false; return r; }
        public bool Submerged => State == GruntState.Submerged;

        public void Tick(in GruntSenses senses, float deltaTime)
        {
            MoveSpeed = 0f;
            TurnSpeed = 0f;
            HitActive = false;
            JustDespawned = false;
            MoveMode = GruntMoveMode.Default;
            float nt = senses.StateNormalizedTime;

            if (_diveTimer > 0f) _diveTimer -= deltaTime;
            if (_dodgeCooldown > 0f) _dodgeCooldown -= deltaTime;
            if (_dropCooldown > 0f) _dropCooldown -= deltaTime;

            switch (State)
            {
                case GruntState.Submerged:
                    // 水の中を背後へ（動かすのは Presenter）。時間が来たら飛び出しざまに斬る（番を待たない不意打ち）。
                    _stateTimer -= deltaTime;
                    if (_stateTimer > 0f) break;
                    _surfaced = true;
                    _diveTimer = _s.DiveCooldown;
                    StartAttack();
                    break;

                case GruntState.Move:
                    TurnSpeed = _s.TurnSpeed;
                    if (_s.Dives && senses.InWater && senses.Engaged && _diveTimer <= 0f && senses.DistanceToPlayer <= _s.DiveRange)
                    {
                        // 潜り兵：浅瀬でプレイヤーが近ければ潜る。
                        Enter(GruntState.Submerged, AnimRun);
                        _stateTimer = _s.SubmergedSeconds;
                        _diveStarted = true;
                        break;
                    }
                    if (senses.HasAttackToken && _s.Ranged)
                    {
                        // 射手：撃つ距離に入っていれば撃つ（遠すぎれば近づく）。
                        if (senses.DistanceToPlayer <= _s.FireRange.y) { StartCast(); break; }
                        MoveSpeed = _s.RunSpeed;
                        SetLoop(AnimRun);
                        break;
                    }
                    // 飛び降り：屋根・基壇の上から、下を通るプレイヤーへ放物線で飛び降りて斬りかかる（番を待たない＝待ち伏せ）。
                    if (senses.Engaged && !DropSuppressed && _s.DropChance > 0f && _dropCooldown <= 0f && senses.HeightAbovePlayer >= _s.DropMinHeight
                        && senses.DistanceToPlayer <= _s.DropRange && senses.Roll < _s.DropChance)
                    {
                        StartDrop(senses);
                        break;
                    }
                    // 避ける：プレイヤーがこちらを向いて近くで振りかぶったら、ときどき後ろか横へ跳ぶ（射手は下がるだけ）。
                    if (senses.Threatened && senses.Engaged && _dodgeCooldown <= 0f && _s.DodgeChance > 0f && senses.Roll < _s.DodgeChance)
                    {
                        StartDodge(_s.Ranged ? GruntMoveMode.Away : senses.Roll < _s.DodgeChance * 0.4f ? GruntMoveMode.Away
                                   : senses.Roll < _s.DodgeChance * 0.7f ? GruntMoveMode.Left : GruntMoveMode.Right);
                        break;
                    }
                    if (senses.HasAttackToken)
                    {
                        // 少し離れた所から番が来たら、ときどき一気に突っ込んで斬る（飛び込み斬り）。
                        if (!_s.Ranged && _s.LungeChance > 0f && senses.DistanceToPlayer >= _s.LungeRange.x && senses.DistanceToPlayer <= _s.LungeRange.y
                            && senses.Roll < _s.LungeChance)
                        {
                            AttackSerial++;
                            Enter(GruntState.Lunge, AnimLunge);
                            break;
                        }
                        // 番が来た：攻撃距離まで詰めてから振る。
                        if (senses.DistanceToPlayer <= _s.AttackRange) { StartAttack(); break; }
                        MoveSpeed = _s.RunSpeed;
                        SetLoop(AnimRun);
                        break;
                    }
                    // 輪の自分の場所へ。遠ければ走り、近ければ歩き、着いたら待つ。
                    if (senses.DistanceToSlot > _s.RunDistance) { MoveSpeed = _s.RunSpeed; SetLoop(AnimRun); }
                    else if (senses.DistanceToSlot > 0.6f)
                    {
                        // 近くの位置合わせはプレイヤーを向いたまま。行き先が真横寄りなら横歩き（輪の上を回り込む見た目）。
                        MoveSpeed = _s.WalkSpeed;
                        SetLoop(senses.SlotSide > 0.7f ? AnimStrafeR : senses.SlotSide < -0.7f ? AnimStrafeL : AnimWalk);
                    }
                    else SetLoop(AnimIdle);
                    break;

                case GruntState.Attack:
                    // 振りかぶり（当たり区間の前）の間はプレイヤーの手前（StrikeDistance）まで踏み込む。
                    // クリップはその場で振るので、踏み込まないと AttackRange の位置で空を切る（剣先は体から約 1m）。
                    // 当たり区間に入ったら止まる＝振りの最中に滑らない。行き先の止まる距離は Presenter が StrikeStopDistance で決める。
                    if (nt < _s.HitWindow.x && senses.DistanceToPlayer > StrikeStopDistance) MoveSpeed = _s.RunSpeed;
                    if (nt < 0f)
                    {
                        TurnSpeed = _s.TurnSpeed;
                        _stateTimer += deltaTime;
                        if (_stateTimer > 3f) EnterRecover(); // 安全弁
                        break;
                    }
                    if (nt < _s.TrackUntil) TurnSpeed = _s.TurnSpeed * 0.5f;
                    HitActive = nt >= _s.HitWindow.x && nt <= _s.HitWindow.y;
                    if (nt >= _s.EndPoint) EnterRecover();
                    break;

                case GruntState.Cast:
                    // 手を掲げて光を溜める間はプレイヤーの方へ向き直る（放つ瞬間の向きで飛ぶ＝走っていれば外れる）。
                    if (nt < 0f)
                    {
                        TurnSpeed = _s.TurnSpeed;
                        _stateTimer += deltaTime;
                        if (_stateTimer > 3f) EnterRecover(); // 安全弁
                        break;
                    }
                    if (!_fired) TurnSpeed = _s.TurnSpeed;
                    if (!_fired && nt >= _s.FirePoint) { _fired = true; _fireRequested = true; }
                    if (nt >= _s.CastEndPoint) EnterRecover();
                    break;

                case GruntState.GuardBroken:
                    // 盾を崩されてよろめく（無防備）：始め → ふらつき（ループ）→ 立て直し。押された勢いは摩擦で止まる。
                    KnockVelocity = Vector3.MoveTowards(KnockVelocity, Vector3.zero, 18f * deltaTime);
                    _stateTimer -= deltaTime;
                    if (_staggerStage == 0 && nt >= 0.95f)
                    {
                        float left = _stateTimer;
                        Enter(GruntState.GuardBroken, _staggerLoop);
                        _stateTimer = left;
                        _staggerStage = 1;
                    }
                    if (_staggerStage < 2 && _stateTimer <= 0f)
                    {
                        Enter(GruntState.GuardBroken, _staggerEnd);
                        _staggerStage = 2;
                        _stateTimer = EnemyReactions.StaggerEndSeconds(_staggerEnd) * 0.8f;
                    }
                    else if (_staggerStage == 2 && _stateTimer <= 0f)
                    {
                        // 大盾を崩されたよろめきから立て直したら体幹は満タン（また受け止め直す）。
                        if (_poiseBroken) { PoiseValue = _s.Poise; _poiseBroken = false; }
                        Enter(GruntState.Move, AnimIdle);
                    }
                    break;

                case GruntState.Recover:
                    // 斬った後：ときどき後ろへ跳んで間合いを取る（隙の頭で 1 回だけくじを引く）。
                    if (_backstepPending)
                    {
                        _backstepPending = false;
                        if (_s.BackstepChance > 0f && senses.Roll < _s.BackstepChance && senses.DistanceToPlayer < _s.AttackRange * 1.5f)
                        {
                            StartDodge(GruntMoveMode.Away);
                            break;
                        }
                    }
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) Enter(GruntState.Move, AnimIdle);
                    break;

                case GruntState.Drop:
                    // 放物線：重力で落ちる。着地は View が知らせる（Land）。プレイヤーの方を向いたまま。
                    KnockVelocity += Vector3.down * Gravity * deltaTime;
                    TurnSpeed = _s.TurnSpeed;
                    _stateTimer += deltaTime;
                    if (_stateTimer > 4f) { KnockVelocity = Vector3.zero; EnterRecover(); } // 安全弁（どこにも着地しない）
                    break;

                case GruntState.Dodge:
                    // 跳んでいる間：決めた向きへ素早く動く（プレイヤーの方は向いたまま）。
                    MoveMode = _dodgeMode;
                    MoveSpeed = _s.DodgeSpeed;
                    TurnSpeed = _s.TurnSpeed;
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) Enter(GruntState.Move, AnimIdle);
                    break;

                case GruntState.Lunge:
                    // 飛び込み斬り：当たり区間の前は一気にプレイヤーへ突っ込み（向き直りながら）、当たったら止まる。
                    if (nt < 0f)
                    {
                        MoveSpeed = _s.LungeSpeed;
                        TurnSpeed = _s.TurnSpeed;
                        _stateTimer += deltaTime;
                        if (_stateTimer > 2f) EnterRecover(); // 安全弁
                        break;
                    }
                    if (nt < _s.LungeHitWindow.x && senses.DistanceToPlayer > StrikeStopDistance)
                    {
                        MoveSpeed = _s.LungeSpeed;
                        TurnSpeed = _s.TurnSpeed * 0.6f;
                    }
                    HitActive = nt >= _s.LungeHitWindow.x && nt <= _s.LungeHitWindow.y;
                    if (nt >= _s.LungeEndPoint) EnterRecover();
                    break;

                case GruntState.Flinch:
                    // 押される速度はすぐ減衰（摩擦）。
                    KnockVelocity = Vector3.MoveTowards(KnockVelocity, Vector3.zero, 18f * deltaTime);
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) Enter(GruntState.Move, AnimIdle);
                    break;

                case GruntState.Launched:
                    // 放物線：上下の速度だけ重力で減らす。着地は View が知らせる（Land）。
                    KnockVelocity += Vector3.down * Gravity * deltaTime;
                    _stateTimer += deltaTime;
                    if (_stateTimer > 3f) Land(); // 安全弁（地面が見つからない等）
                    break;

                case GruntState.Down:
                    // 倒れ込む（0）→ 寝ている（1）→ 起き上がる（2）。倒れ込みのクリップは寝た姿勢で終わり、
                    // 起き上がりは倒れた向き（うつ伏せ／仰向け）に合うクリップを選ぶ（実測：Captures/reaction_clips.md）。
                    KnockVelocity = Vector3.MoveTowards(KnockVelocity, Vector3.zero, 25f * deltaTime);
                    _stateTimer -= deltaTime;
                    if (_groundStabHold > 0f) _groundStabHold -= deltaTime;
                    if (_downStage == 0 && _stateTimer <= 0f)
                    {
                        _downStage = 1;
                        _stateTimer = LieSeconds;
                    }
                    else if (_downStage == 1 && _stateTimer <= 0f && _groundStabHold <= 0f)
                    {
                        var (getup, seconds) = EnemyReactions.GetUp(_lieFaceDown, _reactionRoll);
                        Enter(GruntState.Down, getup);
                        _downStage = 2;
                        _stateTimer = seconds + 0.5f; // 安全弁
                    }
                    else if (_downStage == 2 && (nt >= GetUpEndPoint || _stateTimer <= 0f))
                    {
                        // 起き上がったら体幹は満タンに戻る（隊長：また削り直し）。
                        PoiseValue = _s.Poise;
                        _poiseBroken = false;
                        Enter(GruntState.Move, AnimIdle);
                    }
                    break;

                case GruntState.Executed:
                    // 組みの間は動かず向きも変えない（立ち位置と向きは組みの始めに Presenter が合わせた）。
                    // 安全弁：最後の一撃が来ないまま時間が過ぎたら倒れる（プレイヤーは無敵なので、ふつうは来る）。
                    _stateTimer -= deltaTime;
                    if (_stateTimer <= 0f) FinishExecution();
                    break;

                case GruntState.Dead:
                    _stateTimer += deltaTime;
                    if (_corpseFalling)
                    {
                        // 撃破で吹き飛んだ体は放物線で落ちてくる（着地は View が知らせる）。
                        KnockVelocity += Vector3.down * Gravity * deltaTime;
                        if (_stateTimer > 3f) Land(); // 安全弁
                        break;
                    }
                    KnockVelocity = Vector3.MoveTowards(KnockVelocity, Vector3.zero, 25f * deltaTime);
                    if (_stateTimer >= _s.CorpseSeconds)
                    {
                        State = GruntState.Inactive;
                        JustDespawned = true;
                    }
                    break;
            }
        }

        /// <summary>
        /// 攻撃を受ける。direction = 攻撃の向き（水平・正規化。押される方向）、fromLeft = 左から殴られたか、
        /// launch = 吹き飛ばす一撃か（威力に関係なく吹き飛ぶ）。
        /// 受け付けたら true（倒れ中・撃破後・出ていない時は false）。
        /// </summary>
        internal void ApplyMusouImpact(int impact, Vector3 direction)
        {
            Vector3 horizontal = new Vector3(direction.x, 0f, direction.z).normalized;
            if (impact == 2 && State == GruntState.Flinch)
                KnockVelocity = horizontal * 5f;
            if (Airborne && impact >= 3)
                KnockVelocity = impact == 3
                    ? horizontal * 2f + Vector3.up * 7f
                    : horizontal * 11f + Vector3.up * 4f;
        }

        public bool ApplyHit(float damage, Vector3 direction, bool fromLeft, bool launch = false)
        {
            var r = Hit(damage, direction, fromLeft, launch, Vector3.zero);
            return r == GruntHitResult.Hit || r == GruntHitResult.GuardBreak;
        }

        /// <summary>
        /// 攻撃を受ける（種類ごとの守りを含む）。facing = 自分の向き（水平。盾の正面判定に使う。zero なら盾の判定をしない）。
        /// 【盾兵】正面から来た弱い一撃は弾く（Blocked）。強い一撃・吹き飛ばす一撃は盾ごと崩す（GuardBreak：よろめいて無防備）。
        ///   攻撃中・よろめき中・倒れ中は盾が下りているので弾かない。
        /// 【隊長】体幹があるうちはのけぞらず吹き飛ばない（ダメージだけ入る）。体幹を削り切ると崩れてダウン（その間の被ダメは倍率）。
        /// 【重装兵】大盾（GuardAll）は正面の一撃を威力に関係なく受け止める（technique＝技か launch なら貫く）。受け止めると体幹が削れ、
        ///   削り切ると盾ごと崩れてよろめく（GuardBroken・被ダメ倍率）。よろめきの間は普通の一撃でのけぞらない（よろめきが続く）。
        /// </summary>
        public GruntHitResult Hit(float damage, Vector3 direction, bool fromLeft, bool launch, Vector3 facing, bool juggle = false, bool technique = false,
                                  HitShape shape = HitShape.Slash, bool heavy = false, bool noReaction = false)
        {
            if (!IsAlive || State == GruntState.Submerged) return GruntHitResult.Ignored; // 潜っている間は斬れない
            if (State == GruntState.Executed) return GruntHitResult.Ignored; // 組みの最中はほかの一撃を受けない（倒すのは FinishExecution）
            // 向きが空でも（直接呼ぶ側・範囲攻撃など）飛ぶ向きが決まるよう、モデルの中で補う（攻撃者→自分、それも無ければ後ろ）。
            // 盾の判定（direction != zero を見る）は元の向きが空の時は従来どおり飛ばしたいので、補う前の有無を覚える。
            bool hadDirection = new Vector3(direction.x, 0f, direction.z).sqrMagnitude > 1e-4f;
            direction = DeathFlight.ResolveDirection(direction, FallbackAway, facing != Vector3.zero ? facing : _lastFacing);
            // 反応を選ぶ材料（2026-10-23「同じ絵が続く」）：当たった向き（前後左右）と、被弾ごとに 1 ずつ進めるくじ
            // （同じ種類の中で毎回違うモーションを選ぶ＝続けて同じ倒れ方にならない）。
            _reactionRoll++;
            Vector3 face = facing != Vector3.zero ? facing : _lastFacing;
            HitSide side = EnemyReactions.ResolveSide(face, direction, fromLeft);

            // --- 盾 ---
            // 反応なしの当たり（炎の継続ダメージ）は向きのある攻撃ではないので盾に弾かれない（弾かれると炎上が途切れる）。
            bool guardBreak = false;
            if (!noReaction && _s.GuardHalfAngle > 0f && facing != Vector3.zero && IsGuardUp && hadDirection)
            {
                facing.y = 0f;
                // 攻撃の向きの逆（＝攻撃が来た方）と自分の向きのなす角が半角以内なら正面。
                bool front = Vector3.Angle(facing, -direction) <= _s.GuardHalfAngle;
                if (front && _s.GuardAll)
                {
                    if (!launch && !technique) return BlockWithGreatShield(damage, direction);
                    // 技・吹き飛ばす一撃は大盾を貫く（下の体幹の処理へ＝体幹があるうちはのけぞらない）。
                }
                else if (front)
                {
                    if (!launch && damage < _s.GuardBreakDamage)
                    {
                        // 弾いた：ダメージ無し、少しだけ押される。
                        KnockVelocity = direction * 2.5f;
                        return GruntHitResult.Blocked;
                    }
                    guardBreak = !launch; // 吹き飛ばす一撃は崩しを越えて吹き飛ぶ（下の処理）
                }
            }

            // --- 体幹（アーマー）による被ダメ補正 ---
            float rawDamage = damage;
            if (_s.ArmorMode && HasPoiseGuard)
            {
                // アーマーが残っている間は本体 HP へのダメージを 40% 軽減する（通常攻撃でも削れるが、まずアーマーを割るのが効果的）。
                damage *= 0.6f;
            }
            if (_poiseBroken && (State == GruntState.Down || State == GruntState.Launched || State == GruntState.GuardBroken)) damage *= _s.DownDamageMultiplier;
            Hp = Mathf.Max(0f, Hp - damage);
            // 攻撃を潰されたら番を返す（反応なしの当たりは攻撃を潰さない＝番も返さない。死ぬ時は下で返す）。
            if (!noReaction && (State == GruntState.Attack || State == GruntState.Lunge || State == GruntState.Cast)) _releaseToken = true;

            if (Hp <= 0f)
            {
                // 撃破：最後の一撃で倒れ方を変える。宙にいる・吹き飛ばす一撃・衝撃波・回転斬りなら吹き飛んで回りながら落ちる、
                // それ以外はその場で崩れる（上段＝のけぞって倒れる・中段＝前のめり・足払い＝膝から崩れる）。
                _died = true;
                _releaseToken = true;
                bool flies = Airborne || launch || shape == HitShape.Blast || shape == HitShape.Spin;
                float flyH = DeathFlight.HorizontalSpeed(_s.LaunchVelocity.x);
                float flyUp = DeathFlight.UpSpeed(_s.LaunchVelocity.y * 0.8f);
                // 立っていた者の回転死は、実際に飛べる時だけ（壁際・水平が削られる時は崩れ落ちる KO_*。宙にいた者はそのまま落ちる）。
                bool spin = flies && (Airborne || DeathFlight.ShouldSpin(flyH, WallClearance));
                var death = spin || !flies
                    ? EnemyReactions.Choose(new ReactionInput(shape, heavy, technique, launch, juggle, side, true, Airborne, _reactionRoll))
                    : EnemyReactions.Choose(new ReactionInput(shape == HitShape.Blast || shape == HitShape.Spin || shape == HitShape.Rising ? HitShape.Slash : shape,
                                                              heavy, technique, false, false, side, true, false, _reactionRoll));
                Enter(GruntState.Dead, death.Anim);
                if (spin)
                {
                    KnockVelocity = direction * flyH + Vector3.up * flyUp;
                    _corpseFalling = true;
                }
                else
                {
                    KnockVelocity = direction * PushSpeed(death.Push);
                    _corpseFalling = false;
                    _stateTimer = -death.Seconds; // 崩れ落ちきってから CorpseSeconds 数えて消える
                }
                return GruntHitResult.Hit;
            }

            // 反応なしの当たり：ダメージだけ（体勢も削らず、のけぞり・押し・状態変化なし）。死亡は上の分岐で通常どおり処理済み。
            if (noReaction) return GruntHitResult.Hit;

            // 大盾を崩されてよろめいている間：吹き飛ばす一撃以外では状態を変えない（のけぞりでよろめきを上書きしない）。
            if (State == GruntState.GuardBroken && _poiseBroken && !launch) return GruntHitResult.Hit;

            // --- 体幹（スーパーアーマー／無双アーマーゲージ） ---
            if (_s.Poise > 0f && !_poiseBroken && !PoiseGuardStripped)
            {
                float poiseLoss;
                if (_s.ArmorMode)
                {
                    // 無双アーマー制：通常攻撃でも等倍で削れ、特殊攻撃（technique）・強攻撃（heavy）・吹き飛ばし（launch）なら 2.5 倍で一気に粉砕する。
                    float armorMul = (technique || launch || heavy) ? 2.5f : 1.0f;
                    poiseLoss = rawDamage * armorMul;
                }
                else
                {
                    // 吹き飛ばす一撃は体幹を多く削る。削り切るまではのけぞらない。
                    // 2026-11-15 試遊2「体勢が溜まりすぎ」：隊長・拠点兵長・重装兵の体勢減りに PoiseDamageScale(0.6) を掛けて崩れにくくした。
                    poiseLoss = damage * (launch ? 2f : 1f) * PoiseDamageScale;
                }
                PoiseValue = Mathf.Max(0f, PoiseValue - poiseLoss);
                if (PoiseValue > 0f) return GruntHitResult.Hit;
                // 崩れた：ふらついてうつ伏せに崩れ落ちる（その間は被ダメ倍率）。重い相手は吹き飛ばない＝その場で崩れる方が重さが出る。
                _poiseBroken = true;
                _releaseToken = true;
                EnterFall(EnemyReactions.StunDown(shape), direction);
                return GruntHitResult.Hit;
            }

            // お手玉（空中コンボ）：空中にいる相手は浮き直す（重力で落ちてこない＝空中で斬り続けられる）。
            // 横へはほとんど押さない（プレイヤーの前から離れていかないように）。
            if (juggle && State == GruntState.Launched && !launch)
            {
                KnockVelocity = direction * JuggleHorizontalSpeed + Vector3.up * JuggleUpSpeed;
                return GruntHitResult.Hit;
            }

            // 2026-11-16 試遊：スーパーアーマー（体幹の無い隊長・拠点兵長）。軽い一撃（強攻撃・技・吹き飛ばしのどれでもない）では
            // のけぞらない＝ダメージだけ入る。重い一撃は下の通常の反応（のけぞり）へ進む。吹き飛ばす一撃も吹き飛ばず、のけぞりに丸める
            // （体幹を無くしたので、吹き飛ばして倒す→組み、ができない代わりに重い相手を転がし続けないため）。
            bool armored = _s.SuperArmor && _s.Poise <= 0f;
            if (armored && !launch && !technique && !heavy) return GruntHitResult.Hit;

            if (!armored && (launch || damage >= _s.LaunchDamage))
            {
                // 強い一撃（コンボの締め・スキルの爆発＝HitInfo.Launch）：吹き飛ぶ。
                // お手玉の打ち上げ（昇竜斬）は遠くへ飛ばさず真上へ（追いかけて空中コンボへつなげる）。
                KnockVelocity = juggle
                    ? direction * JuggleHorizontalSpeed + Vector3.up * Mathf.Max(_s.LaunchVelocity.y, JuggleLaunchUpSpeed)
                    : direction * _s.LaunchVelocity.x + Vector3.up * _s.LaunchVelocity.y;
                // 打ち上げは真っすぐ、技の衝撃・回転斬りは錐もみ／回転しながら飛ぶ（どちら向きに落ちるかで起き上がり方も変わる）。
                var air = EnemyReactions.Choose(new ReactionInput(shape, heavy, technique, true, juggle, side, false, Airborne, _reactionRoll));
                Enter(GruntState.Launched, air.Anim);
                _lieFaceDown = air.FaceDown;
                return GruntHitResult.Hit;
            }
            if (State == GruntState.Launched || State == GruntState.Down) return GruntHitResult.Hit; // 空中・倒れ中はのけぞらない（追撃は入る）

            if (guardBreak)
            {
                // 盾を崩した：よろめいて無防備（のけぞりより長い）。
                KnockVelocity = direction * 3f;
                EnterStagger(_s.GuardBrokenSeconds);
                return GruntHitResult.GuardBreak;
            }

            // 一撃の形・強さ・向きで反応を選ぶ（上段・中段・下段・突き刺し・大きなのけぞり・足を払われて倒れる・叩きつけられて跳ねる・感電）。
            var r = EnemyReactions.Choose(new ReactionInput(shape, heavy, technique, false, juggle, side, false, false, _reactionRoll));
            if (r.Kind == ReactionKind.Fall)
            {
                EnterFall(r, direction);
                return GruntHitResult.Hit;
            }
            // のけぞり：押される距離は種類の設定で縮める（重装兵はほとんど押されない）。押される距離 ≒ 初速²/(2×減速)。
            KnockVelocity = direction * PushSpeed(r.Push * Mathf.Clamp01(_s.KnockbackDistance / EnemyReactions.LightPush));
            Enter(GruntState.Flinch, r.Anim);
            _stateTimer = Mathf.Max(_s.FlinchSeconds, r.Seconds);
            return GruntHitResult.Hit;
        }

        /// <summary>
        /// 大盾で受け止めた：ダメージ無し・少し押される・体幹が削れる。削り切ったら盾ごと崩れてよろめく（GuardBreak＝当たった扱い）。
        /// </summary>
        GruntHitResult BlockWithGreatShield(float damage, Vector3 direction)
        {
            KnockVelocity = direction * 1.5f;
            if (_s.Poise <= 0f || _poiseBroken) return GruntHitResult.Blocked;
            PoiseValue = Mathf.Max(0f, PoiseValue - damage * Mathf.Max(0f, _s.BlockPoiseRatio) * PoiseDamageScale);
            if (PoiseValue > 0f) return GruntHitResult.Blocked;
            _poiseBroken = true;
            KnockVelocity = direction * 3f;
            EnterStagger(_s.GuardBrokenSeconds);
            return GruntHitResult.GuardBreak;
        }

        // ---------------------------------------------------------------- とどめの組み（2026-10-25）

        /// <summary>
        /// とどめの組みに入れるか：体幹を持つ相手（隊長・拠点兵長・重装兵）が、体幹を崩されて倒れている／よろめいている間。
        /// 「体幹を持つ」で決める（種類に新しい設定を足すと、シーンに保存済みの値が 0＝false になるため）。
        /// </summary>
        public bool CanExecute => IsAlive && _s.Poise > 0f && _poiseBroken && (State == GruntState.Down || State == GruntState.GuardBroken);

        /// <summary>氷で凍らせてよい状態か（氷ビルド）。吹き飛び中・倒れている・潜っている・組みの最中・高所から飛び降り中などは凍らせない（宙・変な姿勢で固まらないように）。</summary>
        public bool CanBeFrozen => IsAlive && !Airborne &&
            (State == GruntState.Move || State == GruntState.Attack || State == GruntState.Recover || State == GruntState.Flinch || State == GruntState.Cast || State == GruntState.GuardBroken);

        /// <summary>
        /// 倒れている雑魚へのとどめ（突き下ろし）を受けられるか（2026-10-28、TASKS.md C「倒れた雑魚へのとどめ」）：
        /// 倒れ込み〜寝ている間（起き上がり始める前）で、とどめの組みの相手ではない（組みはそちらが優先）。
        /// </summary>
        public bool CanGroundStab => IsAlive && State == GruntState.Down && _downStage < 2 && !CanExecute;

        float _groundStabHold; // とどめの最中は起き上がらない(秒)

        /// <summary>とどめが始まった：seconds 秒は起き上がらずに寝ている。</summary>
        public void HoldDown(float seconds) => _groundStabHold = Mathf.Max(_groundStabHold, seconds);

        /// <summary>斬られる側のモーションの長さ(秒)の安全弁（クリップ 5.8 秒を 2 倍速＝2.9 秒。最後の一撃は 0.81＝2.4 秒）。</summary>
        const float ExecutionSafetySeconds = 3.6f;
        /// <summary>最後の一撃から崩れ落ちきるまで(秒)：(1−0.81)×5.83÷2 ≒ 0.55。ここから CorpseSeconds 数えて消える。</summary>
        const float ExecutionCollapseSeconds = 0.6f;

        /// <summary>とどめの組みが始まった：斬られる側のモーションを始める（押されている勢いは捨てる）。</summary>
        public bool BeginExecution()
        {
            if (!CanExecute) return false;
            KnockVelocity = Vector3.zero;
            _releaseToken = true;
            Enter(GruntState.Executed, AnimExecuted);
            _stateTimer = ExecutionSafetySeconds;
            return true;
        }

        /// <summary>
        /// 最後の一撃：必ず倒れる。アニメは組みのまま続けて崩れ落ちる（Enter で再生し直さない）。受け付けたら true。
        /// </summary>
        public bool FinishExecution()
        {
            if (State != GruntState.Executed) return false;
            Hp = 0f;
            _died = true;
            _releaseToken = true;
            KnockVelocity = Vector3.zero;
            _corpseFalling = false;
            State = GruntState.Dead;
            _stateTimer = -ExecutionCollapseSeconds;
            return true;
        }

        /// <summary>盾を構えているか（移動・待機・隙の間。振っている・撃っている・よろめき・のけぞり・倒れ中は下りている）。</summary>
        public bool IsGuardUp => _s.GuardHalfAngle > 0f && (State == GruntState.Move || State == GruntState.Recover);

        /// <summary>吹き飛びから地面に着いた（View が地面より下に来たら呼ぶ）。</summary>
        public void Land()
        {
            if (State == GruntState.Drop)
            {
                // 着地：周りに一撃（Presenter）→ 着地の硬直（隙）。
                KnockVelocity = Vector3.zero;
                _dropLanded = true;
                _releaseToken = true;
                Enter(GruntState.Recover, AnimDropLand);
                _stateTimer = _s.RecoverySeconds + 0.4f;
                return;
            }
            if (State == GruntState.Launched)
            {
                // 宙のモーションは落ちきって寝た姿勢で終わる（実測）ので、アニメはそのままで「寝ている」段から始める。
                KnockVelocity = new Vector3(KnockVelocity.x, 0f, KnockVelocity.z) * 0.3f;
                State = GruntState.Down;
                _downStage = 1;
                _stateTimer = LieSeconds;
            }
            else if (State == GruntState.Dead && _corpseFalling)
            {
                KnockVelocity = new Vector3(KnockVelocity.x, 0f, KnockVelocity.z) * 0.3f;
                _corpseFalling = false;
                _stateTimer = 0f; // ここから CorpseSeconds 数えて消える
            }
        }

        // ---------------------------------------------------------------- 被弾の反応（2026-10-23）

        /// <summary>寝ている秒数（倒れ込み・落ちてから起き上がり始めるまで）。体幹を崩された時は長め＝追い打ちのご褒美。</summary>
        float LieSeconds => _poiseBroken ? 1.6f : 0.6f;
        /// <summary>起き上がりのクリップのこの進捗で戦いに戻る（立ちきる前＝無双のテンポ）。</summary>
        const float GetUpEndPoint = 0.85f;
        /// <summary>のけぞり・押し戻しの減速(m/s²)。押される距離 d から初速 = √(2·減速·d)。</summary>
        const float PushDecel = 18f;

        int _reactionRoll;
        Vector3 _lastFacing = Vector3.forward;
        bool _lieFaceDown;
        int _downStage;
        int _staggerStage;
        string _staggerLoop, _staggerEnd;
        bool _wallHit;

        static float PushSpeed(float distance) => Mathf.Sqrt(2f * PushDecel * Mathf.Max(0f, distance));

        /// <summary>Presenter が毎フレーム自分の向きを知らせる（向きの無い被弾＝パリィの衝撃などでも前後左右を出すため）。</summary>
        public void SetFacing(Vector3 facing)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude > 1e-4f) _lastFacing = facing.normalized;
        }

        /// <summary>その場で倒れ込む（足払い・叩きつけ・壁・崩れ落ち）→ 寝る → 起き上がる。</summary>
        void EnterFall(in EnemyReaction r, Vector3 direction)
        {
            KnockVelocity = direction * PushSpeed(r.Push);
            Enter(GruntState.Down, r.Anim);
            _downStage = 0;
            _stateTimer = r.Seconds;
            _lieFaceDown = r.FaceDown;
        }

        /// <summary>よろめき（盾を崩された）：始めのクリップから。seconds＝ふらつきを含めた長さ。</summary>
        void EnterStagger(float seconds)
        {
            var (start, loop, end) = EnemyReactions.Stagger(_reactionRoll);
            _staggerLoop = loop;
            _staggerEnd = end;
            _staggerStage = 0;
            Enter(GruntState.GuardBroken, start);
            _stateTimer = seconds;
        }

        /// <summary>
        /// 壁・柱にぶつかった（Presenter が、吹き飛び中か大きく押されている途中に壁で止まったら呼ぶ）。
        /// 宙にいれば壁に当たって崩れ落ち、立っていれば背中・横を打ちつけて崩れる。受け付けたら true（土ぼこり・揺れの合図）。
        /// </summary>
        public bool HitWall(Vector3 facing)
        {
            if (!IsAlive && !(State == GruntState.Dead && _corpseFalling)) return false; // 飛んでいる亡骸だけは壁を受け付ける
            Vector3 flat = new Vector3(KnockVelocity.x, 0f, KnockVelocity.z);
            if (State == GruntState.Dead && _corpseFalling && flat.magnitude > 2f)
            {
                // 回転しながら飛んでいる亡骸が壁にぶつかった：回転を止めて壁に当たって落ちる（その場で回り続けない）。
                Enter(GruntState.Dead, EnemyReactions.Wall(true, facing, flat).Anim);
                KnockVelocity = new Vector3(0f, Mathf.Min(0f, KnockVelocity.y), 0f);
                _wallHit = true;
                return true;
            }
            if (State == GruntState.Launched && flat.magnitude > WallSlamSpeed)
            {
                Enter(GruntState.Launched, EnemyReactions.Wall(true, facing, flat).Anim);
                KnockVelocity = new Vector3(0f, Mathf.Min(0f, KnockVelocity.y), 0f);
                _lieFaceDown = true;
                _wallHit = true;
                return true;
            }
            if (State == GruntState.Flinch && flat.magnitude > WallSlamSpeed)
            {
                EnterFall(EnemyReactions.Wall(false, facing, flat), Vector3.zero);
                _wallHit = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 壁に叩きつけられたと見なす水平の速さ(m/s)。強攻撃の押し戻し（√(2·18·2.2) ≒ 8.9）と吹き飛び（11）だけが越える
        /// （通常ののけぞり 6.6・突き 7.3 は越えない＝壁際で斬るたびに崩れ落ちない）。
        /// </summary>
        public const float WallSlamSpeed = 8f;

        /// <summary>壁に叩きつけられた瞬間か（土ぼこり・揺れの合図）。読んだら消える。</summary>
        public bool ConsumeWallHit() { bool r = _wallHit; _wallHit = false; return r; }

        void StartCast()
        {
            AttackSerial++;
            _fired = false;
            _fireRequested = false;
            Enter(GruntState.Cast, AnimCast);
        }

        void StartAttack()
        {
            AttackSerial++;
            Enter(GruntState.Attack, AnimAttack);
        }

        void EnterRecover()
        {
            _releaseToken = true;
            Enter(GruntState.Recover, AnimIdle);
            _stateTimer = _s.RecoverySeconds;
            _backstepPending = true;
        }

        bool _backstepPending;
        GruntMoveMode _dodgeMode;

        /// <summary>
        /// 飛び降り：プレイヤーの 1.2m 手前へ DropSeconds で落ちる放物線の初速（水平＝ずれ÷時間、上下＝高さの差と重力から）。
        /// y(T) = vy·T − ½gT² = −h  →  vy = (½gT² − h) / T。
        /// </summary>
        void StartDrop(in GruntSenses senses)
        {
            float t = Mathf.Max(0.3f, _s.DropSeconds);
            Vector3 flat = new Vector3(senses.ToPlayer.x, 0f, senses.ToPlayer.z);
            float d = flat.magnitude;
            Vector3 dir = d > 1e-3f ? flat / d : Vector3.forward;
            Vector3 horizontal = dir * Mathf.Max(0f, d - 1.2f) / t;
            float vy = (0.5f * Gravity * t * t - senses.HeightAbovePlayer) / t;
            KnockVelocity = horizontal + Vector3.up * vy;
            _dropCooldown = 6f;
            _releaseToken = true;
            AttackSerial++;
            Enter(GruntState.Drop, AnimDrop);
        }

        /// <summary>後ろ・横へ跳ぶ（避ける・下がる）。番を持っていれば返す。</summary>
        void StartDodge(GruntMoveMode mode)
        {
            _dodgeMode = mode;
            _dodgeCooldown = _s.DodgeCooldown;
            _releaseToken = true;
            Enter(GruntState.Dodge, mode == GruntMoveMode.Left ? AnimDodgeL : mode == GruntMoveMode.Right ? AnimDodgeR : AnimDodgeB);
            _stateTimer = _s.DodgeSeconds;
        }

        /// <summary>ループのアニメ（待機・歩き・走り）は、今と違う時だけ切り替える（毎フレーム再生し直さない）。</summary>
        void SetLoop(string anim)
        {
            if (Animation == anim) return;
            Animation = anim;
            AnimationSerial++;
        }

        void Enter(GruntState state, string anim)
        {
            State = state;
            _stateTimer = 0f;
            Animation = anim;
            AnimationSerial++;
        }
    }
}

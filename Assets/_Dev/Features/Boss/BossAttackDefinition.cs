using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスの技 1 つの「当たる部位と区間」。例: 右爪(ClawR) をクリップ進捗 0.40〜0.58 の間だけ有効にする。
    /// </summary>
    [Serializable]
    public struct BossHitWindow
    {
        [Tooltip("有効にする部位（AttackHitbox の PartName）。例: ClawR / ClawL / Head / Tail")]
        public string Part;

        [Tooltip("当たり区間（クリップ進捗 x=開始, y=終了）")]
        public Vector2 Window;

        [Tooltip("この区間で与えるダメージ")]
        public float Damage;

        [Tooltip("地面を叩く一撃か。区間が開いた瞬間に、部位の足元へ衝撃波（見た目）とカメラの揺れを出す")]
        public bool GroundImpact;

        [Tooltip("捕まえる区間か（拘束攻撃）。当たるとプレイヤーを捕まえ、技の GrabHoldState で締め上げる。ガード・パリィ不可")]
        public bool Grab;
    }

    /// <summary>
    /// ボスの技 1 つの定義（データ）。どの距離・角度で選ぶか、どこまで向き直るか、どこが当たるか、隙の長さ。
    ///
    /// 【ソウルライクの約束ごと】
    ///  ・TrackUntil（進捗）までは予備動作としてプレイヤーの方へ向き直り続け、そこから先は向きを固定する。
    ///    → 振り始めを見てから横に避ければ当たらない（理不尽な追尾をしない）。
    ///  ・EndPoint で攻撃を終え、RecoverySeconds の隙（棒立ち・向き直らない）を置く。→ 反撃のチャンス。
    /// </summary>
    [Serializable]
    public sealed class BossAttackDefinition
    {
        [Tooltip("技の名前（ログ・デバッグ用）")]
        public string Name = "Attack";

        [Tooltip("再生する Animator のステート名（BossDragon.controller のステート名と一致させる）")]
        public string StateName = "Attack1";

        [Tooltip("クリップの長さ(秒)。踏み込み（Lunge）の速さの計算に使う")]
        public float ClipLength = 2f;

        [Tooltip("この形態以上で使う（1 = 最初から / 2 = 第 2 形態から）")]
        public int MinPhase = 1;

        [Tooltip("選ぶ距離の範囲(m)（x=最小, y=最大）")]
        public Vector2 Range = new Vector2(0f, 5f);

        [Tooltip("選ぶ角度の範囲(度)（ボスの正面を 0、真後ろを 180 とした左右対称の角度）。尻尾なぎ払いは 60〜180 など")]
        public Vector2 Angle = new Vector2(0f, 70f);

        [Tooltip("選ばれやすさ（重み）")]
        public float Weight = 1f;

        [Tooltip("一度使ったら、この秒数は選ばない")]
        public float Cooldown = 0f;

        [Range(0f, 1f)]
        [Tooltip("この進捗までは予備動作として向き直る。以降は向きを固定（避けられるように）")]
        public float TrackUntil = 0.3f;

        [Tooltip("予備動作中の向き直りの速さ(度/秒)")]
        public float TrackTurnSpeed = 180f;

        [Range(0f, 1f)]
        [Tooltip("この進捗で攻撃を終えて隙に移る")]
        public float EndPoint = 0.85f;

        [Tooltip("攻撃後の隙(秒)。棒立ちで向き直らない＝反撃のチャンス")]
        public float RecoverySeconds = 0.8f;

        [Tooltip("踏み込む距離(m)。アニメがその場で動くため、飛びかかり等はこの距離をスクリプトで前進させる。0 なら踏み込まない")]
        public float LungeDistance = 0f;

        [Tooltip("踏み込む区間（クリップ進捗）")]
        public Vector2 LungeWindow = new Vector2(0.2f, 0.4f);

        [Tooltip("当たる部位と区間（複数可。噛みつき→尻尾のような連携は 2 つ）")]
        public List<BossHitWindow> Hits = new();

        [Header("飛び道具（地上で撃つ技）")]
        [Tooltip("この技の間に撃つ弾の数（0 なら撃たない）。弾はドラゴンの光弾と同じ仕組み（撃った瞬間のプレイヤーの足元へ・追尾しない）")]
        public int ProjectileCount = 0;

        [Tooltip("弾を撃つ区間（クリップ進捗）。この間に等間隔で ProjectileCount 発")]
        public Vector2 ProjectileWindow = new Vector2(0.4f, 0.6f);

        [Header("連携・ディレイ・戻り")]
        [Tooltip("この技の終わりに続けて出せる技の番号（連携）。条件（距離・角度・形態）に合う物から選ぶ。空なら連携しない")]
        public List<int> FollowUps = new();

        [Tooltip("ON なら連携の確率・回数の上限に関係なく、必ず FollowUps のどれかへつなぐ（予告の技＝カニの挑発 → 大技）")]
        public bool ForceFollowUp = false;

        [Range(0f, 1f)]
        [Tooltip("ディレイ攻撃にする確率。予備動作の途中で一瞬溜め（ほぼ止まって見つめる）、それから一気に振る＝回避のタイミングをずらす")]
        public float DelayChance = 0f;

        [Tooltip("技の後に戻るアニメ。空なら Idle1。叩きつけ・飛びかかりのように『立ち上がった姿勢』で終わる技は " +
                 "TransitionFlyingToIdle1（その姿勢から通常の待機へ戻るクリップ）にすると、待機へ滑って戻らない")]
        public string RecoveryAnimation = "";

        [Header("拘束攻撃（捕まえる区間＝BossHitWindow.Grab）")]
        [Tooltip("捕まえた後に再生する締め上げのステート（空なら捕まえない）")]
        public string GrabHoldState = "";
        [Tooltip("締め上げる長さ（秒）。プレイヤーの連打で縮む")]
        public float GrabSeconds = 2.6f;
        [Tooltip("締め上げの間、0.55 秒ごとのダメージ")]
        public float GrabTickDamage = 6f;
        [Tooltip("最後に投げ捨てる一撃のダメージ")]
        public float GrabThrowDamage = 18f;

        [Header("潮柱（港の武将）")]
        [Tooltip("地面を叩く区間（GroundImpact）が開いた瞬間、叩いた所から海水の柱を噴き上げる並び方（None なら出さない）")]
        public GeyserPattern Geysers = GeyserPattern.None;
        [Tooltip("柱の数（列なら 1 列の本数、輪なら 1 周の本数）")]
        public int GeyserCount = 0;

        [Header("頭脳（ビヘイビアツリー＋点数づけ）")]
        [Tooltip("技の性格。頭脳（BossBrain）がプレイヤーの行動に合わせて技を選ぶ手がかり（回復を見たら間合いを詰める技、ガードを固めたら崩す技…）。" +
                 "頭脳を持たないボスは使わない")]
        public BossMoveTags Tags = BossMoveTags.None;
    }

    /// <summary>
    /// 技の性格（頭脳が技を選ぶ手がかり。複数を組み合わせる）。
    /// 技そのものの性能はほかの値（距離・角度・当たり）で決まり、ここは「どういう場面で出すと効くか」だけを書く。
    /// </summary>
    [Flags]
    public enum BossMoveTags
    {
        None = 0,
        GapCloser = 1 << 0,  // 遠くから間合いを詰める（跳びかかり・引き寄せ）＝回復・離れた相手に
        Fast = 1 << 1,       // 出が速い（噛みつき・払い）＝振り終わりの隙を突く
        GuardBreak = 1 << 2, // 重い一撃（叩きつけ・のしかかり）＝ガードを固めた相手に（頭脳がガード不能にして出す）
        MultiHit = 1 << 3,   // 何度も当たる・タイミングがずれる（二連鞭）＝回避を続ける相手に
        Ranged = 1 << 4,     // 飛び道具（ロケット）＝離れた相手に
        Sweep = 1 << 5,      // 横に広い（払い・薙ぎ）＝横へ回り込む相手に
    }
}

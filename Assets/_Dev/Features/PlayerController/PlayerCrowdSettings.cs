using System;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 無双の薙ぎ払いの調整値（通常攻撃で、雑魚＝ICrowdTarget にだけ効く扇形の当たり）。
    /// 刃の当たり（PlayerAttackSettings の HitWindow）とは別に足す。ボスには効かない。スキルの当たりは PlayerSkillMoveset。
    /// </summary>
    [Serializable]
    public struct PlayerCrowdSettings
    {
        [Header("薙ぎ払い（通常攻撃・雑魚だけ）")]
        [Tooltip("振りの当たり区間が開いた瞬間、前方の扇形の中の雑魚をまとめて斬る。半径(m)。剣閃の見た目の大きさに合わせる")]
        public float ArcRadius;
        [Tooltip("扇形の左右の角度(度)。90 で前方半円")]
        public float ArcHalfAngle;
        [Tooltip("締め（4 段目）の半径(m)。締めは広く・全員吹き飛ばす")]
        public float FinisherRadius;
        [Tooltip("締めの扇形の左右の角度(度)。180 で全周")]
        public float FinisherHalfAngle;

        [Header("技の範囲")]
        [Tooltip("スキル・派生攻撃・無双乱舞・急降下斬りの当たる範囲の倍率（技データの半径・飛ぶ斬撃の幅と飛距離に掛ける）。" +
                 "演出の大きさも当たる範囲に合わせて大きくなる。0 以下は 1（後から足したフィールドの 0 初期化対策）")]
        public float SkillRangeScale;

        [Header("振りの光")]
        [Tooltip("振るたびに、薙ぎ払いの範囲いっぱいの三日月の光を出す")]
        public bool ShowSwingArc;

        // ---------------------------------------------------------------- 当たりを見た目に近づける（2026-11-18「見た目より当たりが広い」）
        // シーンに保存された値（旧 4.8m/±100° など）を 1 つずつ書き換える代わりに、使う場所（PlayerView.CrowdSettings）で
        // この定数に差し替える。戻したい時はここの値だけ変えればよい。ShowSwingArc だけはシーンの値を使う。
        // 2026-11-28 試遊「雑魚敵に対して無双できない」：2.6m/±60°・3.4m/±120° に絞っていたのを、無双の薙ぎ払いに戻して広げた
        // （通常 6.0m・±130°、締め 8.0m・全周）。雑魚（ICrowdTarget）だけに効く範囲なので、ボスには影響しない。
        public const float TunedArcRadius = 6.0f;
        public const float TunedArcHalfAngle = 130f;
        public const float TunedFinisherRadius = 8.0f;
        public const float TunedFinisherHalfAngle = 180f;
        public const float TunedSkillRangeScale = 1.1f;

        /// <summary>シーンの値に関係なく、薙ぎ払いの範囲と技の範囲倍率を絞った値にした複製を返す（三日月の光の半径も同じ値から出るので見た目と当たりが揃う）。</summary>
        public PlayerCrowdSettings Tuned()
        {
            var c = this;
            c.ArcRadius = TunedArcRadius;
            c.ArcHalfAngle = TunedArcHalfAngle;
            c.FinisherRadius = TunedFinisherRadius;
            c.FinisherHalfAngle = TunedFinisherHalfAngle;
            c.SkillRangeScale = TunedSkillRangeScale;
            return c;
        }

        public static PlayerCrowdSettings Default => new PlayerCrowdSettings
        {
            // 以前は 4.8m・±100°・締め 6.5m・全周・技 1.35 倍（無双の爽快感で拡大）だったが、見た目より広いので 2026-11-18 に絞った。
            ArcRadius = TunedArcRadius,
            ArcHalfAngle = TunedArcHalfAngle,
            FinisherRadius = TunedFinisherRadius,
            FinisherHalfAngle = TunedFinisherHalfAngle,
            SkillRangeScale = TunedSkillRangeScale,
            ShowSwingArc = true,
        };
    }
}

using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 走り出し（スタート）とその場の旋回を、見た目だけで出すかどうかを決める純粋関数（テスト <c>LocomotionPolishTests</c>）。
    ///
    /// 【なぜ見た目だけか】入力の反応を遅らせないため。スクリプトの移動は今までどおり即座に加速・回頭し（足し込む遅れは 0）、
    /// 走り出しの踏み込み（ARPG の Sprint_Start）とその場の旋回（Turn_90）は Animator のステートを重ねて見せるだけにした。
    /// 攻撃・回避・被弾は Animator の AnyState 遷移と Model の優先処理で割り込むので、再生中でも操作は奪われない。
    /// 止まる（ブレーキ）と走り中の逆向き（ピボット）は PlayerModel.TickFootwork に既にあり、クリップだけ ARPG に差し替えた。
    /// </summary>
    public static class LocomotionPolish
    {
        /// <summary>この速さ(m/s)未満は「止まっている」とみなして走り出し・旋回の候補にする。</summary>
        public const float IdleSpeed = 0.5f;
        /// <summary>走り出しの踏み込みを出す入力の倒し量（歩きの軽い倒しでは出さない）。</summary>
        public const float StartInput = 0.7f;
        /// <summary>その場の旋回を出す、キャラの向きと入力方向の差（度）。これ未満は走り出しの踏み込みだけ。</summary>
        public const float TurnAngle = 100f;
        /// <summary>同じ動作を続けて出さない間隔（秒）。スティックの揺れで連発しないように。</summary>
        public const float Cooldown = 0.45f;

        /// <summary>
        /// 今の状況から出す足運びを返す（出さないなら None）。
        /// </summary>
        /// <param name="speed">今の水平の速さ(m/s)</param>
        /// <param name="input">スティックの倒し量(0..1)</param>
        /// <param name="signedAngle">キャラの前方→入力方向の符号付き角（度、右回りが正）</param>
        /// <param name="sinceLast">前回の走り出し・旋回からの秒</param>
        /// <param name="busy">ガード・ロックオン横歩き・止まる滑りの最中などで出さない時 true</param>
        public static LocomotionAction ResolveStart(float speed, float input, float signedAngle, float sinceLast, bool busy)
        {
            if (busy || sinceLast < Cooldown) return LocomotionAction.None;
            if (speed >= IdleSpeed || input < StartInput) return LocomotionAction.None;
            float abs = Mathf.Abs(signedAngle);
            // 大きく振り向く時（後ろ寄り）は旋回。右回り（正）なら右の旋回。
            if (abs >= TurnAngle) return signedAngle > 0f ? LocomotionAction.TurnRight : LocomotionAction.TurnLeft;
            // それ以外は走り出しの踏み込み。左右の足は入力が左右のどちら寄りかで選ぶ（真正面は右足）。
            return signedAngle < 0f ? LocomotionAction.StartLeft : LocomotionAction.StartRight;
        }
    }
}

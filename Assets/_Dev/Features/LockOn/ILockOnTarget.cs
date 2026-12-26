using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// ロックオンできる対象の抽象。敵に付ける <see cref="LockOnTarget"/> が実装する。
    /// ロジック（<see cref="LockOnModel"/> / <see cref="LockOnSelector"/>）はこの interface だけを見るので、
    /// EditMode テストでは手書きのフェイク対象に差し替えられる。
    /// </summary>
    public interface ILockOnTarget
    {
        /// <summary>ロックオンの注視点（ワールド）。カメラが見る点・マーカーを出す点。敵の胸元あたり。</summary>
        Vector3 Position { get; }

        /// <summary>今ロックオンできるか。死亡中などは false（選ばれない・ロック中なら自動解除）。</summary>
        bool IsTargetable { get; }

        /// <summary>
        /// 画面に収めたい大きさ（半径 m）。人型は 1、大型ボスは 3〜5 など。
        /// ロックオンカメラはこの大きさに合わせて後ろへ引き、大きな相手でもプレイヤーと一緒に画面に収める。
        /// </summary>
        float FramingRadius { get; }

        /// <summary>ロックオン優先ボーナス（大きいほど選ばれやすい。精鋭・ボスを雑魚より優先するため）。</summary>
        float LockOnPriority => 0f;
    }
}

using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 氷ビルドの「冷え → 凍結 → 砕け」を受けられる相手（雑魚だけ。ボス・機騎士は実装しない＝凍らない）。
    ///
    /// 【なぜ専用の口か】凍結の状態（冷えの量・凍る時間）は主人公側の FrostField が持つ（Docs/Perks.md §2）。雑魚側が知るのは
    /// 「凍らされている間は動かずアニメが止まり、氷の見た目になる」ことだけ＝<see cref="SetFrozen"/>。
    /// 「倒されたか」は <see cref="IsAlive"/> を主人公側が毎フレーム見て検出する（雑魚の死亡処理に手を入れずに済む）。
    /// </summary>
    public interface IFrostable : IHittable
    {
        /// <summary>生きているか（倒された凍結中の相手を、主人公側が検出して砕く）。</summary>
        bool IsAlive { get; }

        /// <summary>今凍らせてよい状態か（吹き飛び中・倒れている・潜っている・組みの最中などは凍らせない＝空中で固まらない）。</summary>
        bool CanFreeze { get; }

        /// <summary>体の位置（砕けの中心・近さの判定）。倒れた後も有効。</summary>
        Vector3 FrostPosition { get; }

        /// <summary>凍る／解ける。凍っている間は雑魚の行動が止まり（アニメも止まる）、氷の見た目になる。</summary>
        void SetFrozen(bool frozen);
    }

    /// <summary>氷ビルドの見た目の合図の種類。</summary>
    public enum FrostCueKind
    {
        /// <summary>凍った（Position＝その場）。</summary>
        Freeze,
        /// <summary>砕けた（Position＝中心、Radius＝破片が届く半径）。</summary>
        Shatter,
        /// <summary>冷気の広がり（冷気の回避・フロストブルーム。Radius＝広がる半径）。</summary>
        ColdBurst,
    }

    /// <summary>氷ビルドの見た目の合図（CombatEventHub.FrostCues。BuildVisualsPresenter が受ける）。CombatVfxDirector には触れずに見た目へつなぐ。</summary>
    public readonly struct FrostCue
    {
        public readonly FrostCueKind Kind;
        public readonly Vector3 Position;
        public readonly float Radius;

        public FrostCue(FrostCueKind kind, Vector3 position, float radius = 0f)
        {
            Kind = kind; Position = position; Radius = radius;
        }
    }
}

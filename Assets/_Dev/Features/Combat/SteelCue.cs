using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>鋼ビルドの見た目の合図の種類。</summary>
    public enum SteelCueKind
    {
        /// <summary>ガードで受けた（Position＝受けた点。鈍い銀の火花に小さな琥珀の火花）。</summary>
        GuardSpark,
        /// <summary>極みのパリィの衝撃波（Position＝プレイヤー、Radius＝広がる半径。銀の輪が広がる）。</summary>
        Wave,
        /// <summary>不動の構えが始まった／終わった（Position＝プレイヤー。始まっている間は足元と体に銀のオーラ）。</summary>
        StanceBegin,
        StanceEnd,
        /// <summary>不動の構えの大反撃（Position＝プレイヤー、Radius＝半径）。</summary>
        Counter,
        /// <summary>シールドチャージの踏み込み（Position＝プレイヤー）。</summary>
        Charge,
        /// <summary>盾の記憶の盾打ち（Position＝当たった点）。</summary>
        Bash,
    }

    /// <summary>鋼ビルドの見た目の合図（CombatEventHub.SteelCues。BuildVisualsPresenter が受ける）。</summary>
    public readonly struct SteelCue
    {
        public readonly SteelCueKind Kind;
        public readonly Vector3 Position;
        public readonly float Radius;

        public SteelCue(SteelCueKind kind, Vector3 position, float radius = 0f)
        {
            Kind = kind; Position = position; Radius = radius;
        }
    }
}

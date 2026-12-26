using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>雷ビルドの見た目の合図の種類。</summary>
    public enum ThunderCueKind
    {
        /// <summary>敵に帯電を足した（Position＝敵の胸の高さ、Radius＝帯電の割合 0..1。小さな紫の火花）。</summary>
        Charge,
        /// <summary>落雷（Position＝落ちる敵の足元。空から地面への太い稲妻と、閃光）。</summary>
        Strike,
        /// <summary>連鎖（Position＝飛び元、Target＝飛び先。2 点をつなぐ稲妻）。</summary>
        Chain,
        /// <summary>極みの大落雷（Position＝プレイヤーの足元、Radius＝半径。周りに稲妻を何本も落とす）。</summary>
        Mastery,
        /// <summary>雷突きの踏み込み（Position＝プレイヤー。短い紫の輪）。</summary>
        Thrust,
    }

    /// <summary>
    /// 雷ビルドの見た目の合図（CombatEventHub.ThunderCues。BuildVisualsPresenter が受ける）。
    /// 【なぜ専用の合図か】当たりの処理（PlayerPresenter.Thunder）と見た目を、既存の CombatVfxDirector に触れずにつなぐため
    /// （AfterglowCue / FrostCue / WispCue と同じ方針）。
    /// </summary>
    public readonly struct ThunderCue
    {
        public readonly ThunderCueKind Kind;
        public readonly Vector3 Position;
        public readonly Vector3 Target;
        public readonly float Radius;

        public ThunderCue(ThunderCueKind kind, Vector3 position, Vector3 target = default, float radius = 0f)
        {
            Kind = kind; Position = position; Target = target; Radius = radius;
        }
    }
}

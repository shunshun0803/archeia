using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>灯の精ビルドの見た目の合図の種類。</summary>
    public enum WispCueKind
    {
        /// <summary>精が敵に当たった（Position に小さな金の閃光）。</summary>
        Hit,
        /// <summary>極みの爆ぜ（Position を中心に Radius の金の輪）。</summary>
        Burst,
        /// <summary>守りの精が一撃を肩代わりした（Position＝プレイヤー。精が砕ける光）。</summary>
        Absorb,
        /// <summary>ウィスプショットの発射（Position＝プレイヤー、金の輪）。</summary>
        Volley,
    }

    /// <summary>
    /// 灯の精ビルドの見た目の合図（CombatEventHub.WispCues。BuildVisualsPresenter が受ける）。
    /// 【なぜ専用の合図か】当たりの処理（PlayerPresenter）と見た目を、既存の CombatVfxDirector に触れずにつなぐため（AfterglowCue / FrostCue と同じ方針）。
    /// </summary>
    public readonly struct WispCue
    {
        public readonly WispCueKind Kind;
        public readonly Vector3 Position;
        public readonly float Radius;

        public WispCue(WispCueKind kind, Vector3 position, float radius = 0f)
        {
            Kind = kind; Position = position; Radius = radius;
        }
    }
}

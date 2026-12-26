using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>炎ビルドの見た目の合図の種類。</summary>
    public enum FireCueKind
    {
        /// <summary>敵が炎上した（Position＝敵の胸の高さ。小さな炎の閃光）。</summary>
        Ignite,
        /// <summary>継続ダメージの 1 回（Position＝敵の胸。小さな火の粉）。</summary>
        Tick,
        /// <summary>炎上したまま倒れた雑魚の爆発（Position＝足元、Radius＝爆発の半径）。</summary>
        Explosion,
        /// <summary>炎の線（Position＝始点、Target＝終点。地面に走る炎）。</summary>
        Line,
        /// <summary>火柱（Position＝足元、Radius＝半径。立ち上る炎と輪）。Mastery の火柱も同じ。</summary>
        Pillar,
        /// <summary>残り火の舞が始まった（Position＝プレイヤー、Radius＝半径。周りに舞う火の粉の輪）。</summary>
        EmberDance,
        /// <summary>燃えている最中の炎（Position＝体の炎を出す点、Radius＝ばらつき。毎フレーム数体ぶんだけ出す）。</summary>
        Burning,
    }

    /// <summary>
    /// 炎ビルドの見た目の合図（CombatEventHub.FireCues。BuildVisualsPresenter が受ける）。
    /// 【なぜ専用の合図か】当たりの処理（PlayerPresenter.Fire）と見た目を既存の CombatVfxDirector に触れずにつなぐため
    /// （ThunderCue / FrostCue と同じ方針）。
    /// </summary>
    public readonly struct FireCue
    {
        public readonly FireCueKind Kind;
        public readonly Vector3 Position;
        public readonly Vector3 Target;
        public readonly float Radius;

        public FireCue(FireCueKind kind, Vector3 position, Vector3 target = default, float radius = 0f)
        {
            Kind = kind; Position = position; Target = target; Radius = radius;
        }
    }
}

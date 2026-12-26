using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>祓いビルドの見た目の合図の種類。</summary>
    public enum PurifyCueKind
    {
        /// <summary>印の表示（Position＝敵の頭の少し上、Marks＝今の印の数 0..5）。毎フレーム流す＝現れている間だけ小さな赤い紋様が出る。</summary>
        Mark,
        /// <summary>印が弾けた（Position＝敵の胸の高さ。灰白の閃光と輪。印は赤から灰白へ変わって散る）。</summary>
        Burst,
        /// <summary>極みの浄化の波（Position＝プレイヤー、Radius＝広がる半径。灰白の輪が広がる）。</summary>
        Wave,
        /// <summary>赤い力を剥がした敵（Position＝その敵）。小さな灰白の火花。</summary>
        Strip,
    }

    /// <summary>
    /// 祓いビルドの見た目の合図（CombatEventHub.PurifyCues。BuildVisualsPresenter が受ける）。
    /// 【なぜ専用の合図か】当たりの処理（PlayerPresenter.Purify）と見た目を、既存の CombatVfxDirector に触れずにつなぐため（ThunderCue 等と同じ方針）。
    /// </summary>
    public readonly struct PurifyCue
    {
        public readonly PurifyCueKind Kind;
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly int Marks;

        public PurifyCue(PurifyCueKind kind, Vector3 position, float radius = 0f, int marks = 0)
        {
            Kind = kind; Position = position; Radius = radius; Marks = marks;
        }
    }
}

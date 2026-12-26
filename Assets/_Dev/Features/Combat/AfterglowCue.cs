using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>残光ビルドの見た目の合図の種類。</summary>
    public enum AfterglowCueKind
    {
        /// <summary>残像を 1 体その場へ置く（残像の刃：回避の始まりに残す。Seconds＝その残像が斬るまでの秒）。</summary>
        PinGhost,
        /// <summary>シアンの残像を Seconds 秒の間、続けて置く（シャドウスラストの駆け抜け）。</summary>
        Trail,
        /// <summary>分身の 1 コマ：今のポーズを焼き、Seconds 秒遅れて短く見せる（ミラージュの分身）。</summary>
        CloneFrame,
        /// <summary>残像の刃の斬り（Position に斬撃の光）。</summary>
        BladeSlash,
        /// <summary>時間停止の連斬：始まり／斬り（Position）／終わり。</summary>
        TimeStopBegin,
        TimeStopCut,
        TimeStopEnd,
        /// <summary>加速の始まり（Seconds＝続く秒）と終わり。</summary>
        AccelerationBegin,
        AccelerationEnd,
    }

    /// <summary>
    /// 残光ビルドの見た目の合図（CombatEventHub.AfterglowCues）。
    /// 【なぜ専用の合図か】当たりの処理（PlayerPresenter）と見た目（BuildVisualsPresenter→AfterimageEmitter / BuildVisuals）を、
    /// 既存の CombatVfxDirector に触れずにつなぐため。Presenter は見た目の部品を知らず、ここへ「何が起きたか」だけを流す。
    /// </summary>
    public readonly struct AfterglowCue
    {
        public readonly AfterglowCueKind Kind;
        public readonly Vector3 Position;
        public readonly float Seconds;

        public AfterglowCue(AfterglowCueKind kind, Vector3 position = default, float seconds = 0f)
        {
            Kind = kind; Position = position; Seconds = seconds;
        }
    }
}

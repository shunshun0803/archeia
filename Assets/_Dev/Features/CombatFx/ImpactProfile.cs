using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 「1回の一過性スクリーン演出」を表す値オブジェクト。
    /// スキル発動・攻撃の振り・回避ダッシュ・（将来の）被弾やヒットを、すべてこの 1 構造体で表現し、
    /// <see cref="CombatFxDirector.PlayImpact"/> に渡せば共通のエンベロープで再生される。
    ///
    /// 各効果の値は「そのバースト中の最大強度」。Director が時間で 1→0 に減衰させる。
    /// HitStop* を 0 にすればフリーズ無し。Flash を 0 にすればフラッシュ無し、という具合に
    /// フィールドを 0 にするだけで個別に無効化できる。
    /// </summary>
    public struct ImpactProfile
    {
        /// <summary>バーストの長さ(秒)。この時間で強度が 1→0 に減衰する。</summary>
        public float Duration;

        /// <summary>放射(ズーム)ブラーの最大強度 0..1。</summary>
        public float RadialBlur;

        /// <summary>色収差の最大強度 0..1。</summary>
        public float Chroma;

        /// <summary>フラッシュの最大強度 0..1。</summary>
        public float Flash;

        /// <summary>フラッシュ色（HDR可）。</summary>
        public Color FlashColor;

        /// <summary>ビネット脈動の最大強度 0..1。</summary>
        public float Vignette;

        /// <summary>彩度ダウンの最大強度 0..1。</summary>
        public float Desaturate;

        /// <summary>放射ブラー＆色収差の中心（画面UV, 0..1）。被弾方向に寄せる用途。</summary>
        public Vector2 Center;

        /// <summary>ヒットストップ（フリーズ）の長さ(実秒)。0 でフリーズ無し。</summary>
        public float HitStopDuration;

        /// <summary>フリーズ中の timeScale（0 に近いほど強い静止）。</summary>
        public float HitStopScale;

        /// <summary>カメラの揺れの強さ（おおよそ揺れ幅 m）。0 で揺れ無し。0.3〜0.6 が目安。</summary>
        public float Shake;

        /// <summary>揺れの長さ(秒)。</summary>
        public float ShakeDuration;

        /// <summary>揺れ方。true = ゴゴゴと続く地鳴り（咆哮）、false = ドンと一発（着地・ダウン）。</summary>
        public bool ShakeRumble;

        /// <summary>
        /// 優先度。再生中のバーストより低い優先度の要求は無視する（フリーズも含めて）。
        /// 例: ボスを倒した剣の一撃では「撃破のスロー演出」と「打撃の衝撃」が同じフレームに来るが、
        /// 後から来た打撃で撃破演出を上書きしないようにする。通常 0、ボス戦の節目は 1。
        /// </summary>
        public int Priority;
    }
}

using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 戦闘スクリーンFX（被弾/発動の一過性ポスト演出）のパラメータ容器。
    ///
    /// URP のカスタムポストは「Volume にパラメータを置き、RendererFeature/Pass がそれを読んで
    /// フルスクリーンシェーダーへ流し込む」のが定番。この VolumeComponent がその“パラメータの単一情報源”。
    ///
    /// 2 つの役割を兼ねる：
    ///   1) Inspector で authoring（手動で値を動かして効果を確認・微調整）
    ///   2) 実行時に <see cref="CombatFxDirector"/> が各 value を毎フレーム上書きして演出をアニメさせる
    ///
    /// 【Step 2】配管検証(Step 1)の単一ティントを、実戦で使う 5 効果に拡張：
    ///   放射(ズーム)ブラー / 色収差(RGBスプリット) / フラッシュ / ビネット脈動 / 彩度ダウン。
    ///
    /// <see cref="IPostProcessComponent.IsActive"/> が false の間は RendererFeature 側で
    /// パスを丸ごとスキップするので、演出していないフレームは一切負荷が増えない。
    /// すべての効果は強度 0 のとき「無効」になるよう実装してある（既定はすべて 0）。
    /// </summary>
    [Serializable]
    [VolumeComponentMenu("Custom/Combat Screen FX")]
    public sealed class CombatScreenFxVolumeComponent : VolumeComponent, IPostProcessComponent
    {
        // --- 放射(ズーム)ブラー：中心に向かって画面が流れる。被弾/発動のインパクト ---

        /// <summary>放射ブラーの強さ(0..1)。中心へ向かう数タップ平均の引き量。</summary>
        public ClampedFloatParameter radialBlur = new(0f, 0f, 1f);

        /// <summary>放射ブラー＆色収差の中心（画面UV, 0..1）。既定は画面中央。被弾方向に寄せる用途。</summary>
        public Vector2Parameter radialCenter = new(new Vector2(0.5f, 0.5f));

        // --- 色収差(RGBスプリット)：中心から離れるほど R/B がずれる。レンズ歪み感 ---

        /// <summary>色収差の強さ(0..1)。中心からの距離に比例して R と B の UV をずらす。</summary>
        public ClampedFloatParameter chroma = new(0f, 0f, 1f);

        // --- フラッシュ：画面全体を一瞬その色へ加算。被弾の白フラッシュ/発動の発光 ---

        /// <summary>フラッシュ色（HDR可）。Bloom と併用すると発光して映える。</summary>
        public ColorParameter flashColor = new(Color.white, hdr: true, showAlpha: false, showEyeDropper: true);

        /// <summary>フラッシュの強さ(0..1)。flashColor を加算する量。</summary>
        public ClampedFloatParameter flash = new(0f, 0f, 1f);

        // --- ビネット脈動：縁を瞬間的に締める。緊張/集中の演出（常時ビネットは組み込みVolume側）---

        /// <summary>ビネット脈動の強さ(0..1)。縁を一時的に暗く締める量。</summary>
        public ClampedFloatParameter vignettePulse = new(0f, 0f, 1f);

        // --- 彩度ダウン：時間が止まったような脱色。ヒットストップ中に薄く効かせる ---

        /// <summary>彩度ダウンの強さ(0..1)。1 で完全モノクロへ寄せる。</summary>
        public ClampedFloatParameter desaturate = new(0f, 0f, 1f);

        // --- 集中線：スプリント中に画面の縁へ放射状の線を流す。スピード感（一過性ではなく持続する演出）---

        /// <summary>集中線の強さ(0..1)。</summary>
        public ClampedFloatParameter speedLines = new(0f, 0f, 1f);

        /// <summary>集中線の色（HDR可）。</summary>
        public ColorParameter speedLinesColor = new(new Color(1f, 1f, 1f, 1f), hdr: true, showAlpha: false, showEyeDropper: true);

        /// <summary>
        /// いずれかの効果が有効ならパスを実行する。すべて 0 なら false を返してパスを完全スキップ。
        /// </summary>
        // --- 状態の層（命火：乱れ・低火・覚醒・種火。一瞬のバーストとは別に、状態が続く間ずっと効く）---
        // 一瞬の演出（上の flash や desaturate）は CombatFxDirector がバーストの終わりに 0 へ戻すので、同じ値を共有すると消し合う。
        // そのため状態の演出は別の値にした（LifeFlameScreenFx が毎フレーム書く）。

        /// <summary>画面の縁の炎の揺らぎ（乱れ＝赤、覚醒・種火＝琥珀）。</summary>
        public ClampedFloatParameter stateEdge = new(0f, 0f, 1f);
        public ColorParameter stateEdgeColor = new(new Color(1f, 0.2f, 0.1f), hdr: true, showAlpha: false, showEyeDropper: true);

        /// <summary>画面全体の色合い（覚醒の熱・種火の温かさ）。色を掛けて少し持ち上げる。</summary>
        public ClampedFloatParameter stateTint = new(0f, 0f, 1f);
        public ColorParameter stateTintColor = new(new Color(1.2f, 0.95f, 0.7f), hdr: true, showAlpha: false, showEyeDropper: true);

        /// <summary>低火の恐れ：色が抜け、暗くなり、周りがすぼまる。dreadPulse は鼓動（0..1）で縁が脈打つ。</summary>
        public ClampedFloatParameter dread = new(0f, 0f, 1f);
        public ClampedFloatParameter dreadPulse = new(0f, 0f, 1f);

        /// <summary>画面の周りに舞い上がる火の粉（覚醒）。</summary>
        public ClampedFloatParameter screenEmbers = new(0f, 0f, 1f);

        /// <summary>縁から中心へ飛び込む火の粉（乱れが続く間）。</summary>
        public ClampedFloatParameter edgeSparks = new(0f, 0f, 1f);

        /// <summary>乱れが積もった瞬間の炎の輪（1→0 で縁から内へ走る）。</summary>
        public ClampedFloatParameter flameRing = new(0f, 0f, 1f);

        /// <summary>
        /// インパクトフレーム（強い一撃の瞬間だけ画面を黒と白の 2 色にする）の強さ 0..1。
        /// 書くのは <see cref="CombatFxDirector"/>（<see cref="ImpactFrame"/> の時間割）。
        /// </summary>
        public ClampedFloatParameter impactFrame = new(0f, 0f, 1f);

        /// <summary>インパクトフレームの反転（1＝明るい所を黒・暗い所を白＝1 段目）。</summary>
        public ClampedFloatParameter impactInvert = new(0f, 0f, 1f);

        /// <summary>インパクトフレームの放射の線の中心（画面 UV）。当たった点。</summary>
        public Vector2Parameter impactCenter = new(new Vector2(0.5f, 0.5f));

        public bool IsActive() =>
            impactFrame.value > 0f
            || stateEdge.value > 0f
            || stateTint.value > 0f
            || dread.value > 0f
            || screenEmbers.value > 0f
            || edgeSparks.value > 0f
            || flameRing.value > 0f
            ||
            radialBlur.value > 0f
            || chroma.value > 0f
            || flash.value > 0f
            || vignettePulse.value > 0f
            || desaturate.value > 0f
            || speedLines.value > 0f;
    }
}

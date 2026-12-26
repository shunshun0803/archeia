using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 戦闘スクリーンFX を描く ScriptableRendererFeature。
    /// URP の Renderer（PC_Renderer など）に追加して使う（配線はユーザー）。
    ///
    /// 役割：
    ///   - フルスクリーンシェーダー(Hidden/CombatScreenFx)からマテリアルを生成
    ///   - <see cref="CombatScreenFxVolumeComponent"/> が IsActive のときだけパスを積む
    ///     （演出していないフレームは何もしない＝負荷ゼロ）
    ///
    /// URP 17（Unity 6）では RenderGraph が既定なので、旧 cmd.Blit ではなく
    /// RenderGraph の AddBlitPass で「カメラ色 → マテリアル → 新RT」へ描き、
    /// その新RT を以降のカメラ色として差し替える（公式 Blit サンプルと同じ手法）。
    /// </summary>
    public sealed class CombatScreenFxRendererFeature : ScriptableRendererFeature
    {
        [Tooltip("Hidden/CombatScreenFx を割り当てる。未設定なら Shader.Find で自動解決を試みる。")]
        [SerializeField] Shader _shader;

        [Tooltip("ポスト処理の後に被せる。被弾FXは最終画に乗せたいので AfterRenderingPostProcessing 既定。")]
        [SerializeField] RenderPassEvent _injectionPoint = RenderPassEvent.AfterRenderingPostProcessing;

        Material _material;
        CombatScreenFxPass _pass;

        public override void Create()
        {
            // Inspector 未設定でも動くようフォールバックでシェーダーを探す。
            if (_shader == null)
            {
                _shader = Shader.Find("Hidden/CombatScreenFx");
            }
            if (_shader == null)
            {
                return; // シェーダーが無ければ何もしない（ログは Unity が出す）
            }

            // エンジン管理のマテリアルを生成（CoreUtils が破棄もケアしやすい形で作る）。
            _material = CoreUtils.CreateEngineMaterial(_shader);
            _pass = new CombatScreenFxPass(_material)
            {
                renderPassEvent = _injectionPoint,
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null || _pass == null)
            {
                return;
            }

            // Game ビューだけ（プレビュー/サムネ等では出さない）。
            if (renderingData.cameraData.cameraType != CameraType.Game)
            {
                return;
            }

            // Volume が無効（intensity=0 など）ならパスを積まない＝完全スキップ。
            var volume = VolumeManager.instance.stack.GetComponent<CombatScreenFxVolumeComponent>();
            if (volume == null || !volume.IsActive())
            {
                return;
            }

            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            // 生成したマテリアルを破棄（ドメインリロードやFeature破棄時のリーク防止）。
            CoreUtils.Destroy(_material);
        }

        /// <summary>
        /// 実際の描画 1 パス。RenderGraph で「カメラ色をマテリアル経由で別RTへ Blit」して差し替える。
        /// </summary>
        sealed class CombatScreenFxPass : ScriptableRenderPass
        {
            // VolumeComponent → マテリアルへ流すプロパティの ID（文字列比較を避けるためキャッシュ）。
            static readonly int RadialBlurId = Shader.PropertyToID("_RadialBlurIntensity");
            static readonly int RadialCenterId = Shader.PropertyToID("_RadialCenter");
            static readonly int ChromaId = Shader.PropertyToID("_ChromaIntensity");
            static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
            static readonly int FlashId = Shader.PropertyToID("_FlashIntensity");
            static readonly int VignettePulseId = Shader.PropertyToID("_VignettePulse");
            static readonly int DesaturateId = Shader.PropertyToID("_Desaturate");
            static readonly int SpeedLinesId = Shader.PropertyToID("_SpeedLines");
            static readonly int SpeedLinesColorId = Shader.PropertyToID("_SpeedLinesColor");

            static readonly int StateEdgeId = Shader.PropertyToID("_StateEdge");
            static readonly int StateEdgeColorId = Shader.PropertyToID("_StateEdgeColor");
            static readonly int StateTintId = Shader.PropertyToID("_StateTint");
            static readonly int StateTintColorId = Shader.PropertyToID("_StateTintColor");
            static readonly int DreadId = Shader.PropertyToID("_Dread");
            static readonly int DreadPulseId = Shader.PropertyToID("_DreadPulse");
            static readonly int ScreenEmbersId = Shader.PropertyToID("_ScreenEmbers");
            static readonly int EdgeSparksId = Shader.PropertyToID("_EdgeSparks");
            static readonly int FlameRingId = Shader.PropertyToID("_FlameRing");
            static readonly int ImpactFrameId = Shader.PropertyToID("_ImpactFrame");
            static readonly int ImpactInvertId = Shader.PropertyToID("_ImpactInvert");
            static readonly int ImpactCenterId = Shader.PropertyToID("_ImpactCenter");

            readonly Material _material;

            public CombatScreenFxPass(Material material)
            {
                _material = material;

                // 【重要】カメラ色を「読みながら描く」ので、バックバッファ直書きだとサンプルできない。
                // 中間テクスチャを要求して、必ずサンプル可能な color target を確保する。
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();

                // 現在のカメラ色（入力）。
                TextureHandle source = resourceData.activeColorTexture;

                // 入力と同じ仕様で出力用の一時RTを用意（同一RTの読み書き衝突を避けるため別RTへ描く）。
                TextureDesc destDesc = renderGraph.GetTextureDesc(source);
                destDesc.name = "CombatScreenFx_Color";
                destDesc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(destDesc);

                // この描画フレームの VolumeComponent 値をマテリアルへ反映。
                var volume = VolumeManager.instance.stack.GetComponent<CombatScreenFxVolumeComponent>();
                if (volume != null)
                {
                    _material.SetFloat(RadialBlurId, volume.radialBlur.value);
                    _material.SetVector(RadialCenterId, volume.radialCenter.value);
                    _material.SetFloat(ChromaId, volume.chroma.value);
                    _material.SetColor(FlashColorId, volume.flashColor.value);
                    _material.SetFloat(FlashId, volume.flash.value);
                    _material.SetFloat(VignettePulseId, volume.vignettePulse.value);
                    _material.SetFloat(DesaturateId, volume.desaturate.value);
                    _material.SetFloat(SpeedLinesId, volume.speedLines.value);
                    _material.SetColor(SpeedLinesColorId, volume.speedLinesColor.value);
                    _material.SetFloat(StateEdgeId, volume.stateEdge.value);
                    _material.SetColor(StateEdgeColorId, volume.stateEdgeColor.value);
                    _material.SetFloat(StateTintId, volume.stateTint.value);
                    _material.SetColor(StateTintColorId, volume.stateTintColor.value);
                    _material.SetFloat(DreadId, volume.dread.value);
                    _material.SetFloat(DreadPulseId, volume.dreadPulse.value);
                    _material.SetFloat(ScreenEmbersId, volume.screenEmbers.value);
                    _material.SetFloat(EdgeSparksId, volume.edgeSparks.value);
                    _material.SetFloat(FlameRingId, volume.flameRing.value);
                    _material.SetFloat(ImpactFrameId, volume.impactFrame.value);
                    _material.SetFloat(ImpactInvertId, volume.impactInvert.value);
                    _material.SetVector(ImpactCenterId, volume.impactCenter.value);
                }

                // source → (material, pass 0) → destination の Blit を RenderGraph に登録。
                var blitParams = new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0);
                renderGraph.AddBlitPass(blitParams, passName: "CombatScreenFx Blit");

                // 以降のパスが参照するカメラ色を、加工後の destination に差し替える。
                resourceData.cameraColor = destination;
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 第 3 章「霧の湿地」の全画面の霧を描く ScriptableRendererFeature（PC_Renderer に入れる。MarshBuilder が自動で足す）。
    ///
    /// 霧の場面（シーンの <see cref="MarshFogController"/> が有効）の時だけパスを積む＝他の章では負荷ゼロ。
    /// 判定は MarshFogController が毎フレーム書くグローバル値 _MarshFogEnabled（Shader.GetGlobalFloat）。
    /// 注入点はポスト処理の前＝霧の上に Bloom・トーンマップがかかる（灯の光が霧の中でにじむ）。
    /// 深度テクスチャから点のワールド座標を復元するので、ConfigureInput で深度を要求する。
    /// 作り方は CombatScreenFxRendererFeature と同じ（RenderGraph の AddBlitPass で別 RT に描き、カメラ色を差し替える）。
    /// </summary>
    public sealed class MarshFogRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] Shader _shader;
        [SerializeField] RenderPassEvent _injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        static readonly int EnabledId = Shader.PropertyToID("_MarshFogEnabled");

        Material _material;
        FogPass _pass;

        public override void Create()
        {
            if (_shader == null) _shader = Shader.Find("Hidden/MarshFog");
            if (_shader == null) return;
            _material = CoreUtils.CreateEngineMaterial(_shader);
            _pass = new FogPass(_material) { renderPassEvent = _injectionPoint };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null || _pass == null) return;
            var type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;
            if (Shader.GetGlobalFloat(EnabledId) < 0.5f) return; // 霧の場面ではない
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

        sealed class FogPass : ScriptableRenderPass
        {
            readonly Material _material;

            public FogPass(Material material)
            {
                _material = material;
                requiresIntermediateTexture = true; // カメラ色を読みながら描く
            }

            sealed class PassData
            {
                public TextureHandle Source;
                public Material Material;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();
                TextureHandle source = resourceData.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "MarshFog_Color";
                desc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(desc);

                // 深度テクスチャ（_CameraDepthTexture）を読むので、自前のラスターパスで「読む物」を宣言する
                // （AddBlitPass は深度の読みを宣言しないため、深度が古い・空のままになることがある）。
                using (var builder = renderGraph.AddRasterRenderPass<PassData>("MarshFog", out var data))
                {
                    data.Source = source;
                    data.Material = _material;
                    builder.UseTexture(source, AccessFlags.Read);
                    if (resourceData.cameraDepthTexture.IsValid()) builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                    builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                        Blitter.BlitTexture(ctx.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, 0));
                }
                resourceData.cameraColor = destination;
            }
        }
    }
}

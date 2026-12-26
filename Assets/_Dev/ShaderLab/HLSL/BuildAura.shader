// BuildAura.shader
// -----------------------------------------------------------------------------
// ビルドの「極み」で体の周りに出る光の粒（ParticleSystem の Billboard / Stretched Billboard / Horizontal Billboard 用）。
// 丸くやわらかい点（UV 中心からの距離）を描くだけ。頂点カラーの A でフェード（ParticleSystem の Color over Lifetime）。
// AtmoMote との違い：カメラのすぐ前でも消さない（三人称で主人公の周りに出す粒が、カメラが近い時に消えないように）。
// _DstBlend：1＝加算（光の粒・足元の光）／10＝通常の半透明（赤い煙。加算だと黒っぽい赤が出ない）。
// マテリアルは Features/Perks/Resources/BuildAura/ に置く（ビルドでシェーダーが削られないよう、Resources 経由で参照する）。
// -----------------------------------------------------------------------------
Shader "Tinker/BuildAura"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.7, 0.8, 1.0, 1)
        _Intensity ("Intensity", Range(0, 6)) = 1.0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (1=加算 / 10=通常)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "BuildAura"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.color = IN.color;
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float d = length(IN.uv - 0.5) * 2.0;
                float a = saturate(1.0 - d);
                a *= a;
                float al = a * IN.color.a * _Color.a * _Intensity;
                return half4(_Color.rgb * IN.color.rgb, saturate(al));
            }
            ENDHLSL
        }
    }
}

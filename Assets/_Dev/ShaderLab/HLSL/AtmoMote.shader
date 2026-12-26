// AtmoMote.shader
// -----------------------------------------------------------------------------
// 光芒の中に漂う「ちり」用の粒子シェーダー（ParticleSystem の Billboard 用）。
// 丸くやわらかい点（UV 中心からの距離）を加算で描くだけ。頂点カラーの A でフェードイン/アウトする
// （ParticleSystem の Color over Lifetime）。カメラに近すぎる粒は画面を覆うので消す。
// -----------------------------------------------------------------------------
Shader "Tinker/AtmoMote"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.7, 0.8, 1.0, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1.0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AtmoMote"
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
                float  dist       : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.color = IN.color;
                o.uv = IN.uv;
                o.dist = distance(_WorldSpaceCameraPos, wp);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float d = length(IN.uv - 0.5) * 2.0;
                float a = saturate(1.0 - d);
                a *= a;
                a *= smoothstep(1.5, 5.0, IN.dist);   // カメラのすぐ前の粒は消す
                float al = a * IN.color.a * _Intensity;
                return half4(_Color.rgb * IN.color.rgb, al);
            }
            ENDHLSL
        }
    }
}

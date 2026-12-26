// FlameSheet.shader
// -----------------------------------------------------------------------------
// 炎ビルドの「本物の炎」：コマ送りの炎の絵（16×5 のフリップブック）を ParticleSystem の Texture Sheet Animation で再生し、
// 加算で重ねて描く（重なるほど明るく＝炎の芯が白く飛ぶ）。絵の色（橙〜黄）に _Color（HDR）と頂点カラーを掛けるだけ。
// UV は ParticleSystem が現在のコマへ書き換えて渡すので、ここは単純に引く。
// 以前は丸い光の点を並べていて「火の粉」にしか見えなかった（2026-11-18「炎らしくない」）。
// マテリアルは Features/Perks/Resources/BuildAura/FlameSheet.mat（Resources 経由で参照＝ビルドでシェーダーが削られない）。
// -----------------------------------------------------------------------------
Shader "Tinker/FlameSheet"
{
    Properties
    {
        _MainTex ("Flame Sheet", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1.6, 1.15, 0.6, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "FlameSheet"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.color = IN.color;
                o.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half3 rgb = tex.rgb * _Color.rgb * IN.color.rgb;
                half a = tex.a * IN.color.a * _Color.a;
                return half4(rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}

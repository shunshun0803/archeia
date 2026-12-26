// 光の人影（ムービーの「灯火の声＝初代の巫女」）用のシェーダー。
// 【見た目】体の輪郭（法線が視線と直角に近い所）ほど強く光り、正面は薄く透ける＝「光の輪郭だけの人」。
//   加算合成（Blend One One）なので、暗い背景では光って見え、明るい背景でも白飛びしにくいよう本体（_Core）は控えめにする。
// 【なぜ専用か】URP の Unlit を透過にすると輪郭の光（フレネル）が出せず、粒子用のマテリアルは頂点色が前提でメッシュに使えないため。
// 【揺らぎ】高さと時間で明るさを 1 割だけ揺らして、灯の火のように見せる（止まった光にしない）。
Shader "Tinker/SpiritGlow"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.6, 0.9, 0.35, 1)
        _Rim ("Rim Power（大きいほど輪郭だけが細く光る）", Range(0.5, 8)) = 2.2
        _Core ("Core（正面の薄い光）", Range(0, 1)) = 0.18
        _Alpha ("Alpha（現れる・消える）", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SpiritGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Rim;
                half _Core;
                half _Alpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewWS);
                // フレネル：1 − |n・v| を Rim 乗。輪郭で 1、正面で 0。
                half rim = pow(1.0 - saturate(abs(dot(n, v))), _Rim);
                // 灯の揺らぎ（±10%）。高さで位相をずらすと、下から上へ光が昇って見える。
                half flicker = 0.9 + 0.1 * sin(_Time.y * 3.0 - i.positionWS.y * 4.0);
                half k = (rim + _Core) * flicker * _Alpha;
                return half4(_Color.rgb * k, 1);
            }
            ENDHLSL
        }
    }
}

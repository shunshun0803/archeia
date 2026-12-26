// 稲妻の線（LineRenderer 用）。加算合成で、線の中心ほど明るく・芯は白く、縁は消える。
// LineRenderer の Texture Mode = Stretch で、UV の y が線の幅方向（0=片側の縁 / 0.5=中心 / 1=反対の縁）になるのを使う。
// 色は頂点色（LineRenderer の Color。アルファで点滅・消え際を表す）× _Color（HDR。Bloom で光る）。
Shader "Tinker/Lightning"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.6, 1.5, 3.0, 1)
        _WhiteCore ("White Core", Range(0, 4)) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _WhiteCore;
            CBUFFER_END

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // 幅方向の中心からの距離（0=中心、1=縁）。二乗で縁をやわらかく落とし、6 乗で細い白い芯を作る。
                half d = abs(i.uv.y - 0.5h) * 2.0h;
                half body = saturate(1.0h - d);
                body *= body;
                half core = pow(body, 6.0h) * _WhiteCore;
                half3 c = (_Color.rgb * body + core) * i.color.rgb * i.color.a;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}

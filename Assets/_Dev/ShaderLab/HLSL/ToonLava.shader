Shader "Tinker/ToonLava"
{
    Properties
    {
        [HDR] _CrustColor ("冷えた殻", Color) = (0.22, 0.024, 0.015, 1)
        [HDR] _MeltColor ("溶けた橙", Color) = (1.05, 0.22, 0.025, 1)
        [HDR] _CrackColor ("熱いひび", Color) = (2.4, 0.95, 0.14, 1)
        _EdgeColor ("黒い縁", Color) = (0.055, 0.024, 0.023, 1)
        _NoiseScale ("模様の細かさ", Float) = 0.75
        _FlowSpeed ("流れる速さ", Float) = 0.12
        _CrackWidth ("ひびの幅", Range(0.02, 0.3)) = 0.085
        _EdgeDepth ("交線の幅（線形深度）", Float) = 0.20
        _WaveHeight ("波の高さ（m）", Float) = 0.055
        _RimMask ("だまりの外周を暗くする", Range(0, 1)) = 0
        _Pulse ("満ち具合", Range(0, 1)) = 0
    }

    SubShader
    {
        // 不透明な地形の深度を参照するため、溶岩は地形の描画後に出す。
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-15" }
        ZWrite On
        Cull Back

        Pass
        {
            Name "ToonLava"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CrustColor, _MeltColor, _CrackColor, _EdgeColor;
                float _NoiseScale, _FlowSpeed, _CrackWidth, _EdgeDepth, _WaveHeight, _Pulse, _RimMask;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                float2 p = o.positionWS.xz;
                o.positionWS.y += _WaveHeight * (0.68 * sin(dot(p, float2(0.63, 0.28)) + _Time.y * 0.9)
                    + 0.32 * sin(dot(p, float2(-0.38, 0.84)) - _Time.y * 0.63));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.uv = uv;
                return o;
            }

            float2 HashCell(float2 p)
            {
                return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453);
            }

            // 近い二つの核までの距離差で、固まった殻の境目にひびを描く。
            float CrackDistance(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float a = 10.0;
                float b = 10.0;
                [unroll] for (int y = -1; y <= 1; y++)
                {
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 shift = float2(x, y);
                        float2 v = shift + 0.15 + 0.7 * HashCell(cell + shift) - f;
                        float d = dot(v, v);
                        b = min(b, max(a, d));
                        a = min(a, d);
                    }
                }
                return sqrt(b) - sqrt(a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 p = i.positionWS.xz * _NoiseScale;
                p += float2(t, -t * 0.4) + 0.11 * sin(p.yx * 2.2 + float2(t, -t));
                float crack = CrackDistance(p);
                float heat = 0.68 + saturate(_Pulse) * (0.30 + 0.15 * sin(_Time.y * 2.1));
                float hot = _CrackWidth * (0.8 + 0.4 * _Pulse);
                float aa = max(fwidth(crack), 0.001);
                half3 color = lerp(_MeltColor.rgb * heat, _CrustColor.rgb,
                    smoothstep(hot * 2.4 - aa, hot * 2.4 + aa, crack));
                color = lerp(_CrackColor.rgb * heat, color, smoothstep(hot - aa, hot + aa, crack));

                float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float sceneEye = unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(rawDepth) : LinearEyeDepth(rawDepth, _ZBufferParams);
                float gap = sceneEye + TransformWorldToView(i.positionWS).z;
                // 近い交線には黒い帯を置く。UV の帯はだまりの外周にも同じ色を保つ。
                float shore = 1.0 - smoothstep(_EdgeDepth * 0.55, _EdgeDepth, gap);
                float poolEdge = smoothstep(0.90, 1.0, i.uv.y);
                color = lerp(color, _EdgeColor.rgb, max(shore, poolEdge * _RimMask));
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }
    }
}

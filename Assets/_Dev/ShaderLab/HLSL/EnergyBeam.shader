// EnergyBeam.shader
// -----------------------------------------------------------------------------
// ボスのブレス（エネルギーの光線）を描く URP アンリット加算シェーダー。LineRenderer に貼る。
// LineRenderer の UV は「x = 光線に沿った位置（0=口 / 1=先端）、y = 幅方向（0..1）」（Texture Mode = Stretch）。
//
//  ・幅方向：中心の細い芯（白く飛ぶ）＋外側の広いにじみ（色付き）の 2 段のガウス
//  ・長さ方向：口から先端へ流れる光の脈（sin を時間でずらす）＋細かいゆらぎ（値ノイズ）＝エネルギーが噴き出している
//  ・両端：口元は少しすぼめ、先端は消えていく
//  ・_Alpha：C# が吐き始めでふくらませ、吐き終わりでしぼませる（MaterialPropertyBlock）
// -----------------------------------------------------------------------------
Shader "Unlit/EnergyBeam"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.6, 2.2, 3.2, 1)
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _FlowSpeed ("Flow Speed (脈の流れる速さ)", Float) = 14
        _CoreWidth ("Core Width (芯の細さ)", Range(0.01, 0.3)) = 0.06
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Alpha;
                float _FlowSpeed;
                float _CoreWidth;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                o.color = IN.color;
                return o;
            }

            float Hash(float n) { return frac(sin(n) * 43758.5453); }
            float Noise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(Hash(i), Hash(i + 1.0), f); }

            half4 frag (Varyings IN) : SV_Target
            {
                float along = IN.uv.x;
                float across = abs(IN.uv.y * 2.0 - 1.0);

                // 幅方向：芯（細いガウス）＋にじみ（太いガウス）。
                float core = exp(-(across * across) / (_CoreWidth * _CoreWidth));
                float glow = exp(-(across * across) / 0.18) * 0.55;

                // 長さ方向：口から先端へ流れる脈＋ゆらぎ。
                float pulse = 0.75 + 0.25 * sin((along * 18.0 - _Time.y * _FlowSpeed));
                float flicker = 0.85 + 0.3 * Noise1(along * 12.0 - _Time.y * 20.0);

                // 両端：口元は少しすぼめ、先端は消える。
                float ends = smoothstep(0.0, 0.04, along) * (1.0 - smoothstep(0.85, 1.0, along));

                float v = (core * 1.6 + glow) * pulse * flicker * ends;
                // 芯は白く飛ばす。
                float3 col = lerp(_Color.rgb, max(_Color.rgb, 4.0.xxx), saturate(core - 0.3));
                half4 c;
                c.rgb = col * v * IN.color.rgb;
                c.a = saturate(v) * _Alpha * _Color.a * IN.color.a;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

// SparkParticle.shader
// -----------------------------------------------------------------------------
// 剣先から散る火の粉（パーティクル）用の URP アンリット加算シェーダー。
// テクスチャを使わず、UV の中心からの距離で「芯が白く飛んだ丸い光の粒」を作る。
// 色と透明度はパーティクルの頂点色（ParticleSystem の Start Color / Color over Lifetime）で決まる。
// Stretched Billboard と組み合わせると、速く飛ぶ粒ほど細長い光の筋になる。
// -----------------------------------------------------------------------------
Shader "Unlit/SparkParticle"
{
    Properties
    {
        _Intensity ("Intensity (HDR 倍率。Bloom に拾わせる)", Range(1, 10)) = 4
        _Softness ("Softness (粒の縁のぼけ)", Range(0.5, 6)) = 2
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
                float _Intensity;
                float _Softness;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                o.color = IN.color;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // 中心 0・縁 1 の距離。縁へ向かって (1-r)^Softness で消える丸い粒。
                float r = saturate(length(IN.uv * 2.0 - 1.0));
                float glow = pow(1.0 - r, _Softness);
                // 芯（glow が大きい所）ほど白へ寄せる＝熱い火の粉らしく。
                float3 col = lerp(IN.color.rgb, 1.0.xxx, saturate(glow * 1.5 - 0.5));
                half4 c;
                c.rgb = col * glow * _Intensity;
                c.a = glow * IN.color.a;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

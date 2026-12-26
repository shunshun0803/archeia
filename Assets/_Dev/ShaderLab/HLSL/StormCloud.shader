// StormCloud.shader
// -----------------------------------------------------------------------------
// 第 5 章の「嵐の目」の渦雲と煙用の粒子シェーダー（ParticleSystem の Billboard 用、通常のアルファ合成）。
// UV 中心からのやわらかい円に、流れるノイズで穴と濃淡を付けた暗い雲。_Flash（C# が稲光で 0..1 を書く）で雲の中が青白く光る。
// カメラに近い粒は消す（画面を覆わないように）。
// -----------------------------------------------------------------------------
Shader "Tinker/StormCloud"
{
    Properties
    {
        _Color ("Color", Color) = (0.05, 0.055, 0.09, 0.6)
        _Flash ("Flash (C# が上書き)", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (0.55, 0.65, 1.0, 1)
        _NoiseScale ("Noise Scale", Float) = 2.2
        _FadeNear ("Fade Near", Float) = 20
        _FadeFar ("Fade Far", Float) = 60
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "StormCloud"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float dist : TEXCOORD1; };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Flash;
                float4 _FlashColor;
                float _NoiseScale;
                float _FadeNear;
                float _FadeFar;
            CBUFFER_END

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { float a = 0.5, s = 0.0; for (int k = 0; k < 4; k++) { s += a * vnoise(p); p *= 2.03; a *= 0.5; } return s; }

            Varyings vert(Attributes IN)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.color = IN.color;
                o.uv = IN.uv;
                o.dist = distance(_WorldSpaceCameraPos, wp);
                return o;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 c = IN.uv - 0.5;
                float d = length(c) * 2.0;
                float soft = saturate(1.0 - d);
                soft *= soft;
                // 粒ごとに違う雲の模様（頂点カラーの R を種に使う）＋ゆっくり流れる。
                float2 q = IN.uv * _NoiseScale + IN.color.r * 17.0 + _Time.y * 0.03;
                float n = fbm(q);
                float body = saturate((n - 0.28) * 2.2) * soft;
                float fade = smoothstep(_FadeNear, _FadeFar, IN.dist);
                float a = body * _Color.a * IN.color.a * fade;
                // 稲光：雲の濃い所から青白く透ける。
                float3 rgb = _Color.rgb + _FlashColor.rgb * _Flash * (0.4 + n);
                return half4(rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}

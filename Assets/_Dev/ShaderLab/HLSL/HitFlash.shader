// HitFlash.shader
// -----------------------------------------------------------------------------
// 攻撃が当たった瞬間の「閃光」を描く URP アンリット加算シェーダー（カメラ正対の Quad に貼る）。
// テクスチャを使わず、UV から形を数式で作る（形の調整が数値だけで済み、解像度にも依存しない）。
// HitFlashEmitter.cs が 1 回のヒットで 3 枚（斬撃の筋・十字の光芒・広がる輪）を重ねて出す。
//
//  _Shape = 0 : 斬撃の筋（横長の細い光。中央が一番太く明るく、両端へ細くなる＝刃が走った跡）
//  _Shape = 1 : 光芒（中心の丸いにじみ＋4 本のトゲ。アニメの「ピカッ」）
//  _Shape = 2 : 輪（衝撃波のリング。C# が大きさを広げながら薄くする）
//
// 共通：p = UV を -1..1 にした座標（中心 0）。_Alpha は C# が寿命に合わせて 1→0 に下げる。
// Blend SrcAlpha One の加算・ZWrite Off・ZTest Always（キャラや敵の体にめり込んでも隠れないように最前面に描く）。
// -----------------------------------------------------------------------------
Shader "Unlit/HitFlash"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (3, 2.2, 1.2, 1)
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _Shape ("Shape 0=筋 1=光芒 2=輪 (C# が上書き)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }

        Blend SrcAlpha One
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Alpha;
                float _Shape;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            // 斬撃の筋：縦方向はガウスで細く、横方向は (1-x^2) で両端をすぼめる。芯は白く飛ばす。
            float Streak(float2 p)
            {
                float taper = saturate(1.0 - p.x * p.x);
                float width = 0.04 + 0.2 * taper;               // 中央ほど太い
                float body = exp(-(p.y * p.y) / (width * width)) * taper;
                return body * 2.2;
            }

            // 光芒：中心のにじみ＋4 本のトゲ（cos(2θ) を強く累乗すると十字に尖る）。
            float Flare(float2 p)
            {
                float r = length(p);
                float glow = exp(-r * 5.0);
                float a = atan2(p.y, p.x);
                float spikes = pow(abs(cos(a * 2.0)), 24.0) * saturate(1.0 - r);
                return glow * 1.5 + spikes;
            }

            // 輪：半径 0.8 の細いリング。
            float Ring(float2 p)
            {
                float r = length(p);
                float d = (r - 0.8) / 0.07;
                return exp(-d * d);
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float v = _Shape < 0.5 ? Streak(p) : (_Shape < 1.5 ? Flare(p) : Ring(p));
                // 明るい所ほど白に寄せる（加算の芯が色付きのままだと安っぽいので、芯は白く飛ばす）。
                float3 col = lerp(_Color.rgb, max(_Color.rgb, 4.0.xxx), saturate(v - 0.8));
                half4 c;
                c.rgb = col * v;
                c.a = saturate(v) * _Alpha * _Color.a;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

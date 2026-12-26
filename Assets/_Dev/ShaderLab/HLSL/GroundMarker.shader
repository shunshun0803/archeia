// GroundMarker.shader
// -----------------------------------------------------------------------------
// 範囲攻撃の「着弾予告」を地面に描く URP アンリット加算シェーダー（Quad に貼る）。
// ボスのエネルギー弾の着弾点に出し、弾が近づくほど中が塗りつぶされていく＝「いつ・どこに落ちるか」を見せる。
//
//  ・UV の中心からの距離 r（0=中心 / 1=円の縁）で描く。
//  ・外周リング：縁 (r≒1) だけ明るい細い輪。範囲そのものを示す。
//  ・内側の塗り：r < _Progress の部分を薄く塗る。_Progress は C# が「飛んだ時間 / 着弾までの時間」を流す。
//    塗りが縁に届いた瞬間＝着弾、なので回避のタイミングが読める（ソウルライク/MMO の AoE 予告の定番）。
//  ・塗りの先端（r≒_Progress）を少し明るくして、広がっていく動きを目立たせる。
//  ・Offset -1,-1 で地面との Z ファイティングを防ぐ。ZWrite Off・加算で重なっても破綻しない。
// -----------------------------------------------------------------------------
Shader "Unlit/GroundMarker"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (1.4, 0.45, 0.2, 1)
        _Progress ("Progress (C# が上書き)", Range(0, 1)) = 0
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _RingWidth ("Ring Width (外周の太さ)", Range(0.01, 0.3)) = 0.06
        _FillAlpha ("Fill Alpha (塗りの濃さ)", Range(0, 1)) = 0.1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Offset -1, -1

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
                float _Progress;
                float _Alpha;
                float _RingWidth;
                float _FillAlpha;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // 中心からの距離（0..1）。Quad の UV は 0..1 なので中心 0.5・半径 0.5 → 2 倍して 0..1 に。
                float r = length(IN.uv - 0.5) * 2.0;
                if (r > 1.0) discard;

                // 外周リング：1-_RingWidth..1 の帯。smoothstep で内側をぼかす。
                float ring = smoothstep(1.0 - _RingWidth, 1.0 - _RingWidth * 0.3, r);

                // 塗り：中心から _Progress まで。先端 0.05 の帯を明るく。
                float fill = step(r, _Progress) * _FillAlpha;
                float front = smoothstep(_Progress - 0.06, _Progress, r) * step(r, _Progress);

                float intensity = ring + fill + front * 0.6;
                half4 c;
                c.rgb = _Color.rgb * intensity;
                c.a = saturate(intensity) * _Alpha * _Color.a;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

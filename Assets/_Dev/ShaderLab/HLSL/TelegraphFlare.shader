// TelegraphFlare.shader
// -----------------------------------------------------------------------------
// ボスの「もうすぐ当たる」の閃き・溜めの光の玉を描く、カメラへ向く板（ビルボード）の URP アンリットシェーダー（Quad に貼る）。
// 2026-12-06 試遊：今の予告（小さな赤い光）は、剣がいつも赤く光るヴァルガ・床が赤い古竜戦で埋もれていた。
//
//  ・白金の芯＋十字の光の筋＋暗い輪。暗い輪をアルファ合成で入れて、赤い画面・明るい空の上でも形が抜けるように。
//  ・_Orb：光の玉の大きさ（0..1、溜めの進みで膨らむ）。_Rays：十字の筋の強さ（当たる直前に伸びる）。
//  ・ZTest Always：ボスの体や武器の陰に入っても見える（予告は見えないと意味が無い）。
//  ・頂点で板をカメラへ向ける（物体の原点を中心に、UV で上下左右へ _Size/2 広げる）。C# は Quad を置いて大きさを渡すだけ。
// -----------------------------------------------------------------------------
Shader "Tinker/TelegraphFlare"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (3.0, 2.4, 1.5, 1)
        _Size ("Size (m)", Float) = 2
        _Orb ("Orb (光の玉の大きさ 0..1)", Range(0, 1)) = 0.3
        _Rays ("Rays (十字の筋 0..1)", Range(0, 1)) = 1
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _Spin ("Spin (rad)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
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
                float _Size;
                float _Orb;
                float _Rays;
                float _Alpha;
                float _Spin;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 centerVS = TransformWorldToView(centerWS);
                float2 offset = (IN.uv - 0.5) * _Size;
                o.positionHCS = TransformWViewToHClip(centerVS + float3(offset, 0));
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * 2.0;
                float s = sin(_Spin), c = cos(_Spin);
                p = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                float r = length(p);

                float orbR = lerp(0.06, 0.34, _Orb);
                float core = 1.0 - smoothstep(orbR * 0.7, orbR, r);
                // 暗い輪：玉のすぐ外側。
                float ring = (1.0 - smoothstep(0.04, 0.08, abs(r - (orbR + 0.09)))); // 太めの暗い輪（明るい空・赤い床で形を抜く）
                // 十字の筋：軸に近いほど明るく、先へ行くほど細く。斜めは短い。
                float ax = abs(p.x), ay = abs(p.y);
                float rayH = (1.0 - smoothstep(0.0, 0.07 * (1.0 - ax), ay)) * (1.0 - ax);
                float rayV = (1.0 - smoothstep(0.0, 0.07 * (1.0 - ay), ax)) * (1.0 - ay);
                float2 q = float2(p.x + p.y, p.x - p.y) * 0.7071;
                float qx = abs(q.x), qy = abs(q.y);
                float rayD = max((1.0 - smoothstep(0.0, 0.04, qy)) * saturate(1.0 - qx * 2.0), (1.0 - smoothstep(0.0, 0.04, qx)) * saturate(1.0 - qy * 2.0));
                float rays = saturate(max(rayH, rayV) + rayD * 0.6) * _Rays;
                float halo = (1.0 - smoothstep(orbR, orbR * 2.4, r)) * 0.35;

                float light = saturate(core + rays + halo);
                float3 col = lerp(float3(0.05, 0.02, 0.02), _Color.rgb, light);
                col = lerp(col, float3(1, 1, 1) * 4.0, core * 0.6); // 芯は白に寄せる
                float alpha = max(light, ring * 0.85 * saturate(_Orb * 3.0 + _Rays));
                col = lerp(col, float3(0.05, 0.02, 0.02), ring * (1.0 - light));
                return half4(col, saturate(alpha) * _Alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

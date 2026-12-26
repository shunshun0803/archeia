// AncientGlow.shader
// -----------------------------------------------------------------------------
// 遺跡に埋め込まれた「古代文明の技術」の光（BotW のシーカー文明・ガーディアンの青い光の路線）を描く URP アンリット加算シェーダー。
// 西洋風の石の遺跡 × SF のボス（機械のドラゴン）をつなぐ役：「この遺跡は古代の機械文明の施設で、ドラゴンはその番人」と見せる。
//
//  _Mode = 0 : 帯（石柱や門に埋め込んだ光の溝。Cube に貼る）。単色で光り、縦に光の粒が流れる。
//  _Mode = 1 : 回路の円盤（広場の床に置く Quad。UV の中心からの距離と角度で描く）
//              ・同心円のリング 3 本 ＋ 放射状の溝 12 本 ＋ リング上の節点
//              ・中心から外へ光の波が広がる（sin(距離 − 時間)）＝「装置が動いている」
//  _Pulse   : 全体の明るさ（C# が戦闘中に上げる＝ボスが目覚めると遺跡も起動する）
//
// Blend SrcAlpha One の加算・ZWrite Off。床の円盤は Offset で地面との Z ファイティングを防ぐ。
// -----------------------------------------------------------------------------
Shader "Tinker/AncientGlow"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.3, 1.6, 2.4, 1)
        _Mode ("Mode 0=帯 1=回路の円盤", Float) = 0
        _Pulse ("Pulse (C# が上書き：全体の明るさ)", Range(0, 3)) = 1
        _WaveSpeed ("Wave Speed (光の波の速さ)", Float) = 0.6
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
                float _Mode;
                float _Pulse;
                float _WaveSpeed;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            // 細い線：値 x が 0 に近いほど 1（幅 w、縁はなめらか）。
            float Line(float x, float w) { return 1.0 - smoothstep(w * 0.5, w, abs(x)); }

            float Strip(float2 uv)
            {
                // 帯：常に光り、縦に光の粒（明るい帯）が上へ流れる。
                float flow = 0.5 + 0.5 * sin((uv.y * 6.0 - _Time.y * _WaveSpeed * 4.0) * 3.14159);
                return 0.6 + 0.6 * pow(flow, 6.0);
            }

            float Circuit(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) return 0.0;
                float a = atan2(p.y, p.x);

                // 同心円 3 本（半径 0.35 / 0.62 / 0.95）。
                float rings = Line(r - 0.35, 0.012) + Line(r - 0.62, 0.012) + Line(r - 0.95, 0.018);
                // 放射状の溝 12 本（内側の輪から外側の輪の間だけ）。
                float spokeAngle = frac(a / (6.28318 / 12.0) + 0.5) - 0.5;          // -0.5..0.5
                float spokes = Line(spokeAngle * r * 0.52, 0.006) * step(0.35, r) * step(r, 0.95);
                // 節点（リングと溝の交点に小さな円）。
                float nodes = Line(length(float2(spokeAngle * r * 0.52, r - 0.62)), 0.03);

                // 中心から外へ広がる光の波（波の所だけ明るく）。
                float wave = pow(0.5 + 0.5 * sin((r * 4.0 - _Time.y * _WaveSpeed) * 6.28318), 8.0);
                return (rings + spokes + nodes * 1.5) * (0.35 + 1.2 * wave);
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float v = _Mode < 0.5 ? Strip(IN.uv) : Circuit(IN.uv);
                v *= _Pulse;
                half4 c;
                c.rgb = _Color.rgb * v;
                c.a = saturate(v) * _Color.a;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

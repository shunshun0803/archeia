// WingMembrane.shader
// -----------------------------------------------------------------------------
// 熾火の翼盾の「光の膜」（Docs/Notes/WingShield.md）。翼の板と板の間に張る扇形のメッシュ（WingShieldView が毎フレーム作る）に使う。
//
// 【UV の決まり】u＝扇の左端 0 〜 右端 1、v＝根元 0 〜 外の縁 1（C# のメッシュがそう入れる）。
// 【見え方】
//  ・加算（Blend One One）で琥珀に光る半透明。深度は書かない＝体や板の後ろを透かして見える。
//  ・外の縁ほど明るく（縁の線）、根元は消す＝腕甲から光が「張られている」ように見える。
//  ・左右の端（外側の板の上）もぼかす＝板と膜の継ぎ目が線にならない。
//  ・_Ripple（0〜1）：受け止めの瞬間に外へ走る波（ギュッ）。C# が受け止めから時間で 0 へ戻す。
//  ・_Intensity：構え 1／受け止め 2.5／パリィ 4（C# の WingShieldSettings）。0 なら C# が描画ごと止める。
// 【負荷】頂点 34 個・テクスチャ無し・計算は数行。主人公 1 人だけなので 300 体の乱戦でも気にならない。
// -----------------------------------------------------------------------------
Shader "Tinker/WingMembrane"
{
    Properties
    {
        [HDR] _Color ("Color (HDR、琥珀)", Color) = (1.6, 0.75, 0.25, 1)
        _Intensity ("Intensity (明るさの倍率)", Range(0, 6)) = 1
        _Fill ("Fill (膜の中の濃さ)", Range(0, 1)) = 0.22
        _EdgeStrength ("Edge Strength (外の縁の明るさ)", Range(0, 4)) = 1.4
        _Ripple ("Ripple (受け止めの波 0〜1)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend One One
        ZWrite Off
        Cull Off // 扇の裏からも見える（腕を振ってカメラに裏を向けても消えない）

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Fill;
                float _EdgeStrength;
                float _Ripple;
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
                float u = IN.uv.x;
                float v = IN.uv.y;
                // 根元は消し（腕甲に埋まる所）、外の縁は細い線で明るく。
                float root = smoothstep(0.08, 0.35, v);
                float edge = pow(saturate(v), 10.0) * _EdgeStrength;
                // 左右の端（外側の板の上）をぼかす。
                float side = smoothstep(0.0, 0.08, u) * smoothstep(1.0, 0.92, u);
                // 羽根の筋：扇を 3 つに分ける内側の板の位置あたりに薄い筋（白い羽根の模様のなごり。単調な面にしない）。
                float vein = 0.5 + 0.5 * cos(u * 6.2831853 * 3.0);
                float fill = _Fill * (0.75 + 0.25 * vein);
                // 受け止めの波：根元から外へ走る帯。_Ripple が 1→0 へ戻るにつれ帯が外へ進んで消える。
                float front = 1.0 - _Ripple;              // 帯の位置（0＝根元 → 1＝外）
                float band = exp(-pow((v - front) * 9.0, 2.0)) * _Ripple * 1.5;
                float a = (fill + edge + band) * root * side;
                return half4(_Color.rgb * a * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}

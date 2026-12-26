// FogWall.shader
// -----------------------------------------------------------------------------
// ボス部屋の入口の「霧の門」（フロムゲーの霧の壁）を描く URP アンリット半透明シェーダー（Quad に貼る）。
//
// 見た目の狙い：
//  ・白く明るい霧がゆっくり渦を巻いて流れる → UV を時間でずらした fBm ノイズ 2 枚を掛け合わせる
//    （片方は上へ、片方は横へ流す。2 枚の流れがずれることで「うねり」に見える）。
//  ・縁はふわっと消える → UV の四辺からの距離で smoothstep フェード（板の四角い輪郭を見せない）。
//  ・中心ほど濃い → 縦方向は下が少し濃く（霧が溜まっている感じ）。
//  ・_Intensity で全体の濃さ。C# が「閉じた（戦闘中）」で濃く・明るく、「晴れる（撃破）」で 0 へフェードさせる。
//  ・ZWrite Off・両面描画（外からも中からも見える）。フォグの影響は受けない（遠くからでも門が光って見える）。
// -----------------------------------------------------------------------------
Shader "Unlit/FogWall"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (1.4, 1.4, 1.5, 1)
        _Intensity ("Intensity (C# が上書き 0..1)", Range(0, 1)) = 0.6
        _NoiseScale ("Noise Scale (渦の細かさ)", Float) = 3
        _FlowSpeed ("Flow Speed (流れる速さ)", Float) = 0.15
        _EdgeFade ("Edge Fade (縁のぼかし幅)", Range(0.01, 0.5)) = 0.1
        [Toggle] _CircleMask ("Circle Mask (丸い門用：円の外を消す)", Float) = 0
        _Scanlines ("Scanlines (エネルギー障壁風の走査線 0=霧のみ)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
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
                float _Intensity;
                float _NoiseScale;
                float _FlowSpeed;
                float _EdgeFade;
                float _CircleMask;
                float _Scanlines;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            // 値ノイズ（格子点の乱数を滑らかに補間）→ fBm（大きさの違うノイズを 4 枚重ねる）。
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * ValueNoise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 p = IN.uv * _NoiseScale;
                // 上へ流れる層と、横へ流れる層を掛け合わせてうねりを作る。
                float n1 = Fbm(p + float2(0.0, -t));
                float n2 = Fbm(p * 1.7 + float2(t * 0.7, 0.0) + n1);
                // 0.35 を底上げして「向こうが透けにくい白い壁」に（フロムの霧は奥がほとんど見えない）。
                float fog = saturate(0.35 + n1 * 0.5 + n2 * 0.5 - 0.2);

                // 縁でふわっと消す。四角い門は四辺から、丸い門（_CircleMask）は円の縁から。
                float2 e = min(IN.uv, 1.0 - IN.uv);
                float edgeRect = smoothstep(0.0, _EdgeFade, e.x) * smoothstep(0.0, _EdgeFade, e.y);
                float r = length(IN.uv * 2.0 - 1.0);
                float edgeCircle = 1.0 - smoothstep(1.0 - _EdgeFade * 2.0, 1.0, r);
                float edge = lerp(edgeRect, edgeCircle, _CircleMask);
                // 下ほど少し濃い（霧が溜まる）。
                float bottom = lerp(1.15, 0.8, IN.uv.y);

                // 走査線（エネルギー障壁風）：細い横線が上へ流れ、ところどころ明るい帯が走る。
                float lines = pow(0.5 + 0.5 * sin((IN.uv.y * 60.0 - _Time.y * 3.0) * 3.14159), 6.0);
                float sweep = pow(0.5 + 0.5 * sin((IN.uv.y * 2.0 - _Time.y * 0.6) * 6.28318), 12.0);
                float energy = (lines * 0.6 + sweep) * _Scanlines;

                float a = saturate((fog + energy) * edge * bottom) * _Intensity;
                return half4(_Color.rgb * (0.7 + 0.5 * fog + energy * 1.5), a * _Color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

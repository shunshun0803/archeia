// ImpactDistort.shader
// -----------------------------------------------------------------------------
// 「空気のゆがみ」を出す屈折シェーダー（AAA 演出 第 2 弾 2026-11-15）。WeaponTrailHeat と同じく
// _CameraOpaqueTexture（不透明物だけの画面）を、ノイズや放射状にずらして読み直し、通常のアルファ合成で描く。
// 1 本のシェーダーで 3 つの形を _Mode で切り替える（マテリアルは 1 枚、_Mode は ImpactLayersEmitter / BossBreath が書く）。
//
//  _Mode 0  衝撃の輪   カメラ正対の Quad。_Progress(0→1) で輪が広がり、輪の縁で画面を「外向きに」ずらす
//                       ＝一撃の瞬間に空気が弾ける屈折（強さ _Strength、消え方は (1-p)^2）。
//  _Mode 1  ビームの陽炎 BossBreath の太い筒。法線と視線が揃う中心ほど強く縁は 0。長さ方向(uv.y)の端はフェード、
//                       ノイズを光線に沿って流してゆらゆらさせる＝ブレスの熱気。
//  _Mode 2  立ちのぼる陽炎 縦長の Quad（灯火台の上など）。下→上へ流れるノイズで揺らし、左右と上端でフェード。
//
// 【前提】URP アセットの Opaque Texture が ON。半透明（光の帯・煙）は含まれないので光が二重に歪むことはない。
// 【安全】_Strength は画面 UV の最大でも数 % 。プレイヤーの顔まわりが崩れない範囲。
// -----------------------------------------------------------------------------
Shader "Tinker/ImpactDistort"
{
    Properties
    {
        _Mode ("Mode 0=輪 1=ビーム 2=立ちのぼる", Float) = 0
        _Strength ("Distortion Strength (画面 UV のずらし量)", Range(0, 0.08)) = 0.02
        _Progress ("Progress (輪の広がり 0→1)", Range(0, 1)) = 0
        _Alpha ("Alpha (全体の強さ)", Range(0, 1)) = 1
        _NoiseScale ("Noise Scale", Range(0.5, 30)) = 6
        _FlowSpeed ("Flow Speed", Range(0, 12)) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-5" "IgnoreProjector"="True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Distort"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Mode, _Strength, _Progress, _Alpha, _NoiseScale, _FlowSpeed;
            CBUFFER_END

            float DHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float DNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(DHash(i), DHash(i + float2(1, 0)), f.x),
                            lerp(DHash(i + float2(0, 1)), DHash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(posWS);
                o.uv = IN.uv;
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(posWS);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 screenUV = IN.positionHCS.xy / _ScreenParams.xy;
                float aspect = _ScreenParams.y / _ScreenParams.x;
                float2 offset = 0;
                float mask = 0;

                if (_Mode < 0.5)
                {
                    // ---- 衝撃の輪：quad の中心から外向きにずらす ----
                    float2 c = IN.uv - 0.5;
                    float r = length(c) * 2.0;                       // 0..1（quad の縁が 1）
                    float p = saturate(_Progress);
                    float ease = 1.0 - (1.0 - p) * (1.0 - p);        // easeOut：弾けて減速
                    float ringR = lerp(0.12, 0.82, ease);
                    float width = lerp(0.10, 0.22, p);               // 広がるほど輪が太くやわらかい
                    float ring = 1.0 - saturate(abs(r - ringR) / width);
                    ring = ring * ring * (3.0 - 2.0 * ring);
                    float fade = (1.0 - p) * (1.0 - p);
                    mask = ring * fade * smoothstep(1.0, 0.85, r);
                    float2 dir = c / max(length(c), 1e-4);
                    offset = dir * _Strength * mask * float2(aspect, 1.0) * 2.0;
                }
                else if (_Mode < 1.5)
                {
                    // ---- ビームの陽炎：筒の中心ほど強く、縁は 0。長さ方向の端もフェード ----
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    float facing = saturate(abs(dot(n, v)));
                    float along = IN.uv.y;                            // 0=口 / 1=先端
                    float ends = smoothstep(0.0, 0.08, along) * smoothstep(1.0, 0.85, along);
                    mask = pow(facing, 1.3) * ends;
                    float t = _Time.y * _FlowSpeed;
                    float2 q = float2(IN.uv.x * 6.0, along * _NoiseScale * 6.0 - t);
                    float2 d = float2(DNoise(q) - 0.5, DNoise(q + float2(17.3, 9.1)) - 0.5);
                    offset = d * _Strength * mask * float2(aspect, 1.0) * 2.0;
                }
                else
                {
                    // ---- 立ちのぼる陽炎：下→上へ流れるノイズ。左右・上端・根元でフェード ----
                    float side = 1.0 - abs(IN.uv.x * 2.0 - 1.0);
                    float rise = smoothstep(0.0, 0.2, IN.uv.y) * smoothstep(1.0, 0.55, IN.uv.y);
                    mask = pow(saturate(side), 1.5) * rise;
                    float t = _Time.y * _FlowSpeed;
                    float2 q = float2(IN.uv.x * _NoiseScale, IN.uv.y * _NoiseScale * 1.6 - t);
                    float2 d = float2(DNoise(q) - 0.5, DNoise(q + float2(31.7, 3.3)) - 0.5);
                    offset = d * _Strength * mask * float2(aspect, 1.0) * 2.0;
                }

                half3 col = SampleSceneColor(screenUV + offset);
                return half4(col, saturate(mask * _Alpha * 1.5));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

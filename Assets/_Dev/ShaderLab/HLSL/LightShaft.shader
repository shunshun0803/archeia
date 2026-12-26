// LightShaft.shader
// -----------------------------------------------------------------------------
// 光芒（ゴッドレイ）用の加算シェーダー。第 1 章の雰囲気づくり（AtmosphereBuilder が配置）。
//
// 【方式：ポストエフェクトではなく「光の筒メッシュ」】
// ボリュメトリックのレイマーチ（MarshFog のような重い方式）ではなく、
// 先細りの筒（AtmosphereBuilder が作る Cylinder メッシュ）に加算で光を乗せるだけ＝安くて頑丈。
// 筒の軸に沿って UV.y（0=根元〜1=先端）が走る。
//
// 見た目の要素（全部 1 パスの数式）:
//  1. 縁のふち消し   : 面の法線と視線の内積 N·V を累乗＝筒の真ん中が明るく、縁へ向けて消える。
//                      横から見ても筒の輪郭が見えず「光の柱」に見える／真上から見て筒が細くなる（エッジオン）時は
//                      自動で薄くなる。
//  2. 埃の流れ       : ワールド座標の 3D バリューノイズを時間で流す＝光の中のちりの濃淡。
//  3. 両端のフェード : UV.y で根元と先端を消す（_EndFade）。
//  4. 距離フェード   : カメラに近すぎる（ぶつかって画面を覆う）・遠すぎる（光の筒の切れ目が見える）を滑らかに消す。
//  5. 深度のソフト化 : _CameraDepthTexture と比べ、地面や壁と交わる所を _SoftDepth メートルで消す
//                      （でないと交差部に光る線が出る）。
//  6. 個体差         : オブジェクトの位置から位相と強さを決める＝同じマテリアルでも同期して脈打たない。
//
// 出力は One One の加算（ZWrite Off）。色は暗め（0.1〜0.4）で Bloom のしきい値(0.95)を超えにくくし、
// 「光ってにじむ」のでなく「空気が光っている」質感にする。
// -----------------------------------------------------------------------------
Shader "Tinker/LightShaft"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.55, 0.68, 1.0, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.3
        _NoiseScale ("Dust Noise Scale (1/m)", Float) = 0.35
        _ScrollSpeed ("Dust Scroll Speed (m/s)", Float) = 0.25
        _NoiseContrast ("Dust Contrast", Range(0, 1)) = 0.65
        _EdgePower ("Edge Power (N.V)", Range(0.5, 6)) = 2.0
        _SoftDepth ("Soft Depth (m)", Float) = 1.5
        _NearFade ("Near Fade (start,end m)", Vector) = (3, 9, 0, 0)
        _FarFade ("Far Fade (start,end m)", Vector) = (70, 115, 0, 0)
        _EndFade ("End Fade (bottom width, top start)", Vector) = (0.12, 0.55, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend One One
        ZWrite Off
        Cull Back   // 表面だけ。裏面も描くと筒の中心が二重に明るくなる

        Pass
        {
            Name "LightShaft"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _NoiseScale;
                float _ScrollSpeed;
                float _NoiseContrast;
                float _EdgePower;
                float _SoftDepth;
                float4 _NearFade;
                float4 _FarFade;
                float4 _EndFade;
            CBUFFER_END

            // --- 軽量な 3D バリューノイズ（テクスチャ不要）---
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }
            float VNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - IN.positionWS;
                float dist = length(toCam);
                float3 v = toCam / max(dist, 1e-4);
                float3 n = normalize(IN.normalWS);

                // 1) 縁のふち消し（エッジオンでも自然に薄くなる）
                float edge = pow(saturate(dot(n, v)), _EdgePower);

                // 4) 距離フェード
                float nearF = smoothstep(_NearFade.x, _NearFade.y, dist);
                float farF = 1.0 - smoothstep(_FarFade.x, _FarFade.y, dist);

                // 3) 両端のフェード
                float endF = smoothstep(0.0, max(_EndFade.x, 1e-3), IN.uv.y)
                           * (1.0 - smoothstep(_EndFade.y, 1.0, IN.uv.y));

                // 6) 個体差（オブジェクトの原点から位相と強さを作る）
                float3 org = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float seed = Hash13(org * 0.37);
                float variation = lerp(0.7, 1.15, seed);

                // 2) 埃の流れ：ワールド座標で上へ漂う 2 オクターブ
                float3 p = IN.positionWS * _NoiseScale + org * 0.11;
                p.y -= _Time.y * _ScrollSpeed;
                p.x += _Time.y * _ScrollSpeed * 0.3;
                float nz = VNoise(p) * 0.65 + VNoise(p * 2.3 + 7.1) * 0.35;
                float dust = lerp(1.0, saturate(nz * 1.7), _NoiseContrast);

                // 5) 深度のソフト化
                float2 suv = IN.positionCS.xy / _ScaledScreenParams.xy;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float soft = saturate((sceneEye - IN.positionCS.w) / max(_SoftDepth, 1e-3));

                float a = edge * nearF * farF * endF * dust * soft * variation * _Intensity;
                return half4(_Color.rgb * a, 1);
            }
            ENDHLSL
        }
    }
}

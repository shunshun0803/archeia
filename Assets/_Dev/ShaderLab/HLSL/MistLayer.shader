// MistLayer.shader
// -----------------------------------------------------------------------------
// 霧の層（地を這う低い霧／遠景の霞みの板）用のアルファブレンドシェーダー。第 1 章の奥行き感づくり。
//
// 【なぜ板か】ふつうの距離フォグ（SkyAtmosphere の ExponentialSquared）は「奥ほど一様に濃い」だけで、
// 谷の底に溜まる霧や、手前の丘と奥の山の間の“空気の層”は作れない。
// そこで安い板（Quad）を置き、ノイズで濃淡を付けて層を作る。第 3 章の MarshFog（レイマーチ）より遥かに軽い。
//
// 2 つのモード（_Billboard）:
//  0 = 地面の霧：水平に寝かせた板。円形に縁が消える。足元より少し上に置く。
//  1 = 遠景の霞み：縦の板。Y 軸だけカメラへ向く（円筒ビルボード）。上下を消し、
//      丘の稜線に「霧の帯」が掛かって見える。
//
// 色は C# の AtmosphereDriver が毎フレーム `_AtmoFogColor`（= RenderSettings.fogColor）を
// グローバルに流す。フォグの色が変われば（時間帯の切り替えなど）霧の層も追従＝空気遠近の色がずれない。
//
// 共通の消し方: 距離（近すぎ・遠すぎ）／深度ソフト（地形・建物との交線を出さない）／
// 真横から見た時（地面板が線に見える）の消去。
// -----------------------------------------------------------------------------
Shader "Tinker/MistLayer"
{
    Properties
    {
        _Tint ("Tint (x fog color)", Color) = (1, 1, 1, 1)
        _Brightness ("Brightness (x fog color)", Range(0, 4)) = 1.6
        _Density ("Density (max alpha)", Range(0, 1)) = 0.35
        [Toggle] _Billboard ("Cylindrical Billboard (haze card)", Float) = 0
        _NoiseScale ("Noise Scale (1/m)", Float) = 0.08
        _Drift ("Drift (xz m/s)", Vector) = (0.4, 0.15, 0, 0)
        _NoiseContrast ("Noise Contrast", Range(0, 1)) = 0.8
        _SoftDepth ("Soft Depth (m)", Float) = 1.2
        _NearFade ("Near Fade (start,end m)", Vector) = (4, 16, 0, 0)
        _FarFade ("Far Fade (start,end m)", Vector) = (120, 220, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "MistLayer"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // AtmosphereDriver が毎フレーム書くグローバル（マテリアル cbuffer の外）
            float4 _AtmoFogColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Brightness;
                float _Density;
                float _Billboard;
                float _NoiseScale;
                float4 _Drift;
                float _NoiseContrast;
                float _SoftDepth;
                float4 _NearFade;
                float4 _FarFade;
            CBUFFER_END

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float VNoise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), f.x),
                            lerp(Hash12(i + float2(0, 1)), Hash12(i + float2(1, 1)), f.x), f.y);
            }
            float Fbm(float2 p)
            {
                return VNoise2(p) * 0.55 + VNoise2(p * 2.07 + 3.7) * 0.3 + VNoise2(p * 4.3 + 9.1) * 0.15;
            }

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 positionWS;
                if (_Billboard > 0.5)
                {
                    // 円筒ビルボード：板の中心から、カメラへ向く水平方向の「右」を求めて頂点を広げる。
                    // 板のスケール（x=幅, y=高さ）は ObjectToWorld の列の長さから取る。
                    float3 center = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float3 toCam = _WorldSpaceCameraPos - center;
                    toCam.y = 0;
                    toCam = normalize(toCam + float3(1e-4, 0, 1e-4));
                    float3 right = normalize(cross(float3(0, 1, 0), toCam));
                    float sx = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                    float sy = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                    positionWS = center + right * (IN.positionOS.x * sx) + float3(0, 1, 0) * (IN.positionOS.y * sy);
                }
                else
                {
                    positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                }
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - IN.positionWS;
                float dist = length(toCam);
                float3 v = toCam / max(dist, 1e-4);
                float3 org = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float seed = Hash12(org.xz * 0.173);

                float shape;
                float2 np;
                float viewF = 1.0;
                float nz;
                if (_Billboard > 0.5)
                {
                    // 遠景の霞み：左右は端で消え、下は少し立ち上がり、上へ向けて薄くなる帯。
                    float h = smoothstep(0.0, 0.3, IN.uv.x) * smoothstep(1.0, 0.7, IN.uv.x);
                    float vv = smoothstep(0.0, 0.3, IN.uv.y) * (1.0 - smoothstep(0.4, 1.0, IN.uv.y));
                    shape = h * vv;
                    np = IN.uv * float2(3.0, 1.0) * (_NoiseScale * 12.0) + seed * 50.0 + _Drift.xy * _Time.y * 0.15;
                    nz = Fbm(np);
                }
                else
                {
                    // 地面の霧：縁をノイズでゆがめた不規則な塊にする（きれいな円盤に見えないように）。
                    // 真横（グレージング角）では線になるので消す。
                    np = IN.positionWS.xz * _NoiseScale + seed * 50.0 + _Drift.xy * _Time.y;
                    nz = Fbm(np);
                    float r = length(IN.uv - 0.5) * 2.0 + (nz - 0.5) * 0.6;
                    shape = 1.0 - smoothstep(0.1, 0.95, r);
                    viewF = smoothstep(0.02, 0.14, abs(v.y));
                }

                float mist = lerp(1.0, saturate((nz - 0.2) * 1.9), _NoiseContrast);

                float nearF = smoothstep(_NearFade.x, _NearFade.y, dist);
                float farF = 1.0 - smoothstep(_FarFade.x, _FarFade.y, dist);

                float2 suv = IN.positionCS.xy / _ScaledScreenParams.xy;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float soft = saturate((sceneEye - IN.positionCS.w) / max(_SoftDepth, 1e-3));

                float a = _Density * shape * mist * nearF * farF * soft * viewF;
                float3 col = _AtmoFogColor.rgb * _Tint.rgb * _Brightness;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}

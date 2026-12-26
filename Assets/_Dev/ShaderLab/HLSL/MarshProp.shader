// MarshProp.shader
// -----------------------------------------------------------------------------
// 第 3 章「霧の湿地」の小物（枯れ木・葦・睡蓮・根・骨・板の道・水車）に使うトゥーンの不透明シェーダー。
// 小物のメッシュはコード（MarshMeshFactory）で作り、色は「頂点カラー」に焼き込む＝テクスチャを使わず 1 枚のマテリアルで全部描ける。
//
// 【色】  頂点カラーの RGB × _Color。根元は暗く・先は明るい、などの塗り分けはメッシュを作る時に決める。
// 【陰影】地面（ToonTerrain）と同じ 2 階調（FieldToonRamp）。影の面は環境光（SampleSH）× _ShadowBoost ＋ 床（夜で真っ黒にならないように）。
//         縁がうっすら光る（_RimColor）＝霧の中でも形の輪郭が読める。
// 【揺れ】頂点カラーの A を「どれだけ揺れるか」に使う（0＝根元・幹は動かない、1＝葦の穂先は大きく揺れる）。
//         ワールド座標で位相をずらした 2 つのサイン波＝隣の葦と揃わずに揺れる。影・深度のパスでも同じだけ動かす（影がずれないように）。
// 【両面】葦の葉は薄い板なので Cull Off（_Cull）。裏から見た面は法線を反転して照らす（VFACE）。
// 【深度】全画面の霧（MarshFog）は深度テクスチャから距離を測るので、DepthOnly / DepthNormals パスを必ず持つ。
// -----------------------------------------------------------------------------
Shader "Tinker/MarshProp"
{
    Properties
    {
        _Color ("Tint (頂点カラーに掛ける色)", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission (発光。灯の結晶など)", Color) = (0, 0, 0, 0)
        _RimColor ("Rim (縁の光)", Color) = (0.20, 0.24, 0.24, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.5

        [Header(Toon Lighting)]
        _RampThreshold ("Ramp Threshold", Range(0, 1)) = 0.3
        _RampSoftness ("Ramp Softness", Range(0.001, 0.5)) = 0.08
        _ShadowBoost ("Shadow Boost (影の面の明るさの倍率)", Range(0, 4)) = 1.6
        _ShadowFloor ("Shadow Floor (影の面の最低の明るさ)", Color) = (0.035, 0.04, 0.045, 1)

        [Header(Wind)]
        _WindStrength ("Wind Strength (A=1 の頂点が揺れる幅 m)", Range(0, 1)) = 0.18
        _WindSpeed ("Wind Speed", Range(0, 5)) = 1.3
        _WindDir ("Wind Direction (xz)", Vector) = (1, 0, 0.4, 0)

        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color, _EmissionColor, _RimColor, _ShadowFloor;
            float _RimPower, _RampThreshold, _RampSoftness, _ShadowBoost;
            float _WindStrength, _WindSpeed;
            float4 _WindDir;
        CBUFFER_END

        // 揺れ：A（揺れの重み）を 2 乗して先ほど大きく曲がる見た目に。位相はワールド座標で変える（隣と揃わない）。
        float3 MarshWind(float3 positionWS, float weight)
        {
            if (weight <= 0.0 || _WindStrength <= 0.0) return positionWS;
            float2 dir = normalize(_WindDir.xz + 1e-4);
            float t = _Time.y * _WindSpeed;
            float phase = dot(positionWS.xz, float2(0.37, 0.23));
            // 大きなうねり（突風）＋小刻みな揺れ。うねりは片側へ寄せる（風下へしなる）。
            float gust = sin(t + phase) * 0.5 + 0.6;
            float flutter = sin(t * 3.7 + phase * 2.3) * 0.25;
            float w = weight * weight * _WindStrength;
            positionWS.xz += dir * (gust + flutter) * w;
            positionWS.y -= abs(gust) * w * 0.25; // しなった分だけ少し低くなる
            return positionWS;
        }
        ENDHLSL

        // ---------------------------------------------------------------- 描画パス
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FieldCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 color       : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 ws = MarshWind(TransformObjectToWorld(IN.positionOS.xyz), IN.color.a);
                o.positionWS = ws;
                o.positionHCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.color = IN.color;
                o.fogFactor = ComputeFogFactor(o.positionHCS.z);
                return o;
            }

            half4 frag (Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 n = normalize(IN.normalWS) * (facing > 0 ? 1.0 : -1.0); // 裏から見た面は法線を反転
                float3 albedo = IN.color.rgb * _Color.rgb;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float lightAmount = saturate(dot(n, mainLight.direction)) * mainLight.shadowAttenuation;
                float lit = FieldToonRamp(lightAmount, _RampThreshold, _RampSoftness);
                float3 ambient = max(SampleSH(n) * _ShadowBoost, _ShadowFloor.rgb);
                float3 light = ambient + mainLight.color * lit;

                // 灯籠・炉の点光源にも照らされる（霧の中で灯の周りだけ物が浮かぶ）。2 階調にはせず柔らかく足す。
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light l = GetAdditionalLight(i, IN.positionWS);
                    light += l.color * l.distanceAttenuation * saturate(dot(n, l.direction) * 0.6 + 0.4);
                }
                #endif

                float3 color = albedo * light;
                // 縁の光：視線と法線がずれる所ほど明るい（霧の中でも輪郭が読める）。
                float3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower);
                color += _RimColor.rgb * rim;
                color += _EmissionColor.rgb;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 影
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 ws = MarshWind(TransformObjectToWorld(IN.positionOS.xyz), IN.color.a);
                float3 nws = TransformObjectToWorldNormal(IN.normalOS);
                o.positionHCS = TransformWorldToHClip(ApplyShadowBias(ws, nws, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionHCS.z = min(o.positionHCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionHCS.z = max(o.positionHCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 frag (Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 深度（霧が距離を測る）
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; };
            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformWorldToHClip(MarshWind(TransformObjectToWorld(IN.positionOS.xyz), IN.color.a));
                return o;
            }
            half frag (Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 深度＋法線（SSAO が使う）
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformWorldToHClip(MarshWind(TransformObjectToWorld(IN.positionOS.xyz), IN.color.a));
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return o;
            }
            half4 frag (Varyings IN) : SV_Target { return half4(normalize(IN.normalWS), 0); }
            ENDHLSL
        }
    }
}

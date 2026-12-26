// ToonTerrain.shader
// -----------------------------------------------------------------------------
// Unity Terrain 用のトゥーン地面シェーダー（BotW / 原神風）。Terrain の Material に割り当てて使う。
//
// 【Terrain との連携】
//  Terrain は塗り分け（どの場所がどのレイヤーか）を _Control テクスチャ（RGBA = レイヤー0〜3 の重み）で渡してくる。
//  このシェーダーはレイヤーのテクスチャは使わず、各レイヤーに「色」を割り当てて重みで混ぜる。
//    R = レイヤー0（草地） / G = レイヤー1（土） / B = レイヤー2（岩）
//  テクスチャの細かい模様ではなく「色の面」で塗るのが、セル画調の地面の要点。
//
// 【絵画っぽさ】
//  草地の色は、ワールド座標のノイズ（FieldGrassPatch）で明るい草色と濃い草色をまだらに混ぜる。
//  同じ関数を草シェーダーも使うので、草の根元の色が地面とぴったり一致する。
//
// 【トゥーン陰影】
//  光の当たり具合（N・L × 影）を FieldToonRamp で段差にして、明るい面／影の面の 2 階調で塗る。
//  影の面の色は環境光（SkyAtmosphere が空の色から設定する Trilight）なので、影がほんのり空色になる。
//
// 【注意】Terrain の Draw Instanced は OFF で使う（ON だと頂点データの形が変わり、このシェーダーでは描けない）。
//         Basemap Distance は大きくする（遠景で Unity 標準のベースマップ描画に切り替わらないように）。
// -----------------------------------------------------------------------------
Shader "Tinker/ToonTerrain"
{
    Properties
    {
        [Header(Layer Colors)]
        _GrassColor ("Grass (レイヤー0)", Color) = (0.42, 0.66, 0.26, 1)
        _GrassColorDark ("Grass Patch (草のまだら・濃)", Color) = (0.30, 0.52, 0.20, 1)
        _DirtColor ("Dirt (レイヤー1)", Color) = (0.66, 0.56, 0.40, 1)
        _RockColor ("Rock (レイヤー2)", Color) = (0.58, 0.58, 0.55, 1)
        _SandColor ("Sand (レイヤー3。第 2 章の砂浜。第 1 章は使わない)", Color) = (0.42, 0.66, 0.26, 1)
        _PatchScale ("Grass Patch Scale (まだらの細かさ)", Range(0.005, 0.3)) = 0.05

        [Header(Toon Lighting)]
        _RampThreshold ("Ramp Threshold (影の境目)", Range(0, 1)) = 0.35
        _RampSoftness ("Ramp Softness (境目のぼかし)", Range(0.001, 0.5)) = 0.06
        _LightStrength ("Light Strength (日向の明るさ)", Range(0, 2)) = 1.0

        // Terrain が自動で設定する塗り分けテクスチャ（Inspector には出さない）。
        [HideInInspector] _Control ("Control (RGBA)", 2D) = "red" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-100" "TerrainCompatible"="True" }

        // ---------------------------------------------------------------- 描画パス
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // メインライトの影（カスケード / スクリーンスペース）と、影のにじみ（ソフトシャドウ）の切り替え。
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FieldCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0; // Terrain 全体で 0..1
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            TEXTURE2D(_Control);
            SAMPLER(sampler_Control);

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassColor, _GrassColorDark, _DirtColor, _RockColor, _SandColor;
                float _PatchScale;
                float _RampThreshold, _RampSoftness, _LightStrength;
                float4 _Control_TexelSize;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.uv = IN.uv;
                o.fogFactor = ComputeFogFactor(o.positionHCS.z);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // --- 塗り分けの重み ---
                // _Control はテクセルの中心で重みを持つので、UV を半テクセルずらして読む（Unity 標準 Terrain と同じ補正）。
                // これをしないと塗り分けの境目が半マスずれる。
                float2 splatUV = (IN.uv * (_Control_TexelSize.zw - 1.0) + 0.5) * _Control_TexelSize.xy;
                float4 w = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                // 重みの合計で割って正規化（塗りの途中で合計が 1 からずれていても色が暗くならないように）。
                float total = max(w.r + w.g + w.b + w.a, 1e-4);
                w /= total;

                // --- レイヤーの色 ---
                // 草地はノイズのまだらで明暗 2 色を混ぜる（草シェーダーと共通の関数＝根元の色が一致する）。
                float patch = FieldGrassPatch(IN.positionWS.xz, _PatchScale);
                float3 grass = lerp(_GrassColor.rgb, _GrassColorDark.rgb, patch);
                // レイヤー3（A）＝砂（第 2 章の砂浜・浅瀬）。第 1 章は塗っていない（重み 0）ので見た目は変わらない。
                // 砂にも草と同じノイズで濡れた砂のまだらを薄く入れる（一色の板に見えないように）。
                float3 sand = _SandColor.rgb * lerp(1.0, 0.86, patch);
                float3 albedo = grass * w.r + sand * w.a + _DirtColor.rgb * w.g + _RockColor.rgb * w.b;

                // --- トゥーン陰影 ---
                float3 n = normalize(IN.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                // 光の当たり具合 = 面の向き(N・L) × 影（キャラなどの落ち影も含む）。
                float lightAmount = saturate(dot(n, mainLight.direction)) * mainLight.shadowAttenuation;
                float lit = FieldToonRamp(lightAmount, _RampThreshold, _RampSoftness);

                // 影の面 = 環境光だけ（空色の Trilight）。日向 = 環境光 + 太陽光。
                float3 ambient = SampleSH(n);
                float3 color = albedo * (ambient + mainLight.color * lit * _LightStrength);

                // 遠くほど地平線の色へ（SkyAtmosphere が設定したフォグ）。
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 影を落とすパス
        // Terrain の丘が自分自身やキャラへ影を落とすのに必要。URP がライト視点でこのパスを描いてシャドウマップを作る。
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // URP がシャドウマップ描画時に設定する「ライトの向き」。影のアクネ（縞模様）を防ぐバイアス計算に使う。
            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                // 法線方向とライト方向に少しずらして描く（自分の影で自分が縞模様になるのを防ぐ）。
                o.positionHCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                // ライトのニアクリップより手前に出た頂点を押し戻す（影が欠けないように）。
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

        // ---------------------------------------------------------------- 深度だけを書くパス
        // URP が深度テクスチャ（ソフトパーティクル・一部のポスト処理が使う）を作るときに描く。
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return o;
            }

            half frag (Varyings IN) : SV_Target { return IN.positionHCS.z; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 深度＋法線のパス
        // SSAO などが「法線テクスチャ」を必要とするときに描かれる。無いとその効果で地面が抜ける。
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

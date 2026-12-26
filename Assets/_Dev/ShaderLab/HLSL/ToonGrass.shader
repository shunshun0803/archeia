// ToonGrass.shader
// -----------------------------------------------------------------------------
// GrassField.cs が GPU インスタンシングで大量に描く「草 1 本」のシェーダー。
//
// 【インスタンシングの仕組み】
//  草のメッシュ（細い 1 枚の葉）は 1 つだけ。C# が草ごとの位置・向き・高さを StructuredBuffer(_Blades) に入れ、
//  Graphics.RenderMeshPrimitives で「同じメッシュを N 回」描かせる。頂点シェーダーは SV_InstanceID（何本目か）で
//  バッファから自分のデータを読み、葉を置き直す。GameObject を何万個も作らずに済み、描画も 1 チャンク 1 回で済む。
//
// 【見た目の工夫（BotW 風）】
//  ・根元の色 = その場所の地面の色（FieldGrassPatch を地面と共有）→ 草が地面から生えているようになじむ。
//  ・先端ほど明るい黄緑 → 風で波打つと、明るい先端の帯が草原を渡っていくように見える。
//  ・陰影は葉の向きではなく「上向きの法線」で計算 → 草原全体が地面と同じように日向/日陰に塗り分けられる
//    （葉 1 枚ずつの向きで塗ると細かくチラついて汚く見えるため。スタイライズド草の定番テクニック）。
//  ・風：ワールド座標のノイズを流して「突風の帯」が草原を移動する＋ 1 本ずつの小さな揺れ。
//  ・プレイヤーの周りの草は外側へ押しのけて寝かせる（_GrassInteractor）。
//  ・遠くの草は細く短くして消す（描画距離の境目で草がブツッと切れて見えないように）。
// -----------------------------------------------------------------------------
Shader "Tinker/ToonGrass"
{
    Properties
    {
        [Header(Color)]
        _GrassColor ("Root Color (地面の草色・GrassField が地面から同期)", Color) = (0.40, 0.60, 0.25, 1)
        _GrassColorDark ("Root Color Patch (地面のまだら色・同期)", Color) = (0.26, 0.45, 0.19, 1)
        _PatchScale ("Patch Scale (同期)", Float) = 0.035
        _TipColor ("Tip Color (先端の色)", Color) = (0.72, 0.84, 0.38, 1)
        _TipPower ("Tip Gradient Power (先端色の寄り方)", Range(0.5, 4)) = 1.6
        _ColorVariation ("Color Variation (1 本ずつの色ばらつき)", Range(0, 0.3)) = 0.08
        _RootDarken ("Root Darken (根元の暗さ)", Range(0, 1)) = 0.75

        [Header(Toon Lighting)]
        _RampThreshold ("Ramp Threshold", Range(0, 1)) = 0.35
        _RampSoftness ("Ramp Softness", Range(0.001, 0.5)) = 0.06
        _LightStrength ("Light Strength", Range(0, 2)) = 0.85

        [Header(Wind)]
        _WindDirection ("Wind Direction (xz)", Vector) = (1, 0, 0.4, 0)
        _WindStrength ("Wind Strength (倒れ具合)", Range(0, 2)) = 0.6
        _WindFrequency ("Gust Scale (突風の帯の細かさ)", Range(0.005, 0.5)) = 0.06
        _WindSpeed ("Gust Speed (帯が流れる速さ)", Range(0, 10)) = 2.5
        _Flutter ("Flutter (1 本ずつの小刻みな揺れ)", Range(0, 0.5)) = 0.12

        [Header(Interaction and Fade)]
        _InteractStrength ("Push Strength (押しのけ量)", Range(0, 2)) = 0.8
        _FadeStart ("Fade Start (m)", Float) = 50
        _FadeEnd ("Fade End (m)", Float) = 68
        _NearCameraRadius ("Near Camera Radius (カメラ周りで低くする範囲 m)", Float) = 2.5
        _NearCameraMargin ("Near Camera Margin (カメラの下に空ける高さ m)", Float) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off // 葉は薄い 1 枚なので裏からも見える

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5 // StructuredBuffer を頂点シェーダーで読むため
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FieldCommon.hlsl"

            // C# の GrassField.BladeData と同じ並び・サイズ(32 byte)にすること。
            struct BladeData
            {
                float3 position;  // 根元のワールド座標
                float  rotation;  // Y 軸まわりの向き(ラジアン)
                float  height;    // 葉の高さ(m)
                float  width;     // 葉の根元の幅(m)
                float  random;    // 0..1 の乱数（色ばらつき・揺れの位相）
                float  pad;       // 16 byte 境界にそろえるための詰め物
            };
            StructuredBuffer<BladeData> _Blades;

            // プレイヤー位置(xyz)と押しのけ半径(w)。GrassField が毎フレーム Shader.SetGlobalVector で設定する。
            float4 _GrassInteractor;

            struct Attributes
            {
                float4 positionOS : POSITION; // 葉のメッシュ：x = 幅方向(-0.5..0.5)、y = 高さ方向(0..1)
                float2 uv         : TEXCOORD0; // y = 根元 0 → 先端 1
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float  height01    : TEXCOORD1; // 根元 0 → 先端 1
                float3 rootColor   : TEXCOORD2; // その場所の地面の色（頂点で 1 回だけ計算）
                float  random      : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _GrassColor, _GrassColorDark, _TipColor;
                float _PatchScale, _TipPower, _ColorVariation, _RootDarken;
                float _RampThreshold, _RampSoftness, _LightStrength;
                float4 _WindDirection;
                float _WindStrength, _WindFrequency, _WindSpeed, _Flutter;
                float _InteractStrength, _FadeStart, _FadeEnd;
                float _NearCameraRadius, _NearCameraMargin;
            CBUFFER_END

            Varyings vert (Attributes IN, uint instanceID : SV_InstanceID)
            {
                BladeData b = _Blades[instanceID];
                float t = IN.uv.y; // 根元 0 → 先端 1

                // --- 遠くの草は細く短く（描画距離の手前で自然に消す）---
                float dist = distance(b.position, _WorldSpaceCameraPos);
                float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, dist);

                // --- カメラのすぐ周りの草は、カメラの高さより低く抑える ---
                // カメラを下げて見上げた時（地面すれすれ）に、目の前の葉が画面を覆うのを防ぐ。
                // 「カメラの高さ − 余白」を上限にするので、カメラが高い普段の視点では何も変わらない。
                // 水平距離で近いほど強く効かせ（smoothstep）、範囲の外側へは元の高さへなめらかに戻す。
                float horiz = distance(b.position.xz, _WorldSpaceCameraPos.xz);
                float nearCam = 1.0 - smoothstep(_NearCameraRadius * 0.4, _NearCameraRadius, horiz);
                float capHeight = max(0.0, _WorldSpaceCameraPos.y - b.position.y - _NearCameraMargin);
                float bladeHeight = lerp(b.height, min(b.height, capHeight), nearCam);

                // --- 葉をローカルで組み立て、Y 軸まわりに回す ---
                float x = IN.positionOS.x * b.width * fade;
                float y = IN.positionOS.y * bladeHeight * fade;
                float s, c;
                sincos(b.rotation, s, c);
                float3 offset = float3(x * c, y, x * s);

                // --- 風 ---
                // 突風の帯：ワールド座標のノイズを風向きに流す。同じ場所の草は同じタイミングで倒れる＝波が渡る。
                float2 windDir = normalize(_WindDirection.xz + 1e-5);
                float2 gustUV = b.position.xz * _WindFrequency - windDir * (_Time.y * _WindSpeed * _WindFrequency);
                float gust = FieldValueNoise(gustUV);
                // 小刻みな揺れ：草ごとに位相(random)をずらした sin。全部が同時に揺れると機械的に見えるため。
                float flutter = sin(_Time.y * 3.0 + b.random * 6.2831) * _Flutter;
                // 先端ほど大きく曲がる（t^2）＝根元は地面に固定されたまま、しなるように倒れる。
                float bend = (gust * _WindStrength + flutter) * t * t * bladeHeight;
                float3 windOffset = float3(windDir.x, 0, windDir.y) * bend;

                // --- プレイヤーの押しのけ ---
                float3 away = b.position - _GrassInteractor.xyz;
                away.y = 0;
                float awayLen = length(away);
                float push = saturate(1.0 - awayLen / max(_GrassInteractor.w, 1e-3)); // 近いほど 1
                float3 pushOffset = (away / max(awayLen, 1e-3)) * push * _InteractStrength * t * t * bladeHeight;

                float3 bendOffset = windOffset + pushOffset;
                // 横に倒れたぶん先端を下げる（葉の長さがだいたい保たれ、伸びて見えない）。
                offset.y -= length(bendOffset) * 0.5 * t;
                offset += bendOffset;

                Varyings o;
                o.positionWS = b.position + offset;
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.height01 = t;
                // 根元の色 = 地面と同じ計算（まだらの位置も一致する）。葉 1 本は同じ根元色なので頂点で計算して渡す。
                o.rootColor = lerp(_GrassColor.rgb, _GrassColorDark.rgb, FieldGrassPatch(b.position.xz, _PatchScale));
                o.random = b.random;
                o.fogFactor = ComputeFogFactor(o.positionHCS.z);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // --- 色：根元(地面色) → 先端(明るい黄緑) ---
                float tip = pow(saturate(IN.height01), _TipPower);
                float3 albedo = lerp(IN.rootColor, _TipColor.rgb, tip);
                // 1 本ずつの明るさのばらつき（均一すぎる草原はプラスチックっぽく見える）。
                albedo *= 1.0 + (IN.random - 0.5) * 2.0 * _ColorVariation;
                // 根元は葉が重なって暗い（簡易的なアンビエントオクルージョン）。
                albedo *= lerp(_RootDarken, 1.0, saturate(IN.height01 * 1.5));

                // --- トゥーン陰影（上向きの法線で地面と同じように塗る）---
                float3 up = float3(0, 1, 0);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float lightAmount = saturate(dot(up, mainLight.direction)) * mainLight.shadowAttenuation;
                float lit = FieldToonRamp(lightAmount, _RampThreshold, _RampSoftness);
                float3 color = albedo * (SampleSH(up) + mainLight.color * lit * _LightStrength);

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

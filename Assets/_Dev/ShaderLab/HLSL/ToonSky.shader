// ToonSky.shader
// -----------------------------------------------------------------------------
// BotW / 原神風の空（スカイボックス）。Lighting 設定の Skybox Material に割り当てて使う。
//
// 構成:
//  1. グラデーション：地平線(Horizon) → 天頂(Zenith)。地平線より下は Ground 色。
//     地平線付近の色を広めに取ると、空気が厚く見える（遠景がかすむ BotW らしさの元）。
//  2. 太陽：メインライトの方向に円盤＋やわらかいにじみ(Glow)。地平線の色も太陽側だけ暖かくする。
//  3. 雲：視線を「空の高さにある平面」に投影した座標で fBm ノイズを流し、段差をつけて
//     “塗りの雲”にする（ふわふわのリアルな雲ではなく、セル画風の塊）。
//
// 太陽の向きは URP がメインライト（Directional Light）の向きを _MainLightPosition に入れてくれるので、
// ライトを回すと空の太陽も一緒に動く。
// フォグの色・環境光は SkyAtmosphere.cs がこのマテリアルの色から自動で合わせる。
// -----------------------------------------------------------------------------
Shader "Tinker/ToonSky"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithColor ("Zenith (天頂)", Color) = (0.26, 0.50, 0.86, 1)
        _HorizonColor ("Horizon (地平線)", Color) = (0.74, 0.86, 0.95, 1)
        _GroundColor ("Ground (地平線より下)", Color) = (0.60, 0.66, 0.66, 1)
        _HorizonHeight ("Horizon Height (地平線の帯の太さ)", Range(0.01, 1)) = 0.35
        _GradientPower ("Gradient Power (グラデの曲がり)", Range(0.2, 4)) = 1.2

        [Header(Sun)]
        [HDR] _SunColor ("Sun Color", Color) = (1.6, 1.45, 1.2, 1)
        // 円盤の大きさは「1 - cos(半径の角度)」で指定する。0.0015 ≒ 半径 3°（実物の太陽は 0.25° だが絵として少し大きめ）。
        // 0.025 だと半径 13° もの巨大な円盤になる（黄昏で太陽が画面に入ったときに発覚）。
        _SunSize ("Sun Size (円盤の大きさ = 1-cos 半径)", Range(0.0001, 0.02)) = 0.0015
        _SunGlow ("Sun Glow (にじみの強さ)", Range(0, 2)) = 0.6
        _SunGlowPower ("Sun Glow Tightness (にじみの狭さ)", Range(1, 64)) = 10
        _HorizonWarmth ("Horizon Warmth (太陽側の地平線の暖かさ)", Range(0, 1)) = 0.35

        [Header(Clouds)]
        _CloudColor ("Cloud Lit Color", Color) = (1, 1, 1, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.72, 0.80, 0.92, 1)
        _CloudCoverage ("Coverage (量)", Range(0, 1)) = 0.45
        _CloudSoftness ("Edge Softness (縁のぼかし)", Range(0.001, 0.3)) = 0.04
        _CloudScale ("Scale (模様の大きさ)", Range(0.05, 3)) = 0.6
        _CloudSpeed ("Speed (流れる速さ)", Range(0, 0.2)) = 0.01
        _CloudOpacity ("Opacity (濃さ)", Range(0, 1)) = 0.9
    }
    SubShader
    {
        // スカイボックスは背景として最後に描く（Queue=Background, 深度は書かない）。
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FieldCommon.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 viewDir     : TEXCOORD0; // カメラから見た方向（スカイボックスの頂点位置＝方向）
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor, _HorizonColor, _GroundColor;
                float _HorizonHeight, _GradientPower;
                float4 _SunColor;
                float _SunSize, _SunGlow, _SunGlowPower, _HorizonWarmth;
                float4 _CloudColor, _CloudShadowColor;
                float _CloudCoverage, _CloudSoftness, _CloudScale, _CloudSpeed, _CloudOpacity;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                // スカイボックスのメッシュはカメラ中心の大きな球/立方体。頂点位置そのものが「見ている方向」になる。
                o.viewDir = IN.positionOS.xyz;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDir);
                float3 sunDir = normalize(_MainLightPosition.xyz); // ライトへ向かう方向（＝太陽のある方向）

                // --- 1. グラデーション ---
                // dir.y: 真上 1 / 地平線 0 / 真下 -1。地平線から HorizonHeight までを 0→1 に伸ばして天頂色へ寄せる。
                float up = saturate(dir.y / _HorizonHeight);
                up = pow(up, _GradientPower);

                // 太陽側の地平線だけ少し暖色に（夕方でなくても太陽の方向が明るいと空気感が出る）。
                float sunSide = saturate(dot(normalize(float3(dir.x, 0, dir.z)), normalize(float3(sunDir.x, 0, sunDir.z))));
                float3 horizon = lerp(_HorizonColor.rgb, _HorizonColor.rgb * float3(1.08, 1.0, 0.9), sunSide * _HorizonWarmth);

                float3 sky = lerp(horizon, _ZenithColor.rgb, up);
                // 地平線より下は地面色へ。境目は少しだけぼかす（遠景の地形と空が溶け合うように）。
                float below = smoothstep(0.0, -0.08, dir.y);
                sky = lerp(sky, _GroundColor.rgb, below);

                // --- 3. 雲（空が上向きの部分だけ）---
                // 視線を高さ 1 の平面に投影（dir.xz / dir.y）。地平線付近は遠くなって模様が潰れるので +0.15 で緩める。
                float2 cloudUV = dir.xz / (dir.y + 0.15) * _CloudScale;
                cloudUV += _Time.y * _CloudSpeed * float2(1.0, 0.35); // 風下へ流す
                float n = FieldFbm(cloudUV, 4);
                // 量(Coverage)が多いほどしきい値を下げる → 雲の面積が増える。smoothstep で縁を少しだけぼかした“塗り”にする。
                float cloud = smoothstep(1.0 - _CloudCoverage, 1.0 - _CloudCoverage + _CloudSoftness, n);
                // 雲の陰影：少しずらした位置のノイズとの差で、下側（影側）を暗い色にする＝2 階調のセル雲。
                float nShadow = FieldFbm(cloudUV + float2(0.03, -0.05), 4);
                float shade = smoothstep(0.0, 0.06, n - nShadow);
                float3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, shade);
                // 地平線近くの雲は空気に溶かす（遠い雲ほど地平線の色へ）。
                float cloudFade = saturate(dir.y * 4.0);
                sky = lerp(sky, lerp(horizon, cloudCol, cloudFade), cloud * _CloudOpacity * saturate(dir.y * 8.0));

                // --- 2. 太陽 ---
                float sunDot = dot(dir, sunDir);
                // 円盤：角度で見た半径 SunSize の内側を塗る（縁は 1px ぶんほどぼかしてジャギーを防ぐ）。
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.85, sunDot);
                // にじみ：太陽に近いほど強い光（累乗で範囲を狭める）。雲に隠れた部分もうっすら光る。
                float glow = pow(saturate(sunDot), _SunGlowPower) * _SunGlow;
                sky += _SunColor.rgb * (disc * (1.0 - cloud * _CloudOpacity) + glow);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

// =====================================================================================================================
// Tinker/ToonWater — トゥーン調の水面（第 2 章「水没した港」）。
//
// 【見た目の作り方】
//  ・水の深さ＝「水面の奥に見える物（深度テクスチャ）までの距離 − 水面までの距離」。浅い所は青緑、深い所は濃い藍へ
//    2 段階（トゥーン）で塗り分ける。地形の形がそのまま色に出る＝浅瀬・深みが見て分かる（泳げない深みの目印にもなる）。
//  ・岸の泡＝深さが _FoamDistance より浅い所に、流れるノイズで切った白い縁。物（柱・岩・キャラ）の周りにも自然に出る。
//  ・屈折＝不透明物を描いた後の画面（_CameraOpaqueTexture）を、波のノイズで少しずらして読む＝水の中の物が揺れて見える。
//  ・波＝頂点を 2 方向のサイン波で上下（小さな揺れ。当たり判定は動かない）。
//  ・光＝月・太陽の映り込みをきつい境目のハイライト（トゥーン）で。斜めから見るほど空の色（フレネル）。
//  ・霧＝フィールドと同じ URP の霧を掛ける（遠くの海が空に溶ける）。
// 【前提】URP の設定で Depth Texture と Opaque Texture が ON（PC_RPAsset は両方 ON）。
// =====================================================================================================================
Shader "Tinker/ToonWater"
{
    Properties
    {
        _ShallowColor ("Shallow (浅瀬の色)", Color) = (0.20, 0.62, 0.66, 0.55)
        _DeepColor ("Deep (深みの色)", Color) = (0.04, 0.14, 0.30, 0.92)
        _DepthMid ("Depth Mid (浅瀬→深みの境目 m)", Range(0.1, 6)) = 1.4
        _DepthSoftness ("Depth Softness (境目のぼかし m)", Range(0.01, 3)) = 0.35
        _DepthMax ("Depth Max (これより深いと深みの色 m)", Range(1, 20)) = 6
        _HorizonColor ("Horizon (斜めから見た時の空の色)", Color) = (0.30, 0.38, 0.60, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 4
        _FoamColor ("Foam (泡の色)", Color) = (0.85, 0.95, 1.0, 1)
        _FoamDistance ("Foam Distance (泡が出る浅さ m)", Range(0, 2)) = 0.22
        _FoamNoiseScale ("Foam Noise Scale", Range(0.05, 4)) = 0.9
        _FoamSpeed ("Foam Speed", Range(0, 2)) = 0.25
        _RefractionStrength ("Refraction (屈折のずれ)", Range(0, 0.1)) = 0.02
        _WaveHeight ("Wave Height (波の高さ m)", Range(0, 0.6)) = 0.08
        _WaveLength ("Wave Length (波長 m)", Range(1, 60)) = 9
        _WaveSpeed ("Wave Speed", Range(0, 4)) = 0.8
        _SpecColor ("Highlight (光の映り込み)", Color) = (1, 0.95, 0.85, 1)
        _SpecSize ("Highlight Size (小さいほど鋭い)", Range(0.8, 1)) = 0.985
        _RippleScale ("Ripple Scale (さざ波の細かさ)", Range(0.05, 2)) = 0.35
        // 穴（水平面の長方形 xMin, zMin, xMax, zMax）：この中は描かない。海の板に船渠・運河の範囲を開けて、区画ごとに
        // 別の水位の板を見せるため（TideConfig が MaterialPropertyBlock で入れる）。幅 0 なら穴なし。
        _HoleRect0 ("Hole Rect 0 (xMin zMin xMax zMax)", Vector) = (0, 0, 0, 0)
        _HoleRect1 ("Hole Rect 1 (xMin zMin xMax zMax)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ToonWater"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _HorizonColor, _FoamColor, _SpecColor;
                float _DepthMid, _DepthSoftness, _DepthMax, _FresnelPower;
                float _FoamDistance, _FoamNoiseScale, _FoamSpeed, _RefractionStrength;
                float _WaveHeight, _WaveLength, _WaveSpeed, _SpecSize, _RippleScale;
                float4 _HoleRect0, _HoleRect1;
            CBUFFER_END

            bool InHole(float2 xz, float4 r) { return r.z > r.x && xz.x > r.x && xz.x < r.z && xz.y > r.y && xz.y < r.w; }

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            // 値ノイズ（なめらかな格子の乱数）。泡とさざ波の模様に使う。
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            // 2 方向のサイン波の高さ（波長 _WaveLength、ゆっくり流れる）。
            float WaveOffset(float2 xz)
            {
                float k = 6.2831853 / _WaveLength;
                float t = _Time.y * _WaveSpeed;
                return (sin(dot(xz, float2(0.8, 0.6)) * k + t) + 0.6 * sin(dot(xz, float2(-0.4, 0.9)) * k * 1.7 + t * 1.3)) * 0.5 * _WaveHeight;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws.y += WaveOffset(ws.xz);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (InHole(i.positionWS.xz, _HoleRect0) || InHole(i.positionWS.xz, _HoleRect1)) discard;
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // さざ波：2 つの流れるノイズの差を「法線の傾き」代わりに使う（屈折のずれ・映り込みの揺れ）。
                float2 rippleUV = i.positionWS.xz * _RippleScale;
                float n1 = ValueNoise(rippleUV + _Time.y * float2(0.12, 0.05));
                float n2 = ValueNoise(rippleUV * 1.7 - _Time.y * float2(0.04, 0.11));
                float2 ripple = float2(n1 - 0.5, n2 - 0.5);

                // 水の深さ（視線方向）：奥の物までの距離 − 水面までの距離。
                float surfaceEye = i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float depth = max(0.0, sceneEye - surfaceEye);
                // 屈折：ずらした所の奥が水面より手前（水の上の物）ならずらさない（キャラの輪郭が水に滲まないように）。
                float2 refrUV = screenUV + ripple * _RefractionStrength * saturate(depth);
                float refrEye = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                if (refrEye < surfaceEye) refrUV = screenUV;
                half3 behind = SampleSceneColor(refrUV);

                // 色：浅瀬 → 深みを 2 段（境目 _DepthMid をぼかす）＋深い所ほど深みの色へ寄せる。
                float shallowToDeep = smoothstep(_DepthMid - _DepthSoftness, _DepthMid + _DepthSoftness, depth);
                shallowToDeep = max(shallowToDeep * 0.7, saturate(depth / _DepthMax));
                half4 water = lerp(_ShallowColor, _DeepColor, shallowToDeep);
                half3 col = lerp(behind, water.rgb, water.a);

                // 斜めから見るほど空の色（フレネル）。
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1.0 - saturate(viewDir.y), _FresnelPower);
                col = lerp(col, _HorizonColor.rgb, fresnel * 0.6);

                // 光の映り込み：主光源の反射方向との近さをきつい境目で（トゥーンのハイライト）。さざ波で揺らす。
                Light mainLight = GetMainLight();
                // さざ波の傾きを強くすると映り込みが海全体の細かい点々になったので弱め（0.12）、境目も少しぼかす。
                float3 n = normalize(float3(ripple.x * 0.12, 1.0, ripple.y * 0.12));
                float3 refl = reflect(-mainLight.direction, n);
                float spec = smoothstep(_SpecSize, _SpecSize + (1.0 - _SpecSize) * 0.35, saturate(dot(refl, viewDir)));
                col += _SpecColor.rgb * mainLight.color * spec * 0.8;

                // 岸の泡：浅い所に、流れるノイズで切った白い縁（2 段の太さ）。
                float foamNoise = ValueNoise(i.positionWS.xz * _FoamNoiseScale + _Time.y * _FoamSpeed);
                float foamEdge = 1.0 - saturate(depth / max(0.001, _FoamDistance));
                float foam = step(0.55, foamEdge + foamNoise * 0.5) * step(0.001, _FoamDistance);
                col = lerp(col, _FoamColor.rgb, foam * _FoamColor.a);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}

// WeaponTrailHeat.shader
// -----------------------------------------------------------------------------
// 剣閃の「熱の陽炎」レイヤー。WeaponTrail.cs の帯メッシュ（頂点色 alpha＝尾に向かって 0 へ落ちる）に貼り、
// 帯の裏にある画面を _CameraOpaqueTexture から読み直して、ノイズでゆらゆらずらして描く＝剣閃の周りの空気が揺れる。
//
// 【設計】
//  ・加算ではなく通常のアルファ合成（Blend SrcAlpha OneMinusSrcAlpha）。出力色＝ずらして読んだ画面、alpha＝揺らす強さのマスク。
//    マスクが 1 未満の所は「元の画面 と ずらした画面の混ぜ合わせ」になる＝縁が自然に溶ける。
//  ・Queue は光の剣閃（Transparent=3000）より少し前（2990）＝陽炎が先に描かれ、その上に光る帯が乗る。
//  ・_CameraOpaqueTexture は不透明物（地形・敵・プレイヤー）だけ。半透明の光は含まれないので、光が二重に歪むことはない。
//    URP アセットの Opaque Texture が ON である前提（このプロジェクトは ON）。OFF だと真っ黒が出るので Strength 0 で無効にできる。
//  ・ヒットストップ中は _Time（スケール時間）が止まる＝揺らぎも止まる。
//  ・ずらしは画面の縦幅基準（アスペクト補正）＆最大でも数 % なので、プレイヤーの顔まわりが崩れることはない。
// -----------------------------------------------------------------------------
Shader "Unlit/WeaponTrailHeat"
{
    Properties
    {
        _Strength ("Distortion Strength (画面 UV のずらし量)", Range(0, 0.06)) = 0.012
        _NoiseScale ("Noise Scale", Range(1, 30)) = 9
        _FlowSpeed ("Flow Speed", Range(0, 12)) = 4
        _Opacity ("Opacity (陽炎の濃さ)", Range(0, 1)) = 0.9
        _GlowCenter ("Center (帯の芯 0=根元/1=先端)", Range(0.05, 0.95)) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Heat"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                float _Strength, _NoiseScale, _FlowSpeed, _Opacity, _GlowCenter;
            CBUFFER_END

            float HHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float HNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(HHash(i), HHash(i + float2(1, 0)), f.x),
                            lerp(HHash(i + float2(0, 1)), HHash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.color = IN.color;
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float u = IN.uv.x;   // 0=尾 / 1=刃の直近
                float v = IN.uv.y;   // 0=根元側 / 1=先端側

                // 断面の芯ほど強く、縁で 0 へ（帯の輪郭がくっきり見えないように）。頭は立ち上がりをなめらかに。
                float edge = v < _GlowCenter ? (_GlowCenter - v) / _GlowCenter : (v - _GlowCenter) / (1.0 - _GlowCenter);
                float mask = pow(saturate(1.0 - edge), 1.4) * smoothstep(0.0, 0.12, u) * IN.color.a;

                // ずらし方向：2 つの流れるノイズ（-0.5..0.5）。尾→刃先へ流して、熱い空気が剣先に引かれて見えるようにする。
                float t = _Time.y * _FlowSpeed;
                float2 q = float2(u * _NoiseScale - t, v * _NoiseScale * 0.7);
                float2 d = float2(HNoise(q) - 0.5, HNoise(q + float2(17.3, 9.1)) - 0.5);

                // 画面の縦横比で補正（横長でも円形に揺れる）。
                float2 screenUV = IN.positionHCS.xy / _ScreenParams.xy;
                float2 offset = d * _Strength * mask * float2(_ScreenParams.y / _ScreenParams.x, 1.0) * 2.0;
                half3 col = SampleSceneColor(screenUV + offset);
                return half4(col, saturate(mask * _Opacity));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

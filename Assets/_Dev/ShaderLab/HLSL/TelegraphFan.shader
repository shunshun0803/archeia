// TelegraphFan.shader
// -----------------------------------------------------------------------------
// ボスの近接攻撃の「斬る範囲」の予告を地面に描く URP アンリットのアルファ合成シェーダー（Quad に貼る）。
// 2026-12-06 試遊「ヴァルガはいつ当たるか分からない」→ 構えた瞬間に扇を出し、当たるまでに中が満ちていく（満ちた時に当たる）。
//
//  ・UV の中心が扇の要（ボスの足元）。+V 方向＝ボスの正面。中心からの距離 r（0..1）と正面からの角度 a で描く。
//  ・縁は「暗い太い縁＋白金の細い線」の二重。加算だけだと赤い画面・明るい地面で消えるので、暗い色をアルファ合成で混ぜる
//    （archeia-craft：VFX は暗い色も混ぜて明るい背景でも見えるように）。
//  ・塗り：中心から _Progress まで薄く塗り、先端の帯を明るく＝外へ広がっていく動きでタイマーを見せる。
//  ・_Flash：当たった瞬間に扇全体を一度明るくして消す（「ここが斬られた」の確認）。
// -----------------------------------------------------------------------------
Shader "Tinker/TelegraphFan"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (2.2, 0.9, 0.35, 1)
        _Progress ("Progress (C# が上書き)", Range(0, 1)) = 0
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _Flash ("Flash (C# が上書き)", Range(0, 1)) = 0
        _HalfAngle ("Half Angle (rad)", Range(0.1, 3.2)) = 1.1
        _Rim ("Rim Width (縁の太さ・r 単位)", Range(0.005, 0.2)) = 0.045
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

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
                float _Progress;
                float _Alpha;
                float _Flash;
                float _HalfAngle;
                float _Rim;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * 2.0;           // -1..1、+y が正面
                float r = length(p);
                float a = abs(atan2(p.x, p.y));           // 正面からの角度（0..π）
                if (r > 1.0 || a > _HalfAngle) discard;

                // 縁までの距離（r の単位）：外周の弧と、左右の直線の辺（角度の差を弧の長さに直す）の近い方。
                float edge = min(1.0 - r, (_HalfAngle - a) * max(r, 0.05));
                float darkRim = 1.0 - smoothstep(_Rim * 0.9, _Rim * 1.6, edge);  // 太い暗い縁
                float lightRim = 1.0 - smoothstep(_Rim * 0.25, _Rim * 0.55, edge); // その内側の細い光の線

                float fill = step(r, _Progress);
                float front = smoothstep(_Progress - 0.08, _Progress, r) * fill;

                float3 bright = _Color.rgb;
                float3 dark = float3(0.06, 0.02, 0.02);
                // 中身：薄い暗色の下地（範囲の形）＋塗り＋先端。
                float3 col = lerp(dark, bright, saturate(fill * 0.35 + front + _Flash));
                // 下地と塗りは薄く（地面の草・敵が透けて見える程度）。広い扇で画面が橙一色にならないように（2026-12-06 撮影）。
                float alpha = 0.08 + fill * 0.12 + front * 0.45 + _Flash * 0.4;
                // 縁：暗い縁の上に光の線。
                col = lerp(col, dark, darkRim * (1.0 - lightRim));
                col = lerp(col, bright * 1.3, lightRim);
                alpha = max(alpha, darkRim * 0.8);
                alpha = max(alpha, lightRim);
                return half4(col, saturate(alpha) * _Alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

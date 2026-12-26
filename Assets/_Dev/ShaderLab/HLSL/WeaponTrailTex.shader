// WeaponTrailTex.shader
// -----------------------------------------------------------------------------
// 剣閃（WeaponTrail の掃引面メッシュ）を「アーティストが描いたテクスチャ」で塗る版（2026-11-15）。
// 旧 Unlit/WeaponTrail は式のノイズ＋頂点色の一様な発光で「手作り感・のっぺり・Bloom で白飛び」と言われた。
//
// 設計意図:
//  ・形と欠け＝ブラシ筆致テクスチャ（Hovl Paint1：太い頭→ほどけて細る尾、縁がかすれる）。
//    U 方向＝帯に沿った向き（頭が左＝厚く、尾へ向かって筋がほどける）、V＝刃の幅方向。
//  ・流れる筋＝縦筋テクスチャ（Hovl Motion9：下ほど濃く上へ細く消える縦の筋）を U/V を入れ替えて帯方向へ引き伸ばす。
//    筋ごとに幅方向へゆっくりずらすので「筆が流れる」。
//  ・色＝グラデーションマップ：深い青 → シアン → 明るい青白 → 白は“いちばん熱い芯”のほんの一部だけ。
//    全体が白〜シアンの加算で Bloom に飛ぶ問題への対策＝HDR は控えめ（最大でも約 2.8）で、暗い青の縁を残す。
//  ・ブレンドは既定が通常のアルファ合成（暗い縁が背景を暗くして形が読める）。外側の光の層はマテリアルで加算に切り替える。
//  ・頂点色は alpha（尾へ向かう溶けるフェード）だけ使う。色味はこのマテリアルのグラデで決める。
//  ・Cull Off / ZWrite Off（掃引面は表裏どちらもカメラを向く／半透明）。
// -----------------------------------------------------------------------------
Shader "Unlit/WeaponTrailTex"
{
    Properties
    {
        _BrushTex ("Brush (形・かすれ)", 2D) = "white" {}
        _StreakTex ("Streak (流れる筋)", 2D) = "white" {}
        [HDR] _ColDeep ("Deep (縁・尾)", Color) = (0.03, 0.12, 0.7, 1)
        [HDR] _ColMid ("Mid", Color) = (0.15, 0.7, 1.9, 1)
        [HDR] _ColHot ("Hot", Color) = (0.9, 1.7, 2.5, 1)
        [HDR] _ColWhite ("Core white (芯だけ)", Color) = (2.2, 2.5, 2.8, 1)
        _WhiteCore ("White Core (0=白なし)", Range(0, 1)) = 1
        _Opacity ("Opacity", Range(0, 2)) = 1
        _AlphaLo ("Alpha Lo (かすれ下限)", Range(0, 1)) = 0.12
        _AlphaHi ("Alpha Hi (かすれ上限)", Range(0, 1.5)) = 0.55
        _StreakAmount ("Streak Amount", Range(0, 1)) = 0.8
        _StreakLen ("Streak Length (大きいほど筋が短い)", Range(0.2, 2)) = 0.9
        _StreakCount ("Streak Count (幅方向の筋の数)", Range(0.2, 6)) = 1.6
        _StreakFlow ("Streak Flow (幅方向へずれる速さ)", Range(0, 2)) = 0.35
        _HeatBias ("Heat Bias (全体の熱さ)", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=通常 / 1=加算)", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            TEXTURE2D(_BrushTex);  SAMPLER(sampler_BrushTex);
            TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BrushTex_ST;
                float4 _ColDeep, _ColMid, _ColHot, _ColWhite;
                float _WhiteCore, _Opacity, _AlphaLo, _AlphaHi;
                float _StreakAmount, _StreakLen, _StreakCount, _StreakFlow, _HeatBias;
            CBUFFER_END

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
                float u = saturate(IN.uv.x);   // 0=尾 / 1=刃の直近（頭）
                float v = IN.uv.y;             // 0=刃の根元側 / 1=先端側

                // ブラシ：頭が左（太い）になるよう U を反転。V は少し中央へ寄せて縁のかすれを活かす。
                float2 buv = float2(1.0 - u, saturate(v));
                half4 b = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, buv);
                float brush = b.a * max(b.r, 0.0001) ;       // 白＋アルファの素材でも灰色＋不透明の素材でも使える
                brush = saturate(brush);

                // 縦筋テクスチャを横倒しにして帯方向へ：x(筋の並び)＝V、y(筋の長さ・下が濃い)＝頭からの距離。
                // 時間は Time.time（スケール時間）＝ヒットストップ中は筋の流れも止まる。
                float2 suv = float2(v * _StreakCount + _Time.y * _StreakFlow, (1.0 - u) * _StreakLen);
                float streak = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, suv).r;
                float k = lerp(1.0, 0.3 + 1.1 * streak, _StreakAmount);
                float intensity = brush * k;

                // 熱：頭ほど・筋が濃いほど熱い。尾は深い青へ落ちる。
                float heat = saturate(intensity * (_HeatBias + 0.75 * pow(u, 1.4)));
                float3 col = lerp(_ColDeep.rgb, _ColMid.rgb, smoothstep(0.08, 0.45, heat));
                col = lerp(col, _ColHot.rgb, smoothstep(0.45, 0.80, heat));
                col = lerp(col, _ColWhite.rgb, smoothstep(0.86, 1.0, heat) * _WhiteCore);   // 白は芯のごく一部だけ

                float a = smoothstep(_AlphaLo, _AlphaHi, intensity) * IN.color.a * _Opacity;
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}

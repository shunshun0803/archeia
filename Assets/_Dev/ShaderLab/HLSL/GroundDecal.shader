// GroundDecal.shader
// -----------------------------------------------------------------------------
// 地面の「ひび割れ＋焦げ跡」デカール（深度復元式のボックス投影＝スクリーンスペースデカール）。
//
// 【なぜ URP の DecalProjector を使わないか】
//  URP 17 には DecalProjector 用の組み込みシェーダーが無く（Shader Graph の "Decal" ターゲットが必要）、
//  HLSL で書く場合も DecalRendererFeature 専用のパス（DecalScreenSpaceProjector 等）を再現する必要がある。
//  そこで定番の自前方式にした：単位キューブ（GroundMarkEmitter が回転・拡縮して置く）をカメラ側から描き、
//  各ピクセルで _CameraDepthTexture から「そのピクセルの下にある地面のワールド座標」を復元 → キューブのローカル座標へ
//  戻して xz をテクスチャ UV に使う。ボックスの外は clip。
//  深度さえ書いていれば何の上でも映る（地形・石畳・独自トゥーンシェーダーの床。どれも DepthOnly パスを持つ）。
//
// 【テクスチャ】_CrackTex（Editor/GroundDecalTextureBuilder が手続き生成した PNG、sRGB OFF のデータ用）
//   R = ひび割れの線（シャープ）／ G = 焦げの濃さ（中心 1 → 縁 0 のノイズ付きの塊）／ B = ひびの光（ぼかした線）。
//
// 【合成】Blend One OneMinusSrcAlpha（プリマルチプライド）。rgb に「焦げの黒×alpha」と「発光（HDR）」の両方を入れられる。
//   発光は alpha に依らず足される＝焦げが薄くなっても光だけは残り、Fade で一緒に消す。
//
// 【ボスと主人公の違い】マテリアル 2 枚（色だけ違う）：主人公のスキル＝シアンに光るひび／ボス＝赤橙の熾火が焦げの縁とひびに残る。
// 【駆動】_Reveal（0→1：中心から外へひびが伸びる）・_Fade（1→0：消える）・_Heat（光の強さ。時間で冷める）は
// MaterialPropertyBlock で 1 個ずつ（マテリアルは増やさない）。
// -----------------------------------------------------------------------------
Shader "Tinker/GroundDecal"
{
    Properties
    {
        _CrackTex ("Crack / Scorch / Glow (RGB data)", 2D) = "black" {}
        _ScorchColor ("Scorch Color (焦げの色)", Color) = (0.03, 0.025, 0.02, 1)
        _ScorchOpacity ("Scorch Opacity", Range(0, 1)) = 0.85
        _CrackColor ("Crack Dark Color (ひびの暗い芯)", Color) = (0.01, 0.01, 0.012, 1)
        [HDR] _GlowColor ("Glow Color (HDR・ひびの光)", Color) = (0.3, 1.8, 2.8, 1)
        [HDR] _EdgeGlowColor ("Scorch Edge Glow (HDR・焦げの縁の熾火)", Color) = (0, 0, 0, 1)
        _Reveal ("Reveal 0..1 (中心から外へひびが伸びる)", Range(0, 1)) = 1
        _Fade ("Fade 1..0", Range(0, 1)) = 1
        _Heat ("Heat 0..1 (光の強さ。時間で冷める)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }

        Pass
        {
            Name "GroundDecal"
            Tags { "LightMode"="UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always     // 深度は自前で読む。キューブの裏面を描くのでカメラがボックスの中に入っても消えない
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_CrackTex);
            SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CrackTex_ST;
                float4 _ScorchColor;
                float _ScorchOpacity;
                float4 _CrackColor;
                float4 _GlowColor;
                float4 _EdgeGlowColor;
                float _Reveal, _Fade, _Heat;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; float4 screenPos : TEXCOORD0; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionHCS);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // 1) 画面 UV → 深度 → ワールド座標（この画素の“下にある面”）。
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float depth = SampleSceneDepth(screenUV);
                float3 posWS = ComputeWorldSpacePosition(screenUV, depth, UNITY_MATRIX_I_VP);

                // 2) ボックスのローカル座標へ（単位キューブ＝ -0.5..0.5）。外は描かない。
                float3 local = mul(unity_WorldToObject, float4(posWS, 1.0)).xyz;
                clip(0.5 - abs(local));

                // 3) 面の傾き：壁や急な斜面（法線が横向き）には貼らない（ボックスに触れた壁面が汚れないように）。
                float3 dx = ddx(posWS);
                float3 dy = ddy(posWS);
                float3 nWS = normalize(cross(dy, dx));
                float slope = smoothstep(0.35, 0.7, nWS.y);

                // 4) テクスチャ（キューブの xz が UV）。
                float2 uv = local.xz + 0.5;
                float3 tex = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, uv).rgb;
                float crack = tex.r, scorch = tex.g, glow = tex.b;

                // 5) ひびが中心から伸びる：中心からの距離 r(0..1) が _Reveal を超えた所はまだ無い。縁は少しぼかす。
                float r = length(local.xz) * 2.0;
                float reveal = saturate((_Reveal * 1.15 - r) / 0.15);
                // 焦げは少し遅れて同じように広がる（衝撃の波が通ったあとに焼ける）。
                float scorchReveal = saturate((_Reveal * 1.4 - r) / 0.3);

                // 6) 縁のフェード：ボックスの上下端・外周を滑らかに円形で 0 へ落とし、正方形の輪郭が出ないようにする。
                float edgeFade = (1.0 - smoothstep(0.35, 0.49, abs(local.y))) * (1.0 - smoothstep(0.58, 0.92, r));

                float mask = slope * edgeFade * _Fade;

                // 7) 色：焦げ（黒く不透明）→ ひびの芯をさらに暗く → 光（加算）。
                float scorchA = saturate(scorch * 1.4) * _ScorchOpacity * scorchReveal;
                float crackA = crack * reveal;
                float a = saturate(scorchA + crackA * 0.9) * mask;
                float3 baseRgb = lerp(_ScorchColor.rgb, _CrackColor.rgb, saturate(crackA));

                // 光：ひびの中（細い芯が最も明るい）＋ぼかした光のにじみ。冷めていく（_Heat）。
                float3 emissive = _GlowColor.rgb * (crack * 1.0 + glow * 0.55) * reveal;
                // 焦げの縁の熾火：焦げの濃さが縁（0.1〜0.45）の帯を光らせる。
                float ring = smoothstep(0.08, 0.22, scorch) * (1.0 - smoothstep(0.22, 0.5, scorch));
                emissive += _EdgeGlowColor.rgb * ring * scorchReveal;
                emissive *= _Heat * mask;

                // プリマルチプライド：rgb = 黒い焦げ×α + 光。
                return half4(baseRgb * a + emissive, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

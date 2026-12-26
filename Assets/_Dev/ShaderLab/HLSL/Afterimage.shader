// Afterimage.shader
// -----------------------------------------------------------------------------
// 回避（ダッシュ/ブリンク）の残像用 URP アンリット加算シェーダー。
// AfterimageEmitter.cs が SkinnedMeshRenderer.BakeMesh で焼いた「その瞬間のポーズ」のメッシュに使う。
//
// 見た目の狙い（ゼンゼロ/原神風の残像）:
//  ・輪郭（リム）が強く光り、中身はうっすら透ける“エネルギーのシルエット”。
//    リム = 1 - |N・V|（面がカメラに対して横を向くほど 1）を累乗して輪郭だけを立たせる。
//  ・Blend SrcAlpha One の加算＝重なるほど明るく、_Alpha=0 で完全に消える（C# が寿命に合わせて下げる）。
//  ・ZWrite Off（半透明の定石）。Cull Back で裏面を描かず、体の奥側が透けて二重に光るのを防ぐ。
//  ・_Alpha は残像ごとに違うので、C# が MaterialPropertyBlock で個別に流し込む。
// -----------------------------------------------------------------------------
Shader "Unlit/Afterimage"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.4, 0.9, 2.0, 1)
        _RimPower ("Rim Power (輪郭の細さ)", Range(0.5, 8)) = 2.5
        _RimStrength ("Rim Strength (輪郭の強さ)", Range(0, 4)) = 1.5
        _Fill ("Fill (中身の濃さ)", Range(0, 1)) = 0.15
        _Alpha ("Alpha (C# が寿命で上書き)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _RimPower;
                float _RimStrength;
                float _Fill;
                float _Alpha;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                // 頂点→カメラ方向。フラグメントで正規化する（補間で長さが崩れるため）。
                o.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);

                // リム：正面(N・V=1)で 0、輪郭(N・V=0)で 1。累乗で輪郭側だけに絞る。
                float rim = pow(1.0 - saturate(abs(dot(n, v))), _RimPower);

                // 中身(_Fill) + 輪郭(rim×強さ)。これを明るさと不透明度の両方に使う。
                float intensity = _Fill + rim * _RimStrength;

                half4 c;
                c.rgb = _Color.rgb * intensity;
                c.a = saturate(intensity) * _Alpha * _Color.a;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

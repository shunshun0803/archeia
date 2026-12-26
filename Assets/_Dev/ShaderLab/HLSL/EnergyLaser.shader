// EnergyLaser.shader
// -----------------------------------------------------------------------------
// ボスのブレス（太い直線レーザー）を描く URP アンリット加算シェーダー。円柱の筒メッシュ（ふた無し）に貼る。
//
// 以前は LineRenderer（カメラへ向く板）で、根元を細く・先を太くしていたため、見る角度によって
// 角ばった三角形に見えた。円柱ならどこから見ても同じ太さの「まっすぐな光の柱」になる。
//
//  ・太さ方向の明るさ：面の法線と視線の向きの一致度 facing（筒の中央＝1、縁＝0）を _CorePower 乗。
//    芯の筒（細い）は大きめの乗数でくっきり、にじみの筒（太い）は小さい乗数でふんわり。
//  ・長さ方向：口から先へ流れる光の脈（_Length を掛けて、長さが変わっても脈の間隔を一定に）。
//  ・両端：口元と先端はすぐ消す（先端には着弾の光芒が重なる）。
//  ・_Alpha：C# が吐き始めでふくらませ、吐き終わりでしぼませる（MaterialPropertyBlock）。
//  ・合成：芯は加算（光る）。外側のにじみは通常の半透明合成にして「色の濃さ」を出す
//    （全部加算だと、黄昏の明るい空や地面の上で白っぽく飛んで薄く見えた）。_SrcBlend/_DstBlend/_Additive で切り替え。
//  ・_WhiteCore：どこから白く飛ばすか（1 に近いほど中心のごく一部だけ白く＝色が残る）。
// -----------------------------------------------------------------------------
Shader "Unlit/EnergyLaser"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (1.2, 3.0, 4.0, 1)
        _CorePower ("Core Power (中央への絞り)", Range(0.2, 8)) = 1.5
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _Length ("Length (C# が上書き：光線の長さ m)", Float) = 20
        _FlowSpeed ("Flow Speed (脈の流れる速さ)", Float) = 30
        _WhiteCore ("White Core (白く飛ばし始める明るさ)", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5  // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1  // One（加算）
        [Toggle] _Additive ("Additive (加算なら 1。半透明合成なら 0)", Float) = 1
        _Opacity ("Opacity (不透明さの倍率。大きいほど透けない)", Range(0.5, 4)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _CorePower;
                float _Alpha;
                float _Length;
                float _FlowSpeed;
                float _WhiteCore;
                float _Additive;
                float _Opacity;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(positionWS);
                o.uv = IN.uv;
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float facing = saturate(abs(dot(n, v)));         // 筒の中央ほど 1
                float body = pow(facing, _CorePower);

                // 長さ方向の脈（口から先へ流れる）。
                float along = IN.uv.y;                           // 0=口 / 1=先端
                float meters = along * _Length;
                float pulse = 0.8 + 0.2 * sin(meters * 1.2 - _Time.y * _FlowSpeed);

                // 両端：口元はすぐ、先端は長めに消す（平たく切れた「缶」のように見えないように）。
                float ends = smoothstep(0.0, 0.05, along) * (1.0 - smoothstep(0.8, 1.0, along));

                float vI = body * pulse * ends;
                // 明るい所ほど白く飛ばす（光の柱の芯）。
                float3 col = lerp(_Color.rgb, max(_Color.rgb, 4.0.xxx), saturate((body - _WhiteCore) / max(0.01, 1.0 - _WhiteCore)));
                // 加算は明るさ＝色×強さ。半透明合成は色をそのまま出し、強さは不透明度で表す（縁で色が暗く濁らないように）。
                float3 rgb = _Additive > 0.5 ? col * vI : col;
                return half4(rgb, saturate(vI * _Opacity) * _Alpha * _Color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

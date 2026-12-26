// BladeEdgeGlow.shader
// -----------------------------------------------------------------------------
// 特殊ゲージの溜まりを剣で見せる光（案 A：刃の縁が根元から伸びる。Docs/Notes/MusouCh1.md 7 節）。
// SpecialBladeGlow.cs が剣のメッシュを少し大きくした複製に使う。
//
// 【なぜ作り直したか】以前は剣全体を加算の輪郭光で包み、溜まると金色に点滅していた → 試遊で「ダサい」（2026-12-05）。
//  ・光るのは「縁」だけ（リムの累乗を強くして細い線に絞る）。中身はほぼ透明。
//  ・刃の長さ方向に 0（根元）〜1（切っ先）の位置 t を出し、t < _Grow の所だけ光らせる＝本数に応じて根元から伸びる。
//  ・_Sweep：満タンの瞬間に一度だけ、根元から切っ先へ明るい帯が走る（キン）。-1 で出さない。
//  ・点滅はしない（明るさは一定。満タンの帯だけが動く）。
// 刃の向き（_Axis）と根元・切っ先の位置（_AxisMin/_AxisMax）は C# がメッシュの境界から入れる。
// -----------------------------------------------------------------------------
Shader "Tinker/BladeEdgeGlow"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (2.2, 1.8, 1.0, 1)
        _RimPower ("Rim Power (縁の細さ)", Range(0.5, 12)) = 5
        _RimStrength ("Rim Strength (縁の強さ)", Range(0, 6)) = 2.5
        _Fill ("Fill (中身の濃さ)", Range(0, 1)) = 0.02
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Axis ("Axis (刃の向き・物体空間)", Vector) = (0, 1, 0, 0)
        _AxisMin ("Axis Min (根元)", Float) = 0
        _AxisMax ("Axis Max (切っ先)", Float) = 1
        _Grow ("Grow (光る長さ 0〜1)", Range(0, 1)) = 1
        _Soft ("Soft (伸びる先のぼかし)", Range(0.001, 0.3)) = 0.06
        _Sweep ("Sweep (走る帯の位置、-1 で無し)", Float) = -1
        _SweepWidth ("Sweep Width (帯の幅)", Range(0.01, 0.5)) = 0.08
        _SweepStrength ("Sweep Strength (帯の明るさ)", Range(0, 8)) = 3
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
                float  along       : TEXCOORD2; // 根元 0 〜 切っ先 1
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _RimPower;
                float _RimStrength;
                float _Fill;
                float _Alpha;
                float4 _Axis;
                float _AxisMin;
                float _AxisMax;
                float _Grow;
                float _Soft;
                float _Sweep;
                float _SweepWidth;
                float _SweepStrength;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(positionWS);
                o.along = (dot(IN.positionOS.xyz, _Axis.xyz) - _AxisMin) / max(1e-4, _AxisMax - _AxisMin);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float rim = pow(1.0 - saturate(abs(dot(n, v))), _RimPower);
                float t = saturate(IN.along);

                // 根元から _Grow まで光る（先はぼかす）。
                float grow = 1.0 - smoothstep(_Grow - _Soft, _Grow, t);
                if (_Grow <= 0.001) grow = 0.0;
                float intensity = (_Fill + rim * _RimStrength) * grow;

                // 満タンの瞬間に走る帯（縁を中心に、少し中身も明るくする）。
                float d = (t - _Sweep) / _SweepWidth;
                float sweep = _Sweep < -0.5 ? 0.0 : exp(-d * d) * _SweepStrength * (0.35 + rim);
                intensity += sweep;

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

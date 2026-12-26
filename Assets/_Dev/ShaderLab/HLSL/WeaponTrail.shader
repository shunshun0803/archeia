// WeaponTrail.shader
// -----------------------------------------------------------------------------
// 剣閃（ウェポントレイル）用の URP アンリット加算シェーダー。
// WeaponTrail.cs が動的生成するリボンメッシュを描くための専用マテリアルに使う。
//
// 設計意図:
//  ・頂点カラー(COLOR)をそのまま発光色として使う（尾に沿った色/フェードは C# が頂点色で流し込む）。
//  ・Blend SrcAlpha One の「加算」＝重なった所ほど明るく、alpha=0 で完全に消える（尾が溶ける）。
//  ・Cull Off＝剣閃は刃の掃引面なので、振りの向きで表裏どちらもカメラを向く。両面描画する。
//  ・ZWrite Off＝半透明の定石（自分同士で深度を打ち消さない）。
//  ・_Color は [HDR]。頂点色に更に全体強度を掛けられる。1 を超えると Global Volume の Bloom が拾って光る。
//  ・_MainTex は任意。既定 white なら「テクスチャなし＝頂点色だけ」で動く。後で軌跡テクスチャを差せる。
// -----------------------------------------------------------------------------
Shader "Unlit/WeaponTrail"
{
    Properties
    {
        _MainTex ("Texture (optional)", 2D) = "white" {}
        [HDR] _Color ("Tint (HDR)", Color) = (1,1,1,1)
        _CrossGlow ("Cross Glow (断面グロー 0=OFF/1=ON)", Range(0, 1)) = 1
        _EdgeFalloff ("Edge Falloff (断面の丸み)", Range(0.5, 6)) = 2
        _CoreBoost ("Core Boost (芯の強調)", Range(1, 4)) = 1.5
        _GlowCenter ("Glow Center (芯の位置 0=根元/1=先端)", Range(0.05, 0.95)) = 0.7

        [Header(Flowing Streaks and Erosion)]
        _StreakAmount ("Streak Amount (流れる筋の濃さ 0=OFF)", Range(0, 1)) = 0.8
        _StreakLength ("Streak Length (筋の帯方向の細かさ。小さいほど長い筋)", Range(0.5, 12)) = 3
        _StreakCount ("Streak Count (筋の本数 = 幅方向の細かさ)", Range(2, 40)) = 14
        _StreakSpeed ("Streak Speed (筋が尾から刃先へ流れる速さ)", Range(0, 12)) = 3.5
        _ErodeAmount ("Erode Amount (尾ほど・縁ほどノイズで欠ける量 0=OFF)", Range(0, 1.5)) = 0.9
        _ErodeSoftness ("Erode Softness (欠けの縁のやわらかさ)", Range(0.02, 0.5)) = 0.14
        [HDR] _EdgeHeat ("Edge Heat (欠けの縁の燃える色 HDR)", Color) = (1.6, 3.2, 4.2, 1)
        _EdgeHeatWidth ("Edge Heat Width", Range(0.02, 0.4)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        Blend SrcAlpha One   // 加算合成（alpha を重みにした Additive）
        ZWrite Off
        Cull Off             // 両面描画（振りで面の向きが裏返るため）

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;      // C# が流し込む頂点色（発光色＋alphaフェード）
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float4 color       : COLOR;
                float2 uv          : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _CrossGlow;
                float _EdgeFalloff;
                float _CoreBoost;
                float _GlowCenter;
                float _StreakAmount, _StreakLength, _StreakCount, _StreakSpeed;
                float _ErodeAmount, _ErodeSoftness, _EdgeHeatWidth;
                float4 _EdgeHeat;
            CBUFFER_END

            // 2D バリューノイズ（0..1）。テクスチャ素材に頼らず式で作る＝リポジトリにアセットを足さずに済む。
            float THash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float TNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(THash(i), THash(i + float2(1, 0)), f.x),
                            lerp(THash(i + float2(0, 1)), THash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.color = IN.color;
                o.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // テクスチャ(既定white) × 頂点色 × HDRティント。
                // 頂点色の alpha が加算合成の重みになり、尾に向けて 0 へ落として溶かす。
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half4 c = tex * IN.color * _Color;

                // 断面グロー：V(幅方向 0=刃の根元側 / 1=先端側)の _GlowCenter で最も明るく、縁(0/1)へ soft に減衰。
                // 平らな一枚板を「芯が明るく縁がぼける光の刃」に見せて厚み感を出す。
                // 剣閃は刃の掃引面なので、先端寄り(既定 0.7)に芯を置くと“切っ先の弧”が一番光る定番の見た目になる。
                //   edge: 芯0 → 縁1（芯の左右で縁までの距離が違うので、それぞれの側の長さで正規化）。
                //   profile = (1-edge)^falloff で芯ほど強い山。
                // _CrossGlow=0 なら profile を無効化してフラット＝帯全体が同じ明るさになる。
                float v = IN.uv.y;
                float edge = v < _GlowCenter
                    ? (_GlowCenter - v) / _GlowCenter
                    : (v - _GlowCenter) / (1.0 - _GlowCenter);
                float profile = pow(saturate(1.0 - edge), _EdgeFalloff);

                float glow = lerp(1.0, profile, _CrossGlow);        // OFF時は 1（幅全体フラット）
                c.a *= glow;
                c.rgb *= lerp(1.0, _CoreBoost, profile * _CrossGlow); // OFF時は 1（芯強調なし）

                // ---- 流れる筋とノイズの欠け（AAA 風の「燃える剣閃」）-----------------------------------
                // 【座標】u＝帯に沿った位置（0=尾 / 1=刃の直近）、v＝幅方向。_Time は Time.time（スケール時間）なので
                // ヒットストップ中は筋の流れも剣閃と一緒に止まる＝食い込んだ瞬間に絵が破綻しない。
                // 【筋】帯方向に伸びたノイズ（u を粗く・v を細かく）を、尾→刃先の向き（+u）へ流す。
                // 【欠け】しきい値 = 尾ほど高く(1-u)＋断面の縁ほど高い(edge)。ノイズがしきい値を下回る所は透明＝尾は粒状に崩れ、
                // 外縁はギザギザにほどける。しきい値のすぐ上の細い帯を _EdgeHeat で光らせ「焼け焦げの縁」にする。
                float age01 = 1.0 - saturate(IN.uv.x);
                float flow = _Time.y * _StreakSpeed;
                float streak = TNoise(float2(IN.uv.x * _StreakLength * 6.0 - flow, v * _StreakCount));
                float fine = TNoise(float2(IN.uv.x * 38.0 - flow * 1.7, v * _StreakCount * 1.7 + 11.0));
                float n = lerp(streak, fine, 0.35);

                float threshold = (pow(age01, 1.3) * 0.75 + edge * edge * 0.45) * _ErodeAmount;
                float alive = n - threshold + 0.18;                    // +0.18: 頭（threshold≈0）は必ず残る
                float erodeMask = _ErodeAmount > 0.001 ? smoothstep(0.0, _ErodeSoftness, alive) : 1.0;
                float heatBand = _ErodeAmount > 0.001 ? saturate(1.0 - alive / _EdgeHeatWidth) * erodeMask : 0.0;

                // 筋による明暗：明るい筋（n 高）がくっきり、暗い筋は 0.45 倍＝流れて見える。
                float streakLight = lerp(1.0, 0.45 + 1.1 * streak, _StreakAmount);
                c.rgb *= streakLight;
                c.rgb += _EdgeHeat.rgb * heatBand * c.a * 1.2;   // 縁の熱（加算合成なので HDR で Bloom が拾う）
                c.a *= erodeMask;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}

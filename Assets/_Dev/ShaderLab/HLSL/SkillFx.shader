// SkillFx.shader
// -----------------------------------------------------------------------------
// プレイヤーのスキルの見た目（衝撃波の輪・三日月の斬撃・光の柱）を描く URP アンリット加算シェーダー。
// HitFlash と同じく、テクスチャを使わず UV から数式で形を作る（形の調整が数値だけで済む）。
// SkillFxEmitter.cs が Quad に貼り、_Mode・_Progress・_Alpha を MaterialPropertyBlock で毎フレーム書く。
//
//  _Mode = 0 : 衝撃波の輪（地面に寝かせた Quad）。_Progress(0..1) で輪が外へ広がり、内側に薄い光が残る。
//  _Mode = 1 : 三日月の斬撃（Quad を斬撃の面に向ける）。前縁が一番明るく、両端へ細くなる弧。
//  _Mode = 2 : 光の柱（縦に立てた Quad を 2 枚十字に）。中央が白く、上へ行くほど消える。縦に流れる筋入り。
//  _Mode = 3 : 足元の紋様（地面に寝かせた Quad）。二重の輪＋外周の刻み＋内側の回る図形。_Progress で回転する。
//
// 共通：p = UV を -1..1 にした座標（中心 0）。_Alpha は C# が寿命に合わせて 1→0 に下げる。
// Blend One One の加算・ZWrite Off・Cull Off。地面や体には隠れる（ZTest LEqual）＝空間に置かれた光に見える。
// -----------------------------------------------------------------------------
Shader "Tinker/SkillFx"
{
    Properties
    {
        [HDR] _Color ("Color (HDR)", Color) = (0.6, 2.2, 3.2, 1)
        [HDR] _CoreColor ("Core Color (HDR)", Color) = (3, 3, 3, 1)
        _Alpha ("Alpha (C# が上書き)", Range(0, 1)) = 1
        _Progress ("Progress (C# が上書き)", Range(0, 1)) = 0
        _Mode ("Mode 0=輪 1=三日月 2=柱 3=紋様 (C# が上書き)", Float) = 0
        // 奥行きの比較。既定は LessEqual（地面や体に隠れる）。振りの光（SkillFxEmitter.PlaySwingArc）だけ
        // Always にした複製マテリアルを使う＝傾けた大きな三日月が地面に埋まって切れて見えないように（ヒットの閃光と同じ考え方）。
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }

        Blend One One
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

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
                float4 _CoreColor;
                float _Alpha;
                float _Progress;
                float _Mode;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            // 輪：半径 _Progress の輪（外へ行くほど細く）＋内側に残る薄い光＋角度方向のギザギザ（地面が割れて光る感じ）。
            // 返り値 x=色の強さ, y=芯（白）の強さ
            float2 Ring(float2 p)
            {
                float r = length(p);
                float radius = _Progress * 0.95;
                float width = lerp(0.12, 0.035, _Progress);
                float d = (r - radius) / width;
                float ring = exp(-d * d);
                // 角度で明暗を付ける（一様な輪より「衝撃が走った」感じ）。
                float a = atan2(p.y, p.x);
                float streak = 0.65 + 0.35 * sin(a * 23.0 + Hash(floor(a * 6.0)) * 6.0);
                float inner = saturate(1.0 - r / max(radius, 1e-3)) * 0.25 * (1.0 - _Progress);
                return float2(ring * streak * 1.6 + inner, ring * ring);
            }

            // 三日月：中心 (0,-0.7)・半径 1.3 の弧の帯。前縁（外側）が明るく、内側へ減衰。両端 (x=±1) へすぼむ。
            float2 Crescent(float2 p)
            {
                float2 c = float2(0.0, -0.75);
                float r = length(p - c);
                float taper = saturate(1.0 - p.x * p.x);
                float edge = 1.3;                      // 前縁の半径
                float thick = 0.06 + 0.32 * taper;     // 中央ほど厚い
                float t = (edge - r) / thick;          // 0 = 前縁、1 = 帯の内側の端
                float body = (t >= 0.0) ? exp(-t * t * 2.5) : exp(-t * t * 60.0);
                body *= taper;
                float core = (t >= 0.0) ? exp(-t * t * 30.0) * taper : 0.0;
                return float2(body * 1.8, core);
            }

            // 柱：横方向はガウス（中央が白い芯）、縦は上へ行くほど消える。上へ流れる筋。
            float2 Pillar(float2 p, float2 uv)
            {
                float x = p.x;
                float body = exp(-x * x * 6.0);
                float core = exp(-x * x * 60.0);
                float fade = saturate(1.0 - uv.y) * saturate(uv.y * 8.0);
                float stripes = 0.7 + 0.3 * sin(uv.y * 40.0 - _Progress * 30.0 + Hash(floor(x * 8.0 + 4.0)) * 6.0);
                return float2(body * fade * stripes * 1.5, core * fade);
            }

            // 紋様：二重の輪（0.92 と 0.78）＋その間の刻み（外周に沿って並ぶ短い線）＋内側の六芒の線（逆向きに回る）。
            // 古代の機械文明の「起動した魔法陣」。_Progress（0..1）で回す＝技の間ゆっくり回る。
            float2 Rune(float2 p)
            {
                float r = length(p);
                float a = atan2(p.y, p.x);
                float ring1 = exp(-pow((r - 0.92) / 0.018, 2.0));
                float ring2 = exp(-pow((r - 0.78) / 0.012, 2.0));
                // 刻み：外側へ回る 48 本（0.8〜0.9 の帯）
                float spin = _Progress * 3.0;
                float ticks = step(0.8, frac((a + spin) / 6.2831853 * 48.0)) * step(0.80, r) * step(r, 0.90);
                // 内側の六芒：回転した座標で 3 本の直線の組を 2 つ（逆回転）
                float inner = 0.0;
                for (int k = 0; k < 6; k++)
                {
                    float ang = -spin * 0.6 + k * 1.0471976;
                    float2 dir = float2(cos(ang), sin(ang));
                    float d = abs(dot(p, float2(-dir.y, dir.x)) - 0.33); // 中心から 0.33 離れた弦
                    inner += exp(-pow(d / 0.012, 2.0)) * step(r, 0.72);
                }
                float centerGlow = exp(-r * 4.0) * 0.35;
                float body = ring1 * 1.4 + ring2 + ticks * 0.9 + saturate(inner) * 0.8 + centerGlow;
                return float2(body, ring1 * 0.6);
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float2 v = _Mode < 0.5 ? Ring(p) : (_Mode < 1.5 ? Crescent(p) : (_Mode < 2.5 ? Pillar(p, IN.uv) : Rune(p)));
                float3 col = _Color.rgb * v.x + _CoreColor.rgb * v.y;
                return half4(col * _Alpha, 1.0);
            }
            ENDHLSL
        }
    }
}

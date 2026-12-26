// 命火の「乱れ」の印（案 A「三つの灯」2026-12-06 ユーザー採用）。HP バーの右に 3 つ並ぶ小さな炎の形の 1 つ分。
//
// 【何を描くか】1 枚の UI の板の下側に炎のしずく形の「灯皿」を描く。
//   ・消えている（_Lit 0）：暗い石の地に鈍銀の縁取り＝空きの枠。「あと何回で危ないか」が枠の数で読める。
//   ・灯っている（_Lit 1）：緋の炎が揺らぎ、芯が白く光る。被弾で乱れが積もった瞬間は _Pop で大きく燃え上がって光の輪が広がる。
//   ・吹き消された（_Snuff 1→0）：熾火高鳴で鎮まった時、灰色の煙が上へ立ち昇る（板の上側はその余白）。
// 【なぜシェーダーか】炎の揺らぎ・点火の燃え上がり・煙を 1 枚で軽く描け、画像素材を増やさずに済む。
// 【合成】前乗算（Blend One OneMinusSrcAlpha）：枠と炎は不透明に、光の輪はアルファ 0 の加算として足す。
Shader "TinkerTinker/UI/UnrestPip"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Lit ("Lit (0..1)", Range(0,1)) = 0
        _Pop ("Ignite pop (1→0)", Range(0,1)) = 0
        _Snuff ("Snuffed smoke (1→0)", Range(0,1)) = 0
        _Seed ("Seed", Float) = 0
        _Aspect ("Width / height", Float) = 0.65

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };

            fixed4 _Color;
            float _Lit, _Pop, _Snuff, _Seed, _Aspect;
            float4 _ClipRect;

            v2f vert (appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1,0)), u.x), lerp(hash21(i + float2(0,1)), hash21(i + float2(1,1)), u.x), u.y);
            }

            // しずく形の半幅（yy＝灯皿の中の高さ 0..1）。pow で最も太い所を下寄り（約 0.3）にし、上は尖らせる。
            float halfWidth(float yy, float w)
            {
                yy = saturate(yy);
                return w * sin(3.14159 * pow(yy, 0.6));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y + _Seed * 3.1;
                float x = (i.uv.x - 0.5) * _Aspect;   // 板の高さ単位の横位置（中央 0）
                float y = i.uv.y;
                const float B0 = 0.05, B1 = 0.62;      // 灯皿（しずく形）が占める高さ。上は煙・燃え上がりの余白
                float yy = (y - B0) / (B1 - B0);

                float3 col = 0;
                float a = 0;

                // ---- 枠（いつも）：暗い石の地＋鈍銀の縁。
                float dSlot = abs(x) - halfWidth(yy, 0.19);
                float inside = smoothstep(0.012, -0.004, dSlot) * step(0.0, yy) * step(yy, 1.0);
                float rim = smoothstep(0.02, 0.0, abs(dSlot)) * step(-0.02, yy) * step(yy, 1.02);
                col = lerp(col, float3(0.10, 0.12, 0.16), inside);
                a = max(a, inside * 0.9);
                float3 rimCol = lerp(float3(0.48, 0.53, 0.59), float3(1.0, 0.55, 0.3), saturate(_Lit));
                col = lerp(col, rimCol, rim);
                a = max(a, rim);

                // ---- 灯っている炎：点火の燃え上がり（_Pop）で一瞬大きく。根元から揺らぐ。
                float lit = saturate(_Lit);
                if (lit > 0.001)
                {
                    float grow = lit * (1.0 + _Pop * 0.6);
                    float fy = (y - B0) / ((B1 - B0) * grow * (1.05 + 0.08 * sin(t * 9.0)));
                    float sway = (vnoise(float2(fy * 2.5 - t * 6.0, _Seed)) - 0.5) * 0.09 * fy;
                    float d = abs(x - sway) - halfWidth(fy, 0.16 * lit);
                    float flame = smoothstep(0.01, -0.006, d) * step(0.0, fy) * step(fy, 1.0);
                    float core = smoothstep(0.01, -0.004, abs(x - sway * 0.5) - halfWidth(fy * 1.6, 0.075 * lit)) * step(fy, 0.62);
                    float3 fc = lerp(float3(0.85, 0.12, 0.04), float3(1.0, 0.5, 0.12), saturate(1.0 - fy));
                    fc = lerp(fc, float3(1.0, 0.92, 0.7), core);
                    col = lerp(col, fc * (0.9 + 0.15 * sin(t * 17.0)), flame);
                    a = max(a, flame);
                    // 周りのにじむ光（加算）
                    float2 c = float2(x, (y - (B0 + (B1 - B0) * 0.35)) * 0.9);
                    col += float3(1.0, 0.35, 0.1) * exp(-dot(c, c) / 0.02) * lit * (0.35 + _Pop * 1.2);
                    // 燃え上がりの光の輪（_Pop 1→0 で外へ広がって消える）
                    float ring = abs(length(c) - (1.0 - _Pop) * 0.45) ;
                    col += float3(1.0, 0.5, 0.2) * smoothstep(0.04, 0.0, ring) * _Pop * 1.5;
                }

                // ---- 吹き消された煙（_Snuff 1→0）：根元から上へ、揺れながら昇って薄れる。
                if (_Snuff > 0.001)
                {
                    float p = 1.0 - _Snuff;
                    float sy = y - (B0 + 0.25 + p * 0.5);
                    float sx = x - sin(y * 9.0 - t * 3.0) * 0.05 * (y);
                    float puff = exp(-(sx * sx) / 0.006 - (sy * sy) / 0.04) * smoothstep(0.3, 0.7, vnoise(float2(x * 14.0, y * 8.0 - t * 2.0)) + 0.3);
                    float sa = saturate(puff * _Snuff * 0.9);
                    col = col * (1.0 - sa) + float3(0.42, 0.40, 0.40) * sa;
                    a = a + sa * (1.0 - a);
                }

                float4 o = float4(col * i.color.rgb, a * i.color.a);
                o *= i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                o *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return o;
            }
            ENDCG
        }
    }
}

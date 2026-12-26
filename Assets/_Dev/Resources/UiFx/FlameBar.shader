// 命火（いのちび）の HP バー（案 A「燃える芯」＋ 2026-12-05「端から炎が燃え広がっていくように光らせて燃やす」）。
//
// 【何を描くか】1 枚の UI の板（Image）の中に、バー本体と、その上へ立ち上る炎の舌をまとめて描く。
//   板の下側 _BarTop（割合）がバー、それより上は炎の舌と火の粉のための余白。
//   ・本体：左へ流れつつ上へ揺らぐ炎の模様（2 段の値ノイズ）。芯は明るい黄、縁は琥珀、底は暗い赤＝炎の温度の層。
//   ・燃えている端（残りの右端＝_Fill）：白熱の光が両側へにじみ、大きな炎の舌が立ち、火の粉が昇る。ここが一番明るい＝目が行く。
//   ・端の外側：燃えた跡の熾き（暗い赤の残り火が明滅して消えていく）。残りの量の境目は少し揺らぐが、はっきり（量が読める）。
//   ・本体の上：小さな舌が全体をなめる（バー全体が燃えている＝時間で減る命だと一目で分かる）。
//   ・_Heat（乱れ・低火）：色が琥珀→緋へ寄り、流れと揺らぎが速く、舌が高くなる。
//   ・_Unrest（乱れ 0..5、View がなめらかに追う値）：2026-12-06 ユーザー採用 案 C「段ごとに 1 つずつ足す」。
//       1 炎の舌が高く立ち揺らぎが速まる／2 本体全体から火の粉が散る／3 色が緋へ（_Heat を Presenter が 3 から上げる）
//       ／4 黒い煙が昇り棒が震える／5 芯が白熱し外枠が赤く脈打つ。要素で数えられる＝印（灯皿）を置かなくても段が読める。
//   ・_UnrestFlare（1→0）：乱れが積もった瞬間、端が燃え上がる（_Spread と同じ光を借りる）。
//   ・_Spread：燃え広がり。戻った分（撃破・種火）を、左の残りから右へ炎が走って満たす見せ方にするため、
//     View が表示の端を伸ばしていく間、端の光を強くする（0..1）。
// 【なぜシェーダーか】炎の揺らぎ・光のにじみ・火の粉は、画像を重ねるより 1 枚のシェーダーの方が軽く、端の位置に正確に追従できる。
// 【形】2026-12-06 ユーザー採用「b と c の合体で端っこから燃えていく感じに」：
//   ・c：仕切りの無い 1 本の棒。右端は炎の先のように尖る（_Shape=1。外枠もシェーダーで描く＝四角い溝の画像は使わない）。
//   ・b：量の目安は下の縁の小さな刻みだけ（1 割ごと、5 割だけ長い）＝目盛りの付いたビーカーに見えない。
//   ・燃えた側は「焦げた芯」：端のすぐ外が橙に燃える縁、その先は黒く焦げてひびが赤く灯り、離れるほど冷えて暗い溝に戻る。
//     減っていく端そのものが燃えている＝棒が端から燃え尽きていくように見える。
// 【合成】前乗算（Blend One OneMinusSrcAlpha）：本体は不透明に、光と火の粉はアルファ 0 の加算として足す＝1 枚で両方できる。
Shader "TinkerTinker/UI/FlameBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Fill ("Fill (0..1)", Range(0,1)) = 1
        _Heat ("Heat (0..1) 乱れ・低火", Range(0,1)) = 0
        _Unrest ("Unrest stage (0..5) 乱れの段", Range(0,5)) = 0
        _UnrestFlare ("Unrest flare (1→0)", Range(0,1)) = 0
        _Spread ("Spread glow (0..1) 燃え広がり", Range(0,1)) = 0
        _Flash ("Hit flash (0..1)", Range(0,1)) = 0
        _Chunk ("Hit chunk (1→0) 千切れ", Range(0,1)) = 0
        _ChunkFrom ("Fill before the hit", Range(0,1)) = 0
        _Low ("Low flame (0..1) 消えかけ", Range(0,1)) = 0
        _Segments ("Segments 十の石室", Float) = 10
        _Gap ("Gap width (bar heights)", Float) = 0.16
        _CellLost ("Cell burned out (1→0)", Range(0,1)) = 0
        _CellLostIdx ("Burned out cell index", Float) = -1
        _BarTop ("Bar top (fraction of rect)", Range(0.2,1)) = 0.38
        _Shape ("Pointed stick shape (0/1)", Float) = 0
        _Taper ("Tip length (bar heights)", Float) = 0.9
        _Ticks ("Bottom ticks", Float) = 10
        _Aspect ("Bar width / height", Float) = 21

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
            float _Fill, _Heat, _Unrest, _UnrestFlare, _Spread, _Flash, _BarTop, _Aspect, _Chunk, _ChunkFrom, _Low, _Segments, _Gap, _CellLost, _CellLostIdx, _Shape, _Taper, _Ticks;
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
            float fbm(float2 p) { return vnoise(p) * 0.6 + vnoise(p * 2.13 + 17.1) * 0.3 + vnoise(p * 4.7 + 3.3) * 0.1; }

            // 炎の温度 → 色（0＝暗い赤の底、0.5＝琥珀、1＝白熱）。heat で琥珀→緋へ寄せる。
            float3 fireRamp(float t, float heat)
            {
                float3 deep  = lerp(float3(0.30, 0.04, 0.01), float3(0.36, 0.02, 0.03), heat);
                float3 amber = lerp(float3(0.95, 0.38, 0.06), float3(0.95, 0.16, 0.06), heat);
                float3 gold  = lerp(float3(1.00, 0.74, 0.22), float3(1.00, 0.50, 0.18), heat);
                float3 white = float3(1.0, 0.97, 0.86);
                float3 c = lerp(deep, amber, saturate(t * 2.0));
                c = lerp(c, gold, saturate(t * 2.0 - 1.0));
                return lerp(c, white, saturate(t * 4.0 - 3.2));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                float heat = saturate(_Heat);
                // 乱れの段：s1..s5 は「その段に入った量」（0..1。View が段の値をなめらかに動かすので、要素はふっと現れる）。
                float s1 = saturate(_Unrest), s2 = saturate(_Unrest - 1.0), s3 = saturate(_Unrest - 2.0);
                float s4 = saturate(_Unrest - 3.0), s5 = saturate(_Unrest - 4.0);
                // 揺らぎの速さ：段 1 でぐっと速く、4・5 でさらに（火が暴れる）。
                float speed = lerp(1.0, 1.9, heat) * (1.0 + 0.35 * s1 + 0.15 * s4 + 0.2 * s5);
                // 段 4〜：棒ごと小刻みに震える（uv をずらす＝外枠も一緒に揺れる）。2 つの速い sin を掛けて規則的に見せない。
                float shk = s4 * 0.6 + s5 * 0.4;
                i.uv += float2(sin(t * 53.0) * sin(t * 7.1 + 1.7) * 0.05 / _Aspect, sin(t * 61.0 + 0.6) * sin(t * 5.3) * 0.045 * _BarTop) * shk;
                // 乱れが積もった瞬間の燃え上がりは、燃え広がりと同じ光（端の白熱・舌の伸び）を借りる。
                float spread = max(_Spread, _UnrestFlare);
                float x = i.uv.x;
                float y = i.uv.y / _BarTop;          // バーの中で 0..1、上の余白は 1 より上
                float hAbove = (1.0 / _BarTop) - 1.0; // 上の余白の高さ（バーの高さ単位）
                float ax = x * _Aspect;               // 横をバーの高さ単位に（模様が横に伸びないように）

                // ---- 燃えている端：境目を揺らす。棒の形の時は細かいギザギザ（燃えている紙の縁）にする（±0.35 バー高さ分。量はまだ読める）。
                float wob = _Shape > 0.5
                    ? (fbm(float2(y * 4.5, t * 2.6 * speed)) - 0.5) * 0.75 / _Aspect
                    : (vnoise(float2(y * 3.0, t * 5.0 * speed)) - 0.5) * 0.5 / _Aspect;

                // ---- 棒の形（_Shape）：符号付き距離（バーの高さ単位、内側が負）。右端は _Taper の長さで尖る。
                float sd = -1.0;
                if (_Shape > 0.5)
                {
                    float halfDiag = 0.5 / _Taper;
                    float dDiag = (abs(y - 0.5) - (_Aspect - ax) * halfDiag) / sqrt(1.0 + halfDiag * halfDiag);
                    sd = max(max(-ax, abs(y - 0.5) - 0.5), dDiag);
                }
                float inShape = step(sd, 0.0);
                float edge = _Fill + wob;
                float dEdge = (x - edge) * _Aspect;   // 端からの距離（バーの高さ単位、+ は燃えた側）
                float alive = _Fill > 0.0005 ? 1.0 : 0.0;

                float3 col = 0;
                float a = 0;

                // ---- 低火の途切れ（_Low）：消えかけのろうそく。炎が時々ふっと弱まる（0.1〜0.3 秒の息継ぎ）。
                float gut = smoothstep(0.5, 0.72, vnoise(float2(t * 5.5, 3.7))) * saturate(_Low);
                float lowDim = 1.0 - 0.65 * gut;

                // 板の上端へ向けて全部の光を 0 へ落とす（四角い縁が見えないように）。
                float topFade = smoothstep(1.0 + hAbove, 1.0 + hAbove * 0.45, y);

                // ---- 本体（残っている所）：暗い赤の地に、左へ流れる明るい炎の筋（尾根ノイズ＝細い炎の線）。
                if (y >= 0.0 && y <= 1.0 && dEdge < 0.0 && inShape > 0.5)
                {
                    float2 q = float2(ax * 0.75 + t * 1.5 * speed, y * 1.4 - t * 2.2 * speed);
                    float n = fbm(q);
                    // 筋は横長に引き伸ばしたノイズ（炎が流れる向き）から取り、太めにして稲妻に見えないようにする。
                    float r = 1.0 - abs(2.0 * fbm(float2(q.x * 0.8, q.y * 1.9) + float2(5.2, -t * 0.9)) - 1.0);
                    r = r * r;
                    float nearFront = exp(dEdge / 1.3);                  // 端の 1〜2 バー高さぶんが白熱へ（12-06 太くした分、白く飛ばないよう短く）
                    float body = smoothstep(0.0, 0.35, y) * smoothstep(1.0, 0.7, y); // 上下の縁は冷たい
                    float temp = 0.10 + n * 0.32 + r * 0.34 * body + body * 0.06 + nearFront * (0.50 + spread * 0.35);
                    temp *= lerp(0.95, 1.08, heat);
                    // 段 5：芯が白く焼ける（棒の真ん中の帯が脈打って白熱へ）。
                    float coreBand = exp(-pow((y - 0.5) / 0.2, 2.0));
                    temp += s5 * coreBand * (0.28 + 0.12 * sin(t * 14.0));
                    col = fireRamp(saturate(temp), heat);
                    col *= lerp(0.45, 1.0, smoothstep(0.0, 0.3, y)) * lowDim;
                    a = 1.0;
                }

                // ---- 端の外側：燃えた跡の熾き（暗い赤の残り火。細かい点が明滅しながら、端から離れるほど早く消える）
                if (y >= 0.0 && y <= 1.0 && dEdge >= 0.0)
                {
                    // 12-06：太くした分この帯が広く茶色に見えた（リニアの色空間では小さな値でも明るく見える）→ 短く・暗く。
                    float sm = exp(-dEdge / 0.6);
                    float spots = smoothstep(0.6, 0.95, fbm(float2(ax * 5.0, y * 5.0 + t * 0.8)));
                    float flick = 0.55 + 0.45 * sin(t * 8.0 + ax * 4.7);
                    float3 ember = float3(0.9, 0.18, 0.04) * (sm * 0.12 + spots * sm * 1.2 * flick);
                    // 空いたマスは暗い石の室（#141920）＝「燃え尽きたマス」がはっきり読める。
                    if (_Segments > 1.0) { col = float3(0.0070, 0.0103, 0.0137); a = 1.0; }
                    if (_Shape > 0.5 && inShape > 0.5)
                    {
                        // 焦げた芯：端のすぐ外は橙に燃える縁 → 黒い焦げ（ひびが赤く灯る）→ 冷えた暗い溝。
                        float3 groove = float3(0.0070, 0.0103, 0.0137);              // #141920（リニア）
                        float charK = exp(-dEdge / 1.8) * alive;                      // 焦げの濃さ（端から 2 バー高さほど）
                        float3 charcoal = float3(0.010, 0.006, 0.004);
                        col = lerp(groove, charcoal, charK);
                        float crackN = 1.0 - abs(2.0 * fbm(float2(ax * 2.6, y * 2.2 + 7.0)) - 1.0);
                        // fbm は 0.5 付近に集まるので尾根（1-|2n-1|）は広く 1 に近い → しきい値をごく高くして細い線だけ残す
                        // （0.86 では太い斑点が地図のように広がった 12-06 撮影）。端から 1 バー高さほどで消える。
                        float crack = smoothstep(0.972, 0.995, crackN) * exp(-dEdge / 0.7);
                        float breath = 0.6 + 0.4 * sin(t * 3.1 + ax * 1.7);
                        col += float3(0.85, 0.20, 0.04) * crack * breath * alive * 0.7;
                        float rim = exp(-pow(dEdge / 0.16, 2.0)) * alive;            // 燃えている縁（端そのもの）
                        col += float3(1.0, 0.45, 0.10) * rim * (1.1 + spread * 0.6);
                        a = 1.0;
                    }
                    col += ember * alive;
                    a = max(a, sm * 0.5 * alive);
                }

                // ---- 炎の舌（バーの上）：端の近くは大きく、本体の上は中くらいで全体をなめる。下は橙、先は暗く千切れる。
                if (y > 0.6 && dEdge < 0.8)
                {
                    float yy = y - 0.6;
                    float front = exp(dEdge / 1.8) * (1.0 + spread * 0.7);
                    // 本体の上の舌は低め＋ノイズで高さをばらす（太いバーで一様に立つと平らな板に見えた 12-06）。端の近くは大きく枠の外まで。
                    float clump = vnoise(float2(ax * 0.6 + t * 0.5 * speed, 4.2));
                    float height = (0.2 + clump * 0.55 + heat * 0.3 + s1 * 0.45 + s4 * 0.15 + s5 * 0.25) + front * (1.3 + heat * 0.4 + s1 * 0.3); // 段 1〜：全体の舌が高く立つ
                    height *= lerp(1.0, 0.35, gut) * (1.0 - _Low * 0.3); // 消えかけは舌が縮む
                    height = min(height, hAbove + 0.35);
                    float2 q = float2(ax * 1.1 + t * 0.9 * speed, yy * 1.5 - t * 3.8 * speed);
                    float n = fbm(q);
                    float k = yy / height;
                    float tongue = smoothstep(k + 0.02, k + 0.22, n * 1.35 - 0.12) * smoothstep(1.0, 0.55, k);
                    float temp = saturate(0.85 - k * 0.75 + front * 0.3);
                    float3 tc = fireRamp(temp, heat) * tongue;
                    float soft = saturate(1.0 - dEdge / 0.8) * topFade;
                    col = lerp(col, tc * 1.15, step(1.0, y) * tongue * soft);      // バーの上では舌そのもの
                    col += tc * 0.4 * step(y, 1.0) * soft * smoothstep(0.6, 0.85, y); // バーの縁では少し明るく（始まりはなだらかに＝横線を出さない）
                    a = max(a, tongue * 0.9 * soft * alive);
                }

                // ---- 端の白熱の光：両側へにじむ（燃えている所が一番明るい＝目が行く）。燃え広がり中は強く。
                {
                    float flick = 0.8 + 0.2 * sin(t * 23.0) * sin(t * 7.3 + 1.3);
                    float glow = exp(-abs(dEdge) / (0.8 + spread * 0.9)) * flick * (0.55 + spread * 0.9 + heat * 0.25) * lowDim;
                    float vy = exp(-pow((y - 0.7) / (0.75 + spread * 0.6), 2.0));
                    col += float3(1.0, 0.62, 0.25) * glow * vy * topFade * alive;
                }

                // ---- 火の粉：端から昇る（12 粒、ハッシュで散らす）
                [unroll] for (int s = 0; s < 12; s++)
                {
                    float seed = s * 7.13;
                    float life = frac(t * (0.55 + hash21(float2(seed, 1)) * 0.6) + hash21(float2(seed, 2)));
                    float px = edge * _Aspect + (hash21(float2(seed, 3)) - 0.6) * 2.6 - life * (0.8 + heat);
                    float py = 0.5 + life * (hAbove + 0.4) * (0.7 + hash21(float2(seed, 4)) * 0.4);
                    px += sin(life * 9.0 + seed) * 0.3;
                    float2 d = float2(ax - px, y - py);
                    float r = lerp(0.11, 0.04, life);
                    float spark = smoothstep(r, 0.0, length(d)) * (1.0 - life) * alive * topFade;
                    col += fireRamp(1.0 - life * 0.6, heat) * spark * 2.4;
                }

                // ---- 段 2〜：本体全体から火の粉が散る（端だけでなく、残っている所のどこからでも弾ける＝火が荒れている）。
                if (s2 > 0.001)
                {
                    [unroll] for (int b = 0; b < 16; b++)
                    {
                        float seed = b * 5.37 + 11.0;
                        float life = frac(t * (0.9 + hash21(float2(seed, 1)) * 0.9) + hash21(float2(seed, 2)));
                        float bx = hash21(float2(seed, 3) + floor(t * (0.9 + hash21(float2(seed, 1)) * 0.9) + hash21(float2(seed, 2)))) * edge * _Aspect;
                        float px = bx + sin(life * 7.0 + seed) * 0.35 - life * 0.6;
                        float py = 0.6 + life * (hAbove + 0.5) * (0.6 + hash21(float2(seed, 4)) * 0.5);
                        float2 d = float2(ax - px, y - py);
                        float r = lerp(0.16, 0.05, life); // 12-06 試し撮り：0.09 だと小さくて段 2 が読めなかった
                        float spark = smoothstep(r, 0.0, length(d)) * (1.0 - life) * alive * topFade * s2;
                        col += fireRamp(1.0 - life * 0.4, heat) * spark * (3.5 + s5);
                    }
                }

                // ---- 被弾の千切れ（_Chunk 1→0）：失った区間 [_Fill, _ChunkFrom] が白熱して崩れ、燃えかすが右上へ飛んで落ちる。
                if (_Chunk > 0.001 && _ChunkFrom > _Fill)
                {
                    float p = 1.0 - _Chunk;                       // 経過（0..1）
                    float x0 = _Fill * _Aspect, x1 = _ChunkFrom * _Aspect;
                    // 崩れていく塊：ノイズが経過より大きい所だけ残る＝穴が増えて崩れる。
                    if (y >= 0.0 && y <= 1.0 && ax > x0 && ax < x1)
                    {
                        float crumble = step(p * 1.1, fbm(float2(ax * 2.2, y * 2.2)));
                        float3 hot = lerp(float3(1.0, 0.55, 0.15), float3(0.6, 0.1, 0.03), p);   // 白にせず橙→暗い赤
                        col = lerp(col, hot, crumble * _Chunk);
                        a = max(a, crumble * _Chunk);
                    }
                    // 燃えかす：区間から 14 粒、右上へ弾けて重力で落ちる。
                    [unroll] for (int c = 0; c < 14; c++)
                    {
                        float sd = c * 3.71 + 0.5;
                        float sx = lerp(x0, x1, hash21(float2(sd, 7))) ;
                        float vx = 1.2 + hash21(float2(sd, 8)) * 3.0;
                        float vy = 1.5 + hash21(float2(sd, 9)) * 3.2;
                        float2 cp = float2(sx + vx * p, 0.5 + vy * p - 5.5 * p * p);
                        float2 d = float2(ax - cp.x, (y - cp.y) * 1.2);
                        float r = lerp(0.18, 0.06, p);
                        float chunk = smoothstep(r, r * 0.2, length(d)) * _Chunk * topFade; // 丸い燃えかす（四角いと不具合の白い四角に見えた 12-06）
                        col += lerp(float3(1.0, 0.6, 0.2), float3(0.8, 0.15, 0.03), p) * chunk * 2.0;
                        a = max(a, chunk * 0.8);
                    }
                }

                // ---- 低火の煙：燃えている端の上へ、灰色の筋がゆらゆら昇る（前乗算で上に重ねる）。
                if (_Low > 0.001 && y > 0.7 && alive > 0.0)
                {
                    float k = saturate((y - 0.7) / (hAbove + 0.3));
                    float sway = sin(y * 2.3 - t * 1.6) * 0.5;
                    float dx = ax - (edge * _Aspect - 0.4 + sway * k);
                    float plume = exp(-pow(dx / (0.35 + k * 0.9), 2.0));
                    float wisp = smoothstep(0.35, 0.75, fbm(float2(dx * 1.4, y * 1.6 - t * 1.3)));
                    float sa = plume * wisp * (1.0 - k) * smoothstep(0.7, 0.95, y) * _Low * 0.75 * topFade;
                    col = col * (1.0 - sa) + float3(0.32, 0.30, 0.30) * sa;
                    a = a + sa * (1.0 - a);
                }

                // ---- 段 4〜：本体の上へ黒い煙が昇る（火が乱れて燻る）。低火の灰色の煙より暗く、本体の上の何本もの筋。
                if (s4 > 0.001 && y > 0.85 && alive > 0.0)
                {
                    float k = saturate((y - 0.85) / (hAbove + 0.2));
                    float cols = smoothstep(0.35, 0.7, vnoise(float2(ax * 0.55 + sin(y * 1.7 - t) * 0.4, 9.1)));  // 煙の筋の位置
                    float wisp = smoothstep(0.4, 0.75, fbm(float2(ax * 1.2, y * 1.5 - t * 1.1)));
                    float onBody = smoothstep(0.3, -0.5, dEdge);                                             // 残っている所の上だけ
                    float sa = cols * wisp * (1.0 - k) * smoothstep(0.85, 1.1, y) * onBody * s4 * 1.0 * topFade;
                    col = col * (1.0 - sa) + float3(0.025, 0.018, 0.016) * sa;
                    a = a + sa * (1.0 - a);
                }

                // ---- 被弾の閃き：端を中心に緋の光が走る。
                // 12-06：太くした分、範囲が広すぎてバー全体と上の余白に赤い四角が出た → 端のまわりだけ、上はなだらかに消す。
                col += float3(1.0, 0.25, 0.15) * _Flash * exp(-abs(dEdge) / 1.2) * step(0.0, y) * smoothstep(1.5, 0.9, y);

                // ---- 十の石室（12-06 ユーザー採用 案 A）：バーを石の仕切りで _Segments マスに区切る（1 マス＝1 割）。
                // 仕切りは最後に上から描く（炎・光の上）＝マスの区切りがいつもくっきり読める。端の近くの仕切りだけ炎で照らされる。
                if (_Segments > 1.0 && y >= -0.06 && y <= 1.06)
                {
                    float cellW = _Aspect / _Segments;                 // 1 マスの幅（バーの高さ単位）
                    float cell = floor(ax / cellW);
                    float inCell = ax - cell * cellW;
                    float toB = min(inCell, cellW - inCell);          // 一番近い仕切りまで
                    bool inner = ax > cellW * 0.5 && ax < _Aspect - cellW * 0.5; // 両端（左の紋章・右の槍先の側）には仕切りを置かない
                    float rib = inner ? smoothstep(_Gap * 0.5 + 0.03, _Gap * 0.5, toB) : 0.0;
                    float ribLine = inner ? smoothstep(_Gap * 0.5 + 0.03, _Gap * 0.5, toB) - smoothstep(_Gap * 0.5 - 0.02, _Gap * 0.5 - 0.06, toB) : 0.0; // 仕切りの輪郭
                    // 色はリニアの値で書く（UI もリニアの色空間で合成される。sRGB の #262D39 をそのまま書くと明るい灰色に化けた 12-06）。
                    float3 stone = float3(0.0185, 0.0262, 0.0409);    // #262D39（F1 の石）
                    float3 outline = float3(0.0030, 0.0040, 0.0060);  // #0A0D12（F1 の輪郭）
                    float lit = exp(-abs(dEdge) / 0.8) * alive * (0.6 + spread);
                    float3 ribCol = lerp(stone + float3(0.35, 0.12, 0.03) * lit, outline, saturate(ribLine)); // 燃えている端の近くだけ炎に照らされる
                    col = lerp(col, ribCol, rib);
                    a = max(a, rib);

                    // マスが燃え尽きた瞬間（_CellLost 1→0）：そのマスが一度ぼっと燃え上がって、暗い赤から消える。
                    if (_CellLost > 0.001 && abs(cell - _CellLostIdx) < 0.5 && y >= 0.0 && y <= 1.0 && rib < 0.5)
                    {
                        float pr = 1.0 - _CellLost;
                        float burst = _CellLost * _CellLost;
                        float n2 = fbm(float2(ax * 3.0, y * 3.0 - t * 4.0));
                        col += lerp(float3(1.0, 0.55, 0.15), float3(0.6, 0.08, 0.02), pr) * burst * (0.6 + n2);
                        a = max(a, burst * 0.9);
                    }
                }

                // ---- 棒の外枠と下の刻み（最後に上から＝いつもくっきり）。外枠は形の内側 0.075（3px）に黒、その内に細い明るい線。
                if (_Shape > 0.5 && y > -0.2 && y < 1.2)
                {
                    float3 outline = float3(0.0030, 0.0040, 0.0060);              // #0A0D12
                    float3 inner = float3(0.0144, 0.0222, 0.0331);                // #39424E 相当（暗め）
                    // 段 5：外枠が赤く脈打つ（約 1.6 回／秒）＝「もう後が無い」。枠の外へも赤い光が少しにじむ。
                    float pulse = s5 * (0.5 + 0.5 * sin(t * 10.0));
                    outline = lerp(outline, float3(0.85, 0.06, 0.02), pulse);
                    col += float3(1.0, 0.1, 0.03) * pulse * exp(-max(sd, 0.0) / 0.12) * (1.0 - inShape) * 0.8 * step(-0.3, y) * step(y, 1.3);
                    float outer = smoothstep(-0.075, -0.06, sd);
                    float innerLine = smoothstep(-0.125, -0.11, sd) * (1.0 - smoothstep(-0.09, -0.075, sd));
                    // 刻み：1 割ごと、下の縁から短く（5 割だけ長い）。
                    float tick = 0.0;
                    if (_Ticks > 1.0)
                    {
                        float stepX = _Aspect / _Ticks;
                        float k = floor(ax / stepX + 0.5);
                        float dx = abs(ax - k * stepX);
                        float len = abs(k - _Ticks * 0.5) < 0.5 ? 0.34 : 0.2;
                        tick = (k > 0.5 && k < _Ticks - 0.5) ? smoothstep(0.05, 0.03, dx) * step(y, len) : 0.0;
                    }
                    float edgeLit = exp(-abs(dEdge) / 0.8) * alive;               // 燃えている端の近くの枠は炎に照らされる
                    col = lerp(col, inner + float3(0.3, 0.1, 0.02) * edgeLit, innerLine * inShape);
                    col = lerp(col, outline, saturate(max(outer, tick)) * inShape);
                    // 形の外（尖った先の上下）は本体を消す。舌・火の粉・光（a が小さい加算）はそのまま残す。
                    float outside = 1.0 - inShape;
                    float barBand = step(0.0, y) * step(y, 1.0);
                    col *= 1.0 - outside * barBand * saturate(a);
                    a *= 1.0 - outside * barBand;
                    a = max(a, saturate(max(outer, tick)) * inShape);
                }

                // 前乗算：本体は a、光はアルファ 0 の加算。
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

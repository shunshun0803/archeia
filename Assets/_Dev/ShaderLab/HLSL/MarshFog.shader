// MarshFog.shader
// -----------------------------------------------------------------------------
// 第 3 章「霧の湿地」の全画面の霧（MarshFogRendererFeature が RenderGraph で Blit する）。
//
// 【何をするか】画面の各点について、カメラから「その点（不透明物の深度から復元したワールド座標）」までの視線を
//   数歩（RAY_STEPS）に分けて進み、各点の霧の濃さを足し合わせる（レイマーチ）。濃さの場は
//     濃さ(p) = 基本の濃さ × 高さの減衰（低い所ほど濃い）× 地を這う筋（流れるノイズ）× (1 − 灯の晴れ(p))
//   なので、灯籠の周りの球の中だけ霧が無い＝外から見ても晴れた穴が見える（ただの距離フォグでは作れない）。
// 【色】灰緑。霧の炉に近いほど赤い霧（炉の中心から _MarshFogRedCenter.z〜.w m で灰緑→赤）。晴れた穴の縁は灯の琥珀色に少し光る
//   （プレイヤーの周りの晴れ＝_MarshFogGlowFrom より前の番号は光らせない。歩くたびに琥珀の丸い膜が見えて邪魔だった）。
// 【空】深度が無い所（空）は視線の向きで決める：地平線ほど霧に沈み、上は少し空が見える。
// 灯（晴れる球）は C#（MarshFogController）が _MarshFogClearers[16]（xyz＝中心・w＝半径）と _MarshFogClearCount で渡す。
// 【雲海】霧の上面に 2 枚の「雲海の板」を、視線と板の高さの交点で混ぜる（_MarshFogSea0/1）。
//   低いほど濃い霧だけだと、高い所（灯台の丘など）から見下ろした時に薄く見え、沼の底まで見えてしまった。
//   板を別の半透明の物として置くと、この霧が板の奥の地面までの距離で上から塗り直してしまい（深い沼の上ほど）板が消えた。
//   そこで視線を「手前の霧 → 上の板 → 間の霧 → 下の板 → 奥の霧」に分けて、奥から順に重ねる。
//   板は上からだけ見え（カメラが板より上にいる時だけ）、板に近づくほど薄く、物と交わる所は柔らかく消える（梢・塔が突き抜けて見える）。
// -----------------------------------------------------------------------------
Shader "Hidden/MarshFog"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "MarshFog"

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag

            #define RAY_STEPS 16
            #define MAX_CLEARERS 16

            float4 _MarshFogColor;      // 霧の色（南）
            float4 _MarshFogColorRed;   // 霧の色（北＝霧の炉の近く）
            float4 _MarshFogGlow;       // 晴れた穴の縁の光（琥珀）
            float  _MarshFogDensity;    // 1m あたりの濃さ（地面の高さで）
            float  _MarshFogBase;       // この高さより下は一番濃い
            float  _MarshFogHeight;     // 上へこの高さ(m)ごとに濃さが 1/e
            float  _MarshFogMaxDistance;// レイマーチする最大の距離(m)（その先は最後の濃さで足す）
            float4 _MarshFogRedCenter;  // xy＝炉の中心の xz、z＝ここまで真っ赤、w＝ここから灰緑
            float  _MarshFogGlowFrom;   // この番号からの晴れる球だけ縁を光らせる（0 番＝プレイヤー）
            float  _MarshFogSky;        // 空（地平線）の霧の強さ
            float4 _MarshFogClearers[MAX_CLEARERS];
            float  _MarshFogClearCount;
            float4 _MarshFogSea0;       // 上の板：x＝高さ y＝不透明度 z＝覆う割合（大きいほど穴が多い）w＝模様の細かさ
            float4 _MarshFogSea1;       // 下の板（同じ並び）
            float4 _MarshFogSeaParams;  // x＝明るさ y＝物と交わる所を消す幅(m) z＝板の上この高さから見え始める w＝その幅
            float  _MarshFogSeaDistance;// この水平距離の先で板を消す
            float  _MarshFogNear;
            float4 _MarshFogBoost;       // 霧が濃くなる球（xyz＝中心・w＝半径。ボス戦の第 2 形態の祭殿）
            float  _MarshFogBoostAmount; // その中の濃さの上乗せ（0＝なし、2＝3 倍）       // カメラからこの距離(m)までは霧を薄くする（カメラと主人公の間＝主人公が霧に霞まない）

            // 2D のなめらかなノイズ（値ノイズ）。地を這う霧の筋に使う。
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0, amp = 0.5;
                for (int i = 0; i < 4; i++) { sum += Noise(p) * amp; p *= 2.03; amp *= 0.5; }
                return sum;
            }

            // 雲海の板 1 枚：視線との交点の距離 t（交わらなければ大きな値）と、その点の不透明度・色の明るさ。
            float SeaHit(float4 sea, float3 cam, float3 dir, float sceneDist, bool sky, out float alpha, out float light, out float3 hitPos)
            {
                alpha = 0; light = 1; hitPos = 0;
                if (sea.y <= 0 || cam.y <= sea.x || dir.y > -1e-4) return 1e9;
                float t = (sea.x - cam.y) / dir.y;
                if (!sky && t >= sceneDist) return 1e9; // 板より手前に物がある
                hitPos = cam + dir * t;
                float tm = _Time.y;
                float2 q = hitPos.xz * sea.w;
                float n = Fbm(q + float2(tm * 0.018, tm * 0.007)) * 0.7 + Fbm(q * 2.7 - float2(tm * 0.03, 0)) * 0.3;
                float cover = smoothstep(sea.z, sea.z + 0.22, n);
                float soft = sky ? 1.0 : saturate((sceneDist - t) / max(0.01, _MarshFogSeaParams.y));
                float camFade = saturate((cam.y - sea.x - _MarshFogSeaParams.z) / max(0.01, _MarshFogSeaParams.w));
                float flatDist = distance(cam.xz, hitPos.xz);
                float distFade = 1.0 - smoothstep(_MarshFogSeaDistance * 0.7, _MarshFogSeaDistance, flatDist);
                alpha = sea.y * cover * soft * camFade * distFade;
                light = _MarshFogSeaParams.x * lerp(0.85, 1.3, saturate((n - sea.z) * 2.0)); // 盛り上がった所ほど月明かりで明るい
                return t;
            }

            // 板の色：その場所の霧の色（炉に近いほど赤）。
            float3 SeaColor(float3 p)
            {
                float toFurnace = distance(p.xz, _MarshFogRedCenter.xy);
                float red = saturate((_MarshFogRedCenter.w - toFurnace) / max(1.0, _MarshFogRedCenter.w - _MarshFogRedCenter.z));
                return lerp(_MarshFogColor.rgb, _MarshFogColorRed.rgb, red);
            }

            // 灯の晴れ（0＝霧のまま、1＝晴れている）。球の縁 3 割で柔らかく戻る。
            float Clear(float3 p, out float edge)
            {
                float c = 0;
                edge = 0;
                int n = (int)_MarshFogClearCount;
                for (int i = 0; i < MAX_CLEARERS; i++)
                {
                    if (i >= n) break;
                    float4 s = _MarshFogClearers[i];
                    float d = distance(p, s.xyz) / max(0.01, s.w);
                    float k = 1.0 - smoothstep(0.7, 1.0, d);
                    c = max(c, k);
                    if (i >= (int)_MarshFogGlowFrom) edge = max(edge, saturate(1.0 - abs(d - 0.95) * 6.0)); // 縁のあたりだけ 1
                }
                return c;
            }

            // その点の霧の濃さ（1m あたり）。
            float Density(float3 p, out float edge)
            {
                float h = exp(-max(p.y - _MarshFogBase, 0.0) / max(0.1, _MarshFogHeight));
                // 地を這う筋：風で流れる 2 段のノイズ（濃い所と薄い所の帯）。
                float t = _Time.y;
                float n = Noise(p.xz * 0.035 + float2(t * 0.05, t * 0.02)) * 0.65 + Noise(p.xz * 0.11 - float2(t * 0.09, 0)) * 0.35;
                float wisps = lerp(0.55, 1.35, n);
                float clear = Clear(p, edge);
                // ボス戦の祭殿に満ちる霧：水平の距離で、縁 3 割は柔らかく。高さ 12m までは減衰させない（跳んだカエルを隠す）。
                // 負の値は逆に薄くする（第 1 形態の祭殿＝ボスが霧に沈まないように。-0.85 で 15% の濃さ）。
                if (abs(_MarshFogBoostAmount) > 0.001)
                {
                    float r = distance(p.xz, _MarshFogBoost.xz) / max(1.0, _MarshFogBoost.w);
                    float inside = 1.0 - smoothstep(0.7, 1.0, r);
                    float tall = 1.0 - smoothstep(10.0, 14.0, p.y - _MarshFogBoost.y);
                    float boost = _MarshFogBoostAmount * inside * tall;
                    h = lerp(h, 1.0, inside * tall * saturate(_MarshFogBoostAmount)); // 満ちるにつれて上空まで地面の濃さ
                    h *= 1.0 + boost;
                }
                // 縁の光は霧の濃い低い所だけ（高い所まで光ると、晴れた所が空にそびえる琥珀の泡に見えた）。
                edge *= h;
                return _MarshFogDensity * h * wisps * (1.0 - clear);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float depth = SampleSceneDepth(uv);
                float3 cam = _WorldSpaceCameraPos;
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = world - cam;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-4);
                #if UNITY_REVERSED_Z
                    bool sky = depth <= 0.00001;
                #else
                    bool sky = depth >= 0.99999;
                #endif
                float marchDist = sky ? _MarshFogMaxDistance : min(dist, _MarshFogMaxDistance);

                // 雲海の板との交点（上の板が先に当たる）。
                float aHi, lHi, aLo, lLo;
                float3 pHi, pLo;
                float tHi = SeaHit(_MarshFogSea0, cam, dir, dist, sky, aHi, lHi, pHi);
                float tLo = SeaHit(_MarshFogSea1, cam, dir, dist, sky, aLo, lLo, pLo);
                // 灯の晴れの中では雲海も晴れる。
                float eDummy;
                if (tHi < 1e8) aHi *= 1.0 - Clear(pHi, eDummy);
                if (tLo < 1e8) aLo *= 1.0 - Clear(pLo, eDummy);
                if (tLo < tHi) { float t = tHi; tHi = tLo; tLo = t; float a = aHi; aHi = aLo; aLo = a; float l = lHi; lHi = lLo; lLo = l; float3 pp = pHi; pHi = pLo; pLo = pp; }

                // レイマーチ：視線に沿って濃さを足す（光学的な厚み）。歩幅に少しずらし（ディザ）を入れて縞を消す。
                // 濃さは「手前（板より前）・間（2 枚の板の間）・奥（下の板より奥）」に分けて足す。
                float stepLen = marchDist / RAY_STEPS;
                float jitter = Hash(uv * _ScreenParams.xy + _Time.y);
                float3 seg = 0; // x＝手前 y＝間 z＝奥
                float edgeGlow = 0;
                float redness = 0;
                for (int i = 0; i < RAY_STEPS; i++)
                {
                    float s = stepLen * (i + jitter);
                    float3 p = cam + dir * s;
                    float e;
                    float d = Density(p, e);
                    // カメラの近く（主人公まで）は霧を薄く：晴れの球を狭くしてもカメラ（主人公の後ろ 4m 前後）と主人公の間に霧が挟まらない。
                    d *= lerp(0.15, 1.0, smoothstep(_MarshFogNear * 0.7, _MarshFogNear * 1.15, s));
                    float od = d * stepLen;
                    if (s < tHi) seg.x += od; else if (s < tLo) seg.y += od; else seg.z += od;
                    edgeGlow += e * stepLen * 0.012;
                    float toFurnace = distance(p.xz, _MarshFogRedCenter.xy);
                    redness += saturate((_MarshFogRedCenter.w - toFurnace) / max(1.0, _MarshFogRedCenter.w - _MarshFogRedCenter.z)) * od;
                }
                float optical = seg.x + seg.y + seg.z;
                float rednessAvg = optical > 1e-4 ? redness / optical : 0;
                // 最大の距離より遠い分は、最後の点の濃さのまま続く（遠景は霧に沈む）。奥の区間に足す。
                if (!sky && dist > _MarshFogMaxDistance)
                {
                    float e;
                    float3 far = cam + dir * _MarshFogMaxDistance;
                    float od = Density(far, e) * (dist - _MarshFogMaxDistance);
                    if (_MarshFogMaxDistance < tHi) seg.x += od; else if (_MarshFogMaxDistance < tLo) seg.y += od; else seg.z += od;
                }
                float3 color = lerp(_MarshFogColor.rgb, _MarshFogColorRed.rgb, saturate(rednessAvg));
                color += _MarshFogGlow.rgb * saturate(edgeGlow);

                // 奥から順に重ねる：奥の霧 → 下の板 → 間の霧 → 上の板 → 手前の霧。
                float fogBack = 1.0 - exp(-seg.z);
                // 空：地平線ほど霧に沈む（上を見ると少し空が見える）。
                if (sky) fogBack = max(fogBack, saturate((1.0 - saturate(dir.y * 2.5)) * _MarshFogSky));
                float3 c = lerp(scene.rgb, color, saturate(fogBack));
                c = lerp(c, SeaColor(pLo) * lLo, saturate(aLo));
                c = lerp(c, color, 1.0 - exp(-seg.y));
                c = lerp(c, SeaColor(pHi) * lHi, saturate(aHi));
                c = lerp(c, color, 1.0 - exp(-seg.x));
                return half4(c, scene.a);
            }
            ENDHLSL
        }
    }
}

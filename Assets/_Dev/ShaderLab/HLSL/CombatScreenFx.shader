Shader "Hidden/CombatScreenFx"
{
    // 戦闘スクリーンFX用のフルスクリーン（ポストプロセス）シェーダー。
    // RendererFeature/Pass が RenderGraph で「カメラ色 → このシェーダー → 別RT」へ Blit する。
    // 入力テクスチャ _BlitTexture と頂点関数 Vert は URP の Blit.hlsl が提供する。
    //
    // 【Step 2】5 効果を実装：放射ブラー / 色収差 / フラッシュ / ビネット脈動 / 彩度ダウン。
    // 【追加】集中線（スピードライン）：スプリント中に画面の縁へ放射状の白線を流す（ゼンゼロ/アニメ風）。
    // すべて強度 0 のとき「素通り」になるよう書いてあるので、分岐なしでも無効化できる。
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        // ポストプロセスの定石：奥行きを書かず・カリングせず・常に描く。
        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "CombatScreenFx"

            HLSLPROGRAM
            // URP のコアと Blit ユーティリティ。
            // Blit.hlsl が _BlitTexture / sampler_LinearClamp / Varyings / Vert を定義する。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag

            // C#(Pass) 側から SetFloat/SetVector/SetColor で流し込むパラメータ。
            // VolumeComponent の各フィールドに対応する。
            float  _RadialBlurIntensity; // 放射ブラーの強さ 0..1
            float2 _RadialCenter;        // 放射ブラー＆色収差の中心 UV
            float  _ChromaIntensity;     // 色収差の強さ 0..1
            float4 _FlashColor;          // フラッシュ色（HDR可, rgb）
            float  _FlashIntensity;      // フラッシュの強さ 0..1
            float  _VignettePulse;       // ビネット脈動の強さ 0..1
            float  _Desaturate;          // 彩度ダウンの強さ 0..1
            float  _SpeedLines;          // 集中線の強さ 0..1
            float4 _SpeedLinesColor;     // 集中線の色（HDR可, rgb）
            // 状態の層（命火。LifeFlameScreenFx が書く）
            float  _StateEdge;           // 画面の縁の炎の揺らぎ 0..1
            float4 _StateEdgeColor;      // その色（乱れ＝緋、覚醒・種火＝琥珀）
            float  _StateTint;           // 画面全体の色合い 0..1
            float4 _StateTintColor;      // その色（掛ける色。1 より大きい成分は持ち上がる）
            float  _Dread;               // 低火の恐れ 0..1（脱色・暗く・すぼまる）
            float  _DreadPulse;          // 鼓動 0..1（縁が脈打つ）
            float  _ScreenEmbers;        // 周りに舞う火の粉 0..1
            float  _EdgeSparks;          // 縁から中心へ飛び込む火の粉 0..1（乱れが続く間）
            float  _FlameRing;           // 乱れが積もった瞬間の炎の輪 1→0（縁から内へ走る）
            // インパクトフレーム（CombatFxDirector → ImpactFrame の時間割が書く）
            float  _ImpactFrame;         // 0＝出さない／1＝黒と白の 2 色
            float  _ImpactInvert;        // 1＝反転の段（明るい所を黒に）
            float2 _ImpactCenter;        // 放射の線の中心（当たった点の画面 UV）

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            // 画面の周りを舞い上がる火の粉（セルごとに 1 粒。中央はキャラがいるので出さない）。
            float EmberSparks(float2 uv, float aspect)
            {
                float2 p = uv * float2(26.0 * aspect / 1.78, 15.0);
                float sum = 0;
                [unroll] for (int layer = 0; layer < 2; layer++)
                {
                    float speed = layer == 0 ? 0.9 : 1.6;
                    float2 q = p * (layer == 0 ? 1.0 : 0.6) + float2(sin(_Time.y * 0.7 + p.y * 0.3) * 0.4, -_Time.y * speed);
                    float2 id = floor(q), f = frac(q) - 0.5;
                    float h = Hash21(id + layer * 31.0);
                    float2 o = float2(Hash21(id + 7.0) - 0.5, Hash21(id + 13.0) - 0.5) * 0.6;
                    float r = lerp(0.05, 0.11, h);
                    float twinkle = 0.5 + 0.5 * sin(_Time.y * (4.0 + h * 6.0) + h * 40.0);
                    sum += step(0.62, h) * smoothstep(r, 0.0, length(f - o)) * twinkle;
                }
                return sum;
            }

            // 縁から中心へ飛び込む火の粉（乱れ）。画面の中心から放射状に 72 本の筋を考え、筋ごとに 1 粒が
            // 画面の端（その向きでの縁）から内へ走って中ほどで消える。走る向きに細長い＝速さが見える。
            float InwardSparks(float2 cuv, float aspect)
            {
                const float N = 72.0;
                float ang = atan2(cuv.y, cuv.x) / (2.0 * PI) + 0.5;
                float id = floor(ang * N);
                float h = Hash21(float2(id, 3.7));
                if (h < 0.45) return 0;                                  // 筋の半分強だけ使う（まばらに）
                float cang = ((id + 0.5) / N - 0.5) * 2.0 * PI;
                float2 dir = float2(cos(cang), sin(cang));
                float rb = min((aspect * 0.5) / max(abs(dir.x), 1e-3), 0.5 / max(abs(dir.y), 1e-3)); // その向きの縁までの距離
                float life = frac(_Time.y * (0.7 + h * 0.8) + Hash21(float2(id, 9.1)));
                float rs = rb * (1.0 - life * 0.6);                      // 縁 → 縁から 6 割内まで
                float along = dot(cuv, dir) - rs;
                float perp = abs(cuv.x * dir.y - cuv.y * dir.x);
                float len = 0.035 + h * 0.03;
                float streak = smoothstep(len, 0.0, abs(along + len * 0.5)) * smoothstep(0.0035, 0.0, perp);
                return streak * (1.0 - life) * smoothstep(0.0, 0.1, life);
            }

            // 放射ブラーのサンプル数。多いほど滑らかだが重い。8 で十分滑らか。
            #define RADIAL_SAMPLES 8

            // 指定 UV を「色収差込み」でサンプルする。
            // 中心からの方向に沿って R と B の UV をずらすと、縁ほど色がにじむレンズ感になる。
            half3 SampleChroma(float2 uv)
            {
                // 中心から外向きの方向。距離が大きいほどずれ量も増える（dir 自体に距離が乗っている）。
                float2 dir = uv - _RadialCenter;
                // 0.05 は最大ずれ幅の係数（経験値）。強度0なら off=0 で素通り。
                float2 off = dir * _ChromaIntensity * 0.05;

                half r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + off).r;
                half g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).g;
                half b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - off).b;
                return half3(r, g, b);
            }

            // 整数 → 0..1 の擬似乱数。線 1 本ごとの「出る/出ない」「太さ」「始まる半径」をばらつかせる。
            float Hash11(float n)
            {
                return frac(sin(n * 127.1) * 43758.5453);
            }

            // 集中線の明るさ(0..1)を返す。
            // 画面中心からの「角度」で扇形のセルに分け、セルごとに乱数で線を 1 本置く。
            // 乱数の種を 1/12 秒ごとに入れ替えて、アニメの作画のようにパラパラ切り替わる線にする。
            float SpeedLinesMask(float2 uv)
            {
                // アスペクト補正：横長画面でも線が均等な角度で並ぶよう、x を画面比で伸ばす。
                float2 d = (uv - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                float r = length(d);
                // 角度を 0..1 に（atan2 は -PI..PI）。
                float ang = atan2(d.y, d.x) / (2.0 * PI) + 0.5;

                const float CELLS = 110.0;             // 一周の線の候補数。多いほど細かい
                float id = floor(ang * CELLS);          // どのセル（線）か
                float f = frac(ang * CELLS);            // セル内の位置 0..1
                float frame = floor(_Time.y * 12.0);    // 12fps で切り替え（アニメ作画のコマ感）

                float rnd = Hash11(id + frame * 17.0);
                float appear = step(0.55, rnd);                          // 約 45% のセルだけ線を出す
                float width = lerp(0.08, 0.35, Hash11(id * 3.1 + frame)); // 線の太さ（セル幅比）
                float lineShape = 1.0 - smoothstep(0.0, width, abs(f - 0.5));

                // 線が始まる半径をばらつかせ、中央は空ける（キャラに被らない）。縁へ向けて濃くなる。
                float inner = lerp(0.38, 0.60, Hash11(id * 7.7 + frame * 3.0));
                float radial = smoothstep(inner, inner + 0.25, r);

                return lineShape * appear * radial;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // VR/シングルパスインスタンシング対応のおまじない（無くても2Dは動くが定石として入れる）。
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;

                // --- 効果1+2: 放射(ズーム)ブラー（各タップは色収差込みでサンプル）---
                // 中心からの方向ベクトル。これを少しずつ縮めながら複数回サンプルして平均すると、
                // 「中心へ吸い込まれる/中心から噴き出す」ズームブラーになる。
                float2 dir = uv - _RadialCenter;
                // 最大 10% 引き戻す。強度0なら step=0 で全タップ同一位置＝ブラー無し。
                float step = _RadialBlurIntensity * 0.10;

                half3 acc = 0;
                [unroll]
                for (int i = 0; i < RADIAL_SAMPLES; i++)
                {
                    float t = i / (float)(RADIAL_SAMPLES - 1); // 0..1
                    float scale = 1.0 - step * t;              // 中心へ向けて徐々に縮める
                    float2 suv = _RadialCenter + dir * scale;
                    acc += SampleChroma(suv);
                }
                half3 col = acc / RADIAL_SAMPLES;

                // --- 効果5: 彩度ダウン（輝度へ寄せる）---
                // Rec.709 の輝度係数で白黒値を作り、それへ Desaturate 量だけブレンド。
                float lum = dot(col, half3(0.2126, 0.7152, 0.0722));
                col = lerp(col, lum.xxx, saturate(_Desaturate));

                // --- 効果4: ビネット脈動（縁を締める）---
                // 画面中心からの距離で 中心=明 / 縁=暗 のマスクを作り、脈動量だけ乗算する。
                float dist = length(uv - 0.5);
                float edge = smoothstep(0.2, 0.8, dist); // 0(中心)→1(縁)
                float vigDark = 1.0 - edge;               // 1(中心)→0(縁)
                col *= lerp(1.0, vigDark, saturate(_VignettePulse));

                // --- 状態の層（命火）：低火の恐れ → 色合い → 縁の炎 → 火の粉 の順に重ねる ---
                {
                    float aspect = _ScreenParams.x / _ScreenParams.y;
                    float2 cuv = (uv - 0.5) * float2(aspect, 1.0);
                    float rr = length(cuv);
                    // 低火：色を抜いて暗くし、周りをすぼめる。鼓動で縁がさらに暗く締まり、暗い赤がにじむ。
                    float l2 = dot(col, half3(0.2126, 0.7152, 0.0722));
                    col = lerp(col, l2.xxx, _Dread * 0.6);
                    col *= lerp(1.0, 0.8, _Dread);
                    float vig = smoothstep(0.35, 1.0, rr);
                    col *= 1.0 - vig * _Dread * (0.5 + 0.4 * _DreadPulse);
                    col += half3(0.45, 0.03, 0.02) * vig * _Dread * _DreadPulse * 0.5;
                    // 色合い：掛けて、少しだけ持ち上げる（暗い所まで温かくする）。
                    col = lerp(col, col * _StateTintColor.rgb + _StateTintColor.rgb * 0.025, saturate(_StateTint));
                    // 縁の炎：四辺からの距離に、揺らぐノイズで厚みを付けた帯（燃える縁）。
                    float d = min(min(uv.x, 1.0 - uv.x) * aspect, min(uv.y, 1.0 - uv.y));
                    float ang = atan2(cuv.y, cuv.x);
                    // 縁から内へ伸びる炎の舌：ノイズが「縁からの距離×速さ」を上回る所だけ燃える＝形のある炎（モヤにしない）。
                    float n = VNoise(float2(ang * 11.0, _Time.y * 2.6 - d * 18.0)) * 0.6 + VNoise(float2(ang * 29.0, _Time.y * 4.5 - d * 40.0)) * 0.4;
                    // 時間で内へ舐め込む：向きごとに遅いノイズで「ぐっと伸びる所」が移っていく（止まった額縁にしない）。
                    float surge = VNoise(float2(ang * 3.0, _Time.y * 0.9));
                    float reach = (0.04 + 0.14 * _StateEdge) * (0.6 + 1.1 * surge * surge);
                    float heatK = n - d / reach;                                     // 炎の中の温度（縁ほど高い）
                    float tongue = smoothstep(0.0, 0.25, heatK);
                    float rim = exp(-d / 0.012);                                     // 一番外の細い光
                    // 先は暗く沈んだ色（画面を少し焦がす）、根元ほど指定の色で明るく＝加算のモヤにせず炎の層を出す。
                    float hot = smoothstep(0.15, 0.6, heatK);
                    float k = saturate(_StateEdge * 1.4);
                    col *= 1.0 - tongue * (1.0 - hot) * 0.45 * k;                     // 先端の焦げ
                    col += _StateEdgeColor.rgb * (tongue * hot * 0.75 + rim * 0.4) * k;
                    col += _StateEdgeColor.rgb * float3(0.35, 0.08, 0.04) * tongue * (1.0 - hot) * k; // 先端の暗い赤
                    // 乱れが積もった瞬間の炎の輪：四辺から内へ走る炎の前線（その後ろは一瞬焦げて暗い）。
                    if (_FlameRing > 0.001)
                    {
                        float pr = 1.0 - _FlameRing;
                        float front = pr * 0.34;
                        float wob = (VNoise(float2(ang * 14.0, _Time.y * 6.0)) - 0.5) * 0.05;
                        float band = exp(-pow((d - front + wob) / (0.018 + pr * 0.02), 2.0));
                        float behind = smoothstep(front + 0.02, front - 0.06, d) ;
                        col *= 1.0 - behind * 0.35 * _FlameRing;
                        col += half3(1.6, 0.5, 0.1) * band * _FlameRing * 1.4;
                    }
                    // 縁から中心へ飛び込む火の粉（乱れ）。
                    col += half3(1.3, 0.45, 0.12) * InwardSparks(cuv, aspect) * _EdgeSparks * 1.8;
                    // 火の粉：周り（中央の外）だけ。
                    float sparks = EmberSparks(uv, aspect) * smoothstep(0.28, 0.6, rr) * _ScreenEmbers;
                    col += half3(1.0, 0.55, 0.18) * sparks * 1.6;
                }

                // --- 効果6: 集中線（加算）---
                // 強度0なら 0 を掛けて無加算（素通り）。
                col += _SpeedLinesColor.rgb * (SpeedLinesMask(uv) * _SpeedLines);

                // --- 効果3: フラッシュ（加算）---
                // 最後に加算。Bloom と併用すると発光して映える。強度0なら無加算。
                col += _FlashColor.rgb * _FlashIntensity;

                // --- 効果7: インパクトフレーム（強い一撃の瞬間だけ、黒と白の 2 色＋放射の線）---
                // 時間割（反転の段 → 正位の段 → 普段）は C# の ImpactFrame。ここは 1 コマ分の絵を作るだけ。
                // 強さ 0 なら何もしない（分岐で抜ける＝普段の負荷は増えない）。
                if (_ImpactFrame > 0.001)
                {
                    // 明暗の境目：画面は線形色空間の HDR なので、中間の灰（0.18）付近で黒と白に分ける。
                    // 幅 ±0.04 の smoothstep で境目だけ少しなめらかに（ギザギザの縁を抑える）。
                    float il = dot(col, half3(0.2126, 0.7152, 0.0722));
                    float white = smoothstep(0.14, 0.22, il);
                    // 1 段目は反転（明るい所が黒・暗い所が白）＝いつもの絵と明暗が逆で「何か起きた」と一瞬で分かる。
                    white = lerp(white, 1.0 - white, _ImpactInvert);

                    // 当たった点から放射の線（アニメの集中線を太く・まばらに）。キャラが潰れないよう中心の周りは空ける。
                    float aspect = _ScreenParams.x / _ScreenParams.y;
                    float2 d = (uv - _ImpactCenter) * float2(aspect, 1.0);
                    float r = length(d);
                    float a = atan2(d.y, d.x) / (2.0 * PI) + 0.5;
                    const float CELLS = 90.0;
                    float id = floor(a * CELLS);
                    float f = frac(a * CELLS);
                    // 段が変わると線の並びも変わる（反転と正位で別の絵＝2 コマの作画に見える）。
                    float seed = id + _ImpactInvert * 53.0;
                    // 半分の筋だけ線を引く（Frag の中に放射ブラーの変数 step があり step() が使えないので比較で書く）。
                    float on = Hash11(seed) >= 0.5 ? 1.0 : 0.0;
                    float w = lerp(0.06, 0.3, Hash11(seed * 3.7));                   // 線の太さ（筋の幅に対して）
                    float inner = lerp(0.16, 0.34, Hash11(seed * 9.1));               // 線が始まる半径
                    float lineMask = on * (1.0 - smoothstep(0.0, w, abs(f - 0.5)))
                                   * smoothstep(inner, inner + 0.08, r);
                    // 線は下地の反対の色で引く（白い所に黒い線、黒い所に白い線）＝どこでも見える。
                    white = lerp(white, 1.0 - white, saturate(lineMask));

                    // 黒は UI の墨（#0A0D12）、白は少し温かい紙の白（ARCHEIA の灯の色に寄せる）。線形色で書く。
                    half3 ink = half3(0.003, 0.004, 0.006);
                    half3 paper = half3(1.0, 0.92, 0.80);
                    col = lerp(col, lerp(ink, paper, white), saturate(_ImpactFrame));
                }

                // アルファは元のまま（不透明前提なので実質未使用）。
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    // ポスト用なので影/メタ等のフォールバックは不要。
    Fallback Off
}

// AncientMachine.shader
// -----------------------------------------------------------------------------
// 遺跡の機械兵（雑魚）用のトゥーンシェーダー。体（スキンメッシュ）にも、骨に付けた装甲の部品にも使う。
//
// 【何を描くか】「古代文明が石と青銅で作り、今もシアンの光で動いている兵」
//  ・陰影：地面・草と同じ 2 階調（FieldToonRamp）。影の面は環境光（空色の Trilight）＝世界になじむ。
//  ・石組みの目地：大きなマス目の細い溝（光らない）。装甲が「石のブロックを組んだ物」に見える。
//  ・回路の溝：小さなマスごとに乱数で「横・縦・曲がり角・節点・空白」の図柄を選んで彫る。溝の中は光り、
//    光の脈が一定の向きへ流れる（ボス部屋の光る回路の円盤・オベリスクと同じ“シーカー文明”の意匠）。
//  ・風化：UV のノイズで緑青（青銅の錆）とくすみをまだらに乗せる。新品に見せないのが「遺跡」の要点。
//  ・金属の硬いハイライト（トゥーンの 1 段）と、縁の光（夜でも輪郭が読めるように）。
//  ・輪郭線：裏返した殻を法線方向へ押し出して描く定番の方法（主人公の UTS と同じく線のある絵にそろえる）。
//
// 【なぜ UV で模様を描くか】スキンメッシュの頂点はポーズで動くので、オブジェクト座標やワールド座標で模様を描くと
//  動くたびに模様が体の上を泳ぐ。UV は体に貼り付いているので動いても模様がずれない。
//  体の UV は手足ごとの帯（円筒の展開）なので、溝は手足の向きに沿って走る。部品のメッシュは
//  「1m = 1/_UVMeters」の UV を持たせて（MachineMeshFactory）、体と同じ細かさの模様になるようにしている。
//
// 【顔・核の結晶】_SelfGlow = 1 で全体を光らせる（顔の発光面、胸の核）。
// -----------------------------------------------------------------------------
Shader "Tinker/AncientMachine"
{
    Properties
    {
        [Header(Dissolve)]
        _Dissolve ("Dissolve (撃破の燃え崩れ 0=無傷 1=消滅。普段は 0。MaterialPropertyBlock で駆動)", Range(0, 1)) = 0
        _DissolveEdge ("Dissolve Edge Width (燃える縁の幅)", Range(0.02, 0.4)) = 0.16
        _DissolveScale ("Dissolve Noise Scale (ワールド座標のノイズ密度)", Range(1, 20)) = 7
        [HDR] _DissolveColor ("Dissolve Edge Color (HDR)", Color) = (4, 0.9, 0.2, 1)

        [Header(Base)]
        _BaseColor ("Base Color (素材の色)", Color) = (0.55, 0.47, 0.34, 1)
        [NoScaleOffset] _BumpMap ("Normal Map (任意)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1

        [Header(Weathering)]
        _PatinaColor ("Patina (緑青・苔の色)", Color) = (0.30, 0.46, 0.40, 1)
        _PatinaAmount ("Patina Amount", Range(0, 1)) = 0.45
        _GrimeAmount ("Grime (くすみ)", Range(0, 1)) = 0.35
        _WearScale ("Wear Scale (まだらの細かさ)", Range(1, 60)) = 9

        [Header(Stone Blocks)]
        _BlockScale ("Block Scale (目地のマス数/UV)", Range(0, 20)) = 5
        _BlockLine ("Block Line Width", Range(0, 0.1)) = 0.025
        _BlockDark ("Block Line Darkness", Range(0, 1)) = 0.55

        [Header(Circuit)]
        [HDR] _GlowColor ("Glow Color (光の色)", Color) = (0.2, 1.6, 2.2, 1)
        _CircuitScale ("Circuit Scale (回路の行の数/UV)", Range(1, 80)) = 22
        _PanelScale ("Panel Scale (溝の向きをそろえる区画の数/UV)", Range(0.5, 20)) = 4
        _RunLength ("Run Length (溝 1 本の長さ・行の幅の何倍か)", Range(1, 12)) = 5
        _CircuitDensity ("Circuit Density (図柄のある割合)", Range(0, 1)) = 0.45
        _CircuitWidth ("Circuit Width", Range(0.02, 0.3)) = 0.09
        _CircuitGlow ("Circuit Glow", Range(0, 4)) = 1.2
        _PulseSpeed ("Pulse Speed", Range(0, 4)) = 0.6
        _PulseStrength ("Pulse Strength", Range(0, 6)) = 2.5
        _SelfGlow ("Self Glow (1 = 全面発光：顔・核)", Range(0, 1)) = 0

        [Header(Toon Lighting)]
        _RampThreshold ("Ramp Threshold", Range(0, 1)) = 0.3
        _RampSoftness ("Ramp Softness", Range(0.001, 0.5)) = 0.05
        _ShadowBoost ("Shadow Brightness (環境光の倍率)", Range(0, 3)) = 1.3
        _ShadowFloor ("Shadow Floor (影の面の最低の明るさ)", Range(0, 1)) = 0.3
        _SpecStrength ("Metal Highlight", Range(0, 2)) = 0.35
        _Gloss ("Highlight Tightness", Range(4, 256)) = 48
        _RimStrength ("Rim Glow", Range(0, 2)) = 0.35
        _RimPower ("Rim Power", Range(0.5, 8)) = 3

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.05, 0.05, 0.06, 1)
        _OutlineWidth ("Outline Width (画面の割合)", Range(0, 0.01)) = 0.0025
        [Toggle] _OutlineUseTangent ("Outline Uses Tangent (部品：滑らかな法線を tangent に格納)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // SRP Batcher 対応のため、全パスで同じ CBUFFER を宣言する。
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _BumpScale;
            float4 _PatinaColor;
            float _PatinaAmount, _GrimeAmount, _WearScale;
            float _BlockScale, _BlockLine, _BlockDark;
            float4 _GlowColor;
            float _CircuitScale, _PanelScale, _RunLength, _CircuitDensity, _CircuitWidth, _CircuitGlow, _PulseSpeed, _PulseStrength, _SelfGlow;
            float _RampThreshold, _RampSoftness, _ShadowBoost, _ShadowFloor, _SpecStrength, _Gloss, _RimStrength, _RimPower;
            float4 _OutlineColor;
            float _OutlineWidth, _OutlineUseTangent;
            float _Dissolve, _DissolveEdge, _DissolveScale;
            float4 _DissolveColor;
        CBUFFER_END

        // ---- 撃破の燃え崩れ（ディゾルブ）共通処理 --------------------------------------------------
        // 【方式】ワールド座標の 3D バリューノイズ v(0..1) がしきい値より低い所を clip で消し、しきい値のすぐ上の細い帯を
        // 「燃える縁」として光らせる。_Dissolve は通常 0（無傷）で、撃破時だけ GruntView が MaterialPropertyBlock で 0→1 にする
        // （マテリアルを複製しない＝SRP Batcher を壊すのは燃えている個体だけ）。出現は 1→0 の逆再生（縁はシアン）。
        // 【なぜワールド座標か】ShadowCaster / DepthOnly など UV を持たないパスでも同じ式で同じ穴を開けられる（影も一緒に崩れる）。
        // 倒れた体は静止しているので、ワールド座標でも模様が泳がない。
        float DsHash(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }
        float DsNoise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(lerp(DsHash(i + float3(0,0,0)), DsHash(i + float3(1,0,0)), f.x), lerp(DsHash(i + float3(0,1,0)), DsHash(i + float3(1,1,0)), f.x), f.y);
            float b = lerp(lerp(DsHash(i + float3(0,0,1)), DsHash(i + float3(1,0,1)), f.x), lerp(DsHash(i + float3(0,1,1)), DsHash(i + float3(1,1,1)), f.x), f.y);
            return lerp(a, b, f.z);
        }
        // 戻り値＝燃える縁の強さ 0..1（縁の帯の中だけ >0）。しきい値より下のピクセルは clip で消す。_Dissolve<=0 なら何もしない。
        float DissolveEdge(float3 positionWS)
        {
            if (_Dissolve <= 0.001) return 0.0;
            float v = DsNoise(positionWS * _DissolveScale) * 0.62 + DsNoise(positionWS * _DissolveScale * 2.7) * 0.38;
            v = saturate((v - 0.2) / 0.6); // ノイズは中央に偏るので 0..1 に伸ばす（偏ると 0.5 付近で一気に消える）
            float low = _Dissolve * (1.0 + _DissolveEdge) - _DissolveEdge;
            clip(v - low);
            return saturate(1.0 - (v - low) / _DissolveEdge);
        }
        ENDHLSL

        // ---------------------------------------------------------------- 描画パス
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FieldCommon.hlsl"

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
            };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                o.positionHCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.tangentWS = float4(TransformObjectToWorldDir(IN.tangentOS.xyz), IN.tangentOS.w * GetOddNegativeScale());
                o.uv = IN.uv;
                o.fogFactor = ComputeFogFactor(o.positionHCS.z);
                return o;
            }

            // 線（中心軸からの距離 d が幅 w 以内）を、画面上の 1 ピクセル程度でぼかして描く（ギザギザ防止）。
            float LineMask(float d, float w, float aa)
            {
                return 1.0 - smoothstep(w - aa, w + aa, d);
            }

            // 回路の溝（シーカー文明の刻線風）。戻り値 x = 溝の線、y = 端子（線の両端の丸い輪）。
            // 【作り方】
            //  ・UV を大きな区画（_PanelScale）に分け、区画ごとに溝の向き（横か縦）を乱数で決める＝区画ごとに流れがそろう。
            //  ・区画の中は細い「行」に分け、行ごとに溝があるかを乱数で決める（_CircuitDensity の割合）。
            //  ・溝は行に沿って長さ _RunLength マス分ずつの区切りで、区切りごとに有無を決める（長い線と切れ目）。
            //    線は区切りの両端を少し残して止め、そこに端子の輪を描く。
            // 以前はマスごとに独立に図柄を選んでいたが、短い線と点が散らばってモールス信号のように見えたのでこの形にした。
            float2 Circuit(float2 uv, out float cellRand)
            {
                // 区画ごとの向き：半分の区画は UV を入れ替えて縦向きの溝にする。
                float2 panel = floor(uv * _PanelScale);
                float orient = FieldHash21(panel + 3.1);
                float2 q = orient > 0.5 ? uv.yx : uv;

                float2 p = q * _CircuitScale;       // x = 溝の流れる向き、y = 行
                float row = floor(p.y);
                float rowRand = FieldHash21(float2(row, panel.x * 7.0 + panel.y * 13.0));
                cellRand = rowRand;
                float2 aa2 = fwidth(p);
                float aa = max(aa2.x, aa2.y) * 0.75;
                float w = _CircuitWidth;
                if (rowRand > _CircuitDensity) return 0;

                // 区切り（行ごとに開始位置をずらす＝縦にそろった切れ目の縞にならない）。
                float runX = p.x / _RunLength + rowRand * 7.3;
                float seg = floor(runX);
                float segRand = FieldHash21(float2(seg, row + 57.0));
                if (segRand > 0.72) return 0;        // 途切れ

                float fx = frac(runX);               // 区切りの中の位置 0..1
                float fy = frac(p.y) - 0.5;          // 行の中心からの距離
                const float pad = 0.1;               // 端子の位置（区切りの両端から）
                // 線：端子の内側だけ（行の中心を通る）。
                float inside = step(pad, fx) * step(fx, 1.0 - pad);
                float lines = LineMask(abs(fy), w, aa) * inside;
                // 端子：線の両端の輪（区切りの長さ方向はマス単位に直して距離を測る）。
                float dx0 = (fx - pad) * _RunLength;
                float dx1 = (fx - (1.0 - pad)) * _RunLength;
                float d = min(length(float2(dx0, fy)), length(float2(dx1, fy)));
                float ring = LineMask(d, w * 2.6, aa) * (1.0 - LineMask(d, w * 1.2, aa));
                // 輪の中は線を消す（輪の中心を線が突き抜けないように）。
                lines *= 1.0 - LineMask(d, w * 2.6, aa);
                return float2(lines, ring);
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                // --- 法線（任意の法線マップ）---
                float3 n = normalize(IN.normalWS);
                float3 t = normalize(IN.tangentWS.xyz - n * dot(IN.tangentWS.xyz, n));
                float3 b = cross(n, t) * IN.tangentWS.w;
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                n = normalize(nTS.x * t + nTS.y * b + nTS.z * n);

                // --- 素材の色＋風化 ---
                float3 albedo = _BaseColor.rgb;
                float wear = FieldFbm(uv * _WearScale, 4);
                float patina = smoothstep(0.44, 0.64, wear) * _PatinaAmount;       // 緑青はまだらに濃い所だけ
                albedo = lerp(albedo, _PatinaColor.rgb, patina);
                float grime = FieldFbm(uv * _WearScale * 0.35 + 17.3, 3);
                albedo *= 1.0 - _GrimeAmount * smoothstep(0.35, 0.8, grime);       // 大きなくすみ

                // --- 石組みの目地（光らない細い溝）---
                if (_BlockScale > 0)
                {
                    // 行ごとに半マスずらす＝レンガ積み。まっすぐな格子より「組んだ石」に見える。
                    float2 bp = uv * _BlockScale;
                    bp.x += step(0.5, frac(floor(bp.y) * 0.5)) * 0.5;
                    float2 bf = abs(frac(bp) - 0.5);
                    float2 baa = fwidth(bp);
                    float edge = 0.5 - _BlockLine;
                    float block = max(smoothstep(edge - baa.x, edge + baa.x, bf.x), smoothstep(edge - baa.y, edge + baa.y, bf.y));
                    albedo *= 1.0 - block * _BlockDark;
                }

                // --- 回路の溝 ---
                float cellRand;
                float2 circuit = Circuit(uv, cellRand);
                float groove = saturate(circuit.x + circuit.y);
                albedo *= 1.0 - groove * 0.5; // 溝の縁は暗い（彫り込み）。中身の光は下で足す

                // --- トゥーン陰影 ---
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(n, mainLight.direction));
                float lit = FieldToonRamp(ndl * mainLight.shadowAttenuation, _RampThreshold, _RampSoftness);
                // 影の面＝環境光（空色）＋最低の明るさ。夜は環境光がほぼ黒で、素材の色が見えなくなったため床を設ける
                // （キャラのトゥーンでよくある「影色は素材色の何割か」の考え方）。
                float3 ambient = SampleSH(n) * _ShadowBoost + _ShadowFloor;
                float3 color = albedo * (ambient + mainLight.color * lit);

                // 金属の硬いハイライト（トゥーンなので段差 1 つ）。日向だけ。
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = step(0.5, pow(saturate(dot(n, halfDir)), _Gloss));
                color += mainLight.color * spec * lit * _SpecStrength * (1.0 - patina); // 緑青の所は光らない

                // --- 発光 ---
                // 光の脈：UV の v 方向へ流れる帯。マスごとに位相をずらして、全部が同時に光らないように。
                float pulse = pow(1.0 - frac(uv.y * 1.5 - _Time.y * _PulseSpeed + cellRand * 0.35), 8.0);
                float glow = groove * _CircuitGlow * (0.45 + pulse * _PulseStrength);
                // 縁の光（視線と面が平行な所ほど光る）。夜のフィールドでも輪郭が読める。
                float rim = pow(1.0 - saturate(dot(n, viewDir)), _RimPower) * _RimStrength;
                float3 emission = _GlowColor.rgb * (glow + rim * 0.5);

                // 全面発光（顔・核）。素材の色は消して光の色に置き換える。
                color = lerp(color, _GlowColor.rgb, _SelfGlow);
                color += emission * (1.0 - _SelfGlow);

                // 撃破の燃え崩れ：縁に近いほど焦げて暗くなり、縁そのものは HDR の赤橙（出現時はシアン）で光る。
                float burn = DissolveEdge(IN.positionWS);
                color = lerp(color, color * 0.12, saturate(burn * 1.6));
                color += _DissolveColor.rgb * burn * burn * 1.4;

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 輪郭線
        // 裏面だけを、法線方向へ少し押し出して暗い色で描く（手前の本体に隠れず、外側にはみ出た分だけが線になる）。
        // 押し出し量はクリップ空間で w を掛ける＝距離によらず画面上でほぼ同じ太さの線になる。
        // URP は LightMode "SRPDefaultUnlit" のパスも描画するので、描画パスと別に 1 回描かれる。
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; };
            struct Varyings { float4 positionHCS : SV_POSITION; float fogFactor : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                // 部品（角の立った箱）は面ごとに法線が分かれていて、そのまま押し出すと角で線が割れる。
                // MachineMeshFactory が滑らかにした法線を tangent に入れてあるので、部品はそちらを使う。
                float3 nOS = _OutlineUseTangent > 0.5 ? IN.tangentOS.xyz : IN.normalOS;
                float4 pos = TransformObjectToHClip(IN.positionOS.xyz);
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(nOS));
                float2 offset = normalize(nCS.xy + 1e-5);
                // 画面の縦横比で割って、横長の画面でも線の太さを縦横でそろえる。
                offset.x *= _ScreenParams.y / _ScreenParams.x;
                pos.xy += offset * _OutlineWidth * pos.w * 2.0;
                o.positionHCS = pos;
                o.fogFactor = ComputeFogFactor(pos.z);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                if (_OutlineWidth <= 0) discard;
                DissolveEdge(IN.positionWS); // 燃え崩れで消えた所は輪郭線も一緒に消す
                return half4(MixFog(_OutlineColor.rgb, IN.fogFactor), 1.0);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 影を落とすパス
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.positionWS = positionWS;
                o.positionHCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionHCS.z = min(o.positionHCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionHCS.z = max(o.positionHCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }

            half4 frag (Varyings IN) : SV_Target { DissolveEdge(IN.positionWS); return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 深度だけを書くパス
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                return o;
            }

            half frag (Varyings IN) : SV_Target { DissolveEdge(IN.positionWS); return IN.positionHCS.z; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- 深度＋法線のパス
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert (Attributes IN)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                o.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                return o;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                DissolveEdge(IN.positionWS);
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

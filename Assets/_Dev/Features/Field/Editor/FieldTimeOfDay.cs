using TinkerTinker.Field;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.Field.EditorTools
{
    /// <summary>
    /// フィールドの時間帯（昼 / 黄昏 / 夜）を切り替えるエディタツール。メニュー <c>Tinker/Field/Time Of Day/...</c>。
    ///
    /// 【何を変えるか】時間帯の見た目は 1 か所だけ変えても成立しない。次をセットで切り替える：
    ///  ・太陽（Directional Light）の高さ・向き・色・強さ
    ///  ・空（ToonSky マテリアル）の天頂・地平線・地面・太陽・雲の色
    ///    → SkyAtmosphere がフォグ色（＝地平線色）と環境光（空の 3 色）を自動で追従させる
    ///  ・フォグの濃さと、環境光の強さ（SkyAtmosphere）
    ///  ・ポスト処理（ホワイトバランス・彩度・露出・Bloom）
    ///  ・場の反射（Reflection Probe）：金属の映り込みを今の空と地面から焼き直す
    ///
    /// 【黄昏で敵が馴染む理由】ボス（Sci-Fi Dragon）は金属質のリアル寄りマテリアルで、昼の白く強い光の下では
    /// 質感が浮く。低い橙色の太陽・暗めで青紫寄りの影・橙色のフォグで全体の色が 1 つの色調にまとまり、
    /// さらに金属へ夕焼けの空が映り込むと、トゥーン調の世界と同じ光の中にいるように見える。
    ///
    /// 数値はこのファイルの <see cref="Preset"/> で調整する（サンドボックスなので ScriptableObject 化はしていない）。
    /// </summary>
    public static class FieldTimeOfDay
    {
        /// <summary>時間帯 1 つぶんの見た目の設定。</summary>
        struct Preset
        {
            public Vector3 SunEuler;        // 太陽の向き（x=高さ[度], y=方位[度]）
            public Color SunColor;
            public float SunIntensity;
            public float ShadowStrength;

            public Color Zenith, Horizon, Ground;
            public Color SkySun;            // 空に描く太陽（HDR）
            public float SunSize;           // 太陽の円盤の大きさ（1 - cos 半径。0.0015 ≒ 半径 3°）
            public float SunGlow, SunGlowPower, HorizonWarmth;
            public Color CloudLit, CloudShadow;
            public float CloudCoverage;

            public float FogDensity, FogColorScale, AmbientIntensity;

            public float Temperature, Tint, Saturation, PostExposure, Contrast, BloomIntensity;

            // トゥーン陰影のしきい値（地面・草）。光の当たり具合(N・L)がこれを超えると「日向」に塗る。
            // 太陽が低いと平らな地面の N・L は sin(太陽の高さ) しかない（16° なら 0.28）。昼と同じ 0.35 のままだと
            // 草原全体が影側に塗られて真っ暗になる（実際に起きた）ので、低い太陽では下げる。
            public float RampThreshold;
        }

        /// <summary>昼（元の設定）。</summary>
        static readonly Preset Day = new Preset
        {
            SunEuler = new Vector3(38f, 320f, 0f),
            SunColor = new Color(1f, 0.93f, 0.82f),
            SunIntensity = 1.25f,
            ShadowStrength = 0.85f,
            Zenith = new Color(0.26f, 0.50f, 0.86f),
            Horizon = new Color(0.74f, 0.86f, 0.95f),
            Ground = new Color(0.60f, 0.66f, 0.66f),
            SkySun = new Color(1.6f, 1.45f, 1.2f),
            SunSize = 0.0015f,
            SunGlow = 0.6f, SunGlowPower = 10f, HorizonWarmth = 0.35f,
            CloudLit = Color.white,
            CloudShadow = new Color(0.72f, 0.80f, 0.92f),
            CloudCoverage = 0.45f,
            FogDensity = 0.0045f, FogColorScale = 1f, AmbientIntensity = 1f,
            Temperature = 0f, Tint = 0f, Saturation = 12f, PostExposure = 0.15f, Contrast = 5f, BloomIntensity = 1f,
            RampThreshold = 0.35f,
        };

        /// <summary>
        /// 黄昏。太陽を地平線近く（高さ 16°）に下げ、ボスのいる奥（+Z）寄りの斜め後ろから当てる。
        /// 逆光気味にするとボスの輪郭が光ってシルエットが立ち、プレイヤーの手前には長い影が伸びる。
        /// </summary>
        static readonly Preset Dusk = new Preset
        {
            SunEuler = new Vector3(16f, 205f, 0f),
            SunColor = new Color(1f, 0.60f, 0.34f),      // 橙
            SunIntensity = 1.15f,
            ShadowStrength = 0.9f,
            Zenith = new Color(0.17f, 0.20f, 0.42f),     // 藍
            Horizon = new Color(0.98f, 0.58f, 0.36f),    // 橙
            Ground = new Color(0.33f, 0.27f, 0.32f),     // 紫がかった暗色（地平線より下・環境光の照り返し）
            SkySun = new Color(2.4f, 1.2f, 0.5f),
            SunSize = 0.002f,                            // 夕日は少し大きく見せる（地平線近くの太陽の錯視）
            // にじみは強さを控えめ・範囲を狭く（広いと Bloom と重なって画面の一角が白飛びする）。
            SunGlow = 0.7f, SunGlowPower = 14f, HorizonWarmth = 0.9f,
            CloudLit = new Color(1f, 0.70f, 0.52f),      // 夕日に染まる雲
            CloudShadow = new Color(0.42f, 0.36f, 0.52f),
            CloudCoverage = 0.5f,
            FogDensity = 0.006f, FogColorScale = 0.85f,  // 橙のフォグを少し暗めに（遠景が締まる）
            AmbientIntensity = 0.95f,                    // 影側は空の藍色寄り（暗くしすぎると画面が沈む）
            Temperature = 18f, Tint = 4f, Saturation = 8f, PostExposure = 0.25f, Contrast = 10f, BloomIntensity = 1.6f,
            RampThreshold = 0.12f,                       // sin(16°)=0.28 > 0.12 → 平らな草原は夕日で照らされる
        };

        /// <summary>
        /// 夜（宵）。日が沈んだ直後：空は濃い藍、地平線にだけ夕焼けの名残（紫〜くすんだ橙）が残る。
        /// 光源は太陽ではなく月（青白く弱い光、高さ 35°）。空に描く「太陽」は小さく白い月の円盤にする。
        /// 【狙い】暗くすると遺跡のシアンの光・剣閃・稲妻など自発光の物が際立つ（Bloom を強めに）。
        /// ただし真っ暗にはしない（トゥーンの陰影が読めなくなる）：環境光は空の藍を 0.8 倍、露出を少し上げて補う。
        /// 月の高さ 35° の N・L は 0.57 なので、陰影のしきい値 0.25 で平らな草原は月明かりの側に塗られる。
        /// </summary>
        static readonly Preset Night = new Preset
        {
            SunEuler = new Vector3(35f, 205f, 0f),       // 黄昏と同じ方位（ボスの斜め後ろ）から月明かり
            SunColor = new Color(0.62f, 0.72f, 1f),      // 青白い月明かり
            SunIntensity = 0.55f,
            ShadowStrength = 0.75f,
            Zenith = new Color(0.025f, 0.04f, 0.11f),    // 濃い藍
            Horizon = new Color(0.24f, 0.20f, 0.36f),    // 紫がかった地平線（夕焼けの名残）
            Ground = new Color(0.07f, 0.07f, 0.12f),
            SkySun = new Color(1.5f, 1.6f, 1.9f),        // 月（白く少し青い）
            SunSize = 0.0007f,                           // 月は太陽より小さく
            SunGlow = 0.12f, SunGlowPower = 80f, HorizonWarmth = 0.35f, // 月のにじみはごく狭く（0.35/24 だと空の上半分が白くかすんだ）、地平線に少しだけ暖色
            CloudLit = new Color(0.34f, 0.38f, 0.55f),   // 月に照らされた雲
            CloudShadow = new Color(0.08f, 0.09f, 0.16f),
            CloudCoverage = 0.4f,
            FogDensity = 0.0075f, FogColorScale = 0.75f, // 紫の夜霧で遠景を沈める
            AmbientIntensity = 0.65f,
            // 草の緑が昼の色のまま鮮やかに見えたので、彩度を落として青寄りに、露出も控えめに。
            Temperature = -22f, Tint = 6f, Saturation = -18f, PostExposure = 0.2f, Contrast = 14f, BloomIntensity = 2.4f,
            RampThreshold = 0.25f,
        };

        [MenuItem("Tinker/Field/Time Of Day/Night (夜)")]
        static void ApplyNight() => Apply(Night, "夜");

        [MenuItem("Tinker/Field/Time Of Day/Dusk (黄昏)")]
        static void ApplyDusk() => Apply(Dusk, "黄昏");

        [MenuItem("Tinker/Field/Time Of Day/Day (昼)")]
        static void ApplyDay() => Apply(Day, "昼");

        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        static readonly int SkySunId = Shader.PropertyToID("_SunColor");
        static readonly int SunSizeId = Shader.PropertyToID("_SunSize");
        static readonly int SunGlowId = Shader.PropertyToID("_SunGlow");
        static readonly int SunGlowPowerId = Shader.PropertyToID("_SunGlowPower");
        static readonly int HorizonWarmthId = Shader.PropertyToID("_HorizonWarmth");
        static readonly int CloudLitId = Shader.PropertyToID("_CloudColor");
        static readonly int CloudShadowId = Shader.PropertyToID("_CloudShadowColor");
        static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");

        static void Apply(in Preset p, string label)
        {
            // --- 太陽 ---
            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                Undo.RecordObject(sun.transform, "Time Of Day");
                Undo.RecordObject(sun, "Time Of Day");
                sun.transform.rotation = Quaternion.Euler(p.SunEuler);
                sun.color = p.SunColor;
                sun.intensity = p.SunIntensity;
                sun.shadowStrength = p.ShadowStrength;
            }

            // --- 空（マテリアルアセットを書き換える） ---
            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasColor(ZenithId))
            {
                Undo.RecordObject(sky, "Time Of Day");
                sky.SetColor(ZenithId, p.Zenith);
                sky.SetColor(HorizonId, p.Horizon);
                sky.SetColor(GroundId, p.Ground);
                sky.SetColor(SkySunId, p.SkySun);
                sky.SetFloat(SunSizeId, p.SunSize);
                sky.SetFloat(SunGlowId, p.SunGlow);
                sky.SetFloat(SunGlowPowerId, p.SunGlowPower);
                sky.SetFloat(HorizonWarmthId, p.HorizonWarmth);
                sky.SetColor(CloudLitId, p.CloudLit);
                sky.SetColor(CloudShadowId, p.CloudShadow);
                sky.SetFloat(CloudCoverageId, p.CloudCoverage);
                EditorUtility.SetDirty(sky);
            }

            // --- フォグと環境光（SkyAtmosphere の設定を書き換える。色は空から自動追従） ---
            var atmosphere = Object.FindFirstObjectByType<SkyAtmosphere>();
            if (atmosphere != null)
            {
                var so = new SerializedObject(atmosphere);
                so.FindProperty("_fogDensity").floatValue = p.FogDensity;
                so.FindProperty("_fogColorScale").floatValue = p.FogColorScale;
                so.FindProperty("_ambientIntensity").floatValue = p.AmbientIntensity;
                so.ApplyModifiedProperties(); // OnValidate が走り、フォグ色・環境光が即時に反映される
            }

            // --- 地面と草のトゥーン陰影のしきい値 ---
            ApplyRampThreshold(p.RampThreshold);

            // --- ポスト処理（シーンの Global Volume のプロファイル） ---
            ApplyPost(p);

            // --- 場の反射 ---
            EnsureReflectionProbe();

            EditorSceneManager.MarkAllScenesDirty();
            AssetDatabase.SaveAssets();
            Debug.Log($"[FieldTimeOfDay] 時間帯を「{label}」にしました。シーンを保存してください。");
        }

        static readonly int RampThresholdId = Shader.PropertyToID("_RampThreshold");

        /// <summary>地形（ToonTerrain）と草（ToonGrass）のマテリアルに陰影のしきい値を書く。</summary>
        static void ApplyRampThreshold(float threshold)
        {
            var terrain = Object.FindFirstObjectByType<Terrain>();
            SetFloat(terrain != null ? terrain.materialTemplate : null, RampThresholdId, threshold);

            var grass = Object.FindFirstObjectByType<GrassField>();
            if (grass != null)
            {
                var mat = new SerializedObject(grass).FindProperty("_material").objectReferenceValue as Material;
                SetFloat(mat, RampThresholdId, threshold);
            }
        }

        static void SetFloat(Material mat, int id, float value)
        {
            if (mat == null || !mat.HasFloat(id)) return;
            Undo.RecordObject(mat, "Time Of Day");
            mat.SetFloat(id, value);
            EditorUtility.SetDirty(mat);
        }

        static void ApplyPost(in Preset p)
        {
            foreach (var volume in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                // CombatFxConfig が実行時に作るランタイム Volume ではなく、アセットのプロファイルを持つ Global Volume だけ。
                if (!volume.isGlobal || volume.sharedProfile == null || !AssetDatabase.Contains(volume.sharedProfile)) continue;
                // 「Look」で始まる名前の Volume は手作業で仕上げた最終グレーディング（光と色の仕上げ 2026-11-15）。
                // 時間帯のプリセットで上書きしない（下の Global Volume の上に優先度を重ねて使う）。
                if (volume.name.StartsWith("Look")) continue;
                VolumeProfile profile = volume.sharedProfile;
                Undo.RecordObject(profile, "Time Of Day");

                if (!profile.TryGet(out WhiteBalance wb)) wb = profile.Add<WhiteBalance>(true);
                wb.temperature.overrideState = true; wb.temperature.value = p.Temperature;
                wb.tint.overrideState = true; wb.tint.value = p.Tint;

                if (!profile.TryGet(out ColorAdjustments ca)) ca = profile.Add<ColorAdjustments>(true);
                ca.saturation.overrideState = true; ca.saturation.value = p.Saturation;
                ca.postExposure.overrideState = true; ca.postExposure.value = p.PostExposure;
                ca.contrast.overrideState = true; ca.contrast.value = p.Contrast;

                if (profile.TryGet(out Bloom bloom))
                {
                    bloom.intensity.overrideState = true;
                    bloom.intensity.value = p.BloomIntensity;
                }

                EditorUtility.SetDirty(profile);
                // 使っているプロファイル内のコンポーネント（サブアセット）も保存対象にする。
                foreach (var component in profile.components) EditorUtility.SetDirty(component);
            }
        }

        /// <summary>
        /// 闘技場の中央に Reflection Probe（リアルタイム・起動時に 1 回撮影）を置く。
        /// 金属のマテリアルはこのプローブに映った「今の空と地面」を反射するので、時間帯を変えても映り込みが追従する。
        /// 毎フレーム撮り直すと重いので起動時の 1 回（OnAwake）だけ。
        /// </summary>
        static void EnsureReflectionProbe()
        {
            const string name = "FieldReflectionProbe";
            var probe = Object.FindFirstObjectByType<ReflectionProbe>();
            if (probe == null)
            {
                var go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Time Of Day");
                go.transform.position = new Vector3(0f, 3f, 10f); // 闘技場の中央付近・ボスの胸くらいの高さ
                probe = go.AddComponent<ReflectionProbe>();
            }
            Undo.RecordObject(probe, "Time Of Day");
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.size = new Vector3(120f, 40f, 120f);   // 闘技場とその周り全体
            probe.resolution = 128;                        // 反射はぼやけていてよい（トゥーン寄りの世界なので軽さ優先）
            probe.intensity = 1f;
            probe.RenderProbe();                           // 編集中もすぐ見た目を確認できるよう、今 1 回撮る
        }
    }
}

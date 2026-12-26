using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 灯守の見た目を「フィギュアっぽい Unlit」から「アニメ調 3D ゲームのトゥーン」へ替える（メニュー：Tinker/Animation/Apply Tomoshibi Toon Look）。
///
/// 設計の意図：
/// - シェーダーは UTS（Unity Toon Shader 0.11、CombatGirls パック同梱、シェーダー名 "Toon"）。WorldBible の「シェーダーは UTS（2 階調トゥーン）」に従い、
///   新しいパッケージ（UniVRM / MToon）は入れない。
/// - 原本は残す：外部の VRM・テクスチャ・仮の Unlit 材質（Textures/Tomoshibi_*.mat）は書き換えない。
///   トゥーン材質は Look/ に別に作り、検証用 Prefab（Tomoshibi_Trial.prefab）の割り当てだけを替える。
///   検証シーンは TomoshibiPlayTestBuilder が毎回 Dev からコピーし直すので、材質は Prefab 側に入れておけば作り直しても消えない。
/// - UTS の材質は CombatGirls の Body.mat を複製して作る。スクリプトで new Material すると、インスペクターが付けるキーワード
///   （_OUTLINE_NML・_EMISSIVE_SIMPLE など）が付かず、輪郭線や発光が出ないため。
/// - テクスチャには影・光沢が焼き込まれている（金属のツヤ、布のしわの陰、髪のツヤ）。そこへ強い陰を重ねると「二重の影」で立体の模型に見える。
///   そこで：陰は 2 階調でくっきり・薄く（1 段目の陰色は明るめ）、光の色は掛けない（夜でも主人公の明るさを保つ＝WorldBible「乱戦で見失わない」）。
/// - 何度実行しても同じ結果になる（材質は上書き、Prefab の割り当ては名前で引き直す）。
/// </summary>
public static class TomoshibiLookSetup
{
    const string Folder = "Assets/_Dev/Features/Tomoshibi";
    const string Look = Folder + "/Look";
    const string TrialPrefab = Folder + "/Tomoshibi_Trial.prefab";
    const string UtsTemplate = "Assets/ThirdParty/CombatGirlsCharacterPack/CombatGirl_Shield/Materials/Body/Body.mat";
    const string DevBloomProfile = "Assets/_Dev/Scenes/Dev/Global Volume Profile.asset";

    // 琥珀（灯守の光の色）。WorldBible：琥珀＝光る所、赤とシアンは使わない。
    static readonly Color Amber = new Color(1f, 0.55f, 0.15f);

    [MenuItem("Tinker/Animation/Apply Tomoshibi Toon Look")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play を止めてから実行してください。");
        ConfigureTextures();
        var toon = new Dictionary<string, Material>
        {
            { "Tomoshibi_head",       BuildToon("head") },
            { "Tomoshibi_hair",       BuildToon("hair") },
            { "Tomoshibi_upper_body", BuildToon("upper_body") },
            { "Tomoshibi_lower_body", BuildToon("lower_body") },
        };
        var lantern = BuildLanternMaterials();
        AssignToPrefab(toon, lantern);
        AssetDatabase.SaveAssets();
        Debug.Log("[TomoshibiLook] トゥーン材質を Prefab に当てました。検証シーンは Tinker/Animation/Build Tomoshibi Play Test で作り直してください。");
    }

    // ---------------------------------------------------------------- テクスチャの読み込み設定

    /// <summary>
    /// マスク（金・発光）は色ではなく「量」なので sRGB を切る（ガンマ補正で中間の値がずれないように）。
    /// MatCap は色なので sRGB のまま、端のにじみを防ぐため Clamp。発光マップは色なので sRGB。
    /// </summary>
    static void ConfigureTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Look }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool isMask = path.EndsWith("_GoldMask.png", StringComparison.Ordinal);
            bool isMatCap = path.Contains("MatCap");
            bool changed = false;
            if (imp.sRGBTexture == isMask) { imp.sRGBTexture = !isMask; changed = true; }
            var wrap = isMatCap ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (imp.wrapMode != wrap) { imp.wrapMode = wrap; changed = true; }
            if (isMask && imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; changed = true; } // マスクは 1024 で十分（容量を節約）
            if (changed) imp.SaveAndReimport();
        }
    }

    static Texture2D Tex(string path)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (t == null) throw new InvalidOperationException("テクスチャがありません: " + path);
        return t;
    }

    // ---------------------------------------------------------------- 体の 4 枚（UTS）

    static Material BuildToon(string part)
    {
        var path = Look + "/Tomoshibi_Toon_" + part + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var template = AssetDatabase.LoadAssetAtPath<Material>(UtsTemplate);
        if (template == null) throw new InvalidOperationException("UTS の手本の材質がありません: " + UtsTemplate);
        if (mat == null)
        {
            mat = new Material(template);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = template.shader;
            mat.CopyPropertiesFromMaterial(template); // 毎回、手本から作り直す（前回の値が残って結果がぶれないように）
        }
        mat.shaderKeywords = template.shaderKeywords;

        var baseTex = Tex(Folder + "/Textures/" + part + "_basecolor.jpg");
        var goldMask = Tex(Look + "/Tomoshibi_" + part + "_GoldMask.png");
        var matCap = Tex(Look + "/Tomoshibi_GoldMatCap.png");

        // --- 基本の色：テクスチャをそのまま使い、陰もテクスチャから作る（陰用の別の絵は無いので）。
        foreach (var name in new[] { "_MainTex", "_BaseMap", "_1st_ShadeMap", "_2nd_ShadeMap" }) mat.SetTexture(name, baseTex);
        foreach (var name in new[] { "_ClippingMask", "_ShadingGradeMap", "_Set_1st_ShadePosition", "_Set_2nd_ShadePosition", "_NormalMap", "_HighColor_Tex", "_Set_RimLightMask", "_NormalMapForMatCap", "_OutlineTex", "_Outline_Sampler", "_BakedNormal", "_AngelRing_Sampler" })
            if (mat.HasProperty(name)) mat.SetTexture(name, null);
        mat.SetFloat("_utsTechnique", 0);        // DoubleShadeWithFeather：明・1 段目の陰・2 段目の陰の 3 色
        mat.SetFloat("_Use_BaseAs1st", 1);
        mat.SetFloat("_Use_1stAs2nd", 1);
        // 白は 0.95 に抑える：Bloom の閾値（1 以上が光る）に白い服が届かないようにし、光るのは宝石とランタンだけにする。
        mat.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.95f, 1f));

        // --- 光の色を掛けない：夜の青白い月光（0.55）を掛けると主人公が暗く青く沈み、暗い敵の中で見失う。
        //     陰の向きは太陽の向きに従うので、立体感は残る。点光源（導きの灯など）は UTS が足し込むので暖かい光は乗る。
        foreach (var name in new[] { "_Is_LightColor_Base", "_Is_LightColor_1st_Shade", "_Is_LightColor_2nd_Shade", "_Is_LightColor_HighColor", "_Is_LightColor_RimLight", "_Is_LightColor_Ap_RimLight", "_Is_LightColor_MatCap", "_Is_LightColor_Outline" })
            mat.SetFloat(name, 0);
        mat.SetFloat("_GI_Intensity", 0);         // 環境光は足さない（夜の環境光は青紫で、白銀の服が濁る）
        mat.SetFloat("_Unlit_Intensity", 1);

        // --- 陰（2 階調）：境目はくっきり（Feather 小）。陰色は明るめ＝焼き込みの陰と重なっても黒ずまない。
        //     値の根拠：halfLambert（0〜1）で 0.5 未満が陰。Feather 0.03 ≒ 境目の幅が数ピクセル。
        mat.SetFloat("_BaseColor_Step", 0.5f);  mat.SetFloat("_1st_ShadeColor_Step", 0.5f);
        mat.SetFloat("_BaseShade_Feather", 0.03f); mat.SetFloat("_1st_ShadeColor_Feather", 0.03f);
        mat.SetFloat("_ShadeColor_Step", 0.18f); mat.SetFloat("_2nd_ShadeColor_Step", 0.18f);
        mat.SetFloat("_1st2nd_Shades_Feather", 0.06f); mat.SetFloat("_2nd_ShadeColor_Feather", 0.06f);
        // 陰色：白い服の陰は少し温かい灰紫（灰＝WorldBible の配色の 2 割）。肌も同じ材質に入っているので、赤すぎない暖色にする。
        mat.SetColor("_1st_ShadeColor", new Color(0.86f, 0.80f, 0.82f));
        mat.SetColor("_2nd_ShadeColor", new Color(0.72f, 0.64f, 0.68f));
        mat.SetFloat("_Set_SystemShadowsToBase", 1); // 剣・腕などの落ち影は受ける
        mat.SetFloat("_Tweak_SystemShadowsLevel", 0);

        // --- 金：MatCap（見る向きで動く、アニメ調の鋭い光）とハイライトを「金のマスク」の所だけに足す。
        //     テクスチャの金には光沢が焼き込まれているので、足すのは控えめな光の筋だけ（加算 0.6）。
        mat.SetFloat("_MatCap", 1);
        mat.SetTexture("_MatCap_Sampler", matCap);
        mat.SetColor("_MatCapColor", new Color(0.6f, 0.6f, 0.6f, 1f));
        mat.SetFloat("_Is_BlendAddToMatCap", 1);
        mat.SetTexture("_Set_MatcapMask", goldMask);
        mat.SetFloat("_Tweak_MatcapMaskLevel", 0);
        mat.SetFloat("_Inverse_MatcapMask", 0);
        mat.SetFloat("_Is_UseTweakMatCapOnShadow", 1);
        mat.SetFloat("_TweakMatCapOnShadow", 0.5f);  // 陰の中では半分に（陰でギラつかない）
        mat.SetFloat("_BlurLevelMatcap", 0);
        mat.SetColor("_HighColor", new Color(1f, 0.92f, 0.75f, 1f) * 0.5f);
        mat.SetFloat("_HighColor_Power", 0.08f);     // 小さく硬い光の点（トゥーンの金属）
        mat.SetFloat("_Is_SpecularToHighColor", 0);
        mat.SetFloat("_Is_BlendAddToHiColor", 1);
        mat.SetTexture("_Set_HighColorMask", goldMask);
        mat.SetFloat("_Tweak_HighColorMaskLevel", 0);
        mat.SetFloat("_Is_UseTweakHighColorOnShadow", 1);
        mat.SetFloat("_TweakHighColorOnShadow", 0.3f);

        // --- リムライト：控えめな暖かい白。光の当たる側だけ（LightDirection_Mask）＝縁全部が光るプラスチック感を避ける。
        mat.SetFloat("_RimLight", 1);
        mat.SetColor("_RimLightColor", new Color(1f, 0.9f, 0.75f, 1f));
        mat.SetFloat("_RimLight_Power", 0.22f);
        mat.SetFloat("_RimLight_InsideMask", 0.0001f);
        mat.SetFloat("_RimLight_FeatherOff", 0);
        mat.SetFloat("_LightDirection_MaskOn", 1);
        mat.SetFloat("_Tweak_LightDirection_MaskLevel", 0.25f);
        mat.SetFloat("_Add_Antipodean_RimLight", 0);
        mat.SetFloat("_Tweak_RimLightMaskLevel", 0);

        // --- 輪郭線：テクスチャの色を掛けた暗い茶色（黒い線より柔らかく、原神・スターレイル風）。
        //     UTS の線の太さはメッシュの座標で効く。体（縮尺 145）と頭・髪（縮尺 70）で同じ見た目の太さになるよう分ける（撮影で調整）。
        mat.SetColor("_Outline_Color", new Color(0.32f, 0.22f, 0.2f, 1f));
        mat.SetFloat("_Is_BlendBaseColor", 1);
        mat.SetFloat("_Is_OutlineTex", 0);
        mat.SetFloat("_Outline_Width", OutlineWidth(part));
        mat.SetFloat("_Nearest_Distance", 0.5f);
        mat.SetFloat("_Farthest_Distance", 60f);     // 遠くでも線を残す（既定 100 より少し早く細らせる）
        mat.SetFloat("_Offset_Z", 0);

        // --- 発光：胸の宝石（熾火のブローチ）だけ。発光マップは UV を色にした撮影で宝石の範囲を測って作った（Look/Tomoshibi_upper_body_Emission.png）。
        mat.SetFloat("_EMISSIVE", 0); // SIMPLE（マップ × 色）
        if (part == "upper_body")
        {
            mat.SetTexture("_Emissive_Tex", Tex(Look + "/Tomoshibi_upper_body_Emission.png"));
            mat.SetColor("_Emissive_Color", new Color(1f, 1f, 1f, 1f) * 2.4f); // HDR 2.4 倍：赤は 1 を超えて Bloom（閾値 1.1）で灯り、緑は 1 未満で黄白に飛ばない（トーンマップが無いため）
        }
        else
        {
            mat.SetTexture("_Emissive_Tex", null);
            mat.SetColor("_Emissive_Color", Color.black);
        }

        // --- 部位ごとの調整
        switch (part)
        {
            case "head":
                // 顔：陰を弱く・柔らかく。鼻や頬に硬い陰が出ると不自然（アニメの顔は陰をほぼ付けない）。
                mat.SetFloat("_BaseColor_Step", 0.3f);  mat.SetFloat("_1st_ShadeColor_Step", 0.3f);   // 陰になる範囲を狭く
                mat.SetFloat("_BaseShade_Feather", 0.12f); mat.SetFloat("_1st_ShadeColor_Feather", 0.12f);
                mat.SetFloat("_ShadeColor_Step", 0f); mat.SetFloat("_2nd_ShadeColor_Step", 0f);           // 2 段目の陰は使わない
                mat.SetColor("_1st_ShadeColor", new Color(0.97f, 0.86f, 0.84f));                            // 肌の陰はほんのり赤みの暖色
                mat.SetColor("_2nd_ShadeColor", new Color(0.97f, 0.86f, 0.84f));
                mat.SetFloat("_Set_SystemShadowsToBase", 0);   // 前髪や腕の落ち影を顔に落とさない（顔がまだらになる）
                mat.SetFloat("_RimLight_Power", 0.12f);
                mat.SetFloat("_HighColor_Power", 0.05f);
                break;
            case "hair":
                // 髪：陰は少し青みのない灰紫（白銀の髪をくすませない。シアンは使わない）。
                mat.SetColor("_1st_ShadeColor", new Color(0.84f, 0.80f, 0.86f));
                mat.SetColor("_2nd_ShadeColor", new Color(0.70f, 0.64f, 0.72f));
                mat.SetFloat("_BaseShade_Feather", 0.05f); mat.SetFloat("_1st_ShadeColor_Feather", 0.05f);
                mat.SetFloat("_RimLight_Power", 0.28f);  // 髪の縁を少し強めに光らせ、暗い背景から浮かせる
                mat.SetColor("_RimLightColor", new Color(1f, 0.86f, 0.66f, 1f)); // 毛先の琥珀に合う暖色
                break;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// 輪郭線の太さ。UTS は「値 × 0.001 × メッシュの縮尺」だけ法線の向きへ押し出す。
    /// 体は縮尺 145 → 0.02 で約 3mm、頭・髪は縮尺 70 → 0.04 で約 3mm。最初に 0.25 で試すと 3.6cm の殻になって体を覆った（2026-12-09）。
    /// </summary>
    static float OutlineWidth(string part)
    {
        switch (part)
        {
            case "head": return 0.015f; // 顔は細め（目元に線が太く出ると汚れて見える）
            case "hair": return 0.04f;
            default: return 0.018f;
        }
    }

    // ---------------------------------------------------------------- ランタン

    /// <summary>
    /// ランタンの材質は FBX の中にあり直接は書き換えられないので、光らせる部分だけ Look/ に別の材質を作る（原本の FBX はそのまま）。
    /// - 芯と外炎：URP Unlit の HDR 色。最初は URP Lit の _EMISSION で光らせたが、保存や再コンパイルの後にキーワードが外れて光らなくなった（2026-12-09）。
    ///   Unlit は色をそのまま出すのでキーワードに頼らず、光も影も受けない＝「自分で灯っている」見え方になる。
    ///   値：芯 HDR 8 倍・外炎 3 倍。芯は 5×9cm と小さく、4 倍では普段のカメラ距離で Bloom のにじみがほぼ出なかったため（2026-12-09 撮影で確認）。
    /// - ガラス：元の Lit の半透明のコピー。透明度だけ上げて（α 0.23→0.15）中の芯が見えるようにする。
    /// </summary>
    static Dictionary<string, Material> BuildLanternMaterials()
    {
        var result = new Dictionary<string, Material>();
        var fbx = AssetDatabase.LoadAllAssetsAtPath(Folder + "/Tomoshibi_Lantern.fbx");
        var glow = new Dictionary<string, float>
        {
            { "Amber _ emission", 8f },
            { "Amber _ outer flame", 3f },
        };
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        foreach (var obj in fbx)
        {
            var src = obj as Material;
            if (src == null) continue;
            bool isGlow = glow.ContainsKey(src.name);
            bool isGlass = src.name == "Amber _ tinted glass";
            if (!isGlow && !isGlass) continue;
            var path = Look + "/Lantern_" + src.name.Replace(" _ ", "_").Replace(' ', '_') + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (isGlow)
            {
                if (mat == null) { mat = new Material(unlit); AssetDatabase.CreateAsset(mat, path); }
                else { mat.shader = unlit; mat.shaderKeywords = new string[0]; }
                mat.SetColor("_BaseColor", Amber * glow[src.name]); // HDR（1 を超える色）をそのまま出す
            }
            else
            {
                if (mat == null) { mat = new Material(src); AssetDatabase.CreateAsset(mat, path); }
                else { mat.shader = src.shader; mat.CopyPropertiesFromMaterial(src); }
                var c = src.GetColor("_BaseColor"); c.a = 0.15f;
                mat.SetColor("_BaseColor", c);
            }
            EditorUtility.SetDirty(mat);
            result[src.name] = mat;
        }
        return result;
    }

    // ---------------------------------------------------------------- Prefab への割り当て

    static void AssignToPrefab(Dictionary<string, Material> toon, Dictionary<string, Material> lantern)
    {
        var root = PrefabUtility.LoadPrefabContents(TrialPrefab);
        try
        {
            int count = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    // 名前で引く：仮の Unlit（Tomoshibi_head など）→ トゥーン。すでにトゥーンなら "Tomoshibi_Toon_" を外して引き直す。
                    var key = mats[i].name.Replace("Tomoshibi_Toon_", "Tomoshibi_");
                    Material m;
                    if (toon.TryGetValue(key, out m) || lantern.TryGetValue(mats[i].name, out m) || TryLanternByCopyName(lantern, mats[i].name, out m))
                    {
                        if (mats[i] != m) { mats[i] = m; changed = true; count++; }
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            PrefabUtility.SaveAsPrefabAsset(root, TrialPrefab);
            Debug.Log("[TomoshibiLook] 材質の割り当てを替えた数: " + count);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // 2 回目以降は Prefab にすでにコピー（Lantern_Amber_emission など）が入っているので、元の名前に戻して引く。
    static bool TryLanternByCopyName(Dictionary<string, Material> lantern, string name, out Material m)
    {
        foreach (var kv in lantern) if (kv.Value.name == name) { m = kv.Value; return true; }
        m = null; return false;
    }

    // ---------------------------------------------------------------- 本番のシーンの光（TomoshibiPlayTestBuilder から呼ぶ）

    /// <summary>
    /// 灯守に合わせた光の調整（2026-12-09 正式採用。前は検証シーンだけで Profile のコピーを使っていた）。
    /// - Bloom：共通の Volume Profile（Dev の Global Volume Profile。全部の章とタイトルが使う）を直接、閾値 1→1.1・強さ 2.4→1.4・scatter 0.7→0.6。
    ///   白い服（0.95）は光らず、宝石・ランタン・VFX（HDR）だけが光る。強さを下げたのは、戦闘中に灯の光が画面を白く覆わないように。
    ///   何度かけても同じ値になる。
    /// - HeroRimLight：シアン（0.45,0.82,1）→ 暖かい白。灯守にシアンは使わない（WorldBible）。強さはそのまま。
    /// .profile は触らない（読むだけで複製される：Docs/Studio/Rules.md）。sharedProfile の資産を直接書く。
    /// </summary>
    public static void ApplyToScene(Scene scene)
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DevBloomProfile);
        Bloom bloom;
        if (profile != null && profile.TryGet(out bloom))
        {
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.6f);
            EditorUtility.SetDirty(profile);
        }

        foreach (var go in scene.GetRootGameObjects())
        {
            foreach (var rim in go.GetComponentsInChildren<TinkerTinker.PlayerController.HeroRimLight>(true))
            {
                var light = rim.GetComponent<Light>();
                if (light != null) light.color = new Color(1f, 0.86f, 0.66f);
            }
        }
        AssetDatabase.SaveAssets();
    }
}

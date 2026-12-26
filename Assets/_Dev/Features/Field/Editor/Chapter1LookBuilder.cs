using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 第 1 章（Dev.unity）の「光と色の仕上げ」（2026-11-15）を作る／作り直すエディタ専用ツール。
    ///
    /// 【なぜ別の Volume にするか】
    /// 既存の Global Volume のプロファイルは全章・祠・タイトルで共有されている。
    /// そこへ色の味付けを足すと他の章の見た目まで変わるので、第 1 章のシーンにだけ
    /// 「Look Volume」（優先度 5・専用プロファイル）を重ねる。Bloom も専用に上書きする。
    /// FieldTimeOfDay は名前が "Look" で始まる Volume を無視する（時間帯のプリセットで上書きしない）。
    ///
    /// 【狙い】深い青の夜（影は冷たい青・光は少し暖色）＋ 灯火の金・遺跡のシアン・赤い侵食が映える色。
    /// </summary>
    public static class Chapter1LookBuilder
    {
        const string ProfilePath = "Assets/_Dev/Scenes/Dev/Chapter1 Look Profile.asset";

        [MenuItem("Tinker/Field/Apply Chapter 1 Look")]
        public static void Apply()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            // --- トーンマッピング：ACES は黒が潰れ全体が青くなりすぎたので Neutral（試して比較済み）。
            Tonemapping tm = Get<Tonemapping>(profile);
            tm.mode.Override(TonemappingMode.Neutral);

            // --- 色調整：夜が沈みすぎないよう露出を少し持ち上げ、コントラストで締める。
            ColorAdjustments ca = Get<ColorAdjustments>(profile);
            ca.postExposure.Override(0.6f);
            ca.contrast.Override(8f);
            ca.saturation.Override(4f);

            // --- ホワイトバランス：全体をわずかに青へ（月明かりの色）。
            WhiteBalance wb = Get<WhiteBalance>(profile);
            wb.temperature.Override(-3f);
            wb.tint.Override(2f);

            // --- シャドウ・ミッド・ハイライト：影は冷たい青、ハイライトは少し暖色。
            ShadowsMidtonesHighlights smh = Get<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.93f, 0.97f, 1.06f, 0.05f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.0f, 0.94f, 0.0f));
            smh.shadowsStart.Override(0f);
            smh.shadowsEnd.Override(0.35f);
            smh.highlightsStart.Override(0.55f);
            smh.highlightsEnd.Override(1f);

            // --- スプリットトーニング：控えめに（影＝青、光＝琥珀）。灯火の金色が際立つ。
            SplitToning st = Get<SplitToning>(profile);
            st.shadows.Override(new Color(0.45f, 0.52f, 0.72f));
            st.highlights.Override(new Color(1f, 0.78f, 0.5f));
            st.balance.Override(0f);

            // --- ビネット・フィルムグレイン：ごく弱く（目に付くと安っぽい）。
            Vignette vg = Get<Vignette>(profile);
            vg.intensity.Override(0.26f);
            vg.smoothness.Override(0.45f);
            vg.rounded.Override(false);
            FilmGrain fg = Get<FilmGrain>(profile);
            fg.type.Override(FilmGrainLookup.Thin1);
            fg.intensity.Override(0.12f);
            fg.response.Override(0.8f);

            // --- Bloom：しきい値を上げて「本当に光る物」だけ滲ませる。scatter は広めで柔らかく。
            Bloom bl = Get<Bloom>(profile);
            bl.threshold.Override(0.95f);
            bl.intensity.Override(1.7f);
            bl.scatter.Override(0.62f);
            bl.highQualityFiltering.Override(true);

            EditorUtility.SetDirty(profile);
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();

            // --- シーンの Volume（無ければ作る）。
            var go = GameObject.Find("Look Volume");
            if (go == null)
            {
                go = new GameObject("Look Volume");
                var baseVol = GameObject.Find("Global Volume");
                if (baseVol != null) go.transform.SetParent(baseVol.transform.parent);
            }
            var vol = go.GetComponent<Volume>();
            if (vol == null) vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.weight = 1f;
            vol.sharedProfile = profile;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T c)) c = profile.Add<T>(true);
            return c;
        }
    }
}

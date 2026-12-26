using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 空（ToonSky マテリアル）の色から、フォグと環境光を自動で合わせるコンポーネント。
    ///
    /// 【なぜ必要か：空気遠近（Aerial Perspective）】
    /// BotW の遠景が「空に溶けていく」ように見えるのは、遠くの物ほどフォグで地平線の色へ寄っていくから。
    /// フォグの色と空の地平線の色がずれていると、遠くの山が灰色の壁のように浮いて見える。
    /// そこで空の地平線色をそのままフォグ色にし、空の 3 色（天頂・地平線・地面）を環境光（Trilight）にも流して、
    /// 「空の色を 1 か所いじれば、フォグと物の影の色味まで一緒に変わる」ようにする。
    ///
    /// 【ExecuteAlways】Play していない編集中も反映して、Scene ビューで見た目を確認しながら調整できるようにする。
    /// RenderSettings（Lighting ウィンドウの Environment 設定）を書き換えるので、シーンに 1 つだけ置く。
    /// </summary>
    [ExecuteAlways]
    public sealed class SkyAtmosphere : MonoBehaviour
    {
        [Tooltip("空のマテリアル（Tinker/ToonSky）。RenderSettings.skybox にも設定する")]
        [SerializeField] Material _skyMaterial;

        [Header("フォグ（空気遠近）")]
        [Tooltip("フォグを使うか")]
        [SerializeField] bool _fogEnabled = true;

        [Tooltip("フォグの濃さ（Exponential Squared）。大きいほど近くからかすむ。広いフィールドなら 0.004〜0.01 が目安")]
        [SerializeField, Range(0f, 0.05f)] float _fogDensity = 0.007f;

        [Tooltip("フォグ色を地平線の色からどれだけずらすか（1=そのまま）。少し暗くすると遠景が締まる")]
        [SerializeField, Range(0.5f, 1.2f)] float _fogColorScale = 1f;

        [Header("環境光（影の色味）")]
        [Tooltip("環境光の強さ。上げると影が明るく（淡く）なり、アニメ調のやわらかい影になる")]
        [SerializeField, Range(0f, 2f)] float _ambientIntensity = 1f;

        // シェーダーのプロパティ ID（文字列検索を毎回しない）。
        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int GroundId = Shader.PropertyToID("_GroundColor");

        void OnEnable() => Apply();

        void OnValidate() => Apply();

        // 空のマテリアルを Inspector で編集中も追従させたいので、編集時は毎フレーム同期する。
        // 実行中は色が変わらない前提なので OnEnable の 1 回だけで十分（毎フレームの無駄を避ける）。
        void Update()
        {
            if (!Application.isPlaying) { Apply(); return; }
            TickDawn();
        }

        // ---------------------------------------------------------------- 葬った後の夜明け（2026-12-12）

        [Header("葬った後の夜明け（章の聖骸を葬ると、赤い空と霧が白んでいく）")]
        [Tooltip("夜明けの天頂の色")]
        [SerializeField] Color _dawnZenith = new Color(0.16f, 0.24f, 0.42f, 1f);
        [Tooltip("夜明けの地平線の色（フォグもこの色へ）")]
        [SerializeField] Color _dawnHorizon = new Color(0.86f, 0.66f, 0.50f, 1f);
        [Tooltip("夜明けの地面側の色")]
        [SerializeField] Color _dawnGround = new Color(0.20f, 0.19f, 0.22f, 1f);
        [Tooltip("夜明けの雲の色")]
        [SerializeField] Color _dawnCloud = new Color(0.92f, 0.76f, 0.68f, 1f);
        [Tooltip("どこまで夜明けへ寄せるか（1＝完全に夜明けの色。章の雰囲気を少し残すため 0.7 前後）")]
        [SerializeField, Range(0f, 1f)] float _dawnAmount = 0.7f;
        [Tooltip("夜明けでフォグをどれだけ薄くするか（1＝そのまま）")]
        [SerializeField, Range(0.2f, 1f)] float _dawnFogScale = 0.6f;

        [Tooltip("夜明けの雲の影の色")]
        [SerializeField] Color _dawnCloudShadow = new Color(0.50f, 0.42f, 0.48f, 1f);

        static readonly int CloudShadowId = Shader.PropertyToID("_CloudShadowColor");
        Color _cs0;
        static readonly int CloudId = Shader.PropertyToID("_CloudColor");
        Material _runtimeSky;          // 夜明けの間だけ使う複製（共有の空のマテリアル＝アセットを書き換えない）
        Color _z0, _h0, _g0, _c0;      // 始まりの色
        float _dawnT = -1f, _dawnSeconds;

        /// <summary>
        /// 葬った後の夜明けを始める（seconds 秒かけて赤い空・霧が白んでいく）。世界観「終われたものだけが清い」を、
        /// 文字ではなく景色で見せる：聖骸を葬ると、その土地を覆っていた赤い澱みが引く。エンディングの「六つの地に朝が来る」の先取り。
        /// 実行中だけ。空のマテリアルは複製に差し替えてから色を動かす（アセットは変えない）。
        /// </summary>
        /// <summary>葬った後の夜明けが始まっているか（始まったら霧の色は夜明けが決める。他の演出は霧を書かない）。</summary>
        public bool IsDawning => _dawnT >= 0f;

        public void BeginDawn(float seconds)
        {
            if (!Application.isPlaying || _skyMaterial == null || _dawnT >= 0f) return;
            _runtimeSky = new Material(_skyMaterial) { name = _skyMaterial.name + " (Dawn)" };
            RenderSettings.skybox = _runtimeSky;
            _z0 = _skyMaterial.GetColor(ZenithId);
            _h0 = _skyMaterial.GetColor(HorizonId);
            _g0 = _skyMaterial.GetColor(GroundId);
            _c0 = _skyMaterial.HasProperty(CloudId) ? _skyMaterial.GetColor(CloudId) : Color.white;
            _cs0 = _skyMaterial.HasProperty(CloudShadowId) ? _skyMaterial.GetColor(CloudShadowId) : Color.gray;
            _dawnSeconds = Mathf.Max(0.1f, seconds);
            _dawnT = 0f;
        }

        void TickDawn()
        {
            if (_dawnT < 0f || _runtimeSky == null || _dawnT >= _dawnSeconds) return;
            _dawnT += Time.unscaledDeltaTime; // 撃破のスローの間も進める
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_dawnT / _dawnSeconds)) * _dawnAmount;
            Color zenith = Color.Lerp(_z0, _dawnZenith, k);
            Color horizon = Color.Lerp(_h0, _dawnHorizon, k);
            Color ground = Color.Lerp(_g0, _dawnGround, k);
            _runtimeSky.SetColor(ZenithId, zenith);
            _runtimeSky.SetColor(HorizonId, horizon);
            _runtimeSky.SetColor(GroundId, ground);
            if (_runtimeSky.HasProperty(CloudId)) _runtimeSky.SetColor(CloudId, Color.Lerp(_c0, _dawnCloud, k));
            // 影も一緒に白ませる（嵐・火山の空は影が真っ黒で、夜明けなのに黒い雲の塊が残った）。
            if (_runtimeSky.HasProperty(CloudShadowId)) _runtimeSky.SetColor(CloudShadowId, Color.Lerp(_cs0, _dawnCloudShadow, k));
            RenderSettings.fogColor = horizon * _fogColorScale;
            RenderSettings.fogDensity = _fogDensity * Mathf.Lerp(1f, _dawnFogScale, k);
            RenderSettings.ambientSkyColor = zenith * _ambientIntensity;
            RenderSettings.ambientEquatorColor = horizon * _ambientIntensity;
            RenderSettings.ambientGroundColor = ground * (_ambientIntensity * 0.6f);
        }

        // ---------------------------------------------------------------- ムービーの間だけの空（2026-12-12）

        static readonly Color PaleZenith = new Color(0.38f, 0.56f, 0.80f, 1f);
        static readonly Color PaleHorizon = new Color(0.80f, 0.90f, 0.98f, 1f);
        static readonly Color PaleGround = new Color(0.30f, 0.34f, 0.42f, 1f);
        static readonly Color PaleCloud = new Color(0.96f, 0.98f, 1f, 1f);
        // 霧は薄く・少し青く（地平線の色のままの濃い霧だと、全体が灰色にかすんで都が見えなかった。12-12 撮影で決めた値）。
        static readonly Color PaleFog = new Color(0.66f, 0.79f, 0.94f, 1f);
        const float PaleFogScale = 0.4f;
        Material _movieSky;

        /// <summary>ムービーが空を上書きしているか（その間は霧の演出も空の色を書かない）。</summary>
        public bool HasMovieOverride => _movieSky != null;

        /// <summary>
        /// オープニング O2「かつて、空を治めた都があった」の間だけ、空を<b>蒼白の律が満ちていた頃の青白い空</b>にする。
        /// 今の章の空（赤い夜）のままだと、栄えていた頃の都に見えなかった（仮組みの録画 2026-12-12）。
        /// 実行中だけ。空のマテリアルは複製を使い、<see cref="ClearMovieSky"/> で元に戻す（アセットは変えない）。
        /// </summary>
        public void SetMoviePaleSky()
        {
            if (!Application.isPlaying || _skyMaterial == null) return;
            if (_movieSky == null) _movieSky = new Material(_skyMaterial) { name = _skyMaterial.name + " (Movie Pale)" };
            _movieSky.SetColor(ZenithId, PaleZenith);
            _movieSky.SetColor(HorizonId, PaleHorizon);
            _movieSky.SetColor(GroundId, PaleGround);
            if (_movieSky.HasProperty(CloudId)) _movieSky.SetColor(CloudId, PaleCloud);
            RenderSettings.skybox = _movieSky;
            RenderSettings.fogColor = PaleFog;
            RenderSettings.fogDensity = _fogDensity * PaleFogScale;
            RenderSettings.ambientSkyColor = PaleZenith * _ambientIntensity;
            RenderSettings.ambientEquatorColor = PaleHorizon * _ambientIntensity;
            RenderSettings.ambientGroundColor = PaleGround * (_ambientIntensity * 0.6f);
        }

        static readonly Color MorningZenith = new Color(0.34f, 0.50f, 0.74f, 1f);
        static readonly Color MorningHorizon = new Color(1.00f, 0.78f, 0.52f, 1f);
        static readonly Color MorningGround = new Color(0.40f, 0.36f, 0.34f, 1f);
        static readonly Color MorningCloud = new Color(1.00f, 0.88f, 0.76f, 1f);
        static readonly Color MorningFog = new Color(0.96f, 0.76f, 0.56f, 1f);
        static readonly Color MorningSun = new Color(1.00f, 0.84f, 0.62f, 1f);
        const float MorningFogScale = 1.3f; // 濃いめ：炉を囲む暗い岩壁を、朝もやに溶かす
        const float MorningSunElevation = 24f; // 朝日の高さ（度）。炉を囲む岩壁（約 15 度）の上に出す
        Light _movieSun;
        Quaternion _sunRot;
        Color _sunColor;
        float _sunIntensity;

        /// <summary>
        /// エンディング E6「朝日と後ろ姿」の間だけ、空を<b>はっきりした朝</b>にし、太陽を灯守の正面の低い所へ置く（逆光の後ろ姿）。
        /// 葬った後の夜明け（BeginDawn）は章の雰囲気を残す控えめな色で、炉の赤が勝って朝に見えなかった（通し録画 2026-12-12）。
        /// forward＝灯守の向き（その先から朝日が差す）。<see cref="ClearMovieSky"/> で太陽も元へ戻す。
        /// </summary>
        public void SetMovieMorningSky(Vector3 forward)
        {
            if (!Application.isPlaying || _skyMaterial == null) return;
            if (_movieSky == null) _movieSky = new Material(_skyMaterial) { name = _skyMaterial.name + " (Movie Morning)" };
            _movieSky.SetColor(ZenithId, MorningZenith);
            _movieSky.SetColor(HorizonId, MorningHorizon);
            _movieSky.SetColor(GroundId, MorningGround);
            if (_movieSky.HasProperty(CloudId)) _movieSky.SetColor(CloudId, MorningCloud);
            // 嵐・火山の空は黒い影の雲が空のほとんどを覆う。雲を減らし、影も朝の色にして、太陽のにじみを広げる。
            _movieSky.SetColor("_CloudShadowColor", new Color(0.78f, 0.62f, 0.58f, 1f));
            _movieSky.SetFloat("_CloudCoverage", 0.48f);
            _movieSky.SetFloat("_CloudOpacity", 0.7f);
            _movieSky.SetColor("_SunColor", new Color(1.8f, 1.35f, 0.8f, 1f));
            _movieSky.SetFloat("_SunSize", 0.0012f);
            _movieSky.SetFloat("_SunGlow", 0.45f);
            _movieSky.SetFloat("_SunGlowPower", 14f);
            RenderSettings.skybox = _movieSky;
            RenderSettings.fogColor = MorningFog;
            RenderSettings.fogDensity = _fogDensity * MorningFogScale;
            RenderSettings.ambientSkyColor = MorningZenith * _ambientIntensity;
            RenderSettings.ambientEquatorColor = MorningHorizon * _ambientIntensity;
            RenderSettings.ambientGroundColor = MorningGround * (_ambientIntensity * 0.6f);

            if (_movieSun != null || RenderSettings.sun == null) return;
            _movieSun = RenderSettings.sun;
            _sunRot = _movieSun.transform.rotation;
            _sunColor = _movieSun.color;
            _sunIntensity = _movieSun.intensity;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            // 光の進む向き＝灯守の正面の空から、灯守へ向かって斜め下。真正面だと体に隠れるので 18 度だけ横へ。
            Vector3 from = Quaternion.Euler(0f, 18f, 0f) * forward.normalized;
            _movieSun.transform.rotation = Quaternion.LookRotation(-from, Vector3.up) * Quaternion.Euler(MorningSunElevation, 0f, 0f);
            _movieSun.color = MorningSun;
            _movieSun.intensity = Mathf.Max(_sunIntensity, 1.3f);
        }

        void RestoreMovieSun()
        {
            if (_movieSun == null) return;
            _movieSun.transform.rotation = _sunRot;
            _movieSun.color = _sunColor;
            _movieSun.intensity = _sunIntensity;
            _movieSun = null;
        }

        /// <summary>ムービーの上書きを外して、元の空（夜明けが始まっていれば夜明けの空）へ戻す。</summary>
        public void ClearMovieSky()
        {
            RestoreMovieSun();
            if (_movieSky == null) return;
            Destroy(_movieSky);
            _movieSky = null;
            if (_runtimeSky != null)
            {
                RenderSettings.skybox = _runtimeSky;
                float t = _dawnT;
                _dawnT = Mathf.Max(0f, _dawnSeconds - 0.01f); // 夜明けの色を 1 回書き直す
                TickDawn();
                _dawnT = t;
            }
            else Apply();
        }

        void OnDestroy()
        {
            if (_runtimeSky != null) Destroy(_runtimeSky);
            if (_movieSky != null) Destroy(_movieSky);
        }

        void Apply()
        {
            if (_skyMaterial == null) return;

            RenderSettings.skybox = _skyMaterial;

            Color zenith = _skyMaterial.GetColor(ZenithId);
            Color horizon = _skyMaterial.GetColor(HorizonId);
            Color ground = _skyMaterial.GetColor(GroundId);

            // フォグ = 地平線の色。Exponential Squared は「近くは澄んでいて、ある距離から急にかすむ」ので屋外向き。
            RenderSettings.fog = _fogEnabled;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = _fogDensity;
            RenderSettings.fogColor = horizon * _fogColorScale;

            // 環境光 = 空の 3 色グラデーション（上から当たる光は天頂色、横は地平線色、下からの照り返しは地面色）。
            // Skybox モードより色を直接制御でき、ライトのベイク（GI 更新）も要らない。
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = zenith * _ambientIntensity;
            RenderSettings.ambientEquatorColor = horizon * _ambientIntensity;
            RenderSettings.ambientGroundColor = ground * (_ambientIntensity * 0.6f); // 地面からの照り返しは弱め
        }
    }
}

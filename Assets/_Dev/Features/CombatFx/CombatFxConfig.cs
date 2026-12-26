using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 戦闘スクリーンFX の「設定の窓口」兼「ランタイム Volume の所有者」。
    /// シーン上の GameObject にアタッチし、VContainer の RegisterComponentInHierarchy で
    /// <see cref="CombatFxDirector"/> へ注入する（PlayerView と同じ MonoBehaviour 配線パターン）。
    ///
    /// 【なぜランタイム Volume を自前で作るのか】
    /// URP の Volume は毎フレーム profile から stack を再計算するため、
    /// VolumeManager.instance.stack のコンポーネントに直接書いても次の更新で上書きされて消える。
    /// そこで「自分専用の Volume＋profile」をコード生成し、その profile のコンポーネント値を書き換える。
    /// こうすれば VolumeManager の更新を通じて stack に正しく反映され、
    /// RendererFeature 側は今まで通り stack を読むだけでよい（描画コードは無改修）。
    /// プロファイルはアセットではなく実行時インスタンスなので、ディスクのアセットも汚さない。
    /// </summary>
    public sealed class CombatFxConfig : MonoBehaviour
    {
        [SerializeField] CombatFxSettings _settings = CombatFxSettings.Default;

        [Tooltip("このランタイム Volume の優先度。手動 Volume より高くして確実に勝たせる")]
        [SerializeField] float _volumePriority = 1000f;

        /// <summary>Inspector で調整した演出チューニング値。Director が参照する。</summary>
        public CombatFxSettings Settings => _settings;

        /// <summary>
        /// Director が値を書き込む対象の VolumeComponent（このコンポーネントが生成したランタイム profile 内のもの）。
        /// 生成前は null になり得るので、参照側は null チェックする。
        /// </summary>
        public CombatScreenFxVolumeComponent Fx { get; private set; }

        /// <summary>ボスの見せ場の背景のぼかし（URP の Depth Of Field、Gaussian）。普段は無効（active=false）。</summary>
        public UnityEngine.Rendering.Universal.DepthOfField Dof { get; private set; }

        /// <summary>カメラの視点移動・高速移動時のシネマティックなモーションブラー（URP MotionBlur）。</summary>
        public UnityEngine.Rendering.Universal.MotionBlur MotionBlur { get; private set; }

        [Header("カメラのモーションブラー")]
        [Range(0f, 1f)] [SerializeField] float _motionBlurIntensity = 0.38f;
        [Range(0.01f, 0.2f)] [SerializeField] float _motionBlurClamp = 0.045f;

        [Tooltip("カメラを揺らす Impulse の発生源。未設定なら Awake で自分に追加する。" +
                 "受け手として、揺らしたい各 CinemachineCamera に CinemachineImpulseListener が必要")]
        [SerializeField] CinemachineImpulseSource _impulse;

        Volume _volume;
        VolumeProfile _profile;

        void Awake()
        {
            // 自分の GameObject にグローバル Volume を追加する。
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = _volumePriority;

            // 実行時インスタンスの profile を作り、sharedProfile に割り当てる
            // （.profile プロパティに触れると内部でコピーが作られてしまうため sharedProfile を使う）。
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "CombatFx Runtime Profile";
            _volume.sharedProfile = _profile;

            // FX コンポーネントを追加。overrides:true で全パラメータの overrideState を ON にし、
            // 書き込んだ value が stack へ反映されるようにする。
            Fx = _profile.Add<CombatScreenFxVolumeComponent>(overrides: true);
            // 見せ場のぼかし：ふだんは無効にしておく（シーンの Global Volume の設定を邪魔しない）。
            Dof = _profile.Add<UnityEngine.Rendering.Universal.DepthOfField>(overrides: true);
            Dof.mode.value = UnityEngine.Rendering.Universal.DepthOfFieldMode.Gaussian;
            Dof.highQualitySampling.value = true;
            Dof.active = false;

            // モーションブラー：視点の慣性回転や高速移動の瞬間に滑らかな残像を付け、重厚な手触りにする。
            MotionBlur = _profile.Add<UnityEngine.Rendering.Universal.MotionBlur>(overrides: true);
            MotionBlur.mode.value = UnityEngine.Rendering.Universal.MotionBlurMode.CameraOnly;
            MotionBlur.quality.value = UnityEngine.Rendering.Universal.MotionBlurQuality.High;
            MotionBlur.intensity.value = _motionBlurIntensity;
            MotionBlur.clamp.value = _motionBlurClamp;
            MotionBlur.active = _motionBlurIntensity > 0.001f;

            if (_impulse == null) _impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            // 揺れは実時間で進める（撃破のスロー・ヒットストップ中も揺れが止まらないように）。
            CinemachineImpulseManager.Instance.IgnoreTimeScale = true;
        }


        /// <summary>
        /// カメラを揺らす。force = 強さ（おおよそ揺れ幅 m。0.3〜0.6 が目安）、duration = 長さ(秒)、rumble = 地鳴りのように続く揺れか。
        /// 揺れの「形」は Cinemachine 組み込みの波形（Rumble / Bump）を使い分ける。
        /// </summary>
        public void Shake(float force, float duration, bool rumble)
        {
            if (_impulse == null) return;
            var def = _impulse.ImpulseDefinition;
            def.ImpulseShape = rumble
                ? CinemachineImpulseDefinition.ImpulseShapes.Rumble
                : CinemachineImpulseDefinition.ImpulseShapes.Bump;
            def.ImpulseDuration = Mathf.Max(0.05f, duration);
            // Uniform＝距離で減衰しない（発生源の位置に関係なく、どのカメラも同じだけ揺れる）。
            def.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            _impulse.GenerateImpulseWithForce(force);
        }

        /// <summary>
        /// 向きのある揺れ：direction の向きにカメラを一度押す（Bump）。斬った向き・食らった向きに画面が弾かれる手応え。
        /// force はおおよそ揺れ幅(m)。0.05〜0.25 が目安（ふつうの当たりは小さく）。
        /// </summary>
        public void ShakeDirectional(Vector3 direction, float force, float duration)
        {
            if (_impulse == null || force <= 0f) return;
            var def = _impulse.ImpulseDefinition;
            def.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            def.ImpulseDuration = Mathf.Max(0.05f, duration);
            def.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            Vector3 d = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.down;
            _impulse.GenerateImpulseWithVelocity(d * force);
        }

        void OnDestroy()
        {
            // 生成したランタイムアセットを破棄（リーク防止）。
            if (_profile != null)
            {
                Destroy(_profile);
                _profile = null;
            }
            Fx = null;
        }
    }
}

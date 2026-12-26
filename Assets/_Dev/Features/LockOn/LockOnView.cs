using System.Collections.Generic;
using Shun0.Foundations;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using TinkerTinker.CombatHud;
using UnityEngine.UI;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// ロックオンの View（MonoBehaviour）。Unity 依存の処理だけを担当する：
    ///   ・入力（ロックオン / 左右切り替え / 右スティック弾き）
    ///   ・候補の物理検索（Hurtbox レイヤーの OverlapSphere → 親の LockOnTarget）
    ///   ・ロックオン用カメラの切り替えと、カメラが追うピボットの向き制御
    ///   ・ロック対象に重ねるマーカー（画面 UI）の位置更新
    ///
    /// 【カメラの仕組み】
    /// 通常時は FreeLook カメラ（右スティックで自由に回す）。ロック中だけ専用の CinemachineCamera を有効にする。
    /// 専用カメラは Body=ThirdPersonFollow で <see cref="_cameraPivot"/> を追う。ThirdPersonFollow は
    /// 「追う対象の向きの真後ろ」にカメラを置くので、ピボットを「プレイヤーの頭 → 敵」の向きに回し続ければ、
    /// カメラは常にプレイヤーの背後から敵を捉える（ソウルライクのロックオンカメラ）。
    /// 有効化/無効化の切り替えは CinemachineBrain が自動でブレンドする（Priority を触らず enabled で切り替え）。
    /// 解除時に FreeLook が元の角度へ戻らないよう、FreeLook 側は Blend Hint の Inherit Position を ON にしておく。
    /// </summary>
    public sealed partial class LockOnView : ReactiveView, ILockOnView
    {
        [Header("Input  (InputSystem_Actions の Player マップから割り当て)")]
        [Tooltip("Player/LockOn (R3 / マウス中ボタン / Tab)")]
        [SerializeField] InputActionReference _lockOnAction;

        [Tooltip("Player/Next（右の対象へ：十字キー右 / 2）")]
        [SerializeField] InputActionReference _nextAction;

        [Tooltip("Player/Previous（左の対象へ：十字キー左 / 1）")]
        [SerializeField] InputActionReference _previousAction;

        [Tooltip("Player/Look（右スティック。弾いて対象を切り替える。ゲームパッドのときだけ使う）")]
        [SerializeField] InputActionReference _lookAction;

        [Header("References")]
        [Tooltip("プレイヤーのルート（位置の基準）")]
        [SerializeField] Transform _player;

        [Tooltip("実際に描画しているカメラ（Main Camera）。候補選びの『カメラ正面』とマーカーの座標変換に使う")]
        [SerializeField] Camera _camera;

        [Tooltip("ロック中だけ有効にする CinemachineCamera（Body=ThirdPersonFollow, Tracking Target=下のピボット）")]
        [SerializeField] CinemachineCamera _lockOnCamera;

        [Tooltip("ロックオンカメラが追うピボット。このスクリプトが毎フレーム位置と向きを動かす")]
        [SerializeField] Transform _cameraPivot;

        [Tooltip("ピボットを置く位置（プレイヤーの CameraTarget など、頭〜肩の高さ）")]
        [SerializeField] Transform _followAnchor;

        [Tooltip("ロック対象に重ねるマーカー（Screen Space - Overlay の Canvas 内の UI）")]
        [SerializeField] RectTransform _reticle;

        [Header("Tuning")]
        [SerializeField] LockOnSettings _settings = LockOnSettings.Default;

        [Tooltip("候補を探すレイヤー。未設定(Nothing)なら起動時に \"Hurtbox\" を使う")]
        [SerializeField] LayerMask _targetMask;

        [Tooltip("ピボットが敵の方へ向き直る速さ。大きいほどカメラがキビキビ追う")]
        [SerializeField] float _pivotTurnSharpness = 10f;

        [Tooltip("カメラの見下ろし角の下限/上限(度)。近すぎる敵や高低差でカメラが真上/真下を向かないように")]
        [SerializeField] Vector2 _pitchClamp = new Vector2(-10f, 35f);

        [Tooltip("見下ろし角に足す量(度)。少し上から見下ろすとプレイヤーと敵が両方収まりやすい")]
        [SerializeField] float _pitchBias = 8f;

        [Header("大きな相手の画面の収め方")]
        [Tooltip("対象の FramingRadius が 1 を 1m 超えるごとに、カメラを何 m 後ろへ引くか")]
        [SerializeField] float _distancePerRadius = 1.4f;

        [Tooltip("対象の FramingRadius が 1 を 1m 超えるごとに、見下ろし角を何度足すか（大きな相手は少し上から）")]
        [SerializeField] float _pitchPerRadius = 2f;

        [Tooltip("カメラ距離が目標へ追従する速さ")]
        [SerializeField] float _distanceSharpness = 4f;

        [Tooltip("大きな相手でもカメラを引く上限(m)。遠すぎると自分の攻撃が当たっているか見えないので抑える。0 以下なら 6m")]
        [SerializeField] float _maxCameraDistance = 5f;

        [Tooltip("人型の相手をロックした時のカメラ距離(m)。大きな相手はここから引く。" +
                 "0 以下ならロックオンカメラの CameraDistance を起動時に読む（実行中に書き換わった値を拾わないよう、ここで持つのが推奨）")]
        [SerializeField] float _baseDistance = 4f;

        [Header("見せ場のカメラ（ボスの登場・撃破）")]
        [Tooltip("見せ場の間の見下ろし角の範囲(度)。降りてくるボスを見上げられるよう、下限（見上げ）を広げる")]
        [SerializeField] Vector2 _cinematicPitchClamp = new Vector2(-40f, 30f);

        [Tooltip("見せ場の間にカメラを通常より何 m 引くか（体の大きなボスの全身を収める）")]
        [SerializeField] float _cinematicExtraDistance = 2.5f;

        [Tooltip("見せ場の間のピボットの追従の速さ（通常より遅く＝ゆったり回り込む）")]
        [SerializeField] float _cinematicTurnSharpness = 3f;

        bool _cinematic;

        // ロックオンカメラの Body（ThirdPersonFollow）と、そのシーン上の元の距離（人型の相手のときの距離）。
        CinemachineThirdPersonFollow _follow;
        float _baseCameraDistance;

        // OverlapSphere の結果バッファ（GC 回避）。
        readonly Collider[] _overlap = new Collider[32];
        // 同じ敵に複数の Collider がある時の重複除け。
        readonly HashSet<ILockOnTarget> _seen = new();

        ILockOnTarget _target;

        public LockOnSettings Settings => _settings;

        public bool LockOnPressed => _lockOnAction != null && _lockOnAction.action.WasPressedThisFrame();

        public bool NextPressed => _nextAction != null && _nextAction.action.WasPressedThisFrame();

        public bool PreviousPressed => _previousAction != null && _previousAction.action.WasPressedThisFrame();

        public float SwitchStickX
        {
            get
            {
                if (_lookAction == null) return 0f;
                var action = _lookAction.action;
                // Look はマウス移動量(ピクセル)も流れてくる。マウスを動かしただけで切り替わらないよう、
                // 最後に入力したデバイスがゲームパッドのときだけ右スティックの値として使う。
                if (!(action.activeControl?.device is Gamepad)) return 0f;
                return action.ReadValue<Vector2>().x;
            }
        }

        [Header("カメラの慣性・追従ラグ（全章共通のランタイム適用）")]
        [Tooltip("視点入力の立ち上がり時間(秒)。わずかな重みを持たせる")]
        [SerializeField] float _lookAccelTime = 0.08f;
        [Tooltip("視点入力を離した後の慣性減速時間(秒)。大きいほどフワッと余韻が残る")]
        [SerializeField] float _lookDecelTime = 0.24f;
        [Tooltip("FreeLook カメラの位置追従ラグ(XYZ)。ダッシュ・回避時に一拍遅れて吸い付く")]
        [SerializeField] Vector3 _freeLookPositionDamping = new Vector3(0.45f, 0.55f, 0.45f);
        [Tooltip("FreeLook カメラの視線追従ダンピング(XY)")]
        [SerializeField] Vector2 _freeLookComposerDamping = new Vector2(0.28f, 0.32f);
        [Tooltip("ロックオンカメラの位置追従ダンピング(XYZ)")]
        [SerializeField] Vector3 _lockOnDamping = new Vector3(0.22f, 0.35f, 0.28f);

        void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_targetMask.value == 0) _targetMask = LayerMask.GetMask("Hurtbox");

            // 起動時は非ロック：ロックオンカメラは切っておき、マーカーも隠す。
            if (_lockOnCamera != null)
            {
                _lockOnCamera.enabled = false;
                _follow = _lockOnCamera.GetComponent<CinemachineThirdPersonFollow>();
                if (_follow != null)
                {
                    _baseCameraDistance = _baseDistance > 0f ? _baseDistance : _follow.CameraDistance;
                    _follow.Damping = _lockOnDamping;
                }
            }
            StyleReticle();
            if (_reticle != null) _reticle.gameObject.SetActive(false);
        }

        void Start()
        {
            ApplyCameraInertia();
        }

        /// <summary>
        /// FreeLook カメラの視点回転に慣性（Accel/Decel）と追従ラグ（PositionDamping / Composer Damping）を与える。
        /// シーンのカメラを 1 つずつ編集しなくても全章へ一括適用される。
        /// </summary>
        void ApplyCameraInertia()
        {
            var orbits = FindObjectsByType<CinemachineOrbitalFollow>(FindObjectsSortMode.None);
            foreach (var orbit in orbits)
            {
                if (orbit == null || orbit.gameObject == (_lockOnCamera != null ? _lockOnCamera.gameObject : null)) continue;
                var tracker = orbit.TrackerSettings;
                tracker.PositionDamping = _freeLookPositionDamping;
                orbit.TrackerSettings = tracker;

                var input = orbit.GetComponent<CinemachineInputAxisController>();
                if (input != null)
                {
                    foreach (var c in input.Controllers)
                    {
                        if (c.Name != "Look Orbit X" && c.Name != "Look Orbit Y") continue;
                        var driver = c.Driver;
                        driver.AccelTime = _lookAccelTime;
                        driver.DecelTime = _lookDecelTime;
                        c.Driver = driver;
                    }
                }

                var composer = orbit.GetComponent<CinemachineRotationComposer>();
                if (composer != null) composer.Damping = _freeLookComposerDamping;
            }
        }

        Text _reticleDistance;

        /// <summary>
        /// マーカーを D の見た目に：小さな細い赤の角括弧＋細いシアンの十字（UiSprites.Reticle、色は絵に焼き込み済み）と、
        /// 上に小さな距離の数字。シーンに置いた丸いスプライトを起動時に差し替えるので、全シーンが一度に変わる。
        /// </summary>
        void StyleReticle()
        {
            if (_reticle == null) return;
            var img = _reticle.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = UiSprites.Reticle();
                img.color = Color.white;
                img.raycastTarget = false;
            }
            // 激しいエフェクトの中でも見失わないようサイズを拡大（100 -> 136）し、中心に高コントラストな発光ドットと外枠を添える。
            _reticle.sizeDelta = new Vector2(136f, 136f);
            var dotGo = new GameObject("CenterDot", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(_reticle, false);
            var dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = dotRt.anchorMax = new Vector2(0.5f, 0.5f);
            dotRt.sizeDelta = new Vector2(12f, 12f);
            var dotImg = dotGo.GetComponent<Image>();
            dotImg.sprite = UiSprites.Diamond(true);
            dotImg.color = new Color(1f, 0.96f, 0.72f, 0.95f);
            dotImg.raycastTarget = false;
            var dotOut = dotGo.AddComponent<Outline>();
            dotOut.effectColor = new Color(0.95f, 0.18f, 0.12f, 0.95f);
            dotOut.effectDistance = new Vector2(2f, -2f);

            _reticleDistance = UiTheme.NewText(_reticle, "Distance", 18, new Color(1f, 0.95f, 0.78f, 1f), TextAnchor.MiddleCenter, UiTheme.Number);
            var drt = _reticleDistance.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(140f, 24f);
            drt.anchoredPosition = new Vector2(0f, 80f);
        }

        void OnEnable()
        {
            _lockOnAction?.action.Enable();
            _nextAction?.action.Enable();
            _previousAction?.action.Enable();
            _lookAction?.action.Enable();
        }

        void OnDisable()
        {
            _lockOnAction?.action.Disable();
            _nextAction?.action.Disable();
            _previousAction?.action.Disable();
            // Look は FreeLook カメラ（CinemachineInputAxisController）も使うので Disable しない。
        }

        public LockOnContext GetContext()
        {
            Transform cam = _camera != null ? _camera.transform : transform;
            Vector3 playerPos = _player != null ? _player.position : transform.position;
            return new LockOnContext(playerPos, cam.position, cam.forward);
        }

        public void GatherCandidates(float radius, List<ILockOnTarget> results, bool includeParts = false)
        {
            results.Clear();
            _seen.Clear();
            Vector3 center = _player != null ? _player.position : transform.position;

            int count = Physics.OverlapSphereNonAlloc(center, radius, _overlap, _targetMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                // Collider は胴や頭に付いているので、親をたどって敵ルートの LockOnTarget を探す。
                var target = _overlap[i].GetComponentInParent<LockOnTarget>();
                if (target == null) continue;
                if (_player != null && target.transform.IsChildOf(_player)) continue; // 自分は除外
                if (!_seen.Add(target)) continue;
                if (!includeParts)
                {
                    results.Add(target); // 最初のロックは本体の注視点だけ（いきなり尻尾に付かないように）
                    continue;
                }
                // 切り替え時は部位も候補に並べる（大きな敵の頭・脚・尻尾へ移れる）。
                foreach (var point in target.Points) results.Add(point);
            }
        }

        public void SetLockedTarget(ILockOnTarget target)
        {
            bool wasLocked = _target != null;
            _target = target;

            if (_lockOnCamera != null)
            {
                // ロック開始の瞬間は、ピボットを今のカメラの向きに合わせてから有効化する
                // （いきなり敵の方を向いた状態から始まると、ブレンドが大回りして酔いやすいため）。
                if (target != null && !wasLocked) SnapPivotToCurrentCamera();
                _lockOnCamera.enabled = target != null;
            }
            if (_reticle != null) _reticle.gameObject.SetActive(target != null && !_cinematic);
        }

        public void SetCinematic(bool on)
        {
            _cinematic = on;
            if (_reticle != null) _reticle.gameObject.SetActive(_target != null && !on);
        }

        public ILockOnTarget ResolveTarget(Transform focus)
        {
            if (focus == null) return null;
            // 注視点に付いた LockOnTarget（無ければ親をたどる）。
            // （UnityEngine.Object は ?? だと「破棄済み」を null と見なさないので、明示的に比べる）
            var target = focus.GetComponent<LockOnTarget>();
            if (target == null) target = focus.GetComponentInParent<LockOnTarget>();
            return target;
        }

        // カメラ・マーカーはキャラやアニメの移動が確定した後に更新する。
        // ---------------------------------------------------------------- 背後へ戻す

        CinemachineOrbitalFollow _freeLookOrbit;
        float _recenterLeft;           // 残りの度
        bool _recentering;
        const float RecenterSeconds = 0.2f;
        float _recenterSpeed;

        public void RecenterBehind()
        {
            // FreeLook（OrbitalFollow を持つ CinemachineCamera）を CinemachineCore から探す（GameObject.Find を使わない）。
            if (_freeLookOrbit == null)
            {
                for (int i = 0; i < CinemachineCore.VirtualCameraCount; i++)
                {
                    var vc = CinemachineCore.GetVirtualCamera(i);
                    if (vc != null && vc != _lockOnCamera && vc.TryGetComponent(out CinemachineOrbitalFollow orbit)) { _freeLookOrbit = orbit; break; }
                }
            }
            if (_freeLookOrbit == null || _player == null || _camera == null) return;
            // 今のカメラの向きとプレイヤーの向きの差（水平）だけ、横の軸を回す（軸の値の意味＝束ね方に依らない差分で回す）。
            Vector3 camFwd = _camera.transform.forward;
            camFwd.y = 0f;
            Vector3 playerFwd = _player.forward;
            playerFwd.y = 0f;
            if (camFwd.sqrMagnitude < 1e-4f || playerFwd.sqrMagnitude < 1e-4f) return;
            _recenterLeft = Vector3.SignedAngle(camFwd, playerFwd, Vector3.up);
            _recentering = true;
            _recenterSpeed = Mathf.Abs(_recenterLeft) / RecenterSeconds;
        }

        void UpdateRecenter(float dt)
        {
            if (!_recentering || _freeLookOrbit == null) return;
            float step = Mathf.Sign(_recenterLeft) * Mathf.Min(Mathf.Abs(_recenterLeft), _recenterSpeed * dt);
            _freeLookOrbit.HorizontalAxis.Value = _freeLookOrbit.HorizontalAxis.ClampValue(_freeLookOrbit.HorizontalAxis.Value + step);
            _recenterLeft -= step;
            if (Mathf.Abs(_recenterLeft) < 0.01f) _recentering = false;
        }


        void LateUpdate()
        {
            UpdateRecenter(Time.unscaledDeltaTime);
            UpdateZoom(Time.unscaledDeltaTime);    // 演出の寄り・引き（LockOnView.Zoom.cs）
            UpdateCameraDynamics(Time.deltaTime); // 普段のカメラの回り込み・敵の数で引く・スプリントの画角（LockOnView.Dynamics.cs）
            UpdatePivot(Time.deltaTime);
            UpdateCameraDistance(Time.deltaTime);
            UpdateReticle();
            UpdateExecutionShot(Time.deltaTime); // とどめの組みのカメラ（LockOnView.Execution.cs）
            UpdateShowcase(Time.unscaledDeltaTime); // 仕掛けが動いた時のカット（LockOnView.Showcase.cs）
        }

        /// <summary>対象が 1 より大きいほど（1 を超えた分に比例して）カメラを後ろへ引く。指数追従でなめらかに。</summary>
        float _smoothedDistance;

        void UpdateCameraDistance(float dt)
        {
            if (_follow == null || _target == null) { _smoothedDistance = 0f; return; }
            float extra = Mathf.Max(0f, _target.FramingRadius - 1f);
            // 大きさに応じて引くが、上限で必ず止める（後から足したフィールドは既存シーンで 0 になるので、0 以下は 6m 扱い）。
            // 基準距離そのものが上限より大きくても上限を優先する（実行中に書き換わった距離が保存されて遠くなる事故の保険）。
            float maxDistance = _maxCameraDistance > 0f ? _maxCameraDistance : 6f;
            float desired = Mathf.Min(_baseCameraDistance + extra * _distancePerRadius, maxDistance);
            // 見せ場の間だけ上限を超えて引く（戦闘には戻らない一瞬なので、全身が入ることを優先）。
            if (_cinematic) desired += _cinematicExtraDistance;
            else desired += CloseRangeExtraDistance(); // 敵が近いほど引く（自分と敵の両方を映す）
            float t = 1f - Mathf.Exp(-_distanceSharpness * dt);
            // なめらかに追う距離は別に持ち、演出の寄り・引きはその上に掛ける（一気に引く動きをなめらかさで鈍らせない）。
            if (_smoothedDistance <= 0f) _smoothedDistance = _follow.CameraDistance;
            _smoothedDistance = Mathf.Lerp(_smoothedDistance, desired, t);
            _follow.CameraDistance = _smoothedDistance * ZoomScale * SpaceScale;
        }

        /// <summary>ピボットを「プレイヤーの頭 → 敵の注視点」へ向ける（ロックオンカメラはその真後ろに付く）。</summary>
        void UpdatePivot(float dt)
        {
            if (_cameraPivot == null || _followAnchor == null) return;

            // ロックオン中は少し遅れて付いていく（回避・踏み込みで画面が流れる）。ロックしていない間はぴったり（次のロックの始まりに備える）。
            _cameraPivot.position = _target != null && !_cinematic ? LaggedPivotPosition(dt) : _followAnchor.position;
            if (_target == null) { _pivotInit = false; return; }

            Vector3 toTarget = _target.Position - _cameraPivot.position;
            if (toTarget.sqrMagnitude < 1e-4f) return;

            // 大型ボスの至近距離で真上を見上げて視点が崩れるのを防ぐ：水平距離が近いほど注視点の高さ差を抑える。
            float horizDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            if (!_cinematic && horizDist < 9f)
            {
                float maxUp = Mathf.Lerp(0.55f, 3.0f, Mathf.InverseLerp(2.5f, 9f, horizDist));
                if (toTarget.y > maxUp) toTarget.y = maxUp;
            }

            // 水平の向き(yaw)は敵の方向。上下(pitch)は敵を見る角度に少し見下ろしを足して、範囲内に収める。
            Quaternion look = Quaternion.LookRotation(toTarget, Vector3.up);
            Vector3 euler = look.eulerAngles;
            // 大きな相手ほど少し上から見下ろす（頭から足元まで入れやすくする）。
            float sizePitch = Mathf.Max(0f, _target.FramingRadius - 1f) * _pitchPerRadius;
            float pitch = Mathf.DeltaAngle(0f, euler.x) + _pitchBias + sizePitch; // 0..360 → -180..180 に直してから足す
            // 見せ場の間は見上げを広く許す（空から降りてくるボスを画面に入れる）。見下ろしの足し分も付けない。
            if (_cinematic) pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), _cinematicPitchClamp.x, _cinematicPitchClamp.y);
            else
            {
                // 近距離（特に大型ボス密着時）は最低 +6° の見下ろしを保ち、地面に潜って見上げるのを防ぐ。
                float minPitch = horizDist < 7.5f ? Mathf.Lerp(6f, _pitchClamp.x, Mathf.InverseLerp(3f, 7.5f, horizDist)) : _pitchClamp.x - LookUpAllowance();
                pitch = Mathf.Clamp(pitch, minPitch, _pitchClamp.y);
            }
            Quaternion desired = Quaternion.Euler(pitch, euler.y, 0f);

            // フレームレートに依存しない指数的な追従（1 - e^(-k*dt)）。見せ場は実時間（撃破のスロー中も回り込む）。
            float sharp = _cinematic ? _cinematicTurnSharpness : _pivotTurnSharpness;
            float t = 1f - Mathf.Exp(-sharp * (_cinematic ? Time.unscaledDeltaTime : dt));
            _cameraPivot.rotation = Quaternion.Slerp(_cameraPivot.rotation, desired, t);
        }

        /// <summary>ピボットの向きを今の実カメラの向きへそろえる（ロック開始時のブレンドを自然にする）。</summary>
        void SnapPivotToCurrentCamera()
        {
            if (_cameraPivot == null || _camera == null) return;
            if (_followAnchor != null) _cameraPivot.position = _followAnchor.position;
            Vector3 e = _camera.transform.eulerAngles;
            _cameraPivot.rotation = Quaternion.Euler(e.x, e.y, 0f);
        }

        /// <summary>マーカーを敵の注視点の画面位置へ置く。カメラの背後にいる時は隠す。</summary>
        void UpdateReticle()
        {
            if (_reticle == null || _camera == null || _target == null) return;

            Vector3 screen = _camera.WorldToScreenPoint(_target.Position);
            bool visible = screen.z > 0f;
            if (_reticle.gameObject.activeSelf != visible) _reticle.gameObject.SetActive(visible);
            // Screen Space - Overlay の Canvas では、RectTransform.position がそのまま画面ピクセル座標になる。
            if (visible) _reticle.position = new Vector3(screen.x, screen.y, 0f);
            if (visible && _reticleDistance != null && _player != null)
                _reticleDistance.text = Vector3.Distance(_player.position, _target.Position).ToString("0.0") + "m";
        }
    }
}

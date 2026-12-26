using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// カメラの動き（2026-10-21「フロム系のゲームと何が違うかなーと考えたら、カメラが全然動かないこと。
    /// ボスや武将戦はもちろん、雑魚敵も平面的で動きがない」）。
    ///
    /// 今までのカメラは、普段は右スティックで回した所に止まったまま・ロックオン中はプレイヤーの頭にぴったり付いて敵を向くだけで、
    /// 動き回っても画面がほとんど変わらなかった。フロム系（ダクソ・エルデンリング）のカメラがやっていること：
    ///
    /// 【普段のカメラ（FreeLook）】
    ///   ①進む向きの後ろへ回り込む：走っている時に右スティックを離して <see cref="_followDelay"/> 秒たつと、カメラが進む向きの後ろへ
    ///     ゆっくり回り込む（エルデンリングと同じ。速く走るほど速く回る、真正面へ走ってくる時＝向きの差が大きい時は回らない）。
    ///   ②戦いの間合い：周り 10m の敵の数だけ少し引いて高くなる（囲まれた様子が見える。1 体ごとに 7%・最大 35%）。
    ///   ③速さ：スプリント中は画角を広げる（速さが出る）。
    /// 【ロックオン中】
    ///   ④遅れて付いてくる：ピボットがプレイヤーの頭へ <see cref="_lockPivotLag"/> 秒の遅れで付いていく＝回避・踏み込みで画面が流れる。
    ///   ⑤間合い：敵が近いほど引く（3m で +1.6m）＝自分と敵の両方が映る。
    ///   ⑥見上げ：敵が自分より高い（空のボス・跳んだ敵・屋根の上の敵）ほど見上げを許す（最大 -35°）。
    /// どれも実時間ではなくゲームの時間で動かす（ヒットストップ中は止まる＝止まった手応えが崩れない）。
    /// </summary>
    public sealed partial class LockOnView
    {
        [Header("カメラの動き（フロム系）")]
        [Tooltip("右スティックを離してから、カメラが進む向きの後ろへ回り込み始めるまで(秒)")]
        [SerializeField] float _followDelay = 0.9f;
        [Tooltip("回り込む速さの上限(度/秒)。走りの速さに比例し、スプリントで最大")]
        [SerializeField] float _followMaxSpeed = 70f;
        [Tooltip("回り込むのは、カメラと進む向きの差がこれより小さい時だけ(度)。真正面へ走ってくる時は回らない")]
        [SerializeField] float _followMaxAngle = 125f;
        [Tooltip("周りの敵 1 体ごとにカメラを引く割合（半径・高さ）")]
        [SerializeField] float _combatZoomPerEnemy = 0.07f;
        [Tooltip("敵の数で引く割合の上限（無双の密集時にプレイヤーを見失わないよう広めに引く）")]
        [SerializeField] float _combatZoomMax = 0.58f;
        [Tooltip("スプリント中に広げる画角(度)")]
        [SerializeField] float _sprintFov = 7f;
        [Tooltip("ロックオン中、ピボットがプレイヤーの頭へ追いつくまでの時間(秒)。0 ならぴったり")]
        [SerializeField] float _lockPivotLag = 0.14f;
        [Tooltip("ロックオン中、敵がとても近い時に引く距離(m)")]
        [SerializeField] float _closeExtraDistance = 1.6f;

        // FreeLook の元の軌道（敵の数で引く時の基準）。
        bool _orbitsCached;
        Cinemachine3OrbitRig.Settings _baseOrbits;
        float _combatZoom;        // 今の引き具合（0..）
        float _combatScanTimer;
        int _nearbyEnemies;
        float _fovOffset;         // 今足している画角（差分で足す＝画角の押し込み・演出のカメラを壊さない）
        float _lastLookTime = -99f;
        Vector3 _lastPlayerPos;
        float _playerSpeed;       // 水平の速さ(m/s)、なめらかに
        Vector3 _pivotVelocity;   // ロックオンのピボットの遅れ（SmoothDamp）
        bool _pivotInit;
        readonly System.Collections.Generic.HashSet<TinkerTinker.Combat.IHittable> _seenOwners = new();

        /// <summary>LateUpdate から呼ぶ：普段のカメラとロックオンの動き。</summary>
        void UpdateCameraDynamics(float dt)
        {
            if (dt <= 0f) return;
            FindFreeLook();
            TrackPlayerMotion(dt);
            ScanEnemies(dt);
            UpdateFreeLookFollow(dt);
            UpdateSpace(dt);       // 場所の広さ（LockOnView.Space.cs）
            UpdateCombatZoom(dt);
            UpdateSpeedFov(dt);
        }

        void FindFreeLook()
        {
            if (_freeLookOrbit == null)
            {
                for (int i = 0; i < CinemachineCore.VirtualCameraCount; i++)
                {
                    var vc = CinemachineCore.GetVirtualCamera(i);
                    if (vc != null && vc != _lockOnCamera && vc.TryGetComponent(out CinemachineOrbitalFollow orbit)) { _freeLookOrbit = orbit; break; }
                }
            }
            if (_freeLookOrbit != null && !_orbitsCached)
            {
                _baseOrbits = _freeLookOrbit.Orbits;
                _orbitsCached = true;
            }
        }

        void TrackPlayerMotion(float dt)
        {
            if (_player == null) return;
            Vector3 p = _player.position;
            Vector3 d = p - _lastPlayerPos;
            d.y = 0f;
            _lastPlayerPos = p;
            float speed = d.magnitude / dt;
            if (speed > 30f) speed = 0f; // ワープ（灯火台・復活）は数えない
            _playerSpeed = Mathf.Lerp(_playerSpeed, speed, 1f - Mathf.Exp(-8f * dt));
            // 右スティック（マウス）を触った時刻。
            if (_lookAction != null && _lookAction.action.ReadValue<Vector2>().sqrMagnitude > 0.01f) _lastLookTime = Time.time;
        }

        /// <summary>周り 10m の敵の数（0.25 秒おき）。Hurtbox の持ち主ごとに 1 体。</summary>
        void ScanEnemies(float dt)
        {
            _combatScanTimer -= dt;
            if (_combatScanTimer > 0f || _player == null) return;
            _combatScanTimer = 0.25f;
            // 敵 1 体＝食らい判定（Hurtbox）の持ち主 1 つ（雑魚には LockOnTarget が無く、Animator も兄弟にあるので、Hurtbox の Owner で数える）。
            _seenOwners.Clear();
            int count = Physics.OverlapSphereNonAlloc(_player.position, 10f, _overlap, _targetMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                if (!_overlap[i].enabled || _overlap[i].transform.IsChildOf(_player)) continue;
                var hb = _overlap[i].GetComponent<TinkerTinker.Combat.Hurtbox>();
                if (hb != null && hb.Owner != null) _seenOwners.Add(hb.Owner);
            }
            _nearbyEnemies = _seenOwners.Count;
        }

        /// <summary>①走っている時、右スティックを離していれば進む向きの後ろへゆっくり回り込む。</summary>
        void UpdateFreeLookFollow(float dt)
        {
            if (_freeLookOrbit == null || _target != null || _recentering || _cinematic || _player == null || _camera == null) return;
            if (Time.time - _lastLookTime < _followDelay || _playerSpeed < 2f) return;
            Vector3 camFwd = _camera.transform.forward;
            camFwd.y = 0f;
            Vector3 heading = _player.forward;
            heading.y = 0f;
            if (camFwd.sqrMagnitude < 1e-4f || heading.sqrMagnitude < 1e-4f) return;
            float err = Vector3.SignedAngle(camFwd, heading, Vector3.up);
            if (Mathf.Abs(err) > _followMaxAngle || Mathf.Abs(err) < 2f) return;
            // 走り（4m/s）で上限の半分、スプリント（8m/s）で上限。差が大きいほど速く（ただし上限で頭打ち）。
            float speedK = Mathf.Clamp01(_playerSpeed / 8f);
            float rate = Mathf.Min(_followMaxSpeed * speedK, Mathf.Abs(err) * 1.6f);
            float step = Mathf.Sign(err) * Mathf.Min(Mathf.Abs(err), rate * dt);
            _freeLookOrbit.HorizontalAxis.Value = _freeLookOrbit.HorizontalAxis.ClampValue(_freeLookOrbit.HorizontalAxis.Value + step);
        }

        /// <summary>②周りの敵の数だけ FreeLook の軌道を少し広く高く（囲まれた様子が見える）。</summary>
        void UpdateCombatZoom(float dt)
        {
            if (_freeLookOrbit == null || !_orbitsCached) return;
            // シーンに古い上限(0.35)が残っていても、無双の密集時は最低 0.58 まで後ろ・高めへ引いてプレイヤーの視認性を保つ。
            float maxZoom = Mathf.Max(_combatZoomMax, 0.58f);
            float want = Mathf.Min(maxZoom, _nearbyEnemies * _combatZoomPerEnemy);
            _combatZoom = Mathf.Lerp(_combatZoom, want, 1f - Mathf.Exp(-1.5f * dt)); // ゆっくり（1 秒弱）で寄る・引く
            float k = (1f + _combatZoom) * ZoomScale * SpaceScale; // 演出の寄り・引き（Zoom.cs）・場所の広さ（Space.cs）も掛ける
            var o = _baseOrbits;
            o.Top.Radius *= k; o.Center.Radius *= k; o.Bottom.Radius *= k;
            o.Top.Height *= k; o.Center.Height *= k; // 下段は高さを変えない（見上げの視点を保つ）
            _freeLookOrbit.Orbits = o;
        }

        /// <summary>③スプリントで画角を広げる（全部のカメラへ差分で足す）。</summary>
        void UpdateSpeedFov(float dt)
        {
            float want = _playerSpeed > 6.2f && !_cinematic ? _sprintFov : 0f;
            float next = Mathf.Lerp(_fovOffset, want, 1f - Mathf.Exp(-3f * dt));
            float delta = next - _fovOffset;
            _fovOffset = next;
            if (Mathf.Abs(delta) < 1e-4f) return;
            if (_freeLookOrbit != null && _freeLookOrbit.TryGetComponent(out CinemachineCamera free)) free.Lens.FieldOfView += delta;
            if (_lockOnCamera != null) _lockOnCamera.Lens.FieldOfView += delta;
        }

        /// <summary>④ロックオンのピボットの位置：プレイヤーの頭へ少し遅れて付いていく。</summary>
        Vector3 LaggedPivotPosition(float dt)
        {
            Vector3 head = _followAnchor.position;
            if (!_pivotInit || _lockPivotLag <= 0f || (_cameraPivot.position - head).sqrMagnitude > 25f)
            {
                _pivotInit = true;
                _pivotVelocity = Vector3.zero;
                return head;
            }
            return Vector3.SmoothDamp(_cameraPivot.position, head, ref _pivotVelocity, _lockPivotLag, Mathf.Infinity, dt);
        }

        /// <summary>⑤敵が近いほど引く距離(m)。大型ボス密着時はさらに広めに引いて視界を保つ。</summary>
        float CloseRangeExtraDistance()
        {
            if (_target == null || _player == null) return 0f;
            Vector3 d = _target.Position - _player.position;
            d.y = 0f;
            float bossExtra = _target.FramingRadius > 1.5f ? 1.8f : 0f;
            return Mathf.Lerp(_closeExtraDistance + bossExtra, 0f, Mathf.InverseLerp(3f, 10f, d.magnitude));
        }

        /// <summary>⑥敵が空中に高くいる時だけ見上げを許す（地上の大型ボス密着で見上げて視点が崩れるのを防ぐ）。</summary>
        float LookUpAllowance()
        {
            if (_target == null || _followAnchor == null) return 0f;
            Vector3 d = _target.Position - _followAnchor.position;
            float horiz = new Vector2(d.x, d.z).magnitude;
            if (horiz < 6f) return 0f;
            return Mathf.Clamp((d.y - 4.5f) * 3.5f, 0f, 22f);
        }
    }
}

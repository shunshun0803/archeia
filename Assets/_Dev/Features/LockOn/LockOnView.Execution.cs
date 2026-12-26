using Unity.Cinemachine;
using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// とどめの組みのカメラ（2026-10-25）。組みの間だけ、二人を横から収める別のカメラに切り替える。
    ///
    /// 【なぜ】いつものロックオンのカメラはプレイヤーの背後から敵を見るので、組みで敵を目の前 1.3m に置くと、
    /// 大きな重装兵・隊長の体が画面いっぱいになり、何をしているか見えなかった（撮影で確認）。
    /// ソウル系の処刑と同じく、二人を結ぶ線の真横（少し斬る側寄り・少し上）から、ゆっくり回り込みながら寄る。
    ///
    /// 【作り方】StoryView の目覚めのカメラと同じ：CinemachineCamera を必要になった時に作り、Body/Aim は付けずに LateUpdate で
    /// 位置と向きを直接書く。Priority を高くして有効な間だけ映る。入りは切り替え（カット＝一撃の重さ）、戻りはいつものブレンド。
    /// 時間はゲームの時間（ヒットストップ中はカメラも止まる＝止まった手応えが崩れない。ヒットストップの分だけ長く映る）。
    /// </summary>
    public sealed partial class LockOnView
    {
        [Header("とどめの組みのカメラ")]
        [Tooltip("二人の真ん中からカメラまでの距離(m)：始め → 終わり（ゆっくり寄る）")]
        [SerializeField] Vector2 _executionDistance = new Vector2(4.6f, 3.6f);
        [Tooltip("カメラの高さ(m、足元から)")]
        [SerializeField] float _executionHeight = 1.7f;
        [Tooltip("見る所の高さ(m、足元から)")]
        [SerializeField] float _executionLookHeight = 1.05f;
        [Tooltip("真横から斬る側へずらす角度(度)＝斬る側の背中越しではなく、斬る側の顔が少し見える")]
        [SerializeField] float _executionAngle = 28f;
        [Tooltip("組みの間に回り込む角度(度)")]
        [SerializeField] float _executionOrbit = 14f;
        [Tooltip("画角(度)。少し望遠＝二人が大きく映る")]
        [SerializeField] float _executionFov = 42f;

        CinemachineCamera _executionCamera;
        Vector3 _execAttacker, _execVictim;
        Vector3 _execSide;          // 二人を結ぶ線の真横（どちら側から撮るか）
        float _execTime, _execSeconds;
        bool _execActive;
        CinemachineBrain _execBrain;
        CinemachineBlendDefinition _execSavedBlend;
        int _execRestoreFrames;

        CinemachineCamera ExecutionCamera()
        {
            if (_executionCamera != null) return _executionCamera;
            var go = new GameObject("ExecutionCamera");
            go.transform.SetParent(transform, false);
            _executionCamera = go.AddComponent<CinemachineCamera>();
            _executionCamera.Priority = 90; // 目覚めの演出(100)より下、普段・ロックオンより上
            var lens = _executionCamera.Lens;
            lens.FieldOfView = _executionFov;
            _executionCamera.Lens = lens;
            _executionCamera.enabled = false;
            return _executionCamera;
        }

        /// <summary>撮り方（距離 始め→終わり・カメラの高さ・見る高さ・真横から寄せる角度（正＝斬る側へ）・回り込み・見る所の寄せ（0.5＝真ん中、1＝倒された側））。</summary>
        struct PairShot
        {
            public Vector2 Distance;
            public float Height, LookHeight, Angle, Orbit, VictimWeight;
            public bool CutBack; // 戻りもカット（一瞬差し込む絵）。false ならいつものブレンドで戻る
        }

        PairShot _shot;

        PairShot ExecutionProfile => new PairShot
        {
            Distance = _executionDistance, Height = _executionHeight, LookHeight = _executionLookHeight,
            Angle = _executionAngle, Orbit = _executionOrbit, VictimWeight = 0.5f,
        };

        /// <summary>
        /// 決めの一撃のカット（2026-10-27、TASKS.md B）：倒された側の斜め前の低い所から見上げる（倒した側も奥に入る）。
        /// スロー（実時間 0.8 秒・0.3 倍）の間だけ映し、素早く回り込む＝プレイの画面と違う絵が一瞬差し込まれる。
        /// </summary>
        static readonly PairShot FinisherProfile = new PairShot
        {
            Distance = new Vector2(3.4f, 2.7f), Height = 0.65f, LookHeight = 1.15f, Angle = -38f, Orbit = -22f, VictimWeight = 0.65f, CutBack = true,
        };

        /// <summary>決めの一撃のカットの長さ（ゲームの時間）：スロー 0.8 秒×0.3＋戻ってすぐの少し。</summary>
        const float FinisherCutSeconds = 0.3f;

        public void PlayFinisherCut(Vector3 attacker, Vector3 victim)
        {
            if (_execActive) return; // 組みのカメラを映している最中は割り込まない
            StartPairShot(attacker, victim, FinisherCutSeconds, FinisherProfile);
        }

        public void PlayExecutionShot(Vector3 attacker, Vector3 victim, float seconds) =>
            StartPairShot(attacker, victim, Mathf.Max(0.5f, seconds), ExecutionProfile);

        void StartPairShot(Vector3 attacker, Vector3 victim, float seconds, in PairShot shot)
        {
            _shot = shot;
            _execAttacker = attacker;
            _execVictim = victim;
            _execTime = 0f;
            _execSeconds = Mathf.Max(0.1f, seconds);
            Vector3 axis = victim - attacker;
            axis.y = 0f;
            axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : Vector3.forward;
            // 撮る側は、今のカメラがいる側（線を越えて反対から撮ると、画面の左右が入れ替わって分かりにくい）。
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            var main = Camera.main;
            if (main != null && Vector3.Dot(main.transform.position - (attacker + victim) * 0.5f, side) < 0f) side = -side;
            // 壁・柱が間に入る側なら反対から。
            if (Blocked(side, axis) && !Blocked(-side, axis)) side = -side;
            _execSide = side;
            var cam = ExecutionCamera();
            PlaceExecutionCamera();
            CutNextBlend();
            cam.enabled = true;
            _execActive = true;
        }

        /// <summary>CinemachineBrain の既定のブレンドを 2 フレームだけ「切り替え」にする（入り・決めのカットの戻り）。</summary>
        void CutNextBlend()
        {
            var main = Camera.main;
            if (main == null || !main.TryGetComponent(out CinemachineBrain brain)) return;
            if (_execRestoreFrames <= 0) _execSavedBlend = brain.DefaultBlend; // 切り替え中に重ねても元のブレンドを失わない
            _execBrain = brain;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            _execRestoreFrames = 2;
        }

        public void StopExecutionShot()
        {
            _execActive = false;
            if (_executionCamera != null) _executionCamera.enabled = false;
        }

        /// <summary>LateUpdate から呼ぶ。</summary>
        void UpdateExecutionShot(float dt)
        {
            if (_execRestoreFrames > 0 && --_execRestoreFrames == 0 && _execBrain != null) _execBrain.DefaultBlend = _execSavedBlend;
            if (!_execActive) return;
            _execTime += dt;
            if (_execTime >= _execSeconds)
            {
                if (_shot.CutBack) CutNextBlend();
                StopExecutionShot();
                return;
            }
            PlaceExecutionCamera();
        }

        /// <summary>二人の真ん中の真横（斬る側へ _executionAngle 寄せる）に置き、時間とともに回り込みながら寄る。</summary>
        void PlaceExecutionCamera()
        {
            if (_executionCamera == null) return;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_execTime / _execSeconds));
            Vector3 dir = CameraDir(_execSide, s);
            Vector3 mid = Vector3.Lerp(_execAttacker, _execVictim, _shot.VictimWeight);
            Vector3 look = mid + Vector3.up * _shot.LookHeight;
            float dist = Mathf.Lerp(_shot.Distance.x, _shot.Distance.y, s);
            // 壁・柱に当たるなら手前で止める（カメラが壁の中に入らない）。
            Vector3 ray = dir * dist + Vector3.up * (_shot.Height - _shot.LookHeight);
            if (Physics.SphereCast(look, 0.25f, ray.normalized, out var hit, ray.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore))
                ray = ray.normalized * Mathf.Max(1.2f, hit.distance - 0.1f);
            Vector3 pos = look + ray;
            _executionCamera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        }

        /// <summary>カメラの向き（真ん中から見たカメラの方向）：真横を斬る側へ寄せ、回り込みの分だけ回す。</summary>
        Vector3 CameraDir(Vector3 side, float s)
        {
            Vector3 toAttacker = _execAttacker - _execVictim;
            toAttacker.y = 0f;
            // side から斬る側（toAttacker）へ寄せる向きに回す＝回す角度の符号は side と toAttacker の位置関係で決まる。
            float sign = Mathf.Sign(Vector3.Dot(Vector3.Cross(side, toAttacker), Vector3.up));
            float angle = sign * (_shot.Angle - _shot.Orbit * s);
            return Quaternion.AngleAxis(angle, Vector3.up) * side;
        }

        bool Blocked(Vector3 side, Vector3 axis)
        {
            Vector3 look = Vector3.Lerp(_execAttacker, _execVictim, _shot.VictimWeight) + Vector3.up * _shot.LookHeight;
            Vector3 ray = side * _shot.Distance.x + Vector3.up * (_shot.Height - _shot.LookHeight);
            return Physics.SphereCast(look, 0.25f, ray.normalized, out var hit, ray.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore)
                   && hit.distance < 2.5f;
        }

        /// <summary>カメラを遮る物（地形・建物）。</summary>
        static int ObstacleMask => LayerMask.GetMask("Default", "Environment");
    }
}

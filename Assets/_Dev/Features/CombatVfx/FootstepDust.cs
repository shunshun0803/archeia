using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 走っている時の足元の砂煙。足が地面に着いた瞬間に、その足元へ小さな土煙を出す。
    ///
    /// 【なぜ「着地の検出」なのか】
    /// 一定間隔や移動距離ごとに出す方式（ParticleSystem の Rate over Distance）は簡単だが、
    /// 足の動きと関係なく出るので「足音と合っていない煙」になる。BotW/原神のように“蹴った場所から煙が立つ”には、
    /// 実際に足が接地したフレームで出す必要がある。
    ///
    /// 【検出方法：Humanoid の足ボーンの高さ】
    /// Animator.GetBoneTransform(LeftFoot/RightFoot) で足首ボーンを取り、キャラの接地面（ルートの y）からの高さを見る。
    ///  ・足が「上がった」（高さ > 上げ判定）→ 次の着地を待つ状態へ
    ///  ・待っている足が「下りた」（高さ < 着地判定）→ 着地！ 砂煙を出す
    /// 判定を 2 段（ヒステリシス）にしているのは、しきい値付近で高さが揺れても 1 歩で何度も出ないようにするため。
    /// 足首ボーンは足裏より少し上にあるので、しきい値は「立ち姿勢の足首の高さ」を起動時に測って、それ基準で決める。
    ///
    /// 【砂煙の描画】シーンの ParticleSystem（Emission は 0、World シミュレーション）を <see cref="ParticleSystem.Emit(ParticleSystem.EmitParams, int)"/>
    /// で手動発生させる。見た目（色・大きさ・寿命・マテリアル）は ParticleSystem 側で調整できる。
    ///
    /// 【駆動】<see cref="CombatVfxDirector"/> が PlayerModel.PlanarSpeed / IsSprinting を購読して <see cref="SetMotion"/> を呼ぶ。
    /// 歩きでは出さず、走り以上の速さの時だけ出す。スプリント中は量と勢いを増やす。
    /// </summary>
    public sealed class FootstepDust : MonoBehaviour
    {
        [Header("参照")]
        [Tooltip("キャラの Animator（Humanoid）。足ボーンの位置を取る")]
        [SerializeField] Animator _animator;

        [Tooltip("接地面の基準にするキャラのルート（CharacterController の付いた Player）。この y を地面の高さとみなす")]
        [SerializeField] Transform _groundReference;

        [Tooltip("砂煙の ParticleSystem。Emission は 0 にして、ここから手動で Emit する")]
        [SerializeField] ParticleSystem _dust;

        [Header("着地判定（立ち姿勢の足首の高さからの差, m）")]
        [Tooltip("足首がこれより低くなったら着地とみなす")]
        [SerializeField] float _plantOffset = 0.04f;

        [Tooltip("足首がこれより高くなったら『足が上がった』とみなし、次の着地を受け付ける")]
        [SerializeField] float _liftOffset = 0.10f;

        [Header("出し方")]
        [Tooltip("この速さ(m/s)以上で走っている時だけ砂煙を出す（歩きでは出さない）")]
        [SerializeField] float _minSpeed = 2.5f;

        [Tooltip("1 歩で出す粒の数（通常の走り）")]
        [SerializeField] int _countRun = 3;

        [Tooltip("1 歩で出す粒の数（スプリント）")]
        [SerializeField] int _countSprint = 6;

        [Tooltip("粒が後ろへ流れる速さ(m/s)。蹴り出しで後方へ土が舞う感じ")]
        [SerializeField] float _backwardSpeed = 0.6f;

        [Tooltip("粒が横・上へ散る速さの幅(m/s)")]
        [SerializeField] float _spreadSpeed = 0.5f;

        [Tooltip("スプリント時に速さと大きさへ掛ける倍率")]
        [SerializeField] float _sprintMultiplier = 1.5f;

        // 足 1 本ぶんの状態。
        struct FootState
        {
            public Transform Bone;
            public bool WaitingForPlant; // 足が上がっていて、次の着地を待っているか
        }

        FootState _left;
        FootState _right;
        float _standingAnkleHeight; // 立ち姿勢での足首の高さ（着地判定の基準）
        float _speed;               // 今の水平速度（Director から）
        bool _sprinting;            // スプリント中か（Director から）

        void Start()
        {
            // Start で取るのは、Animator の初期化（Awake）が終わってから足ボーンを参照したいため。
            if (_animator == null || !_animator.isHuman)
            {
                Debug.LogWarning("[FootstepDust] Humanoid の Animator が未設定です。砂煙が出ません。", this);
                enabled = false;
                return;
            }
            if (_groundReference == null) _groundReference = _animator.transform;

            _left.Bone = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _right.Bone = _animator.GetBoneTransform(HumanBodyBones.RightFoot);

            // 立ち姿勢での足首の高さ＝両足の低い方。起動直後は Idle で立っている前提。
            float ground = _groundReference.position.y;
            _standingAnkleHeight = Mathf.Min(_left.Bone.position.y, _right.Bone.position.y) - ground;
        }

        /// <summary>今の移動状態を渡す（Director が PlanarSpeed / IsSprinting の変化で呼ぶ）。</summary>
        /// <summary>
        /// 足が着地した（位置・今の移動速度・スプリント中か）。歩きでも出す（砂煙は走りだけ）＝足音のきっかけ。
        /// 止まっている時（速度 <see cref="MinStepSpeed"/> 未満）の足の上げ下げは出さない（待機モーションで鳴らない）。
        /// </summary>
        public event System.Action<Vector3, float, bool> Planted;

        const float MinStepSpeed = 0.4f;

        public void SetMotion(float planarSpeed, bool sprinting)
        {
            _speed = planarSpeed;
            _sprinting = sprinting;
        }

        // 足ボーンの位置はアニメ適用後に確定するので LateUpdate で見る。
        void LateUpdate()
        {
            float ground = _groundReference.position.y;
            UpdateFoot(ref _left, ground);
            UpdateFoot(ref _right, ground);
        }

        void UpdateFoot(ref FootState foot, float ground)
        {
            if (foot.Bone == null) return;

            // 立ち姿勢の足首の高さを 0 とした、今の足の持ち上がり量。
            float lift = foot.Bone.position.y - ground - _standingAnkleHeight;

            if (lift > _liftOffset)
            {
                // 足が上がった → 次の着地を待つ。
                foot.WaitingForPlant = true;
            }
            else if (foot.WaitingForPlant && lift < _plantOffset)
            {
                // 上がっていた足が下りた → 着地。走っている時だけ砂煙を出す。
                foot.WaitingForPlant = false;
                if (_speed >= MinStepSpeed) Planted?.Invoke(foot.Bone.position, _speed, _sprinting);
                if (_speed >= _minSpeed)
                {
                    EmitDust(foot.Bone.position, ground);
                }
            }
        }

        /// <summary>
        /// 着地の砂煙：足元から輪に広がる（2026-10-28、重い着地）。count 個を周りへ均等に、speed(m/s) で外へ・少し上へ。
        /// </summary>
        public void Burst(Vector3 position, int count, float speed)
        {
            if (_dust == null) return;
            Vector3 origin = new Vector3(position.x, _groundReference != null ? _groundReference.position.y + 0.05f : position.y + 0.05f, position.z);
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.5f) / count * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ep.position = origin + dir * 0.25f;
                ep.velocity = dir * speed * Random.Range(0.7f, 1.1f) + Vector3.up * Random.Range(0.2f, 0.6f);
                ep.startSize = _dust.main.startSize.constantMax * Random.Range(1.1f, 1.6f);
                _dust.Emit(ep, 1);
            }
        }

        void EmitDust(Vector3 footPos, float ground)
        {
            if (_dust == null) return;

            float mul = _sprinting ? _sprintMultiplier : 1f;
            int count = _sprinting ? _countSprint : _countRun;

            // 蹴り出しの反対＝キャラの後方へ流す。
            Vector3 back = -_groundReference.forward;
            // 地面すれすれ（少し浮かせて床にめり込ませない）。
            Vector3 origin = new Vector3(footPos.x, ground + 0.05f, footPos.z);

            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                // 足元に少しばらつかせて置き、後方＋ランダムな横・上方向へ飛ばす。
                Vector2 jitter = Random.insideUnitCircle * 0.12f;
                ep.position = origin + new Vector3(jitter.x, 0f, jitter.y);

                Vector3 spread = Random.insideUnitSphere * _spreadSpeed;
                spread.y = Mathf.Abs(spread.y); // 下向きには飛ばさない
                ep.velocity = (back * _backwardSpeed + spread) * mul;

                // 大きさは ParticleSystem の Start Size を基準に、スプリント時だけ大きくする。
                ep.startSize = _dust.main.startSize.constantMax * Random.Range(0.7f, 1f) * mul;
                ep.applyShapeToPosition = false;

                _dust.Emit(ep, 1);
            }
        }
    }
}

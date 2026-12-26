using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 昇降機（第 5 章の船渠 → 高い桟道）。縦穴の中を床（_platform）が上下する。動きの決まりは <see cref="LiftModel"/>（純粋ロジック）。
    ///
    /// 【乗っているプレイヤーを運ぶ】CharacterController は動く床に勝手に乗らないので、FortressPresenter が床の動いた分（<see cref="LastDelta"/>）
    ///   を乗っている間だけ Displace する（床の上＝水平が板の内側で、足が床面の近く）。
    /// 【操作】下の乗り場（_bottomStand）と上の乗り場（_topStand）で ↑ / G。床がいる端なら「乗る（反対の端へ送る）」、反対の端なら「呼ぶ」。
    /// </summary>
    public sealed class FortressLift : MonoBehaviour
    {
        [SerializeField] Transform _platform;
        [SerializeField] Transform _bottomStand;
        [SerializeField] Transform _topStand;
        [SerializeField] float _travel = 11f;
        [SerializeField] float _platformHalf = 2.3f;

        LiftModel _model;
        float _bottomY;

        public Transform Platform => _platform;
        public Vector3 BottomStand => _bottomStand != null ? _bottomStand.position : transform.position;
        public Vector3 TopStand => _topStand != null ? _topStand.position : transform.position + Vector3.up * _travel;
        public bool Moving => _model != null && _model.Moving;
        public bool AtBottom => _model == null || _model.AtBottom;
        public bool AtTop => _model != null && _model.AtTop;
        public bool EverMoved { get; private set; }

        /// <summary>このフレームに床が動いた量（上下）。乗っているプレイヤーを同じだけ動かす。</summary>
        public float LastDelta { get; private set; }

        public float PlatformTop => _platform != null ? _platform.position.y : 0f;

        public void Configure(Transform platform, Transform bottomStand, Transform topStand, float travel)
        {
            _platform = platform; _bottomStand = bottomStand; _topStand = topStand; _travel = travel;
        }

        void Awake()
        {
            _model = new LiftModel(_travel);
            _bottomY = _platform != null ? _platform.position.y : 0f;
        }

        /// <summary>動いていなければ送れる。</summary>
        public bool CanSend => _model != null && !_model.Moving;

        /// <summary>反対の端へ送る。送れたら true。</summary>
        public bool SendOpposite()
        {
            if (_model == null || !_model.SendOpposite()) return false;
            EverMoved = true;
            return true;
        }

        /// <summary>床の上にいるか（水平が板の内側で、足が床面から 0.9m 以内）。</summary>
        public bool IsRiding(Vector3 feet)
        {
            if (_platform == null) return false;
            Vector3 d = feet - _platform.position;
            float dy = feet.y - _platform.position.y;
            d.y = 0f;
            return d.magnitude <= _platformHalf * 1.35f && dy > -0.6f && dy < 0.9f;
        }

        void Update()
        {
            if (_model == null || _platform == null) { LastDelta = 0f; return; }
            float before = _model.Position;
            _model.Tick(Time.deltaTime);
            LastDelta = _model.Position - before;
            var p = _platform.position;
            p.y = _bottomY + _model.Position;
            _platform.position = p;
        }
    }
}

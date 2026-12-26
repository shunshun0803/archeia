using UnityEngine;

namespace TinkerTinker.Puzzle
{
    /// <summary>
    /// 鏡の台（光の導管の謎解き）。近づいて ↑ / G で 90° ずつ回す（GameFlowPresenter が案内と入力を扱う）。
    /// 頭の結晶（_head）が向いている向きへ、当たった光を送る。光が当たっている間は光の溝が明るく光る。
    /// </summary>
    public sealed class MirrorPedestal : MonoBehaviour
    {
        [Tooltip("回る頭（向き＝光を送る向き。+Z が向き）")]
        [SerializeField] Transform _head;
        [Tooltip("光が当たると明るくなる光の溝")]
        [SerializeField] Renderer[] _glows;
        [Tooltip("回せる距離(m)")]
        [SerializeField] float _range = 3f;
        [Tooltip("始めの向き（0=北 1=東 2=南 3=西）")]
        [SerializeField] int _initialDirection;
        [ColorUsage(false, true)] [SerializeField] Color _idleColor = new Color(0.25f, 0.9f, 1.4f);
        [ColorUsage(false, true)] [SerializeField] Color _litColor = new Color(1.2f, 3.2f, 4f);
        [Tooltip("頭が回る速さ(度/秒)")]
        [SerializeField] float _turnSpeed = 360f;

        static readonly int GlowColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock _mpb;
        float _yaw;

        public int Direction { get; private set; }
        public int InitialDirection => _initialDirection;
        public float Range => _range;
        public Vector3 Position => transform.position;
        public Vector2 PositionXZ => new Vector2(transform.position.x, transform.position.z);

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(Transform head, Renderer[] glows, int initialDirection)
        {
            _head = head;
            _glows = glows;
            _initialDirection = initialDirection;
        }

        void Awake()
        {
            SetDirection(_initialDirection, true);
        }

        /// <summary>向きを変える（instant＝すぐ合わせる。保存から戻す時）。</summary>
        public void SetDirection(int dir, bool instant = false)
        {
            Direction = ((dir % 4) + 4) % 4;
            if (instant) { _yaw = Direction * 90f; ApplyYaw(); }
        }

        public void Rotate() => SetDirection(Direction + 1);

        public void SetLit(bool lit)
        {
            if (_glows == null) return;
            _mpb ??= new MaterialPropertyBlock();
            foreach (var r in _glows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(GlowColorId, lit ? _litColor : _idleColor);
                r.SetPropertyBlock(_mpb);
            }
        }

        void Update()
        {
            float target = Direction * 90f;
            if (Mathf.Approximately(Mathf.DeltaAngle(_yaw, target), 0f)) return;
            _yaw = Mathf.MoveTowardsAngle(_yaw, target, _turnSpeed * Time.deltaTime);
            ApplyYaw();
        }

        void ApplyYaw()
        {
            if (_head != null) _head.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }
    }
}

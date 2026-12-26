using UnityEngine;

namespace TinkerTinker.Travel
{
    /// <summary>
    /// 近道の扉（ダークソウルの「こちらからは開かない」扉）。片側（transform.forward の側）からだけ開けられ、
    /// 一度開けると保存されて開いたまま（ProgressModel の扉の一覧）。開くと石の板が地面へ沈み、当たり判定が消える。
    ///
    /// 判定（近いか・どちら側にいるか・押したか）は GameFlowPresenter、ここは見た目と状態だけ持つ。
    /// </summary>
    public sealed class ShortcutDoor : MonoBehaviour
    {
        [Tooltip("保存の鍵（シーンの中で一意）")]
        [SerializeField] string _id = "";
        [Tooltip("沈む石の板（当たり判定付き）")]
        [SerializeField] Transform _slab;
        [SerializeField] Collider _blocker;
        [SerializeField] float _range = 3f;
        [Tooltip("開く時に沈む深さ(m)＝板の高さ")]
        [SerializeField] float _sinkDepth = 4f;
        [SerializeField] float _openSeconds = 1.4f;

        Vector3 _closedLocal;
        float _openT = -1f; // 0..1＝沈んでいる途中、-1＝閉じている、1＝開ききった

        public string Id => _id;
        public float Range => _range;
        public Vector3 Position => transform.position;
        public bool IsOpen => _openT >= 0f;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string id, Transform slab, Collider blocker, float sinkDepth)
        {
            _id = id;
            _slab = slab;
            _blocker = blocker;
            _sinkDepth = sinkDepth;
        }

        /// <summary>開けられる側にいるか（扉の前＝transform.forward の側）。</summary>
        public bool IsOnOpenSide(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return Vector3.Dot(d, transform.forward) > 0f;
        }

        void Awake()
        {
            if (_slab != null) _closedLocal = _slab.localPosition;
        }

        /// <summary>開ける。immediate なら沈む動きを飛ばして開いた状態に（保存された扉をシーン開始時に開ける時）。</summary>
        public void Open(bool immediate)
        {
            if (IsOpen) return;
            _openT = immediate ? 1f : 0f;
            if (_blocker != null) _blocker.enabled = false; // 開け始めた瞬間に通れる（沈みきるのを待たせない）
            Apply();
        }

        void Update()
        {
            if (_openT < 0f || _openT >= 1f) return;
            _openT = Mathf.Min(1f, _openT + Time.deltaTime / Mathf.Max(0.05f, _openSeconds));
            Apply();
        }

        void Apply()
        {
            if (_slab == null) return;
            // 出だしはゆっくり、最後に重く沈みきる（ease-in）。少し横に揺らして石が擦れる感じ。
            float t = _openT * _openT;
            float shake = _openT < 1f ? Mathf.Sin(_openT * 60f) * 0.03f * (1f - _openT) : 0f;
            _slab.localPosition = _closedLocal + new Vector3(shake, -_sinkDepth * t, 0f);
            if (_openT >= 1f) _slab.gameObject.SetActive(false); // 沈みきったら描かない
        }
    }
}

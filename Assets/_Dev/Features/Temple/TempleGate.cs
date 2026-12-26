using UnityEngine;

namespace TinkerTinker.Temple
{
    /// <summary>
    /// 封印の扉（第 4 章の月の回廊の入口）。決められた機構（_required）が全部動くと、石の板が地面へ沈んで開く。
    /// GameFlowPresenter が機構を動かすたび・シーンの始めに <see cref="Refresh"/> を呼ぶ。
    /// </summary>
    public sealed class TempleGate : MonoBehaviour
    {
        [SerializeField] TempleMechanism[] _required;
        [Tooltip("石の板（開くと沈む）")]
        [SerializeField] Transform _slab;
        [Tooltip("通せんぼの当たり判定（開ききったら切る）")]
        [SerializeField] Collider _blocker;
        [SerializeField] float _sinkDepth = 5f;
        [SerializeField] float _openSeconds = 3f;
        [Tooltip("開いた時の知らせ")]
        [SerializeField] string _openNotice = "月の回廊への封印が解けた";
        [Tooltip("扉の名前（途中の知らせ「◯◯の封印 k / n」に使う）")]
        [SerializeField] string _label = "月の回廊の扉";

        float _t = -1f; // 開く進み（-1＝閉じている）
        Vector3 _closedLocal;
        bool _captured;

        public bool IsOpen => _t >= 0f;
        public string OpenNotice => _openNotice;
        public string Label => _label;

        /// <summary>仕掛けが動いた時のカットで見る所（扉の石の板）と、開く長さ(秒)。</summary>
        public Vector3 ShowcasePoint => _slab != null ? _slab.position : transform.position;
        public float OpenSeconds => _openSeconds;
        public int RequiredCount => _required != null ? _required.Length : 0;

        /// <summary>動いている機構の数。</summary>
        public int ActiveCount
        {
            get
            {
                int n = 0;
                if (_required != null) foreach (var m in _required) if (m != null && m.IsActive) n++;
                return n;
            }
        }

        /// <summary>この扉がその機構を待っているか。</summary>
        public bool Requires(TempleMechanism m) => _required != null && System.Array.IndexOf(_required, m) >= 0;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(TempleMechanism[] required, Transform slab, Collider blocker, float sinkDepth, string label, string openNotice)
        {
            _required = required;
            _slab = slab;
            _blocker = blocker;
            _sinkDepth = sinkDepth;
            _label = label;
            _openNotice = openNotice;
        }

        void Awake() => Capture();

        void Capture()
        {
            if (_captured || _slab == null) return;
            _closedLocal = _slab.localPosition;
            _captured = true;
        }

        /// <summary>条件がそろっていれば開き始める（instant＝シーンの始め）。今開き始めたら true。</summary>
        public bool Refresh(bool instant = false)
        {
            if (IsOpen) return false;
            var flags = new bool[RequiredCount];
            for (int i = 0; i < flags.Length; i++) flags[i] = _required[i] != null && _required[i].IsActive;
            if (!TempleRules.GateOpen(flags)) return false;
            Capture();
            _t = instant ? 1f : 0f;
            Apply();
            return true;
        }

        /// <summary>無双モード用：機構の条件を待たずに封印の扉を開く（使徒撃破と連動）。今開き始めたら true。</summary>
        public bool ForceOpen(bool instant = false)
        {
            if (IsOpen) return false;
            Capture();
            _t = instant ? 1f : 0f;
            Apply();
            return true;
        }

        void Update()
        {
            if (_t < 0f || _t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.deltaTime / Mathf.Max(0.1f, _openSeconds));
            Apply();
        }

        void Apply()
        {
            if (_slab != null) _slab.localPosition = _closedLocal + Vector3.down * (_sinkDepth * TempleRules.Ease(Mathf.Max(0f, _t)));
            if (_blocker != null) _blocker.enabled = _t < 1f;
        }
    }
}

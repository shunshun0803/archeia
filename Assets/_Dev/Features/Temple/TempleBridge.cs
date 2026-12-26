using UnityEngine;

namespace TinkerTinker.Temple
{
    /// <summary>
    /// 跳ね橋（第 4 章の大河の裂け目）。橋板は向こう岸の付け根（_hinge）を軸に跳ね上がっていて、機構で下ろすと渡れる。
    ///
    /// 【見せ方】跳ね上がった橋板は向こう岸に壁のように立つ＝中庭から「あれを下ろせば渡れる」と分かる目標になる。
    /// 【動き】_hinge の X 軸まわりに、上げた角度（_raisedAngle）→ 0°（水平）へ _lowerSeconds かけて下ろす（TempleRules.Ease＝重い石の手応え）。
    ///   橋板の当たり判定は _hinge の子なので一緒に回る＝下りきるまでは渡れない（途中の斜めの板には乗らない）。
    /// </summary>
    public sealed class TempleBridge : MonoBehaviour
    {
        [Tooltip("橋板の軸（向こう岸の付け根）。橋板はこの子で、軸の -Z 方向へ伸びる")]
        [SerializeField] Transform _hinge;
        [Tooltip("跳ね上げた時の角度（X 軸まわり、正で橋板の先が上がる）")]
        [SerializeField] float _raisedAngle = 80f;
        [SerializeField] float _lowerSeconds = 4.5f;
        [Tooltip("橋板の当たり判定（下りきるまで切っておく＝斜めの板に乗って裂け目へ滑らないように）")]
        [SerializeField] Collider _deck;

        /// <summary>仕掛けが動いた時のカットで見る所（付け根の少し上＝跳ね上がった橋板と下りる先の両方が入る）と、下りる長さ(秒)。</summary>
        public Vector3 ShowcasePoint => (_hinge != null ? _hinge.position : transform.position) + Vector3.up * 3f;
        public float LowerSeconds => _lowerSeconds;

        float _t = -1f; // 下ろす進み（-1＝跳ね上がったまま、0..1＝下ろしている途中、1＝下りた）

        public bool IsLowered => _t >= 1f;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(Transform hinge, Collider deck, float raisedAngle)
        {
            _hinge = hinge;
            _deck = deck;
            _raisedAngle = raisedAngle;
            Apply();
        }

        void Awake() => Apply();

        /// <summary>橋を下ろす（instant＝シーンの始めに保存から戻す時）。</summary>
        public void Lower(bool instant)
        {
            if (_t >= 1f) return;
            _t = instant ? 1f : Mathf.Max(_t, 0f);
            Apply();
        }

        void Update()
        {
            if (_t < 0f || _t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.deltaTime / Mathf.Max(0.1f, _lowerSeconds));
            Apply();
        }

        void Apply()
        {
            float k = _t < 0f ? 0f : TempleRules.Ease(_t);
            if (_hinge != null) _hinge.localRotation = Quaternion.Euler(Mathf.Lerp(_raisedAngle, 0f, k), 0f, 0f);
            if (_deck != null) _deck.enabled = _t >= 1f;
        }
    }
}

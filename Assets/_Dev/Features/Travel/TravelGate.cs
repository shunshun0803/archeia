using UnityEngine;

namespace TinkerTinker.Travel
{
    /// <summary>渡りの門の状態（見た目の色が変わる）。</summary>
    public enum TravelGateState
    {
        Available, // 渡れる（シアンの障壁）
        Cleared,   // 祓った地方（金色。もう渡れない＝戻って遊び直すことはしない。2026-10-02）
        Locked,    // まだ渡れない（灰色・薄い）
    }

    /// <summary>
    /// 渡りの門 1 つ（祠の 6 つの門・地方の「祠へ戻る門」）。近づくと案内が出て、↑ / G で行き先のシーンへ渡る。
    /// 見た目は石の門の間のエネルギー障壁（Unlit/FogWall）で、状態に応じて色と濃さを変える（MaterialPropertyBlock）。
    /// 判定（渡れるか）は GameFlowPresenter が ProgressModel と照らし合わせて決め、ここは表示と設定だけ持つ。
    /// </summary>
    public sealed class TravelGate : MonoBehaviour
    {
        [Tooltip("案内に出す名前（「第二章　水没した港」「灯守の祠」など）")]
        [SerializeField] string _label = "";
        [Tooltip("行き先のシーン（Assets/ からのパス）。空なら『まだ渡れない』")]
        [SerializeField] string _scenePath = "";
        [Tooltip("この地方の名前（StageDefinition.RegionId と同じ）。祓ったかどうかで色を変える。空なら色は変えない")]
        [SerializeField] string _regionId = "";
        [Tooltip("渡るのに祓っておく必要がある地方（空なら条件なし）")]
        [SerializeField] string _requiredCleared = "";
        [SerializeField] Renderer _veil;
        [SerializeField] float _range = 3.2f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        MaterialPropertyBlock _mpb;

        public string Label => _label;
        public string ScenePath => _scenePath;
        public string RegionId => _regionId;
        public string RequiredCleared => _requiredCleared;
        public float Range => _range;
        public Vector3 Position => transform.position;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string label, string scenePath, string regionId, string requiredCleared, Renderer veil)
        {
            _label = label;
            _scenePath = scenePath;
            _regionId = regionId;
            _requiredCleared = requiredCleared;
            _veil = veil;
        }

        public void SetState(TravelGateState state)
        {
            if (_veil == null) return;
            _mpb ??= new MaterialPropertyBlock();
            _veil.GetPropertyBlock(_mpb);
            Color c = state switch
            {
                TravelGateState.Cleared => new Color(1.8f, 1.35f, 0.55f, 1f), // 祓った＝金（灯の色）
                TravelGateState.Locked => new Color(0.35f, 0.38f, 0.42f, 1f),
                _ => new Color(0.55f, 1.3f, 1.8f, 1f),                          // 渡れる＝古代技術のシアン
            };
            _mpb.SetColor(ColorId, c);
            _mpb.SetFloat(IntensityId, state == TravelGateState.Locked ? 0.35f : 0.9f);
            _veil.SetPropertyBlock(_mpb);
        }

        /// <summary>
        /// 渡れるか（純粋関数）：行き先のシーンがあり、条件の地方を祓っていれば渡れる。
        /// 状態の色：行き先が無い・条件未達＝Locked、この地方を祓った＝Cleared、それ以外＝Available。
        /// </summary>
        public static TravelGateState Evaluate(string scenePath, string regionId, string requiredCleared, ProgressModel progress)
        {
            if (string.IsNullOrEmpty(scenePath)) return TravelGateState.Locked;
            if (!string.IsNullOrEmpty(requiredCleared) && !progress.IsCleared(requiredCleared)) return TravelGateState.Locked;
            return progress.IsCleared(regionId) ? TravelGateState.Cleared : TravelGateState.Available;
        }
    }
}

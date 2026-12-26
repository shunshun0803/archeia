using UnityEngine;

namespace TinkerTinker.Audio
{
    /// <summary>
    /// 場所のリバーブ領域（箱か球）。プレイヤー（リスナー）がこの中にいる間、効果音・声に <see cref="Preset"/> の残響が乗る。
    /// 縁から <see cref="FadeDistance"/> m かけてなめらかに強くなる（入った瞬間に音が変わらない）。
    ///
    /// 【置き場所】シーンの `Audio`（SoundSystem）の子に置く。SoundSystem が起動時に子から集める＝
    ///   static の登録簿や Find 系を使わず、DI の配線も増やさない。置くのは `Tinker/Audio/Place Reverb Zones (All Chapters)`。
    /// 【前提】スケールは 1 のまま（箱の大きさは Size で決める）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioReverbArea : MonoBehaviour
    {
        public enum AreaShape { Box, Sphere }

        [SerializeField] AreaShape _shape = AreaShape.Box;
        [SerializeField] ReverbPreset _preset = ReverbPreset.Hall;
        [Tooltip("箱の大きさ(m)。ローカル座標で、中心は Transform の位置")]
        [SerializeField] Vector3 _size = new Vector3(20f, 10f, 20f);
        [Tooltip("球の半径(m)")]
        [SerializeField] float _radius = 10f;
        [Tooltip("縁から内側へ、残響が 0→満タンになる幅(m)")]
        [SerializeField] float _fadeDistance = 4f;

        public ReverbPreset Preset => _preset;
        public AreaShape Shape => _shape;
        public Vector3 Size => _size;
        public float Radius => _radius;
        public float FadeDistance => _fadeDistance;

        /// <summary>エディタの配置ツールから設定する。</summary>
        public void Configure(AreaShape shape, ReverbPreset preset, Vector3 size, float radius, float fade)
        {
            _shape = shape;
            _preset = preset;
            _size = size;
            _radius = radius;
            _fadeDistance = fade;
        }

        /// <summary>世界座標 point での重み（0=外 … 1=中心側）。</summary>
        public float WeightAt(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            return _shape == AreaShape.Box
                ? ReverbMath.BoxWeight(local, _size * 0.5f, _fadeDistance)
                : ReverbMath.SphereWeight(local.magnitude, _radius, _fadeDistance);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            if (_shape == AreaShape.Box) Gizmos.DrawWireCube(Vector3.zero, _size);
            else Gizmos.DrawWireSphere(Vector3.zero, _radius);
        }
#endif
    }
}

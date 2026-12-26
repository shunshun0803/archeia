using UnityEngine;

namespace TinkerTinker.Tomoshibi
{
    /// <summary>
    /// 腰に下げたランタンを、接続リングを支点にした振り子として揺らす（灯守の右腰の灯籠）。
    ///
    /// 設計の意図：
    /// - 物理（Rigidbody・Joint）は使わない。プレイヤーは CharacterController で動き、ヒットストップで時間も止まるので、
    ///   自前の「重り 1 つの振り子」の方が扱いやすく、乱戦でも軽い。
    /// - この部品は支点（接続リングの位置に置いた空の Transform）に付ける。子のランタンの見た目は支点の回転だけで動く。
    /// - 親（腰の骨に付いたソケット）が動くと、重りは慣性で取り残される → 支点から重りへの向きにランタンを向ける。
    ///   重力で常に真下へ戻ろうとするので、腰が傾いてもランタンは下がって見える。
    /// - 揺れすぎて腰や脚にめり込まないよう、真下からの角度に上限を付ける。
    /// TODO: 正式 VRM の段階で、ローブの揺れ（VRM SpringBone / MagicaCloth）と当たりを合わせる。
    /// </summary>
    public sealed class LanternSwing : MonoBehaviour
    {
        [Tooltip("支点から重り（ランタンの中心）までの長さ (m)。ランタンの見た目の中心までの距離に合わせる")]
        [SerializeField] float _length = 0.1f;

        [Tooltip("揺れの減り方（1 秒あたり）。大きいほど早く止まる")]
        [SerializeField] float _damping = 4f;

        [Tooltip("真下からの角度の上限 (度)。腰や脚へめり込まないように")]
        [SerializeField] float _maxAngleDeg = 40f;

        [Tooltip("支点の座標で見た、ランタンが真下に下がっている時の向き（支点→ランタンの中心）。組み立て時に測って入れる")]
        [SerializeField] Vector3 _restDownLocal = Vector3.down;

        Vector3 _bob;          // 重りの位置（ワールド）
        Vector3 _bobVelocity;  // 重りの速度
        bool _initialized;

        public void Configure(float length, Vector3 restDownLocal)
        {
            _length = length;
            _restDownLocal = restDownLocal.normalized;
            _initialized = false;
        }

        void OnEnable() => _initialized = false;

        void LateUpdate()
        {
            // 骨のアニメーションが済んだ後（LateUpdate）に、親（ソケット）の今の姿勢を基準に計算する。
            var parent = transform.parent;
            if (parent == null) return;
            Vector3 pivot = transform.position;
            if (!_initialized)
            {
                _bob = pivot + Vector3.down * _length;
                _bobVelocity = Vector3.zero;
                _initialized = true;
            }

            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                // 重りに重力を掛けて進め（半陰的オイラー）、支点から一定の長さに戻す（振り子の拘束）。
                _bobVelocity += Physics.gravity * dt;
                _bobVelocity *= Mathf.Exp(-_damping * dt); // 減衰：指数で減らすとフレームの長さに依らない
                Vector3 next = _bob + _bobVelocity * dt;
                Vector3 dir = next - pivot;
                if (dir.sqrMagnitude < 1e-8f) dir = Vector3.down;
                dir = ClampFromDown(dir.normalized, _maxAngleDeg);
                Vector3 constrained = pivot + dir * _length;
                // 拘束で動いた分だけ速度も直す（伸び縮みする方向の速度を捨てる）。
                _bobVelocity = (constrained - _bob) / dt;
                _bob = constrained;
            }

            // 「真下に下がった時の向き」を今の重りの向きへ回す。
            Vector3 restDownWorld = parent.rotation * _restDownLocal;
            Vector3 toBob = (_bob - pivot).normalized;
            transform.rotation = Quaternion.FromToRotation(restDownWorld, toBob) * parent.rotation;
        }

        static Vector3 ClampFromDown(Vector3 dir, float maxDeg)
        {
            float angle = Vector3.Angle(Vector3.down, dir);
            if (angle <= maxDeg) return dir;
            return Vector3.Slerp(Vector3.down, dir, maxDeg / angle).normalized;
        }
    }
}

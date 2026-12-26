using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// 「ロックオンできる敵」の印。敵のルートに付ける。
    ///
    /// 【見つけ方】プレイヤー側は Physics.OverlapSphere で Hurtbox レイヤーの Collider を拾い、
    /// GetComponentInParent で この LockOnTarget を探す。<c>FindObjectOfType</c> や static なリストは使わない
    /// （敵ごとに独立した EnemyScope なので、共有の登録簿を DI で渡す経路が無い。物理検索なら配線不要）。
    ///
    /// 【ロックできるか】死亡中はロックさせたくないので、敵の View が <see cref="IsTargetable"/> を切り替える。
    ///
    /// 【大きな敵の部位ロック】<see cref="_parts"/> に頭・脚・尻尾などのボーンを入れると、ロック中の切り替え
    /// （Next / Previous / 右スティック弾き）で部位ごとに注視点を移れる。最初にロックするのは本体の注視点（_point）。
    /// 部位は <see cref="Part"/>（純粋 C# の ILockOnTarget）として候補に並び、ロック可否・画面の大きさは本体に従う。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LockOnTarget : MonoBehaviour, ILockOnTarget
    {
        [Tooltip("注視点。未設定なら このオブジェクトの位置＋上方向オフセット を使う")]
        [SerializeField] Transform _point;

        [Tooltip("注視点を未設定のときの高さ(m)。人型なら胸元の 1.2 前後")]
        [SerializeField] float _heightOffset = 1.2f;

        [Tooltip("画面に収めたい大きさ（半径 m）。人型は 1、大型ボスは 3〜5。ロックオンカメラがこれに合わせて引く")]
        [SerializeField] float _framingRadius = 1f;

        [Tooltip("部位ごとの注視点（大きな敵用：頭・脚・尻尾などのボーン）。空なら本体の 1 点だけ")]
        [SerializeField] Transform[] _parts;

        List<ILockOnTarget> _points;

        public float FramingRadius => _framingRadius;

        public Vector3 Position => _point != null ? _point.position : transform.position + Vector3.up * _heightOffset;

        /// <summary>ロックオン可能か。敵の View が死亡/復活に合わせて切り替える。</summary>
        public bool IsTargetable { get; set; } = true;

        /// <summary>ロックオン優先ボーナス（精鋭・ボスに設定すると群れの中でも狙いやすくなる）。</summary>
        public float LockOnPriority { get; set; }

        /// <summary>
        /// ロックオンできる点の一覧（先頭が本体の注視点、続いて部位）。部位が無ければ本体だけ。
        /// </summary>
        public IReadOnlyList<ILockOnTarget> Points
        {
            get
            {
                if (_points == null)
                {
                    _points = new List<ILockOnTarget> { this };
                    if (_parts != null)
                    {
                        foreach (var t in _parts) if (t != null) _points.Add(new Part(this, t));
                    }
                }
                return _points;
            }
        }

        /// <summary>
        /// 大きな敵の部位の注視点。位置だけ部位のボーンで、ロックできるか・画面の大きさは本体に従う。
        /// </summary>
        sealed class Part : ILockOnTarget
        {
            readonly LockOnTarget _owner;
            readonly Transform _point;

            public Part(LockOnTarget owner, Transform point)
            {
                _owner = owner;
                _point = point;
            }

            public Vector3 Position => _point != null ? _point.position : _owner.Position;
            public bool IsTargetable => _owner != null && _owner.IsTargetable && _point != null;
            public float FramingRadius => _owner.FramingRadius;
        }

        void OnDisable()
        {
            // 非表示・破棄された対象は選ばせない（ロック中なら次の Tick で自動解除される）。
            IsTargetable = false;
        }

        void OnEnable()
        {
            IsTargetable = true;
        }
    }
}

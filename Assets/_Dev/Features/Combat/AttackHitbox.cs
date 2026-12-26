using System.Collections.Generic;
using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 敵の体の部位（爪・尻尾・頭など）に付ける「攻撃判定」。ボーンの子に置けばアニメに合わせて動く。
    ///
    /// 【形】始点 <see cref="_start"/> と終点 <see cref="_end"/> を結ぶカプセル。終点が未設定なら始点を中心とした球。
    /// 例: 尻尾なら根元寄りのボーンと先端のボーン、爪なら手首と指先、頭突きなら頭のボーン 1 点（球）。
    ///
    /// 【いつ当たるか】このコンポーネント自身は「いつ有効か」を知らない。敵の AI（どの技の、どの進捗で、
    /// どの部位が当たるか）が毎フレーム <see cref="Sweep"/> に active を渡す。判定の中身は <see cref="CapsuleSweeper"/>
    /// （プレイヤーの剣と共通）で、前フレーム位置からの補間ですり抜けを防ぐ。
    ///
    /// 【デバッグ表示】Scene ビューにカプセルを描く（赤 = 当たり区間中 / 黄 = 区間外）。技の当たり区間を目で合わせる用。
    /// </summary>
    public sealed class AttackHitbox : MonoBehaviour
    {
        [Tooltip("部位の名前（技の定義から『どの部位を有効にするか』を指定するのに使う）。例: ClawR / Tail / Head")]
        [SerializeField] string _partName = "Part";

        [Tooltip("カプセルの始点。未設定ならこの GameObject の位置")]
        [SerializeField] Transform _start;

        [Tooltip("カプセルの終点。未設定なら始点を中心とした球になる")]
        [SerializeField] Transform _end;

        [Tooltip("半径(m)")]
        [SerializeField] float _radius = 0.5f;

        [Tooltip("大型ボスの頭上空振り防止：0 より大きいとき、当たり判定の高さをボス足元 + この高さ(m) 以下へ抑える（見た目の軌跡はそのまま）")]
        [SerializeField] float _groundReachY = 0f;

        [Tooltip("何 m 動くごとに 1 回判定するか（補間の細かさ）")]
        [SerializeField] float _sweepStepDistance = 0.25f;

        [Tooltip("Scene ビューにカプセルを表示する")]
        [SerializeField] bool _drawGizmo = true;

        [Tooltip("当たり区間の間だけ出す軌跡（剣閃と同じ WeaponTrail。始点〜終点の掃引面）。未設定なら出さない")]
        [SerializeField] WeaponTrail _trail;

        [Tooltip("当たり区間の間、先端から火花を散らし、振り始めに空気のゆがみを一瞬出す（ボスの爪・尻尾用。未設定なら出さない）")]
        [SerializeField] ImpactLayersEmitter _fx;

        // 実際に使う半径。ボスの部位だけ DifficultyTuning.BossHitboxRadiusScale 倍にする（元の _radius は書き換えない＝何度 Play しても同じ）。
        float _effRadius = -1f;
        float Radius
        {
            get
            {
                if (_effRadius < 0f)
                    _effRadius = _radius * (Application.isPlaying && GetComponentInParent<TinkerTinker.Boss.BossView>() != null
                        ? DifficultyTuning.BossHitboxRadiusScale : 1f);
                return _effRadius;
            }
        }

        readonly CapsuleSweeper _sweeper = new();
        bool _activeForGizmo;
        float _nextSparkTime;

        /// <summary>部位の名前。</summary>
        public string PartName => _partName;

        /// <summary>今フレーム当たり区間中か（ブレスの見た目など、判定と同期して出したい演出が読む）。</summary>
        public bool IsActive => _activeForGizmo;

        /// <summary>部位の先端（爪先・尻尾の先・顎）のワールド位置。衝撃波などを出す位置に使う。</summary>
        public Vector3 TipPosition => EndPos;

        Vector3 StartPos => _start != null ? _start.position : transform.position;
        Vector3 EndPos => _end != null ? _end.position : StartPos;

        /// <summary>
        /// 判定する（毎フレーム呼ぶこと。active=false でも位置の記録のために呼ぶ）。
        /// 当たりかもしれない相手を results に追加する（クリアはしない）。
        /// </summary>
        /// <param name="active">この部位の当たり区間中か。</param>
        /// <param name="mask">検索するレイヤー（Hurtbox）。</param>
        /// <param name="ignoreRoot">自分（敵）のルート。自分の Hurtbox には当てない。</param>
        /// <param name="results">検出結果の追加先。</param>
        public void Sweep(bool active, LayerMask mask, Transform ignoreRoot, List<BladeHitCandidate> results, bool replaceVisuals = false)
        {
            bool wasActive = _activeForGizmo;
            _activeForGizmo = active;
            if (!replaceVisuals && _fx != null && active)
            {
                Vector3 tip = EndPos;
                // 振り始めの 1 回：先端でごく短い空気のゆがみ（赤橙の火花の前触れ）。
                if (!wasActive) _fx.Distortion(tip, 1.5f, 0.012f);
                // 区間中は 0.05 秒おきに 2 本ずつ、部位の進行方向と逆（後ろ）へ火花を引く。
                if (Time.time >= _nextSparkTime)
                {
                    _nextSparkTime = Time.time + 0.05f;
                    _fx.Sparks(tip, (StartPos - tip) + Vector3.up * 0.3f, 2, ImpactLayersEmitter.BossSpark, 4f);
                }
            }
            // 当たり区間の間だけ軌跡を出す（プレイヤーの剣閃と同じ考え方：本当に当たる所だけ光らせる＝避け方が読める）。
            if (_trail != null) _trail.SetEmit(active && !replaceVisuals);
            Vector3 a = StartPos, b = EndPos;
            if (_groundReachY > 0f && ignoreRoot != null)
            {
                float capY = ignoreRoot.position.y + _groundReachY;
                if (a.y > capY) a.y = capY;
                if (b.y > capY) b.y = capY;
            }
            _sweeper.Sweep(a, b, Radius, active, mask, ignoreRoot, _sweepStepDistance, results);
        }

        void OnDrawGizmos()
        {
            if (!_drawGizmo) return;
            Gizmos.color = _activeForGizmo ? Color.red : new Color(1f, 0.9f, 0f, 0.5f);
            Vector3 a = StartPos;
            Vector3 b = EndPos;
            Gizmos.DrawWireSphere(a, _radius);
            if ((a - b).sqrMagnitude > 1e-6f)
            {
                Gizmos.DrawWireSphere(b, _radius);
                Gizmos.DrawLine(a, b);
            }
        }
    }
}

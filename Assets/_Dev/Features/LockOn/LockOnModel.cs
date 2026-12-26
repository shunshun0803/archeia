using System;
using System.Collections.Generic;
using R3;
using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// ロックオンのチューニング値。LockOnView に [SerializeField] で持たせ、Inspector で調整する。
    /// </summary>
    [Serializable]
    public struct LockOnSettings
    {
        [Tooltip("ロックオンを始められる最大距離(m)")]
        public float MaxDistance;

        [Tooltip("ロック中、この距離(m)より離れたら自動解除。MaxDistance より大きくして、境目で付いたり外れたりしないようにする")]
        public float BreakDistance;

        [Tooltip("ロックオンを始めるとき、カメラ正面からこの角度(度)以内の敵だけを候補にする")]
        public float MaxAngleDeg;

        [Range(0.1f, 1f)]
        [Tooltip("右スティックをこれ以上倒したら『弾いた』とみなしてターゲットを切り替える")]
        public float FlickThreshold;

        [Range(0f, 1f)]
        [Tooltip("スティックがこれ以下に戻ったら次の弾きを受け付ける（倒しっぱなしで連続切り替えしないように）")]
        public float FlickRearm;

        /// <summary>Inspector 未設定時の初期値（ソウルライクの一般的な感覚）。</summary>
        public static LockOnSettings Default => new LockOnSettings
        {
            MaxDistance = 15f,
            BreakDistance = 20f,
            MaxAngleDeg = 70f,
            FlickThreshold = 0.7f,
            FlickRearm = 0.3f,
        };
    }

    /// <summary>
    /// ロックオンの状態とルールを持つ純粋 C# クラス。
    ///
    /// 【責務】今の対象の保持・ON/OFF・左右切り替え・自動解除（死亡/離れすぎ）・スティック弾きの判定。
    /// どの敵が「候補」かは View が物理検索で集めて渡す。選び方は <see cref="LockOnSelector"/>。
    /// カメラやマーカーには触らない（Presenter が <see cref="Target"/> の変化を購読して View へ反映する）。
    ///
    /// 【プレイヤーとの共有】PlayerPresenter もこのインスタンスを注入され、ロック中は敵の方を向く処理に使う
    /// （PlayerControllerScope に Scoped で 1 つだけ登録）。
    ///
    /// 将来の拡張（TODO）：対象がいない時に押したらカメラを正面へリセットする（ソウルライクの定番）、
    /// 対象撃破時に近くの別の敵へ自動で乗り換える、など。
    /// </summary>
    public sealed class LockOnModel : IDisposable
    {
        /// <summary>今ロックオンしている対象。null なら非ロック。</summary>
        public ReadOnlyReactiveProperty<ILockOnTarget> Target => _target;

        /// <summary>ロック中か。</summary>
        public bool IsLocked => _target.Value != null;

        /// <summary>ロックを外す（復活でワープした時など）。見せ場の固定も解く。</summary>
        public void Release()
        {
            _holdSeconds = 0f;
            _target.Value = null;
        }

        readonly ReactiveProperty<ILockOnTarget> _target = new(null);

        // 見せ場（ボスの登場・撃破）でカメラを対象に固定している残り秒数。0 より大きい間は
        // 入力での解除・切り替えを受け付けず、ロック不可（撃破で倒れた）・離れすぎでも外さない。
        float _holdSeconds;

        /// <summary>見せ場でロックを固定しているか。</summary>
        public bool IsHeld => _holdSeconds > 0f;

        /// <summary>
        /// 見せ場：target へロックして seconds 秒固定する（ボスの登場・撃破でカメラを向ける）。
        /// 登場は名乗りまで長めに固定し、名乗りで残りを短く付け直す（<see cref="ExtendHold"/>）。
        /// </summary>
        public void Hold(ILockOnTarget target, float seconds)
        {
            if (target == null) return;
            _holdSeconds = Mathf.Max(0f, seconds);
            _target.Value = target;
        }

        /// <summary>固定の残りを seconds 秒に付け直す（固定していなければ何もしない）。</summary>
        public void ExtendHold(float seconds)
        {
            if (IsHeld) _holdSeconds = Mathf.Max(0f, seconds);
        }

        /// <summary>見せ場の固定だけを解く（ロックは残すが、ロック不可なら次の Tick で外れる）。</summary>
        public void EndHold() => _holdSeconds = 0f;

        // スティック弾きの再受付フラグ。一度弾いたら、スティックが中央付近に戻るまで次を受け付けない。
        bool _flickArmed = true;

        /// <summary>
        /// ロックオンの ON/OFF。ロック中なら解除、非ロックなら候補から最適な対象を選んでロックする。
        /// 候補がいなければ何もしない。
        /// </summary>
        public void Toggle(IReadOnlyList<ILockOnTarget> candidates, in LockOnContext ctx, in LockOnSettings s)
        {
            if (IsHeld) return; // 見せ場の間は外せない
            if (IsLocked)
            {
                _target.Value = null;
                return;
            }
            _target.Value = LockOnSelector.SelectBest(candidates, ctx, s.MaxDistance, s.MaxAngleDeg);
        }

        /// <summary>ロック中に、右(+1)/左(-1)隣の対象へ切り替える。隣がいなければそのまま。</summary>
        public void Switch(int direction, IReadOnlyList<ILockOnTarget> candidates, in LockOnContext ctx, in LockOnSettings s)
        {
            if (!IsLocked || direction == 0 || IsHeld) return;
            _target.Value = LockOnSelector.SelectNeighbor(_target.Value, candidates, ctx, direction, s.MaxDistance);
        }

        /// <summary>
        /// 右スティックの左右入力(-1..1)から「弾いた方向」を返す（+1=右 / -1=左 / 0=弾いていない）。
        /// 倒しっぱなしで毎フレーム切り替わらないよう、しきい値を超えた瞬間の 1 回だけ返し、
        /// 中央付近(FlickRearm 以下)に戻るまで次を受け付けない（ヒステリシス）。
        /// 非ロック中も毎フレーム呼んで、戻し状態を追跡し続けること。
        /// </summary>
        public int ProcessFlick(float stickX, in LockOnSettings s)
        {
            float abs = Mathf.Abs(stickX);
            if (!_flickArmed)
            {
                if (abs <= s.FlickRearm) _flickArmed = true;
                return 0;
            }
            if (abs >= s.FlickThreshold)
            {
                _flickArmed = false;
                return stickX > 0f ? 1 : -1;
            }
            return 0;
        }

        /// <summary>
        /// 毎フレームの自動解除チェック：対象がロック不可（死亡など）になった／離れすぎたら解除。
        /// 見せ場の固定中は外さず、残り時間だけ減らす（dt はスロー中も進むよう実時間を渡す）。
        /// </summary>
        public void Tick(Vector3 playerPosition, in LockOnSettings s, float dt = 0f)
        {
            var target = _target.Value;
            if (target == null) { _holdSeconds = 0f; return; }
            if (_holdSeconds > 0f)
            {
                _holdSeconds -= dt;
                if (_holdSeconds > 0f) return;
                _holdSeconds = 0f;
            }

            if (!target.IsTargetable || Vector3.Distance(playerPosition, target.Position) > s.BreakDistance)
            {
                _target.Value = null;
            }
        }

        /// <summary>
        /// ロック中なら「from から対象への水平方向（正規化）」を返す。プレイヤーを敵へ向ける処理に使う。
        /// 非ロック、または対象と重なっていて向きが決まらないときは false。
        /// </summary>
        public bool TryGetFlatDirection(Vector3 from, out Vector3 direction)
        {
            direction = Vector3.zero;
            var target = _target.Value;
            if (target == null) return false;

            Vector3 d = target.Position - from;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) return false;
            direction = d.normalized;
            return true;
        }

        public void Dispose() => _target.Dispose();
    }
}

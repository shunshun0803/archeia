using Shun0.Foundations;
using TinkerTinker.Combat;
using TinkerTinker.LockOn;
using UnityEngine;

namespace TinkerTinker.Enemy
{
    /// <summary>
    /// 敵の View（MonoBehaviour）。Animator の更新と Hurtbox の結び付けだけを担当する。
    /// HP・状態遷移は EnemyModel、結線は EnemyPresenter が持つ（MVP 分離）。
    ///
    /// 【置き方】敵のルート（EnemyScope と同じ GameObject か、その子）に付ける。
    /// Hurtbox は子孫から自動収集するので、胴や頭の Collider に Hurtbox を付けるだけでよい。
    /// </summary>
    public sealed class EnemyView : ReactiveView, IEnemyView
    {
        [Header("References")]
        [Tooltip("被弾/死亡アニメを再生する Animator。未設定なら子から自動取得")]
        [SerializeField] Animator _animator;

        [Tooltip("ロックオンの印。未設定なら子から自動取得。死亡中はロックオンできないよう切り替える")]
        [SerializeField] LockOnTarget _lockOnTarget;

        [Header("Tuning")]
        [SerializeField] EnemySettings _settings = EnemySettings.Default;

        [Header("Debug（表示専用。値を書き換えても反映されない）")]
        [Tooltip("現在 HP。Play 中に被弾で減るのを Inspector で確認する用")]
        [SerializeField] float _debugHp;

        // Animator パラメータ名のハッシュ。AnimatorController 側のパラメータ名と一致させること。
        static readonly int HitDirHash = Animator.StringToHash("HitDir");
        static readonly int HitTriggerHash = Animator.StringToHash("HitTrigger");
        static readonly int IsDeadHash = Animator.StringToHash("IsDead");

        // 子孫の Hurtbox 一覧。Awake で一度だけ集める（毎回 GetComponentsInChildren しない）。
        Hurtbox[] _hurtboxes;

        public EnemySettings Settings => _settings;

        public Vector3 Position => transform.position;

        public Vector3 Forward => transform.forward;

        void Reset()
        {
            _animator = GetComponentInChildren<Animator>();
        }

        void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_lockOnTarget == null) _lockOnTarget = GetComponentInChildren<LockOnTarget>();

            // 【ルートモーションは OFF】SS_Hit / SS_Die はルート移動を含むことがあり、ON だと
            // 殴るたびに木人がじりじり後退していく。木人はその場に立たせておきたいので切る。
            // （将来ノックバックを入れる時は、Model が移動量を決めて View が動かす形にする。）
            if (_animator != null) _animator.applyRootMotion = false;

            // 非アクティブな子の Hurtbox も含めて集める（部位ごとに ON/OFF する将来の拡張に備える）。
            _hurtboxes = GetComponentsInChildren<Hurtbox>(includeInactive: true);
            if (_hurtboxes.Length == 0)
            {
                // 配線漏れに気付けるよう警告だけ出す（落とさない）。
                Debug.LogWarning($"[EnemyView] {name} の子に Hurtbox が見つかりません。攻撃が当たりません。", this);
            }
        }

        public void BindHittable(IHittable owner)
        {
            // Presenter の Start（全 Awake 後）から呼ばれるので、_hurtboxes は収集済み。
            foreach (var hurtbox in _hurtboxes)
            {
                hurtbox.Bind(owner);
            }
        }

        public void PlayHitReaction(int hitDir)
        {
            if (_animator == null) return;
            // 方向(Int)を先に入れてからトリガ。Animator 側は AnyState→Hit_L(HitDir==1) / Hit_R(HitDir==2)。
            // ひるみ中の追撃でも毎回のけぞらせたいので、Hit ステートの Can Transition To Self は ON にする。
            _animator.SetInteger(HitDirHash, hitDir);
            _animator.SetTrigger(HitTriggerHash);
        }

        public void SetDead(bool dead)
        {
            if (_animator == null) return;
            // Bool なので毎回セットしてよい。AnyState→Die(IsDead==true) / Die→Idle(IsDead==false)。
            _animator.SetBool(IsDeadHash, dead);
            // 死体にはロックオンさせない（ロック中なら LockOnModel.Tick が次のフレームで自動解除する）。
            if (_lockOnTarget != null) _lockOnTarget.IsTargetable = !dead;
            if (dead)
            {
                // 死亡直前に積まれた被弾トリガが残っていると、復活直後に Hit が暴発するので消しておく。
                _animator.ResetTrigger(HitTriggerHash);
            }
        }

        public void ShowHp(float hp, float maxHp)
        {
            // 今は Inspector の表示欄に書くだけ。HP バー UI を作ったらここから更新する（TODO）。
            _debugHp = hp;
        }
    }
}

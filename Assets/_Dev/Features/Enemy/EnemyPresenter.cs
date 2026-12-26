using System;
using R3;
using TinkerTinker.Combat;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Enemy
{
    /// <summary>
    /// 敵の Model と View を繋ぐ純粋 C# クラス。
    ///
    /// - <see cref="IStartable"/>：Hurtbox に自分(IHittable)を結び付け、Model の状態を View へ購読で流す。
    /// - <see cref="ITickable"/>：ひるみ解除・復活タイマーを毎フレーム進める。
    /// - <see cref="IHittable"/>：プレイヤーの剣判定から同期で呼ばれ、Model に被弾を適用する。
    ///   受理したかどうかを戻り値で攻撃側へ返す（受理された時だけヒット演出が出る）。
    ///
    /// 【なぜ Presenter が IHittable か】Hurtbox → View → Subject → Presenter と非同期に流すと
    /// 「受理されたか」を攻撃側へ返せない。被弾は“問い合わせ”なのでメソッド呼び出しが素直。
    /// </summary>
    public sealed class EnemyPresenter : IStartable, ITickable, IDisposable, IHittable
    {
        readonly EnemyModel _model;
        readonly IEnemyView _view;
        readonly CompositeDisposable _disposables = new();

        public EnemyPresenter(EnemyModel model, IEnemyView view)
        {
            _model = model;
            _view = view;
        }

        public void Start()
        {
            // HP を満タンにしてから購読する（購読直後に現在値が流れて View が初期化される）。
            _model.Reset(_view.Settings);

            // Hurtbox が拾った被弾をこの Presenter へ届ける。
            _view.BindHittable(this);

            // 死亡状態の変化を Animator へ。Dead 以外（Idle/HitReact）は「生きている」。
            // DistinctUntilChanged で Idle⇔HitReact の往復では SetDead を撃たない。
            _model.State
                .Select(state => state == EnemyState.Dead)
                .DistinctUntilChanged()
                .Subscribe(dead => _view.SetDead(dead))
                .AddTo(_disposables);

            // HP の表示更新（今は Inspector のデバッグ欄）。
            _model.Hp
                .Subscribe(hp => _view.ShowHp(hp, _view.Settings.MaxHp))
                .AddTo(_disposables);
        }

        public void Tick()
        {
            _model.Tick(Time.deltaTime, _view.Settings);
        }

        public bool ReceiveHit(in HitInfo hit)
        {
            // 殴られた側（左/右）を幾何で判定 → Model に被弾を適用。
            int side = EnemyModel.ResolveHitSide(_view.Position, _view.Forward, hit.AttackerPosition);
            bool accepted = _model.ApplyHit(hit.Damage, side, _view.Settings, out int reaction);

            // とどめ（死亡）はリアクション無し＝死亡モーションは State 購読側が出す。
            if (reaction != EnemyModel.NoReaction)
            {
                _view.PlayHitReaction(reaction);
            }
            return accepted;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            // 破棄後に剣判定から呼ばれないよう結び付けを外す。
            _view.BindHittable(null);
        }
    }
}

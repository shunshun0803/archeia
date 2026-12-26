using System;
using R3;
using TinkerTinker.LockOn;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.WeaponPresence
{
    /// <summary>
    /// 武器の出し入れの Presenter：プレイヤーの行動（PlayerModel）を見て Model にきっかけを渡し、結果を View に流す。
    ///
    /// 設計の意図：
    /// - 「攻撃の 1 フレーム目から武器が見える」ために、攻撃段・スキル・ガード・空中の行動の変化通知を購読する。
    ///   ReactiveProperty の通知は値を書いたその場で同期的に流れるので、PlayerPresenter が入力を処理した同じフレームの
    ///   描画より前に武器が出る（Tick の順番に頼らない）。
    /// - パリィ・致命の一撃・とどめの組みのように通知の無い状態は、Tick で毎フレーム見て「続いている」間は Trigger し続ける。
    /// - しまう時期（Model.WantsSheatheCheck）の間だけ、ロックオンと「近くの敵」を調べる（物理の検索を常にはしない）。
    /// - 被弾では出さない（仕様）。被弾は PlayerModel.HitReactDir なので購読しない。
    /// </summary>
    public sealed class WeaponPresencePresenter : IStartable, ITickable, IDisposable
    {
        readonly PlayerModel _player;
        readonly LockOnModel _lockOn;
        readonly WeaponPresenceModel _model;
        readonly IWeaponPresenceView _view;
        readonly CompositeDisposable _disposables = new();

        public WeaponPresencePresenter(PlayerModel player, LockOnModel lockOn, WeaponPresenceModel model, IWeaponPresenceView view)
        {
            _player = player;
            _lockOn = lockOn;
            _model = model;
            _view = view;
        }

        public void Start()
        {
            if (_view is WeaponPresenceView v) v.Configure(_model.Settings);

            // 武器の表示は Model の状態に従う（最初の通知で「素手」に揃う）。
            _model.IsArmed.Subscribe(armed => _view.SetArmed(armed)).AddTo(_disposables);
            _view.SetLocomotionArmed(_model.LocomotionWeight);

            // きっかけ：通常攻撃・強攻撃（AttackStep）、スキル・特殊攻撃・無双乱舞（SkillIndex）、ガード、空中攻撃・急降下。
            _player.AttackStep.Subscribe(step => { if (step != 0) _model.Trigger(); }).AddTo(_disposables);
            _player.SkillIndex.Subscribe(index => { if (index != 0) _model.Trigger(); }).AddTo(_disposables);
            _player.IsGuarding.Subscribe(guard => { if (guard) _model.Trigger(); }).AddTo(_disposables);
            _player.AirAction.Subscribe(a => { if (IsAirCombat(a)) _model.Trigger(); }).AddTo(_disposables);
            _player.SpecialStarted.Subscribe(_ => _model.Trigger()).AddTo(_disposables);
        }

        public void Tick()
        {
            // 戦闘の行動が続いている間は、しまうまでの時間を数え直し続ける（長い必殺技・ガードし続ける間にしまわない）。
            if (IsInCombatAction()) _model.Trigger();

            bool keepArmed = false;
            if (_model.WantsSheatheCheck)
                keepArmed = _lockOn.IsLocked || _view.IsEnemyNear(_model.Settings.KeepArmedEnemyRadius);

            // 時間は実時間ではなくゲームの時間（ヒットストップ・一時停止の間は数えない）。
            _model.Tick(Time.deltaTime, keepArmed);
            _view.SetLocomotionArmed(_model.LocomotionWeight);
        }

        bool IsInCombatAction()
        {
            if (_player.AttackStep.CurrentValue != 0 || _player.SkillIndex.CurrentValue != 0) return true;
            if (_player.IsGuarding.CurrentValue || _player.IsParrying) return true;
            if (IsAirCombat(_player.AirAction.CurrentValue)) return true;
            var scripted = _player.ScriptedAction;
            return scripted == PlayerScriptedAction.Deathblow || scripted == PlayerScriptedAction.Execution;
        }

        static bool IsAirCombat(PlayerAirAction a) =>
            a == PlayerAirAction.Attack1 || a == PlayerAirAction.Attack2 || a == PlayerAirAction.Attack3 || a == PlayerAirAction.Attack4
            || a == PlayerAirAction.Plunge || a == PlayerAirAction.PlungeLand;

        public void Dispose() => _disposables.Dispose();
    }
}

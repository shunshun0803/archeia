using TinkerTinker.Combat;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerModel の今の行動を毎フレーム <see cref="PlayerActivity"/>（Singleton）へ書き写す小さなエントリポイント。
    ///
    /// 【なぜ PlayerPresenter に書かないか】PlayerPresenter は入力と動きで手一杯なので、「ボスに見せるための記録」は
    /// 別の小さな係に分けた（PlayerPresenter のコンストラクタも増やさずに済む）。PostLateTick で書くのは、
    /// その フレームの PlayerPresenter.Tick が終わって行動が決まった後の値を記録するため。
    /// </summary>
    public sealed class PlayerActivityTracker : IPostLateTickable
    {
        readonly PlayerModel _model;
        readonly PlayerHealthModel _health;
        readonly IPlayerView _view;
        readonly PlayerActivity _activity;

        public PlayerActivityTracker(PlayerModel model, PlayerHealthModel health, IPlayerView view, PlayerActivity activity)
        {
            _model = model;
            _health = health;
            _view = view;
            _activity = activity;
        }

        public void PostLateTick()
        {
            var air = _model.AirAction.CurrentValue;
            bool airAttack = air == PlayerAirAction.Attack1 || air == PlayerAirAction.Attack2 ||
                             air == PlayerAirAction.Attack3 || air == PlayerAirAction.Attack4 || air == PlayerAirAction.Plunge;
            bool attacking = _model.AttackStep.CurrentValue > 0 || _model.SkillIndex.CurrentValue > 0 || airAttack;
            float maxHp = Mathf.Max(1f, _view.DamageSettings.MaxHp);
            var sample = new PlayerActivitySample(
                // 回復は動きを縛らなくなった（2026-11-28）ので、咎める窓は短い飲むジェスチャの間だけ（攻撃などで切れる）。
                isHealing: _model.IsDrinkGesture,
                isGuarding: _model.IsGuarding.CurrentValue,
                isAttacking: attacking,
                isEvading: _model.EvadeDir.CurrentValue != 0,
                isAirborne: air != PlayerAirAction.None,
                isDead: _model.IsDead.CurrentValue,
                hpRatio: Mathf.Clamp01(_health.Hp.CurrentValue / maxHp));
            _activity.Update(sample, Time.deltaTime);
        }
    }
}

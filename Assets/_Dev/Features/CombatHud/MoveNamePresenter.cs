using System;
using R3;
using TinkerTinker.Grunt;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using VContainer.Unity;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 技名の表示の Presenter（VContainer のエントリポイント、PlayerControllerScope に相乗り）。
    /// 攻撃の段・スキルの番号が「始まった」瞬間（0 以外の値に変わった時）に、<see cref="MoveNames"/> で名前を引いて出す。
    /// 攻撃の段は同じ段でも毎回出し直す（コンボをやり直した時も出るように、変化の通知をそのまま使う）。
    /// </summary>
    public sealed class MoveNamePresenter : IStartable, IDisposable
    {
        readonly PlayerModel _player;
        readonly IMoveNameView _view;
        readonly PerkModel _perks;
        readonly GruntHordeConfig _crowd;
        readonly TinkerTinker.Combat.CombatEventHub _events;
        readonly CompositeDisposable _disposables = new();


        public MoveNamePresenter(PlayerModel player, IMoveNameView view, TinkerTinker.Combat.CombatEventHub events,
                                 PerkModel perks, GruntHordeConfig crowd)
        {
            _player = player;
            _view = view;
            _events = events;
            _perks = perks;
            _crowd = crowd;
        }

        public void Start()
        {
            _player.AttackStep
                .Where(step => step != 0)
                .Subscribe(step =>
                {
                    // 回避直後の反撃は致命の反撃と同じ段だが、名前は「見切り」。
                    if (step == PlayerModel.RiposteStep && _player.IsDodgeCounter) _view.Show("見切り", MoveTier.Strong);
                    else if (MoveNames.TryGetAttack(step, _player.IsHeavyCombo, out var name, out var tier))
                    {
                        _view.Show(name, tier);
                    }
                })
                .AddTo(_disposables);

            // 致命の一撃が刺さった瞬間：画面の中央に大きな「致命」。
            _events.PlayerHitLanded
                .Where(hit => hit.Deathblow)
                .Subscribe(_ => _view.ShowDeathblow())
                .AddTo(_disposables);

            _player.SkillIndex
                .Where(index => index != 0)
                .Subscribe(index =>
                {
                    var build = _crowd.MusouEnabled ? _perks.Build.CurrentValue : BuildState.Empty;
                    if (MoveNames.TryGetSkill(index, build, out var name, out var tier)) _view.Show(name, tier);
                })
                .AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();
    }
}

using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.WingShield
{
    /// <summary>
    /// 熾火の翼盾の Presenter：ガードの状態と「受け止めた」「弾いた」を Model に渡し、結果の角度・明るさを View に流す。
    ///
    /// 設計の意図：
    /// - ガード・パリィの判定は PlayerPresenter のまま（仕様「判定と数値は今のまま」）。ここは結果を見るだけ。
    /// - 受け止め・パリィは CombatEventHub の PlayerBlocked／PlayerParried（音・画面の演出と同じきっかけ）。
    /// - 角度は毎フレーム Tick で進める（開く 0.08 秒＝60fps で 5 フレーム。フレームごとに進めないと滑らかに見えない）。
    /// </summary>
    public sealed class WingShieldPresenter : IStartable, ITickable, IDisposable
    {
        readonly PlayerModel _player;
        readonly CombatEventHub _events;
        readonly WingShieldModel _model;
        readonly IWingShieldView _view;
        readonly CompositeDisposable _disposables = new();
        readonly float[] _angles = new float[4];

        public WingShieldPresenter(PlayerModel player, CombatEventHub events, WingShieldModel model, IWingShieldView view)
        {
            _player = player;
            _events = events;
            _model = model;
            _view = view;
        }

        public void Start()
        {
            _events.PlayerBlocked.Subscribe(_ => _model.NotifyBlocked()).AddTo(_disposables);
            _events.PlayerParried.Subscribe(_ =>
            {
                _model.NotifyParried();
                _view.PlayParryBurst();
            }).AddTo(_disposables);
            Tick(); // 最初のフレームで畳んだ形に揃える
        }

        public void Tick()
        {
            _model.Tick(Time.deltaTime, _player.IsGuarding.CurrentValue);
            for (int i = 0; i < 4; i++) _angles[i] = _model.BladeAngleDeg(i);
            _view.Render(_angles, _model.SpreadDeg, _model.BladeScale, _model.MembraneIntensity, _model.MembraneRipple);
        }

        public void Dispose() => _disposables.Dispose();
    }
}

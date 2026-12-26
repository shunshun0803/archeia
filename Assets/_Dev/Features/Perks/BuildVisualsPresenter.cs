using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// ビルドの見た目（<see cref="BuildVisuals"/>）をつなぐ Presenter（PlayerControllerScope に相乗り）。
    ///
    /// 【役目】PerkModel.Build（系統の枚数・一番多い系統・共鳴／極み）を購読して BuildVisuals へ渡す。ジャンプの踏み切りも渡す（天空の風の輪）。
    /// 【なぜシーンに置かないか】強化の画面と同じく、実行時に GameObject を作る（5 つの章のシーンを編集しなくて済む）。
    /// 主人公の子にして、剣の光（SpecialBladeGlow。PlayerView が Awake で付ける）と同じ Player の下に置く。
    /// 【章の始まり・つづきから】最初に今の状態をフラッシュ無しで即反映し、そのあとの変化にだけフラッシュを出す。
    /// </summary>
    public sealed class BuildVisualsPresenter : IStartable, IDisposable
    {
        readonly PerkModel _perks;
        readonly CombatVfxConfig _vfx;
        readonly IPlayerView _player;
        readonly PlayerModel _model;
        readonly CombatEventHub _events;
        readonly CompositeDisposable _disposables = new();
        BuildVisuals _visuals;
        WispOrbs _orbs;
        int _lastAirSerial;
        Action<Vector3, float, float> _tornadoHandler;

        public BuildVisualsPresenter(PerkModel perks, CombatVfxConfig vfx, IPlayerView player, PlayerModel model, CombatEventHub events)
        {
            _perks = perks; _vfx = vfx; _player = player; _model = model; _events = events;
        }

        public BuildVisuals Visuals => _visuals;

        public void Start()
        {
            if (!_perks.Enabled) return; // 祠・試作は強化を使わない＝見た目も無し
            var body = (_player as Component) != null ? ((Component)_player).transform : null;
            if (body == null) return;

            var go = new GameObject("BuildVisuals");
            _visuals = go.AddComponent<BuildVisuals>();
            var animator = body.GetComponentInChildren<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            _visuals.Initialize(_vfx, body.GetComponent<SpecialBladeGlow>(), body, head);

            _visuals.SetBuild(_perks.Build.CurrentValue, animate: false);
            _perks.Build.Skip(1).Subscribe(b => _visuals.SetBuild(b, animate: true)).AddTo(_disposables);

            // 天空の極み：着地の竜巻（状態は PerkModel.Tornado、当たりは PlayerPresenter）。出た瞬間に見た目を出す。
            _tornadoHandler = (pos, radius, seconds) => { if (_visuals != null) _visuals.PlayTornado(pos, radius, seconds); };
            _perks.Tornado.Spawned += _tornadoHandler;

            // 残光：残像・分身・時間停止・加速の合図（PlayerPresenter が流す）を見た目にする。
            _events.AfterglowCues.Subscribe(OnAfterglowCue).AddTo(_disposables);

            // 氷：凍結・砕け・冷気の合図（PlayerPresenter が流す）を見た目にする。
            _events.FrostCues.Subscribe(c => _visuals?.PlayFrost(c)).AddTo(_disposables);

            // 雷：帯電の火花・落雷・連鎖・大落雷の合図（PlayerPresenter が流す）を見た目にする（紫の稲妻）。
            _events.ThunderCues.Subscribe(c => _visuals?.PlayThunder(c)).AddTo(_disposables);

            // 炎：炎上・継続・爆発・炎の線・火柱の合図（PlayerPresenter が流す）を見た目にする（橙と金）。
            _events.FireCues.Subscribe(c => _visuals?.PlayFire(c)).AddTo(_disposables);

            // 祓い：印・弾け・浄化の波の合図、鋼：ガードの火花・衝撃波・不動の構え・シールドチャージの合図（PlayerPresenter が流す）を見た目にする。
            _events.PurifyCues.Subscribe(c => _visuals?.PlayPurify(c)).AddTo(_disposables);
            _events.SteelCues.Subscribe(c => _visuals?.PlaySteel(c)).AddTo(_disposables);

            // 灯の精：光の玉・尾・輪（位置は PerkModel.Wisps を毎フレーム読む）。当たり・爆ぜ・肩代わり・ショットの光は WispCue で。
            _orbs = new GameObject("WispOrbs").AddComponent<WispOrbs>();
            _orbs.Initialize(_perks.Wisps, body, _vfx);
            _orbs.SetMastery(PerkEffects.WispMastery(_perks.Build.CurrentValue));
            _perks.Build.Skip(1).Subscribe(b => _orbs.SetMastery(PerkEffects.WispMastery(b))).AddTo(_disposables);
            _events.WispCues.Subscribe(c => _orbs?.PlayCue(c)).AddTo(_disposables);

            // 天空の共鳴：ジャンプの踏み切り（地上から跳ぶ瞬間）に足元の風の輪。
            _lastAirSerial = _model.AirActionSerial;
            _model.AirAction.Subscribe(a =>
            {
                if (a == PlayerAirAction.Jump && _model.AirActionSerial != _lastAirSerial && _model.AirStartedFromGround) _visuals.OnJump();
                _lastAirSerial = _model.AirActionSerial;
            }).AddTo(_disposables);
        }

        /// <summary>残光の合図：残像の置き方（AfterimageEmitter）と、閃光・光の筋（BuildVisuals）へ振り分ける。色はシアン。</summary>
        void OnAfterglowCue(AfterglowCue c)
        {
            var cyan = new Color(0.31f, 0.89f, 0.933f, 1f);
            var emitter = _vfx != null ? _vfx.Afterimage : null;
            switch (c.Kind)
            {
                case AfterglowCueKind.PinGhost: emitter?.PinGhost(cyan, Mathf.Max(0.1f, c.Seconds)); break;
                case AfterglowCueKind.Trail: emitter?.Play(cyan, c.Seconds); break;
                case AfterglowCueKind.CloneFrame: emitter?.CloneFrame(cyan, c.Seconds, 0.06f); break;
                case AfterglowCueKind.BladeSlash: _visuals?.PlayBladeSlash(c.Position); break;
                case AfterglowCueKind.TimeStopBegin:
                case AfterglowCueKind.TimeStopCut:
                case AfterglowCueKind.TimeStopEnd: _visuals?.PlayTimeStop(c.Kind, c.Position); break;
                case AfterglowCueKind.AccelerationBegin: _visuals?.SetAccelerated(true); break;
                case AfterglowCueKind.AccelerationEnd: _visuals?.SetAccelerated(false); break;
            }
        }

        public void Dispose()
        {
            _disposables.Dispose();
            if (_tornadoHandler != null) _perks.Tornado.Spawned -= _tornadoHandler;
            if (_visuals != null) UnityEngine.Object.Destroy(_visuals.gameObject);
            if (_orbs != null) UnityEngine.Object.Destroy(_orbs.gameObject);
        }
    }
}

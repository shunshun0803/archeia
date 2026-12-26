using System;
using R3;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Tide
{
    /// <summary>
    /// 潮の Presenter（PlayerControllerScope に相乗り。潮の無い場面では何もしない）。
    ///
    /// 【始め】保存（ProgressModel の「地方:sluice:east/west」）から水門の開け閉めを戻し、水位もすぐ合わせる。
    /// 【毎フレーム】水位を目標へ動かして見た目（水面・浮き橋・塔の光）へ。
    /// 【深みの押し戻し】足元の水の深さ（その場所の水位 − 足の高さ）が入れない深さを超えたら、一番近い開けた陸地（TideConfig の戻り先の点）へ戻す。
    ///   戻り先の用意が無い場面では、最後に立っていた安全な場所へ戻す
    ///   （倒れない・ダメージなし）。安全な場所は「地面に立っていて、足元の水が浅い（0.8m 未満）」時に記録する
    ///   （跳んでいる間に記録すると、深みの上で記録して戻され続けるため）。戻した時は「深みには入れない」と出す（1.5 秒に 1 回まで）。
    /// 【浅瀬】足元の水の深さで移動速度を落とす（TideModel.SpeedScaleAt）。雑魚は GruntHordePresenter が同じ式で落とす。
    /// 水門の開け閉めの操作（↑ / G）は GameFlowPresenter が他の案内（門・扉・宝箱・灯火台）と並べて行う。
    /// </summary>
    public sealed class TidePresenter : IStartable, ITickable, IDisposable
    {
        readonly TideModel _tide;
        readonly TideConfig _config;
        readonly IPlayerView _player;
        readonly IGameFlowView _screen;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        readonly TinkerTinker.Story.StageConfig _stage;
        readonly GameFlowConfig _flow;
        readonly PlayerModel _playerModel;
        readonly TinkerTinker.Combat.CombatEventHub _combatEvents;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;
        readonly TinkerTinker.Grunt.GruntHordeConfig _crowd;
        readonly CompositeDisposable _disposables = new();

        Vector3 _safe;
        bool _hasSafe;
        float _noticeCooldown;
        float _deepWaterTimer;
        int _appliedVersion = -1;

        const float SafeDepth = 0.8f;
        const float MusouDeepGraceSeconds = 0.35f;

        public TidePresenter(TideModel tide, TideConfig config, IPlayerView player, IGameFlowView screen,
                             TinkerTinker.Travel.ProgressModel progress, TinkerTinker.Story.StageConfig stage, GameFlowConfig flow,
                             PlayerModel playerModel, TinkerTinker.Combat.CombatEventHub combatEvents,
                             TinkerTinker.Grunt.EncounterModel encounter = null, TinkerTinker.Grunt.GruntHordeConfig crowd = null)
        {
            _combatEvents = combatEvents;
            _playerModel = playerModel;
            _flow = flow;
            _tide = tide;
            _config = config;
            _player = player;
            _screen = screen;
            _progress = progress;
            _stage = stage;
            _encounter = encounter;
            _crowd = crowd;
        }

        /// <summary>
        /// 無双モード（第 2 章）で、制圧済みエリア数に応じて水門を自動で開くか（純粋関数・EditMode テスト対象）。
        /// エリア 2（造船所）制圧で東の水門、エリア 3（倉庫街）制圧で西の水門が開き、潮が引いて防波堤が現れる。
        /// </summary>
        public static bool ShouldAutoOpenSluice(int clearedAreas, Sluice sluice) =>
            sluice == Sluice.East ? clearedAreas >= 2 : clearedAreas >= 3;

        string RegionId => _stage != null && _stage.Stage != null ? _stage.Stage.RegionId : "";

        /// <summary>水門の保存の鍵（「地方:sluice:east」）。GameFlowPresenter も同じ鍵で書く。</summary>
        public static string SwitchKey(string regionId, Sluice s) => regionId + ":sluice:" + (s == Sluice.East ? "east" : "west");

        public void Start()
        {
            if (!_config.Enabled) return;
            _tide.Initialize(_config.Settings);
            bool musouTide = _crowd != null && _crowd.MusouEnabled && _config.Settings.SeaHigh > _config.Settings.SeaLow + 0.1f;
            if (musouTide)
            {
                // 第 2 章の無双モードでは常に満潮（両水門閉じ）から開始し、エリア 2・3 の制圧と連動して水門を開く。
                _tide.SetOpen(Sluice.East, false, instant: true);
                _tide.SetOpen(Sluice.West, false, instant: true);
                if (_encounter != null)
                {
                    _encounter.MusouAreaVersion.Subscribe(_ => SyncMusouSluices()).AddTo(_disposables);
                }
            }
            else
            {
                foreach (Sluice s in new[] { Sluice.East, Sluice.West })
                    _tide.SetOpen(s, _progress.IsSwitchOn(SwitchKey(RegionId, s)), instant: true);
            }
            _config.Apply(_tide);
            _appliedVersion = _tide.Version;

            // 祭殿の潮：最後のボス（カニ）の形態変化で満ち、撃破か倒れてやり直しで引く（満ちる円の無い場面では何も起きない）。
            _combatEvents.BossCues.Subscribe(cue =>
            {
                if (!cue.Final) return;
                if (cue.Kind == TinkerTinker.Combat.BossCueKind.PhaseShift) { if (!_config.Settings.FloodManual) _tide.SetFlooded(true); }
                else if (cue.Kind == TinkerTinker.Combat.BossCueKind.Defeated) _tide.SetFlooded(false);
            }).AddTo(_disposables);
            _combatEvents.PlayerRespawned.Subscribe(_ => _tide.SetFlooded(false, instant: true)).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        void SyncMusouSluices()
        {
            if (_encounter == null || !_tide.IsInitialized) return;
            int cleared = _encounter.MusouArea.Cleared;
            if (ShouldAutoOpenSluice(cleared, Sluice.East) && !_tide.IsOpen(Sluice.East))
            {
                _tide.SetOpen(Sluice.East, true);
                _combatEvents.PublishGameCue(TinkerTinker.Combat.GameCue.Sluice);
                _screen.ShowNotice("東の水門が開いた ─ 船渠の水が抜けていく", new Color(0.55f, 0.88f, 1f));
            }
            if (ShouldAutoOpenSluice(cleared, Sluice.West) && !_tide.IsOpen(Sluice.West))
            {
                _tide.SetOpen(Sluice.West, true);
                _combatEvents.PublishGameCue(TinkerTinker.Combat.GameCue.Sluice);
                _screen.ShowNotice("潮が引いていく ─ 沖への防波堤が現れる", new Color(0.55f, 0.88f, 1f));
            }
        }

        public void Tick()
        {
            if (!_config.Enabled || !_tide.IsInitialized) return;
            _tide.Tick(Time.deltaTime);
            if (_tide.Version != _appliedVersion)
            {
                _config.Apply(_tide);
                _appliedVersion = _tide.Version;
            }
            GuardDeepWater();
            // 浅瀬で足が重い：足元の水の深さで移動速度を落とす（PlayerModel が通常移動・スプリント・ガードの速さに掛ける）。
            Vector3 p = _player.CharacterPosition;
            _playerModel.MoveSpeedScale = _tide.SpeedScaleAt(p, p.y);
        }

        void GuardDeepWater()
        {
            if (_noticeCooldown > 0f) _noticeCooldown -= Time.unscaledDeltaTime;
            Vector3 p = _player.CharacterPosition;
            if (_tide.IsTooDeep(p, p.y))
            {
                // 無双モードでは狭い沼（第 3 章など）での回避や一瞬の踏み外しで即ワープされないよう 0.35 秒猶予を設ける。
                if (_crowd != null && _crowd.MusouEnabled)
                {
                    _deepWaterTimer += Time.deltaTime;
                    if (_deepWaterTimer < MusouDeepGraceSeconds) return;
                }
                _deepWaterTimer = 0f;

                // 直前の安全な足場（_safe）が沈んでいなければ、遠い LandPoints ではなくすぐ横の足場へ戻す。
                Vector3 dest;
                if (_hasSafe && !_tide.IsTooDeep(_safe, _safe.y))
                {
                    dest = _safe + Vector3.up * 0.1f;
                }
                else
                {
                    int land = _tide.NearestLandPoint(p, _config.LandPoints, SafeDepth);
                    if (land >= 0) dest = _config.LandPoints[land] + Vector3.up * 0.1f;
                    else if (_flow != null && _flow.Bonfires.Length > 0 && _flow.Bonfires[0] != null) dest = _flow.Bonfires[0].RestPose.position;
                    else return;
                }
                _safe = dest;
                _player.Teleport(_safe, Quaternion.LookRotation(Flat(_safe - p).sqrMagnitude > 1e-4f ? Flat(_safe - p) : Vector3.forward));
                if (_noticeCooldown <= 0f)
                {
                    _screen.ShowNotice("深みには入れない", new Color(0.6f, 0.85f, 1f));
                    _noticeCooldown = 1.5f;
                }
                return;
            }
            _deepWaterTimer = 0f;
            if (_player.IsGrounded && _tide.DepthAt(p, p.y) < SafeDepth)
            {
                _safe = p;
                _hasSafe = true;
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

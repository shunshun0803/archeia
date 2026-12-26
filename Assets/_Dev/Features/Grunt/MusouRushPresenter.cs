using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatFx;
using TinkerTinker.CombatVfx;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 無双のラストラッシュを「区切りの合図」に格上げする Presenter（2026-12-06 ユーザー採用の L1〜L3）。
    ///
    /// 【なぜ】以前は残り 15 体で「ラストラッシュ！　残り 15 体」の一行の知らせが出るだけで、「しょぼい・重くしたい」と言われた。
    /// 桜井氏の「ギュッとしてパッと解消」の形に合わせ、入り（ギュッ）と締め（パッ）を両方はっきり見せる：
    ///   L1 入り：0.4 秒の暗転＋太鼓の一打＋中央に大きく「最後の突撃　残り N」（N＝MusouRunRules.LastRushRemaining）。
    ///   L2 最中：残った敵が赤く光る（GruntView）・画面の縁が赤く脈打つ・曲が大群の波の曲へ一段上がる（AudioDirector）。
    ///   L3 締め：最後の 1 体を倒した瞬間に 0.3 倍のスローを 0.8 秒＋足元で光が爆ぜる＋中央に大きく「エリア制圧」。
    ///
    /// 【役割分担】いつ起きたかは GruntHordePresenter が合図（GameCue.LastRush / AreaSecured）と EncounterModel.MusouLastRush で知らせる。
    /// ここは合図を受けて、画面（View）・時間（HitStopService）・粒（ImpactLayersEmitter）に振り分けるだけ。音は AudioDirector が同じ合図で鳴らす。
    /// </summary>
    public sealed class MusouRushPresenter : IStartable, ITickable, IDisposable
    {
        // 【締めのスローの速さ】倍。【締めのスローの長さ】実時間の秒（HitStopService は実時間で数える）。
        const float SecureSlowScale = 0.3f;
        const float SecureSlowSeconds = 0.8f;

        // 締めの爆ぜの色：夜明けの暖かい白＝「祓った（終わらせた）」。ボスの赤橙と見分ける。
        // 12-12：蒼白（永遠の色）から変更。祓う＝永遠に戻すのではなく終わらせる（WorldBible 1 節）。
        static readonly Color SecureSpark = new Color(3.4f, 2.8f, 2.0f, 1f);

        readonly IMusouRushView _view;
        readonly EncounterModel _encounter;
        readonly CombatEventHub _events;
        readonly HitStopService _hitStop;
        readonly IPlayerView _player;
        readonly CombatVfxConfig _vfx;
        readonly CompositeDisposable _disposables = new();

        public MusouRushPresenter(IMusouRushView view, EncounterModel encounter, CombatEventHub events, HitStopService hitStop,
                                  IPlayerView player, CombatVfxConfig vfx = null)
        {
            _view = view;
            _encounter = encounter;
            _events = events;
            _hitStop = hitStop;
            _player = player;
            _vfx = vfx;
        }

        public void Start()
        {
            _events.GameCues.Subscribe(OnCue).AddTo(_disposables);
        }

        void OnCue(GameCue cue)
        {
            if (!_encounter.MusouRun) return;
            if (cue == GameCue.LastRush)
            {
                int rem = _encounter.MusouArea.Remaining(_encounter.Kills.CurrentValue);
                _view.PlayRushStart(rem);
            }
            else if (cue == GameCue.AreaSecured)
            {
                // スロー：最後の一撃の「止め絵」。ヒットストップ（0.05 倍）より弱く長い＝周りが見える遅さ。
                _hitStop.Request(SecureSlowSeconds, SecureSlowScale);
                Burst(_player.CharacterPosition + _player.CharacterForward * 1.5f);
                _view.PlayAreaSecured("エリア制圧");
            }
        }

        /// <summary>締めの爆ぜ：空気のゆがみの大きな輪・地面を這う光の輪・噴き上がる火花・漂う光の粒。</summary>
        void Burst(Vector3 at)
        {
            var fx = _vfx != null ? _vfx.ImpactLayers : null;
            if (fx == null) return;
            fx.Distortion(at + Vector3.up * 1f, 9f, 0.045f);
            fx.GroundRing(at, 4f, new Color(0.55f, 0.85f, 0.95f, 0.45f), 9f);
            fx.Sparks(at + Vector3.up * 0.5f, Vector3.up, 30, SecureSpark, 12f);
            fx.Embers(at + Vector3.up * 0.8f, 24, SecureSpark, 2.2f, 1.6f);
        }

        public void Tick()
        {
            _view.SetRushPulse(_encounter.MusouRun && _encounter.MusouLastRush);
        }

        public void Dispose() => _disposables.Dispose();
    }
}

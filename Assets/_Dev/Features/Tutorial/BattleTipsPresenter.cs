using System;
using R3;
using TinkerTinker.CombatHud;
using TinkerTinker.LifeFlame;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Tutorial
{
    /// <summary>
    /// 戦いの中の知らせの Presenter（2026-12-06 チュートリアル作り直し 案 B。仕様：Docs/Notes/Tutorial.md「戦いの中の知らせ」）。
    ///
    /// 【何をするか】本編の群れの中で「初めてその場面になった瞬間」を見張り、BattleTipQueue へ入れ、出す番が来たら
    ///   チュートリアルと同じパネルに「手引き」として 1 つずつ出す（6 秒で消える）。
    /// 【なぜ別の Presenter か】囲いの段（TutorialPresenter）は「やらせて数える」、こちらは「起きたら教える」で役目が違う。
    ///   分けておくと、片方を外しても（例：無双でない章）もう片方がそのまま動く。
    /// 【場面の拾い方】
    ///  ・状態（乱れ・熾火高鳴・低火・必殺満タン・隊長）＝毎フレーム見る。出せない間に起きても、出せるようになってから
    ///    まだその状態なら出る（例：目覚めの演出中に乱れたら、演出が終わった所で出る）。
    ///  ・出来事（種火が落ちた）＝通知を購読。出せない間の通知は捨てる（次の種火で出る）。
    /// 【出さない時】無双でない場面（Dev 以外）・囲いの段の最中・目覚めの演出の間・倒れている間。
    /// </summary>
    public sealed class BattleTipsPresenter : IStartable, ITickable, IDisposable
    {
        readonly TutorialModel _tutorial;
        readonly ITutorialView _view;
        readonly LifeFlameModel _flame;
        readonly ComboCounterModel _combo;
        readonly PlayerResourceModel _resources;
        readonly IPlayerView _playerView;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;
        readonly TinkerTinker.Story.StoryModel _story;
        readonly bool _enabled;
        readonly BattleTipQueue _queue = new();
        readonly CompositeDisposable _disposables = new();

        bool _tutorialWasRunning;

        /// <summary>【完了の後の待ち】囲いの段の「完了」表示（8 秒）が消えるまで知らせを待たせる秒。</summary>
        public const float AfterTutorialHold = 8f;

        public BattleTipsPresenter(TutorialModel tutorial, ITutorialView view, LifeFlameModel flame, ComboCounterModel combo,
                                   PlayerResourceModel resources, IPlayerView playerView, TinkerTinker.Grunt.EncounterModel encounter,
                                   TinkerTinker.Story.StoryModel story, TinkerTinker.Grunt.GruntHordeConfig crowd = null)
        {
            _tutorial = tutorial;
            _view = view;
            _flame = flame;
            _combo = combo;
            _resources = resources;
            _playerView = playerView;
            _encounter = encounter;
            _story = story;
            _enabled = crowd != null && crowd.MusouEnabled; // 命火・乱れ・種火は無双の章だけの仕組み
        }

        /// <summary>今は知らせを出してよいか。</summary>
        bool CanShow => _enabled && !_tutorial.IsRunning && _story.PlayReady.CurrentValue && !_flame.IsBurnedOut;

        public void Start()
        {
            if (!_enabled) return;
            // 種火が落ちた（雑魚の小さな種火・隊長の大きな種火）。
            _flame.SmallEmberDropped.Subscribe(_ => _queue.Trigger(BattleTip.Ember, CanShow)).AddTo(_disposables);
            _encounter.MusouCaptainDefeated.Subscribe(_ => _queue.Trigger(BattleTip.Ember, CanShow)).AddTo(_disposables);
        }

        public void Tick()
        {
            if (!_enabled) return;

            // 囲いの段が終わった瞬間：「完了」の表示が消えるまで待たせる（上書きすると読めない）。
            bool running = _tutorial.IsRunning;
            if (_tutorialWasRunning && !running) _queue.Hold(AfterTutorialHold);
            _tutorialWasRunning = running;

            if (CanShow)
            {
                if (_flame.Unrest.CurrentValue >= 1) _queue.Trigger(BattleTip.Unrest, true);
                if (_combo.FeverTier >= 1) _queue.Trigger(BattleTip.Fever, true);
                if (_flame.Flame.CurrentValue < LifeFlameRules.LowFlame) _queue.Trigger(BattleTip.LowFlame, true);
                if (_resources.Musou.CurrentValue >= _playerView.ResourceSettings.MaxMusou) _queue.Trigger(BattleTip.Awaken, true);
                if (_encounter.MusouCaptainPosition.HasValue) _queue.Trigger(BattleTip.Captain, true);
            }

            // ヒットストップ・スロー中も知らせの時間は進める（実時間）。
            var tip = _queue.Tick(Time.unscaledDeltaTime);
            if (tip.HasValue && CanShow)
                _view.ShowTip(BattleTipTexts.Title(tip.Value), BattleTipTexts.Body(tip.Value), BattleTipQueue.ShowSeconds);
        }

        public void Dispose() => _disposables.Dispose();
    }
}

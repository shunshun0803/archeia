using System;
using R3;
using TinkerTinker.Audio;
using TinkerTinker.Story;
using TinkerTinker.Transitions;
using TinkerTinker.Travel;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Menu
{
    /// <summary>
    /// タイトル画面の Presenter（TitleScope のエントリポイント）。
    ///
    /// 【流れ】真っ黒から 1.5 秒で明転 → 題 → メニュー。BGM はプロローグの曲（灯守の目覚めと同じ「誓い」の曲）。
    /// 【はじめから】セーブ（ProgressModel）を消して第 1 章へ（目覚め・チュートリアルから）。設定（音量）は消さない。
    /// 【つづきから】最後にいたシーン（ProgressModel.LastScene＝地方か祠。各シーンの始めに GameFlowPresenter が書く）へ。
    ///   セーブが無ければ押せない。地方の中の位置は保存していないので、その地方の始まり（到着の演出）から。
    /// 【終了】ビルドではアプリを閉じる、エディタでは Play を止める。
    /// どれも 0.8 秒暗転してから。
    ///
    /// 【始まりの演出（2026-11-16）】黒 → ロゴカード（TinkerTinker、約 1.5 秒）→ 明転（ここで BGM が始まる）→ 題が光の掃きとともに現れる →
    ///   メニューが滑り込む。最初のボタン 1 回でここまでを飛ばしてメニューへ。ゲームから戻ってきた時（読み込み画面経由）はロゴを出さず、
    ///   読み込み画面が開くのを少し待ってから明転する。
    /// </summary>
    public sealed class TitlePresenter : IStartable, ITickable, IDisposable
    {
        readonly ITitleView _view;
        readonly ProgressModel _progress;
        readonly SettingsModel _settings;
        readonly ISoundPlayer _sound;
        readonly CompositeDisposable _disposables = new();

        TitleIntroMachine _intro;   // 始まりの演出の状態機械（純粋 C#。どの段階の押下も最終状態へ飛ばす）
        float _fadeLin = 1f;     // 暗転の直線の進み（1＝真っ黒 → 0＝見える。View がイーズを掛ける）
        bool _afterGame;         // ゲームから戻ってきた（ロゴなし）
        TitleCommand? _pending;
        float _leaveTimer;

        const float LogoSeconds = TitleIntroMachine.LogoSeconds;
        const float LogoIn = 0.45f, LogoOut = 0.35f;
        const float FadeInSeconds = 1.5f;
        const float SkipFadeSeconds = 0.3f;
        const float LeaveSeconds = FadeCurve.OutSeconds;

        public TitlePresenter(ITitleView view, ProgressModel progress, SettingsModel settings, ISoundPlayer sound)
        {
            _view = view;
            _progress = progress;
            _settings = settings;
            _sound = sound;
        }

        public void Start()
        {
            Time.timeScale = 1f;
            // 音量の設定（全体＝AudioListener、BGM・効果音＝SoundSystem）。ゲーム中は AudioDirector が同じことをする。
            _settings.Master.Subscribe(v => AudioListener.volume = v).AddTo(_disposables);
            _settings.Bgm.CombineLatest(_settings.Sfx, (b, s) => (b, s))
                .Subscribe(v => _sound.SetVolumes(v.b, v.s)).AddTo(_disposables);

            _settings.Outline.Subscribe(v => OutlineRenderFeature.Apply(v >= 0.5f)).AddTo(_disposables);
            _view.SetOutline(_settings.Outline.CurrentValue >= 0.5f);
            _view.SetFade(1f);
            _afterGame = LoadingScreen.ConsumeArrival(MenuTexts.TitleScenePath);
            _intro = new TitleIntroMachine(_afterGame);
            _view.SetLogo(0f);
            _view.Show(_progress.HasAnyProgress, _settings.Master.CurrentValue, _settings.Bgm.CurrentValue, _settings.Sfx.CurrentValue, _settings.Vibration.CurrentValue);
            _view.SetGameCleared(_progress.IsCleared("ch6"));
            _view.Commands.Subscribe(OnCommand).AddTo(_disposables);
            _view.SettingChanged.Subscribe(s => _settings.Set(s.kind, s.value)).AddTo(_disposables);
            _view.Feedback.Subscribe(f => _sound.Play(f switch
            {
                MenuFeedback.Move => SoundId.UiMove,
                MenuFeedback.Back => SoundId.UiBack,
                _ => SoundId.UiConfirm,
            }, Vector3.zero)).AddTo(_disposables);
        }

        public void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            if (_pending == null)
            {
                TickIntro(dt);
                return;
            }
            _leaveTimer += dt;
            _view.SetFade(Mathf.Clamp01(_leaveTimer / LeaveSeconds));
            if (_leaveTimer < LeaveSeconds) return;
            var command = _pending.Value;
            _pending = null;
            Execute(command);
        }

        /// <summary>始まりの演出：ロゴ → 明転＋BGM → 題の登場。ボタンが押されたらメニューまで飛ばす。</summary>
        void TickIntro(float dt)
        {
            bool pressed = _view.ConsumeAnyPress();
            var action = _intro.Tick(dt, pressed, _view.IsMenuReady);
            switch (_intro.Current)
            {
                case TitleIntroMachine.Phase.Logo:
                    float a = Mathf.Min(_intro.PhaseTime / LogoIn, (LogoSeconds - _intro.PhaseTime) / LogoOut);
                    _view.SetLogo(FadeCurve.Ease(a));
                    break;
                case TitleIntroMachine.Phase.Reveal:
                    float seconds = _intro.Skipped ? SkipFadeSeconds : FadeInSeconds;
                    _fadeLin = Mathf.MoveTowards(_fadeLin, 0f, dt / seconds);
                    _view.SetFade(_fadeLin);
                    break;
            }
            Apply(action);
        }

        void Apply(TitleIntroAction action)
        {
            switch (action)
            {
                case TitleIntroAction.BeginReveal: StartReveal(false); break;
                case TitleIntroAction.BeginRevealAndSkip: StartReveal(true); break;
                case TitleIntroAction.Skip:
                    _view.SkipToMenu();
                    break;
                case TitleIntroAction.ForceFinal:
                    // 保険：登場が終わっているはずなのにメニューが押せない。暗転も外して最終状態を強制する。
                    Debug.LogWarning("[Title] メニューが時間内に押せる状態にならなかったため、最終状態を強制します。");
                    _fadeLin = 0f;
                    _view.SetFade(0f);
                    _view.SetLogo(0f);
                    _view.BeginReveal();
                    _view.SkipToMenu();
                    break;
            }
        }

        void StartReveal(bool skip)
        {
            _view.SetLogo(0f);
            _view.BeginReveal();
            if (skip) _view.SkipToMenu();
            // 曲は明転と一緒に始まる（ロゴの間は無音）。
            _sound.SetBgm(BgmTrack.Prologue, 2f);
        }

        void OnCommand(TitleCommand command)
        {
            if (_pending != null) return;
            if (command == TitleCommand.Continue && !_progress.HasAnyProgress) return;
            _pending = command;
            _leaveTimer = 0f;
            _sound.SetBgm(BgmTrack.None, LeaveSeconds);
        }

        void Execute(TitleCommand command)
        {
            switch (command)
            {
                case TitleCommand.NewGame:
                    _progress.ResetAll();
                    SceneLoader.Load(MenuTexts.FirstChapterPath, true);
                    break;
                case TitleCommand.Continue:
                    // 本編クリア後は「灯守の祠」へ直行し、全 6 章を自由に再挑戦できるようにする。
                    string dest = _progress.IsCleared("ch6")
                        ? "Assets/_Dev/Scenes/Hub.unity"
                        : (string.IsNullOrEmpty(_progress.LastScene) ? MenuTexts.FirstChapterPath : _progress.LastScene);
                    SceneLoader.Load(dest, true);
                    break;
                case TitleCommand.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        public void Dispose() => _disposables.Dispose();
    }
}

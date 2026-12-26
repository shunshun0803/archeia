using System;
using R3;
using TinkerTinker.Audio;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Menu
{
    /// <summary>
    /// ポーズメニューの Presenter（PlayerControllerScope に相乗り）。
    ///
    /// 【開く】Start / Esc（IPlayerView.MenuPressed）。開けるのは遊んでいる時だけ：始まりの演出・語り・倒れている間・クリア画面・
    ///   ヒットストップなどで時間が止まっている間は開かない（それぞれ同じボタンを別の意味で使っている）。
    /// 【止める】Time.timeScale を 0 にし（開く前の値を覚えて戻す）、ゲームの入力を止める（PlayerView.SetGameplayInput(false)）。
    ///   BGM は少し絞る。メニューの操作は uGUI の EventSystem（時間が止まっていても動く）。
    /// 【閉じる】再開を押す／最初のページで戻る。メニューを閉じたボタン（決定・Esc）がそのままゲームの入力（回避など）として
    ///   効かないよう、ゲームの入力を戻すのは 0.2 秒後（実時間）。同じ理由で、閉じた直後はメニューを開き直さない。
    /// 【設定】音量のスライダー → SettingsModel（保存）→ AudioDirector が購読して音に反映。
    /// </summary>
    public sealed class PauseMenuPresenter : IStartable, ITickable, IDisposable
    {
        readonly PauseModel _pause;
        readonly IPauseMenuView _view;
        readonly IPlayerView _player;
        readonly PlayerHealthModel _health;
        readonly StoryModel _story;
        readonly GameFlowModel _gameFlow;
        readonly SettingsModel _settings;
        readonly ISoundPlayer _sound;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        readonly PlayerResourceModel _resources;
        readonly TinkerTinker.Perks.PerkModel _perks;
        readonly CompositeDisposable _disposables = new();

        float _timeScaleBefore = 1f;
        float _resumeTimer;   // 閉じてからゲームの入力を戻すまで（実時間）
        bool _leaving;        // タイトルへ戻る途中

        const float ResumeInputDelay = 0.2f;

        public PauseMenuPresenter(PauseModel pause, IPauseMenuView view, IPlayerView player, PlayerHealthModel health, StoryModel story,
                                  GameFlowModel gameFlow, SettingsModel settings, ISoundPlayer sound,
                                  TinkerTinker.Travel.ProgressModel progress, PlayerResourceModel resources,
                                  TinkerTinker.Perks.PerkModel perks)
        {
            _perks = perks;
            _progress = progress;
            _resources = resources;
            _pause = pause;
            _view = view;
            _player = player;
            _health = health;
            _story = story;
            _gameFlow = gameFlow;
            _settings = settings;
            _sound = sound;
        }

        public void Start()
        {
            // 輪郭線：設定の値（起動時の保存値も含む）を描画機能へ反映する。
            _settings.Outline.Subscribe(v => OutlineRenderFeature.Apply(v >= 0.5f)).AddTo(_disposables);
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
            if (_leaving) return;
            if (_pause.IsPaused.CurrentValue) return; // ポーズ中の操作は View（EventSystem）が受ける

            if (_resumeTimer > 0f)
            {
                _resumeTimer -= Time.unscaledDeltaTime;
                if (_resumeTimer <= 0f) _player.SetGameplayInput(true);
                return;
            }
            if (_player.MenuPressed && CanPause()) Open();
        }

        /// <summary>今ポーズしてよいか（遊んでいる最中だけ）。</summary>
        bool CanPause() =>
            _story.PlayReady.CurrentValue && !_health.IsDead.CurrentValue && !_gameFlow.Cleared && Time.timeScale > 0.5f;

        void Open()
        {
            _timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            _pause.Set(true);
            _player.SetGameplayInput(false);
            // 一時停止＝UI 以外の音を 800Hz のローパスでこもらせ BGM を 0.45 倍に（スナップショット Pause、実時間で 0.15 秒）。
            _sound.SetSnapshot(AudioSnapshot.Pause, 0.15f);
            _sound.Play(SoundId.UiPause, Vector3.zero);
            _view.SetBlessings(BlessingHeader(), BlessingGroupList());
            _view.SetOutline(_settings.Outline.CurrentValue >= 0.5f);
            _view.Show(_settings.Master.CurrentValue, _settings.Bgm.CurrentValue, _settings.Sfx.CurrentValue, _settings.Vibration.CurrentValue, StatusLine());
        }

        /// <summary>
        /// 「受けた祝福」のページの見出し行（Lv・選べる祝福の数）。カードの一覧は系統ごとにまとめて View が組む（選ぶ画面の一覧パネルと同じ部品）。
        /// </summary>
        string BlessingHeader()
        {
            if (!_perks.Enabled) return "<color=#FFFFFF99>この場所では祝福を選べない。</color>";
            return $"<color=#FFFFFF99>Lv {_perks.Level.CurrentValue}　　選べる祝福 ×{_perks.PendingCount.CurrentValue}</color>";
        }

        /// <summary>受けた祝福を系統ごとにまとめる（ポーズ一覧で効果も読めるよう説明文つき）。</summary>
        System.Collections.Generic.List<TinkerTinker.Perks.BlessingGroup> BlessingGroupList()
        {
            var owned = new System.Collections.Generic.List<(TinkerTinker.Perks.PerkFamily, string, int, bool, string)>();
            if (_perks.Enabled)
                foreach (var (def, level) in _perks.Owned()) owned.Add((def.Family, def.Name, level, def.IsSpecialSet, def.TextFor(level)));
            return TinkerTinker.Perks.BlessingGroups.Build(owned);
        }

        /// <summary>
        /// 一時停止の最初のページの 1 行：祝福のレベル・選べる回数・選び直しの権利・この章の宝箱の欠片。
        /// （以前の 能力値レベル・剣・防具・欠片・強化石 の行は撤去。祝福を使わない場面は空。）
        /// </summary>
        string StatusLine()
        {
            if (!_perks.Enabled) return "";
            string line = $"Lv {_perks.Level.CurrentValue}　　選べる祝福 ×{_perks.PendingCount.CurrentValue}　　選び直し ×{_perks.Rerolls.CurrentValue}";
            int chest = _perks.ChestHpShards + _perks.ChestEstusShards + _perks.ChestSpiritShards;
            if (chest > 0) line += $"　　宝箱の欠片 ×{chest}";
            return line;
        }

        void OnCommand(PauseCommand command)
        {
            switch (command)
            {
                case PauseCommand.Resume:
                    Resume();
                    break;
                case PauseCommand.ToTitle:
                    _leaving = true;
                    _view.Hide();
                    SceneLoader.Load(MenuTexts.TitleScenePath); // timeScale は SceneLoader が 1 に戻す
                    break;
            }
        }

        void Resume()
        {
            if (!_pause.IsPaused.CurrentValue) return;
            _view.Hide();
            _pause.Set(false);
            Time.timeScale = _timeScaleBefore > 0f ? _timeScaleBefore : 1f;
            _sound.SetSnapshot(AudioSnapshot.Default, 0.2f);
            _sound.Play(SoundId.UiUnpause, Vector3.zero);
            _resumeTimer = ResumeInputDelay;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            if (_pause.IsPaused.CurrentValue && Time.timeScale == 0f) Time.timeScale = 1f;
        }
    }
}

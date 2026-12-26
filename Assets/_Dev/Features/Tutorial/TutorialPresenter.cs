using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.LockOn;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Tutorial
{
    /// <summary>
    /// チュートリアルの Presenter（VContainer のエントリポイント、PlayerControllerScope に相乗り）。
    ///
    /// 【流れ】プレイヤーが初期エリアの中から始めたら、出口を閉めて 1 段階ずつ指示を出す。
    /// プレイヤーの行動（PlayerModel の状態変化・ヒットの通知・ロックオン）を TutorialModel.Report へ流し、
    /// 段階が進んだら表示を更新、全部終わったら出口を開ける。エリアの外から始めた（デバッグで平原やボス前に置いた）時は飛ばす。
    /// 【行動の拾い方】
    ///  ・移動＝毎フレームの水平移動量を足す（ワープのような大きな跳びは数えない）
    ///  ・攻撃＝刃の一振り（SwingId が正）の当たり（特殊攻撃の当たりは数えず、出した回数で数える）。スキルの当たり（負の番号）は数えない
    ///  ・回避／スキル／無双乱舞＝行動の番号が 0→非0 になった瞬間
    ///  ・ガード＝構えている秒数、ロックオン＝対象ができた瞬間
    /// 無双乱舞の段階に入ったらゲージを満タンにする（ここまでの戦いでは溜まりきらないため）。スキルの段階では気力も満タンに。
    /// </summary>
    public sealed class TutorialPresenter : IStartable, ITickable, IDisposable
    {
        readonly TutorialModel _model;
        readonly ITutorialView _view;
        readonly TutorialArea _area;
        readonly bool _combatAwakeningEnabled;
        readonly IPlayerView _playerView;
        readonly PlayerModel _player;
        readonly PlayerResourceModel _resources;
        readonly LockOnModel _lockOn;
        readonly CombatEventHub _combatEvents;
        readonly CompositeDisposable _disposables = new();

        Vector3 _lastPosition;
        bool _hasLastPosition;

        // 物語（目覚めの演出・灯火の声）が終わるまで待っている。
        readonly TinkerTinker.Story.StoryModel _story;
        bool _waitingForStory;
        readonly PlayerHealthModel _health;
        readonly TinkerTinker.GameFlow.EstusModel _estus;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        const string TutorialDoneSwitch = "tutorial:done";

        public TutorialPresenter(TutorialModel model, ITutorialView view, TutorialArea area, IPlayerView playerView,
                                 PlayerModel player, PlayerResourceModel resources, LockOnModel lockOn, CombatEventHub combatEvents,
                                 TinkerTinker.Story.StoryModel story, PlayerHealthModel health, TinkerTinker.GameFlow.EstusModel estus,
                                 TinkerTinker.Grunt.GruntHordeConfig crowd = null, TinkerTinker.Travel.ProgressModel progress = null)
        {
            _health = health;
            _estus = estus;
            _progress = progress;
            _story = story;
            _model = model;
            _view = view;
            _area = area;
            _combatAwakeningEnabled = crowd != null && crowd.MusouEnabled;
            _playerView = playerView;
            _player = player;
            _resources = resources;
            _lockOn = lockOn;
            _combatEvents = combatEvents;
        }

        public void Start()
        {
            // 第 1 章の 2 回目以降（第 1 章クリア済み、または一度チュートリアルを完了済み）はチュートリアルを自動で飛ばす。
            bool alreadyCompleted = _progress != null && (_progress.IsCleared("ch1") || _progress.IsSwitchOn(TutorialDoneSwitch));
            if (_area.TutorialEnabled && !alreadyCompleted && _area.Contains(_playerView.CharacterPosition))
            {
                _area.SetExitOpen(false);
                _model.Begin();
            }
            else
            {
                // エリアの外から始めた／2 回目以降：チュートリアルは飛ばして出口は開けておく。
                _area.SetExitOpen(true);
                _model.Skip();
                _view.Hide();
            }

            // 段階の表示（購読直後に今の段階が 1 回流れる）。
            _model.Step
                .Subscribe(OnStepChanged)
                .AddTo(_disposables);
            _model.Amount
                .Subscribe(a => { if (_model.IsRunning) _view.SetProgress(WithSkipHint(TutorialTexts.Progress(_model.Step.CurrentValue, a))); })
                .AddTo(_disposables);

            // --- プレイヤーの行動を拾う ---
            _combatEvents.PlayerHitLanded
                .Select(hit => ClassifyHit(hit, _player.IsHeavyCombo))
                .Where(a => a.HasValue)
                .Subscribe(a => _model.Report(a.Value))
                .AddTo(_disposables);
            _player.EvadeDir
                .Where(dir => dir > 0)
                .Subscribe(_ => _model.Report(TutorialAction.Evaded))
                .AddTo(_disposables);
            _player.SkillIndex
                .Where(i => i > 0)
                .Where(i => !_player.SpecialSet.OwnsSkill(i)) // 特殊攻撃の組の技はスキルに数えない（下の SpecialStarted が数える）
                .Subscribe(i => _model.Report(i == PlayerModel.UltimateSkillIndex ? TutorialAction.MusouUsed : TutorialAction.SkillUsed))
                .AddTo(_disposables);
            // 特殊攻撃（△）・強化特殊攻撃（△ 長押し）が始まった瞬間。強化特殊攻撃の段階に入ったら（特殊攻撃 2 回の後）ゲージをもう一度満たす。
            _player.SpecialStarted
                .Subscribe(k => _model.Report(k == SpecialKind.Ex ? TutorialAction.ExUsed : TutorialAction.SpecialUsed))
                .AddTo(_disposables);
            _model.Amount
                .Where(a => _model.Step.CurrentValue == TutorialStep.SpecialAttack && a >= TutorialModel.SpecialUsesRequired)
                .Subscribe(_ => _resources.FillSpecial(_playerView.ResourceSettings))
                .AddTo(_disposables);
            // 12-06 作り直し：ジャンプ攻撃・急降下・覚醒・回復・ロックオン・ガードの段は外した（BattleTips の知らせへ）。
        }

        /// <summary>
        /// 当たりをチュートリアルの行動に分類する純粋関数（テスト可能）。
        ///  ・通常の刃の当たり（SwingId が正）→ 通常攻撃
        ///  ・特殊攻撃（強攻撃 1 段目＝hit.Heavy か heavyCombo）・スキル・強化特殊攻撃（SwingId は負）→ 数えない（null）。
        ///    特殊攻撃の段階は「当てた回数」ではなく「出した回数」（SpecialStarted）で数える。
        /// </summary>
        public static TutorialAction? ClassifyHit(in HitInfo hit, bool heavyCombo)
        {
            if (hit.SwingId <= 0 || hit.Heavy || heavyCombo) return null;
            return TutorialAction.HitLanded;
        }

        public void Tick()
        {
            if (!_model.IsRunning) return;
            // 目覚めの演出と灯火の声が終わるまで待つ（数えない・出さない）。終わった瞬間に最初の段階を出す
            // ＝「目覚める → 灯火の声 → 体を慣らせ（チュートリアル）」と重ならず自然につながる。
            if (!_story.PlayReady.CurrentValue || _story.InGreeting.CurrentValue)
            {
                // 始まりの順番によっては Start で一度出ていることがあるので、待ちに入った時に隠す。
                if (!_waitingForStory) { _waitingForStory = true; _view.Hide(); }
                return;
            }
            if (_waitingForStory)
            {
                _waitingForStory = false;
                OnStepChanged(_model.Step.CurrentValue);
            }
            float dt = Time.deltaTime;

            // 飛ばす：[SHARE / Backspace] を【飛ばす長押し】秒押し続ける（誤って一度押しただけでは飛ばない）。
            if (SkipHeld()) _skipHeld += Time.unscaledDeltaTime; else _skipHeld = 0f;
            if (_skipHeld >= SkipHoldSeconds)
            {
                _skipHeld = 0f;
                _model.Skip();
                _progress?.SetSwitch(TutorialDoneSwitch, true);
                _area.SetExitOpen(true);
                _view.ShowDone(TutorialTexts.Title(TutorialStep.Done), TutorialTexts.Body(TutorialStep.Done), 8f);
                return;
            }

            // 途中で初期エリアの外に出た（デバッグで別の場所へ移した等。普段は出口が閉じていて出られない）→ 飛ばす。
            // 判定の半径は壁より内側なので、壁際を「外」と誤判定しないよう大きく余裕を取る。
            if (!_area.Contains(_playerView.CharacterPosition, 8f))
            {
                _model.Skip();
                _area.SetExitOpen(true);
                _view.Hide();
                return;
            }

            // 移動した距離（水平）。1 フレームで 2m を超える跳び（復活・ワープ）は数えない。
            Vector3 p = _playerView.CharacterPosition;
            if (_hasLastPosition)
            {
                Vector3 d = p - _lastPosition;
                d.y = 0f;
                float m = d.magnitude;
                if (m < 2f) _model.Report(TutorialAction.Moved, m);
            }
            _lastPosition = p;
            _hasLastPosition = true;

        }

        void OnStepChanged(TutorialStep step)
        {
            // 目覚めの演出・灯火の声の間は出さない（終わった所で今の段階を出し直す＝Tick）。
            if ((!_story.PlayReady.CurrentValue || _story.InGreeting.CurrentValue) && step != TutorialStep.Done) { _view.Hide(); return; }
            if (step == TutorialStep.Done)
            {
                // 飛ばした時（最初から Done）は何も出さない。進めて終わった時だけ出口を開けて完了を見せる。
                if (_hasLastPosition || _model.Amount.CurrentValue > 0f)
                {
                    _progress?.SetSwitch(TutorialDoneSwitch, true);
                    _area.SetExitOpen(true);
                    _view.ShowDone(TutorialTexts.Title(step), TutorialTexts.Body(step), 8f);
                }
                return;
            }

            var s = _playerView.ResourceSettings;
            if (step == TutorialStep.Skill) _resources.Fill(spirit: true, musou: false, s);
            if (step == TutorialStep.SpecialAttack) _resources.FillSpecial(s); // 強化特殊攻撃を試せるよう特殊ゲージを満たす

            _view.ShowStep((int)step + 1, TutorialModel.StepCount, TutorialTexts.Title(step), TutorialTexts.Body(step));
            _view.SetProgress(WithSkipHint(TutorialTexts.Progress(step, 0f)));
        }

        /// <summary>【飛ばす長押し】秒。</summary>
        public const float SkipHoldSeconds = 1f;
        float _skipHeld;

        static bool SkipHeld()
        {
            var pad = UnityEngine.InputSystem.Gamepad.current;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return (pad != null && pad.selectButton.isPressed) || (kb != null && kb.backspaceKey.isPressed);
        }

        /// <summary>進み具合の後ろに、飛ばし方を小さく添える。</summary>
        static string WithSkipHint(string progress) => string.IsNullOrEmpty(progress) ? progress : progress + "　　[SHARE / Backspace] 長押しで飛ばす";

        public void Dispose() => _disposables.Dispose();
    }
}

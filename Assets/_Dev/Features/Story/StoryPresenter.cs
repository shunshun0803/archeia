using System;
using R3;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Story
{
    /// <summary>
    /// 物語の Presenter（純粋 C#、PlayerControllerScope に相乗り）。
    ///
    /// 【始まり】章のシーンが始まったら時間を止めて（Time.timeScale = 0）あらすじを見せる。閉じたら時間を戻して遊べる。
    ///   止めるのは、語りの裏で敵が動いたり灯火台の演出が進んだりしないように（語りの表示は実時間で進む）。
    /// 【目覚めの演出（フロムゲーの始まり）】あらすじを閉じたら、暗転のままプレイヤーを倒れた姿勢にし、演出のカメラが
    ///   低い所から映す中でゆっくり明転 → 少し待って起き上がる → 立ちきったらカメラを戻して操作を返す。
    ///   2 回目以降（あらすじを見た地方へ祠から渡ってきた時）は、最初の灯火台の前で片膝から立ち上がる（到着）。
    ///   どちらも演出の間は地名を出さない＝起き上がった所で「灯守の中庭」と出る。
    /// 【地名】プレイヤーが章の場所（StageDefinition.Areas）に初めて入ったら地名を出す。語り・演出の間は数えない。
    /// 【結末】GameFlowPresenter が結果画面のボタン（最後の章は数秒で自動）で StoryModel.RequestEnding を出す → 結末の語り → 閉じたら次の章へ
    ///   （最終章ではスタッフロールを流してからタイトルへ戻る）。最終章に StageConfig.EndingMovie があれば、結末の語りの代わりに
    ///   エンディングムービー → スタッフロール（2026-12-12。曲はムービー専用 → スタッフロールの曲）。
    /// ボタンは IPlayerView.MenuPressed（Start / Esc）。押しっぱなしで語りを一瞬で飛ばさないよう、出してから 0.4 秒は受け付けない。
    /// </summary>
    public sealed class StoryPresenter : IStartable, ITickable, IDisposable
    {
        enum Phase { None, Movie, Opening, Intro, Greeting, Ending, EndingMovie, StaffRoll, Leaving }

        readonly StoryModel _model;
        readonly IStoryView _view;
        readonly StageConfig _config;
        readonly IPlayerView _player;
        readonly PlayerModel _playerModel;
        readonly IGameFlowView _screen;
        readonly GameFlowConfig _flow;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        readonly TinkerTinker.Grunt.GruntHordeConfig _horde;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;
        readonly TinkerTinker.Combat.CombatEventHub _combatEvents;
        readonly CompositeDisposable _disposables = new();
        Phase _phase;

        const float InputGuardSeconds = 0.4f;
        const string ContinueHint = "続ける   [Start / Esc]";

        // 演出の段取り。
        float _introTimer;
        float _introFadeSeconds;
        bool _wakeHeld;      // 目覚め：倒れた姿勢で止めている（明転を待つ）
        bool _introCamera;   // 演出のカメラを使っている
        bool _introAwaken;   // 今の演出は目覚め（終わったら語りかけへ）
        int _greetingIndex;
        string[] _activeGreetingLines;
        int _shownLines;     // 語りの出た行数（増えたら行の効果音）
        bool _prologue;      // プロローグ（あらすじ → 目覚め → 灯火の声）の最中＝プロローグの曲
        // Start の時点では AudioDirector がまだ購読していないことがあるので、最初の Tick までの合図は溜めておいて Tick で出す。
        readonly System.Collections.Generic.List<StoryCue> _earlyCues = new();
        bool _ticked;
        float _greetingTimer;
        float _staffRollElapsed;
        /// <summary>語りかけの 1 行を出す秒数＝基本＋文字数ぶん（読み終わる長さ）。ボタンで次の行へ送れる。</summary>
        const float GreetingBaseSeconds = 1.6f;
        const float GreetingSecondsPerChar = 0.09f;
        /// <summary>目覚め：明転し始めてから起き上がり始めるまで（秒）。倒れた姿をしばらく見せる。</summary>
        const float WakeHoldSeconds = 2.2f;
        const float WakeFadeSeconds = 3f;
        const float ArriveFadeSeconds = 1.4f;

        public StoryPresenter(StoryModel model, IStoryView view, StageConfig config, IPlayerView player, PlayerModel playerModel,
                              IGameFlowView screen, GameFlowConfig flow, TinkerTinker.Travel.ProgressModel progress,
                              TinkerTinker.Grunt.GruntHordeConfig horde, TinkerTinker.Grunt.EncounterModel encounter,
                              TinkerTinker.Combat.CombatEventHub combatEvents)
        {
            _horde = horde;
            _encounter = encounter;
            _combatEvents = combatEvents;
            _model = model;
            _view = view;
            _config = config;
            _player = player;
            _playerModel = playerModel;
            _screen = screen;
            _flow = flow;
            _progress = progress;
        }

        StageDefinition Stage => _config != null ? _config.Stage : null;

        public void Start()
        {
            var stage = Stage;
            if (stage == null) return;
            _model.Begin(stage.Areas.Length);
            if (_horde != null && _horde.MusouEnabled) _view.PositionMusouSubtitle();
            _model.EndingRequested.Subscribe(_ => PlayEnding()).AddTo(_disposables);

            // 始まりは暗転から（あらすじの黒い板が消えても、演出が明転させるまで黒いまま）。
            _screen.SetFade(1f);
            // 演出（と語りかけ）が終わるまで、チュートリアルは待つ。
            _model.SetPlayReady(false);

            // あらすじは初めてその地方へ来た時だけ（祠から何度も渡り直すたびに語らない）。
            bool seen = _progress.HasSeenOpening(stage.RegionId);
            // オープニングムービー（第 1 章を初めて始めた時）：あらすじの代わりに流し、終わったら章の札と題だけを出して目覚めへ。
            if (!seen && _config.OpeningMovie != null)
            {
                _progress.MarkOpeningSeen(stage.RegionId);
                StartMovie();
                return;
            }
            if (!seen && (stage.OpeningLines.Length > 0 || !string.IsNullOrEmpty(stage.Title)))
            {
                _progress.MarkOpeningSeen(stage.RegionId);
                _view.PlayNarration(stage.ChapterLabel, stage.Title, stage.OpeningLines, ContinueHint);
                _phase = Phase.Opening;
                _shownLines = 0;
                _prologue = true;
                _model.SetInPrologue(true);
                Publish(StoryCue.NarrationOpen);
                Time.timeScale = 0f;
                return;
            }
            BeginIntro(awaken: false);
        }

        // ---------------------------------------------------------------- オープニングムービー

        float _movieTimer;
        bool _movieTitleCue;

        /// <summary>
        /// ムービーを始める。時間は止めない（倒れた少女・遺跡の光・草が動いて見えるように）代わりに、プレイヤーの操作を止め、
        /// 中庭で倒れた姿勢にしておく（最後のカットで映す。目覚めの演出はそのまま続きから）。プロローグの曲を流す。
        /// </summary>
        void StartMovie()
        {
            _phase = Phase.Movie;
            _movieTimer = 0f;
            _movieTitleCue = false;
            _prologue = true;
            _model.SetInPrologue(true);
            _player.SetGameplayInput(false);
            if (_playerModel.StartScripted(PlayerScriptedAction.WakeUp)) _player.SetWakeUpHold(true);
            _screen.SetFade(0f); // 暗転はムービーが自分で持つ（ゲームの暗転の板が上に残らないように）
            _model.SetMovie(StoryMovie.Opening); // ムービー専用の曲（尺に合わせて作曲）へ
            _config.OpeningMovie.Play(_player.Root);
        }

        void TickMovie(StageDefinition stage)
        {
            var movie = _config.OpeningMovie;
            _movieTimer += Time.unscaledDeltaTime;
            if (_player.MenuPressed && _movieTimer > 1f) movie.Skip(); // Start / Esc で飛ばす（最初の 1 秒は押しっぱなし対策で受けない）
            switch (movie.ConsumeEvent())
            {
                case MovieEvent.RuinsTurnRed: Publish(StoryCue.MovieRed); break;
                case MovieEvent.DragonRoar: Publish(StoryCue.MovieRoar); break;
            }
            if (movie.InTitle && !_movieTitleCue) { _movieTitleCue = true; Publish(StoryCue.MovieTitle); }
            if (movie.IsPlaying) return;

            // ムービーが終わった：暗転のまま章の札と題だけ見せ（物語はムービーで語った）、閉じたら目覚めへ。
            _screen.SetFade(1f);
            _model.SetMovie(StoryMovie.None); // 目覚めからはプロローグの曲
            _player.SetGameplayInput(true);
            _view.PlayNarration(stage.ChapterLabel, stage.Title, Array.Empty<string>(), ContinueHint);
            _phase = Phase.Opening;
            movie.ReleaseScreen(); // 章の札（黒い板）を出してから覆いを外す
            _shownLines = 0;
            Publish(StoryCue.NarrationOpen);
            Time.timeScale = 0f;
        }

        /// <summary>
        /// 始まりの演出を始める。awaken＝目覚め（倒れた姿勢から起き上がる・演出のカメラ）、そうでなければ到着
        /// （最初の灯火台の前へ移して片膝から立ち上がる）。プレイヤーが動作を始められなければ明転だけする。
        /// </summary>
        void BeginIntro(bool awaken)
        {
            _phase = Phase.Intro;
            _introTimer = 0f;
            _introFadeSeconds = awaken ? WakeFadeSeconds : ArriveFadeSeconds;
            _wakeHeld = false;
            _introCamera = false;
            _introAwaken = awaken;
            if (awaken)
            {
                // ムービーの間からもう倒れている（ムービーで WakeUp を始めた）なら、そのまま続ける。
                if (_playerModel.ScriptedAction == PlayerScriptedAction.WakeUp || _playerModel.StartScripted(PlayerScriptedAction.WakeUp))
                {
                    _player.SetWakeUpHold(true);
                    _wakeHeld = true;
                    _view.PlayIntroCamera(_player.Root);
                    _introCamera = true;
                }
                Publish(StoryCue.Awaken);
                return;
            }
            var bonfires = _flow != null ? _flow.Bonfires : Array.Empty<Bonfire>();
            if (bonfires.Length > 0 && bonfires[0] != null)
            {
                Pose rest = bonfires[0].RestPose;
                _player.Teleport(rest.position, rest.rotation);
            }
            if (_playerModel.StartScripted(PlayerScriptedAction.Arrive)) Publish(StoryCue.Arrive);
        }

        void TickIntro()
        {
            _introTimer += Time.unscaledDeltaTime;
            _screen.SetFade(1f - Mathf.Clamp01(_introTimer / _introFadeSeconds));
            if (_wakeHeld && _introTimer >= WakeHoldSeconds)
            {
                _wakeHeld = false;
                _player.SetWakeUpHold(false); // 起き上がる
                Publish(StoryCue.Rise);
            }
            // 起き上がり・立ち上がりが終わり（操作が戻り）、明転も済んだら演出を終える。
            if (_playerModel.ScriptedAction == PlayerScriptedAction.None && _introTimer >= _introFadeSeconds)
            {
                _screen.SetFade(0f);
                if (_introCamera) _view.StopIntroCamera();
                _introCamera = false;
                // 目覚めの後は灯火の声が語りかける。すでに歩ける状態なので戦闘入力・道しるべも即座に解放する
                // （語りかけの字幕が終わる約 15 秒間「歩けるのに攻撃できない」状態になるのを防ぐ）。
                var stage = Stage;
                // エンディング後（第 6 章クリア済み）は熾火の役目が終わり「灯火の声」は聞こえない（静かな朝明けの余韻）。
                if (stage != null && !HubDialogues.IsPostEnding(_progress))
                {
                    string[] lines = null;
                    if (stage.RegionId == "hub")
                    {
                        lines = HubDialogues.Resolve(_progress, UnityEngine.Random.Range(0, 100), out string talkKey);
                        if (!string.IsNullOrEmpty(talkKey)) _progress.SetSwitch(talkKey, true);
                    }
                    else if (_introAwaken && stage.GreetingLines.Length > 0)
                    {
                        lines = stage.GreetingLines;
                    }
                    if (lines != null && lines.Length > 0)
                    {
                        _activeGreetingLines = lines;
                        _model.SetPlayReady(true);
                        _model.SetInGreeting(true);
                        _phase = Phase.Greeting;
                        _greetingIndex = 0;
                        _greetingTimer = 0f;
                        ShowGreetingLine(stage, 0);
                        Publish(StoryCue.GreetingLine);
                        return;
                    }
                }
                _phase = Phase.None;
                FinishPrologue();
            }
        }

        /// <summary>
        /// 語りかけ：1 行ずつ字幕を出し、読み終わる長さ（またはボタン）で次の行へ。全部終わったら遊び始めてよい（チュートリアルが始まる）。
        /// 語りかけの間もプレイヤーは動ける（見回せる）。地名もこの間に出る。
        /// </summary>
        /// <summary>
        /// 語りかけの 1 行を共通の台詞の欄（画面上部・GameFlowView）に出す。2026-12-05 までは StoryView の下寄りの字幕に出していたが、
        /// 声・敵の台詞の場所がばらばらで重なったので 1 か所に集めた。表示の秒数は TickGreeting が次の行へ進める長さ＋少し
        /// （次の行が来れば置き換わり、最後の行は HideWhisper で消す）。
        /// </summary>
        void ShowGreetingLine(StageDefinition stage, int index)
        {
            var lines = _activeGreetingLines ?? stage.GreetingLines;
            string line = lines != null && index < lines.Length ? (lines[index] ?? "") : "";
            string speaker = string.IsNullOrEmpty(stage.GreetingSpeaker) ? "灯火の声" : stage.GreetingSpeaker;
            float seconds = GreetingBaseSeconds + GreetingSecondsPerChar * line.Length + 1f;
            _screen.ReplaceWhisper(speaker, line, seconds); // 順番待ちせず置き換え（ボタンで送れる）
        }

        void TickGreeting(StageDefinition stage)
        {
            var lines = _activeGreetingLines ?? stage.GreetingLines;
            if (lines == null || _greetingIndex >= lines.Length)
            {
                _screen.HideWhisper();
                _model.SetInGreeting(false);
                _phase = Phase.None;
                FinishPrologue();
                return;
            }
            _greetingTimer += Time.unscaledDeltaTime;
            string line = lines[_greetingIndex] ?? "";
            float seconds = GreetingBaseSeconds + GreetingSecondsPerChar * line.Length;
            bool skip = _player.MenuPressed && _greetingTimer > InputGuardSeconds;
            if (_greetingTimer < seconds && !skip) return;
            _greetingIndex++;
            _greetingTimer = 0f;
            if (_greetingIndex < lines.Length)
            {
                ShowGreetingLine(stage, _greetingIndex);
                Publish(StoryCue.GreetingLine);
                return;
            }
            _screen.HideWhisper();
            _model.SetInGreeting(false);
            _phase = Phase.None;
            FinishPrologue();
        }

        /// <summary>遊び始めてよい（チュートリアルが始まる・攻撃できる）。プロローグの最中だったら曲をいつものに戻す。</summary>
        void FinishPrologue()
        {
            _model.SetPlayReady(true);
            if (!_prologue) return;
            _prologue = false;
            _model.SetInPrologue(false);
        }

        void PlayEnding()
        {
            var stage = Stage;
            if (stage == null || _phase == Phase.Ending || _phase == Phase.EndingMovie || _phase == Phase.StaffRoll || _phase == Phase.Leaving) return;
            bool finale = StaffRollLogic.IsFinale(stage.RegionId, stage.NextScenePath);
            // 最後の章でエンディングムービーがあれば、結末の語りの代わりにムービー → スタッフロール（2026-12-12 決定）。
            if (finale && _config.EndingMovie != null)
            {
                StartEndingMovie();
                return;
            }
            string hint = finale ? "スタッフロールへ   [Start / Esc]"
                : !_config.HasNextChapter ? "最初から   [Start / Esc]"
                : stage.NextScenePath.Contains("Hub") ? "祠へ戻る   [Start / Esc]" : "次の章へ   [Start / Esc]";
            string label = stage.ChapterLabel + "　終";
            _view.PlayNarration(label, stage.Title, stage.EndingLines, hint);
            // 語りの黒い板が消える間も、結果画面や戦闘を一瞬映さず暗転でつなぐ。
            if (finale) _screen.SetFade(1f);
            _phase = Phase.Ending;
            _shownLines = 0;
            Publish(StoryCue.NarrationOpen);
        }

        // ---------------------------------------------------------------- エンディングムービー

        /// <summary>
        /// エンディングムービーを始める（結果画面のボタンの後）。オープニングと同じく時間は止めず、操作だけ止める。
        /// 灯守は戦いの終わった場所に立ったまま（カメラはプレイヤーを基準に置く）。
        /// </summary>
        void StartEndingMovie()
        {
            _phase = Phase.EndingMovie;
            _movieTimer = 0f;
            _player.SetGameplayInput(false);
            _screen.SetFade(0f);
            _model.SetMovie(StoryMovie.Ending);
            _config.EndingMovie.Play(_player.Root);
        }

        void TickEndingMovie()
        {
            var movie = _config.EndingMovie;
            _movieTimer += Time.unscaledDeltaTime;
            if (_player.MenuPressed && _movieTimer > 1f) movie.Skip(); // 飛ばせる（最初の 1 秒は結果画面の押しっぱなし対策で受けない）
            movie.ConsumeEvent();
            if (movie.IsPlaying) return;
            // ムービーが終わった（飛ばした）：暗転のままスタッフロールへ。曲もスタッフロールの曲へ替わる。
            _screen.SetFade(1f);
            _model.SetMovie(StoryMovie.None);
            _phase = Phase.StaffRoll;
            _staffRollElapsed = 0f;
            _view.ShowStaffRoll();
            _model.SetInStaffRoll(true);
            movie.ReleaseScreen(); // スタッフロールを出してから覆いを外す（間にゲーム画面を映さない）
        }

        public void Tick()
        {
            var stage = Stage;
            if (stage == null) return;
            if (!_ticked)
            {
                _ticked = true;
                foreach (var c in _earlyCues) _model.Publish(c);
                _earlyCues.Clear();
            }

            if (_phase == Phase.Movie)
            {
                TickMovie(stage);
                return;
            }
            if (_phase == Phase.Intro)
            {
                TickIntro();
                return;
            }
            if (_phase == Phase.EndingMovie)
            {
                TickEndingMovie();
                return;
            }
            if (_phase == Phase.Leaving) return;
            if (_phase == Phase.StaffRoll)
            {
                _staffRollElapsed += Time.unscaledDeltaTime;
                if (_view.RenderStaffRoll(_staffRollElapsed) || (StaffRollLogic.CanSkip(_staffRollElapsed) && _player.MenuPressed))
                {
                    _phase = Phase.Leaving;
                    // スタッフロールは消さずに、その上から暗転する（先に消すと、暗転しきる前にゲーム画面が映った）。シーンごと片付く。
                    _model.SetInStaffRoll(false); // 曲は無音へ（BgmSelector の finale）
                    SceneLoader.Load(TinkerTinker.Menu.MenuTexts.TitleScenePath, plain: true);
                }
                return;
            }
            if (_phase == Phase.Greeting) TickGreeting(stage); // 語りかけの間も地名は数える（下へ続ける）

            if (_phase != Phase.None && _phase != Phase.Greeting)
            {
                if (_player.MenuPressed && _view.NarrationElapsed > InputGuardSeconds) _view.AdvanceNarration();
                // 行が出たら効果音（飛ばして一度に全部出た時も 1 回だけ）。
                int shown = _view.NarrationShownLines;
                if (shown > _shownLines) { _shownLines = shown; Publish(StoryCue.NarrationLine); }
                if (!_view.NarrationDone) return;
                if (_phase == Phase.Opening)
                {
                    // 別の何か（ヒットストップ等）が時間を変えていなければ戻す。
                    if (Time.timeScale == 0f) Time.timeScale = 1f;
                    BeginIntro(awaken: true);
                }
                else if (StaffRollLogic.IsFinale(stage.RegionId, stage.NextScenePath))
                {
                    _phase = Phase.StaffRoll;
                    _staffRollElapsed = 0f;
                    _view.ShowStaffRoll();
                    _model.SetInStaffRoll(true);
                }
                else
                {
                    _phase = Phase.Leaving;
                    SceneLoader.Load(_config.HasNextChapter ? stage.NextScenePath : stage.FirstScenePath);
                }
                return;
            }

            int area = _model.CheckArea(_player.CharacterPosition, stage.Areas);
            // 無双の第 1 章では地名を出さない（2026-12-05）：地名の表はソウルライク版の地図のまま（灯守の中庭・嘆きの谷道…）で、
            // 無双はエリア制（「エリア 1」などの知らせ）。上の台詞の欄と重なってもいた。
            bool musou = _horde != null && _horde.MusouEnabled;
            if (area >= 0 && !musou)
            {
                _view.ShowAreaName(stage.Areas[area].Name, stage.Areas[area].Subtitle);
                Publish(StoryCue.AreaName);
                ShowAreaObjective(stage.Areas[area]);
            }
        }

        /// <summary>
        /// 初めて入った場所で目的地を一瞬見せる（2026-10-28、TASKS.md B）：その場所の中にまだ制圧していない拠点があれば、
        /// 楔と空への光の柱を 2.2 秒（実時間）映す＝「あそこを攻める」が地名と一緒に分かる。拠点が無い場所では何もしない。
        /// </summary>
        void ShowAreaObjective(StoryArea area)
        {
            if (_horde == null || _combatEvents == null) return;
            var bases = _horde.Bases;
            var status = _encounter != null ? _encounter.Bases : null;
            for (int i = 0; i < bases.Count; i++)
            {
                var camp = bases[i];
                if (camp == null) continue;
                if (status != null && i < status.Count && status[i].State == TinkerTinker.Grunt.BaseCampState.Captured) continue;
                Vector3 d = camp.Center - area.Center;
                d.y = 0f;
                if (d.magnitude > area.Radius) continue;
                // 拠点に近づいた時の強制カメラズームは戦闘・移動のテンポを邪魔するため廃止。
                return;
            }
        }

        void Publish(StoryCue cue)
        {
            if (_ticked) _model.Publish(cue);
            else _earlyCues.Add(cue);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            if (Time.timeScale == 0f) Time.timeScale = 1f; // 語りの途中でシーンを抜けても時間を止めたままにしない
        }
    }
}

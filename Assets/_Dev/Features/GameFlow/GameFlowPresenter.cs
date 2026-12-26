using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatHud;
using TinkerTinker.Grunt;
using TinkerTinker.LockOn;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 1 周の流れの Presenter（VContainer のエントリポイント、PlayerControllerScope に相乗り）。
    /// 「始めから終わりまで遊べる」ための灯火台・灯火の雫・倒れた時の復活・クリア画面をまとめて回す。
    ///
    /// 【灯火台】近づくと灯り、そこが復活地点になる。灯った灯火台の前で「休む」と HP・気力・灯火の雫が満タン。
    ///   休むモーションは PlayerModel の「決まった動作」（その間は動けない）で、始めるのはここ・再生は PlayerPresenter。
    /// 【回復薬】押した瞬間に回復が始まり、動きは縛らない（2026-11-28）。被弾しても回復は続く。見た目は約 0.3 秒の上半身ジェスチャだけ。
    /// 【倒れた時】RespawnDelay 秒待って暗転 → 最後の灯火台へ移して HP 等を満タン → PlayerRespawned を流す
    ///   （ボスはこれを受けて戦闘前へ戻る）→ 明転。PlayerDamageSettings.RespawnSeconds の自動復活は 0 にして使わない。
    /// 【クリア】ボスの撃破（BossCue.Defeated）から ResultDelay 秒後に結果（撃破数・最大ヒット数・倒れた回数・時間）。
    ///   メニューボタンでシーンを読み直して最初から。
    /// </summary>
    public sealed partial class GameFlowPresenter : IStartable, ITickable, IDisposable
    {
        readonly GameFlowModel _model;
        readonly EstusModel _estus;
        readonly GameFlowConfig _config;
        readonly IGameFlowView _view;
        readonly IPlayerView _playerView;
        readonly PlayerModel _player;
        readonly PlayerHealthModel _health;
        readonly PlayerResourceModel _resources;
        readonly LockOnModel _lockOn;
        readonly CombatEventHub _combatEvents;
        readonly EncounterModel _encounter;
        readonly ComboCounterModel _combo;
        readonly CompositeDisposable _disposables = new();

        // 倒れてからの段取り（0=なし 1=倒れて待つ 2=暗転中 3=明転中）
        // 4=復活先を選んでいる（2026-11-15 試遊2。時間を止めて灯っている灯火台の一覧から選ぶ）
        int _respawnPhase;
        float _respawnTimer;
        int[] _respawnChoices = Array.Empty<int>(); // 選択肢の行 → 灯火台の番号

        float _resultTimer = -1f;
        float _healRemaining; // 灯火の雫でこれから回復する分（じわじわ入れる） // 0 以上ならクリア表示までの残り
        bool _resultShown;
        bool _endingRequested;
        // 最後の章：結果を FinaleResultSeconds 秒見せ、FinaleFadeSeconds 秒で暗転して、自動でエンディングへ（2026-12-12 ユーザー決定）。
        // 4 秒＝撃破数・時間・ランクの 6 行をひと目で読める長さ。待てない人は Start / Esc ですぐ暗転へ進める。
        const float FinaleResultSeconds = 4f;
        const float FinaleFadeSeconds = 0.8f;
        float _finaleTimer;
        bool _whisperedFirstBase;    // この章で初めて楔を浄化したささやきを流したか
        bool _whisperedFirstBonfire; // この章で初めて灯火台を灯したささやきを流したか

        // 章の物語（結果画面の見出し・結末への橋渡し）。物語のデータが無いシーンでは null でも動く。
        readonly StageConfig _stage;
        readonly StoryModel _story;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        readonly TinkerTinker.Tide.TideModel _tide;
        readonly TinkerTinker.Tide.TideConfig _tideConfig;

        // 渡りの門で渡る途中（行き先のシーン。null なら渡っていない）と、暗転の経過秒。
        string _travelPath;
        float _travelTimer;

        GameFlowSettings Settings => _config.Settings;

        readonly TinkerTinker.Menu.PauseModel _pause;
        readonly TinkerTinker.Tutorial.TutorialModel _tutorial;
        readonly TinkerTinker.Fortress.FortressInteractions _fortress; // 第 5 章の雷を呼ぶ避雷針・電線・昇降機（第 5 章以外は Interactor が null）
        readonly TinkerTinker.Perks.PerkModel _perks; // 章ごとの強化（回復薬の本数・勝鬨・しぶとさの回復）
        readonly TinkerTinker.LifeFlame.LifeFlameModel _flameModel; // 無双の走り評価（最低命火・乱れ鎮圧回数）
        string _activeBossName = ""; // 現在交戦中の使徒・聖骸の名前（第 2 形態の個別文言に使用）

        public GameFlowPresenter(GameFlowModel model, EstusModel estus, GameFlowConfig config, IGameFlowView view,
                                 IPlayerView playerView, PlayerModel player, PlayerHealthModel health, PlayerResourceModel resources,
                                 LockOnModel lockOn, CombatEventHub combatEvents, EncounterModel encounter, ComboCounterModel combo,
                                 StageConfig stage, StoryModel story, TinkerTinker.Travel.ProgressModel progress,
                                 TinkerTinker.Tide.TideModel tide, TinkerTinker.Tide.TideConfig tideConfig,
                                 TinkerTinker.Menu.PauseModel pause, TinkerTinker.Tutorial.TutorialModel tutorial,
                                 TinkerTinker.Perks.PerkModel perks, TinkerTinker.Fortress.FortressInteractions fortress,
                                 TinkerTinker.Grunt.GruntHordeConfig crowd = null,
                                 TinkerTinker.LifeFlame.LifeFlameModel flameModel = null)
        {
            // 命火（無双の第 1 章）：HP が時間で燃える命になり、回復は撃破・熾火フィーバー・種火で行う＝回復薬は無い（Docs/Notes/LifeFlame.md 5 節）。
            _lifeFlame = crowd != null && crowd.MusouEnabled;
            _flameModel = flameModel;
            _fortress = fortress;
            _perks = perks;
            _tutorial = tutorial;
            _pause = pause;
            _tide = tide;
            _tideConfig = tideConfig;
            _stage = stage;
            _story = story;
            _progress = progress;
            _model = model;
            _estus = estus;
            _config = config;
            _view = view;
            _playerView = playerView;
            _player = player;
            _health = health;
            _resources = resources;
            _lockOn = lockOn;
            _combatEvents = combatEvents;
            _encounter = encounter;
            _combo = combo;
        }

        bool _awakeningHintShown;
        /// <summary>命火の遊び方か（回復薬の本数 0・飲む入力と「飲もう」の案内を止める）。</summary>
        readonly bool _lifeFlame;

        // クリア済み章の再出撃ブリーフィング
        TinkerTinker.Travel.TravelGate _replayGate;
        TinkerTinker.Travel.ChapterBriefingInfo _replayInfo;
        int _replayPerkIdx;
        bool _replayOpen;

        public void Start()
        {
            _combatEvents.GameCues.Where(cue => cue == GameCue.MusouAwakening).Subscribe(_ =>
            {
                if (_awakeningHintShown) return;
                _awakeningHintShown = true;
                _view.ShowNotice("灯の刃　□ 長押し 刃を連射／△ 残りの刃を一斉に放つ", TinkerTinker.UiKit.UiStyle.Amber);
            }).AddTo(_disposables);
            _encounter.MusouNotices
                .Subscribe(text => _view.ShowNotice(text, TinkerTinker.UiKit.UiStyle.Amber))
                .AddTo(_disposables);
            // 灯守の祠（複数の章の門がある拠点）：祠の役割と次の章への進み方を分かりやすく案内する。
            if (_config.Gates != null && _config.Gates.Length >= 3)
            {
                _view.ShowNotice("灯守の祠 ─ 各地へ渡る灯守の拠点\n目標マーカーの門から次の章へ、金色の門から前の章へ再び渡れる", new Color(0.75f, 0.92f, 1f));
            }
            if (_lifeFlame)
            {
                // 第 2〜6 章の無双モードでは探索時代の古い灰文（拠点制圧や旧謎解きの説明）を非表示にし、初見の混乱を防ぐ。
                if (RegionId != "ch1")
                {
                    foreach (var msg in _config.Messages)
                        if (msg != null) msg.gameObject.SetActive(false);
                }
                // 第 3 章（赤い霧の壁）・第 4 章（月の回廊の封印の扉）：無双モードでは使徒撃破（BossUnlocked）で自動開放する。
                _encounter.BossUnlocked
                    .Where(unlocked => unlocked)
                    .Subscribe(_ =>
                    {
                        foreach (var seal in _config.Seals)
                        {
                            if (seal == null || !seal.ForceOpen()) continue;
                            _combatEvents.PublishGameCue(GameCue.Sluice);
                            _view.ShowNotice(seal.OpenNotice, new Color(0.75f, 0.92f, 1f));
                        }
                        foreach (var gate in _config.TempleGates)
                        {
                            if (gate == null || !gate.ForceOpen()) continue;
                            _combatEvents.PublishGameCue(GameCue.Sluice);
                            _view.ShowNotice(gate.OpenNotice, new Color(0.75f, 0.92f, 1f));
                        }
                    })
                    .AddTo(_disposables);

                // 第 4 章の無双モード：エリア 1（南の密林・遺跡群）制圧で大歯車が自動で動き、濠の跳ね橋を下ろす。
                _encounter.MusouAreaVersion
                    .Subscribe(_ =>
                    {
                        if (_encounter.MusouArea.Cleared < 1) return;
                        foreach (var m in _config.Mechanisms)
                        {
                            if (m == null || m.Id != "gear" || !m.Activate(instant: false)) continue;
                            _combatEvents.PublishGameCue(GameCue.Sluice);
                            _view.ShowNotice("大歯車が回りだした ─ 濠の跳ね橋が下りる", new Color(0.75f, 0.92f, 1f));
                        }
                    })
                    .AddTo(_disposables);
            }
            var bonfires = _config.Bonfires;
            _model.Begin(bonfires.Length);
            // 回復薬の本数＝基本＋この章の宝箱で集めた雫の欠片（章ごとに戻る小さな強化）
            // ＋強化「予備の回復薬」（章の始まりで持っている分。選んだ瞬間の増加は PerkPresenter が EstusModel.Grow で足す）。
            _estus.Reset(_lifeFlame ? 0 : Settings.EstusMax + _perks.ChestEstusBonus
                         + TinkerTinker.Perks.PerkEffects.ExtraEstus(_perks.LevelOf(TinkerTinker.Perks.PerkIds.SpareEstus)));
            // 無双（命火）の章では灯火台と宝箱を使わないため、配置済みの物を非表示にして干渉させない。
            if (_lifeFlame)
            {
                foreach (var bf in bonfires) if (bf != null) bf.gameObject.SetActive(false);
                foreach (var ch in _config.Chests) if (ch != null) ch.gameObject.SetActive(false);
            }
            else if (bonfires.Length > 0)
            {
                _model.Light(0);
                if (bonfires[0] != null) bonfires[0].SetLit(true);
            }

            _estus.Charges
                .Subscribe(c => _view.SetEstus(c, _estus.Max))
                .AddTo(_disposables);

            // 2026-11-17：欠片・強化石・残り火は撤去（倒した敵の経験値は PerkPresenter が受ける）。
            RefreshGates();
            RestoreDoors();
            RestoreChests();
            RestorePuzzles();
            RestoreLanterns();
            RestoreMechanisms();
            // タイトルの「つづきから」の行き先＝今のシーン（地方か祠）。
            string activeScenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            _progress.SetLastScene(activeScenePath);

            // 倒れた瞬間に数え、復活の段取りを始める。
            _health.IsDead
                .Where(dead => dead)
                .Subscribe(_ =>
                {
                    _model.OnDeath();
                    _healRemaining = 0f; // 倒れたら回復の残りは捨てる
                    _respawnPhase = 1;
                    _respawnTimer = 0f;
                    // 倒れても何も失わない（落とした欠片・残り火は撤去。強化・経験値はそのまま）。
                    _progress.Flush();
                    // 命火の章は「HP が尽きた」でなく「命火が尽きた」（12-06 ユーザー：その方が合う）。ほかの章は HP なので「力尽きた」。
                    _view.ShowNotice(_lifeFlame ? "命火が尽きた" : "力尽きた", new Color(0.85f, 0.2f, 0.15f));
                })
                .AddTo(_disposables);

            // クリア済み章の再出撃ブリーフィングの操作（0=出撃, 1=戻る, 2=前の祝福, 3=次の祝福）。
            _view.ReplayBriefingAction
                .Subscribe(action =>
                {
                    if (!_replayOpen) return;
                    if (action == 1)
                    {
                        CloseReplayBriefing();
                        return;
                    }
                    if (action == 2 || action == 3)
                    {
                        var ids = _replayInfo.StartingPerkIds;
                        if (ids != null && ids.Length > 0)
                        {
                            _replayPerkIdx = (_replayPerkIdx + (action == 3 ? 1 : -1) + ids.Length) % ids.Length;
                            FormatBriefingPerk(ids[_replayPerkIdx], out string pName, out string pDesc);
                            _view.UpdateReplayBriefingPerk(pName, pDesc);
                        }
                        return;
                    }
                    if (action == 0 && _replayGate != null)
                    {
                        var ids = _replayInfo.StartingPerkIds;
                        int chosenId = ids != null && ids.Length > 0 ? ids[_replayPerkIdx] : 0;
                        _progress.SetPendingStartingPerk(_replayGate.RegionId, chosenId);
                        string targetScene = _replayGate.ScenePath;
                        CloseReplayBriefing();
                        _travelPath = targetScene;
                        _travelTimer = 0f;
                        _view.SetPrompt(null);
                        _combatEvents.PublishGameCue(GameCue.Rest);
                    }
                })
                .AddTo(_disposables);

            // コンティニュー画面の選択（0: 直前からやり直す / 1: 章の最初からやり直す / 2: タイトルへ戻る）。
            _view.RespawnChosen
                .Subscribe(row =>
                {
                    if (_respawnPhase != 4) return;
                    _view.HideRespawnChoice();
                    Time.timeScale = 1f;
                    if (row == 0)
                    {
                        _view.SetFadeTip(RespawnTips[_respawnTipIndex++ % RespawnTips.Length]);
                        _respawnPhase = 2;
                        _respawnTimer = 0f;
                    }
                    else if (row == 1)
                    {
                        _respawnPhase = 0;
                        string currentPath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
                        SceneLoader.Load(string.IsNullOrEmpty(currentPath) ? "Assets/_Dev/Scenes/Dev.unity" : currentPath, true);
                    }
                    else if (row == 2)
                    {
                        _respawnPhase = 0;
                        SceneLoader.Load("Assets/_Dev/Scenes/Title.unity");
                    }
                })
                .AddTo(_disposables);

            // ボス部屋に入った：ロックオンを外して、部屋の中心へ自動で歩かせる（霧の門をくぐる演出）。
            _combatEvents.PlayerAutoWalks
                .Subscribe(r =>
                {
                    // ただし降りてくるボスへカメラを向けている見せ場の間は外さない（固定が解けたらそのままロックオン）。
                    if (!_lockOn.IsHeld) _lockOn.Release();
                    _player.StartAutoWalk(r.Direction, r.Seconds);
                })
                .AddTo(_disposables);

            // ボスを倒したら、少し余韻を置いてからクリア画面。
            // 雑魚の大型精鋭（遺兵の鉄衛）が現れた：画面中央に知らせ。
            _combatEvents.EnemyCues
                .Where(c => c.Kind == EnemyCueKind.CaptainAppeared)
                .Subscribe(_ => _view.ShowNotice("遺兵の鉄衛が現れた", new Color(1f, 0.78f, 0.35f)))
                .AddTo(_disposables);
            // 拠点の外の部隊：待ち伏せ・見回りに見つかった／倒しきった。
            _combatEvents.EnemyCues
                .Subscribe(c =>
                {
                    // 2026-12-05：「待ち伏せだ」「見回りの部隊に見つかった」はやめた（敵が出れば見て分かる。知らせが多すぎて大事な知らせが埋もれる）。
                    // 拠点外の部隊撃破（「部隊を退けた」）もテンポを邪魔しないよう通知を出さない。
                    if (c.Kind == EnemyCueKind.PartBroken) _view.ShowNotice("部位を破壊した\nその部位の技は封じられた", new Color(1f, 0.6f, 0.35f));
                })
                .AddTo(_disposables);

            // ボスの見せ場の上下の黒い帯（2026-10-28）：秒数はロックオンのカメラの固定（LockOnPresenter）とそろえる。
            // 同時に現在のボス・使徒名を追跡し、登場（Arrive）時にボスの能力「蒼白の律／律の鎖」として
            // 全ゲージ（覚醒・特殊・連撃）をリセットして真っ向勝負にする。
            _combatEvents.BossSpotlights
                .Subscribe(s =>
                {
                    if (s.Kind == BossSpotlightKind.Arrive)
                    {
                        if (!string.IsNullOrEmpty(s.Name)) _activeBossName = s.Name;
                        _resources.Reset(_playerView.ResourceSettings);
                        _combo.BreakCombo();
                        if (_lifeFlame && _flameModel != null)
                        {
                            _flameModel.Reset();
                            _health.SetFromFlame(_playerView.DamageSettings.MaxHp, _playerView.DamageSettings);
                            _flameModel.PublishFeedback(
                                s.Final ? "聖骸の威圧「蒼白の律」 — ゲージ・連撃が霧散" : "使徒の威圧「律の鎖」 — ゲージ・連撃が霧散",
                                new Color(0.75f, 0.88f, 1f, 1f), large: true);
                        }
                        else
                        {
                            _view.ShowNotice(
                                s.Final ? "聖骸の威圧「蒼白の律」\n覚醒・特殊ゲージと連撃が霧散した" : "使徒の威圧「律の鎖」\n覚醒・特殊ゲージと連撃が霧散した",
                                new Color(0.72f, 0.88f, 1f));
                        }
                    }
                    else if (s.Kind == BossSpotlightKind.Title)
                    {
                        if (!string.IsNullOrEmpty(s.Name)) _activeBossName = s.Name;
                    }
                    else if (s.Kind == BossSpotlightKind.Defeated || s.Kind == BossSpotlightKind.Cancel)
                    {
                        _activeBossName = "";
                    }
                    _view.ShowLetterbox(BossSpotlightTiming.Seconds(s.Kind));
                })
                .AddTo(_disposables);

            // 第 2 形態：各使徒・各聖骸ごとに個別の形態変化メッセージを出す。
            _combatEvents.BossCues
                .Where(c => c.Kind == BossCueKind.PhaseShift)
                .Subscribe(c => _view.ShowNotice(PhaseShiftNotice(_activeBossName, c.Final),
                    c.Final ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.75f, 0.4f)))
                .AddTo(_disposables);

            // ボスの名乗り：名前を大きく出す（最後のボスも武将も）。現れた知らせは名乗りが兼ねる。
            _combatEvents.BossSpotlights
                .Where(s => s.Kind == BossSpotlightKind.Title)
                .Subscribe(s => _view.ShowBossTitle(s.Name, s.Epithet, s.Line, s.Final))
                .AddTo(_disposables);

            // 使徒（中ボス）：出現時に灯火の声がそっと語り、討ち取ったら正気に戻った最期のひとことを遺す。
            // 討ち取ったご褒美として HP を回復し気力を満タンに（拠点の制圧と同じ）。
            _encounter.GeneralEvents
                .Subscribe(e =>
                {
                    if (e.Kind == GeneralEventKind.Appeared)
                    {
                        // 使徒の名乗り演出（約 4 秒）が終わる頃に、灯火の声がそっと語りかける。
                        _view.ShowWhisper(StoryWhispers.Speaker, StoryWhispers.ApostleAppeared(e.Name), 5.6f, delay: 4.2f);
                        return;
                    }
                    if (e.Kind != GeneralEventKind.Defeated) return;
                    var dmg = _playerView.DamageSettings;
                    _health.Heal(dmg.MaxHp * 0.4f, dmg);
                    _resources.Fill(spirit: true, musou: false, _playerView.ResourceSettings);
                    // 無双（エリア制）では大型バナー（使徒討伐）が既に出るため、重複する「拠点の守りが崩れた」通知は出さない。
                    if (!_lifeFlame) _view.ShowNotice($"「{e.Name}」を葬った\n拠点の守りが崩れた", new Color(1f, 0.85f, 0.4f));
                    _view.ShowWhisper(e.Name, StoryWhispers.ApostleLastWords(e.Name), 5.6f);
                })
                .AddTo(_disposables);

            // 拠点：兵長の出現と制圧を画面中央に知らせる。制圧のご褒美＝HP を少し回復し、気力を満タンに（無双の拠点制圧の定番）。
            // 水門の防衛：次の波・倒しきった（封印が解けて水門が開く）。
            _encounter.SquadEvents
                .Subscribe(e =>
                {
                    if (_defending == null || e.Squad != _defending.DefenseSquad) return;
                    if (e.Kind == SquadEventKind.Wave)
                    {
                        _view.ShowNotice(e.Wave >= e.WaveCount ? "最後の波が来る" : $"第 {e.Wave} 波が来る", new Color(1f, 0.55f, 0.3f));
                        return;
                    }
                    FinishDefense();
                })
                .AddTo(_disposables);

            _encounter.BaseEvents
                .Subscribe(e =>
                {
                    if (_lifeFlame) return; // 無双（エリア制）の章では旧拠点イベントの通知を出さない
                    if (e.Kind == BaseCampEventKind.CommanderAppeared)
                    {
                        _view.ShowNotice($"{e.Name}に拠点兵長が現れた", new Color(1f, 0.45f, 0.3f));
                        return;
                    }
                    // 拠点ごとの決まりの知らせ（潮の拠点・狼煙の拠点）。
                    switch (e.Kind)
                    {
                        case BaseCampEventKind.TideReceded:
                            _view.ShowNotice("潮が引いた\n澱の柱が姿を現した", new Color(0.55f, 0.9f, 1f));
                            return;
                        case BaseCampEventKind.TideReturned:
                            _view.ShowNotice("潮が満ちた\n澱の柱が水に沈んだ", new Color(1f, 0.6f, 0.35f));
                            return;
                        case BaseCampEventKind.FogLifted:
                            _view.ShowNotice($"灯の光が澱の柱に届いた\n{e.Name}の守りが崩れる", new Color(1f, 0.82f, 0.5f));
                            return;
                        case BaseCampEventKind.FogGuarded:
                            // 1 行に収める（拠点の名前を入れると画面からはみ出した）。
                            _view.ShowNotice("霧が澱の柱を守る\n灯籠を灯さねば数えぬ", new Color(1f, 0.82f, 0.5f));
                            return;
                        case BaseCampEventKind.SealBroken:
                            _view.ShowNotice($"封印が解けた\n{e.Name}の守りが崩れる", new Color(0.55f, 0.95f, 1f));
                            return;
                        case BaseCampEventKind.SealGuarded:
                            _view.ShowNotice("封印が澱の柱を守る\n高みの封石を解かねば数えぬ", new Color(1f, 0.82f, 0.5f));
                            return;
                        case BaseCampEventKind.StormSurge:
                            _view.ShowNotice("嵐が近づいた\n守備隊が雷をまとった", new Color(0.8f, 0.7f, 1f));
                            return;
                        case BaseCampEventKind.FogReturned:
                            _view.ShowNotice($"霧が{e.Name}の澱の柱を覆った", new Color(0.7f, 0.75f, 0.72f));
                            return;
                        case BaseCampEventKind.BeaconLit:
                            _view.ShowNotice("狼煙台に火が入った\n壊さねば増援が来る", new Color(1f, 0.55f, 0.3f));
                            _combatEvents.PublishEnemyCue(EnemyCueKind.CommanderAppeared, e.Position); // 遭遇の合図の音
                            return;
                        case BaseCampEventKind.BeaconDestroyed:
                            _view.ShowNotice("狼煙台を壊した\n増援は来ない", new Color(0.6f, 0.95f, 1f));
                            _combatEvents.PublishEnemyCue(EnemyCueKind.GuardBroken, e.Position); // 崩れる音と火花
                            return;
                        case BaseCampEventKind.BeaconRaised:
                            _view.ShowNotice($"狼煙が上がった\n{e.Name}に増援が来る", new Color(1f, 0.4f, 0.3f));
                            _combatEvents.PublishEnemyCue(EnemyCueKind.CaptainAppeared, e.Position);
                            return;
                    }
                    if (e.Kind != BaseCampEventKind.Captured) return;
                    var dmg = _playerView.DamageSettings;
                    float ratio = Settings.BaseCaptureHealRatio > 0f ? Settings.BaseCaptureHealRatio : 0.25f;
                    _health.Heal(dmg.MaxHp * ratio, dmg);
                    // 強化「勝鬨」：制圧で HP 全回復（段階 2 は回復薬も 1 本戻る）。
                    int triumph = _perks.LevelOf(TinkerTinker.Perks.PerkIds.Triumph);
                    if (TinkerTinker.Perks.PerkEffects.TriumphHealsFull(triumph)) _health.Heal(dmg.MaxHp, dmg);
                    _estus.Restore(TinkerTinker.Perks.PerkEffects.TriumphEstus(triumph));
                    _resources.Fill(spirit: true, musou: false, _playerView.ResourceSettings);
                    bool all = _encounter.BasesCaptured.CurrentValue >= _encounter.BasesTotal.CurrentValue;
                    var stageDef = _stage != null ? _stage.Stage : null;
                    string allText = stageDef != null && !string.IsNullOrEmpty(stageDef.AllBasesCapturedText)
                        ? stageDef.AllBasesCapturedText : "ボスの門が開いた";
                    // 2026-11-15 試遊2：制圧のあと、次に向かう拠点（いちばん近い未制圧）を知らせる。矢印もその拠点を金色に強調する。
                    int nextBase = all ? -1 : _encounter.NextBaseIndex(e.Position);
                    string nextText = nextBase >= 0 ? $"\n次の拠点：{_encounter.Bases[nextBase].Name}" : "";
                    _view.ShowNotice(all ? $"{e.Name}を制圧した\n全拠点制圧、{allText}" : $"{e.Name}を制圧した{nextText}",
                        new Color(0.5f, 0.95f, 1f));
                    string regionId = stageDef != null ? stageDef.RegionId : "";
                    if (all)
                    {
                        _view.ShowWhisper(StoryWhispers.Speaker, StoryWhispers.AllBasesCaptured(regionId), 5.8f);
                    }
                    else if (!_whisperedFirstBase)
                    {
                        _whisperedFirstBase = true;
                        _view.ShowWhisper(StoryWhispers.Speaker, StoryWhispers.FirstBaseCaptured(regionId), 5.4f);
                    }
                })
                .AddTo(_disposables);

            _combatEvents.BossCues
                .Where(c => c.Kind == BossCueKind.Defeated && c.Final) // 中ボス（武将）の撃破ではクリアにしない
                .Subscribe(_ =>
                {
                    if (_resultTimer < 0f && !_resultShown) _resultTimer = Settings.ResultDelay;
                    // この地方の赤い光を祓った（保存。祠の門が金色になり、条件付きの門が開く）。
                    var stage = _stage != null ? _stage.Stage : null;
                    // 葬った：聖骸が最期のひとことを遺し、土地を覆っていた赤い空と霧が白んでいく（2026-12-12：世界観を遊びで見せる）。
                    if (stage != null)
                    {
                        string saint = StoryWhispers.SaintName(stage.RegionId);
                        if (!string.IsNullOrEmpty(saint))
                            _view.ShowWhisper(saint, StoryWhispers.SaintLastWords(stage.RegionId), Mathf.Max(2.5f, Settings.ResultDelay - 0.2f));
                    }
                    if (_stage != null && _stage.Sky != null) _stage.Sky.BeginDawn(Mathf.Max(1f, Settings.ResultDelay));
                    if (stage != null)
                    {
                        _progress.MarkCleared(stage.RegionId);
                        // 祓った地方には戻れないので、結末の途中でやめても「つづきから」は次の場所（祠）から。
                        if (!string.IsNullOrEmpty(stage.NextScenePath)) _progress.SetLastScene(stage.NextScenePath);
                    }
                    RefreshGates();
                })
                .AddTo(_disposables);
        }

        public void Tick()
        {
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime; // 暗転・クリア待ちは実時間（撃破スロー中も進む）
            _model.Tick(dt);
            // 経験値などはまとめて保存（倒すたびに書くと群れで重い）。
            if ((_flushTimer -= udt) <= 0f) { _flushTimer = 3f; _progress.Flush(); }

            TickRespawn(udt);
            TickResult(udt);
            if (_resultShown && IsFinaleStage)
            {
                TickFinaleResult(udt);
                return;
            }
            if (_resultShown)
            {
                // クリア画面：メニューボタンで章の結末へ（物語のデータが無いシーンは最初から）。1 回だけ受け付ける。
                if (_playerView.MenuPressed && !_endingRequested)
                {
                    _endingRequested = true;
                    if (_stage != null && _stage.Stage != null) _story.RequestEnding();
                    else SceneLoader.Load(null);
                }
                return;
            }
            if (_respawnPhase != 0 || _health.IsDead.CurrentValue) { _view.SetPrompt(null); CloseMessage(); return; }

            // 回復は押した瞬間に始まり（下の UseItemPressed）、ここで毎フレーム HP へ少しずつ入れる。
            TickHealOverTime(dt);
            TickLowHpTip();

            // 渡りの門の近くなら門の案内を優先（灯火台の「休む」と同じボタンなので、近い方の行動になる）。
            // 門 → 扉 → 宝箱 → 灯火台の順に近い物の案内を優先する（どれも ↑ / G）。
            // 地面の言伝は一番後ろ（灯火台の前）。読んでいる間は他の案内より優先する（閉じるボタンが同じ ↑ / G のため）。
            // 致命の一撃（ダウンしたボス・武将の近く）は戦いの最中なので、ほかの案内より優先する。
            // 拘束攻撃で捕まっている間は、振りほどく案内だけ（ほかの案内より優先）。
            if (_player.IsGrabbed)
            {
                _view.SetPrompt("振りほどく   [□ / ○ 連打]");
            }
            else if (_player.DeathblowAvailable && _player.DeathblowIsGroundStab && _readingMessage == null)
            {
                // 倒れた雑魚へのとどめ（灯葬の説明は出さない）。
                _view.SetPrompt(_player.ScriptedAction == PlayerScriptedAction.None ? "とどめ   [□ / 左クリック]" : null);
            }
            else if (_player.DeathblowAvailable && _readingMessage == null)
            {
                // 初めて灯葬を出せる状態になった時だけ、何ができるかを知らせる（2026-10-21「灯葬の説明って作中にあったっけ？」→ 無かった）。
                if (!_progress.IsSwitchOn(DeathblowTipKey))
                {
                    _progress.SetSwitch(DeathblowTipKey, true);
                    _view.ShowNotice("体勢が崩れた\n倒れている間に近づき、□ でラストライツ（大ダメージ）", new Color(1f, 0.55f, 0.4f));
                }
                _view.SetPrompt(_player.ScriptedAction == PlayerScriptedAction.None || _player.ScriptedAction == PlayerScriptedAction.Drink
                    ? "ラストライツ   [□ / 左クリック]" : null);
            }
            else if (_readingMessage != null || (!TickGates(udt) && !TickDoors() && !TickChests() && !TickSluices() && !TickMirrors() && !TickCranes() && !TickLanterns() && !TickMechanisms() && !TickFortress()))
            {
                if (!TickMessages()) TickBonfires();
            }

            // 回復薬を飲む（2026-11-28「回復の際にモーション出るのストレス」）：押した瞬間に回復が始まる（HealSeconds かけてじわじわ）。
            // 動きは縛らない＝攻撃・回避・ジャンプ・ガード中でも飲める。見た目の上半身ジェスチャ（約 0.3 秒）は、何もしていない時だけ出て、
            // 次の操作で切れる。被弾しても回復は続く（倒れた時だけ残りを捨てる＝上の IsDead）。決まった動作（休む・組み・つかまれ等）の間だけ飲めない。
            if (!_lifeFlame && _playerView.UseItemPressed)
            {
                if (_estus.Charges.CurrentValue > 0 && _player.ScriptedAction == PlayerScriptedAction.None)
                {
                    _estus.TryUse();
                    _healRemaining += _playerView.DamageSettings.MaxHp * Settings.EstusHealRatio; // 残りに足す（続けて飲めば長く続く）
                    _player.TryStartDrinkGesture();
                    _combatEvents.PublishGameCue(GameCue.Drink);
                    _combatEvents.PublishGameCue(GameCue.Heal);
                }
                else if (_estus.Charges.CurrentValue <= 0 && _player.ScriptedAction == PlayerScriptedAction.None)
                {
                    _combatEvents.PublishGameCue(GameCue.EstusEmpty); // 空（コツンと空振りの音）
                }
            }
        }

        /// <summary>
        /// じわじわ回復の進行。1 本分（最大 HP × EstusHealRatio）を HealSeconds 秒で入れる速さで、残りが無くなるまで。
        /// 2 本続けて飲めば残りに足される（速さは 1 本分の速さのまま＝長く回復が続く）。倒れたら残りは捨てる。
        /// </summary>
        void TickHealOverTime(float dt)
        {
            if (_healRemaining <= 0f) return;
            var dmg = _playerView.DamageSettings;
            float rate = dmg.MaxHp * Settings.EstusHealRatio / Mathf.Max(0.05f, Settings.HealSeconds);
            float amount = Mathf.Min(_healRemaining, rate * dt);
            _healRemaining -= amount;
            _health.Heal(amount, dmg);
        }

        /// <summary>
        /// 渡りの門：近くにあれば案内を出し、↑ / G で暗転してから行き先のシーンへ。門の近くにいれば true（灯火台の案内は出さない）。
        /// 渡れない門（行き先が無い・条件の地方をまだ祓っていない）は「まだ渡れない」とだけ出す。
        /// </summary>
        bool TickGates(float udt)
        {
            if (_replayOpen) return true;
            if (_travelPath != null)
            {
                // 渡る途中：暗転しきったら読み込む。
                _travelTimer += udt;
                float fade = Mathf.Max(0.05f, Settings.FadeSeconds);
                _view.SetFade(_travelTimer / fade);
                if (_travelTimer >= fade) SceneLoader.Load(_travelPath, true);
                return true;
            }

            var gates = _config.Gates;
            Vector3 p = _playerView.CharacterPosition;
            TinkerTinker.Travel.TravelGate near = null;
            float best = float.MaxValue;
            foreach (var g in gates)
            {
                if (g == null) continue;
                Vector3 d = g.Position - p;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= g.Range && dist < best) { best = dist; near = g; }
            }
            if (near == null) return false;

            var state = TinkerTinker.Travel.TravelGate.Evaluate(near.ScenePath, near.RegionId, near.RequiredCleared, _progress);
            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            if (state == TinkerTinker.Travel.TravelGateState.Locked)
            {
                _view.SetPrompt(busy ? null : $"{near.Label}　まだ渡れない");
                return true;
            }
            // クリア済みの章の門も、再び渡って遊べるようにする。
            string action = state == TinkerTinker.Travel.TravelGateState.Cleared
                ? $"{near.Label}へ再び渡る   [↑ / G]"
                : $"{near.Label}へ渡る   [↑ / G]";
            _view.SetPrompt(busy ? null : action);
            if (!busy && _playerView.RestPressed)
            {
                // クリア済みの章の門からは、ステージ情報・攻略・前回のプレイ記録・最初の祝福選択を出してから出撃する。
                if (state == TinkerTinker.Travel.TravelGateState.Cleared)
                {
                    OpenReplayBriefing(near);
                    return true;
                }
                _travelPath = near.ScenePath;
                _travelTimer = 0f;
                _view.SetPrompt(null);
                _combatEvents.PublishGameCue(GameCue.Rest); // 灯火に触れる音を流用
            }
            return true;
        }

        void OpenReplayBriefing(TinkerTinker.Travel.TravelGate gate)
        {
            _replayGate = gate;
            _replayInfo = TinkerTinker.Travel.ChapterBriefingRules.For(gate.RegionId);
            _replayPerkIdx = 0;
            _replayOpen = true;
            _view.SetPrompt(null);
            Time.timeScale = 0f;
            var rec = _progress.GetChapterRecord(gate.RegionId);
            string recText = TinkerTinker.Travel.ChapterBriefingRules.FormatRecord(rec);
            int firstId = _replayInfo.StartingPerkIds.Length > 0 ? _replayInfo.StartingPerkIds[0] : 0;
            FormatBriefingPerk(firstId, out string pName, out string pDesc);
            _view.ShowReplayBriefing(_replayInfo.Title, _replayInfo.StageInfo, _replayInfo.StrategyTip, recText, pName, pDesc);
        }

        void CloseReplayBriefing()
        {
            _replayOpen = false;
            _replayGate = null;
            _view.HideReplayBriefing();
            Time.timeScale = 1f;
        }

        void FormatBriefingPerk(int perkId, out string label, out string desc)
        {
            if (perkId <= 0)
            {
                label = "指定なし（通常どおり開始）";
                desc = "選んだ祝福を持たずに開始します（第 2〜6 章は開始時にランダム 3 択が出ます）。";
                return;
            }
            var def = _perks != null ? _perks.Find(perkId) : null;
            if (def == null)
            {
                label = "指定なし";
                desc = "";
                return;
            }
            string fam = TinkerTinker.Perks.PerkFamilies.Japanese(def.Family);
            label = $"[{fam}] {def.Name}";
            desc = def.TextFor(1);
        }

        /// <summary>
        /// 近道の扉：閉じた扉の近くなら案内を出し、開けられる側なら ↑ / G で開ける（保存される）。扉の近くにいれば true。
        /// 反対側からは「こちらからは開かない」とだけ出す（ダークソウルの定番）。
        /// </summary>
        bool TickDoors()
        {
            Vector3 p = _playerView.CharacterPosition;
            TinkerTinker.Travel.ShortcutDoor near = null;
            float best = float.MaxValue;
            foreach (var d in _config.Doors)
            {
                if (d == null || d.IsOpen) continue;
                Vector3 v = d.Position - p;
                v.y = 0f;
                float dist = v.magnitude;
                if (dist <= d.Range && dist < best) { best = dist; near = d; }
            }
            if (near == null) return false;

            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            if (!near.IsOnOpenSide(p))
            {
                _view.SetPrompt(busy ? null : "こちらからは開かない");
                return true;
            }
            _view.SetPrompt(busy ? null : "扉を開ける   [↑ / G]");
            if (!busy && _playerView.RestPressed)
            {
                near.Open(false);
                _progress.MarkDoorOpen(DoorKey(near));
                _view.SetPrompt(null);
                _view.ShowNotice("近道が開いた", new Color(0.55f, 0.95f, 1f));
                _combatEvents.PublishGameCue(GameCue.BonfireLit); // 封印が解ける音（灯火台が灯る音を流用）
            }
            return true;
        }

        /// <summary>扉の保存の鍵＝「地方:扉の id」（地方ごとに id が重なっても混ざらない）。</summary>
        string DoorKey(TinkerTinker.Travel.ShortcutDoor door)
        {
            var stage = _stage != null ? _stage.Stage : null;
            return (stage != null ? stage.RegionId : "") + ":" + door.Id;
        }

        /// <summary>
        /// 宝箱：開けていない宝箱の近くなら案内を出し、↑ / G で開けて中身（灯片）を手に入れる（保存される）。近くにいれば true。
        /// 中身はすぐ効く：最大 HP / 最大気力は上がった分だけ回復もする、灯火の雫は中身入りで 1 本増える。
        /// </summary>
        // ---------------------------------------------------------------- 起重機の吊り荷

        /// <summary>
        /// 起重機の操作台（第 2 章の造船所の拠点）：近くで「吊り荷を落とす」→ ↑ / G で落とす（輪の中の敵をまとめて吹き飛ばす）。
        /// 吊り上げ直している間は「吊り荷を巻き上げている」とだけ出す。
        /// </summary>
        bool TickCranes()
        {
            Vector3 p = _playerView.CharacterPosition;
            CraneTrap near = null;
            float best = float.MaxValue;
            foreach (var c in _config.Cranes)
            {
                if (c == null) continue;
                Vector3 v = c.LeverPosition - p;
                v.y = 0f;
                float dist = v.magnitude;
                if (dist <= c.Range && dist < best) { best = dist; near = c; }
            }
            if (near == null) return false;
            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            if (!near.IsArmed) { _view.SetPrompt("吊り荷を巻き上げている……"); return true; }
            _view.SetPrompt(busy ? null : "吊り荷を落とす   [↑ / G]");
            if (!busy && _playerView.RestPressed && near.Drop(_combatEvents))
            {
                _view.SetPrompt(null);
                _combatEvents.PublishGameCue(GameCue.Sluice); // 重い仕掛けが動く音
            }
            return true;
        }

        // ---------------------------------------------------------------- 霧払いの灯籠（第 3 章）

        /// <summary>
        /// 霧払いの灯籠：消えている灯籠の近くで「灯籠に火を灯す」→ ↑ / G で灯す（周りの霧が晴れる）。
        /// 大灯籠・灯籠は保存（「地方:lantern:id」）、残り火の灯籠は保存しない（消えたらまた灯せる）。
        /// 灯っている残り火の近くでは残り秒数を出す（灯の足場を渡りきる目安）。灯すたびに赤い霧の壁の条件を確かめる。
        /// </summary>
        bool TickLanterns()
        {
            Vector3 p = _playerView.CharacterPosition;
            TinkerTinker.Lantern.FogLantern near = null;
            float best = float.MaxValue;
            foreach (var l in _config.Lanterns)
            {
                if (l == null) continue;
                Vector3 v = l.Position - p;
                v.y = 0f;
                float dist = v.magnitude;
                if (dist <= l.Range && dist < best) { best = dist; near = l; }
            }
            if (near == null) return false;
            if (near.IsLit)
            {
                if (near.Kind != TinkerTinker.Lantern.LanternKind.Timed) return false; // ずっと灯る灯籠は何も出さない（灯火台・言伝を優先）
                _view.SetPrompt($"残り火　{Mathf.CeilToInt(near.State.Remaining)} 秒");
                return true;
            }
            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            string verb = near.Kind == TinkerTinker.Lantern.LanternKind.Timed ? "残り火の灯籠に火を灯す" : "灯籠に火を灯す";
            _view.SetPrompt(busy ? null : verb + "   [↑ / G]");
            if (busy || !_playerView.RestPressed || !near.Ignite()) return true;

            _view.SetPrompt(null);
            if (near.State.Persistent) _progress.SetSwitch(LanternKey(near), true);
            _combatEvents.PublishGameCue(GameCue.BonfireLit); // 火が灯る音
            if (near.Kind == TinkerTinker.Lantern.LanternKind.Great)
            {
                int lit = 0, total = 0;
                foreach (var l in _config.Lanterns)
                    if (l != null && l.Kind == TinkerTinker.Lantern.LanternKind.Great) { total++; if (l.IsLit) lit++; }
                _view.ShowNotice($"{near.Label}が灯った　（大灯籠 {lit} / {total}）", new Color(1f, 0.78f, 0.45f));
            }
            else if (near.Kind == TinkerTinker.Lantern.LanternKind.Timed)
                _view.ShowNotice($"残り火が灯った\n消える前に渡れ（{Mathf.CeilToInt(near.State.Duration)} 秒）", new Color(1f, 0.78f, 0.45f));
            foreach (var seal in _config.Seals)
            {
                if (seal == null || !seal.Refresh()) continue;
                _view.ShowNotice(seal.OpenNotice, new Color(1f, 0.55f, 0.45f));
                _combatEvents.PublishGameCue(GameCue.Sluice); // 封印が解ける音
                _combatEvents.PublishShowcase(new ShowcaseShot(seal.ShowcasePoint, 9f, 2.8f)); // 晴れていく霧の壁を見せる
            }
            return true;
        }

        // ---------------------------------------------------------------- 寺院の機構（第 4 章）

        /// <summary>
        /// 寺院の機構：止まっている機構の近くで「大歯車を回す」など → ↑ / G で動かす（保存「地方:mech:id」）。
        /// 動かすと、つながった跳ね橋が下りる（機構の側）・封印の扉は待っている機構が全部動いたら開く（扉の側）。
        /// 扉が待つ機構が残っていれば「◯◯の封印　k / n」と知らせる。動いている機構の近くでは何も出さない（灯火台・言伝を優先）。
        /// </summary>
        bool TickMechanisms()
        {
            // 無双モード（第 4 章）では跳ね橋・封印扉はエリア制圧・使徒撃破で自動開放するため、旧機構の操作案内を出さない。
            if (_lifeFlame) return false;
            Vector3 p = _playerView.CharacterPosition;
            TinkerTinker.Temple.TempleMechanism near = null;
            float best = float.MaxValue;
            foreach (var m in _config.Mechanisms)
            {
                if (m == null || m.IsActive) continue;
                Vector3 v = m.LeverPosition - p;
                v.y = 0f;
                float dist = v.magnitude;
                if (dist <= m.Range && dist < best) { best = dist; near = m; }
            }
            if (near == null) return false;
            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            _view.SetPrompt(busy ? null : near.Verb + "   [↑ / G]");
            if (busy || !_playerView.RestPressed || !near.Activate(instant: false)) return true;

            _view.SetPrompt(null);
            _progress.SetSwitch(TinkerTinker.Temple.TempleRules.Key(RegionId, near.Id), true);
            _combatEvents.PublishGameCue(GameCue.Sluice); // 重い仕掛けが動く音
            _view.ShowNotice(near.Notice, new Color(0.55f, 0.9f, 1f));
            // 仕掛けが動いた時のカット（2026-10-28）：遠くで動いた物（跳ね橋・開いた扉）を一瞬見せる。
            if (near.TryGetShowcase(out var showPoint, out var showRadius, out var showSeconds))
                _combatEvents.PublishShowcase(new ShowcaseShot(showPoint, showRadius, Mathf.Clamp(showSeconds * 0.6f, 2f, 3.2f)));
            foreach (var gate in _config.TempleGates)
            {
                if (gate == null) continue;
                if (gate.Refresh())
                {
                    _view.ShowNotice(gate.OpenNotice, new Color(1f, 0.78f, 0.45f));
                    _combatEvents.PublishShowcase(new ShowcaseShot(gate.ShowcasePoint, 7f, Mathf.Clamp(gate.OpenSeconds, 2f, 3f)));
                }
                else if (gate.Requires(near) && !gate.IsOpen)
                    _view.ShowNotice($"{gate.Label}の封印　{gate.ActiveCount} / {gate.RequiredCount}", new Color(1f, 0.78f, 0.45f));
            }
            return true;
        }

        /// <summary>
        /// 第 5 章の仕掛け（雷を呼ぶ避雷針・電線・昇降機）：近くにあれば案内を出す。操作・知らせ・保存は FortressPresenter 側
        /// （他の章は Interactor が null で何もしない）。案内の優先は寺院の機構の次・言伝の前。
        /// </summary>
        bool TickFortress()
        {
            var interactor = _fortress != null ? _fortress.Interactor : null;
            if (interactor == null) return false;
            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            if (!interactor.Interact(_playerView.CharacterPosition, busy, _playerView.RestPressed, out string prompt)) return false;
            _view.SetPrompt(busy ? null : prompt);
            return true;
        }

        string RegionId => _stage != null && _stage.Stage != null ? _stage.Stage.RegionId : "";

        /// <summary>保存されている機構を、シーンの始めに動いた状態へ（跳ね橋は下りた、扉は開いた状態で始まる）。</summary>
        void RestoreMechanisms()
        {
            foreach (var m in _config.Mechanisms)
                if (m != null && _progress.IsSwitchOn(TinkerTinker.Temple.TempleRules.Key(RegionId, m.Id))) m.Activate(instant: true);
            foreach (var gate in _config.TempleGates)
                if (gate != null) gate.Refresh(instant: true);
        }

        string LanternKey(TinkerTinker.Lantern.FogLantern lantern)
        {
            var stage = _stage != null ? _stage.Stage : null;
            return (stage != null ? stage.RegionId : "") + ":lantern:" + lantern.Id;
        }

        /// <summary>保存されている灯籠を、シーンの始めに灯しておく（最初から半径いっぱい）。赤い霧の壁もそろっていれば晴れたまま。</summary>
        void RestoreLanterns()
        {
            foreach (var l in _config.Lanterns)
                if (l != null && l.State.Persistent && _progress.IsSwitchOn(LanternKey(l))) l.Ignite(instant: true);
            foreach (var seal in _config.Seals)
                if (seal != null) seal.Refresh();
        }

        // ---------------------------------------------------------------- 地面の言伝

        HintMessage _readingMessage; // 今読んでいる言伝（null＝読んでいない）

        /// <summary>
        /// 地面の言伝（ダークソウルのメッセージ）：近くで「言伝を読む」→ ↑ / G で画面の下寄りに本文を出す。
        /// 読んでいる間にもう一度押すか、読める距離から離れたら閉じる。何度でも読める（保存しない）。
        /// 近くの言伝は紋様を少し明るくする（読める合図）。
        /// </summary>
        bool TickMessages()
        {
            // 第 2〜6 章の無双モードでは探索時代の古い灰文を読ませない。
            if (_lifeFlame && RegionId != "ch1") return false;
            Vector3 p = _playerView.CharacterPosition;
            HintMessage near = null;
            float best = float.MaxValue;
            foreach (var m in _config.Messages)
            {
                if (m == null) continue;
                Vector3 v = m.Position - p;
                v.y = 0f;
                float dist = v.magnitude;
                bool inRange = dist <= m.Range;
                m.SetNear(inRange);
                if (inRange && dist < best) { best = dist; near = m; }
            }

            // 読んでいる言伝から離れたら閉じる（少し余裕を持たせる＝縁でちらつかない）。
            if (_readingMessage != null)
            {
                Vector3 d = _readingMessage.Position - p;
                d.y = 0f;
                if (d.magnitude > _readingMessage.Range + 0.8f) CloseMessage();
            }
            if (_readingMessage == null && near == null) return false;

            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            if (_readingMessage != null)
            {
                _view.SetPrompt("閉じる   [↑ / G]");
                if (_playerView.RestPressed) CloseMessage();
                return true;
            }
            _view.SetPrompt(busy ? null : "灰文を読む   [↑ / G]");
            if (!busy && _playerView.RestPressed)
            {
                _readingMessage = near;
                _view.SetMessage(near.Text);
                _combatEvents.PublishGameCue(GameCue.Mirror); // 小さな決定の音（鏡の台と同じ）
            }
            return true;
        }

        void CloseMessage()
        {
            if (_readingMessage == null) return;
            _readingMessage = null;
            _view.SetMessage(null);
        }

        bool TickChests()
        {
            if (_lifeFlame) return false;
            Vector3 p = _playerView.CharacterPosition;
            TreasureChest near = null;
            float best = float.MaxValue;
            foreach (var c in _config.Chests)
            {
                if (c == null || c.IsOpened) continue;
                Vector3 v = c.Position - p;
                v.y = 0f;
                float dist = v.magnitude;
                if (dist <= c.Range && dist < best) { best = dist; near = c; }
            }
            if (near == null) return false;

            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            _view.SetPrompt(busy ? null : "宝箱を開ける   [↑ / G]");
            if (!busy && _playerView.RestPressed)
            {
                near.Open(false);
                _view.SetPrompt(null);
                bool firstTime = _progress.OpenChest(ChestKey(near));
                if (firstTime) ApplyTreasure(near.Kind);
                _view.ShowNotice($"「{TreasureRewards.Name(near.Kind)}」を手に入れた\n{TreasureRewards.Effect(near.Kind)}", new Color(1f, 0.86f, 0.45f));
                _combatEvents.PublishGameCue(GameCue.Treasure);
            }
            return true;
        }

        /// <summary>
        /// 水門の塔：近くなら「水門を開く／閉じる」を出し、↑ / G で開け閉め（保存。何度でも戻せる＝順番を間違えても詰まない）。
        /// 開けた時は何が起きるか（どこの水が引くか）を知らせる。両方開けて海が引いたら防波堤が現れることも知らせる。
        /// </summary>
        bool TickSluices()
        {
            // 無双モード（第 2 章）では水門はエリア 2・3 制圧と連動して自動で開くため、手動操作の案内は出さない。
            if (_lifeFlame) return false;
            if (_tideConfig == null || !_tideConfig.Enabled || !_tide.IsInitialized) return false;
            Vector3 p = _playerView.CharacterPosition;
            TinkerTinker.Tide.SluiceTower near = null;
            float best = float.MaxValue;
            foreach (var t in _tideConfig.Towers)
            {
                if (t == null) continue;
                Vector3 d = t.Position - p;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= t.Range && dist < best) { best = dist; near = t; }
            }
            if (near == null) return false;

            bool open = _tide.IsOpen(near.Sluice);
            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;

            // 水門の防衛：守りの部隊がいる水門は、初めて開ける時に封印を解く間、這い出る遺兵を退けなければならない。
            // 倒しきると水門が開き（SquadEvents の購読で）、以後は何度でも開け閉めできる。
            if (!open && near.DefenseSquad != null && !_progress.IsSwitchOn(DefendedKey(near)))
            {
                if (_defending == near)
                {
                    _view.SetPrompt("遺兵を退けて封印を解け");
                    return true;
                }
                _view.SetPrompt(busy || _defending != null ? null : $"{near.Label}の封印を解く   [↑ / G]");
                if (!busy && _defending == null && _playerView.RestPressed)
                {
                    _defending = near;
                    near.SetDefending(true);
                    _encounter.TriggerSquad(near.DefenseSquad);
                    _view.SetPrompt(null);
                    _view.ShowNotice($"{near.Label}の封印を解いている\n這い出る遺兵を退けろ", new Color(1f, 0.6f, 0.3f));
                    _combatEvents.PublishGameCue(GameCue.Sluice);
                }
                return true;
            }
            _view.SetPrompt(busy ? null : $"{near.Label}を{(open ? "閉じる" : "開く")}   [↑ / G]");
            if (!busy && _playerView.RestPressed)
            {
                _tide.Toggle(near.Sluice);
                bool nowOpen = _tide.IsOpen(near.Sluice);
                var stage = _stage != null ? _stage.Stage : null;
                _progress.SetSwitch(TinkerTinker.Tide.TidePresenter.SwitchKey(stage != null ? stage.RegionId : "", near.Sluice), nowOpen);
                _view.SetPrompt(null);
                _view.ShowNotice(SluiceMessage(near.Sluice, nowOpen, _tide), new Color(0.55f, 0.95f, 1f));
                _combatEvents.PublishGameCue(GameCue.Sluice);
            }
            return true;
        }

        TinkerTinker.Tide.SluiceTower _defending; // 封印を解いている（防衛中の）水門

        string DefendedKey(TinkerTinker.Tide.SluiceTower tower)
        {
            var stage = _stage != null ? _stage.Stage : null;
            return TinkerTinker.Tide.TidePresenter.SwitchKey(stage != null ? stage.RegionId : "", tower.Sluice) + ":defended";
        }

        /// <summary>水門の防衛を終える：封印が解けたことを保存し、水門を開ける。</summary>
        void FinishDefense()
        {
            var tower = _defending;
            _defending = null;
            tower.SetDefending(false);
            _progress.SetSwitch(DefendedKey(tower), true);
            if (!_tide.IsOpen(tower.Sluice)) _tide.Toggle(tower.Sluice);
            var stage = _stage != null ? _stage.Stage : null;
            _progress.SetSwitch(TinkerTinker.Tide.TidePresenter.SwitchKey(stage != null ? stage.RegionId : "", tower.Sluice), true);
            _view.ShowNotice(SluiceMessage(tower.Sluice, true, _tide), new Color(0.55f, 0.95f, 1f)); // 「◯の水門が開いた」＋説明の 2 行
            _combatEvents.PublishGameCue(GameCue.Sluice);
        }

        /// <summary>
        /// 鏡の台（光の導管の謎解き）：近くの台なら「鏡の台を回す」を出し、↑ / G で 90° 回して光を引き直す（向きは保存）。
        /// 光が封印の結晶に正しい向きで届いたら「封印が解けた」と知らせ、解けたことを保存する。
        /// </summary>
        bool TickMirrors()
        {
            // 無双モード（第 2 章）では鐘楼の光パズルは一本道から外しているため、操作案内を出さない。
            if (_lifeFlame) return false;
            Vector3 p = _playerView.CharacterPosition;
            TinkerTinker.Puzzle.LightPuzzle nearPuzzle = null;
            int nearIndex = -1;
            float best = float.MaxValue;
            foreach (var puzzle in _config.LightPuzzles)
            {
                if (puzzle == null) continue;
                for (int i = 0; i < puzzle.Mirrors.Count; i++)
                {
                    var m = puzzle.Mirrors[i];
                    if (m == null) continue;
                    Vector3 d = m.Position - p;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist <= m.Range && dist < best) { best = dist; nearPuzzle = puzzle; nearIndex = i; }
                }
            }
            if (nearPuzzle == null) return false;

            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            _view.SetPrompt(busy ? null : "鏡の台を回す   [↑ / G]");
            if (!busy && _playerView.RestPressed)
            {
                var mirror = nearPuzzle.Mirrors[nearIndex];
                mirror.Rotate();
                SaveMirror(nearPuzzle, nearIndex, mirror.Direction);
                _combatEvents.PublishGameCue(GameCue.Mirror);
                if (nearPuzzle.Retrace())
                {
                    _progress.SetSwitch(PuzzleKey(nearPuzzle) + ":solved", true);
                    _view.ShowNotice("光が封印の結晶に届いた\n封印が解けた", new Color(0.55f, 0.95f, 1f));
                    _combatEvents.PublishGameCue(GameCue.Sluice); // 封印が解ける音（門が開く音）
                }
            }
            return true;
        }

        string PuzzleKey(TinkerTinker.Puzzle.LightPuzzle puzzle)
        {
            var stage = _stage != null ? _stage.Stage : null;
            return (stage != null ? stage.RegionId : "") + ":light:" + puzzle.Id;
        }

        /// <summary>鏡の台の向き（0..3）を 2 つのスイッチ（下位・上位の桁）で保存する。</summary>
        void SaveMirror(TinkerTinker.Puzzle.LightPuzzle puzzle, int index, int dir)
        {
            string key = PuzzleKey(puzzle) + ":m" + index;
            _progress.SetSwitch(key + "b0", (dir & 1) != 0);
            _progress.SetSwitch(key + "b1", (dir & 2) != 0);
            _progress.SetSwitch(key + "set", true);
        }

        /// <summary>保存されている鏡の向きと「解けた」を、シーンの始めに戻す。</summary>
        void RestorePuzzles()
        {
            foreach (var puzzle in _config.LightPuzzles)
            {
                if (puzzle == null) continue;
                string key = PuzzleKey(puzzle);
                for (int i = 0; i < puzzle.Mirrors.Count; i++)
                {
                    var m = puzzle.Mirrors[i];
                    if (m == null || !_progress.IsSwitchOn(key + ":m" + i + "set")) continue;
                    int dir = (_progress.IsSwitchOn(key + ":m" + i + "b0") ? 1 : 0) | (_progress.IsSwitchOn(key + ":m" + i + "b1") ? 2 : 0);
                    m.SetDirection(dir, instant: true);
                }
                if (_progress.IsSwitchOn(key + ":solved")) puzzle.SetSolved(true);
                puzzle.Retrace();
            }
        }

        /// <summary>水門を開け閉めした時の知らせ（どこの水が動くか）。</summary>
        public static string SluiceMessage(TinkerTinker.Tide.Sluice sluice, bool open, TinkerTinker.Tide.TideModel tide)
        {
            bool both = tide.IsOpen(TinkerTinker.Tide.Sluice.East) && tide.IsOpen(TinkerTinker.Tide.Sluice.West);
            if (open && both) return "潮が引いていく\n沖への防波堤が現れる";
            if (sluice == TinkerTinker.Tide.Sluice.East)
                return open ? "東の水門が開いた\n船渠の水が抜けていく" : "東の水門を閉じた\n船渠に水が満ちる";
            return open ? "西の水門が開いた\n運河の水が抜けていく" : "西の水門を閉じた\n運河に水が満ち、浮き橋が浮かぶ";
        }

        /// <summary>
        /// 手に入れた欠片をすぐ効かせる。数は章ごとの強化のセーブ（PerkModel）に入る＝別の章へ入ると消える。
        /// 最大 HP の上乗せは基本値に対する割合なので、View へ入れ直して上がった分だけ回復する。
        /// </summary>
        void ApplyTreasure(TreasureKind kind)
        {
            _perks.AddChestBoost(kind);
            float baseHp = _playerView.BaseMaxHp;
            _playerView.SetChapterBoost(_perks.ChestHpBonus(baseHp), _perks.ChestSpiritBonus);
            switch (kind)
            {
                case TreasureKind.Vitality:
                    _health.Heal(baseHp * TreasureRewards.HpRatioPerShard, _playerView.DamageSettings); // 上がった分は満たされた状態で
                    break;
                case TreasureKind.Estus:
                    _estus.Grow(TreasureRewards.EstusPerShard);
                    break;
                case TreasureKind.Spirit:
                    _resources.Fill(spirit: true, musou: false, _playerView.ResourceSettings);
                    break;
            }
        }

        string ChestKey(TreasureChest chest)
        {
            var stage = _stage != null ? _stage.Stage : null;
            return (stage != null ? stage.RegionId : "") + ":chest:" + chest.Id;
        }

        /// <summary>保存されている開けた宝箱を、シーンの始めに開いた姿にしておく（中身は二度と出ない）。</summary>
        void RestoreChests()
        {
            foreach (var c in _config.Chests)
                if (c != null && _progress.IsChestOpened(ChestKey(c))) c.Open(true);
        }

        /// <summary>保存されている開いた扉を、シーンの始めに開けておく。</summary>
        void RestoreDoors()
        {
            foreach (var d in _config.Doors)
                if (d != null && _progress.IsDoorOpen(DoorKey(d))) d.Open(true);
        }

        /// <summary>門の色を進み具合に合わせる（祓った地方＝金、渡れる＝シアン、まだ＝灰）。</summary>
        void RefreshGates()
        {
            foreach (var g in _config.Gates)
                if (g != null) g.SetState(TinkerTinker.Travel.TravelGate.Evaluate(g.ScenePath, g.RegionId, g.RequiredCleared, _progress));
        }

        /// <summary>近くの灯火台を灯す／休む案内と休む操作。</summary>
        void TickBonfires()
        {
            // 無双（命火）の章は灯火台を使わない。ただし案内の文を消す役もここが持つ（近くに何も無い時の SetPrompt(null)）ので、
            // 素通りする前に消す。2026-12-07：これが無く「灰文を読む」が出たまま消えなかった。
            if (_lifeFlame) { _view.SetPrompt(null); return; }
            var bonfires = _config.Bonfires;
            Vector3 p = _playerView.CharacterPosition;
            int near = -1;
            float best = Settings.BonfireRange;
            for (int i = 0; i < bonfires.Length; i++)
            {
                if (bonfires[i] == null) continue;
                Vector3 d = bonfires[i].Position - p;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= best) { best = dist; near = i; }
            }

            if (near < 0)
            {
                _view.SetPrompt(null);
                return;
            }

            if (_model.Light(near))
            {
                bonfires[near].SetLit(true);
                _view.ShowNotice("灯火台に光が灯った", new Color(0.55f, 0.95f, 1f));
                _combatEvents.PublishGameCue(GameCue.BonfireLit);
                if (!_whisperedFirstBonfire)
                {
                    _whisperedFirstBonfire = true;
                    _view.ShowWhisper(StoryWhispers.Speaker, StoryWhispers.FirstBonfireLit(), 5.2f);
                }
            }

            bool busy = _player.ScriptedAction != PlayerScriptedAction.None;
            _view.SetPrompt(busy ? null : "休む   [↑ / G]");

            if (!busy && _playerView.RestPressed)
            {
                if (_player.StartScripted(PlayerScriptedAction.Rest))
                {
                    // 灯火台の方を向いて座る位置へ（少しの距離なのでワープで揃える）。
                    Pose rest = bonfires[near].RestPose;
                    _playerView.Teleport(rest.position, rest.rotation);
                    RefillAll(); // HP・気力・回復薬が満タンに（雑魚は湧き直さない＝群れ側は休むに反応しない）
                    // 休むと強化の選び直しの権利が 1 つ増える（ためておける。復活では増えない）。
                    bool gotReroll = _perks.AddReroll();
                    _model.Rest(near);
                    _progress.Flush();
                    _view.ShowNotice(gotReroll ? "休息した\n祝福の選び直し +1" : "休息した", new Color(1f, 0.85f, 0.5f));
                    _combatEvents.PublishGameCue(GameCue.Rest);
                }
            }
        }

        /// <summary>HP・気力・回復薬を満タンにする（休む・復活）。</summary>
        void RefillAll()
        {
            _health.Reset(_playerView.DamageSettings);
            _resources.Fill(true, false, _playerView.ResourceSettings);
            _estus.Refill();
            _perks.RestoreEndure(); // 強化「しぶとさ」：休む・復活で耐える権利が戻る
        }

        static readonly string[] RespawnTips =
        {
            "ヒント：敵の攻撃に合わせてガードするとパリィ成功 ─ 命火が回復し覚醒ゲージも大きく溜まる",
            "ヒント：光る戦場ギミックを斬ると、周囲の敵を一気に吹き飛ばせる",
            "ヒント：連撃を重ねて熾火フィーバーを上げると、攻撃力と命火の回復量が跳ね上がる",
            "ヒント：ボス戦では通常攻撃とパリィで覚醒ゲージが溜まる ─ 好機に灯の刃を解放しよう",
            "ヒント：攻撃を受けるほど命火の減りが速くなる。種火を拾う・パリィを決める・50 連撃（熾火高鳴）で落ち着く",
        };
        int _respawnTipIndex;

        void TickRespawn(float udt)
        {
            if (_respawnPhase == 0) return;
            _respawnTimer += udt;
            float fade = Mathf.Max(0.05f, Settings.FadeSeconds);
            switch (_respawnPhase)
            {
                case 1: // 倒れたまま待つ → コンティニュー画面（3 択）を表示
                    if (_respawnTimer >= Settings.RespawnDelay)
                    {
                        _respawnTimer = 0f;
                        string heading = _lifeFlame ? "命火が尽きた" : "力尽きた";
                        string tip = RespawnTips[_respawnTipIndex++ % RespawnTips.Length];
                        _view.ShowContinueChoice(heading, tip, new[]
                        {
                            "直前からやり直す",
                            "章の最初からやり直す",
                            "タイトルへ戻る",
                        }, 0);
                        Time.timeScale = 0f; // 選ぶ間は時間を止める（実時間の udt で進行は続く）
                        _respawnPhase = 4;
                    }
                    break;
                case 4: // 復活先を選んでいる（RespawnChosen を待つ）
                    break;
                case 2: // 暗転
                    _view.SetFade(_respawnTimer / fade);
                    if (_respawnTimer >= fade)
                    {
                        Respawn();
                        _respawnPhase = 3;
                        _respawnTimer = 0f;
                    }
                    break;
                case 3: // 明転（攻略ヒントを読めるよう 1.3 秒黒いまま置いてから明ける）
                    const float tipHold = 1.3f;
                    _view.SetFade(1f - Mathf.Clamp01((_respawnTimer - tipHold) / fade));
                    if (_respawnTimer >= fade + tipHold)
                    {
                        _view.SetFade(0f);
                        _view.SetFadeTip(null);
                        _respawnPhase = 0;
                    }
                    break;
            }
        }

        /// <summary>最後の灯火台から復活する（暗転しきった瞬間に呼ぶ）。</summary>
        /// <summary>灯葬の説明を一度出したか（セーブに残す＝章をまたいで 1 回だけ）。</summary>
        const string HealTipKey = "tips:heal";

        /// <summary>
        /// HP が 4 割を切った最初の 1 回だけ「飲もう」と知らせる（チュートリアル外。セーブのスイッチで 2 回目以降は出さない）。
        /// チュートリアル中は回復の段階が別に教えるので、まだ終わっていない間（Skill 以前の移動〜…）は出さない。
        /// </summary>
        void TickLowHpTip()
        {
            if (_lifeFlame || _progress.IsSwitchOn(HealTipKey) || _tutorial.IsRunning) return;
            if (_health.IsDead.CurrentValue || _estus.Charges.CurrentValue <= 0) return;
            if (!_story.PlayReady.CurrentValue) return;
            if (_health.Hp.CurrentValue >= _playerView.DamageSettings.MaxHp * 0.4f) return;
            _progress.SetSwitch(HealTipKey, true);
            _view.ShowNotice("HP が減った\n↓ / X で回復薬を飲もう", new Color(0.5f, 1f, 0.7f));
        }

        const string DeathblowTipKey = "tips:deathblow";

        /// <summary>選択肢の表示名：灯火台がある場所の地名（物語の地名の円の中なら）。無ければ「灯火台 n」。先頭には「最後に休んだ」を添える。</summary>
        string[] BuildRespawnLabels(int[] choices)
        {
            var bonfires = _config.Bonfires;
            var areas = _stage != null && _stage.Stage != null ? _stage.Stage.Areas : null;
            var labels = new string[choices.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                int b = choices[i];
                string name = "灯火台 " + (b + 1);
                if (areas != null && b >= 0 && b < bonfires.Length && bonfires[b] != null)
                {
                    Vector3 p = bonfires[b].Position;
                    foreach (var a in areas)
                    {
                        Vector3 d = p - a.Center;
                        d.y = 0f;
                        if (d.magnitude <= a.Radius) { name = a.Name; break; }
                    }
                }
                labels[i] = i == 0 ? name + "　（最後に休んだ）" : name;
            }
            return labels;
        }

        bool MusouAreaRespawn => _encounter.MusouRun && _encounter.MusouRespawnPoint.HasValue;

        void Respawn()
        {
            var bonfires = _config.Bonfires;
            int cp = _model.Checkpoint;
            if (MusouAreaRespawn)
            {
                // 無双のエリア制：今のエリアの入口から（2026-12-05「エリア 3 で死んだらエリア 3 から」）。
                // 撃破の数え直しは群れの Presenter が PlayerRespawned で行う。
                _playerView.Teleport(_encounter.MusouRespawnPoint.Value, Quaternion.LookRotation(_encounter.MusouRespawnForward));
            }
            else if (cp >= 0 && cp < bonfires.Length && bonfires[cp] != null)
            {
                Pose rest = bonfires[cp].RestPose;
                _playerView.Teleport(rest.position, rest.rotation);
            }
            _lockOn.Release();
            RefillAll(); // IsDead=false → 死亡モーションから戻る
            // 灯火台の前で片膝から立ち上がる（フロムゲーの復活。明転の間に立ち上がる）。
            _player.StartScripted(PlayerScriptedAction.Arrive);
            _combatEvents.PublishPlayerRespawned();
            _combatEvents.PublishGameCue(GameCue.Respawn);
        }

        /// <summary>エンディングのある最後の章か。</summary>
        bool IsFinaleStage => _stage != null && _stage.Stage != null
            && TinkerTinker.Story.StaffRollLogic.IsFinale(_stage.Stage.RegionId, _stage.Stage.NextScenePath);

        /// <summary>最後の章の結果：少し見せて、結果ごと暗転し、真っ黒になったらエンディングを始める。</summary>
        void TickFinaleResult(float udt)
        {
            if (_endingRequested) return;
            _finaleTimer += udt;
            if (_playerView.MenuPressed && _finaleTimer < FinaleResultSeconds) _finaleTimer = FinaleResultSeconds;
            float k = Mathf.Clamp01((_finaleTimer - FinaleResultSeconds) / FinaleFadeSeconds);
            if (k <= 0f) return;
            _view.SetFade(k);
            _view.SetResultAlpha(1f - k); // 0 で片付く＝ムービーの後に結果が残って映らない
            if (k < 1f) return;
            _endingRequested = true;
            _story.RequestEnding();
        }

        void TickResult(float udt)
        {
            if (_resultTimer < 0f || _resultShown) return;
            _resultTimer -= udt;
            if (_resultTimer > 0f) return;
            _resultShown = true;
            _model.Clear();
            string body =
                $"撃破数　{_encounter.Kills.CurrentValue}\n" +
                $"最大ヒット数　{_combo.MaxCount}\n" +
                (_lifeFlame ? "命火が尽きた回数" : "力尽きた回数") + $"　{_model.Deaths}\n" +
                $"クリア時間　{GameFlowModel.FormatTime(_model.ElapsedSeconds)}";
            var stage = _stage != null ? _stage.Stage : null;
            if (_lifeFlame)
            {
                float minFlame = _flameModel != null ? _flameModel.MinFlame : 0f;
                int calmed = _flameModel != null ? _flameModel.CalmedCount : 0;
                var rank = TinkerTinker.LifeFlame.LifeFlameRules.EvaluateRunRank(_model.Deaths, _combo.MaxCount, minFlame, _model.ElapsedSeconds);
                body += $"\n最低命火　{rank.MinFlamePercent}%　／　命火の減少速度を戻した　{calmed} 回\n" +
                        $"総合評価　ランク {rank.Rank}「{rank.Title}」";
                if (stage != null && !string.IsNullOrEmpty(stage.RegionId))
                    _progress.RecordChapterClear(stage.RegionId, _model.ElapsedSeconds, _model.Deaths, _combo.MaxCount, rank.Rank, rank.Title, rank.MinFlamePercent);
            }
            else if (stage != null && !string.IsNullOrEmpty(stage.RegionId))
            {
                _progress.RecordChapterClear(stage.RegionId, _model.ElapsedSeconds, _model.Deaths, _combo.MaxCount, "", "", 0);
            }
            string title = stage != null && !string.IsNullOrEmpty(stage.ClearTitle) ? stage.ClearTitle : "聖骸を葬った";
            string hint = stage == null ? "もう一度遊ぶ   [Start / Esc]" : IsFinaleStage ? "" : "続ける   [Start / Esc]"; // 最後の章は自動で進む
            _view.ShowResult(title, body, hint);
            _combatEvents.PublishGameCue(GameCue.Cleared);
        }

        float _flushTimer = 3f;

        /// <summary>
        /// 使徒・聖骸の第 2 形態移行（PhaseShift）時の通知文言を個体ごとに返す純粋関数。
        /// 2 連戦の 1 戦目（オルトロス等）のように Final = false の聖骸もあるため、先にボス名で直接判定し、
        /// 名前が一致しなかった場合のみ final フラグでフォールバックする。
        /// </summary>
        public static string PhaseShiftNotice(string bossName, bool final)
        {
            string n = bossName ?? "";
            // 聖骸（看板ボス・真ラスボス：全 6 章の正式名・通称すべてに対応）
            if (n.Contains("アルケウス")) return "永遠の鋳造者が炉心を解放した\n世界を焼き尽くす終局の光";
            if (n.Contains("ウラノス") || n.Contains("アルケイオン") || n.Contains("古竜") || n.Contains("蒼白の竜")) return "空墜ちの古竜が首をもたげる\n空を焼き払う蒼白の業火";
            if (n.Contains("オルトロス") || n.Contains("炉獣")) return "炉獣オルトロスが狂乱する\n炎と牙の猛攻";
            if (n.Contains("テュポーン") || n.Contains("サメ")) return "嵐牙の聖骸が雷雲を呼び寄せる\n荒れ狂う嵐の猛襲";
            if (n.Contains("カルキノス") || n.Contains("巨蟹") || n.Contains("カニ")) return "満潮の聖骸が甲殻を軋ませる\n雷鳴と泡の猛攻";
            if (n.Contains("バトラクス") || n.Contains("大蛙") || n.Contains("カエル")) return "澱み呑みの聖骸が毒霧を吐き出す\n視界を奪う奇襲に備えろ";
            if (n.Contains("ナーガラジャ") || n.Contains("古蛇") || n.Contains("大蛇") || n.Contains("ヘビ")) return "古蛇の聖骸が砂嵐を巻き上げる\n地中からの強襲に備えろ";

            // 各章の使徒（中ボス）
            if (n.Contains("ヴァルガ")) return "使徒ヴァルガが大剣を振り上げる\n大地を砕く剛剣の連撃";
            if (n.Contains("グラウコス")) return "使徒グラウコスが長槍を構え直す\n潮を裂く穿ちの連槍";
            if (n.Contains("ネブラ")) return "使徒ネブラが霧へ溶けた\n闇から迫る必殺の刃";
            if (n.Contains("シラヌイ")) return "使徒シラヌイが刀を納めた\n隙を待つ見切りの居合";
            if (n.Contains("テンペスタ")) return "使徒テンペスタが嵐を纏う\n止めどない双刃の乱舞";
            if (n.Contains("ヴルカン")) return "使徒ヴルカンが炉心を燃やす\n灰を焦がす業火の大斧";

            return final ? "聖骸が猛り狂う\n息をつかせぬ猛攻" : "使徒が本気を出した\n苛烈な連撃に備えろ";
        }

        public void Dispose()
        {
            if (_respawnPhase == 4) Time.timeScale = 1f; // 復活先の選択中にシーンを離れても時間を止めたままにしない
            _progress.Flush(); // シーンを離れる時に、まだ書いていない欠片を保存
            _disposables.Dispose();
        }
    }
}

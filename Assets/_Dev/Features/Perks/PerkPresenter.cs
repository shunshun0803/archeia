using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.CombatHud;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using TinkerTinker.LockOn;
using TinkerTinker.Menu;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using TinkerTinker.Travel;
using TinkerTinker.Tutorial;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 章ごとの強化の Presenter（PlayerControllerScope に相乗り）。
    ///
    /// 【経験値の橋渡し】欠片と同じ出来事（EmbersGained＝雑魚・ボスを倒した）を経験値に回す。拠点の制圧（BaseEvents.Captured）は
    /// まとまった経験値、機騎士・ボスを倒したら「上位の強化」の機会、チュートリアルが終わったら最初の 1 レベル（必ず 1 回目が来る）。
    /// 【開く】選べる回数があり、周り 15m に敵がおらず（訓練用の木人は数えない）、何もしていない（攻撃・回避・スキル・ガード・空中でない）状態が
    /// 0.8 秒続いたら自動で開く。ボス戦の最中・物語・演出・倒れている間・クリア画面・一時停止中は開かない。↑（十字キー）/ B でも開ける
    /// （↑ は灯火台・宝箱などの操作の案内が出ている間は譲る）。
    /// 閉じて（Esc / ○）あとで選ぶ場合、戦いを挟むまで自動では開き直さない（しつこく出ないように）。
    /// 【止める】開いている間は時間を止め（開く前の値を覚えて戻す＝一時停止メニューと同じ）、ゲームの入力を止める。閉じてから 0.2 秒は時間も
    /// 入力も戻さない（閉じたボタン ✕ がそのままジャンプになったり、Esc が一時停止を開いたりしないように）。
    /// 【回復薬】「予備の回復薬」を選んだ瞬間に増やす（章の始まりの分は GameFlowPresenter が見る）。
    /// </summary>
    public sealed class PerkPresenter : IStartable, ITickable, IDisposable
    {
        readonly PerkModel _perks;
        readonly IPerkSelectView _view;
        readonly IPerkHudView _hud;
        readonly IPlayerView _player;
        readonly PlayerModel _model;
        readonly PlayerHealthModel _health;
        readonly StoryModel _story;
        readonly GameFlowModel _gameFlow;
        readonly IGameFlowView _gameFlowView;
        readonly BossHudModel _boss;
        readonly LockOnModel _lockOn;
        readonly PauseModel _pause;
        readonly TutorialModel _tutorial;
        readonly EncounterModel _encounter;
        readonly CombatEventHub _combatEvents;
        readonly EstusModel _estus;
        readonly ISoundPlayer _sound;
        readonly CompositeDisposable _disposables = new();

        // 画面の開閉
        bool _open;
        float _timeScaleBefore = 1f;
        float _resumeTimer;          // 閉じてから時間・入力を戻すまで（実時間）
        // 開く条件
        float _idleTime;             // 何もしていない状態が続いた秒（実時間）
        readonly ProgressModel _progress;
        float _enemyCheckTimer;      // 周りの敵の調べは 0.2 秒おき
        bool _enemyNear;
        bool _chapterFinished;       // 章の聖骸を葬った＝もう祝福は選ばせない
        bool _autoSuppressed;        // あとで選ぶにした＝次に戦うまで自動では開かない
        int _lastPending;
        TutorialStep _lastTutorialStep = TutorialStep.Done;
        int _shownLevel = -1;
        readonly bool _musou;
        readonly string _chapterId;
        float _shownRatio = -1f;
        readonly List<BladeHitCandidate> _scratch = new();

        public const float AutoOpenIdleSeconds = 0.8f;
        public const float EnemyDistance = 15f;
        const float ResumeInputDelay = 0.2f;

        public PerkPresenter(PerkModel perks, IPerkSelectView view, IPerkHudView hud, IPlayerView player, PlayerModel model,
                             PlayerHealthModel health, StoryModel story, GameFlowModel gameFlow, IGameFlowView gameFlowView,
                             BossHudModel boss, LockOnModel lockOn, PauseModel pause, TutorialModel tutorial,
                             EncounterModel encounter, CombatEventHub combatEvents, EstusModel estus, ISoundPlayer sound,
                             ProgressModel progress, GruntHordeConfig crowd = null)
        {
            _progress = progress;
            _musou = crowd != null && crowd.MusouEnabled;
            _chapterId = crowd != null && crowd.MusouChapter != null ? crowd.MusouChapter.ChapterId : "";
            _perks = perks; _view = view; _hud = hud; _player = player; _model = model; _health = health; _story = story;
            _gameFlow = gameFlow; _gameFlowView = gameFlowView; _boss = boss; _lockOn = lockOn; _pause = pause; _tutorial = tutorial;
            _encounter = encounter; _combatEvents = combatEvents; _estus = estus; _sound = sound;
        }

        public void Start()
        {
            // 章で強化を使わない場面（祠・試作）は何もしない（HUD も出さない）。
            if (!_perks.Enabled) { _hud.SetVisible(false); return; }
            // 金の祝福は無双の第 1 章だけ。命火・覚醒・精鋭の無い章では、それを伸ばす共通の 5 枚も出さない（選んでも何も起きないため）。
            _perks.GoldEnabled = _musou;
            if (!_musou) foreach (int id in PerkIds.MusouOnly) _perks.Exclude(id);
            _hud.SetVisible(true);
            RefreshHud(force: true);
            _lastPending = _perks.PendingCount.CurrentValue;
            _hud.SetPending(_lastPending);
            _combatEvents.PerkTriggers.Subscribe(c => _hud.ShowPerkProc(c.PerkId, c.Title, c.Detail, c.Accent)).AddTo(_disposables);
            _combatEvents.PerkBadges.Subscribe(_hud.SetActiveBadges).AddTo(_disposables);

            // 経験値：欠片と同じ値（雑魚 1〜、兵長 15、機騎士 40、ボス 100）。
            if (_musou)
            {
                // 祠の再出撃ブリーフィングで「最初の祝福」を選んで来ていた場合はそれを即付与する。
                int preselected = _progress != null && !string.IsNullOrEmpty(_chapterId)
                    ? _progress.ConsumePendingStartingPerk(_chapterId) : 0;
                if (preselected > 0)
                {
                    var granted = _perks.GrantSpecificPerk(preselected);
                    if (granted != null) _encounter.ReportMusouNotice($"初期祝福「{granted.Name}」を携えて出撃！");
                }
                else if (_chapterId != "ch1")
                {
                    // 第 1 章は導入チュートリアルも兼ねるため開始時の祝福選択は出さず、第 2〜6 章だけ開始時に 1 回付与する。
                    _perks.GrantInitialMusouBlessing();
                }
                _encounter.Kills.Subscribe(_perks.GrantMusouBlessings).AddTo(_disposables);
                _encounter.MusouCaptainDefeated.Subscribe(_ => _perks.UpgradeNextMusouBlessing()).AddTo(_disposables);
            }
            else
                _combatEvents.EmbersGained.Subscribe(e => _perks.AddXp(e.amount)).AddTo(_disposables);
            // 拠点を制圧したらまとまった経験値＋HP 35% 回復＋灯火の雫を 1 本補充（程よい緊張感と継戦能力のバランス）。
            _encounter.BaseEvents
                .Where(e => e.Kind == BaseCampEventKind.Captured)
                .Subscribe(_ =>
                {
                    if (!_musou) _perks.AddXp(PerkRules.CampCaptureXp);
                    if (_player != null) _health.Heal(_player.DamageSettings.MaxHp * 0.35f, _player.DamageSettings);
                    _estus?.Restore(1);
                })
                .AddTo(_disposables);
            // 章の最後のボスを葬ったら、残っている祝福の機会は開かない。結果画面（GameFlow の Cleared）までの数秒に開くと、
            // 最期のひとことや結果画面・エンディングの上に重なった（2026-12-12 の通し録画で発覚）。
            _combatEvents.BossCues
                .Where(c => c.Kind == BossCueKind.Defeated && c.Final)
                .Subscribe(_ => _chapterFinished = true)
                .AddTo(_disposables);
            // 機騎士・ボスを倒したら上位の強化の機会＋HP 50% 回復＋灯火の雫を 1 本補充。
            _combatEvents.BossCues
                .Where(c => c.Kind == BossCueKind.Defeated)
                .Subscribe(_ =>
                {
                    if (!_musou) _perks.EnqueuePick(PickKind.Rare);
                    if (_player != null) _health.Heal(_player.DamageSettings.MaxHp * 0.50f, _player.DamageSettings);
                    _estus?.Restore(1);
                })
                .AddTo(_disposables);
            // チュートリアルが終わったら最初の祝福を付与し、自動で祝福選択画面を開く（無双モード含む）。
            _lastTutorialStep = _tutorial.Step.CurrentValue;
            _tutorial.Step.Subscribe(step =>
            {
                if (_lastTutorialStep != TutorialStep.Done && step == TutorialStep.Done)
                {
                    if (_musou) _perks.EnqueuePick(PickKind.Level);
                    else _perks.GrantTutorialLevel();
                }
                _lastTutorialStep = step;
            }).AddTo(_disposables);

            _perks.LevelUps.Subscribe(lv =>
            {
                _hud.PlayLevelUp(lv);
                _sound.Play(SoundId.TreasureOpen, Vector3.zero); // レベルが上がった音（宝箱の音を流用）
                _combatEvents.PublishGameCue(GameCue.LevelUp);   // 画面の祝福フラッシュ・振動・祝福チャイム
            }).AddTo(_disposables);
            _perks.PerkChanged.Subscribe(OnPerkChanged).AddTo(_disposables);

            // 特殊攻撃のカード：選んだ瞬間に △ の組を入れ替える。つづきから（保存済み）の分も今入れる。
            _perks.SpecialSetChanged.Subscribe(ApplySpecialSet).AddTo(_disposables);
            if (!string.IsNullOrEmpty(_perks.CurrentSpecialSetId)) ApplySpecialSet(_perks.CurrentSpecialSetId);

            // 画面の操作。
            _view.Chosen.Subscribe(OnChosen).AddTo(_disposables);
            _view.RerollRequested.Subscribe(_ => OnReroll()).AddTo(_disposables);
            _view.CancelRequested.Subscribe(_ => Close(suppressAuto: true)).AddTo(_disposables);
            _view.Feedback.Subscribe(f => _sound.Play(f switch
            {
                MenuFeedback.Move => SoundId.UiMove,
                MenuFeedback.Back => SoundId.UiBack,
                _ => SoundId.UiConfirm,
            }, Vector3.zero)).AddTo(_disposables);
        }

        public void Tick()
        {
            if (!_perks.Enabled) return;
            float udt = Time.unscaledDeltaTime;

            RefreshHud(force: false);

            // 閉じた後の待ち：時間と入力を戻す。
            if (_resumeTimer > 0f)
            {
                _resumeTimer -= udt;
                if (_resumeTimer <= 0f)
                {
                    Time.timeScale = _timeScaleBefore > 0f ? _timeScaleBefore : 1f;
                    _player.SetGameplayInput(true);
                }
                return;
            }
            if (_open) return; // 開いている間の操作は View のイベントで進む

            int pending = _perks.PendingCount.CurrentValue;
            if (pending > _lastPending) { _autoSuppressed = false; _idleTime = 0f; } // 新しく選べるようになったら順次すぐ開く
            _lastPending = pending;
            if (pending <= 0) { _idleTime = 0f; return; }

            if (!CanOpenNow()) { _idleTime = 0f; return; }
            _idleTime += udt;

            // 祝福はすべて即時自動オープンに統一（↑ / B の手動オープンは廃止）。
            if (!_autoSuppressed && _idleTime >= 0.25f) Open();
        }

        // ---------------------------------------------------------------- 開く条件

        /// <summary>画面を開いてよい状況か（物語・演出・倒れている間・クリア・一時停止・ボス戦・時間が止まっている間は不可）。</summary>
        bool CanOpenNow() =>
            _story.PlayReady.CurrentValue && !_story.InPrologue.CurrentValue
            && !_health.IsDead.CurrentValue && !_gameFlow.Cleared && !_chapterFinished
            && !_pause.IsPaused.CurrentValue && Time.timeScale > 0.5f
            && !_boss.Visible.CurrentValue;

        /// <summary>何もしていないか（攻撃・回避・スキル・ガード・空中・被弾・決まった動作の最中でない）。</summary>
        bool IsIdle() =>
            _model.AttackStep.CurrentValue == 0 && _model.EvadeDir.CurrentValue == 0 && _model.SkillIndex.CurrentValue == 0
            && _model.HitReactDir.CurrentValue == 0 && !_model.IsGuarding.CurrentValue
            && _model.AirAction.CurrentValue == PlayerAirAction.None && _model.ScriptedAction == PlayerScriptedAction.None
            && _player.IsGrounded;

        /// <summary>周り 15m に敵（食らい判定の持ち主）がいるか。訓練用の木人（EnemyPresenter）は戦いではないので数えない。</summary>
        bool EnemyNearby()
        {
            _player.GatherTargets(_player.CharacterPosition + Vector3.up, EnemyDistance, crowdOnly: false, _scratch);
            foreach (var c in _scratch)
            {
                if (c.Target is TinkerTinker.Enemy.EnemyPresenter || c.Target is IBreakableProp) continue;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- 開く・選ぶ・閉じる

        void Open()
        {
            var offer = _perks.CurrentOffer();
            if (offer.Count == 0)
            {
                // 出せる強化が無い（全部最大など）。機会を捨てて、溜まり続けないようにする。
                _perks.DiscardPending();
                return;
            }
            _open = true;
            _idleTime = 0f;
            _timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            _player.SetGameplayInput(false);
            _sound.Play(SoundId.UiPause, Vector3.zero);
            _view.Show(BuildData());
        }

        void Close(bool suppressAuto)
        {
            if (!_open) return;
            _open = false;
            if (suppressAuto) _autoSuppressed = true;
            _view.Hide();
            _sound.Play(SoundId.UiUnpause, Vector3.zero);
            _resumeTimer = ResumeInputDelay;
        }

        void OnChosen(int index)
        {
            if (!_open || !_perks.Choose(index)) return;
            _sound.Play(SoundId.TreasureOpen, Vector3.zero);
            TryShowBuildTip();
            if (_perks.PendingCount.CurrentValue > 0 && _perks.CurrentOffer().Count > 0) _view.Refresh(BuildData()); // 続けて選べる
            else Close(suppressAuto: false);
        }

        /// <summary>
        /// 初めて強化を選んだ時だけ、ビルドと共鳴の仕組みを 1 行で知らせる（セーブのスイッチで 2 回目以降は出さない）。
        /// 【なぜ知らせか】チュートリアルの段階にすると流れが長くなるため。選んだ直後が一番「次も同じ色を選ぶ」動機になる。
        /// 画面は選択画面（時間停止中）の上に出るので、閉じた後も読めるよう通常の知らせ（実時間）で出す。
        /// </summary>
        void TryShowBuildTip()
        {
            if (_progress == null || _progress.IsSwitchOn(BuildTipKey)) return;
            _progress.SetSwitch(BuildTipKey, true);
            _gameFlowView.ShowNotice(MenuTexts.BuildTip, new Color(0.31f, 0.89f, 0.93f));
        }

        const string BuildTipKey = "tips:build";

        void OnReroll()
        {
            if (!_open) return;
            if (_perks.Reroll()) { _sound.Play(SoundId.UiConfirm, Vector3.zero); _view.Refresh(BuildData()); }
            else _sound.Play(SoundId.UiBack, Vector3.zero);
        }

        /// <summary>
        /// △ の特殊攻撃の組を差し替える（PlayerModel.SpecialSet）。組の番号が未知なら初期の組のまま。
        /// 【なぜ Presenter か】強化（Perks）が主人公の状態を直接持たないための橋。差し替えは次の △ から効く（出している最中の技は終わるまで元のまま）。
        /// </summary>
        void ApplySpecialSet(string setId)
        {
            var set = SpecialSets.Find(setId);
            if (set != null) _model.SpecialSet = set;
        }

        /// <summary>強化を選んだ直後に、すぐ反映が要る物（回復薬の本数）を足し、HP の印を作り直す。</summary>
        void OnPerkChanged(int id)
        {
            // 系統の数が変わったら HUD の印も（RefreshHud(force) が下で呼ばれる）。
            if (id == PerkIds.SpareEstus)
            {
                int lv = _perks.LevelOf(id);
                _estus.Grow(PerkEffects.ExtraEstus(lv) - PerkEffects.ExtraEstus(lv - 1));
            }
            RefreshHud(force: true);
        }

        // ---------------------------------------------------------------- 表示用のデータ

        PerkSelectData BuildData()
        {
            var offer = _perks.CurrentOffer();
            var cards = new PerkCardData[offer.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                var d = offer[i].Definition;
                cards[i] = new PerkCardData(d.Family, d.Name, offer[i].NewLevel, offer[i].IsUpgrade, d.IsSpecialSet,
                                            d.TextFor(offer[i].NewLevel), d.IsGold ? "" : BuildHint(d, offer[i].IsUpgrade), d.IsGold);
            }
            var owned = new List<(PerkFamily, string, int)>();
            var forGroups = new List<(PerkFamily, string, int, bool)>();
            foreach (var (def, level) in _perks.Owned())
            {
                owned.Add((def.Family, def.Name, level));
                forGroups.Add((def.Family, def.Name, level, def.IsSpecialSet));
            }
            // 系統ごとにまとめて並べる（画面の下の一覧）。
            owned = new List<(PerkFamily, string, int)>(System.Linq.Enumerable.OrderBy(owned, o => (int)o.Item1)); // OrderBy は安定＝同じ系統の中は手に入れた順のまま
            return new PerkSelectData
            {
                Level = _musou ? _perks.MusouBlessingLevel : _perks.Level.CurrentValue,
                RemainingAfter = Mathf.Max(0, _perks.PendingCount.CurrentValue - 1) + _perks.ExtraPicksInOffer, // 双つ選びのおまけの 1 枚も数える
                Rerolls = _perks.Rerolls.CurrentValue,
                Cards = cards,
                Owned = owned.ToArray(),
                // 系統ごとにまとめた受けた祝福（チップと一覧パネルが使う。数え方は BuildState と同じ式）。
                Groups = BlessingGroups.Build(forGroups).ToArray(),
            };
        }

        /// <summary>
        /// カードの下の一行：この系統が何枚目になるか（共鳴・極みに届く枚数なら、それも）。共通のカードと、段階を上げるだけのカード（枚数は変わらない）は空。
        /// </summary>
        string BuildHint(PerkDefinition d, bool isUpgrade)
        {
            if (!PerkFamilies.IsBuild(d.Family) || isUpgrade) return "";
            int next = _perks.Build.CurrentValue.Count(d.Family) + 1;
            string tail = next == BuildStates.ResonanceCount ? "\n共鳴：剣閃の色が変わる"
                        : next == BuildStates.MasteryCount ? "\n大共鳴：体に光がまとう" : "";
            return $"◇ {PerkFamilies.Japanese(d.Family)} {next} 枚目{tail}";
        }

        void RefreshHud(bool force)
        {
            int level = _musou ? _perks.MusouBlessingLevel : _perks.Level.CurrentValue;
            float ratio = _musou ? MusouRunRules.BlessingProgress(_encounter.Kills.CurrentValue) : _perks.XpRatio;
            if (force || level != _shownLevel || !Mathf.Approximately(ratio, _shownRatio))
            {
                _shownLevel = level;
                _shownRatio = ratio;
                _hud.SetExperience(level, ratio);
            }
            if (force)
            {
                var owned = new List<(PerkFamily, int, bool)>();
                foreach (var (def, lv) in _perks.Owned()) owned.Add((def.Family, lv, def.IsSpecialSet));
                _hud.SetOwned(owned, _perks.Build.CurrentValue);
            }
            int pending = _perks.PendingCount.CurrentValue;
            if (force || pending != _hudPending) { _hudPending = pending; _hud.SetPending(pending); }
        }

        int _hudPending = -1;

        public void Dispose()
        {
            _disposables.Dispose();
            // 開いたまま・戻す待ちのままシーンを離れても、時間を止めたままにしない。
            if ((_open || _resumeTimer > 0f) && Time.timeScale == 0f) Time.timeScale = 1f;
        }
    }
}

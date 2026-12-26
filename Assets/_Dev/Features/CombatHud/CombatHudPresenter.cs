using System;
using R3;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// HP の数値（PlayerHealthModel / BossHudModel）を購読して、HUD の View へ割合として流すだけの Presenter。
    /// 数値が変わった時だけ描き直す（毎フレームは何もしない）。
    /// </summary>
    public sealed class CombatHudPresenter : IStartable, ITickable, IDisposable
    {
        readonly PlayerHealthModel _playerHealth;
        readonly IPlayerView _playerView;
        readonly BossHudModel _boss;
        readonly ICombatHudView _view;
        readonly EncounterModel _encounter;
        readonly PlayerResourceModel _resources;
        readonly ComboCounterModel _combo;
        readonly TinkerTinker.Combat.CombatEventHub _combatEvents;
        readonly CompositeDisposable _disposables = new();

        readonly string _allCapturedText;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        bool _specialHintArmed;
        int _specialBarsShown;
        readonly bool _musou;
        readonly TinkerTinker.LifeFlame.LifeFlameModel _lifeFlame;

        const int SpecialHintTimes = 3; // 「△ 長押し」の案内を出す回数（最初の数回だけ）

        public CombatHudPresenter(PlayerHealthModel playerHealth, IPlayerView playerView, BossHudModel boss, ICombatHudView view,
                                  EncounterModel encounter, PlayerResourceModel resources, ComboCounterModel combo,
                                  TinkerTinker.Combat.CombatEventHub combatEvents, TinkerTinker.Story.StageConfig stage,
                                  TinkerTinker.Travel.ProgressModel progress = null, TinkerTinker.Grunt.GruntHordeConfig crowd = null,
                                  TinkerTinker.LifeFlame.LifeFlameModel lifeFlame = null)
        {
            _lifeFlame = lifeFlame;
            _progress = progress;
            _musou = crowd != null && crowd.MusouEnabled;
            _allCapturedText = stage != null && stage.Stage != null ? stage.Stage.AllBasesCapturedText : null;
            _combo = combo;
            _combatEvents = combatEvents;
            _resources = resources;
            _encounter = encounter;
            _playerHealth = playerHealth;
            _playerView = playerView;
            _boss = boss;
            _view = view;
        }

        public void Start()
        {
            // プレイヤー HP：最大値は設定から取り、割合にして渡す（View は最大値を知らなくてよい）。
            _playerHealth.Hp
                .Subscribe(hp =>
                {
                    float max = Mathf.Max(1f, _playerView.DamageSettings.MaxHp);
                    _view.SetPlayerHp(hp / max);
                })
                .AddTo(_disposables);

            // 命火：HP バーを燃える炎に。乱れの数と低火で炎を熱く（緋へ）する。
            if (_musou && _lifeFlame != null)
            {
                _view.SetFlameMode(true);
                // 色の熱さ：量で琥珀→橙→緋へ少しずつ、乱れ 3 段からさらに赤く（式と根拠は LifeFlameRules.FlameHeat）。
                // 小さな量の変化で毎回書かないよう 0.02 刻みに丸めてから DistinctUntilChanged に通す。
                _lifeFlame.Unrest.CombineLatest(_lifeFlame.Flame, (u, f) =>
                        Mathf.Round(TinkerTinker.LifeFlame.LifeFlameRules.FlameHeat(f, u) * 50f) / 50f)
                    .DistinctUntilChanged()
                    .Subscribe(_view.SetFlameHeat)
                    .AddTo(_disposables);
                _lifeFlame.Unrest.Subscribe(_view.SetUnrest).AddTo(_disposables);
            }

            // ボスバー：表示・名前・HP をそれぞれ反映。
            _boss.Visible.Subscribe(_view.SetBossVisible).AddTo(_disposables);
            _boss.BossName.Subscribe(_view.SetBossName).AddTo(_disposables);
            _boss.Epithet.Subscribe(_view.SetBossEpithet).AddTo(_disposables);
            _boss.HpRatio.Subscribe(_view.SetBossHp).AddTo(_disposables);
            _boss.PoiseRatio.Subscribe(_view.SetBossPoise).AddTo(_disposables);

            // 撃破数（雑魚の群れが数える）。
            // 群れとの戦いが始まるまで（初期エリアにいる間）は出さない。
            if (_musou)
            {
                _combo.UseMusouWindow();
                _combatEvents.PlayerDamaged.Where(hit => hit.Damage > 0f)
                    .Subscribe(_ => _combo.BreakCombo()).AddTo(_disposables);
                // エリア制（2026-12-05）：目標の文と「エリア 2　残り 37」の表示。撃破数・エリアの版・使徒の撃破のどれが変わっても描き直す。
                _encounter.Kills.CombineLatest(_encounter.Engaged, _encounter.BossUnlocked, _encounter.MusouAreaVersion,
                    (kills, active, unlocked, _) => !active ? null : MusouObjectiveText(kills, unlocked))
                    .DistinctUntilChanged().Subscribe(_view.SetObjective).AddTo(_disposables);
                _encounter.Kills
                    .CombineLatest(_encounter.Engaged, _encounter.MusouAreaVersion,
                        (kills, engaged, _) => engaged ? kills : -1)
                    .Subscribe(kills =>
                    {
                        _view.SetMusouProgress(kills, kills < 0 ? null : MusouAreaLabel(kills));
                        if (kills >= 0) { var a = MusouAreaParts(kills); _view.SetMusouArea(a.area, a.number, a.suffix); }
                    })
                    .AddTo(_disposables);
                _combatEvents.MusouDefeated
                    // 覚醒中の撃破ではゲージを溜めない。覚醒 1 回で 100 体以上倒せるため、溜めると覚醒中に満タンへ戻り、
                    // 切れ目なく覚醒し続けてしまった（2026-12-05 計測：42〜130 秒の間ほぼ覚醒のまま）。
                    .Subscribe(count => _resources.AddMusou(TinkerTinker.Grunt.MusouRunRules.GaugeFromKills(count, _encounter.Awakening.Active),
                        _playerView.ResourceSettings))
                    .AddTo(_disposables);
                _encounter.Kills.Pairwise().Subscribe(kills =>
                {
                    if (!DamagePopupStyle.TryKillMilestone(kills.Previous, kills.Current, out _, musou: true)) return;
                    _resources.AddMusou(12f, _playerView.ResourceSettings);
                    _combatEvents.PublishGameCue(TinkerTinker.Combat.GameCue.MusouMilestone);
                }).AddTo(_disposables);
            }
            _encounter.Kills
                .CombineLatest(_encounter.QuotaProperty, _encounter.Engaged, (kills, quota, engaged) => (kills, quota: engaged ? quota : 0))
                .Where(_ => !_musou && _encounter.BasesTotal.CurrentValue == 0) // 拠点があるシーンは下の「拠点の制圧状況」を出す
                .Subscribe(x => _view.SetKills(x.kills, x.quota))
                .AddTo(_disposables);

            // 拠点の制圧状況（拠点があるシーン。無双エリア制では上の購読に一本化し二重上書きを防ぐ）。
            _encounter.BasesVersion
                .CombineLatest(_encounter.Engaged, _encounter.MusouObjective, (_, engaged, objective) => (engaged, objective))
                .Where(_ => !_musou && _encounter.BasesTotal.CurrentValue > 0)
                .Subscribe(state =>
                {
                    string text = state.engaged ? BaseObjectiveText.Build(_encounter.Bases, _allCapturedText) : null;
                    if (_musou && state.engaged)
                        text = MusouObjectiveText(_encounter.Kills.CurrentValue, _encounter.BossUnlocked.CurrentValue);
                    if (state.engaged && !string.IsNullOrEmpty(state.objective))
                        text = string.IsNullOrEmpty(text) ? state.objective : text + "\n" + state.objective;
                    _view.SetObjective(text);
                })
                .AddTo(_disposables);

            // 気力と無双ゲージ（最大値は設定から取って割合で渡す）。
            _resources.Spirit
                .Subscribe(v => _view.SetSpirit(v / Mathf.Max(1f, _playerView.ResourceSettings.MaxSpirit)))
                .AddTo(_disposables);
            _resources.Musou
                .Subscribe(v => _view.SetMusou(v / Mathf.Max(1f, _playerView.ResourceSettings.MaxMusou)))
                .AddTo(_disposables);

            // 特殊ゲージ（菱形）。本数と端数を渡す。最初の数回、1 本溜まった時だけ「△ 長押し」の案内を出す（使えば消える）。
            _resources.Special
                .Subscribe(_ => PushSpecial())
                .AddTo(_disposables);
            _resources.SpecialBarReached
                .Subscribe(_ => ArmSpecialHint())
                .AddTo(_disposables);

            // 連続ヒット数：攻撃が 1 体に当たるたびに数える（1 振りで 5 体斬れば 5 ヒット）。
            _combatEvents.PlayerHitLanded.Subscribe(_ => _combo.OnHit()).AddTo(_disposables);
            _combo.Count.Subscribe(_view.SetCombo).AddTo(_disposables);
            _combo.Milestones.Subscribe(_view.PlayComboMilestone).AddTo(_disposables);
        }

        /// <summary>特殊ゲージの表示を更新する。本数が減った（強化特殊攻撃を使った）らもう案内は要らない。</summary>
        void PushSpecial()
        {
            var s = _playerView.ResourceSettings;
            int bars = _resources.SpecialBars(s);
            int max = _resources.SpecialMaxBarCount(s);
            if (bars < _specialBarsShown) _specialHintArmed = false;
            _specialBarsShown = bars;
            float partial = bars >= max ? 0f : Mathf.Repeat(_resources.Special.CurrentValue, s.BarSize) / s.BarSize;
            _view.SetSpecial(bars, max, partial, _specialHintArmed);
        }

        /// <summary>本数が増えた時。案内の回数が残っていれば 1 回ぶん数えて案内を出す（セーブの switch に回数を残す）。</summary>
        void ArmSpecialHint()
        {
            if (_progress != null)
            {
                for (int i = 1; i <= SpecialHintTimes; i++)
                {
                    string key = "tips:special_hint:" + i;
                    if (_progress.IsSwitchOn(key)) continue;
                    _progress.SetSwitch(key, true);
                    _specialHintArmed = true;
                    break;
                }
            }
            PushSpecial();
        }

        public void Tick()
        {
            _combo.Tick(Time.deltaTime);
            _view.SetComboTimer(_combo.RemainingRatio);
        }

        /// <summary>無双の目標の文（エリア制）。エリアを制圧し終わるまでは絶対に「聖骸への道」を出さない。</summary>
        string MusouObjectiveText(int kills, bool apostleDefeated)
        {
            var area = _encounter.MusouArea;
            if (area.Area < area.AreaCount)
            {
                if (!area.AreaCleared) return "敵を倒して道を開け";
                return area.Area + 1 >= area.AreaCount ? "使徒の広場へ進め" : "次のエリアへ進め";
            }
            return apostleDefeated ? "聖骸への道が開いた" : "使徒を倒せ";
        }

        /// <summary>撃破の小さな表示の文（「エリア 2　残り 37」）。</summary>
        string MusouAreaLabel(int kills)
        {
            var area = _encounter.MusouArea;
            if (area.Area >= area.BossArea)
                return _encounter.BossUnlocked.CurrentValue ? "聖骸" : "使徒";
            if (area.AreaCleared) return $"エリア {area.Area + 1}　制圧";
            return $"エリア {area.Area + 1}　残り {area.Remaining(kills)}";
        }

        /// <summary>右上の石板の 3 つの部分（上の行・大きな数字・数字の後ろ）。数字が無い時は後ろの文字を大きく出す。</summary>
        (string area, string number, string suffix) MusouAreaParts(int kills)
        {
            var area = _encounter.MusouArea;
            int count = area.AreaCount;
            if (area.Area >= area.BossArea)
                return _encounter.BossUnlocked.CurrentValue ? ("聖骸への道", "", "聖骸") : ("使徒の広場", "", "使徒");
            string line = $"エリア {area.Area + 1} ／ {count}";
            if (area.AreaCleared) return (line, "", "制圧");
            return (line, area.Remaining(kills).ToString(), "体 残り");
        }

        public void Dispose() => _disposables.Dispose();
    }
}

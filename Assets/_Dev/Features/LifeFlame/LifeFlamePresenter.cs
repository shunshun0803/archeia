using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatHud;
using TinkerTinker.Grunt;
using TinkerTinker.LockOn;
using TinkerTinker.PlayerController;
using TinkerTinker.Perks;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.LifeFlame
{
    /// <summary>
    /// 命火（いのちび）をゲームへつなぐ Presenter（無双の第 1 章だけ。仕様：Docs/Notes/LifeFlame.md の 1〜4 節）。
    ///
    /// 【責務】
    ///   ・LifeFlameModel（ルール）と PlayerHealthModel（全章共通の HP）を毎フレーム書き写し合う。
    ///   ・燃えない時（目覚めの演出中・覚醒中・エリアの間の静けさ・近くに敵がいない）を判断して Model に渡す。
    ///   ・被弾 → 乱れ、撃破 → 熾火フィーバーの段に応じて戻る、熾火高鳴 → 乱れが鎮まる、をつなぐ。
    ///   ・種火を落とす（撃破の間隔・隊長・エリアの入口・ボスの節目）、拾ったら Model へ。
    ///
    /// 【なぜ HP を消さずに書き写すか】死亡・復活・HUD・強化（狂戦士の HP 払い・祓いの回復・しぶとさ）は全部 HP を見ている。
    ///   命火のために全部を作り直すより、「HP の量は命火が決める」とだけ決めて、ほかは今まで通り HP を見せる方が壊れにくい。
    ///   向き：毎フレーム、①前のフレームから HP が外で変わった分（被弾の削り・強化の回復）を命火へ足し、
    ///   ②命火を燃やし、③命火の量を HP へ書く。差で足すので、同じフレームの撃破の戻りや種火が消えない。
    ///
    /// 【被弾の削り】HP 側の PlayerHealthModel.DamageScale に【被弾の削り倍率】を入れる（減らす前に掛けないと、元の量で死亡判定が走る）。
    ///   乱れは PlayerDamaged（まともに食らった時だけ流れる。ガードで受けた時は流れない＝守れば乱れない）で 1 つ積む。
    /// </summary>
    public sealed class LifeFlamePresenter : IStartable, ITickable, IDisposable
    {
        readonly LifeFlameModel _flame;
        readonly PlayerHealthModel _health;
        readonly IPlayerView _view;
        readonly CombatEventHub _events;
        readonly EncounterModel _encounter;
        readonly ComboCounterModel _combo;
        readonly IEmberField _embers;
        readonly TinkerTinker.Story.StoryModel _story;
        readonly TinkerTinker.Perks.PerkModel _perks;
        readonly PlayerResourceModel _resources;
        readonly TinkerTinker.Tutorial.TutorialModel _tutorial;
        readonly MusouChapterConfig _chapter;
        readonly bool _enabled;
        readonly CompositeDisposable _disposables = new();

        float _lastHp;          // 前のフレームに HP へ書いた量（外で変わった分を見分ける）
        int _lastTier;          // 前に見た熾火フィーバーの段（上がった瞬間を拾う）
        int _lastChanceSerial;  // 燃え尽きぬ者で立ち上がった回数（増えた瞬間を拾う）
        int _lastArea = -1;     // 前に見たエリア（入った瞬間に大きな種火）
        int _lastClearedAreas;  // 制圧済みエリア数（増えた瞬間に残火ボーナス）
        float _lastCounterEmberTime = float.NegativeInfinity; // パリィ報酬のクールダウン
        float _lastDodgeCalmTime = float.NegativeInfinity;    // 回避成功の命火鎮静クールダウン
        bool _ch4RoadEmberDropped; // 第 4 章：中ボス→祭壇の長い道中で大きな種火を 1 回だけ落とす
        Vector3 _lastKillPos;   // 最後に倒した敵の位置（小さな種火はそこへ落とす）
        bool _enemyNear;        // 【燃えない距離】の中に敵がいるか（間引いて調べる）
        UnrestAura _aura;       // 乱れの足元の炎のまとい（無双の時だけ作る）
        float _nearTimer;

        /// <summary>近くの敵を調べる間隔（秒）。毎フレームの物理検索は要らない（燃えるかどうかが 0.25 秒遅れても分からない）。</summary>
        const float NearCheckInterval = 0.25f;
        /// <summary>入口の大きな種火を、プレイヤーの前方どれだけ先に置くか（m）。足元だと気づかずに吸い寄せてしまう＝落ちたのが見えるように。</summary>
        const float EntranceEmberAhead = 6f;
        /// <summary>ボスの節目の大きな種火を、ボスからプレイヤー側へどれだけ寄せて置くか（m）。ボスの足元は踏み込みにくい。</summary>
        const float BossEmberTowardPlayer = 4f;

        static readonly Collider[] Near = new Collider[16];
        static int _hurtboxMask;

        public LifeFlamePresenter(LifeFlameModel flame, PlayerHealthModel health, IPlayerView view, CombatEventHub events,
                                  EncounterModel encounter, ComboCounterModel combo, IEmberField embers,
                                  TinkerTinker.Story.StoryModel story, TinkerTinker.Perks.PerkModel perks,
                                  GruntHordeConfig crowd = null, PlayerResourceModel resources = null,
                                  TinkerTinker.Tutorial.TutorialModel tutorial = null)
        {
            _flame = flame;
            _health = health;
            _view = view;
            _events = events;
            _encounter = encounter;
            _combo = combo;
            _embers = embers;
            _story = story;
            _perks = perks;
            _resources = resources;
            _tutorial = tutorial;
            _chapter = crowd != null ? crowd.MusouChapter : null;
            // 命火は無双が有効な章だけ（未対応の章・試験用のシーンは今まで通りの HP）。
            _enabled = crowd != null && crowd.MusouEnabled;
        }

        /// <summary>今、命火が動いているか（HUD・画面の演出が見る）。</summary>
        public bool Enabled => _enabled;

        public void Start()
        {
            if (!_enabled) return;
            if (_hurtboxMask == 0) _hurtboxMask = LayerMask.GetMask("Hurtbox");

            _health.DamageScale = LifeFlameRules.HitChipScale;
            // 金の祝福「燃え尽きぬ者」：倒れる瞬間に 1 度だけ立ち上がる（被弾でも、時間で燃え尽きても）。
            if (_perks != null) _health.LastChanceCheck = _perks.TryConsumeRebirth;
            _lastChanceSerial = _health.LastChanceSerial;
            _perks?.Exclude(TinkerTinker.Perks.PerkIds.SpareEstus); // 回復薬が無いので「予備の回復薬」は出さない
            // 勝鬨（Triumph）は無双向けにリメイク済み（エリア制圧・精鋭撃破で命火回復＋覚醒ゲージ上昇）のため除外しない。
            // 章ごとの祝福系統絞り（MusouChapterConfig に設定された 4 系統＋共通。未設定時のみ第 1 章既定）。
            var families = _chapter != null && _chapter.AllowedFamilies.Count > 0
                ? (System.Collections.Generic.IReadOnlyCollection<TinkerTinker.Perks.PerkFamily>)_chapter.AllowedFamilies
                : TinkerTinker.Perks.ChapterBuilds.Chapter1;
            _perks?.RestrictFamilies(families);
            _flame.Reset();
            _flame.ResetRunStats();
            _lastClearedAreas = _encounter.MusouArea.Cleared;
            _lastHp = _health.Hp.CurrentValue;
            _aura = new UnrestAura();

            // 被弾（まともに食らった時だけ）→ 乱れ。削りは HP 側で済んでいる（Tick で差として命火へ写る）ので 0 を渡す。
            _events.PlayerDamaged.Where(h => h.Damage > 0f).Subscribe(_ => _flame.OnHit(0f)).AddTo(_disposables);

            // パリィ成功：腕前のご褒美として命火を直接回復し、覚醒ゲージを大きく伸ばす。
            _events.PlayerParried.Subscribe(_ => TryApplyParryReward()).AddTo(_disposables);
            // 回避成功（攻撃のすり抜け）：命火の減少速度（乱れ）を鎮め、命火も少し回復する（ボス戦での持久力を確保）。
            _events.PlayerDodged.Subscribe(_ => TryApplyDodgeCalm()).AddTo(_disposables);
            // 祝福の大発動（Major=true）：中央の命火フィードバック帯へも大きく表示する。
            _events.PerkTriggers.Where(c => c.Major).Subscribe(c =>
            {
                string msg = string.IsNullOrEmpty(c.Detail) ? c.Title : $"{c.Title}　{c.Detail}";
                _flame.PublishFeedback(msg, c.Accent, large: true);
            }).AddTo(_disposables);

            // 撃破 → 今の熾火フィーバーの段に応じて戻る。数えて間隔に達したら小さな種火（倒した所へ）。
            _events.EnemyDefeated.Subscribe(pos =>
            {
                _lastKillPos = pos;
                _flame.OnKill(_combo.FeverTier, RefillScale() * LifeFlameRules.KillRefillScale(_encounter.Awakening.Active)); // 覚醒中は戻らない（LifeFlameRules）
                // 金の祝福「不滅の覚醒」：覚醒中に敵を倒すたびに 0.25 秒延長（最大 +8 秒）。
                if (_encounter.Awakening.Active && _perks != null && _perks.Enabled && _perks.LevelOf(PerkIds.GoldEndlessAwakening) > 0)
                {
                    _encounter.Awakening.AddKills(1, extraPerKill: 0.25f, extraMax: 8f);
                    _events.PublishPerkTrigger(new PerkTriggerCue(PerkIds.GoldEndlessAwakening, "不滅の覚醒", "覚醒延長 +0.25s", new Color(1f, 0.84f, 0.28f, 1f)));
                }
            }).AddTo(_disposables);
            _flame.SmallEmberDropped.Subscribe(_ => _embers.Drop(_lastKillPos, large: false)).AddTo(_disposables);

            // 熾火フィーバーの段が上がった瞬間（熾火高鳴で乱れが 1 つ鎮まる）。連撃が切れたら 0 に戻って、また上がれば鎮まる。
            _combo.Count.Subscribe(c =>
            {
                int tier = EmberFeverRules.TierOf(c * _combo.FeverHitsScale);
                if (tier > _lastTier) _flame.OnFeverTierReached(tier);
                _lastTier = tier;
            }).AddTo(_disposables);

            // 大きな種火：隊長の撃破（位置が来ないのでプレイヤーの少し前）・ボスの節目（体勢崩し・第 2 形態・部位破壊）。
            _encounter.MusouCaptainDefeated.Subscribe(_ =>
            {
                _embers.Drop(Ahead(3f), large: true);
                TryApplyTriumph("勝鬨！");
            }).AddTo(_disposables);
            _events.BossCues.Where(c => c.Kind == BossCueKind.Knockdown || c.Kind == BossCueKind.PhaseShift)
                .Subscribe(c =>
                {
                    _embers.Drop(TowardPlayer(c.Position), large: true);
                    if (c.Kind == BossCueKind.Knockdown && _perks != null && _perks.Enabled)
                    {
                        float heal = PerkEffects.StaggerCrusherHealRatio(_perks.LevelOf(PerkIds.StaggerCrusher));
                        if (heal > 0f && !_flame.IsBurnedOut)
                        {
                            _flame.Adjust(heal);
                            _flame.PublishFeedback($"体幹砕き！　命火 +{Mathf.RoundToInt(heal * 100f)}%", new Color(1f, 0.85f, 0.35f, 1f));
                        }
                    }
                }).AddTo(_disposables);
            _events.EnemyCues.Where(c => c.Kind == EnemyCueKind.PartBroken)
                .Subscribe(c => _embers.Drop(TowardPlayer(c.Position), large: true)).AddTo(_disposables);

            // 倒れた → 種火を片付ける。復活（HP が満タンに戻って生き返る）→ 命火も満タン・乱れゼロ。
            _health.IsDead.Subscribe(dead =>
            {
                if (dead) { _embers.Clear(); return; }
                _flame.Reset();
                _lastHp = _health.Hp.CurrentValue;
                _lastTier = _combo.FeverTier;
            }).AddTo(_disposables);

            // 拾った（true＝大きな種火）。共通祝福「熾火返し」の倍率を掛ける。
            _embers.Picked.Subscribe(large =>
            {
                float scale = _perks != null && _perks.Enabled ? PerkEffects.EmberBurstScale(_perks.LevelOf(PerkIds.EmberBurst)) : 1f;
                if (large) _flame.PickLargeEmber(scale);
                else _flame.PickSmallEmber(scale);
            }).AddTo(_disposables);
        }

        public void Tick()
        {
            if (!_enabled) return;
            float dt = Time.deltaTime; // 一時停止（timeScale 0）の間は 0＝燃えない
            var s = _view.DamageSettings;
            float max = Mathf.Max(1f, s.MaxHp);
            float hp = _health.Hp.CurrentValue;

            bool dead = _health.IsDead.CurrentValue;
            _aura?.Tick(_view.CharacterPosition, _flame.Unrest.CurrentValue, dead || (_story != null && _story.Movie.CurrentValue != TinkerTinker.Story.StoryMovie.None)); // ムービー中は出さない
            if (dead)
            {
                _lastHp = hp;
                return;
            }

            // ⓪ 燃え尽きぬ者（フェニックス）で立ち上がった：命火を満タン・乱れゼロに戻し、発動したことが一目で分かる通知を出す。
            if (_health.LastChanceSerial != _lastChanceSerial)
            {
                _lastChanceSerial = _health.LastChanceSerial;
                _flame.Reset();
                _health.SetFromFlame(max, s);
                _lastHp = _health.Hp.CurrentValue;
                _flame.PublishFeedback("不死鳥の奇跡！　命火が再び燃え上がる", new Color(1f, 0.72f, 0.25f, 1f), large: true);
                _encounter.ReportMusouNotice("不死鳥の奇跡が発動した！");
                return;
            }

            // ① 外で変わった分（被弾の削り・強化の回復・HP 払い）を命火へ足す。
            float delta = hp - _lastHp;
            if (Mathf.Abs(delta) > 1e-4f) _flame.Adjust(delta / max);

            // ② 燃やす。
            _nearTimer -= dt;
            if (_nearTimer <= 0f)
            {
                _nearTimer = NearCheckInterval;
                _enemyNear = EnemyWithin(_view.CharacterPosition, LifeFlameRules.IdleRadius);
            }
            _flame.Tick(dt * BurnScale(), Burning());
            _embers.MagnetScale = _perks != null && _perks.Enabled ? PerkEffects.EmberMagnetScale(_perks.LevelOf(PerkIds.EmberMagnet)) : 1f;

            // ③ 命火の量を HP へ書く（0 なら燃え尽き＝死亡）。
            float target = _flame.Flame.CurrentValue * max;
            if (Mathf.Abs(target - hp) > 1e-4f) _health.SetFromFlame(target, s);
            _lastHp = _health.Hp.CurrentValue;

            // 種火の吸い寄せ・寿命・拾った判定。
            _embers.Tick(_view.CharacterPosition, dt);

            // エリア制圧の瞬間：残っていた命火に応じた「残火ボーナス」を必殺ゲージへ還元し、分かりやすく通知する。
            int cleared = _encounter.MusouArea.Cleared;
            if (cleared > _lastClearedAreas)
            {
                _lastClearedAreas = cleared;
                float bonus = LifeFlameRules.ResidualFlameBonus(_flame.Flame.CurrentValue);
                if (bonus >= 1f)
                {
                    if (_resources != null) _resources.AddMusou(bonus, _view.ResourceSettings);
                    int pct = Mathf.RoundToInt(bonus / Mathf.Max(1f, _view.ResourceSettings.MaxMusou) * 100f);
                    _flame.PublishFeedback($"残火ボーナス！　覚醒ゲージ +{pct}%", new Color(1f, 0.88f, 0.36f, 1f), large: true);
                }
                TryApplyTriumph("勝鬨！");
            }

            // エリアに入った瞬間（2 つ目以降のエリア・使徒の広場）：命火が 6 割を切っていれば入口に大きな種火（立て直しの救い）。
            // 最初のエリアは満タンで始まるので置かない。余裕がある時は置かない（満タンで始まり続けて易しすぎた。LifeFlameRules）。
            int area = _encounter.MusouArea.Area;
            if (_lastArea >= 0 && area > _lastArea && area <= _encounter.MusouArea.BossArea && LifeFlameRules.ShouldDropEntranceEmber(_flame.Flame.CurrentValue))
                _embers.Drop(Ahead(EntranceEmberAhead), large: true);
            _lastArea = area;

            // 第 4 章：中ボス（シラヌイ）撃破後から祭壇までの道中が長いため、中間地点を通過した時に大きな種火を 1 つ落とす。
            if (!_ch4RoadEmberDropped && _chapter != null && _chapter.ChapterId == "ch4"
                && _encounter.BossUnlocked.CurrentValue && _view.CharacterPosition.z >= 115f)
            {
                _ch4RoadEmberDropped = true;
                _embers.Drop(Ahead(5f), large: true);
                _flame.PublishFeedback("道中の大きな種火が現れた！", new Color(1f, 0.88f, 0.42f, 1f));
            }
        }

        void TryApplyTriumph(string label)
        {
            if (_perks == null || !_perks.Enabled || _flame.IsBurnedOut) return;
            int lv = _perks.LevelOf(PerkIds.Triumph);
            if (lv <= 0) return;
            float heal = PerkEffects.TriumphFlameRatio(lv);
            float musou = PerkEffects.TriumphAwakeningGain(lv);
            if (heal > 0f) _flame.Adjust(heal);
            if (musou > 0f && _resources != null) _resources.AddMusou(musou / DifficultyTuning.MusouGainScale, _view.ResourceSettings);
            _flame.PublishFeedback($"{label}　命火 +{Mathf.RoundToInt(heal * 100f)}%・覚醒 +{Mathf.RoundToInt(musou)}%", new Color(1f, 0.9f, 0.38f, 1f), large: true);
        }

        void TryApplyParryReward()
        {
            if (_flame.IsBurnedOut) return;
            float now = Time.unscaledTime;
            if (now - _lastCounterEmberTime < LifeFlameRules.CounterEmberCooldown) return;
            _lastCounterEmberTime = now;
            float scale = _perks != null && _perks.Enabled
                ? PerkEffects.ParryRewardScale(_perks.LevelOf(PerkIds.ParryMastery)) : 1f;
            float chargeScale = _perks != null && _perks.Enabled
                ? PerkEffects.SwiftChargeScale(_perks.LevelOf(PerkIds.SwiftCharge)) : 1f;
            float gain = LifeFlameRules.ParryMusouGain * scale * chargeScale;
            int pct = 0;
            if (_resources != null)
            {
                _resources.AddMusou(gain, _view.ResourceSettings);
                pct = Mathf.RoundToInt(gain / Mathf.Max(1f, _view.ResourceSettings.MaxMusou) * 100f);
            }
            _flame.OnParryReward(pct, scale);
        }

        void TryApplyDodgeCalm()
        {
            if (_flame.IsBurnedOut) return;
            float now = Time.unscaledTime;
            if (now - _lastDodgeCalmTime < 1.2f) return;
            _lastDodgeCalmTime = now;
            bool inBoss = _encounter.MusouArea.Area >= _encounter.MusouArea.BossArea;
            _flame.OnDodgeCalm(inBoss);
        }

        /// <summary>
        /// 燃えているか。燃えない時：始まりの演出の最中・覚醒中（攻めのご褒美の時間は減らない）・
        /// エリアを片付けてから次の群れまでの静けさ（歩いているだけで罰しない）・【燃えない距離】に敵がいない。
        /// </summary>
        bool Burning()
        {
            if (_story != null && (!_story.PlayReady.CurrentValue || _story.InGreeting.CurrentValue)) return false;
            if (_tutorial != null && _tutorial.IsRunning) return false; // チュートリアル中は命火が減らない
            if (_encounter.Awakening.Active) return false;
            if (_encounter.MusouArea.SpawnPaused) return false;
            if (_combo.FeverTier >= LifeFlameRules.FlameFreeTier) return false; // 熾火極限の間は燃えない
            return _enemyNear;
        }

        /// <summary>命火が時間で燃える速さの倍率：祝福「とろ火」（0.85/0.7）× 金の祝福「緋の契り」（2）× ボス戦緩和（0.62）。</summary>
        float BurnScale()
        {
            float s = 1f;
            if (_perks != null && _perks.Enabled)
            {
                s *= PerkEffects.SlowBurnScale(_perks.LevelOf(PerkIds.SlowBurn));
                if (_perks.LevelOf(PerkIds.GoldPact) > 0) s *= GoldBlessingRules.PactBurnScale;
            }
            // ボス戦（使徒・聖骸）は HP 2 倍のため、燃焼速度をわずかにだけ緩める（0.90 倍＝命火の緊張感はしっかり保つ）。
            if (_encounter.MusouArea.Area >= _encounter.MusouArea.BossArea) s *= 0.90f;
            return s;
        }

        /// <summary>撃破で戻る命火の倍率（緋の契りで 2）。</summary>
        float RefillScale() => _perks != null && _perks.Enabled && _perks.LevelOf(PerkIds.GoldPact) > 0 ? GoldBlessingRules.PactRefillScale : 1f;

        /// <summary>半径の中に敵（ロックオンできる物＝雑魚・隊長・ボス）が 1 体でもいるか。プレイヤー自身の食らい判定は LockOnTarget を持たないので数えない。</summary>
        static bool EnemyWithin(Vector3 center, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, Near, _hurtboxMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var t = Near[i] != null ? Near[i].GetComponentInParent<LockOnTarget>() : null;
                if (t != null && t.IsTargetable) return true;
            }
            return false;
        }

        Vector3 Ahead(float meters)
        {
            Vector3 f = _view.CharacterForward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            return _view.CharacterPosition + f.normalized * meters;
        }

        Vector3 TowardPlayer(Vector3 from)
        {
            Vector3 to = _view.CharacterPosition - from;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 1e-3f) return from;
            return from + to / d * Mathf.Min(BossEmberTowardPlayer, d);
        }

        public void Dispose()
        {
            if (_enabled) { _health.DamageScale = 1f; _health.LastChanceCheck = null; }
            _aura?.Dispose();
            _disposables.Dispose();
        }
    }
}

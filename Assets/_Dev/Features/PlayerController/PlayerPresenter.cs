using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.LockOn;
using TinkerTinker.Perks;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// Model と View を繋ぐ純粋 C# クラス。
    ///
    /// VContainer のエントリポイント <see cref="ITickable"/> として毎フレーム（Update 相当）
    /// 駆動され、入力を集めて Model に計算させ、結果(移動量・向き・アニメ速度)を View に適用する。
    ///
    /// 移動処理を Tick(=Update) で回すのは、CharacterController + 自前重力が
    /// フレーム駆動だから。物理(Rigidbody)に変えるなら IFixedTickable に移す。
    ///
    /// 【被弾の受け口（IHittable）】敵の攻撃判定がプレイヤーの Hurtbox を拾うと、同期でここの ReceiveHit が呼ばれる。
    /// PlayerDamageResolver で「すり抜け / ガード / 被弾」を決め、HP（PlayerHealthModel）と
    /// のけぞり（PlayerModel の被弾 FSM）に反映し、CombatEventHub へ流して演出を出させる（敵の EnemyPresenter と同じ形）。
    /// </summary>
    public sealed partial class PlayerPresenter : IStartable, ITickable, IDisposable, IHittable
    {
        readonly PlayerModel _model;
        readonly IPlayerView _view;
        int _lastAttackRestartSerial;
        readonly SpecialInput _specialInput = new(); // △ の押す／長押しの判別

        // 直前フレームの攻撃段。変化したフレームだけ Animator/RootMotion を更新するため保持する
        // （毎フレーム SetTrigger を撃つと攻撃が一段で止まらない等の事故になるため、変化検出が必須）。
        int _lastAttackStep;

        // 直前フレームの回避方向。攻撃段と同じ理由で、変化したフレームだけ Animator/RootMotion を更新する。
        int _lastEvadeDir;

        // 直前フレームのスキル番号。攻撃段/回避と同じ理由で、変化したフレームだけ Animator/RootMotion を更新する。
        int _lastSkillIndex;
        int _lastParrySerial;
        int _lastAirSerial;
        int _lastLandSerial;
        int _lastPlungeSerial;
        bool _lastRootMotion;
        int _lastScriptedSerial;
        PlayerScriptedAction _lastScriptedAction;
        int _lastDrinkGestureSerial;
        bool _lastDrinkGesture;
        readonly List<BladeHitCandidate> _kickHits = new();
        const int KickSwingOffset = 1_000_000;
        const float KickDamageRatio = 0.6f; // 蹴りは剣の締めより軽め（吹き飛ばしは付ける）
        const int ShieldSwingOffset = 2_000_000; // 盾での打撃（通常コンボ 3 段目）の SwingId の足し算。剣・蹴りとは別の一撃として数える
        const float ShieldDamageRatio = 1.1f;    // 盾の打撃は通常の 3 段目のダメージとほぼ同じ（鈍い一撃なので少しだけ多め）
        readonly List<BladeHitCandidate> _shieldHits = new List<BladeHitCandidate>();

        // 無双の範囲攻撃（通常攻撃の薙ぎ払い）
        readonly List<BladeHitCandidate> _areaHits = new();
        int _lastArcSwingId = -1;

        // --- スキル ---
        // 気力（スキルのコスト）と無双ゲージ。
        readonly PlayerResourceModel _resources;
        // 技データの一撃を「進捗を越えたフレームに 1 回」出すための記録（どのスキルの、前フレームの進捗）。
        int _strikeSkillIndex;
        float _lastStrikeNT;
        // スキルの一撃の通し番号（負の数＝刃の一振りの SwingId と重ならない。演出は番号ごとに 1 回ヒットストップ）。
        int _strikeSerial;
        // 飛んでいる斬撃（スキルが終わっても飛び続ける）。
        readonly List<SlashWave> _waves = new();

        sealed class SlashWave
        {
            public Vector3 Position;
            public Vector3 Direction;
            public float Remaining;
            public float Speed;
            public float HalfWidth;
            public float Damage;
            public int Id;
            public bool Ultimate;
            public bool Special; // 特殊攻撃の組の技が出した斬撃か（当てても特殊ゲージは溜まらない）
            public bool Launch = true;  // 吹き飛ばす一撃か（強化「風の刃」は false＝雑魚をばらまかず、浮いた雑魚を浮かせ直す）
            public ResonantCast Resonance;
            public bool LeftResonantFire;
            public bool QuietResonantEcho;
            public bool Juggle;         // お手玉（空中の雑魚を浮かせ直す）
            public readonly HashSet<IHittable> Hit = new();
        }

        // 直前フレームの被弾方向と被弾回数。被弾中の追撃では方向が同じまま回数だけ増えるので、両方で変化を見る。
        int _lastHitDir;
        int _lastHitCount;
        bool _prevGuarding; // ガード開始フレーム検出用（押した瞬間にボスへ自動向き直し）

        // --- 被弾 ---
        readonly PlayerHealthModel _health;
        readonly CompositeDisposable _disposables = new();

        // --- ヒット判定 ---
        // 当たった事実を演出側（FX/VFX Director）へ配るハブ。
        readonly CombatEventHub _combatEvents;
        // 「同じ一振りで同じ相手に 1 回だけ」を保証する記録係。
        readonly HitRegistry _hitRegistry = new();
        // View の剣判定結果の受け皿。毎フレーム new しないよう使い回す（GC 回避）。
        readonly List<BladeHitCandidate> _bladeHits = new();

        // --- ロックオン ---
        // ロック中は「敵の方を向く」処理に使う（対象の選択・カメラは LockOnPresenter の担当）。
        readonly LockOnModel _lockOn;

        // プロローグの間は戦いの入力を止めるために見る（StoryModel.PlayReady）。
        readonly TinkerTinker.Story.StoryModel _story;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;

        // コンストラクタインジェクション（純粋 C# クラスなので [Inject] 不要）。
        public PlayerPresenter(PlayerModel model, IPlayerView view, CombatEventHub combatEvents, LockOnModel lockOn, PlayerHealthModel health,
                               PlayerResourceModel resources, TinkerTinker.Story.StoryModel story,
                               TinkerTinker.Travel.ProgressModel progress, TinkerTinker.CombatFx.HitStopService hitStop,
                               TinkerTinker.Perks.PerkModel perks, TinkerTinker.CombatHud.ComboCounterModel combo,
                               TinkerTinker.Grunt.GruntHordeConfig crowd, TinkerTinker.Grunt.EncounterModel encounter = null)
        {
            _perks = perks;
            _combo = combo;
            _musouCombat = crowd != null && crowd.MusouEnabled;
            _encounter = encounter;
            _awakening = _musouCombat ? encounter?.Awakening : null;
            _hitStop = hitStop;
            _story = story;
            _progress = progress;
            _resources = resources;
            _model = model;
            _view = view;
            _combatEvents = combatEvents;
            _lockOn = lockOn;
            _health = health;
        }

        public void Start()
        {
            // HP を満タンにしてから購読する（購読直後に現在値が流れて表示・状態が初期化される）。
            // 宝箱の欠片（この章だけの小さな強化）を、HP・気力を満たす前に反映する。
            // 2026-11-17：能力値・灯片・無双の溜まりの成長は撤去（無双ゲージの倍率は既定の 1 のまま）。
            _view.SetChapterBoost(_perks.ChestHpBonus(_view.BaseMaxHp), _perks.ChestSpiritBonus);
            _health.Reset(_view.DamageSettings);
            _resources.Reset(_view.ResourceSettings);
            PerksStart(); // 強化「しぶとさ」の口をつなぐ
            _resources.SpecialBarReached.Subscribe(_ => _view.PulseSpecialGlow()).AddTo(_disposables); // 1 本溜まった瞬間に剣が脈打つ

            // 自分の Hurtbox が拾った被弾をこの Presenter へ届ける。
            _view.BindHittable(this);

            // 死亡/復活を行動 FSM（入力ロック）と Animator（死亡モーション）へ。
            _health.IsDead
                .Subscribe(dead =>
                {
                    _model.SetDead(dead);
                    _view.SetDead(dead);
                })
                .AddTo(_disposables);

            // HP の表示（今は Inspector のデバッグ欄。HP バー UI を作ったら差し替える）。
            _health.Hp
                .Subscribe(hp => _view.ShowHp(hp, _view.DamageSettings.MaxHp))
                .AddTo(_disposables);
        }

        public void Dispose()
        {
            BerserkShutdown(); // 極みのスローを残さない
            _disposables.Dispose();
            _view.BindHittable(null); // 破棄後に被弾が届かないように
        }

        public void Tick()
        {
            // 狂戦士の極みで世界が 0.85 倍に遅い間は、1/0.85 を掛けて「プレイヤーだけ等速」にする（アニメ側の補正は TickBerserk → SetWorldTimeCompensation）。
            float dt = Time.deltaTime * _berserkTimeComp;

            // 死亡中の復活タイマー（サンドボックス用：数秒で満タン復活）。
            _health.Tick(dt, _view.DamageSettings);
            _resources.Tick(dt, _view.ResourceSettings);
            _view.SetSpecialGlow(_resources.SpecialBars(_view.ResourceSettings), _resources.SpecialMaxBarCount(_view.ResourceSettings)); // 特殊ゲージの本数で剣が光る
            TickGrab(dt);

            // スキルの入力。気力（無双乱舞は無双ゲージ）が足りない時は「押されていない」ことにして Model へ渡す
            // （Model はコストを知らない。払うのは実際にスキルが始まったフレーム＝下の 3.）。
            // プロローグ（あらすじ・目覚め・灯火の声）の間は戦いの入力を受け付けない（歩くのはよい）。
            // StoryModel.PlayReady が true になる＝チュートリアルが始まるまで、攻撃・スキル・ジャンプ・回避・ガードは押されていないことにする。
            bool combatAllowed = _story == null || _story.PlayReady.CurrentValue;
            bool skillsAllowed = combatAllowed;
            int skillPressed = skillsAllowed ? _view.SkillPressedIndex : 0;
            if (skillPressed != 0 && !_resources.CanAfford(skillPressed, _view.ResourceSettings)) skillPressed = 0;

            // 1. 入力を集める
            Vector2 rawInput = _view.MoveInput;
            float magnitude = Mathf.Clamp01(rawInput.magnitude);          // スティックの倒し量 0..1
            Vector3 moveDir = _view.GetCameraRelativeMoveDirection(rawInput); // カメラ相対の進行方向

            // 攻撃中はアニメのルートモーションで前進する。View が貯めた変位を取り出して Model へ渡す。
            // （非攻撃中は applyRootMotion=false なので zero が返る。）
            Vector3 rootDelta = _view.ConsumeRootMotionDelta();

            // 現在段の攻撃クリップの再生進捗を取得して Model に渡す（コンボ送り/終了を実アニメに同期）。
            // Tick 前なので AttackStep.CurrentValue は「今いる段」。step==0 のときは -1 が返る。
            float attackNT = _view.GetCurrentAttackNormalizedTime(_model.AttackStep.CurrentValue);

            // 現在の回避クリップの再生進捗を取得（回避終了を実アニメに同期）。dir==0 のときは -1 が返る。
            float evadeNT = _view.GetCurrentEvadeNormalizedTime(_model.EvadeDir.CurrentValue);

            // 現在のスキルクリップの再生進捗を取得（スキル終了を実アニメに同期）。index==0 のときは -1 が返る。
            float skillNT = _view.GetCurrentSkillNormalizedTime(_model.SkillIndex.CurrentValue);

            // スキルモディファイア(LT)押下中は通常攻撃を抑制する（LT＋顔ボタンをスキルに使うため、
            // スキルがクールダウン中でも LT 中の顔ボタンを攻撃に流さない）。
            // □ は通常押しでも長押しでも連続攻撃が繋がるようにする（連打疲れをなくし、爽快に斬り続けられる）。
            bool attackPressed = combatAllowed && (_view.AttackPressed || _view.AttackHeld) && !_view.SkillModifierHeld;
            // △ は「特殊攻撃」（Docs/Perks.md）：押す＝特殊攻撃（何も払わない短い技）、0.25 秒長押し＝強化特殊攻撃（特殊ゲージ 1 本・出している間は無敵）。
            // 強攻撃のコンボ（△△△△）と派生攻撃（□△…）は廃止。L2 を押している間の △ はスキル 2 なのでここでは見ない。
            // 何の技が出るかは PlayerModel.SpecialSet（ビルドで差し替える）。空中の △ は急降下斬り（ダイブスラッシュ）で、押した瞬間に出す。
            bool specialListening = combatAllowed && !_view.SkillModifierHeld;
            if (!specialListening) _specialInput.Cancel();
            bool airborne = _model.AirAction.CurrentValue != PlayerAirAction.None || !_view.IsGrounded;
            bool exAllowed = _resources.CanAffordEx(_view.ResourceSettings) && !airborne;
            var fire = _specialInput.Update(specialListening && _view.HeavyAttackPressed, specialListening && _view.HeavyAttackHeld,
                                            dt, exAllowed, airborne);
#if UNITY_EDITOR
            // 【デバッグ】入力を流し込めない時（Unity が前面に無い）に、特殊攻撃を直接出す口（DebugFireSpecial）。製品ビルドには入らない。
            if (_debugFire != SpecialInput.Fire.None) { fire = _debugFire; _debugFire = SpecialInput.Fire.None; }
            // 【デバッグ】通常スキル（1〜3）を直接出す口（DebugPressSkill）。炎の極み（スキルの着弾点の火柱）の確認用。
            if (_debugSkill > 0) { skillPressed = _debugSkill; _debugSkill = 0; }
#endif
            int skillBeforeFire = skillPressed; // △ から来たスキルかを後で見分ける（覚醒中は △ を刃の一斉に使う）
            bool chargePressed = fire != SpecialInput.Fire.None;
            bool heavyPressed = false;
            var specialSet = _model.SpecialSet;
            if (airborne) heavyPressed = chargePressed; // 空中の △ ＝急降下（空中 FSM が heavyPressed を見る）
            else if (fire == SpecialInput.Fire.Special)
            {
                if (specialSet.Special.Kind == SpecialMoveKind.HeavyStrike) heavyPressed = true;
                else if (skillPressed == 0) skillPressed = specialSet.Special.SkillIndex;
            }
            else if (fire == SpecialInput.Fire.Ex && skillPressed == 0) skillPressed = specialSet.Ex.SkillIndex;
            TickAwakening(ref skillPressed, Time.deltaTime);
            // 渡りを切っている間（AwakeningWarpEnabled＝false）は覚醒中も普段の □／△ をそのまま通す。
            if (TinkerTinker.Grunt.MusouRunRules.AwakeningWarpEnabled &&
                Awakened && combatAllowed && !_health.IsDead.CurrentValue && !_model.IsGrabbed && !_view.SkillModifierHeld)
            {
                if (attackPressed) AwakeningTravelSlash();
                if (_view.HeavyAttackPressed)
                    AwakeningBladeBurst(TinkerTinker.Grunt.MusouRunRules.AwakeningBladeRange);
                _specialInput.Cancel();
                heavyPressed = chargePressed = false;
                skillPressed = 0;
            }
            // ジャンプ（○）も L2 を押している間は出さない（L2＋○ はスキル 3。両方が同じフレームに反応し、
            // 空中の処理が先に動いてジャンプになり、スキルが出なかった）。
            bool jumpPressed = combatAllowed && _view.JumpPressed && !_view.SkillModifierHeld;
            // 2026-11-15 試遊2：回避を ○ に移したので L2+○（スキル 3）で回避が同時に出ないよう、L2 を押している間は回避を捨てる。
            bool evadePressed = combatAllowed && _view.EvadePressed && !_view.SkillModifierHeld;
            // 灯の刃（ファンネル型、2026-12-05）：覚醒中は本人は剣を振らない。□ 長押し＝刃の連射、△＝残りの刃を扇に一斉。
            // L2 のスキル・回避・ジャンプは普段どおり（スキルはビルドの技なので覚醒中も使える）。
            if (!TinkerTinker.Grunt.MusouRunRules.AwakeningWarpEnabled &&
                Awakened && combatAllowed && !_health.IsDead.CurrentValue && !_model.IsGrabbed && !_view.SkillModifierHeld &&
                _model.ScriptedAction == PlayerScriptedAction.None)
            {
                if (ConsumeDebugVolley()) TryBladeVolley();
                TickBladeStormInput(_view.HeavyAttackPressed, _view.HeavyAttackHeld, dt); // △短押し＝扇一斉、△長押しチャージ＝全方位の剣嵐必殺技
                _specialInput.Cancel();
                heavyPressed = chargePressed = false;
                if (skillBeforeFire == 0) skillPressed = 0; // △ から入ったスキル（特殊攻撃）は出さない
                bool hold = attackPressed || _view.AttackHeld || DebugBladeHold;
                attackPressed = false; // □ の連撃は出さない（刃が代わりに斬る）
                TickBladeBarrage(hold);
            }
            TickAwakeningBlades();
            // 移動の一歩ごとの瞬間移動も渡りと同じくカメラを飛ばすので、渡りと一緒に切る。
            if (TinkerTinker.Grunt.MusouRunRules.AwakeningWarpEnabled &&
                Awakened && combatAllowed && _view.IsGrounded && !_model.IsGrabbed &&
                _model.ScriptedAction == PlayerScriptedAction.None)
            {
                if (evadePressed || magnitude > 0.2f)
                {
                    Vector3 direction = magnitude > 0.2f ? moveDir : -_view.CharacterForward;
                    TryAwakeningStep(direction);
                }
                magnitude = 0f;
                moveDir = Vector3.zero;
                evadePressed = false;
            }
            bool guardHeld = combatAllowed && _view.GuardHeld;

            // ロックオン中の移動は「歩き出し → 入力し続けると走り」。動き始めの StrafeWalkSeconds は歩きの速さ（間合いを測る細かい動き）、
            // そのあと StrafeRampSeconds かけて通常の走りの速さへ上げる（ずっと歩きだと遅すぎた）。止まったら歩きからやり直し。
            // 走りの速さになるとブレンドは走りのクリップ（2.8m/s 以上）に切り替わる（UpdateStrafe）。
            if (_lockOn.IsLocked && magnitude > 0.1f) _strafeMoveTime += dt;
            else _strafeMoveTime = 0f;
            float runK = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StrafeWalkSeconds, StrafeWalkSeconds + StrafeRampSeconds, _strafeMoveTime));
            // 2026-11-15 試遊：ロックオン中の横歩き（ストレイフ）をやめた。移動は通常のロコモーション（速度の上限も無し）。
            // 上の歩き出し→走りのランプ（runK）は使わなくなったが、ストレイフを戻す時のために計算だけ残してある。
            _ = runK;
            _model.MoveSpeedCap = float.PositiveInfinity;

            // 致命の一撃：ダウンしたボス・武将の近くで攻撃を押したら、通常の攻撃の代わりにとどめを刺す。
            bool stabOnly = false;
            bool deathblowAllowed = combatAllowed;
            _model.DeathblowAvailable = deathblowAllowed && FindDeathblowTarget(out _, out _, out stabOnly);
            _model.DeathblowIsGroundStab = _model.DeathblowAvailable && stabOnly;
            if (attackPressed && _model.DeathblowAvailable && TryStartDeathblow()) attackPressed = false;

            // 攻撃中は前方の一番近い敵までの距離を入れる（踏み込みを敵の手前で止めるため）。
            _model.ForwardClearance = _model.AttackStep.CurrentValue != 0 || attackPressed || chargePressed
                ? MeasureForwardClearance() : float.PositiveInfinity;

            // ロック中なら「自分 → 敵」の水平方向。向き合わせと回避方向の基準に使う。
            bool locked = _lockOn.TryGetFlatDirection(_view.CharacterPosition, out Vector3 lockDir);

            // 回避方向はキャラの向き基準で前後左右に量子化される（PlayerModel.ResolveEvadeDir）。
            // ロック中の回避開始フレームだけ、基準を「敵の方向」に差し替える。こうすると入力が
            // 敵に対して前/後/左/右のどれかで決まり、横入力＝敵の周りを回り込むサイドステップになる。
            Vector3 evadeBasisForward = _view.CharacterForward;
            if (locked && evadePressed)
            {
                // ロックオン中は通常移動でキャラが横や後ろを向いているため、ステップ・転がりの基準（敵の方向）へ即座に向き直ってから方向を決める。
                _view.SnapFacing(lockDir);
                evadeBasisForward = lockDir; // ステップ → 転がりの 2 回目も敵の方向を基準にする
            }
            else if (!locked && evadePressed && magnitude >= 0.1f)
            {
                // 非ロックで移動入力しながら回避した時は、入力方向へ即座に向き直って正面ブリンクする（45°ズレ防止）。
                _view.SnapFacing(moveDir);
                evadeBasisForward = moveDir;
            }
            // ロックオン中の回避はステップ（2 回目で転がり）。普段はブリンク。
            _model.EvadeStepMode = locked;

            var moveSettings = _view.MoveSettings;
            if (Awakened)
            {
                float ms = TinkerTinker.Grunt.MusouRunRules.AwakeningMoveSpeed;
                moveSettings.RunSpeed *= ms;
                moveSettings.SprintSpeed *= ms;
            }
            // 2. Model に今フレームの移動量を計算させる（回避/スキル/コンボ FSM・ガード・重力込み）
            Vector3 motion = _model.Tick(
                moveDir,
                magnitude,
                _view.SprintTogglePressed,
                attackPressed,
                attackNT,
                evadePressed,
                evadeNT,
                evadeBasisForward,
                skillPressed,
                skillNT,
                guardHeld,
                rootDelta,
                _view.IsGrounded,
                moveSettings,
                _view.AttackSettings,
                _view.EvadeSettings,
                _view.GuardSettings,
                _view.SkillSettings,
                dt,
                _view.GetCurrentHitNormalizedTime(_model.HitReactDir.CurrentValue),
                _view.DamageSettings,
                _view.GetCurrentParryNormalizedTime(),
                heavyPressed,
                _view.HeavyAttackSettings,
                _view.GetScriptedNormalizedTime(_model.ScriptedAction),
                jumpPressed,
                _view.GetAirNormalizedTime(_model.AirAction.CurrentValue),
                _view.AirSettings);

            // 空中の行動：始まった（同じ行動の再開も）フレームにモーション、着地のモーション、急降下の衝撃波。
            var airAction = _model.AirAction.CurrentValue;
            bool airActionStarted = _model.AirActionSerial != _lastAirSerial;
            if (airActionStarted)
            {
                _lastAirSerial = _model.AirActionSerial;
                if (airAction == PlayerAirAction.AirEvade) PlayAirEvadeMotion();
                else
                {
                    if (_airEvadeMotion) { _airEvadeMotion = false; _view.SetEvadeDir(0); } // 回避のステートの帰り道（EvadeDir==0）を開けてから落下のモーションへ
                    _view.PlayAir(airAction, _model.AirStartedFromGround);
                }
            }
            if (_model.LandSerial != _lastLandSerial)
            {
                _lastLandSerial = _model.LandSerial;
                var weight = _model.LastLandWeight;
                if (_model.HitReactDir.CurrentValue == 0 && _model.AttackStep.CurrentValue == 0) _view.PlayLand(weight);
                // 段差・高い所からの着地は揺れ・振動・砂煙・音（軽い着地はいつもの足音だけ）。
                if (weight != LandWeight.Light)
                    _combatEvents.PublishPlayerLanded(new PlayerLanding(_view.CharacterPosition, weight, _model.LastFallHeight));
            }
            if (_model.PlungeImpactSerial != _lastPlungeSerial)
            {
                _lastPlungeSerial = _model.PlungeImpactSerial;
                var air = _view.AirSettings;
                // 急降下斬りの着地：周りに衝撃波（吹き飛ばし）。通常攻撃の延長として気力が戻る扱い。
                // 高い所から斬り下ろしたほど重い（PlungeHeightScale）＝屋根・塔から飛び降りて群れの真ん中へ斬り込む。
                float k = PlungeHeightScale(_model.LastPlungeHeight);
                // 強化「天墜（嵐の着地）」：衝撃波の広さとダメージが 2 倍。基礎の着地衝撃も 1.8 倍に引き上げて空中戦の切り札にする。
                int stormLv = _perks.Enabled ? _perks.LevelOf(PerkIds.StormLanding) : 0;
                float storm = PerkEffects.StormScale(stormLv);
                var plungeStrike = SkillStrike.Circle(0f, 0f, (air.PlungeRadius + PlungeExtraRadius * (k - 1f) / (PlungeMaxScale - 1f)) * storm,
                                                      air.PlungeDamage * k * storm * PerkEffects.SkyPlungeDamageScale, true, SkillFxKind.Shockwave, 0.45f * k);
                ExecuteStrike(plungeStrike, ultimate: false, charge: true);
                if (PerkEffects.StormEcho(stormLv)) ScheduleStormEcho(plungeStrike);
            }

            // 致命の一撃：突き下ろした瞬間にダメージ。
            TickDeathblowApproach(Time.deltaTime);
            if (_model.ConsumeDeathblowHit()) LandDeathblow();
            int executionHit = _model.ConsumeExecutionHit();
            if (executionHit >= 0) LandExecution(executionHit);

            // 足運び（止まる滑り・切り返し）を始めたフレームにモーションを再生する。
            if (_model.LocoActionSerial != _lastLocoSerial)
            {
                _lastLocoSerial = _model.LocoActionSerial;
                _view.PlayLocomotionAction(_model.LocoAction);
            }

            // 決まった動作（灯火の雫・休む）を始めたフレームにモーションを再生する（始めるのは GameFlowPresenter）。
            if (_model.ScriptedSerial != _lastScriptedSerial)
            {
                _lastScriptedSerial = _model.ScriptedSerial;
                if (_model.ScriptedAction != PlayerScriptedAction.None) _view.PlayScripted(_model.ScriptedAction);
            }
            // 飲むのが途中で終わった（被弾で中断）ら、上半身の飲むモーションも止める（のけぞりの上に飲む腕が残らないように）。
            if (_lastScriptedAction == PlayerScriptedAction.Drink && _model.ScriptedAction == PlayerScriptedAction.None)
            {
                _view.PlayScripted(PlayerScriptedAction.None);
            }
            _lastScriptedAction = _model.ScriptedAction;

            // 回復薬の短い上半身ジェスチャ（見た目だけ）：始まりで再生、時間切れ・操作で切れたら上半身を空へ戻す。
            if (_model.DrinkGestureSerial != _lastDrinkGestureSerial)
            {
                _lastDrinkGestureSerial = _model.DrinkGestureSerial;
                _view.PlayDrinkGesture();
            }
            if (_lastDrinkGesture && !_model.IsDrinkGesture) _view.EndDrinkGesture();
            _lastDrinkGesture = _model.IsDrinkGesture;

            // パリィのモーション：成功した瞬間にトリガー、終わったら（または反撃でキャンセルしたら）Locomotion へ。
            if (_model.ParrySerial != _lastParrySerial)
            {
                _lastParrySerial = _model.ParrySerial;
                _view.PlayParry();
            }
            _view.SetParrying(_model.IsParrying);

            // 3. アクション段の変化を Animator / RootMotion へ反映する（変わったフレームだけ）。
            int step = _model.AttackStep.CurrentValue;
            int evadeDir = _model.EvadeDir.CurrentValue;
            int skillIndex = _model.SkillIndex.CurrentValue;
            int hitDir = _model.HitReactDir.CurrentValue;
            int hitCount = _model.HitReactionCount;
            bool dead = _model.IsDead.CurrentValue;

            // このフレームにアクションが「始まった」か（前フレームから値が変わって非0になった）。
            // ロック中はアクションの開始時に敵の方へ向き直らせる（下の 4.5 で使う）。
            bool actionStarted = (step > 0 && step != _lastAttackStep)
                                 || (evadeDir > 0 && (evadeDir != _lastEvadeDir || _model.EvadeChainSerial != _lastEvadeChainSerial))
                                 || (skillIndex > 0 && skillIndex != _lastSkillIndex);

            bool attackStarted = (step > 0 && step != _lastAttackStep)
                                 || (airActionStarted && PlayerAirActions.IsAirAttack(airAction));
            // 本編の自動ブリンク（2026-11-18）：□・△（強攻撃経路の特殊攻撃を含む）・空中攻撃の開始フレームに、狙う敵へ向き直り、
            // 遠ければ残像つきで一気に詰め、近ければ短くスライドする。スキル・回避・被弾・決まった動作中・ダッシュ攻撃/反撃は対象外。
            if (attackStarted && !Awakened && !dead && hitDir == 0 && evadeDir == 0 && skillIndex == 0
                     && _model.ScriptedAction == PlayerScriptedAction.None
                     && step != PlayerModel.DashAttackStep && step != PlayerModel.RiposteStep)
                BeginAutoBlink(locked, lockDir, magnitude >= 0.1f ? moveDir : _view.CharacterForward, airActionStarted && PlayerAirActions.IsAirAttack(airAction));
            // 特殊攻撃・強化特殊攻撃（スキル番号の枠 C1〜C17）の狙い補正（2026-11-18「特殊攻撃も敵に当てやすく」）：
            // ブリンクはしない。始まったフレームに狙う敵へ向き直り、少しだけ寄せる（BeginSpecialAim）。
            else if (!dead && hitDir == 0 && evadeDir == 0
                     && skillIndex != _lastSkillIndex && PlayerModel.IsChargeIndex(skillIndex))
                BeginSpecialAim(locked, lockDir, magnitude >= 0.1f ? moveDir : _view.CharacterForward);
            else if (dead || hitDir != 0 || evadeDir != 0 || (skillIndex != 0 && !PlayerModel.IsChargeIndex(skillIndex)))
                _magnetTimeLeft = 0f; // 被弾・回避・スキルで寄りを打ち切る（特殊攻撃の狙い補正の寄りは続ける）
            TickAttackMagnet(dt);

            // Root Motion は「攻撃中 or 回避中 or スキル中 or 被弾中 or 空中攻撃中」のいずれかで ON（変わった時だけ切り替える）。
            // のけぞり中もアニメの移動量（後ずさり）で動かす。空中攻撃は 3 段目の前への突っ込みをルートモーションで。
            // とどめの組みも、斬る側の前への踏み込み（約 2m）をルートモーションで進める。
            bool wantRootMotion = step > 0 || evadeDir > 0 || skillIndex > 0 || hitDir > 0 || _model.AirAttackStep > 0
                                  || _model.ScriptedAction == PlayerScriptedAction.Execution;
            if (wantRootMotion != _lastRootMotion)
            {
                _lastRootMotion = wantRootMotion;
                _view.SetRootMotion(wantRootMotion);
            }
            if (hitDir != _lastHitDir || hitCount != _lastHitCount)
            {
                // 被弾のけぞりを Animator へ（非0 ならトリガも撃つ＝追撃でも最初から再生し直す）。
                _view.SetHitReaction(hitDir);
                _lastHitDir = hitDir;
                _lastHitCount = hitCount;
            }
            if (step != _lastAttackStep || _model.AttackRestartSerial != _lastAttackRestartSerial)
            {
                _lastAttackRestartSerial = _model.AttackRestartSerial;
                // 通常（Attack1〜4）か強攻撃（HAttack1〜4）か。段を伝えるより先に（遷移の条件に使うため）。
                _view.SetHeavyCombo(_model.IsHeavyCombo);
                // 特殊攻撃（強攻撃 1 段目）が始まった瞬間。
                if (step == 1 && _model.IsHeavyCombo) _model.PublishSpecialStarted(SpecialKind.Special);
                // Animator に現在段を伝える（非0なら内部でトリガも発火）。
                _view.SetAttackStep(step);
                _lastAttackStep = step;
            }
            if (_model.EvadeChainSerial != _lastEvadeChainSerial)
            {
                // 強化「二段ワープ」：続けて回避した。同じ方向でも最初から再生し直す（トリガーは使わず直接切り替える）。
                _lastEvadeChainSerial = _model.EvadeChainSerial;
                _view.ReplayEvade(evadeDir);
                _lastEvadeDir = evadeDir;
            }
            else if (evadeDir != _lastEvadeDir)
            {
                // Animator に現在の回避方向を伝える（非0なら内部でトリガも発火）。
                _view.SetEvadeDir(evadeDir);
                _lastEvadeDir = evadeDir;
            }
            if (skillIndex != _lastSkillIndex)
            {
                // Animator に現在のスキル番号を伝える（非0なら内部でトリガも発火）。
                _view.SetSkillIndex(skillIndex);
                // 狂戦士：ブラッドラッシュは始まった瞬間に HP を払い、ラストフューリーは回復の予算を満タンにする。
                if (skillIndex > 0) BerserkOnSkillStart(skillIndex);
                // 雷：サンダーサークルは落雷の雨の時刻表を始め、サンダースラストは踏み込みの合図を出す。
                if (skillIndex > 0) ThunderOnSkillStart(skillIndex);
                // 祓い：大断を 1 回出せる状態へ。鋼：不動の構えを始める・シールドチャージの合図。
                if (skillIndex > 0) { PurifyOnSkillStart(skillIndex); SteelOnSkillStart(skillIndex); }
                // 炎：燃える気力の「1 つの技の上限」を数え直す。
                if (skillIndex > 0) FireOnSkillStart(skillIndex);
                // スキルが始まったフレームに気力（無双乱舞は無双ゲージ）を払う。
                if (skillIndex > 0 && !PlayerModel.IsChargeIndex(skillIndex)) _resources.Spend(skillIndex, _view.ResourceSettings);
                // 強化特殊攻撃が始まったフレームに特殊ゲージを 1 本払う（始まらなかった時＝回避中などは払わない）。
                if (skillIndex > 0 && skillIndex == specialSet.Ex.SkillIndex && specialSet.Ex.Kind == SpecialMoveKind.SkillSlot)
                {
                    _resources.TrySpendSpecialBar(_view.ResourceSettings);
                    _model.PublishSpecialStarted(SpecialKind.Ex);
                }
                else if (skillIndex > 0 && specialSet.Special.Kind == SpecialMoveKind.SkillSlot && skillIndex == specialSet.Special.SkillIndex)
                {
                    _model.PublishSpecialStarted(SpecialKind.Special);
                }
                _lastSkillIndex = skillIndex;
            }

            // 3.5 ガード状態を Animator に伝える（Bool は毎フレーム反映で問題ない）。
            bool guarding = _model.IsGuarding.CurrentValue;
            _view.SetGuarding(guarding);

            // 4. 結果を View に適用：実際に動かす。
            _view.Move(motion);

            // 4.2 剣の当たり判定。移動を適用した後に行う（刃はキャラの子なので、今フレームの踏み込みを反映した位置で判定する）。
            // 当たり区間外でも毎フレーム呼ぶ（View が刃の前フレーム位置を記録し続けるため）。
            ResolveBladeHits(step);
            ResolveSkillStrikes(skillIndex);
            TickSlashWaves(dt);
            TickPerks(); // 章ごとの強化（残光の衝撃・雷・速い手・しぶとさ…。PlayerPresenter.Perks.cs）

            // 4.5 向き直し（回頭）と、ガード停止中の回頭アニメ(GuardTurn)を決める。
            if (dead || hitDir != 0)
            {
                // 死亡中・被弾中は向きを変えない（のけぞり・倒れ方を暴れさせない）。
                _view.SetGuardTurn(0);
            }
            else if (airAction != PlayerAirAction.None)
            {
                // 空中：跳んでいる間は左スティックの方へ向く。空中攻撃・急降下の出だしは敵（ロック中）か入力の方へ一気に向き直る。
                if (airAction == PlayerAirAction.Jump)
                {
                    if (magnitude >= 0.01f) _view.FaceDirection(moveDir, dt);
                }
                else if (airActionStarted && airAction != PlayerAirAction.PlungeLand)
                {
                    if (locked) _view.SnapFacing(lockDir);
                    else if (magnitude >= 0.1f) _view.SnapFacing(moveDir);
                }
                _view.SetGuardTurn(0);
            }
            else if (_model.ScriptedAction == PlayerScriptedAction.AutoWalk)
            {
                // 自動歩き：歩く向きへ向く（入力は無視）。
                _view.FaceDirection(_model.AutoWalkDirection, dt);
                _view.SetGuardTurn(0);
            }
            else if (_model.ScriptedAction == PlayerScriptedAction.Rest || _model.ScriptedAction == PlayerScriptedAction.WakeUp
                     || _model.ScriptedAction == PlayerScriptedAction.Arrive || _model.ScriptedAction == PlayerScriptedAction.Deathblow
                     || _model.ScriptedAction == PlayerScriptedAction.Execution)
            {
                // 休んでいる・起き上がる・立ち上がる間は向きを変えない（座ったまま／倒れたまま回らないように）。
                _view.SetGuardTurn(0);
            }
            else if (step != 0 || evadeDir != 0 || skillIndex != 0)
            {
                // 攻撃中・回避中・スキル中は向きを固定（踏み込み/回避/スキル方向を暴れさせない）。回頭アニメも無し。
                // アクションが始まった瞬間（回避以外）は、ロック中なら敵へ、非ロックなら入力方向、入力無しで特殊攻撃/スキルなら
                // カメラ前方に近い敵またはカメラ正面へ一気に向き直り、横を向いたまま誤爆するのを防ぐ。
                if (actionStarted && evadeDir == 0)
                {
                    if (locked)
                    {
                        _view.SnapFacing(lockDir);
                    }
                    else if (magnitude >= 0.1f)
                    {
                        _view.SnapFacing(moveDir);
                    }
                    else if (skillIndex != 0)
                    {
                        Vector3 aim = Flat(_view.CameraForward);
                        if (aim.sqrMagnitude < 1e-4f) aim = _view.CharacterForward;
                        aim.Normalize();
                        // 前方 10m 以内に敵がいれば一番近い敵へスッと向け、いなければカメラ正面へ撃つ。
                        _view.GatherTargets(_view.CharacterPosition + Vector3.up, 10f, crowdOnly: false, _areaHits);
                        float bestScore = float.MaxValue;
                        Vector3 bestDir = aim;
                        for (int i = 0; i < _areaHits.Count; i++)
                        {
                            Vector3 to = Flat(_areaHits[i].Point - _view.CharacterPosition);
                            float d = to.magnitude;
                            if (d < 0.2f) continue;
                            float dot = Vector3.Dot(aim, to / d);
                            if (dot < 0.2f) continue; // 背後すぎる敵は無視してカメラ正面を優先
                            float score = d * (1.5f - dot);
                            if (score < bestScore) { bestScore = score; bestDir = to / d; }
                        }
                        _view.SnapFacing(bestDir);
                    }
                }
                _view.SetGuardTurn(0);
            }
            else if (guarding)
            {
                // ガードを押した瞬間：ロック中ならロック対象へ、非ロックでも周囲 14m 以内のボス（いなければ最寄り敵）へ即向き直す。
                if (!_prevGuarding)
                {
                    if (locked)
                    {
                        _view.SnapFacing(lockDir);
                    }
                    else
                    {
                        _view.GatherTargets(_view.CharacterPosition + Vector3.up, 14f, crowdOnly: false, _areaHits);
                        float bestSq = float.MaxValue;
                        bool foundBoss = false;
                        Vector3 bestDir = Vector3.zero;
                        for (int i = 0; i < _areaHits.Count; i++)
                        {
                            var cand = _areaHits[i];
                            bool isBoss = !(cand.Target is ICrowdTarget);
                            Vector3 to = Flat(cand.Point - _view.CharacterPosition);
                            float sq = to.sqrMagnitude;
                            if (sq < 0.04f) continue;
                            if ((isBoss && !foundBoss) || (isBoss == foundBoss && sq < bestSq))
                            {
                                foundBoss = isBoss;
                                bestSq = sq;
                                bestDir = to.normalized;
                            }
                        }
                        if (bestDir.sqrMagnitude > 0.5f) _view.SnapFacing(bestDir);
                    }
                }
                // ガード中。
                if (locked)
                {
                    // 2026-11-16 試遊 4：ロックオン中のガードは、動いていても止まっていても常に敵の方を向く（盾を敵に構え続ける）。
                    // 動く時は Animator の Guard_Strafe（ガード歩きの 8 方向）で、敵を向いたまま横・後ろへ歩く（UpdateStrafe）。
                    // 止まっている時は回頭アニメ（TurnL/R）を再生しながら向き直る。
                    if (magnitude >= 0.01f)
                    {
                        _view.FaceTowards(lockDir, _view.GuardSettings.TurnSpeedDeg * 1.5f, dt);
                        _view.SetGuardTurn(0);
                    }
                    else
                    {
                        int turnLocked = PlayerModel.ResolveGuardTurn(_view.CharacterForward, lockDir, _view.GuardSettings.TurnDeadzoneDeg);
                        if (turnLocked != 0) _view.FaceTowards(lockDir, _view.GuardSettings.TurnSpeedDeg, dt);
                        _view.SetGuardTurn(turnLocked);
                    }
                }
                else if (magnitude >= 0.01f)
                {
                    // 移動入力あり → 通常移動と同じく進行方向を向く（SP_Walk/Run はその向きで再生）。回頭アニメ無し。
                    _view.FaceDirection(moveDir, dt);
                    _view.SetGuardTurn(0);
                }
                else
                {
                    // 停止中 → カメラ前方（視点方向）へ向き直りつつ、回頭方向に応じて TurnL/R を再生する。
                    // ロック中は視点方向ではなく敵の方向へ向き直る（盾を敵に向けて構える）。
                    Vector3 targetForward = locked ? lockDir : _view.CameraForward;
                    int turn = PlayerModel.ResolveGuardTurn(
                        _view.CharacterForward, targetForward, _view.GuardSettings.TurnDeadzoneDeg);
                    if (turn != 0)
                    {
                        _view.FaceTowards(targetForward, _view.GuardSettings.TurnSpeedDeg, dt);
                    }
                    _view.SetGuardTurn(turn);
                }
            }
            else
            {
                if (locked && magnitude < 0.01f)
                {
                    // 2026-11-15 試遊：ロック中でも移動中は進行方向を向く（横歩きは廃止）。止まっている時だけ敵へ回頭する。
                    _view.FaceTowards(lockDir, _view.MoveSettings.RotationSpeedDeg, dt);
                }
                else
                {
                    // 通常移動：進行方向へ向き直る。
                    _view.FaceDirection(moveDir, dt);
                }
                _view.SetGuardTurn(0);
            }
            _prevGuarding = guarding;

            // 5. Animator の Speed(BlendTree) を毎フレーム更新する。
            //    SetSpeed はダンピング付き SetFloat なので「毎フレーム呼ぶ」のが必須。
            //    変化時だけの購読にすると目標値へ収束せず途中で固まる（= 走りアニメが止まらない不具合）。
            _view.SetSpeed(_model.PlanarSpeed.CurrentValue);

            // 6. ロックオン中の横歩き：向きを決めた後の「キャラの向き基準の速度」を 2D ブレンドへ。
            // 2026-11-15 試遊：ロックオン中の横歩きを廃止。Animator の Strafe / Guard_Strafe は残すが入らない（strafe を常に false）。
            // 2026-11-16：通常のロックオン歩きは通常ロコモーションのままだが、ガード中だけは Guard_Strafe（敵を向いたままの 8 方向）を使う。
            bool guardStrafe = guarding && locked && magnitude >= 0.01f && airAction == PlayerAirAction.None
                               && step == 0 && evadeDir == 0 && skillIndex == 0 && hitDir == 0 && !dead;
            UpdateStrafe(guardStrafe, moveDir, guarding);
        }

        // 8 方向クリップ（Frank Sword2）の本来の速さ(m/s)。ルートモーション版の平均速度を実測した値。
        // 2D ブレンドの位置をこの速さに置くので、実際の移動速度に合った脚の運びになる（足が滑らない）。
        public const float StrafeWalkClipSpeed = 1.64f;
        public const float StrafeRunClipSpeed = 5.8f;

        void UpdateStrafe(bool strafe, Vector3 moveDir, bool guarding)
        {
            float speed = _model.PlanarSpeed.CurrentValue;
            Vector3 fwd = _view.CharacterForward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 dir = moveDir.sqrMagnitude > 1e-6f ? moveDir.normalized : Vector3.zero;
            var localDir = new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd));

            // 【足が滑らないように】歩き（1.64m/s）と走り（5.8m/s）のクリップを混ぜると、歩幅と周期の違う脚が重なって足運びがずれる。
            // そこで速さに応じて「歩きの輪」か「走りの輪」のどちらか一方に位置を置き、再生速度を実際の速さ÷クリップ本来の速さにする
            // （例：4m/s で走るなら走りのクリップを 0.69 倍で再生＝歩幅はそのまま、脚の回転だけゆっくり）。
            float ring = guarding || speed < StrafeRunThreshold ? StrafeWalkClipSpeed : StrafeRunClipSpeed;
            float animSpeed = speed > 0.05f ? Mathf.Clamp(speed / ring, 0.5f, 2f) : 1f;
            Vector2 local = speed > 0.05f ? localDir * ring : Vector2.zero;
            _view.SetStrafe(strafe, local, animSpeed);
        }

        /// <summary>ロックオン中の歩き出しの速さ(m/s)。歩きのクリップ（1.64m/s）を 1.2 倍で回す速さ。</summary>
        public const float StrafeMaxSpeed = 2.0f;

        /// <summary>ロックオン中、動き始めてから歩きのままでいる秒数と、そこから走りの速さへ上げる秒数。</summary>
        public const float StrafeWalkSeconds = 0.45f;
        public const float StrafeRampSeconds = 0.35f;

        float _strafeMoveTime;

        /// <summary>この速さ(m/s)以上は走りのクリップ、未満は歩きのクリップで横歩きする。</summary>
        const float StrafeRunThreshold = 2.8f;

        /// <summary>
        /// 剣の判定結果を「当てる／当てない」に振り分け、当たった相手へ被弾を通知する。
        ///   1. View が物理で重なった相手を列挙（区間外なら空）
        ///   2. HitRegistry で「この振りで初めての相手」だけに絞る（多段ヒット防止）
        ///   3. 相手の ReceiveHit を呼び、受理された時だけ CombatEventHub に流す
        ///      （死体撃ちなど弾かれた攻撃ではヒットストップや欠片を出さない）
        /// </summary>
        /// <summary>
        /// 敵の攻撃を受ける（IHittable）。すり抜け（無敵時間）/ ガード / 被弾 を判定して反映する。
        /// 受理した（ダメージが入った）なら true。すり抜け・死亡中は false（攻撃側はヒット演出を出さない）。
        /// </summary>
        float _lastFlinchTime = -999f; // 最後にひるんだ時刻（連続ひるみのハメ防止）

        public bool ReceiveHit(in HitInfo hit)
        {
            PlayerDamageSettings s = _view.DamageSettings;

            // スキル（地裂斬・天翔斬・飛燕剣舞）と無双乱舞の最中は完全に無敵（すり抜けの演出も出さない＝回避成功のスローが技を止めないように）。
            // 以前はスキルはスーパーアーマー（ダメージ半分）だったが、「スキルには無敵ほしい」（2026-10-07）。気力を払う大技なので安全に撃てる。
            // 派生攻撃（□□△、番号 12〜）はコストが無いので今まで通りスーパーアーマー。
            // 2026-10-14「□と△で出す技にも無敵時間あったほうがいい」→ 派生攻撃（□□△、番号 12〜）も完全無敵に（スキル番号が 0 以外＝技の最中は全部）。
            int skillNow = _model.SkillIndex.CurrentValue;
            // 強化「しぶとさ」：耐えた直後の処理を先に済ませ（同じフレームの 2 発目で倒されないように）、段階 2 の 2 秒間は無敵。
            HandlePerkEndure();
            if (Time.time < _perkInvulnUntil) return false;
            if (AfterglowInvulnerable) return false; // 残光の極み：時間停止の連斬の間（と戻った直後）は当たらない
            // 鋼「不動の構え」：構えている間は受けた攻撃を全部自動でパリィ（攻撃者はよろける・数を数えて最後の大反撃の威力にする）。
            if (SteelStanceActive && !hit.Unblockable && !hit.Grab) return SteelStanceAbsorb(hit);
            if (_model.IsUltimate || skillNow != 0) return false;
            // 捕まっている間・投げ捨てられて起き上がるまでは、ほかの攻撃を受けない（締め上げの最中に雑魚の一撃で崩れて抜けないように・起き攻めで倒されないように）。
            if (_model.IsGrabbed || _throwTimer > 0f || (_grabRecover && _model.ScriptedAction == PlayerScriptedAction.WakeUp)) return false;
            // 致命の一撃の最中も無敵（とどめの演出の途中で周りの雑魚・ボスの弾に崩されないように）。
            if (_model.ScriptedAction == PlayerScriptedAction.Deathblow || _model.ScriptedAction == PlayerScriptedAction.Execution) return false;
            // 吹き飛ばされて倒れている間も受けない（ソウル系の起き上がりの無敵＝倒れたまま殴られ続けない）。
            if (_model.IsKnockedDown) return false;
            PlayerHitOutcome outcome = PlayerDamageResolver.Resolve(
                _model.IsDead.CurrentValue,
                _model.IsInvulnerable(s),
                _model.IsGuarding.CurrentValue && !hit.Unblockable, // ガード不能の一撃（ボスの頭脳が出す）は盾で受けられない
                _model.IsParryWindow && !hit.Unblockable,
                hit.Attacker != null,
                _view.CharacterPosition,
                _view.CharacterForward,
                hit.AttackerPosition,
                s);

            // 灯の精「守りの精」：まともに食らう一撃を精が肩代わりして、完全に無かったことにする。
            if (outcome == PlayerHitOutcome.Hit && WispTryAbsorb()) return false;

            switch (outcome)
            {
                case PlayerHitOutcome.Dodged:
                    // 無敵時間ですり抜けた。ダメージ無し。すり抜けた直後の攻撃は「見切り」（致命の反撃のモーションの踏み込み突き）。
                    // 近接の一撃（攻撃者がいる）だけ：弾・衝撃波をすり抜けても遠くの相手へは届かない。
                    if (hit.Attacker != null) _model.OpenDodgeCounter();
                    PerkOnDodged(); // 強化「見切り」
                    _resources.OnDodged(_view.ResourceSettings); // すり抜けで特殊ゲージ +25
                    _combatEvents.PublishPlayerDodged(hit);
                    return false;

                case PlayerHitOutcome.Parried:
                {
                    // 弾いた：ダメージなし。攻撃者を崩し、弾くモーション→致命の反撃の受付。
                    _model.StartParry(_view.GuardSettings);
                    _resources.OnParried(_view.ResourceSettings); // 弾いたご褒美：気力・無双ゲージ
                    hit.Attacker.OnParried(hit);
                    _combatEvents.PublishPlayerParried(hit);
                    SteelOnParried(); // 鋼の極み：パリィのたびに周りへ衝撃波
                    return false; // 攻撃側は「当たらなかった」扱い（ヒット演出を出さない）
                }

                case PlayerHitOutcome.Blocked:
                {
                    _view.PlayBlocked();
                    // 盾で受けた：ダメージを大きく減らし、のけぞらない（ガードは構えたまま）。
                    var blocked = hit;
                    float blockIncoming = hit.Damage * ArmorGrowth * FrostArmorScale() * AwakeningTaken * IronBodyTakenScale;
                    // 鋼「鉄壁」：ガードで漏れる割合を 2/1 割に（元は 1 - GuardDamageReduction）。
                    blocked.Damage = _health.TakeDamage(blockIncoming * SteelGuardTakenScale(1f - s.GuardDamageReduction));
                    SteelOnGuarded(hit, blockIncoming); // 鋼：特殊ゲージ・返しの貯め・火花・極みの反射
                    // 2026-11-15 試遊：重い一撃（ひるみのしきい値以上）は受けても短くよろめく（軽いのけぞり）。
                    if (!_health.IsDead.CurrentValue && !SteelNoFlinchWhileGuarding() && PlayerDamageResolver.ShouldBlockStagger(hit.Damage, Time.time - _lastFlinchTime, s))
                    {
                        _lastFlinchTime = Time.time;
                        int staggerReaction = PlayerHitReactions.Resolve(_view.CharacterPosition, _view.CharacterForward, hit.AttackerPosition,
                            0f, 0f, false, _model.HitReactionCount);
                        _model.StartHitReaction(staggerReaction);
                    }
                    _combatEvents.PublishPlayerBlocked(blocked);
                    return true;
                }

                case PlayerHitOutcome.Hit:
                {
                    var taken = hit;
                    // スキル中はスーパーアーマー：ダメージは半分、のけぞらない（大技を潰されない）。
                    bool armored = _model.SkillIndex.CurrentValue != 0;
                    // 防具の鍛錬で減らす（ひるむかどうかは下で元の威力のまま判定＝防具を鍛えてもボスの重い一撃ではひるむ）。
                    float incoming = hit.Damage * ArmorGrowth * FrostArmorScale() * AwakeningTaken * IronBodyTakenScale; // 氷の鎧・共通祝福「鉄身」
                    taken.Damage = _health.TakeDamage(armored ? incoming * 0.5f : incoming);
                    _resources.OnDamaged(taken.Damage, _view.ResourceSettings);
                    if (taken.Damage > 0f) BerserkOnDamaged(); // 狂戦士「怒り」：被弾で特殊ゲージ・攻撃 1.3 倍の窓
                    // 拘束攻撃：捕まえる一撃が入ったら、のけぞりの代わりに捕まる（締め上げ → 投げ捨て）。
                    if (hit.Grab && hit.GrabAnchor != null && !_health.IsDead.CurrentValue)
                    {
                        StartGrab(hit);
                        _combatEvents.PublishPlayerDamaged(taken);
                        return true;
                    }
                    // とどめ（死亡）ならのけぞらずに死亡モーションへ（Health.IsDead の購読が SetDead する）。
                    // 軽い一撃・ひるんだ直後はひるまない（無双：雑魚に囲まれても動きを止められ続けない）。
                    if (!armored && !_health.IsDead.CurrentValue && !FrostNoFlinch() && !BerserkNoFlinch() &&
                        PlayerDamageResolver.ShouldFlinch(hit.Damage, Time.time - _lastFlinchTime, s))
                    {
                        _lastFlinchTime = Time.time;
                        // 攻撃者の向き（前後左右）・当たった高さ（上段/中段）・威力（のけぞり/よろける/ダウン）で反応を選ぶ。
                        int reaction = PlayerHitReactions.Resolve(_view.CharacterPosition, _view.CharacterForward, hit.AttackerPosition,
                            hit.Point.y - _view.CharacterPosition.y, hit.Damage, hit.Launch, _model.HitReactionCount);
                        _model.StartHitReaction(reaction);
                    }
                    _combatEvents.PublishPlayerDamaged(taken);
                    return true;
                }

                default:
                    return false; // 死亡中
            }
        }

        // ---------------------------------------------------------------- 拘束攻撃（捕まる → 締め上げ → 投げ捨て → 起き上がり）
        // 2026-10-21「ボスなんか地味だな。拘束攻撃とかあってもいいかも」。ソウル系の掴み技：ガード・パリィでは防げず、避けるしかない。
        // 捕まったら掴んだ部位（ヘビの顎）に吊られ、0.55 秒ごとに締め上げのダメージ、最後に投げ捨てられて大ダメージ。
        // □ / ○ / 回避の連打で締め上げの時間が縮む（早く抜けるほど受けるダメージが減る）。投げ捨てられたら倒れた姿勢から速く起き上がり、
        // 起き上がるまでは無敵（起き攻めで連続で倒されないように）。

        Transform _grabAnchor;
        Vector3 _grabAttackerPos;
        float _grabRemaining, _grabTick, _grabTickDamage, _grabThrowDamage;
        float _throwTimer;
        Vector3 _throwVelocity;
        bool _grabRecover;
        const float GrabTickInterval = 0.55f; // 締め上げのダメージの間隔（秒）
        const float GrabMashCut = 0.16f;      // 1 回押すごとに縮む締め上げの時間（秒）
        const float GrabHangDepth = 1.1f;     // 掴んだ部位からどれだけ下に吊られるか(m)
        const float GetUpSpeed = 2.2f;        // 投げ捨てられた後の起き上がりの速さ（目覚めの演出の 2.2 倍）

        void StartGrab(in HitInfo hit)
        {
            if (!_model.StartGrabbed()) return;
            _grabAnchor = hit.GrabAnchor;
            _grabAttackerPos = hit.AttackerPosition;
            _grabRemaining = Mathf.Max(0.5f, hit.GrabSeconds);
            _grabTick = GrabTickInterval;
            _grabTickDamage = hit.GrabTickDamage;
            _grabThrowDamage = hit.GrabThrowDamage;
            _throwTimer = 0f;
            _combatEvents.PublishPlayerGrabbed(_grabAnchor);
        }

        void TickGrab(float dt)
        {
            if (_model.IsGrabbed)
            {
                if (_grabAnchor == null || !_grabAnchor.gameObject.activeInHierarchy || _health.IsDead.CurrentValue) { ReleaseGrab(false); return; }
                // 吊る：掴んだ部位の少し下へ寄せる（CharacterController.Move なので壁は抜けない）。体は掴んだ相手の方へ向ける。
                Vector3 target = _grabAnchor.position + Vector3.down * GrabHangDepth;
                _view.Displace((target - _view.CharacterPosition) * Mathf.Clamp01(dt * 14f));
                Vector3 face = _grabAttackerPos - _view.CharacterPosition;
                face.y = 0f;
                if (face.sqrMagnitude > 1e-3f) _view.SnapFacing(face);
                // 振りほどく：連打で締め上げが短くなる。
                if (_view.AttackPressed || _view.EvadePressed || _view.JumpPressed) _grabRemaining -= GrabMashCut;
                _grabTick -= dt;
                if (_grabTick <= 0f)
                {
                    _grabTick = GrabTickInterval;
                    GrabDamage(_grabTickDamage);
                }
                _grabRemaining -= dt;
                if (_grabRemaining <= 0f) ReleaseGrab(true);
                return;
            }
            if (_throwTimer > 0f)
            {
                // 投げ捨てられて宙を飛ぶ（水平に飛ばし、縦は Model の重力で落ちる）。
                _throwTimer -= dt;
                _view.Displace(new Vector3(_throwVelocity.x, 0f, _throwVelocity.z) * dt);
            }
            if (_grabRecover && _model.ScriptedAction != PlayerScriptedAction.WakeUp && _throwTimer <= 0f) _grabRecover = false;
        }

        /// <summary>締め上げ・投げ捨てのダメージ（防具の鍛錬で減る。のけぞりは無い＝捕まったまま）。</summary>
        void GrabDamage(float damage)
        {
            if (damage <= 0f) return;
            Vector3 dir = _view.CharacterPosition - _grabAttackerPos;
            dir.y = 0f;
            var hit = new HitInfo
            {
                Damage = _health.TakeDamage(damage * ArmorGrowth),
                Point = _view.CharacterPosition + Vector3.up * 1.2f,
                Direction = dir.sqrMagnitude > 1e-4f ? dir.normalized : -_view.CharacterForward,
                AttackerPosition = _grabAttackerPos,
            };
            _resources.OnDamaged(hit.Damage, _view.ResourceSettings);
            _combatEvents.PublishPlayerDamaged(hit);
        }

        /// <summary>離す。thrown＝締め上げきって投げ捨てた（大ダメージ・遠くへ飛ぶ）、false＝振りほどいた／掴んだ相手が消えた（その場に落ちる）。</summary>
        void ReleaseGrab(bool thrown)
        {
            var anchor = _grabAnchor;
            _grabAnchor = null;
            Vector3 away = _view.CharacterPosition - _grabAttackerPos;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -_view.CharacterForward;
            if (thrown) GrabDamage(_grabThrowDamage);
            _model.ReleaseGrab();
            _view.SetWakeUpSpeed(GetUpSpeed);
            _grabRecover = true;
            _throwVelocity = away * (thrown ? 11f : 3f);
            _throwTimer = thrown ? 0.4f : 0.15f;
            _combatEvents.PublishPlayerGrabReleased(anchor);
        }

        readonly bool _musouCombat;
        readonly TinkerTinker.Grunt.MusouAwakening _awakening;
        readonly List<BladeHitCandidate> _awakeningTargets = new List<BladeHitCandidate>();
        IHittable _lastTravelTarget;
        float _awakeningStepAt;
        bool Awakened => _awakening != null && _awakening.Active;
        float AwakeningReach => Awakened ? TinkerTinker.Grunt.MusouRunRules.AwakeningReach : 1f;
        float AwakeningSpeed => Awakened ? TinkerTinker.Grunt.MusouRunRules.AwakeningSpeed : 1f;
        float AwakeningTaken => Awakened ? TinkerTinker.Grunt.MusouRunRules.AwakeningTaken : 1f;
        float IronBodyTakenScale => _perks.Enabled ? PerkEffects.IronBodyTakenScale(_perks.LevelOf(PerkIds.IronBody)) : 1f;
        float SwiftChargeScale => _perks.Enabled ? PerkEffects.SwiftChargeScale(_perks.LevelOf(PerkIds.SwiftCharge)) : 1f;

        bool _wasAwakened;
        void TickAwakening(ref int skillPressed, float dt)
        {
            if (_awakening == null) return;
            bool prevActive = _wasAwakened;
            if (_health.IsDead.CurrentValue) _awakening.Stop();
            else _awakening.Tick(dt);
            // 残火の覇気（168）：覚醒が終わった瞬間に周囲 7m へ大衝撃波（Lv2 なら命火 15% 回復）。
            if (prevActive && !_awakening.Active && !_health.IsDead.CurrentValue && _perks.Enabled)
            {
                int finaleLv = _perks.LevelOf(PerkIds.AwakeningFinale);
                if (finaleLv > 0)
                {
                    Vector3 origin = _view.CharacterPosition;
                    PerkBlast(7.0f, PerkEffects.AwakeningFinaleDamage(finaleLv), launch: true, SkillFxKind.Shockwave, 0.42f, HitShape.Blast);
                    _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, origin, _view.CharacterForward, 3.4f, 0f, 0f, 0.30f, true));
                    float healRatio = PerkEffects.AwakeningFinaleHealRatio(finaleLv);
                    if (healRatio > 0f) _health.Heal(_view.DamageSettings.MaxHp * healRatio, _view.DamageSettings);
                    NotifyPerkProc(PerkIds.AwakeningFinale, PerkFamily.Common, "残火の覇気！",
                        healRatio > 0f ? "覚醒大爆発＆命火 +15%" : "覚醒終了の大衝撃波", major: true);
                }
            }
            if (skillPressed == PlayerModel.UltimateSkillIndex)
            {
                skillPressed = 0; // 操作はそのままにして、固定の乱舞を開始しない。
                if (!_health.IsDead.CurrentValue && _awakening.Start(_resources.CanAfford(PlayerModel.UltimateSkillIndex, _view.ResourceSettings), AwakeningBonusSeconds))
                {
                    _resources.Spend(PlayerModel.UltimateSkillIndex, _view.ResourceSettings);
                    _lastTravelTarget = null;
                    BeginAwakeningBlades();
                    _combatEvents.PublishGameCue(GameCue.MusouAwakening);
                    AwakeningBladeBurst(TinkerTinker.Grunt.MusouRunRules.AwakeningBurstRadius, crowdOnly: true);
                    _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, _view.CharacterPosition, _view.CharacterForward, 4f, 0f, 0f, 0.18f, false));
                }
            }
            _view.SetAwakeningGlow(_awakening.Glow);
            // 覚醒中は必殺ゲージを溜めない（終わった直後にまた覚醒できて、覚醒が切れ目なく続いた。12-06）。
            _resources.MusouLocked = _awakening.Active;
            _wasAwakened = _awakening.Active;
        }

        void TryAwakeningStep(Vector3 direction)
        {
            if (Time.time < _awakeningStepAt || direction.sqrMagnitude < 0.01f) return;
            _awakeningStepAt = Time.time + TinkerTinker.Grunt.MusouRunRules.AwakeningStepCooldown;
            Vector3 origin = _view.CharacterPosition;
            direction = Flat(direction).normalized;
            int mask = LayerMask.GetMask("Default", "Environment");
            float distance = TinkerTinker.Grunt.MusouRunRules.AwakeningStepDistance;
            float radius = Mathf.Max(0.18f, _view.BodyRadius);
            if (Physics.CapsuleCast(origin + Vector3.up * (radius + 0.12f), origin + Vector3.up * 1.35f,
                radius, direction, out var wall, distance, mask, QueryTriggerInteraction.Ignore))
                distance = Mathf.Min(distance, wall.distance - 0.12f);
            if (distance < 0.35f) return;
            Vector3 end = origin + direction * distance;
            if (!Physics.Raycast(end + Vector3.up * 2f, Vector3.down, out var ground, 4f, mask, QueryTriggerInteraction.Ignore)
                || ground.normal.y < 0.55f || Mathf.Abs(ground.point.y - origin.y) > 1.2f) return;

            // 瞬間移動は向きを保持し、既存のカメラのワープ通知と回避残像を使う。
            _combatEvents.PublishPlayerDashed();
            _view.Teleport(ground.point, Quaternion.LookRotation(_view.CharacterForward));
            _combatEvents.PublishPlayerBlinked();
        }

        void AwakeningTravelSlash()
        {
            const float range = TinkerTinker.Grunt.MusouRunRules.AwakeningTravelRange;
            Vector3 origin = _view.CharacterPosition;
            Vector3 forward = _view.CharacterForward;
            _view.GatherTargets(origin + Vector3.up, range, crowdOnly: false, _awakeningTargets);
            float score = float.PositiveInfinity;
            BladeHitCandidate best = default;
            int solid = LayerMask.GetMask("Default", "Environment");
            foreach (var target in _awakeningTargets)
            {
                if (target.Target == _lastTravelTarget || !(target.Target is ICrowdTarget) || target.Target is IBreakableProp) continue;
                Vector3 delta = Flat(target.Point - origin);
                if (delta.sqrMagnitude > range * range || delta.sqrMagnitude < 0.01f) continue;
                if (Physics.Linecast(origin + Vector3.up, target.Point + Vector3.up * 0.3f, solid, QueryTriggerInteraction.Ignore)) continue;
                float candidate = TinkerTinker.Grunt.MusouRunRules.TravelTargetScore(delta.magnitude, Vector3.Dot(forward, delta));
                if (candidate >= score) continue;
                score = candidate;
                best = target;
            }
            if (best.Target == null)
            {
                AwakeningBladeBurst(3.2f);
                return;
            }

            Vector3 direction = Flat(best.Point - origin).normalized;
            Vector3 landing = best.Point - direction * 1.35f;
            // 足場を確認できた時だけ移る。確認できなくてもその場で刃を当てる。
            if (Physics.Raycast(landing + Vector3.up * 2f, Vector3.down, out var ground, 4f, solid, QueryTriggerInteraction.Ignore)
                && ground.normal.y > 0.55f && Mathf.Abs(ground.point.y - origin.y) < 2f)
            {
                _combatEvents.PublishPlayerDashed();
                _view.Teleport(ground.point, Quaternion.LookRotation(direction));
                _combatEvents.PublishPlayerBlinked();
                _combatEvents.PublishSwingArc(new SwingArc(origin, direction, Vector3.Distance(origin, ground.point), 0f, 0.8f, true));
            }
            _lastTravelTarget = best.Target;
            ApplyHit(best, --_strikeSerial, _view.AttackSettings.GetDamage(4), origin, direction, 4, true, true, false);
        }

        void AwakeningBladeBurst(float range, bool crowdOnly = false)
        {
            Vector3 origin = _view.CharacterPosition;
            _view.GatherTargets(origin + Vector3.up, range, crowdOnly, _awakeningTargets);
            int swing = --_strikeSerial;
            foreach (var candidate in _awakeningTargets)
                ApplyHit(candidate, swing, _view.AttackSettings.GetDamage(4), origin, Flat(candidate.Point - origin), 4, true, false, false, technique: true);
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Spin, origin, _view.CharacterForward, range, 0f, 0f, 0.08f, false));
        }

        // 半径、扇の半角、追加で巻き込む上限、被弾の段階を技ごとに揃える。
        // 【見た目＝判定一致】ここで広げた半径と同じ半径の三日月斬撃波（SwingArc）を必ず描画し、「斬撃波が届いて斬れた」見た目にする。
        static (float Radius, float HalfAngle, int Limit, int Impact) MusouArc(int step, bool heavy, bool special, int airStep = 0)
        {
            if (special) return (7.0f, 75f, 16, 4);
            if (airStep > 0) return (4.2f, 65f, 10, airStep >= 3 ? 3 : 2);
            if (heavy) return (5.5f, 65f, 12, step >= 4 ? 4 : 3);
            if (step == 4) return (5.5f, 75f, 14, 4);
            if (step == 3) return (4.5f, 60f, 10, 2);
            if (step == 2) return (4.0f, 60f, 8, 2);
            if (step == 1) return (3.5f, 55f, 6, 1);
            if (step == PlayerModel.DashAttackStep) return (4.2f, 65f, 10, 2);
            return (0f, 0f, 0, 1);
        }

        void ResolveBladeHits(int step)
        {
            if (Awakened) return; // 渡り斬りは入力時に判定済み。既存のモーションだけを使う。
            // 通常コンボ 3 段目（ARPG の Attack_Combo3）は剣ではなく盾で殴る。この段だけ刃は当てず、盾の判定を出す（強攻撃と空中攻撃は刃で判定する）。
            bool shieldBash = step == 3 && _model.AirAttackStep == 0 && !_model.IsHeavyCombo;
            _view.SweepBlade(_model.IsHitActive && !shieldBash, _bladeHits);
            _view.SweepShield(_model.IsHitActive && shieldBash, _shieldHits);

            int swingId = _model.SwingId;
            Vector3 attackerPos = _view.CharacterPosition;
            Vector3 attackDir = _view.CharacterForward;
            int airStep = _model.AirAttackStep;
            float damage;
            bool finisher;
            bool juggle = false;
            if (airStep > 0)
            {
                // 空中攻撃：1・2 段目はお手玉（空中の雑魚を浮かせ直す）、3 段目の突っ込みは吹き飛ばす締め。
                damage = _view.AirSettings.GetDamage(airStep);
                finisher = airStep >= 3; // 3 段目の突っ込みと、強化の 4 段目（斬り下ろし）は吹き飛ばす締め
                juggle = airStep < 3;
            }
            else
            {
                var atk = _model.IsHeavyCombo && step >= 1 && step <= 4 ? _view.HeavyAttackSettings : _view.AttackSettings;
                damage = atk.GetDamage(step);
                finisher = step == 4 || step == PlayerModel.DashAttackStep || step == PlayerModel.RiposteStep; // 締め・ダッシュ攻撃・致命の反撃は吹き飛ばす
            }

            // 振りの形（敵の被弾の反応を選ぶ）：袈裟斬り・斬り下ろし＝上段、横薙ぎ＝中段、斬り上げ、突き。
            HitShape shape = BladeShape(step, airStep, _model.IsHeavyCombo);
            foreach (var candidate in _bladeHits)
            {
                // 強化「跳躍の衝撃」段階 2：宙にいる雑魚への空中攻撃は 1.3 倍。
                float airborneScale = airStep > 0 ? PerkAirborneScale(candidate.Target) : 1f;
                ApplyHit(candidate, swingId, damage * airborneScale, attackerPos, attackDir, step, finisher, true, false, juggle: juggle, shape: shape);
            }

            // 盾での打撃（3 段目）：のけぞり・押しが大きい鈍い一撃（HitShape.ShieldBash）。吹き飛ばさない。ボスは普通に当たる。
            foreach (var candidate in _shieldHits)
            {
                // 鋼「盾の記憶」で出した盾打ちは技あつかい（大盾を崩す）・体勢を大きく削り、威力も上げる。
                bool memoryBash = SteelIsMemoryBash(swingId + ShieldSwingOffset);
                ApplyHit(candidate, swingId + ShieldSwingOffset, damage * ShieldDamageRatio * (memoryBash ? 1.5f : 1f), attackerPos, attackDir, step, false, true, false, technique: memoryBash, shape: HitShape.ShieldBash);
            }

            // 蹴り（通常コンボ 4 段目は左足の上段蹴り）。剣とは別の一撃として数える（剣で当てた相手にも蹴りが入る）。
            // 番号は刃の一振りと重ならない大きな値を足す（正の値のまま＝チュートリアルの「通常攻撃のヒット」にも数える）。
            _view.SweepKick(_model.IsKickActive, _kickHits);
            foreach (var candidate in _kickHits)
            {
                ApplyHit(candidate, swingId + KickSwingOffset, damage * KickDamageRatio, attackerPos, attackDir, step, true, true, false, shape: HitShape.Kick);
            }

            // 鋼「返しの刃」：反撃の当たり区間が開いた最初のフレームに、周り 3m の雑魚へも同じ一撃。
            SteelRiposteSplash(step, swingId, damage, attackerPos, attackDir, shape);
            // 強化「飛ぶ刃」：当たり区間が開いた最初のフレームに、前へ斬撃が飛ぶ。
            PerkFlyingBlade(step, swingId);
            // 雷の極み：□ の 4 段目の当たり区間が開いた最初のフレームに、周りへ大落雷。
            ThunderMasteryCheck(step, swingId, airStep);
            // 強化「風の刃」：空中攻撃の当たり区間が開いた最初のフレームに、風の斬撃が前へ飛ぶ。
            PerkWindBlade(airStep, swingId);

            // 無双の薙ぎ払い：当たり区間が開いた最初のフレームに 1 回だけ、前方の扇形の中の雑魚をまとめて斬る。
            // 刃そのものの当たり（上）と同じ一振り（swingId）で登録するので、両方で二重に当たることはない。
            if (_model.IsHitActive && (step > 0 || airStep > 0) && swingId != _lastArcSwingId)
            {
                _lastArcSwingId = swingId;
                var c = _view.CrowdSettings;
                float radius = finisher ? c.FinisherRadius : c.ArcRadius;
                float half = finisher ? c.FinisherHalfAngle : c.ArcHalfAngle;
                int remaining = int.MaxValue;
                if (_musouCombat)
                {
                    var arc = MusouArc(step, airStep == 0 && _model.IsHeavyCombo, false, airStep);
                    if (arc.Limit == 0) return;
                    (radius, half, remaining) = (arc.Radius * AwakeningReach, arc.HalfAngle, arc.Limit);
                }
                // 範囲いっぱいの三日月の光（無双の大きな斬撃）。見た目と判定を一致させるため、無双時は必ず描画する。
                if (_musouCombat || c.ShowSwingArc)
                {
                    _combatEvents.PublishSwingArc(new SwingArc(attackerPos, attackDir, radius,
                        SwingArcRoll(step, airStep, _model.IsHeavyCombo), 1.1f, finisher || _model.IsHeavyCombo));
                }
                // 通常 3 段目：周囲 5m の雑魚を正面へ軽く引き寄せてから 4 段目で一掃しやすくする（吸い込み輪 VFX 付き）。
                if (_musouCombat && step == 3 && airStep == 0 && !_model.IsHeavyCombo)
                    PullNearbyCrowd(attackerPos, attackDir, 5.0f);
                // 通常 4 段目（締め）：各ビルドの祝福カードによる範囲殲滅効果を発動。
                if (step == 4 && airStep == 0 && !_model.IsHeavyCombo)
                    OnNormalFinisherBurst(attackerPos, attackDir, swingId);
                _view.GatherTargets(attackerPos, radius, crowdOnly: true, _areaHits);
                foreach (var candidate in _areaHits)
                {
                    if (!CrowdArc.Contains(attackerPos, attackDir, candidate.Point, radius, half)) continue;
                    float arcScale = airStep > 0 ? PerkAirborneScale(candidate.Target) : 1f;
                    if (ApplyHit(candidate, swingId, damage * arcScale, attackerPos, attackDir, step, finisher, true, false, juggle: juggle, shape: shape)
                        && --remaining == 0) break;
                }
            }
        }

        /// <summary>
        /// 周囲の雑魚をプレイヤー正面の手前へ軽く引き寄せる（バキューム）＋吸い込み風の輪 VFX。
        /// 既存のノックバック物理（Direction に沿った押し）を使うため壁抜けや不自然なワープが起きない。
        /// </summary>
        void PullNearbyCrowd(Vector3 origin, Vector3 forward, float radius)
        {
            Vector3 fwd = Flat(forward);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 focus = origin + fwd * 1.9f;
            int id = --_strikeSerial;
            _view.GatherTargets(origin + Vector3.up, radius, crowdOnly: true, _areaHits);
            foreach (var c in _areaHits)
            {
                Vector3 toFocus = Flat(focus - c.Point);
                if (toFocus.sqrMagnitude < 0.36f) continue; // すでに十分近い敵はそのまま
                ApplyHit(c, id, 4f, origin, toFocus.normalized, 3, launch: false, normalAttack: false, ultimate: false,
                         useRegistry: false, technique: false, shape: HitShape.Slash, quiet: true);
            }
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, focus, fwd, radius * 0.72f, 0f, 0f, 0.04f, false));
        }

        /// <summary>
        /// スキルの一撃（PlayerSkillMoveset）：スキルのクリップ進捗が各一撃の Time を越えたフレームに 1 回ずつ出す。
        /// 形（円・扇・飛ぶ斬撃）で相手を集めて当て、演出の合図（SkillCue）を流す。スキルの当たりは雑魚にもボスにも入る。
        /// </summary>
        void ResolveSkillStrikes(int skillIndex)
        {
            if (skillIndex != _strikeSkillIndex) { _strikeSkillIndex = skillIndex; _lastStrikeNT = 0f; BeginResonantSkill(skillIndex); }
            if (skillIndex == 0) return;
            float nt = _view.GetCurrentSkillNormalizedTime(skillIndex);
            if (nt < 0f) return; // 遷移中（進捗が取れない）は待つ。取れた最初のフレームで、それまでに越えた一撃をまとめて出す

            var strikes = _view.SkillMoveset.Get(skillIndex);
            bool ultimate = skillIndex == PlayerModel.UltimateSkillIndex;
            bool charge = PlayerModel.IsChargeIndex(skillIndex);
            if (strikes != null)
            {
                foreach (var strike in strikes)
                {
                    if (!strike.CrossedBetween(_lastStrikeNT, nt)) continue;
                    if (_musouCombat && charge && _lastStrikeNT <= 0.01f)
                        PullNearbyCrowd(_view.CharacterPosition, _view.CharacterForward, 5.5f);
                    PurifyBeforeStrike(skillIndex); // 祓い：大断（ランドクラッシュの一撃の前に印の付いた敵を弾きへ予約）
                    ExecuteStrike(strike, ultimate, charge, resonance: _resonantCast);
                    // 残光ミラージュ：分身 2 体が同じ一撃を遅れてなぞる（40%）。
                    if (skillIndex == SpecialSets.MirageSkillIndex) AfterglowScheduleEchoes(strike);
                    // 灯の精レギオン：剣の一撃ごとに、精が全員 近くの敵へ突撃する。
                    if (skillIndex == SpecialSets.WispLegionSkillIndex) WispLegionVolley();
                }
            }
            // 残光シャドウスラスト：駆け抜ける間、通り道の相手を毎フレーム調べて 1 回ずつ斬る。
            if (skillIndex == SpecialSets.ShadowThrustSkillIndex) ResolveShadowSweep(nt);
            // 氷フロストブルーム：最後の一撃（進捗 0.69）で、範囲内の凍った敵を全員砕く。
            if (skillIndex == SpecialSets.FrostBloomSkillIndex && _lastStrikeNT < PerkEffects.FrostBloomShatterAt && nt >= PerkEffects.FrostBloomShatterAt) FrostBloomShatter();
            // 灯の精ウィスプショット：剣を振り下ろす進捗 0.47 で、精が全員 扇に前へ飛ぶ。
            if (skillIndex == SpecialSets.WispShotSkillIndex && _lastStrikeNT < PerkEffects.WispShotAt && nt >= PerkEffects.WispShotAt) WispShotVolley();
            _lastStrikeNT = nt;
        }

        /// <summary>
        /// 振りの弧の傾き(度)。モーションの振りの形に合わせる：通常＝袈裟 → 逆袈裟 → 横薙ぎ、強攻撃＝重い袈裟 → 斬り上げ → 斬り下ろし、
        /// 空中＝斬り上げ → 縦の斬り下ろし → 横の突っ込み。締め・ダッシュ攻撃は水平（周りをまとめて薙ぐ）。
        /// </summary>
        static float SwingArcRoll(int step, int airStep, bool heavyCombo)
        {
            if (airStep > 0) return airStep switch { 1 => 70f, 2 => -80f, _ => 0f };
            if (heavyCombo) return step switch { 1 => -45f, 2 => 55f, 3 => -65f, _ => 0f };
            return step switch { 1 => -35f, 2 => 35f, 3 => 0f, PlayerModel.RiposteStep => -20f, _ => 0f };
        }

        /// <summary>
        /// 刃の一振りの形（2026-10-23、敵の被弾の反応を振りに合わせる）。振りの傾き（SwingArcRoll）と同じ見立て：
        /// 通常 1 段目＝袈裟斬り（上段）、2・3 段目＝逆袈裟・横薙ぎ（中段）／強攻撃 1＝横、2＝斬り上げ、3＝斬り下ろし（上段）、4＝横薙ぎ／
        /// ダッシュ攻撃・致命の反撃＝突き／空中 1＝斬り上げ、2＝斬り下ろし、3＝突っ込み（突き）。
        /// </summary>
        public static HitShape BladeShape(int step, int airStep, bool heavyCombo)
        {
            if (airStep > 0) return airStep switch { 1 => HitShape.Rising, 2 or 4 => HitShape.Overhead, _ => HitShape.Thrust };
            if (step == PlayerModel.DashAttackStep || step == PlayerModel.RiposteStep) return HitShape.Thrust;
            if (heavyCombo) return step switch { 2 => HitShape.Rising, 3 => HitShape.Overhead, _ => HitShape.Slash };
            return step == 1 ? HitShape.Overhead : HitShape.Slash;
        }

        /// <summary>技の一撃の形：打ち上げ＝斬り上げ、地面を叩く衝撃波・光の柱・締め＝衝撃波、回転斬り＝回転、斬撃の弧・飛ぶ斬撃＝横薙ぎ。</summary>
        public static HitShape StrikeShape(in SkillStrike strike)
        {
            if (strike.Juggle) return HitShape.Rising;
            return strike.Fx switch
            {
                SkillFxKind.Shockwave or SkillFxKind.Pillar or SkillFxKind.Finale => HitShape.Blast,
                SkillFxKind.Spin => HitShape.Spin,
                _ => HitShape.Slash,
            };
        }

        /// <summary>技の範囲の倍率（PlayerCrowdSettings.SkillRangeScale、0 以下は 1）。</summary>
        float SkillRangeScale => _view.CrowdSettings.SkillRangeScale > 0f ? _view.CrowdSettings.SkillRangeScale : 1f;

        /// <param name="charge">派生攻撃の一撃（通常攻撃の延長なので、当てると気力が戻る＝normalAttack 扱い）。</param>
        /// <param name="damageScale">ダメージの倍率（残光ミラージュの分身は 0.4）。</param>
        /// <param name="originOverride">一撃の中心にする位置（分身＝ずれて再生される時の、その時のプレイヤーの位置）。null なら今の位置。</param>
        /// <param name="forwardOverride">一撃の向き（同上）。</param>
        /// <param name="echo">分身の一撃か（ヒットストップ・画面の演出は出さない。揺れも 0）。</param>
        void ExecuteStrike(in SkillStrike original, bool ultimate, bool charge = false, float damageScale = 1f,
                           Vector3? originOverride = null, Vector3? forwardOverride = null, bool echo = false,
                           ResonantCast resonance = null, bool l2Echo = false)
        {
            // 技の範囲を倍率で広げる（半径・前へのずれ・飛ぶ斬撃の幅と飛距離）。演出の大きさも SkillCue の半径で一緒に大きくなる。
            float k = SkillRangeScale;
            var strike = original;
            strike.Radius *= k;
            strike.Offset *= k;
            strike.WaveDistance *= k;
            strike.Damage *= damageScale;
            Vector3 origin = originOverride ?? _view.CharacterPosition;
            Vector3 forward = Flat(forwardOverride ?? _view.CharacterForward);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            if (resonance != null)
            {
                strike.Damage *= resonance.DamageScale;
                if (resonance.Family == PerkFamily.Sky)
                {
                    strike.Juggle = true;
                    strike.Launch = true;
                }
                if (resonance.Family == PerkFamily.Afterglow)
                    _resonantEchoes.Add((Time.time + AfterglowSkillRules.DelaySeconds, original, origin, forward, resonance.Mastery));
            }
            bool contacted = false;
            // 氷の L2 は凍結を先に成立させるため、雑魚をこの一撃で宙に上げない。
            float chill = resonance?.Family == PerkFamily.Frost ? 0f : -1f;
            int id = --_strikeSerial;
            Vector3 center = origin;
            // 今の技が特殊攻撃の組のもの（強化特殊攻撃など）か：当てても特殊ゲージは溜まらず、強化「崩しの一撃」が効く。
            bool special = !l2Echo && _model.SpecialSet.OwnsSkill(_model.SkillIndex.CurrentValue);
            if (special) strike.Damage *= DifficultyTuning.SpecialDamageScale; // 難度調整：特殊攻撃・強化特殊攻撃（全ビルド）は ×0.8
            if (!l2Echo) strike.Damage = SteelOverrideStrikeDamage(strike.Damage); // 鋼：不動の構えの大反撃は「自動パリィした数 × 20」

            // 第1章では雑魚への範囲判定を前方の扇にまとめ、元の判定と合算して上限を超えないようにする。
            bool useMusouFan = _musouCombat && !ultimate && (!echo || l2Echo) && strike.Shape != SkillShape.Wave;
            switch (strike.Shape)
            {
                case SkillShape.Circle:
                    center = origin + forward * strike.Offset;
                    // 食らい判定は腰の高さにあるので、少し上から集める。
                    _view.GatherTargets(center + Vector3.up, strike.Radius, crowdOnly: false, _areaHits);
                    foreach (var c in _areaHits)
                    {
                        if (useMusouFan && c.Target is ICrowdTarget) continue;
                        // 吹き飛ぶ向き＝中心から外へ（衝撃波で周りが放射状に飛ぶ）。
                        if (ApplyHit(c, id, strike.Damage, center, Flat(c.Point - center), 4, strike.Launch, charge, ultimate, juggle: strike.Juggle, technique: true,
                                     shape: StrikeShape(strike), special: special, quiet: echo, chill: chill, noReaction: chill == 0f && c.Target is IFrostable))
                        {
                            contacted = true;
                            if (resonance != null) ResonantSkillHit(resonance, c);
                        }
                    }
                    break;

                case SkillShape.Fan:
                    _view.GatherTargets(origin + Vector3.up, strike.Radius, crowdOnly: false, _areaHits);
                    foreach (var c in _areaHits)
                    {
                        if (useMusouFan && c.Target is ICrowdTarget) continue;
                        if (!CrowdArc.Contains(origin, forward, c.Point, strike.Radius, strike.HalfAngle)) continue;
                        if (ApplyHit(c, id, strike.Damage, origin, forward, 4, strike.Launch, charge, ultimate, juggle: strike.Juggle, technique: true,
                                     shape: StrikeShape(strike), special: special, quiet: echo, chill: chill, noReaction: chill == 0f && c.Target is IFrostable))
                        {
                            contacted = true;
                            if (resonance != null) ResonantSkillHit(resonance, c);
                        }
                    }
                    break;

                case SkillShape.Wave:
                    // 飛ぶ斬撃：少し前から出して、毎フレーム進めながら通り道の相手を斬る（TickSlashWaves）。
                    center = origin + forward * 0.8f;
                    _waves.Add(new SlashWave
                    {
                        Position = center,
                        Direction = forward,
                        Remaining = strike.WaveDistance,
                        Speed = Mathf.Max(1f, strike.WaveSpeed),
                        HalfWidth = strike.Radius,
                        Damage = strike.Damage,
                        Id = id,
                        Ultimate = ultimate,
                        Special = special,
                        Resonance = resonance,
                        QuietResonantEcho = l2Echo,
                        Juggle = resonance?.Family == PerkFamily.Sky,
                    });
                    break;
            }

            // 炎：技の着弾点に炎の線・火柱（炎の特殊攻撃・極み）。
            FireOnStrike(strike, origin, forward, center, echo);
            if (useMusouFan)
            {
                var arc = MusouArc(4, false, true);
                int remaining = arc.Limit;
                float radius = arc.Radius * AwakeningReach;
                _view.GatherTargets(origin + Vector3.up, radius, crowdOnly: true, _areaHits);
                foreach (var c in _areaHits)
                {
                    if (!CrowdArc.Contains(origin, forward, c.Point, radius, arc.HalfAngle)) continue;
                    bool sky = resonance?.Family == PerkFamily.Sky;
                    if (!ApplyHit(c, id, strike.Damage, origin, forward, 4, !sky || strike.Launch, charge, false,
                                  technique: true, shape: StrikeShape(strike), special: special, juggle: sky, quiet: l2Echo, chill: chill, noReaction: chill == 0f && c.Target is IFrostable)) continue;
                    contacted = true;
                    if (resonance != null) ResonantSkillHit(resonance, c);
                    if (--remaining == 0) break;
                }
            }

            if (contacted && resonance?.Family == PerkFamily.Fire) ResonantFireAt(center, resonance.Mastery);
            if (strike.Fx != SkillFxKind.None)
            {
                _combatEvents.PublishSkillCue(new SkillCue(strike.Fx, center, forward, strike.Radius,
                                                           strike.WaveDistance, strike.WaveSpeed, echo ? 0f : strike.Shake, ultimate,
                                                           resonance != null ? AuraStyle.For(resonance.Family).Tint :
                                                               l2Echo ? AuraStyle.For(PerkFamily.Afterglow).Tint : (Color?)null,
                                                           l2Echo));
            }
        }

        /// <summary>飛んでいる斬撃を進め、通り道（幅 HalfWidth×2）の相手に 1 回ずつ当てる。</summary>
        void TickSlashWaves(float dt)
        {
            TickResonantEchoes();
            for (int w = _waves.Count - 1; w >= 0; w--)
            {
                var wave = _waves[w];
                float step = Mathf.Min(wave.Remaining, wave.Speed * dt);
                // 進んだ区間を、幅の半分おきの球で埋めて集める（速くても間をすり抜けない）。
                int samples = Mathf.Max(1, Mathf.CeilToInt(step / Mathf.Max(0.3f, wave.HalfWidth)));
                for (int k = 1; k <= samples; k++)
                {
                    Vector3 p = wave.Position + wave.Direction * (step * k / samples);
                    _view.GatherTargets(p + Vector3.up, wave.HalfWidth, crowdOnly: false, _areaHits);
                    foreach (var c in _areaHits)
                    {
                        if (!wave.Hit.Add(c.Target)) continue; // この斬撃では 1 回だけ
                        if (!ApplyHit(c, wave.Id, wave.Damage, p, wave.Direction, 4, wave.Launch, false, wave.Ultimate,
                                      useRegistry: false, technique: true, special: wave.Special, juggle: wave.Juggle, quiet: wave.QuietResonantEcho,
                                      chill: wave.Resonance?.Family == PerkFamily.Frost ? 0f : -1f,
                                      noReaction: wave.Resonance?.Family == PerkFamily.Frost && c.Target is IFrostable)) continue;
                        if (wave.Resonance != null) ResonantSkillHit(wave.Resonance, c);
                        if (wave.Resonance?.Family == PerkFamily.Fire && !wave.LeftResonantFire)
                        {
                            wave.LeftResonantFire = true;
                            ResonantFireAt(p, wave.Resonance.Mastery);
                        }
                    }
                }
                wave.Position += wave.Direction * step;
                wave.Remaining -= step;
                if (wave.Remaining <= 0f) _waves.RemoveAt(w);
            }
        }

        /// <param name="normalAttack">通常攻撃の当たりか（気力が戻る）。</param>
        /// <param name="noReaction">反応なしの当たり（炎の継続ダメージ）。敵はダメージだけ受け、のけぞり・押し・攻撃の中断が起きない（<see cref="HitInfo.NoReaction"/>）。</param>
        /// <param name="noFreeze">ヒットストップ（自分・相手の止まり）だけ出さない（シャドウスラストの駆け抜け・時間停止の連斬は止まってはいけない）。演出（閃光・火花）は出る。</param>
        /// <param name="ultimate">無双乱舞の当たりか（無双ゲージは溜まらない）。</param>
        /// <param name="useRegistry">「同じ一振りで同じ相手に 1 回」の記録を使うか（飛ぶ斬撃は自前で持つので false）。</param>
        /// <param name="juggle">お手玉（空中の雑魚を浮かせ直す／打ち上げなら真上へ）。</param>
        /// <param name="technique">技（スキル・派生・無双乱舞・急降下斬り）の一撃か（重装兵の大盾を貫く）。</param>
        /// <param name="shape">一撃の形（上段・突き・足払い・回転・衝撃波…）。敵の被弾の反応を選ぶ（2026-10-23）。</param>
        bool ApplyHit(in BladeHitCandidate candidate, int swingId, float damage, Vector3 attackerPos, Vector3 attackDir, int step, bool launch,
                      bool normalAttack, bool ultimate, bool useRegistry = true, bool juggle = false, bool technique = false,
                      HitShape shape = HitShape.Slash, bool special = false, bool quiet = false, bool noFreeze = false, float chill = -1f, bool noReaction = false)
        {
            _wispApplyAccepted = false; // 灯の精：この一撃が受理されたかを呼び出し側へ返す（PlayerPresenter.Wisp）
            if (useRegistry && !_hitRegistry.TryRegister(swingId, candidate.Target)) return false;
            // 強攻撃（△ のコンボ）の刃の当たり：技ではないが重い手応えを出す（ヒットストップ・揺れ）。
            bool heavy = !technique && _model.IsHeavyCombo && step >= 1 && step <= 4;
            bool isBossTarget = !(candidate.Target is ICrowdTarget);
            float bossSlayer = isBossTarget && _perks.Enabled ? PerkEffects.BossSlayerScale(_perks.LevelOf(PerkIds.BossSlayer)) : 1f;
            float finisherScale = _perks.Enabled && normalAttack && !heavy && !special && !ultimate && step == 4
                ? PerkEffects.FinisherMasteryScale(_perks.LevelOf(PerkIds.FinisherMastery)) : 1f;
            float staggerScale = _perks.Enabled && candidate.Target is IExecutionTarget execTarget && execTarget.CanExecute
                ? PerkEffects.StaggerCrusherScale(_perks.LevelOf(PerkIds.StaggerCrusher)) : 1f;
            float goldDespDmg = _perks.Enabled && _perks.LevelOf(PerkIds.GoldEmberDesperation) > 0 && HpRatio <= 0.35f ? 1.5f : 1f;
            var hit = new HitInfo
            {
                // 当たった部位の倍率を掛ける（ボスの頭など弱点は多く入る）。
                // 成長の倍率：筋力×剣の鍛錬（全部）、技量（致命の反撃）、灯（技＝スキル・無双乱舞・急降下斬り・飛ぶ斬撃。派生攻撃は通常攻撃扱い）。
                Damage = damage * candidate.DamageMultiplier
                         * (step == PlayerModel.RiposteStep && _model.IsDodgeCounter ? DodgeCounterDamageScale : 1f)
                         * (Awakened ? TinkerTinker.Grunt.MusouRunRules.AwakeningDamage : 1f)
                         * PerkDamageScale(swingId) // 強化「見切り」段階 2：すり抜けた後の最初の一撃
                         * (heavy ? DifficultyTuning.SpecialDamageScale : 1f) // 難度調整：ヘビースラッシュ（既定の特殊攻撃＝強攻撃の経路）
                         * (normalAttack && !heavy && !special && !ultimate ? DifficultyTuning.NormalAttackDamageScale : 1f) // 通常攻撃（弱コンボ・空中コンボ）火力 +35%
                         * finisherScale // 共通祝福「一閃の極意」：通常 4 段目 1.25 / 1.50 倍
                         * staggerScale  // 共通祝福「体幹砕き」：ダウン・ブレイク中 1.30 / 1.60 倍
                         * SteelMemoryDamageMultiplier(swingId) // 金剛祝福「蓄剛」：盾打ち 1.35 / 1.60 倍
                         * goldDespDmg   // 金の祝福「背水の熾火」：命火 35% 以下で 1.5 倍
                         * DifficultyTuning.PlayerDamageScale // 難度調整：プレイヤーの与ダメージ全般 ×0.85（ここ 1 か所だけ）
                         * BerserkDamageScale() // 狂戦士：背水（HP が減るほど強い）・怒りの窓・ブラッドラッシュ 2 倍
                         * FrostDamageScale(candidate.Target) // 氷：凍っている相手には 1.3 倍
                         * PurifyDamageScale(candidate.Target) // 祓い：印の付いた敵へ 1.1/1.2 倍（灯の裁き）
                         * SteelRiposteScale(step) // 鋼：返しの刃（反撃 1.3/1.6 倍）
                         // 熾火フィーバー：段ごとに ATK +15/30/50%。無双も同じ段の倍率にそろえた（12-06。以前の無双は連撃 100 まで
                         // なだらかに 1.6 倍で、札の「ATK +15%」と実際の値が合わず、段に届く手応えも無かった）。
                         * TinkerTinker.CombatHud.EmberFeverRules.DamageMultiplier(_combo != null ? _combo.FeverCount : 0)
                         * EliteDamageScale(candidate.Target) // 祝福「首狩り」：精鋭へ 1.3/1.6 倍
                         * bossSlayer // 共通祝福「大物狩り」：使徒・聖骸へ 1.15/1.30 倍
                         * (_musouCombat && !isBossTarget ? 0.80f : 1f) // 無双の雑魚戦バランス：通常 1 発即死を防ぎ、聖印・状態異常・ビルド起爆を活かす（2〜3 発で爽快に撃破）
                         * (_perks.Enabled ? PerkEffects.ResonanceDamageScale(_perks.Build.CurrentValue) : 1f) // 系統共鳴 +15% / 大共鳴 +30%
                         * GoldDamageScale,
                // 強化「崩しの一撃」段階 2：強攻撃のボスの体勢の削り +30%。
                PoiseScale = (heavy || special ? PerkEffects.BreakerPoiseScale(_perks.LevelOf(PerkIds.Breaker)) : 1f) * SteelPoiseScale() * bossSlayer, // 鋼：シールドチャージは体勢を 3 倍削る
                Point = candidate.Point,
                Direction = attackDir.sqrMagnitude > 1e-4f ? attackDir.normalized : _view.CharacterForward,
                AttackerPosition = attackerPos,
                AttackStep = step,
                SwingId = swingId,
                // v3 は覚醒中の当たりを全部吹き飛ばしにしていた（盾・重装も □ で崩れ、□連打で全部片付く原因）。v4 は技の指定どおり。
                Launch = launch || (Awakened && TinkerTinker.Grunt.MusouRunRules.AwakeningWarpEnabled),
                Juggle = juggle && !Awakened,
                // 強化「崩しの一撃」：強攻撃（△）の当たりを技あつかいにして、盾・大盾を崩す。
                Technique = technique || (heavy && PerkEffects.BreakerIsTechnique(_perks.LevelOf(PerkIds.Breaker))),
                Heavy = heavy,
                NoReaction = noReaction, // 継続ダメージの tick：のけぞり・押し・反応なし（死亡は通常どおり）
                Shape = shape,
                Part = candidate.Part,
                BreakKey = candidate.BreakKey,
                MusouImpact = _musouCombat && candidate.Target is ICrowdTarget && !juggle && !quiet && !noReaction
                    ? Mathf.Min(4, MusouArc(step, _model.IsHeavyCombo, technique).Impact + (Awakened ? 1 : 0)) : 0,
            };
            if (candidate.Target.ReceiveHit(hit))
            {
                if (finisherScale > 1.01f && !quiet)
                    NotifyPerkProc(PerkIds.FinisherMastery, PerkFamily.Common, "一閃の極意", "4段目強化");
                if (staggerScale > 1.01f && !quiet)
                    NotifyPerkProc(PerkIds.StaggerCrusher, PerkFamily.Common, "体幹砕き", "ダウン追撃強化");
                // 金の祝福「双刃の誓い」：通常攻撃ヒット時に威力 45% の追加追撃を即座に入れ、連撃も +1 する。
                if (_perks.Enabled && normalAttack && !heavy && !special && !ultimate && !quiet && !noReaction
                    && _perks.LevelOf(PerkIds.GoldTwinBlade) > 0)
                {
                    var echo = hit;
                    echo.Damage = hit.Damage * 0.45f;
                    echo.SwingId = --_strikeSerial;
                    echo.NoReaction = true;
                    if (candidate.Target.ReceiveHit(echo))
                    {
                        _combatEvents.PublishPlayerHit(echo);
                        NotifyGoldProc(PerkIds.GoldTwinBlade, "双刃の誓い", "追撃斬撃");
                    }
                }
                _wispApplyAccepted = true;
                BerserkOnHitAccepted(); // 狂戦士ラストフューリー：当たった敵 1 体ごとに HP を戻す
                _resources.OnHitLanded(normalAttack, ultimate, _view.ResourceSettings, candidate.Target is ICrowdTarget);
                // 無双の雑魚戦回転率アップ：雑魚ヒット時は気力・特殊ゲージを実質 1.25 倍相当で回復し、スキル＆強化特殊をガンガン回せるようにする（ボス戦は 0.75 倍のまま）。
                if (_musouCombat && candidate.Target is ICrowdTarget)
                {
                    if (normalAttack) _resources.AddSpirit(_view.ResourceSettings.SpiritPerHit * (0.50f / DifficultyTuning.SpiritGainScale), _view.ResourceSettings);
                    if (!heavy && !special) _resources.AddSpecial(_view.ResourceSettings.PerHit * (0.50f / DifficultyTuning.SpecialGaugeGainScale), _view.ResourceSettings);
                }
                // 無双のボス戦（使徒・聖骸）：雑魚がいない 1 対 1 でも攻撃を当て続ければ覚醒が溜まるようにする。
                if (_musouCombat && !Awakened && !quiet && isBossTarget)
                    _resources.AddMusou(TinkerTinker.Grunt.MusouRunRules.AwakeningGaugePerBossHit * SwiftChargeScale, _view.ResourceSettings);
                // 特殊ゲージ：当てるたびに +3。ただし特殊攻撃・強化特殊攻撃自身の当たりでは溜めない（連発の循環を防ぐ）。
                if (!heavy && !special) _resources.AddSpecialOnHit(_view.ResourceSettings);
                // 多段の 2 回目以降は止めない（0.12 秒おきに相手が止まるとボスがカクついて見える）。
                // quiet＝継続の当たり（竜巻の周期ダメージ・踏み切りの浮かせ）：止まりも画面の演出も出さない（毎回止まると動けなくなる）。
                if (!quiet && !noFreeze) ApplyHitFreeze(candidate.Target, swingId, launch, technique, ultimate, heavy);
                if (!quiet) _combatEvents.PublishPlayerHit(hit);
                // 氷：冷えを足す（chill 指定があればそれ、無ければ今の技・霜の刃から。0＝足さない）。倒した相手には足さない（FrostApplyChill が生死を見る）。
                float chillAmount = chill >= 0f ? chill : FrostChillForHit(technique, special, heavy, normalAttack, quiet);
                FrostApplyChill(candidate.Target, chillAmount);
                // 雷：帯電を足し、満タンなら落雷・連鎖（入れ子の ApplyHit が _wispApplyAccepted を書き換えるので、この一撃の結果に戻す）。
                ThunderOnHit(candidate, swingId, normalAttack, technique, special, heavy, quiet);
                // 炎：技の当たりなら敵を燃やし、燃えている敵への当たりなら気力を返す（継続ダメージ・爆発の quiet は何もしない）。
                FireOnHit(candidate, technique, quiet);
                // 祓い：印を付け、特殊攻撃なら弾ける印にする（弾け・継続ダメージの quiet な当たりは何もしない）。
                PurifyOnHit(candidate, normalAttack, technique, special, heavy, quiet);
                // 灯の刃：覚醒中の □ の当たりから、刃を 1 本近くの別の敵へ飛ばす（1 振りに 1 本）。
                if (Awakened && normalAttack && !quiet && !TinkerTinker.Grunt.MusouRunRules.AwakeningWarpEnabled)
                    AwakeningChase(candidate, swingId);
                _wispApplyAccepted = true;
                return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------------------------------------------------------------- 致命の一撃

        /// <summary>致命の一撃が届く距離（体の中心から、相手の食らい判定の一番近い点まで。倒れた大きなボスの脇に立てば届く）。</summary>
        const float DeathblowReach = 3.2f;
        /// <summary>
        /// 致命の一撃の元の威力（筋力×剣の鍛錬・技量の致命の倍率・ボスのダウン中の倍率 1.5 が掛かる）。
        /// 致命の反撃（75）の 1.5 倍。育てる前なら 165＝竜の HP の 15% ほど。200 では成長の倍率と掛け合わさり、
        /// 第 3 章の終わりくらいの強さでカエル（HP 1100）を一撃で倒した。
        /// </summary>
        // 2026-11-15 試遊：強過ぎた → 110 → 60（育てる前で竜 HP の 7〜8% ほど。成長の倍率は今まで通り掛かる）。
        const float DeathblowDamage = 60f;
        /// <summary>とどめのモーション（Grab02 1.5 秒）の間、相手を倒れたまま待たせる秒数。</summary>
        const float DeathblowHoldSeconds = 1.6f;

        IDeathblowTarget _deathblowTarget;
        int _deathblowSerial;
        readonly List<BladeHitCandidate> _deathblowHits = new();

        // ---------------------------------------------------------------- 高所からの斬り下ろし・見切り（2026-10-28、TASKS.md C）

        /// <summary>
        /// 斬り下ろしの高さの倍率：ふつうのジャンプからの急降下（〜2.5m）は 1 倍、そこから 5m 高いごとに最大 2.5 倍まで（7.5m 以上）。
        /// 広さも同じ割合で最大 +2m。
        /// </summary>
        const float PlungeMaxScale = 2.5f, PlungeExtraRadius = 2f;

        public static float PlungeHeightScale(float height) =>
            1f + (PlungeMaxScale - 1f) * Mathf.Clamp01((height - PlayerModel.PlungeFromFallHeight) / 5f);

        /// <summary>見切り（回避直後の反撃）の威力：パリィからの断罪（75）の 55%＝約 41。パリィより易しい分だけ軽い。</summary>
        const float DodgeCounterDamageScale = 0.55f;


        // ---------------------------------------------------------------- 倒れた雑魚へのとどめ（2026-10-28、TASKS.md C）
        // 吹き飛ばして倒れた雑魚の近くで □ を押すと、灯葬と同じ突き下ろしを速く・軽く（画面の暗転・LAST RITES の判なし）。
        // 無双の群れの中で □ を連打している時に勝手に出ないよう、コンボの途中では出さず、目の前（±70°・2.2m）の倒れた雑魚だけ。

        /// <summary>倒れた雑魚へのとどめの届く距離と、前の角度（半分）。</summary>
        const float GroundStabReach = 2.2f, GroundStabHalfAngle = 70f;
        /// <summary>突き下ろしの再生倍率（Grab02 1.5 秒 → 約 0.85 秒）・威力（どの雑魚も一撃）・起き上がらずに待たせる秒・踏み込みの秒。</summary>
        const float GroundStabSpeed = 1.8f, GroundStabDamage = 80f, GroundStabHoldSeconds = 1.0f, GroundStabApproachSeconds = 0.25f;

        bool _groundStab; // 今のとどめが倒れた雑魚へのものか

        /// <summary>
        /// 近くのとどめを刺せる相手（ダウン中のボス・武将／体幹を崩した隊長たち／倒れた雑魚）と、その食らい判定の一番近い点。
        /// ボス・組みの相手を倒れた雑魚より優先する（groundStab＝選んだのが倒れた雑魚か）。
        /// </summary>
        bool FindDeathblowTarget(out IDeathblowTarget target, out Vector3 point) => FindDeathblowTarget(out target, out point, out _);

        bool FindDeathblowTarget(out IDeathblowTarget target, out Vector3 point, out bool groundStab)
        {
            target = null;
            point = default;
            groundStab = false;
            Vector3 pos = _view.CharacterPosition;
            Vector3 fwd = Flat(_view.CharacterForward);
            _view.GatherTargets(pos + Vector3.up, DeathblowReach, crowdOnly: false, _deathblowHits);
            float best = float.PositiveInfinity;
            bool bestIsStab = true;
            foreach (var c in _deathblowHits)
            {
                // ボス・機騎士のダウン（致命の一撃）か、体幹を崩した隊長・兵長・重装兵（とどめの組み）か、倒れた雑魚（突き下ろし）。
                bool stab = c.Target is IExecutionTarget e0 && !e0.CanExecute && e0.CanDeathblow;
                bool ok = c.Target is IExecutionTarget e ? (e.CanExecute || stab) : c.Target is IDeathblowTarget t0 && t0.CanDeathblow;
                if (!ok || c.Target is not IDeathblowTarget t) continue;
                // 無双（2026-12-05「雑魚のとどめはテンポが崩れる」）：隊長・雑魚への組み・突き下ろしは出さない。ボスのラストライツだけ残す。
                if (_musouCombat && c.Target is IExecutionTarget) continue;
                if (stab)
                {
                    // 倒れた雑魚：コンボの途中では出さない、目の前の近い相手だけ。
                    if (_model.AttackStep.CurrentValue != 0) continue;
                    Vector3 to = Flat(c.Point - pos);
                    if (to.sqrMagnitude > GroundStabReach * GroundStabReach) continue;
                    if (to.sqrMagnitude > 0.04f && fwd.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, to) > GroundStabHalfAngle) continue;
                    if (target != null && !bestIsStab) continue; // ボス・組みの相手が先に見つかっていれば、そちらを優先
                }
                else if (target != null && bestIsStab)
                {
                    best = float.PositiveInfinity; // 倒れた雑魚よりボス・組みの相手を優先
                }
                float d = Flat(c.Point - pos).sqrMagnitude;
                if (d < best) { best = d; target = t; point = c.Point; bestIsStab = stab; }
            }
            groundStab = target != null && bestIsStab;
            return target != null;
        }

        bool TryStartDeathblow()
        {
            if (!FindDeathblowTarget(out var target, out var point, out bool groundStab)) return false;
            if (!groundStab && target is IExecutionTarget exec) return TryStartExecution(exec, point);
            // 突き下ろしの速さ（倒れた雑魚は速く・軽く）。Model が始めた後の同じ Tick で View が再生し始めるので先に入れる。
            _view.SetDeathblowSpeed(groundStab ? GroundStabSpeed : 1f);
            if (!_model.StartDeathblow()) return false;
            _groundStab = groundStab;
            _deathblowTarget = target;
            target.BeginDeathblow(groundStab ? GroundStabHoldSeconds : DeathblowHoldSeconds);
            _deathblowPoint = point;
            _deathblowApproach = groundStab ? GroundStabApproachSeconds : DeathblowApproachSeconds;
            // 画面が暗くなる溜めの演出はボス・機騎士の灯葬だけ（雑魚へのとどめは流れを止めない）。
            if (!groundStab) _combatEvents.PublishDeathblowStarted(point);
            return true;
        }

        // 【2026-10-21「灯葬のモーションちょっと不自然」】刺せる距離が 3.2m あり、離れた所から足元の 0.9m 先の地面を刺していた（空中を刺す）。
        //   向きも 1 フレームでくるっと変えていた。→ 溜めの間（最初の 0.45 秒）に、相手の食らい判定の一番近い点の 1.1m 手前まで踏み込みながら
        //   滑らかに向き直る＝剣先が相手の体に刺さる。
        const float DeathblowApproachSeconds = 0.45f;
        const float DeathblowStandOff = 1.1f;
        Vector3 _deathblowPoint;
        float _deathblowApproach;

        void TickDeathblowApproach(float dt)
        {
            if (_deathblowApproach <= 0f) return;
            if (_model.ScriptedAction != PlayerScriptedAction.Deathblow) { _deathblowApproach = 0f; return; }
            _deathblowApproach -= dt;
            Vector3 pos = _view.CharacterPosition;
            Vector3 to = Flat(_deathblowPoint - pos);
            if (to.sqrMagnitude < 1e-4f) return;
            Vector3 dir = to.normalized;
            _view.FaceTowards(dir, 900f, dt);
            // 残り時間で割った速さで、一番近い点の手前 1.1m へ（近すぎる時は下がらない）。
            float gap = to.magnitude - DeathblowStandOff;
            if (gap > 0.02f) _view.Displace(dir * Mathf.Min(gap, gap * dt / Mathf.Max(dt, _deathblowApproach + dt)));
        }

        /// <summary>突き下ろした瞬間：大ダメージ＋重い手応え（世界の時間を止める・画面の衝撃）。</summary>
        void LandDeathblow()
        {
            var target = _deathblowTarget;
            _deathblowTarget = null;
            if (target == null) return;
            int swingId = -2_000_000 - (++_deathblowSerial); // 刃・技の番号と重ならない
            // 閃光・火花は剣先が刺さる所（足元の少し前）に出す。食らい判定の一番近い点はカエルの背中の上などになり、刺した所とずれた。
            Vector3 fwd = Flat(_view.CharacterForward);
            Vector3 stab = _view.CharacterPosition + (fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward) * 0.9f + Vector3.up * 0.5f;
            if (_groundStab)
            {
                // 倒れた雑魚へのとどめ：一撃で仕留める重い当たり（灯葬の判・暗転・長い止まりは出さない）。
                var stabHit = new HitInfo
                {
                    Damage = GroundStabDamage,
                    Point = stab,
                    Direction = Vector3.down,
                    AttackerPosition = _view.CharacterPosition,
                    AttackStep = PlayerModel.RiposteStep,
                    SwingId = swingId,
                    Technique = true,
                    Shape = HitShape.Thrust,
                };
                if (!target.ReceiveHit(stabHit)) return;
                _resources.OnHitLanded(true, false, _view.ResourceSettings);
                ApplyHitFreeze(target, swingId, launch: true, technique: false, ultimate: false);
                _hitStop?.Request(0.08f, 0.05f);
                _combatEvents.PublishPlayerHit(stabHit);
                return;
            }
            var hit = new HitInfo
            {
                Damage = DeathblowDamage,
                Point = stab,
                Direction = Vector3.down,
                AttackerPosition = _view.CharacterPosition,
                AttackStep = PlayerModel.RiposteStep, // 演出・音は致命の反撃と同じ格（締めの一撃）
                SwingId = swingId,
                Launch = true,
                Technique = true,
                Deathblow = true,
            };
            if (!target.ReceiveHit(hit)) return;
            _resources.OnHitLanded(true, false, _view.ResourceSettings);
            ApplyHitFreeze(target, swingId, launch: true, technique: true, ultimate: false);
            // 刺した瞬間に世界ごとほぼ止める（0.5 秒・0.03 倍）＝とどめの重さ。2026-10-21「致命の感触が薄い」で 0.22 秒から伸ばした。
            // 画面の衝撃・「致命」の文字・音・光は PlayerHitLanded の Deathblow を見て各 Director が出す。
            // 2026-11-15 試遊：止まりが長過ぎた → 自分 0.5→0.2・相手 0.6→0.25・世界 0.5→0.2 秒（0.03 倍）。
            _view.Freeze(0.2f);
            (target as IHitFreezable)?.Freeze(0.25f);
            _hitStop?.Request(0.2f, 0.03f);
            _combatEvents.PublishPlayerHit(hit);
        }

        // ---------------------------------------------------------------- とどめの組み（2026-10-25）

        /// <summary>
        /// とどめの組みを始める時の、自分と相手の間の距離(m)。元の組のクリップの実測：斬る側は前へ 0.94m（0.25）→ 1.74m（0.41）→ 2.07m（0.81）
        /// 踏み込み（ルートモーションで実際に進む）、斬られる側は後ろへ 1.2〜1.4m 押される（姿勢に焼き込み）。1.8m で始めると、
        /// 斬る瞬間の腰と腰の間が 0.9〜1.3m＝剣が届く間合いになる（1.3m で始めて押される分を捨てていた時は、相手を突き抜けて後ろへ回った）。
        /// </summary>
        const float ExecutionGap = 1.8f;
        /// <summary>途中の斬撃（見た目と手応えだけ）の小さな止まり(秒)と、仕留める一撃の止まり。</summary>
        const float ExecutionCutFreeze = 0.09f, ExecutionFinalFreeze = 0.45f;

        IExecutionTarget _executionTarget;
        int _lastLocoSerial;

        /// <summary>
        /// とどめの組みを始める：相手の方を向き、相手を自分の正面 ExecutionGap の所へこちら向きに置いて斬られる側のモーションを始めさせる。
        /// 画面が暗くなる演出は致命の一撃と同じ合図（DeathblowStarted）。
        /// </summary>
        bool TryStartExecution(IExecutionTarget target, Vector3 point)
        {
            Vector3 pos = _view.CharacterPosition;
            Vector3 to = Flat(target.ExecutionAnchor - pos);
            if (to.sqrMagnitude < 1e-4f) to = Flat(_view.CharacterForward);
            if (!_model.StartExecution()) return false;
            Vector3 dir = to.normalized;
            _view.SnapFacing(dir);
            target.BeginExecution(pos + dir * ExecutionGap, -dir);
            _executionTarget = target;
            _combatEvents.PublishDeathblowStarted(point);
            // 組みの長さ（斬る側 5.8 秒を 2 倍速、操作を返すまで）＋崩れ落ちを見届ける少し。
            // カメラは二人が組み合う所（自分は約 1.7m 踏み込み、相手は約 1.2m 押される）を真ん中に撮る。
            _combatEvents.PublishExecutionStarted(new ExecutionShot(pos + dir * 1.2f, pos + dir * (ExecutionGap + 1.0f),
                                                                    5.83f / 2f * PlayerModel.ExecutionEndPoint + 0.35f));
            return true;
        }

        /// <summary>とどめの組みの一撃。最後（仕留める一撃）は致命の一撃と同じ重さ、それ以外は短い止まりと火花だけ。</summary>
        void LandExecution(int index)
        {
            var target = _executionTarget;
            if (target == null) return;
            bool final = index >= PlayerModel.ExecutionHitPoints.Length - 1;
            Vector3 fwd = Flat(_view.CharacterForward);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            int swingId = -3_000_000 - (++_deathblowSerial * 8) - index; // 刃・技・致命の一撃の番号と重ならない
            var hit = new HitInfo
            {
                Damage = final ? 9999f : 0f, // 仕留める（HP に関係なく倒れる）
                Point = _view.CharacterPosition + fwd * 0.8f + Vector3.up * 1.1f, // 踏み込んだ自分の剣の先あたり
                Direction = fwd,
                AttackerPosition = _view.CharacterPosition,
                AttackStep = final ? PlayerModel.RiposteStep : 2,
                SwingId = swingId,
                Launch = final,
                Technique = final,
                Deathblow = final,
                Execution = true,
                Shape = HitShape.Slash,
            };
            if (!final)
            {
                // 途中の斬撃：相手は組のモーションのまま（ReceiveHit しない）。火花・音・短い止まりで「斬っている」手応えだけ出す。
                _view.Freeze(ExecutionCutFreeze);
                (target as IHitFreezable)?.Freeze(ExecutionCutFreeze + 0.03f);
                _combatEvents.PublishPlayerHit(hit);
                return;
            }
            _executionTarget = null;
            if (!target.ReceiveHit(hit)) return;
            _resources.OnHitLanded(true, false, _view.ResourceSettings);
            _view.Freeze(ExecutionFinalFreeze);
            (target as IHitFreezable)?.Freeze(ExecutionFinalFreeze + 0.1f);
            _hitStop?.Request(0.4f, 0.03f);
            _combatEvents.PublishPlayerHit(hit);
        }

        // ---------------------------------------------------------------- 局所ヒットストップ

        /// <summary>
        /// ヒットストップ（当たった相手と自分のアニメを一瞬止める＋重い一撃は世界の時間も落とす）。長さは実時間。
        ///
        /// 【2026-10-21 に強めた】2026-10-14 に技を長くしたが、試遊で「スキル・△の技・無双にヒットストップがほしい（前も言った）」と言われた。
        ///   原因：①△ の強攻撃コンボは「技」扱いでなく、通常の振りと同じ 0.07 秒しか止まらなかった
        ///         ②世界の時間を落とすのが 0.05 秒（60fps で 3 フレーム）で、ほとんど感じられなかった。
        ///   → 段を 4 つに分けた。
        /// 【同日 2 回目：モンハン寄りに】「モンハンを参考にしたら結構長めに止める（時間経過をかなり少なくしている）、攻撃の重さはかなり感じる」。
        ///   モンハンは斬った側と斬られた側のアニメを重い一撃ほど長く（大剣の溜め斬りで 0.3 秒前後）ほぼ止め、周りの世界は動かし続ける。
        ///   → 自分と相手の止まりを 1.5〜2 倍に延ばし、止まった後は AnimatorFreeze.RecoverSeconds（0.08 秒）かけて速さを戻す（食い込んでから振り抜ける粘り）。
        ///   世界全体の止まりは重い一撃の最初の当たりだけ（群れを斬ってもカクつかないよう、普通の振りでは止めない）。
        ///     通常（□）            自分 0.08 / 締め 0.15。世界は止めない。
        ///     強攻撃（△）          自分 0.18 / 締め 0.28、世界 0.07 / 締め 0.12（0.04 倍）。
        ///     技（スキル・派生攻撃・急降下・飛ぶ斬撃）  自分 0.2 / 締め 0.32、世界 0.1 / 締め 0.18。
        ///     無双乱舞            斬り 0.12・世界 0.06／締め 0.42・世界 0.38（0.08 倍＝止まってから砕ける見せ場）。
        ///   相手は自分より 0.04 秒長く＝斬った手応えが相手に残る。同じ振りの 2 体目以降は相手だけ止める（自分が何度も止まると群れでカクつく）。
        /// </summary>
#if UNITY_EDITOR
        /// <summary>
        /// 【エディタだけ・発表の比較動画用】true の間は 2026-10-16 時点（試遊の指摘を受ける前）のヒットストップに戻す。
        /// 撮影ツール（ProgressClipRecorder）が前後の比較を撮るために切り替える。ビルドには入らない。
        /// </summary>
        public static bool DebugLegacyHitstop;
#endif

        void ApplyHitFreeze(IHittable target, int swingId, bool launch, bool technique, bool ultimate, bool heavy = false)
        {
#if UNITY_EDITOR
            if (DebugLegacyHitstop)
            {
                // 以前の値：自分の Animator だけ 0.07 秒（締め 0.11）、技 0.11 / 0.16、無双乱舞 0.09 / 0.2、相手は +0.02 秒。
                // 世界を止めるのは技（0.05 / 0.1 秒）と無双乱舞の締め（0.14 秒）だけ。
                float old = ultimate ? (launch ? 0.2f : 0.09f) : technique ? (launch ? 0.16f : 0.11f) : launch ? 0.11f : 0.07f;
                if (target is IHitFreezable oldVictim) oldVictim.Freeze(old + 0.02f);
                if (swingId == _lastFreezeSwing) return;
                _lastFreezeSwing = swingId;
                _view.Freeze(old);
                if (_hitStop == null) return;
                if (ultimate && launch) _hitStop.Request(0.14f, 0.05f);
                else if (technique && !ultimate) _hitStop.Request(launch ? 0.1f : 0.05f, 0.05f);
                return;
            }
#endif
            // 【2026-10-21 4 回目「もっとがっつり止めていい。目に見えてわかるぐらい」】自分と相手の止まりをさらに 1.5 倍前後、
            //   世界の止まりも長く深く（0.02 倍＝ほぼ静止）。1 振りに 1 回だけなので、群れを斬っても 1 振りごとに 1 回の「ガッ」になる。
            float stop = ultimate ? (launch ? 0.6f : 0.16f)
                       : technique ? (launch ? 0.45f : 0.3f)
                       : heavy ? (launch ? 0.4f : 0.26f)
                       : launch ? 0.24f : 0.13f;
            if (target is IHitFreezable victim) victim.Freeze(stop + 0.05f);
            if (swingId == _lastFreezeSwing) return;
            _lastFreezeSwing = swingId;
            _view.Freeze(stop);
            if (_hitStop == null) return;
            // 世界の時間を一瞬落とす（その振り・その一撃の最初の当たりだけ）：画面全体がぐっと止まる重さ。
            // 【2026-10-21 3 回目「ヒットストップ薄い、コントローラーの振動はしっかりしているのに」】通常攻撃（□）は世界を止めておらず、
            //   周りの雑魚・カメラ・斬った雑魚の押し出しが動き続けて止まりがかき消されていた → □ も 1 振り 1 回だけ短く止める（0.06 秒、
            //   締め 0.1 秒）。振動（0.07 秒）と同じくらいの長さにそろえる。1 振りに 1 回なので群れを斬ってもカクつきは 1 振り 1 回。
            if (ultimate) _hitStop.Request(launch ? 0.55f : 0.1f, 0.02f);
            else if (technique) _hitStop.Request(launch ? 0.3f : 0.18f, 0.02f);
            else if (heavy) _hitStop.Request(launch ? 0.24f : 0.15f, 0.02f);
            else _hitStop.Request(launch ? 0.16f : 0.1f, 0.03f);
        }

        readonly TinkerTinker.CombatFx.HitStopService _hitStop;

        int _lastFreezeSwing = int.MinValue;

        /// <summary>受けるダメージの倍率。防具の鍛錬は撤去したので常に 1（守りの強化は各ビルドの強化が別に掛ける）。</summary>
        static float ArmorGrowth => DifficultyTuning.EnemyDamageToPlayerScale; // 難度調整：敵のダメージ ×1.2（元は防具の鍛錬の倍率で常に 1 だった）

        /// <summary>
        /// 前方（左右 50° 以内）の一番近い敵までの水平距離。攻撃の踏み込みを敵の手前で止めるのに使う（いなければ無限大）。
        /// </summary>
        float MeasureForwardClearance()
        {
            Vector3 pos = _view.CharacterPosition;
            Vector3 fwd = Flat(_view.CharacterForward);
            if (fwd.sqrMagnitude < 1e-6f) return float.PositiveInfinity;
            fwd.Normalize();
            _view.GatherTargets(pos + Vector3.up, 6f, crowdOnly: false, _clearanceHits);
            float best = float.PositiveInfinity;
            foreach (var c in _clearanceHits)
            {
                Vector3 d = Flat(c.Point - pos);
                float along = Vector3.Dot(d, fwd);
                if (along <= 0f || Vector3.Angle(d, fwd) > 50f) continue;
                if (along < best) best = along;
            }
            return best;
        }

        readonly List<BladeHitCandidate> _clearanceHits = new();

        // ---------------------------------------------------------------- 攻撃時の接近
        float _magnetTimeLeft;      // 寄りの残り時間（秒）
        float _magnetLeft;          // 寄る残りの距離（m）
        Vector3 _magnetDir;         // 寄る向き（水平・正規化）
        readonly List<Vector3> _magnetOffsets = new();

        readonly AttackBlinkSettings _blink = AttackBlinkSettings.Default;

        /// <summary>
        /// 本編の自動ブリンク。狙い方・寄り方の判断は純粋関数 AttackBlink.Decide（テスト済み）、ここは View への適用だけ：
        /// 向き直り（SnapFacing）→ 壁で距離を詰める（AttackBlink.ClampToWall＋View のカプセルキャスト）→ 既存の寄り（TickAttackMagnet）へ予約。
        /// 距離は hurtbox の最寄りの表面の点で測る＝大きなボスは中心ではなく近い部位までなので、体の中へは入らない。
        /// ロックオン中は lockDir 方向の敵（±40°）を狙う＝ロックした敵へ飛ぶ。
        /// </summary>
        void BeginAutoBlink(bool locked, Vector3 lockDir, Vector3 forward, bool airborne)
        {
            Vector3 pos = _view.CharacterPosition;
            _view.GatherTargetsClosest(pos + Vector3.up, _blink.BlinkRange + 1f, _clearanceHits);
            if (_clearanceHits.Count == 0) return;
            _magnetOffsets.Clear();
            foreach (var c in _clearanceHits) _magnetOffsets.Add(Flat(c.Point - pos));
            int lockedIndex = locked ? AttackMagnet.Pick(lockDir, _magnetOffsets, _blink.BlinkRange, 40f) : -1;
            // ロックしているのに前方に該当する敵が無ければ、狙わない（別の敵へ飛んでしまわない）。
            if (locked && lockedIndex < 0) return;
            var dec = AttackBlink.Decide(forward, _magnetOffsets, lockedIndex, _blink, airborne);
            if (dec.Index < 0) return;
            Vector3 d = _magnetOffsets[dec.Index];
            _magnetDir = d.normalized;
            _view.SnapFacing(_magnetDir);
            if (dec.Kind == AttackBlinkKind.None) return;
            float dist = dec.Distance;
            if (dec.Kind == AttackBlinkKind.Blink)
                dist = AttackBlink.ClampToWall(dist, _view.WallClearance(_magnetDir, dist + _blink.WallMargin), _blink.WallMargin);
            if (dist <= 0.05f) return;
            _magnetLeft = dist;
            _magnetTimeLeft = dec.Seconds;
            if (dec.Kind == AttackBlinkKind.Blink && dist > 0.6f)
            {
                _combatEvents.PublishPlayerDashed();   // 回避と同じ青い残像
                _combatEvents.PublishPlayerBlinked();  // 風切り音
            }
        }

        // 特殊攻撃の狙い補正の値。ブリンクより控えめ＝向き直りが主役で、寄せは短く（瞬間移動に見えない長さ）。
        const float SpecialAimRange = 8f;      // 狙う敵を探す距離（m）＝ブリンクと同じ
        const float SpecialAimAngle = 75f;     // 入力（無ければ今の向き）から何度までの敵を狙うか
        const float SpecialAimMaxSlide = 1.5f; // 寄せる距離の上限（m）。遠い敵は向き直るだけ
        const float SpecialAimSeconds = 0.12f; // 寄せにかける時間（秒）

        /// <summary>
        /// 特殊攻撃・強化特殊攻撃の始まり：狙う敵（ロックオン中はロックした敵、無ければ前方 ±75°・8m の一番狙いやすい敵）へ
        /// 向き直り、止まる距離まで最大 1.5m だけ寄せる。ブリンク（残像つきの一気の詰め）はしない＝特殊攻撃は自分の踏み込みを
        /// 持つ物が多く、ルートモーションに任せる。距離は hurtbox の最寄りの点で測るので大きなボスの体の中へは寄らない。
        /// </summary>
        void BeginSpecialAim(bool locked, Vector3 lockDir, Vector3 forward)
        {
            Vector3 pos = _view.CharacterPosition;
            _view.GatherTargetsClosest(pos + Vector3.up, SpecialAimRange + 1f, _clearanceHits);
            if (_clearanceHits.Count == 0) return;
            _magnetOffsets.Clear();
            foreach (var c in _clearanceHits) _magnetOffsets.Add(Flat(c.Point - pos));
            int i = locked
                ? AttackMagnet.Pick(lockDir, _magnetOffsets, SpecialAimRange, 40f)
                : AttackMagnet.Pick(forward, _magnetOffsets, SpecialAimRange, SpecialAimAngle);
            if (i < 0) return;
            Vector3 d = _magnetOffsets[i];
            float dist = d.magnitude;
            if (dist < 1e-3f) return;
            _magnetDir = d / dist;
            _view.SnapFacing(_magnetDir);
            float pull = Mathf.Min(SpecialAimMaxSlide, Mathf.Max(0f, dist - PlayerModel.AttackStopDistance));
            if (pull > 0.05f)
                pull = AttackBlink.ClampToWall(pull, _view.WallClearance(_magnetDir, pull + _blink.WallMargin), _blink.WallMargin);
            _magnetLeft = pull > 0.05f ? pull : 0f;
            _magnetTimeLeft = _magnetLeft > 0f ? SpecialAimSeconds : 0f;
        }

        /// <summary>毎フレーム、残り距離を残り時間で割った分だけ寄る（最後のフレームで残りを全部）。</summary>
        void TickAttackMagnet(float dt)
        {
            if (_magnetTimeLeft <= 0f) return;
            float k = dt >= _magnetTimeLeft ? 1f : dt / _magnetTimeLeft;
            float move = _magnetLeft * k;
            _view.Displace(_magnetDir * move);
            _magnetLeft -= move;
            _magnetTimeLeft -= dt;
        }
    }
}

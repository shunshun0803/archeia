using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚の群れ全体を動かす Presenter（VContainer のエントリポイント）。
    ///
    /// 【なぜ 1 体ずつのスコープにしないか】無双では何十体も同時に出る。1 体ごとに LifetimeScope・Presenter・ReactiveProperty を
    /// 作ると重いので、頭脳（GruntModel）は配列で持ち、見た目（GruntView）はプールした実体を使い回し、ここがまとめて毎フレーム回す。
    ///
    /// 【種類】剣兵・盾兵・射手・隊長（<see cref="GruntVariant"/>）。種類ごとにプールを作り、番号 i がどの種類かを覚えておく。
    ///   補充は「同時に出ている数の上限」と「種類ごとの上限」の中で重み付きランダム。隊長は重みではなく撃破数の区切りで 1 体ずつ出る。
    ///
    /// 【拠点】拠点（BaseCamp）があるシーンでは、雑魚の大半は拠点の守備隊（番号 i の持ち場 _homeOf[i]）。
    ///   守備隊は拠点の中に湧いて楔の周りに立ち、プレイヤーが拠点に近づいた時だけ襲ってくる（GruntAggro）。
    ///   守備隊を規定数倒すと拠点兵長（Commander の種類＝隊長）が中央に現れ、倒すと制圧（BaseCampModel）。全部制圧でボスの門が開く。
    ///   拠点に属さない雑魚も少し平原を歩き回る（FieldMaxAlive）。拠点が無いシーンは旧来どおり「撃破数の規定数」。
    ///
    /// 【毎フレームの流れ】
    ///  1. 補充：拠点ごとに守備隊を補充し、兵長を出す。平原の雑魚も上限まで補充（プレイヤーから離れた場所）。
    ///  2. 監督：近接（剣兵・盾兵・隊長）はプレイヤーを囲む輪、射手は外側の輪。攻撃の番は近接と射手で別々に配る
    ///     （同時に斬りかかるのは 2 体、同時に撃つのは 2 体まで＝囲まれても弾幕にならない）。
    ///  3. 各雑魚：頭脳を進め、アニメ・移動・向き・吹き飛び・地面合わせを反映。射手は溜め（手の上の光）→ 放つ。
    ///  4. 押し合い：雑魚同士・プレイヤーと重ならないよう押し離す。
    ///  5. 剣の当たり：当たり区間の雑魚の剣をプレイヤーへ（同じ一振りで 1 回だけ）。
    ///  6. 撃破：撃破数を数え（EncounterModel）、倒れた体は一定時間で消してプールへ戻す。
    /// 【被弾】各雑魚の Hurtbox の受け取り先は小さな中継（GruntTarget）で、自分の番号を持ってここへ知らせる。
    ///   盾で弾いた時は「当たらなかった」扱い（攻撃側のヒット演出・連続ヒット数は増えない）で、代わりに火花とガード音の合図を流す。
    /// </summary>
    public sealed class GruntHordePresenter : IStartable, ITickable, IDisposable
    {
        readonly GruntHordeConfig _config;
        readonly IPlayerView _player;
        readonly EncounterModel _encounter;
        readonly CombatEventHub _combatEvents;
        readonly HordeDirector _melee = new();
        readonly HordeDirector _ranged = new();
        readonly HitRegistry _hitRegistry = new();
        readonly List<BladeHitCandidate> _candidates = new();

        GruntVariant[] _variants = Array.Empty<GruntVariant>();
        GruntView[] _views = Array.Empty<GruntView>();
        GruntModel[] _models = Array.Empty<GruntModel>();
        GruntTarget[] _targets = Array.Empty<GruntTarget>();
        int[] _variantOf = Array.Empty<int>();        // 番号 i の種類
        int[] _lastAnimSerial = Array.Empty<int>();
        bool[] _charging = Array.Empty<bool>();       // 射手が光を溜めている
        FogVeil[] _veil = Array.Empty<FogVeil>();     // 霧影兵：霧に溶けているか
        float[] _chargeTime = Array.Empty<float>();
        int[] _milestoneSpawned = Array.Empty<int>(); // 種類ごと、区切りで出した数（隊長）
        int[] _homeOf = Array.Empty<int>();           // 番号 i の持ち場の拠点（-1 = 平原を歩き回る）
        bool[] _isCommander = Array.Empty<bool>();    // 番号 i は拠点兵長か
        bool[] _engaged = Array.Empty<bool>();        // 番号 i は今プレイヤーに襲いかかっているか
        float[] _redStripStorm = Array.Empty<float>();  // 祓いの極み：帯電を剥がされている期限（Time.time）
        float[] _redStripVeil = Array.Empty<float>();   // 霧隠れを剥がされている期限
        float[] _redStripPoise = Array.Empty<float>();  // 体勢の守りを剥がされている期限
        bool[] _frozen = Array.Empty<bool>();         // 番号 i は今氷で凍らされているか（氷ビルド。凍っている間は頭脳・移動・攻撃を止める）

        // 拠点
        BaseCamp[] _baseViews = Array.Empty<BaseCamp>();
        BaseCampModel[] _baseModels = Array.Empty<BaseCampModel>();
        readonly List<Vector3> _baseCenters = new();
        readonly List<float> _baseAggro = new();
        float[] _baseTimers = Array.Empty<float>();
        bool[] _baseFilled = Array.Empty<bool>();     // 最初の守備隊がそろったか（そろうまでは短い間隔で一気に湧く）
        BaseCampState[] _baseShown = Array.Empty<BaseCampState>();
        int _commanderVariant = -1;

        // 拠点ごとの決まり（BaseCampRule。第 2 章）。
        BeaconTimer[] _beacons = Array.Empty<BeaconTimer>(); // 狼煙の拠点の時計（他の拠点は null）
        int[] _garrisonBonus = Array.Empty<int>();           // 狼煙が上がって増えた守備隊の数
        bool[] _tideGuarded = Array.Empty<bool>();           // 潮の拠点：今、楔が水に浸かっているか
        bool[] _fogWarned = Array.Empty<bool>();             // 霧の拠点：「灯籠を灯せ」をもう知らせたか（拠点ごとに 1 回）
        bool[] _ruleStarted = Array.Empty<bool>();           // 決まりの様子を一度読んだか（始めの状態では知らせを出さない）
        string[] _baseNote = Array.Empty<string>();          // HUD に添える決まりの様子
        /// <summary>潮の拠点：楔の足元の水がこれより深い間は「潮が守る」（市場の床 -0.4m・満潮の水面 0＝深さ 0.4m）。</summary>
        const float TideGuardDepth = 0.15f;

        // 拠点の外の部隊（待ち伏せ・見回り）。部隊 s の雑魚は持ち場 _homeOf[i] = SquadHome(s)（-2 以下）。
        GruntSquad[] _squadViews = Array.Empty<GruntSquad>();
        GruntSquadModel[] _squads = Array.Empty<GruntSquadModel>();
        bool[] _squadEngagedShown = Array.Empty<bool>();
        static int SquadHome(int s) => -2 - s;
        bool IsSquadMember(int i) => _homeOf[i] <= -2;
        int SquadOf(int i) => -2 - _homeOf[i];

        readonly List<bool> _mask = new();
        readonly List<bool> _aliveMelee = new();
        readonly List<bool> _aliveRanged = new();
        readonly List<bool> _canAttack = new();
        readonly List<float> _distances = new();
        readonly List<Vector3> _positions = new();
        readonly List<Vector3> _slots = new();
        float _spawnTimer;
        int _initialWaveRemaining;
        readonly System.Random _random = new();
        readonly TinkerTinker.PlayerController.PlayerModel _playerModel;
        bool _prevSwinging;
        readonly R3.CompositeDisposable _disposables = new();

        // 武将（中ボス）が戦場にいる間は群れを控えさせる。
        bool _generalActive;
        bool _bossActive;
        bool _bossDefeated;
        float _calmTimer; // 登場の見せ場の間（誰も攻撃しない残り秒数）
        /// <summary>武将が降りてきてから群れが攻撃を控える秒数（降下 1.4 秒＋着地＋名乗り＋カメラが戻るまで）。</summary>
        const float GeneralCalmSeconds = 6f;

        readonly TinkerTinker.Tide.TideModel _tide;
        readonly TinkerTinker.Fortress.FortressInteractions _fort; // 第 5 章：嵐の目・避雷針・落雷（ほかの章では中身が空）

        // 帯電（第 5 章）。雷槍兵は嵐の目が近い間、嵐の拠点の守備隊は拠点の近くに目がある間、速く・痛く・光る。
        bool[] _charged = Array.Empty<bool>();
        float[] _contactAt = Array.Empty<float>();
        bool _deepKill;                 // 水際の拠点がある：深い水に落ちた者は即死
        /// <summary>嵐の目がこの距離(m)以内なら雷槍兵は帯電する。</summary>
        const float StormChargeRange = 70f;
        /// <summary>落雷の周りのこの半径(m)の帯電した者は連鎖で倒れる。</summary>
        const float StormChainRadius = 7.5f;
        /// <summary>帯電した雷槍兵に触れた時の小さなダメージと間隔(秒)。</summary>
        const float ContactDamage = 2f, ContactInterval = 0.8f;

        public GruntHordePresenter(GruntHordeConfig config, IPlayerView player, EncounterModel encounter, CombatEventHub combatEvents,
                                   TinkerTinker.Tide.TideModel tide, TinkerTinker.PlayerController.PlayerModel playerModel,
                                   TinkerTinker.Fortress.FortressInteractions fort,
                                   TinkerTinker.CombatHud.ComboCounterModel combo = null)
        {
            _combo = combo;
            _fort = fort;
            _playerModel = playerModel;
            _tide = tide;
            _combatEvents = combatEvents;
            _config = config;
            _player = player;
            _encounter = encounter;
        }

        readonly List<int> _separationAlive = new();

        // 熾火極限（連撃 100）に届いた瞬間、画面の雑魚がそろって一瞬止まる（12-06 フィーバー強化の表）。
        // 氷の凍結（_frozen）と同じく頭脳・移動・攻撃を止めるが、氷の見た目は付けない＝「時が止まった」見せ方。
        // 止めている間に斬った雑魚は、解けた瞬間にまとめて吹き飛ぶ（ヒットの反応は解けた後に続きから進む）。
        readonly TinkerTinker.CombatHud.ComboCounterModel _combo;
        int _lastFeverTier;
        float _feverHaltUntil = -1f;
        bool Halted(int i) => _frozen[i] || Time.time < _feverHaltUntil;
        Vector3[] _separationPush;
        float[] _separationRadius;
        bool _musou;
        bool _lastRushActive;
        int _lastRushNotifiedArea = -1;
        float[] _musouMoveAt = Array.Empty<float>();
        const int ChainLimit = 6;
        const float ChainRadius = 0.85f;

        sealed class LaunchChain
        {
            public int SwingId;
            public int Remaining = ChainLimit;
        }

        readonly LaunchChain[] _recentChains = new LaunchChain[32];
        LaunchChain[] _chains = Array.Empty<LaunchChain>();

        enum BattlefieldRole : byte { None, BeaconAttacker, GateGuard, Reinforcement }
        BattlefieldRole[] _battlefieldRoles = Array.Empty<BattlefieldRole>();
        Vector3[] _battlefieldPosts = Array.Empty<Vector3>();
        int _beaconAttackersSpawned;
        bool _gateGuardSpawned, _fallenBeaconCaptain;
        float _reinforcementTimer;
        int _lastObjectiveSecond = -1, _lastObjectiveKills = -1;
        bool _lastObjectiveGateClosed, _lastObjectiveDefending, _lastObjectiveOverrun;

        // 戦場の段階：エリア制の時はエリアで決める（累計の撃破数だと、死んでやり直しても段階が上がり続けるため）。
        int MusouStage => _config.MusouRoute != null ? _encounter.MusouArea.Layout.StageOfArea(_encounter.MusouArea.Area)
                                                     : MusouRunRules.Stage(_encounter.Kills.CurrentValue);
        int AliveLimit => _musou ? Mathf.Min(_config.MusouCrowd, MusouRunRules.PressureAt(MusouStage).Alive) : _config.MaxAlive;
        int PoolCapacity(GruntVariant variant) => _musou && !variant.Commander && variant.Weight > 0f
            ? Mathf.CeilToInt(variant.PoolSize * Mathf.Max(1f, AliveLimit / (float)Mathf.Max(1, _config.MaxAlive)))
            : variant.PoolSize;
        int VariantLimit(GruntVariant variant) => _musou && !variant.Commander && variant.Weight > 0f
            ? Mathf.CeilToInt(variant.MaxAlive * Mathf.Max(1f, AliveLimit / (float)Mathf.Max(1, _config.MaxAlive)))
            : variant.MaxAlive;

        public void Start()
        {
            _musou = _config.MusouEnabled;
            if (_musou)
            {
                // 章ごとの無双レイアウトを Model と RouteView へ流し込む（未設定時は第 1 章既定）。
                var layout = _config.MusouChapter != null ? _config.MusouChapter.ToLayout() : MusouChapterLayout.Chapter1;
                _encounter.MusouArea.Configure(layout);
                _config.MusouRoute?.SetLayout(layout);
                _encounter.EnableMusouRun();
                // 無双モードでは探索時代の拠点の赤い光の柱・狼煙台の名残を非表示にする。
                foreach (var camp in _config.Bases)
                    if (camp != null) camp.HideVisualsForMusou();
            }
            _melee.UseVectorOrder = _ranged.UseVectorOrder = _musou;
            var variants = _config.Variants;
            // 拠点（雑魚がいないシーンでは拠点を使わない＝門が開かなくなるのを防ぐ）。
            var baseList = new List<BaseCamp>();
            if (variants.Count > 0) foreach (var b in _config.Bases) if (b != null) baseList.Add(b);
            var names = new List<string>();
            foreach (var b in baseList) names.Add(b.DisplayName);
            _encounter.Begin(variants.Count > 0 ? _config.KillQuota : 0, names);
            for (int bi = 0; bi < baseList.Count; bi++) _encounter.SetBasePosition(bi, baseList[bi].Center); // 「次の拠点」の案内に使う
            // 規定数も拠点も部隊も無いシーン（祠など）では群れを動かさない。部隊だけのシーンでも動かす。
            if (variants.Count == 0 || (_config.KillQuota <= 0 && baseList.Count == 0 && _config.Squads.Count == 0)) return;

            // 平原の武将を討ち取ったら、残りの拠点の守りが崩れて兵長がすぐ出てくる（無双の「総大将を討てば敵が崩れる」）。
            _encounter.GeneralEvents
                .Subscribe(e =>
                {
                    // 武将との一騎打ちの間は群れを控えさせる（補充を止め、攻撃の番を減らす）。
                    // 雑魚に囲まれたまま武将と戦うと難しすぎたため。登場の見せ場の間は誰も攻撃しない。
                    _generalActive = e.Kind == GeneralEventKind.Appeared;
                    if (_generalActive)
                    {
                        _calmTimer = GeneralCalmSeconds;
                        _melee.ReleaseAll();
                        _ranged.ReleaseAll();
                        // 無双モードでは中ボス（使徒）との一騎打ちに集中させるため、場に残っている雑魚・精鋭を一斉に片付ける。
                        if (_musou) DissolveAllForDuel();
                    }
                    if (e.Kind != GeneralEventKind.Defeated) return;
                    for (int b = 0; b < _baseModels.Length; b++)
                    {
                        _baseModels[b].ForceCommander();
                        SyncBase(b);
                    }
                })
                .AddTo(_disposables);

            _baseViews = baseList.ToArray();
            _baseModels = new BaseCampModel[_baseViews.Length];
            _baseTimers = new float[_baseViews.Length];
            _baseFilled = new bool[_baseViews.Length];
            _baseShown = new BaseCampState[_baseViews.Length];
            _beacons = new BeaconTimer[_baseViews.Length];
            _garrisonBonus = new int[_baseViews.Length];
            _tideGuarded = new bool[_baseViews.Length];
            _fogWarned = new bool[_baseViews.Length];
            _ruleStarted = new bool[_baseViews.Length];
            _baseNote = new string[_baseViews.Length];
            for (int b = 0; b < _baseViews.Length; b++)
            {
                _baseModels[b] = new BaseCampModel(_baseViews[b].KillsToCommander);
                if (_baseViews[b].Rule == BaseCampRule.Beacon) _beacons[b] = new BeaconTimer(_baseViews[b].BeaconSeconds);
                _baseCenters.Add(_baseViews[b].Center);
                _baseAggro.Add(_baseViews[b].AggroRadius);
                _baseViews[b].SetState(BaseCampState.Hostile);
                SyncBase(b);
            }

            _melee.MaxAttackers = _config.MaxAttackers;
            _melee.GrantInterval = _config.GrantInterval;
            _ranged.MaxAttackers = _config.MaxShooters;
            _ranged.GrantInterval = _config.ShooterGrantInterval;
            _ranged.MinRingRadius = _config.ShooterRingRadius;
            _ranged.SlotSpacing = 3f;

            // 種類ごとにプールを作って、1 本の配列に並べる（番号 i → 種類 _variantOf[i]）。
            _variants = new GruntVariant[variants.Count];
            int total = 0;
            for (int v = 0; v < variants.Count; v++)
            {
                _variants[v] = variants[v];
                if (variants[v].Prefab != null) total += Mathf.Max(0, PoolCapacity(variants[v]));
            }
            _views = new GruntView[total];
            if (_musou)
            {
                _separationAlive.Capacity = total;
                _separationPush = new Vector3[total];
                _separationRadius = new float[total];
            }
            _models = new GruntModel[total];
            _targets = new GruntTarget[total];
            _variantOf = new int[total];
            if (_musou)
            {
                _chains = new LaunchChain[total];
                _musouMoveAt = new float[total];
                _battlefieldRoles = new BattlefieldRole[total];
                _battlefieldPosts = new Vector3[total];
                if (_config.MusouBattlefieldEvents && _baseCenters.Count >= 2)
                    _encounter.StartMusouBattle(_baseCenters[0], _baseCenters[_baseCenters.Count - 1]);
            }
            _lastAnimSerial = new int[total];
            _charging = new bool[total];
            _veil = new FogVeil[total];
            _chargeTime = new float[total];
            _milestoneSpawned = new int[_variants.Length];
            _homeOf = new int[total];
            _isCommander = new bool[total];
            _engaged = new bool[total];
            _frozen = new bool[total];
            _redStripStorm = new float[total];
            _redStripVeil = new float[total];
            _redStripPoise = new float[total];
            _charged = new bool[total];
            _contactAt = new float[total];
            foreach (var bv in _baseViews) if (bv.Rule == BaseCampRule.DockWater) _deepKill = true;
            if (_fort != null) _fort.StrikeLanded += OnStormStrike;
            for (int v = 0; v < _variants.Length; v++)
                if (_variants[v].Commander && _variants[v].Prefab != null) { _commanderVariant = v; break; }
            var poolRoot = new GameObject("GruntPool").transform;
            int i = 0;
            for (int v = 0; v < _variants.Length; v++)
            {
                var variant = _variants[v];
                if (variant.Prefab == null) continue;
                int capacity = PoolCapacity(variant);
                for (int k = 0; k < capacity; k++, i++)
                {
                    var view = UnityEngine.Object.Instantiate(variant.Prefab, poolRoot);
                    view.name = $"{variant.Name}_{k:00}";
                    if (_musou) view.EnableMusouOptimizations();
                    view.gameObject.SetActive(false);
                    _views[i] = view;
                    _models[i] = new GruntModel();
                    _targets[i] = new GruntTarget(this, i);
                    _variantOf[i] = v;
                    view.BindHittable(_targets[i]);
                    _homeOf[i] = -1;
                    _mask.Add(false); _aliveMelee.Add(false); _aliveRanged.Add(false); _canAttack.Add(false);
                    _distances.Add(0f); _positions.Add(Vector3.zero); _slots.Add(Vector3.zero);
                }
            }
            // 種類ごとの「初めて描かれた時だけ 30〜40ms」を開始前に済ませる（2026-12-08 エリアに入った瞬間の重さの山。GruntPrewarm）。
            GruntPrewarm.Warm(_views, _variantOf, _variants.Length);

            // 拠点の外の部隊。
            var squads = new List<GruntSquad>();
            foreach (var sq in _config.Squads) if (sq != null) squads.Add(sq);
            _squadViews = squads.ToArray();
            _squads = new GruntSquadModel[_squadViews.Length];
            _squadEngagedShown = new bool[_squadViews.Length];
            for (int s = 0; s < _squadViews.Length; s++)
            {
                var sq = _squadViews[s];
                _squads[s] = new GruntSquadModel(sq.Kind, sq.transform.position, sq.Waypoints, sq.TriggerRadius, sq.LeashRadius,
                                                 sq.WakeRadius, sq.PatrolSpeed, sq.ManualTrigger, sq.Waves, sq.WaveDelay);
            }
            // 合図で出る部隊（水門の防衛など）：仕掛けからの要求で出す。
            _encounter.SquadTriggers
                .Subscribe(target =>
                {
                    for (int s = 0; s < _squadViews.Length; s++)
                        if (_squadViews[s] == target) _squads[s].ForceTrigger();
                })
                .AddTo(_disposables);

            // 倒れてエリアの入口から復活したら、そのエリアの撃破を 0 から数え直す（片付けたエリアはそのまま）。
            _combatEvents.PlayerRespawned
                .Subscribe(_ =>
                {
                    _bossActive = false;
                    if (!_musou) return;
                    _encounter.MusouArea.Restart(_encounter.Kills.CurrentValue);
                    _encounter.BumpMusouArea();
                })
                .AddTo(_disposables);

            // 使徒・聖骸のボス戦が始まったら周囲の雑魚を即座に全消去し、撃破まで補充を止めて完全な 1 対 1 にする。
            _combatEvents.BossCues
                .Subscribe(c =>
                {
                    if (c.Kind == BossCueKind.Arrive)
                    {
                        _bossActive = true;
                        DespawnInExcludeZone(all: true);
                    }
                    else if (c.Kind == BossCueKind.Defeated)
                    {
                        _bossActive = false;
                        // 最終ボス（聖骸）撃破後は雑魚を二度と湧かせず、残存敵もすべて片付ける。
                        if (c.Final)
                        {
                            _bossDefeated = true;
                            if (_musou) DissolveAllForDuel();
                        }
                    }
                })
                .AddTo(_disposables);
        }

        bool IsInExcludeZone(Vector3 p)
        {
            float r = _config.ExcludeRadius;
            return r > 0f && Flat(p - _config.ExcludeCenter).sqrMagnitude < r * r;
        }

        void DespawnInExcludeZone(bool all = false)
        {
            if (_models == null) return;
            for (int i = 0; i < _models.Length; i++)
            {
                if (_models[i].State == GruntState.Inactive) continue;
                if (all || IsInExcludeZone(_views[i].Position))
                {
                    _models[i].ForceDespawn();
                    _views[i].Deactivate();
                }
            }
        }

        GruntSettings SettingsOf(int i) => _variants[_variantOf[i]].Settings;

        /// <summary>
        /// 武将がいる時の攻撃の番の上限（純粋関数）。見せ場の間（calm）は 0、武将がいる間は近接 1・射手 0、いなければ設定どおり。
        /// </summary>
        public static void GeneralPressure(bool generalActive, bool calm, int baseMelee, int baseRanged, out int melee, out int ranged)
        {
            if (calm) { melee = 0; ranged = 0; return; }
            if (generalActive) { melee = Mathf.Min(1, baseMelee); ranged = 0; return; }
            melee = baseMelee;
            ranged = baseRanged;
        }

        public void Tick()
        {
            if (_models.Length == 0) return;
            float dt = Time.deltaTime;
            Vector3 player = _player.CharacterPosition;
            TickFeverHalt(player);

            var route = _config.MusouRoute;
            if (route != null)
            {
                TickMusouArea(route, player, dt);
                _encounter.MusouPlaza = route.CurrentPlaza; // BGM の振り分け用（③大群の波で曲を替える）
                if (!_musouForestCaptain && route.CurrentPlaza >= ForestPlaza)
                {
                    _musouForestCaptain = true;
                    _musouCaptainClock.CallNow();
                }
            }
            if (_musou)
            {
                TickMusouBattle(player, dt);
                TickMusouCaptain(player, dt);
            }
            // 無双モードで全エリア制圧済み（使徒戦前・中・後・聖骸エリア）は待ち伏せ・見回り部隊も出さない。
            if (!(_musou && _encounter.MusouArea.Cleared >= _encounter.MusouArea.AreaCount) && !_generalActive && !_bossActive && !_bossDefeated)
                TickSquads(player, dt);
            TickSpawning(player, dt);

            // --- 襲いかかるか（持ち場ごと）---
            // 拠点の守備隊はプレイヤーがその拠点に近づいた時だけ、平原の雑魚はプレイヤーが平原の追跡範囲にいる時だけ襲ってくる。
            // 襲っていない者は持ち場（楔の周り／平原の中央）の輪へ戻り、攻撃の番は持たない（戻る途中で振らない）。
            for (int i = 0; i < _models.Length; i++)
            {
                // 部隊の雑魚は部隊でまとめて決める（這い出ている途中は襲わない）。
                // 平原の雑魚（持ち場なし）は平原の範囲に加えて、1 体ずつの距離（気づく 15m・諦める 20m）で絞る＝遠くまで追ってこない。
                // 拠点の守備隊は拠点の襲いかかる範囲（11m）だけで決める＝拠点に踏み込めば全員が襲い、出れば全員が戻る。
                bool was = _engaged[i];
                Vector3 toPlayer = player - _views[i].Position; toPlayer.y = 0f;
                _engaged[i] = _models[i].IsAlive && (IsSquadMember(i)
                    ? _squads[SquadOf(i)].Engaged && !_views[i].IsRising
                    : GruntAggro.IsEngaged(player, _homeOf[i], _baseCenters, _baseAggro, _config.SpawnCenter, _config.LeashRadius)
                      && (_homeOf[i] >= 0 || GruntAggro.KeepChasing(was, toPlayer.magnitude, _musou ? MusouRunRules.SpawnFar + 1f : _config.ChaseNotice,
                          _musou ? MusouRunRules.SpawnFar + 6f : _config.ChaseGiveUp)));
                // 無双の試作：野良の雑魚は平原の中心の綱（LeashRadius）を見ない。綱で判定すると、中心から 36m 以上離れた広場では
                // 誰も襲わずに中心の輪へ帰り、上限の枠を占めたまま先の広場の湧きを止めていた（2026-12-05 計測）。
                // プレイヤーとの距離だけで追い、置き去りの距離を超えた者は RecycleLeftBehind が回収する。
                if (_musou && _homeOf[i] == -1 && !IsSquadMember(i))
                    _engaged[i] = _models[i].IsAlive && (_lastRushActive || MusouRunRules.FieldChases(toPlayer.magnitude));
                // 無双の拠点の守備隊：拠点の範囲（11m）に踏み込むのを待たず、【守備隊の飛び出す距離】で自分から襲いかかる。
                // ラストラッシュ中は距離に関係なく全員（2026-12-08 自動の通しで、広場の脇の拠点に 14〜21 体が立ったまま同時の上限を埋め、
                // 戦っている敵が 10 体前後しかいなかった＝「視界に 20 体以上」が 3 割の時間しか無かった原因）。
                if (_musou && _homeOf[i] >= 0 && !IsSquadMember(i) && !_isCommander[i])
                    _engaged[i] = _models[i].IsAlive && (_lastRushActive ||
                        GruntAggro.KeepChasing(was, toPlayer.magnitude, MusouRunRules.GarrisonCharge, MusouRunRules.GarrisonCharge + 6f));
                if (_musou && _battlefieldRoles[i] != BattlefieldRole.None)
                    _engaged[i] = _models[i].IsAlive && Flat(player - _battlefieldPosts[i]).sqrMagnitude <= 18f * 18f;
                if (!_engaged[i]) { _melee.Release(i); _ranged.Release(i); }
                // ラストラッシュ：残った敵を赤く光らせる＝「これが最後の群れ」が遠くからも分かる（2026-12-06 L2）。
                if (_musou) _views[i].SetRushGlow(_lastRushActive && _models[i].IsAlive);
            }

            // --- 除外エリア（ボス部屋等）に迷い込んだ・ワープした雑魚を即座に消去 ---
            if (_config.ExcludeRadius > 0f) DespawnInExcludeZone(all: false);

            // --- 崖から溶岩・深海へ落ちた雑魚の処理（詰まり防止＋吹き飛ばし落下の爽快感）---
            // 【重要】遠方で勝手に落ちた雑魚を ApplyHit で撃破扱いにすると、補充→即落下のループで EnemyDefeated が毎秒連発し
            // 画面エフェクトやコントローラー振動が止まらなくなる。プレイヤーが交戦中／吹き飛ばした近くの敵だけ撃破扱いにし、
            // 遠方の落下雑魚は静かに ForceDespawn で回収する。
            if (_tide != null && _tide.IsInitialized)
            {
                for (int i = 0; i < _models.Length; i++)
                {
                    var m = _models[i];
                    if (!m.IsAlive || m.Submerged) continue;
                    Vector3 p = _views[i].Position;
                    if (_tide.DepthAt(p, p.y) <= 1.4f) continue;
                    if (_isCommander[i] && _homeOf[i] >= 0 && _homeOf[i] < _baseCenters.Count)
                    {
                        // 拠点兵長は落下しても進行不能にならないよう拠点中央へ戻す。
                        _views[i].Activate(_baseCenters[_homeOf[i]], _views[i].transform.rotation);
                    }
                    else if (m.State == GruntState.Launched || m.State == GruntState.Down)
                    {
                        // プレイヤーが吹き飛ばして海・溶岩へ落とした時だけ撃破扱い（撃破カウントも入る）。
                        // 普通に歩いて水路へ落ちた／満潮に飲まれただけの雑魚が攻撃無しで勝手に死んでいく不具合を防ぐ。
                        m.ApplyHit(99999f, Vector3.down, false);
                    }
                    else
                    {
                        // 歩いて深み・満潮へ入った雑魚は撃破扱いにせず、無音・ノーエフェクトで静かに回収して乾いた地面へ湧き直させる。
                        m.ForceDespawn();
                        _views[i].Deactivate();
                    }
                }
            }

            // --- 監督：輪の場所・攻撃の番（近接と射手で別々）---
            for (int i = 0; i < _models.Length; i++)
            {
                var m = _models[i];
                bool alive = m.IsAlive && !Halted(i); // 凍っている者は攻撃の番・輪の場所を持たない（番を握ったまま固まらないように）
                _aliveMelee[i] = alive && !m.IsRanged && _engaged[i];
                _aliveRanged[i] = alive && m.IsRanged && _engaged[i];
                _canAttack[i] = _engaged[i] && m.State == GruntState.Move;
                _positions[i] = _views[i].Position;
                Vector3 d = player - _positions[i]; d.y = 0f;
                _distances[i] = d.magnitude;
            }
            // 輪をゆっくり回す：ずらす角度を 20 秒ほどの周期で左右に揺らす（回り込む向きがときどき変わる）。
            _melee.OrbitLead = Mathf.Sin(Time.time * 0.32f) * 0.42f;
            _ranged.OrbitLead = Mathf.Sin(Time.time * 0.21f + 1.3f) * 0.25f;
            _melee.ComputeSlots(player, _positions, _aliveMelee, _slots);
            _ranged.ComputeSlots(player, _positions, _aliveRanged, _slots);
            // 襲っていない者：持ち場ごとに、その中心を囲む輪（射手も近接の輪に並べる＝楔のそばで守る）。
            for (int home = -1; home < _baseViews.Length; home++)
            {
                bool any = false;
                for (int i = 0; i < _models.Length; i++)
                {
                    _mask[i] = _models[i].IsAlive && !_engaged[i] && _homeOf[i] == home;
                    any |= _mask[i];
                }
                if (any) _melee.ComputeSlots(home >= 0 ? _baseCenters[home] : _config.SpawnCenter, _positions, _mask, _slots);
            }
            // 部隊：中心（見回りは道を進む）を囲む輪。
            for (int sq = 0; sq < _squads.Length; sq++)
            {
                bool any = false;
                int home = SquadHome(sq);
                for (int i = 0; i < _models.Length; i++)
                {
                    _mask[i] = _models[i].IsAlive && !_engaged[i] && _homeOf[i] == home;
                    any |= _mask[i];
                }
                if (any) _melee.ComputeSlots(_squads[sq].Center, _positions, _mask, _slots);
            }
            // 武将がいる間：見せ場の間は誰も攻撃せず、そのあとも近接は 1 体ずつ・射手は撃たない（武将の攻撃に集中できるように）。
            if (_calmTimer > 0f) _calmTimer -= dt;
            int melee, ranged;
            var pressure = MusouRunRules.PressureAt(_musou ? MusouStage : 0);
            GeneralPressure(_generalActive, _calmTimer > 0f, _config.MaxAttackers + pressure.Melee, _config.MaxShooters + pressure.Ranged, out melee, out ranged);
            _melee.MaxAttackers = melee;
            _ranged.MaxAttackers = ranged;
            _melee.UpdateTokens(_aliveMelee, _canAttack, _distances, dt);
            _ranged.UpdateTokens(_aliveRanged, _canAttack, _distances, dt);

            // プレイヤーが振りかぶった瞬間（剣閃の区間の始まり）：近くでこちらを向かれている雑魚はときどき避ける。
            bool swinging = _playerModel != null && _playerModel.IsSwinging.CurrentValue;
            bool swingStart = swinging && !_prevSwinging;
            _prevSwinging = swinging;
            Vector3 playerFwd = _player.CharacterForward;
            playerFwd.y = 0f;

            int defeatedThisTick = 0;
            // 無双の試作：飛び降り斬りは同時に【同時の飛び降り】体まで（番を待たない攻撃なので、ここで数を絞る）。
            int drops = 0;
            if (_musou)
                for (int i = 0; i < _models.Length; i++) if (_models[i].State == GruntState.Drop) drops++;
            // --- 各雑魚 ---
            for (int i = 0; i < _models.Length; i++)
            {
                var m = _models[i];
                // 凍っていた者が倒された・消された：氷を外してから通常の処理へ（倒された時は普通の死亡処理が続く）。
                if (_frozen[i] && !m.IsAlive) SetGruntFrozen(i, false);
                if (m.State == GruntState.Inactive) continue;
                // 凍っている間は頭脳・移動・攻撃・射撃を止める（アニメは View が止めている）。ヒットの反応（のけぞり）は解けた後に続きから進む。
                if (Halted(i)) continue; // 熾火極限の一瞬の停止も同じ扱い
                var v = _views[i];
                var s = SettingsOf(i);
                Vector3 slot = _musou && !_engaged[i] && _battlefieldRoles[i] != BattlefieldRole.None
                    ? _battlefieldPosts[i] : _slots[i];
                Vector3 toSlot = slot - v.Position; toSlot.y = 0f;
                bool token = m.IsRanged ? _ranged.HasToken(i) : _melee.HasToken(i);
                float side = toSlot.sqrMagnitude > 1e-4f ? Vector3.Dot(toSlot.normalized, v.Right) : 0f;
                // 潜り兵：足元が浅瀬（0.15m 以上）なら潜れる。潮が引いて乾くと潜れない。
                bool inWater = s.Dives && m.State == GruntState.Move && _tide.DepthAt(v.Position, v.Position.y) >= DiveMinDepth;
                bool threatened = false;
                if (swingStart && _distances[i] < 4f)
                {
                    Vector3 toGrunt = v.Position - player;
                    toGrunt.y = 0f;
                    threatened = toGrunt.sqrMagnitude > 1e-4f && Vector3.Dot(playerFwd.normalized, toGrunt.normalized) > 0.35f;
                }
                Vector3 toP = player - v.Position;
                m.SetFacing(v.Forward); // 被弾の前後左右を出すため（向きの無い一撃でも）
                bool wasDropping = m.State == GruntState.Drop;
                m.DropSuppressed = _musou && drops >= MusouRunRules.MaxDrops;
                m.Tick(new GruntSenses(_distances[i], toSlot.magnitude, token, v.GetNormalizedTime(m.Animation), side, inWater, _engaged[i],
                                       threatened, (float)_random.NextDouble(), v.Position.y - player.y, new Vector3(toP.x, 0f, toP.z)), dt);
                if (!wasDropping && m.State == GruntState.Drop) drops++;
                TickDiver(i, m, v, s, player, dt);
                m.PoiseGuardStripped = Time.time < _redStripPoise[i]; // 祓いの極み：体勢の守りを剥がしている間
                TickVeil(i, m, v, s);
                TickStorm(i, m, v, s, player);
                if (m.ConsumeReleaseToken()) { if (m.IsRanged) _ranged.Release(i); else _melee.Release(i); }

                if (m.AnimationSerial != _lastAnimSerial[i])
                {
                    _lastAnimSerial[i] = m.AnimationSerial;
                    v.PlayAnimation(m.Animation, 0.15f);
                }
                if (m.MoveSpeed > 0f && (!_musou || Time.time >= _musouMoveAt[i]))
                {
                    // 浅瀬では足が重い（プレイヤーと同じ式＝TideModel.SpeedScaleAt。潮の無い場面では 1）。
                    Vector3 at = v.Position;
                    float speed = m.MoveSpeed * _tide.SpeedScaleAt(at, at.y);
                    if (_veil[i].Veiled) speed *= Mathf.Max(1f, s.VeilSpeedScale); // 霧に溶けている霧影兵は素早く回り込む
                    if (_charged[i]) speed *= s.IsStormSpear && s.ChargedSpeedScale > 1f ? s.ChargedSpeedScale : 1.25f; // 帯電（嵐）で速い
                    if (_lastRushActive) speed *= MusouRunRules.LastRushSpeedScale; // ラストラッシュ：残り LastRushRemaining 体以下で一斉に殺到
                    // 番を持っていればプレイヤーへ（近接＝攻撃距離の少し手前・振りかぶり中は踏み込みの距離、射手＝撃てる距離の内側まで）、
                    // なければ輪の自分の場所へ。
                    bool striking = m.State == GruntState.Attack || m.State == GruntState.Lunge;
                    float stop = m.IsRanged ? s.FireRange.y * 0.9f
                        : striking ? m.StrikeStopDistance : s.AttackRange * 0.8f;
                    if (m.MoveMode != GruntMoveMode.Default)
                    {
                        // 避ける・下がる：プレイヤーから離れる／プレイヤーを向いたまま左右へ跳ぶ。
                        Vector3 toPlayer = player - v.Position;
                        toPlayer.y = 0f;
                        Vector3 f = toPlayer.sqrMagnitude > 1e-4f ? toPlayer.normalized : v.Forward;
                        Vector3 r = Vector3.Cross(Vector3.up, f);
                        Vector3 dir = m.MoveMode == GruntMoveMode.Away ? -f : m.MoveMode == GruntMoveMode.Left ? -r : r;
                        v.MoveTowards(v.Position + dir * 5f, speed * dt, 0f);
                    }
                    // 襲っていない時は、振りかぶりの踏み込みでもプレイヤーへは寄らない（遠くへ飛びつかないように）。
                    else if (_engaged[i] && (token || striking)) v.MoveTowards(player, speed * dt, stop);
                    else v.MoveTowards(slot, speed * dt, 0f);
                }
                if (m.TurnSpeed > 0f) v.FaceTowards(FaceTarget(i, v.Position, player), m.TurnSpeed * dt);
                // ヒットストップで止まっている間は押されない（止まりの間に滑ると、止まった手応えが消えた。2026-10-21）。
                if (m.KnockVelocity != Vector3.zero && !v.IsHitFrozen)
                {
                    Vector3 start = v.Position;
                    v.Displace(m.KnockVelocity * dt, m.Airborne);
                    if (_musou && _chains[i] != null && m.Airborne)
                        SweepLaunchChain(i, start, v.Position);
                    // 吹き飛び・大きなのけぞりの途中で壁・柱にほぼ正面からぶつかった：壁に叩きつけられて崩れ落ちる（2026-10-23）。
                    if (v.BumpedWall && m.HitWall(v.Forward))
                        _combatEvents.PublishEnemyCue(EnemyCueKind.WallSlam, v.Position + Vector3.up * 1.1f + Flat(m.KnockVelocity).normalized * 0.4f);
                }
                if (v.SnapToGround(m.Airborne)) m.Land();
                // 水際の拠点：吹き飛ばされて深い水（海）に落ちた者は即死（地面に着いた後で、足元の水が深い時）。
                if (_deepKill && m.IsAlive && !m.Airborne && _tide.IsTooDeep(v.Position, v.Position.y))
                {
                    _combatEvents.PublishEnemyCue(EnemyCueKind.DiverSplash, new Vector3(v.Position.x, 0f, v.Position.z));
                    m.Hit(99999f, Flat(v.Forward), false, false, Vector3.zero);
                }
                if (m.ConsumeDropLanded()) DropImpact(i, v, s);

                TickRanged(i, m, v, s, player, dt);
                if ((_variants[_variantOf[i]].ShowHealthBar || m.MaxPoise > 0f) && m.IsAlive)
                    v.SetHealthBar(m.Hp / Mathf.Max(1f, s.MaxHp), m.MaxPoise > 0f ? m.PoiseValue / m.MaxPoise : -1f); // アーマー持ちは下ゲージを表示、通常雑魚は -1 で隠す

                if (m.ConsumeDied())
                {
                    defeatedThisTick++;
                    v.SetVeiled(false);
                    _veil[i].Veiled = false;
                    v.SetTargetable(false);
                    v.SetFloatPartsActive(false);
                    v.MarkBarDead(); // 頭上のバーを 0 まで流してから消す（一撃で大きく減った時も減りが見える）
                    if (_musou && i == _musouCaptain)
                    {
                        _musouCaptain = -1;
                        _encounter.MusouCaptainPosition = null;
                        _encounter.ReportMusouCaptainDefeated();
                    }
                    _encounter.AddKill();
                    _combatEvents.PublishEnemyDefeated(v.Position); // 撃破の光の柱
                    // 経験値（種類ごと、兵長は 15）。章ごとの強化のレベルに回る（PerkPresenter）。
                    _combatEvents.PublishEmbers(TinkerTinker.GameFlow.GrowthRules.GruntEmbers(_variants[_variantOf[i]].Name, _isCommander[i]), v.Position);
                    if (_musou) OnBattlefieldEnemyDied(i);
                    OnGruntDied(i);
                    // 無双モードでは精鋭撃破のたびにカメラが横へ寄るとテンポと視界を邪魔するため、カメラカットを出さない。
                    bool decisive = _isCommander[i] || _variants[_variantOf[i]].Name == "隊長";
                    if (!_musou && decisive && m.Animation != GruntModel.AnimExecuted)
                        _combatEvents.PublishFinisherCut(new FinisherCut(_player.CharacterPosition, v.Position));
                }
                if (m.JustDespawned)
                {
                    // 倒れた機械の体が赤橙に燃えながら崩れ、消える（燃え終わったら View がプールへ戻す）。
                    // 以前は光の粒になって散っていたが、機械兵らしい燃え崩れ（AncientMachine の _Dissolve）に変えた。
                    // 小さな光の粒をひと塊だけ散らし、火の粉は View が燃えている間に骨の位置から出す。
                    if (_config.DissolveFx != null) _config.DissolveFx.Dissolve(v.FxPoints, v.Position);
                    v.BeginDissolve(0.85f, _config.DissolveFx);
                }
            }

            if (_musou && defeatedThisTick > 0)
            {
                _encounter.Awakening.AddKills(defeatedThisTick);
                _combatEvents.PublishMusouDefeated(defeatedThisTick);
            }
            if (_musou) SeparateMusou(player);
            else Separate(player);
            ResolveSwordHits();
        }

        /// <summary>
        /// 帯電（第 5 章）：雷槍兵は嵐の目が近い間、嵐の拠点の守備隊は拠点の近くに嵐の目がある間は帯電する（速い・痛い・光る）。
        /// 帯電した雷槍兵に触れると小さく痺れる。嵐の無い章では FortressInteractions.StormActive が false＝何もしない。
        /// </summary>
        void TickStorm(int i, GruntModel m, GruntView v, in GruntSettings s, Vector3 player)
        {
            bool on = false;
            if (_fort != null && m.IsAlive)
            {
                if (s.IsStormSpear) on = _fort.StormNear(v.Position, StormChargeRange);
                int h = _homeOf[i];
                if (!on && h >= 0 && h < _baseViews.Length && _baseViews[h].Rule == BaseCampRule.StormEmpowered && !_baseModels[h].IsCaptured)
                    on = _fort.StormNear(_baseViews[h].Center, _baseViews[h].StormRange);
            }
            if (on && Time.time < _redStripStorm[i]) on = false; // 祓いの極み：浄化の波で帯電を剥がされている間
            if (on != _charged[i]) { _charged[i] = on; v.SetCharged(on); }
            if (!on || !s.IsStormSpear || m.State == GruntState.Dead || m.State == GruntState.Launched) return;
            // 触れると痺れる（小さなダメージ。1 体ずつ 0.8 秒おき）。
            if (Time.time < _contactAt[i]) return;
            Vector3 d = player - v.Position; d.y = 0f;
            if (d.sqrMagnitude > 1.3f * 1.3f) return;
            _contactAt[i] = Time.time + ContactInterval;
            AreaBlast.Query(v.Position + Vector3.up * 0.9f, 1.1f, LayerMask.GetMask("Hurtbox"), v.transform, _dropHits);
            foreach (var c in _dropHits)
            {
                if (c.Target is GruntTarget) continue;
                c.Target.ReceiveHit(new HitInfo
                {
                    Damage = ContactDamage, Point = c.Point, Direction = d.sqrMagnitude > 1e-4f ? d.normalized : v.Forward,
                    AttackerPosition = v.Position, AttackStep = 0, Shape = HitShape.Shock,
                });
            }
        }

        /// <summary>
        /// 落雷（嵐・呼び針・避雷針・プレイヤーへの雷のどれでも）：周り StormChainRadius 以内の帯電した者へ連鎖して倒す。
        /// 雷槍兵と嵐の拠点の守備隊は一撃で倒れる（拠点兵長は大ダメージ）＝呼び針で雷を誘って群れごと一掃できる。
        /// </summary>
        void OnStormStrike(Vector3 point)
        {
            for (int i = 0; i < _models.Length; i++)
            {
                if (!_charged[i] || !_models[i].IsAlive) continue;
                var v = _views[i];
                Vector3 d = v.Position - point; float dy = Mathf.Abs(d.y); d.y = 0f;
                if (d.magnitude > StormChainRadius || dy > 8f) continue;
                float dmg = _isCommander[i] ? 60f : 99999f;
                _models[i].Hit(dmg, d.sqrMagnitude > 1e-4f ? d.normalized : v.Forward, false, false, Vector3.zero, false, true, HitShape.Shock, true);
                _combatEvents.PublishEnemyCue(EnemyCueKind.ShotImpact, v.Position + Vector3.up);
            }
        }

        /// <summary>霧影兵が晴れているかを調べる高さ（胸の高さ）。</summary>
        const float VeilProbeHeight = 1.2f;

        /// <summary>
        /// 霧影兵：晴れている所（プレイヤーの周り・灯籠の光）に入ったら実体化（体を描き、斬れて、ロックオンできる）、
        /// 霧へ出て少し経つと溶ける（赤い目だけ・刃もロックオンも通らない）。実体化した瞬間に霧から光の粒が集まる。
        /// </summary>
        void TickVeil(int i, GruntModel m, GruntView v, in GruntSettings s)
        {
            if (!s.FogShade || _config.Fog == null || !m.IsAlive) return;
            bool clear = _config.Fog.IsClear(v.Position + Vector3.up * VeilProbeHeight) || Time.time < _redStripVeil[i]; // 浄化の波の間は霧に溶けない
            if (!_veil[i].Step(clear, Time.deltaTime)) return;
            v.SetVeiled(_veil[i].Veiled);
            if (!_veil[i].Veiled && _config.DissolveFx != null) _config.DissolveFx.Materialize(v.FxPoints, v.Position);
            if (_veil[i].Veiled) { _melee.Release(i); _ranged.Release(i); } // 溶けたら攻撃の番を返す（霧の中から振らない）
        }

        /// <summary>潜り兵が潜れる足元の水の深さ(m)。</summary>
        const float DiveMinDepth = 0.15f;
        /// <summary>潜る深さ(m)と、沈む・飛び出す秒数。</summary>
        const float DiveDepth = 1.9f;
        const float DiveSinkSeconds = 0.3f;
        /// <summary>背後へ回り込む位置（プレイヤーの後ろ何 m）。</summary>
        const float DiveBehindDistance = 1.7f;

        /// <summary>
        /// 潜り兵：潜った瞬間に沈めて水しぶき・斬れなくする、潜っている間は水の下をプレイヤーの背後へ運ぶ、
        /// 飛び出した瞬間に浮かせて水しぶき・プレイヤーへ向ける（頭脳はそのまま攻撃に入っている）。
        /// </summary>
        void TickDiver(int i, GruntModel m, GruntView v, in GruntSettings s, Vector3 player, float dt)
        {
            if (!s.Dives) return;
            if (m.ConsumeDive())
            {
                v.Sink(DiveDepth, DiveSinkSeconds);
                v.SetTargetable(false);
                _melee.Release(i);
                _combatEvents.PublishEnemyCue(EnemyCueKind.DiverSplash, WaterPoint(v.Position));
            }
            if (m.Submerged)
            {
                // 背後（プレイヤーの向きの反対）へ。残り時間で着くように進む（最低でも走る速さ）。
                Vector3 back = _player.CharacterForward; back.y = 0f;
                back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.forward;
                Vector3 target = player - back * DiveBehindDistance;
                float speed = Mathf.Max(s.RunSpeed * 1.6f, Flat(target - v.Position).magnitude / Mathf.Max(0.2f, s.SubmergedSeconds * 0.6f));
                v.MoveSubmerged(target, speed * dt);
            }
            if (m.ConsumeSurface())
            {
                v.Rise(DiveDepth, DiveSinkSeconds);
                v.SetTargetable(true);
                v.FaceTowards(player, 360f);
                _combatEvents.PublishEnemyCue(EnemyCueKind.DiverSplash, WaterPoint(v.Position));
            }
        }

        Vector3 WaterPoint(Vector3 at) => new Vector3(at.x, Mathf.Max(_tide.LevelAt(at), at.y), at.z);

        /// <summary>射手：溜めている間は手の上で光を膨らませ、放つ瞬間に光弾を飛ばす。斬られて溜めが途切れたら光を消す。</summary>
        void TickRanged(int i, GruntModel m, GruntView v, in GruntSettings s, Vector3 player, float dt)
        {
            if (!m.IsRanged || _config.Projectiles == null) return;
            if (m.Charging)
            {
                if (!_charging[i])
                {
                    _charging[i] = true;
                    _chargeTime[i] = 0f;
                    _combatEvents.PublishEnemyCue(EnemyCueKind.ShotCharge, v.HandPosition);
                }
                _chargeTime[i] += dt;
                // 溜まり具合＝溜め始めてからの時間（放つまで ≒ 0.7 秒）。
                _config.Projectiles.Charge(i, v.HandPosition, _chargeTime[i] / 0.7f);
            }
            if (m.ConsumeFire())
            {
                _charging[i] = false;
                Vector3 from = v.HandPosition;
                Vector3 target = player + Vector3.up * 1.0f; // 胸の高さを狙う（撃った瞬間の位置へまっすぐ）
                _config.Projectiles.Fire(i, from, target, s.ProjectileSpeed, s.Damage,
                    p => _combatEvents.PublishEnemyCue(EnemyCueKind.ShotImpact, p));
                _combatEvents.PublishEnemyCue(EnemyCueKind.ShotFired, from);
            }
            else if (_charging[i] && !m.Charging)
            {
                // 撃つ前に斬られた・吹き飛んだ：溜めた光を消す。
                _charging[i] = false;
                _config.Projectiles.CancelCharge(i);
            }
        }

        /// <summary>
        /// エリア制を進める（第 1 章の無双）。片付け → 門が開く → 道の中ほどで次のエリアに入る → 撃破を数え直す。
        /// 入った所を復活先に覚える（倒れたらそのエリアの入口から。2026-12-05「エリア 3 で死んだらエリア 3 から」）。
        /// </summary>
        void TickMusouArea(MusouRouteView route, Vector3 player, float dt)
        {
            var area = _encounter.MusouArea;
            int kills = _encounter.Kills.CurrentValue;
            bool changed = false;
            SampleTrail(player, dt);
            // 最初のエリアの入口＝群れとの戦いが始まった所（目覚めの灯火台まで戻さない）。
            if (_encounter.Engaged.CurrentValue && !_encounter.MusouRespawnPoint.HasValue)
                RememberRespawn(player, 0);
            if (area.Tick(kills, dt))
            {
                changed = true;
                // エリア制圧時に覚醒が残っていたら強制終了し、次のエリアへメリハリを付ける。
                _encounter.Awakening.Stop();
                _encounter.ReportMusouNotice(area.Area + 1 < area.AreaCount
                    ? $"エリア {area.Area + 1} 制圧　道が開いた" : "全エリア制圧 ─ 使徒への道が開いた");
                _combatEvents.PublishGameCue(GameCue.MusouMilestone);
                _combatEvents.PublishGameCue(GameCue.AreaSecured); // 締めの一撃（スロー・爆ぜ・大きな「エリア制圧」。MusouRushPresenter）
                DissolveAreaLeftovers();
            }
            if (route.DrawProgress(player, area, _encounter.BossUnlocked.CurrentValue))
            {
                area.Enter(route.CurrentPlaza, kills);
                RememberRespawn(player, route.CurrentPlaza);
                changed = true;
                if (area.Area < area.AreaCount) _encounter.ReportMusouNotice($"エリア {area.Area + 1}");
                else if (area.Area == area.BossArea)
                {
                    _encounter.ReportMusouNotice("使徒の広場");
                    DissolveAllForDuel();
                }
                else
                {
                    DissolveAllForDuel();
                }
            }
            // バトルエリア結界：未制圧広場へ入ったら結界を立ち上げ、プレイヤーと雑魚をリング内へ統一・封鎖する。
            // エリア制圧済み（AreaCleared / SpawnPaused）の間は絶対に押し戻さない三重ガード。
            bool newlyLocked = route.UpdateArenaBarrier(player, area);
            if (route.ArenaLocked && !area.AreaCleared && !area.SpawnPaused)
            {
                Vector3 ac = route.ArenaCenter;
                float ar = route.ArenaRadius;
                if (MusouArenaBarrierRules.TryClampInside(player.x, player.z, ac.x, ac.z, ar - 0.5f, out float px, out float pz))
                    _player.Displace(new Vector3(px - player.x, 0f, pz - player.z));
                for (int i = 0; i < _models.Length; i++)
                {
                    var m = _models[i];
                    if (!m.IsAlive || m.Submerged) continue;
                    Vector3 gp = _views[i].Position;
                    if (!MusouArenaBarrierRules.TryClampInside(gp.x, gp.z, ac.x, ac.z, ar - 0.9f, out float gx, out float gz)) continue;
                    if (newlyLocked && (gp - ac).sqrMagnitude > (ar + 8f) * (ar + 8f))
                    {
                        // 封鎖開始時に遠く離れた場所へ取り残されていた雑魚は回収し、リング内へ湧き直させる。
                        m.ForceDespawn();
                        _views[i].Deactivate();
                    }
                    else
                    {
                        _views[i].Displace(new Vector3(gx - gp.x, 0f, gz - gp.z), m.Airborne);
                    }
                }
            }
            _encounter.MusouApostleReady = area.Area >= area.BossArea;
            // エリア残り LastRushRemaining（25）体以下：ラストラッシュ発動（最後の数体を探すストレスを消し、一気に殺到させる）。
            int rem = area.Remaining(kills);
            _lastRushActive = !area.AreaCleared && area.Layout.IsLastRush(area.Area, rem);
            _encounter.MusouLastRush = _lastRushActive; // 曲を一段上げる・画面の縁を赤く脈打たせる（AudioDirector・MusouRushPresenter）
            if (_lastRushActive && _lastRushNotifiedArea != area.Area)
            {
                _lastRushNotifiedArea = area.Area;
                // 一行の知らせから「区切りの合図」へ格上げ（2026-12-06 L1）：暗転・太鼓・中央の大きな「最後の突撃　残り N」は
                // MusouRushPresenter が出す（知らせの欄と二重に出さない）。
                _combatEvents.PublishGameCue(GameCue.LastRush);
            }
            // 最後の突撃中：屋根や崖の上など攻撃の届かない高所・遠所に取り残された敵を地上へ降ろして詰みを防ぐ。
            if (_lastRushActive) PullStrandedLastRushEnemies(player);
            // 残り数は撃破のたびに変わるので、HUD は撃破数とこの版の両方を見て描き直す。
            if (changed) _encounter.BumpMusouArea();
        }

        /// <summary>
        /// 今のエリアにあと何体まで同時に置けるか（＝エリアの残り撃破数）。エリアの外（使徒の広場・全部片付けた後）は上限なし。
        /// </summary>
        int MusouAreaRoom()
        {
            var area = _encounter.MusouArea;
            if (area.Area >= area.AreaCount) return int.MaxValue;
            return area.Remaining(_encounter.Kills.CurrentValue);
        }

        /// <summary>
        /// エリアを制圧した瞬間に、まだ立っている本編側の雑魚を燃え崩れで消す（撃破には数えない）。
        /// 湧きをノルマまでに抑えても、吹き飛びで同時に倒れた分などで数体ずれることがある。「制圧」の後に敵が残ると
        /// 嘘の表示に見えるので、締めの一撃と同時に片付ける。隊長・灯台と門の敵・部隊はそれぞれの仕組みが管理するので残す。
        /// </summary>
        float _lastRushPullTimer;

        /// <summary>
        /// 最後の突撃中、高所（屋根・崖上）や遠方に取り残されて攻撃が届かない敵をプレイヤー付近の地上へ降ろす。
        /// 残り数体が屋根に引っかかって時間切れになる詰みを防ぐ。
        /// </summary>
        void PullStrandedLastRushEnemies(Vector3 player)
        {
            _lastRushPullTimer -= Time.deltaTime;
            if (_lastRushPullTimer > 0f) return;
            _lastRushPullTimer = 1.2f;
            var terrain = Terrain.activeTerrain;
            for (int i = 0; i < _models.Length; i++)
            {
                if (!_models[i].IsAlive) continue;
                Vector3 pos = _views[i].Position;
                float dy = Mathf.Abs(pos.y - player.y);
                float flatSq = Flat(pos - player).sqrMagnitude;
                if (dy <= 2.6f && flatSq <= 26f * 26f) continue;

                float angle = (i * 1.37f) % (Mathf.PI * 2f);
                Vector3 dest = player + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 10f;
                if (terrain != null) dest.y = terrain.SampleHeight(dest) + terrain.transform.position.y;
                else dest.y = player.y;
                // プレイヤーの方を向けて置く（GruntView に Warp は無いので、立ち位置と向きを揃える Place を使う）。
                _views[i].Place(dest, player - dest);
            }
        }

        void DissolveAreaLeftovers()
        {
            for (int i = 0; i < _models.Length; i++)
            {
                var m = _models[i];
                if (!m.IsAlive || IsSquadMember(i) || _isCommander[i] || i == _musouCaptain) continue;
                if (_battlefieldRoles[i] != BattlefieldRole.None) continue;
                _melee.Release(i);
                _ranged.Release(i);
                m.ForceDespawn();
                if (_config.DissolveFx != null) _config.DissolveFx.Dissolve(_views[i].FxPoints, _views[i].Position);
                _views[i].BeginDissolve(0.85f, _config.DissolveFx);
            }
        }

        /// <summary>
        /// 無双モードで中ボス（使徒）が出現した瞬間に呼ぶ：雑魚・精鋭（隊長）を含め場に残っている敵を全員片付け、
        /// 純粋な 1 対 1 の決闘にする。
        /// </summary>
        void DissolveAllForDuel()
        {
            for (int i = 0; i < _models.Length; i++)
            {
                var m = _models[i];
                if (!m.IsAlive) continue;
                _melee.Release(i);
                _ranged.Release(i);
                m.ForceDespawn();
                if (_config.DissolveFx != null) _config.DissolveFx.Dissolve(_views[i].FxPoints, _views[i].Position);
                _views[i].BeginDissolve(0.85f, _config.DissolveFx);
            }
            _musouCaptain = -1;
            _encounter.MusouCaptainPosition = null;
        }

        // ---- 復活先は「エリアの直前」（2026-12-06 ユーザー「死んだらエリアの直前で復活がいい。ボスで死んだらボスエリアの手前で」）
        // エリアに入ったとみなす所（道の中ほど）はもうエリアの中＝群れが湧く所なので、そこから通ってきた道を【復活の下がり】だけ戻った所にする。
        // 【なぜ通ってきた位置の記録を使うか】計算で下げた点は崖や段差で地面の高さが分からない。実際に立っていた位置なら必ず立てる。
        const float RespawnBackoff = 10f;      // 【復活の下がり】m
        const float TrailSampleSeconds = 0.25f;
        const int TrailLength = 80;            // 0.25 秒 × 80 ＝ 直前 20 秒ぶん
        readonly Vector3[] _trail = new Vector3[TrailLength];
        int _trailHead, _trailCount;
        float _trailTimer;

        void SampleTrail(Vector3 player, float dt)
        {
            _trailTimer -= dt;
            if (_trailTimer > 0f) return;
            _trailTimer = TrailSampleSeconds;
            if (!_player.IsGrounded) return; // 宙にいる位置は復活先にしない
            _trail[_trailHead] = player;
            _trailHead = (_trailHead + 1) % TrailLength;
            if (_trailCount < TrailLength) _trailCount++;
        }

        /// <summary>入った所から、通ってきた道を【復活の下がり】以上戻った一番新しい位置（無ければ入った所）。</summary>
        Vector3 BackedOff(Vector3 entry)
        {
            for (int k = 1; k <= _trailCount; k++)
            {
                Vector3 p = _trail[(_trailHead - k + TrailLength) % TrailLength];
                if (Flat(p - entry).sqrMagnitude >= RespawnBackoff * RespawnBackoff) return p;
            }
            return entry;
        }

        void RememberRespawn(Vector3 player, int plaza)
        {
            if (plaza > 0) player = BackedOff(player); // 最初のエリアは目覚めの所から歩いてくるので、戦いが始まった所のまま
            _encounter.MusouRespawnPoint = player;
            var layout = _encounter.MusouArea.Layout;
            var next = layout.PlazaAt(Mathf.Min(plaza + 1, layout.PlazaCount - 1));
            Vector3 toward = Flat(new Vector3(next.X, 0f, next.Z) - player);
            _encounter.MusouRespawnForward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
        }

        /// <summary>撃破数が規定数に届くまで、上限まで間隔ごとに補充する。隊長は撃破数の区切りで出す。</summary>
        void TickSpawning(Vector3 player, float dt)
        {
            // プレイヤーが平原（湧く範囲の中心から ActivationRadius 以内）に入るまでは湧かせない
            // （初期エリアでチュートリアルをしている間に群れが待ち構えていないように）。
            if (!_encounter.Engaged.CurrentValue)
            {
                // 無双の道がある時は最初のエリアの広場に近づいたら始める。
                Vector3 engageAt = _musou && _config.MusouRoute != null ? _config.MusouRoute.CenterOf(0) : _config.SpawnCenter;
                if (Flat(player - engageAt).magnitude > _config.ActivationRadius) return;
                _encounter.Engage();
                _initialWaveRemaining = _config.InitialWave; // 平原に入った瞬間、群れが一気に現れる
                _spawnTimer = 0f;
            }
            // 試作では聖骸へ進めるようになったあとも、寄り道して残りの祝福を得られる。
            if (!_musou && _encounter.BossUnlocked.CurrentValue) return;
            if (_generalActive || _bossActive || _bossDefeated) return; // 使徒・聖骸と戦っている間および撃破後は補充しない（完全 1 対 1）
            // 無双モードで全エリア制圧済み（使徒戦前・中・後・聖骸エリア）は、もう雑魚を湧かせない。
            if (_musou && _encounter.MusouArea.Cleared >= _encounter.MusouArea.AreaCount) return;

            if (_musou) RecycleLeftBehind(player);
            // エリアを片付けたら、次のエリアに入って少し経つまで通常の大量湧きは止める。
            // ただし広域マップ（第 2〜5 章）のエリア間移動中は退屈にならないよう道中に 20 体前後の雑魚を出す（一方通行の第 1・6 章は不要）。
            if (_musou && _config.MusouRoute != null && _encounter.MusouArea.SpawnPaused)
            {
                string chId = _config.MusouChapter != null ? _config.MusouChapter.ChapterId : "ch1";
                if (chId != "ch1" && chId != "ch6" && _encounter.MusouArea.InTransit && !_config.MusouRoute.ArenaLocked)
                    TickTransitSpawns(player, dt);
                return;
            }
            if (_musou && MusouStage >= 3 && _commanderVariant >= 0 && CountAlive(_commanderVariant) < 2)
                SpawnVariant(_commanderVariant, player);
            if (_baseViews.Length > 0)
            {
                if (_musou) TickFieldSpawns(player, dt);
                TickBases(player, dt);
                if (!_musou) TickFieldSpawns(player, dt);
                return;
            }

            // 隊長：撃破数が区切り（EveryKills の倍数）に届くたびに 1 体（上限と空きがあれば、補充の間隔に関係なく）。
            int kills = _encounter.Kills.CurrentValue;
            for (int v = 0; v < _variants.Length; v++)
            {
                var variant = _variants[v];
                if (variant.EveryKills <= 0 || (_musou && MusouStage < 3)) continue;
                if (kills / variant.EveryKills <= _milestoneSpawned[v]) continue;
                if (CountAlive(v) >= variant.MaxAlive) continue;
                if (SpawnVariant(v, player))
                {
                    _milestoneSpawned[v]++;
                    _combatEvents.PublishEnemyCue(EnemyCueKind.CaptainAppeared, player);
                }
            }

            int alive = 0;
            foreach (var m in _models) if (m.State != GruntState.Inactive) alive++;
            _spawnTimer -= dt;
            if (alive >= AliveLimit || _spawnTimer > 0f) return;

            int pick = PickVariant();
            if (pick < 0 || !SpawnVariant(pick, player)) return;
            // 始まりの一気に湧く分は短い間隔、そのあとは通常の補充間隔。
            if (_initialWaveRemaining > 0) { _initialWaveRemaining--; _spawnTimer = _config.InitialWaveInterval; }
            else _spawnTimer = _config.SpawnInterval;
        }

        /// <summary>
        /// 無双の試作：プレイヤーから【置き去りの回収距離】より離れた雑魚を、撃破にせず静かに消す。
        /// 一本道を進むと前の広場の生き残りが後ろに残り、生存数の上限を埋めて進む先に新しい群れが湧かなくなるため。
        /// 隊長（使徒の前の強敵）・灯台と門の敵・部隊は対象外（それぞれの仕組みが出し入れを管理している）。
        /// </summary>
        void RecycleLeftBehind(Vector3 player)
        {
            for (int i = 0; i < _models.Length; i++)
            {
                var m = _models[i];
                if (!m.IsAlive || IsSquadMember(i) || _isCommander[i] || i == _musouCaptain) continue;
                if (_battlefieldRoles[i] != BattlefieldRole.None) continue;
                // 吹き飛び・ダウン中の者は倒れる途中かもしれないので待つ（撃破の数え漏れを防ぐ）。
                if (m.State != GruntState.Move) continue;
                if (!MusouRunRules.LeftBehind(Flat(_views[i].Position - player).magnitude)) continue;
                _melee.Release(i);
                _ranged.Release(i);
                m.ForceDespawn();
                _views[i].Deactivate();
            }
        }

        /// <summary>重み付きランダムで種類を選ぶ（区切りで出る隊長と、上限に達した種類は除く）。</summary>
        int _musouCaptain = -1;
        bool _musouForestCaptain;
        const int ForestPlaza = 2; // 森の広場の番号（①岩場 ②平原 ③森）。森に入ったら最初の隊長をすぐ呼ぶ
        readonly MusouCaptainClock _musouCaptainClock = new MusouCaptainClock();

        // 戦闘中だけ経過する。退場と撃破を分け、祝福の報酬は撃破時だけ渡す。
        void TickMusouCaptain(Vector3 player, float dt)
        {
            // 中ボス（使徒）・聖骸戦中・使徒広場以降・ラストラッシュ中は精鋭を湧かせない（最後の突撃の演出と 1 対 1 を守る）。
            if (!_encounter.Engaged.CurrentValue || _encounter.BossUnlocked.CurrentValue
                || _lastRushActive || _generalActive || _bossActive || _bossDefeated
                || _encounter.MusouArea.Area >= _encounter.MusouArea.BossArea
                || _encounter.MusouArea.Cleared >= _encounter.MusouArea.AreaCount) return;
            _musouCaptainClock.Tick(dt);
            if (_musouCaptain >= 0)
            {
                if (_models[_musouCaptain].IsAlive)
                {
                    _encounter.MusouCaptainPosition = _views[_musouCaptain].Position;
                    if (!_musouCaptainClock.Expired) return;
                    _models[_musouCaptain].ForceDespawn();
                    _views[_musouCaptain].Deactivate();
                }
                else if (_models[_musouCaptain].State == GruntState.Dead) return; // 撃破は死亡処理に任せる。
                _musouCaptain = -1;
                _encounter.MusouCaptainPosition = null;
            }
            var route = _config.MusouRoute;
            if (!_musouCaptainClock.Ready || _commanderVariant < 0 || (route != null && route.CurrentPlaza == 0)) return;
            bool found = route != null ? TryMusouSpawnPoint(player, out Vector3 point) : TryPickSpawnPoint(player, out point);
            if (!found) return;
            _musouCaptain = SpawnAt(_commanderVariant, point, player, -1, true, 1.5f);
            if (_musouCaptain < 0) return;
            _musouCaptainClock.Spawned();
            _encounter.MusouCaptainPosition = point;
            _encounter.ReportMusouNotice("精鋭が現れた");
        }

        int PickVariant()
        {
            float sum = 0f;
            for (int v = 0; v < _variants.Length; v++) if (Pickable(v)) sum += _variants[v].Weight;
            if (sum <= 0f) return -1;
            float r = (float)_random.NextDouble() * sum;
            for (int v = 0; v < _variants.Length; v++)
            {
                if (!Pickable(v)) continue;
                r -= _variants[v].Weight;
                if (r <= 0f) return v;
            }
            return -1;
        }

        bool Pickable(int v) => (!_musou || MusouRunRules.VariantStage(_variants[v].Name) <= MusouStage) && !_variants[v].Commander && _variants[v].EveryKills <= 0 && _variants[v].Weight > 0f && CountAlive(v) < VariantLimit(_variants[v]);

        int CountAlive(int variant)
        {
            int n = 0;
            for (int i = 0; i < _models.Length; i++) if (_variantOf[i] == variant && !IsSquadMember(i) && _models[i].State != GruntState.Inactive) n++;
            return n;
        }

        // 灯台と門の敵は通常拠点の撃破ノルマには組み込まず、別々に追跡する。
        void TickMusouBattle(Vector3 player, float dt)
        {
            var battle = _encounter.MusouBattle;
            if (battle == null || !_encounter.Engaged.CurrentValue) return;
            bool started = battle.Started;
            bool lost = battle.BeaconLost;
            battle.Tick(dt);
            if (!battle.Started) return;
            if (!started) _encounter.ReportMusouNotice("味方の灯台が襲われている・増援の門が開いた");
            if (!lost && battle.BeaconLost) _encounter.ReportMusouNotice("灯台が落ちた。敵の精鋭が現れる");

            if (battle.Defending && _beaconAttackersSpawned < MusouBattlefield.DefenseQuota)
            {
                Vector3 offset = Quaternion.Euler(0f, _beaconAttackersSpawned * 90f, 0f) * (Vector3.forward * 5f);
                if (SpawnBattlefieldEnemy(PickVariant(), _encounter.MusouBeacon + offset, player, BattlefieldRole.BeaconAttacker))
                    _beaconAttackersSpawned++;
            }
            if (!battle.GateClosed && !_gateGuardSpawned)
                _gateGuardSpawned = SpawnBattlefieldEnemy(_commanderVariant, _encounter.MusouGate + Vector3.forward * 4f, player, BattlefieldRole.GateGuard, true);
            if (battle.BeaconLost && !_fallenBeaconCaptain)
                _fallenBeaconCaptain = SpawnBattlefieldEnemy(_commanderVariant, _encounter.MusouBeacon + Vector3.right * 4f, player, BattlefieldRole.Reinforcement, true);

            if (!battle.GateClosed || battle.BeaconLost)
            {
                _reinforcementTimer -= dt;
                if (_reinforcementTimer <= 0f)
                {
                    Vector3 point = !battle.GateClosed ? _encounter.MusouGate : _encounter.MusouBeacon;
                    float angle = Time.time * 60f;
                    Vector3 offset = Quaternion.Euler(0f, angle, 0f) * (Vector3.forward * 6f);
                    SpawnBattlefieldEnemy(PickVariant(), point + offset, player, BattlefieldRole.Reinforcement);
                    _reinforcementTimer = battle.GateOverrun ? 2f : 4f;
                }
            }

            int second = battle.Defending ? Mathf.CeilToInt(battle.Remaining) : 0;
            if (second == _lastObjectiveSecond && battle.DefeatedAttackers == _lastObjectiveKills &&
                battle.GateClosed == _lastObjectiveGateClosed && battle.Defending == _lastObjectiveDefending &&
                battle.GateOverrun == _lastObjectiveOverrun) return;
            _lastObjectiveSecond = second;
            _lastObjectiveKills = battle.DefeatedAttackers;
            _lastObjectiveGateClosed = battle.GateClosed;
            _lastObjectiveDefending = battle.Defending;
            _lastObjectiveOverrun = battle.GateOverrun;
            string beacon = battle.Defending ? $"灯台を守れ {second}秒・{battle.DefeatedAttackers}/{MusouBattlefield.DefenseQuota}" : null;
            string gate = battle.GateClosed ? null : battle.GateOverrun ? "増援が激化・門の番兵を倒せ" : "増援の門・番兵を倒せ";
            _encounter.SetMusouObjective(beacon == null ? gate : gate == null ? beacon : beacon + "　／　" + gate);
        }

        bool SpawnBattlefieldEnemy(int variant, Vector3 position, Vector3 player, BattlefieldRole role, bool captain = false)
        {
            if (variant < 0) return false;
            int slot = SpawnAt(variant, position, player, -1, captain, battlefield: true);
            if (slot < 0) return false;
            _battlefieldRoles[slot] = role;
            _battlefieldPosts[slot] = position;
            return true;
        }

        void OnBattlefieldEnemyDied(int index)
        {
            var battle = _encounter.MusouBattle;
            if (battle == null) return;
            var role = _battlefieldRoles[index];
            _battlefieldRoles[index] = BattlefieldRole.None;
            if (role == BattlefieldRole.BeaconAttacker)
            {
                battle.DefeatAttacker();
                if (battle.BeaconSaved) _encounter.ReportMusouNotice("味方の灯台を守った");
            }
            else if (role == BattlefieldRole.GateGuard)
            {
                battle.DefeatGateGuard();
                _encounter.ReportMusouNotice("増援の門を閉じた");
            }
        }

        bool SpawnVariant(int variant, Vector3 player)
        {
            if (!TryPickSpawnPoint(player, out Vector3 p)) return false;
            return SpawnAt(variant, p, player, -1, false) >= 0;
        }

        /// <summary>種類 variant の空いている 1 体を位置 p に出す（持ち場 home・兵長か）。出せたら番号、出せなければ -1。</summary>
        /// <param name="hpScale">HP の倍率（重装兵を拠点兵長にする時に硬くする）。</param>
        int SpawnAt(int variant, Vector3 p, Vector3 player, int home, bool commander, float hpScale = 1f, bool battlefield = false)
        {
            if (IsInExcludeZone(p)) return -1;
            if (_musou && !commander && !battlefield && MusouRunRules.VariantStage(_variants[variant].Name) > MusouStage)
                variant = 0; // 解禁前の部隊枠も先頭の剣兵で埋める。
            if (_musou && !commander)
            {
                int active = 0;
                int regular = 0;
                int areaAlive = 0; // エリアのノルマの枠を使う数（道の途中の部隊・隊長・灯台と門の敵は除く）
                int regularLimit = _encounter.MusouBattle != null
                    ? AliveLimit - MusouBattlefield.DefenseQuota - 2 : AliveLimit;
                for (int i = 0; i < _models.Length; i++)
                {
                    if (!_models[i].IsAlive) continue;
                    // 道の途中の部隊は数えない（2026-12-08）：先の道で待つ部隊（約 10 人）が同時の上限を埋め、戦っている広場に湧かなかった。
                    // 部隊は自分の決まった人数しか出さないので、上限から外しても増えすぎない（最大でも上限＋部隊の人数）。
                    if (IsSquadMember(i)) continue;
                    active++;
                    if (_battlefieldRoles[i] == BattlefieldRole.None && !_isCommander[i]) regular++;
                    if (_battlefieldRoles[i] == BattlefieldRole.None && !_isCommander[i] && !IsSquadMember(i) && i != _musouCaptain) areaAlive++;
                }
                // 灯台の襲撃隊と門の増援に枠を残す。満員でも本編側の雑魚を消さずに出せる。
                if (active >= AliveLimit || (!battlefield && regular >= regularLimit)) return -1;
                // エリアのノルマより多く出さない（2026-12-07 試遊「敵が残っていても制圧と出る」）。
                // 制圧は撃破数で決まるのに、湧きは同時の上限（AliveLimit）しか見ていなかったので、残り 3 体の時に 20 体いる＝
                // 3 体倒した所で「制圧」と出て 17 体が残っていた。いる数をエリアの残り数までに抑える＝最後の 1 体を倒した瞬間に制圧。
                // 灯台・門の敵（battlefield）は別の仕組みで数えるので対象外。
                // 道の途中の部隊も数えない（2026-12-08 自動の通しで発覚）：別のエリアの道で待つ 8 人の部隊を数えていたので、
                // 残り 8 の時に「もう 8 体いる」とみなして湧かせず、広場に誰もいないまま制圧できなくなった。
                if (!battlefield && _config.MusouRoute != null && areaAlive >= MusouAreaRoom()) return -1;
            }
            for (int i = 0; i < _models.Length; i++)
            {
                if (_variantOf[i] != variant || _models[i].State != GruntState.Inactive || _views[i].IsDissolving) continue; // 燃え崩れの最中の個体は再利用しない
                Quaternion face = Quaternion.LookRotation(Flat(player - p).sqrMagnitude > 1e-4f ? Flat(player - p) : Vector3.forward);
                _views[i].Activate(p, face);
                _views[i].BeginMaterialize(0.5f); // シアンの縁で組み上がる
                var settings = _variants[variant].Settings;
                if (hpScale > 0f && !Mathf.Approximately(hpScale, 1f)) settings.MaxHp *= hpScale;
                if (_musou)
                {
                    // 無双の雑魚 HP を +45% 引き上げ、ビルド強化後でもコンボや特殊攻撃の手応えがしっかり残るようにする。
                    settings.MaxHp *= 1.45f;
                    // 無双アーマー制：盾持ち・重装・精鋭は完全無効ブロックをやめてアーマーゲージ（頭上 UI の下ゲージ）を持たせる。
                    string varName = _variants[variant].Name ?? "";
                    bool hasShieldOrElite = commander || settings.GuardAll || settings.GuardHalfAngle > 0f
                        || varName.Contains("盾") || varName.Contains("重装") || varName.Contains("隊長") || varName.Contains("鉄衛");
                    if (hasShieldOrElite)
                    {
                        settings.ArmorMode = true;
                        settings.GuardAll = false;
                        settings.GuardHalfAngle = 0f;
                        if (settings.Poise <= 0f) settings.Poise = Mathf.Max(45f, settings.MaxHp * 0.85f);
                        if (settings.DownDamageMultiplier < 1.3f) settings.DownDamageMultiplier = 1.5f;
                    }
                    else
                    {
                        settings.Poise = 0f;
                    }
                }
                _models[i].Spawn(settings);
                if (_musou)
                {
                    _chains[i] = null;
                    _musouMoveAt[i] = Time.time + MusouRunRules.UnitSpread(i, 4) * MusouRunRules.SurroundDelay;
                    _battlefieldRoles[i] = BattlefieldRole.None;
                }
                _lastAnimSerial[i] = -1;
                _charging[i] = false;
                _charged[i] = false;
                _views[i].SetCharged(false);
                _views[i].SetRushGlow(false);
                _redStripStorm[i] = _redStripVeil[i] = _redStripPoise[i] = 0f;
                _homeOf[i] = home;
                _isCommander[i] = commander;
                // 精鋭（隊長・兵長・鉄衛）は群れの中でもロックオンが吸い付きやすいよう優先ボーナスを付ける。
                string vName = _variants[variant].Name ?? "";
                bool isElite = commander || vName.Contains("隊長") || vName.Contains("鉄衛");
                _views[i].SetLockOnPriority(isElite ? 0.75f : 0f);
                if (_config.DissolveFx != null) _config.DissolveFx.Materialize(_views[i].FxPoints, p);
                // 霧影兵：霧の中に出たら最初から溶けている（赤い目だけ）。
                _veil[i] = FogVeil.Start(!settings.FogShade || _config.Fog == null || _config.Fog.IsClear(p + Vector3.up * VeilProbeHeight));
                _views[i].SetVeiled(_veil[i].Veiled);
                return i;
            }
            return -1;
        }

        // ---------------------------------------------------------------- 拠点の外の部隊

        /// <summary>
        /// 部隊ごと：近づいたら出し（待ち伏せは周りの輪から這い出る、見回りは道の上に現れる）、
        /// 見つかった瞬間に知らせる。プールは拠点と共用で、空きが足りなければ出せた分だけ。
        /// </summary>
        void TickSquads(Vector3 player, float dt)
        {
            for (int sq = 0; sq < _squads.Length; sq++)
            {
                var model = _squads[sq];
                // 水の底の待ち伏せ（満潮の船渠・運河・防波堤）は、水が引くまで現れない（深みの中に出ても戦えない）。
                Vector3 at = _squadViews[sq].transform.position;
                if (model.State == SquadState.Dormant && _tide.DepthAt(at, at.y) > 0.8f) continue;
                if (model.State == SquadState.Dormant && _squadViews[sq].DebugSuppressed) continue; // エディタのデバッグ開始で眠らせた部隊
                if (model.Tick(player, dt)) SpawnSquad(sq, player);
                // 見回りに見つかった知らせは出さない（「いらないかも」2026-10-07。襲ってくる動きで分かる）。
                _squadEngagedShown[sq] = model.Engaged;
            }
        }

        void SpawnSquad(int sq, Vector3 player)
        {
            var view = _squadViews[sq];
            var model = _squads[sq];
            bool ambush = model.Kind == SquadKind.Ambush;
            int total = 0;
            foreach (var m in view.Members) total += Mathf.Max(0, m.Count);
            int spawned = 0, k = 0;
            float phase = (float)_random.NextDouble() * Mathf.PI * 2f;
            foreach (var member in view.Members)
            {
                int variant = FindVariant(member.Variant);
                if (variant < 0) continue;
                for (int n = 0; n < member.Count; n++, k++)
                {
                    // 待ち伏せは部隊の中心を囲む輪から一斉に（踏み込んだプレイヤーを囲む）、見回りは中心の近くにかたまって。
                    float a = phase + k * Mathf.PI * 2f / Mathf.Max(1, total);
                    float r = ambush ? view.SpawnRadius : 2.2f;
                    Vector3 p = model.Center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    int i = SpawnAt(variant, p, player, SquadHome(sq), false);
                    if (i < 0) continue;
                    spawned++;
                    if (!ambush) continue;
                    _views[i].Rise(view.RiseDepth, view.RiseSeconds);
                    // 浅瀬から這い出る時だけ水しぶき（陸では出現の光の粒だけ）。
                    Vector3 at = _views[i].Position;
                    float ground = at.y + view.RiseDepth;
                    if (_tide.DepthAt(at, ground) > 0.05f)
                        _combatEvents.PublishEnemyCue(EnemyCueKind.AmbushRise, new Vector3(at.x, _tide.LevelAt(at), at.z));
                }
            }
            model.OnSpawned(spawned);
            if (spawned <= 0) return;
            if (model.Wave > 1) _encounter.ReportSquad(new SquadEvent(view, SquadEventKind.Wave, model.Wave, model.WaveCount));
            else if (ambush && !model.IsManual) _combatEvents.PublishEnemyCue(EnemyCueKind.Ambush, model.Center);
        }

        readonly System.Collections.Generic.List<BladeHitCandidate> _dropHits = new();

        /// <summary>飛び降りの着地：周り DropRadius のプレイヤーに一撃（雑魚どうしは当てない）＋土煙の合図。</summary>
        void DropImpact(int i, GruntView v, in GruntSettings s)
        {
            float radius = s.DropRadius > 0f ? s.DropRadius : 2.4f;
            AreaBlast.Query(v.Position + Vector3.up * 0.8f, radius, LayerMask.GetMask("Hurtbox"), v.transform, _dropHits);
            foreach (var c in _dropHits)
            {
                if (c.Target is GruntTarget) continue;
                Vector3 dir = c.Point - v.Position;
                dir.y = 0f;
                c.Target.ReceiveHit(new HitInfo
                {
                    Damage = s.Damage * (s.DropDamageScale > 0f ? s.DropDamageScale : 2.5f),
                    Point = c.Point,
                    Direction = dir.sqrMagnitude > 1e-4f ? dir.normalized : v.Forward,
                    AttackerPosition = v.Position,
                    AttackStep = 1,
                });
            }
        }

        int FindVariant(string name)
        {
            for (int v = 0; v < _variants.Length; v++)
                if (_variants[v].Prefab != null && _variants[v].Name == name) return v;
            return -1;
        }

        // ---------------------------------------------------------------- 拠点

        /// <summary>拠点ごと：兵長を呼ばれていれば中央に出し、守備隊が足りなければ補充する（制圧済みの拠点は何もしない）。</summary>
        void TickBases(Vector3 player, float dt)
        {
            // 同時の上限は拠点と平原の雑魚だけで数える（道の途中の部隊のせいで拠点の守りが減らないように）。
            int aliveTotal = 0;
            int field = 0;
            for (int i = 0; i < _models.Length; i++)
            {
                if (!IsSquadMember(i) && _models[i].State != GruntState.Inactive) aliveTotal++;
                if (_musou && _homeOf[i] == -1 && !_isCommander[i] && _models[i].IsAlive) field++;
            }
            // 離れた拠点の守備隊だけで上限を使い切ると、広場の前方に新しい群れが出ない。
            int reserved = _musou ? Mathf.Max(0, Mathf.Min(AliveLimit, MusouRunRules.FieldSpawnReserve) - field) : 0;

            for (int b = 0; b < _baseViews.Length; b++)
            {
                var model = _baseModels[b];
                if (model.IsCaptured) continue;
                var camp = _baseViews[b];
                // 無双の試作：遠くの拠点（閉じた分岐の先など）には守備隊を補充しない。届かない守備隊が上限を埋めるのを防ぐ。
                // 置いた守備隊は離れれば RecycleLeftBehind が回収するので、近づいた時にまた補充される。
                if (_musou && MusouRunRules.LeftBehind(Flat(camp.Center - player).magnitude - camp.Radius)) continue;
                TickBaseRule(b, player, dt);

                if (model.ConsumeCommanderRequest())
                {
                    int commanderVariant = CommanderVariantOf(camp);
                    if (commanderVariant < 0)
                    {
                        // 兵長の種類が無い：規定数を倒した時点で制圧（兵長なしの拠点）。
                        model.OnCommanderSpawned();
                        model.OnCommanderKilled();
                        Capture(b);
                        continue;
                    }
                    if (SpawnAt(commanderVariant, camp.Center, player, b, true, camp.CommanderHpScale) >= 0)
                    {
                        model.OnCommanderSpawned();
                        _encounter.ReportCommanderAppeared(b, camp.Center);
                        _combatEvents.PublishEnemyCue(EnemyCueKind.CommanderAppeared, camp.Center);
                        aliveTotal++;
                    }
                    else model.RetryCommander(); // プールが空：次のフレームにもう一度
                    SyncBase(b);
                }

                int garrison = 0;
                for (int i = 0; i < _models.Length; i++)
                    if (_homeOf[i] == b && !_isCommander[i] && _models[i].IsAlive) garrison++;
                if (garrison >= camp.GarrisonSize + (_musou ? 4 : 0) + _garrisonBonus[b]) { _baseFilled[b] = true; continue; }
                // 封印の拠点：封石を解くまでは、最初の守備隊がそろった後は補充しない（2026-10-21「無限湧き？」）。
                // 倒しても数えない上に湧き続けると、終わりの無い戦いに見えた。全部倒せば静かになり、封石を解くと補充と数え始めが戻る。
                if (_baseFilled[b] && model.KillsPaused && camp.Rule == BaseCampRule.SealGuarded) continue;

                _baseTimers[b] -= dt;
                if (_baseTimers[b] > 0f || aliveTotal >= AliveLimit - reserved) continue;
                // 潮の拠点で楔が水に浸かっている間は、潜り兵ばかりが湧く（倒しても数えない＝水の中から湧き直す）。
                int pick = _tideGuarded[b] ? FindVariant(camp.TideVariant) : -1;
                if (pick < 0) pick = PickVariant();
                if (pick < 0 || !TryPickCampPoint(camp, player, out Vector3 p)) continue;
                if (SpawnAt(pick, p, player, b, false) < 0) continue;
                aliveTotal++;
                // 最初の守備隊がそろうまでは短い間隔（平原に入った瞬間に拠点が守られている）、そのあとは補充の間隔。
                _baseTimers[b] = _baseFilled[b] ? camp.ReinforceInterval : _config.InitialWaveInterval;
            }
        }

        /// <summary>拠点兵長の種類（拠点で指定があればそれ、無ければ群れの既定＝隊長）。</summary>
        int CommanderVariantOf(BaseCamp camp)
        {
            if (!string.IsNullOrEmpty(camp.CommanderVariant))
            {
                int v = FindVariant(camp.CommanderVariant);
                if (v >= 0) return v;
            }
            return _commanderVariant;
        }

        /// <summary>
        /// 拠点ごとの決まり（BaseCampRule）を 1 フレーム進める。制圧前の拠点だけ。
        ///  ・潮の拠点：楔の足元が水に浸かっている間は倒しても数えない（KillsPaused）。潮が引いた／戻った瞬間を知らせる。
        ///  ・狼煙の拠点：踏み込んだら狼煙台に火が入り、時間内に壊さないと狼煙が上がって増援（兵長までの数と守備隊が増える）。
        /// HUD の行に今の様子（「潮が澱の柱を守る」「狼煙まで n 秒」）を添える。
        /// </summary>
        void TickBaseRule(int b, Vector3 player, float dt)
        {
            var camp = _baseViews[b];
            var model = _baseModels[b];
            string note = null;
            switch (camp.Rule)
            {
                case BaseCampRule.TideGuarded:
                {
                    bool guarded = _tide.DepthAt(camp.Center, camp.Center.y) > TideGuardDepth;
                    camp.SetSubmerged(guarded); // 水没の見た目（光と柱を暗くして揺らす）。潮が引くと明るく戻る
                    // 無双モードではエリア制圧が主軸のため、拠点のカウント停止や足止め警告は出さない。
                    model.KillsPaused = !_musou && guarded;
                    if (!_musou && _ruleStarted[b] && guarded != _tideGuarded[b])
                        _encounter.ReportBaseEvent(guarded ? BaseCampEventKind.TideReturned : BaseCampEventKind.TideReceded, b, camp.Center);
                    _tideGuarded[b] = guarded;
                    if (!_musou && guarded) note = "澱の柱が水に沈んでいる。水門を開いて潮を引かせろ"; // 2026-11-16：「潮が澱の柱を守る」は意味が通じないと言われ、状況と解き方をそのまま書く
                    break;
                }
                case BaseCampRule.FogGuarded:
                {
                    // 霧の拠点：通常モードは灯籠の光の中に無い間カウント停止。無双モードでは灯籠は選べるご褒美とし、カウントは止めない。
                    bool guarded = _config.Fog != null && !_config.Fog.IsClear(camp.Center + Vector3.up, includePlayer: false);
                    model.KillsPaused = !_musou && guarded;
                    if (!_musou && _ruleStarted[b] && guarded != _tideGuarded[b])
                        _encounter.ReportBaseEvent(guarded ? BaseCampEventKind.FogReturned : BaseCampEventKind.FogLifted, b, camp.Center);
                    _tideGuarded[b] = guarded; // 「守られている間は決まった種類が湧く」は潮の拠点と同じ仕組み（BaseCamp.TideVariant＝霧影兵）
                    if (!_musou && guarded && !_fogWarned[b] && Flat(player - camp.Center).magnitude <= camp.AggroRadius)
                    {
                        _fogWarned[b] = true;
                        _encounter.ReportBaseEvent(BaseCampEventKind.FogGuarded, b, camp.Center);
                    }
                    if (!_musou && guarded) note = "霧が澱の柱を守る。灯籠を灯せ";
                    break;
                }
                case BaseCampRule.SealGuarded:
                {
                    // 封印の拠点（第 4 章）：通常モードは高みの封石を解くまでカウント停止。無双モードではカウントを止めない。
                    bool guarded = camp.Seal != null && !camp.Seal.IsActive;
                    model.KillsPaused = !_musou && guarded;
                    if (!_musou && _ruleStarted[b] && !guarded && _tideGuarded[b])
                        _encounter.ReportBaseEvent(BaseCampEventKind.SealBroken, b, camp.Center);
                    _tideGuarded[b] = guarded; // 守られている間に湧く種類（TideVariant）は空＝ふつうの顔ぶれ
                    if (!_musou && guarded && !_fogWarned[b] && Flat(player - camp.Center).magnitude <= camp.AggroRadius)
                    {
                        _fogWarned[b] = true;
                        _encounter.ReportBaseEvent(BaseCampEventKind.SealGuarded, b, camp.Center);
                    }
                    if (!_musou && guarded) note = "封印が澱の柱を守る。高みの封石を解け";
                    break;
                }
                case BaseCampRule.StormEmpowered:
                {
                    // 嵐の拠点（第 5 章）：嵐の目が近い間は守備隊が雷をまとって強い（TickStorm）。目が遠い時に戦うか、雷を守備隊に落とさせる。
                    bool empowered = _fort != null && _fort.StormNear(camp.Center, camp.StormRange);
                    if (_ruleStarted[b] && empowered && !_tideGuarded[b] && Flat(player - camp.Center).magnitude <= camp.AggroRadius * 1.6f)
                        _encounter.ReportBaseEvent(BaseCampEventKind.StormSurge, b, camp.Center);
                    _tideGuarded[b] = empowered;
                    if (empowered) note = "嵐が近い。守備隊が雷をまとっている";
                    break;
                }
                case BaseCampRule.DockWater:
                    note = "海へ落とせば一撃で倒せる";
                    break;
                case BaseCampRule.Beacon:
                {
                    var timer = _beacons[b];
                    if (timer == null) break;
                    if (camp.Beacon != null && camp.Beacon.ConsumeDestroyed() && timer.Destroy())
                        _encounter.ReportBaseEvent(BaseCampEventKind.BeaconDestroyed, b, camp.Beacon.Position);
                    var before = timer.State;
                    bool engaged = Flat(player - camp.Center).magnitude <= camp.AggroRadius;
                    if (timer.Tick(dt, engaged))
                    {
                        // 狼煙が上がった：増援。兵長までの数と守備隊が増え、すぐに湧き始める。
                        model.AddRequiredKills(camp.BeaconReinforcement);
                        _garrisonBonus[b] = camp.BeaconReinforcement;
                        _baseTimers[b] = 0f;
                        _encounter.ReportBaseEvent(BaseCampEventKind.BeaconRaised, b, camp.Center);
                    }
                    if (before == BeaconTimer.Phase.Idle && timer.State == BeaconTimer.Phase.Burning)
                        _encounter.ReportBaseEvent(BaseCampEventKind.BeaconLit, b, camp.Beacon != null ? camp.Beacon.Position : camp.Center);
                    if (camp.Beacon != null)
                        camp.Beacon.SetProgress(timer.State == BeaconTimer.Phase.Burning, timer.Progress, timer.State == BeaconTimer.Phase.Raised);
                    if (timer.State == BeaconTimer.Phase.Burning) note = "狼煙まで " + Mathf.CeilToInt(timer.Remaining) + " 秒";
                    break;
                }
            }
            _ruleStarted[b] = true;
            if (note != _baseNote[b]) { _baseNote[b] = note; SyncBase(b); }
        }

        /// <summary>
        /// 平原を歩く雑魚の上限（純粋関数）。拠点が無い（total 0）なら max のまま、あれば max × 残り拠点 / 総数（切り捨て）。
        /// 例：max 14・3 拠点 → 14 → 9 → 4 → 0。
        /// </summary>
        public static int FieldCap(int max, int captured, int total)
        {
            if (total <= 0) return max;
            int remaining = Mathf.Clamp(total - captured, 0, total);
            return Mathf.FloorToInt(max * (remaining / (float)total) + 0.0001f);
        }

        /// <summary>拠点に属さず平原を歩き回る雑魚の補充（上限は FieldMaxAlive を制圧の進み具合で減らした値）。</summary>
        void TickFieldSpawns(Vector3 player, float dt)
        {
            int field = 0;
            for (int i = 0; i < _models.Length; i++) if (_homeOf[i] == -1 && _models[i].State != GruntState.Inactive) field++;
            _spawnTimer -= dt;
            // 2026-11-15 試遊2「拠点を制圧しても敵が出続けて次の目的がわかりづらい」：制圧が進むほど平原を歩く雑魚の上限を下げ、全制圧で 0。
            int cap = _musou ? AliveLimit : FieldCap(_config.FieldMaxAlive, _encounter.BasesCaptured.CurrentValue, _encounter.BasesTotal.CurrentValue);
            if (_musou && field < cap && _spawnTimer <= 0f)
            {
                // 敵数が上限の半分未満（エリア開始直後や大掃討の直後）は一度の補充数を倍にして密度を素早く戻す。
                int batch = field < cap / 2 ? MusouRunRules.SpawnBatch * 2 : MusouRunRules.SpawnBatch;
                int spawned = 0;
                for (int i = 0; i < batch && field < cap; i++)
                {
                    int variant = PickVariant();
                    if (variant < 0 || !TryMusouSpawnPoint(player, out Vector3 point)) continue;
                    if (SpawnAt(variant, point, player, -1, false) >= 0) { field++; spawned++; }
                }
                _spawnTimer = spawned > 0 ? _config.SpawnInterval : 0.08f;
                return;
            }
            if (field >= cap || _spawnTimer > 0f) return;
            int pick = PickVariant();
            if (pick < 0 || !SpawnVariant(pick, player)) return;
            _spawnTimer = _musou ? _config.SpawnInterval * 0.45f : _config.SpawnInterval;
        }

        /// <summary>拠点の円の中の、プレイヤーから少し離れた点（楔の台座の上は避ける）。</summary>
        bool TryPickCampPoint(BaseCamp camp, Vector3 player, out Vector3 point)
        {
            for (int k = 0; k < 10; k++)
            {
                float a = (float)_random.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(0.35f, 1f, Mathf.Sqrt((float)_random.NextDouble())) * camp.Radius;
                point = camp.Center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (Flat(point - player).magnitude >= 4f) return true;
            }
            point = default;
            return false;
        }

        /// <summary>雑魚 i が倒れた：持ち場の拠点に数える（守備隊→兵長まであと何体、兵長→制圧）。</summary>
        /// <returns>決めの一撃だったか（部隊を倒しきった）。</returns>
        bool OnGruntDied(int i)
        {
            if (IsSquadMember(i))
            {
                int sq = SquadOf(i);
                if (sq < _squads.Length && _squads[sq].OnMemberDied())
                {
                    // 部隊を倒しきった：おまけの灯火の欠片と知らせ（合図で出る部隊の知らせは、待っている仕掛けが出す）。
                    var model = _squads[sq];
                    Vector3 c = model.Center;
                    _combatEvents.PublishEmbers(_squadViews[sq].BonusEmbers, c);
                    if (!model.IsManual) _combatEvents.PublishEnemyCue(EnemyCueKind.SquadCleared, c);
                    _encounter.ReportSquad(new SquadEvent(_squadViews[sq], SquadEventKind.Cleared, model.Wave, model.WaveCount));
                    return true;
                }
                return false;
            }
            int b = _homeOf[i];
            if (_musou || b < 0 || b >= _baseModels.Length) return false;
            if (_isCommander[i])
            {
                if (_baseModels[b].OnCommanderKilled()) Capture(b);
            }
            else _baseModels[b].OnGarrisonKilled();
            SyncBase(b);
            return false;
        }

        /// <summary>拠点 b を制圧した：楔を味方の色に、進み具合へ知らせる（全部制圧でボスの門が開く）。</summary>
        void Capture(int b)
        {
            var center = _baseViews[b].Center;
            // 狼煙の拠点を燃えている途中で制圧したら火を消す（上がった狼煙はそのまま）。
            var beacon = _baseViews[b].Beacon;
            if (beacon != null && _beacons[b] != null) beacon.SetProgress(false, 0f, _beacons[b].State == BeaconTimer.Phase.Raised);
            SyncBase(b);
            _encounter.ReportCaptured(b, center);
            _combatEvents.PublishEnemyCue(EnemyCueKind.BaseCaptured, center);
        }

        /// <summary>拠点 b の状態を HUD（EncounterModel）と見た目（BaseCamp）へ反映する（状態が変わった時だけ見た目を書く）。</summary>
        void SyncBase(int b)
        {
            var model = _baseModels[b];
            _encounter.SetBaseStatus(b, model.State, model.KillsRemaining, model.State == BaseCampState.Hostile ? _baseNote[b] : null);
            if (_baseShown[b] == model.State) return;
            _baseShown[b] = model.State;
            _baseViews[b].SetState(model.State);
        }

        /// <summary>
        /// 雑魚 i が向く先。襲っている時と、襲っていなくてもプレイヤーが近い時はプレイヤーを見る（警戒）。
        /// 持ち場で待つ時は、拠点の中心から外向き（楔を背に守る）。
        /// </summary>
        Vector3 FaceTarget(int i, Vector3 position, Vector3 player)
        {
            if (_engaged[i]) return player;
            if (IsSquadMember(i))
            {
                // 見回り：歩いている間は行き先（輪の自分の場所）を向き、着いたら中心から外向き（周りを見張る）。
                Vector3 toSlot = Flat(_slots[i] - position);
                if (toSlot.magnitude > 1f) return position + toSlot;
                Vector3 away = Flat(position - _squads[SquadOf(i)].Center);
                return away.sqrMagnitude > 1e-4f ? position + away : player;
            }
            if (Flat(player - position).magnitude < 20f) return player;
            int b = _homeOf[i];
            Vector3 center = b >= 0 && b < _baseCenters.Count ? _baseCenters[b] : _config.SpawnCenter;
            Vector3 outward = Flat(position - center);
            return outward.sqrMagnitude > 1e-4f ? position + outward : player;
        }

        const int TransitMaxAlive = 26;       // 【移動中の同時上限】体（道中でも一撃で消えず無双感を保てる群れ数）
        const int TransitBatch = 10;          // 【移動中に一度に出す数】体（パラパラではなく群れ単位でドッと出す）
        const float TransitInterval = 0.85f;  // 【移動中の補充間隔】秒

        /// <summary>エリア間の移動中に進行方向へ少数の雑魚を出す（道中の退屈さを解消しつつ覚醒・コンボをつなぐ）。</summary>
        void TickTransitSpawns(Vector3 player, float dt)
        {
            int alive = 0;
            for (int i = 0; i < _models.Length; i++)
                if (_homeOf[i] == -1 && _models[i].State != GruntState.Inactive) alive++;
            _spawnTimer -= dt;
            if (alive >= TransitMaxAlive || _spawnTimer > 0f) return;
            int spawned = 0;
            for (int i = 0; i < TransitBatch && alive < TransitMaxAlive; i++)
            {
                int variant = PickVariant();
                if (variant < 0 || !TryMusouSpawnPoint(player, out Vector3 point, transit: true)) continue;
                if (SpawnAt(variant, point, player, -1, false) >= 0) { alive++; spawned++; }
            }
            _spawnTimer = spawned > 0 ? TransitInterval : 0.45f;
        }

        const float SpawnMaxRise = 3.5f; // 【湧く所の高さの差の上限】m（5m では崖の途中の段にも湧いた）

        bool TryMusouSpawnPoint(Vector3 player, out Vector3 point, bool transit = false)
        {
            var route = _config.MusouRoute;
            bool locked = !transit && route != null && route.ArenaLocked;
            Vector3 forward = Flat(_player.GetCameraRelativeMoveDirection(Vector2.up));
            if (forward.sqrMagnitude < 0.01f) forward = Flat(_player.CharacterForward);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            int ground = LayerMask.GetMask("Default", "Environment");
            int tries = locked ? 30 : 8;
            float maxRise = locked ? 5.5f : SpawnMaxRise;
            // 結界内は沼地（第3章 腐れ沼等）の歩ける浅瀬でも湧き切れを起こさないよう 1.05m まで許容する（溺れ深さ IsTooDeep は厳守）。
            float maxDepth = locked ? 1.05f : 0.45f;
            for (int i = 0; i < tries; i++)
            {
                if (locked)
                {
                    // 結界封鎖中はプレイヤーの向きに左右されず、結界中心の全周 360°（半径 4m〜リング内縁）から確実に湧き点を選ぶ。
                    float rad = (float)_random.NextDouble() * Mathf.PI * 2f;
                    float maxR = Mathf.Max(6f, route.ArenaRadius - MusouRunRules.ArenaSpawnMargin);
                    float r = Mathf.Lerp(4f, maxR, Mathf.Sqrt((float)_random.NextDouble()));
                    point = new Vector3(route.ArenaCenter.x + Mathf.Cos(rad) * r, player.y, route.ArenaCenter.z + Mathf.Sin(rad) * r);
                    // プレイヤーの目の前（3.5m 以内）の唐突な出現だけ避ける（後半の試行では許容して湧き切れを防ぐ）。
                    if (i < 16 && Flat(point - player).sqrMagnitude < 3.5f * 3.5f) continue;
                }
                else
                {
                    float angle = ((float)_random.NextDouble() - 0.5f) * 150f;
                    float distance = MusouRunRules.SpawnDistance((float)_random.NextDouble());
                    point = player + Quaternion.Euler(0f, angle, 0f) * forward.normalized * distance;
                }
                if (IsInExcludeZone(point)) continue;
                if (route != null && (transit ? !route.AllowsTransitSpawn(point) : !route.AllowsSpawn(player, point))) continue;
                if (!Physics.Raycast(point + Vector3.up * 16f, Vector3.down, out var hit, 32f, ground, QueryTriggerInteraction.Ignore)) continue;
                bool relaxed = locked && i >= 16;
                float riseLimit = relaxed && !(hit.collider is TerrainCollider) ? 2.5f : maxRise;
                if (hit.normal.y < (relaxed ? 0.55f : 0.60f) || Mathf.Abs(hit.point.y - player.y) > riseLimit) continue;
                // 2026-12-06 試遊「敵がプレイヤーが行けないところにいる」：基本は TerrainCollider＋視線通過を優先。
                // 結界内の後半試行では沼の遺跡床・桟橋・柱影による湧き切れを防ぐため平坦床と視線遮蔽を緩和する。
                if (!relaxed && !(hit.collider is TerrainCollider)) continue;
                if (!relaxed)
                {
                    Vector3 eye = player + Vector3.up * 1.2f, target = hit.point + Vector3.up * 1.2f;
                    if (Physics.Linecast(eye, target, ground, QueryTriggerInteraction.Ignore)) continue;
                }
                if (_tide != null && (_tide.IsTooDeep(hit.point, hit.point.y) || _tide.DepthAt(hit.point, hit.point.y) > maxDepth)) continue;
                point = hit.point;
                return true;
            }
            // 最終フォールバック：結界内で地形・水深条件が厳しい沼エリアでも、プレイヤー周囲の歩ける地点を確実に拾って湧き止まりを防ぐ。
            if (locked)
            {
                for (int j = 0; j < 10; j++)
                {
                    float rad = (float)_random.NextDouble() * Mathf.PI * 2f;
                    float r = Mathf.Lerp(5f, 11f, (float)_random.NextDouble());
                    point = new Vector3(player.x + Mathf.Cos(rad) * r, player.y, player.z + Mathf.Sin(rad) * r);
                    if (IsInExcludeZone(point)) continue;
                    if (!route.AllowsSpawn(player, point)) continue;
                    if (!Physics.Raycast(point + Vector3.up * 12f, Vector3.down, out var hit, 24f, ground, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < 0.55f || Mathf.Abs(hit.point.y - player.y) > 2.5f) continue;
                    if (_tide != null && _tide.IsTooDeep(hit.point, hit.point.y)) continue;
                    point = hit.point;
                    return true;
                }
            }
            point = default;
            return false;
        }

        bool TryPickSpawnPoint(Vector3 player, out Vector3 point)
        {
            if (IsInExcludeZone(player)) { point = default; return false; }
            for (int k = 0; k < 24; k++)
            {
                float a = (float)_random.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt((float)_random.NextDouble()) * _config.SpawnRadius;
                point = _config.SpawnCenter + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (IsInExcludeZone(point)) continue;
                if (Flat(point - player).magnitude < _config.MinSpawnDistance) continue;
                // 溶岩や水面の真上には湧かせない（落ちて最寄りの陸＝ボス部屋へワープするのを防ぐ）。
                if (Physics.Raycast(new Vector3(point.x, 80f, point.z), Vector3.down, out var hit, 140f,
                        LayerMask.GetMask("Default", "Environment"), QueryTriggerInteraction.Ignore))
                {
                    if (_tide != null && _tide.DepthAt(hit.point, hit.point.y) > 0.2f) continue;
                    point.y = hit.point.y;
                }
                return true;
            }
            point = default;
            return false;
        }

        /// <summary>雑魚同士・プレイヤーと重ならないよう、めり込んだ分の半分ずつ押し離す（地上の雑魚だけ）。</summary>
        // 接地中の生存個体だけを詰め、全員の位置を同じ時点で読んでから一度だけ押し出す。
        void SeparateMusou(Vector3 player)
        {
            _separationAlive.Clear();
            float playerRadius = _player.BodyRadius;
            for (int i = 0; i < _views.Length; i++)
            {
                if (!_models[i].IsAlive || _models[i].Airborne || _models[i].Submerged) continue;
                _separationAlive.Add(i);
                _positions[i] = _views[i].Position;
                float r = _separationRadius[i] = _views[i].BodyRadius;
                Vector3 from = Flat(_positions[i] - player);
                // 密集時に雑魚がプレイヤーにめり込んで視界を塞ぐのを防ぐため、プレイヤー周囲の最小距離に +0.35m の余白を持たせる。
                float sq = from.sqrMagnitude, min = r + playerRadius + 0.35f;
                _separationPush[i] = sq > 1e-8f && sq < min * min ? from * (min / Mathf.Sqrt(sq) - 1f) : Vector3.zero;
            }
            for (int k = 0; k < _separationAlive.Count; k++)
            {
                int i = _separationAlive[k];
                for (int l = k + 1; l < _separationAlive.Count; l++)
                {
                    int j = _separationAlive[l];
                    Vector3 d = Flat(_positions[i] - _positions[j]);
                    float r = _separationRadius[i] + _separationRadius[j];
                    float sq = d.sqrMagnitude;
                    if (sq >= r * r) continue;
                    Vector3 push = sq > 1e-8f ? d * ((r / Mathf.Sqrt(sq) - 1f) * 0.5f)
                        : new Vector3(-0.01f, 0f, 0f);
                    _separationPush[i] += push;
                    _separationPush[j] -= push;
                }
            }
            foreach (int i in _separationAlive)
                if (_separationPush[i] != Vector3.zero)
                    _views[i].Displace(Vector3.ClampMagnitude(_separationPush[i], _separationRadius[i]));
        }

        void Separate(Vector3 player)
        {
            // 【最適化】①プール全体（数十体）ではなく「生きていて押し出し対象の者」の番号だけを集めて総当たりする。
            //   ②押し出しは雑魚ごとに Vector3 へ足し込み、最後に 1 体につき 1 回だけ Displace する
            //   （重なった組ごとに Displace すると、そのたびに壁のカプセルキャストと地面の光線を撃ってしまい、密集するほど増えた）。
            if (_sepPush == null || _sepPush.Length < _views.Length)
            {
                _sepPush = new Vector3[_views.Length];
                _sepIdx = new int[_views.Length];
            }
            int n = 0;
            for (int i = 0; i < _views.Length; i++)
            {
                if (!_models[i].IsAlive || _models[i].Airborne || _models[i].Submerged) continue;
                _sepIdx[n++] = i;
                _sepPush[i] = Vector3.zero;
            }

            for (int ia = 0; ia < n; ia++)
            {
                int i = _sepIdx[ia];
                var a = _views[i];
                Vector3 apos = a.Position; // このフレームの位置を 1 回だけ読む（Transform の読み出しも減らす）
                // とどめの組みで斬られている者は動かさない（組みの間合いを崩さない。周りの雑魚の方がよける）。
                bool aPinned = _models[i].State == GruntState.Executed;
                // プレイヤーとは雑魚だけが下がる（プレイヤーを押さない）。
                Vector3 fromPlayer = Flat(apos - player);
                float minP = a.BodyRadius + _player.BodyRadius;
                float dp = fromPlayer.magnitude;
                if (!aPinned && dp < minP && dp > 1e-4f) _sepPush[i] += fromPlayer / dp * (minP - dp);

                for (int ib = ia + 1; ib < n; ib++)
                {
                    int j = _sepIdx[ib];
                    var b = _views[j];
                    Vector3 d = Flat(apos - b.Position);
                    float min = a.BodyRadius + b.BodyRadius;
                    // 先に二乗で外れを捨てる（平方根は重なっている組だけ）。
                    if (d.sqrMagnitude >= min * min) continue;
                    float dist = d.magnitude;
                    Vector3 push = dist > 1e-4f ? d / dist * ((min - dist) * 0.5f) : new Vector3(0.01f * (i - j), 0f, 0f);
                    bool bPinned = _models[j].State == GruntState.Executed;
                    if (aPinned && bPinned) continue;
                    if (aPinned) { _sepPush[j] += -push * 2f; continue; }
                    if (bPinned) { _sepPush[i] += push * 2f; continue; }
                    _sepPush[i] += push;
                    _sepPush[j] -= push;
                }
            }

            // まとめて 1 体 1 回だけ動かす（ほぼ 0 の押し出しは壁判定も撃たない）。
            for (int ia = 0; ia < n; ia++)
            {
                int i = _sepIdx[ia];
                if (_sepPush[i].sqrMagnitude < 1e-8f) continue;
                _views[i].Displace(_sepPush[i]);
            }
        }

        Vector3[] _sepPush; // Separate 用の作業配列（雑魚ごとの押し出し量）
        int[] _sepIdx;      // Separate 用の作業配列（押し出し対象の番号）

        /// <summary>当たり区間の雑魚の剣を判定し、プレイヤーに当てる（雑魚同士は当てない）。</summary>
        void ResolveSwordHits()
        {
            for (int i = 0; i < _models.Length; i++)
            {
                var m = _models[i];
                if (m.State == GruntState.Inactive || Halted(i)) continue; // 凍っている者は剣を振れない（止まった剣で当たり続けない）
                _views[i].SweepSword(m.HitActive, _candidates); // 区間外でも呼んで位置を記録する
                foreach (var c in _candidates)
                {
                    if (c.Target is GruntTarget) continue; // 仲間には当てない
                    if (!_hitRegistry.TryRegister(i * 100000 + m.AttackSerial, c.Target)) continue;
                    var st = SettingsOf(i);
                    float dmg = st.Damage;
                    var shape = HitShape.Slash;
                    if (_charged[i])
                    {
                        dmg *= st.IsStormSpear && st.ChargedDamageScale > 0f ? st.ChargedDamageScale : 1.3f;
                        // 帯電した雷槍兵の突きは痺れる：プレイヤーがひるむ威力（8 以上）の感電の一撃。
                        if (st.IsStormSpear) { dmg = Mathf.Max(dmg, 8f); shape = HitShape.Shock; }
                    }
                    c.Target.ReceiveHit(new HitInfo
                    {
                        Damage = dmg,
                        Point = c.Point,
                        Direction = _views[i].Forward,
                        AttackerPosition = _views[i].Position,
                        AttackStep = 0,
                        Attacker = _targets[i], // 剣は弾ける（弾かれた雑魚は吹き飛ぶ）
                        Shape = shape,
                    });
                }
            }
        }

        /// <summary>雑魚 index がプレイヤーの攻撃を受けた。盾で弾いたら false（当たらなかった扱い）。</summary>
        // 同じ一振りで飛んだ敵は同じ上限を使う。敵の足の軌道を線分で調べる。
        void SweepLaunchChain(int source, Vector3 start, Vector3 end)
        {
            var chain = _chains[source];
            Vector3 travel = end - start;
            float lengthSquared = travel.sqrMagnitude;
            Vector3 horizontal = Flat(travel);
            if (lengthSquared < 1e-6f || horizontal.sqrMagnitude < 1e-6f) return;
            for (int i = 0; i < _models.Length && chain.Remaining > 0; i++)
            {
                var target = _models[i];
                if (i == source || !target.IsAlive || target.Submerged || _isCommander[i]) continue;
                Vector3 point = _views[i].Position;
                float t = Mathf.Clamp01(Vector3.Dot(point - start, travel) / lengthSquared);
                if ((point - (start + travel * t)).sqrMagnitude > ChainRadius * ChainRadius) continue;
                if (target.Hit(target.Hp + 1f, horizontal.normalized, false, true, Vector3.zero, technique: true)
                    != GruntHitResult.Hit || target.IsAlive) continue;
                chain.Remaining--;
                target.ApplyMusouImpact(4, horizontal);
                _chains[i] = chain;
            }
        }

        bool OnGruntHit(int index, in HitInfo hit)
        {
            var v = _views[index];
            // とどめの組みの最後の一撃（倒れ方は組みのモーションのまま）。
            if (hit.Deathblow && _models[index].State == GruntState.Executed) return _models[index].FinishExecution();
            bool fromLeft = HitGeometry.ResolveSide(v.Position, v.Forward, hit.AttackerPosition) == HitGeometry.FromLeft;
            // 向きが空・攻撃者の位置も未設定の一撃（直接呼び・範囲攻撃・特性の追撃）でも飛ぶ向きが決まるよう、プレイヤー→雑魚の向きまで落とす。
            // モデルにも渡す（Hit の向きが空のまま来る別の呼び出しも、モデルの中で同じ補いを受ける）。
            Vector3 away = hit.AttackerPosition.sqrMagnitude > 1e-4f ? Flat(v.Position - hit.AttackerPosition) : Vector3.zero;
            if (away.sqrMagnitude < 1e-4f) away = Flat(v.Position - _player.CharacterPosition);
            Vector3 dir = hit.Direction.sqrMagnitude > 1e-4f ? hit.Direction : away;
            _models[index].FallbackAway = away;
            // 飛ぶ向きの先の壁までの空き：壁際で倒すと回転死がその場で回るだけになるので、モデルが崩れ落ちを選べるように。
            _models[index].WallClearance = v.WallClearanceAlong(DeathFlight.ResolveDirection(dir, away, v.Forward), 8f);
            // 一撃の形と強さで反応を変える（2026-10-23）。強攻撃と、吹き飛ばさない技の一撃は「重い」のけぞり。
            bool heavy = hit.Heavy || (hit.Technique && !hit.Launch);
            // 凍っている者は吹き飛ばない・浮かない（氷の体が宙で固まらないように。のけぞりと倒れ込みの反応だけ）。
            bool frozenNow = _frozen[index];
            var model = _models[index];
            int impact = _musou && !_isCommander[index] && !frozenNow && !hit.NoReaction ? hit.MusouImpact : 0;
            var result = model.Hit(hit.Damage, dir, fromLeft, (hit.Launch || impact >= 3) && !frozenNow, v.Forward, hit.Juggle && !frozenNow, hit.Technique, hit.Shape, heavy, hit.NoReaction);
            if (impact > 0 && result == GruntHitResult.Hit)
            {
                model.ApplyMusouImpact(impact, dir);
                if (impact == 4 && model.Airborne)
                {
                    int slot = (int)((uint)hit.SwingId % (uint)_recentChains.Length);
                    var chain = _recentChains[slot];
                    if (chain == null || chain.SwingId != hit.SwingId)
                        _recentChains[slot] = chain = new LaunchChain
                        {
                            SwingId = hit.SwingId,
                            Remaining = ChainLimit + (_encounter.Awakening.Active ? MusouRunRules.AwakeningChainBonus : 0)
                        };
                    _chains[index] = chain;
                }
                else _chains[index] = null;
            }
            switch (result)
            {
                case GruntHitResult.Blocked:
                    _combatEvents.PublishEnemyCue(EnemyCueKind.Blocked, hit.Point);
                    return false;
                case GruntHitResult.GuardBreak:
                    _combatEvents.PublishEnemyCue(EnemyCueKind.GuardBroken, hit.Point);
                    return true;
                case GruntHitResult.Hit:
                    return true;
                default:
                    return false;
            }
        }


        /// <summary>雑魚 index がいま持っている赤い力（祓いの極み）。剥がされている間のものは含めない。</summary>
        TinkerTinker.Perks.PurifyRedPower RedPowersOf(int index)
        {
            var m = _models[index];
            if (!m.IsAlive) return TinkerTinker.Perks.PurifyRedPower.None;
            float now = Time.time;
            var p = TinkerTinker.Perks.PurifyRedPower.None;
            if (_charged[index] && now >= _redStripStorm[index]) p |= TinkerTinker.Perks.PurifyRedPower.LightningCharge;
            if (m.IsFogShade && now >= _redStripVeil[index]) p |= TinkerTinker.Perks.PurifyRedPower.MistCloak;
            if (m.HasPoiseGuard) p |= TinkerTinker.Perks.PurifyRedPower.PoiseGuard;
            return p;
        }

        /// <summary>赤い力を seconds 秒剥がす。帯電は消え（見た目も）、霧影兵は実体化し、体勢で守る雑魚は体勢が無いものとして扱われる。</summary>
        void SuppressRedPower(int index, TinkerTinker.Perks.PurifyRedPower powers, float seconds)
        {
            float until = Time.time + seconds;
            if ((powers & TinkerTinker.Perks.PurifyRedPower.LightningCharge) != 0)
            {
                _redStripStorm[index] = until;
                if (_charged[index]) { _charged[index] = false; _views[index].SetCharged(false); }
            }
            if ((powers & TinkerTinker.Perks.PurifyRedPower.MistCloak) != 0) _redStripVeil[index] = until;
            if ((powers & TinkerTinker.Perks.PurifyRedPower.PoiseGuard) != 0) _redStripPoise[index] = until;
        }
        /// <summary>氷で凍らされた／解けた：行動を止め（Tick が見る）、アニメを止めて氷の見た目にする。攻撃の番は返す。</summary>
        /// <summary>
        /// 連撃の段を見て、熾火極限に届いた瞬間に生きている雑魚を全員【極限の停止】秒止める（無双の時だけ）。
        /// アニメは View の Freeze（ヒットストップと同じ仕組み）、頭脳・移動・攻撃は Halted() で止める。
        /// </summary>
        void TickFeverHalt(Vector3 player)
        {
            if (_combo == null) return;
            int tier = _combo.FeverTier;
            bool reached = tier >= TinkerTinker.CombatHud.EmberFeverRules.HaltTier && _lastFeverTier < TinkerTinker.CombatHud.EmberFeverRules.HaltTier;
            _lastFeverTier = tier;
            if (!reached || !_musou) return;
            float seconds = TinkerTinker.CombatHud.EmberFeverRules.HaltSeconds;
            _feverHaltUntil = Time.time + seconds;
            // 止めるのは生きている全員（遠くの者も同じ時間だけ止まる＝止まり方が揃い、解けた後の動きもずれない）。
            for (int i = 0; i < _models.Length; i++)
                if (_models[i].IsAlive) _views[i].Freeze(seconds);
            _melee.ReleaseAll(); _ranged.ReleaseAll(); // 攻撃の番を握ったまま固まらないように
        }

        void SetGruntFrozen(int index, bool frozen)
        {
            if (_frozen[index] == frozen) return;
            _frozen[index] = frozen;
            _views[index].SetFrostFrozen(frozen);
            if (frozen) { _melee.Release(index); _ranged.Release(index); }
        }

        /// <summary>
        /// 雑魚 index の剣がパリィされた：弾いた反動で大きなダメージを受けて後ろへ吹き飛ぶ（剣兵・盾兵・射手は HP 20 なので倒れる）。
        /// さらに周りの雑魚（ParryShockRadius 内）も衝撃で吹き飛ぶ＝群れの中で弾くと一気に崩せる（無双のジャストガード）。
        /// 以前はダメージ無しで弾いた 1 体が倒れるだけで「弱い」と言われた（2026-10-02）。
        /// </summary>
        void OnGruntParried(int index)
        {
            var v = _views[index];
            Vector3 center = v.Position;
            _models[index].Hit(ParryDamage, -v.Forward, false, true, Vector3.zero);
            // 2026-11-15 試遊「パリィが強い」：周りの雑魚への衝撃波（吹き飛ばし）は廃止。弾いた 1 体だけが飛ぶ。
            // （ParryShockRadius / ParryShockDamage は使わなくなったが、戻す時のために残す。）
            _ = center;
        }

        /// <summary>パリィされた雑魚が受けるダメージ（剣兵の HP 20 ちょうど＝一撃で倒れる。隊長は体幹で耐える）。</summary>
        public const float ParryDamage = 20f;
        /// <summary>パリィの衝撃が周りの雑魚に届く半径(m)とダメージ。</summary>
        public const float ParryShockRadius = 3.5f;
        public const float ParryShockDamage = 6f;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public void Dispose()
        {
            _disposables.Dispose();
            if (_fort != null) _fort.StrikeLanded -= OnStormStrike;
            foreach (var v in _views) if (v != null) v.BindHittable(null);
        }

        /// <summary>とどめの組みが始まった：プレイヤーの正面へ向かい合わせて置き、斬られる側のモーションを始める。</summary>

        void BeginGruntExecution(int index, Vector3 position, Vector3 forward)
        {
            if (!_models[index].BeginExecution()) return;
            _views[index].Place(position, forward);
        }

        /// <summary>
        /// 雑魚の Hurtbox の受け取り先（自分の番号を持って Presenter へ知らせる中継）。ICrowdTarget＝薙ぎ払いでまとめて斬られる。
        /// IExecutionTarget＝体幹を崩した隊長・兵長・重装兵はとどめの組みを受ける（ボスの致命の一撃は受けない）。
        /// </summary>
        sealed class GruntTarget : ICrowdTarget, IAirborneTarget, IParryable, IHitFreezable, IExecutionTarget, IFrostable, IBurnLook, IRedPowered, IEliteTarget
        {
            /// <summary>精鋭（無双の隊長＝表示名「精鋭」・拠点の兵長）。祝福「首狩り」が見る。</summary>
            public bool IsElite => _owner._isCommander[_index] || _owner._variants[_owner._variantOf[_index]].Name == "隊長";
            public Vector3 Position => _owner._views[_index].Position;
            readonly GruntHordePresenter _owner;
            readonly int _index;
            public GruntTarget(GruntHordePresenter owner, int index) { _owner = owner; _index = index; }
            public bool IsAirborne => _owner._models[_index].Airborne; // 強化「跳躍の衝撃」：宙にいる雑魚への空中攻撃を強くする
            public bool CanExecute => _owner._models[_index].CanExecute;
            public Vector3 ExecutionAnchor => _owner._views[_index].Position;
            public void BeginExecution(Vector3 position, Vector3 forward) => _owner.BeginGruntExecution(_index, position, forward);
            /// <summary>倒れている雑魚はとどめ（突き下ろし）を受ける。ボスの灯葬より軽い（PlayerPresenter が倒れた雑魚用に分ける）。</summary>
            public bool CanDeathblow => _owner._models[_index].CanGroundStab;
            public void BeginDeathblow(float seconds) => _owner._models[_index].HoldDown(seconds);
            public bool ReceiveHit(in HitInfo hit) => _owner.OnGruntHit(_index, hit);
            public void Freeze(float seconds) => _owner._views[_index].Freeze(seconds);
            public void OnParried(in HitInfo hit) => _owner.OnGruntParried(_index);

            // 氷ビルド（IFrostable）：冷え・凍結の状態は主人公側（FrostField）が持ち、ここは「凍らされた間は止まって氷になる」だけ。
            public bool IsAlive => _owner._models[_index].IsAlive;
            public bool CanFreeze => _owner._models[_index].CanBeFrozen;
            public Vector3 FrostPosition => _owner._views[_index].Position;
            public void SetFrozen(bool frozen) => _owner.SetGruntFrozen(_index, frozen);

            // 炎ビルド（IBurnLook）：燃えている間の橙のちらつきと、炎を出す体の位置。
            public void SetBurning(bool on) => _owner._views[_index].SetBurning(on);
            public bool TryGetFirePoint(out Vector3 point) => _owner._views[_index].TryGetFirePoint(out point);

            // 祓いビルド（IRedPowered）：極みの浄化の波が、雷槍兵の帯電・霧影兵の霧隠れ・体勢で守る雑魚の体勢を 5 秒剥がす。
            public TinkerTinker.Perks.PurifyRedPower RedPowers => _owner.RedPowersOf(_index);
            public void SuppressRedPower(TinkerTinker.Perks.PurifyRedPower powers, float seconds) => _owner.SuppressRedPower(_index, powers, seconds);
        }
    }
}

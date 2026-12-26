using System;
using R3;
using UnityEngine;
using VContainer.Unity;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 戦闘スクリーンFX の駆動役（純粋 C#）。
    /// プレイヤーの状態(<see cref="PlayerModel"/>)を購読し、イベント発生時に
    /// <see cref="ImpactProfile"/> を <see cref="PlayImpact"/> へ渡してバーストを起動する。
    /// 毎フレーム単一のエンベロープ（強度が時間で 1→0 に減衰するカーブ）で
    /// <see cref="CombatFxConfig.Fx"/> の各パラメータを更新する。
    ///
    /// VContainer のエントリポイントとして登録し、Start() で購読・Tick() で減衰更新・Dispose() で購読解除する。
    ///
    /// 【設計】スキル/攻撃/回避/（将来の被弾・ヒット）を ImpactProfile 1 本に集約。
    /// 種別ごとの違いは <see cref="CombatFxSettings"/> のビルダーが組み立てる“レシピ”だけで、
    /// 再生ロジックはここに 1 箇所だけ。新しいトリガを足すのは「購読して PlayImpact を呼ぶ」だけ。
    ///
    /// 【ヒット判定との接続】攻撃の衝撃は <see cref="CombatEventHub.PlayerHitLanded"/>（実際に当たった瞬間）で発火し、
    /// 当たった点の画面位置を放射ブラーの Center に入れる。スキル/回避は今まで通り状態変化で発火する。
    ///
    /// 【なぜ unscaledDeltaTime か】ヒットストップ(timeScale を一瞬落とす)中も演出エンベロープが
    /// 進むように、FX の時間は実時間で測る（scaled だと画面効果まで固まって見える）。
    /// </summary>
    public sealed class CombatFxDirector : IStartable, ITickable, IDisposable
    {
        readonly PlayerModel _model;
        readonly CombatFxConfig _config;
        readonly HitStopService _hitStop;

        /// <summary>水平の向き dir が画面の右なら -1、左なら +1（その向きへ画面が傾くカメラの Dutch の符号）。</summary>
        static float TiltSide(Vector3 dir)
        {
            var cam = Camera.main;
            if (cam == null) return 1f;
            return Vector3.Dot(cam.transform.right, dir) >= 0f ? -1f : 1f;
        }

        // ---------------------------------------------------------------- 見せ場の背景のぼかし（2026-10-28）

        Transform _dofFocus;
        float _dofHold;   // あと何秒ぼかすか（実時間）
        float _dofWeight; // 今の効き 0..1（0.5 秒で入り 0.7 秒で抜ける）

        /// <summary>
        /// ボスまでの距離より DofMargin 奥からぼかし始め、さらに DofSpan 奥で最大にする（Gaussian は遠くだけをぼかす＝ボスと手前のプレイヤーはくっきり）。
        /// 入り・抜けはぼかし始める距離を遠くへ逃がして表す（Gaussian の強さは半径の上限でしか変えられず、0.5 より下げられないため）。
        /// </summary>
        const float DofMargin = 4f, DofSpan = 22f, DofMaxRadius = 1.5f;

        void UpdateSpotlightDof(float dt)
        {
            var dof = _config.Dof;
            if (dof == null) return;
            if (_dofHold > 0f) _dofHold -= dt;
            bool on = _dofHold > 0f && _dofFocus != null;
            _dofWeight = Mathf.MoveTowards(_dofWeight, on ? 1f : 0f, dt / (on ? 0.5f : 0.7f));
            var cam = Camera.main;
            dof.active = _dofWeight > 0.001f && cam != null && _dofFocus != null;
            if (!dof.active) return;
            float dist = Vector3.Distance(cam.transform.position, _dofFocus.position);
            float far = (1f - Mathf.SmoothStep(0f, 1f, _dofWeight)) * 300f; // 抜ける時はぼかしを遠くへ追いやる
            dof.gaussianStart.value = dist + DofMargin + far;
            dof.gaussianEnd.value = dist + DofMargin + DofSpan + far;
            dof.gaussianMaxRadius.value = DofMaxRadius;
        }

        float _roarSide = 1f;
        float NextRoarSide() => _roarSide = -_roarSide;

        /// <summary>決めの一撃のスロー（実時間の秒・時間の倍率）。カットの長さ（ゲームの時間）は秒×倍率。</summary>
        public const float FinisherSlowSeconds = 0.8f, FinisherSlowScale = 0.3f;
        readonly CombatEventHub _combatEvents;
        readonly TinkerTinker.Menu.SettingsModel _settings;
        readonly CompositeDisposable _disposables = new();
        // 画角の押し込みとコントローラーの振動（2026-10-13 の試遊の感想「手応え・カメラをもっと」）。
        readonly CameraPunch _punch = new();
        readonly GamepadRumble _rumble = new();
        // インパクトフレーム（強い一撃の瞬間だけ画面を黒と白の 2 色に。2026-12-12）。
        // 出すのはラストライツ・ボス撃破・覚醒の一斉掃射の締めの 3 つだけ（雑魚の 1 撃ごとには出さない）。
        readonly ImpactFrame _impactFrame = new();

        /// <summary>エディタでの自動テストプレイ中は振動を切る（EditorPrefs。セーブされる設定の「振動」には触れない）。</summary>
        public const string MuteRumblePrefKey = "TinkerTinker.MuteRumbleForTests";
#if UNITY_EDITOR
        // 毎フレーム EditorPrefs を読むと重いので 1 秒ごとに読み直す。
        static bool _muteCached;
        static float _muteReadAt = -1f;
        static bool TestRumbleMuted
        {
            get
            {
                if (Time.unscaledTime >= _muteReadAt)
                {
                    _muteCached = UnityEditor.EditorPrefs.GetBool(MuteRumblePrefKey, false);
                    _muteReadAt = Time.unscaledTime + 1f;
                }
                return _muteCached;
            }
        }
#else
        const bool TestRumbleMuted = false;
#endif

        // 再生中のプロファイルと経過時間(秒)。_time<0 は「非アクティブ」。
        ImpactProfile _current;
        float _time = -1f;

        // 最後に「打撃の衝撃」を出した一振りの番号。同じ振りの 2 体目以降は演出を出し直さない。
        int _lastImpactSwingId = int.MinValue;

        // 最後に回避成功の演出を出した実時間。1 回の回避で複数の攻撃（爪と尻尾、3 連射など）をすり抜けても 1 回だけ出す。
        float _lastDodgeFxTime = float.NegativeInfinity;

        // 連続撃破（マルチキル）の追跡。短時間にまとめて斬り伏せるほど抜ける快感を強くする。
        float _lastKillFxTime = float.NegativeInfinity;
        int _killStreak;


        public CombatFxDirector(PlayerModel model, CombatFxConfig config, HitStopService hitStop, CombatEventHub combatEvents,
                                TinkerTinker.Menu.SettingsModel settings,
                                TinkerTinker.LifeFlame.LifeFlameModel lifeFlame = null, TinkerTinker.Grunt.EncounterModel encounter = null,
                                TinkerTinker.LifeFlame.IEmberField embers = null, TinkerTinker.Grunt.GruntHordeConfig crowd = null)
        {
            _settings = settings;
            // 命火（無双の第 1 章）の状態の画面演出：乱れの縁・低火の恐れと鼓動・覚醒の熱と火の粉・種火の温かさ。
            if (lifeFlame != null && crowd != null && crowd.MusouEnabled)
                _lifeFx = new LifeFlameScreenFx(lifeFlame, encounter, embers,
                    (force, seconds) => _config.Shake(force, seconds, false)); // 乱れが積もった瞬間の小さな揺れ（_config は下で入る。呼ばれるのは実行中）
            _model = model;
            _config = config;
            _hitStop = hitStop;
            _combatEvents = combatEvents;
        }

        public void Start()
        {
            _combatEvents.MusouDefeated.Subscribe(count =>
            {
                if (count < 2) return;
                int strength = Mathf.Min(count - 1, 5);
                _hitStop.Request(0.012f * strength, 0.35f);
                _config.Shake(0.04f * strength, 0.14f, false);
            }).AddTo(_disposables);
            // スキル発動：0→n の emission を「新しいスキル開始」とみなして大バースト。
            _model.SkillIndex
                .Subscribe(index =>
                {
                    // 派生攻撃は通常攻撃の延長なので大バーストは出さない（毎回だと画面がうるさい。当たりの演出は打撃側で出る）。
                    if (index > 0 && !PlayerModel.IsChargeIndex(index)) PlayImpact(_config.Settings.BuildSkillImpact());
                })
                .AddTo(_disposables);

            // 攻撃ヒット：剣が敵に当たって受理された瞬間だけ「打撃の衝撃」を出す。
            // 以前は段送り（AttackStep）を振りの代理にしていたが、ヒット判定の実装で本物の当たり frame に置き換えた。
            // 空振りではヒットストップも画面ブラーも出ない（ソウルライク的に“当てた手応え”だけを強調する）。
            // 放射ブラーの中心は当たった点の画面位置にして、衝撃が当たった場所から広がって見えるようにする。
            // 【1 振り 1 回】まとめて何体斬っても、ヒットストップと画面の衝撃はその振りの最初の 1 回だけ。
            // 当たるたびに止めると、雑魚の群れを斬ったときに振りがカクカク止まり続ける（ヒットスパークは 1 体ずつ出る）。
            // 致命の一撃の構え：画面の縁を暗く絞り色を抜く＋画角をゆっくり寄せる＝刺す瞬間への溜め（2026-10-21「致命の感触が薄い」）。
            // 拘束攻撃で捕まった瞬間：赤い閃光・脱色・強い揺れ・画角の寄せ・長めの振動（掴まれた恐怖）。
            _combatEvents.PlayerGrabbed
                .Subscribe(anchor =>
                {
                    var p = _config.Settings.BuildAttackImpact();
                    if (anchor != null) p.Center = WorldToScreenUv(anchor.position, p.Center);
                    p.RadialBlur *= 1.6f;
                    p.Flash = 0.9f;
                    p.FlashColor = new Color(1f, 0.25f, 0.2f);
                    p.Chroma = 0.6f;
                    p.Vignette = 0.85f;
                    p.Desaturate = 0.35f;
                    p.Duration = 0.9f;
                    p.HitStopDuration = 0f;
                    p.Priority = 1;
                    PlayImpact(p);
                    _config.Shake(0.55f, 0.45f, false);
                    _punch.Punch(6f, 0.6f);
                    _rumble.Pulse(0.9f, 0.7f, 0.45f);
                })
                .AddTo(_disposables);

            _combatEvents.DeathblowStarted
                .Subscribe(pos =>
                {
                    var p = _config.Settings.BuildAttackImpact();
                    p.Center = WorldToScreenUv(pos, p.Center);
                    p.RadialBlur = 0f;
                    p.Flash = 0f;
                    p.Chroma = 0.15f;
                    p.Vignette = 0.75f;
                    p.Desaturate = 0.45f;
                    p.Duration = 1.0f;
                    p.HitStopDuration = 0f;
                    p.Priority = 1;
                    PlayImpact(p);
                    // 2026-11-15 試遊：画角の寄せ 5°→3° に（主人公が見える範囲に抑える）。
                    _punch.Punch(3f, 0.8f);
                    _rumble.Pulse(0.25f, 0.1f, 0.5f);
                })
                .AddTo(_disposables);

            _combatEvents.PlayerHitLanded
                .Subscribe(hit =>
                {
                    // 致命の一撃が刺さった：白から赤への大きな閃光・強い放射ブラーと色ずれ・脱色・画角の大きな寄せ・最大の振動。
                    // 世界の時間は PlayerPresenter が 0.5 秒ほぼ止める（ここでは止めない）。
                    if (hit.Deathblow)
                    {
                        _lastImpactSwingId = hit.SwingId;
                        var d = _config.Settings.BuildAttackImpact();
                        d.Center = WorldToScreenUv(hit.Point, d.Center);
                        // とどめの組みは閃光を弱く（真っ白になって崩れ落ちる所が隠れた）。脱色と寄せは残して重さを出す。
                        bool exec = hit.Execution;
                        d.RadialBlur = exec ? 0.5f : 1.2f;
                        d.Flash = exec ? 0.12f : 1.6f;
                        d.FlashColor = new Color(1f, 0.35f, 0.25f, 1f);
                        d.Chroma = exec ? 0.7f : 1.2f;
                        d.Vignette = 0.9f;
                        d.Desaturate = exec ? 0.5f : 0.7f;
                        // 2026-11-15 試遊：灯葬のあとの暗転・脱色の戻りが遅かった → 長さ 1.4/1.1 秒 → 0.45 秒（約 0.4 秒で戻る）。
                        // 画角の寄せも 10°/0.9 秒 → 5°/0.4 秒（主人公が映るように）。
                        d.Duration = 0.45f;
                        d.HitStopDuration = 0f;
                        d.Priority = 2;
                        PlayImpact(d);
                        // ラストライツが刺さった瞬間はインパクトフレーム（とどめの組み＝雑魚の処刑は崩れ落ちる所を見せたいので出さない）。
                        if (!exec) _impactFrame.Trigger(d.Center);
                        _config.Shake(0.7f, 0.5f, false);
                        _punch.Punch(5f, 0.4f);
                        _rumble.Pulse(1f, 1f, 0.5f);
                        return;
                    }
                    if (hit.SwingId == _lastImpactSwingId) return;
                    _lastImpactSwingId = hit.SwingId;
                    var profile = _config.Settings.BuildAttackImpact();
                    profile.Center = WorldToScreenUv(hit.Point, profile.Center);
                    // 世界全体を止めるヒットストップはやめ、当たった者だけ止める（PlayerPresenter.ApplyHitFreeze）。
                    // 群れを斬っても周りが動き続けるので、カクつかずに 1 体ずつの重さが出る。
                    profile.HitStopDuration = 0f;
                    // 斬った向きに画面を小さく弾く（重い一撃は大きく）＋重い一撃は画角をぐっと寄せる＋手に振動。
                    // 技（スキル・派生攻撃・無双乱舞）は重い一撃でなくても少し強く揺らして画角を寄せる（2026-10-14「もっと重い攻撃に」）。
                    bool heavy = hit.Launch;
                    bool shieldBash = hit.Shape == HitShape.ShieldBash; // 盾での打撃（通常コンボ 3 段目）
                    bool tech = hit.Technique || hit.Heavy || shieldBash; // △ の強攻撃・盾の打撃も技と同じくらいの重さで揺らす（2026-10-21）
                    // 重い一撃・技は画面の衝撃（放射ブラー・閃光・色ずれ）も強く＝止まった一瞬に「効いた」が見える。
                    // BuildAttackImpact() は Flash=0 のため、重い一撃・技では明示的に閃光強度と色を与える。
                    if (heavy || tech)
                    {
                        float k = heavy ? 1.9f : 1.5f;
                        profile.RadialBlur *= k;
                        profile.Flash = heavy ? 0.22f : 0.12f;
                        profile.FlashColor = heavy ? new Color(1.4f, 1.15f, 0.7f, 1f) : new Color(1.1f, 1.1f, 1.2f, 1f);
                        profile.Chroma *= k;
                        profile.Duration *= 1.3f;
                    }
                    PlayImpact(profile);
                    _config.ShakeDirectional(hit.Direction, (heavy ? 0.32f : tech ? 0.22f : 0.11f), heavy ? 0.22f : tech ? 0.16f : 0.11f);
                    // 斬った向きへカメラをほんの少し傾ける（ふつう 1°・技 1.8°・吹き飛ばす一撃 2.5°）＝振り抜いた勢いが画面に乗る。
                    if (!shieldBash) _punch.Tilt(TiltSide(hit.Direction) * (heavy ? 2.5f : tech ? 1.8f : 1f), 0.04f, heavy ? 0.4f : 0.25f);
                    if (shieldBash) { _punch.Punch(3.2f, 0.2f); _config.ShakeDirectional(hit.Direction, 0.14f, 0.12f); } // 盾の鈍い衝撃：短い画角の寄せ＋押される揺れ（斬撃の傾きは付けない）
                    else if (heavy) _punch.Punch(4.5f, 0.32f);
                    else if (tech) _punch.Punch(2.4f, 0.24f);
                    _rumble.Pulse(heavy ? 0.5f : tech ? 0.35f : 0.12f, heavy ? 0.75f : tech ? 0.6f : 0.4f, heavy ? 0.16f : tech ? 0.12f : 0.07f);
                })
                .AddTo(_disposables);

            // プレイヤー被弾：赤いフラッシュ＋ヒットストップで「食らった」を伝える。
            _combatEvents.PlayerDamaged
                .Subscribe(hit =>
                {
                    var profile = _config.Settings.BuildPlayerDamagedImpact();
                    profile.Center = WorldToScreenUv(hit.Point, profile.Center);
                    PlayImpact(profile);
                    // 食らった向き（攻撃が飛んできた向き）に画面が押される＋重い低音の振動。
                    _config.ShakeDirectional(hit.Direction, 0.2f, 0.2f);
                    _rumble.Pulse(0.7f, 0.45f, 0.22f);
                    // 食らった向きへ大きく傾けて戻す（4°）＝体ごと揺さぶられた感じ。
                    _punch.Tilt(TiltSide(hit.Direction) * 4f, 0.05f, 0.5f);
                })
                .AddTo(_disposables);

            // ガード成功：白い一瞬のフラッシュと短いヒットストップ（受け止めた手応え）。
            _combatEvents.PlayerBlocked
                .Subscribe(hit =>
                {
                    var profile = _config.Settings.BuildGuardImpact();
                    profile.Center = WorldToScreenUv(hit.Point, profile.Center);
                    PlayImpact(profile);
                    _rumble.Pulse(0.3f, 0.55f, 0.1f); // 盾で受け止めた硬い手応え
                })
                .AddTo(_disposables);

            // ボスの殻に弾かれた：ガードの白いフラッシュを弱くして、ごく短く止める（刃が硬い物に当たって跳ね返された手応え）。
            // ふつうの当たりのヒットストップより短く・ブラー無し＝「斬れた」と「弾かれた」を手で区別できるように。
            _combatEvents.EnemyCues
                .Where(c => c.Kind == EnemyCueKind.ShellDeflect)
                .Subscribe(c =>
                {
                    var profile = _config.Settings.BuildGuardImpact();
                    profile.RadialBlur = 0f;
                    profile.Flash *= 0.5f;
                    profile.HitStopDuration = 0.035f;
                    profile.Center = WorldToScreenUv(c.Position, profile.Center);
                    PlayImpact(profile);
                    _rumble.Pulse(0f, 0.5f, 0.06f); // 高い音のモーターだけ＝硬い物に弾かれた細かい振動
                })
                .AddTo(_disposables);

            // 雑魚が壁・柱に叩きつけられた：小さく重い揺れと低い振動（吹き飛ばした先で「ドン」と止まった手応え）。
            _combatEvents.EnemyCues
                .Where(c => c.Kind == EnemyCueKind.WallSlam)
                .Subscribe(_ =>
                {
                    _config.Shake(0.18f, 0.18f, false);
                    _rumble.Pulse(0.55f, 0.2f, 0.1f);
                })
                .AddTo(_disposables);

            // 重い着地：下向きの短い揺れと低い振動（Heavy は画角も少し押し込む＝ずしんと沈む）。
            _combatEvents.PlayerLanded
                .Subscribe(l =>
                {
                    if (l.Weight == LandWeight.Heavy)
                    {
                        _config.ShakeDirectional(Vector3.down, 0.3f, 0.25f);
                        _punch.Punch(2.5f, 0.35f);
                        _rumble.Pulse(0.75f, 0.25f, 0.22f);
                    }
                    else
                    {
                        _config.ShakeDirectional(Vector3.down, 0.12f, 0.15f);
                        _rumble.Pulse(0.4f, 0.1f, 0.1f);
                    }
                })
                .AddTo(_disposables);

            // 決めの一撃（拠点兵長・隊長・部隊の最後の 1 体）：実時間 0.8 秒の 0.3 倍スロー。カメラは LockOnPresenter が別角度に切る。
            _combatEvents.FinisherCuts
                .Subscribe(_ => _hitStop.Request(FinisherSlowSeconds, FinisherSlowScale))
                .AddTo(_disposables);

            // 拠点を制圧した（兵長を討ち取った）：視界を奪うズームは入れず、軽い振動と一瞬の衝撃だけで爽快に。
            _combatEvents.EnemyCues
                .Where(c => c.Kind == EnemyCueKind.BaseCaptured)
                .Subscribe(c =>
                {
                    var profile = _config.Settings.BuildAttackImpact();
                    profile.Center = WorldToScreenUv(c.Position, profile.Center);
                    profile.HitStopDuration = 0.12f;
                    profile.HitStopScale = 0.35f;
                    profile.Priority = 1;
                    PlayImpact(profile);
                    _rumble.Pulse(0.6f, 0.6f, 0.25f);
                })
                .AddTo(_disposables);

            // 回避成功（無敵時間で攻撃をすり抜けた）：一瞬スローになり、青白く光る＝「見切った」手応え。
            // 1 回の回避で何発すり抜けても、演出は DodgeFx.MinInterval 秒に 1 回まで（連続で止まり続けないように）。
            _combatEvents.PlayerDodged
                .Subscribe(hit =>
                {
                    if (Time.unscaledTime - _lastDodgeFxTime < DodgeFx.MinInterval) return;
                    _lastDodgeFxTime = Time.unscaledTime;
                    var profile = DodgeFx.Build();
                    profile.Center = WorldToScreenUv(hit.Point, profile.Center);
                    PlayImpact(profile);
                    _rumble.Pulse(0.05f, 0.3f, 0.08f); // 見切った軽い手応え
                })
                .AddTo(_disposables);

            // ボス戦の節目（登場の着地・咆哮・形態変化・ダウン・撃破）：レシピは BossCueFx。
            // 中心はボスの口や着地点の画面位置（咆哮がボスから広がって見えるように）。
            // ボスの見せ場（登場・名乗り・撃破）：ボスより奥の背景をぼかす（2026-10-28）。長さはカメラの固定・黒い帯とそろえる。
            _combatEvents.BossSpotlights
                .Subscribe(s =>
                {
                    _dofHold = BossSpotlightTiming.Seconds(s.Kind);
                    if (s.Focus != null) _dofFocus = s.Focus;
                })
                .AddTo(_disposables);

            _combatEvents.BossCues
                .Subscribe(cue =>
                {
                    BossRumble(cue.Kind);
                    // ボスを倒した瞬間はインパクトフレームを長め（1.4 倍＝各段 0.07 秒）に。
                    if (cue.Kind == BossCueKind.Defeated) _impactFrame.Trigger(WorldToScreenUv(cue.Position, new Vector2(0.5f, 0.5f)), 1.4f);
                    if (!BossCueFx.TryBuild(cue.Kind, out var profile)) return;
                    profile.Center = WorldToScreenUv(cue.Position, profile.Center);
                    PlayImpact(profile);
                })
                .AddTo(_disposables);

            // パリィ成功：一瞬の強いスロー＋金白の閃光（ParryFx）＋弾き返した向きへのカメラ傾き。中心は弾いた点。
            _combatEvents.PlayerParried
                .Subscribe(hit =>
                {
                    var profile = ParryFx.Build();
                    profile.Center = WorldToScreenUv(hit.Point, profile.Center);
                    PlayImpact(profile);
                    _punch.Punch(5.5f, 0.45f);
                    _punch.Tilt(TiltSide(hit.Direction) * 3.5f, 0.04f, 0.35f);
                    _rumble.Pulse(0.65f, 0.95f, 0.2f);
                })
                .AddTo(_disposables);

            // 敵撃破：斬り伏せた瞬間の抜ける感触・軽い揺れ・振動。短時間の連続撃破（マルチキル）ほど段階的に強化する。
            // 【遠方ガード】カメラから遠く離れた敵の自然消滅・落下死では画面エフェクトもコントローラー振動も鳴らさない。
            _combatEvents.EnemyDefeated
                .Subscribe(pos =>
                {
                    var cam = Camera.main;
                    if (cam != null && (pos - cam.transform.position).sqrMagnitude > 22f * 22f) return;
                    float now = Time.unscaledTime;
                    bool rapid = now - _lastKillFxTime <= KillFx.MultiKillWindowSeconds;
                    _killStreak = rapid ? _killStreak + 1 : 1;
                    // 0.14 秒以内の超連発はフラッシュ・振動の重ね打ちを抑えて画面のチカチカを防ぐ。
                    bool allowFx = now - _lastKillFxTime >= 0.14f || _killStreak == 3;
                    _lastKillFxTime = now;
                    if (!allowFx) return;
                    var profile = KillFx.BuildKill(_killStreak);
                    profile.Center = WorldToScreenUv(pos + Vector3.up, profile.Center);
                    PlayImpact(profile);
                    if (_killStreak >= 3) _punch.Punch(3.2f, 0.28f);
                    else if (_killStreak == 2) _punch.Punch(1.8f, 0.2f);
                    float r = Mathf.Min(0.75f, 0.22f + (_killStreak - 1) * 0.16f);
                    _rumble.Pulse(r * 0.65f, r, _killStreak >= 3 ? 0.14f : 0.07f);
                })
                .AddTo(_disposables);

            // レベルアップ：黄金の祝福フラッシュ＋放射ブラー＋軽い画角押し込みと振動（優先度 0 で大演出は邪魔しない）。
            _combatEvents.GameCues
                .Where(c => c == GameCue.LevelUp)
                .Subscribe(_ =>
                {
                    PlayImpact(KillFx.BuildLevelUp());
                    _punch.Punch(2.5f, 0.35f);
                    _rumble.Pulse(0.35f, 0.5f, 0.2f);
                })
                .AddTo(_disposables);

            // スキルの一撃（衝撃波・飛ぶ斬撃・光の柱・無双乱舞の締め）：揺れ＋フラッシュ（レシピは SkillCueFx）。
            _combatEvents.SkillCues
                .Subscribe(cue =>
                {
                    if (cue.Kind == SkillFxKind.Finale)
                    {
                        _punch.Punch(7f, 0.8f); _rumble.Pulse(1f, 1f, 0.45f);
                        // 覚醒の一斉掃射の締め：放った点からインパクトフレーム。
                        _impactFrame.Trigger(WorldToScreenUv(cue.Position, new Vector2(0.5f, 0.5f)));
                    }
                    else if (cue.Kind == SkillFxKind.Shockwave) { _punch.Punch(3f, 0.35f); _rumble.Pulse(0.5f, 0.5f, 0.15f); }
                    else if (cue.Kind == SkillFxKind.Pillar) _rumble.Pulse(0.3f, 0.6f, 0.3f);
                    if (!SkillCueFx.TryBuild(cue, out var profile)) return;
                    profile.Center = WorldToScreenUv(cue.Position, profile.Center);
                    PlayImpact(profile);
                })
                .AddTo(_disposables);

            // 回避：0→n で回避開始＝ダッシュ感（色収差＋ビネット）。
            _model.EvadeDir
                .Subscribe(dir =>
                {
                    if (dir > 0) PlayImpact(_config.Settings.BuildEvadeImpact());
                })
                .AddTo(_disposables);
        }

        /// <summary>
        /// 任意の演出プロファイルでバーストを（先頭から）再生する。公開 API。
        /// 連続で呼ぶと最新のプロファイルで上書き＝再スタートする（コンボ中の各振りで上書きされる想定）。
        /// 将来のヒット判定からはここを直接叩く。
        /// </summary>
        public void PlayImpact(in ImpactProfile profile)
        {
            // より大事な演出が再生中なら、低い優先度の要求は丸ごと無視する（フリーズも上書きしない）。
            if (_time >= 0f && profile.Priority < _current.Priority) return;

            _current = profile;
            _time = 0f;

            // フリーズ指定があればヒットストップを要求（無指定=0 ならフリーズ無し）。
            if (profile.HitStopDuration > 0f)
            {
                _hitStop.Request(profile.HitStopDuration, profile.HitStopScale);
            }

            // カメラの揺れ（Cinemachine Impulse。受け手は各 CinemachineCamera の ImpulseListener）。
            if (profile.Shake > 0f)
            {
                _config.Shake(profile.Shake, profile.ShakeDuration, profile.ShakeRumble);
            }
        }

        /// <summary>ボスの節目の振動（大きな着地・咆哮は重い低音、ダウン・撃破は長め）。</summary>
        void BossRumble(BossCueKind kind)
        {
            switch (kind)
            {
                case BossCueKind.LandingImpact: _rumble.Pulse(0.9f, 0.4f, 0.35f); _punch.Punch(3f, 0.4f); break;
                case BossCueKind.Stomp: _rumble.Pulse(0.6f, 0.3f, 0.2f); break;
                // 咆哮・形態変化：ゆっくり傾いて（0.35〜0.45 秒）長く戻る＝地鳴りで世界が揺らぐ。向きは毎回交互。
                case BossCueKind.Roar: _rumble.Pulse(0.5f, 0.2f, 0.8f); _punch.Tilt(NextRoarSide() * 3f, 0.35f, 1.2f); break;
                case BossCueKind.PhaseShift: _rumble.Pulse(0.7f, 0.4f, 1.0f); _punch.Tilt(NextRoarSide() * 5f, 0.45f, 1.6f); break;
                case BossCueKind.Knockdown: _rumble.Pulse(0.8f, 0.6f, 0.3f); _punch.Punch(4f, 0.5f); break;
                case BossCueKind.Defeated: _rumble.Pulse(1f, 0.8f, 0.7f); _punch.Punch(6f, 1.2f); break;
            }
        }

        LifeFlameScreenFx _lifeFx;

        public void Tick()
        {
            // ヒットストップは状態に依らず常に実時間で更新（時間切れで timeScale を等速へ戻す）。
            _hitStop.Tick(Time.unscaledDeltaTime);
            // 画角の押し込みと振動も実時間（スロー中も同じ長さ）。振動の強さは設定の「振動」（0＝切る）。
            _punch.Tick(Time.unscaledDeltaTime);
            UpdateSpotlightDof(Time.unscaledDeltaTime);
            _rumble.Enabled = (_settings == null || _settings.Vibration.CurrentValue > 0.01f) && !TestRumbleMuted;
            _rumble.Scale = _settings != null ? _settings.Vibration.CurrentValue : 1f;
            _rumble.Tick(Time.unscaledDeltaTime);

            // FX コンポーネント未生成（Awake 前など）なら何もしない。
            var fx = _config.Fx;
            if (fx == null)
            {
                return;
            }

            // 集中線は一過性のバーストとは別系統の「持続演出」。スプリント中は目標強度へ、止まったら 0 へ
            // 一定速度で近づける（MoveTowards）。バーストのエンベロープが止まっていても毎フレーム更新する。
            UpdateSpeedLines(fx);
            // インパクトフレーム：一瞬のバーストとは別の時間割なので、バーストが無い時も毎フレーム書く。
            _impactFrame.Tick(Time.unscaledDeltaTime);
            var (impact, invert) = _impactFrame.ShaderValues();
            fx.impactFrame.value = impact;
            fx.impactInvert.value = invert;
            fx.impactCenter.value = _impactFrame.Center;
            // 命火の状態の層（一瞬のバーストとは別の値なので、バーストが無い時も毎フレーム書く）。
            _lifeFx?.Tick(fx, Time.unscaledDeltaTime);

            // 非アクティブなら更新不要（値は前回 0 を書いたまま＝パスはスキップされる）。
            if (_time < 0f)
            {
                return;
            }

            float duration = Mathf.Max(0.0001f, _current.Duration);

            // ヒットストップで止めないよう実時間で進める。
            _time += Time.unscaledDeltaTime;

            if (_time >= duration)
            {
                // バースト終了：全効果を 0 にして（IsActive=false→パススキップ）、非アクティブへ。
                WriteZero(fx);
                _time = -1f;
                return;
            }

            // 0→1 の正規化時間 → (1-n)^2 で「最初が一番強く、すぼまっていく」鋭い減衰カーブにする。
            float n = _time / duration;
            float envelope = (1f - n) * (1f - n);

            // プロファイルの最大強度×エンベロープを各効果へ書き込む。
            fx.radialBlur.value = _current.RadialBlur * envelope;
            fx.chroma.value = _current.Chroma * envelope;
            fx.flashColor.value = _current.FlashColor;
            fx.flash.value = _current.Flash * envelope;
            fx.vignettePulse.value = _current.Vignette * envelope;
            fx.desaturate.value = _current.Desaturate * envelope;
            fx.radialCenter.value = _current.Center;
        }

        /// <summary>
        /// スプリント中だけ集中線をフェードイン、それ以外はフェードアウトさせる。
        /// 実時間(unscaled)で進めるので、ヒットストップ中も途切れない。
        /// </summary>
        void UpdateSpeedLines(CombatScreenFxVolumeComponent fx)
        {
            var s = _config.Settings;
            float target = _model.IsSprinting.CurrentValue ? s.SprintSpeedLines : 0f;
            // 「0→最大」を FadeSeconds で移動しきる速さ。0 秒指定なら即座に切り替える。
            float maxDelta = s.SpeedLinesFadeSeconds > 0f
                ? Mathf.Max(0.0001f, s.SprintSpeedLines) / s.SpeedLinesFadeSeconds * Time.unscaledDeltaTime
                : 1f;
            fx.speedLines.value = Mathf.MoveTowards(fx.speedLines.value, target, maxDelta);
            fx.speedLinesColor.value = s.SprintSpeedLinesColor;
        }

        /// <summary>
        /// ワールド座標を画面 UV(0..1) へ変換する。放射ブラーの中心に使う。
        /// カメラが無い・点がカメラの背後にある場合は <paramref name="fallback"/>（画面中央）を返す。
        /// </summary>
        static Vector2 WorldToScreenUv(Vector3 worldPoint, Vector2 fallback)
        {
            var cam = Camera.main;
            if (cam == null) return fallback;
            // ViewportPoint は左下(0,0)〜右上(1,1)。z<=0 はカメラの背後なので使わない。
            Vector3 vp = cam.WorldToViewportPoint(worldPoint);
            if (vp.z <= 0f) return fallback;
            return new Vector2(Mathf.Clamp01(vp.x), Mathf.Clamp01(vp.y));
        }

        /// <summary>全効果を 0 にする（演出オフ＝パススキップ状態へ）。</summary>
        static void WriteZero(CombatScreenFxVolumeComponent fx)
        {
            fx.radialBlur.value = 0f;
            fx.chroma.value = 0f;
            fx.flash.value = 0f;
            fx.vignettePulse.value = 0f;
            fx.desaturate.value = 0f;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _lifeFx?.Dispose();
            _rumble.Stop();  // 振動が鳴りっぱなしにならないように
            _punch.Reset();  // 画角を元に戻す
        }
    }
}

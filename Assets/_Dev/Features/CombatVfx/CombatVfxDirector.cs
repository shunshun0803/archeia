using System;
using R3;
using UnityEngine;
using UnityEngine.VFX;
using VContainer.Unity;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// VFX Graph 系エフェクトの駆動役（純粋 C#）。
    /// プレイヤーの状態(<see cref="PlayerModel"/>)を購読し、イベント発生時に
    /// <see cref="VisualEffect"/> へ「位置/向きの属性」を流し込んでから OnPlay イベントを送る。
    ///
    /// 【CombatFx との棲み分け】
    /// CombatFxDirector はフルスクリーンの“画面演出”（ポスト処理）を駆動する。
    /// こちらは“3D 空間に出る粒子/軌跡”（VFX Graph）を駆動する。トリガ元(PlayerModel)は同じ。
    ///
    /// 【ヒットスパーク】
    /// 剣が敵に当たって受理された瞬間（<see cref="CombatEventHub.PlayerHitLanded"/>）に、
    /// <see cref="CombatVfxConfig.HitSpark"/> を当たった点で 1 回再生する（空振りでは出ない）。
    /// 以前は AttackStep の段送りを“振りの代理”にしてキャラ前方の固定位置に出していた。
    ///
    /// 【Step 2（スラッシュ軌跡）】
    /// 同じ AttackStep の踏み込みで <see cref="CombatVfxConfig.SlashTrail"/>（別 .vfx）も 1 回再生する。
    /// 軌跡は「毎フレーム追従」ではなく「振りの各段で一発バースト」方式（Output Particle Strip で弧のリボンを
    /// 出して短命に消す）。ヒットスパークと同時に鳴らすことで“振りの弧＋着弾の火花”が重なり打撃感が出る。
    /// 位置は欠片より手元寄り（前方オフセット小・肩〜胸の高さ）に置き、弧の中心を振りの高さへ合わせる。
    ///
    /// 【VFX Graph 側の規約（ユーザーがオーサリングする .vfx に必要なもの）】
    /// ・Spawn を「Single Burst」にし、イベント "OnPlay" で発火するようにする。
    /// ・発生位置を受け取りたいなら、Vector3 の Exposed Property を名前 "SpawnPosition" で公開する。
    /// ・発生向きを受け取りたいなら、Vector3 の Exposed Property を名前 "SpawnDirection" で公開する。
    ///   （プロパティが無くても落ちないよう、存在チェックしてから書き込む）
    /// </summary>
    public sealed class CombatVfxDirector : IStartable, IDisposable
    {
        readonly PlayerModel _model;
        readonly IPlayerView _view;
        readonly System.Collections.Generic.Dictionary<int, SkillFxSequence> _sequences = new();
        SkillFxSequencePlayer _sequencePlayer;
        SkillFxSequencePlayer _plungePlayer; // 急降下斬りの着地用（スキルの台本とは別の再生機。同時に鳴っても干渉しない）
        int _lastPlungeSerial;
        readonly CombatVfxConfig _config;
        readonly TinkerTinker.Perks.PerkModel _perks;
        readonly TinkerTinker.Grunt.GruntHordeConfig _crowd;
        readonly CombatEventHub _combatEvents;
        readonly CompositeDisposable _disposables = new();

        // 最後に閃光を出した一振りの番号（同じ振りの 2 体目以降は閃光を小さくする）。
        int _lastFlashSwingId = int.MinValue;

        // ボスの攻撃の色（プレイヤーのシアンと対になる赤橙＝危険の色）。
        static readonly Color BossHitColor = new Color(3.2f, 0.9f, 0.35f, 1f);
        static readonly Color TelegraphColor = new Color(3.5f, 0.5f, 0.3f, 1f);
        static readonly Color GlintColor = new Color(3.2f, 2.9f, 2.2f, 1f);

        // スキルの光芒の色（プレイヤーのシアン）と、無双乱舞の金色。
        static readonly Color SkillFlareColor = new Color(1.2f, 2.6f, 3.4f, 1f);
        static readonly Color UltimateFlareColor = new Color(4f, 2.8f, 1.2f, 1f);
        static readonly Color ParryFlareColor = new Color(4f, 3.4f, 2f, 1f);
        static readonly Color ShieldBashColor = new Color(2.6f, 1.9f, 1.1f, 1f); // 盾の打撃：鈍い橙白（青白い斬撃の光と見分ける）

        // VFX Graph の Exposed Property 名（ユーザーの .vfx と一致させる規約）。
        // Shader.PropertyToID で int 化してキャッシュしておく（毎フレーム文字列ハッシュを避ける）。

        static readonly int SpawnPositionID = Shader.PropertyToID("SpawnPosition");
        static readonly int SpawnDirectionID = Shader.PropertyToID("SpawnDirection");

        public CombatVfxDirector(PlayerModel model, CombatVfxConfig config, CombatEventHub combatEvents, IPlayerView view,
                                 TinkerTinker.Perks.PerkModel perks, TinkerTinker.Grunt.GruntHordeConfig crowd)
        {
            _view = view;
            _perks = perks;
            _crowd = crowd;
            _model = model;
            _config = config;
            _combatEvents = combatEvents;
        }

        /// <summary>このスキルは SkillFxSequence の台本が従来の手続き的な演出を置き換えているか。</summary>
        bool SequenceReplaces(int skillIndex) => _sequences.TryGetValue(skillIndex, out var q) && q.ReplaceProcedural;

        public void Start()
        {
            // 技の演出の台本（Resources/SkillFxSequences）。スキルが始まったら進捗に合わせて 1 手ずつ出す。
            foreach (var q in Resources.LoadAll<SkillFxSequence>("SkillFxSequences")) if (q != null) _sequences[q.SkillIndex] = q;
            if (_sequences.Count > 0 && _view != null && _config != null)
            {
                _sequencePlayer = _config.GetComponent<SkillFxSequencePlayer>();
                if (_sequencePlayer == null) _sequencePlayer = _config.gameObject.AddComponent<SkillFxSequencePlayer>();
                _plungePlayer = _config.gameObject.AddComponent<SkillFxSequencePlayer>();
                _lastPlungeSerial = _model.PlungeImpactSerial;
                _model.SkillIndex
                    .Subscribe(i =>
                    {
                        if (i > 0 && _sequences.TryGetValue(i, out var q))
                        {
                            Color? tint = null;
                            if (_crowd.MusouEnabled && TinkerTinker.Perks.SkillResonance.TryGet(i, _perks.Build.CurrentValue, out var family, out _))
                                tint = TinkerTinker.Perks.AuraStyle.For(family).Tint;
                            _sequencePlayer.Begin(_config, q, () => _view.GetCurrentSkillNormalizedTime(i),
                                () => _view.CharacterPosition, () => _view.CharacterForward, buildTint: tint);
                        }
                        else _sequencePlayer.End();
                    })
                    .AddTo(_disposables);
            }

            // 剣閃（ウェポントレイル）は「本振り」の区間(IsSwinging)だけ ON。刃の軌跡を毎フレーム帯にするので、
            // 「発火」ではなく「emit の ON/OFF」で駆動する（OFF になっても既存の尾は寿命で自然に消える）。
            // 以前は攻撃中(AttackStep>0)ずっと ON で、テイクバック（振りかぶり）まで帯が出ていた。
            // 区間は PlayerAttackSettings.TrailWindowN（現場の Anim Notify State / Animation Event 相当）で段ごとに指定する。
            // スキル・無双乱舞の間はずっと ON（回転斬り・飛び斬りの軌跡を全部見せる）。
            _model.IsSwinging
                .CombineLatest(_model.SkillIndex, _model.AttackStep, (swinging, skill, step) =>
                    // 通常コンボ 3 段目は盾で殴る（剣は当たらない）ので剣閃を出さない。
                    (swinging && !(step == 3 && !_model.IsHeavyCombo)) || skill != 0)
                .DistinctUntilChanged()
                .Subscribe(swinging => _config.SetSwingEffects(swinging)) // 芯の剣閃＋外側の光の層＋火の粉
                .AddTo(_disposables);

            // パリィ成功：弾いた点に大きな金白の光芒と火花（剣と盾がぶつかった表現）。
            _combatEvents.PlayerParried
                .Subscribe(hit =>
                {
                    _config.HitFlash?.PlayFlare(hit.Point, ParryFlareColor, 4.5f, 0.4f);
                    Play(_config.HitSpark, hit.Point, -hit.Direction);
                })
                .AddTo(_disposables);

            // 雑魚の節目：盾で弾いた＝白い光芒＋火花（小）、盾を崩した＝大きな光芒＋火花、光弾の着弾＝赤橙の光芒と火花。
            _combatEvents.EnemyCues
                .Subscribe(c =>
                {
                    switch (c.Kind)
                    {
                        case EnemyCueKind.Blocked:
                            _config.HitFlash?.PlayFlare(c.Position, new Color(0.9f, 0.95f, 1f), 1.2f, 0.18f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 0.6f, false);
                            break;
                        case EnemyCueKind.ShellDeflect:
                            // 殻に弾かれた：青白い小さな光芒と、上へ散る細い火花（ヒットスパークは出さない＝斬れていない）。
                            _config.HitFlash?.PlayFlare(c.Position, new Color(0.8f, 0.9f, 1f), 1.6f, 0.16f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 0.9f, false);
                            break;
                        case EnemyCueKind.WeakPointHit:
                            // 弱い所に入った：赤橙の大きな光芒と勢いのある火花（ふつうのヒット演出に重ねる）。
                            _config.HitFlash?.PlayFlare(c.Position, new Color(1f, 0.45f, 0.2f), 3.2f, 0.3f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 1.5f, true);
                            break;
                        case EnemyCueKind.GuardBroken:
                            _config.HitFlash?.PlayFlare(c.Position, new Color(1f, 0.85f, 0.4f), 2.4f, 0.3f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 1.6f, true);
                            break;
                        case EnemyCueKind.PartBroken:
                            // 部位が千切れた：赤い大きな光芒と、二方向へ噴き出す火花。
                            _config.HitFlash?.PlayFlare(c.Position, new Color(1f, 0.35f, 0.2f), 5f, 0.5f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 2.4f, true);
                            _config.HitBurst?.Play(c.Position, Vector3.down, 1.6f, true);
                            break;
                        case EnemyCueKind.DiverSplash:
                        case EnemyCueKind.AmbushRise:
                            // 這い出た足元に水しぶき・土煙の代わりの粒と小さな光。
                            _config.HitBurst?.Play(c.Position + Vector3.up * 0.2f, Vector3.up, 1.4f, true);
                            _config.HitFlash?.PlayFlare(c.Position + Vector3.up * 0.4f, new Color(0.55f, 0.85f, 1f), 1.6f, 0.25f);
                            break;
                        case EnemyCueKind.WallSlam:
                            // 壁に叩きつけられた：白っぽい光芒と、壁から跳ね返るように散る粒（土ぼこり・破片の代わり）。
                            _config.HitFlash?.PlayFlare(c.Position, new Color(1f, 0.95f, 0.85f), 2.6f, 0.22f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 1.4f, true);
                            break;
                        case EnemyCueKind.ShotImpact:
                            _config.HitFlash?.PlayFlare(c.Position, new Color(1f, 0.45f, 0.2f), 1.8f, 0.25f);
                            _config.HitBurst?.Play(c.Position, Vector3.up, 0.8f, false);
                            break;
                    }
                })
                .AddTo(_disposables);

            // 雑魚の撃破：倒れた所に細い光の柱＋上へ噴き上がる光の粒（体が光になって散る演出の前触れ）。
            _combatEvents.EnemyDefeated
                .Subscribe(pos =>
                {
                    _config.SkillFx?.PlaySmallPillar(pos, 1.1f, 7f, 0.6f);
                    _config.HitBurst?.Play(pos + Vector3.up * 0.8f, Vector3.up, 1.3f, true);
                })
                .AddTo(_disposables);

            // スキル・無双乱舞の発動：足元に回る光の紋様（技の間ずっと）。無双乱舞は大きく長く。
            _model.SkillIndex
                .Where(i => i > 0 && !PlayerModel.IsChargeIndex(i) && !SequenceReplaces(i)) // 紋様はスキル・無双乱舞だけ（派生攻撃は出さない）。台本のあるスキルは台本が出す
                .Subscribe(i =>
                {
                    bool ultimate = i == PlayerModel.UltimateSkillIndex;
                    _config.SkillFx?.PlayRune(_config.SpawnAnchor.position, ultimate ? 6f : 3.2f, ultimate ? 4.5f : 2f, ultimate);
                })
                .AddTo(_disposables);

            // スキルの一撃：衝撃波の輪・三日月の斬撃・飛ぶ斬撃・光の柱（SkillFxEmitter）。
            // 地面を叩く一撃・柱には、中心に大きな光芒も重ねる（インパクトの瞬間を強調）。
            // 振りの薙ぎ払いの弧（範囲いっぱいの三日月の光）。
            _combatEvents.SwingArcs
                .Subscribe(arc =>
                {
                    if (SequenceReplaces(_model.SkillIndex.CurrentValue)) return;
                    // 通常コンボの弧：台本（SwingArcIndex）があれば素材パックの小さな斬撃を、無ければ従来の手続き的な三日月を出す。
                    if (_sequences.TryGetValue(SkillFxSequence.SwingArcIndex, out var q) && q.ReplaceProcedural) PlayPackSwingArc(q, arc);
                    else _config.SkillFx?.PlaySwingArc(arc);
                })
                .AddTo(_disposables);

            _combatEvents.SkillCues
                .Subscribe(cue =>
                {
                    if (cue.ResonantEcho)
                    {
                        _config.SkillFx?.Play(cue);
                        return;
                    }
                    if (SequenceReplaces(_model.SkillIndex.CurrentValue)) return; // 台本（SkillFxSequence）が出す。揺れ・音は別系統でそのまま
                    if (TryPlayPlunge(cue)) return; // 急降下斬りの着地も台本（PlungeIndex）
                    _config.SkillFx?.Play(cue);
                    if (!cue.Tint.HasValue) PlayPackSkillFx(cue);
                    switch (cue.Kind)
                    {
                        case SkillFxKind.Shockwave:
                            // 球状フレアは出さず、周囲を照らす点光源と地面の亀裂・衝撃リングでキレ良く見せる。
                            _config.HitFlash?.FlashLight(cue.Position + Vector3.up * 0.6f, SkillFlareColor, 3.5f, 0.35f);
                            // 地面のひび割れ（ダイブ着地・地裂斬など）：シアンに光る亀裂と砂煙・破片。
                            _config.GroundMarks?.Play(cue.Position, Mathf.Clamp(cue.Radius * 0.55f, 1.4f, 4f), GroundMarkStyle.Skill, 1f);
                            break;
                        case SkillFxKind.Pillar:
                        case SkillFxKind.Finale:
                            if (cue.Kind == SkillFxKind.Finale)
                                _config.GroundMarks?.Play(cue.Position, Mathf.Clamp(cue.Radius * 0.5f, 2.5f, 5.5f), GroundMarkStyle.Skill, 1.6f);
                            _config.HitFlash?.FlashLight(cue.Position + Vector3.up * 1.2f, cue.Ultimate ? UltimateFlareColor : SkillFlareColor,
                                                         cue.Kind == SkillFxKind.Finale ? 7f : 5f, 0.5f);
                            break;
                    }
                })
                .AddTo(_disposables);

            // 回避（ダッシュ/ブリンク）の残像：0→非0（回避開始）の瞬間に発生を開始する。
            // 回避中の値は 1..4 のまま変わらないので、非0 の通知＝新しい回避の開始とみなしてよい。
            _model.EvadeDir
                .Subscribe(dir =>
                {
                    if (dir > 0) _config.Afterimage?.Play();
                })
                .AddTo(_disposables);

            // 走りの砂煙：移動速度とスプリント状態を渡す。着地の検出と発生は FootstepDust 側が毎フレーム行う。
            // CombineLatest で「どちらかが変わったら両方の最新値で」呼ぶ（速度が一定でもスプリント切替は反映される）。
            _model.PlanarSpeed
                .CombineLatest(_model.IsSprinting, (speed, sprinting) => (speed, sprinting))
                .Subscribe(m => _config.FootstepDust?.SetMotion(m.speed, m.sprinting))
                .AddTo(_disposables);
            // 着地の合図を窓口へ流す（足音）。検出は砂煙と同じ仕組みを使い回す。
            if (_config.FootstepDust != null)
            {
                System.Action<Vector3, float, bool> onPlant = (p, s, sp) => _combatEvents.PublishFootstep(new Footstep(p, s, sp));
                _config.FootstepDust.Planted += onPlant;
                Disposable.Create(() => { if (_config.FootstepDust != null) _config.FootstepDust.Planted -= onPlant; }).AddTo(_disposables);
            }

            // 重い着地：足元から砂煙の輪（Heavy は多く速く）。
            _combatEvents.PlayerLanded
                .Subscribe(l =>
                {
                    bool heavy = l.Weight == LandWeight.Heavy;
                    _config.FootstepDust?.Burst(l.Position, heavy ? 22 : 10, heavy ? 3.2f : 1.8f);
                })
                .AddTo(_disposables);

            // 三日月バーストの SlashTrail は配置/向きの調整が煩雑なため一旦停止。
            // 復活させたくなったら下のコメントを外すだけ（配置は CombatVfxConfig で調整）。
            // _model.AttackStep.Subscribe(step => { if (step > 0) PlaySlashTrail(step); }).AddTo(_disposables);

            // 着弾の火花（ヒットスパーク）は“当たった”演出なので、実際のヒットで当たった点に出す。
            // 閃光（斬撃の筋・光芒・輪）も重ねる。その振りで最初の当たりだけ大きく＋輪付き、2 体目以降は小さく。
            _combatEvents.PlayerHitLanded
                .Subscribe(hit =>
                {
                    Play(_config.HitSpark, hit.Point, hit.Direction);
                    bool first = hit.SwingId != _lastFlashSwingId;
                    _lastFlashSwingId = hit.SwingId;
                    // とどめの組み：途中の斬撃は小さい閃光（輪なし）、仕留める一撃は下の小さな光芒だけ＝二人の動きが光に埋もれない。
                    bool shieldBash = hit.Shape == HitShape.ShieldBash;
                    if (shieldBash)
                    {
                        // 盾での打撃：斬撃の筋は出さず、鈍い橙白の短い光と広がる輪（衝撃波）だけ。火花は下の HitBurst（鈍い金属の火花）。
                        _config.HitFlash?.PlayFlare(hit.Point, ShieldBashColor, 1.3f, 0.1f);
                        if (first) _config.HitFlash?.PlayRing(hit.Point, ShieldBashColor, 2.4f, 0.28f);
                    }
                    else if (!hit.Execution) _config.HitFlash?.Play(hit.Point, hit.AttackStep, first);
                    else if (!hit.Deathblow) _config.HitFlash?.Play(hit.Point, hit.AttackStep, false);
                    // 火花の噴出（吹き飛ばす一撃は大きく）。
                    _config.HitBurst?.Play(hit.Point, hit.Direction, (hit.Execution ? 0.8f : hit.Launch ? 1.8f : 1f), first);
                    if (!shieldBash) PlayPackHitFx(hit, first); // 盾の打撃は素材パックの斬撃の火花（Slash）を出さない
                    // 層になった衝撃（空気のゆがみ→煙→熾火）。大きい層は 1 振りに 1 回（first）、とどめの組み・多段ヒット・スキルの当たりは除く。
                    if (first && !hit.Execution && !hit.Deathblow && hit.SwingId > 0)
                        _config.ImpactLayers?.PlayHit(hit.Point, hit.Direction, hit.Heavy || hit.Launch || shieldBash, hit.Launch, 1f); // 盾の打撃は空気のゆがみ＋煙で鈍い衝撃を強調
                    // 刃の重い一撃（締め・ダッシュ攻撃・致命の反撃）：地面の衝撃波と三日月の光を重ねる。
                    // スキルの当たり（負の SwingId）は技の演出が別にあるので出さない。
                    if (hit.Launch && first && hit.SwingId > 0)
                    {
                        _config.SkillFx?.PlayHeavyImpact(hit.Point, hit.Direction, 1f);
                        _config.GroundMarks?.Play(hit.Point, 1.5f, GroundMarkStyle.Skill, 0.5f); // 重い一撃の足元に小さなひび
                    }
                    // 致命の一撃：深紅と金の大きな光芒・火花の大噴出（3 重）・地面の衝撃波＝とどめが刺さった瞬間を大きく見せる。
                    if (hit.Deathblow && hit.Execution)
                    {
                        // とどめの組み：光芒は小さく 1 枚、火花は 1 回＝崩れ落ちる体が見える。
                        _config.HitFlash?.PlayFlare(hit.Point, new Color(2.2f, 0.45f, 0.25f, 1f), 3f, 0.45f);
                        _config.HitBurst?.Play(hit.Point, hit.Direction, 2f, true);
                    }
                    else if (hit.Deathblow)
                    {
                        _config.HitFlash?.FlashLight(hit.Point, new Color(3.5f, 0.6f, 0.3f, 1f), 8f, 0.7f);
                        for (int i = 0; i < 3; i++) _config.HitBurst?.Play(hit.Point, Vector3.up, 2.4f, true);
                        _config.SkillFx?.PlayHeavyImpact(hit.Point, _model != null ? Vector3.forward : Vector3.forward, 1.8f);
                        _config.GroundMarks?.Play(hit.Point, 3f, GroundMarkStyle.Skill, 1.2f); // ラストライツの突き刺し：大きなひび
                        _config.ImpactLayers?.PlayHit(hit.Point, hit.Direction, true, true, 1.5f);   // 突き刺しの屈折・煙・熾火
                    }
                })
                .AddTo(_disposables);

            // 盾で受けたときも火花を出す（金属同士がぶつかった表現）。向きは攻撃の反対＝受け手から弾き返す方向。
            _combatEvents.PlayerBlocked
                .Subscribe(hit => Play(_config.HitSpark, hit.Point, -hit.Direction))
                .AddTo(_disposables);

            // プレイヤーが食らった：赤く大きな閃光（ボス側の攻撃も派手に＝「重い一撃をもらった」を見せる）。
            _combatEvents.PlayerDamaged
                .Subscribe(hit => _config.HitFlash?.Play(hit.Point, 0, true, BossHitColor, 1.3f))
                .AddTo(_disposables);

            // ボスの予告（ディレイ攻撃の溜め）：頭に赤い光芒が一瞬光る＝「来るぞ」（隻狼の危のような合図）。
            _combatEvents.BossCues
                .Subscribe(cue =>
                {
                    // ボスの着地・地面を叩く技：焦げ跡・砂煙に加えて、水面や草地でもハッキリ見える二重の衝撃波リングを必ず発生させる。
                    if (cue.Kind == BossCueKind.LandingImpact)
                    {
                        var shockTint = cue.Tint.a > 0f ? cue.Tint : new Color(1.9f, 1.35f, 0.75f, 1f);
                        _config.GroundMarks?.Play(cue.Position, 5.2f, GroundMarkStyle.Boss, 1.8f);
                        if (!cue.UsesPackFx) _config.ImpactLayers?.BossGroundImpact(cue.Position, 5.0f);
                        _config.HitFlash?.PlayRing(cue.Position + Vector3.up * 0.25f, shockTint, 10.5f, 0.52f);
                        _config.HitFlash?.PlayRing(cue.Position + Vector3.up * 0.40f, new Color(2.2f, 1.85f, 1.3f, 1f), 6.5f, 0.36f);
                        _config.HitFlash?.PlayFlare(cue.Position + Vector3.up * 0.6f, shockTint, 4.2f, 0.32f);
                        _config.HitBurst?.Play(cue.Position + Vector3.up * 0.3f, Vector3.up, 2.2f, true);
                    }
                    else if (cue.Kind == BossCueKind.Stomp)
                    {
                        var shockTint = cue.Tint.a > 0f ? cue.Tint : new Color(1.7f, 1.2f, 0.65f, 1f);
                        _config.GroundMarks?.Play(cue.Position, 3.2f, GroundMarkStyle.Boss, 1.2f);
                        if (!cue.UsesPackFx) _config.ImpactLayers?.BossGroundImpact(cue.Position, 3.2f);
                        _config.HitFlash?.PlayRing(cue.Position + Vector3.up * 0.22f, shockTint, 6.5f, 0.40f);
                        _config.HitBurst?.Play(cue.Position + Vector3.up * 0.25f, Vector3.up, 1.5f, true);
                    }
                    if (!cue.UsesPackFx && cue.Kind == BossCueKind.Telegraph) _config.HitFlash?.PlayFlare(cue.Position, TelegraphColor, 3.2f, 0.35f);
                    // 当てる部位の光り：白金の小さく鋭い光芒（赤い予告＝溜め・ガード不能と見分ける）。
                    if (!cue.UsesPackFx && cue.Kind == BossCueKind.Glint) _config.HitFlash?.PlayFlare(cue.Position, GlintColor, 2.2f, 0.22f);
                    // 潮柱：水色の光の柱＋噴き上がる粒＋水しぶきの光芒。
                    if (!cue.UsesPackFx && cue.Kind == BossCueKind.Geyser)
                    {
                        // 色はボスごと（港＝水色の潮柱、平原＝深紅の地走り）。合図に色が無ければ水色。
                        Color tint = cue.Tint.a > 0f ? cue.Tint : new Color(0.6f, 1.6f, 2.4f);
                        _config.SkillFx?.PlaySmallPillar(cue.Position, 1.8f, 6.5f, 0.55f, tint);
                        _config.HitBurst?.Play(cue.Position + Vector3.up * 0.3f, Vector3.up, 1.6f, true);
                        _config.HitFlash?.PlayFlare(cue.Position + Vector3.up * 1.2f, tint, 2.2f, 0.3f);
                    }
                })
                .AddTo(_disposables);

            // 回避成功（無敵時間ですり抜けた）：青白い残像を普段より長く出す（画面のスローと合わせて「見切った」を見せる）。
            // 何発すり抜けても Play は発生時間を延ばすだけなので、重ねて呼んでも残像が増えすぎない。
            _combatEvents.PlayerDodged
                .Subscribe(_ => _config.Afterimage?.Play(TinkerTinker.CombatFx.DodgeFx.AfterimageColor, 0.35f))
                .AddTo(_disposables);

            // 自動ブリンクなどで一気に移動した時：回避と同じ見た目の残像（回避開始と同じ Play＝同じ色・同じ長さ）。
            _combatEvents.PlayerDashed
                .Subscribe(_ => _config.Afterimage?.Play())
                .AddTo(_disposables);
        }

        // ─────────────────────────────────────────────
        // 素材パックのエフェクト（JMO CFXR / Hovl）。自作の演出は残したまま「重ねる」だけ（2026-11-15 の方針）。
        // ─────────────────────────────────────────────

        /// <summary>
        /// 当たりに重ねる素材パックの演出。
        /// ・通常の当たり：CFXR の小さな斬撃火花（ICE Slash）。強攻撃・吹き飛ばす一撃の最初の当たりは十字（LIGHT Cross）。
        /// ・強攻撃（△）の 1 発：Hovl の青い三日月を、振りの向きに合わせて出す。
        /// ・ラストライツ：突き刺し（Prick）を真下へ向けて。
        /// 「1 振りに 1 回」は first（SwingId が変わった最初の当たり）で守る＝群れの 2 体目以降は出さない。スキルの当たり（負の SwingId）は
        /// スキルの合図（PlayPackSkillFx）が別に出すので、ここでは出さない。
        /// </summary>
        void PlayPackHitFx(in HitInfo hit, bool first)
        {
            var pool = _config.PackFx;
            if (pool == null) return;

            Vector3 dir = hit.Direction; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;

            if (hit.Deathblow)
            {
                // 突き刺し：上から真下へ。とどめの組み（雑魚）は小さく。
                // 3 回目の試遊「控えめ」：突き 1.5 倍＋Hovl Sword Slash 10 を重ねて、刺さった瞬間をはっきり見せる。
                pool.Spawn(PackFxKind.Stab, hit.Point, Vector3.down + dir * 0.15f, (hit.Execution ? 0.6f : 1.1f) * 1.5f);
                if (!hit.Execution) pool.Spawn(PackFxKind.StabSlash, hit.Point + Vector3.up * 0.2f, dir, 1.3f);
                return;
            }
            if (hit.Execution || !first || hit.SwingId <= 0) return;

            bool strong = hit.Heavy || hit.Launch;
            switch (_config.HitStyle)
            {
                case PackHitStyle.InHouse:
                case PackHitStyle.HovlMark:
                    PlayInHouseHitMark(hit.Point, dir, strong, _config.HitStyle == PackHitStyle.HovlMark);
                    break;
            }
            // 三日月：強攻撃と、通常コンボの 4 段目（締め。蹴りの番号＝100 万以上は除く）。以前の 1.5 倍の大きさ。
            bool lightFinisher = !hit.Heavy && hit.AttackStep == 4 && hit.SwingId < 1_000_000;
            if (hit.Heavy || lightFinisher) pool.Spawn(PackFxKind.SlashCrescent, hit.Point + Vector3.up * 0.1f, dir, 1.5f);
        }

        /// <summary>
        /// 急降下斬りの着地の合図なら、台本（SkillFxSequence.PlungeIndex）を出して true を返す。
        /// 見分け方：スキル番号 0 の衝撃波で、かつ PlayerModel.PlungeImpactSerial が増えた直後（クレーンの落下など別の衝撃波と区別）。
        /// 高い所から落ちたほど半径が大きい（Presenter が PlungeHeightScale で広げる）ので、台本全体を半径の比で拡大する。
        /// </summary>
        bool TryPlayPlunge(in SkillCue cue)
        {
            if (cue.Kind != SkillFxKind.Shockwave || _model.SkillIndex.CurrentValue != 0) return false;
            if (_model.PlungeImpactSerial == _lastPlungeSerial) return false;
            _lastPlungeSerial = _model.PlungeImpactSerial;
            if (_plungePlayer == null || !_sequences.TryGetValue(SkillFxSequence.PlungeIndex, out var q) || !q.ReplaceProcedural) return false;
            float refRadius = Mathf.Max(0.1f, _view.AirSettings.PlungeRadius);
            float size = Mathf.Clamp(cue.Radius / refRadius, 0.8f, 2f);
            Vector3 ground = cue.Position; Vector3 fwd = cue.Direction;
            float t0 = Time.time;
            _plungePlayer.Begin(_config, q, () => Time.time - t0, () => ground, () => fwd, size);
            return true;
        }

        /// <summary>
        /// 通常コンボの薙ぎ払いの弧を、素材パックの小さな斬撃 1 発で出す（台本 SwingArcIndex の最初の 1 手を使う）。
        /// 傾き（arc.Roll）は手続き版と同じ見立て：0＝横薙ぎ、±で袈裟・逆袈裟。大きさは範囲の半径に比例（基準 4.8m）。
        /// 毎振り出るので控えめ（Tint の乗算で暗く）にしてある。プールは PrefabFxPool.SpawnCustom で使い回す。
        /// </summary>
        void PlayPackSwingArc(SkillFxSequence q, in SwingArc arc)
        {
            if (_config.PackFx == null || q.Steps == null || q.Steps.Length == 0) return;
            var st = q.Steps[0];
            if (st.Prefab == null) return;
            Vector3 dir = arc.Direction; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            float k = (arc.Heavy ? 1.2f : 1f) * Mathf.Clamp(arc.Radius / 4.8f, 0.6f, 1.6f) * (st.Scale > 0f ? st.Scale : 1f);
            Vector3 pos = arc.Position + Vector3.up * arc.Height + dir * (arc.Radius * 0.3f) + Quaternion.LookRotation(dir) * st.Offset;
            var rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, -arc.Roll) * Quaternion.Euler(st.Euler);
            _config.PackFx.SpawnCustom(st.Prefab, st.Tint.a > 0f ? st.Tint : Color.white, pos, rot, k);
        }

        // 自前の当たりの印の色：白に近い金（主人公の灯の琥珀を薄めた色＝雑魚の赤・ボスの赤橙と混ざらない）。HDR で光らせる。
        static readonly Color HitMarkSpark = new Color(2.6f, 2.1f, 1.3f, 1f);

        /// <summary>
        /// Cartoon FX の斬撃の火花の代わり（2026-12-06「Cartoon FX はあまり使わない方向」）。
        /// 下に自前の閃光（HitFlash）・噴出（HitBurst）・空気のゆがみ（ImpactLayers.PlayHit）が既に出ているので、
        /// ここは「斬った向きが分かる」細い火花の筋だけを足す。強い当たりは数を増やし、十字に交わる 2 本目を足す。
        /// withMark＝Hovl の小さな斬撃の筋を重ねる（刃の形が残る。強い当たりは 2 本を交差させて十字に）。
        /// </summary>
        void PlayInHouseHitMark(Vector3 point, Vector3 dir, bool strong, bool withMark)
        {
            var layers = _config.ImpactLayers;
            if (layers != null)
            {
                // 斬った向き（dir）へ噴く火花。少し上向きに傾けて、地面に吸われず弧を描いて落ちるように。
                Vector3 jet = (dir + Vector3.up * 0.35f).normalized;
                layers.Sparks(point, jet, strong ? 18 : 10, HitMarkSpark, strong ? 9f : 7f);
                if (strong)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                    layers.Sparks(point, (side + Vector3.up * 0.4f).normalized, 8, HitMarkSpark, 7f);
                    layers.Sparks(point, (-side + Vector3.up * 0.4f).normalized, 8, HitMarkSpark, 7f);
                }
            }
            if (!withMark || _config.PackFx == null) return;
            if (!_sequences.TryGetValue(SkillFxSequence.HitMarkIndex, out var q) || q.Steps == null || q.Steps.Length == 0) return;
            var st = q.Steps[0];
            if (st.Prefab == null) return;
            Color tint = st.Tint.a > 0f ? st.Tint : Color.white;
            float scale = st.Scale > 0f ? st.Scale : 1f;
            // 刃の筋：振りの向きを向け、傾きは毎回少し変える（同じ絵の繰り返しに見せない）。
            float roll = UnityEngine.Random.Range(-35f, 35f);
            var rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            float k = (strong ? 1.15f : 1f) * scale; // 強い当たりは 1.15 倍（1.4 は近くで画面を覆った 12-07 撮影）＋2 本目を 90° 回して十字に
            _config.PackFx.SpawnCustom(st.Prefab, tint, point, rot, k);
            if (strong) _config.PackFx.SpawnCustom(st.Prefab, tint, point, rot * Quaternion.Euler(0f, 0f, 90f), k * 0.9f);
        }

        // 自前の衝撃波の色：淡い金（土煙の輪）。
        static readonly Color ShockRingTint = new Color(0.85f, 0.75f, 0.6f, 0.5f);

        /// <summary>
        /// Cartoon FX の青い衝撃波の代わり：地を這う輪（土煙）＋空気のゆがみ＋足元の小さなひび。ヴァルガの叩きつけと同じ部品を小さく使う。
        /// radius＝技の範囲（m）。
        /// </summary>
        void PlayInHouseShockwave(Vector3 ground, float radius)
        {
            var layers = _config.ImpactLayers;
            if (layers == null) return;
            float r = Mathf.Clamp(radius, 1.5f, 8f);
            layers.GroundRing(ground, r * 0.55f, ShockRingTint, r * 1.6f);
            layers.Distortion(ground + Vector3.up * 0.4f, r * 1.1f, 0.032f);
            layers.Sparks(ground + Vector3.up * 0.2f, Vector3.up, 12, HitMarkSpark, 6f);
            _config.GroundMarks?.Play(ground, r * 0.35f, GroundMarkStyle.Skill, 0.6f);
        }

        /// <summary>
        /// スキルの一撃に重ねる素材パックの演出（Hovl Sword Slash VFX をビルド固有色で全 9 系統へ適用）。
        /// 衝撃波・斬撃の弧・回転斬り・飛ぶ斬撃波のすべてにビルド色の三日月／斬撃波を重ねてド派手に演出する。
        /// </summary>
        void PlayPackSkillFx(in SkillCue cue)
        {
            var pool = _config.PackFx;
            if (pool == null) return;
            Vector3 dir = cue.Direction; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            Vector3 ground = cue.Position;
            float big = cue.Ultimate ? 1.25f : 1f;
            Color tint = _config.BuildTintAmount > 0.05f
                ? Color.Lerp(Color.white, _config.BuildTintColor, Mathf.Max(0.75f, _config.BuildTintAmount))
                : Color.white;
            switch (cue.Kind)
            {
                case SkillFxKind.Shockwave:
                    PlayInHouseShockwave(ground, cue.Radius);
                    // 衝撃波にも Hovl Sword Slash のビルド色 360° 水平三日月を重ねて全ビルドの爆発をリッチに演出。
                    float shockScale = Mathf.Clamp(cue.Radius * 0.24f, 0.9f, 2.0f) * big;
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 0.9f, dir, shockScale);
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 0.9f, -dir, shockScale);
                    break;
                case SkillFxKind.SlashFan:
                    float fanScale = Mathf.Clamp(cue.Radius * 0.30f, 0.9f, 2.0f) * big * 1.45f;
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.1f, dir, fanScale, 0f);
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.2f, dir, fanScale * 0.85f, 28f);
                    break;
                case SkillFxKind.Spin:
                    float spinScale = Mathf.Clamp(cue.Radius * 0.28f, 0.9f, 1.9f) * big * 1.45f;
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.1f, dir, spinScale, 0f);
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.1f, -dir, spinScale, 0f);
                    break;
                case SkillFxKind.SlashWave:
                    pool.SpawnTinted(PackFxKind.SlashWave, tint, ground + Vector3.up * 1.2f, dir, Mathf.Clamp(cue.Radius * 0.42f, 1.0f, 1.8f));
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.2f, dir, 1.55f);
                    break;
                case SkillFxKind.Finale:
                    PlayInHouseShockwave(ground, cue.Radius);
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.3f, dir, 2.6f);
                    pool.SpawnTinted(PackFxKind.SlashCrescent, tint, ground + Vector3.up * 1.6f, Quaternion.Euler(0f, 90f, 0f) * dir, 2.2f);
                    break;
            }
        }

        /// <summary>
        /// スラッシュ軌跡（三日月）を 1 回再生する。配置は 2 方式（<see cref="CombatVfxConfig.SlashTrailManualPlacement"/>）。
        /// ・手動配置(true): Transform を動かさず OnPlay だけ送る。Slash Effect をキャラの子にして
        ///   シーンで手で置く前提（位置/向きを見ながら直感的に調整できる。親追従でキャラについてくる）。
        /// ・自動配置(false): アンカーの少し前・肩〜胸の高さへ移動し forward を向ける（従来方式）。
        /// </summary>
        void PlaySlashTrail(int step)
        {
            var anchor = _config.SpawnAnchor;
            var s = _config.Settings;

            Vector3 position = anchor.position
                               + anchor.forward * s.SlashTrailForwardOffset
                               + Vector3.up * s.SlashTrailHeight;

            // 【向き＝ワールド(キャラ)基準の“斬撃面”】三日月の面が forward を含む縦の面になるよう、
            // 面の法線をキャラの right に取る（LookRotation(right)＝local Z を right に向ける⇒ local XY 面＝forward-up）。
            // そこへ forward 軸まわりの roll を足す：roll0=縦斬り / 90=横なぎ / 45=斜め。カメラでは回らない（固定）。
            float roll = s.SlashRollForStep(step);
            Quaternion baseRot = Quaternion.LookRotation(anchor.right, anchor.up);
            Quaternion rot = Quaternion.AngleAxis(roll, anchor.forward) * baseRot;

            // 【Strip の再発火対策】reinit:true。Output Particle Strip はリボン(strip バッファ)を使い回すため、
            // 発火前に Reinit() で丸ごとリセットしないと 2 回目以降が綺麗に張り直されない。
            // 手動配置(move=false)のときは Transform を触らない（手で置いた位置/向きを維持）。
            Play(_config.SlashTrail, position, anchor.forward,
                 reinit: true, move: !_config.SlashTrailManualPlacement, rotationOverride: rot);
        }

        /// <summary>
        /// 指定 VFX を発生位置へ移動・向き合わせしてから OnPlay を送る共通処理。
        /// VFX が未割り当て(null)なら何もしない（配線前でも落ちない安全策）。
        /// </summary>
        /// <param name="reinit">
        /// 発火前に <see cref="VisualEffect.Reinit()"/> でシミュレーションを丸ごとリセットするか。
        /// Strip（スラッシュ軌跡）の再発火に必要。通常パーティクルでは不要（既定 false）。
        /// </param>
        /// <param name="move">
        /// true なら VFX の Transform を発生位置へ移動・向き合わせする（従来の自動配置）。
        /// false なら Transform を触らず OnPlay だけ送る（キャラの子にして手で置いた位置/向きを維持する手動配置）。
        /// </param>
        /// <param name="rotationOverride">
        /// 自動配置時に使う明示的な回転。指定時はこれをそのまま採用（三日月の“斬撃面”を段ごとに組んで渡す）。
        /// 未指定なら direction を向く LookRotation を使う（HitSpark 等の単純な向き合わせ）。
        /// </param>
        static void Play(VisualEffect vfx, Vector3 position, Vector3 direction,
                         bool reinit = false, bool move = true, Quaternion? rotationOverride = null)
        {
            if (vfx == null) return;

            // 【自動配置時のみ】VFX オブジェクトの Transform を発生位置へ動かし向きを合わせる。
            // 手動配置(move=false)では触らない＝親（キャラ）に付けて手で置いた位置/向きがそのまま使われる。
            if (move)
            {
                Quaternion rot;
                if (rotationOverride.HasValue)
                {
                    rot = rotationOverride.Value; // 呼び出し側が組んだ斬撃面の回転を採用
                }
                else
                {
                    Vector3 dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
                    rot = Quaternion.LookRotation(dir, Vector3.up);
                }
                vfx.transform.SetPositionAndRotation(position, rot);
            }

            // Strip 用: 前回の弧を消してからこのフレームで張り直すため、Transform 更新後・SendEvent 前にリセット。
            // Reinit() はシミュレーション状態（生存パーティクル/strip）だけを消し、Transform には影響しない。
            if (reinit) vfx.Reinit();

            // グラフ側で凝った使い方（発生方向で噴き出す等）をしたい場合のために、
            // Exposed Property があれば併せて書き込む（無い .vfx でも例外を出さない）。
            if (vfx.HasVector3(SpawnPositionID)) vfx.SetVector3(SpawnPositionID, position);
            if (vfx.HasVector3(SpawnDirectionID)) vfx.SetVector3(SpawnDirectionID, direction);

            // "OnPlay" イベントを送る＝.vfx の Single Burst をこのフレームで発火させる。
            vfx.SendEvent("OnPlay");
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}

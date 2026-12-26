using R3;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「章ごとの強化（Perks）」の効果をまとめた部分（partial）。
    ///
    /// 【なぜ分けるか】強化は戦闘のあちこち（回避の終わり・攻撃の当たり・被弾・ヒット数）に効くが、PlayerPresenter 本体は
    /// すでに大きい。効果を 1 か所に集めると「強化を足す時はここと PerkEffects だけ」で済む。
    /// 数値は <see cref="PerkEffects"/>（純粋関数・テスト済み）、強化の段階は <see cref="PerkModel.LevelOf"/> から毎回読む（保存は PerkModel の担当）。
    ///
    /// 効かせ方の一覧（ここに無い物は別の所）：
    ///   1 残光の衝撃・3 二段ワープ … 回避の終わり／続けて回避（PlayerModel.EvadeFinishSerial / EvadeChainSerial）
    ///   2 見切り … すり抜けた瞬間（ReceiveHit の Dodged）
    ///   4 飛ぶ刃 … □ の当たり区間が開いた最初のフレーム（ResolveBladeHits の最後）
    ///   5 崩しの一撃 … 強攻撃の当たりを「技」として扱う（ApplyHit）
    ///   6 雷の連なり … ヒット数が区切りを越えた時（TickPerks）
    ///   7 速い手 … 攻撃クリップの再生速度（TickPerks → View）
    ///   19 しぶとさ … 倒れる一撃を耐える（PlayerHealthModel.EndureCheck）、段階 2 は耐えた瞬間の吹き飛ばしと無敵
    ///   17 予備の回復薬・18 勝鬨 … GameFlowPresenter / PerkPresenter
    ///   天空 102 長い滞空 … PlayerModel の口（AirAttackGravityOverride / ExtraAirAttacks）へ段階を毎フレーム入れる（TickPerks）
    ///   天空 103 嵐の着地 … 急降下の着地の衝撃波（PlungeImpactSerial の所）を 1.5 倍、段階 2 は 0.35 秒後に TickPerks がもう 1 回
    ///   天空 104 空中回避 … PlayerModel の口（AirEvadesAllowed / AirEvadeLift）。アニメ・残像はここ（PlayAirEvadeMotion）
    ///   天空 105 風の刃 … 空中攻撃の当たり区間が開いた最初のフレーム（ResolveBladeHits → PerkWindBlade）
    ///   天空 106 跳躍の衝撃 … 踏み切りの瞬間（TickPerks → PerkJumpImpact）／宙の敵への空中攻撃の倍率（PerkAirborneScale）
    ///   天空の極み（4 枚） … 着地のたびに竜巻（TickPerks → TickSkyMastery。状態は PerkModel.Tornado）
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly PerkModel _perks;
        readonly TinkerTinker.CombatHud.ComboCounterModel _combo;

        int _lastEvadeChainSerial;
        int _lastEvadeFinishSerial;
        int _perkBladeSwingId = int.MinValue; // 飛ぶ刃を出した振り（1 振り 1 回）
        int _perkLastCombo;                    // 雷の連なり：前フレームのヒット数
        int _perkEndureSerial;                 // しぶとさ：処理した「耐えた」回数
        float _perkInvulnUntil;                // しぶとさ段階 2 の無敵がいつまでか（Time.time）
        float _foresightUntil;                 // 見切り段階 2：直後の一撃が強くなる期限
        int _foresightSwing = int.MinValue;    // その一撃の振り（同じ振りの全員に効く）
        float _foresightGuardUntil;            // 見切りの二重取り防止（すり抜けは 1 回の攻撃で何度も届く）

        // 天空
        int _windSwing = int.MinValue;         // 風の刃を出した振り（1 振り 1 回）
        bool _airEvadeMotion;                  // 空中回避のアニメ（QuickShift のステート）を再生中か（終わったら EvadeDir を 0 に戻す）
        bool _stormEchoPending;                // 嵐の着地段階 2：2 回目の衝撃波待ち
        float _stormEchoAt;
        SkillStrike _stormEchoStrike;
        int _perkAirSerial;                    // 踏み切りの検出（AirActionSerial の前回値）
        int _perkLandSerial, _perkPlungeSerial; // 着地の検出（極みの竜巻）

        /// <summary>祝福「首狩り」：精鋭へのダメージの倍率（ApplyHit が掛ける）。</summary>
        float EliteDamageScale(IHittable target) =>
            target is IEliteTarget e && e.IsElite ? PerkEffects.EliteDamageScale(_perks.LevelOf(PerkIds.EliteHunter)) : 1f;

        /// <summary>金の祝福「命を燃やせ」：与えるダメージ 2 倍（命火が 2 倍の速さで燃える代わり）。</summary>
        float GoldDamageScale => _perks.Enabled && _perks.LevelOf(PerkIds.GoldPact) > 0 ? GoldBlessingRules.PactDamageScale : 1f;

        /// <summary>祝福「名残火」：覚醒に足す秒。</summary>
        float AwakeningBonusSeconds => _perks.Enabled ? PerkEffects.LingeringAwakeningSeconds(_perks.LevelOf(PerkIds.LingeringAwakening)) : 0f;

        /// <summary>
        /// 金の祝福「フェニックス」で立ち上がった瞬間：周りを焼き払い、少しの間無敵にする（命火を満たすのは LifeFlamePresenter）。
        /// 立ち上がった所を囲まれてすぐまた倒れると、ご褒美が台無しになるため。
        /// </summary>
        void OnGoldRebirth()
        {
            PerkBlast(GoldBlessingRules.RebirthBlastRadius, GoldBlessingRules.RebirthBlastDamage, launch: true, SkillFxKind.Shockwave, 0.6f, HitShape.Blast);
            _perkInvulnUntil = Mathf.Max(_perkInvulnUntil, Time.time + GoldBlessingRules.RebirthInvulnerableSeconds);
            _combatEvents.PublishGameCue(GameCue.LevelUp); // 画面の祝福フラッシュ（立ち上がったことを強く見せる）
        }

        /// <summary>Start から呼ぶ：しぶとさの口をつなぐ。</summary>
        void PerksStart()
        {
            _perks.Rebirths.Subscribe(_ => OnGoldRebirth()).AddTo(_disposables);
            _health.EndureCheck = _perks.TryConsumeEndure;
            _perkLastCombo = _combo.Count.CurrentValue;
            _perkAirSerial = _model.AirActionSerial;
            _perkLandSerial = _model.LandSerial;
            _perkPlungeSerial = _model.PlungeImpactSerial;
        }

        int _feverLastTier; // 熾火フィーバーの前の段（高鳴に届いた瞬間を拾う）

        /// <summary>毎フレーム（Tick の後半）：速い手の倍率・雷の連なり・しぶとさの後始末。</summary>
        void TickPerks()
        {
            // 熾火高鳴に届いた瞬間：必殺ゲージ +20（強化の有無に関係なく。覚醒中は MusouLocked で入らない）。
            // 金の祝福「熾火の冠」：段に届く連撃数を半分に（連撃を 2 倍に数える）。祝福「息継ぎ」：連撃の猶予を伸ばす。
            _combo.FeverHitsScale = _perks.Enabled && _perks.LevelOf(PerkIds.GoldCrown) > 0 ? GoldBlessingRules.CrownFeverHitsScale : 1;
            _combo.WindowBonus = _perks.Enabled ? PerkEffects.ComboBreathSeconds(_perks.LevelOf(PerkIds.ComboBreath)) : 0f;
            int feverTier = _combo.FeverTier;
            if (feverTier >= TinkerTinker.CombatHud.EmberFeverRules.MusouBonusTier && _feverLastTier < TinkerTinker.CombatHud.EmberFeverRules.MusouBonusTier)
                // AddMusou は難度の倍率（0.75）を掛けるので割り戻す＝表のとおりちょうど 20 入る（そのままだと 15 だった。12-06 計測）。
                _resources.AddMusou(TinkerTinker.CombatHud.EmberFeverRules.MusouBonus / DifficultyTuning.MusouGainScale, _view.ResourceSettings);
            _feverLastTier = feverTier;

            TickBerserk(); // 狂戦士：背水の速さ・極みのスロー・特殊の心得（強化が無効なシーンでは中で 1 に戻す）
            if (!_perks.Enabled)
            {
                _view.SetAttackSpeedScale(TinkerTinker.CombatHud.EmberFeverRules.SwingSpeedScale(_combo.FeverCount));
                _model.PerkMoveSpeedScale = 1f;
                _model.AirAttackGravityOverride = 0f; _model.ExtraAirAttacks = 0; _model.AirEvadesAllowed = 0; _model.AirEvadeLift = 0f;
                return;
            }

            // 7 速い手・疾風連撃・背水の熾火：段階に応じた再生速度の倍率を View へ。
            float feverRush = _combo.FeverTier > 0 ? PerkEffects.FeverRushSpeedScale(_perks.LevelOf(PerkIds.FeverRush)) : 1f;
            float goldDespAtk = _perks.LevelOf(PerkIds.GoldEmberDesperation) > 0 && HpRatio <= 0.35f ? 1.15f : 1f;
            _view.SetAttackSpeedScale(PerkEffects.AttackSpeedScale(_perks.LevelOf(PerkIds.QuickHands)) * _accel.Scale(Time.time) * _berserkSpeedScale * AwakeningSpeed
                                      * feverRush * goldDespAtk
                                      * TinkerTinker.CombatHud.EmberFeverRules.SwingSpeedScale(_combo.FeverCount)); // 熾火高鳴から振りが 10% 速い

            // 1 残光の衝撃：ワープ（回避）が終わった・続けて回避した瞬間に、その場へ衝撃波。
            if (_model.EvadeFinishSerial != _lastEvadeFinishSerial)
            {
                _lastEvadeFinishSerial = _model.EvadeFinishSerial;
                int lv = _perks.LevelOf(PerkIds.AfterimageBlast);
                if (lv > 0)
                {
                    PerkBlast(PerkEffects.AfterimageRadius(lv), PerkEffects.AfterimageDamage(lv), launch: true, SkillFxKind.Shockwave, 0.25f, HitShape.Blast);
                    NotifyPerkProc(PerkIds.AfterimageBlast, PerkFamily.Afterglow, "後光", "回避衝撃波");
                }
            }

            // 3 二段ワープ：続けて回避できる回数を Model へ。
            _model.ExtraEvades = PerkEffects.ExtraWarps(_perks.LevelOf(PerkIds.DoubleWarp));

            // 6 雷の連なり：ヒット数が区切り（50／30 の倍数）を越えた数だけ、周りへ落雷。
            int count = _combo.Count.CurrentValue;
            int strikes = PerkEffects.LightningStrikes(_perks.LevelOf(PerkIds.ChainLightning), _perkLastCombo, count);
            for (int i = 0; i < strikes; i++) PerkLightning();
            if (strikes > 0) NotifyPerkProc(PerkIds.ChainLightning, PerkFamily.Thunder, "鳴神", "連撃落雷");
            // 落雷の当たりで増えたヒット数は数え直さない（連鎖して延々と落ちないように）。
            _perkLastCombo = _combo.Count.CurrentValue;

            // 19 しぶとさ：耐えた瞬間の処理（段階 2 は吹き飛ばしと無敵）。
            HandlePerkEndure();

            TickSkyPerks();
            TickAfterglow();
            TickFrost();
            TickWisp();
            TickThunder();
            TickFire();
            TickPurify();
            TickSteel();
            SyncActivePerkBadges();
        }

        static readonly Color GoldProcColor = new Color(1f, 0.84f, 0.28f, 1f);
        readonly System.Collections.Generic.List<PerkBadgeState> _activeBadges = new(5);
        int _lastBadgeHash;
        bool _goldDespNotified;

        void NotifyPerkProc(int perkId, PerkFamily family, string title, string detail, bool major = false)
        {
            _combatEvents.PublishPerkTrigger(new PerkTriggerCue(perkId, title, detail, PerkFamilies.Color(family), major));
        }

        void NotifyGoldProc(int perkId, string title, string detail, bool major = false)
        {
            _combatEvents.PublishPerkTrigger(new PerkTriggerCue(perkId, title, detail, GoldProcColor, major));
        }

        /// <summary>現在発動中の条件バフ・スタック（蓄剛・背水の熾火・疾風連撃・早駆け・激昂）を左下バッジへ同期する。</summary>
        void SyncActivePerkBadges()
        {
            _activeBadges.Clear();
            if (_perks.Enabled)
            {
                if (_steelMemory.Count > 0)
                    _activeBadges.Add(new PerkBadgeState($"蓄剛 ×{_steelMemory.Count}", PerkFamilies.Color(PerkFamily.Steel)));
                bool goldDesp = _perks.LevelOf(PerkIds.GoldEmberDesperation) > 0 && HpRatio <= 0.35f && !_health.IsDead.CurrentValue;
                if (goldDesp)
                {
                    _activeBadges.Add(new PerkBadgeState("背水の熾火", GoldProcColor));
                    if (!_goldDespNotified)
                    {
                        _goldDespNotified = true;
                        NotifyGoldProc(PerkIds.GoldEmberDesperation, "背水の熾火！", "与ダメ 1.5 倍・速度上昇", major: true);
                    }
                }
                else
                {
                    _goldDespNotified = false;
                }
                if (_perks.LevelOf(PerkIds.FeverRush) > 0 && _combo != null && _combo.FeverTier > 0)
                    _activeBadges.Add(new PerkBadgeState("疾風連撃", PerkFamilies.Color(PerkFamily.Common)));
                if (_accel.Scale(Time.time) > 1.01f)
                    _activeBadges.Add(new PerkBadgeState("早駆け", PerkFamilies.Color(PerkFamily.Afterglow)));
                if (_rage.DamageScale(_perks.LevelOf(PerkIds.Rage), Time.time) > 1.01f)
                    _activeBadges.Add(new PerkBadgeState("激昂", PerkFamilies.Color(PerkFamily.Berserk)));
            }
            int hash = _activeBadges.Count;
            for (int i = 0; i < _activeBadges.Count; i++)
                hash = hash * 31 + _activeBadges[i].Label.GetHashCode();
            if (hash == _lastBadgeHash) return;
            _lastBadgeHash = hash;
            _combatEvents.PublishPerkBadges(_activeBadges);
        }

        // ================================================================ 天空（Sky）

        /// <summary>
        /// 天空の強化をまとめて毎フレーム：①段階を PlayerModel の口へ ②空中回避のアニメの後始末 ③嵐の着地の 2 回目
        /// ④跳躍の衝撃（踏み切りの瞬間） ⑤極みの竜巻（着地のたび）。
        /// </summary>
        void TickSkyPerks()
        {
            // ① 長い滞空・空中回避：Model が読む口。持っていなければ 0＝今まで通り。
            int hang = _perks.LevelOf(PerkIds.LongHang);
            _model.AirAttackGravityOverride = PerkEffects.LongHangGravityScale(hang);
            _model.ExtraAirAttacks = PerkEffects.LongHangExtraAirAttacks(hang);
            int dodge = _perks.LevelOf(PerkIds.AirDodge);
            _model.AirEvadesAllowed = PerkEffects.AirEvades(dodge);
            _model.AirEvadeLift = PerkEffects.AirEvadeLift(dodge);

            // ② 空中回避のアニメ中に着地などで終わった：回避のステートが EvadeDir≠0 で居座らないよう 0 に戻す。
            if (_airEvadeMotion && _model.AirAction.CurrentValue != PlayerAirAction.AirEvade)
            {
                _airEvadeMotion = false;
                _view.SetEvadeDir(0);
            }

            // ③ 嵐の着地（段階 2）：0.35 秒後に同じ衝撃波をもう 1 回（待っている間に被弾などで倒れていたら出さない）。
            if (_stormEchoPending && Time.time >= _stormEchoAt)
            {
                _stormEchoPending = false;
                if (!_model.IsDead.CurrentValue) ExecuteStrike(_stormEchoStrike, ultimate: false, charge: true);
            }

            // ④ 跳躍の衝撃：地上からの踏み切り（Jump が始まり AirStartedFromGround）の瞬間。
            if (_model.AirActionSerial != _perkAirSerial)
            {
                _perkAirSerial = _model.AirActionSerial;
                if (_model.AirAction.CurrentValue == PlayerAirAction.Jump && _model.AirStartedFromGround) PerkJumpImpact();
            }

            // ⑤ 極み：着地（普通の着地・急降下の着地）のたびに小さな竜巻。0.6 秒に 1 つまで（SkyTornado が数える）。
            bool landed = false;
            if (_model.LandSerial != _perkLandSerial) { _perkLandSerial = _model.LandSerial; landed = true; }
            if (_model.PlungeImpactSerial != _perkPlungeSerial) { _perkPlungeSerial = _model.PlungeImpactSerial; landed = true; }
            if (landed && PerkEffects.SkyMastery(_perks.Build.CurrentValue)) _perks.Tornado.TrySpawn(Time.time, _view.CharacterPosition);
            _perks.Tornado.Tick(Time.deltaTime, PulseTornado);
        }

        /// <summary>103 嵐の着地 段階 2：2 回目の衝撃波を予約する（1 回目と同じ技）。</summary>
        void ScheduleStormEcho(in SkillStrike strike)
        {
            _stormEchoPending = true;
            _stormEchoAt = Time.time + PerkEffects.StormEchoDelaySeconds;
            _stormEchoStrike = strike;
        }

        /// <summary>
        /// 104 空中回避：QuickShift の回避アニメ（向きに合う 1 本）を空中で再生し、残像を出す。
        /// 動きは PlayerModel が決める（アニメのルートモーションは使わない）。ステートの帰り道は TickSkyPerks / PlayAir 前が EvadeDir を 0 に戻して開ける。
        /// </summary>
        void PlayAirEvadeMotion()
        {
            _airEvadeMotion = true;
            _view.ReplayEvade(_model.AirEvadeDir);
            _combatEvents.PublishPlayerDashed(); // 青い残像（地上の回避と同じ見た目）
        }

        /// <summary>
        /// 105 風の刃：空中攻撃の当たり区間が開いた最初のフレームに、前へ風の斬撃を飛ばす（8m・6 ダメージ）。
        /// 段階 2 は ±12° の 2 本。飛ぶ斬撃の仕組み（SlashWave）をそのまま使い、吹き飛ばさず宙の雑魚を浮かせ直す（お手玉）だけにする。
        /// </summary>
        void PerkWindBlade(int airStep, int swingId)
        {
            if (!_perks.Enabled || airStep <= 0 || !_model.IsHitActive || swingId == _windSwing) return;
            int lv = _perks.LevelOf(PerkIds.WindBlade);
            int count = PerkEffects.WindBlades(lv);
            if (count <= 0) return;
            _windSwing = swingId;

            Vector3 forward = Flat(_view.CharacterForward);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 start = _view.CharacterPosition + Vector3.up * 0.3f + forward * 0.8f; // 空中攻撃の高さ（腰）から
            for (int i = 0; i < count; i++)
            {
                // 1 本ならまっすぐ、2 本なら左右へ ±12°。
                float angle = count == 1 ? 0f : (i == 0 ? -PerkEffects.WindBladeAngleDegrees : PerkEffects.WindBladeAngleDegrees);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
                _waves.Add(new SlashWave
                {
                    Position = start,
                    Direction = dir,
                    Remaining = PerkEffects.WindBladeDistance,
                    Speed = PerkEffects.WindBladeSpeed,
                    HalfWidth = PerkEffects.WindBladeHalfWidth,
                    Damage = PerkEffects.WindBladeDamage,
                    Id = --_strikeSerial,
                    Ultimate = false,
                    Launch = false,
                    Juggle = true,
                });
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.SlashWave, start, dir, PerkEffects.WindBladeHalfWidth,
                                                           PerkEffects.WindBladeDistance, PerkEffects.WindBladeSpeed, 0.05f, false));
            }
        }

        /// <summary>
        /// 106 跳躍の衝撃：踏み切りの瞬間に、周り 3m の雑魚を真上へ浮かせる（お手玉つきの打ち上げ）。雑魚だけ（ボスは対象外）。
        /// 継続の当たり扱い（quiet）＝ヒットストップ・画面の演出なし。足元に小さな風の輪だけ出す。
        /// </summary>
        void PerkJumpImpact()
        {
            if (!PerkEffects.JumpImpactPops(_perks.LevelOf(PerkIds.JumpImpact))) return;
            Vector3 origin = _view.CharacterPosition;
            int id = --_strikeSerial;
            _view.GatherTargets(origin + Vector3.up, PerkEffects.JumpImpactRadius, crowdOnly: true, _areaHits);
            foreach (var c in _areaHits)
                ApplyHit(c, id, PerkEffects.JumpImpactDamage, origin, Flat(c.Point - origin), 4, launch: true, normalAttack: false, ultimate: false,
                         useRegistry: false, juggle: true, shape: HitShape.Rising, quiet: true);
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, Vector3.forward, PerkEffects.JumpImpactRadius * 0.7f, 0f, 0f, 0.04f, false));
        }

        /// <summary>106 跳躍の衝撃 段階 2：宙にいる雑魚への空中攻撃のダメージ倍率（1.3）。</summary>
        float PerkAirborneScale(IHittable target)
        {
            if (!_perks.Enabled) return 1f;
            int lv = _perks.LevelOf(PerkIds.JumpImpact);
            return PerkEffects.AirborneTargetScale(lv, target is IAirborneTarget a && a.IsAirborne);
        }

        /// <summary>
        /// 極みの竜巻の当たり（0.3 秒おき）。周り 2.5m の雑魚に小さなダメージ。最初の 1 回は真上へ打ち上げ、
        /// 以降は浮いている雑魚を浮かせ直す＝渦の中で宙に留まる。雑魚だけ（ボスは対象外）。継続の当たり（quiet）。
        /// </summary>
        void PulseTornado(Vector3 position, bool first)
        {
            _view.GatherTargets(position + Vector3.up, PerkEffects.TornadoRadius, crowdOnly: true, _areaHits);
            int id = --_strikeSerial;
            foreach (var c in _areaHits)
                ApplyHit(c, id, PerkEffects.TornadoTickDamage, position, Flat(c.Point - position), 4, launch: first, normalAttack: false, ultimate: false,
                         useRegistry: false, juggle: true, shape: HitShape.Rising, quiet: true);
        }

        /// <summary>周りへ範囲攻撃（強化の衝撃波・落雷・しぶとさ）。技あつかいの一撃で、雑魚にもボスにも入る。</summary>
        void PerkBlast(float radius, float damage, bool launch, SkillFxKind fx, float shake, HitShape shape)
        {
            if (radius <= 0f) return;
            Vector3 origin = _view.CharacterPosition;
            Vector3 forward = Flat(_view.CharacterForward);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            int id = --_strikeSerial;
            // 食らい判定は腰の高さにあるので、少し上から集める（ExecuteStrike と同じ）。
            _view.GatherTargets(origin + Vector3.up, radius, crowdOnly: false, _areaHits);
            foreach (var c in _areaHits)
                ApplyHit(c, id, damage, origin, Flat(c.Point - origin), 4, launch, false, false, technique: true, shape: shape);
            if (fx != SkillFxKind.None)
                _combatEvents.PublishSkillCue(new SkillCue(fx, origin, forward, radius, 0f, 0f, shake, false));
        }

        /// <summary>6 雷の連なり：周り 8m の相手に雷を落とす。相手の頭上に光の柱を立てる（最大 8 本）。</summary>
        void PerkLightning()
        {
            Vector3 origin = _view.CharacterPosition;
            int id = --_strikeSerial;
            _view.GatherTargets(origin + Vector3.up, PerkEffects.LightningRadius, crowdOnly: false, _areaHits);
            int shown = 0;
            foreach (var c in _areaHits)
            {
                ApplyHit(c, id, PerkEffects.LightningDamage, origin, Flat(c.Point - origin), 4, false, false, false, technique: true, shape: HitShape.Shock);
                if (shown++ < 8)
                    _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, new Vector3(c.Point.x, origin.y, c.Point.z), Vector3.forward, 1.3f, 0f, 0f, 0.12f, false));
            }
        }

        /// <summary>4 飛ぶ刃：□ の当たり区間が開いた最初のフレームに、前へ斬撃を飛ばす（段階 2 は 3 段目でも）。</summary>
        void PerkFlyingBlade(int step, int swingId)
        {
            if (!_perks.Enabled || !_model.IsHitActive || swingId == _perkBladeSwingId) return;
            if (step < 1 || step > 4 || _model.IsHeavyCombo || _model.AirAttackStep > 0) return;
            if (!PerkEffects.FlyingBladeOnStep(_perks.LevelOf(PerkIds.FlyingBlade), step)) return;
            _perkBladeSwingId = swingId;

            Vector3 origin = _view.CharacterPosition;
            Vector3 forward = Flat(_view.CharacterForward);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 start = origin + forward * 0.8f;
            _waves.Add(new SlashWave
            {
                Position = start,
                Direction = forward,
                Remaining = PerkEffects.FlyingBladeDistance,
                Speed = PerkEffects.FlyingBladeSpeed,
                HalfWidth = PerkEffects.FlyingBladeHalfWidth,
                Damage = PerkEffects.FlyingBladeDamage,
                Id = --_strikeSerial,
                Ultimate = false,
            });
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.SlashWave, start, forward, PerkEffects.FlyingBladeHalfWidth,
                                                       PerkEffects.FlyingBladeDistance, PerkEffects.FlyingBladeSpeed, 0.1f, false));
        }

        /// <summary>2 見切り：攻撃をすり抜けた時に、必殺ゲージ・気力を足し、段階 2 は直後の最初の一撃を強くする。</summary>
        void PerkOnDodged()
        {
            if (!_perks.Enabled) return;
            AfterglowOnDodged(); // 残光：加速・極みの時間停止（見切りが無くても働く）
            ThunderOnDodged();   // 雷：見切りの雷（次の 1〜2 振りが必ず落雷）
            int lv = _perks.LevelOf(PerkIds.Foresight);
            if (lv <= 0 || Time.time < _foresightGuardUntil) return;
            _foresightGuardUntil = Time.time + 0.4f; // 1 回の攻撃・群れの同時攻撃で何度も数えない
            _resources.AddMusou(PerkEffects.ForesightMusou(lv), _view.ResourceSettings);
            _resources.AddSpirit(PerkEffects.ForesightSpirit(lv), _view.ResourceSettings);
            if (PerkEffects.ForesightDamageScale(lv) > 1f)
            {
                _foresightUntil = Time.time + PerkEffects.ForesightWindowSeconds;
                _foresightSwing = int.MinValue; // 次の振りがまだ決まっていない＝最初に当てた振りがその一撃
            }
        }

        /// <summary>ApplyHit に掛ける強化のダメージ倍率（見切り段階 2：すり抜けた後の最初の一撃。同じ振りの当たりには全部効く）。</summary>
        float PerkDamageScale(int swingId)
        {
            if (!_perks.Enabled || Time.time >= _foresightUntil) return 1f;
            if (_foresightSwing == int.MinValue) _foresightSwing = swingId;
            return _foresightSwing == swingId ? PerkEffects.ForesightDamageScale(_perks.LevelOf(PerkIds.Foresight)) : 1f;
        }

        /// <summary>19 しぶとさ：耐えた（HP 1 で生き残った）直後の処理。段階 2 は周りを吹き飛ばして 2 秒無敵。</summary>
        void HandlePerkEndure()
        {
            if (_health.EndureSerial == _perkEndureSerial) return;
            _perkEndureSerial = _health.EndureSerial;
            int lv = _perks.LevelOf(PerkIds.Tenacity);
            // 耐えた瞬間の合図（段階 1 でも、小さな衝撃波の輪で「耐えた」と分かるように）。
            if (PerkEffects.TenacityBlast(lv))
            {
                PerkBlast(PerkEffects.TenacityBlastRadius, PerkEffects.TenacityBlastDamage, launch: true, SkillFxKind.Shockwave, 0.4f, HitShape.Blast);
                _perkInvulnUntil = Time.time + PerkEffects.TenacityInvulnerableSeconds;
                NotifyPerkProc(PerkIds.Tenacity, PerkFamily.Berserk, "不屈の残り火！", "耐えて反撃＆無敵", major: true);
            }
            else
            {
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, _view.CharacterPosition, Vector3.forward, 2.2f, 0f, 0f, 0.2f, false));
                NotifyPerkProc(PerkIds.Tenacity, PerkFamily.Berserk, "不屈の残り火！", "命火わずかで耐えた", major: true);
            }
        }

        /// <summary>
        /// 通常攻撃 4 段目（締め）で発動する各ビルドの範囲殲滅効果（専用 VFX 付き）。
        /// ・飛翔「風刃連」：扇状に 3 本の風の斬撃波を飛ばす
        /// ・紫電「蓄雷」：周囲 5m へ放電リング（帯電 +55＆ダメージ）
        /// ・業火「爆炎」：周囲 4.5m へ炎の波（一斉炎上＆ダメージ）
        /// ・聖印「灯印 / 連印」：周囲 5m へ聖印を 2 つずつ刻み、即ドミノ連鎖起爆の起点にする
        /// </summary>
        void OnNormalFinisherBurst(Vector3 origin, Vector3 forward, int swingId)
        {
            if (!_perks.Enabled) return;
            Vector3 fwd = Flat(forward);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;

            // 1) 飛翔「風刃連」：地上 4 段目でも扇状に 3 本の風の斬撃波を前へ飛ばす
            if (_perks.LevelOf(PerkIds.WindBlade) > 0)
            {
                Vector3 start = origin + Vector3.up * 0.6f + fwd * 0.8f;
                float[] angles = { -22f, 0f, 22f };
                foreach (float ang in angles)
                {
                    Vector3 dir = Quaternion.Euler(0f, ang, 0f) * fwd;
                    _waves.Add(new SlashWave
                    {
                        Position = start,
                        Direction = dir,
                        Remaining = PerkEffects.WindBladeDistance,
                        Speed = PerkEffects.WindBladeSpeed,
                        HalfWidth = PerkEffects.WindBladeHalfWidth,
                        Damage = PerkEffects.WindBladeDamage,
                        Id = --_strikeSerial,
                        Ultimate = false,
                        Launch = false,
                        Juggle = true,
                    });
                    _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.SlashWave, start, dir, PerkEffects.WindBladeHalfWidth,
                                                               PerkEffects.WindBladeDistance, PerkEffects.WindBladeSpeed, 0.05f, false));
                }
            }

            // 2) 紫電「蓄雷」：周囲 5m へ放電リング（まとめて帯電 +55 → 落雷連鎖の起点）
            if (_perks.LevelOf(PerkIds.Chargeable) > 0)
            {
                const float thunderR = 5.0f;
                int id = --_strikeSerial;
                _view.GatherTargets(origin + Vector3.up, thunderR, crowdOnly: false, _areaHits);
                foreach (var c in _areaHits)
                {
                    ApplyHit(c, id, 12f, origin, Flat(c.Point - origin), 4, false, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Shock, quiet: true, noFreeze: true);
                    ThunderCharge(c, 55f, false);
                }
                _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Thrust, origin));
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, fwd, thunderR, 0f, 0f, 0.08f, false));
            }

            // 3) 業火「爆炎」：周囲 4.5m へ炎の波（一斉炎上＆14 ダメージ）
            if (_perks.LevelOf(PerkIds.BurstSpread) > 0)
            {
                const float fireR = 4.5f;
                int id = --_strikeSerial;
                _view.GatherTargets(origin + Vector3.up, fireR, crowdOnly: false, _areaHits);
                foreach (var c in _areaHits)
                {
                    ApplyHit(c, id, 28f, origin, Flat(c.Point - origin), 4, false, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Blast, quiet: true, noFreeze: true);
                    FireIgnite(c.Target, c.Point);
                }
                _combatEvents.PublishFireCue(new FireCue(FireCueKind.Explosion, origin, default, fireR));
            }

            // 4) 聖印：聖印カードを 1 枚でも持っていれば、4 段目で周囲へ一斉に聖印を 2 つずつ刻む（灯印 Lv2 で 6.5m へ拡大）
            if (_perks.Build.CurrentValue.Count(PerkFamily.Purify) > 0)
            {
                float purifyR = _perks.LevelOf(PerkIds.PurifyInscription) >= 2 ? 6.5f : 5.0f;
                float now = Time.time;
                _view.GatherTargets(origin + Vector3.up, purifyR, crowdOnly: false, _areaHits);
                foreach (var c in _areaHits)
                {
                    if (c.Target == null) continue;
                    _purifyCands[c.Target] = c;
                    _purify.AddNormalHit(c.Target, now, 2); // 一斉に 2 印刻む
                }
                _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Wave, origin, purifyR));
            }
        }
    }
}

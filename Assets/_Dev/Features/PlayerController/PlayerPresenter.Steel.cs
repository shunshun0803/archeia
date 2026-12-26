using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「鋼（Steel）ビルド」の効果をまとめた部分（partial。祓いは Purify.cs、雷は Thunder.cs …と同じ並び）。
    ///
    /// 【役割分担】ガード漏れ・特殊ゲージ・パリィの受付・反射・体勢の割合は Perks/SteelLogic.cs（SteelRules）、返しの貯め（SteelShieldMemory）、
    /// 不動の構え（SteelSteadfastStance）は純粋クラス（テスト済み）、数値は PerkEffects。ここは「それを実際の被弾・当たり・見た目の合図（SteelCue）にする」だけ。
    ///
    /// 流れ（Docs/Perks.md 鋼＝ガードと返し）：
    ///   シールドチャージ（△ の特殊攻撃、Charge18）… 盾を構えて約 4m 突進（ルートモーション 0.75 倍）。突進の間の当たりは体勢を 3 倍削り、最後の打ち当てで吹き飛ばす。
    ///   不動の構え（△ 長押し、Charge19）… 構えて 1.5 秒の間、受けた攻撃を全部自動でパリィ（攻撃者はよろける）。数えた回数 × 20 が、最後の大反撃（盾の叩きつけ）の威力。
    ///   鉄壁 192 … ガードで受けた時の被ダメージを 2/1 割に（元は 8 割カット）し、受けた分の半分を特殊ゲージにする。
    ///   見切りの盾 193 … パリィの受付を 0.4/0.5 秒に。返しの刃 194 … 反撃（致命の反撃＝段 6）が 1.3/1.6 倍、周り 3m の雑魚にも同じ一撃。
    ///   盾の記憶 195 … ガードで受けるたびに返しを 1 つ貯め（最大 3）、次の □ が通常コンボ 3 段目の盾打ち（技あつかい＝大盾を崩す）から入る。段階 2 は返しを 1 つ残す。
    ///   揺るがぬ身 196 … ガード中の歩きが 1.3 倍、段階 2 はガード中ひるまない。
    ///   極み（鋼 4 枚以上）… パリィ（自動パリィも）のたびに周り 6m の衝撃波（雑魚は吹き飛ぶ・ボスと機騎士は体勢を最大の 15% 削る）。ガードで受けた分の 3 割を攻撃者へ返す。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly SteelShieldMemory _steelMemory = new SteelShieldMemory();
        readonly SteelSteadfastStance _steelStance = new SteelSteadfastStance();
        readonly List<BladeHitCandidate> _steelHits = new List<BladeHitCandidate>();
        int _steelBashSerialSeen;
        int _steelBashSwing = int.MinValue;   // 盾の記憶で出した盾打ちの振り（技あつかいにする）
        bool _steelStanceActive;              // 金剛領域（スキル番号 19）の最中か
        float _steelDomainUntil;              // 金剛領域の 3 秒間自動パリィ持続期限（移動・攻撃しながら自動パリィ！）
        int _steelStanceHits;                 // この領域で自動パリィした数
        float _steelWaveAt;                   // 極みの衝撃波の最短間隔
        float _steelParryCueAt;               // 自動パリィの演出の間引き
        int _steelRiposteSwing = int.MinValue;

        /// <summary>【計測・テスト】ガードで受けた回数・自動パリィの数・極みの衝撃波・反射の累計・不動の反撃の威力。</summary>
        public int SteelGuardedCount { get; private set; }
        public int SteelAutoParryCount => _steelStanceHits;
        public int SteelWaveCount { get; private set; }
        public float SteelReflected { get; private set; }
        public float SteelCounterDamage { get; private set; }
        public int SteelMemoryCount => _steelMemory.Count;

        /// <summary>鋼が働いているか：強化が有効で、鋼の特殊攻撃を選んでいる、または鋼のカードを持っている。</summary>
        bool SteelOn => _perks.Enabled && (_model.SpecialSet.Id == SpecialSets.SteelId || _perks.Build.CurrentValue.Count(PerkFamily.Steel) > 0);
        bool SteelMastery => SteelOn && PerkEffects.SteelMastery(_perks.Build.CurrentValue);

        // ---------------------------------------------------------------- 毎フレーム

        /// <summary>無双モードでの基本パリィ受付時間（秒）。0.15s ではシビアすぎたため 0.28s へ広げてパリィを気持ちよく決める。</summary>
        const float MusouBaseParryWindow = 0.28f;

        /// <summary>毎フレーム（TickPerks の最後）：Model の口へ段階を入れる・盾打ちの消費・不動の構えの後始末。</summary>
        void TickSteel()
        {
            float parryBonus = _perks.Enabled ? PerkEffects.ParryMasteryWindowBonus(_perks.LevelOf(PerkIds.ParryMastery)) : 0f;
            float baseParry = _musouCombat ? MusouBaseParryWindow + parryBonus : (parryBonus > 0f ? _view.GuardSettings.ParryWindowSeconds + parryBonus : 0f);
            if (!SteelOn)
            {
                _model.ParryWindowOverride = baseParry; _model.GuardSpeedScale = 1f; _model.ShieldBashArmed = false;
                if (_steelStanceActive) EndStance();
                _steelMemory.Clear();
                return;
            }
            int timing = _perks.LevelOf(PerkIds.SteelTiming);
            float perkParry = timing > 0 ? PerkEffects.SteelParryWindow(timing, _view.GuardSettings.ParryWindowSeconds) + parryBonus : 0f;
            _model.ParryWindowOverride = Mathf.Max(baseParry, perkParry);
            _model.GuardSpeedScale = PerkEffects.SteelGuardMoveScale(_perks.LevelOf(PerkIds.SteelResolve));

            // 蓄剛（旧・盾の記憶）：剛気が貯まっていれば次の □ は盾打ち＋周囲 5.5m 黄金衝撃波＋威力強化になる。
            int mem = _perks.LevelOf(PerkIds.SteelMemory);
            _model.ShieldBashArmed = mem > 0 && _steelMemory.Count > 0;
            if (_model.ShieldBashSerial != _steelBashSerialSeen)
            {
                _steelBashSerialSeen = _model.ShieldBashSerial;
                if (_steelMemory.TryShieldBash(mem))
                {
                    _steelBashSwing = _model.SwingId + ShieldSwingOffset; // 盾の判定の振り番号（ResolveBladeHits・ApplyHit が使う）
                    Vector3 origin = _view.CharacterPosition;
                    _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Bash, origin + _view.CharacterForward * 1.2f + Vector3.up));
                    _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, origin, PerkEffects.SteelRiposteRadius));
                    PerkBlast(PerkEffects.SteelRiposteRadius, 24f * PerkEffects.SteelMemoryDamageScale(mem), launch: true, SkillFxKind.Shockwave, 0.24f, HitShape.Blast);
                    NotifyPerkProc(PerkIds.SteelMemory, PerkFamily.Steel, "蓄剛", "盾打ち・黄金衝撃波");
                }
            }

            // 金剛領域（3 秒間の自動パリィ持続）：期限が切れたら演出を閉じる。
            if (_steelStanceActive && _model.SkillIndex.CurrentValue != SpecialSets.SteadfastSkillIndex && Time.time >= _steelDomainUntil)
                EndStance();
        }

        void EndStance()
        {
            _steelStanceActive = false;
            _steelStance.Cancel();
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.StanceEnd, _view.CharacterPosition));
        }

        // ---------------------------------------------------------------- きっかけ

        /// <summary>スキル（特殊攻撃）が始まった瞬間：金剛領域（8m 黄金大衝撃波＋3 秒自動パリィ領域）／金剛地割れ（前方扇 8m 地割れ衝撃波）。</summary>
        void SteelOnSkillStart(int skillIndex)
        {
            if (!_perks.Enabled) return;
            Vector3 pos = _view.CharacterPosition;
            Vector3 fwd = Flat(_view.CharacterForward);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; else fwd.Normalize();
            if (skillIndex == SpecialSets.SteadfastSkillIndex)
            {
                _steelStance.Cancel();
                _steelStance.Begin(Time.time);
                _steelStanceActive = true;
                _steelDomainUntil = Time.time + 3.0f; // 発動後 3 秒間は移動・攻撃しながらでも自動パリィ＆黄金反撃波！
                _steelStanceHits = 0;
                _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.StanceBegin, pos));
                // 発動と同時に周囲 8.0m へ黄金の大衝撃波（45 ダメ＋吹き飛ばし＋光柱）！
                _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, pos, 8.0f));
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, pos, fwd, 3.2f, 0f, 0f, 0.24f, false));
                PerkBlast(8.0f, 45f, launch: true, SkillFxKind.Shockwave, 0.38f, HitShape.Blast);
            }
            else if (skillIndex == SpecialSets.ShieldChargeSkillIndex)
            {
                // 金剛地割れ：前方扇状 8.0m（±55°）へ黄金の地割れ衝撃波で打ち上げ＆アーマー粉砕！
                _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Charge, pos));
                _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, pos + fwd * 3.0f, 8.0f));
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.SlashFan, pos + fwd * 1.0f, fwd, 8.0f, 0f, 0f, 0.28f, false));
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, pos + fwd * 2.5f, fwd, 6.0f, 0f, 0f, 0.26f, false));
                _view.GatherTargets(pos + Vector3.up, 8.0f, crowdOnly: false, _steelHits);
                int id = --_strikeSerial;
                for (int i = 0; i < _steelHits.Count; i++)
                {
                    var c = _steelHits[i];
                    Vector3 to = Flat(c.Point - pos);
                    if (to.sqrMagnitude > 0.04f && Vector3.Dot(fwd, to.normalized) < 0.55f) continue;
                    if (c.Target is IPoiseBreakable pb) pb.BreakPoiseRatio(0.15f);
                    ApplyHit(c, id, 42f, pos, to.sqrMagnitude > 0.04f ? to.normalized : fwd, 4, true, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Blast, special: true, quiet: true, noFreeze: true);
                }
            }
        }

        /// <summary>シールドチャージの当たりは体勢を 3 倍削る（ApplyHit の PoiseScale に掛ける）。</summary>
        float SteelPoiseScale() => _model.SkillIndex.CurrentValue == SpecialSets.ShieldChargeSkillIndex ? PerkEffects.ShieldChargePoiseScale : 1f;

        /// <summary>不動の構えの大反撃：威力を「自動パリィした数 × 20」に差し替える（構えて一度も受けなくても 1 回分は出す）。</summary>
        float SteelOverrideStrikeDamage(float damage)
        {
            if (_model.SkillIndex.CurrentValue != SpecialSets.SteadfastSkillIndex) return damage;
            _steelStanceActive = false; // 反撃が出た＝構えは終わり（これ以降の被弾は通常どおり無敵）
            float counter = Mathf.Max(1, _steelStanceHits) * PerkEffects.SteadfastDamagePerHit;
            SteelCounterDamage = counter;
            _steelStance.Cancel();
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.StanceEnd, _view.CharacterPosition));
            float r = PerkEffects.SteadfastCounterRadius * SkillRangeScale;
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, _view.CharacterPosition, r));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, _view.CharacterPosition, _view.CharacterForward, r, 0f, 0f, 0.38f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, _view.CharacterPosition, _view.CharacterForward, 3.0f, 0f, 0f, 0.2f, false));
            return counter;
        }

        // ---------------------------------------------------------------- 被弾（ReceiveHit が呼ぶ）

        /// <summary>金剛領域の自動パリィ持続中か（ReceiveHit が一番先に見る）。発動後 3 秒間は攻撃・移動しながらでも自動パリィ！</summary>
        bool SteelStanceActive => _steelStanceActive && (_model.SkillIndex.CurrentValue == SpecialSets.SteadfastSkillIndex || Time.time < _steelDomainUntil);

        /// <summary>
        /// 金剛領域で受けた一撃：全部自動でパリィ（ダメージ無し・攻撃者はよろける）＋周囲 7.0m へ黄金反撃波（32 ダメ）！
        /// </summary>
        bool SteelStanceAbsorb(in HitInfo hit)
        {
            _steelStance.TryAutoParry(Time.time);
            _steelStanceHits++;
            hit.Attacker?.OnParried(hit);
            if (Time.unscaledTime >= _steelParryCueAt)
            {
                _steelParryCueAt = Time.unscaledTime + 0.35f;
                _combatEvents.PublishPlayerParried(hit);
                // 領域中の自動パリィ反撃波：周囲 7.0m へ黄金衝撃波（32 ダメ＋吹き飛ばし）
                Vector3 origin = _view.CharacterPosition;
                _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, origin, 7.0f));
                PerkBlast(7.0f, 32f, launch: true, SkillFxKind.Shockwave, 0.24f, HitShape.Blast);
            }
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.GuardSpark, hit.Point != Vector3.zero ? hit.Point : _view.CharacterPosition + Vector3.up));
            SteelMasteryWave();
            return false;
        }

        /// <summary>蓄剛（195）：盾打ちの一撃に対する威力倍率（1.35 / 1.60 倍）。</summary>
        float SteelMemoryDamageMultiplier(int swingId) =>
            SteelOn && swingId == _steelBashSwing ? PerkEffects.SteelMemoryDamageScale(_perks.LevelOf(PerkIds.SteelMemory)) : 1f;

        /// <summary>通常のパリィが成功した：剛気を貯め、金剛「紙一重 / 鉄壁」または大共鳴なら黄金の衝撃波で周囲を吹き飛ばす。</summary>
        void SteelOnParried()
        {
            if (SteelOn)
            {
                int memLv = _perks.LevelOf(PerkIds.SteelMemory);
                if (memLv > 0)
                {
                    _steelMemory.OnGuard(memLv);
                    NotifyPerkProc(PerkIds.SteelMemory, PerkFamily.Steel, "蓄剛", $"剛気 ×{_steelMemory.Count}");
                }
            }
            if (SteelMastery)
            {
                SteelMasteryWave();
                return;
            }
            if (!SteelOn || Time.time < _steelWaveAt) return;
            if (_perks.LevelOf(PerkIds.SteelTiming) <= 0 && _perks.LevelOf(PerkIds.SteelWall) <= 0) return;
            _steelWaveAt = Time.time + 0.35f;
            Vector3 origin = _view.CharacterPosition;
            const float radius = 7.0f;
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, origin, radius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, radius, 0f, 0f, 0.28f, false));
            NotifyPerkProc(PerkIds.SteelTiming, PerkFamily.Steel, "金剛衝撃波", "パリィ反撃波");
            _view.GatherTargets(origin + Vector3.up, radius, crowdOnly: false, _steelHits);
            int id = --_strikeSerial;
            for (int i = 0; i < _steelHits.Count; i++)
            {
                var c = _steelHits[i];
                if (c.Target is IPoiseBreakable b) b.BreakPoiseRatio(0.08f);
                ApplyHit(c, id, 36f, origin, Flat(c.Point - origin), 4, true, false, false,
                         useRegistry: false, technique: true, shape: HitShape.Blast, quiet: true, noFreeze: true);
            }
        }

        /// <summary>
        /// 大共鳴の衝撃波：周り 6m へ。雑魚は吹き飛び（28 ダメージ）、ボスは体勢を最大の 15% 削る。0.4 秒に 1 回まで。
        /// 不動の構えの自動パリィのたびにも出る（大共鳴を持っている時）。
        /// </summary>
        void SteelMasteryWave()
        {
            if (!SteelMastery || Time.time < _steelWaveAt) return;
            _steelWaveAt = Time.time + 0.4f;
            SteelWaveCount++;
            Vector3 origin = _view.CharacterPosition;
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, origin, PerkEffects.SteelWaveRadius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, PerkEffects.SteelWaveRadius, 0f, 0f, 0.36f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, origin, _view.CharacterForward, 3.2f, 0f, 0f, 0.2f, false));
            _view.GatherTargets(origin + Vector3.up, PerkEffects.SteelWaveRadius, crowdOnly: false, _steelHits);
            for (int i = 0; i < _steelHits.Count; i++)
            {
                var c = _steelHits[i];
                if (c.Target is IPoiseBreakable b) b.BreakPoiseRatio(PerkEffects.SteelBossPoiseRatio);
                ApplyHit(c, --_strikeSerial, 48f, origin, Flat(c.Point - origin), 4, true, false, false, useRegistry: false, technique: true, shape: HitShape.Blast, quiet: true, noFreeze: true);
            }
        }

        /// <summary>ガードで受け止めた（Blocked の処理から呼ぶ）：特殊ゲージ・返しの貯め・反射・火花。</summary>
        void SteelOnGuarded(in HitInfo hit, float incoming)
        {
            if (!SteelOn) return;
            SteelGuardedCount++;
            int wall = _perks.LevelOf(PerkIds.SteelWall);
            float gauge = SteelRules.GuardGauge(incoming, wall);
            if (gauge > 0f) _resources.AddSpecial(gauge, _view.ResourceSettings);
            int memLv = _perks.LevelOf(PerkIds.SteelMemory);
            if (memLv > 0)
            {
                _steelMemory.OnGuard(memLv);
                NotifyPerkProc(PerkIds.SteelMemory, PerkFamily.Steel, "蓄剛", $"剛気 ×{_steelMemory.Count}");
            }
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.GuardSpark, hit.Point != Vector3.zero ? hit.Point : _view.CharacterPosition + _view.CharacterForward + Vector3.up));

            // 極み：受けた分の 3 割を攻撃者へ返す。
            float reflect = SteelRules.Reflect(incoming, SteelMastery);
            if (reflect > 0f && hit.Attacker is IHittable attacker)
            {
                SteelReflected += reflect;
                var cand = new BladeHitCandidate(attacker, hit.AttackerPosition + Vector3.up);
                ApplyHit(cand, --_strikeSerial, reflect, _view.CharacterPosition, Flat(hit.AttackerPosition - _view.CharacterPosition), 4, false, false, false,
                         useRegistry: false, technique: false, shape: HitShape.Shock, quiet: true, noFreeze: true, noReaction: true);
            }
        }

        /// <summary>鉄壁（192）：ガードで受けた時の被ダメージの割合（元の 1 - GuardDamageReduction か、2/1 割）。</summary>
        float SteelGuardTakenScale(float original)
        {
            if (!SteelOn) return original;
            int lv = _perks.LevelOf(PerkIds.SteelWall);
            return (lv > 0 ? PerkEffects.SteelGuardDamageScale(lv, original) : original) * ResonantGuardScale;
        }

        /// <summary>揺るがぬ身（196）段階 2：ガード中はひるまない。</summary>
        bool SteelNoFlinchWhileGuarding() =>
            SteelOn && _model.IsGuarding.CurrentValue && PerkEffects.SteelGuardNoFlinch(_perks.LevelOf(PerkIds.SteelResolve));

        // ---------------------------------------------------------------- 返しの刃（反撃）

        /// <summary>返しの刃（194）：反撃（段 6）の威力の倍率（ApplyHit が掛ける）。</summary>
        float SteelRiposteScale(int step) =>
            step == PlayerModel.RiposteStep && SteelOn ? PerkEffects.SteelRiposteScale(_perks.LevelOf(PerkIds.SteelRiposte)) : 1f;

        /// <summary>返しの刃：反撃の当たり区間が開いた最初のフレームに、周り 3m の雑魚（背後も）へ同じ一撃。1 振り 1 回。</summary>
        void SteelRiposteSplash(int step, int swingId, float damage, Vector3 attackerPos, Vector3 attackDir, HitShape shape)
        {
            if (step != PlayerModel.RiposteStep || !_model.IsHitActive || swingId == _steelRiposteSwing) return;
            if (!SteelOn || _perks.LevelOf(PerkIds.SteelRiposte) <= 0) return;
            _steelRiposteSwing = swingId;
            _combatEvents.PublishSteelCue(new SteelCue(SteelCueKind.Counter, attackerPos, PerkEffects.SteelRiposteRadius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, attackerPos, attackDir, PerkEffects.SteelRiposteRadius, 0f, 0f, 0.24f, false));
            _view.GatherTargets(attackerPos, PerkEffects.SteelRiposteRadius, crowdOnly: true, _steelHits);
            for (int i = 0; i < _steelHits.Count; i++)
                ApplyHit(_steelHits[i], swingId, damage, attackerPos, attackDir, step, true, true, false, shape: shape);
        }

        /// <summary>盾の記憶の盾打ちの振りか（技あつかいにして大盾を崩し、体勢を大きく削る）。</summary>
        bool SteelIsMemoryBash(int shieldSwingId) => shieldSwingId == _steelBashSwing;

        // ---------------------------------------------------------------- 計測・確認用

        /// <summary>【確認用】ガードで受けたのと同じ処理（特殊ゲージ・返しの貯め・反射）を、指定のダメージで起こす。</summary>
        public void DebugSteelGuarded(float incoming, IHittable attacker = null)
        {
            var hit = new HitInfo { Damage = incoming, Point = _view.CharacterPosition + _view.CharacterForward + Vector3.up, AttackerPosition = _view.CharacterPosition + _view.CharacterForward * 2f };
            SteelOnGuarded(hit, incoming);
        }

        /// <summary>【確認用】パリィ成功の処理（極みの衝撃波）。</summary>
        public void DebugSteelParried() => SteelOnParried();

        /// <summary>【確認用】不動の構えの最中の被弾を直接流す（攻撃者なし）。</summary>
        public bool DebugSteelStanceAbsorb(float damage = 10f) =>
            SteelStanceActive && SteelStanceAbsorb(new HitInfo { Damage = damage, AttackerPosition = _view.CharacterPosition + _view.CharacterForward * 2f });
    }
}

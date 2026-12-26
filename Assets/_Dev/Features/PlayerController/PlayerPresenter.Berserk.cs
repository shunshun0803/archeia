using R3;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「狂戦士（Berserk）ビルド」の効果をまとめた部分（partial。天空は Perks.cs、残光は Afterglow.cs、氷は Frost.cs、灯の精は Wisp.cs）。
    ///
    /// 【役割分担】曲線（背水）・HP コスト・回復の上限・怒りの窓・痛みの力・極みのスローの「決まり」は Perks/BerserkLogic.cs の純粋クラス
    ///   （テスト済み）、数値の表は PerkEffects。ここは「それを実際の HP・被弾・ダメージ・時間にする」だけ。
    ///   見た目（赤い煙・目の光・赤い剣閃）は BuildVisuals が系統色で出す（極みの目は Update、赤い煙は AuraStyle の Berserk）。
    ///
    /// 流れ（Docs/Perks.md §2〜§4）：
    ///   背水 … 狂戦士の特殊攻撃を選んでいる／背水の構えを持っている間、HP が 50% を切ると攻撃力・攻撃の速さが直線で上がる（10% で +40%／+20%、構えで 1.5/2 倍）。
    ///        攻撃力は ApplyHit の Damage の掛け算（BerserkDamageScale）、速さは TickPerks の SetAttackSpeedScale に掛ける（BerserkSpeedScale）。
    ///   ブラッドラッシュ（C12） … 始まった瞬間に最大 HP の 5% を払う（HP 1 未満にならない）。当たりは 2 倍（技データの合計を BloodRushDamageScale 倍）。
    ///   ラストフューリー（C13） … 当たった敵 1 体ごとに最大 HP の 3% 回復（1 回 30% まで）。最中は無敵（スキル中の共通規則）。
    ///   血の渇き … 雑魚を倒すと最大 HP の 1.5% / 3% 回復。怒り … 被弾で特殊ゲージ +20/+35、段階 2 は被弾の後 2 秒 攻撃 1.3 倍。
    ///   痛みの力 … HP が 50%/70% 以下の間、被弾でひるまない（ReceiveHit の Hit の分岐）。
    ///   極み … HP 25% 以下で世界の時間を 0.85 倍に。プレイヤーだけ等速に感じるよう、Animator と動きの dt を 1/0.85 で補う
    ///        （ヒットストップなどでより遅い間は触らない＝小さい方を取る。条件が外れる・死ぬ・破棄で自分が書いた値なら 1 に戻す）。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly RageState _rage = new RageState();
        readonly FuryHealBudget _furyBudget = new FuryHealBudget();
        readonly BerserkSlowMotion _berserkSlow = new BerserkSlowMotion();

        bool _berserkInit;
        int _berserkKillBlastCounter;
        float _berserkBlastCooldownUntil;
        float _berserkSpeedScale = 1f;   // 背水による攻撃の速さの倍率（TickBerserk が毎フレーム更新。TickPerks が SetAttackSpeedScale に掛ける）
        float _berserkTimeComp = 1f;     // 極みのスロー中の補正（1/0.85）。Tick の dt に掛けて等速に感じさせる

        /// <summary>【計測・テスト】ブラッドラッシュで払った HP・ラストフューリーで戻した HP・血の渇きで戻した HP の累計。</summary>
        public float BerserkPaidHp { get; private set; }
        public float BerserkFuryHealed { get; private set; }
        public float BerserkKillHealed { get; private set; }
        /// <summary>【計測】極みのスローが今かかっているか。</summary>
        public bool BerserkSlowActive => _berserkSlow.Applied;

        float HpRatio
        {
            get
            {
                float max = _view.DamageSettings.MaxHp;
                return max > 0f ? Mathf.Clamp01(_health.Hp.CurrentValue / max) : 1f;
            }
        }

        bool BerserkDesperationOn => _perks.Enabled
            && PerkEffects.BerserkDesperationActive(_perks.CurrentSpecialSetId, _perks.LevelOf(PerkIds.LastStand));

        /// <summary>背水・怒り・ブラッドラッシュの合成した攻撃力の倍率（ApplyHit の Damage に掛ける）。強化が無効なシーンでは常に 1。</summary>
        float BerserkDamageScale()
        {
            if (!_perks.Enabled) return 1f;
            float s = BerserkCurve.DamageScale(HpRatio, _perks.LevelOf(PerkIds.LastStand), BerserkDesperationOn);
            s *= _rage.DamageScale(_perks.LevelOf(PerkIds.Rage), Time.time);
            // ブラッドラッシュ自身の一撃は 2 倍（技データはビルド共通の基準値のまま、ここで倍率を掛ける）。
            if (_model.SkillIndex.CurrentValue == SpecialSets.BloodRushSkillIndex) s *= BerserkCost.BloodRushDamageScale;
            return s;
        }

        // ---------------------------------------------------------------- 毎フレーム

        /// <summary>毎フレーム（TickPerks の頭）：背水の速さ・極みのスロー（と補正）・血の渇きの購読。</summary>
        void TickBerserk()
        {
            if (!_berserkInit)
            {
                _berserkInit = true;
                // 血の渇き：雑魚を倒すたびに最大 HP の割合を回復（生きている間だけ）。
                _combatEvents.EnemyDefeated.Subscribe(_ =>
                {
                    int lv = _perks.LevelOf(PerkIds.BloodThirst);
                    if (lv <= 0 || !_perks.Enabled || _health.IsDead.CurrentValue) return;
                    float amount = _view.DamageSettings.MaxHp * PerkEffects.BloodThirstHealRatio(lv);
                    float before = _health.Hp.CurrentValue;
                    _health.Heal(amount, _view.DamageSettings);
                    BerserkKillHealed += Mathf.Max(0f, _health.Hp.CurrentValue - before);
                    // 修羅「紅の渇き」：雑魚を 3 体倒すごとに周囲 4.8m へ紅の血嵐（衝撃波）を放つ。
                    if (++_berserkKillBlastCounter >= 3)
                    {
                        _berserkKillBlastCounter = 0;
                        BerserkBloodStorm();
                    }
                }).AddTo(_disposables);
            }

            // 背水の攻撃の速さ（強化が無効・背水が働いていなければ 1）。
            _berserkSpeedScale = _perks.Enabled
                ? BerserkCurve.SpeedScale(HpRatio, _perks.LevelOf(PerkIds.LastStand), BerserkDesperationOn)
                : 1f;

            // 特殊の心得（共通）：特殊ゲージの溜まり 1.3 倍／3 本まで。持っていなければ 1・0 に戻す（強化が無効なシーンも）。
            int mastery = _perks.Enabled ? _perks.LevelOf(PerkIds.SpecialMastery) : 0;
            _resources.SpecialGainScale = PerkEffects.SpecialGainScale(mastery) * FireSpecialGainScale(); // 炎：火の勢い（燃えている敵がいる間 ×1.3/1.6）
            _resources.ExtraSpecialBars = PerkEffects.SpecialExtraBars(mastery);

            // 極み：HP 25% 以下で世界が 0.85 倍。timeScale は共有の値なので BerserkSlowMotion が「自分が書いた値か」を覚えて取り合いを避ける。
            bool masteryOn = _perks.Enabled && PerkEffects.BerserkMastery(_perks.Build.CurrentValue);
            bool wanted = BerserkSlowMotion.Wanted(masteryOn, HpRatio, _health.IsDead.CurrentValue);
            float ts = Time.timeScale;
            float next = _berserkSlow.Resolve(wanted, ts);
            if (!Mathf.Approximately(next, ts)) Time.timeScale = next;
            float comp = BerserkSlowMotion.Compensation(_berserkSlow.Applied, next);
            if (!Mathf.Approximately(comp, _berserkTimeComp))
            {
                _berserkTimeComp = comp;
                _view.SetWorldTimeCompensation(comp); // アニメを 1/0.85 倍＝0.85 倍の世界でも等速
            }
        }

        // ---------------------------------------------------------------- きっかけ

        /// <summary>スキル（特殊攻撃）が始まった瞬間：ブラッドラッシュは HP を払い、ラストフューリーは回復の予算を満タンにする。</summary>
        void BerserkOnSkillStart(int skillIndex)
        {
            if (skillIndex == SpecialSets.BloodRushSkillIndex)
            {
                float cost = BerserkCost.Payment(_health.Hp.CurrentValue, _view.DamageSettings.MaxHp);
                BerserkPaidHp += _health.Spend(cost, BerserkCost.HpFloor);
                BerserkBloodStorm();
            }
            else if (skillIndex == SpecialSets.LastFurySkillIndex)
            {
                _furyBudget.Begin();
                BerserkBloodStorm();
            }
        }

        /// <summary>まともに被弾した（HP が減った）：怒り（特殊ゲージ・攻撃 1.3 倍の窓）。</summary>
        void BerserkOnDamaged()
        {
            if (!_perks.Enabled) return;
            int lv = _perks.LevelOf(PerkIds.Rage);
            if (lv <= 0) return;
            _resources.AddSpecial(RageState.GaugeGain(lv), _view.ResourceSettings);
            _rage.OnDamaged(lv, Time.time);
            // 修羅「激昂」：被弾時に周囲 4.8m へ紅の血嵐（衝撃波）を放って反撃する。
            BerserkBloodStorm();
        }

        /// <summary>修羅の血嵐：周囲 5.8m へ深紅の衝撃波＋360°斬撃波＋紅柱（22 ダメージ＋吹き飛ばし）。炎エフェクトは使わない。0.55 秒に 1 回まで。</summary>
        void BerserkBloodStorm()
        {
            if (Time.time < _berserkBlastCooldownUntil || _health.IsDead.CurrentValue) return;
            _berserkBlastCooldownUntil = Time.time + 0.55f;
            Vector3 origin = _view.CharacterPosition;
            Vector3 fwd = _view.CharacterForward;
            const float radius = 5.8f;
            PerkBlast(radius, 22f, launch: true, SkillFxKind.Shockwave, 0.30f, HitShape.Blast);
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Spin, origin, fwd, radius, 0f, 0f, 0.25f, true));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, origin, fwd, 2.8f, 0f, 0f, 0.20f, false));
            NotifyPerkProc(PerkIds.BloodThirst, PerkFamily.Berserk, "修羅の血嵐", "深紅の衝撃波");
        }

        /// <summary>痛みの力：今の HP の割合でひるまないか（被弾でダメージを引いた後の HP で判定）。</summary>
        bool BerserkNoFlinch() => _perks.Enabled && PainPower.NoFlinch(_perks.LevelOf(PerkIds.PainPower), HpRatio);

        /// <summary>攻撃が 1 体に当たった（ApplyHit が受理された時）：ラストフューリーの最中なら最大 HP の 3% を戻す（1 回 30% まで）。</summary>
        void BerserkOnHitAccepted()
        {
            if (_model.SkillIndex.CurrentValue != SpecialSets.LastFurySkillIndex || _health.IsDead.CurrentValue) return;
            float ratio = _furyBudget.OnHit();
            if (ratio <= 0f) return;
            float before = _health.Hp.CurrentValue;
            _health.Heal(_view.DamageSettings.MaxHp * ratio, _view.DamageSettings);
            BerserkFuryHealed += Mathf.Max(0f, _health.Hp.CurrentValue - before);
        }

        /// <summary>破棄・プレイ終了：自分が書いた timeScale ならスローを残さない。</summary>
        void BerserkShutdown()
        {
            float next = _berserkSlow.Shutdown(Time.timeScale);
            if (!Mathf.Approximately(next, Time.timeScale)) Time.timeScale = next;
            _berserkTimeComp = 1f;
        }
    }
}

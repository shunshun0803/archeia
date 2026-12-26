using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 狂戦士（Berserk）ビルドの単体テスト：背水の曲線・ブラッドラッシュの HP コストの床・ラストフューリーの回復の上限・怒りの窓・
    /// 痛みの力のしきい値・特殊の心得（本数と溜まり）・極みのスローの条件と取り合い（ヒットストップとの最小・復帰）・特殊攻撃の組と C12/C13 の枠。
    /// 実際の当たり・時間・見た目（PlayerPresenter.Berserk / BuildVisuals）は Play で確かめる。
    /// </summary>
    public class BerserkTests
    {
        // ---------------------------------------------------------------- 背水の曲線

        [Test]
        public void Desperation_Curve_ZeroAtHalf_MaxAtTenPercent_Linear()
        {
            Assert.AreEqual(0f, BerserkCurve.Intensity(1f), 1e-5f);
            Assert.AreEqual(0f, BerserkCurve.Intensity(0.5f), 1e-5f, "50% ちょうどは 0");
            Assert.AreEqual(0.5f, BerserkCurve.Intensity(0.3f), 1e-5f, "30%＝真ん中");
            Assert.AreEqual(1f, BerserkCurve.Intensity(0.1f), 1e-5f, "10% で最大");
            Assert.AreEqual(1f, BerserkCurve.Intensity(0.02f), 1e-5f, "10% 以下は最大のまま");
            // 直線＝等間隔の HP で等間隔に増える。
            float d1 = BerserkCurve.Intensity(0.4f) - BerserkCurve.Intensity(0.5f);
            float d2 = BerserkCurve.Intensity(0.3f) - BerserkCurve.Intensity(0.4f);
            Assert.AreEqual(d1, d2, 1e-5f);
        }

        [Test]
        public void Desperation_DamageAndSpeed_MaxIsPlus40AndPlus20_StanceMultiplies()
        {
            Assert.AreEqual(1.4f, BerserkCurve.DamageScale(0.1f, 0, true), 1e-5f);
            Assert.AreEqual(1.2f, BerserkCurve.SpeedScale(0.1f, 0, true), 1e-5f);
            Assert.AreEqual(1.2f, BerserkCurve.DamageScale(0.3f, 0, true), 1e-5f, "中間は半分");
            Assert.AreEqual(1.1f, BerserkCurve.SpeedScale(0.3f, 0, true), 1e-5f);
            Assert.AreEqual(1f, BerserkCurve.DamageScale(0.6f, 0, true), 1e-5f, "HP 50% より上は変わらない");
            // 背水の構え：上がり幅が 1.5 倍・2 倍。
            Assert.AreEqual(1f + 0.4f * 1.5f, BerserkCurve.DamageScale(0.1f, 1, true), 1e-5f);
            Assert.AreEqual(1f + 0.4f * 2f, BerserkCurve.DamageScale(0.1f, 2, true), 1e-5f);
            Assert.AreEqual(1f + 0.2f * 2f, BerserkCurve.SpeedScale(0.1f, 2, true), 1e-5f);
            Assert.AreEqual(1f, BerserkCurve.DamageScale(0.1f, 2, false), 1e-5f, "背水が働いていなければ 1");
            Assert.AreEqual(1f, BerserkCurve.SpeedScale(0.1f, 2, false), 1e-5f);
        }

        [Test]
        public void Desperation_ActiveWithBerserkSetOrStanceCard()
        {
            Assert.IsTrue(PerkEffects.BerserkDesperationActive("berserk", 0), "狂戦士の特殊攻撃で働く");
            Assert.IsTrue(PerkEffects.BerserkDesperationActive("", 1), "背水の構えだけでも働く");
            Assert.IsTrue(PerkEffects.BerserkDesperationActive("wisp", 2));
            Assert.IsFalse(PerkEffects.BerserkDesperationActive("wisp", 0));
            Assert.IsFalse(PerkEffects.BerserkDesperationActive("", 0));
        }

        // ---------------------------------------------------------------- ブラッドラッシュの HP コスト

        [Test]
        public void BloodRush_CostIsFivePercent_NeverBelowOneHp()
        {
            Assert.AreEqual(5f, BerserkCost.Payment(100f, 100f), 1e-5f, "最大 HP の 5%");
            Assert.AreEqual(10f, BerserkCost.Payment(200f, 200f), 1e-5f);
            Assert.AreEqual(5f, BerserkCost.Payment(50f, 100f), 1e-5f);
            Assert.AreEqual(2f, BerserkCost.Payment(3f, 100f), 1e-5f, "HP 3 なら 2 までしか払えない（残り 1）");
            Assert.AreEqual(0f, BerserkCost.Payment(1f, 100f), 1e-5f, "HP 1 なら何も払わない");
            Assert.AreEqual(0f, BerserkCost.Payment(0.5f, 100f), 1e-5f);
            Assert.AreEqual(2.1f, BerserkCost.BloodRushDamageScale, 1e-5f);
        }

        [Test]
        public void HealthSpend_FloorKeepsOneHp_AndDoesNotKillOrEndure()
        {
            var h = new PlayerHealthModel();
            var s = PlayerDamageSettings.Default;
            h.Reset(s);
            float paid = h.Spend(s.MaxHp * 0.05f, 1f);
            Assert.AreEqual(s.MaxHp * 0.05f, paid, 1e-3f);
            Assert.AreEqual(s.MaxHp * 0.95f, h.Hp.CurrentValue, 1e-3f);
            // 大量に払っても 1 で止まる。死なない。
            float paid2 = h.Spend(99999f, 1f);
            Assert.AreEqual(1f, h.Hp.CurrentValue, 1e-5f);
            Assert.IsFalse(h.IsDead.CurrentValue, "コストでは死なない");
            Assert.AreEqual(s.MaxHp * 0.95f - 1f, paid2, 1e-2f);
            Assert.AreEqual(0f, h.Spend(5f, 1f), 1e-5f, "既に床なら払わない");
            h.Dispose();
        }

        // ---------------------------------------------------------------- ラストフューリーの回復の上限

        [Test]
        public void LastFury_HealIsThreePercentPerHit_CappedAtThirty()
        {
            var b = new FuryHealBudget();
            b.Begin();
            Assert.AreEqual(0.03f, b.OnHit(), 1e-6f, "1 体ごとに 3%");
            float total = 0.03f;
            for (int i = 0; i < 9; i++) total += b.OnHit();
            Assert.AreEqual(0.30f, total, 1e-5f, "10 体で 30%");
            Assert.AreEqual(0f, b.OnHit(), 1e-6f, "上限に届いたら戻らない");
            Assert.AreEqual(0.30f, b.HealedRatio, 1e-5f);
            b.Begin();
            Assert.AreEqual(0.03f, b.OnHit(), 1e-6f, "次の技で予算が戻る");
        }

        [Test]
        public void LastFury_TenthHitIsExactlyThree_ThenNothing()
        {
            var b = new FuryHealBudget();
            b.Begin();
            for (int i = 0; i < 9; i++) b.OnHit(); // 27%
            Assert.AreEqual(0.03f, b.OnHit(), 1e-5f, "10 体目はちょうど 3%");
            Assert.AreEqual(0f, b.OnHit(), 1e-5f);
        }

        // ---------------------------------------------------------------- 怒りの窓

        [Test]
        public void Rage_GaugeAndWindow_Lv1GaugeOnly_Lv2WindowTwoSeconds()
        {
            Assert.AreEqual(0f, RageState.GaugeGain(0));
            Assert.AreEqual(20f, RageState.GaugeGain(1));
            Assert.AreEqual(35f, RageState.GaugeGain(2));

            var r = new RageState();
            r.OnDamaged(1, 10f);
            Assert.AreEqual(1f, r.DamageScale(1, 10.5f), 1e-5f, "段階 1 は窓なし");
            r.OnDamaged(2, 10f);
            Assert.AreEqual(1.3f, r.DamageScale(2, 10f), 1e-5f, "被弾の直後は 1.3 倍");
            Assert.AreEqual(1.3f, r.DamageScale(2, 11.99f), 1e-5f, "2 秒未満は 1.3 倍");
            Assert.AreEqual(1f, r.DamageScale(2, 12.01f), 1e-5f, "2 秒を過ぎたら戻る");
            r.OnDamaged(2, 11f); // 被弾し直すと延びる
            Assert.AreEqual(1.3f, r.DamageScale(2, 12.5f), 1e-5f);
            r.Reset();
            Assert.AreEqual(1f, r.DamageScale(2, 11.5f), 1e-5f);
        }

        // ---------------------------------------------------------------- 痛みの力

        [Test]
        public void PainPower_NoFlinchAtOrBelowThreshold()
        {
            Assert.IsFalse(PainPower.NoFlinch(0, 0.1f), "持っていなければひるむ");
            Assert.IsTrue(PainPower.NoFlinch(1, 0.5f), "段階 1：50% ちょうどはひるまない");
            Assert.IsTrue(PainPower.NoFlinch(1, 0.3f));
            Assert.IsFalse(PainPower.NoFlinch(1, 0.51f));
            Assert.IsFalse(PainPower.NoFlinch(1, 0.7f), "段階 1 は 70% ではひるむ");
            Assert.IsTrue(PainPower.NoFlinch(2, 0.7f), "段階 2：70% 以下");
            Assert.IsFalse(PainPower.NoFlinch(2, 0.71f));
        }

        // ---------------------------------------------------------------- 血の渇き

        [Test]
        public void BloodThirst_HealRatioByLevel()
        {
            Assert.AreEqual(0f, PerkEffects.BloodThirstHealRatio(0));
            Assert.AreEqual(0.015f, PerkEffects.BloodThirstHealRatio(1), 1e-6f);
            Assert.AreEqual(0.03f, PerkEffects.BloodThirstHealRatio(2), 1e-6f);
        }

        // ---------------------------------------------------------------- 特殊の心得（共通）

        [Test]
        public void SpecialMastery_GainAndBars_Lv1Gain_Lv2ThreeBars()
        {
            Assert.AreEqual(1f, PerkEffects.SpecialGainScale(0));
            Assert.AreEqual(1.3f, PerkEffects.SpecialGainScale(1), 1e-5f);
            Assert.AreEqual(1.3f, PerkEffects.SpecialGainScale(2), 1e-5f, "段階 2 も溜まりは 1.3 倍のまま");
            Assert.AreEqual(0, PerkEffects.SpecialExtraBars(0));
            Assert.AreEqual(0, PerkEffects.SpecialExtraBars(1));
            Assert.AreEqual(1, PerkEffects.SpecialExtraBars(2));

            // 既存の口に流し込んで、3 本・1.3 倍が実際に効くか。
            var r = new PlayerResourceModel
            {
                SpecialGainScale = PerkEffects.SpecialGainScale(2),
                ExtraSpecialBars = PerkEffects.SpecialExtraBars(2),
            };
            var s = PlayerResourceSettings.Default;
            r.Reset(s);
            Assert.AreEqual(3, r.SpecialMaxBarCount(s));
            r.AddSpecial(100f / TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale, s); // 難度調整の倍率を割り戻す
            Assert.AreEqual(130f, r.Special.CurrentValue, 1e-3f);
            for (int i = 0; i < 50; i++) r.AddSpecial(30f, s);
            Assert.AreEqual(300f, r.Special.CurrentValue, 1e-3f, "3 本で止まる");
            Assert.AreEqual(3, r.SpecialBars(s));
            r.Dispose();
        }

        [Test]
        public void BladeGlow_HandlesThreeBars()
        {
            Assert.AreEqual(3, SpecialBladeGlow.MaxShownBars);
            Assert.AreEqual(0f, SpecialBladeGlow.Level(0f), 1e-5f);
            Assert.AreEqual(0.4f, SpecialBladeGlow.Level(1f), 1e-5f);
            Assert.AreEqual(1f, SpecialBladeGlow.Level(2f), 1e-5f);
            Assert.AreEqual(1f, SpecialBladeGlow.Level(3f), 1e-5f, "3 本目は level を超えず、extra で足す");
        }

        // ---------------------------------------------------------------- 極みのスロー

        [Test]
        public void Mastery_Wanted_OnlyAtOrBelow25Percent_WhenAliveWithMastery()
        {
            Assert.IsTrue(BerserkSlowMotion.Wanted(true, 0.25f, false), "25% ちょうどは入る");
            Assert.IsTrue(BerserkSlowMotion.Wanted(true, 0.1f, false));
            Assert.IsFalse(BerserkSlowMotion.Wanted(true, 0.26f, false));
            Assert.IsFalse(BerserkSlowMotion.Wanted(false, 0.1f, false), "極みが無ければ入らない");
            Assert.IsFalse(BerserkSlowMotion.Wanted(true, 0.1f, true), "死んだら戻す");
        }

        [Test]
        public void Mastery_NeedsFourBerserkCards()
        {
            var four = BuildStates.Compute(new[] { PerkFamily.Berserk, PerkFamily.Berserk, PerkFamily.Berserk, PerkFamily.Berserk }, new[] { PerkFamily.Berserk });
            var three = BuildStates.Compute(new[] { PerkFamily.Berserk, PerkFamily.Berserk, PerkFamily.Berserk }, new[] { PerkFamily.Berserk });
            Assert.IsTrue(PerkEffects.BerserkMastery(four));
            Assert.IsFalse(PerkEffects.BerserkMastery(three));
            Assert.IsFalse(PerkEffects.BerserkMastery(null));
        }

        [Test]
        public void Mastery_SlowApplies085_AndRestoresToOneWhenConditionEnds()
        {
            var m = new BerserkSlowMotion();
            float ts = 1f;
            ts = m.Resolve(true, ts);
            Assert.AreEqual(0.85f, ts, 1e-5f);
            Assert.IsTrue(m.Applied);
            ts = m.Resolve(true, ts);
            Assert.AreEqual(0.85f, ts, 1e-5f, "維持");
            ts = m.Resolve(false, ts); // HP が上がった
            Assert.AreEqual(1f, ts, 1e-5f, "戻す");
            Assert.IsFalse(m.Applied);
            ts = m.Resolve(false, ts);
            Assert.AreEqual(1f, ts, 1e-5f, "戻した後は触らない");
        }

        [Test]
        public void Mastery_TakesMinimumWithHitStop_AndReappliesAfterHitStopEnds()
        {
            var m = new BerserkSlowMotion();
            float ts = m.Resolve(true, 1f);
            Assert.AreEqual(0.85f, ts, 1e-5f);
            // ヒットストップが 0.05 に下げた：自分は触らない（小さい方）。
            ts = m.Resolve(true, 0.05f);
            Assert.AreEqual(0.05f, ts, 1e-5f, "より遅い間は触らない");
            Assert.IsTrue(m.Applied);
            // ヒットストップが 1 に戻した：すぐ 0.85 を書き直す。
            ts = m.Resolve(true, 1f);
            Assert.AreEqual(0.85f, ts, 1e-5f);
            // ポーズ（0）の間は触らない。
            ts = m.Resolve(true, 0f);
            Assert.AreEqual(0f, ts, 1e-5f);
        }

        [Test]
        public void Mastery_ConditionEndsDuringHitStop_DoesNotOverwriteOthers_AndDeathRestores()
        {
            var m = new BerserkSlowMotion();
            m.Resolve(true, 1f);
            // ヒットストップ中に HP が上がった：他人の値（0.05）には触らず、自分の印だけ外す。
            float ts = m.Resolve(false, 0.05f);
            Assert.AreEqual(0.05f, ts, 1e-5f);
            Assert.IsFalse(m.Applied);
            // 死亡：自分が書いた値なら 1 に戻る。
            var m2 = new BerserkSlowMotion();
            float t2 = m2.Resolve(true, 1f);
            t2 = m2.Resolve(BerserkSlowMotion.Wanted(true, 0.1f, true), t2);
            Assert.AreEqual(1f, t2, 1e-5f);
        }

        [Test]
        public void Mastery_Compensation_OnlyWhileOurSlowIsTheValue()
        {
            Assert.AreEqual(1f / 0.85f, BerserkSlowMotion.Compensation(true, 0.85f), 1e-4f);
            Assert.AreEqual(1f, BerserkSlowMotion.Compensation(true, 0.05f), 1e-5f, "ヒットストップ中は補正しない");
            Assert.AreEqual(1f, BerserkSlowMotion.Compensation(false, 0.85f), 1e-5f, "自分が書いた値でなければ補正しない");
            Assert.AreEqual(1f, BerserkSlowMotion.Compensation(true, 1f), 1e-5f);
            // 世界 0.85 × 補正 1/0.85 ＝ 等速。
            Assert.AreEqual(1f, 0.85f * BerserkSlowMotion.Compensation(true, 0.85f), 1e-4f);
        }

        [Test]
        public void Mastery_Shutdown_RestoresOnlyOurValue()
        {
            var m = new BerserkSlowMotion();
            float ts = m.Resolve(true, 1f);
            Assert.AreEqual(1f, m.Shutdown(ts), 1e-5f, "破棄で戻す");
            Assert.IsFalse(m.Applied);
            var m2 = new BerserkSlowMotion();
            m2.Resolve(true, 1f);
            Assert.AreEqual(0.3f, m2.Shutdown(0.3f), 1e-5f, "他人が書き換えていたら触らない");
        }

        // ---------------------------------------------------------------- 特殊攻撃の組・枠・技名・カード

        [Test]
        public void SpecialSet_Berserk_IsRealWithC12C13Slots()
        {
            var set = SpecialSets.Berserk;
            Assert.IsTrue(set.Implemented);
            Assert.AreEqual("berserk", set.Id);
            Assert.AreEqual("ブラッドラッシュ", set.Special.Name);
            Assert.AreEqual("ラストフューリー", set.Ex.Name);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 12, set.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 13, set.Ex.SkillIndex);
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.LastFurySkillIndex));
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.BloodRushSkillIndex) && PlayerModel.IsChargeIndex(SpecialSets.LastFurySkillIndex));
            Assert.IsFalse(PlayerModel.IsChargeIndex(PlayerModel.ChargeIndexBase + PlayerModel.ChargeCount + 1), "枠は ChargeCount まで（14・15 雷、16・17 炎、18・19 鋼の特殊攻撃）");
            Assert.IsTrue(set.OwnsSkill(SpecialSets.BloodRushSkillIndex));
            Assert.IsTrue(set.OwnsSkill(SpecialSets.LastFurySkillIndex));
            Assert.AreSame(set, SpecialSets.Find("berserk"));
        }

        [Test]
        public void MoveNames_BerserkSkillsHaveKatakanaNames()
        {
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.BloodRushSkillIndex, out string n1, out _));
            Assert.AreEqual("ブラッドラッシュ", n1);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.LastFurySkillIndex, out string n2, out _));
            Assert.AreEqual("ラストフューリー", n2);
        }

        [Test]
        public void Moveset_BerserkStrikes_AtMeasuredSwordPeaks()
        {
            var moveset = PlayerSkillMoveset.CreateDefault();
            var rush = moveset.Get(SpecialSets.BloodRushSkillIndex);
            var fury = moveset.Get(SpecialSets.LastFurySkillIndex);
            Assert.AreEqual(2, rush.Length, "回転の走り出しと振り抜き");
            Assert.AreEqual(0.37f, rush[0].Time, 1e-4f);
            Assert.AreEqual(0.41f, rush[1].Time, 1e-4f);
            Assert.IsTrue(rush[1].Launch, "振り抜きは吹き飛ばし");
            Assert.AreEqual(3, fury.Length, "離陸の回転・着地の斬り・着地の回転斬り");
            Assert.AreEqual(0.38f, fury[0].Time, 1e-4f);
            Assert.AreEqual(0.585f, fury[2].Time, 1e-4f);
            Assert.IsTrue(fury[2].Launch);
        }

        [Test]
        public void ChargeEndPoint_BerserkSlots_ReturnControlAfterLastStrike()
        {
            Assert.AreEqual(0.72f, PlayerModel.ChargeEndPoint(SpecialSets.BloodRushSkillIndex, 0.85f), 1e-4f);
            Assert.AreEqual(0.72f, PlayerModel.ChargeEndPoint(SpecialSets.LastFurySkillIndex, 0.85f), 1e-4f);
            Assert.Greater(0.72f, 0.585f);
            Assert.Greater(0.72f, 0.41f);
        }

        [Test]
        public void Catalog_BerserkCards_AreImplemented_AndAllCardsImplemented()
        {
            var list = PerkCatalog.Build();
            foreach (int id in new[] { PerkIds.BerserkSet, PerkIds.BloodThirst, PerkIds.Tenacity, PerkIds.Rage, PerkIds.PainPower, PerkIds.LastStand })
            {
                var p = list.Find(x => x.Id == id);
                Assert.IsNotNull(p, "card " + id);
                Assert.AreEqual(PerkFamily.Berserk, p.Family);
                Assert.IsTrue(p.Implemented, p.Name);
            }
            Assert.AreEqual("熟練", list.Find(x => x.Id == PerkIds.SpecialMastery).Name);
            Assert.IsTrue(list.Find(x => x.Id == PerkIds.SpecialMastery).Implemented);
            Assert.AreEqual(82, list.Count);
            var notImplemented = list.FindAll(x => !x.Implemented && x.Id != PerkIds.SpareEstus); // 予備の回復薬は 12-06 に外した（出さない）
            Assert.AreEqual(0, notImplemented.Count, "予備の回復薬のほか 68 枚は実装済み：" + string.Join(",", notImplemented.ConvertAll(x => x.Name)));
        }
    }
}

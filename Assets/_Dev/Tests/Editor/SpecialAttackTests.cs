using NUnit.Framework;
using R3;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// △ の特殊攻撃（押す）／強化特殊攻撃（0.25 秒長押し）の単体テスト：押す・長押しの判別、特殊ゲージ（溜まる量・上限・消費・ゲージが無い時の長押し）、
    /// コンボ中に押した特殊攻撃が次の段へつなぐ所まで待つこと、特殊攻撃の組の既定値。
    /// </summary>
    public class SpecialAttackTests
    {
        const float Dt = 0.05f;

        // ---------------------------------------------------------------- 押す／長押しの判別

        [Test]
        public void Tap_FiresSpecialOnRelease()
        {
            var input = new SpecialInput();
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(true, true, Dt, canEx: true), "押した瞬間はまだ分からない");
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(false, true, Dt, true));
            Assert.AreEqual(SpecialInput.Fire.Special, input.Update(false, false, Dt, true), "0.25 秒より前に離したら特殊攻撃");
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(false, false, Dt, true), "二重に出さない");
        }

        [Test]
        public void Hold_WithBar_FiresExAtThresholdOnce()
        {
            var input = new SpecialInput();
            input.Update(true, true, Dt, true);
            var fired = SpecialInput.Fire.None;
            float t = 0f;
            while (t < 0.6f)
            {
                t += Dt;
                var f = input.Update(false, true, Dt, true);
                if (f != SpecialInput.Fire.None)
                {
                    Assert.AreEqual(SpecialInput.Fire.None, fired, "1 回だけ");
                    fired = f;
                    Assert.GreaterOrEqual(t + Dt, SpecialInput.HoldSeconds - 1e-3f); // 押したフレームの分（Dt）も数える
                }
            }
            Assert.AreEqual(SpecialInput.Fire.Ex, fired);
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(false, false, Dt, true), "出した後に離しても何も出ない");
        }

        [Test]
        public void Hold_WithoutBar_FallsBackToNormalSpecial()
        {
            var input = new SpecialInput();
            input.Update(true, true, Dt, canEx: false);
            var fired = SpecialInput.Fire.None;
            for (float t = 0f; t < 0.5f; t += Dt)
            {
                var f = input.Update(false, true, Dt, false);
                if (f != SpecialInput.Fire.None) fired = f;
            }
            Assert.AreEqual(SpecialInput.Fire.Special, fired, "ゲージが 1 本も無ければ長押しでも普通の特殊攻撃");
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(false, false, Dt, false));
        }

        [Test]
        public void Airborne_FiresOnPress_AndCancelStopsTracking()
        {
            var input = new SpecialInput();
            Assert.AreEqual(SpecialInput.Fire.Special, input.Update(true, true, Dt, false, instant: true), "空中は押した瞬間（急降下）");
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(false, false, Dt, false));

            input.Update(true, true, Dt, true);
            input.Cancel(); // L2 を押した
            Assert.AreEqual(SpecialInput.Fire.None, input.Update(false, false, Dt, true));
        }

        // ---------------------------------------------------------------- 特殊ゲージ

        [Test]
        public void Gauge_FillsFromHitDodgeParry_CapsAtTwoBars()
        {
            var r = new PlayerResourceModel();
            var s = PlayerResourceSettings.Default;
            r.Reset(s);
            r.AddSpecialOnHit(s);
            float g = TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale; // 難度調整の倍率
            Assert.AreEqual(3f * g, r.Special.CurrentValue, 1e-4f, "当たり +3");
            r.OnDodged(s);
            Assert.AreEqual((3f + 25f) * g, r.Special.CurrentValue, 1e-4f, "すり抜け +25");
            r.OnParried(s);
            Assert.AreEqual((3f + 25f + 30f) * g, r.Special.CurrentValue, 1e-4f, "パリィ +30");
            for (int i = 0; i < 100; i++) r.AddSpecial(30f, s);
            Assert.AreEqual(200f, r.Special.CurrentValue, 1e-4f, "2 本（200）で頭打ち");
            Assert.AreEqual(2, r.SpecialBars(s));
            r.Dispose();
        }

        [Test]
        public void Gauge_ConsumeOneBar_AndAffordability()
        {
            var r = new PlayerResourceModel();
            var s = PlayerResourceSettings.Default;
            r.Reset(s);
            Assert.IsFalse(r.CanAffordEx(s));
            Assert.IsFalse(r.TrySpendSpecialBar(s), "空なら払えない");
            r.AddSpecial(99f / TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale, s);
            Assert.IsFalse(r.CanAffordEx(s), "99 では 1 本に届かない");
            r.AddSpecial(1f / TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale, s);
            Assert.IsTrue(r.CanAffordEx(s));
            r.AddSpecial(150f / TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale, s);
            Assert.IsTrue(r.TrySpendSpecialBar(s));
            Assert.AreEqual(100f, r.Special.CurrentValue, 1e-4f, "200 → 100（1 本だけ減る）");
            Assert.AreEqual(1, r.SpecialBars(s));
            r.Dispose();
        }

        [Test]
        public void Gauge_RaisesEventWhenABarFills_AndZeroSettingsUseDefaults()
        {
            var r = new PlayerResourceModel();
            var s = new PlayerResourceSettings { MaxSpirit = 100f, MaxMusou = 100f }; // 後から足した特殊ゲージの値が 0 のまま（保存済みシーンの状態）
            r.Reset(s);
            int bars = 0, events = 0;
            using var sub = r.SpecialBarReached.Subscribe(b => { bars = b; events++; });
            r.AddSpecial(99f / TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale, s);
            Assert.AreEqual(0, events);
            r.AddSpecialOnHit(s); // 既定の +3
            Assert.AreEqual(1, events, "100 を超えた瞬間に 1 回");
            Assert.AreEqual(1, bars);
            Assert.AreEqual(2, s.MaxBars, "0 は既定の 2 本");
            Assert.AreEqual(100f, s.BarSize, 1e-4f);
            r.FillSpecial(s);
            Assert.AreEqual(200f, r.Special.CurrentValue, 1e-4f);
            r.Dispose();
        }

        [Test]
        public void Gauge_ExtraBarsAndGainScale_ForPerks()
        {
            var r = new PlayerResourceModel { ExtraSpecialBars = 1, SpecialGainScale = 1.3f };
            var s = PlayerResourceSettings.Default;
            r.Reset(s);
            r.AddSpecial(100f / TinkerTinker.Combat.DifficultyTuning.SpecialGaugeGainScale, s); // 難度調整の倍率を割り戻す
            Assert.AreEqual(130f, r.Special.CurrentValue, 1e-3f, "溜まり 1.3 倍");
            for (int i = 0; i < 50; i++) r.AddSpecial(30f, s);
            Assert.AreEqual(300f, r.Special.CurrentValue, 1e-3f, "3 本まで");
            r.Dispose();
        }

        // ---------------------------------------------------------------- コンボ中の特殊攻撃

        PlayerModel _model;
        PlayerAttackSettings _atk;

        Vector3 Tick(bool attack = false, bool heavy = false, float attackNt = -1f, int skill = 0)
        {
            return _model.Tick(
                moveDirWorld: Vector3.zero, inputMagnitude01: 0f, sprintTogglePressed: false,
                attackPressed: attack, attackNormalizedTime: attackNt,
                evadePressed: false, evadeNormalizedTime: -1f, characterForward: Vector3.forward,
                skillPressedIndex: skill, skillNormalizedTime: -1f, guardHeld: false,
                rootMotionDelta: Vector3.zero, grounded: true,
                s: PlayerMoveSettings.Default, atk: _atk, ev: PlayerEvadeSettings.Default, g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default, deltaTime: 0.1f,
                heavyPressed: heavy, heavyAtk: PlayerAttackSettings.HeavyDefault);
        }

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _atk = PlayerAttackSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        [Test]
        public void Special_FromIdle_StartsHeavySlash()
        {
            Tick(heavy: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue);
            Assert.IsTrue(_model.IsHeavyCombo);
        }

        [Test]
        public void Special_MidCombo_WaitsForChainPoint_ThenCancelsIntoHeavySlash()
        {
            Tick(attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue);
            Assert.IsFalse(_model.IsHeavyCombo);
            Tick(heavy: true, attackNt: 0.2f);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "今の振りは続ける");
            Assert.IsFalse(_model.IsHeavyCombo, "まだ特殊攻撃にはならない");
            Tick(attackNt: _atk.GetChainPoint(1) + 0.01f);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "特殊攻撃（段 1）に切り替わる");
            Assert.IsTrue(_model.IsHeavyCombo, "つなぐ点でコンボを切って特殊攻撃");
            Assert.AreEqual(1, _model.AttackRestartSerial, "段が 1→1 のままでも Presenter が Animator を撃ち直せる合図");
        }

        [Test]
        public void Special_NotPressed_LightComboAdvancesNormally()
        {
            Tick(attack: true);
            Tick(attack: true, attackNt: 0.2f); // □ の先行入力
            Tick(attackNt: _atk.GetChainPoint(1) + 0.01f);
            Assert.AreEqual(2, _model.AttackStep.CurrentValue);
            Assert.IsFalse(_model.IsHeavyCombo);
        }

        [Test]
        public void Ex_MidCombo_WaitsThenRunsAsSkillSlot()
        {
            int ex = SpecialSets.Default.Ex.SkillIndex;
            Tick(attack: true);
            Tick(skill: ex, attackNt: 0.1f);
            Assert.AreEqual(0, _model.SkillIndex.CurrentValue);
            Tick(attackNt: _atk.GetChainPoint(1) + 0.01f);
            Assert.AreEqual(ex, _model.SkillIndex.CurrentValue, "強化特殊攻撃（ランドクラッシュ）が出る");
            Assert.IsTrue(_model.SpecialSet.OwnsSkill(ex));
            Assert.IsFalse(_model.SpecialSet.OwnsSkill(1), "通常のスキルは特殊攻撃の組のものではない");
        }

        [Test]
        public void DefaultSet_IsHeavySlashAndLandCrush()
        {
            var set = SpecialSets.Default;
            Assert.AreEqual("ヘビースラッシュ", set.Special.Name);
            Assert.AreEqual(SpecialMoveKind.HeavyStrike, set.Special.Kind);
            Assert.AreEqual("ランドクラッシュ", set.Ex.Name);
            Assert.AreEqual(SpecialMoveKind.SkillSlot, set.Ex.Kind);
            // 強化特殊攻撃の一撃の表（旧 Charge5）は引き続き引ける。
            Assert.IsNotNull(PlayerSkillMoveset.DefaultCharges[4]);
            Assert.Greater(PlayerSkillMoveset.DefaultCharges[4].Length, 0);
        }
    }
}

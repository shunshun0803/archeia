using NUnit.Framework;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 天空（Sky）ビルドの強化 5 枚（長い滞空・嵐の着地・空中回避・風の刃・跳躍の衝撃）と極みの竜巻の単体テスト。
    /// 数値（PerkEffects）と、PlayerModel の空中 FSM に入れた口（空中回避の回数・4 段目・重力）、竜巻の間隔（SkyTornado）を確かめる。
    /// 当たり判定・見た目（PlayerPresenter / BuildVisuals）は Play で確かめる。
    /// </summary>
    public class SkyPerkTests
    {
        const float Dt = 0.02f;
        PlayerModel _model;
        PlayerAirSettings _air;

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _air = PlayerAirSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(bool grounded = false, bool jump = false, bool attack = false, bool heavy = false, bool evade = false,
                     float airNt = -1f, Vector3 move = default, float magnitude = 0f)
        {
            return _model.Tick(
                moveDirWorld: move,
                inputMagnitude01: magnitude,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: -1f,
                evadePressed: evade,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: grounded,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt,
                heavyPressed: heavy,
                jumpPressed: jump,
                airNormalizedTime: airNt,
                air: _air);
        }

        PlayerAirAction Air => _model.AirAction.CurrentValue;

        void JumpUp()
        {
            Tick(grounded: true, jump: true);
            Tick();
        }

        void Land()
        {
            for (int i = 0; i < 80 && Air != PlayerAirAction.None; i++) Tick(grounded: i > 40);
        }

        // ---------------------------------------------------------------- 数値

        [Test]
        public void Effects_LongHang_GravityAndFourthHit()
        {
            Assert.AreEqual(0f, PerkEffects.LongHangGravityScale(0), "持っていなければ上書きなし（設定の 0.35 のまま）");
            Assert.AreEqual(0.15f, PerkEffects.LongHangGravityScale(1), 1e-5f);
            Assert.AreEqual(0.15f, PerkEffects.LongHangGravityScale(2), 1e-5f);
            Assert.AreEqual(0, PerkEffects.LongHangExtraAirAttacks(1));
            Assert.AreEqual(1, PerkEffects.LongHangExtraAirAttacks(2));
        }

        [Test]
        public void Effects_StormLanding_ScaleAndEcho()
        {
            Assert.AreEqual(1f, PerkEffects.StormScale(0));
            Assert.AreEqual(2.0f, PerkEffects.StormScale(1), 1e-5f);
            Assert.AreEqual(2.0f, PerkEffects.StormScale(2), 1e-5f);
            Assert.IsFalse(PerkEffects.StormEcho(1));
            Assert.IsTrue(PerkEffects.StormEcho(2));
            Assert.AreEqual(0.35f, PerkEffects.StormEchoDelaySeconds, 1e-5f);
        }

        [Test]
        public void Effects_AirDodge_CountsAndLift()
        {
            Assert.AreEqual(0, PerkEffects.AirEvades(0));
            Assert.AreEqual(1, PerkEffects.AirEvades(1));
            Assert.AreEqual(2, PerkEffects.AirEvades(2));
            Assert.AreEqual(0f, PerkEffects.AirEvadeLift(1), "段階 1 は高度を保つ");
            Assert.AreEqual(1.2f, PerkEffects.AirEvadeLift(2), 1e-5f);
            // Model が持つ同じ数値とずれていない（Model は Perks を参照しないので数値を二重に持つ）。
            Assert.AreEqual(PerkEffects.AirEvadeSpeed, PlayerModel.PerkEvadeSpeed);
            Assert.AreEqual(PerkEffects.AirEvadeSeconds, PlayerModel.PerkEvadeSeconds);
            Assert.AreEqual(PerkEffects.AirEvadeExitSpeed, PlayerModel.PerkEvadeExitSpeed);
        }

        [Test]
        public void Effects_WindBlade_CountAndNumbers()
        {
            Assert.AreEqual(0, PerkEffects.WindBlades(0));
            Assert.AreEqual(1, PerkEffects.WindBlades(1));
            Assert.AreEqual(2, PerkEffects.WindBlades(2));
            Assert.AreEqual(12f, PerkEffects.WindBladeAngleDegrees);
            Assert.AreEqual(8f, PerkEffects.WindBladeDistance);
            Assert.AreEqual(16f, PerkEffects.WindBladeDamage);
        }

        [Test]
        public void Effects_JumpImpact_PopAndAirborneBonus()
        {
            Assert.IsFalse(PerkEffects.JumpImpactPops(0));
            Assert.IsTrue(PerkEffects.JumpImpactPops(1));
            Assert.AreEqual(5.5f, PerkEffects.JumpImpactRadius);
            Assert.AreEqual(1.5f, PerkEffects.AirborneTargetScale(1, true), 1e-5f, "段階 1 から空中攻撃へ 1.5 倍");
            Assert.AreEqual(1.5f, PerkEffects.AirborneTargetScale(2, false), 1e-5f, "飛翔強化：段階 1 以上で基本 1.5 倍");
            Assert.AreEqual(2.0f, PerkEffects.AirborneTargetScale(2, true), 1e-5f);
        }

        [Test]
        public void Catalog_SkyPerksAreImplementedWithStableIds()
        {
            foreach (int id in new[] { 102, 103, 104, 105, 106 })
            {
                var p = PerkCatalog.Build().Find(d => d.Id == id);
                Assert.IsNotNull(p, "id " + id);
                Assert.IsTrue(p.Implemented, p.Name);
                Assert.AreEqual(PerkFamily.Sky, p.Family);
            }
            Assert.AreEqual(102, PerkIds.LongHang);
            Assert.AreEqual(103, PerkIds.StormLanding);
            Assert.AreEqual(104, PerkIds.AirDodge);
            Assert.AreEqual(105, PerkIds.WindBlade);
            Assert.AreEqual(106, PerkIds.JumpImpact);
        }

        // ---------------------------------------------------------------- 長い滞空

        [Test]
        public void LongHang_Lv1_LowersGravityDuringAirAttack()
        {
            // 段階 0：空中攻撃中の落ち方、段階 1：重力が 0.15 倍＝落ちにくい（同じ条件で 10 フレーム後の高さを比べる）。
            float Run(float gravityOverride)
            {
                _model.Dispose(); SetUp();
                _model.AirAttackGravityOverride = gravityOverride;
                JumpUp();
                for (int i = 0; i < 40; i++) Tick(); // 頂点を越えて落ち始める
                Tick(attack: true);
                float y = 0f;
                for (int i = 0; i < 12; i++) y += Tick(airNt: 0.3f).y;
                return y;
            }
            float normal = Run(0f);
            float hang = Run(PerkEffects.LongHangGravityScale(1));
            Assert.Greater(hang, normal, "滞空が長い＝同じ時間でより高い（落ちにくい）");
        }

        [Test]
        public void LongHang_Lv2_AddsFourthAirHit_OnlyWithPerk()
        {
            // 持っていない：3 段で終わり（既存の動き）。
            JumpUp();
            ChainTo(3);
            Tick(attack: true, airNt: 0.3f);
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Attack3, Air, "強化なしは 3 段まで");

            // 段階 2：4 段目（斬り下ろし）まで続く。
            _model.Dispose(); SetUp();
            _model.ExtraAirAttacks = PerkEffects.LongHangExtraAirAttacks(2);
            JumpUp();
            ChainTo(3);
            Tick(attack: true, airNt: 0.3f);
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Attack4, Air, "段階 2 は 4 段目");
            Assert.AreEqual(4, _model.AirAttackStep);
            // 4 段目の当たり区間は 2 段目と同じ（同じクリップを使い回す）。
            Tick(airNt: 0.35f);
            Assert.IsTrue(_model.IsHitActive);
            Assert.AreEqual(_air.HitWindow2, _air.GetHitWindow(4));
            Assert.Greater(_air.GetDamage(4), _air.GetDamage(3), "4 段目は締めよりひと回り重い");
            // 4 段目の先は無い。
            Tick(attack: true, airNt: 0.3f);
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Attack4, Air, "5 段目は無い");
            Tick(airNt: 0.8f);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "振り終わったら落下中へ");
        }

        void ChainTo(int step)
        {
            Tick(attack: true); // 1 段目
            for (int s = 1; s < step; s++)
            {
                Tick(attack: true, airNt: 0.3f);
                Tick(airNt: 0.55f);
            }
            Assert.AreEqual(step, _model.AirAttackStep);
        }

        // ---------------------------------------------------------------- 空中回避

        [Test]
        public void AirDodge_NotAvailableWithoutPerk()
        {
            JumpUp();
            Tick(evade: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "強化なしでは空中で回避できない");
        }

        [Test]
        public void AirDodge_Lv1_BlinksHorizontally_KeepsAltitude_AndIsInvulnerable()
        {
            _model.AirEvadesAllowed = PerkEffects.AirEvades(1);
            _model.AirEvadeLift = PerkEffects.AirEvadeLift(1);
            JumpUp();
            for (int i = 0; i < 5; i++) Tick(); // 頂点の少し前
            int serial = _model.AirEvadeSerial;
            Tick(evade: true, move: Vector3.right, magnitude: 1f);
            Assert.AreEqual(PlayerAirAction.AirEvade, Air);
            Assert.AreEqual(serial + 1, _model.AirEvadeSerial);
            Assert.AreEqual(1, _model.AirEvadesUsed);
            Assert.AreEqual(4, _model.AirEvadeDir, "前を向いたまま右入力＝右のクリップ");
            Assert.IsTrue(_model.IsInvulnerable(PlayerDamageSettings.Default), "ブリンクの間は無敵");

            float x = 0f, y = 0f;
            int frames = 0;
            while (Air == PlayerAirAction.AirEvade && frames < 100)
            {
                var m = Tick(move: Vector3.right, magnitude: 1f);
                x += m.x; y += m.y; frames++;
            }
            Assert.AreEqual(PlayerAirAction.Jump, Air, "終わったら落下中へ戻る");
            Assert.AreEqual(PerkEffects.AirEvadeSeconds, frames * Dt, 0.05f);
            Assert.AreEqual(PerkEffects.AirEvadeSpeed * PerkEffects.AirEvadeSeconds, x, 0.6f, "約 3.6m 水平に飛ぶ");
            Assert.AreEqual(0f, y, 0.05f, "段階 1 は高度を保つ（重力も止まる）");
            Assert.IsFalse(_model.IsInvulnerable(PlayerDamageSettings.Default), "終わったら無敵も終わり");
        }

        [Test]
        public void AirDodge_Lv1_OnlyOnce_Lv2_Twice_AndLv2LiftsPlayer()
        {
            _model.AirEvadesAllowed = 1;
            JumpUp();
            Tick(evade: true);
            Run(PlayerAirAction.AirEvade);
            Tick(evade: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "段階 1 は 1 回だけ");

            _model.Dispose(); SetUp();
            _model.AirEvadesAllowed = PerkEffects.AirEvades(2);
            _model.AirEvadeLift = PerkEffects.AirEvadeLift(2);
            JumpUp();
            Tick(evade: true);
            float y1 = 0f;
            while (Air == PlayerAirAction.AirEvade) y1 += Tick().y;
            Assert.Greater(y1, 0.2f, "段階 2 は 1 回ごとに少し上がる（1.2m/s × 0.28 秒≒0.34m）");
            Tick(evade: true);
            Assert.AreEqual(PlayerAirAction.AirEvade, Air, "2 回目");
            Assert.AreEqual(2, _model.AirEvadesUsed);
            while (Air == PlayerAirAction.AirEvade) Tick();
            Tick(evade: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "3 回目は出ない");
        }

        void Run(PlayerAirAction action)
        {
            for (int i = 0; i < 100 && Air == action; i++) Tick();
        }

        [Test]
        public void AirDodge_ResetsOnLanding_AndDoesNotRefreshJump()
        {
            _model.AirEvadesAllowed = 1;
            JumpUp();
            Tick(evade: true);
            Run(PlayerAirAction.AirEvade);
            Assert.AreEqual(1, _model.AirEvadesUsed);
            // 空中では回避が使い切り＝ジャンプし直せない（ジャンプは地上からだけ）。
            Tick(jump: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air);
            Assert.AreEqual(1, _model.AirEvadesUsed, "ジャンプを押しても回数は戻らない");
            Tick(evade: true);
            Assert.AreNotEqual(PlayerAirAction.AirEvade, Air, "着地するまで 2 回目は出ない");

            // 着地して跳び直すと戻る。
            Land();
            Assert.AreEqual(PlayerAirAction.None, Air);
            for (int i = 0; i < 40; i++) Tick(grounded: true); // 着地の硬直（高く落ちた時の分）が明けるまで
            JumpUp();
            Assert.AreEqual(0, _model.AirEvadesUsed, "着地してから跳び直すと回数が戻る");
            Tick(evade: true);
            Assert.AreEqual(PlayerAirAction.AirEvade, Air);
        }

        [Test]
        public void AirDodge_DoesNotRefreshAirAttackCount()
        {
            _model.AirEvadesAllowed = 1;
            JumpUp();
            for (int s = 0; s < 3; s++) { Tick(attack: true); Run3(); }
            Tick(evade: true);
            Run(PlayerAirAction.AirEvade);
            Tick(attack: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "空中回避しても空中攻撃の回数（3 回）は戻らない");
        }

        void Run3()
        {
            // 1 つの空中攻撃を振り切って落下中へ戻す。
            Tick(airNt: 0.8f);
            for (int i = 0; i < 3 && _model.AirAttackStep != 0; i++) Tick(airNt: 0.8f);
        }

        [Test]
        public void AirDodge_CanInterruptAnAirAttack()
        {
            _model.AirEvadesAllowed = 1;
            JumpUp();
            Tick(attack: true);
            Assert.AreEqual(PlayerAirAction.Attack1, Air);
            Tick(evade: true, airNt: 0.2f);
            Assert.AreEqual(PlayerAirAction.AirEvade, Air, "空中攻撃の途中からも回避で抜けられる");
        }

        // ---------------------------------------------------------------- 極みの竜巻

        [Test]
        public void Tornado_CooldownIsPointSixSeconds()
        {
            var t = new SkyTornado();
            Assert.IsTrue(t.TrySpawn(10f, Vector3.zero));
            Assert.IsFalse(t.TrySpawn(10.3f, Vector3.zero), "0.5 秒に 1 つまで");
            Assert.IsFalse(t.TrySpawn(10.49f, Vector3.zero));
            Assert.IsTrue(t.TrySpawn(10.5f, Vector3.one));
            Assert.AreEqual(2, t.ActiveCount);
        }

        [Test]
        public void Tornado_PulsesEveryPointThree_FirstOneLaunches_EndsAtTwelveTenths()
        {
            var t = new SkyTornado();
            int pulses = 0, firsts = 0;
            Vector3 pos = new Vector3(3f, 0f, 4f);
            t.TrySpawn(0f, pos);
            for (int i = 0; i < 100; i++)
                t.Tick(0.02f, (p, first) => { pulses++; if (first) firsts++; Assert.AreEqual(pos, p); });
            Assert.AreEqual(1, firsts, "最初の当たりだけ打ち上げ");
            Assert.AreEqual(5, pulses, "1.5 秒 ÷ 0.3 秒 ＝ 5 回（0・0.3・0.6・0.9・1.2 秒）");
            Assert.AreEqual(0, t.ActiveCount, "約 1.5 秒で消える");
        }

        [Test]
        public void Tornado_SpawnedEventCarriesRadiusAndSeconds()
        {
            var t = new SkyTornado();
            Vector3 p = default; float r = 0, sec = 0;
            t.Spawned += (pos, radius, seconds) => { p = pos; r = radius; sec = seconds; };
            t.TrySpawn(0f, new Vector3(1f, 2f, 3f));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), p);
            Assert.AreEqual(4.5f, r);
            Assert.AreEqual(1.5f, sec, 1e-5f);
        }

        [Test]
        public void SkyMastery_NeedsFourSkyCards()
        {
            BuildState State(int sky) => BuildStates.Compute(System.Linq.Enumerable.Repeat(PerkFamily.Sky, sky), null);
            Assert.IsFalse(PerkEffects.SkyMastery(null));
            Assert.IsFalse(PerkEffects.SkyMastery(State(3)));
            Assert.IsTrue(PerkEffects.SkyMastery(State(4)));
            Assert.IsTrue(PerkEffects.SkyMastery(State(6)));
        }
    }
}

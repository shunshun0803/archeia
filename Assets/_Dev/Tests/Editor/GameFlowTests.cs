using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>1 周の流れ（灯火の雫・灯火台・倒れた回数）と、プレイヤーの「決まった動作」（飲む・休む）の単体テスト。</summary>
    public class GameFlowTests
    {
        const float Dt = 0.1f;
        PlayerModel _model;

        [SetUp]
        public void SetUp() => _model = new PlayerModel();

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(float scriptedNt = -1f, bool attack = false, Vector3 moveDir = default)
        {
            return _model.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: -1f,
                evadePressed: false,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt,
                dmg: PlayerDamageSettings.Default,
                scriptedNormalizedTime: scriptedNt);
        }

        static float Planar(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        [Test]
        public void Estus_UsesChargesAndRefills()
        {
            var e = new EstusModel();
            e.Reset(2);
            Assert.IsTrue(e.TryUse());
            Assert.IsTrue(e.TryUse());
            Assert.IsFalse(e.TryUse(), "空なら飲めない");
            Assert.AreEqual(0, e.Charges.CurrentValue);
            e.Refill();
            Assert.AreEqual(2, e.Charges.CurrentValue);
            e.Dispose();
        }

        [Test]
        public void Bonfire_LightingSetsCheckpoint()
        {
            var m = new GameFlowModel();
            m.Begin(3);
            Assert.AreEqual(0, m.Checkpoint);
            Assert.IsTrue(m.Light(2), "初めて灯した");
            Assert.AreEqual(2, m.Checkpoint);
            Assert.IsFalse(m.Light(2), "2 回目は初めてではない");
            m.Rest(1);
            Assert.AreEqual(1, m.Checkpoint, "休んだ灯火台が復活地点");
            Assert.IsFalse(m.Light(5), "範囲外は無視");
        }

        [Test]
        public void Flow_CountsDeathsAndStopsClockOnClear()
        {
            var m = new GameFlowModel();
            m.Begin(1);
            m.OnDeath();
            m.OnDeath();
            m.Tick(10f);
            m.Clear();
            m.Tick(10f);
            Assert.AreEqual(2, m.Deaths);
            Assert.AreEqual(10f, m.ElapsedSeconds, 1e-4f, "クリア後は時間が止まる");
            Assert.AreEqual("1:05", GameFlowModel.FormatTime(65.9f));
        }

        [Test]
        public void DrinkGesture_DoesNotLockMovement_AndEndsByTime()
        {
            Assert.IsTrue(_model.TryStartDrinkGesture());
            Assert.IsTrue(_model.IsDrinkGesture);
            Vector3 motion = Tick(0.1f, moveDir: Vector3.forward);
            Assert.Greater(Planar(motion), 0f, "飲む動きは歩きを縛らない（上限なし）");
            Assert.AreEqual(PlayerScriptedAction.None, _model.ScriptedAction, "動作ロック（ScriptedAction）は使わない");
            for (int i = 0; i < Mathf.CeilToInt(PlayerModel.DrinkGestureSeconds / Dt) + 2; i++) Tick();
            Assert.IsFalse(_model.IsDrinkGesture, "約 0.3 秒で終わる");
        }

        [Test]
        public void DrinkGesture_IsCutByAttack_AndAttackStillWorks()
        {
            Assert.IsTrue(_model.TryStartDrinkGesture());
            Tick(0.05f, attack: true);
            Assert.AreNotEqual(0, _model.AttackStep.CurrentValue, "飲むジェスチャ中でも攻撃できる");
            Assert.IsFalse(_model.IsDrinkGesture, "攻撃でジェスチャは切れる");
        }

        [Test]
        public void DrinkGesture_IsCutByHit_ButNotStartedWhileAttacking()
        {
            _model.TryStartDrinkGesture();
            _model.StartHitReaction(HitGeometry.FromLeft);
            Tick();
            Assert.IsFalse(_model.IsDrinkGesture, "被弾でジェスチャは切れる（回復は GameFlowPresenter が続ける）");
        }

        [Test]
        public void DrinkGesture_NotStartedWhileAttacking()
        {
            Tick(attack: true);
            Assert.AreNotEqual(0, _model.AttackStep.CurrentValue);
            Assert.IsFalse(_model.TryStartDrinkGesture(), "攻撃中は見た目のジェスチャを出さない（回復だけ入る）");
        }

        [Test]
        public void AutoWalk_WalksGivenDirectionIgnoringInputThenEnds()
        {
            Tick(attack: true);
            Assert.IsTrue(_model.StartAutoWalk(Vector3.right, 0.35f), "攻撃中でも割り込む");
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "攻撃は打ち切り");
            Vector3 motion = Tick(moveDir: Vector3.forward, attack: true);
            Assert.AreEqual(PlayerModel.AutoWalkSpeed * Dt, motion.x, 1e-4f, "入力ではなく決まった向きへ歩く");
            Assert.AreEqual(0f, motion.z, 1e-4f);
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "歩いている間は攻撃できない");
            for (int i = 0; i < 4; i++) Tick();
            Assert.AreEqual(PlayerScriptedAction.None, _model.ScriptedAction, "秒数で終わる");
        }

        [Test]
        public void Rest_LocksMovement()
        {
            _model.StartScripted(PlayerScriptedAction.Rest);
            Vector3 motion = Tick(-1f, moveDir: Vector3.forward);
            Assert.AreEqual(0f, Planar(motion), 1e-4f, "休んでいる間は動けない");
        }

        [Test]
        public void KickWindow_NoStepKicksAnymore()
        {
            var light = PlayerAttackSettings.Default;
            Assert.Greater(light.GetKickWindow(4).x, 1f, "通常コンボの 4 段目も剣（ARPG 化で蹴りは無くなった）");
            Assert.Greater(light.GetKickWindow(3).x, 1f, "他の段は蹴らない");
            Assert.Greater(PlayerAttackSettings.HeavyDefault.GetKickWindow(4).x, 1f, "強攻撃の締めは蹴らない");
        }

        [Test]
        public void Rest_EndsBySafetyTimerWhenProgressUnavailable()
        {
            _model.StartScripted(PlayerScriptedAction.Rest);
            int frames = Mathf.CeilToInt(PlayerModel.MaxRestSeconds / Dt) + 1;
            for (int i = 0; i < frames; i++) Tick(-1f);
            Assert.AreEqual(PlayerScriptedAction.None, _model.ScriptedAction);
        }

        [Test]
        public void Notice_SplitsHeadlineAndExplanation()
        {
            Assert.AreEqual("体勢が崩れた\n<size=24>□ でラストライツ</size>", GameFlowView.FormatNotice("体勢が崩れた ─ □ でラストライツ"),
                "「見出し ─ 説明」は説明を 2 行目に小さく（1 行だと画面からはみ出した）");
            Assert.AreEqual("近道が開いた", GameFlowView.FormatNotice("近道が開いた"), "区切りの無い知らせはそのまま");
        }
    }
}

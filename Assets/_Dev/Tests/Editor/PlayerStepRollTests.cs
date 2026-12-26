using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>ロックオン中の回避（短いステップ → 2 回目で転がり）の単体テスト。進捗は手で与える。</summary>
    public class PlayerStepRollTests
    {
        const float Dt = 0.05f;
        PlayerModel _model;

        [SetUp]
        public void SetUp() => _model = new PlayerModel();

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(bool evade = false, float evadeNt = -1f, Vector3 moveDir = default, Vector3 root = default)
        {
            return _model.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
                sprintTogglePressed: false,
                attackPressed: false,
                attackNormalizedTime: -1f,
                evadePressed: evade,
                evadeNormalizedTime: evadeNt,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: root,
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt);
        }

        [Test]
        public void RollDir_EightWays()
        {
            Assert.AreEqual(5, PlayerModel.ResolveRollDir(Vector3.forward, Vector3.forward, 1), "前");
            Assert.AreEqual(7, PlayerModel.ResolveRollDir(Vector3.right, Vector3.forward, 1), "右");
            Assert.AreEqual(9, PlayerModel.ResolveRollDir(Vector3.back, Vector3.forward, 1), "後ろ");
            Assert.AreEqual(11, PlayerModel.ResolveRollDir(Vector3.left, Vector3.forward, 1), "左");
            Assert.AreEqual(6, PlayerModel.ResolveRollDir(new Vector3(1, 0, 1), Vector3.forward, 1), "右前");
            Assert.AreEqual(10, PlayerModel.ResolveRollDir(new Vector3(-1, 0, -1), Vector3.forward, 1), "左後ろ");
            Assert.AreEqual(9, PlayerModel.ResolveRollDir(Vector3.zero, Vector3.forward, 2), "入力なしはステップの向き（後ろ）を引き継ぐ");
        }

        [Test]
        public void NotLocked_IsBlink_NoRoll()
        {
            _model.EvadeStepMode = false;
            Tick(evade: true, moveDir: Vector3.left);
            Assert.AreEqual(3, _model.EvadeDir.CurrentValue);
            Tick(evade: true, evadeNt: 0.3f, moveDir: Vector3.left);
            Assert.AreEqual(3, _model.EvadeDir.CurrentValue, "ロックオンしていない時は 2 回目で転がらない");
        }

        [Test]
        public void Locked_StepThenRoll()
        {
            _model.EvadeStepMode = true;
            Tick(evade: true, moveDir: Vector3.right);
            Assert.AreEqual(4, _model.EvadeDir.CurrentValue, "まずは右へステップ");
            Tick(evade: true, evadeNt: 0.05f, moveDir: Vector3.right);
            Assert.AreEqual(4, _model.EvadeDir.CurrentValue, "出だしの直後はまだつながらない");
            Tick(evade: true, evadeNt: 0.2f, moveDir: Vector3.right);
            Assert.AreEqual(7, _model.EvadeDir.CurrentValue, "ステップの途中の 2 回目で右へ転がる");
            Assert.IsTrue(_model.IsRolling);
            Tick(evade: true, evadeNt: 0.3f, moveDir: Vector3.right);
            Assert.AreEqual(7, _model.EvadeDir.CurrentValue, "転がりからはさらにつながらない");
        }

        [Test]
        public void Step_EndsEarlierAndShorter_ThanBlink()
        {
            _model.EvadeStepMode = true;
            Tick(evade: true);
            Vector3 stepMove = Tick(evadeNt: 0.2f, root: Vector3.forward);
            Tick(evadeNt: 0.52f);
            Assert.AreEqual(0, _model.EvadeDir.CurrentValue, "ステップは 0.5 で操作を返す（ブリンクは 0.6）");

            _model.EvadeStepMode = false;
            Tick(evade: true);
            Vector3 blinkMove = Tick(evadeNt: 0.2f, root: Vector3.forward);
            Assert.Less(stepMove.z, blinkMove.z, "ステップはブリンクより短い");
        }

        [Test]
        public void Roll_EndsAtRollEndPoint_AndInvulnerableWhileRolling()
        {
            _model.EvadeStepMode = true;
            Tick(evade: true);
            Tick(evade: true, evadeNt: 0.2f, moveDir: Vector3.back);
            Assert.IsTrue(_model.IsRolling);
            Tick(evadeNt: 0.4f);
            Assert.IsTrue(_model.IsInvulnerable(PlayerDamageSettings.Default), "転がりの途中は無敵");
            Tick(evadeNt: 0.62f);
            Assert.IsFalse(_model.IsInvulnerable(PlayerDamageSettings.Default), "起き上がり際は無敵が切れる");
            Assert.IsTrue(_model.IsRolling, "0.72 まではまだ転がっている");
            Tick(evadeNt: 0.75f);
            Assert.AreEqual(0, _model.EvadeDir.CurrentValue);
        }
    }
}

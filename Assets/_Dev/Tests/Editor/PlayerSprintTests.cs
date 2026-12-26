using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// PlayerModel.IsSprinting（走りエフェクトの切り替えに使う公開状態）の単体テスト。
    /// Sprint は L3 トグル式：押すたび ON/OFF、停止・ガードで自動解除。
    /// </summary>
    public class PlayerSprintTests
    {
        const float Dt = 0.1f;

        PlayerModel _model;

        [SetUp]
        public void SetUp() => _model = new PlayerModel();

        [TearDown]
        public void TearDown() => _model.Dispose();

        void Tick(bool sprintToggle = false, bool moving = true, bool guard = false, float inputMag = 1f)
        {
            _model.Tick(
                moveDirWorld: moving ? Vector3.forward : Vector3.zero,
                inputMagnitude01: moving ? inputMag : 0f,
                sprintTogglePressed: sprintToggle,
                attackPressed: false,
                attackNormalizedTime: -1f,
                evadePressed: false,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: guard,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt);
        }

        bool Sprinting => _model.IsSprinting.CurrentValue;

        [Test]
        public void ToggleTurnsSprintOnAndOff()
        {
            Tick();
            Assert.IsFalse(Sprinting);

            Tick(sprintToggle: true);
            Assert.IsTrue(Sprinting);

            Tick();
            Assert.IsTrue(Sprinting, "離しても維持（トグル式）");

            Tick(sprintToggle: true);
            Assert.IsFalse(Sprinting);
        }

        [Test]
        public void StoppingCancelsSprint()
        {
            Tick(sprintToggle: true);
            Tick(moving: false);
            Assert.IsFalse(Sprinting, "止まると自動解除（集中線も消える）");
        }

        [Test]
        public void GuardCancelsSprint()
        {
            Tick(sprintToggle: true);
            Tick(guard: true);
            Assert.IsFalse(Sprinting);
        }

        [Test]
        public void AutoSprintActivatesAfterFullInputForOneSecond()
        {
            for (int i = 0; i < 9; i++) Tick();
            Assert.IsFalse(Sprinting, "1秒未満ではまだ自動スプリントしない");

            Tick();
            Assert.IsTrue(Sprinting, "フル入力1秒継続で自動スプリントON");
        }

        [Test]
        public void AutoSprintDoesNotActivateWhileLockedOnOrWalking()
        {
            for (int i = 0; i < 15; i++) Tick(inputMag: 0.5f);
            Assert.IsFalse(Sprinting, "軽い倒し（歩き）では自動スプリントしない");

            _model.MoveSpeedCap = 3.0f;
            for (int i = 0; i < 15; i++) Tick(inputMag: 1f);
            Assert.IsFalse(Sprinting, "ロックオン中は自動スプリントしない");
        }
    }
}

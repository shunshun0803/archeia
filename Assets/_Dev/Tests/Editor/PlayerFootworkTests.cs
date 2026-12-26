using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 足運び（2026-10-28、TASKS.md C）：走り出しの加速・走りから止まる滑り・逆へ入れた時の切り返し。
    /// </summary>
    public class PlayerFootworkTests
    {
        const float Dt = 1f / 60f;

        static Vector3 Tick(PlayerModel p, Vector3 moveDir, float input = -1f) =>
            p.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: input >= 0f ? input : (moveDir.sqrMagnitude > 0.0001f ? 1f : 0f),
                sprintTogglePressed: false,
                attackPressed: false,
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
                scriptedNormalizedTime: -1f);

        static void RunFor(PlayerModel p, Vector3 dir, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) Tick(p, dir);
        }

        [Test]
        public void StartUp_AcceleratesInsteadOfJumpingToFullSpeed()
        {
            var p = new PlayerModel();
            Tick(p, Vector3.forward);
            Assert.Less(p.PlanarSpeed.CurrentValue, PlayerMoveSettings.Default.RunSpeed * 0.5f, "1 フレーム目はまだ走りの速さに届かない");
            RunFor(p, Vector3.forward, 0.3f);
            Assert.AreEqual(PlayerMoveSettings.Default.RunSpeed, p.PlanarSpeed.CurrentValue, 0.01f, "0.15 秒ほどで走りの速さ");
            p.Dispose();
        }

        [Test]
        public void ReleasingWhileRunning_SlidesToAStop()
        {
            var p = new PlayerModel();
            RunFor(p, Vector3.forward, 0.5f);
            int serial = p.LocoActionSerial;
            Vector3 slide = Tick(p, Vector3.zero);
            Assert.AreEqual(serial + 1, p.LocoActionSerial, "止まる滑りが始まる");
            Assert.AreEqual(LocomotionAction.BrakeRun, p.LocoAction);
            Assert.Greater(slide.z, 0f, "勢いのまま前へ滑る（ぴたっと止まらない）");
            RunFor(p, Vector3.zero, 0.6f);
            Assert.AreEqual(0f, p.PlanarSpeed.CurrentValue, 1e-3f, "滑り終わると止まる");
            Assert.AreEqual(LocomotionAction.None, p.LocoAction);
            p.Dispose();
        }

        [Test]
        public void ReversingWhileRunning_PivotsThenRunsTheOtherWay()
        {
            var p = new PlayerModel();
            RunFor(p, Vector3.forward, 0.5f);
            Tick(p, Vector3.back);
            Assert.IsTrue(p.LocoAction == LocomotionAction.PivotLeft || p.LocoAction == LocomotionAction.PivotRight, "逆へ入れたら切り返し");
            RunFor(p, Vector3.back, 0.6f);
            Vector3 step = Tick(p, Vector3.back);
            Assert.Less(step.z, 0f, "切り返したら逆向きへ走る");
            p.Dispose();
        }

        [Test]
        public void SlowWalk_StopsWithoutSlide()
        {
            var p = new PlayerModel();
            RunFor(p, Vector3.forward, 0.5f);
            // ゆっくり歩き（倒し量 0.3）にしてから離す＝滑らない。
            for (int i = 0; i < 30; i++) Tick(p, Vector3.forward, 0.3f);
            int serial = p.LocoActionSerial;
            Tick(p, Vector3.zero, 0f);
            Assert.AreEqual(serial, p.LocoActionSerial, "歩きからは滑らずに止まる");
            p.Dispose();
        }
    }
}

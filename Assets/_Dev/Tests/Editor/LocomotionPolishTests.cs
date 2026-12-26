using NUnit.Framework;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>走り出し・その場の旋回の判断（LocomotionPolish.ResolveStart、純粋関数）のテスト。</summary>
    public class LocomotionPolishTests
    {
        [Test]
        public void IdleStrongInputForward_StartsWithRightFoot()
        {
            Assert.AreEqual(LocomotionAction.StartRight, LocomotionPolish.ResolveStart(0f, 1f, 0f, 5f, false));
        }

        [Test]
        public void IdleInputToTheLeft_StartsWithLeftFoot()
        {
            Assert.AreEqual(LocomotionAction.StartLeft, LocomotionPolish.ResolveStart(0f, 1f, -60f, 5f, false));
        }

        [Test]
        public void BigAngle_TurnsInPlaceTowardTheSide()
        {
            Assert.AreEqual(LocomotionAction.TurnRight, LocomotionPolish.ResolveStart(0f, 1f, 150f, 5f, false));
            Assert.AreEqual(LocomotionAction.TurnLeft, LocomotionPolish.ResolveStart(0f, 1f, -150f, 5f, false));
            Assert.AreEqual(LocomotionAction.StartRight, LocomotionPolish.ResolveStart(0f, 1f, 99f, 5f, false), "100° 未満は旋回しない");
        }

        [Test]
        public void WeakInput_AlreadyMoving_Cooldown_Busy_DoNothing()
        {
            Assert.AreEqual(LocomotionAction.None, LocomotionPolish.ResolveStart(0f, 0.4f, 0f, 5f, false), "軽い倒しは出さない");
            Assert.AreEqual(LocomotionAction.None, LocomotionPolish.ResolveStart(3f, 1f, 0f, 5f, false), "もう走っている");
            Assert.AreEqual(LocomotionAction.None, LocomotionPolish.ResolveStart(0f, 1f, 0f, 0.1f, false), "連発しない");
            Assert.AreEqual(LocomotionAction.None, LocomotionPolish.ResolveStart(0f, 1f, 0f, 5f, true), "ガード等の最中は出さない");
        }
    }
}

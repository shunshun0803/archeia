using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// PlayerModel の「ガード（防御スタンス）」と回頭判定の単体テスト。
    ///
    /// ガードは持続モード（ホールド式）で、攻撃/回避でない時だけ有効になり、移動速度を GuardSpeed に抑える。
    /// 停止中の回頭方向は <see cref="PlayerModel.ResolveGuardTurn"/>（純粋計算）で決まるので直接テストする。
    /// </summary>
    public class PlayerGuardTests
    {
        const float Dt = 0.1f;

        PlayerModel _model;
        PlayerMoveSettings _move;
        PlayerAttackSettings _atk;
        PlayerEvadeSettings _ev;
        PlayerGuardSettings _guard;
        PlayerSkillSettings _skill;

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _move = PlayerMoveSettings.Default;
            _atk = PlayerAttackSettings.Default;
            _ev = PlayerEvadeSettings.Default;
            _guard = PlayerGuardSettings.Default; // GuardSpeed 2.5 / TurnDeadzone 10
            _skill = PlayerSkillSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        /// <summary>1 フレーム進める。キャラ向きは常に world forward 固定。</summary>
        void Tick(
            bool guardHeld = false,
            Vector3 moveDir = default,
            bool attackPressed = false,
            bool evadePressed = false,
            bool sprintToggle = false,
            float dt = Dt)
        {
            _model.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
                sprintTogglePressed: sprintToggle,
                attackPressed: attackPressed,
                attackNormalizedTime: -1f,
                evadePressed: evadePressed,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: guardHeld,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: _move,
                atk: _atk,
                ev: _ev,
                g: _guard,
                sk: _skill,
                deltaTime: dt);
        }

        bool IsGuarding => _model.IsGuarding.CurrentValue;
        float Speed => _model.PlanarSpeed.CurrentValue;
        int Step => _model.AttackStep.CurrentValue;
        int Dir => _model.EvadeDir.CurrentValue;

        // ===== 回頭判定（current=forward 基準）=====

        [Test]
        public void ResolveTurn_RightTarget_Returns1()
        {
            // 右(world right)を向きたい → 右回頭 = 1。
            Assert.AreEqual(1, PlayerModel.ResolveGuardTurn(Vector3.forward, Vector3.right, _guard.TurnDeadzoneDeg));
        }

        [Test]
        public void ResolveTurn_LeftTarget_Returns2()
        {
            Assert.AreEqual(2, PlayerModel.ResolveGuardTurn(Vector3.forward, Vector3.left, _guard.TurnDeadzoneDeg));
        }

        [Test]
        public void ResolveTurn_WithinDeadzone_Returns0()
        {
            // ほぼ正面（5度）はデッドゾーン(10)内なので「揃った」= 0。
            Vector3 almost = Quaternion.AngleAxis(5f, Vector3.up) * Vector3.forward;
            Assert.AreEqual(0, PlayerModel.ResolveGuardTurn(Vector3.forward, almost, _guard.TurnDeadzoneDeg));
        }

        // ===== ガードモード =====

        [Test]
        public void GuardHeldSetsIsGuarding()
        {
            Tick(guardHeld: true);
            Assert.IsTrue(IsGuarding);
            Tick(guardHeld: false);
            Assert.IsFalse(IsGuarding, "離すとガード解除");
        }

        [Test]
        public void GuardCapsSpeedToGuardSpeed()
        {
            // ガード中はフル入力でも GuardSpeed 止まり（Sprint も無効）。
            Tick(guardHeld: true, moveDir: Vector3.forward, sprintToggle: true);
            Assert.AreEqual(_guard.GuardSpeed, Speed, 0.001f);
        }

        [Test]
        public void NonGuardMoveUsesRunSpeed()
        {
            // 比較用：ガードしなければフル入力で RunSpeed（走り出しは 0.15 秒ほどで加速する＝数回進めてから見る）。
            for (int i = 0; i < 5; i++) Tick(guardHeld: false, moveDir: Vector3.forward);
            Assert.AreEqual(_move.RunSpeed, Speed, 0.001f);
        }

        [Test]
        public void EvadeBreaksGuard()
        {
            Tick(guardHeld: true);
            Assert.IsTrue(IsGuarding);
            // ガード中に回避入力 → ガード解除して回避へ。
            Tick(guardHeld: true, evadePressed: true);
            Assert.IsFalse(IsGuarding);
            Assert.AreNotEqual(0, Dir, "回避が始まっている");
        }

        [Test]
        public void AttackBreaksGuard()
        {
            Tick(guardHeld: true);
            Assert.IsTrue(IsGuarding);
            // ガード中に攻撃入力 → ガード解除して攻撃へ。
            Tick(guardHeld: true, attackPressed: true);
            Assert.IsFalse(IsGuarding);
            Assert.AreEqual(1, Step, "攻撃1段目が始まっている");
        }
    }
}

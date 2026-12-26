using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>パリィ（ガードを押した直後に弾く）と致命の反撃の単体テスト。</summary>
    public class ParryTests
    {
        const float Dt = 0.05f;
        PlayerModel _model;
        PlayerGuardSettings _guard;
        PlayerDamageSettings _dmg;

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _guard = PlayerGuardSettings.Default;
            _dmg = PlayerDamageSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        void Tick(bool guard = false, bool attack = false, float attackNt = -1f, float parryNt = -1f)
        {
            _model.Tick(
                moveDirWorld: Vector3.zero, inputMagnitude01: 0f, sprintTogglePressed: false,
                attackPressed: attack, attackNormalizedTime: attackNt,
                evadePressed: false, evadeNormalizedTime: -1f, characterForward: Vector3.forward,
                skillPressedIndex: 0, skillNormalizedTime: -1f, guardHeld: guard,
                rootMotionDelta: Vector3.zero, grounded: true,
                s: PlayerMoveSettings.Default, atk: PlayerAttackSettings.Default, ev: PlayerEvadeSettings.Default,
                g: _guard, sk: PlayerSkillSettings.Default, deltaTime: Dt,
                hitNormalizedTime: -1f, dmg: _dmg, parryNormalizedTime: parryNt);
        }

        [Test]
        public void ParryWindowOpensOnlyRightAfterPressingGuard()
        {
            Assert.IsFalse(_model.IsParryWindow);
            Tick(guard: true);
            Assert.IsTrue(_model.IsParryWindow, "押した直後は受付中");
            for (int i = 0; i < 10; i++) Tick(guard: true);
            Assert.IsFalse(_model.IsParryWindow, "押しっぱなしでは受付が閉じる（普通のガードになる）");
        }

        [Test]
        public void ParryWindowOpensDuringAttackAndCancelsCombo()
        {
            Tick(attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue);
            Tick(guard: true, attackNt: 0.2f);
            Assert.IsTrue(_model.IsParryWindow, "攻撃の途中でもガードを押せば弾ける");
            _model.StartParry(_guard);
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "弾いたらコンボは打ち切り");
            Assert.IsTrue(_model.IsParrying);
        }

        [Test]
        public void ResolverParriesOnlyParryableFrontAttacks()
        {
            Vector3 front = new Vector3(0, 0, 2), back = new Vector3(0, 0, -2);
            Assert.AreEqual(PlayerHitOutcome.Parried,
                PlayerDamageResolver.Resolve(false, false, true, true, true, Vector3.zero, Vector3.forward, front, _dmg));
            Assert.AreEqual(PlayerHitOutcome.Blocked,
                PlayerDamageResolver.Resolve(false, false, true, true, false, Vector3.zero, Vector3.forward, front, _dmg),
                "弾けない攻撃（弾・ブレス）はガードになる");
            Assert.AreEqual(PlayerHitOutcome.Parried,
                PlayerDamageResolver.Resolve(false, false, true, true, true, Vector3.zero, Vector3.forward, back, _dmg),
                "パリィ受付中は全方位 360° で弾ける（巨大聖骸の尻尾・爪対策）");
            Assert.AreEqual(PlayerHitOutcome.Hit,
                PlayerDamageResolver.Resolve(false, false, true, false, true, Vector3.zero, Vector3.forward, back, _dmg),
                "通常ガード（パリィ受付外）は背後から貫通する");
            Assert.AreEqual(PlayerHitOutcome.Dodged,
                PlayerDamageResolver.Resolve(false, true, true, true, true, Vector3.zero, Vector3.forward, front, _dmg),
                "回避の無敵が最優先");
        }

        [Test]
        public void ParryThenAttackIsRiposte()
        {
            Tick(guard: true);
            _model.StartParry(_guard);
            Assert.IsTrue(_model.IsParrying);
            Assert.IsFalse(_model.IsParryWindow, "成功したら受付は閉じる");
            Tick(parryNt: 0.2f);
            Assert.IsTrue(_model.IsParrying, "弾いた直後は硬直");
            Tick(attack: true, parryNt: 0.3f);
            Assert.IsFalse(_model.IsParrying, "攻撃で硬直をキャンセル");
            Assert.AreEqual(PlayerModel.RiposteStep, _model.AttackStep.CurrentValue, "致命の反撃");
        }

        [Test]
        public void RiposteWindowExpires()
        {
            _model.StartParry(_guard);
            Tick(parryNt: _guard.ParryEndPoint + 0.01f);
            Assert.IsFalse(_model.IsParrying, "モーションの終わりで操作が戻る");
            int ticks = Mathf.CeilToInt(_guard.RiposteWindowSeconds / Dt) + 2;
            for (int i = 0; i < ticks; i++) Tick();
            Tick(attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "受付を過ぎたら普通の 1 段目");
        }
    }
}

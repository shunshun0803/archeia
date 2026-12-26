using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>状況で変わる攻撃（高所からの斬り下ろし・回避直後の反撃「見切り」）の単体テスト。</summary>
    public class SituationalAttackTests
    {
        const float Dt = 0.02f;
        PlayerModel _model;

        [SetUp]
        public void SetUp() => _model = new PlayerModel();

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(bool grounded, bool attack = false, bool jump = false, float airNt = -1f)
        {
            return _model.Tick(
                moveDirWorld: Vector3.zero,
                inputMagnitude01: 0f,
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
                grounded: grounded,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt,
                jumpPressed: jump,
                airNormalizedTime: airNt,
                air: PlayerAirSettings.Default);
        }

        /// <summary>足場から落ちて drop(m) 落ちる。</summary>
        void FallFor(float drop)
        {
            float y = 0f;
            for (int i = 0; i < 1000 && y > -drop; i++) y += Tick(grounded: false).y;
        }

        [Test]
        public void PlungeHeightScale_GrowsWithHeight()
        {
            Assert.AreEqual(1f, PlayerPresenter.PlungeHeightScale(1.8f), 1e-4f, "ふつうのジャンプの急降下は等倍");
            Assert.AreEqual(1f, PlayerPresenter.PlungeHeightScale(PlayerModel.PlungeFromFallHeight), 1e-4f);
            Assert.AreEqual(1.75f, PlayerPresenter.PlungeHeightScale(5f), 1e-4f);
            Assert.AreEqual(2.5f, PlayerPresenter.PlungeHeightScale(12f), 1e-4f, "上限 2.5 倍");
        }

        [Test]
        public void FallingFromHeight_AttackBecomesPlunge()
        {
            FallFor(3f);
            Tick(grounded: false, attack: true);
            Assert.AreEqual(PlayerAirAction.Plunge, _model.AirAction.CurrentValue, "高い所から落ちている途中の □ は斬り下ろし");
        }

        [Test]
        public void SmallFall_AttackIsAirAttack()
        {
            FallFor(0.8f);
            Tick(grounded: false, attack: true);
            Assert.AreEqual(PlayerAirAction.Attack1, _model.AirAction.CurrentValue, "少し落ちただけなら空中攻撃");
        }

        [Test]
        public void Plunge_RecordsFallHeight()
        {
            FallFor(3f);
            Tick(grounded: false, attack: true);
            // 溜め（宙で止まる）→ 真下へ。さらに 4m 落ちてから着地。
            float y = 0f;
            for (int i = 0; i < 200 && y > -4f; i++) y += Tick(grounded: false).y;
            int serial = _model.PlungeImpactSerial;
            Tick(grounded: true);
            Assert.AreEqual(serial + 1, _model.PlungeImpactSerial);
            Assert.Greater(_model.LastPlungeHeight, 6f, "落ち始めから地面までの高さ");
        }

        [Test]
        public void DodgeCounter_AttackIsRiposteMarkedAsDodgeCounter()
        {
            _model.OpenDodgeCounter();
            Tick(grounded: true, attack: true);
            Assert.AreEqual(PlayerModel.RiposteStep, _model.AttackStep.CurrentValue, "すり抜けた直後の攻撃は見切り（致命の反撃の段）");
            Assert.IsTrue(_model.IsDodgeCounter);
        }

        [Test]
        public void DodgeCounter_Expires()
        {
            _model.OpenDodgeCounter();
            for (int i = 0; i < Mathf.CeilToInt(PlayerModel.DodgeCounterWindowSeconds / Dt) + 2; i++) Tick(grounded: true);
            Tick(grounded: true, attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "受付が切れたらふつうの 1 段目");
        }

        [Test]
        public void ParryRiposte_IsNotDodgeCounter()
        {
            _model.OpenDodgeCounter();
            _model.StartParry(PlayerGuardSettings.Default);
            Tick(grounded: true, attack: true);
            Assert.AreEqual(PlayerModel.RiposteStep, _model.AttackStep.CurrentValue);
            Assert.IsFalse(_model.IsDodgeCounter, "パリィからの反撃は断罪");
        }
    }
}

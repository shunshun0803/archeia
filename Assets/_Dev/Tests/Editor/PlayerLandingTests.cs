using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 着地の重さ（落ちた高さで Light / Medium / Heavy、重い着地の硬直と回避での抜け）の単体テスト。
    /// 落ちた高さは Model が足していく移動量から測るので、宙を Tick して返った移動量の合計で高さを作る。
    /// </summary>
    public class PlayerLandingTests
    {
        const float Dt = 0.02f;
        PlayerModel _model;

        [SetUp]
        public void SetUp() => _model = new PlayerModel();

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(bool grounded, bool jump = false, bool attack = false, bool evade = false, float input = 0f)
        {
            return _model.Tick(
                moveDirWorld: input > 0f ? Vector3.forward : Vector3.zero,
                inputMagnitude01: input,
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
                jumpPressed: jump,
                air: PlayerAirSettings.Default);
        }

        /// <summary>足場から落ちて、drop(m) 落ちたら着地する。</summary>
        void FallAndLand(float drop)
        {
            float y = 0f;
            for (int i = 0; i < 1000 && y > -drop; i++) y += Tick(grounded: false).y;
            Tick(grounded: true);
        }

        [Test]
        public void WeightThresholds()
        {
            Assert.AreEqual(LandWeight.Light, PlayerModel.LandWeightFor(2f));
            Assert.AreEqual(LandWeight.Medium, PlayerModel.LandWeightFor(4f));
            Assert.AreEqual(LandWeight.Heavy, PlayerModel.LandWeightFor(7f));
        }

        [Test]
        public void NormalJump_IsLightWithoutLock()
        {
            float y = Tick(grounded: true, jump: true).y;
            // 跳んで、元の高さへ戻ってきた所で着地する。
            for (int i = 0; i < 200 && (i < 5 || y > 0f); i++) y += Tick(grounded: false).y;
            Tick(grounded: true);
            Assert.AreEqual(LandWeight.Light, _model.LastLandWeight, "その場のジャンプ（1.8m 上がって戻る）は軽い着地");
            Assert.IsFalse(_model.IsLandingLocked);
        }

        [Test]
        public void MediumDrop_IsMedium()
        {
            FallAndLand(4f);
            Assert.AreEqual(LandWeight.Medium, _model.LastLandWeight);
            Assert.IsTrue(_model.IsLandingLocked);
        }

        [Test]
        public void HeavyDrop_LocksAttackAndMovement_ThenReleases()
        {
            FallAndLand(7.5f);
            Assert.AreEqual(LandWeight.Heavy, _model.LastLandWeight);
            Assert.Greater(_model.LastFallHeight, 6f);

            var m = Tick(grounded: true, attack: true, input: 1f);
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "硬直の間は攻撃が出ない");
            Assert.AreEqual(0f, new Vector3(m.x, 0f, m.z).magnitude, 1e-4f, "Heavy は踏ん張って動かない");

            for (int i = 0; i < 40; i++) Tick(grounded: true);
            Assert.IsFalse(_model.IsLandingLocked, "硬直は時間で抜ける");
            Tick(grounded: true, attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "抜けたら攻撃できる");
        }

        [Test]
        public void HeavyDrop_EvadeCancelsLock()
        {
            FallAndLand(7.5f);
            Tick(grounded: true, evade: true);
            Assert.IsFalse(_model.IsLandingLocked, "回避で硬直を抜けられる");
            Assert.AreNotEqual(0, _model.EvadeDir.CurrentValue, "回避が出る");
        }
    }
}

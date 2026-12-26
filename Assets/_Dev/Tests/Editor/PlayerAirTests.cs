using NUnit.Framework;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// ジャンプ・空中攻撃・急降下斬り（PlayerModel の空中 FSM）と、雑魚のお手玉（GruntModel の juggle）の単体テスト。
    /// 実 Animator 無しで、クリップ進捗と接地を手で与えて状態遷移を検証する。
    /// </summary>
    public class PlayerAirTests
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

        Vector3 Tick(bool grounded = false, bool jump = false, bool attack = false, bool heavy = false, float airNt = -1f,
                     int skill = 0, float skillNt = -1f, float attackNt = -1f)
        {
            return _model.Tick(
                moveDirWorld: Vector3.zero,
                inputMagnitude01: 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: attackNt,
                evadePressed: false,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: skill,
                skillNormalizedTime: skillNt,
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
            Tick(); // 踏み切った直後（宙）
        }

        [Test]
        public void Cable_HangsStill_ThenReleaseEntersAir_SoAirAttacksAndPlungeFollow()
        {
            Assert.IsTrue(_model.StartCable());
            Assert.IsTrue(_model.IsOnCable);
            var m = Tick(grounded: false);
            Assert.AreEqual(Vector3.zero, m, "電線にぶら下がっている間はモデルは動かさない（位置は FortressPresenter）");
            _model.ReleaseCable(new Vector3(0f, 0f, 10f));
            Assert.IsFalse(_model.IsOnCable);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "離れたら通常の空中の状態");
            Assert.IsTrue(_model.IsAirborne);
            Tick(grounded: false, attack: true);
            Assert.AreEqual(1, _model.AirAttackStep, "続けて空中攻撃が出せる");
        }

        [Test]
        public void Cable_CannotStartWhileScripted()
        {
            Assert.IsTrue(_model.StartCable());
            Assert.IsFalse(_model.StartCable(), "二重には始まらない");
        }

        [Test]
        public void Jump_RisesThenLandsOnGround()
        {
            var m = Tick(grounded: true, jump: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air);
            Assert.IsTrue(_model.AirStartedFromGround, "地上から踏み切った");
            Assert.Greater(m.y, 0f, "上へ跳ぶ（v = √(2gh)）");
            // 頂点を越えて落ちるまで宙を進める。
            for (int i = 0; i < 60; i++) Tick();
            int land = _model.LandSerial;
            Tick(grounded: true);
            Assert.AreEqual(PlayerAirAction.None, Air, "落ちてきて接地したら地上へ");
            Assert.AreEqual(land + 1, _model.LandSerial, "着地のモーションの合図");
        }

        [Test]
        public void Jump_NotWhileAttacking()
        {
            Tick(grounded: true, attack: true);
            Assert.AreNotEqual(0, _model.AttackStep.CurrentValue);
            Tick(grounded: true, jump: true, attackNt: 0.1f);
            Assert.AreEqual(PlayerAirAction.None, Air, "攻撃中はジャンプしない");
        }

        [Test]
        public void AirCombo_ChainsThreeHitsWithHitWindows()
        {
            JumpUp();
            int swing = _model.SwingId;
            Tick(attack: true);
            Assert.AreEqual(PlayerAirAction.Attack1, Air);
            Assert.AreEqual(swing + 1, _model.SwingId, "新しい一振り");
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "地上のコンボは動かない");
            Tick(airNt: 0.35f); // Frank Air_Attack01 の当たり区間 0.28〜0.47（2026-11-16 試遊 4 で戻した）
            Assert.IsTrue(_model.IsHitActive, "当たり区間（斬り上げ）");
            Tick(attack: true, airNt: 0.4f);
            Assert.AreEqual(PlayerAirAction.Attack1, Air, "つなぐ点までは今の段");
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Attack2, Air, "先行入力で 2 段目");
            Tick(attack: true, airNt: 0.3f);
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Attack3, Air);
            Tick(attack: true, airNt: 0.3f);
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Attack3, Air, "3 段目の先は無い");
            Tick(airNt: 0.8f);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "振り終わったら落下中へ");
            Tick(attack: true);
            Assert.AreEqual(PlayerAirAction.Jump, Air, "1 回の滞空で出せるのは 3 回まで");
        }

        [Test]
        public void AirAttack_HopsUpAndFallsSlowly()
        {
            JumpUp();
            for (int i = 0; i < 40; i++) Tick(); // 落ち始めるまで
            var m = Tick(attack: true);
            Assert.Greater(m.y, 0f, "振り始めに少し浮く");
            Tick(airNt: 0.3f);
            var slow = Tick(airNt: 0.32f);
            Assert.Greater(slow.y, -PlayerMoveSettings.Default.Gravity * Dt * Dt * 20f, "振っている間は重力が弱い");
        }

        [Test]
        public void Plunge_HoversDivesAndImpacts()
        {
            JumpUp();
            Tick(heavy: true);
            Assert.AreEqual(PlayerAirAction.Plunge, Air);
            var hover = Tick();
            Assert.AreEqual(0f, hover.y, 1e-4f, "溜めの間は宙で止まる");
            for (int i = 0; i < 10; i++) Tick();
            var dive = Tick();
            Assert.AreEqual(-_air.PlungeSpeed * Dt, dive.y, 1e-3f, "真下へ突っ込む");
            int impact = _model.PlungeImpactSerial;
            Tick(grounded: true);
            Assert.AreEqual(impact + 1, _model.PlungeImpactSerial, "着地で衝撃波の合図");
            Assert.AreEqual(PlayerAirAction.PlungeLand, Air);
            Tick(grounded: true, airNt: 0.9f);
            Assert.AreEqual(PlayerAirAction.None, Air, "着地の硬直が終われば地上へ");
        }

        [Test]
        public void Plunge_FromAirComboAfterChainPoint()
        {
            JumpUp();
            Tick(attack: true);
            Tick(heavy: true, airNt: 0.3f);
            Assert.AreEqual(PlayerAirAction.Attack1, Air, "振り切るまでは空中攻撃のまま");
            Tick(airNt: 0.55f);
            Assert.AreEqual(PlayerAirAction.Plunge, Air, "空中コンボの締めに急降下");
        }

        [Test]
        public void Launcher_CancelsIntoAirCombo()
        {
            int c2 = PlayerModel.ChargeIndexBase + 2;
            Tick(grounded: true, skill: c2);
            Assert.AreEqual(c2, _model.SkillIndex.CurrentValue, "昇竜斬");
            Tick(grounded: false, attack: true, skillNt: 0.3f);
            Assert.AreEqual(PlayerAirAction.None, Air, "打ち上げる前は切り替えない");
            Tick(grounded: false, skillNt: 0.5f);
            Assert.AreEqual(PlayerAirAction.Attack1, Air, "打ち上げる前に押した □ を覚えていて、打ち上げた瞬間に空中攻撃へ");
            Assert.AreEqual(0, _model.SkillIndex.CurrentValue, "昇竜斬は終わる");
        }

        [Test]
        public void Falling_OffLedgeBecomesAirborneAfterGrace()
        {
            Tick(grounded: true);
            Tick();
            Assert.AreEqual(PlayerAirAction.None, Air, "少し浮いただけでは切り替えない（坂）");
            for (int i = 0; i < 12; i++) Tick();
            Assert.AreEqual(PlayerAirAction.Jump, Air, "宙にいる時間が猶予を越えたら落下中");
            Assert.IsFalse(_model.AirStartedFromGround);
        }

        [Test]
        public void HitReaction_EndsAirAction()
        {
            JumpUp();
            Tick(attack: true);
            _model.StartHitReaction(1);
            Assert.AreEqual(PlayerAirAction.None, Air, "食らったら空中の行動は打ち切り（落ちる）");
        }

        [Test]
        public void Grunt_JuggleKeepsAirborneAndLauncherGoesUp()
        {
            var g = new GruntModel();
            g.Spawn(GruntSettings.Default);
            g.Hit(1f, Vector3.forward, false, true, Vector3.zero, juggle: true);
            Assert.AreEqual(GruntState.Launched, g.State);
            Assert.GreaterOrEqual(g.KnockVelocity.y, GruntModel.JuggleLaunchUpSpeed, "昇竜斬は真上へ打ち上げる");
            Assert.Less(new Vector3(g.KnockVelocity.x, 0f, g.KnockVelocity.z).magnitude, 3f, "遠くへ飛ばさない");

            g.Hit(1f, Vector3.forward, false, false, Vector3.zero, juggle: true);
            Assert.AreEqual(GruntState.Launched, g.State);
            Assert.AreEqual(GruntModel.JuggleUpSpeed, g.KnockVelocity.y, 1e-4f, "空中で斬られたら浮き直す");

            var ground = new GruntModel();
            ground.Spawn(GruntSettings.Default);
            ground.Hit(1f, Vector3.forward, false, false, Vector3.zero, juggle: true);
            Assert.AreEqual(GruntState.Flinch, ground.State, "地上の相手には普通の一撃（のけぞり）");
        }
    }
}

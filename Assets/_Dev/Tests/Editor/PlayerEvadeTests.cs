using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// PlayerModel の「回避(QuickShift) FSM」と方向量子化の単体テスト。
    ///
    /// 回避終了は実アニメの再生進捗(evadeNormalizedTime)に同期させているので、
    /// テストでは進捗値を手で与えて（実 Animator 無しで）開始・終了・dodge-cancel を検証する。
    /// 方向(1=F,2=B,3=L,4=R)は <see cref="PlayerModel.ResolveEvadeDir"/> が純粋計算なので直接テストする。
    ///
    /// 設定：EndPoint=0.6 / MaxEvadeSeconds=2。evadeNormalizedTime に -1 を与えると
    /// 「まだ Evade ステートに入っていない（遷移中）」を表し、FSM は判定を保留する。
    /// </summary>
    public class PlayerEvadeTests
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
            _ev = PlayerEvadeSettings.Default; // EndPoint 0.6 / MaxEvadeSeconds 2
            _guard = PlayerGuardSettings.Default;
            _skill = PlayerSkillSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        /// <summary>1 フレーム進める汎用ヘルパー。キャラ向きは常に世界 forward 固定。</summary>
        void Tick(
            bool evadePressed = false,
            float evadeNt = -1f,
            Vector3 moveDir = default,
            bool attackPressed = false,
            float attackNt = -1f,
            bool grounded = true,
            float dt = Dt)
        {
            _model.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
                sprintTogglePressed: false,
                attackPressed: attackPressed,
                attackNormalizedTime: attackNt,
                evadePressed: evadePressed,
                evadeNormalizedTime: evadeNt,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: grounded,
                s: _move,
                atk: _atk,
                ev: _ev,
                g: _guard,
                sk: _skill,
                deltaTime: dt);
        }

        int Dir => _model.EvadeDir.CurrentValue;
        int Step => _model.AttackStep.CurrentValue;

        // ===== 方向量子化（キャラ向き= world forward, 右= world right）=====

        [Test]
        public void ResolveDir_ForwardInput_ReturnsF()
        {
            Assert.AreEqual(1, PlayerModel.ResolveEvadeDir(Vector3.forward, Vector3.forward));
        }

        [Test]
        public void ResolveDir_BackInput_ReturnsB()
        {
            Assert.AreEqual(2, PlayerModel.ResolveEvadeDir(Vector3.back, Vector3.forward));
        }

        [Test]
        public void ResolveDir_LeftInput_ReturnsL()
        {
            Assert.AreEqual(3, PlayerModel.ResolveEvadeDir(Vector3.left, Vector3.forward));
        }

        [Test]
        public void ResolveDir_RightInput_ReturnsR()
        {
            Assert.AreEqual(4, PlayerModel.ResolveEvadeDir(Vector3.right, Vector3.forward));
        }

        [Test]
        public void ResolveDir_NeutralInput_DefaultsToF()
        {
            // ニュートラル（入力なし）は前方ステップ（ユーザー決定）。
            Assert.AreEqual(1, PlayerModel.ResolveEvadeDir(Vector3.zero, Vector3.forward));
        }

        // ===== FSM =====

        [Test]
        public void IdleStaysAtZero()
        {
            for (int i = 0; i < 10; i++) Tick();
            Assert.AreEqual(0, Dir);
        }

        [Test]
        public void PressStartsEvade()
        {
            Tick(evadePressed: true, moveDir: Vector3.right);
            Assert.AreEqual(4, Dir, "右入力で R 回避が始まる");
        }

        [Test]
        public void EvadeRequiresGrounded()
        {
            // 空中では回避を開始しない（接地必須）。
            Tick(evadePressed: true, grounded: false);
            Assert.AreEqual(0, Dir);
        }

        [Test]
        public void EvadeEndsAtEndPoint()
        {
            Tick(evadePressed: true, moveDir: Vector3.forward); // 開始（F）
            Tick(evadeNt: 0.5f); // 途中（EndPoint 0.6 未満）
            Assert.AreEqual(1, Dir, "EndPoint 未満では終了しない");
            Tick(evadeNt: 0.9f); // EndPoint(0.6) 超え
            Assert.AreEqual(0, Dir);
        }

        [Test]
        public void DodgeCancelsAttack()
        {
            // 攻撃を1段目まで進めてから回避入力 → コンボはキャンセルされ、回避が始まる。
            Tick(attackPressed: true);
            Assert.AreEqual(1, Step, "前提: 攻撃が始まっている");

            Tick(evadePressed: true, moveDir: Vector3.back);
            Assert.AreEqual(0, Step, "回避で攻撃コンボがキャンセルされる");
            Assert.AreEqual(2, Dir, "後ろ入力で B 回避へ移行");
        }

        [Test]
        public void AttackIgnoredDuringEvade()
        {
            Tick(evadePressed: true, moveDir: Vector3.forward); // 回避開始
            // 回避中の攻撃入力は無視される（回避が最優先）。
            Tick(attackPressed: true, evadeNt: 0.3f);
            Assert.AreEqual(0, Step, "回避中は攻撃が立たない");
            Assert.AreEqual(1, Dir, "回避は継続");
        }

        [Test]
        public void SafetyValveEndsEvade()
        {
            Tick(evadePressed: true, moveDir: Vector3.forward); // 開始
            // 進捗が取れない(-1)まま MaxEvadeSeconds(2) を超えたら強制終了。
            Tick(evadeNt: -1f, dt: 1f); // timer 1
            Assert.AreEqual(1, Dir, "安全弁未満では継続");
            Tick(evadeNt: -1f, dt: 1f); // timer 2 >= 2 → 終了
            Assert.AreEqual(0, Dir);
        }
    }
}

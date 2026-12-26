using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// PlayerModel の「攻撃コンボ FSM」の単体テスト。
    /// コンボ送り/終了は実アニメの再生進捗(normalizedTime)に同期させているので、
    /// テストでは進捗値を手で与えて（実 Animator 無しで）段送りロジックを検証する。
    ///
    /// 設定は PlayerAttackSettings.Default（段別 ChainPoint / EndPoint / MaxCombo=4、ダッシュ攻撃＝段 5）。
    /// normalizedTime に -1 を与えると「まだ当該 Attack ステートに入っていない（遷移中）」を表し、
    /// FSM は判定を保留する。dt は小さく与えて安全弁(MaxAttackSeconds)が誤発火しないようにする。
    /// </summary>
    public class PlayerComboTests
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
            _guard = PlayerGuardSettings.Default;
            _skill = PlayerSkillSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        /// <summary>移動入力ゼロ・接地ありで 1 フレーム進める。攻撃入力と進捗だけ可変（回避入力は無し）。</summary>
        void Tick(bool attackPressed, float attackNormalizedTime)
        {
            _model.Tick(
                moveDirWorld: Vector3.zero,
                inputMagnitude01: 0f,
                sprintTogglePressed: false,
                attackPressed: attackPressed,
                attackNormalizedTime: attackNormalizedTime,
                evadePressed: false,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: _move,
                atk: _atk,
                ev: _ev,
                g: _guard,
                sk: _skill,
                deltaTime: Dt);
        }

        int Step => _model.AttackStep.CurrentValue;

        [Test]
        public void IdleStaysAtStepZero()
        {
            for (int i = 0; i < 10; i++) Tick(attackPressed: false, attackNormalizedTime: -1f);
            Assert.AreEqual(0, Step);
        }

        [Test]
        public void PressStartsFirstAttack()
        {
            Tick(attackPressed: true, attackNormalizedTime: -1f);
            Assert.AreEqual(1, Step);
        }

        [Test]
        public void WaitsWhileNotInAttackState()
        {
            // 攻撃開始直後、まだ Attack ステートに入場できていない(nt=-1)間は段を維持して待つ。
            Tick(attackPressed: true, attackNormalizedTime: -1f);
            for (int i = 0; i < 3; i++) Tick(attackPressed: false, attackNormalizedTime: -1f);
            Assert.AreEqual(1, Step);
        }

        [Test]
        public void SingleAttackEndsAtEndPoint()
        {
            Tick(attackPressed: true, attackNormalizedTime: -1f); // 1 段目開始
            // 追加入力なしでクリップを進める。EndPoint 到達でコンボ終了。
            Tick(attackPressed: false, attackNormalizedTime: 0.3f);
            Tick(attackPressed: false, attackNormalizedTime: 0.6f);
            Assert.AreEqual(1, Step, "EndPoint 未満では終了しない");
            Tick(attackPressed: false, attackNormalizedTime: 0.96f);
            Assert.AreEqual(0, Step);
        }

        [Test]
        public void BufferedPressChainsAtChainPoint()
        {
            Tick(attackPressed: true, attackNormalizedTime: -1f); // 1 段目開始
            Tick(attackPressed: true, attackNormalizedTime: 0.1f); // 早めに先行入力（まだ ChainPoint 未満）
            Assert.AreEqual(1, Step, "ChainPoint 未満では繋がない");
            Tick(attackPressed: false, attackNormalizedTime: 0.6f); // ChainPoint 超え → 即次段
            Assert.AreEqual(2, Step);
        }

        [Test]
        public void ComboIsCappedAtMaxCombo()
        {
            Tick(attackPressed: true, attackNormalizedTime: -1f); // 1 段目開始
            // 進捗を ChainPoint 超えで押し続けても MaxCombo(4) を超えない。
            for (int i = 0; i < 20; i++) Tick(attackPressed: true, attackNormalizedTime: 0.6f);
            Assert.LessOrEqual(Step, _atk.MaxCombo);
            Assert.AreEqual(4, Step, "押し続ければ最大段まで到達する");
        }

        [Test]
        public void FullComboReachesMaxThenEnds()
        {
            Tick(attackPressed: true, attackNormalizedTime: -1f); // 1 段目
            // 各段：先行入力 → ChainPoint 超えで次段、を 4 段目まで。
            for (int stage = 1; stage <= 3; stage++)
            {
                Tick(attackPressed: true, attackNormalizedTime: 0.1f);  // 次段をバッファ
                Tick(attackPressed: false, attackNormalizedTime: 0.6f); // ChainPoint 超え → 次段
            }
            Assert.AreEqual(4, Step, "4 段目まで繋がるはず");

            // 4 段目はこれ以上繋がらないので、EndPoint で終了。
            Tick(attackPressed: false, attackNormalizedTime: 0.3f);
            Tick(attackPressed: false, attackNormalizedTime: 0.96f);
            Assert.AreEqual(0, Step, "最終段の後はロコモーションへ戻る");
        }

        [Test]
        public void ChainPointsArePerStep()
        {
            // 段別 ChainPoint が効いていることを確認する（値は PlayerAttackSettings.Default から読む）。
            float c12 = _atk.ChainPoint1to2, c23 = _atk.ChainPoint2to3;

            Tick(attackPressed: true, attackNormalizedTime: -1f);           // step1 開始
            Tick(attackPressed: true, attackNormalizedTime: c12 - 0.05f);   // 先行入力、しきい値の手前
            Assert.AreEqual(1, Step, "1→2 はしきい値の手前では繋がない");
            Tick(attackPressed: false, attackNormalizedTime: c12 + 0.01f);
            Assert.AreEqual(2, Step, "しきい値を越えたら繋がる");

            Tick(attackPressed: true, attackNormalizedTime: 0.05f);         // 先行入力
            Assert.AreEqual(2, Step);
            Tick(attackPressed: false, attackNormalizedTime: c23 + 0.01f);
            Assert.AreEqual(3, Step, "2→3 は 2 段目のしきい値で繋がる");
        }

        /// <summary>前へ移動しながら 1 フレーム（スプリントの切り替え・攻撃入力つき）。</summary>
        void TickMoving(bool sprintToggle, bool attackPressed, float attackNormalizedTime = -1f)
        {
            _model.Tick(
                moveDirWorld: Vector3.forward,
                inputMagnitude01: 1f,
                sprintTogglePressed: sprintToggle,
                attackPressed: attackPressed,
                attackNormalizedTime: attackNormalizedTime,
                evadePressed: false,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: _move,
                atk: _atk,
                ev: _ev,
                g: _guard,
                sk: _skill,
                deltaTime: Dt);
        }

        [Test]
        public void SprintAttackIsDashAttackThenChainsToStep2()
        {
            TickMoving(sprintToggle: true, attackPressed: false);
            TickMoving(sprintToggle: false, attackPressed: false);
            Assume.That(_model.IsSprinting.CurrentValue, "前提: スプリント中");
            TickMoving(sprintToggle: false, attackPressed: true);
            Assert.AreEqual(PlayerModel.DashAttackStep, Step, "スプリント中の攻撃はダッシュ攻撃");

            Tick(attackPressed: true, attackNormalizedTime: 0.2f);          // 先行入力
            Assert.AreEqual(PlayerModel.DashAttackStep, Step);
            Tick(attackPressed: false, attackNormalizedTime: _atk.ChainPointDash + 0.01f);
            Assert.AreEqual(2, Step, "ダッシュ攻撃から通常コンボの 2 段目へ");
        }

        /// <summary>強攻撃のボタンつきで 1 フレーム（ルートモーションも与えられる）。</summary>
        Vector3 TickHeavy(bool attackPressed, bool heavyPressed, float attackNormalizedTime, Vector3 root = default)
        {
            return _model.Tick(
                moveDirWorld: Vector3.zero, inputMagnitude01: 0f, sprintTogglePressed: false,
                attackPressed: attackPressed, attackNormalizedTime: attackNormalizedTime,
                evadePressed: false, evadeNormalizedTime: -1f, characterForward: Vector3.forward,
                skillPressedIndex: 0, skillNormalizedTime: -1f, guardHeld: false,
                rootMotionDelta: root, grounded: true,
                s: _move, atk: _atk, ev: _ev, g: _guard, sk: _skill, deltaTime: Dt,
                heavyPressed: heavyPressed, heavyAtk: PlayerAttackSettings.HeavyDefault);
        }

        [Test]
        public void HeavyButton_IsSingleHit_NoChaining_ThenLightComboFromStep1()
        {
            // 2026-11-15 試遊：強攻撃コンボ（△△△△）は廃止。△ は単発（1 段目）だけ。
            TickHeavy(false, true, -1f);
            Assert.AreEqual(1, Step);
            Assert.IsTrue(_model.IsHeavyCombo, "△ で始めたら強攻撃（単発）");

            // 振りの途中で △・□ を押しても次の段へは続かない（先行入力に数えない）。
            var heavy = PlayerAttackSettings.HeavyDefault;
            TickHeavy(false, true, 0.1f);
            TickHeavy(true, false, 0.2f);
            TickHeavy(false, false, heavy.ChainPoint1to2 + 0.01f);
            Assert.AreEqual(1, Step, "強攻撃は 2 段目へ続かない");

            // 終わりまで振り切るとコンボ終了。
            TickHeavy(false, false, heavy.EndPointNormalized + 0.01f);
            Assert.AreEqual(0, Step);

            // そのあと □ で通常コンボの 1 段目から。
            TickHeavy(true, false, -1f);
            Assert.AreEqual(1, Step);
            Assert.IsFalse(_model.IsHeavyCombo, "□ は通常コンボ");
        }

        [Test]
        public void AttackLungeStopsInFrontOfEnemy()
        {
            TickHeavy(true, false, -1f); // 攻撃開始
            _model.ForwardClearance = PlayerModel.AttackStopDistance + 0.1f; // 敵まであと 0.1m 踏み込める
            Vector3 motion = TickHeavy(false, false, 0.3f, new Vector3(0f, 0f, 0.5f));
            Assert.AreEqual(0.1f, motion.z, 1e-4f, "敵の手前で止まる");

            _model.ForwardClearance = float.PositiveInfinity;
            motion = TickHeavy(false, false, 0.35f, new Vector3(0f, 0f, 0.5f));
            Assert.AreEqual(0.5f * _atk.RootMotionScale, motion.z, 1e-4f, "敵がいなければそのまま踏み込む");
        }
    }
}

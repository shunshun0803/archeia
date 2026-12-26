using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 特殊攻撃の番号の枠（旧・派生攻撃。コード上は Charge）の単体テスト：コンボ中に押した強化特殊攻撃は次の段へつなぐ所まで待って出る・
    /// コストもクールダウンも無い・回避で取り消し・早めに操作を返す。
    /// </summary>
    public class ChargeAttackTests
    {
        const float Dt = 0.1f;
        PlayerModel _model;
        PlayerAttackSettings _atk;
        PlayerSkillSettings _skill;

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _atk = PlayerAttackSettings.Default;
            _skill = PlayerSkillSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        void Tick(int skill = 0, float skillNt = -1f, bool attack = false, float attackNt = -1f, bool evade = false)
        {
            _model.Tick(
                moveDirWorld: Vector3.zero,
                inputMagnitude01: 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: attackNt,
                evadePressed: evade,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: skill,
                skillNormalizedTime: skillNt,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: _atk,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: _skill,
                deltaTime: Dt);
        }

        int Index => _model.SkillIndex.CurrentValue;

        [Test]
        public void ChargeIndex_DependsOnComboStep()
        {
            // 派生攻撃の入力（□△…）は廃止。番号の枠（12〜15）は特殊攻撃の組（SpecialSet）が使う。
            Assert.AreEqual(15, PlayerModel.ChargeIndexBase + 5, "初期の強化特殊攻撃＝ランドクラッシュ（旧 C5）");
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 5, SpecialSets.Default.Ex.SkillIndex);
            Assert.IsTrue(PlayerModel.IsChargeIndex(13));
            Assert.IsFalse(PlayerModel.IsChargeIndex(PlayerModel.UltimateSkillIndex));
        }

        [Test]
        public void NeutralCharge_StartsImmediately_NoCooldown()
        {
            Tick(skill: 11);
            Assert.AreEqual(11, Index, "何もしていなければすぐ出る");
            Tick(skillNt: 0.9f);
            Assert.AreEqual(0, Index, "早めに操作を返す（0.85）");
            Tick(skill: 11);
            Assert.AreEqual(11, Index, "クールダウン無しですぐまた出せる");
        }

        [Test]
        public void ChargeDuringCombo_WaitsForChainPoint()
        {
            Tick(attack: true);                       // 1 段目
            Assert.AreEqual(1, _model.AttackStep.CurrentValue);
            Tick(skill: 12, attackNt: 0.1f);          // □△ を振りの途中で押す
            Assert.AreEqual(0, Index, "まだ振り切っていないので出さない");
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "今の振りは続ける");
            Tick(attackNt: _atk.GetChainPoint(1) + 0.01f); // 次の段へつなぐ所まで来た
            Assert.AreEqual(12, Index, "C2 が出る");
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "コンボは終わる");
        }

        [Test]
        public void QueuedAttackStep_CountsBufferedPress()
        {
            Tick(attack: true);                  // 1 段目
            Tick(attack: true, attackNt: 0.1f);  // 2 回目の □（まだ 1 段目を振っている＝先行入力）
            Assert.AreEqual(1, _model.AttackStep.CurrentValue);
            Assert.AreEqual(2, _model.QueuedAttackStep, "押した □ の数で数える");
        }

        [Test]
        public void PendingCharge_CancelledByEvade()
        {
            Tick(attack: true);
            Tick(skill: 12, attackNt: 0.1f);
            Tick(evade: true, attackNt: 0.2f);
            Assert.AreNotEqual(0, _model.EvadeDir.CurrentValue, "回避した");
            for (int i = 0; i < 10; i++) Tick();
            Assert.AreEqual(0, Index, "回避で取り消されたので、後から出ない");
        }

        [Test]
        public void ChargeEndPoint_C3toC5_ReturnControlEarlier_C2KeepsCommon()
        {
            Assert.AreEqual(0.85f, PlayerModel.ChargeEndPoint(12, 0.85f), 1e-4f, "C2 は全体の値");
            Assert.AreEqual(0.68f, PlayerModel.ChargeEndPoint(13, 0.85f), 1e-4f, "C3");
            Assert.AreEqual(0.80f, PlayerModel.ChargeEndPoint(14, 0.85f), 1e-4f, "C4");
            Assert.AreEqual(0.72f, PlayerModel.ChargeEndPoint(15, 0.85f), 1e-4f, "C5");
            Assert.AreEqual(0.5f, PlayerModel.ChargeEndPoint(15, 0.5f), 1e-4f, "全体の値の方が小さければそちら");
            // モデル経由：C3 は 0.7 で操作が戻る（0.85 まで待たない）。
            Tick(skill: 13);
            Assert.AreEqual(13, Index);
            Tick(skillNt: 0.6f);
            Assert.AreEqual(13, Index, "0.68 より前はまだ技の最中");
            Tick(skillNt: 0.7f);
            Assert.AreEqual(0, Index, "0.68 を越えたら操作を返す");
        }

        [Test]
        public void DefaultCharges_C3toC5_MatchFrankWarriorClips()
        {
            // 2026-11-16 試遊 5：C3〜C5 は Frank 剣盾（Attack04 / Skill02 / Skill03）。当たりは実測の山（C3 0.43〜0.5・C4 0.5〜0.54・C5 0.575〜0.62）に合わせ、
            // 時刻は昇順、最後の本命は吹き飛ばし、合計ダメージは従来（40 / 48 / 67）から大きく外れない。
            var expectedTotals = new[] { 40f, 42f, 66f };
            var lastTime = new[] { 0.47f, 0.69f, 0.62f };
            var mainTime = new[] { 0.47f, 0.51f, 0.585f };
            for (int c = 3; c <= 5; c++)
            {
                var strikes = PlayerSkillMoveset.DefaultCharges[c - 1];
                float prev = -1f, total = 0f;
                foreach (var st in strikes) { Assert.Greater(st.Time, prev, $"C{c} の一撃は進捗の昇順"); prev = st.Time; total += st.Damage; }
                Assert.AreEqual(expectedTotals[c - 3], total, 1e-3f, $"C{c} の合計ダメージ");
                Assert.AreEqual(lastTime[c - 3], prev, 1e-3f, $"C{c} の最後の一撃の時刻");
                bool launchAtMain = false;
                foreach (var st in strikes) if (Mathf.Abs(st.Time - mainTime[c - 3]) < 1e-3f && st.Launch) launchAtMain = true;
                Assert.IsTrue(launchAtMain, $"C{c} の本命は吹き飛ばし");
            }
        }

        [Test]
        public void SprintSpeed_Default_Is11_2_AndRatioToClipIsKept()
        {
            // ダッシュ速度を Frank Sword2 の Turbo2 の実測値に合わせ、等速で再生する。
            var m = PlayerMoveSettings.Default;
            Assert.AreEqual(11.2f, m.SprintSpeed, 1e-4f);
            Assert.AreEqual(1f, m.SprintSpeed / 11.2f, 1e-3f);
            Assert.AreEqual(1.16f, m.RunSpeed / 5.0f, 1e-3f, "走り 5.8m/s ÷ Run02 の 5.0m/s");
        }
    }
}

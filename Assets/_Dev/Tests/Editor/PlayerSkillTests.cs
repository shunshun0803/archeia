using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// PlayerModel の「特殊スキル(SS_Sp_Skill1〜3)」FSM とクールダウンの単体テスト。
    ///
    /// スキルは攻撃/回避と同じ一過性アクション。終了は実アニメ進捗(skillNormalizedTime)に同期し、
    /// スキル毎のクールダウンで再発動を制限する。優先度は 回避 > スキル > 攻撃。
    ///
    /// 設定（Default）：Cooldown1/2/3 = 3/5/8 秒、EndPoint=0.9、MaxSkillSeconds=4。
    /// </summary>
    public class PlayerSkillTests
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
            _skill = PlayerSkillSettings.Default; // CD 3/5/8 / EndPoint 0.9
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        void Tick(
            int skill = 0,
            float skillNt = -1f,
            bool attack = false,
            bool evade = false,
            Vector3 moveDir = default,
            float dt = Dt)
        {
            _model.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: -1f,
                evadePressed: evade,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: skill,
                skillNormalizedTime: skillNt,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: _move,
                atk: _atk,
                ev: _ev,
                g: _guard,
                sk: _skill,
                deltaTime: dt);
        }

        int Index => _model.SkillIndex.CurrentValue;
        int Step => _model.AttackStep.CurrentValue;
        int Dir => _model.EvadeDir.CurrentValue;
        float Speed => _model.PlanarSpeed.CurrentValue;

        [Test]
        public void PressStartsSkill()
        {
            Tick(skill: 1);
            Assert.AreEqual(1, Index);
        }

        [Test]
        public void SkillEndsAtEndPoint()
        {
            Tick(skill: 1);
            Tick(skillNt: 0.5f); // EndPoint(0.9) 未満
            Assert.AreEqual(1, Index, "EndPoint 未満では終了しない");
            Tick(skillNt: 0.95f); // EndPoint 超え
            Assert.AreEqual(0, Index);
        }

        [Test]
        public void MovementLockedDuringSkill()
        {
            // 発動中はスティック入力で動かさない（ルートモーション駆動）→ PlanarSpeed は 0。
            Tick(skill: 1, moveDir: Vector3.forward);
            Assert.AreEqual(0f, Speed, 0.001f);
        }

        [Test]
        public void CooldownBlocksRestart()
        {
            Tick(skill: 1);          // 発動（CD1=3 セット）
            Tick(skillNt: 0.95f);    // 終了
            Assert.AreEqual(0, Index);

            // 直後の再発動はクールダウン中なので不可。
            Tick(skill: 1);
            Assert.AreEqual(0, Index, "クールダウン中は再発動しない");

            // 時間を進めてクールダウンを空ける（dt=1 を4回 ≒ 4秒）。
            for (int i = 0; i < 4; i++) Tick(dt: 1f);
            Tick(skill: 1);
            Assert.AreEqual(1, Index, "クールダウン経過後は再発動できる");
        }

        [Test]
        public void EvadeCancelsSkill()
        {
            Tick(skill: 1);
            Assert.AreEqual(1, Index);
            // スキル中に回避入力 → スキルをキャンセルして回避へ（回避 > スキル）。
            Tick(evade: true);
            Assert.AreEqual(0, Index, "回避でスキルがキャンセルされる");
            Assert.AreNotEqual(0, Dir, "回避が始まっている");
        }

        [Test]
        public void SkillCancelsCombo()
        {
            Tick(attack: true);
            Assert.AreEqual(1, Step, "前提: 攻撃が始まっている");
            // コンボの途中でもスキルを出せる（コンボは打ち切り）。
            Tick(skill: 1, attack: false);
            Assert.AreEqual(1, Index, "攻撃中からスキルへつなげる");
            Assert.AreEqual(0, Step, "コンボは終わる");
        }

        [Test]
        public void UltimateStartsFromComboAndIgnoresCooldown()
        {
            Tick(attack: true);
            Tick(skill: PlayerModel.UltimateSkillIndex);
            Assert.AreEqual(PlayerModel.UltimateSkillIndex, Index);
            Assert.IsTrue(_model.IsUltimate);
            Assert.AreEqual(0, Step);
            Tick(skillNt: 0.95f);
            Assert.AreEqual(0, Index, "終わりの進捗で戻る");
            Assert.IsFalse(_model.IsUltimate);
        }

        [Test]
        public void AttackIgnoredDuringSkill()
        {
            Tick(skill: 1);
            // スキル中の攻撃入力は無視（スキルが攻撃より優先）。
            Tick(attack: true, skillNt: 0.3f);
            Assert.AreEqual(0, Step, "スキル中は攻撃が立たない");
            Assert.AreEqual(1, Index, "スキルは継続");
        }
    }
}

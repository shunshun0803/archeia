using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 致命の一撃（ダウンしたボス・武将へのとどめ）の単体テスト。
    /// ボス側：ダウン中だけ・1 回のダウンに 1 回・とどめの間は起き上がらない・刺された後は起き上がる。
    /// プレイヤー側：始められる条件・突き下ろしの瞬間に 1 回だけ合図・終わったら動ける。
    /// </summary>
    public class DeathblowTests
    {
        const float Dt = 0.1f;

        static List<BossAttackDefinition> Moves() => new()
        {
            new BossAttackDefinition
            {
                Name = "Claw", StateName = "Attack1", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 60),
                Weight = 1, TrackUntil = 0.3f, TrackTurnSpeed = 180, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "ClawR", Window = new Vector2(0.4f, 0.6f), Damage = 20 } },
            },
        };

        BossSettings _s;
        BossModel _boss;

        [SetUp]
        public void SetUp()
        {
            _s = BossSettings.Default;
            _s.ObserveSeconds = new Vector2(0.2f, 0.2f);
            _s.FlightChance = 0f;
            _s.EntranceFromSky = false;
            _s.StrafeChance = 0f;
            _boss = new BossModel();
            _boss.Initialize(_s, Moves(), seed: 1);
        }

        [TearDown]
        public void TearDown() => _boss.Dispose();

        void Tick(float nt = -1f) => _boss.Tick(new BossSenses(3f, 0f, nt), Dt);

        /// <summary>眠り→咆哮→様子見→体幹を削りきってダウンさせる。</summary>
        void KnockDown()
        {
            Tick();
            Tick(0.95f);
            for (int i = 0; i < 20 && _boss.State.CurrentValue != BossState.KnockdownStart; i++) _boss.ApplyDamage(1f, 20f);
            Assert.AreEqual(BossState.KnockdownStart, _boss.State.CurrentValue);
        }

        [Test]
        public void Boss_OnlyWhileKnockedDown()
        {
            Tick();
            Tick(0.95f);
            Assert.IsFalse(_boss.CanDeathblow, "立っている間は刺せない");
            Assert.IsFalse(_boss.ApplyDeathblow(100f));
            KnockDown();
            Assert.IsTrue(_boss.CanDeathblow, "倒れ込みの途中から刺せる");
        }

        [Test]
        public void Boss_OncePerKnockdownWithKnockdownMultiplier()
        {
            KnockDown();
            float before = _boss.Hp.CurrentValue;
            Assert.IsTrue(_boss.ApplyDeathblow(100f));
            Assert.AreEqual(before - 100f * _s.KnockdownDamageMultiplier, _boss.Hp.CurrentValue, 1e-3f, "ダウン中の倍率が掛かる");
            Assert.IsFalse(_boss.CanDeathblow, "1 回のダウンに 1 回");
            Assert.IsFalse(_boss.ApplyDeathblow(100f));
        }

        [Test]
        public void Boss_WaitsDuringDeathblowThenRises()
        {
            KnockDown();
            Tick(0.96f);
            Assert.AreEqual(BossState.KnockdownLoop, _boss.State.CurrentValue);
            // 倒れている残りが短い時にとどめを始めても、とどめの間は起き上がらない。
            for (int i = 0; i < Mathf.RoundToInt(_s.KnockdownSeconds / Dt) - 2; i++) Tick();
            _boss.BeginDeathblow(1.5f);
            for (int i = 0; i < 10; i++) Tick();
            Assert.AreEqual(BossState.KnockdownLoop, _boss.State.CurrentValue, "とどめのモーションの間は倒れたまま");
            Assert.IsTrue(_boss.ApplyDeathblow(50f));
            for (int i = 0; i < Mathf.CeilToInt(BossModel.DeathblowRiseDelay / Dt) + 1; i++) Tick();
            Assert.AreEqual(BossState.KnockdownEnd, _boss.State.CurrentValue, "刺された後は起き上がる");
        }

        [Test]
        public void Boss_NextKnockdownAllowsAnother()
        {
            KnockDown();
            _boss.ApplyDeathblow(10f);
            Tick(0.96f);
            for (int i = 0; i < 10; i++) Tick();
            Tick(0.96f); // 起き上がり終わり → 様子見
            for (int i = 0; i < 20 && _boss.State.CurrentValue != BossState.KnockdownStart; i++) _boss.ApplyDamage(1f, 20f);
            Assert.IsTrue(_boss.CanDeathblow, "次のダウンでまた刺せる");
        }

        [Test]
        public void Player_StartsAndSignalsHitOnce()
        {
            var p = new PlayerModel();
            Assert.IsTrue(p.StartDeathblow());
            Assert.AreEqual(PlayerScriptedAction.Deathblow, p.ScriptedAction);
            Assert.IsFalse(p.StartDeathblow(), "最中は重ねられない");

            Vector3 motion = TickPlayer(p, 0.3f, Vector3.forward);
            Assert.AreEqual(0f, new Vector2(motion.x, motion.z).magnitude, 1e-4f, "最中は動けない");
            Assert.IsFalse(p.ConsumeDeathblowHit());
            TickPlayer(p, PlayerModel.DeathblowHitPoint + 0.01f, Vector3.zero);
            Assert.IsTrue(p.ConsumeDeathblowHit(), "突き下ろしの瞬間");
            Assert.IsFalse(p.ConsumeDeathblowHit(), "1 回だけ");
            TickPlayer(p, PlayerModel.DeathblowEndPoint + 0.01f, Vector3.zero);
            Assert.AreEqual(PlayerScriptedAction.None, p.ScriptedAction, "終わったら動ける");
            p.Dispose();
        }

        [Test]
        public void Player_ExecutionHitsInOrderThenHandsBackControl()
        {
            // とどめの組み（2026-10-25）：途中の斬撃 3 つ → 仕留める一撃、どれも 1 回ずつ順番に。
            var p = new PlayerModel();
            Assert.IsTrue(p.StartExecution());
            Assert.AreEqual(PlayerScriptedAction.Execution, p.ScriptedAction);
            Assert.IsFalse(p.StartExecution(), "最中は重ねられない");
            TickPlayer(p, 0.1f, Vector3.zero);
            Assert.AreEqual(-1, p.ConsumeExecutionHit());
            var pts = PlayerModel.ExecutionHitPoints;
            for (int i = 0; i < pts.Length; i++)
            {
                TickPlayer(p, pts[i] + 0.01f, Vector3.zero);
                Assert.AreEqual(i, p.ConsumeExecutionHit(), "一撃 " + i);
                Assert.AreEqual(-1, p.ConsumeExecutionHit(), "1 回だけ");
            }
            TickPlayer(p, PlayerModel.ExecutionEndPoint + 0.01f, Vector3.zero);
            Assert.AreEqual(PlayerScriptedAction.None, p.ScriptedAction, "終わったら動ける");
            p.Dispose();
        }

        [Test]
        public void Player_CancelsComboButNotEvade()
        {
            var p = new PlayerModel();
            TickPlayer(p, -1f, Vector3.zero, attack: true);
            Assert.AreNotEqual(0, p.AttackStep.CurrentValue);
            Assert.IsTrue(p.StartDeathblow(), "通常コンボの途中でもとどめに切り替わる");
            Assert.AreEqual(0, p.AttackStep.CurrentValue, "コンボは打ち切り");
            p.Dispose();

            var q = new PlayerModel();
            TickPlayer(q, -1f, Vector3.zero, evade: true);
            Assert.AreNotEqual(0, q.EvadeDir.CurrentValue);
            Assert.IsFalse(q.StartDeathblow(), "回避中は出せない");
            q.Dispose();
        }

        static Vector3 TickPlayer(PlayerModel p, float scriptedNt, Vector3 moveDir, bool attack = false, bool evade = false) =>
            p.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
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
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt,
                dmg: PlayerDamageSettings.Default,
                scriptedNormalizedTime: scriptedNt);
    }
}

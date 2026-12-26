using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>部位の破壊（壊せる部位の判別・壊れた部位の技を封じる・転ぶ）の単体テスト。</summary>
    public class BossPartBreakTests
    {
        const float Dt = 0.1f;
        BossSettings _s;
        BossModel _model;

        static List<BossAttackDefinition> Moves() => new()
        {
            new BossAttackDefinition
            {
                Name = "Claw", StateName = "Attack1", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 180),
                Weight = 1, TrackUntil = 0.3f, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "ClawR", Window = new Vector2(0.4f, 0.6f), Damage = 20 } },
            },
            new BossAttackDefinition
            {
                Name = "Tail", StateName = "Attack6", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 180),
                Weight = 1, TrackUntil = 0f, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "TailTip", Window = new Vector2(0.5f, 0.6f), Damage = 15 } },
            },
            new BossAttackDefinition
            {
                Name = "Rockets", StateName = "Attack2", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 180),
                Weight = 1, TrackUntil = 0f, EndPoint = 0.8f, RecoverySeconds = 0.5f, ProjectileCount = 4,
                Hits = new List<BossHitWindow>(),
            },
        };

        [SetUp]
        public void SetUp()
        {
            _s = BossSettings.Default;
            _s.ObserveSeconds = new Vector2(5f, 5f);
            _s.FlightChance = 0f;
            _s.EntranceFromSky = false;
            _s.StrafeChance = 0f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            _model.Tick(new BossSenses(3f, 0f, -1f), Dt);
            _model.Tick(new BossSenses(3f, 0f, 0.95f), Dt);
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        [Test]
        public void BreakKeyFromName()
        {
            Assert.AreEqual(BossPartBreak.Tail, Hurtbox.BreakKeyFromName("Hurtbox_Tail", HurtboxPart.Tail));
            Assert.AreEqual(BossPartBreak.Tail, Hurtbox.BreakKeyFromName("Hurt_tail_main9", HurtboxPart.Tail));
            Assert.AreEqual(BossPartBreak.Launcher, Hurtbox.BreakKeyFromName("Hurt_Launcher", HurtboxPart.Body));
            Assert.AreEqual(BossPartBreak.BigClaw, Hurtbox.BreakKeyFromName("Hurt_ClawR", HurtboxPart.Arm));
            Assert.IsNull(Hurtbox.BreakKeyFromName("Hurt_ClawL", HurtboxPart.Arm), "小さい爪は壊れない");
            Assert.IsNull(Hurtbox.BreakKeyFromName("Hurt_Head", HurtboxPart.Head));
        }

        [Test]
        public void UsesPart()
        {
            var m = Moves();
            Assert.IsTrue(BossPartBreak.UsesPart(m[1], BossPartBreak.Tail));
            Assert.IsFalse(BossPartBreak.UsesPart(m[0], BossPartBreak.Tail));
            Assert.IsTrue(BossPartBreak.UsesPart(m[0], BossPartBreak.BigClaw));
            Assert.IsTrue(BossPartBreak.UsesPart(m[2], BossPartBreak.Launcher), "弾を撃つ技は発射台");
            Assert.IsFalse(BossPartBreak.UsesPart(m[0], BossPartBreak.Launcher));
        }

        [Test]
        public void Break_SealsMovesAndKnocksDown()
        {
            Assert.AreEqual(1, _model.BreakPart(BossPartBreak.Tail), "尾の技を 1 つ封じる");
            Assert.IsTrue(_model.IsAttackSealed(1));
            Assert.IsFalse(_model.IsAttackSealed(0));
            Assert.IsTrue(_model.IsKnockedDown, "壊れた瞬間に転ぶ");
        }

        [Test]
        public void Break_NeverSealsEveryMove()
        {
            _model.BreakPart(BossPartBreak.Tail);
            _model.BreakPart(BossPartBreak.Launcher);
            Assert.AreEqual(0, _model.BreakPart(BossPartBreak.BigClaw), "最後の 1 つは封じない");
            Assert.IsFalse(_model.IsAttackSealed(0));
        }

        [Test]
        public void Initialize_RestoresSealedMoves()
        {
            _model.BreakPart(BossPartBreak.Tail);
            _model.Initialize(_s, Moves(), seed: 2);
            Assert.IsFalse(_model.IsAttackSealed(1), "ボス戦のやり直しで元に戻る");
        }
    }
}

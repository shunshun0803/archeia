using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>第 2 形態の性格（大きなボス＝猛攻、機騎士＝見切り）の単体テスト。</summary>
    public class BossPhase2StyleTests
    {
        static List<BossAttackDefinition> Moves() => new()
        {
            Def("Bite", 0f, 4.5f, BossMoveTags.Fast),
            Def("Slam", 0f, 5.5f, BossMoveTags.GuardBreak),
        };

        static BossAttackDefinition Def(string name, float min, float max, BossMoveTags tags) => new()
        {
            Name = name, StateName = name, ClipLength = 2f, Range = new Vector2(min, max), Angle = new Vector2(0f, 60f),
            Weight = 1f, TrackUntil = 0.3f, EndPoint = 0.8f, RecoverySeconds = 0.5f, Tags = tags,
            Hits = new List<BossHitWindow> { new BossHitWindow { Part = "Head", Window = new Vector2(0.4f, 0.5f), Damage = 10 } },
        };

        static BossBrainInput Input(int phase, float guardSeconds)
        {
            var moves = Moves();
            var player = new PlayerRead(true, false, 0f, 0, guardSeconds > 0f, guardSeconds, false, 0f, 99f, 0, false, false, 1f);
            return new BossBrainInput(3f, 0f, player, phase, 1f, 0f, false, lastWasStrafe: true, lastAttackIndex: -1,
                                      moves, new float[moves.Count], new System.Random(3));
        }

        [Test]
        public void Phase2Profiles_HaveDistinctStyles()
        {
            var dragon = BrainProfile.Dragon.Phase2();
            Assert.AreEqual("猛攻", dragon.Style);
            Assert.Less(dragon.StrafeChance, BrainProfile.Dragon.StrafeChance, "猛攻は間合いを測らない");
            Assert.Less(dragon.HealReaction, BrainProfile.Dragon.HealReaction, "回復への反応が速い");
            Assert.Greater(dragon.IdleSpecialChance, BrainProfile.Dragon.IdleSpecialChance, "特別な動きが多い");

            var knight = BrainProfile.General.Phase2();
            Assert.AreEqual("見切り", knight.Style);
            Assert.Greater(knight.StrafeChance, BrainProfile.General.StrafeChance, "見切りは周りを回って隙を待つ");
            Assert.Greater(knight.WhiffWindow, BrainProfile.General.WhiffWindow, "振り終わりを長く狙う");
            Assert.AreEqual(1, knight.EvadeSpam, "1 回避けただけで読む");
        }

        [Test]
        public void Phase2_DoesNotChangePhase1Profile()
        {
            var p = BrainProfile.Dragon;
            float strafe = p.StrafeChance;
            p.Phase2();
            Assert.AreEqual(strafe, p.StrafeChance, "第 1 形態の値はそのまま（写しを変える）");
        }

        [Test]
        public void Brain_SwitchesStyleWithPhase()
        {
            // ガードを 1 秒固めている：第 1 形態（1.2 秒で崩す）では崩しに来ない、猛攻（0.8 秒）では崩しに来る。
            var brain = new ReadingBrain(BrainProfile.Dragon);
            var p1 = Input(1, 1f);
            brain.Observe(p1, 0.1f);
            Assert.IsFalse(brain.InPhase2Style);
            var i1 = brain.Decide(p1);
            Assert.IsFalse(i1.Reason != null && i1.Reason.Contains("固いガード"));

            var p2 = Input(2, 1f);
            brain.Observe(p2, 0.1f);
            Assert.IsTrue(brain.InPhase2Style);
            var i2 = brain.Decide(p2);
            StringAssert.Contains("固いガード", i2.Reason, "猛攻は固いガードにすぐ崩しに来る");
        }

        [Test]
        public void PhaseShift_TakingDamageDuringRoar_DoesNotTriggerTwice()
        {
            var settings = BossSettings.Default;
            settings.MaxHp = 100f;
            settings.Phase2Threshold = 0.5f;
            settings.FlightChance = 0f;
            settings.EntranceFromSky = false;
            settings.StrafeChance = 0f;
            var model = new BossModel();
            model.Initialize(settings, Moves(), seed: 1);

            // 登場完了 → Observe へ
            model.Tick(new BossSenses(3f, 0f, -1f), 0.1f);
            model.Tick(new BossSenses(3f, 0f, 0.95f), 0.1f);
            Assert.AreEqual(BossState.Observe, model.State.CurrentValue);

            // HP 50% 以下へ削って第 2 形態咆哮へ入る
            model.ApplyDamage(60f, 0f);
            model.Tick(new BossSenses(3f, 0f, -1f), 0.1f);
            Assert.AreEqual(BossState.PhaseShift, model.State.CurrentValue);

            // 咆哮中にさらに被弾しても、第 2 形態の再予約が起きないこと
            model.ApplyDamage(10f, 0f);
            model.Tick(new BossSenses(3f, 0f, 0.95f), 0.1f);
            Assert.AreEqual(2, model.Phase.CurrentValue, "咆哮終了で第 2 形態に確定する");
            Assert.AreEqual(BossState.Observe, model.State.CurrentValue);

            // 次のフレームでも再び PhaseShift に戻らないこと
            model.Tick(new BossSenses(3f, 0f, -1f), 0.1f);
            Assert.AreNotEqual(BossState.PhaseShift, model.State.CurrentValue, "第 2 形態移行が 2 重発生してはならない");
            model.Dispose();
        }

        [Test]
        public void Poise_MaxPoiseGrowsAfterEachKnockdown()
        {
            var settings = BossSettings.Default;
            settings.MaxHp = 1000f;
            settings.MaxPoise = 100f;
            settings.PoiseDamageScale = 1f;
            settings.PostKnockdownSeconds = 0f;
            settings.EntranceFromSky = false;
            settings.StrafeChance = 0f;
            var model = new BossModel();
            model.Initialize(settings, Moves(), seed: 1);

            // 登場完了 → Observe
            model.Tick(new BossSenses(3f, 0f, -1f), 0.1f);
            model.Tick(new BossSenses(3f, 0f, 0.95f), 0.1f);
            Assert.AreEqual(100f, model.CurrentMaxPoise, 1e-4f);

            // 1 回目のブレイク（100 削りでダウン）
            model.ApplyDamage(10f, 100f);
            Assert.AreEqual(BossState.KnockdownStart, model.State.CurrentValue);
            Assert.AreEqual(1, model.KnockdownCount);
            Assert.AreEqual(145f, model.CurrentMaxPoise, 1e-4f, "1 回ブレイク後は最大体幹が +45% になる");

            // 起き上がりまで進める（Start -> Loop -> End -> Observe）
            model.Tick(new BossSenses(3f, 0f, 0.95f), 0.1f);
            for (int i = 0; i < 60 && model.State.CurrentValue == BossState.KnockdownLoop; i++)
                model.Tick(new BossSenses(3f, 0f, 0.5f), 0.2f);
            model.Tick(new BossSenses(3f, 0f, 0.95f), 0.1f);
            Assert.AreEqual(BossState.Observe, model.State.CurrentValue);
            Assert.AreEqual(145f, model.Poise.CurrentValue, 1e-4f);

            // 同じ 100 削りでは 2 回目のブレイクが起きないこと
            model.ApplyDamage(10f, 100f);
            Assert.AreNotEqual(BossState.KnockdownStart, model.State.CurrentValue, "2 回目以降は同じ削り量ではすぐブレイクしない");
            Assert.AreEqual(45f, model.Poise.CurrentValue, 1e-4f);
            model.Dispose();
        }
    }
}

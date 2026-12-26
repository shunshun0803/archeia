using NUnit.Framework;
using TinkerTinker.Enemy;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// EnemyModel（木人）の単体テスト。
    /// HP 減少・ひるみ・死亡・死亡中の無敵・復活・被弾の左右判定を検証する。
    ///
    /// 設定：MaxHp=100 / HitStunSeconds=0.4 / RespawnSeconds=3 （EnemySettings.Default）。
    /// </summary>
    public class EnemyModelTests
    {
        EnemyModel _model;
        EnemySettings _s;

        [SetUp]
        public void SetUp()
        {
            _model = new EnemyModel();
            _s = EnemySettings.Default;
            _model.Reset(_s);
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        float Hp => _model.Hp.CurrentValue;
        EnemyState State => _model.State.CurrentValue;

        // 2026-11-15 試遊4：練習用の木人は倒れず、何発でも被弾を受理する。
        [Test]
        public void Immortal_NeverDiesAndAlwaysAccepts()
        {
            _s.Immortal = true;
            for (int i = 0; i < 30; i++)
            {
                Assert.IsTrue(_model.ApplyHit(50f, EnemyModel.HitFromLeft, _s, out int reaction));
                Assert.AreEqual(EnemyModel.HitFromLeft, reaction);
            }
            Assert.AreEqual(100f, Hp);
            Assert.AreNotEqual(EnemyState.Dead, State);
        }

        [Test]
        public void ResetFillsHp()
        {
            Assert.AreEqual(100f, Hp);
            Assert.AreEqual(EnemyState.Idle, State);
        }

        [Test]
        public void HitReducesHpAndStaggers()
        {
            bool accepted = _model.ApplyHit(30f, EnemyModel.HitFromLeft, _s, out int reaction);

            Assert.IsTrue(accepted);
            Assert.AreEqual(70f, Hp);
            Assert.AreEqual(EnemyState.HitReact, State);
            Assert.AreEqual(EnemyModel.HitFromLeft, reaction, "生存中はのけぞりを返す");
        }

        [Test]
        public void StaggerEndsAfterHitStun()
        {
            _model.ApplyHit(10f, EnemyModel.HitFromRight, _s, out _);

            _model.Tick(0.3f, _s);
            Assert.AreEqual(EnemyState.HitReact, State, "0.4 秒未満はまだひるみ中");

            _model.Tick(0.2f, _s);
            Assert.AreEqual(EnemyState.Idle, State);
        }

        [Test]
        public void HitDuringStaggerRestartsStun()
        {
            _model.ApplyHit(10f, EnemyModel.HitFromLeft, _s, out _);
            _model.Tick(0.3f, _s);

            // ひるみ中の追撃は受理され、のけぞりも毎回返る（コンボで殴り続けられる）。
            bool accepted = _model.ApplyHit(10f, EnemyModel.HitFromRight, _s, out int reaction);
            Assert.IsTrue(accepted);
            Assert.AreEqual(EnemyModel.HitFromRight, reaction);

            // タイマーが張り直されているので、最初の被弾から 0.5 秒経ってもまだひるみ中。
            _model.Tick(0.2f, _s);
            Assert.AreEqual(EnemyState.HitReact, State);
        }

        [Test]
        public void LethalHitKillsWithoutReaction()
        {
            bool accepted = _model.ApplyHit(150f, EnemyModel.HitFromLeft, _s, out int reaction);

            Assert.IsTrue(accepted, "とどめの一撃は受理される（ヒット演出は出る）");
            Assert.AreEqual(0f, Hp, "HP は 0 で止まり負にならない");
            Assert.AreEqual(EnemyState.Dead, State);
            Assert.AreEqual(EnemyModel.NoReaction, reaction, "死亡時はのけぞらせず死亡モーションへ直行");
        }

        [Test]
        public void DeadEnemyRejectsHits()
        {
            _model.ApplyHit(100f, EnemyModel.HitFromLeft, _s, out _);

            bool accepted = _model.ApplyHit(10f, EnemyModel.HitFromLeft, _s, out int reaction);

            Assert.IsFalse(accepted, "死体撃ちは弾く（ヒット演出を出さない）");
            Assert.AreEqual(EnemyModel.NoReaction, reaction);
        }

        [Test]
        public void RespawnsAfterDelay()
        {
            _model.ApplyHit(100f, EnemyModel.HitFromLeft, _s, out _);

            _model.Tick(2.9f, _s);
            Assert.AreEqual(EnemyState.Dead, State);

            _model.Tick(0.2f, _s);
            Assert.AreEqual(EnemyState.Idle, State);
            Assert.AreEqual(100f, Hp, "復活時に HP 満タン");
        }

        [Test]
        public void NoRespawnWhenDisabled()
        {
            _s.RespawnSeconds = 0f;
            _model.ApplyHit(100f, EnemyModel.HitFromLeft, _s, out _);

            _model.Tick(100f, _s);
            Assert.AreEqual(EnemyState.Dead, State);
        }

        [Test]
        public void ResolveHitSide_LeftAndRight()
        {
            // 敵は原点で +Z を向いている。右は +X。
            Vector3 pos = Vector3.zero;
            Vector3 fwd = Vector3.forward;

            Assert.AreEqual(EnemyModel.HitFromRight,
                EnemyModel.ResolveHitSide(pos, fwd, new Vector3(2f, 0f, 1f)));
            Assert.AreEqual(EnemyModel.HitFromLeft,
                EnemyModel.ResolveHitSide(pos, fwd, new Vector3(-2f, 0f, 1f)));
        }

        [Test]
        public void ResolveHitSide_FollowsEnemyFacing()
        {
            // 敵が -Z を向く（こちらを振り向いた）と、ワールド +X 側は敵にとって「左」。
            Assert.AreEqual(EnemyModel.HitFromLeft,
                EnemyModel.ResolveHitSide(Vector3.zero, Vector3.back, new Vector3(2f, 0f, 0f)));
        }
    }
}

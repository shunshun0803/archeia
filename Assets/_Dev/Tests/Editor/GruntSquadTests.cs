using NUnit.Framework;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>拠点の外の部隊（待ち伏せ・見回り）のルール。</summary>
    public sealed class GruntSquadTests
    {
        static GruntSquadModel Ambush() =>
            new GruntSquadModel(SquadKind.Ambush, Vector3.zero, null, trigger: 8f, leash: 20f, wake: 40f, speed: 0f);

        static GruntSquadModel Patrol() =>
            new GruntSquadModel(SquadKind.Patrol, Vector3.zero, new[] { new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f) },
                                trigger: 6f, leash: 20f, wake: 40f, speed: 2f);

        [Test]
        public void Ambush_AppearsOnlyWhenSteppedIn_AndAttacksAtOnce()
        {
            var s = Ambush();
            Assert.IsFalse(s.Tick(new Vector3(9f, 0f, 0f), 0.1f), "外では現れない");
            Assert.AreEqual(SquadState.Dormant, s.State);
            Assert.IsTrue(s.Tick(new Vector3(7f, 0f, 0f), 0.1f), "踏み込んだら現れる");
            s.OnSpawned(3);
            Assert.IsTrue(s.Engaged, "待ち伏せは現れた瞬間に襲う");
            Assert.IsFalse(s.Tick(new Vector3(7f, 0f, 0f), 0.1f), "二度は出ない");
        }

        [Test]
        public void Ambush_GivesUpBeyondLeash_AndReengages()
        {
            var s = Ambush();
            s.Tick(Vector3.zero, 0.1f);
            s.OnSpawned(2);
            s.Tick(new Vector3(21f, 0f, 0f), 0.1f);
            Assert.IsFalse(s.Engaged, "離れたら諦める");
            s.Tick(new Vector3(5f, 0f, 0f), 0.1f);
            Assert.IsTrue(s.Engaged, "戻ってきたらまた襲う");
        }

        [Test]
        public void Patrol_WalksTheRoute_UntilSpotted()
        {
            var s = Patrol();
            Vector3 far = new Vector3(0f, 0f, 30f);
            Assert.IsTrue(s.Tick(far, 0.1f), "近づいたら道の上に現れる");
            s.OnSpawned(3);
            Assert.IsFalse(s.Engaged, "まだ見つかっていない");
            for (int i = 0; i < 20; i++) s.Tick(far, 0.1f);
            Assert.AreEqual(4f, s.Center.x, 1e-3f, "2m/s で 2 秒歩いた");
            for (int i = 0; i < 40; i++) s.Tick(far, 0.1f);
            Assert.Less(s.Center.x, 10f, "端で折り返す");
            Vector3 c = s.Center;
            s.Tick(c + new Vector3(0f, 0f, 5f), 0.1f);
            Assert.IsTrue(s.Engaged, "見つかったら襲う");
            Vector3 stopped = s.Center;
            s.Tick(c + new Vector3(0f, 0f, 5f), 0.1f);
            Assert.AreEqual(stopped, s.Center, "襲っている間は道を進まない");
        }

        [Test]
        public void ClearedWhenAllMembersDie_Once()
        {
            var s = Ambush();
            s.Tick(Vector3.zero, 0.1f);
            s.OnSpawned(2);
            Assert.IsFalse(s.OnMemberDied());
            Assert.IsTrue(s.OnMemberDied(), "最後の 1 体で倒しきった");
            Assert.AreEqual(SquadState.Cleared, s.State);
            Assert.IsFalse(s.OnMemberDied(), "二度は数えない");
            Assert.IsFalse(s.Tick(Vector3.zero, 0.1f), "倒しきった部隊は戻らない");
        }

        [Test]
        public void Manual_IgnoresProximity_UntilTriggered()
        {
            var s = new GruntSquadModel(SquadKind.Ambush, Vector3.zero, null, 0f, 30f, 40f, 0f, manual: true, waves: 2, waveDelay: 1f);
            Assert.IsFalse(s.Tick(Vector3.zero, 0.1f), "真上にいても合図が無ければ出ない");
            s.ForceTrigger();
            Assert.IsTrue(s.Tick(Vector3.zero, 0.1f));
            Assert.AreEqual(1, s.Wave);
            Assert.IsTrue(s.Engaged);
        }

        [Test]
        public void Waves_ComeAgainAfterDelay_ClearedOnlyAfterLast()
        {
            var s = new GruntSquadModel(SquadKind.Ambush, Vector3.zero, null, 0f, 30f, 40f, 0f, manual: true, waves: 2, waveDelay: 1f);
            s.ForceTrigger();
            s.Tick(Vector3.zero, 0.1f);
            s.OnSpawned(2);
            s.OnMemberDied();
            Assert.IsFalse(s.OnMemberDied(), "1 波目を倒しても終わりではない");
            Assert.AreEqual(SquadState.Active, s.State);
            Assert.IsFalse(s.Tick(Vector3.zero, 0.5f), "間を置く");
            Assert.IsTrue(s.Tick(Vector3.zero, 0.6f), "2 波目が来る");
            Assert.AreEqual(2, s.Wave);
            s.OnSpawned(1);
            Assert.IsTrue(s.OnMemberDied(), "最後の波を倒しきった");
            Assert.AreEqual(SquadState.Cleared, s.State);
        }

        [Test]
        public void SpawnFailure_RetriesLater()
        {
            var s = Ambush();
            s.Tick(Vector3.zero, 0.1f);
            s.OnSpawned(0);
            Assert.AreEqual(SquadState.Dormant, s.State, "プールが空なら出直す");
            Assert.IsTrue(s.Tick(Vector3.zero, 0.1f));
        }
    }
}

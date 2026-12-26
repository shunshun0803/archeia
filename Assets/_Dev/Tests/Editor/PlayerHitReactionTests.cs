using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>プレイヤーの被弾の反応の選び方（向き・高さ・威力、PlayerHitReactions.Resolve）の単体テスト。</summary>
    public class PlayerHitReactionTests
    {
        static int R(Vector3 attackerOffset, float height = 1.0f, float damage = 10f, bool launch = false, int variant = 0) =>
            PlayerHitReactions.Resolve(Vector3.zero, Vector3.forward, attackerOffset, height, damage, launch, variant);

        [Test]
        public void Front_MidAndHigh()
        {
            Assert.AreEqual(PlayerHitReactions.FrontMid, R(Vector3.forward * 2f, height: 1.0f));
            Assert.AreEqual(PlayerHitReactions.FrontHigh, R(Vector3.forward * 2f, height: 1.5f, variant: 0));
            Assert.AreEqual(PlayerHitReactions.FrontHigh2, R(Vector3.forward * 2f, height: 1.5f, variant: 1), "続けて食らうと絵が変わる");
        }

        [Test]
        public void Back_And_Sides()
        {
            Assert.AreEqual(PlayerHitReactions.BackMid, R(Vector3.back * 2f));
            Assert.AreEqual(PlayerHitReactions.BackHigh, R(Vector3.back * 2f, height: 1.5f));
            Assert.AreEqual(PlayerHitReactions.RightMid, R(Vector3.right * 2f), "右から");
            Assert.AreEqual(PlayerHitReactions.LeftMid, R(Vector3.left * 2f), "左から");
            Assert.AreEqual(PlayerHitReactions.LeftHigh, R(Vector3.left * 2f, damage: 20f), "強い一撃は大きなのけぞり");
        }

        [Test]
        public void Strength_HeavyAndKnockdown()
        {
            Assert.AreEqual(PlayerHitReactions.FrontHeavy, R(Vector3.forward * 2f, damage: 20f));
            Assert.AreEqual(PlayerHitReactions.FrontHeavy, R(Vector3.forward * 2f, launch: true));
            Assert.AreEqual(PlayerHitReactions.Knockdown, R(Vector3.forward * 2f, damage: 40f));
            Assert.AreEqual(PlayerHitReactions.BackHigh, R(Vector3.back * 2f, damage: 40f), "後ろからはダウンせず後ろからののけぞり");
        }

        [Test]
        public void AttackerOnTop_IsFront()
        {
            Assert.AreEqual(PlayerHitReactions.FrontMid, R(Vector3.zero), "足元の衝撃波などは正面扱い");
        }

        [Test]
        public void EveryReactionHasStateAndEndPoint()
        {
            for (int id = 1; id < PlayerHitReactions.Count; id++)
            {
                Assert.IsNotNull(PlayerHitReactions.StateName(id), "ステート名: " + id);
                float end = PlayerHitReactions.EndPoint(id);
                Assert.That(end, Is.InRange(0.3f, 0.95f));
            }
            Assert.IsTrue(PlayerHitReactions.IsKnockdown(PlayerHitReactions.Knockdown));
            Assert.IsFalse(PlayerHitReactions.IsKnockdown(PlayerHitReactions.FrontHeavy));
        }
    }
}

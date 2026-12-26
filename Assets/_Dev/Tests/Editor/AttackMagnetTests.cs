using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests
{
    /// <summary>自動ブリンクと特殊攻撃で使う敵の選び方を確認する。</summary>
    public class AttackMagnetTests
    {
        static readonly Vector3 Fwd = Vector3.forward;

        [Test]
        public void Pick_NoTargets_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, AttackMagnet.Pick(Fwd, new List<Vector3>(), 5f, 75f));
        }

        [Test]
        public void Pick_IgnoresBehindAndTooFar()
        {
            var o = new List<Vector3> { new Vector3(0, 0, -2), new Vector3(0, 0, 6), new Vector3(4, 0, 0.5f) /* 約 83° */ };
            Assert.AreEqual(-1, AttackMagnet.Pick(Fwd, o, 5f, 75f));
        }

        [Test]
        public void Pick_PrefersFrontOverCloserSide()
        {
            // 真横寄り（約 63°・1.5m）より、正面で少し遠い（0°・3.5m）が点数が良い。
            var o = new List<Vector3> { new Vector3(1.4f, 0, 0.7f), new Vector3(0, 0, 3.5f) };
            Assert.AreEqual(1, AttackMagnet.Pick(Fwd, o, 5f, 75f));
        }

        [Test]
        public void Pick_PrefersNearerWhenSameAngle()
        {
            var o = new List<Vector3> { new Vector3(0, 0, 4f), new Vector3(0, 0, 2f) };
            Assert.AreEqual(1, AttackMagnet.Pick(Fwd, o, 5f, 75f));
        }

        [Test]
        public void Pick_IgnoresHeightDifference()
        {
            var o = new List<Vector3> { new Vector3(0, 8f, 3f) };
            Assert.AreEqual(0, AttackMagnet.Pick(Fwd, o, 5f, 75f));
        }

    }
}

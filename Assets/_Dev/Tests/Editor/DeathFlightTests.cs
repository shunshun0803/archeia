using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>撃破で宙へ飛ぶ死に方：回転死は実際に飛ぶ時だけ、飛べないなら崩れ落ち（KO_*）、向きが空でも飛ぶ向きが決まる。</summary>
    public class DeathFlightTests
    {
        [Test]
        public void ShouldSpin_NeedsSpeedAndClearance()
        {
            Assert.IsTrue(DeathFlight.ShouldSpin(11f, float.PositiveInfinity), "十分な速さと空き＝回転");
            Assert.IsFalse(DeathFlight.ShouldSpin(11f, 1f), "壁際＝回転しない");
            Assert.IsFalse(DeathFlight.ShouldSpin(1f, 10f), "水平の速さが小さい＝回転しない");
        }

        [Test]
        public void Speeds_HaveMinimums()
        {
            Assert.GreaterOrEqual(DeathFlight.HorizontalSpeed(2f), 6f);
            Assert.GreaterOrEqual(DeathFlight.UpSpeed(1f), 4f);
            Assert.AreEqual(11f, DeathFlight.HorizontalSpeed(11f));
        }

        [Test]
        public void Direction_FallsBack()
        {
            Assert.AreEqual(Vector3.right, DeathFlight.ResolveDirection(new Vector3(5, 3, 0), Vector3.forward, Vector3.forward));
            Assert.AreEqual(Vector3.forward, DeathFlight.ResolveDirection(Vector3.zero, new Vector3(0, 2, 4), Vector3.right), "空なら攻撃者→自分");
            Assert.AreEqual(Vector3.left, DeathFlight.ResolveDirection(Vector3.zero, Vector3.zero, Vector3.right), "それも空なら向きの後ろ");
        }

        static GruntModel Make()
        {
            var m = new GruntModel();
            var s = GruntSettings.Default;
            s.MaxHp = 10f;
            m.Spawn(s);
            return m;
        }

        [Test]
        public void Kill_WithBlast_InOpen_SpinsAndFlies()
        {
            var m = Make();
            m.Hit(999f, Vector3.zero, false, true, Vector3.forward, shape: HitShape.Blast);
            StringAssert.Contains("Air", m.Animation);
            Assert.GreaterOrEqual(new Vector2(m.KnockVelocity.x, m.KnockVelocity.z).magnitude, 6f, "空の向きでも水平に飛ぶ");
            Assert.Greater(m.KnockVelocity.y, 3f);
        }

        [Test]
        public void Kill_WithBlast_AgainstWall_FallsInsteadOfSpin()
        {
            var m = Make();
            m.WallClearance = 0.5f;
            m.Hit(999f, Vector3.back, false, true, Vector3.forward, shape: HitShape.Blast);
            StringAssert.Contains("KO_", m.Animation);
            Assert.IsFalse(m.Airborne);
        }

        [Test]
        public void Kill_UsesFallbackAway_WhenDirectionEmpty()
        {
            var m = Make();
            m.FallbackAway = Vector3.right;
            m.Hit(999f, Vector3.zero, false, true, Vector3.forward, shape: HitShape.Spin);
            Assert.Greater(m.KnockVelocity.x, 5f);
        }
        [Test]
        public void SpinningCorpse_HitsWall_SwitchesToFall()
        {
            var m = Make();
            m.Hit(999f, Vector3.back, false, true, Vector3.forward, shape: HitShape.Blast);
            Assert.IsTrue(m.Airborne);
            Assert.IsTrue(m.HitWall(Vector3.forward));
            StringAssert.Contains("WallBound", m.Animation);
            Assert.AreEqual(0f, new Vector2(m.KnockVelocity.x, m.KnockVelocity.z).magnitude, 0.001f, "壁で水平の動きが止まって落ちる");
        }
    }
}

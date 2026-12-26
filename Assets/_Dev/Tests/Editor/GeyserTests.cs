using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>港の武将の潮柱の並び方。</summary>
    public sealed class GeyserTests
    {
        readonly List<Geyser> _g = new();

        [Test]
        public void Line_GoesForwardInOrder()
        {
            GeyserVolley.Build(GeyserPattern.Line, 4, Vector3.zero, Vector3.forward, 1f, _g);
            Assert.AreEqual(4, _g.Count);
            Assert.AreEqual(GeyserVolley.StartDistance, _g[0].Position.z, 1e-4f);
            Assert.AreEqual(GeyserVolley.StartDistance + 3 * GeyserVolley.Spacing, _g[3].Position.z, 1e-4f);
            Assert.Less(_g[0].Delay, _g[3].Delay, "手前から順に噴く");
            Assert.AreEqual(0f, _g[3].Position.x, 1e-4f);
        }

        [Test]
        public void Fan_HasThreeLines_SpreadLeftAndRight()
        {
            GeyserVolley.Build(GeyserPattern.Fan, 3, Vector3.zero, Vector3.forward, 1f, _g);
            Assert.AreEqual(9, _g.Count);
            Assert.Less(_g[0].Position.x, 0f, "左の列");
            Assert.AreEqual(0f, _g[3].Position.x, 1e-4f, "正面の列");
            Assert.Greater(_g[6].Position.x, 0f, "右の列");
        }

        [Test]
        public void Rings_InnerThenOuter_ScaledWithBody()
        {
            GeyserVolley.Build(GeyserPattern.Rings, 6, new Vector3(10f, 0f, 10f), Vector3.forward, 1.5f, _g);
            Assert.AreEqual(12, _g.Count);
            Vector3 c = new Vector3(10f, 0f, 10f);
            Assert.AreEqual(GeyserVolley.InnerRing * 1.5f, (_g[0].Position - c).magnitude, 1e-3f);
            Assert.AreEqual(GeyserVolley.OuterRing * 1.5f, (_g[6].Position - c).magnitude, 1e-3f);
            Assert.Greater(_g[6].Delay, _g[0].Delay, "外側の輪は遅れて噴く");
        }

        [Test]
        public void None_Or_ZeroCount_BuildsNothing()
        {
            GeyserVolley.Build(GeyserPattern.None, 5, Vector3.zero, Vector3.forward, 1f, _g);
            Assert.AreEqual(0, _g.Count);
            GeyserVolley.Build(GeyserPattern.Line, 0, Vector3.zero, Vector3.forward, 1f, _g);
            Assert.AreEqual(0, _g.Count);
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Puzzle;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>光の導管の謎解き（第 2 章・鐘楼の島）の光のたどり方。配置は LightPuzzleBuilder と同じ。</summary>
    public sealed class LightPuzzleTests
    {
        static readonly Vector2 Source = new Vector2(-82f, 74f);
        static readonly List<Vector2> Mirrors = new()
        {
            new Vector2(-82f, 66f), new Vector2(-90f, 66f), new Vector2(-90f, 56f), new Vector2(-74f, 66f),
        };
        static readonly Vector2 Receiver = new Vector2(-74.5f, 56f);
        const int North = 0, East = 1, South = 2, West = 3;

        static bool Trace(int[] dirs, out List<Vector2> points, out List<int> lit)
        {
            points = new List<Vector2>();
            lit = new List<int>();
            return LightPathModel.Trace(Source, South, Mirrors, dirs, Receiver, East, points, lit);
        }

        [Test]
        public void InitialDirections_DoNotSolve()
        {
            Assert.IsFalse(Trace(new[] { South, North, West, West }, out var points, out var lit));
            CollectionAssert.AreEqual(new[] { 0 }, lit, "光は最初の台だけに当たって素通りする");
            Assert.AreEqual(3, points.Count, "源 → 台 → 遠くへ");
        }

        [Test]
        public void Solution_West_South_East_ReachesTheReceiver()
        {
            Assert.IsTrue(Trace(new[] { West, South, East, West }, out var points, out var lit));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, lit);
            Assert.AreEqual(Receiver, points[points.Count - 1]);
        }

        [Test]
        public void Shortcut_HitsTheReceiverFromTheWrongSide_AndFails()
        {
            Assert.IsFalse(Trace(new[] { East, North, West, South }, out var points, out var lit),
                           "P0 東 → P3 南 は結晶に北から当たるので解けない");
            CollectionAssert.AreEqual(new[] { 0, 3 }, lit);
            Assert.AreEqual(Receiver, points[points.Count - 1], "光は結晶で止まる");
        }

        [Test]
        public void MirrorFacingBack_StopsTheLight()
        {
            Assert.IsFalse(Trace(new[] { North, North, North, North }, out var points, out var lit));
            CollectionAssert.AreEqual(new[] { 0 }, lit);
            Assert.AreEqual(2, points.Count, "来た方へ返す向きの台で止まる");
        }

        [Test]
        public void Directions_AreNorthEastSouthWest()
        {
            Assert.AreEqual(new Vector2(0f, 1f), LightPathModel.Dir(0));
            Assert.AreEqual(new Vector2(1f, 0f), LightPathModel.Dir(1));
            Assert.AreEqual(new Vector2(0f, -1f), LightPathModel.Dir(2));
            Assert.AreEqual(new Vector2(-1f, 0f), LightPathModel.Dir(3));
            Assert.AreEqual(new Vector2(1f, 0f), LightPathModel.Dir(5), "4 で一周（5＝東）");
        }
    }
}

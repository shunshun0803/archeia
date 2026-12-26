using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.LockOn;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// ロックオンの対象選択（LockOnSelector）とルール（LockOnModel）の単体テスト。
    ///
    /// 共通の状況：プレイヤーは原点、カメラはその後方 (0, 2, -4) から +Z（前）を向いている。
    /// 設定（Default）：MaxDistance=15 / BreakDistance=20 / MaxAngle=70 / Flick 0.7→戻し 0.3。
    /// </summary>
    public class LockOnTests
    {
        /// <summary>テスト用の手書きフェイク対象。</summary>
        sealed class FakeTarget : ILockOnTarget
        {
            public Vector3 Position { get; set; }
            public bool IsTargetable { get; set; } = true;
            public float FramingRadius => 1f;
            public FakeTarget(float x, float z) { Position = new Vector3(x, 1.2f, z); }
        }

        static readonly LockOnContext Ctx = new LockOnContext(
            Vector3.zero, new Vector3(0f, 2f, -4f), Vector3.forward);

        LockOnSettings _s;
        LockOnModel _model;

        [SetUp]
        public void SetUp()
        {
            _s = LockOnSettings.Default;
            _model = new LockOnModel();
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        // --- 選択 ---

        [Test]
        public void SelectsEnemyInFrontOverOneToTheSide()
        {
            var front = new FakeTarget(0f, 8f);
            var side = new FakeTarget(6f, 3f); // 近いが画面の端
            var list = new List<ILockOnTarget> { side, front };

            Assert.AreSame(front, LockOnSelector.SelectBest(list, Ctx, _s.MaxDistance, _s.MaxAngleDeg));
        }

        [Test]
        public void PrefersCloserWhenAnglesAreSimilar()
        {
            var near = new FakeTarget(0.2f, 4f);
            var far = new FakeTarget(0f, 12f);
            var list = new List<ILockOnTarget> { far, near };

            Assert.AreSame(near, LockOnSelector.SelectBest(list, Ctx, _s.MaxDistance, _s.MaxAngleDeg));
        }

        [Test]
        public void IgnoresBehindTooFarAndUntargetable()
        {
            var behind = new FakeTarget(0f, -6f);
            var tooFar = new FakeTarget(0f, 30f);
            var dead = new FakeTarget(0f, 5f) { IsTargetable = false };
            var list = new List<ILockOnTarget> { behind, tooFar, dead };

            Assert.IsNull(LockOnSelector.SelectBest(list, Ctx, _s.MaxDistance, _s.MaxAngleDeg));
        }

        [Test]
        public void NeighborPicksClosestOnRequestedSide()
        {
            var center = new FakeTarget(0f, 8f);
            var rightNear = new FakeTarget(3f, 8f);
            var rightFar = new FakeTarget(8f, 8f);
            var left = new FakeTarget(-3f, 8f);
            var list = new List<ILockOnTarget> { center, rightNear, rightFar, left };

            Assert.AreSame(rightNear, LockOnSelector.SelectNeighbor(center, list, Ctx, +1, _s.MaxDistance));
            Assert.AreSame(left, LockOnSelector.SelectNeighbor(center, list, Ctx, -1, _s.MaxDistance));
        }

        [Test]
        public void NeighborKeepsCurrentWhenNobodyOnThatSide()
        {
            var center = new FakeTarget(0f, 8f);
            var left = new FakeTarget(-3f, 8f);
            var list = new List<ILockOnTarget> { center, left };

            Assert.AreSame(center, LockOnSelector.SelectNeighbor(center, list, Ctx, +1, _s.MaxDistance));
        }

        [Test]
        public void NeighborMovesVerticallyBetweenPartsOfBigEnemy()
        {
            // 大きな敵の部位：左右は同じ（x=0）で高さだけ違う。胸(3m)・頭(7m)・脚(0.5m)。
            var chest = new FakeTarget(0f, 10f) { Position = new Vector3(0f, 3f, 10f) };
            var head = new FakeTarget(0f, 10f) { Position = new Vector3(0f, 7f, 10f) };
            var leg = new FakeTarget(0f, 10f) { Position = new Vector3(0f, 0.5f, 10f) };
            var list = new List<ILockOnTarget> { chest, head, leg };

            Assert.AreSame(head, LockOnSelector.SelectNeighbor(chest, list, Ctx, +1, _s.MaxDistance), "右（上）で頭へ");
            Assert.AreSame(leg, LockOnSelector.SelectNeighbor(chest, list, Ctx, -1, _s.MaxDistance), "左（下）で脚へ");
            Assert.AreSame(chest, LockOnSelector.SelectNeighbor(head, list, Ctx, -1, _s.MaxDistance), "頭から左（下）で隣の胸へ");
        }

        // --- モデル ---

        [Test]
        public void ToggleLocksThenReleases()
        {
            var enemy = new FakeTarget(0f, 6f);
            var list = new List<ILockOnTarget> { enemy };

            _model.Toggle(list, Ctx, _s);
            Assert.AreSame(enemy, _model.Target.CurrentValue);

            _model.Toggle(list, Ctx, _s);
            Assert.IsFalse(_model.IsLocked);
        }

        [Test]
        public void ReleasesWhenTargetDies()
        {
            var enemy = new FakeTarget(0f, 6f);
            _model.Toggle(new List<ILockOnTarget> { enemy }, Ctx, _s);

            enemy.IsTargetable = false;
            _model.Tick(Vector3.zero, _s);
            Assert.IsFalse(_model.IsLocked);
        }

        [Test]
        public void ReleasesWhenTooFar()
        {
            var enemy = new FakeTarget(0f, 6f);
            _model.Toggle(new List<ILockOnTarget> { enemy }, Ctx, _s);

            _model.Tick(new Vector3(0f, 0f, -18f), _s); // 敵まで 24m 超 > BreakDistance 20
            Assert.IsFalse(_model.IsLocked);
        }

        [Test]
        public void FlickFiresOnceUntilStickReturns()
        {
            Assert.AreEqual(0, _model.ProcessFlick(0.5f, _s), "しきい値未満は弾きではない");
            Assert.AreEqual(1, _model.ProcessFlick(0.9f, _s), "右へ弾いた");
            Assert.AreEqual(0, _model.ProcessFlick(0.9f, _s), "倒しっぱなしでは連続で切り替えない");
            Assert.AreEqual(0, _model.ProcessFlick(0.1f, _s), "戻した（再受付）");
            Assert.AreEqual(-1, _model.ProcessFlick(-0.8f, _s), "左へ弾いた");
        }

        [Test]
        public void FlatDirectionPointsToTarget()
        {
            var enemy = new FakeTarget(3f, 4f);
            _model.Toggle(new List<ILockOnTarget> { enemy }, Ctx, _s);

            Assert.IsTrue(_model.TryGetFlatDirection(Vector3.zero, out Vector3 dir));
            Assert.AreEqual(0f, dir.y, 1e-5f, "水平方向のみ");
            Assert.AreEqual(0.6f, dir.x, 1e-4f);
            Assert.AreEqual(0.8f, dir.z, 1e-4f);
        }
    }
}

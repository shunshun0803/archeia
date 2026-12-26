using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Tide;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 第 2 章のボス（カニ）の仕組み：殻・電撃の輪・祭殿に満ちる潮・地上で撃つ泡・海からの登場。
    /// </summary>
    public sealed class CrabTests
    {
        const float Dt = 0.1f;

        // ---------------------------------------------------------------- 殻

        [Test]
        public void Shell_ReducesOnlyFrontalHits()
        {
            Vector3 fwd = Vector3.forward;
            Assert.AreEqual(0.2f, ElectricRing.ShellScale(fwd, new Vector3(0f, 0f, 3f), 60f, 0.2f), 1e-4f, "正面は殻");
            Assert.AreEqual(0.2f, ElectricRing.ShellScale(fwd, new Vector3(2f, 0f, 3f), 60f, 0.2f), 1e-4f, "斜め前（34°）も殻");
            Assert.AreEqual(1f, ElectricRing.ShellScale(fwd, new Vector3(3f, 0f, 0f), 60f, 0.2f), 1e-4f, "真横は通る");
            Assert.AreEqual(1f, ElectricRing.ShellScale(fwd, new Vector3(0f, 0f, -3f), 60f, 0.2f), 1e-4f, "後ろは通る");
            Assert.AreEqual(1f, ElectricRing.ShellScale(fwd, new Vector3(0f, 0f, 3f), 0f, 0.2f), 1e-4f, "殻の無いボスは等倍");
        }

        // ---------------------------------------------------------------- 電撃の輪

        [Test]
        public void ElectricRing_HitsGroundedPlayerOnTheLineOnce()
        {
            var ring = new ElectricRing(Vector3.zero, speed: 10f, maxRadius: 14f, width: 1.4f);
            Vector3 player = new Vector3(5f, 0f, 0f);
            ring.Tick(0.2f); // 半径 2m
            Assert.IsFalse(ring.TryHit(player, true), "まだ輪が届いていない");
            for (int i = 0; i < 3; i++) ring.Tick(0.1f); // 半径 5m
            Assert.IsFalse(ring.TryHit(player, false), "跳んでいれば当たらない");
            Assert.IsTrue(ring.TryHit(player, true), "地面に立っていて輪の線の上なら当たる");
            Assert.IsFalse(ring.TryHit(player, true), "1 つの輪では 1 回だけ");
        }

        [Test]
        public void ElectricRing_InsideTheRingIsSafe_AndFinishes()
        {
            var ring = new ElectricRing(Vector3.zero, 10f, 14f, 1.4f);
            for (int i = 0; i < 8; i++) ring.Tick(0.1f); // 半径 8m
            Assert.IsFalse(ring.TryHit(new Vector3(2f, 0f, 0f), true), "輪の内側（懐）はもう安全");
            for (int i = 0; i < 10; i++) ring.Tick(0.1f);
            Assert.IsTrue(ring.Finished);
            Assert.AreEqual(14f, ring.Radius, 1e-4f);
        }

        // ---------------------------------------------------------------- 祭殿の潮

        static TideModel MakeTide()
        {
            var s = TideSettings.Default;
            s.FloodCenter = new Vector2(0f, 108f);
            s.FloodRadius = 26f;
            s.FloodLevel = 1.5f;
            var t = new TideModel();
            t.Initialize(s);
            return t;
        }

        [Test]
        public void Flood_RaisesWaterOnlyInsideTheShrine()
        {
            var t = MakeTide();
            Vector3 shrine = new Vector3(0f, 0f, 108f);
            Vector3 market = new Vector3(0f, 0f, -38f);
            Assert.AreEqual(t.SeaLevel, t.LevelAt(shrine), 1e-4f, "満ちる前は祭殿もふつうの海");
            t.SetFlooded(true);
            for (int i = 0; i < 100; i++) t.Tick(Dt);
            Assert.AreEqual(1.5f, t.LevelAt(shrine), 1e-4f, "祭殿に潮が満ちる");
            Assert.AreEqual(t.SeaLevel, t.LevelAt(market), 1e-4f, "外の海はそのまま");
            Assert.Less(t.SpeedScaleAt(shrine, 1f), 1f, "祭殿の床（1m）が浅瀬になって足が重い");
            Assert.IsFalse(t.IsTooDeep(shrine, 1f), "膝下なので入れる");
        }

        [Test]
        public void Flood_RecedesOnDefeat_AndResetsInstantly()
        {
            var t = MakeTide();
            Vector3 shrine = new Vector3(0f, 0f, 108f);
            t.SetFlooded(true, instant: true);
            Assert.AreEqual(1.5f, t.LevelAt(shrine), 1e-4f);
            t.SetFlooded(false);
            for (int i = 0; i < 100; i++) t.Tick(Dt);
            Assert.AreEqual(t.SeaLevel, t.LevelAt(shrine), 1e-4f, "撃破で引く");
            t.SetFlooded(true, instant: true);
            t.SetFlooded(false, instant: true);
            Assert.AreEqual(t.SeaLevel, t.LevelAt(shrine), 1e-4f, "倒れてやり直しはすぐ戻る");
        }

        [Test]
        public void Flood_DoesNothingWithoutAShrine()
        {
            var t = new TideModel();
            t.Initialize(TideSettings.Default);
            t.SetFlooded(true, instant: true);
            Assert.IsFalse(t.Flooded);
        }

        // ---------------------------------------------------------------- 地上で撃つ泡・海からの登場

        static BossSettings Settings()
        {
            var s = BossSettings.Default;
            s.ObserveSeconds = new Vector2(0.2f, 0.2f);
            s.FlightChance = 0f;
            s.EntranceFromSky = false;
            s.StrafeChance = 0f;
            return s;
        }

        [Test]
        public void GroundVolley_FiresEvenlyInsideTheWindow()
        {
            var moves = new List<BossAttackDefinition>
            {
                new BossAttackDefinition
                {
                    Name = "Bubbles", StateName = "Attack3", ClipLength = 2f, Range = new Vector2(0, 20), Angle = new Vector2(0, 90),
                    Weight = 1, EndPoint = 0.9f, RecoverySeconds = 0.5f, ProjectileCount = 3, ProjectileWindow = new Vector2(0.3f, 0.7f),
                },
            };
            var m = new BossModel();
            m.Initialize(Settings(), moves, seed: 1);
            m.Tick(new BossSenses(8f, 0f, -1f), Dt);    // 咆哮
            m.Tick(new BossSenses(8f, 0f, 0.95f), Dt);  // 様子見
            m.Tick(new BossSenses(8f, 0f, -1f), Dt);
            m.Tick(new BossSenses(8f, 0f, -1f), Dt);
            m.Tick(new BossSenses(8f, 0f, -1f), Dt);
            Assert.AreEqual(BossState.Attack, m.State.CurrentValue);
            m.Tick(new BossSenses(8f, 0f, 0.29f), Dt);
            Assert.AreEqual(0, m.ProjectileSerial, "区間の前は撃たない");
            m.Tick(new BossSenses(8f, 0f, 0.3f), Dt);
            Assert.AreEqual(1, m.ProjectileSerial, "区間の始まりで 1 発");
            m.Tick(new BossSenses(8f, 0f, 0.55f), Dt);
            Assert.AreEqual(2, m.ProjectileSerial, "真ん中で 2 発目");
            m.Tick(new BossSenses(8f, 0f, 0.8f), Dt);
            Assert.AreEqual(3, m.ProjectileSerial, "区間の終わりまでに 3 発");
            m.Dispose();
        }

        [Test]
        public void SubmergedEntrance_RisesFromBelowThenLands()
        {
            var s = Settings();
            s.EntranceFromSky = true;
            s.EntranceAltitude = -6f;   // 海の中から
            s.EntranceSeconds = 2f;
            var m = new BossModel();
            m.Initialize(s, new List<BossAttackDefinition>(), seed: 1);
            Assert.AreEqual(BossState.Hidden, m.State.CurrentValue);
            Assert.AreEqual(-6f, m.CurrentAltitude, 1e-4f);
            m.Summon();
            m.Tick(new BossSenses(10f, 0f, -1f), Dt);
            Assert.AreEqual(BossState.Arrive, m.State.CurrentValue, "深い所ではすぐ着地しない（以前は高さ 1.5 以下で即着地）");
            for (int i = 0; i < 30 && m.State.CurrentValue == BossState.Arrive; i++) m.Tick(new BossSenses(10f, 0f, -1f), Dt);
            Assert.AreEqual(BossState.Landing, m.State.CurrentValue, "浮かび上がって着地へ");
            Assert.Greater(m.CurrentAltitude, -1.6f);
            m.Dispose();
        }
    }
}

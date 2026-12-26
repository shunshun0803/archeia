using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 灯の精（Wisp）ビルドの単体テスト：精の数（カード・一時の精・レギオンの倍）・攻撃間隔の予定表・守りの精（肩代わりと間隔・戻り）・
    /// 極みの爆ぜ（数値と相手選び）・群れの位置と飛行・特殊攻撃の組と C10/C11 の枠。
    /// 実際の当たり・見た目（PlayerPresenter.Wisp / WispOrbs）は Play で確かめる。
    /// </summary>
    public class WispTests
    {
        // ---------------------------------------------------------------- 精の数

        [Test]
        public void Count_SetCardGivesOne_CallAddsOneOrTwo()
        {
            Assert.AreEqual(0, WispCounts.Compute(false, 0, 0, false));
            Assert.AreEqual(1, WispCounts.Compute(true, 0, 0, false), "特殊攻撃のカードで 1 体");
            Assert.AreEqual(2, WispCounts.Compute(true, 1, 0, false), "精を呼ぶ 段階 1 で +1");
            Assert.AreEqual(3, WispCounts.Compute(true, 2, 0, false), "精を呼ぶ 段階 2 で +2");
            Assert.AreEqual(2, WispCounts.Compute(false, 2, 0, false), "カード無しでも精を呼ぶは効く");
        }

        [Test]
        public void Count_CapsAtSix_AndLegionDoublesUpToTwelve()
        {
            Assert.AreEqual(6, WispCounts.Compute(true, 2, 5, false), "1+2+5=8 でも最大 6");
            Assert.AreEqual(12, WispCounts.Compute(true, 2, 5, true), "レギオン中は倍（最大 12）");
            Assert.AreEqual(2, WispCounts.Compute(true, 0, 0, true), "1 体なら倍で 2 体");
            Assert.AreEqual(8, WispCounts.Compute(true, 2, 1, true), "1+2+1=4 の倍＝8");
            Assert.AreEqual(12, WispSwarm.MaxSlots);
        }

        [Test]
        public void Feast_AddsTemporaryWisps_ExpireAfterSixSeconds_AndRespectMax()
        {
            var f = new WispFeastState();
            Assert.AreEqual(3, PerkEffects.FeastMax(1));
            Assert.AreEqual(5, PerkEffects.FeastMax(2));
            Assert.AreEqual(0, PerkEffects.FeastMax(0));
            for (int i = 0; i < 6; i++) f.OnKill(10f, PerkEffects.FeastMax(1), PerkEffects.FeastSeconds);
            Assert.AreEqual(3, f.Count(10f), "段階 1 は最大 +3");
            for (int i = 0; i < 9; i++) f.OnKill(10.5f, PerkEffects.FeastMax(2), PerkEffects.FeastSeconds);
            Assert.AreEqual(5, f.Count(10.5f), "段階 2 は最大 +5");
            Assert.AreEqual(2, f.Count(16.1f), "10.0 に足した 3 体は 6 秒で消え、10.5 の 2 体は残る");
            Assert.AreEqual(0, f.Count(16.6f), "どれも 6 秒で消える");
        }

        [Test]
        public void Feast_PlusCardsStillCapsAtSix()
        {
            var f = new WispFeastState();
            for (int i = 0; i < 5; i++) f.OnKill(0f, 5, PerkEffects.FeastSeconds);
            Assert.AreEqual(6, WispCounts.Compute(true, 2, f.Count(1f), false));
        }

        // ---------------------------------------------------------------- 攻撃間隔

        [Test]
        public void Numbers_IntervalsAndDamage()
        {
            Assert.AreEqual(0.95f, PerkEffects.WispInterval(0), 1e-4f);
            Assert.AreEqual(0.75f, PerkEffects.WispInterval(1), 1e-4f);
            Assert.AreEqual(0.60f, PerkEffects.WispInterval(2), 1e-4f);
            Assert.AreEqual(8f, PerkEffects.WispHitDamage);
            Assert.AreEqual(13f, PerkEffects.WispRange);
            Assert.AreEqual(13f, PerkEffects.WispShotDamage);
            Assert.AreEqual(2f, PerkEffects.WispRageSpirit(1));
            Assert.AreEqual(0f, PerkEffects.WispRageMusou(1), "必殺ゲージは段階 2 から");
            Assert.AreEqual(1f, PerkEffects.WispRageMusou(2));
            Assert.AreEqual(0, PerkEffects.CallBonus(0));
            Assert.AreEqual(1, PerkEffects.CallBonus(1));
            Assert.AreEqual(2, PerkEffects.CallBonus(2));
        }

        [Test]
        public void Scheduler_FiresEveryInterval()
        {
            var s = new WispScheduler();
            int fired = 0;
            for (int i = 0; i < 120; i++) if (s.Tick(0.05f, 1.2f, true, true)) fired++; // 6 秒
            Assert.That(fired, Is.InRange(4, 5), "1.2 秒おき＝6 秒で 5 回（最初の 1 回は 1.2 秒後。浮動小数の誤差で境目の 1 回が前後する）");
        }

        [Test]
        public void Scheduler_ShorterIntervalFiresMoreOften()
        {
            int Count(float interval)
            {
                var s = new WispScheduler(); int n = 0;
                for (int i = 0; i < 1200; i++) if (s.Tick(0.01f, interval, true, true)) n++; // 12 秒
                return n;
            }
            int a = Count(1.2f), b = Count(0.9f), c = Count(0.7f);
            Assert.Less(a, b); Assert.Less(b, c);
            Assert.That(a, Is.InRange(9, 10)); Assert.That(b, Is.InRange(12, 13)); Assert.That(c, Is.InRange(16, 17));
        }

        [Test]
        public void Scheduler_WaitsWithoutTarget_ThenFiresImmediately()
        {
            var s = new WispScheduler();
            for (int i = 0; i < 100; i++) Assert.IsFalse(s.Tick(0.05f, 1.2f, false, true), "標的が無い間は飛ばない");
            Assert.AreEqual(1.2f, s.Timer, 1e-4f, "貯めた時間は interval で頭打ち");
            Assert.IsTrue(s.Tick(0.016f, 1.2f, true, true), "敵が現れたらすぐ飛ぶ");
            Assert.IsFalse(s.Tick(0.016f, 1.2f, true, true), "飛ばしたら 0 から数え直す");
            // 空きの精がいない間も飛ばない。
            var t = new WispScheduler();
            t.Tick(5f, 1.2f, true, false);
            Assert.IsTrue(t.Tick(0.01f, 1.2f, true, true));
        }

        [Test]
        public void Scheduler_HoldKeepsFullTimer()
        {
            var s = new WispScheduler();
            s.Tick(0.3f, 1.2f, true, true);
            s.Hold(1.2f);
            Assert.IsTrue(s.Tick(0.001f, 1.2f, true, true), "標的が見つからなかった後は、貯めた分で次にすぐ飛ぶ");
        }

        // ---------------------------------------------------------------- 守りの精

        [Test]
        public void Guard_AbsorbsOnce_ThenCooldownTwelveSeconds()
        {
            var g = new WispGuardState();
            Assert.AreEqual(12f, PerkEffects.WispGuardCooldown(1));
            Assert.AreEqual(6f, PerkEffects.WispGuardCooldown(2));
            Assert.AreEqual(0f, PerkEffects.WispGuardCooldown(0));
            Assert.IsFalse(g.TryAbsorb(0f, 0, 3), "強化を持っていなければ肩代わりしない");
            Assert.IsTrue(g.TryAbsorb(0f, 1, 3), "一撃を肩代わりする");
            Assert.AreEqual(1, g.AbsorbedCount(0.1f), "精 1 体が離れる");
            Assert.IsFalse(g.TryAbsorb(11.9f, 1, 3), "12 秒たつまで次は肩代わりしない");
            Assert.IsTrue(g.TryAbsorb(12.0f, 1, 3), "12 秒後に再び");
        }

        [Test]
        public void Guard_Level2_SixSecondCooldown_WispReturnsAfterEight()
        {
            var g = new WispGuardState();
            Assert.IsTrue(g.TryAbsorb(0f, 2, 3));
            Assert.IsFalse(g.TryAbsorb(5.9f, 2, 3));
            Assert.IsTrue(g.TryAbsorb(6.0f, 2, 3), "段階 2 は 6 秒に 1 回");
            Assert.AreEqual(2, g.AbsorbedCount(7f), "8 秒より短い間隔なので 2 体が同時に離れる");
            Assert.AreEqual(1, g.AbsorbedCount(8.5f), "最初の精は 8 秒で戻る");
            Assert.AreEqual(0, g.AbsorbedCount(14.1f), "2 体目も 6+8=14 秒で戻る");
        }

        [Test]
        public void Guard_NeedsAFreeWisp()
        {
            var g = new WispGuardState();
            Assert.IsFalse(g.TryAbsorb(0f, 1, 0), "精が 1 体もいなければ肩代わりできない");
            Assert.IsTrue(g.TryAbsorb(0f, 2, 1));
            Assert.IsFalse(g.TryAbsorb(6.5f, 2, 1), "1 体しかいなくて、その 1 体が離れている間は肩代わりできない");
            Assert.IsTrue(g.TryAbsorb(8.1f, 2, 1), "戻れば再び");
        }

        [Test]
        public void Swarm_HideOneReturnsAfterEightSeconds()
        {
            var sw = new WispSwarm();
            sw.SetCount(3, Vector3.zero);
            sw.Tick(0.5f, Vector3.zero, null);
            Assert.AreEqual(3, sw.VisibleCount);
            int slot = sw.HideOne(WispGuardState.WispReturnSeconds);
            Assert.GreaterOrEqual(slot, 0);
            Assert.AreEqual(2, sw.VisibleCount, "肩代わりした精は消える");
            for (int i = 0; i < 79; i++) sw.Tick(0.1f, Vector3.zero, null); // 7.9 秒
            Assert.AreEqual(2, sw.VisibleCount);
            for (int i = 0; i < 5; i++) sw.Tick(0.1f, Vector3.zero, null);
            Assert.AreEqual(3, sw.VisibleCount, "8 秒たつと戻る");
        }

        // ---------------------------------------------------------------- 群れの位置と飛行

        [Test]
        public void Swarm_OrbitsAtHeightAndRadius()
        {
            var sw = new WispSwarm();
            sw.SetCount(6, Vector3.zero);
            for (int k = 0; k < 40; k++)
            {
                sw.Tick(0.05f, new Vector3(3f, 0f, -2f), null);
                for (int i = 0; i < 6; i++)
                {
                    var rel = sw.Position(i) - new Vector3(3f, 0f, -2f);
                    if (k > 30) // 追いついた後
                    {
                        Assert.AreEqual(WispSwarm.OrbitHeight, rel.y, WispSwarm.BobAmount + 0.05f, "高さ約 1.6m");
                        Assert.AreEqual(WispSwarm.OrbitRadius, new Vector2(rel.x, rel.z).magnitude, 0.12f, "半径約 1.2m");
                    }
                }
            }
        }

        [Test]
        public void Swarm_LaunchArrivesThenReturnsToOrbit()
        {
            var sw = new WispSwarm();
            sw.SetCount(2, Vector3.zero);
            sw.Tick(0.1f, Vector3.zero, null);
            int slot = sw.NextIdle();
            Assert.GreaterOrEqual(slot, 0);
            Assert.IsTrue(sw.Launch(slot, new Vector3(0f, 1f, 8f)));
            Assert.IsFalse(sw.Launch(slot, Vector3.zero), "飛んでいる精は二重に飛ばせない");
            Assert.AreEqual(1, sw.IdleCount);
            var arrived = new List<int>();
            bool got = false;
            for (int i = 0; i < 40 && !got; i++) { sw.Tick(0.016f, Vector3.zero, arrived); got = arrived.Contains(slot); }
            Assert.IsTrue(got, "標的に着いた瞬間に arrived へ入る");
            Assert.AreEqual(WispPhase.Back, sw.PhaseOf(slot));
            for (int i = 0; i < 40; i++) sw.Tick(0.016f, Vector3.zero, arrived);
            Assert.AreEqual(WispPhase.Orbit, sw.PhaseOf(slot), "戻ったら軌道へ");
            Assert.AreEqual(2, sw.IdleCount);
        }

        [Test]
        public void Swarm_NextIdleRoundRobin_AndCountChanges()
        {
            var sw = new WispSwarm();
            sw.SetCount(3, Vector3.zero);
            var seen = new HashSet<int>();
            for (int i = 0; i < 3; i++) { int s = sw.NextIdle(); seen.Add(s); sw.Launch(s, Vector3.forward * 5f); }
            Assert.AreEqual(3, seen.Count, "順番に別の精を選ぶ");
            Assert.AreEqual(-1, sw.NextIdle(), "全員飛んでいる間は選べない");
            sw.SetCount(1, Vector3.zero);
            Assert.AreEqual(1, sw.Count);
            sw.SetCount(12, Vector3.zero);
            Assert.AreEqual(12, sw.Count);
            sw.SetCount(99, Vector3.zero);
            Assert.AreEqual(12, sw.Count, "12 体で頭打ち");
        }

        // ---------------------------------------------------------------- 標的選び

        [Test]
        public void Targeting_NearestWithinRange()
        {
            var pts = new List<Vector3> { new Vector3(0, 0, 14), new Vector3(3, 0, 0), new Vector3(0, 0, 8) };
            Assert.AreEqual(1, WispTargeting.Nearest(Vector3.zero, pts, 12f));
            Assert.AreEqual(-1, WispTargeting.Nearest(Vector3.zero, new List<Vector3> { new Vector3(0, 0, 14) }, 12f), "12m の外は狙わない");
            Assert.AreEqual(-1, WispTargeting.Nearest(Vector3.zero, new List<Vector3>(), 12f));
        }

        [Test]
        public void Targeting_LanePicksNearestAlongRay_IgnoresBehindAndOffLane()
        {
            var pts = new List<Vector3> { new Vector3(0, 0, 9), new Vector3(0.5f, 0, 4), new Vector3(5, 0, 1), new Vector3(0, 0, -3) };
            Assert.AreEqual(1, WispTargeting.InLane(Vector3.zero, Vector3.forward, pts, 10f, 1.6f), "道の中で手前の敵");
            Assert.AreEqual(-1, WispTargeting.InLane(Vector3.zero, Vector3.back, new List<Vector3> { new Vector3(0, 0, 4) }, 10f, 1.6f), "後ろは当たらない");
            Assert.AreEqual(2, WispTargeting.InLane(Vector3.zero, Vector3.right, pts, 10f, 1.6f), "右へ撃てば右の敵");
        }

        // ---------------------------------------------------------------- 極み

        BuildState Wisps(int n) => new BuildState(new[] { 0, 0, 0, n, 0, 0 }, true, PerkFamily.Wisp, BuildStates.TierOf(n));

        [Test]
        public void Mastery_NeedsFourWispCards_DoublesSize_AndBurstNumbers()
        {
            Assert.IsFalse(PerkEffects.WispMastery(null));
            Assert.IsFalse(PerkEffects.WispMastery(Wisps(3)));
            Assert.IsTrue(PerkEffects.WispMastery(Wisps(4)));
            Assert.IsTrue(PerkEffects.WispMastery(Wisps(6)));
            Assert.AreEqual(1f, PerkEffects.WispSizeScale(false));
            Assert.AreEqual(2f, PerkEffects.WispSizeScale(true), "極みで 2 倍の大きさ");
            Assert.AreEqual(3.5f, PerkEffects.WispBurstRadius);
            Assert.AreEqual(12f, PerkEffects.WispBurstDamage);
        }

        [Test]
        public void Burst_SelectsNeighborsWithinTwoMeters_ExcludingTheStruck()
        {
            var pts = new List<Vector3> { new Vector3(0, 0, 0), new Vector3(1.5f, 0, 0), new Vector3(0, 3f, 1.9f), new Vector3(4.0f, 0, 0), new Vector3(-1, 0, -1) };
            var res = new List<int>();
            WispBurst.Select(Vector3.zero, PerkEffects.WispBurstRadius, pts, 0, res);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 4 }, res, "本人(0)は除き、水平 3.5m 以内（高さは見ない）");
            WispBurst.Select(Vector3.zero, PerkEffects.WispBurstRadius, pts, -1, res);
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 4 }, res);
        }

        // ---------------------------------------------------------------- 特殊攻撃の組と枠

        [Test]
        public void SpecialSet_IsReal_WithC10C11Slots()
        {
            var set = SpecialSets.Wisp;
            Assert.IsTrue(set.Implemented);
            Assert.AreEqual("wisp", set.Id);
            Assert.AreEqual("ウィスプショット", set.Special.Name);
            Assert.AreEqual("ウィスプレギオン", set.Ex.Name);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 10, set.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 11, set.Ex.SkillIndex);
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.WispLegionSkillIndex));
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.WispShotSkillIndex) && PlayerModel.IsChargeIndex(SpecialSets.WispLegionSkillIndex));
            Assert.IsTrue(set.OwnsSkill(SpecialSets.WispShotSkillIndex));
            Assert.IsTrue(set.OwnsSkill(SpecialSets.WispLegionSkillIndex));
            Assert.IsFalse(set.OwnsSkill(SpecialSets.FrostBloomSkillIndex));
            Assert.AreSame(set, SpecialSets.Find("wisp"));
        }

        [Test]
        public void MoveNames_WispSkillsHaveKatakanaNames()
        {
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.WispShotSkillIndex, out string n1, out _));
            Assert.AreEqual("ウィスプショット", n1);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.WispLegionSkillIndex, out string n2, out _));
            Assert.AreEqual("ウィスプレギオン", n2);
        }

        [Test]
        public void Moveset_WispStrikes_ShotAtLowestSwordTipPeak_LegionHasThreeSwings()
        {
            var moveset = PlayerSkillMoveset.CreateDefault();
            var shot = moveset.Get(SpecialSets.WispShotSkillIndex);
            var legion = moveset.Get(SpecialSets.WispLegionSkillIndex);
            Assert.AreEqual(1, shot.Length);
            Assert.AreEqual(PerkEffects.WispShotAt, shot[0].Time, 1e-4f, "剣の一撃と精の扇は同じ進捗");
            Assert.AreEqual(3, legion.Length, "剣先の山は 3 つ");
            Assert.AreEqual(0.16f, legion[0].Time, 1e-4f);
            Assert.AreEqual(0.39f, legion[1].Time, 1e-4f);
            Assert.AreEqual(0.67f, legion[2].Time, 1e-4f);
            Assert.Greater(PerkEffects.LegionDamage, 0f);
        }

        [Test]
        public void ChargeEndPoint_WispSlots_ReturnControlAfterLastStrike()
        {
            Assert.AreEqual(0.68f, PlayerModel.ChargeEndPoint(SpecialSets.WispShotSkillIndex, 0.85f), 1e-4f);
            Assert.AreEqual(0.82f, PlayerModel.ChargeEndPoint(SpecialSets.WispLegionSkillIndex, 0.85f), 1e-4f);
            Assert.Greater(0.68f, PerkEffects.WispShotAt);
        }

        [Test]
        public void Catalog_WispCards_AreImplemented_WithStableIds()
        {
            var list = PerkCatalog.Build();
            foreach (int id in new[] { PerkIds.WispSet, PerkIds.CallSpirit, PerkIds.SpiritRage, PerkIds.GuardSpirit, PerkIds.SpiritFeast, PerkIds.LampGuide })
            {
                var p = list.Find(x => x.Id == id);
                Assert.IsNotNull(p, "card " + id);
                Assert.AreEqual(PerkFamily.Wisp, p.Family);
                Assert.IsTrue(p.Implemented, p.Name);
            }
            Assert.AreEqual(131, PerkIds.WispSet);
            Assert.AreEqual("翼の宴", list.Find(x => x.Id == PerkIds.SpiritFeast).Name);
        }
    }
}

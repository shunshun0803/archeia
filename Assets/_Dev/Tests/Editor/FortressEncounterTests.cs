using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Boss.EditorTools;
using TinkerTinker.Fortress;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 第 5 章③の単体テスト：嵐の拠点・水際の拠点の決まり（BaseCampRule・FortressInteractions）、
    /// 雷槍兵、二刀の機騎士テンペスタの技データ。
    /// </summary>
    public class FortressEncounterTests
    {
        [Test]
        public void StormNear_UsesFlatDistance_AndIsOffWithoutStorm()
        {
            var hub = new FortressInteractions();
            Assert.IsFalse(hub.StormNear(Vector3.zero, 70f), "嵐の無い章（嵐の目が出ていない）では常に false");
            hub.StormActive = true;
            hub.StormPosition = new Vector3(100f, 0f, 0f);
            Assert.IsTrue(hub.StormNear(new Vector3(40f, 30f, 0f), 70f), "高さは数えない（水平 60m）");
            Assert.IsFalse(hub.StormNear(new Vector3(20f, 0f, 0f), 70f), "水平 80m は範囲外");
            Assert.IsTrue(hub.StormNear(new Vector3(100f, 0f, 69f), 70f));
        }

        [Test]
        public void StrikeLanded_ReachesSubscribersWithPoint()
        {
            var hub = new FortressInteractions();
            Vector3? got = null;
            hub.StrikeLanded += p => got = p;
            hub.StrikeLanded?.Invoke(new Vector3(1f, 2f, 3f));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), got);
        }

        [Test]
        public void NewRules_ExistAndAreAppended_SoSavedScenesKeepTheirValues()
        {
            Assert.AreEqual(5, (int)BaseCampRule.SealGuarded, "既存の値の番号は変えない");
            Assert.AreEqual(6, (int)BaseCampRule.StormEmpowered);
            Assert.AreEqual(8, (int)BaseCampRule.DockWater);
        }

        [Test]
        public void DualGeneral_Settings_AndTheTwoBladesBothCanHit()
        {
            var spec = DualGeneral.Spec(Vector3.zero);
            var s = spec.Settings();
            Assert.AreEqual(680f, s.MaxHp, 1e-3f);
            Assert.AreEqual(125f, s.MaxPoise, 1e-3f);
            Assert.AreEqual(2, s.SummonOnBasesCaptured, "拠点を 2 つ制圧すると降りてくる");
            Assert.IsTrue(s.SummonAtCapturedBase, "2 つ目に制圧した拠点の近くへ降りる");
            Assert.IsTrue(s.EntranceFromSky);
            Assert.IsTrue(spec.Weapon2.HasValue, "二刀＝左の刀の当たり判定がある");
            Assert.AreEqual("Blade", spec.Weapon.PartName);
            Assert.AreEqual("BladeL", spec.Weapon2.Value.PartName);

            var attacks = spec.Attacks();
            var parts = new HashSet<string>();
            foreach (var a in attacks)
                foreach (var h in a.Hits) parts.Add(h.Part);
            CollectionAssert.AreEquivalent(new[] { "Blade", "BladeL" }, parts, "技の部位は右と左の刀だけ");
        }

        [Test]
        public void DualGeneral_ComboStringIsFiveLinksLong_AndPhaseTwoLeavesLightningPaths()
        {
            var attacks = DualGeneral.Spec(Vector3.zero).Attacks();
            // 連斬：0 → 1 → 2 → 3 → 4 とつながる（5〜6 発の連続攻撃）。
            int link = 0, count = 1;
            while (attacks[link].FollowUps.Count > 0 && count < 20) { link = attacks[link].FollowUps[0]; count++; }
            Assert.GreaterOrEqual(count, 4, "連斬は 4 つ以上の技がつながる");
            int hits = 0;
            for (int i = 0; i <= link; i++) hits += attacks[i].Hits.Count;
            Assert.GreaterOrEqual(hits, 5, "連斬の当たりは 5 回以上");

            int pathMoves = 0;
            foreach (var a in attacks)
            {
                foreach (var f in a.FollowUps) Assert.Less(f, attacks.Count, "連携先の番号が範囲内");
                if (a.Geysers != GeyserPattern.None)
                {
                    pathMoves++;
                    Assert.GreaterOrEqual(a.MinPhase, 2, "雷の道は第 2 形態から");
                }
            }
            Assert.GreaterOrEqual(pathMoves, 3, "第 2 形態の雷刃は地面に雷の道を走らせる（走り・落とし・連撃）");
        }

        [Test]
        public void DualGeneral_HasAGapCloserALeapAndACrossSlash()
        {
            var attacks = DualGeneral.Spec(Vector3.zero).Attacks();
            bool whirl = false, leap = false, cross = false;
            foreach (var a in attacks)
            {
                if (a.Name == "旋刃") { whirl = true; Assert.Greater(a.LungeDistance, 6f, "回りながら大きく詰める"); }
                if (a.Name == "跳び斬り") { leap = true; Assert.Greater(a.LungeDistance, 3f); }
                if (a.Name == "十字の大交差" || a.Name == "交差斬り") cross = true;
            }
            Assert.IsTrue(whirl && leap && cross);
        }
    }
}

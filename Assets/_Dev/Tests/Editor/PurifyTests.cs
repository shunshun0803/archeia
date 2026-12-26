using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>印、弾けの予算、浄化の波、初期の組による枚数を検証する。</summary>
    public class PurifyTests
    {
        [Test]
        public void Marks_DecayOneAtATime_AndRefreshOnHit()
        {
            var field = new PurifyField<string>();
            field.AddNormalHit("敵", 0f, 2);
            Assert.AreEqual(2, field.MarksOf("敵", 4.9f));
            Assert.AreEqual(1, field.MarksOf("敵", 5f));
            field.AddNormalHit("敵", 6f, 1);
            Assert.AreEqual(2, field.MarksOf("敵", 10f));
            Assert.AreEqual(1, field.MarksOf("敵", 11f));
            Assert.AreEqual(0, field.MarksOf("敵", 16f));
        }

        [Test]
        public void Burst_AtThreeOrOnSpecialHit_LocksForHalfSecond()
        {
            var field = new PurifyField<string>();
            field.AddNormalHit("敵", 0f, 2);
            Assert.IsFalse(field.TryBurst(0, 0f, out _));
            field.AddNormalHit("敵", 0f, 1);
            Assert.IsTrue(field.TryBurst(0, 0f, out var burst));
            Assert.AreEqual(48f, burst.Damage);
            field.AddSpecialHit("敵", 0.39f);
            Assert.AreEqual(0, field.MarksOf("敵", 0.39f));
            field.AddSpecialHit("敵", 0.4f);
            Assert.AreEqual(2, field.MarksOf("敵", 0.4f));
            Assert.IsTrue(field.TryBurst(1, 0.4f, out _));
            Assert.AreEqual(0, field.MarksOf("敵", 0.4f));
        }

        [Test]
        public void Transfer_ChainsUpToMaxDepthAndStops()
        {
            var field = new PurifyField<string>();
            field.AddSpecialHit("元", 0f);
            field.AddNormalHit("先1", 0f, 1); // 1 印＋移し 2 印＝3 印で 1 連鎖目起爆
            field.AddNormalHit("先2", 0f, 1); // 1 印＋移し 2 印＝3 印で 2 連鎖目起爆（ここで打ち止め）
            Assert.IsTrue(field.TryBurst(0, 0f, out var source));
            Assert.AreEqual(0, source.ChainDepth);
            field.Transfer(source, new[] { "先1" }, 0f, 2);
            Assert.IsTrue(field.TryBurst(0, 0f, out var hop1));
            Assert.AreEqual(1, hop1.ChainDepth);
            Assert.IsTrue(hop1.CanTransfer, "1 連鎖目からは 2 連鎖目へ伝播できる");
            field.Transfer(hop1, new[] { "先2" }, 0f, 2);
            Assert.IsTrue(field.TryBurst(0, 0f, out var hop2));
            Assert.AreEqual(2, hop2.ChainDepth);
            Assert.IsFalse(hop2.CanTransfer, "最大 2 連鎖で停止し、遠くの敵まで無限暴走しない");
            field.Transfer(hop2, new[] { "遠くの敵" }, 0f, 2);
            Assert.AreEqual(0, field.MarksOf("遠くの敵", 0f));
        }

        [Test]
        public void Finisher_DeduplicatesAndKeepsOrderAcrossFrames()
        {
            var field = new PurifyField<string>();
            var targets = Enumerable.Range(0, 9).Select(i => i.ToString()).ToArray();
            foreach (string target in targets) field.AddNormalHit(target, 0f, 2);
            field.QueueFinisher(targets.Concat(targets), 0f, 2);
            for (int i = 0; i < 8; i++)
            {
                Assert.IsTrue(field.TryBurst(10, 0f, out var burst));
                Assert.AreEqual(targets[i], burst.Target);
                Assert.AreEqual(8, burst.Gauge);
            }
            Assert.IsFalse(field.TryBurst(10, 0f, out _));
            Assert.IsTrue(field.TryBurst(11, 0.1f, out var last));
            Assert.AreEqual(targets[8], last.Target);
            Assert.IsFalse(field.TryBurst(11, 0.1f, out _));
        }

        [Test]
        public void Burst_IgnoresPendingEntryFromPreviousSpawn()
        {
            var field = new PurifyField<string>();
            field.AddSpecialHit("敵", 0f);
            field.Remove("敵");
            field.AddNormalHit("敵", 1f, 2);
            Assert.IsFalse(field.TryBurst(1, 1f, out _));
            Assert.AreEqual(2, field.MarksOf("敵", 1f));
        }

        [Test]
        public void Mastery_ReturnsPowersAndHeal_ThenWaitsSixSeconds()
        {
            var mastery = new PurifyMasteryState();
            var targets = new[] { "槍兵", "一般兵" };
            const PurifyRedPower powers = PurifyRedPower.LightningCharge | PurifyRedPower.PoiseGuard;
            PurifyRedPower PowersOf(string target) => target == "槍兵" ? powers : PurifyRedPower.None;
            var result = new List<(string, PurifyRedPower, float)>();
            Assert.IsFalse(mastery.TryWave(false, 0f, targets, PowersOf, result, out _));
            Assert.IsTrue(mastery.TryWave(true, 0f, targets, PowersOf, result, out float heal));
            Assert.AreEqual(0.05f, heal);
            CollectionAssert.AreEqual(new[] { ("槍兵", powers, 5f) }, result);
            Assert.IsFalse(mastery.TryWave(true, 4.99f, targets, PowersOf, result, out _));
            Assert.IsEmpty(result);
            Assert.IsTrue(mastery.TryWave(true, 5f, targets, PowersOf, result, out _));
        }

        [Test]
        public void Build_DefaultSetCountsOnce_AndFirstDrawStillHasThreeFamilies()
        {
            var empty = BuildStates.Compute(null, null, usesPurifySet: true);
            Assert.AreEqual(1, empty.Count(PerkFamily.Purify));
            var cards = new[] { PerkFamily.Purify };
            Assert.AreEqual(ResonanceTier.Resonance, BuildStates.Compute(cards, cards, true).Tier);
            Assert.AreEqual(1, BuildStates.Compute(cards, cards, false).Count(PerkFamily.Purify));
            Assert.AreEqual(SpecialSets.PurifyId, SpecialSets.Default.Id);
            Assert.AreSame(SpecialSets.Default, SpecialSets.Find("default"));

            var catalog = PerkCatalog.Build();
            foreach (var card in catalog.Where(p => p.Family == PerkFamily.Purify || p.Family == PerkFamily.Steel))
            {
                Assert.IsTrue(card.Implemented, card.Name); // 戦闘へ接続済み（抽選に出る）
            }
            for (int seed = 0; seed < 50; seed++)
            {
                var drawn = PerkDraw.Draw(catalog, _ => 0, PickKind.Level, true, new Random(seed), build: empty);
                Assert.AreEqual(3, drawn.Select(p => p.Family).Distinct().Count());
                Assert.IsTrue(drawn.Any(p => p.IsSpecialSet));
            }
        }
    }
}

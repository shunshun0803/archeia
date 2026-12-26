using NUnit.Framework;
using TinkerTinker.GameFlow;
using TinkerTinker.Perks;
using TinkerTinker.Travel;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 宝箱（開けた記録＝ProgressModel・その章だけの小さな強化＝PerkModel）と、灯火台で休んだ時の選び直し +1。
    /// 2026-11-17：宝箱の欠片は章をまたぐ成長ではなくなった（体力 +15%・回復薬 +1・気力 +20、章が変わると消える）。
    /// </summary>
    public sealed class TreasureTests
    {
        sealed class MemoryStorage : IProgressStorage
        {
            public string Json = "";
            public string Load() => Json;
            public void Save(string json) => Json = json;
        }

        /// <summary>PerkModel の保存先として ProgressModel を使う（実体と同じ＝章が変わると捨てられる動きも確かめられる）。</summary>
        sealed class ProgressStore : IPerkStore
        {
            readonly ProgressModel _p;
            public ProgressStore(ProgressModel p) { _p = p; }
            public string Region => _p.PerkRegion;
            public string Json => _p.PerkJson;
            public void Write(string region, string json, bool immediate) => _p.SetPerkState(region, json, immediate);
        }

        static PerkModel NewPerks(MemoryStorage storage, string region)
        {
            var m = new PerkModel(new System.Collections.Generic.List<PerkDefinition>(), new ProgressStore(new ProgressModel(storage)), new System.Random(1));
            m.Begin(region);
            return m;
        }

        [Test]
        public void OpenChest_RecordsOnce()
        {
            var p = new ProgressModel(new MemoryStorage());
            Assert.IsTrue(p.OpenChest("ch1:chest:a"));
            Assert.IsFalse(p.OpenChest("ch1:chest:a"), "同じ宝箱は 2 回目は何も出ない");
            Assert.IsTrue(p.IsChestOpened("ch1:chest:a"));
        }

        [Test]
        public void ChestBoosts_ApplyAndAreSavedPerChapter()
        {
            var storage = new MemoryStorage();
            var perks = NewPerks(storage, "ch1");
            Assert.IsTrue(perks.AddChestBoost(TreasureKind.Vitality));
            Assert.IsTrue(perks.AddChestBoost(TreasureKind.Vitality));
            Assert.IsTrue(perks.AddChestBoost(TreasureKind.Estus));
            Assert.IsTrue(perks.AddChestBoost(TreasureKind.Spirit));
            Assert.AreEqual(100f * 0.15f * 2f, perks.ChestHpBonus(100f), 1e-4f, "最大 HP は基本値の 15% ずつ");
            Assert.AreEqual(1, perks.ChestEstusBonus);
            Assert.AreEqual(20f, perks.ChestSpiritBonus, 1e-4f);

            // シーンを読み直した（同じ章）：残っている。
            var again = NewPerks(storage, "ch1");
            Assert.AreEqual(2, again.ChestHpShards);
            Assert.AreEqual(1, again.ChestEstusShards);
            Assert.AreEqual(1, again.ChestSpiritShards);
        }

        [Test]
        public void ChestBoosts_ResetWhenTheChapterChanges()
        {
            var storage = new MemoryStorage();
            var perks = NewPerks(storage, "ch1");
            perks.AddChestBoost(TreasureKind.Vitality);
            perks.AddChestBoost(TreasureKind.Spirit);
            var next = NewPerks(storage, "ch2"); // 別の章へ入った
            Assert.AreEqual(0, next.ChestHpShards);
            Assert.AreEqual(0, next.ChestSpiritShards);
            Assert.AreEqual(0f, next.ChestHpBonus(100f));
            Assert.AreEqual(0, next.ChestEstusBonus);
        }

        [Test]
        public void ChestBoosts_AreIgnoredWhereTheChapterPerksAreOff()
        {
            var hub = NewPerks(new MemoryStorage(), "hub");
            Assert.IsFalse(hub.AddChestBoost(TreasureKind.Vitality));
            Assert.IsFalse(hub.AddReroll());
            Assert.AreEqual(0, hub.ChestHpShards);
        }

        [Test]
        public void Rewards_ScaleWithShards()
        {
            Assert.AreEqual(0f, TreasureRewards.HpBonus(100f, 0));
            Assert.AreEqual(30f, TreasureRewards.HpBonus(100f, 2), 1e-4f);
            Assert.AreEqual(TreasureRewards.SpiritPerShard, TreasureRewards.SpiritBonus(1));
            Assert.AreEqual(3, TreasureRewards.EstusBonus(3));
            Assert.AreEqual(0f, TreasureRewards.HpBonus(100f, -1), "壊れた値でも減らない");
        }

        [Test]
        public void Rest_AddsOneRerollAndItIsSavedPerChapter()
        {
            var storage = new MemoryStorage();
            var perks = NewPerks(storage, "ch1");
            Assert.AreEqual(0, perks.Rerolls.CurrentValue);
            Assert.IsTrue(perks.AddReroll());
            Assert.IsTrue(perks.AddReroll());
            Assert.AreEqual(2, perks.Rerolls.CurrentValue, "休むたびにためておける");
            Assert.AreEqual(2, NewPerks(storage, "ch1").Rerolls.CurrentValue, "同じ章なら残る");
            Assert.AreEqual(0, NewPerks(storage, "ch2").Rerolls.CurrentValue, "章が変わると消える");
        }

        [Test]
        public void Estus_GrowAddsFilledCharge()
        {
            var estus = new EstusModel();
            estus.Reset(4);
            estus.TryUse();
            estus.Grow(1);
            Assert.AreEqual(5, estus.Max);
            Assert.AreEqual(4, estus.Charges.CurrentValue, "増えた 1 本は中身入り");
        }
    }
}

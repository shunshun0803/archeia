using NUnit.Framework;
using TinkerTinker.Perks;
using TinkerTinker.Travel;

namespace TinkerTinker.Tests.Editor
{
    /// <summary>
    /// クリア済み章の再出撃ブリーフィング（プレイ記録保存・初期祝福引き継ぎ・章データ・直接祝福付与）の EditMode テスト。
    /// </summary>
    public sealed class ReplayBriefingTests
    {
        sealed class MemoryStorage : IProgressStorage
        {
            public string Json = "";
            public string Load() => Json;
            public void Save(string json) => Json = json;
        }

        sealed class MemoryPerkStore : IPerkStore
        {
            public string Region { get; private set; } = "";
            public string Json { get; private set; } = "";
            public void Write(string region, string json, bool immediate) { Region = region; Json = json; }
        }

        [Test]
        public void ProgressModel_RecordsChapterClear_AndPersistsBestAndLast()
        {
            var storage = new MemoryStorage();
            var p = new ProgressModel(storage);
            p.RecordChapterClear("ch1", 420f, 2, 65, "B", "灯を継ぐ者", 22);
            p.RecordChapterClear("ch1", 310f, 0, 112, "S", "不滅の熾火", 48);

            var reloaded = new ProgressModel(storage);
            var rec = reloaded.GetChapterRecord("ch1");
            Assert.IsNotNull(rec);
            Assert.AreEqual(2, rec.ClearCount);
            Assert.AreEqual(310f, rec.LastSeconds, 0.01f);
            Assert.AreEqual(310f, rec.BestSeconds, 0.01f);
            Assert.AreEqual(0, rec.LastDeaths);
            Assert.AreEqual(112, rec.BestMaxCombo);
            Assert.AreEqual("S", rec.LastRank);
            Assert.AreEqual(48, rec.LastMinFlamePercent);
        }

        [Test]
        public void ProgressModel_PendingStartingPerk_ConsumesOnceForMatchingRegion()
        {
            var storage = new MemoryStorage();
            var p = new ProgressModel(storage);
            p.SetPendingStartingPerk("ch2", PerkIds.ParryMastery);

            var reloaded = new ProgressModel(storage);
            Assert.AreEqual(0, reloaded.ConsumePendingStartingPerk("ch1"), "別の章では消費されない");
            Assert.AreEqual(PerkIds.ParryMastery, reloaded.ConsumePendingStartingPerk("ch2"));
            Assert.AreEqual(0, reloaded.ConsumePendingStartingPerk("ch2"), "2 回目は 0");
        }

        [Test]
        public void ChapterBriefingRules_AllSixChapters_HaveInfoAndValidPerks()
        {
            var all = PerkCatalog.Build();
            foreach (string ch in new[] { "ch1", "ch2", "ch3", "ch4", "ch5", "ch6" })
            {
                var info = ChapterBriefingRules.For(ch);
                Assert.IsFalse(string.IsNullOrEmpty(info.Title), ch);
                Assert.IsFalse(string.IsNullOrEmpty(info.StageInfo), ch);
                Assert.IsFalse(string.IsNullOrEmpty(info.StrategyTip), ch);
                Assert.GreaterOrEqual(info.StartingPerkIds.Length, 4, ch);
                Assert.AreEqual(0, info.StartingPerkIds[0], $"{ch} の先頭は指定なし(0)");
                foreach (int id in info.StartingPerkIds)
                {
                    if (id == 0) continue;
                    var def = all.Find(x => x.Id == id);
                    Assert.IsNotNull(def, $"{ch} の祝福 ID {id} がカタログに存在しない");
                    Assert.IsTrue(def.Implemented, $"{ch} の祝福 {def.Name} が未実装");
                }
            }
        }

        [Test]
        public void PerkModel_GrantSpecificPerk_AppliesImmediately()
        {
            var model = new PerkModel(PerkCatalog.Build(), new MemoryPerkStore(), new System.Random(1));
            model.Begin("ch2");
            var def = model.GrantSpecificPerk(PerkIds.SwiftStride);
            Assert.IsNotNull(def);
            Assert.AreEqual(1, model.LevelOf(PerkIds.SwiftStride));
            Assert.AreEqual(1, model.OwnedCount);
        }

        [Test]
        public void GruntModel_ArmorMode_TakesReducedHpAndBreaksFastWithTechnique()
        {
            var s = TinkerTinker.Grunt.GruntSettings.Heavy;
            s.ArmorMode = true;
            s.GuardAll = false;
            s.GuardHalfAngle = 0f;
            s.MaxHp = 100f;
            s.Poise = 50f;
            s.DownDamageMultiplier = 1.5f;

            var m = new TinkerTinker.Grunt.GruntModel();
            m.Spawn(s);

            // 通常攻撃：アーマー残存中は HP 40% 軽減（10 -> 6）、アーマーは等倍（10）削れる。
            m.Hit(10f, UnityEngine.Vector3.forward, false, false, UnityEngine.Vector3.back, technique: false);
            Assert.AreEqual(94f, m.Hp, 0.01f);
            Assert.AreEqual(40f, m.PoiseValue, 0.01f);
            Assert.IsTrue(m.HasPoiseGuard);

            // 特殊攻撃（technique=true）：アーマーを 2.5 倍（20 * 2.5 = 50）で一気に粉砕してダウン。
            m.Hit(20f, UnityEngine.Vector3.forward, false, false, UnityEngine.Vector3.back, technique: true);
            Assert.AreEqual(0f, m.PoiseValue, 0.01f);
            Assert.IsFalse(m.HasPoiseGuard);
            Assert.AreEqual(TinkerTinker.Grunt.GruntState.Down, m.State);
        }
    }
}

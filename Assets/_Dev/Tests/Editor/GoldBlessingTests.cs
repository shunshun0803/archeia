using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using TinkerTinker.CombatHud;
using TinkerTinker.Grunt;
using TinkerTinker.LifeFlame;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests
{
    /// <summary>
    /// 金の祝福（Docs/Notes/GoldBlessing.md）と、無双の第 1 章の共通 5 枚（火寄せ・とろ火・息継ぎ・名残火・首狩り）の EditMode テスト。
    /// 出る率・1 回に 1 枚・同じ金は 2 度出ない・選び直しで釣れない・ダブルピック・黄金の系統・フェニックス・各数値。
    /// </summary>
    public class GoldBlessingTests
    {
        sealed class MemoryStore : IPerkStore
        {
            public string Region { get; private set; } = "";
            public string Json { get; private set; } = "";
            public void Write(string region, string json, bool immediate) { Region = region; Json = json; }
        }

        static PerkModel NewModel(int seed = 1, float? goldChance = 1f)
        {
            var m = new PerkModel(PerkCatalog.Build(), new MemoryStore(), new System.Random(seed));
            m.Begin("ch1");
            m.GoldEnabled = true;
            m.GoldChanceOverride = goldChance;
            return m;
        }

        static int GoldCount(IReadOnlyList<PerkCard> offer) => offer.Count(c => c.Definition.IsGold);

        // ---------------------------------------------------------------- 出方

        [Test]
        public void Chance_IsThreePercent_AndEliteEight_ChestNever()
        {
            Assert.AreEqual(0.03f, GoldBlessingRules.ChanceFor(PickKind.Level), 1e-6f);
            Assert.AreEqual(0.08f, GoldBlessingRules.ChanceFor(PickKind.MusouCaptain), 1e-6f);
            Assert.AreEqual(0f, GoldBlessingRules.ChanceFor(PickKind.Chest));
            // 8 回の祝福で 1 枚以上出る率がおよそ 2 割強（2026-12-09 調整）。
            double atLeastOne = 1.0 - System.Math.Pow(1.0 - GoldBlessingRules.Chance, 8);
            Assert.That(atLeastOne, Is.InRange(0.18, 0.26));
        }

        [Test]
        public void Rolled_CountsAboutThreePercent_WithFixedSeed()
        {
            var rng = new System.Random(7);
            int hits = 0;
            for (int i = 0; i < 20000; i++) if (GoldBlessingRules.Rolled(rng.NextDouble(), GoldBlessingRules.Chance)) hits++;
            Assert.That(hits / 20000.0, Is.InRange(0.025, 0.035));
        }

        [Test]
        public void GoldNeverInNormalDraw_AndNeverWhenDisabled()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var m = NewModel(seed);
                m.GoldEnabled = false; // 無双でない章
                m.EnqueuePick(PickKind.Level);
                Assert.AreEqual(0, GoldCount(m.CurrentOffer()), "seed " + seed);
            }
        }

        [Test]
        public void WhenRolled_ExactlyOneGold_ReplacesTheLastCard()
        {
            var m = NewModel();
            m.EnqueuePick(PickKind.Level);
            var offer = m.CurrentOffer();
            Assert.AreEqual(3, offer.Count);
            Assert.AreEqual(1, GoldCount(offer), "1 回に 1 枚まで");
            Assert.IsTrue(offer[2].Definition.IsGold, "最後の 1 枚が金に置き換わる");
        }

        [Test]
        public void Reroll_KeepsTheGold_SoYouCannotFishForIt()
        {
            var m = NewModel();
            m.EnqueuePick(PickKind.Level);
            int gold = m.CurrentOffer()[2].Definition.Id;
            m.GoldChanceOverride = 0f; // 選び直しで引き直すなら、ここで金は消えるはず
            m.AddReroll();
            Assert.IsTrue(m.Reroll());
            Assert.AreEqual(gold, m.CurrentOffer().First(c => c.Definition.IsGold).Definition.Id, "選び直しても同じ金が残る");
        }

        [Test]
        public void OwnedGold_IsNeverOfferedAgain()
        {
            var m = NewModel();
            var seen = new HashSet<int>();
            for (int i = 0; i < 12; i++)
            {
                m.EnqueuePick(PickKind.Level);
                var offer = m.CurrentOffer();
                if (offer.Count == 0) break;
                int g = offer.ToList().FindIndex(c => c.Definition.IsGold);
                if (g < 0) { m.Choose(0); continue; }
                Assert.IsTrue(seen.Add(offer[g].Definition.Id), "同じ金が 2 度出た：" + offer[g].Definition.Name);
                m.Choose(g);
                while (m.PendingCount.CurrentValue > 0) m.Choose(0); // ダブルピックのおまけも消化
            }
            Assert.GreaterOrEqual(seen.Count, 4, "持っていない金から順に出る");
        }

        [Test]
        public void GoldenFamily_NotOfferedWithoutADominantFamily()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var m = NewModel(seed);
                m.EnqueuePick(PickKind.Level); // まだ何も持っていない＝一番多い系統が無い
                Assert.AreNotEqual(PerkIds.GoldenFamily, m.CurrentOffer()[2].Definition.Id, "seed " + seed);
            }
        }

        // ---------------------------------------------------------------- 効果

        [Test]
        public void Twin_LetsYouPickTwoFromTheNextOffers()
        {
            var m = NewModel(goldChance: 0f);
            m.DebugGrant(PerkIds.GoldTwin);
            m.EnqueuePick(PickKind.Level);
            var first = m.CurrentOffer();
            Assert.AreEqual(3, first.Count);
            Assert.AreEqual(1, m.ExtraPicksInOffer);
            int a = first[0].Definition.Id;
            Assert.IsTrue(m.Choose(0));
            Assert.AreEqual(1, m.PendingCount.CurrentValue, "おまけの 1 枚が残る間は機会を使い切らない");
            var rest = m.CurrentOffer();
            Assert.AreEqual(2, rest.Count, "選んだ 1 枚を抜いた残りの 2 枚");
            Assert.IsFalse(rest.Any(c => c.Definition.Id == a));
            Assert.IsTrue(m.Choose(0));
            Assert.AreEqual(0, m.PendingCount.CurrentValue, "2 枚選んだら終わり");
        }

        [Test]
        public void GoldenFamily_RaisesDominantFamilyToLevel2_AndFutureCardsComeAtLevel2()
        {
            // 天空を 2 枚持たせ、金のうち黄金の系統だけが残るようにして、選ぶ経路で取る（DebugGrant は効果を掛けないため）。
            var m2 = NewModel(goldChance: 1f);
            m2.DebugGrant(PerkIds.LongHang);
            m2.DebugGrant(PerkIds.StormLanding);
            m2.DebugGrant(PerkIds.GoldCrown); m2.DebugGrant(PerkIds.GoldRebirth); m2.DebugGrant(PerkIds.GoldPact); m2.DebugGrant(PerkIds.GoldTwin); // 残る金は黄金の系統だけ
            m2.EnqueuePick(PickKind.Level);
            var offer = m2.CurrentOffer();
            int g = offer.ToList().FindIndex(c => c.Definition.Id == PerkIds.GoldenFamily);
            Assert.GreaterOrEqual(g, 0, "残る金は黄金の系統");
            m2.Choose(g);
            while (m2.PendingCount.CurrentValue > 0) m2.Choose(0); // ダブルピックのおまけ
            Assert.AreEqual(2, m2.LevelOf(PerkIds.LongHang));
            Assert.AreEqual(2, m2.LevelOf(PerkIds.StormLanding));
            Assert.AreEqual(PerkFamily.Sky, m2.GoldenFamily);
            // この先の天空のカードは段階 2 で出る。
            for (int i = 0; i < 8; i++)
            {
                m2.EnqueuePick(PickKind.Level);
                foreach (var c in m2.CurrentOffer())
                    if (c.Definition.Family == PerkFamily.Sky && c.Definition.Kind == PerkKind.Perk)
                        Assert.AreEqual(2, c.NewLevel, c.Definition.Name);
                while (m2.PendingCount.CurrentValue > 0 && m2.CurrentOffer().Count > 0) m2.Choose(0);
            }
        }

        [Test]
        public void Rebirth_OnlyOnce_AndOnlyWhenOwned()
        {
            var m = NewModel(goldChance: 0f);
            Assert.IsFalse(m.TryConsumeRebirth(), "持っていない");
            m.DebugGrant(PerkIds.GoldRebirth);
            int fired = 0;
            m.Rebirths.Subscribe(_ => fired++);
            Assert.IsTrue(m.TryConsumeRebirth());
            Assert.IsFalse(m.TryConsumeRebirth(), "1 走りに 1 度");
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void Rebirth_SavesThePlayer_FromBurnOutAndFromAHit()
        {
            var s = new PlayerDamageSettings { MaxHp = 100f };
            var hp = new PlayerHealthModel();
            hp.Reset(s);
            int left = 1;
            hp.LastChanceCheck = () => left-- > 0;
            hp.SetFromFlame(0f, s);
            Assert.IsFalse(hp.IsDead.CurrentValue, "燃え尽きても 1 度は立つ");
            Assert.AreEqual(1, hp.LastChanceSerial);
            hp.TakeDamage(999f);
            Assert.IsTrue(hp.IsDead.CurrentValue, "2 度目は倒れる");
        }

        [Test]
        public void Crown_HalvesTheHitsToReachEachFeverTier()
        {
            var combo = new ComboCounterModel();
            combo.FeverHitsScale = GoldBlessingRules.CrownFeverHitsScale;
            for (int i = 0; i < 10; i++) combo.OnHit();
            Assert.AreEqual(1, combo.FeverTier, "昂揚は 10 連撃");
            for (int i = 0; i < 15; i++) combo.OnHit();
            Assert.AreEqual(2, combo.FeverTier, "高鳴は 25 連撃");
            for (int i = 0; i < 25; i++) combo.OnHit();
            Assert.AreEqual(3, combo.FeverTier, "極限は 50 連撃");
            Assert.AreEqual(50, combo.Count.CurrentValue, "表示の連撃数はそのまま");
        }

        [Test]
        public void Pact_DoublesKillRefill()
        {
            var a = new LifeFlameModel(); a.OnHit(0.5f);
            var b = new LifeFlameModel(); b.OnHit(0.5f);
            float before = a.Flame.CurrentValue;
            a.OnKill(0);
            b.OnKill(0, GoldBlessingRules.PactRefillScale);
            Assert.AreEqual((a.Flame.CurrentValue - before) * 2f, b.Flame.CurrentValue - before, 1e-4f);
            Assert.AreEqual(2f, GoldBlessingRules.PactBurnScale);
            Assert.AreEqual(2f, GoldBlessingRules.PactDamageScale);
        }

        // ---------------------------------------------------------------- 共通 5 枚

        [Test]
        public void MusouCommons_Values()
        {
            Assert.AreEqual(1f, PerkEffects.EmberMagnetScale(0));
            Assert.AreEqual(1.5f, PerkEffects.EmberMagnetScale(1));
            Assert.AreEqual(2f, PerkEffects.EmberMagnetScale(2));
            Assert.AreEqual(0.85f, PerkEffects.SlowBurnScale(1), 1e-6f);
            Assert.AreEqual(0.7f, PerkEffects.SlowBurnScale(2), 1e-6f);
            Assert.AreEqual(0.5f, PerkEffects.ComboBreathSeconds(1));
            Assert.AreEqual(1f, PerkEffects.ComboBreathSeconds(2));
            Assert.AreEqual(2f, PerkEffects.LingeringAwakeningSeconds(1));
            Assert.AreEqual(4f, PerkEffects.LingeringAwakeningSeconds(2));
            Assert.AreEqual(1.3f, PerkEffects.EliteDamageScale(1), 1e-6f);
            Assert.AreEqual(1.6f, PerkEffects.EliteDamageScale(2), 1e-6f);
        }

        [Test]
        public void ComboBreath_ExtendsTheWindow()
        {
            var combo = new ComboCounterModel();
            combo.UseMusouWindow();
            combo.WindowBonus = PerkEffects.ComboBreathSeconds(2);
            combo.OnHit();
            combo.Tick(2.5f);
            Assert.AreEqual(1, combo.Count.CurrentValue, "2 秒＋1 秒の猶予なので 2.5 秒ではまだ続く");
            combo.Tick(0.6f);
            Assert.AreEqual(0, combo.Count.CurrentValue);
        }

        [Test]
        public void LingeringAwakening_AddsSecondsOnTopOfTheCap()
        {
            var a = new MusouAwakening();
            Assert.IsTrue(a.Start(true, PerkEffects.LingeringAwakeningSeconds(2)));
            Assert.AreEqual(MusouRunRules.AwakeningSeconds + 4f, a.Remaining, 1e-4f);
            a.AddKills(1000);
            Assert.AreEqual(MusouRunRules.AwakeningMaximum + 4f, a.Remaining, 1e-4f, "撃破で伸びる上限も同じだけ上がる");
        }

        [Test]
        public void MusouCommons_AreInTheCatalog_AndMarkedMusouOnly()
        {
            var list = PerkCatalog.Build();
            foreach (int id in PerkIds.MusouOnly)
            {
                var p = list.First(x => x.Id == id);
                Assert.AreEqual(PerkFamily.Common, p.Family);
                Assert.IsTrue(p.Implemented, p.Name);
            }
            CollectionAssert.AreEquivalent(new[] { "火寄せ", "常世の灯", "連環", "名残火", "首狩り", "残火の覇気", "疾風連撃" },
                PerkIds.MusouOnly.Select(id => list.First(x => x.Id == id).Name));
        }
    }
}

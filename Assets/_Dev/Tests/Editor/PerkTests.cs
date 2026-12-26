using System.Collections.Generic;
using System.Linq;
using System.IO;
using R3;
using NUnit.Framework;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests
{
    /// <summary>
    /// 章ごとの強化（Perks）の EditMode テスト：経験値とレベルの曲線・抽選の決まり・段階の重ね・選び直し・章ごとの保存と破棄・各強化の効果の数値。
    /// 画面（PerkSelectView / PerkHudView）と PlayerPresenter への配線は Play で確かめる（View は MonoBehaviour）。
    /// </summary>
    public class PerkTests
    {
        // ---------------------------------------------------------------- 道具

        sealed class MemoryStore : IPerkStore
        {
            public string Region { get; private set; } = "";
            public string Json { get; private set; } = "";
            public int Writes;
            public void Write(string region, string json, bool immediate) { Region = region; Json = json; Writes++; }
        }

        static PerkDefinition P(int id, PerkFamily fam, bool implemented = true, bool set = false) =>
            new PerkDefinition { Id = id, Family = fam, Kind = set ? PerkKind.SpecialSet : PerkKind.Perk, Name = "P" + id, Level1Text = "l1",
                                 Level2Text = set ? "" : "l2", Implemented = implemented, SpecialSetId = set ? "sky" : "" };

        /// <summary>天空の特殊攻撃 1・残光 3・共通 3・狂戦士 3・氷 1（未実装）・灯の精 1（未実装）。</summary>
        static List<PerkDefinition> Catalog() => new List<PerkDefinition>
        {
            P(101, PerkFamily.Sky, set: true),
            P(1, PerkFamily.Afterglow), P(2, PerkFamily.Afterglow), P(3, PerkFamily.Afterglow),
            P(4, PerkFamily.Common), P(5, PerkFamily.Common), P(6, PerkFamily.Common),
            P(17, PerkFamily.Berserk), P(18, PerkFamily.Berserk), P(19, PerkFamily.Berserk),
            P(11, PerkFamily.Frost, implemented: false),
            P(20, PerkFamily.Wisp, implemented: false),
        };

        static PerkModel NewModel(MemoryStore store, int seed = 1, List<PerkDefinition> catalog = null, string region = "ch1")
        {
            var m = new PerkModel(catalog ?? Catalog(), store, new System.Random(seed));
            m.Begin(region);
            return m;
        }

        // ---------------------------------------------------------------- 章ごとの系統の絞り込み（12-06）

        [Test]
        public void RestrictFamilies_OnlyAllowedBuildsAndCommonAreOffered()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var m = NewModel(new MemoryStore(), seed);
                m.RestrictFamilies(new[] { PerkFamily.Afterglow });
                m.EnqueuePick(PickKind.Level);
                foreach (var c in m.CurrentOffer())
                    Assert.That(c.Definition.Family == PerkFamily.Afterglow || c.Definition.Family == PerkFamily.Common,
                        $"seed {seed}: 絞った系統と共通だけが出る（{c.Definition.Family} が出た）");
                m.Dispose();
            }
        }

        [Test]
        public void Chapter1Builds_AreSkyFireWispAfterglow()
        {
            CollectionAssert.AreEquivalent(new[] { PerkFamily.Sky, PerkFamily.Fire, PerkFamily.Wisp, PerkFamily.Afterglow }, ChapterBuilds.Chapter1);
        }

        // ---------------------------------------------------------------- 経験値とレベルの曲線

        [Test]
        public void MusouCaptainRewardsOneImprovedPickAndDoesNotRepeatMilestones()
        {
            var store = new MemoryStore();
            using var model = NewModel(store);
            model.DebugGrant(1);
            model.UpgradeNextMusouBlessing();
            model.GrantMusouBlessings(45);
            model.GrantMusouBlessings(45);
            Assert.AreEqual(1, model.PendingCount.CurrentValue);
            Assert.AreEqual(PickKind.MusouCaptain, model.NextPick);
            Assert.AreEqual(1, model.CurrentOffer()[0].Definition.Id);
            Assert.IsTrue(model.CurrentOffer()[0].IsUpgrade);
            Assert.IsTrue(model.Choose(0));
            model.GrantMusouBlessings(100);
            Assert.AreEqual(PickKind.Level, model.NextPick);
        }

        [Test]
        public void Curve_FirstLevelNeedsThirty_ThenGrowsByFourteen()
        {
            Assert.AreEqual(16, PerkRules.XpToNext(1));
            Assert.AreEqual(22, PerkRules.XpToNext(2));
            Assert.AreEqual(30, PerkRules.XpToNext(3));
            Assert.AreEqual(38, PerkRules.XpToNext(4));
        }

        [Test]
        public void Curve_LevelForTotalXp_MatchesCumulativeThresholds()
        {
            Assert.AreEqual(1, PerkRules.LevelFor(0));
            Assert.AreEqual(1, PerkRules.LevelFor(15));
            Assert.AreEqual(2, PerkRules.LevelFor(16));
            Assert.AreEqual(2, PerkRules.LevelFor(37));
            Assert.AreEqual(3, PerkRules.LevelFor(38));
            for (int lv = 1; lv <= 12; lv++)
            {
                int need = PerkRules.CumulativeXp(lv);
                Assert.AreEqual(lv, PerkRules.LevelFor(need), "ちょうど届いた");
                if (need > 0) Assert.AreEqual(lv - 1, PerkRules.LevelFor(need - 1), "1 足りない");
            }
        }

        [Test]
        public void Curve_ChapterBudgets_GiveAboutSixToEightPicks()
        {
            // Tinker/Perks/Audit Chapter XP の見積もり（欠片と同じ値の合計）＋拠点の制圧ボーナス。第 1 章はチュートリアルの 30 込み。
            // 第 1 章 296＋3×30、第 2 章 519＋3×30、第 3 章 370＋3×30、第 4 章 589＋4×30。
            int Picks(int killXp, bool tutorial)
            {
                int xp = killXp + (tutorial ? PerkRules.FirstLevelXp : 0);
                return PerkRules.LevelFor(xp) - 1;
            }
            Assert.GreaterOrEqual(Picks(296 + 90, true), 8, "第 1 章");
            Assert.GreaterOrEqual(Picks(519 + 90, false), 10, "第 2 章");
            Assert.GreaterOrEqual(Picks(370 + 90, false), 8, "第 3 章");
            Assert.GreaterOrEqual(Picks(589 + 120, false), 11, "第 4 章");
        }

        // ---------------------------------------------------------------- モデル：経験値・選べる回数・選び直し

        [Test]
        public void Xp_LevelUpAddsPendingPickAndRerollToken()
        {
            var m = NewModel(new MemoryStore());
            Assert.IsFalse(m.AddXp(8));
            Assert.AreEqual(0, m.PendingCount.CurrentValue);
            Assert.IsTrue(m.AddXp(8)); // 16 でレベル 2
            Assert.AreEqual(2, m.Level.CurrentValue);
            Assert.AreEqual(1, m.PendingCount.CurrentValue);
            Assert.AreEqual(1, m.Rerolls.CurrentValue);
        }

        [Test]
        public void Xp_BigGainSkipsSeveralLevels_StocksEachOne()
        {
            var m = NewModel(new MemoryStore());
            var ups = new List<int>();
            m.LevelUps.Subscribe(ups.Add);
            m.AddXp(PerkRules.CumulativeXp(5)); // 一気にレベル 5
            Assert.AreEqual(5, m.Level.CurrentValue);
            Assert.AreEqual(4, m.PendingCount.CurrentValue);
            Assert.AreEqual(4, m.Rerolls.CurrentValue);
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5 }, ups);
        }

        [Test]
        public void Xp_RatioWithinLevel()
        {
            var m = NewModel(new MemoryStore());
            m.AddXp(8);
            Assert.AreEqual(0.5f, m.XpRatio, 1e-4f);
            m.AddXp(8 + 11); // レベル 2 になって 11/22
            Assert.AreEqual(0.5f, m.XpRatio, 1e-4f);
        }

        [Test]
        public void Tutorial_GrantGivesExactlyOneLevel_Once()
        {
            var store = new MemoryStore();
            var m = NewModel(store);
            Assert.IsTrue(m.GrantTutorialLevel());
            Assert.AreEqual(2, m.Level.CurrentValue);
            Assert.AreEqual(1, m.PendingCount.CurrentValue);
            Assert.IsFalse(m.GrantTutorialLevel(), "2 回目は与えない");
            // 章を読み直しても（つづきから）二重に与えない。
            var again = NewModel(store);
            Assert.IsFalse(again.GrantTutorialLevel());
            Assert.AreEqual(2, again.Level.CurrentValue);
        }

        [Test]
        public void Rerolls_AreSpentOnePerReroll_AndStockAcrossLevels()
        {
            var m = NewModel(new MemoryStore());
            m.AddXp(PerkRules.CumulativeXp(3)); // 2 レベル分＝選び直し 2
            Assert.AreEqual(2, m.Rerolls.CurrentValue);
            var first = ids(m.CurrentOffer());
            Assert.IsTrue(m.Reroll());
            Assert.AreEqual(1, m.Rerolls.CurrentValue);
            Assert.IsTrue(m.Reroll());
            Assert.AreEqual(0, m.Rerolls.CurrentValue);
            Assert.IsFalse(m.Reroll(), "権利が無ければ選び直せない");
            Assert.AreEqual(2, m.PendingCount.CurrentValue, "選び直しでは選べる回数は減らない");
            Assert.AreEqual(3, first.Count);
        }

        static List<int> ids(IReadOnlyList<PerkCard> cards)
        {
            var l = new List<int>();
            foreach (var c in cards) l.Add(c.Definition.Id);
            return l;
        }

        [Test]
        public void Reroll_AvoidsTheCardsCurrentlyShown()
        {
            // 候補が十分あれば、選び直すと今の 3 枚と重ならない。
            var m = NewModel(new MemoryStore(), seed: 7);
            m.AddXp(PerkRules.CumulativeXp(4)); // 最初の 1 回ではない状況にするため 1 つ選ぶ
            m.Choose(0);
            for (int i = 0; i < 20; i++)
            {
                var before = ids(m.CurrentOffer());
                if (!m.Reroll()) break;
                var after = ids(m.CurrentOffer());
                foreach (int id in after) Assert.IsFalse(before.Contains(id), $"{id} が重なった");
            }
        }

        // ---------------------------------------------------------------- 抽選

        [Test]
        public void Draw_FirstPick_ThreeDifferentFamilies_AtLeastOneSpecialSet()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var m = NewModel(new MemoryStore(), seed);
                m.AddXp(30);
                var offer = m.CurrentOffer();
                Assert.AreEqual(3, offer.Count);
                var fams = new HashSet<PerkFamily>();
                bool hasSet = false;
                foreach (var c in offer) { fams.Add(c.Definition.Family); hasSet |= c.Definition.IsSpecialSet; }
                Assert.AreEqual(3, fams.Count, $"seed {seed}: 系統が重なった");
                Assert.IsTrue(hasSet, $"seed {seed}: 特殊攻撃のカードが無い");
            }
        }

        [Test]
        public void Draw_NeverOffersUnimplementedOrMaxedCards_NorOwnedSpecialSet()
        {
            var m = NewModel(new MemoryStore(), 3);
            m.AddXp(PerkRules.CumulativeXp(12));
            int safety = 0;
            while (m.PendingCount.CurrentValue > 0 && safety++ < 40)
            {
                var offer = m.CurrentOffer();
                if (offer.Count == 0) { m.DiscardPending(); continue; }
                foreach (var c in offer)
                {
                    Assert.IsTrue(c.Definition.Implemented, "未実装は出さない");
                    Assert.IsTrue(m.LevelOf(c.Definition.Id) < c.Definition.MaxLevel, "最大・持っている特殊攻撃のカードは出さない");
                }
                m.Choose(0);
            }
            foreach (var (def, level) in m.Owned()) Assert.LessOrEqual(level, def.MaxLevel);
        }

        [Test]
        public void Draw_FewerCandidatesThanThree_ShowsWhatsLeft()
        {
            var catalog = new List<PerkDefinition> { P(1, PerkFamily.Afterglow), P(2, PerkFamily.Common) };
            var m = NewModel(new MemoryStore(), 1, catalog);
            m.AddXp(30);
            Assert.AreEqual(2, m.CurrentOffer().Count);
        }

        static BuildState StateOf(IReadOnlyList<PerkDefinition> all, params int[] ownedIds)
        {
            var fams = new List<PerkFamily>();
            foreach (int id in ownedIds) fams.Add(all.First(p => p.Id == id).Family);
            return BuildStates.Compute(fams, fams);
        }

        static List<PerkDefinition> DrawWith(IReadOnlyList<PerkDefinition> all, int[] owned, PickKind kind, int seed, bool first = false, int count = 3)
        {
            var build = StateOf(all, owned);
            bool hasSet = owned.Any(id => all.First(p => p.Id == id).IsSpecialSet);
            return PerkDraw.Draw(all, id => owned.Contains(id) ? 1 : 0, kind, first, new System.Random(seed), count, null, build, hasSet);
        }

        [Test]
        public void Draw_NormalPick_OneFromDominant_OneFromUnownedFamily()
        {
            var all = PerkCatalog.Build();
            // 残光を 2 枚（1, 2）持っている＝一番多い系統は残光。実装済みで残光の残りは 3 のみ。
            int[] owned = { 1, 2 };
            for (int seed = 0; seed < 50; seed++)
            {
                var offer = DrawWith(all, owned, PickKind.Level, seed);
                Assert.AreEqual(3, offer.Count);
                Assert.IsTrue(offer.Any(p => p.Family == PerkFamily.Afterglow), $"seed {seed}: 今の系統から 1 枚");
                Assert.IsTrue(offer.Any(p => PerkFamilies.IsBuild(p.Family) && p.Family != PerkFamily.Afterglow), $"seed {seed}: 持っていない系統から 1 枚");
            }
        }

        [Test]
        public void Draw_BossPick_AlwaysHasOneFromDominantFamily()
        {
            var all = PerkCatalog.Build();
            for (int seed = 0; seed < 50; seed++)
            {
                var offer = DrawWith(all, new[] { 19 }, PickKind.Rare, seed); // 狂戦士を 1 枚（しぶとさ。段階 2 として出る）
                Assert.AreEqual(3, offer.Count);
                Assert.IsTrue(offer.Any(p => p.Family == PerkFamily.Berserk), $"seed {seed}");
            }
        }

        [Test]
        public void Draw_SpecialSetIsMoreLikely_UntilOneIsPicked()
        {
            var all = Catalog();
            int withSet = 0, trials = 400;
            for (int seed = 0; seed < trials; seed++)
            {
                var offer = DrawWith(all, new[] { 1 }, PickKind.Level, seed); // 残光 1 枚持ち
                if (offer.Any(p => p.IsSpecialSet)) withSet++;
            }
            Assert.Greater(withSet, trials * 0.4f, "特殊攻撃のカードが出やすい（重み付き）");
            var owned = DrawWith(all, new[] { 101 }, PickKind.Level, 1);
            Assert.IsFalse(owned.Any(p => p.IsSpecialSet), "選んだ特殊攻撃のカードは出ない");
        }

        [Test]
        public void Draw_EmptySlotsAreFilledFromTheRestOfThePool()
        {
            // 候補が共通だけ（系統の枠が全部空）でも 3 枚埋まる。
            var all = new List<PerkDefinition> { P(4, PerkFamily.Common), P(5, PerkFamily.Common), P(6, PerkFamily.Common), P(7, PerkFamily.Common) };
            var offer = PerkDraw.Draw(all, _ => 0, PickKind.Level, false, new System.Random(1), 3, null, BuildState.Empty, false);
            Assert.AreEqual(3, offer.Count);
            Assert.AreEqual(3, offer.Distinct().Count());
        }

        [Test]
        public void Draw_ChestOffersTwoCards()
        {
            var m = NewModel(new MemoryStore(), 2);
            m.EnqueuePick(PickKind.Chest);
            Assert.AreEqual(2, m.CurrentOffer().Count);
        }

        [Test]
        public void Offer_StaysTheSameUntilChosen()
        {
            var m = NewModel(new MemoryStore(), 4);
            m.AddXp(30);
            var a = ids(m.CurrentOffer());
            var b = ids(m.CurrentOffer());
            CollectionAssert.AreEqual(a, b);
        }

        // ---------------------------------------------------------------- 重ねる

        [Test]
        public void Stacking_PickingTheSamePerkAgainMakesLevelTwo_ThenItNoLongerAppears()
        {
            var catalog = new List<PerkDefinition> { P(1, PerkFamily.Afterglow), P(4, PerkFamily.Common), P(17, PerkFamily.Berserk) };
            var m = NewModel(new MemoryStore(), 1, catalog);
            m.AddXp(PerkRules.CumulativeXp(4)); // 3 回選べる
            int firstIndex = ids(m.CurrentOffer()).IndexOf(1);
            Assert.IsTrue(m.Choose(firstIndex));
            Assert.AreEqual(1, m.LevelOf(1));
            // 2 回目：1 は段階 2 への強化として出る。
            var offer = m.CurrentOffer();
            var card = offer[ids(offer).IndexOf(1)];
            Assert.IsTrue(card.IsUpgrade);
            Assert.AreEqual(2, card.NewLevel);
            Assert.IsTrue(m.Choose(ids(offer).IndexOf(1)));
            Assert.AreEqual(2, m.LevelOf(1));
            // 3 回目：最大になった 1 はもう出ない。
            Assert.IsFalse(ids(m.CurrentOffer()).Contains(1));
        }

        [Test]
        public void Choosing_ConsumesOnePending_AndReportsTheChange()
        {
            var m = NewModel(new MemoryStore(), 1);
            m.AddXp(PerkRules.CumulativeXp(3));
            var changed = new List<int>();
            m.PerkChanged.Subscribe(changed.Add);
            int before = m.PendingCount.CurrentValue;
            var id = m.CurrentOffer()[0].Definition.Id;
            Assert.IsTrue(m.Choose(0));
            Assert.AreEqual(before - 1, m.PendingCount.CurrentValue);
            CollectionAssert.AreEqual(new[] { id }, changed);
            Assert.IsFalse(m.Choose(7), "範囲外は選べない");
        }

        // ---------------------------------------------------------------- 章ごとの保存と破棄

        [Test]
        public void Save_SameChapter_KeepsEverythingOnContinue()
        {
            var store = new MemoryStore();
            var m = NewModel(store, 1, null, "ch1");
            m.AddXp(PerkRules.CumulativeXp(3));
            m.Choose(0);
            int id = new List<(PerkDefinition def, int level)>(m.Owned())[0].def.Id;
            int xp = m.Xp.CurrentValue, pending = m.PendingCount.CurrentValue, rerolls = m.Rerolls.CurrentValue;

            var again = NewModel(store, 9, null, "ch1"); // つづきから（同じ章）
            Assert.AreEqual(xp, again.Xp.CurrentValue);
            Assert.AreEqual(pending, again.PendingCount.CurrentValue);
            Assert.AreEqual(rerolls, again.Rerolls.CurrentValue);
            Assert.AreEqual(1, again.LevelOf(id));
            Assert.AreEqual(1, again.Picks);
        }

        [Test]
        public void Save_DifferentChapter_ClearsPerksAndXp()
        {
            var store = new MemoryStore();
            var m = NewModel(store, 1, null, "ch1");
            m.AddXp(PerkRules.CumulativeXp(4));
            m.Choose(0);
            var next = NewModel(store, 1, null, "ch2");
            Assert.AreEqual(0, next.OwnedCount);
            Assert.AreEqual(0, next.Xp.CurrentValue);
            Assert.AreEqual(1, next.Level.CurrentValue);
            Assert.AreEqual(0, next.PendingCount.CurrentValue);
            Assert.AreEqual(0, next.Rerolls.CurrentValue);
            Assert.AreEqual("ch2", store.Region, "持ち主の章が書き換わる");
        }

        [Test]
        public void Save_Hub_IsDisabledAndDoesNotTouchTheSave()
        {
            var store = new MemoryStore();
            var m = NewModel(store, 1, null, "ch1");
            m.AddXp(40);
            int writes = store.Writes;
            var hub = NewModel(store, 1, null, "hub");
            Assert.IsFalse(hub.Enabled);
            Assert.IsFalse(hub.AddXp(500));
            Assert.AreEqual(writes, store.Writes);
            Assert.AreEqual("ch1", store.Region);
            Assert.IsFalse(NewModel(store, 1, null, "").Enabled);
        }

        [Test]
        public void Save_DeathDoesNotLoseAnything_ModelHasNoDeathPath()
        {
            // 死んでも強化・経験値は失わない（このモデルは死亡を知らない）。シーンを読み直す＝Begin し直しても同じ章なら残る。
            var store = new MemoryStore();
            var m = NewModel(store, 1);
            m.AddXp(PerkRules.CumulativeXp(3));
            m.Choose(0);
            var respawned = NewModel(store, 2);
            Assert.AreEqual(m.OwnedCount, respawned.OwnedCount);
            Assert.AreEqual(m.Xp.CurrentValue, respawned.Xp.CurrentValue);
        }

        [Test]
        public void Xp_IsMarkedDirtyWithoutImmediateWrite_UntilALevelUp()
        {
            var store = new MemoryStore();
            var m = NewModel(store);
            int w = store.Writes;
            m.AddXp(5); // レベルは上がらない：書くのは印だけ（immediate=false でも Write は呼ぶ）
            Assert.AreEqual(w + 1, store.Writes);
            StringAssert.Contains("\"Xp\":5", store.Json);
        }

        // ---------------------------------------------------------------- しぶとさ

        [Test]
        public void Tenacity_EndureOncePerRest()
        {
            var catalog = new List<PerkDefinition> { P(19, PerkFamily.Berserk) };
            var m = NewModel(new MemoryStore(), 1, catalog);
            Assert.IsFalse(m.TryConsumeEndure(), "持っていなければ耐えない");
            m.AddXp(30);
            m.Choose(0);
            Assert.IsTrue(m.EndureReady);
            Assert.IsTrue(m.TryConsumeEndure());
            Assert.IsFalse(m.TryConsumeEndure(), "1 度だけ");
            m.RestoreEndure(); // 灯火台で休む
            Assert.IsTrue(m.TryConsumeEndure());
        }

        [Test]
        public void Tenacity_HealthModel_SurvivesWithOneHp_ThenDiesNextTime()
        {
            var health = new PlayerHealthModel();
            var settings = PlayerDamageSettings.Default;
            health.Reset(settings);
            int uses = 0;
            health.EndureCheck = () => uses++ == 0;
            health.TakeDamage(settings.MaxHp * 5f);
            Assert.IsFalse(health.IsDead.CurrentValue);
            Assert.AreEqual(1f, health.Hp.CurrentValue, 1e-4f);
            Assert.AreEqual(1, health.EndureSerial);
            health.TakeDamage(10f);
            Assert.IsTrue(health.IsDead.CurrentValue, "2 回目の致命傷は耐えられない");
        }

        // ---------------------------------------------------------------- 効果の数値（Docs/Perks.md のとおり）

        [Test]
        public void Effects_AfterimageBlast()
        {
            Assert.AreEqual(0f, PerkEffects.AfterimageRadius(0));
            Assert.AreEqual(3f, PerkEffects.AfterimageRadius(1));
            Assert.AreEqual(4.5f, PerkEffects.AfterimageRadius(2));
            Assert.AreEqual(8f, PerkEffects.AfterimageDamage(1));
            Assert.AreEqual(14f, PerkEffects.AfterimageDamage(2));
        }

        [Test]
        public void Effects_Foresight()
        {
            Assert.AreEqual(8f, PerkEffects.ForesightMusou(1));
            Assert.AreEqual(15f, PerkEffects.ForesightMusou(2));
            Assert.AreEqual(15f, PerkEffects.ForesightSpirit(1));
            Assert.AreEqual(1f, PerkEffects.ForesightDamageScale(1));
            Assert.AreEqual(1.5f, PerkEffects.ForesightDamageScale(2));
        }

        [Test]
        public void Effects_DoubleWarp_ExtraWarps_AllowThreeInTotalAtLevelTwo()
        {
            Assert.AreEqual(0, PerkEffects.ExtraWarps(0));
            Assert.AreEqual(1, PerkEffects.ExtraWarps(1));
            Assert.AreEqual(2, PerkEffects.ExtraWarps(2));
        }

        [Test]
        public void Effects_FlyingBlade_FourthStepThenThird()
        {
            Assert.IsFalse(PerkEffects.FlyingBladeOnStep(0, 4));
            Assert.IsTrue(PerkEffects.FlyingBladeOnStep(1, 4));
            Assert.IsFalse(PerkEffects.FlyingBladeOnStep(1, 3));
            Assert.IsTrue(PerkEffects.FlyingBladeOnStep(2, 3));
            Assert.IsTrue(PerkEffects.FlyingBladeOnStep(2, 4));
            Assert.IsFalse(PerkEffects.FlyingBladeOnStep(2, 2));
        }

        [Test]
        public void Effects_Breaker()
        {
            Assert.IsFalse(PerkEffects.BreakerIsTechnique(0));
            Assert.IsTrue(PerkEffects.BreakerIsTechnique(1));
            Assert.AreEqual(1f, PerkEffects.BreakerPoiseScale(1));
            Assert.AreEqual(1.3f, PerkEffects.BreakerPoiseScale(2));
        }

        [Test]
        public void Effects_ChainLightning_CountsEachCrossingOfTheThreshold()
        {
            Assert.AreEqual(0, PerkEffects.LightningStrikes(0, 0, 200));
            Assert.AreEqual(0, PerkEffects.LightningStrikes(1, 10, 49));
            Assert.AreEqual(1, PerkEffects.LightningStrikes(1, 49, 50));
            Assert.AreEqual(1, PerkEffects.LightningStrikes(1, 48, 57), "1 振りで数ヒット増えても 1 回");
            Assert.AreEqual(2, PerkEffects.LightningStrikes(1, 49, 101), "一気に 2 つ越えれば 2 回");
            Assert.AreEqual(1, PerkEffects.LightningStrikes(2, 29, 31));
            Assert.AreEqual(0, PerkEffects.LightningStrikes(1, 80, 3), "ヒット数が途切れて減った時は 0");
        }

        [Test]
        public void Effects_QuickHands_AttackSpeed()
        {
            Assert.AreEqual(1f, PerkEffects.AttackSpeedScale(0));
            Assert.AreEqual(1.12f, PerkEffects.AttackSpeedScale(1), 1e-4f);
            Assert.AreEqual(1.22f, PerkEffects.AttackSpeedScale(2), 1e-4f);
        }

        [Test]
        public void Effects_SpareEstus_Triumph()
        {
            Assert.AreEqual(1, PerkEffects.ExtraEstus(1));
            Assert.AreEqual(2, PerkEffects.ExtraEstus(2));
            Assert.IsTrue(PerkEffects.TriumphHealsFull(1));
            Assert.AreEqual(0, PerkEffects.TriumphEstus(1));
            Assert.AreEqual(1, PerkEffects.TriumphEstus(2));
            Assert.IsFalse(PerkEffects.TenacityBlast(1));
            Assert.IsTrue(PerkEffects.TenacityBlast(2));
        }

        [Test]
        public void Estus_RestoreAndGrow()
        {
            var estus = new TinkerTinker.GameFlow.EstusModel();
            estus.Reset(4);
            estus.TryUse(); estus.TryUse(); // 2 本
            estus.Restore(1);
            Assert.AreEqual(3, estus.Charges.CurrentValue);
            estus.Restore(5);
            Assert.AreEqual(4, estus.Charges.CurrentValue, "最大を超えない");
            estus.Grow(2);
            Assert.AreEqual(6, estus.Max);
            Assert.AreEqual(6, estus.Charges.CurrentValue);
        }

        // ---------------------------------------------------------------- 回避の連続（二段ワープ）

        [Test]
        public void DoubleWarp_ChainsAnotherEvadeMidWay_UpToTheLimit()
        {
            var model = new PlayerModel();
            var move = PlayerMoveSettings.Default;
            var atk = PlayerAttackSettings.Default;
            var ev = PlayerEvadeSettings.Default;
            var guard = PlayerGuardSettings.Default;
            var skill = PlayerSkillSettings.Default;
            model.ExtraEvades = 1;

            void Tick(bool evadePressed, float evadeNt)
            {
                model.Tick(
                    moveDirWorld: UnityEngine.Vector3.forward, inputMagnitude01: 1f, sprintTogglePressed: false,
                    attackPressed: false, attackNormalizedTime: -1f, evadePressed: evadePressed, evadeNormalizedTime: evadeNt,
                    characterForward: UnityEngine.Vector3.forward, skillPressedIndex: 0, skillNormalizedTime: -1f, guardHeld: false,
                    rootMotionDelta: UnityEngine.Vector3.zero, grounded: true, s: move, atk: atk, ev: ev, g: guard, sk: skill, deltaTime: 0.016f);
            }

            Tick(true, -1f);                       // 回避を始める
            Assert.AreNotEqual(0, model.EvadeDir.CurrentValue);
            int serial = model.EvadeChainSerial;
            Tick(true, 0.1f);                      // まだ早い（出だし）ので受けない
            Assert.AreEqual(serial, model.EvadeChainSerial);
            int finish = model.EvadeFinishSerial;
            Tick(true, 0.4f);                      // 途中で押す → 続けて回避
            Assert.AreEqual(serial + 1, model.EvadeChainSerial);
            Assert.AreEqual(finish + 1, model.EvadeFinishSerial, "今のワープが終わった扱い（残光の衝撃のきっかけ）");
            Tick(true, 0.4f);                      // 上限（1 回）なので、もう続けられない
            Assert.AreEqual(serial + 1, model.EvadeChainSerial);
            Tick(false, 0.95f);                    // 最後まで回避しきる
            Assert.AreEqual(0, model.EvadeDir.CurrentValue);
            Assert.AreEqual(finish + 2, model.EvadeFinishSerial);
        }

        // ---------------------------------------------------------------- 一覧（Docs/Perks.md → PerkTable）

        [Test]
        public void Catalog_Has59Cards_WithFivePurifyCardsAndSixCommon()
        {
            var list = PerkCatalog.Build();
            Assert.AreEqual(82, list.Count, "59 枚＋無双の共通 5 枚＋共通追加 10 枚＋金 8 枚");
            Assert.AreEqual(82, list.Select(p => p.Id).Distinct().Count(), "番号は重ならない");
            foreach (var f in PerkFamilies.Builds)
            {
                var inFam = list.FindAll(p => p.Family == f);
                Assert.AreEqual(f == PerkFamily.Purify ? 5 : 6, inFam.Count, f.ToString());
                Assert.AreEqual(f == PerkFamily.Purify ? 0 : 1, inFam.FindAll(p => p.IsSpecialSet).Count, f.ToString());
            }
            Assert.AreEqual(21, list.FindAll(p => p.Family == PerkFamily.Common && !p.IsGold).Count, "共通 6 枚＋無双の共通 5 枚＋追加 10 枚");
            Assert.AreEqual(8, list.FindAll(p => p.IsGold).Count, "金の祝福 8 枚");
            foreach (var p in list)
            {
                Assert.IsFalse(string.IsNullOrEmpty(p.Name), "名前 " + p.Id);
                Assert.IsFalse(string.IsNullOrEmpty(p.Level1Text), "段階 1 の文 " + p.Name);
                if (!p.IsSpecialSet && !p.IsGold) Assert.IsFalse(string.IsNullOrEmpty(p.Level2Text), "段階 2 の文 " + p.Name);
                Assert.AreEqual(p.IsSpecialSet || p.IsGold ? 1 : 2, p.MaxLevel);
            }
        }

        [Test]
        public void Catalog_KeepsTheTenImplementedIds_WithNewFamilies()
        {
            var list = PerkCatalog.Build();
            PerkFamily F(int id) => list.First(p => p.Id == id).Family;
            Assert.AreEqual(PerkFamily.Afterglow, F(1)); Assert.AreEqual(PerkFamily.Afterglow, F(2)); Assert.AreEqual(PerkFamily.Afterglow, F(3));
            Assert.AreEqual(PerkFamily.Berserk, F(19));
            foreach (int id in new[] { 7, 4, 5, 17, 18 }) Assert.AreEqual(PerkFamily.Common, F(id), "共通 " + id);
            Assert.AreEqual("後光", list.First(p => p.Id == 1).Name);
            Assert.AreEqual("不屈の残り火", list.First(p => p.Id == 19).Name);
            var implemented = list.FindAll(p => p.Implemented);
            // 実装済み＝元の 10 枚＋天空の特殊攻撃（組が実装済み）＋天空の強化 5 枚（102〜106）。ほかの特殊攻撃のカードは未実装＝抽選に出ない。
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4, 5, 6, 7, 18, 19, 101, 102, 103, 104, 105, 106, 111, 114, 115, 121, 122, 123, 124, 125, 126, 131, 132, 133, 134, 135, 136, 141, 142, 144, 145, 146, 151, 161, 162, 163, 164, 165, 171, 172, 173, 174, 175, 176, 182, 183, 184, 185, 186, 191, 192, 193, 194, 195, 196,
                                            152, 153, 154, 155, 156, 157, 158, 159, 160, 166, 167, 168, 169, 170, 177, 901, 902, 903, 904, 905, 906, 907, 908 }, implemented.ConvertAll(p => p.Id)); // 無双の共通 5 枚＋共通追加 10 枚＋金 8 枚。予備の回復薬（17）は外した
            foreach (var p in list.FindAll(p => p.IsSpecialSet && p.Family != PerkFamily.Sky && p.Family != PerkFamily.Afterglow && p.Family != PerkFamily.Frost && p.Family != PerkFamily.Wisp && p.Family != PerkFamily.Berserk && p.Family != PerkFamily.Thunder && p.Family != PerkFamily.Fire && p.Family != PerkFamily.Steel)) Assert.IsFalse(p.Implemented, p.Name);
            Assert.AreEqual(PerkFamily.Thunder, F(6), "雷の連なりは雷の系統へ移った（番号は据え置き）");
        }

        [Test]
        public void Catalog_Build_IsDeterministic()
        {
            var a = PerkCatalog.Build();
            var b = PerkCatalog.Build();
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Id, b[i].Id);
                Assert.AreEqual(a[i].Level1Text, b[i].Level1Text);
                Assert.AreEqual(a[i].Level2Text, b[i].Level2Text);
            }
        }

        [Test]
        public void Table_AssetExistsAndMatchesTheCatalog()
        {
            var table = PerkTable.Load();
            Assert.IsNotNull(table, "Tinker/Perks/Build Perk Table を実行してください");
            // 作り直す前の表はスコープが件数で判別し、コードの一覧を使う。
            var expected = PerkCatalog.All.Where(p => table.Perks.Count == PerkCatalog.All.Count ||
                (p.Family != PerkFamily.Purify && p.Family != PerkFamily.Steel)).ToList();
            CollectionAssert.AreEquivalent(expected.Select(p => p.Id), table.Perks.Select(p => p.Id));
            CollectionAssert.AreEquivalent(expected.Where(p => p.Implemented).Select(p => p.Id),
                table.Perks.Where(p => p.Implemented).Select(p => p.Id));
            Assert.AreEqual(PerkFamily.Afterglow, table.Find(1).Family);
        }

        // ---------------------------------------------------------------- 系統の数え方・共鳴と極み

        [Test]
        public void Build_TierThresholds_NoneResonanceMastery()
        {
            Assert.AreEqual(ResonanceTier.None, BuildStates.TierOf(0));
            Assert.AreEqual(ResonanceTier.None, BuildStates.TierOf(1));
            Assert.AreEqual(ResonanceTier.Resonance, BuildStates.TierOf(2));
            Assert.AreEqual(ResonanceTier.Resonance, BuildStates.TierOf(3));
            Assert.AreEqual(ResonanceTier.Mastery, BuildStates.TierOf(4));
            Assert.AreEqual(ResonanceTier.Mastery, BuildStates.TierOf(6));
        }

        [Test]
        public void Build_Dominant_IsTheMostOwned_TieGoesToTheMostRecent()
        {
            var all = PerkCatalog.Build();
            var s = StateOf(all, 1, 2, 19);      // 残光 2・狂戦士 1
            Assert.IsTrue(s.HasDominant);
            Assert.AreEqual(PerkFamily.Afterglow, s.Dominant);
            Assert.AreEqual(ResonanceTier.Resonance, s.Tier);
            Assert.AreEqual(2, s.Count(PerkFamily.Afterglow));
            Assert.AreEqual(1, s.Count(PerkFamily.Berserk));

            var tie = StateOf(all, 1, 2, 19, 144);  // 残光 2・狂戦士 2、最後は狂戦士
            Assert.AreEqual(PerkFamily.Berserk, tie.Dominant, "同数なら最後に選んだ系統");
            var tie2 = StateOf(all, 19, 144, 1, 2); // 最後は残光
            Assert.AreEqual(PerkFamily.Afterglow, tie2.Dominant);
        }

        [Test]
        public void Build_CommonIsCountedButNeverDominant_AndSpecialSetCardCountsOnce()
        {
            var all = PerkCatalog.Build();
            var s = StateOf(all, 7, 4, 17, 5);    // 共通 4 枚（雷の連なり 6 は雷へ移った）
            Assert.AreEqual(4, s.Count(PerkFamily.Common));
            Assert.IsFalse(s.HasDominant, "共通はビルドではない");
            Assert.AreEqual(ResonanceTier.None, s.Tier);
            var sky = StateOf(all, 101, 102);     // 天空：特殊攻撃 1＋強化 1 ＝ 2 枚（特殊攻撃のカードも 1 枚と数える）
            Assert.AreEqual(2, sky.Count(PerkFamily.Sky));
            Assert.AreEqual(ResonanceTier.Resonance, sky.Tier);
        }

        [Test]
        public void Build_Model_ExposesReactiveStateAndCountsCardsNotLevels()
        {
            var m = NewModel(new MemoryStore(), 1, PerkCatalog.Build());
            var seen = new List<BuildState>();
            m.Build.Subscribe(seen.Add);
            m.DebugGrant(1);
            m.DebugGrant(1, 2); // 同じカードの段階 2 は枚数を増やさない
            Assert.AreEqual(1, m.Build.CurrentValue.Count(PerkFamily.Afterglow));
            m.DebugGrant(2);
            Assert.AreEqual(ResonanceTier.Resonance, m.Build.CurrentValue.Tier);
            m.DebugGrant(3); m.DebugGrant(114);
            Assert.AreEqual(ResonanceTier.Mastery, m.Build.CurrentValue.Tier);
            Assert.AreEqual(PerkFamily.Afterglow, m.Build.CurrentValue.Dominant);
            Assert.GreaterOrEqual(seen.Count, 3, "変わるたびに通知される");
        }

        // ---------------------------------------------------------------- 特殊攻撃のカード

        [Test]
        public void SpecialSet_PickingTheCardSwapsTheSetAndPersists()
        {
            var store = new MemoryStore();
            var m = NewModel(store, 1, PerkCatalog.Build());
            var raised = new List<string>();
            m.SpecialSetChanged.Subscribe(raised.Add);
            Assert.AreEqual("", m.CurrentSpecialSetId);
            m.AddXp(30);
            var offer = m.CurrentOffer();
            int idx = offer.ToList().FindIndex(c => c.Definition.IsSpecialSet);
            Assert.GreaterOrEqual(idx, 0, "最初の 1 回には特殊攻撃のカードが入る");
            // どの組が出るかは抽選次第（5 ビルドとも実装済みになったので、出た組を確かめる）。
            string expected = offer[idx].Definition.SpecialSetId;
            Assert.IsTrue(m.Choose(idx));
            CollectionAssert.AreEqual(new[] { expected }, raised);
            Assert.AreEqual(expected, m.CurrentSpecialSetId);
            Assert.AreEqual(0, m.Build.CurrentValue.Count(PerkFamily.Purify), "組を乗り換えると初期の 1 枚分が外れる");
            // つづきから（同じ章）でも残る。
            var again = NewModel(store, 2, PerkCatalog.Build());
            Assert.AreEqual(expected, again.CurrentSpecialSetId);
            Assert.AreSame(SpecialSets.Find(expected), SpecialSets.Find(again.CurrentSpecialSetId));
        }

        [Test]
        public void SpecialSets_SkyIsReal_OthersArePlaceholdersNotOffered()
        {
            Assert.IsTrue(SpecialSets.Sky.Implemented);
            Assert.AreEqual("ライジングエッジ", SpecialSets.Sky.Special.Name);
            Assert.AreEqual("スカイフォール", SpecialSets.Sky.Ex.Name);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 2, SpecialSets.Sky.Special.SkillIndex, "ライジングエッジ＝Charge2 の枠");
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 1, SpecialSets.Sky.Ex.SkillIndex, "スカイフォール＝Charge1 の枠");
            Assert.IsTrue(SpecialSets.Afterglow.Implemented, "残光の組は実装済み");
            Assert.IsTrue(SpecialSets.Frost.Implemented, "氷の組は実装済み");
            Assert.IsTrue(SpecialSets.Wisp.Implemented, "灯の精の組は実装済み");
            Assert.IsTrue(SpecialSets.Berserk.Implemented, "狂戦士の組は実装済み（これで 5 ビルドとも本物）");
            Assert.IsTrue(SpecialSets.Thunder.Implemented, "雷の組は実装済み（これで 6 ビルドとも本物）");
            Assert.IsTrue(SpecialSets.Fire.Implemented);
            Assert.IsTrue(SpecialSets.Steel.Implemented);
            Assert.IsNull(SpecialSets.Find("nope"));
            Assert.IsTrue(SpecialSets.Sky.OwnsSkill(SpecialSets.Sky.Ex.SkillIndex));
        }

        [Test]
        public void ColorHelper_KeepsBrightnessWhileShiftingHue()
        {
            var baseColor = new UnityEngine.Color(0.15f, 0.7f, 1.9f, 1f);   // 青の HDR（最大 1.9）
            var tint = new UnityEngine.Color(1f, 0.78f, 0.28f, 1f);          // 金
            var shifted = TinkerTinker.CombatVfx.BuildTint.Apply(baseColor, tint, 1f);
            Assert.AreEqual(1.9f, UnityEngine.Mathf.Max(shifted.r, shifted.g, shifted.b), 1e-3f, "明るさ（最大成分）は保つ");
            Assert.Greater(shifted.r, shifted.b, "色相は金へ");
            Assert.AreEqual(baseColor, TinkerTinker.CombatVfx.BuildTint.Apply(baseColor, tint, 0f));
        }
    }
}

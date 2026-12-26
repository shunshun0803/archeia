using NUnit.Framework;
using R3;
using TinkerTinker.LifeFlame;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>命火（いのちび）のルール（仕様：Docs/Notes/LifeFlame.md）。</summary>
    public sealed class LifeFlameTests
    {
        const float Eps = 1e-4f;
        static float Sec(float seconds) => seconds / LifeFlameRules.BurnSeconds; // 秒分 → 割合

        static LifeFlameModel New()
        {
            var m = new LifeFlameModel();
            m.Reset();
            return m;
        }

        [Test]
        public void DoesNotBurn_WhenNotBurning()
        {
            var m = New();
            m.Tick(10f, burning: false);
            Assert.AreEqual(1f, m.Flame.CurrentValue, Eps, "覚醒中・静かな間・近くに敵なしは燃えない");
        }

        /// <summary>細かく刻んで燃やす（減りの重みが量で変わるので、大きな 1 歩だと実際と合わない）。</summary>
        static float SecondsUntil(LifeFlameModel m, float below)
        {
            float t = 0f;
            while (m.Flame.CurrentValue > below && t < 1000f) { m.Tick(0.05f, true); t += 0.05f; }
            return t;
        }

        [Test]
        public void Weight_BurnsFastWhenFull_SlowWhenLow()
        {
            float fullToHalf = SecondsUntil(New(), 0.5f);
            var m = New();
            SecondsUntil(m, 0.5f);
            float halfToEmpty = SecondsUntil(m, 0.0001f);
            Assert.Less(fullToHalf, 55f, "満タンから半分は 1 分かからない（がっつり減る）");
            Assert.Greater(halfToEmpty, fullToHalf * 1.7f, "残りが少ないほど減りが緩む");
            Assert.Greater(fullToHalf + halfToEmpty, 75f, "何もしなくても約 1 分半は持つ（旧 2 分から緊張感のため引き締め）");
        }

        [Test]
        public void Unrest_SpeedsUpBurn_AndCapsAtMax()
        {
            var m = New();
            for (int i = 0; i < LifeFlameRules.MaxUnrest + 2; i++) m.OnHit(0f);
            Assert.AreEqual(LifeFlameRules.MaxUnrest, m.Unrest.CurrentValue, "乱れは上限で止まる");
            m.Tick(10f, true);
            float expected = 1f - Sec(10f) * (1f + LifeFlameRules.UnrestBurnStep * LifeFlameRules.MaxUnrest) * LifeFlameRules.LevelWeight(1f);
            Assert.AreEqual(expected, m.Flame.CurrentValue, Eps, "乱れ 5 で ×2.5 の速さ（満タンの重み込み）");
        }

        [Test]
        public void Hit_ChipsAndAddsUnrest()
        {
            var m = New();
            m.OnHit(0.1f);
            Assert.AreEqual(0.9f, m.Flame.CurrentValue, Eps);
            Assert.AreEqual(1, m.Unrest.CurrentValue);
        }

        [Test]
        public void Unrest_DoesNotDecayOverTime()
        {
            var m = New();
            m.OnHit(0f);
            m.Tick(60f, true);
            Assert.AreEqual(1, m.Unrest.CurrentValue, "乱れは待っても鎮まらない");
        }

        [TestCase(0, 1.0f)]
        [TestCase(1, 1.25f)]
        [TestCase(2, 1.5f)]
        [TestCase(3, 2.0f)]
        public void Kill_RefillsByFeverTier(int tier, float mult)
        {
            var m = New();
            m.OnHit(0.5f);
            float before = m.Flame.CurrentValue;
            m.OnKill(tier);
            Assert.AreEqual(before + Sec(LifeFlameRules.KillRefillSeconds) * mult * LifeFlameRules.RefillWeight(before), m.Flame.CurrentValue, Eps);
        }

        [Test]
        public void Kill_DoesNotOverfill()
        {
            var m = New();
            m.OnKill(3);
            Assert.AreEqual(1f, m.Flame.CurrentValue, Eps);
        }

        [Test]
        public void SmallEmber_DropsEveryN_AndMoreOftenWhenLow()
        {
            var m = New();
            int drops = 0;
            using var _ = m.SmallEmberDropped.Subscribe(__ => drops++);
            for (int i = 0; i < LifeFlameRules.SmallEmberEvery - 1; i++) m.OnKill(0);
            Assert.AreEqual(0, drops);
            m.OnKill(0);
            Assert.AreEqual(1, drops, "普段は 25 体ごと");

            m.OnHit(0.95f); // 低火にする
            for (int i = 0; i < LifeFlameRules.SmallEmberEveryLow; i++) m.OnKill(0);
            Assert.AreEqual(2, drops, "低火は 12 体ごと");
        }

        [Test]
        public void FeverTier1_GivesFiveSecondsOfFlame()
        {
            var m = New();
            m.OnHit(0.5f);
            float before = m.Flame.CurrentValue;
            m.OnFeverTierReached(1);
            Assert.AreEqual(before + LifeFlameRules.FeverReachFlameSeconds / LifeFlameRules.BurnSeconds, m.Flame.CurrentValue, 1e-4f, "昂揚に届くと命火 +5 秒分");
            float after1 = m.Flame.CurrentValue;
            m.OnFeverTierReached(3);
            Assert.AreEqual(after1, m.Flame.CurrentValue, 1e-4f, "極限への上昇では命火は足さない（燃えないのがご褒美）");
        }

        [Test]
        public void FeverRewards_TableValues()
        {
            Assert.AreEqual(1f, TinkerTinker.CombatHud.EmberFeverRules.SwingSpeedScale(49));
            Assert.AreEqual(1.1f, TinkerTinker.CombatHud.EmberFeverRules.SwingSpeedScale(50), 1e-4f, "高鳴から振りが 10% 速い");
            Assert.AreEqual(1.1f, TinkerTinker.CombatHud.EmberFeverRules.SwingSpeedScale(120), 1e-4f);
            Assert.AreEqual(2, TinkerTinker.CombatHud.EmberFeverRules.MusouBonusTier);
            Assert.AreEqual(3, LifeFlameRules.FlameFreeTier, "極限の間は命火が燃えない");
            Assert.Less(TinkerTinker.CombatHud.EmberFeverRules.HaltSeconds, 1f, "雑魚の停止は 1 秒未満（遊びを止めない）");
        }

        [Test]
        public void Calming_SmallLargeFeverAndReset()
        {
            var m = New();
            for (int i = 0; i < 3; i++) m.OnHit(0f);
            m.PickSmallEmber();
            Assert.AreEqual(2, m.Unrest.CurrentValue, "小さな種火で 1 つ");
            m.OnFeverTierReached(1);
            Assert.AreEqual(2, m.Unrest.CurrentValue, "熾火昂揚では鎮まらない");
            m.OnFeverTierReached(2);
            Assert.AreEqual(0, m.Unrest.CurrentValue, "熾火高鳴で全部（12-06 強化）");
            m.OnHit(0f);
            m.PickLargeEmber();
            Assert.AreEqual(0, m.Unrest.CurrentValue, "大きな種火で全部");
            m.OnHit(0f);
            m.Reset();
            Assert.AreEqual(0, m.Unrest.CurrentValue);
            Assert.AreEqual(1f, m.Flame.CurrentValue, Eps, "再開は満タン");
        }

        [Test]
        public void Embers_Refill()
        {
            var m = New();
            m.OnHit(0.6f);
            m.PickSmallEmber();
            Assert.AreEqual(0.4f + Sec(LifeFlameRules.SmallEmberSeconds), m.Flame.CurrentValue, Eps);
            m.PickLargeEmber();
            Assert.AreEqual(0.4f + Sec(LifeFlameRules.SmallEmberSeconds + LifeFlameRules.LargeEmberSeconds), m.Flame.CurrentValue, Eps);
        }

        [Test]
        public void BurnOut_FiresOnce_AndFreezesUntilReset()
        {
            var m = New();
            int count = 0;
            using var _ = m.BurnedOut.Subscribe(__ => count++);
            m.Tick(LifeFlameRules.BurnSeconds + 5f, true);
            m.Tick(5f, true);
            m.OnHit(0.1f);
            Assert.AreEqual(1, count, "燃え尽きは 1 回だけ");
            m.OnKill(3);
            m.PickLargeEmber();
            Assert.AreEqual(0f, m.Flame.CurrentValue, Eps, "燃え尽きた後は戻らない");
            m.Reset();
            Assert.IsFalse(m.IsBurnedOut);
            Assert.AreEqual(1f, m.Flame.CurrentValue, Eps);
        }

        [Test]
        public void Adjust_AddsDelta_AndCanBurnOut()
        {
            var m = New();
            m.Adjust(-0.25f);
            m.OnKill(0);
            Assert.AreEqual(0.75f + Sec(LifeFlameRules.KillRefillSeconds) * LifeFlameRules.RefillWeight(0.75f), m.Flame.CurrentValue, Eps, "差を足すので撃破の戻りが消えない");
            int count = 0;
            using var _ = m.BurnedOut.Subscribe(__ => count++);
            m.Adjust(-2f);
            Assert.AreEqual(1, count);
            Assert.IsTrue(m.IsBurnedOut);
        }

        /// <summary>
        /// 普通の遊び方（撃破 100 体/分＝2026-12-08 の守備隊が襲う版の自動の通しで測った値・熾火昂揚・被弾 3 回/分＝1 回 4 秒分の削り・乱れの平均 0.8・小さな種火 25 体ごと）で、
        /// 命火が落ち着く高さ（入りと出が釣り合う量）が 2.5〜4.5 割にあること。減りの重みで「普段から低い所で削れている」を作る狙い。
        /// 数値表を変えた時に、普通の人が燃え尽きる表・満タンに張り付く表になっていないかを捕まえる。
        /// </summary>
        [Test]
        public void NormalPlay_SettlesLow()
        {
            float kills = 100f, hits = 3f, unrestAvg = 0.8f;
            float settle = -1f;
            for (float f = 1f; f >= 0f; f -= 0.005f)
            {
                float inPerMin = kills * Sec(LifeFlameRules.KillRefillSeconds) * LifeFlameRules.FeverRefill(1) * LifeFlameRules.RefillWeight(f)
                                 + kills / LifeFlameRules.SmallEmberEvery * Sec(LifeFlameRules.SmallEmberSeconds);
                float outPerMin = 60f / LifeFlameRules.BurnSeconds * LifeFlameRules.BurnMultiplier(0) * (1f + LifeFlameRules.UnrestBurnStep * unrestAvg)
                                  * LifeFlameRules.LevelWeight(f) + hits * Sec(4f);
                if (outPerMin <= inPerMin) { settle = f; break; }
            }
            Assert.That(settle, Is.InRange(0.16f, 0.45f), $"落ち着く高さ {settle:0.00}");
        }

        /// <summary>覚醒中は撃破で戻らない・入口の大きな種火は 6 割を切った時だけ（2026-12-09 試遊「イージーな感じ」）。</summary>
        [Test]
        public void Awakening_NoRefill_AndEntranceEmber_OnlyWhenLow()
        {
            var m = new LifeFlameModel();
            m.Adjust(-0.5f);
            float before = m.Flame.CurrentValue;
            m.OnKill(3, LifeFlameRules.KillRefillScale(awakening: true));
            Assert.AreEqual(before, m.Flame.CurrentValue, Eps, "覚醒中は撃破で戻らない");
            m.OnKill(3, LifeFlameRules.KillRefillScale(awakening: false));
            Assert.Greater(m.Flame.CurrentValue, before, "覚醒の外では戻る");

            Assert.IsTrue(LifeFlameRules.ShouldDropEntranceEmber(0.59f));
            Assert.IsFalse(LifeFlameRules.ShouldDropEntranceEmber(0.6f));
            Assert.IsFalse(LifeFlameRules.ShouldDropEntranceEmber(1f));
        }

        [Test]
        public void ResidualFlameBonus_AndRunRank_AndFeedbackWork()
        {
            // 残火ボーナス：命火残量に比例して必殺ゲージへ還元。
            Assert.AreEqual(0f, LifeFlameRules.ResidualFlameBonus(0f), Eps);
            Assert.AreEqual(LifeFlameRules.ResidualFlameMusouMax * 0.5f, LifeFlameRules.ResidualFlameBonus(0.5f), Eps);
            Assert.AreEqual(LifeFlameRules.ResidualFlameMusouMax, LifeFlameRules.ResidualFlameBonus(1f), Eps);

            // 走り評価ランク：0 デス＆80 連撃で S、1 デスで A、3 デスで B、4 デスで C。
            var s = LifeFlameRules.EvaluateRunRank(0, 95, 0.14f, 300f);
            Assert.AreEqual("S", s.Rank);
            Assert.AreEqual(14, s.MinFlamePercent);
            Assert.AreEqual("A", LifeFlameRules.EvaluateRunRank(1, 50, 0.2f, 300f).Rank);
            Assert.AreEqual("B", LifeFlameRules.EvaluateRunRank(3, 50, 0.2f, 300f).Rank);
            Assert.AreEqual("C", LifeFlameRules.EvaluateRunRank(4, 50, 0.2f, 300f).Rank);

            // 最低命火・乱れ鎮圧回数・分かりやすいフィードバック通知。
            var m = New();
            m.ResetRunStats();
            int fbCount = 0;
            string lastMsg = "";
            using var _ = m.Feedback.Subscribe(fb => { fbCount++; lastMsg = fb.Message; });
            m.OnHit(0.3f);
            Assert.AreEqual(0.7f, m.MinFlame, Eps);
            m.PickSmallEmber();
            Assert.AreEqual(1, m.CalmedCount);
            Assert.AreEqual(1, fbCount);
            StringAssert.Contains("命火", lastMsg);
            StringAssert.Contains("減少速度", lastMsg);

            // ラストラッシュ判定：残り 1〜15 体で発動、16 体や 0 体やボス広場では false。
            Assert.IsTrue(TinkerTinker.Grunt.MusouRunRules.IsLastRush(0, TinkerTinker.Grunt.MusouRunRules.LastRushRemaining));
            Assert.IsTrue(TinkerTinker.Grunt.MusouRunRules.IsLastRush(2, 1));
            Assert.IsFalse(TinkerTinker.Grunt.MusouRunRules.IsLastRush(0, TinkerTinker.Grunt.MusouRunRules.LastRushRemaining + 1));
            Assert.IsFalse(TinkerTinker.Grunt.MusouRunRules.IsLastRush(0, 0));
            Assert.IsFalse(TinkerTinker.Grunt.MusouRunRules.IsLastRush(TinkerTinker.Grunt.MusouRunRules.BossArea, 5));
        }

        [Test]
        public void FlameHeat_量で少しずつ緋へ寄り_乱れで重ねて赤くなる()
        {
            // 満タン近くは琥珀のまま、減るほど単調に熱くなる。
            Assert.AreEqual(0f, LifeFlameRules.FlameHeat(1f, 0), 1e-4f);
            float prev = -1f;
            for (float f = 1f; f >= 0f; f -= 0.05f)
            {
                float h = LifeFlameRules.FlameHeat(f, 0);
                Assert.GreaterOrEqual(h, prev - 1e-5f);
                prev = h;
            }
            // 低火の境目より上は橙まで（緋いっぱいにはならない）、空近くで緋いっぱい。
            Assert.AreEqual(LifeFlameRules.LevelHeatMax, LifeFlameRules.FlameHeat(LifeFlameRules.LowFlame, 0), 1e-4f);
            Assert.AreEqual(1f, LifeFlameRules.FlameHeat(0.02f, 0), 1e-4f);
            // 乱れ 1・2 段は色を変えない。3 段なら同じ量でもはっきり赤くなる。4 段で緋いっぱい。
            Assert.AreEqual(LifeFlameRules.FlameHeat(0.35f, 0), LifeFlameRules.FlameHeat(0.35f, 2), 1e-4f);
            Assert.Greater(LifeFlameRules.FlameHeat(0.35f, 3) - LifeFlameRules.FlameHeat(0.35f, 0), 0.2f);
            Assert.AreEqual(1f, LifeFlameRules.FlameHeat(0.8f, 4), 1e-4f);
        }

        [Test]
        public void OnParryReward_RefillsFlameCalmsUnrestAndShowsParryMessage()
        {
            var m = New();
            m.OnHit(0.4f);
            float before = m.Flame.CurrentValue;
            string msg = "";
            bool large = false;
            using var _ = m.Feedback.Subscribe(fb => { msg = fb.Message; large = fb.Large; });

            m.OnParryReward(14);

            Assert.AreEqual(before + Sec(LifeFlameRules.ParryFlameSeconds), m.Flame.CurrentValue, Eps);
            Assert.AreEqual(0, m.Unrest.CurrentValue);
            Assert.IsTrue(large);
            StringAssert.Contains("パリィ成功", msg);
            StringAssert.Contains("覚醒 +14%", msg);
            StringAssert.DoesNotContain("見切り", msg);
        }
    }
}

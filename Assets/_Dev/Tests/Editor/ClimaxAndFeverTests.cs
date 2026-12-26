using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.CombatFx;
using TinkerTinker.CombatHud;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// ダメージ数値ポップアップ・K.O. マイルストーン・ボス第 2 形態/撃破バナー・熾火フィーバーの単体テスト。
    /// </summary>
    public class ClimaxAndFeverTests
    {
        [Test]
        public void DamagePopupStyle_ClassifiesHitsByPriority()
        {
            Assert.AreEqual(DamagePopupKind.Normal, DamagePopupStyle.ResolveKind(new HitInfo { Damage = 10f }));
            Assert.AreEqual(DamagePopupKind.Heavy, DamagePopupStyle.ResolveKind(new HitInfo { Damage = 20f, Heavy = true }));
            Assert.AreEqual(DamagePopupKind.Skill, DamagePopupStyle.ResolveKind(new HitInfo { Damage = 35f, Technique = true }));
            Assert.AreEqual(DamagePopupKind.Dot, DamagePopupStyle.ResolveKind(new HitInfo { Damage = 4f, NoReaction = true }));
            Assert.AreEqual(DamagePopupKind.Deathblow, DamagePopupStyle.ResolveKind(new HitInfo { Damage = 180f, Deathblow = true, Technique = true }));
            Assert.AreEqual("180!", DamagePopupStyle.Format(180f, DamagePopupKind.Deathblow));
            Assert.Greater(DamagePopupStyle.FontSizeOf(DamagePopupKind.Deathblow), DamagePopupStyle.FontSizeOf(DamagePopupKind.Normal));
        }

        [Test]
        public void KillMilestone_TriggersOnThresholds()
        {
            Assert.IsFalse(DamagePopupStyle.TryKillMilestone(48, 49, out _));
            Assert.IsTrue(DamagePopupStyle.TryKillMilestone(49, 50, out int m50));
            Assert.AreEqual(50, m50);
            Assert.IsTrue(DamagePopupStyle.TryKillMilestone(98, 102, out int m100));
            Assert.AreEqual(100, m100);
            Assert.IsFalse(DamagePopupStyle.TryKillMilestone(100, 100, out _));
        }

        [Test]
        public void BossClimaxRules_DistinguishesArcheusRelicAndApostle()
        {
            var archeus = BossClimaxRules.DefeatBannerFor("永遠の鋳造者、アルケウス", true);
            var orthros = BossClimaxRules.DefeatBannerFor("炉獣の聖骸、オルトロス", false);
            var varga = BossClimaxRules.DefeatBannerFor("使徒ヴァルガ", false);

            StringAssert.Contains("FORGER", archeus.SubTitle);
            StringAssert.Contains("RELIC", orthros.SubTitle, "Final=false のオルトロスも聖骸扱い");
            StringAssert.Contains("APOSTLE", varga.SubTitle);
            Assert.Greater(archeus.SlowSeconds, varga.SlowSeconds);
        }

        [Test]
        public void EmberFeverRules_ScalesWithCombo()
        {
            Assert.AreEqual(0, EmberFeverRules.TierOf(0));
            Assert.AreEqual(1.00f, EmberFeverRules.DamageMultiplier(19), 1e-4f);
            Assert.AreEqual(1, EmberFeverRules.TierOf(20));
            Assert.AreEqual(1.15f, EmberFeverRules.DamageMultiplier(20), 1e-4f);
            Assert.AreEqual(2, EmberFeverRules.TierOf(50));
            Assert.AreEqual(1.30f, EmberFeverRules.DamageMultiplier(75), 1e-4f);
            Assert.AreEqual(3, EmberFeverRules.TierOf(100));
            Assert.AreEqual(1.50f, EmberFeverRules.DamageMultiplier(120), 1e-4f);
            StringAssert.Contains("+50%", EmberFeverRules.BadgeText(3));
        }

        [Test]
        public void AmbientAtmosphereProfile_DiffersByChapterAndEnablesLavaGeysersInCh6()
        {
            var ch1 = AmbientAtmosphereProfile.ForRegion("ch1");
            var ch5 = AmbientAtmosphereProfile.ForRegion("ch5");
            var ch6 = AmbientAtmosphereProfile.ForRegion("ch6");

            Assert.AreEqual("RuinsSpores", ch1.Label);
            Assert.IsFalse(ch1.EnableLavaGeysers);
            Assert.AreEqual("StormRain", ch5.Label);
            Assert.Less(ch5.UpwardSpeed, 0f, "第 5 章の嵐の雨は下向きに降る");
            Assert.AreEqual("VolcanoEmbers", ch6.Label);
            Assert.IsTrue(ch6.EnableLavaGeysers, "第 6 章のみ溶岩間欠泉が有効");
            Assert.Greater(ch6.UpwardSpeed, 0f, "第 6 章の火の粉は上向きに舞い上がる");
        }
    }
}

using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>技名の一覧（攻撃の段・コンボの種類・スキル番号 → 名前と格）の単体テスト。</summary>
    public class MoveNameTests
    {
        [Test]
        public void Attack_NamesByStepAndCombo()
        {
            Assert.IsTrue(MoveNames.TryGetAttack(1, false, out var n1, out var t1));
            Assert.AreEqual("スラッシュ", n1); Assert.AreEqual(MoveTier.Normal, t1);
            Assert.IsTrue(MoveNames.TryGetAttack(4, false, out var kick, out _));
            Assert.AreEqual("フィニッシュカット", kick, "通常コンボの 4 段目は剣の締め（ARPG Combo4）");
            Assert.IsTrue(MoveNames.TryGetAttack(2, true, out var h2, out var th));
            Assert.AreEqual("ブレイクエッジ", h2); Assert.AreEqual(MoveTier.Strong, th);
            Assert.IsTrue(MoveNames.TryGetAttack(PlayerModel.DashAttackStep, false, out var dash, out _));
            Assert.AreEqual("ダッシュスラッシュ", dash);
            Assert.IsFalse(MoveNames.TryGetAttack(0, false, out _, out _), "段 0 は出さない");
        }

        [Test]
        public void Skill_NamesAndTiers()
        {
            Assert.IsTrue(MoveNames.TryGetSkill(2, out var s2, out var ts)); Assert.AreEqual("スカイエッジ", s2); Assert.AreEqual(MoveTier.Skill, ts);
            Assert.IsTrue(MoveNames.TryGetSkill(PlayerModel.UltimateSkillIndex, out var u, out var tu)); Assert.AreEqual("ブレイズストーム", u); Assert.AreEqual(MoveTier.Ultimate, tu);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.Default.Ex.SkillIndex, out var c, out var tc)); Assert.AreEqual("ランドクラッシュ", c, "強化特殊攻撃"); Assert.AreEqual(MoveTier.Strong, tc);
            Assert.IsFalse(MoveNames.TryGetSkill(0, out _, out _));
        }

        [Test]
        public void Special_NamesComeFromTheSet()
        {
            var set = SpecialSets.Default;
            Assert.IsTrue(MoveNames.TryGetSpecial(set.Special, out var sp, out var ts));
            Assert.AreEqual("ヘビースラッシュ", sp); Assert.AreEqual(MoveTier.Strong, ts);
            Assert.IsTrue(MoveNames.TryGetSpecial(set.Ex, out var ex, out _));
            Assert.AreEqual("ランドクラッシュ", ex);
            // 特殊攻撃（強攻撃 1 段目）の技名表示の経路（攻撃の段＋強攻撃フラグ）も同じ名前。
            Assert.IsTrue(MoveNames.TryGetAttack(1, true, out var viaStep, out _));
            Assert.AreEqual(sp, viaStep);
        }
    }
}

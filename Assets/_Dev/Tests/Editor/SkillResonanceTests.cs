using System;
using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;

public sealed class SkillResonanceTests
{
    [TestCase(PerkFamily.Sky, "ゲイル")]
    [TestCase(PerkFamily.Afterglow, "ミラージュ")]
    [TestCase(PerkFamily.Frost, "アイス")]
    [TestCase(PerkFamily.Wisp, "ウィスプ")]
    [TestCase(PerkFamily.Berserk, "ブラッド")]
    [TestCase(PerkFamily.Thunder, "ボルト")]
    [TestCase(PerkFamily.Fire, "フレア")]
    [TestCase(PerkFamily.Purify, "セイント")]
    [TestCase(PerkFamily.Steel, "アイアン")]
    public void 共鳴で三つの技名が変わる(PerkFamily family, string prefix)
    {
        var build = new BuildState(Array.Empty<int>(), true, family, ResonanceTier.Resonance);
        var suffixes = new[] { "レンド", "エッジ", "ダンス" };
        for (int index = 1; index <= 3; index++)
        {
            Assert.That(MoveNames.TryGetSkill(index, build, out var name, out var tier), Is.True);
            Assert.That(name, Is.EqualTo(prefix + suffixes[index - 1]));
            Assert.That(tier, Is.EqualTo(MoveTier.Skill));
        }
    }

    [Test]
    public void 共鳴の技名は二十七件で特殊攻撃と重複しない()
    {
        var names = new HashSet<string>();
        foreach (var set in SpecialSets.All)
        {
            names.Add(set.Special.Name);
            names.Add(set.Ex.Name);
        }
        int count = 0;
        foreach (PerkFamily family in Enum.GetValues(typeof(PerkFamily)))
        {
            for (int i = 1; i <= 3; i++)
            {
                var name = MoveNames.ResonantSkillName(i, family);
                if (name == null) continue;
                Assert.That(names.Add(name), Is.True, name);
                count++;
            }
        }
        Assert.That(count, Is.EqualTo(27));
    }

    [Test]
    public void 共鳴前とL2以外は追加効果が出ない()
    {
        var before = new BuildState(Array.Empty<int>(), true, PerkFamily.Frost, ResonanceTier.None);
        Assert.That(MoveNames.TryGetSkill(2, before, out var name, out _), Is.True);
        Assert.That(name, Is.EqualTo("スカイエッジ"));
        Assert.That(SkillResonance.TryGet(2, before, out _, out _), Is.False);
        Assert.That(SkillResonance.TryGet(2, BuildState.Empty, out _, out _), Is.False);
        var mastery = new BuildState(Array.Empty<int>(), true, PerkFamily.Frost, ResonanceTier.Mastery);
        Assert.That(SkillResonance.TryGet(PlayerModel.UltimateSkillIndex, mastery, out _, out _), Is.False);
        Assert.That(SkillResonance.TryGet(SpecialSets.FrostEdgeSkillIndex, mastery, out _, out _), Is.False);
        Assert.That(SkillResonance.TryGet(2, mastery, out var family, out bool enhanced), Is.True);
        Assert.That(family, Is.EqualTo(PerkFamily.Frost));
        Assert.That(enhanced, Is.True);
    }

    [TestCase(9.99f, 100f, 0f)]
    [TestCase(10f, 100f, 5f)]
    [TestCase(2f, 20f, 1f)]
    [TestCase(1f, 10f, 0f)]
    public void 狂戦士は一割未満で支払わず体力を一残す(float hp, float maxHp, float expected)
    {
        Assert.That(BerserkCost.SkillPayment(hp, maxHp), Is.EqualTo(expected).Within(0.001f));
    }
}

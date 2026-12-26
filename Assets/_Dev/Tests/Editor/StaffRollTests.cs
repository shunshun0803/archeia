using NUnit.Framework;
using TinkerTinker.Story;

namespace TinkerTinker.Tests
{
    /// <summary>スタッフロールの対象、スクロールの端点、スキップの誤入力防止を検証する。</summary>
    public sealed class StaffRollTests
    {
        [TestCase("ch6", "Assets/_Dev/Scenes/Hub.unity", true)]
        [TestCase("ch5", "Assets/_Dev/Scenes/Title.unity", true)]
        [TestCase("ch5", "Scenes\\TITLE.unity", true)]
        [TestCase("ch5", "Scenes/NotTitle.unity", false)]
        [TestCase("ch5", "Assets/_Dev/Scenes/Hub.unity", false)]
        [TestCase(null, null, false)]
        public void Finale_UsesFinalRegionOrExactTitleScene(string region, string nextScene, bool expected)
        {
            Assert.AreEqual(expected, StaffRollLogic.IsFinale(region, nextScene));
        }

        [Test]
        public void Scroll_StartsBelowViewportAndStopsPastTop()
        {
            const float viewport = 540f, content = 720f;
            Assert.AreEqual(0f, StaffRollLogic.ScrollY(0f, viewport, content));
            Assert.AreEqual(0f, StaffRollLogic.ScrollY(StaffRollLogic.StartDelay, viewport, content));
            Assert.AreEqual(StaffRollLogic.ScrollSpeed,
                StaffRollLogic.ScrollY(StaffRollLogic.StartDelay + 1f, viewport, content), 0.01f);
            Assert.AreEqual(viewport + content, StaffRollLogic.ScrollY(100f, viewport, content));
        }

        [Test]
        public void Done_WaitsForLastLineAndFinalDarkInterval()
        {
            const float viewport = 540f, content = 720f;
            float end = StaffRollLogic.StartDelay + (viewport + content) / StaffRollLogic.ScrollSpeed + StaffRollLogic.EndDelay;
            Assert.IsFalse(StaffRollLogic.IsDone(end - 0.01f, viewport, content));
            Assert.IsTrue(StaffRollLogic.IsDone(end, viewport, content));
        }

        [Test]
        public void Skip_RequiresOpeningInputGuardToPass()
        {
            Assert.IsFalse(StaffRollLogic.CanSkip(0f));
            Assert.IsFalse(StaffRollLogic.CanSkip(StaffRollLogic.SkipGuard - 0.01f));
            Assert.IsTrue(StaffRollLogic.CanSkip(StaffRollLogic.SkipGuard));
        }

        [Test]
        public void Credits_ListAssetsThatMustBeCredited_AndSplitLongBodies()
        {
            string all = string.Join("\n", System.Linq.Enumerable.Select(StaffRollLogic.Credits, c => c.Heading + " " + c.Body));
            // 利用規約で表記が要る曲（Wingless Seraph）と、使った AI の道具はすべて載せる。
            foreach (var name in new[] { "Wingless Seraph", "ACE-Step", "Tripo", "Claude Code", "Codex", "Gemini" })
                StringAssert.Contains(name, all, name);
            // 画面に出さない言葉（旧称）が紛れ込んでいない。
            StringAssert.DoesNotContain("機騎士", all);
            StringAssert.DoesNotContain("武将", all);
            // 改行は行に分かれる（1 行に詰めて文字が小さくならないように）。
            var credit = new StaffRollLogic.Credit("音楽", "A\nB");
            CollectionAssert.AreEqual(new[] { "A", "B" }, StaffRollLogic.BodyLines(credit));
        }

        [Test]
        public void StaffRoll_HasItsOwnTrack_AboveVictory()
        {
            Assert.AreEqual(TinkerTinker.Audio.BgmTrack.StaffRoll,
                TinkerTinker.Audio.BgmSelector.Resolve(cleared: true, bossBattle: false, hordeEngaged: false, bossUnlocked: true, prologue: false, staffRoll: true));
            Assert.AreEqual(TinkerTinker.Audio.BgmTrack.Victory,
                TinkerTinker.Audio.BgmSelector.Resolve(cleared: true, bossBattle: false, hordeEngaged: false, bossUnlocked: true));
            // 無双の振り分けでも上書きされない（覚醒中のまま終わっても専用曲）。
            Assert.AreEqual(TinkerTinker.Audio.BgmTrack.StaffRoll,
                TinkerTinker.Audio.AudioDirector.ResolveMusouBgm(TinkerTinker.Audio.BgmTrack.StaffRoll, musouRun: true, plaza: 0, awakened: true));
        }
    }
}

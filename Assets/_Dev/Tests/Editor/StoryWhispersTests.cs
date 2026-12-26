using NUnit.Framework;
using TinkerTinker.GameFlow;

namespace TinkerTinker.Tests.Editor
{
    /// <summary>
    /// プレイ中のささやき字幕（StoryWhispers）の検証。
    /// 全 6 章と全 5 使徒に固有の台詞があり、「灯火の声」が次の目標を直接命令しないことを確かめる。
    /// </summary>
    public sealed class StoryWhispersTests
    {
        static readonly string[] Chapters = { "ch1", "ch2", "ch3", "ch4", "ch5", "ch6" };
        static readonly string[] Apostles = { "ヴァルガ", "グラウコス", "ネブラ", "シラヌイ", "テンペスタ", "ヴルカン" };
        static readonly string[] ImperativeWords = { "進め", "行け", "目指せ", "向かえ", "倒せ", "砕け", "討て" };

        [Test]
        public void AllChapters_HaveDistinctWhispers_WithoutImperatives()
        {
            string fallbackFirst = StoryWhispers.FirstBaseCaptured("unknown");
            string fallbackAll = StoryWhispers.AllBasesCaptured("unknown");

            foreach (var ch in Chapters)
            {
                string first = StoryWhispers.FirstBaseCaptured(ch);
                string all = StoryWhispers.AllBasesCaptured(ch);

                Assert.IsFalse(string.IsNullOrEmpty(first), $"{ch} の初回楔ささやきが空");
                Assert.IsFalse(string.IsNullOrEmpty(all), $"{ch} の全楔ささやきが空");
                Assert.AreNotEqual(fallbackFirst, first, $"{ch} の初回楔ささやきが汎用フォールバックのまま");
                Assert.AreNotEqual(fallbackAll, all, $"{ch} の全楔ささやきが汎用フォールバックのまま");

                AssertNoImperative(first, $"{ch}.FirstBaseCaptured");
                AssertNoImperative(all, $"{ch}.AllBasesCaptured");
            }

            AssertNoImperative(StoryWhispers.FirstBonfireLit(), "FirstBonfireLit");
        }

        [Test]
        public void AllApostles_HaveDistinctAppearedAndLastWords()
        {
            string fallbackAppeared = StoryWhispers.ApostleAppeared("未知の使徒");
            string fallbackLast = StoryWhispers.ApostleLastWords("未知の使徒");

            foreach (var name in Apostles)
            {
                string appeared = StoryWhispers.ApostleAppeared("使徒 " + name);
                string last = StoryWhispers.ApostleLastWords("使徒 " + name);

                Assert.IsFalse(string.IsNullOrEmpty(appeared), $"{name} の出現ささやきが空");
                Assert.IsFalse(string.IsNullOrEmpty(last), $"{name} の最期のひとことが空");
                Assert.AreNotEqual(fallbackAppeared, appeared, $"{name} の出現ささやきがフォールバック");
                Assert.AreNotEqual(fallbackLast, last, $"{name} の最期のひとことがフォールバック");
                AssertNoImperative(appeared, $"{name}.ApostleAppeared");
            }
        }

        [Test]
        public void EverySaint_HasANameAndDistinctLastWords_ThatFitBeforeTheResult()
        {
            // 聖骸を葬った瞬間の最期のひとこと（2026-12-12）。6 章すべてにあり、重ならず、結果画面までの約 4 秒で読める長さ。
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var ch in new[] { "ch1", "ch2", "ch3", "ch4", "ch5", "ch6" })
            {
                string name = StoryWhispers.SaintName(ch);
                string last = StoryWhispers.SaintLastWords(ch);
                Assert.IsFalse(string.IsNullOrEmpty(name), $"{ch} の聖骸の名が空");
                Assert.IsFalse(string.IsNullOrEmpty(last), $"{ch} の最期のひとことが空");
                Assert.IsTrue(seen.Add(last), $"{ch} の最期のひとことが他の章と同じ");
                Assert.LessOrEqual(last.Length, 32, $"{ch} の最期のひとことが長すぎる: {last}");
                Assert.IsFalse(last.Contains("腐"), "世界観の言葉に「腐る」は使わない（澱む）");
            }
            Assert.AreEqual("", StoryWhispers.SaintName("hub"), "章でなければ話し手なし");
        }

        static void AssertNoImperative(string line, string context)
        {
            foreach (var word in ImperativeWords)
                Assert.IsFalse(line.Contains(word), $"{context} に命令表現「{word}」が含まれている: {line}");
        }
    }
}

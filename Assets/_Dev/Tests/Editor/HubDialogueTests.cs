using NUnit.Framework;
using TinkerTinker.Story;
using TinkerTinker.Travel;

namespace TinkerTinker.Tests.EditMode
{
    public sealed class HubDialogueTests
    {
        sealed class MemStorage : IProgressStorage
        {
            string _json;
            public string Load() => _json;
            public void Save(string json) => _json = json;
        }

        [Test]
        public void PostEnding_SilencesVoiceOfEmber()
        {
            var progress = new ProgressModel(new MemStorage());
            progress.MarkCleared("ch6");

            Assert.IsTrue(HubDialogues.IsPostEnding(progress));
            var lines = HubDialogues.Resolve(progress, 0, out var key);
            Assert.IsEmpty(lines, "第 6 章クリア後（エンディング後）は灯火の声が聞こえない");
            Assert.IsNull(key);
        }

        [Test]
        public void ChapterClear_ReturnsProgressSpecificTalkOnce_ThenCasualChats()
        {
            var progress = new ProgressModel(new MemStorage());
            progress.MarkCleared("ch1");

            var first = HubDialogues.Resolve(progress, 0, out var key1);
            Assert.IsNotEmpty(first);
            Assert.AreEqual("hub:talk:ch1", key1);
            progress.SetSwitch(key1, true);

            var second = HubDialogues.Resolve(progress, 1, out var key2);
            Assert.IsNotEmpty(second);
            Assert.IsNull(key2, "初回会話の後は雑談ローテーションになる");
        }
    }
}

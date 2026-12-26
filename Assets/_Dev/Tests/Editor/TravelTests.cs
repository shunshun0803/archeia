using NUnit.Framework;
using TinkerTinker.Travel;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>旅の進み具合（保存）と渡りの門の判定の単体テスト。</summary>
    public class TravelTests
    {
        sealed class MemoryStorage : IProgressStorage
        {
            public string Json = "";
            public string Load() => Json;
            public void Save(string json) => Json = json;
        }

        [Test]
        public void Progress_SurvivesReload()
        {
            var storage = new MemoryStorage();
            var a = new ProgressModel(storage);
            Assert.IsFalse(a.IsCleared("ch1"));
            a.MarkCleared("ch1");
            a.MarkOpeningSeen("ch1");

            var b = new ProgressModel(storage); // 次のシーンで読み直す
            Assert.IsTrue(b.IsCleared("ch1"));
            Assert.IsTrue(b.HasSeenOpening("ch1"));
            Assert.AreEqual(1, b.ClearedCount);
            b.ResetAll();
            Assert.IsFalse(new ProgressModel(storage).IsCleared("ch1"));
        }

        [Test]
        public void Progress_BrokenSaveStartsFresh()
        {
            var p = new ProgressModel(new MemoryStorage { Json = "{壊れた" });
            Assert.AreEqual(0, p.ClearedCount);
        }

        [Test]
        public void Gate_StateFollowsProgress()
        {
            var p = new ProgressModel(new MemoryStorage());
            Assert.AreEqual(TravelGateState.Locked, TravelGate.Evaluate("", "ch2", "", p), "行き先のシーンが無い章は渡れない");
            Assert.AreEqual(TravelGateState.Available, TravelGate.Evaluate("Assets/A.unity", "ch1", "", p));
            Assert.AreEqual(TravelGateState.Locked, TravelGate.Evaluate("Assets/Hub.unity", "hub", "ch1", p), "祠へ戻る門は第 1 章を祓うまで閉じている");
            p.MarkCleared("ch1");
            Assert.AreEqual(TravelGateState.Cleared, TravelGate.Evaluate("Assets/A.unity", "ch1", "", p), "祓った地方は金色");
            Assert.AreEqual(TravelGateState.Available, TravelGate.Evaluate("Assets/Hub.unity", "hub", "ch1", p));
        }
    }
}

using NUnit.Framework;
using TinkerTinker.CombatFx;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>命火の状態の画面演出のルール（乱れの縁・低火の恐れ・鼓動）。</summary>
    public sealed class LifeFlameFxTests
    {
        [Test]
        public void Dread_OnlyBelowLowFlame()
        {
            Assert.AreEqual(0f, LifeFlameFxRules.Dread(0.5f), 1e-4f, "普段（3〜5 割）は恐れの演出を出さない");
            Assert.AreEqual(0f, LifeFlameFxRules.Dread(LifeFlameFxRules.DreadStart), 1e-4f);
            Assert.AreEqual(1f, LifeFlameFxRules.Dread(0.01f), 1e-4f);
        }

        [Test]
        public void UnrestEdge_GrowsWithUnrest_ButNotWhileAwake()
        {
            Assert.AreEqual(0f, LifeFlameFxRules.UnrestEdge(0, false));
            Assert.Less(LifeFlameFxRules.UnrestEdge(1, false), LifeFlameFxRules.UnrestEdge(3, false));
            Assert.AreEqual(0f, LifeFlameFxRules.UnrestEdge(3, true), "覚醒中は燃えないので乱れの縁は出さない");
        }

        [Test]
        public void UnrestSparks_OnlyWhileUnrest_AndNotWhileAwake()
        {
            Assert.AreEqual(0f, LifeFlameFxRules.UnrestSparks(0, false), "乱れが無ければ飛び込む火の粉は出さない");
            Assert.Greater(LifeFlameFxRules.UnrestSparks(1, false), 0f);
            Assert.Less(LifeFlameFxRules.UnrestSparks(1, false), LifeFlameFxRules.UnrestSparks(3, false), "乱れが多いほど強い");
            Assert.AreEqual(0f, LifeFlameFxRules.UnrestSparks(3, true), "覚醒中は出さない（覚醒は周りに舞う火の粉で見せる）");
            Assert.AreEqual(0f, LifeFlameFxRules.AwakeEdge, "覚醒は縁の炎の枠を外す（12-06）");
        }

        [Test]
        public void Heartbeat_HasTwoBeatsThenRest()
        {
            Assert.Greater(LifeFlameFxRules.Heartbeat(0.04f), 0.95f, "1 拍目");
            Assert.Greater(LifeFlameFxRules.Heartbeat(0.24f), 0.6f, "2 拍目");
            Assert.Less(LifeFlameFxRules.Heartbeat(0.6f), 0.01f, "休み");
            Assert.Greater(LifeFlameFxRules.HeartBpm(1f), LifeFlameFxRules.HeartBpm(0f), "焦るほど速い");
        }
    }
}

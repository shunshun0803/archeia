using NUnit.Framework;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>左下 HUD の祝福発動（プロック）通知キュー（PerkProcFeed）の単体テスト。</summary>
    public sealed class PerkProcFeedTests
    {
        [Test]
        public void Push_CapsAtThreeEntries_EvictingOldest()
        {
            var feed = new PerkProcFeed();
            feed.Push(1, "A", "a", Color.white, 0f);
            feed.Push(2, "B", "b", Color.white, 0.1f);
            feed.Push(3, "C", "c", Color.white, 0.2f);
            feed.Push(4, "D", "d", Color.white, 0.3f);

            Assert.AreEqual(3, feed.Entries.Count);
            Assert.AreEqual(2, feed.Entries[0].PerkId);
            Assert.AreEqual(3, feed.Entries[1].PerkId);
            Assert.AreEqual(4, feed.Entries[2].PerkId);
        }

        [Test]
        public void Push_SamePerkIdWhileVisible_UpdatesInPlaceWithoutDuplicating()
        {
            var feed = new PerkProcFeed();
            Assert.IsTrue(feed.Push(195, "蓄剛", "剛気 ×1", Color.yellow, 1.0f));
            Assert.IsTrue(feed.Push(195, "蓄剛", "剛気 ×2", Color.yellow, 1.3f));

            Assert.AreEqual(1, feed.Entries.Count);
            Assert.AreEqual("剛気 ×2", feed.Entries[0].Detail);
            Assert.AreEqual(2, feed.Entries[0].PulseSerial);
            Assert.AreEqual(1.3f + PerkProcFeed.DisplaySeconds, feed.Entries[0].ExpiresAt, 1e-4f);
        }

        [Test]
        public void Prune_RemovesExpiredEntries_AndRespectsCooldownAfterRemoval()
        {
            var feed = new PerkProcFeed();
            feed.Push(6, "鳴神", "連撃落雷", Color.magenta, 10f);
            Assert.IsTrue(feed.Prune(10f + PerkProcFeed.DisplaySeconds + 0.01f));
            Assert.AreEqual(0, feed.Entries.Count);

            // 表示が消えた後でも十分時間が経っていれば再表示できる
            Assert.IsTrue(feed.Push(6, "鳴神", "連撃落雷", Color.magenta, 12.5f));
            Assert.AreEqual(1, feed.Entries.Count);
        }
    }
}

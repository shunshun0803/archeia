using NUnit.Framework;
using TinkerTinker.Story;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>物語（地名を出す場所の判定）の単体テスト。</summary>
    public class StoryTests
    {
        static readonly StoryArea[] Areas =
        {
            new StoryArea { Name = "中庭", Center = new Vector3(0f, 0f, -74f), Radius = 17f },
            new StoryArea { Name = "平原", Center = new Vector3(0f, 0f, -2f), Radius = 30f },
        };

        [Test]
        public void AreaName_OnlyOnFirstEntry()
        {
            var model = new StoryModel();
            model.Begin(Areas.Length);
            Assert.AreEqual(0, model.CheckArea(new Vector3(0f, 8f, -80f), Areas), "高さは見ない（水平の距離だけ）");
            Assert.AreEqual(-1, model.CheckArea(new Vector3(0f, 8f, -80f), Areas), "同じ場所では二度出さない");
            Assert.AreEqual(-1, model.CheckArea(new Vector3(0f, 0f, -50f), Areas), "どこにも入っていない");
            Assert.AreEqual(1, model.CheckArea(new Vector3(5f, 0f, 0f), Areas));
            Assert.AreEqual(-1, model.CheckArea(new Vector3(0f, 0f, -80f), Areas), "戻ってきても出さない");
            model.Dispose();
        }

        [Test]
        public void AreaName_EarlierAreaWinsWhenOverlapping()
        {
            var overlapping = new[]
            {
                new StoryArea { Name = "狭い", Center = Vector3.zero, Radius = 5f },
                new StoryArea { Name = "広い", Center = Vector3.zero, Radius = 50f },
            };
            var model = new StoryModel();
            model.Begin(2);
            Assert.AreEqual(0, model.CheckArea(Vector3.zero, overlapping));
            Assert.AreEqual(-1, model.CheckArea(Vector3.zero, overlapping), "狭い方の中にいる間は広い方に入ったことにしない");
            Assert.AreEqual(1, model.CheckArea(new Vector3(20f, 0f, 0f), overlapping));
            model.Dispose();
        }
    }
}

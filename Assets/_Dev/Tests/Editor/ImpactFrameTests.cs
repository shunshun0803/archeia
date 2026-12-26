using NUnit.Framework;
using UnityEngine;
using TinkerTinker.CombatFx;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// インパクトフレームの時間割（反転 → 正位 → 普段）と、連続で呼ばれた時の出し直しの止め方を確かめる。
    /// </summary>
    public sealed class ImpactFrameTests
    {
        [Test]
        public void 出す前は普段の絵()
        {
            var f = new ImpactFrame();
            Assert.AreEqual(ImpactFrame.Phase.Off, f.Current);
            Assert.AreEqual((0f, 0f), f.ShaderValues());
        }

        [Test]
        public void 反転の段から正位の段を経て普段に戻る()
        {
            var f = new ImpactFrame();
            Assert.IsTrue(f.Trigger(new Vector2(0.3f, 0.6f)));
            Assert.AreEqual(ImpactFrame.Phase.Inverted, f.Current);
            Assert.AreEqual((1f, 1f), f.ShaderValues());

            f.Tick(ImpactFrame.InvertedSeconds + 0.001f);
            Assert.AreEqual(ImpactFrame.Phase.Normal, f.Current);
            Assert.AreEqual((1f, 0f), f.ShaderValues());

            f.Tick(ImpactFrame.NormalSeconds);
            Assert.AreEqual(ImpactFrame.Phase.Off, f.Current);
        }

        [Test]
        public void 出している途中と待ちの間は出し直さない()
        {
            var f = new ImpactFrame();
            f.Trigger(Vector2.one * 0.5f);
            Assert.IsFalse(f.Trigger(Vector2.zero), "途中で上書きしない");
            f.Tick(1f); // 出し終える
            Assert.IsFalse(f.Trigger(Vector2.zero), "終わった直後は待ち");
            f.Tick(ImpactFrame.CooldownSeconds + 0.01f);
            Assert.IsTrue(f.Trigger(Vector2.zero), "待ちが明けたら出せる");
        }

        [Test]
        public void 弱くしても各段は30fpsで1コマ以上見える()
        {
            var f = new ImpactFrame();
            f.Trigger(Vector2.one * 0.5f, 0.1f);
            f.Tick(1f / 30f);
            Assert.AreEqual(ImpactFrame.Phase.Inverted, f.Current, "1 コマ目はまだ反転");
            f.Tick(1f / 30f);
            Assert.AreEqual(ImpactFrame.Phase.Normal, f.Current, "2 コマ目は正位");
        }

        [Test]
        public void 中心は画面の内側に収める()
        {
            var f = new ImpactFrame();
            f.Trigger(new Vector2(1.4f, -0.2f));
            Assert.AreEqual(new Vector2(1f, 0f), f.Center);
        }
    }
}

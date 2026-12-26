using NUnit.Framework;
using TinkerTinker.LifeFlame;

namespace TinkerTinker.Tests
{
    public sealed class EmberLogicTests
    {
        [Test]
        public void 吸い寄せは四メートル以内()
        {
            Assert.That(EmberLogic.CanAttract(1f, 4f), Is.True);
            Assert.That(EmberLogic.CanAttract(1f, 4.001f), Is.False);
        }

        [Test]
        public void 拾うのは零点六メートル以内()
        {
            Assert.That(EmberLogic.CanPickUp(1f, 0.6f), Is.True);
            Assert.That(EmberLogic.CanPickUp(1f, 0.601f), Is.False);
        }

        [Test]
        public void 二十秒で消えて拾えなくなる()
        {
            Assert.That(EmberLogic.IsExpired(19.999f), Is.False);
            Assert.That(EmberLogic.IsExpired(20f), Is.True);
            Assert.That(EmberLogic.CanPickUp(20f, 0f), Is.False);
            Assert.That(EmberLogic.BlinkOpacity(20f), Is.Zero);
        }

        [Test]
        public void 最後の四秒で明滅を始める()
        {
            Assert.That(EmberLogic.IsBlinking(15.999f), Is.False);
            Assert.That(EmberLogic.IsBlinking(16f), Is.True);
            Assert.That(EmberLogic.BlinkOpacity(16f), Is.EqualTo(1f));
            Assert.That(EmberLogic.BlinkOpacity(16.2f), Is.LessThan(1f));
        }

        [Test]
        public void 跳ねている間は真上でも吸い寄せず拾わない()
        {
            Assert.That(EmberLogic.BounceHeight(0.175f), Is.EqualTo(0.36f).Within(0.0001f));
            Assert.That(EmberLogic.CanAttract(0.349f, 0f), Is.False);
            Assert.That(EmberLogic.CanPickUp(0.349f, 0f), Is.False);
            Assert.That(EmberLogic.BounceHeight(0.35f), Is.Zero);
            Assert.That(EmberLogic.CanPickUp(0.35f, 0f), Is.True);
        }

        [Test]
        public void 六メートル毎秒から加速し十八で頭打ちになる()
        {
            Assert.That(EmberLogic.Advance(0f, 0.1f, out float speed), Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(speed, Is.EqualTo(9f));
            Assert.That(EmberLogic.Advance(0f, 1f, out speed), Is.EqualTo(15.6f).Within(0.0001f));
            Assert.That(speed, Is.EqualTo(18f));
        }
    }
}

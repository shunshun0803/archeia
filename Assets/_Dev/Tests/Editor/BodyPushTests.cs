using NUnit.Framework;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 大きな敵の胴体とプレイヤーの押し合い（BodyPush）の単体テスト。
    /// 胴体は z 軸方向のカプセル（(0,0,-1.5)〜(0,0,2)、半径 1.6）、プレイヤーの半径は 0.4。
    /// </summary>
    public class BodyPushTests
    {
        static readonly Vector3 A = new Vector3(0f, 0f, -1.5f);
        static readonly Vector3 B = new Vector3(0f, 0f, 2f);
        const float BodyR = 1.6f;
        const float PlayerR = 0.4f;

        static Vector3 Push(Vector3 player) => BodyPush.Resolve(A, B, BodyR, player, PlayerR);

        [Test]
        public void NoPushWhenOutside()
        {
            Assert.AreEqual(Vector3.zero, Push(new Vector3(3f, 0f, 0f)), "横 3m（2.0m より外）は押さない");
            Assert.AreEqual(Vector3.zero, Push(new Vector3(0f, 0f, 5f)), "前 5m も押さない");
        }

        [Test]
        public void PushesSidewaysOutOfBody()
        {
            Vector3 push = Push(new Vector3(1.5f, 0f, 0.5f));
            Assert.AreEqual(0.5f, push.x, 1e-4f, "胴体の真横 1.5m → 半径の合計 2.0m まで 0.5m 押し出す");
            Assert.AreEqual(0f, push.z, 1e-4f, "軸に直角な方向へ押す");
        }

        [Test]
        public void PushesForwardFromCapsuleEnd()
        {
            Vector3 push = Push(new Vector3(0f, 0f, 3.5f));
            Assert.AreEqual(0.5f, push.z, 1e-4f, "前端から 1.5m → 0.5m 前へ押し出す");
        }

        [Test]
        public void IgnoresHeight()
        {
            Vector3 push = Push(new Vector3(1.5f, 10f, 0.5f));
            Assert.AreEqual(0f, push.y, "押し出しは水平のみ");
            Assert.AreEqual(0.5f, push.x, 1e-4f, "高さが違っても水平面で判定する");
        }

        [Test]
        public void ExactlyOnAxisStillPushes()
        {
            Vector3 push = Push(new Vector3(0f, 0f, 0f));
            Assert.AreEqual(2.0f, new Vector2(push.x, push.z).magnitude, 1e-4f, "軸の真上でも横へ 2.0m 押し出す");
        }
    }
}

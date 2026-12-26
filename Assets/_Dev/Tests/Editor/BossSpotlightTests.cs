using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Grunt;
using TinkerTinker.LockOn;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>ボスの見せ場（ロックオンの固定）と、武将がいる間の群れの控えの単体テスト。</summary>
    public class BossSpotlightTests
    {
        sealed class FakeTarget : ILockOnTarget
        {
            public Vector3 Position { get; set; }
            public bool IsTargetable { get; set; } = true;
            public float FramingRadius => 1f;
        }

        [Test]
        public void Hold_IgnoresInputAndAutoReleaseUntilTimeRunsOut()
        {
            var model = new LockOnModel();
            var s = LockOnSettings.Default;
            var boss = new FakeTarget { Position = new Vector3(0f, 0f, 30f), IsTargetable = false }; // 撃破済み・遠い
            model.Hold(boss, 3f);

            model.Toggle(new List<ILockOnTarget>(), new LockOnContext(Vector3.zero, Vector3.zero, Vector3.forward), s);
            Assert.IsTrue(model.IsLocked, "見せ場の間はボタンで外れない");
            model.Tick(Vector3.zero, s, 2f);
            Assert.IsTrue(model.IsLocked, "ロック不可・離れすぎでも固定中は外さない");

            model.Tick(Vector3.zero, s, 1.5f);
            Assert.IsFalse(model.IsHeld);
            Assert.IsFalse(model.IsLocked, "固定が切れたら、ロック不可の対象は外れる");
        }

        [Test]
        public void Hold_KeepsLockAfterwardsWhenTargetable()
        {
            var model = new LockOnModel();
            var boss = new FakeTarget { Position = new Vector3(0f, 0f, 10f) };
            model.Hold(boss, 8f);
            model.ExtendHold(1f); // 名乗りで残りを短く
            model.Tick(Vector3.zero, LockOnSettings.Default, 1.2f);
            Assert.IsFalse(model.IsHeld);
            Assert.AreSame(boss, model.Target.CurrentValue, "名乗りのあとはそのままロックオンして戦闘へ");
        }

        [Test]
        public void GeneralPressure_CalmsHordeWhileGeneralFights()
        {
            GruntHordePresenter.GeneralPressure(false, false, 2, 1, out int m, out int r);
            Assert.AreEqual((2, 1), (m, r), "武将がいなければ設定どおり");
            GruntHordePresenter.GeneralPressure(true, true, 2, 1, out m, out r);
            Assert.AreEqual((0, 0), (m, r), "登場の見せ場の間は誰も攻撃しない");
            GruntHordePresenter.GeneralPressure(true, false, 2, 1, out m, out r);
            Assert.AreEqual((1, 0), (m, r), "武将と戦う間は近接 1 体だけ・射手は撃たない");
        }
    }
}

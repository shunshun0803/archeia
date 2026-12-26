using NUnit.Framework;
using R3;
using TinkerTinker.WeaponPresence;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 武器の出し入れ（原神風）の Model の単体テスト：きっかけで即座に出す・時間でしまう・敵が近い／ロックオン中はしまわない・
    /// 移動の混ぜ具合（Armed）の補間。武器の表示・光・Animator は Play で確かめる（仕様 Docs/Notes/WeaponPresence.md）。
    /// </summary>
    public class WeaponPresenceTests
    {
        static WeaponPresenceModel NewModel() => new WeaponPresenceModel(WeaponPresenceSettings.Default, armed: false);

        [Test]
        public void Numbers_MatchSpec()
        {
            var s = WeaponPresenceSettings.Default;
            Assert.AreEqual(4.0f, s.SheatheDelay, 1e-4f);
            Assert.AreEqual(8f, s.KeepArmedEnemyRadius, 1e-4f);
            Assert.AreEqual(0.25f, s.DrawFxSeconds, 1e-4f);
            Assert.AreEqual(0.35f, s.SheatheFxSeconds, 1e-4f);
            Assert.AreEqual(0.25f, s.LocomotionBlendSeconds, 1e-4f);
        }

        [Test]
        public void StartsUnarmed_AndDrawsOnTheSameCall()
        {
            using var m = NewModel();
            Assert.IsFalse(m.IsArmed.CurrentValue);
            Assert.AreEqual(0f, m.LocomotionWeight);

            int drawn = 0;
            using var sub = m.IsArmed.Subscribe(a => { if (a) drawn++; });
            m.Trigger();
            // 同じ呼び出しの中で通知が流れる＝攻撃の 1 フレーム目から武器が見える。
            Assert.AreEqual(1, drawn);
            Assert.IsTrue(m.IsArmed.CurrentValue);
            Assert.AreEqual(1f, m.LocomotionWeight, "武器を出したら移動もすぐ武器ありへ");
        }

        [Test]
        public void SheathesAfterDelay_WhenNothingNearby()
        {
            using var m = NewModel();
            m.Trigger();
            for (int i = 0; i < 39; i++) m.Tick(0.1f, keepArmed: false); // 3.9 秒
            Assert.IsTrue(m.IsArmed.CurrentValue);
            Assert.IsFalse(m.WantsSheatheCheck);
            m.Tick(0.11f, keepArmed: false); // 4.01 秒
            Assert.IsFalse(m.IsArmed.CurrentValue);
        }

        [Test]
        public void KeepsArmed_WhileEnemyNearOrLockedOn_ThenSheathes()
        {
            using var m = NewModel();
            m.Trigger();
            m.Tick(4.5f, keepArmed: true);
            Assert.IsTrue(m.IsArmed.CurrentValue, "敵が近い・ロックオン中はしまわない");
            Assert.IsTrue(m.WantsSheatheCheck, "時間は過ぎているので、毎フレーム敵の有無を見る時期");
            m.Tick(0.1f, keepArmed: false);
            Assert.IsFalse(m.IsArmed.CurrentValue, "敵が離れたらすぐしまう");
        }

        [Test]
        public void TriggerResetsTheTimer()
        {
            using var m = NewModel();
            m.Trigger();
            m.Tick(3.5f, keepArmed: false);
            m.Trigger(); // 攻撃を続けた
            m.Tick(3.5f, keepArmed: false);
            Assert.IsTrue(m.IsArmed.CurrentValue);
            m.Tick(0.6f, keepArmed: false);
            Assert.IsFalse(m.IsArmed.CurrentValue);
        }

        [Test]
        public void LocomotionWeight_BlendsDownOverBlendSeconds()
        {
            using var m = NewModel();
            m.Trigger();
            m.Tick(3.99f, keepArmed: false);
            Assert.AreEqual(1f, m.LocomotionWeight, 1e-4f, "出している間は 1 のまま");
            m.Tick(0.02f, keepArmed: false); // ここでしまう（このフレームから 0 へ向かう：0.02/0.25 だけ下がる）
            Assert.IsFalse(m.IsArmed.CurrentValue);
            float afterSheathe = m.LocomotionWeight;
            Assert.AreEqual(0.92f, afterSheathe, 1e-3f);
            m.Tick(0.125f, keepArmed: false);
            Assert.Less(m.LocomotionWeight, afterSheathe);
            m.Tick(0.25f, keepArmed: false);
            Assert.AreEqual(0f, m.LocomotionWeight, 1e-4f);
        }
    }
}

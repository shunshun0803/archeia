using NUnit.Framework;
using TinkerTinker.Menu;

namespace TinkerTinker.Tests
{
    /// <summary>
    /// タイトルの始まりの演出（ロゴ → 待ち → 登場）の状態機械と時計。
    /// 2026-11-18 の不具合（登場中にボタンを押すとメニューが永遠に出ない）の回帰テスト：
    /// どの段階でスキップしても最終状態（メニューが開き・押せる）へ必ず届く。Play 開始直後（時刻が小さい）でも。
    /// </summary>
    public class TitleIntroTests
    {
        const float Dt = 1f / 60f;

        /// <summary>機械と時計を実際の Presenter/View と同じ順で回し、メニューが押せるまでの秒を返す（届かなければ -1）。</summary>
        static float RunUntilReady(bool afterGame, float pressAt, float maxSeconds = 20f)
        {
            var machine = new TitleIntroMachine(afterGame);
            var clock = new TitleRevealClock();
            float time = 0f;
            bool pressedOnce = false;
            while (time < maxSeconds)
            {
                bool pressed = !pressedOnce && pressAt >= 0f && time >= pressAt;
                if (pressed) pressedOnce = true;
                bool ready = clock.Complete && clock.Interactable;
                var action = machine.Tick(Dt, pressed, ready);
                Apply(action, clock);
                clock.Tick(Dt);
                time += Dt;
                if (clock.Complete && clock.Interactable && clock.MenuShouldBeOpen) return time;
            }
            return -1f;
        }

        static void Apply(TitleIntroAction a, TitleRevealClock clock)
        {
            switch (a)
            {
                case TitleIntroAction.BeginReveal: clock.Begin(); break;
                case TitleIntroAction.BeginRevealAndSkip: clock.Begin(); clock.Skip(); break;
                case TitleIntroAction.Skip: clock.Skip(); break;
                case TitleIntroAction.ForceFinal: clock.Begin(); clock.Skip(); break;
            }
        }

        // ---------------------------------------------------------------- 時計

        [Test]
        public void Clock_NotStarted_IsNotComplete()
        {
            var c = new TitleRevealClock();
            c.Tick(100f);
            Assert.IsFalse(c.Started);
            Assert.IsFalse(c.Complete);
            Assert.IsFalse(c.MenuShouldBeOpen);
        }

        [Test]
        public void Clock_Skip_ReachesFinalState_EvenWhenNotStarted()
        {
            var c = new TitleRevealClock();
            c.Skip();
            Assert.IsTrue(c.Started);
            Assert.IsTrue(c.Complete);
            Assert.IsTrue(c.MenuShouldBeOpen);
            Assert.AreEqual(1f, c.MenuAlpha, 1e-4f);
            Assert.IsFalse(c.Interactable, "押した直後は決定を受けない");
            c.Tick(TitleRevealClock.InteractLockSeconds + 0.01f);
            Assert.IsTrue(c.Interactable);
        }

        [Test]
        public void Clock_Skip_IsIdempotent()
        {
            var c = new TitleRevealClock();
            c.Begin();
            c.Skip();
            c.Tick(0.5f);
            c.Skip();   // 2 回目は押下の待ちを延ばさない
            c.Skip();
            c.Tick(TitleRevealClock.InteractLockSeconds);
            Assert.IsTrue(c.Interactable);
            Assert.IsTrue(c.Complete);
        }

        [Test]
        public void Clock_Natural_CompletesAtTotal()
        {
            var c = new TitleRevealClock();
            c.Begin();
            float t = 0f;
            while (!c.Complete && t < 10f) { c.Tick(Dt); t += Dt; }
            Assert.AreEqual(TitleRevealClock.Total, t, 0.05f);
            Assert.IsTrue(c.Interactable);
        }

        // ---------------------------------------------------------------- 状態機械：どの段階で押しても最終状態へ

        [TestCase(false, -1f)]    // 押さない（ロゴあり）
        [TestCase(true, -1f)]     // 押さない（ゲームから戻った）
        [TestCase(false, 0.01f)]  // ロゴの頭
        [TestCase(false, 1.0f)]   // ロゴの途中
        [TestCase(false, 1.6f)]   // 登場の頭
        [TestCase(false, 2.5f)]   // 光の掃きの間（登場の約 1 秒）
        [TestCase(false, 3.4f)]   // メニューの滑り込みの間
        [TestCase(true, 0.01f)]   // 戻り：待ちの頭
        [TestCase(true, 0.5f)]    // 戻り：待ちの途中
        [TestCase(true, 1.0f)]    // 戻り：登場の頭
        [TestCase(true, 2.0f)]    // 戻り：光の掃き
        [TestCase(true, 3.0f)]    // 戻り：滑り込み
        [TestCase(true, 5.0f)]    // 戻り：完了後
        public void AnyPressTiming_ReachesInteractableMenu(bool afterGame, float pressAt)
        {
            float ready = RunUntilReady(afterGame, pressAt);
            Assert.GreaterOrEqual(ready, 0f, "メニューが押せる状態にならなかった");
            float natural = RunUntilReady(afterGame, -1f);
            Assert.LessOrEqual(ready, natural + TitleRevealClock.InteractLockSeconds + 0.05f, "押すことで決定の待ち（0.3 秒）以上は遅くならない");
        }

        [Test]
        public void PressAtEveryFrame_AlwaysReachesFinal()
        {
            for (float t = 0f; t < 6f; t += 0.05f)
            {
                Assert.GreaterOrEqual(RunUntilReady(false, t), 0f, "logo path press at " + t);
                Assert.GreaterOrEqual(RunUntilReady(true, t), 0f, "return path press at " + t);
            }
        }

        [Test]
        public void Skip_DuringLogo_StartsRevealAndSkips()
        {
            var m = new TitleIntroMachine(false);
            Assert.AreEqual(TitleIntroAction.None, m.Tick(0.1f, false, false));
            Assert.AreEqual(TitleIntroAction.BeginRevealAndSkip, m.Tick(0.1f, true, false));
            Assert.AreEqual(TitleIntroMachine.Phase.Reveal, m.Current);
        }

        [Test]
        public void Skip_DuringWait_StartsRevealAndSkips()
        {
            var m = new TitleIntroMachine(true);
            Assert.AreEqual(TitleIntroAction.BeginRevealAndSkip, m.Tick(0.1f, true, false));
        }

        [Test]
        public void Skip_DuringReveal_OnlyOnce()
        {
            var m = new TitleIntroMachine(true);
            m.Tick(TitleIntroMachine.ReturnWaitSeconds + 0.01f, false, false);   // 登場へ
            Assert.AreEqual(TitleIntroAction.Skip, m.Tick(Dt, true, false));
            Assert.AreEqual(TitleIntroAction.None, m.Tick(Dt, true, false));
        }

        [Test]
        public void Press_WhenMenuAlreadyReady_DoesNothing()
        {
            var m = new TitleIntroMachine(true);
            m.Tick(TitleIntroMachine.ReturnWaitSeconds + 0.01f, false, false);
            Assert.AreEqual(TitleIntroAction.None, m.Tick(Dt, true, true));
        }

        // ---------------------------------------------------------------- 保険

        [Test]
        public void Failsafe_ForcesFinal_WhenViewNeverBecomesReady()
        {
            var m = new TitleIntroMachine(false);
            m.Tick(TitleIntroMachine.LogoSeconds + 0.01f, false, false);   // 登場へ
            Assert.AreEqual(TitleIntroAction.None, m.Tick(TitleIntroMachine.FailsafeSeconds - 0.5f, false, false));
            Assert.AreEqual(TitleIntroAction.ForceFinal, m.Tick(1f, false, false));
            Assert.AreEqual(TitleIntroAction.None, m.Tick(1f, false, false), "強制は 1 回だけ");
        }

        [Test]
        public void Failsafe_NotTriggered_WhenViewReady()
        {
            var m = new TitleIntroMachine(false);
            m.Tick(TitleIntroMachine.LogoSeconds + 0.01f, false, false);
            Assert.AreEqual(TitleIntroAction.None, m.Tick(TitleIntroMachine.FailsafeSeconds + 5f, false, true));
        }
    }
}

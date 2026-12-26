using UnityEngine;
using TinkerTinker.Transitions;

namespace TinkerTinker.Menu
{
    /// <summary>
    /// 題の登場（光の掃き・メニューの滑り込み）の時計。純粋 C#（EditMode テストできる）。
    ///
    /// 【なぜ作ったか（2026-11-18 の不具合）】以前の View は「_shownAt（Time.unscaledTime の記録）が 0 以上＝登場中」という判定で、
    ///   スキップは _shownAt = 今 - 100 と書いていた。Play 開始から 100 秒未満だと _shownAt が負になり「登場が始まっていない」と
    ///   みなされ、メニューが永遠に開かなかった（題が出たまま固まる）。時刻の記録に「未開始」の意味を持たせたのが原因なので、
    ///   開始済みの旗（Started）と経過秒（Elapsed）に分けた。スキップは Elapsed を最終状態まで進めるだけ＝何回呼んでも同じ結果（冪等）。
    /// </summary>
    public sealed class TitleRevealClock
    {
        public const float TitleFadeIn = 2.2f;
        public const float MenuDelay = 1.6f;
        public const float MenuSlide = 0.7f;
        public const float SweepStart = 0.35f;
        public const float SweepSeconds = 1.3f;
        /// <summary>スキップを押したボタンで、そのままメニューを決定してしまわないための待ち。</summary>
        public const float InteractLockSeconds = 0.3f;
        /// <summary>登場が最後の状態になる経過秒（題・光の掃き・メニューの滑り込みがすべて終わる）。</summary>
        public const float Total = MenuDelay + MenuSlide;

        public bool Started { get; private set; }
        public float Elapsed { get; private set; }
        public float InteractLock { get; private set; }

        /// <summary>登場を始める（何回呼んでも最初の 1 回だけ効く）。</summary>
        public void Begin() => Started = true;

        /// <summary>最終状態へ飛ばす（未開始でも開始する）。すでに終わっているなら何もしない＝押下の待ちを延ばさない。</summary>
        public void Skip()
        {
            Begin();
            if (Elapsed >= Total) return;
            Elapsed = Total;
            InteractLock = InteractLockSeconds;
        }

        public void Tick(float dt)
        {
            if (dt < 0f) dt = 0f;
            if (Started) Elapsed += dt;
            if (InteractLock > 0f) InteractLock = Mathf.Max(0f, InteractLock - dt);
        }

        /// <summary>題・メニューが最後の状態まで進んだか。</summary>
        public bool Complete => Started && Elapsed >= Total;

        /// <summary>メニューのページを開く時刻を過ぎたか。</summary>
        public bool MenuShouldBeOpen => Started && Elapsed >= MenuDelay;

        /// <summary>メニューの見え具合（0..1）。</summary>
        public float MenuAlpha => Started ? FadeCurve.Ease((Elapsed - MenuDelay) / MenuSlide) : 0f;

        /// <summary>メニューが押せるか（見え切って、スキップの押下の待ちも終わった）。</summary>
        public bool Interactable => MenuAlpha >= 0.99f && InteractLock <= 0f;
    }

    /// <summary>Presenter の始まりの演出が View へ出す指示。</summary>
    public enum TitleIntroAction
    {
        None,
        /// <summary>登場を始める（BGM もここから）。</summary>
        BeginReveal,
        /// <summary>登場を始めると同時に最終状態へ飛ばす。</summary>
        BeginRevealAndSkip,
        /// <summary>登場中に最終状態へ飛ばす。</summary>
        Skip,
        /// <summary>保険：登場が終わっているはずなのにメニューが押せない。最終状態を強制する。</summary>
        ForceFinal,
    }

    /// <summary>
    /// タイトルの始まりの演出の状態機械（Logo → Wait → Reveal）。純粋 C#。
    /// どの段階でボタンが押されても、次の指示は「最終状態へ飛ばす」ことだけ。途中で止まる経路を作らない。
    /// 【保険】登場が始まって <see cref="FailsafeSeconds"/> たってもメニューが押せる状態にならなければ、最終状態を 1 回だけ強制する。
    /// </summary>
    public sealed class TitleIntroMachine
    {
        public enum Phase { Logo, Wait, Reveal }

        public const float LogoSeconds = 1.5f;
        public const float ReturnWaitSeconds = 0.7f;
        /// <summary>登場の全長＋余裕。これを過ぎてもメニューが押せなければ強制する。</summary>
        public const float FailsafeSeconds = TitleRevealClock.Total + 3f;

        public Phase Current { get; private set; }
        public float PhaseTime { get; private set; }
        public bool Skipped { get; private set; }
        public bool ForcedFinal { get; private set; }

        public TitleIntroMachine(bool afterGame)
        {
            Current = afterGame ? Phase.Wait : Phase.Logo;
        }

        /// <param name="pressed">このフレームにボタンが押されたか。</param>
        /// <param name="viewReady">View のメニューが開いていて押せるか（登場完了後の保険の判定に使う）。</param>
        public TitleIntroAction Tick(float dt, bool pressed, bool viewReady)
        {
            if (dt < 0f) dt = 0f;
            PhaseTime += dt;
            switch (Current)
            {
                case Phase.Logo:
                    if (pressed) { Skipped = true; Enter(); return TitleIntroAction.BeginRevealAndSkip; }
                    if (PhaseTime >= LogoSeconds) { Enter(); return TitleIntroAction.BeginReveal; }
                    return TitleIntroAction.None;
                case Phase.Wait:
                    if (pressed) { Skipped = true; Enter(); return TitleIntroAction.BeginRevealAndSkip; }
                    if (PhaseTime >= ReturnWaitSeconds) { Enter(); return TitleIntroAction.BeginReveal; }
                    return TitleIntroAction.None;
                default:
                    if (pressed && !Skipped && !viewReady)
                    {
                        Skipped = true;
                        return TitleIntroAction.Skip;
                    }
                    if (!ForcedFinal && !viewReady && PhaseTime >= FailsafeSeconds)
                    {
                        ForcedFinal = true;
                        return TitleIntroAction.ForceFinal;
                    }
                    return TitleIntroAction.None;
            }
        }

        void Enter()
        {
            Current = Phase.Reveal;
            PhaseTime = 0f;
        }
    }
}

using System;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// ヒットストップ（フリーズフレーム）を担う純粋 C# サービス。
    /// 攻撃が当たった/スキルが発動した瞬間に <see cref="Time.timeScale"/> を一瞬だけ落として
    /// 「時間が止まったような打撃感」を出す。ZZZ 系アクションの“効かせ”の核。
    ///
    /// VContainer に Scoped で登録し、駆動役(<see cref="CombatFxDirector"/>)から
    /// <see cref="Request"/> で要求し、毎フレーム <see cref="Tick"/> で実時間カウントして復帰させる。
    ///
    /// 【重要】カウントダウンは必ず「実時間(unscaledDeltaTime)」で行う。
    /// timeScale を落とすと通常の deltaTime も縮むため、scaled 時間で測ると復帰が極端に遅れてしまう。
    /// </summary>
    public sealed class HitStopService : IDisposable
    {
        // 復帰先の timeScale（通常は等速 1）。
        const float NormalScale = 1f;

        bool _active;
        float _remaining;   // 残りフリーズ時間(実秒)
        float _duration;    // 今回のフリーズ総時間(実秒)。Normalized 算出用

        /// <summary>フリーズ中か。</summary>
        public bool IsActive => _active;

        /// <summary>
        /// 残りフリーズの割合(0..1)。フリーズ直後=1、復帰時=0。
        /// 演出(彩度ダウン等)をフリーズの強さに同期させたいとき使う。
        /// </summary>
        public float NormalizedRemaining =>
            _active && _duration > 0f ? Mathf.Clamp01(_remaining / _duration) : 0f;

        /// <summary>
        /// ヒットストップを要求する。すでにフリーズ中なら「より長い方」を採用して延長する
        /// （多段ヒットが重なっても不自然に短く切られないように）。
        /// </summary>
        /// <param name="seconds">フリーズさせる実時間(秒)。</param>
        /// <param name="scale">フリーズ中の timeScale（0 に近いほど強い静止。完全 0 は避け、わずかに動かす）。</param>
        public void Request(float seconds, float scale = 0.05f)
        {
            if (seconds <= 0f)
            {
                return;
            }

            // タイムスケールを落とす（0 は物理やアニメが完全停止して復帰時に違和感が出やすいので少し動かす）。
            Time.timeScale = Mathf.Clamp(scale, 0f, NormalScale);

            // 残り時間と総時間を更新。重なったときは長い方を活かす。
            _remaining = Mathf.Max(_remaining, seconds);
            _duration = Mathf.Max(_duration, seconds);
            _active = true;
        }

        /// <summary>
        /// 実時間でカウントダウンし、時間切れで timeScale を等速へ戻す。
        /// 駆動役の Tick から毎フレーム <c>Time.unscaledDeltaTime</c> を渡して呼ぶ。
        /// </summary>
        public void Tick(float unscaledDeltaTime)
        {
            if (!_active)
            {
                return;
            }

            _remaining -= unscaledDeltaTime;
            if (_remaining <= 0f)
            {
                // 復帰：等速へ戻して状態クリア。
                Time.timeScale = NormalScale;
                _active = false;
                _remaining = 0f;
                _duration = 0f;
            }
        }

        /// <summary>
        /// スコープ破棄時(プレイ終了など)に必ず等速へ戻す。
        /// フリーズ中にプレイを止めるとゲームが固まったまま残るのを防ぐ安全策。
        /// </summary>
        public void Dispose()
        {
            Time.timeScale = NormalScale;
            _active = false;
        }
    }
}

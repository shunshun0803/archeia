using UnityEngine;
using UnityEngine.InputSystem;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// コントローラーの振動（ゲームパッドだけ。キーボード・マウスでは何もしない）。
    ///
    /// 【なぜ】手応えの大事な半分は手に来る振動（試遊の感想「プレイヤーフィードバックをもっと」）。斬った・受けた・弾いたで
    ///   強さと長さを変える：low＝重い低音のモーター（大きな衝撃）、high＝軽い高音のモーター（細かい手応え）。
    /// 【重なり】同時に来たら強い方を採り、長い方まで続ける。時間は実時間（ヒットストップ・スロー中も同じ長さ）。
    /// 【止める】ポーズ中（timeScale 0）・設定で切った時・破棄時は必ず止める（振動が鳴りっぱなしにならないように）。
    /// </summary>
    public sealed class GamepadRumble
    {
        float _low, _high, _remaining;
        bool _running;

        /// <summary>設定の「振動」（SettingsModel）。false の間は振動させない。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>設定の「振動」の強さ（0..1）。モーターの速さに掛ける。</summary>
        public float Scale { get; set; } = 1f;

        public void Pulse(float low, float high, float seconds)
        {
            if (!Enabled || seconds <= 0f) return;
            if (_remaining <= 0f) { _low = 0f; _high = 0f; }
            _low = Mathf.Max(_low, Mathf.Clamp01(low));
            _high = Mathf.Max(_high, Mathf.Clamp01(high));
            _remaining = Mathf.Max(_remaining, seconds);
        }

        public void Tick(float unscaledDeltaTime)
        {
            var pad = Gamepad.current;
            if (pad == null) return;
            bool paused = Time.timeScale <= 0f;
            if (_remaining > 0f && !paused && Enabled)
            {
                _remaining -= unscaledDeltaTime;
                pad.SetMotorSpeeds(_low * Scale, _high * Scale);
                _running = true;
                return;
            }
            if (_running) Stop();
        }

        public void Stop()
        {
            _remaining = 0f;
            _running = false;
            Gamepad.current?.SetMotorSpeeds(0f, 0f);
        }
    }
}

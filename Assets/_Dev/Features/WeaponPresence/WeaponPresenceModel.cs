using System;
using R3;
using UnityEngine;

namespace TinkerTinker.WeaponPresence
{
    /// <summary>
    /// 武器の出し入れの数値（仕様 `Docs/Notes/WeaponPresence.md` の数値表）。
    /// </summary>
    [Serializable]
    public struct WeaponPresenceSettings
    {
        [Tooltip("【しまうまでの時間】最後の戦闘の行動からこの秒数が経つと武器をしまう")]
        public float SheatheDelay;

        [Tooltip("【しまわない敵の距離】この半径 (m) の内に敵がいる間はしまわない")]
        public float KeepArmedEnemyRadius;

        [Tooltip("【出す光の長さ】武器が現れる時の琥珀の光 (秒)")]
        public float DrawFxSeconds;

        [Tooltip("【消える長さ】武器が琥珀の火の粉になってほどける (秒)")]
        public float SheatheFxSeconds;

        [Tooltip("【移動の切り替え】Animator の Armed を 0↔1 へ動かす時間 (秒)")]
        public float LocomotionBlendSeconds;

        public static WeaponPresenceSettings Default => new()
        {
            SheatheDelay = 4.0f,          // 原神は戦闘をやめて数秒で納める。乱戦の合間（2〜3 秒）にしまって出してを繰り返さない長さ
            KeepArmedEnemyRadius = 8f,    // 雑魚が 1 歩で詰めてくる距離（突進の届く距離）の内側は戦闘中とみなす
            DrawFxSeconds = 0.25f,        // 1 振り目のテイクバック（約 0.2 秒）と同じくらいで光が収まる
            SheatheFxSeconds = 0.35f,     // しまう方は急がないので少し長く、余韻を見せる
            LocomotionBlendSeconds = 0.25f,
        };
    }

    /// <summary>
    /// 「今、武器を出しているか」を決める純粋 C# のモデル（原神風：普段は素手、戦うと武器が現れ、しばらく戦わないと消える）。
    ///
    /// 設計の意図：
    /// - 出す判定は「きっかけ（Trigger）が来たら即座に出す」だけ。攻撃の 1 フレーム目から武器が見えるよう、
    ///   Presenter は攻撃段などの変化通知（同じフレームの中で同期的に流れる）から Trigger を呼ぶ。
    /// - しまう判定は時間（最後のきっかけから SheatheDelay 秒）＋「戦闘が続いているか」（ロックオン中・敵が近い）で決める。
    ///   後者は Unity の物理（敵の検索）に依るので、Tick の引数で外から受け取る＝このクラスは EditMode で試せる。
    /// - Animator の移動の混ぜ具合（Armed 0〜1）もここで補間して持つ。View は値を流すだけ。
    /// </summary>
    public sealed class WeaponPresenceModel : IDisposable
    {
        readonly WeaponPresenceSettings _settings;
        readonly ReactiveProperty<bool> _isArmed;
        float _sinceTrigger;

        /// <summary>武器を出しているか。変化した瞬間に View が出す／しまう演出をする。</summary>
        public ReadOnlyReactiveProperty<bool> IsArmed => _isArmed;

        /// <summary>Animator の Armed（0＝武器なしの移動、1＝武器ありの移動）。IsArmed へ向けて LocomotionBlendSeconds で動く。</summary>
        public float LocomotionWeight { get; private set; }

        /// <summary>
        /// しまうかどうかを考える時期か（最後のきっかけから SheatheDelay 秒を過ぎた）。
        /// Presenter はこの間だけ「敵が近いか」を調べればよい（物理の検索を毎フレームしない）。
        /// </summary>
        public bool WantsSheatheCheck => _isArmed.Value && _sinceTrigger >= _settings.SheatheDelay;

        public WeaponPresenceSettings Settings => _settings;

        public WeaponPresenceModel() : this(WeaponPresenceSettings.Default, armed: false) { }

        /// <param name="armed">始めから武器を出しておくか（普段は素手なので false）。</param>
        public WeaponPresenceModel(WeaponPresenceSettings settings, bool armed)
        {
            _settings = settings;
            _isArmed = new ReactiveProperty<bool>(armed);
            LocomotionWeight = armed ? 1f : 0f;
        }

        /// <summary>
        /// 戦闘の行動が始まった／続いている。武器をすぐ出し、しまうまでの時間を数え直す。
        /// 攻撃している間ずっと毎フレーム呼んでよい（長い必殺技の途中でしまわないように）。
        /// </summary>
        public void Trigger()
        {
            _sinceTrigger = 0f;
            if (!_isArmed.Value)
            {
                _isArmed.Value = true;
                // 武器を出したら移動も即「武器あり」へ（攻撃の後の戻りで素手の歩きが一瞬混ざらないように）。
                LocomotionWeight = 1f;
            }
        }

        /// <summary>
        /// 時間を進める。keepArmed＝ロックオン中か近くに敵がいる（WantsSheatheCheck の間だけ意味がある）。
        /// </summary>
        public void Tick(float deltaTime, bool keepArmed)
        {
            if (deltaTime < 0f) deltaTime = 0f;
            if (_isArmed.Value)
            {
                _sinceTrigger += deltaTime;
                if (_sinceTrigger >= _settings.SheatheDelay && !keepArmed) _isArmed.Value = false;
            }

            // 移動の混ぜ具合を目標へ一定の速さで寄せる（線形。0.25 秒で端から端まで）。
            float target = _isArmed.Value ? 1f : 0f;
            float step = _settings.LocomotionBlendSeconds > 0f ? deltaTime / _settings.LocomotionBlendSeconds : 1f;
            LocomotionWeight = Mathf.MoveTowards(LocomotionWeight, target, step);
        }

        /// <summary>演出などで強制的にしまう（例：物語の場面に入る）。今は未使用。TODO: 祠・語りの間はしまう。</summary>
        public void Sheathe()
        {
            _isArmed.Value = false;
        }

        public void Dispose() => _isArmed.Dispose();
    }
}

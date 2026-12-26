using System;
using R3;
using UnityEngine;

namespace TinkerTinker.GameFlow
{
    /// <summary>1 周の流れの調整値（GameFlowConfig の Inspector で調整）。</summary>
    [Serializable]
    public struct GameFlowSettings
    {
        [Header("灯火の雫")]
        [Tooltip("持てる数（灯火台で休むと満タン）")]
        public int EstusMax;
        [Tooltip("1 本で回復する割合（最大 HP に対して）")]
        public float EstusHealRatio;
        [Tooltip("1 本分を回復しきるまでの秒数（じわじわ回復）")]
        public float HealSeconds;

        [Header("灯火台")]
        [Tooltip("この距離(m)まで近づくと灯る／休める")]
        public float BonfireRange;

        [Header("倒れた時")]
        [Tooltip("倒れてから暗転が始まるまで(秒)")]
        public float RespawnDelay;
        [Tooltip("暗転・明転の時間(秒)")]
        public float FadeSeconds;

        [Header("拠点")]
        [Tooltip("拠点を制圧した時に回復する割合（最大 HP に対して）。0 以下は 0.25（後から足したフィールドの 0 初期化対策）")]
        public float BaseCaptureHealRatio;

        [Header("クリア")]
        [Tooltip("ボスを倒してからクリア表示までの時間(秒)")]
        public float ResultDelay;

        public static GameFlowSettings Default => new GameFlowSettings
        {
            EstusMax = 4,
            EstusHealRatio = 0.45f,
            HealSeconds = 1.5f,
            BonfireRange = 2.8f,
            RespawnDelay = 2.5f,
            FadeSeconds = 0.6f,
            ResultDelay = 4f,
            BaseCaptureHealRatio = 0.25f,
        };
    }

    /// <summary>
    /// 灯火の雫（純粋 C#）。回数制の回復。灯火台で休むと満タンに戻る。
    /// </summary>
    public sealed class EstusModel : IDisposable
    {
        readonly ReactiveProperty<int> _charges = new(0);

        public ReadOnlyReactiveProperty<int> Charges => _charges;
        public int Max { get; private set; }

        public void Reset(int max)
        {
            Max = Mathf.Max(0, max);
            _charges.Value = Max;
        }

        /// <summary>1 本使う。残っていれば true。</summary>
        public bool TryUse()
        {
            if (_charges.Value <= 0) return false;
            _charges.Value--;
            return true;
        }

        public void Refill() => _charges.Value = Max;

        /// <summary>n 本戻す（最大数まで。強化「勝鬨」段階 2）。</summary>
        public void Restore(int n)
        {
            if (n <= 0) return;
            _charges.Value = Mathf.Min(Max, _charges.Value + n);
        }

        /// <summary>最大数を増やす（宝箱の雫の灯片）。増えた分はすぐ使える（中身が入った瓶が増える）。</summary>
        public void Grow(int add)
        {
            if (add <= 0) return;
            Max += add;
            _charges.Value += add;
        }

        public void Dispose() => _charges.Dispose();
    }

    /// <summary>
    /// 1 周の進み具合（純粋 C#）：復活地点（最後に灯した／休んだ灯火台）・灯した灯火台・倒れた回数・経過時間・クリア。
    ///
    /// 【流れ】灯火台に近づくと灯り、そこが復活地点になる。倒れたら最後の灯火台から復活（ボス戦の途中ならボスは登場前に戻る）。
    /// ボスを倒したらクリアで、撃破数・最大ヒット数・倒れた回数・時間を見せる。
    /// </summary>
    public sealed class GameFlowModel
    {
        bool[] _lit = Array.Empty<bool>();

        /// <summary>復活する灯火台の番号（最初は 0＝中庭の灯火台）。</summary>
        public int Checkpoint { get; private set; }
        public int Deaths { get; private set; }
        public bool Cleared { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public void Begin(int bonfireCount)
        {
            _lit = new bool[Mathf.Max(0, bonfireCount)];
            Checkpoint = 0;
            Deaths = 0;
            Cleared = false;
            ElapsedSeconds = 0f;
        }

        public bool IsLit(int index) => index >= 0 && index < _lit.Length && _lit[index];

        /// <summary>灯火台を灯す（初めてなら true）。灯した灯火台が復活地点になる。</summary>
        public bool Light(int index)
        {
            if (index < 0 || index >= _lit.Length) return false;
            Checkpoint = index;
            if (_lit[index]) return false;
            _lit[index] = true;
            return true;
        }

        /// <summary>最大 8 件（画面に収まる数）。</summary>
        public const int MaxRespawnChoices = 8;

        /// <summary>
        /// 2026-11-15 試遊2：倒れた時に選べる復活先（灯っている灯火台＝灯火台の番号）。
        /// 最後に休んだ（Checkpoint）灯火台を先頭に、残りは番号順。灯っていない所は選べない。
        /// </summary>
        public int[] RespawnChoices()
        {
            var list = new System.Collections.Generic.List<int>();
            if (IsLit(Checkpoint)) list.Add(Checkpoint);
            for (int i = 0; i < _lit.Length && list.Count < MaxRespawnChoices; i++)
                if (_lit[i] && i != Checkpoint) list.Add(i);
            return list.ToArray();
        }

        /// <summary>復活先を選ぶ（灯っている灯火台だけ受け付ける）。選べたら true、Checkpoint がその番号になる。</summary>
        public bool ChooseRespawn(int index)
        {
            if (!IsLit(index)) return false;
            Checkpoint = index;
            return true;
        }

        /// <summary>休んだ灯火台を復活地点にする。</summary>
        public void Rest(int index)
        {
            if (index >= 0 && index < _lit.Length) Checkpoint = index;
        }

        public void OnDeath() => Deaths++;

        public void Clear() => Cleared = true;

        /// <summary>経過時間を進める（クリアまで）。</summary>
        public void Tick(float deltaTime)
        {
            if (!Cleared) ElapsedSeconds += deltaTime;
        }

        /// <summary>「12:34」の形。</summary>
        public static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}

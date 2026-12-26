using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 天空の極み（天空カード 4 枚以上）の決め技「着地の小さな竜巻」の状態（純粋 C#・テスト `SkyTornadoTests`）。
    ///
    /// 【なぜ純粋クラスに分けるか】竜巻は「いつ出せるか（0.6 秒に 1 つまで）」「出ている間の周期的な当たり（0.3 秒おき）」という
    /// 時間の決まりが中心で、Unity の物理・描画から切り離すとテストで数値を確かめられる。
    /// 当たり判定の実行（周りの雑魚を集めて浮かせる）は PlayerPresenter、見た目（水色の渦の粒）は BuildVisualsPresenter が
    /// このクラスの出来事（<see cref="Spawned"/>・<see cref="Tick"/> のコールバック）を受けて行う＝どちらもここの数値だけを見る。
    /// PerkModel が 1 つ持つ（Presenter と見た目の両方へ DI 済みなので、新しい登録なしで共有できる）。
    /// </summary>
    public sealed class SkyTornado
    {
        struct Instance
        {
            public Vector3 Position;
            public float Remaining;  // 残りの秒数
            public float NextPulse;  // 次の当たりまでの秒数
            public bool First;       // 最初の当たり（打ち上げ）か
        }

        readonly List<Instance> _active = new List<Instance>();
        float _lastSpawn = float.NegativeInfinity;

        /// <summary>竜巻が出た（位置・半径・秒数）。見た目の側が受ける。</summary>
        public event Action<Vector3, float, float> Spawned;

        public int ActiveCount => _active.Count;

        /// <summary>今、新しい竜巻を出せるか（直前の竜巻から 0.6 秒以上あいているか）。</summary>
        public bool CanSpawn(float now) => now - _lastSpawn >= PerkEffects.TornadoCooldownSeconds;

        /// <summary>竜巻を出す。間隔が足りなければ出さず false。</summary>
        public bool TrySpawn(float now, Vector3 position)
        {
            if (!CanSpawn(now)) return false;
            _lastSpawn = now;
            _active.Add(new Instance { Position = position, Remaining = PerkEffects.TornadoSeconds, NextPulse = 0f, First = true });
            Spawned?.Invoke(position, PerkEffects.TornadoRadius, PerkEffects.TornadoSeconds);
            return true;
        }

        /// <summary>
        /// 時間を進める。当たりの周期（0.3 秒）が来たら onPulse(位置, 最初の当たりか) を呼ぶ。
        /// 最初の当たりだけ打ち上げ（周りを浮かせる）、以降は浮いている雑魚を浮かせ直すだけ＝1.2 秒の間、渦の中で宙に留まる。
        /// </summary>
        public void Tick(float dt, Action<Vector3, bool> onPulse)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var t = _active[i];
                t.NextPulse -= dt;
                while (t.NextPulse <= 0f && t.Remaining > 0.001f) // 誤差で 1.2 秒ちょうどにもう 1 回出ないよう少し余裕
                {
                    onPulse?.Invoke(t.Position, t.First);
                    t.First = false;
                    t.NextPulse += PerkEffects.TornadoTickSeconds;
                }
                t.Remaining -= dt;
                if (t.Remaining <= 0f) _active.RemoveAt(i);
                else _active[i] = t;
            }
        }

        /// <summary>章の切り替え・強化の取り直しで全部消す。</summary>
        public void Clear()
        {
            _active.Clear();
            _lastSpawn = float.NegativeInfinity;
        }
    }
}

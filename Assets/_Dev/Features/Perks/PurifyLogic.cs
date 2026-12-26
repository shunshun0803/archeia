using System;
using System.Collections.Generic;

namespace TinkerTinker.Perks
{
    /// <summary>浄化の波で一時的に剥がせる赤い力。敵が持つ種類は呼び出し側が渡す。</summary>
    [Flags]
    public enum PurifyRedPower
    {
        None = 0, LightningCharge = 1, MistCloak = 2, PoiseGuard = 4,
    }

    /// <summary>印の弾けが確定した結果。ダメージ・治癒・ゲージ還元は呼び出し側で適用する。</summary>
    public readonly struct PurifyBurst<T>
    {
        public T Target { get; }
        public bool CanTransfer { get; }
        public int ChainDepth { get; }
        public int Gauge { get; }
        public float Damage => PerkEffects.PurifyBurstDamage;

        internal PurifyBurst(T target, bool canTransfer, int gauge, int chainDepth = 0)
        {
            Target = target;
            CanTransfer = canTransfer;
            Gauge = gauge;
            ChainDepth = chainDepth;
        }
    }

    /// <summary>敵ごとの印と弾けの順番を保つ。時刻とフレーム番号を受け取り、戦闘や表示は呼び出し側に任せる。</summary>
    public sealed class PurifyField<T> where T : class
    {
        sealed class Entry
        {
            public int Marks;
            public float NextDecay;
            public float LockedUntil = float.NegativeInfinity;
            public bool Queued;
            public bool CanTransfer;
            public int ChainDepth;
            public int Gauge;
        }

        readonly Dictionary<T, Entry> _entries = new();
        readonly Queue<(T Target, Entry State)> _queue = new();
        int _frame;
        int _burstsThisFrame;

        /// <summary>最後の付与から 4 秒ごとに 1 つ減った後の枚数。</summary>
        public int MarksOf(T target, float now)
        {
            if (target == null || !_entries.TryGetValue(target, out var entry)) return 0;
            Decay(entry, now);
            return entry.Marks;
        }

        public void AddNormalHit(T target, float now, int level) =>
            Add(target, now, PerkEffects.PurifyNormalMarks(level), false, true, 0);

        /// <summary>聖印の特殊攻撃は印を 2 つ刻んで弾けを予約する。印は弾けが確定した時に消える。</summary>
        public void AddSpecialHit(T target, float now) =>
            Add(target, now, PerkEffects.PurifySpecialMarks, true, true, 0);

        /// <summary>弾けが発生した地点から周囲の敵へ印を移す。最大 PurifyMaxChainDepth 連鎖で停止し、遠くの敵への無限暴走を防ぐ。</summary>
        public void Transfer(PurifyBurst<T> source, IEnumerable<T> nearby, float now, int level)
        {
            int marks = PerkEffects.PurifyTransferMarks(level);
            if (!source.CanTransfer || source.ChainDepth >= PerkEffects.PurifyMaxChainDepth || marks == 0 || nearby == null) return;
            int nextDepth = source.ChainDepth + 1;
            bool nextCanTransfer = nextDepth < PerkEffects.PurifyMaxChainDepth;
            foreach (var target in nearby)
                Add(target, now, marks, false, nextCanTransfer, nextDepth);
        }

        /// <summary>技の範囲内にいる対象の印を弾く。ゲージは実際に弾けた時に 1 体分だけ返す。</summary>
        public void QueueFinisher(IEnumerable<T> targets, float now, int level)
        {
            int gauge = PerkEffects.PurifyFinisherGauge(level);
            if (gauge == 0 || targets == null) return;
            foreach (var target in targets)
            {
                if (MarksOf(target, now) == 0) continue;
                var entry = _entries[target];
                if (entry.Queued)
                {
                    entry.Gauge = Math.Max(entry.Gauge, gauge);
                    continue;
                }
                Enqueue(target, entry, true, gauge);
            }
        }

        /// <summary>同一フレームは最大 6 体。超過分は次のフレームまで順番を保つ。</summary>
        public bool TryBurst(int frame, float now, out PurifyBurst<T> burst)
        {
            burst = default;
            if (frame != _frame)
            {
                _frame = frame;
                _burstsThisFrame = 0;
            }
            if (_burstsThisFrame >= PerkEffects.PurifyBurstLimit) return false;

            while (_queue.Count > 0)
            {
                var next = _queue.Dequeue();
                // プールから戻った同じ敵へ、以前の生存期間の弾けを適用しない。
                if (!_entries.TryGetValue(next.Target, out var entry) || entry != next.State) continue;
                burst = new PurifyBurst<T>(next.Target, entry.CanTransfer, entry.Gauge, entry.ChainDepth);
                entry.Marks = 0;
                entry.Queued = false;
                entry.LockedUntil = now + PerkEffects.PurifyBurstLockSeconds;
                _burstsThisFrame++;
                return true;
            }
            return false;
        }

        public void Remove(T target)
        {
            if (target != null) _entries.Remove(target);
        }

        public void Clear()
        {
            _entries.Clear();
            _queue.Clear();
            _burstsThisFrame = 0;
        }

        void Add(T target, float now, int marks, bool burstOnHit, bool canTransfer, int chainDepth)
        {
            if (target == null || marks <= 0) return;
            if (!_entries.TryGetValue(target, out var entry))
            {
                entry = new Entry();
                _entries.Add(target, entry);
            }
            if (entry.Queued || now < entry.LockedUntil) return;

            Decay(entry, now);
            entry.Marks = Math.Min(PerkEffects.PurifyThreshold, entry.Marks + marks);
            entry.NextDecay = now + PerkEffects.PurifyDecaySeconds;
            if (entry.Marks >= PerkEffects.PurifyThreshold || burstOnHit)
                Enqueue(target, entry, canTransfer, 0, chainDepth);
        }

        void Enqueue(T target, Entry entry, bool canTransfer, int gauge, int chainDepth = 0)
        {
            entry.Queued = true;
            entry.CanTransfer = canTransfer;
            entry.ChainDepth = chainDepth;
            entry.Gauge = gauge;
            _queue.Enqueue((target, entry));
        }

        static void Decay(Entry entry, float now)
        {
            while (!entry.Queued && entry.Marks > 0 && now >= entry.NextDecay)
            {
                entry.Marks--;
                entry.NextDecay += PerkEffects.PurifyDecaySeconds;
            }
        }
    }

    /// <summary>極みの浄化の波の間隔を管理し、範囲内の対象から剥がす力を選ぶ。</summary>
    public sealed class PurifyMasteryState
    {
        float _nextAt = float.NegativeInfinity;

        public bool TryWave<T>(bool mastery, float now, IEnumerable<T> nearby, Func<T, PurifyRedPower> powersOf,
                               List<(T Target, PurifyRedPower Powers, float Seconds)> result, out float healRatio)
        {
            result.Clear();
            healRatio = 0f;
            if (!mastery || now < _nextAt) return false;

            _nextAt = now + PerkEffects.PurifyWaveCooldown;
            healRatio = PerkEffects.PurifyWaveHeal;
            foreach (var target in nearby)
            {
                var powers = powersOf(target);
                if (powers != PurifyRedPower.None) result.Add((target, powers, PerkEffects.PurifyStripSeconds));
            }
            return true;
        }

        public void Clear() => _nextAt = float.NegativeInfinity;
    }
}

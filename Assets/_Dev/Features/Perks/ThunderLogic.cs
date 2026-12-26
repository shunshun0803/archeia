using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 雷（Thunder）ビルドの「決まり」だけを持つ純粋クラス群（PlayerPresenter.Thunder が当たり・ダメージ・見た目へ結びつける）。
    ///
    /// 【なぜ分けるか】氷（FrostLogic）・灯の精（WispLogic）と同じ方針：時間と数の決まりを EditMode テストで固めておき、
    /// Presenter 側は「それを実際の敵・ダメージにする」だけにする。
    ///
    /// 流れ（Docs/Perks.md §2 雷）：
    ///   □ の通常攻撃が当たるたびに敵へ「帯電」を足す（+20）。帯電が 100 に届くとその敵へ落雷（14 ダメージ）。
    ///   落雷は近くの帯電している敵（5m 以内・最大 3 体）へ連鎖し、連鎖した敵も落雷を受けて帯電が空になる。
    ///   落雷を受けた敵は短い間（0.6 秒）帯電しない（同じ敵へ雷が連発して消えないように）。何もしないと帯電は自然に抜ける。
    /// </summary>
    public static class ThunderRules
    {
        // 【ボルト L2】技 1 回の落雷の上限（体）。同じ敵には 1 回。
        public const int SkillTargets = 1;
        public const int SkillMasteryTargets = 2;
        /// <summary>帯電の満タン（これに届くと落雷）。</summary>
        public const float Threshold = 100f;
        /// <summary>□ の通常攻撃が 1 回当たるたびに足す帯電。</summary>
        public const float HitCharge = 20f;
        /// <summary>特殊攻撃「雷突き」の当たりが足す帯電（大きい）。</summary>
        public const float SpecialCharge = 60f;
        /// <summary>強化特殊攻撃「雷鳴の円」の落雷が当たった敵へ足す帯電。</summary>
        public const float RainCharge = 40f;
        /// <summary>極みの大落雷が当たった敵へ足す帯電。</summary>
        public const float MasteryCharge = 50f;

        /// <summary>落雷 1 本の基本ダメージ（雷の勢い・見切りの雷などの倍率が掛かる前。天空基準の殲滅力へ 14 -> 24）。</summary>
        public const float BoltDamage = 24f;
        /// <summary>連鎖の基本の届く距離(m)と本数。</summary>
        public const float ChainRange = 7f;
        public const int ChainMax = 5;

        /// <summary>落雷を受けた敵が、また帯電し始めるまでの秒数。</summary>
        public const float EnemyCooldown = 0.6f;
        /// <summary>最後に帯電してからこの秒数たつと抜け始める／抜ける速さ（毎秒）。</summary>
        public const float DecayDelay = 3.5f;
        public const float DecayPerSecond = 30f;

        // ---- 強化 6 雷の連なり（据え置き。数値は PerkEffects.LightningStrikes）。以下は雷ビルドの新しい強化。

        /// <summary>162 帯電しやすい：帯電の足し量の倍率（段階 1 = 1.5 倍、段階 2 = 2 倍）。</summary>
        public static float GainScale(int lv) => lv >= 2 ? 2f : lv == 1 ? 1.5f : 1f;

        /// <summary>163 連鎖の広がり：連鎖の届く距離（段階 1 から 9.5m）。</summary>
        public static float ChainRangeFor(int lv) => lv >= 1 ? 9.5f : ChainRange;

        /// <summary>163 連鎖の広がり：連鎖の本数（段階 2 で +2＝7 体）。</summary>
        public static int ChainMaxFor(int lv) => lv >= 2 ? ChainMax + 2 : ChainMax;

        /// <summary>
        /// 164 雷の勢い：落雷のダメージが「今のヒット数」で増える（100 ヒットで段階 1 は +50%、段階 2 は +100%。100 で頭打ち）。
        /// </summary>
        public static float MomentumScale(int lv, int hitCount)
        {
            if (lv <= 0) return 1f;
            float k = Mathf.Clamp01(hitCount / 100f);
            return 1f + k * (lv >= 2 ? 1.0f : 0.5f);
        }

        /// <summary>165 見切りの雷：すり抜けの後に「必ず落雷する」振りの数（段階 1 = 1 振り、段階 2 = 2 振り）。</summary>
        public static int ForesightSwings(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;
        /// <summary>見切りの雷の有効期間（すり抜けてからこの秒数のうちに振る）。</summary>
        public const float ForesightWindowSeconds = 4f;

        // ---- 極み（雷 4 枚以上）：□ の 4 段目の締めで大落雷（天空基準の広範囲・高回転へ強化）
        public const float MasteryRadius = 9f;
        public const float MasteryDamage = 68f;
        public const float MasteryCooldown = 3.5f;

        // ---- 特殊攻撃「雷鳴の円」（強化特殊攻撃）：落雷の雨（9 本・広範囲スプラッシュ）
        public const int RainBolts = 9;
        public const float RainFirstDelay = 0.2f;
        public const float RainInterval = 0.14f;
        public const float RainRadius = 8.5f;
        public const float RainSplash = 3.5f;      // 落雷 1 本が当たる半径
    }

    /// <summary>
    /// 敵ごとの帯電の表（Presenter が 1 つ持つ）。キーは当たった相手（IHittable など）。
    /// 足す → 100 に届いたら「落雷を出してよい」と返す。落雷を出したら <see cref="Discharge"/> で空にして短い冷却に入れる。
    /// 帯電は最後に足されてから <see cref="ThunderRules.DecayDelay"/> 秒後から自然に抜け、空になったら表から消す（プールで使い回す敵へ持ち越さない）。
    /// 連鎖の相手探しも、表に残っている「帯電している敵」から選ぶ（位置は最後に当たった点）。
    /// </summary>
    public sealed class ThunderField<T> where T : class
    {
        sealed class Entry
        {
            public float Charge;
            public float LastGain;
            public float CooldownUntil;
            public Vector3 Position;
        }

        readonly Dictionary<T, Entry> _map = new Dictionary<T, Entry>();
        readonly List<T> _scratch = new List<T>();

        public int Count => _map.Count;

        /// <summary>帯電の量（無ければ 0）。</summary>
        public float ChargeOf(T t) => t != null && _map.TryGetValue(t, out var e) ? e.Charge : 0f;

        /// <summary>落雷の冷却中か。</summary>
        public bool InCooldown(T t, float now) => t != null && _map.TryGetValue(t, out var e) && now < e.CooldownUntil;

        /// <summary>最後に当たった点（連鎖の距離の基準。表に無ければ false）。</summary>
        public bool TryGetPosition(T t, out Vector3 pos)
        {
            if (t != null && _map.TryGetValue(t, out var e)) { pos = e.Position; return true; }
            pos = Vector3.zero;
            return false;
        }

        /// <summary>
        /// 帯電を足す。冷却中は足さない（false）。足した結果が満タン（100 以上）なら true＝落雷を出す。
        /// 満タンのまま残ることはない（呼び出し側が true を受けたら Discharge する）。
        /// </summary>
        public bool Add(T t, float amount, Vector3 position, float now)
        {
            if (t == null || amount <= 0f) return false;
            if (!_map.TryGetValue(t, out var e)) { e = new Entry(); _map[t] = e; }
            e.Position = position;
            if (now < e.CooldownUntil) return false;
            e.Charge = Mathf.Min(ThunderRules.Threshold, e.Charge + amount);
            e.LastGain = now;
            return e.Charge >= ThunderRules.Threshold;
        }

        /// <summary>帯電を空にして、短い冷却に入れる（落雷を受けた敵。連鎖で受けた敵も同じ）。</summary>
        public void Discharge(T t, float now)
        {
            if (t == null) return;
            if (!_map.TryGetValue(t, out var e)) { e = new Entry(); _map[t] = e; }
            e.Charge = 0f;
            e.CooldownUntil = now + ThunderRules.EnemyCooldown;
        }

        /// <summary>時間経過：帯電を抜き、空で冷却も終わった敵を表から消す（消した敵を removed に入れる。null 可）。</summary>
        public void Tick(float now, float dt, List<T> removed = null)
        {
            if (_map.Count == 0) return;
            _scratch.Clear();
            foreach (var kv in _map)
            {
                var e = kv.Value;
                if (e.Charge > 0f && now - e.LastGain > ThunderRules.DecayDelay)
                    e.Charge = Mathf.Max(0f, e.Charge - ThunderRules.DecayPerSecond * dt);
                if (e.Charge <= 0f && now >= e.CooldownUntil) _scratch.Add(kv.Key);
            }
            foreach (var k in _scratch) { _map.Remove(k); removed?.Add(k); }
        }

        /// <summary>
        /// 連鎖の相手を選ぶ：origin 以外で帯電が 1 以上の敵のうち、origin の位置から range 以内（水平＋高さの 3D 距離）を近い順に max 体まで。
        /// alive が false を返す敵（倒れた敵）は選ばない（null なら全員生きている扱い）。
        /// </summary>
        public int PickChain(T origin, Vector3 originPos, float range, int max, List<T> result, Func<T, bool> alive = null)
        {
            result.Clear();
            if (max <= 0) return 0;
            var picks = new List<KeyValuePair<float, T>>();
            float r2 = range * range;
            foreach (var kv in _map)
            {
                if (ReferenceEquals(kv.Key, origin)) continue;
                var e = kv.Value;
                if (e.Charge < 1f) continue;
                if (alive != null && !alive(kv.Key)) continue;
                float d2 = (e.Position - originPos).sqrMagnitude;
                if (d2 <= r2) picks.Add(new KeyValuePair<float, T>(d2, kv.Key));
            }
            picks.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < picks.Count && i < max; i++) result.Add(picks[i].Value);
            return result.Count;
        }

        public void Clear() => _map.Clear();
    }

    /// <summary>
    /// 見切りの雷（165）：攻撃をすり抜けた後の「最初の N 振りは当たれば必ず落雷」の状態。
    /// すり抜けで <see cref="Arm"/>、振り（SwingId）ごとに <see cref="Covers"/> を聞く。同じ振りの全員の当たりに効き、新しい振りで残りを 1 減らす。
    /// </summary>
    public sealed class ThunderForesight
    {
        int _remaining;
        float _until;
        int _activeSwing = int.MinValue;

        public int Remaining => _remaining;

        /// <summary>すり抜けた：swings 振り分を武装する（0 以下なら何もしない）。</summary>
        public void Arm(int swings, float now)
        {
            if (swings <= 0) return;
            _remaining = swings;
            _until = now + ThunderRules.ForesightWindowSeconds;
            _activeSwing = int.MinValue;
        }

        /// <summary>この振りの当たりは「必ず落雷」か。新しい振りが来たら残りを 1 つ使う。</summary>
        public bool Covers(int swingId, float now)
        {
            if (now >= _until) { _remaining = 0; _activeSwing = int.MinValue; return false; }
            if (swingId == _activeSwing) return true;
            if (_remaining <= 0) return false;
            _remaining--;
            _activeSwing = swingId;
            return true;
        }

        public void Reset() { _remaining = 0; _until = 0f; _activeSwing = int.MinValue; }
    }

    /// <summary>極みの大落雷の冷却（6 秒に 1 回。実時間でなくゲーム時間 Time.time を渡す）。</summary>
    public sealed class ThunderMasteryState
    {
        float _readyAt;

        /// <summary>使えれば true にして冷却を始める。</summary>
        public bool TryUse(float now)
        {
            if (now < _readyAt) return false;
            _readyAt = now + ThunderRules.MasteryCooldown;
            return true;
        }

        public bool Ready(float now) => now >= _readyAt;
        public void Reset() => _readyAt = 0f;
    }

    /// <summary>
    /// 雷鳴の円の「落雷の雨」の時刻表。Begin から <see cref="ThunderRules.RainFirstDelay"/> 秒後に 1 本目、
    /// 以後 <see cref="ThunderRules.RainInterval"/> 秒おきに計 6 本。Tick(now) は「前回から今までに降る時刻が来た本数」を返す（1 フレームで複数でも取りこぼさない）。
    /// </summary>
    public sealed class ThunderRain
    {
        float _start;
        int _fired = ThunderRules.RainBolts; // 動いていない状態

        public bool Active => _fired < ThunderRules.RainBolts;
        public int Fired => _fired;

        public void Begin(float now)
        {
            _start = now;
            _fired = 0;
        }

        public int Tick(float now)
        {
            if (!Active) return 0;
            int due = 0;
            while (_fired < ThunderRules.RainBolts && now >= _start + ThunderRules.RainFirstDelay + ThunderRules.RainInterval * _fired)
            {
                _fired++;
                due++;
            }
            return due;
        }

        public void Cancel() => _fired = ThunderRules.RainBolts;
    }
}

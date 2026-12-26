using System.Collections.Generic;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 氷（Frost）ビルドの「冷え → 凍結 → 砕け」の決まりを持つ純粋 C# の部品群（テスト `FrostTests`）。
    ///
    /// 【なぜ純粋クラスに分けるか】氷は「何がいつ凍り、いつ解け、砕けが何個・何秒おきに続くか」という時間と数の決まりが中心。
    /// Unity の物理・描画から切り離しておくと、テストで秒数・上限をそのまま確かめられる（AfterglowLogic と同じ方針）。
    /// 当たりの実行（周りを集めてダメージ）は PlayerPresenter.Frost.cs、雑魚の見た目・停止は GruntHordePresenter、
    /// 氷の見た目は BuildVisualsPresenter がここの結果を読むだけ。時刻は呼び出し側が渡す（Time.time）＝テストでは好きな値を入れられる。
    /// 相手は型引数 T（実際は IFrostable。テストは int 等）で区別する＝プールで使い回される雑魚でも「その相手」の状態を持てる。
    /// </summary>

    /// <summary>
    /// 冷えと凍結の状態表（相手ごと）。
    ///  ・冷え：当たるたびに溜まる。100 で凍る。最後に冷えを足してから <see cref="DecayDelaySeconds"/> 秒たつと毎秒 <see cref="DecayPerSecond"/> ずつ抜ける。
    ///  ・凍結：<see cref="FreezeSeconds"/> 秒（永久凍土で 4 秒）。凍っている間は冷えを足さない（ダメージは 1.3 倍）。時間が来たら解けて冷え 0 に戻る。
    /// 凍らせてよいか（吹き飛び中など）は呼び出し側が決める：冷えが届いたら <see cref="AddChill"/> が true を返すので、
    /// 凍らせられるなら <see cref="Freeze"/>、無理なら <see cref="Hold"/>（冷えを 100 未満へ戻して次の当たりを待つ）。
    /// </summary>
    public sealed class FrostField<T> where T : class
    {
        public const float ChillToFreeze = 100f;
        public const float DecayDelaySeconds = 2f;
        public const float DecayPerSecond = 20f;
        public const float FrozenDamageScale = 1.3f;

        struct Entry
        {
            public float Chill;
            public float LastAddAt;
            public bool Frozen;
            public float FrozenUntil;
        }

        readonly Dictionary<T, Entry> _map = new Dictionary<T, Entry>();
        readonly List<T> _scratch = new List<T>();

        /// <summary>凍る時間(秒)。永久凍土で 2.5 → 4。新しく凍る相手から効く（凍っている最中の相手は変えない）。</summary>
        public float FreezeSeconds { get; set; } = 2.5f;

        public int Count => _map.Count;

        public bool IsFrozen(T key) => key != null && _map.TryGetValue(key, out var e) && e.Frozen;

        public float ChillOf(T key) => key != null && _map.TryGetValue(key, out var e) ? e.Chill : 0f;

        /// <summary>凍っている相手には与えるダメージが 1.3 倍。</summary>
        public float DamageMultiplier(T key) => IsFrozen(key) ? FrozenDamageScale : 1f;

        /// <summary>
        /// 冷えを足す。凍結中の相手には足さない。戻り値＝「今回の加算で凍る値（100）に届いた」＝呼び出し側が凍らせるか決める。
        /// </summary>
        public bool AddChill(T key, float amount, float now)
        {
            if (key == null || amount <= 0f) return false;
            _map.TryGetValue(key, out var e);
            if (e.Frozen) return false;
            e.Chill = System.Math.Min(ChillToFreeze, e.Chill + amount);
            e.LastAddAt = now;
            _map[key] = e;
            return e.Chill >= ChillToFreeze;
        }

        /// <summary>凍らせる（冷えを 100 に固定して FreezeSeconds 秒）。すでに凍っていれば何もしない。</summary>
        public bool Freeze(T key, float now, float minimumSeconds = 0f)
        {
            if (key == null) return false;
            _map.TryGetValue(key, out var e);
            if (e.Frozen) return false;
            e.Frozen = true;
            e.Chill = ChillToFreeze;
            e.LastAddAt = now;
            e.FrozenUntil = now + System.Math.Max(FreezeSeconds, minimumSeconds);
            _map[key] = e;
            return true;
        }

        /// <summary>凍らせられなかった（空中など）：冷えを 100 未満に戻し、次の当たりでもう一度試す。</summary>
        public void Hold(T key)
        {
            if (key == null || !_map.TryGetValue(key, out var e) || e.Frozen) return;
            e.Chill = ChillToFreeze - 10f;
            _map[key] = e;
        }

        public void Remove(T key)
        {
            if (key != null) _map.Remove(key);
        }

        public void Clear() => _map.Clear();

        /// <summary>
        /// 倒された・消された相手の「冷え」（凍っていない分）を捨てる。雑魚はプールで使い回されるので、
        /// 倒れた個体の冷えが次に出てくる別の雑魚へ残らないように。凍結中の相手は消さない（砕けの検出は呼び出し側が先に済ませる）。
        /// </summary>
        public void PruneDead(System.Func<T, bool> isDead)
        {
            _scratch.Clear();
            foreach (var kv in _map) if (!kv.Value.Frozen && isDead(kv.Key)) _scratch.Add(kv.Key);
            for (int i = 0; i < _scratch.Count; i++) _map.Remove(_scratch[i]);
        }

        /// <summary>凍っている相手を入れ物へ集める（入れ物は呼び出し側のもの＝GC を出さない）。</summary>
        public void CopyFrozen(List<T> into)
        {
            into.Clear();
            foreach (var kv in _map) if (kv.Value.Frozen) into.Add(kv.Key);
        }

        /// <summary>
        /// 毎フレーム：冷えの自然な減り（最後に足してから 2 秒後に毎秒 20）と、凍結の終わり。
        /// 解けた相手を <paramref name="thawed"/> に入れる（見た目・雑魚の行動を戻すため）。
        /// </summary>
        public void Tick(float now, float dt, List<T> thawed)
        {
            thawed?.Clear();
            _scratch.Clear();
            List<T> keys = _scratch;
            foreach (var kv in _map) keys.Add(kv.Key);
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                var e = _map[k];
                if (e.Frozen)
                {
                    if (now >= e.FrozenUntil) { _map.Remove(k); thawed?.Add(k); }
                    continue;
                }
                if (now - e.LastAddAt < DecayDelaySeconds) continue;
                e.Chill -= DecayPerSecond * dt;
                if (e.Chill <= 0f) _map.Remove(k); else _map[k] = e;
            }
        }
    }

    /// <summary>
    /// 砕けの順番待ち（極みの連鎖用）。砕けを一度に全部出さず、0.05 秒ずつずらして「連鎖している」と見えるようにし、
    /// 0.5 秒の間に出せる数を 12 までに抑える（暴走して重くならないため）。
    /// 極みが無い時は <see cref="Stagger"/> を 0 にして即座に出す（1 回の砕けだけ。上限は同じ）。
    /// </summary>
    public sealed class ShatterQueue<TPayload>
    {
        public const float WindowSeconds = 0.5f;
        public const int CapPerWindow = 12;
        public const float MasteryStaggerSeconds = 0.05f;

        readonly Queue<TPayload> _queue = new Queue<TPayload>();
        readonly Queue<float> _recent = new Queue<float>();
        float _nextAllowed = float.NegativeInfinity;

        /// <summary>砕けと砕けの最低の間隔(秒)。極みで 0.05、無ければ 0。</summary>
        public float Stagger { get; set; }

        public int Pending => _queue.Count;

        public void Enqueue(TPayload item) => _queue.Enqueue(item);

        public void Clear() { _queue.Clear(); _recent.Clear(); _nextAllowed = float.NegativeInfinity; }

        /// <summary>今出してよい砕けがあれば 1 つ取り出す（なければ false）。同じ時刻に何度呼んでもよい。</summary>
        public bool TryDequeue(float now, out TPayload item)
        {
            item = default;
            if (_queue.Count == 0 || now < _nextAllowed) return false;
            while (_recent.Count > 0 && now - _recent.Peek() >= WindowSeconds) _recent.Dequeue();
            if (_recent.Count >= CapPerWindow) return false;
            item = _queue.Dequeue();
            _recent.Enqueue(now);
            _nextAllowed = now + Stagger;
            return true;
        }
    }
}

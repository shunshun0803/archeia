using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// プレイヤーの「今この瞬間」の行動 1 フレーム分（PlayerActivityTracker が PlayerModel から集めて渡す）。
    /// </summary>
    public readonly struct PlayerActivitySample
    {
        public readonly bool IsHealing;   // 灯火の雫を飲んでいる
        public readonly bool IsGuarding;  // ガードを構えている
        public readonly bool IsAttacking; // 地上・空中の攻撃、スキル、派生、無双乱舞のどれかを振っている
        public readonly bool IsEvading;   // 回避中
        public readonly bool IsAirborne;  // 跳んでいる・落ちている
        public readonly bool IsDead;
        public readonly float HpRatio;    // 0..1

        public PlayerActivitySample(bool isHealing, bool isGuarding, bool isAttacking, bool isEvading, bool isAirborne,
                                    bool isDead, float hpRatio)
        {
            IsHealing = isHealing;
            IsGuarding = isGuarding;
            IsAttacking = isAttacking;
            IsEvading = isEvading;
            IsAirborne = isAirborne;
            IsDead = isDead;
            HpRatio = hpRatio;
        }
    }

    /// <summary>
    /// ボスが「プレイヤーを読む」ための要約（時間の長さ・回数を含む）。<see cref="PlayerActivity.Read"/> で受け取る。
    /// 「今飲んでいるか」だけでなく「何秒飲み続けているか」まで持つのは、見てすぐ反応すると人間離れして理不尽に見えるため
    /// （AAA のボスも 0.2〜0.4 秒ほどの反応の遅れを入れている）。
    /// </summary>
    public readonly struct PlayerRead
    {
        public readonly bool Known;              // 一度でも書かれたか（テストや PlayerActivity の無い場面では false）
        public readonly bool IsHealing;
        public readonly float HealingSeconds;    // 飲み始めてからの秒数（飲んでいなければ 0）
        public readonly int HealSerial;          // 飲み始めるたびに増える番号（1 回の回復を 1 回だけ咎めるため）
        public readonly bool IsGuarding;
        public readonly float GuardHeldSeconds;  // ガードを構え続けている秒数
        public readonly bool IsAttacking;
        public readonly float AttackingSeconds;  // 攻撃を振り続けている秒数（コンボ・スキルを途切れず続けた長さ）
        public readonly float SinceAttackEnded;  // 最後の攻撃が終わってからの秒数（振り終わりの硬直を突くため）
        public readonly int RecentEvades;        // 直近 EvadeWindow 秒の回避の回数
        public readonly bool IsAirborne;
        public readonly bool IsDead;
        public readonly float HpRatio;

        public PlayerRead(bool known, bool isHealing, float healingSeconds, int healSerial, bool isGuarding, float guardHeldSeconds,
                          bool isAttacking, float attackingSeconds, float sinceAttackEnded, int recentEvades, bool isAirborne,
                          bool isDead, float hpRatio)
        {
            Known = known;
            IsHealing = isHealing;
            HealingSeconds = healingSeconds;
            HealSerial = healSerial;
            IsGuarding = isGuarding;
            GuardHeldSeconds = guardHeldSeconds;
            IsAttacking = isAttacking;
            AttackingSeconds = attackingSeconds;
            SinceAttackEnded = sinceAttackEnded;
            RecentEvades = recentEvades;
            IsAirborne = isAirborne;
            IsDead = isDead;
            HpRatio = hpRatio;
        }
    }

    /// <summary>
    /// プレイヤーの行動の記録（純粋 C#・テスト `BossBrainTests`）。PlayerControllerScope に Singleton で登録し、
    /// 子スコープのボス（BossPresenter）が読む。
    ///
    /// 【なぜ PlayerModel を直接渡さないか】PlayerModel は親スコープの Scoped なので、子スコープのボスへはそのまま渡らない
    /// （CLAUDE.md の DI の注意）。それに、ボスが知りたいのは「何秒ガードしているか」「直近に何回避けたか」という
    /// 時間で積み上げた量で、毎フレームの真偽だけでは分からない。ここで積み上げておけば、どのボスの頭脳でも同じ読み方ができる。
    /// </summary>
    public sealed class PlayerActivity
    {
        /// <summary>「直近の回避」を数える秒数。</summary>
        public const float EvadeWindow = 3f;

        float _clock;
        bool _known;
        PlayerActivitySample _last;
        float _healing, _guard, _attacking;
        float _sinceAttackEnded = 99f;
        int _healSerial;
        // 回避の始まった時刻（輪のように使い回す。3 秒に 8 回以上は避けないので 8 枠で足りる）。
        readonly float[] _evadeTimes = new float[8];
        int _evadeHead;

        /// <summary>1 フレーム分を書く（PlayerActivityTracker が毎フレーム呼ぶ）。</summary>
        public void Update(in PlayerActivitySample s, float deltaTime)
        {
            _clock += deltaTime;
            // 始まった瞬間（false → true）を拾う。
            if (s.IsHealing && !_last.IsHealing) _healSerial++;
            if (s.IsEvading && !_last.IsEvading)
            {
                _evadeTimes[_evadeHead] = _clock;
                _evadeHead = (_evadeHead + 1) % _evadeTimes.Length;
            }
            // 続いている長さ（途切れたら 0 から）。
            _healing = s.IsHealing ? _healing + deltaTime : 0f;
            _guard = s.IsGuarding ? _guard + deltaTime : 0f;
            _attacking = s.IsAttacking ? _attacking + deltaTime : 0f;
            _sinceAttackEnded = s.IsAttacking ? 0f : _sinceAttackEnded + deltaTime;
            _last = s;
            _known = true;
        }

        /// <summary>今の要約。</summary>
        public PlayerRead Read
        {
            get
            {
                int evades = 0;
                foreach (float t in _evadeTimes)
                    if (t > 0f && _clock - t <= EvadeWindow) evades++;
                return new PlayerRead(_known, _last.IsHealing, _healing, _healSerial, _last.IsGuarding, _guard,
                                      _last.IsAttacking, _attacking, _sinceAttackEnded, evades, _last.IsAirborne,
                                      _last.IsDead, _last.HpRatio);
            }
        }
    }
}

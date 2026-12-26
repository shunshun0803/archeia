using System;
using R3;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// プレイヤーの被弾まわりのチューニング値。PlayerView に [SerializeField] で持たせる。
    /// </summary>
    [Serializable]
    public struct PlayerDamageSettings
    {
        [Tooltip("最大 HP")]
        public float MaxHp;

        [Range(0f, 1f)]
        [Tooltip("被弾クリップ（SS_Hit_L/R, 1.47 秒）のこの進捗で操作を返す。小さいほど早く動ける（ソウルライクは 0.3〜0.5 秒の硬直が目安）")]
        public float HitEndPointNormalized;

        [Tooltip("安全弁: 被弾ステートの進捗が取れない誤設定でも、この秒数で必ず操作を返す")]
        public float MaxHitSeconds;

        [Tooltip("回避の無敵時間（回避クリップの進捗 x=開始, y=終了）。この間に来た攻撃はすり抜ける")]
        public Vector2 EvadeInvulnerableWindow;

        [Range(0f, 180f)]
        [Tooltip("ガードで受けられる正面の半角(度)。70 なら正面 140° の扇。背後からの攻撃は盾で受けられない")]
        public float GuardHalfAngleDeg;

        [Range(0f, 1f)]
        [Tooltip("ガード成功時にカットするダメージの割合。0.8 なら 8 割カット（2 割は削れる＝ガードし続けるのも危ない）")]
        public float GuardDamageReduction;

        [Tooltip("死亡してから復活するまでの秒数（サンドボックス用。0 以下なら復活しない）")]
        public float RespawnSeconds;

        [Header("ひるみ")]
        [Tooltip("この威力未満の一撃ではひるまない（ダメージと被弾の演出だけ）。雑魚の剣(3)・光弾(5)では止まらず、隊長(10)・ボスではひるむ。0 なら全部ひるむ")]
        public float FlinchDamageThreshold;

        [Tooltip("一度ひるんだら、この秒数はひるまない（囲まれて連続でひるみ続けるハメを防ぐ）")]
        public float FlinchImmuneSeconds;

        public static PlayerDamageSettings Default => new PlayerDamageSettings
        {
            MaxHp = 100f,
            HitEndPointNormalized = 0.35f,               // 1.47 秒 × 0.35 ≒ 0.5 秒の硬直
            MaxHitSeconds = 2f,
            EvadeInvulnerableWindow = new Vector2(0f, 0.6f),    // ブリンク全体（回避の終了進捗 EndPointNormalized=0.6 まで）。移動中に当たると理不尽に感じるため
            GuardHalfAngleDeg = 70f,
            GuardDamageReduction = 0.6f, // 2026-11-15 試遊「ガードが強い」：8 割カット → 6 割カット（4 割は削れる）
            RespawnSeconds = 3f,
            FlinchDamageThreshold = 8f,  // 無双：雑魚の軽い攻撃では止まらない（2026-09-30「ひるみすぎ」への対応）
            FlinchImmuneSeconds = 1.2f,
        };
    }

    /// <summary>被弾判定の結果。</summary>
    public enum PlayerHitOutcome
    {
        /// <summary>死亡中なので無視（何も起きない）。</summary>
        Ignored,

        /// <summary>回避の無敵時間ですり抜けた（ダメージ無し）。</summary>
        Dodged,

        /// <summary>盾で受けた（ダメージ軽減・のけぞり無し）。</summary>
        Blocked,

        /// <summary>パリィ成功（ガードを押した直後に正面から近接攻撃）：ダメージなし、攻撃者が崩れる。</summary>
        Parried,

        /// <summary>まともに食らった（ダメージ＋被弾リアクション）。</summary>
        Hit,
    }

    /// <summary>
    /// 「この攻撃をどう扱うか」を決める純粋関数。優先順は 死亡中 → 回避の無敵 → ガード → 被弾。
    /// Unity の物理やアニメには触らないので EditMode テストで全パターンを検証できる。
    /// </summary>
    public static class PlayerDamageResolver
    {
        /// <summary>
        /// 被弾でひるむ（のけぞって操作が止まる）か。威力が FlinchDamageThreshold 未満ならひるまない、
        /// 前にひるんでから FlinchImmuneSeconds 経っていなければひるまない（連続ひるみのハメ防止）。
        /// </summary>
        public static bool ShouldFlinch(float damage, float secondsSinceLastFlinch, in PlayerDamageSettings s)
        {
            if (damage < s.FlinchDamageThreshold) return false;
            return secondsSinceLastFlinch >= s.FlinchImmuneSeconds;
        }

        /// <summary>
        /// ガードで受けた時の「受けよろめき」（2026-11-15 試遊「ガードが強い」）：威力がひるみのしきい値以上（隊長・ボスの重い一撃）なら、
        /// 盾で受けても短くよろめく（軽いのけぞり。ダメージは別に 4 割入る）。ひるみ直後の免疫時間は共通（連続でよろめき続けない）。
        /// 判定は <see cref="ShouldFlinch"/> と同じ＝ガードしても重い一撃では動けなくなる。
        /// </summary>
        public static bool ShouldBlockStagger(float damage, float secondsSinceLastFlinch, in PlayerDamageSettings s)
            => ShouldFlinch(damage, secondsSinceLastFlinch, s);

        public static PlayerHitOutcome Resolve(
            bool isDead,
            bool isInvulnerable,
            bool isGuarding,
            Vector3 playerPosition,
            Vector3 playerForward,
            Vector3 attackerPosition,
            in PlayerDamageSettings s)
            => Resolve(isDead, isInvulnerable, isGuarding, false, false, playerPosition, playerForward, attackerPosition, s);

        /// <summary>
        /// パリィ込みの判定。パリィは「ガードを押した直後の受付時間中」かつ「弾ける攻撃（近接）」かつ「正面から」の時だけ成功し、
        /// 無敵（回避）の次に優先する（ガードより先＝受付中は受け止めるのではなく弾く）。
        /// </summary>
        public static PlayerHitOutcome Resolve(
            bool isDead,
            bool isInvulnerable,
            bool isGuarding,
            bool isParryWindow,
            bool parryable,
            Vector3 playerPosition,
            Vector3 playerForward,
            Vector3 attackerPosition,
            in PlayerDamageSettings s)
        {
            if (isDead) return PlayerHitOutcome.Ignored;
            if (isInvulnerable) return PlayerHitOutcome.Dodged;
            // パリィ受付中は全方位 360° 成立させる（巨大聖骸の尻尾・爪など本体中心と攻撃部位がズレる攻撃でもタイミング通りなら確実に弾ける）。
            if (isParryWindow && parryable)
            {
                return PlayerHitOutcome.Parried;
            }
            // ガードは「構えている」かつ「攻撃が正面から来た」ときだけ成功する（背後や真横からは貫通）。
            if (isGuarding && HitGeometry.IsInFront(playerPosition, playerForward, attackerPosition, s.GuardHalfAngleDeg))
            {
                return PlayerHitOutcome.Blocked;
            }
            return PlayerHitOutcome.Hit;
        }
    }

    /// <summary>
    /// プレイヤーの HP と生死（純粋 C#）。
    /// 被弾リアクション（のけぞり）は PlayerModel の行動 FSM の担当で、こちらは「数値」と「死亡・復活」だけを持つ。
    /// 行動と HP を分けておくと、回復アイテムや防具（被ダメ軽減）を足すときにここだけ触ればよい。
    /// </summary>
    public sealed class PlayerHealthModel : IDisposable
    {
        /// <summary>現在 HP。</summary>
        public ReadOnlyReactiveProperty<float> Hp => _hp;

        /// <summary>死亡中か。</summary>
        public ReadOnlyReactiveProperty<bool> IsDead => _isDead;

        readonly ReactiveProperty<float> _hp = new(0f);
        readonly ReactiveProperty<bool> _isDead = new(false);
        float _deadTimer;

        /// <summary>HP を満タンにして生き返らせる。初期化と復活で使う。</summary>
        public void Reset(in PlayerDamageSettings s)
        {
            _hp.Value = s.MaxHp;
            _deadTimer = 0f;
            _isDead.Value = false;
        }

        /// <summary>回復する（死亡中は何もしない）。最大 HP を超えない。</summary>
        public void Heal(float amount, in PlayerDamageSettings s)
        {
            if (_isDead.Value || amount <= 0f) return;
            _hp.Value = Mathf.Min(s.MaxHp, _hp.Value + amount);
        }

        /// <summary>
        /// HP を払う（狂戦士のブラッドラッシュのコスト・デバッグ）。ダメージではないので耐える強化・死亡判定は走らない。
        /// 【なぜ床があるか】自分の技のコストで死なないよう、HP が floor 未満にはならない（既に floor 以下なら何も払わない）。
        /// 実際に減った量を返す（死亡中は 0）。
        /// </summary>
        public float Spend(float amount, float floor = 1f)
        {
            if (_isDead.Value || amount <= 0f) return 0f;
            float before = _hp.Value;
            float after = Mathf.Max(Mathf.Min(before, floor), before - amount);
            _hp.Value = after;
            return before - after;
        }

        /// <summary>
        /// 倒れる一撃を耐えられるか聞く口（強化「しぶとさ」。PlayerPresenter が PerkModel.TryConsumeEndure を入れる）。
        /// true を返したら HP 1 で生き残る。null なら何もしない＝今まで通り。
        /// </summary>
        public Func<bool> EndureCheck;

        /// <summary>
        /// 倒れる時の最後の口（金の祝福「フェニックス」。LifeFlamePresenter が PerkModel.TryConsumeRebirth を入れる）。
        /// しぶとさと違い、時間で燃え尽きた時（SetFromFlame）にも効く。true なら HP 1 で残し LastChanceSerial を増やす
        /// （満タンへ戻すのは命火の Presenter＝命火と HP を一緒に満たすため）。
        /// </summary>
        public Func<bool> LastChanceCheck;

        /// <summary>最後の口で立ち上がった回数（増えたフレームに LifeFlamePresenter が命火を満たす）。</summary>
        public int LastChanceSerial { get; private set; }

        bool TryLastChance()
        {
            if (LastChanceCheck == null || !LastChanceCheck()) return false;
            _hp.Value = 1f;
            LastChanceSerial++;
            return true;
        }

        /// <summary>耐えた回数（増えたフレームに Presenter が「耐えた瞬間」の演出・無敵を出す）。</summary>
        public int EndureSerial { get; private set; }

        /// <summary>
        /// 受けるダメージに掛ける倍率（既定 1）。命火（無双の第 1 章）では LifeFlamePresenter が【被弾の削り倍率】0.35 を入れる：
        /// HP が「時間で燃える命」になるので、被弾はその場の大きな削りではなく「少し削れて、燃える速さが上がる（乱れ）」にする。
        /// 【なぜここで掛けるか】被弾の入口は PlayerPresenter に 3 か所（ガード・まともに食らう・締め上げ）あり、
        /// 減らす前に掛けないと、元の量で先に死亡判定が走ってしまう（後から HP を戻しても死んだ事実は戻らない）。
        /// </summary>
        public float DamageScale = 1f;

        /// <summary>ダメージを受ける。実際に減った量を返す（死亡中は 0）。HP が 0 になったら死亡（耐える強化があれば HP 1 で残る）。</summary>
        public float TakeDamage(float amount)
        {
            if (_isDead.Value) return 0f;
            float before = _hp.Value;
            _hp.Value = Mathf.Max(0f, before - Mathf.Max(0f, amount * DamageScale));
            if (_hp.Value <= 0f && before > 1f && EndureCheck != null && EndureCheck())
            {
                _hp.Value = 1f; // 倒れる一撃を HP 1 で耐える
                EndureSerial++;
            }
            if (_hp.Value <= 0f) TryLastChance();
            if (_hp.Value <= 0f)
            {
                _isDead.Value = true;
                _deadTimer = 0f;
            }
            return before - _hp.Value;
        }

        /// <summary>
        /// HP をその値に書く（命火の書き写し専用）。上限で止め、0 になったら死亡（燃え尽き＝耐える強化は効かない。
        /// 「しぶとさ」は一撃を耐える強化で、時間で燃え尽きるのを止める物ではないため）。死亡中は何もしない。
        /// </summary>
        public void SetFromFlame(float hp, in PlayerDamageSettings s)
        {
            if (_isDead.Value) return;
            _hp.Value = Mathf.Clamp(hp, 0f, s.MaxHp);
            if (_hp.Value > 0f || TryLastChance()) return;
            _isDead.Value = true;
            _deadTimer = 0f;
        }

        /// <summary>毎フレームの時間経過（死亡中の復活タイマー）。</summary>
        public void Tick(float deltaTime, in PlayerDamageSettings s)
        {
            if (!_isDead.Value || s.RespawnSeconds <= 0f) return;
            _deadTimer += deltaTime;
            if (_deadTimer >= s.RespawnSeconds) Reset(s);
        }

        public void Dispose()
        {
            _hp.Dispose();
            _isDead.Dispose();
        }
    }
}

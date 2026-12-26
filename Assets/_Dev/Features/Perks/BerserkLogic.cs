using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 狂戦士ビルドの「数と時間の決まり」をまとめた純粋クラス群（Unity のシーンに依存しない＝EditMode テストで確かめられる）。
    ///
    /// 【なぜ純粋クラスか】HP の割合・回復の上限・時間の窓・タイムスケールの取り合いは、実機で確かめにくい割にバグると致命的
    ///   （HP が 0 になる・時間が戻らない等）。数式は PerkEffects（数値）と、ここ（状態を持つ決まり）に分け、
    ///   PlayerPresenter.Berserk は「それを実際の被弾・回復・時間にする」だけにする（灯の精の WispLogic と同じ分担）。
    /// 【内容】背水の曲線（BerserkCurve）／ブラッドラッシュの HP コスト（BerserkCost）／ラストフューリーの回復上限（FuryHealBudget）／
    ///   怒りの窓（RageState）／痛みの力（PainPower）／極みのスロー（BerserkSlowMotion）。
    /// </summary>
    public static class BerserkCurve
    {
        /// <summary>背水が効き始める HP の割合（これを切ると上がり始める）。</summary>
        public const float StartRatio = 0.5f;
        /// <summary>背水が最大になる HP の割合（以下は最大のまま）。</summary>
        public const float MaxRatio = 0.1f;
        /// <summary>最大の時の攻撃力の上がり幅（+40%）と攻撃の速さの上がり幅（+20%）。「背水の構え」が掛ける前の値。</summary>
        public const float MaxDamageBonus = 0.4f;
        public const float MaxSpeedBonus = 0.2f;

        /// <summary>
        /// HP の割合から背水の強さ（0〜1）を出す。50% 以上は 0、10% 以下は 1、間は直線。
        /// 【なぜ直線か】「減るほど強い」が体感で読みやすく、段差があると 50% を跨ぐたびに急に変わって不自然なため。
        /// </summary>
        public static float Intensity(float hpRatio)
        {
            if (hpRatio >= StartRatio) return 0f;
            if (hpRatio <= MaxRatio) return 1f;
            return (StartRatio - hpRatio) / (StartRatio - MaxRatio);
        }

        /// <summary>「背水の構え」による上がり幅の倍率：持っていなければ 1、段階 1 で 1.5、段階 2 で 2。</summary>
        public static float GainMultiplier(int stanceLevel) => stanceLevel >= 2 ? 2f : stanceLevel == 1 ? 1.5f : 1f;

        /// <summary>攻撃力の倍率（1＋40%×強さ×構えの倍率）。背水が働いていない（active=false）なら 1。</summary>
        public static float DamageScale(float hpRatio, int stanceLevel, bool active)
            => active ? 1f + MaxDamageBonus * Intensity(hpRatio) * GainMultiplier(stanceLevel) : 1f;

        /// <summary>攻撃の速さの倍率（1＋20%×強さ×構えの倍率）。背水が働いていない（active=false）なら 1。</summary>
        public static float SpeedScale(float hpRatio, int stanceLevel, bool active)
            => active ? 1f + MaxSpeedBonus * Intensity(hpRatio) * GainMultiplier(stanceLevel) : 1f;
    }

    /// <summary>ブラッドラッシュ（狂戦士の特殊攻撃）の HP コストと威力の倍率。</summary>
    public static class BerserkCost
    {
        /// <summary>払う HP の割合（最大 HP の 5%）と、ブラッドラッシュ自身の威力の倍率（背水・怒りとの乗算が過剰にならない 2.1 倍）。</summary>
        public const float BloodRushHpRatio = 0.05f;
        public const float BloodRushDamageScale = 2.1f;
        /// <summary>HP がこれ未満にはならない（自分の技で死なない）。</summary>
        public const float HpFloor = 1f;

        // 【狂戦士 L2】支払い下限は最大 HP の 1/10。支払った時の威力は倍率で指定する。
        public const int SkillMinHpDivisor = 10;
        public const float SkillDamageScale = 1.3f;
        public const float SkillMasteryDamageScale = 1.6f;

        public static float SkillPayment(float hp, float maxHp) =>
            maxHp > 0f && (double)hp * SkillMinHpDivisor >= maxHp ? Payment(hp, maxHp) : 0f;

        /// <summary>
        /// 実際に払う量。最大 HP の 5% を払うが、払った後の HP が 1 を下回らないよう「今の HP − 1」で頭打ち。
        /// 【なぜ頭打ちか】コストで死ぬ技は事故（回復の機会を奪う）になるので、HP 1 までしか削らない。HP が 1 以下なら 0。
        /// </summary>
        public static float Payment(float hp, float maxHp)
        {
            float want = Mathf.Max(0f, maxHp * BloodRushHpRatio);
            float room = Mathf.Max(0f, hp - HpFloor);
            return Mathf.Min(want, room);
        }
    }

    /// <summary>
    /// ラストフューリー（強化特殊攻撃）の回復の予算。当たった敵 1 体ごとに最大 HP の 3% を戻すが、1 回の技で合計 30% まで。
    /// 【なぜ上限か】群れの中で出すと数十ヒットして一瞬で全回復してしまい、背水（HP が低い方が強い）の遊びが消えるため。
    /// </summary>
    public sealed class FuryHealBudget
    {
        public const float PerHitRatio = 0.03f;
        public const float CapRatio = 0.30f;

        float _healed;

        /// <summary>この回の回復量（最大 HP に対する割合の合計）。</summary>
        public float HealedRatio => _healed;

        /// <summary>技が始まる時に呼ぶ（予算を満タンに戻す）。</summary>
        public void Begin() => _healed = 0f;

        /// <summary>1 体に当たった。戻す割合（0〜PerHitRatio。上限に届いたら残りだけ、届いていれば 0）を返す。</summary>
        public float OnHit()
        {
            float room = Mathf.Max(0f, CapRatio - _healed);
            float r = Mathf.Min(PerHitRatio, room);
            _healed += r;
            return r;
        }
    }

    /// <summary>「怒り」：被弾でゲージが溜まり、段階 2 は被弾の後 2 秒間 攻撃が 1.3 倍になる。時間は呼び出し側が渡す現在時刻（秒）。</summary>
    public sealed class RageState
    {
        public const float WindowSeconds = 2f;
        public const float WindowDamageScale = 1.3f;

        float _until = float.NegativeInfinity;

        /// <summary>被弾した時に溜まる特殊ゲージの量（段階 1 で 20、段階 2 で 35、持っていなければ 0）。</summary>
        public static float GaugeGain(int level) => level >= 2 ? 35f : level == 1 ? 20f : 0f;

        /// <summary>被弾した。段階 2 なら窓を開き直す（連続で被弾すれば延びる）。</summary>
        public void OnDamaged(int level, float now)
        {
            if (level >= 2) _until = now + WindowSeconds;
        }

        public bool IsActive(float now) => now < _until;

        /// <summary>今の攻撃力の倍率（窓の間だけ 1.3、段階 2 でなければ常に 1）。</summary>
        public float DamageScale(int level, float now) => level >= 2 && IsActive(now) ? WindowDamageScale : 1f;

        public void Reset() => _until = float.NegativeInfinity;
    }

    /// <summary>「痛みの力」：HP が低い間、被弾でひるまない（段階 1＝50% 以下、段階 2＝70% 以下）。</summary>
    public static class PainPower
    {
        public static float Threshold(int level) => level >= 2 ? 0.7f : level == 1 ? 0.5f : 0f;

        /// <summary>この HP の割合でひるまないか（持っていなければ常に false。境界の割合ちょうどはひるまない側）。</summary>
        public static bool NoFlinch(int level, float hpRatio) => level > 0 && hpRatio <= Threshold(level);
    }

    /// <summary>
    /// 狂戦士の極み：HP が 25% 以下の間、世界の時間を 0.85 倍に遅くする（プレイヤーは等速のまま感じる）。
    ///
    /// 【なぜ状態を持つか】Time.timeScale はヒットストップ（0.03 倍など）・ポーズ（0）・物語・残光の時間停止も書き換える共有の値。
    /// 全部が同じ値を取り合うので、「自分が書いた値かどうか」を覚えて、①ほかが下げている（より遅い）間は触らない（＝小さい方を取る）
    /// ②ほかが 1 に戻した時は書き直す ③条件が外れたら、自分が書いた値のままの時だけ 1 に戻す、を守る。
    /// </summary>
    public sealed class BerserkSlowMotion
    {
        public const float SlowScale = 0.85f;
        public const float HpRatioThreshold = 0.25f;
        const float Eps = 0.002f;

        bool _applied;

        /// <summary>自分が timeScale を書いている状態か。</summary>
        public bool Applied => _applied;

        /// <summary>スローを求める条件：極みで HP が 25% 以下、生きている。</summary>
        public static bool Wanted(bool mastery, float hpRatio, bool dead) => mastery && !dead && hpRatio <= HpRatioThreshold;

        /// <summary>
        /// 毎フレーム呼ぶ。戻り値は「いま書くべき timeScale」。書き換え不要なら今の値をそのまま返す（NaN は返さない）。
        /// </summary>
        public float Resolve(bool wanted, float currentTimeScale)
        {
            bool ours = Mathf.Abs(currentTimeScale - SlowScale) < Eps;
            if (wanted)
            {
                // 誰も下げていない（ほぼ 1）なら自分が下げる。自分の値のままなら維持。ヒットストップ・ポーズなどが
                // より低く下げている間（< SlowScale）は触らない＝小さい方を取る。0.85〜1 の間の別の値も他人の物として触らない。
                if (currentTimeScale >= 0.999f) { _applied = true; return SlowScale; }
                if (ours) { _applied = true; return currentTimeScale; }
                return currentTimeScale;
            }
            // 条件が外れた：自分が書いた値のままなら 1 に戻す。ほかが書き換えていたら任せる。
            if (_applied && ours) { _applied = false; return 1f; }
            _applied = false;
            return currentTimeScale;
        }

        /// <summary>
        /// プレイヤーの動き・アニメを等速に感じさせる補正倍率（1/0.85）。いま自分が書いた値のままのスロー中だけ。
        /// ヒットストップ中（より低い値）は補正しない＝ヒットストップの止まりを消さない。
        /// </summary>
        public static float Compensation(bool applied, float currentTimeScale)
            => applied && Mathf.Abs(currentTimeScale - SlowScale) < Eps ? 1f / SlowScale : 1f;

        /// <summary>プレイが終わる・Presenter が破棄される時：自分が書いた値なら 1 に戻す。</summary>
        public float Shutdown(float currentTimeScale)
        {
            bool ours = _applied && Mathf.Abs(currentTimeScale - SlowScale) < Eps;
            _applied = false;
            return ours ? 1f : currentTimeScale;
        }
    }
}

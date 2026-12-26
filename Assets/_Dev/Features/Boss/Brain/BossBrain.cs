using System.Collections.Generic;
using TinkerTinker.Combat;

namespace TinkerTinker.Boss
{
    /// <summary>頭脳の種類（BossSettings.Brain）。None は今までどおりの決まり（重み付きランダム）。</summary>
    public enum BossBrainKind
    {
        None = 0,
        Frog = 1,    // 霧喰らいのバトラクス（第 3 章）
        Dragon = 2,  // 古代機竜アルケイオン（第 1 章）
        Crab = 3,    // 潮鎧の番人カルキノス（第 2 章）
        General = 4, // 武将（ヴァルガ・グラウコス・ネブラ）
        Shark = 5,   // 嵐牙の番人テュポーン（第 5 章。突進で詰める攻めっ気の強いボス）
    }

    /// <summary>頭脳が出す「次にやること」。BossModel が実際の状態遷移に置き換える。</summary>
    public enum BossIntentKind
    {
        None,    // 頭脳は何も決めない＝今までの決まり（追う・旋回・様子見…）に任せる
        Attack,  // この技を出す
        Leap,    // 霧への大跳躍
        Strafe,  // 横歩きで間合いを測る
        TakeOff, // 飛び立つ（竜の第 2 形態）
        Vanish,  // 霧隠れ（暗殺者の武将）
        Step,    // ステップで間合いを取り直す（槍の武将）
        Stance,  // 居合の構え（刀の武将）
    }

    public readonly struct BossIntent
    {
        public readonly BossIntentKind Kind;
        public readonly int AttackIndex;
        /// <summary>ディレイ（予備動作の途中で溜める）を必ず入れる＝回避の早押しを読む。</summary>
        public readonly bool ForceDelay;
        /// <summary>ガード不能（ガード・パリィで受けられず、避けるしかない）。頭の赤い光芒で予告する。</summary>
        public readonly bool Unblockable;
        /// <summary>なぜそうしたか（デバッグ表示・ログ用）。</summary>
        public readonly string Reason;

        BossIntent(BossIntentKind kind, int attackIndex, bool forceDelay, bool unblockable, string reason)
        {
            Kind = kind;
            AttackIndex = attackIndex;
            ForceDelay = forceDelay;
            Unblockable = unblockable;
            Reason = reason;
        }

        public static BossIntent None => default;
        public static BossIntent Attack(int index, string reason, bool forceDelay = false, bool unblockable = false) =>
            new BossIntent(BossIntentKind.Attack, index, forceDelay, unblockable, reason);
        public static BossIntent Leap(string reason) => new BossIntent(BossIntentKind.Leap, -1, false, false, reason);
        public static BossIntent Strafe(string reason) => new BossIntent(BossIntentKind.Strafe, -1, false, false, reason);
        public static BossIntent TakeOff(string reason) => new BossIntent(BossIntentKind.TakeOff, -1, false, false, reason);
        public static BossIntent Vanish(string reason) => new BossIntent(BossIntentKind.Vanish, -1, false, false, reason);
        public static BossIntent Step(string reason) => new BossIntent(BossIntentKind.Step, -1, false, false, reason);
        public static BossIntent Stance(string reason) => new BossIntent(BossIntentKind.Stance, -1, false, false, reason);
    }

    /// <summary>
    /// 頭脳が見る材料（黒板＝ブラックボード）。BossModel が毎フレーム組み立てて渡す。
    /// 頭脳はここだけを見て決める＝Unity にもアニメにも触らない（EditMode テストで場面を作って確かめられる）。
    /// </summary>
    public readonly struct BossBrainInput
    {
        public readonly float Distance;
        public readonly float AbsAngle;
        public readonly PlayerRead Player;
        public readonly int Phase;
        public readonly float HpRatio;
        /// <summary>最近受けたダメージの最大 HP に対する割合（数秒で減っていく）。押されているか。</summary>
        public readonly float RecentDamageRatio;
        public readonly bool CanLeap;
        public readonly bool LastWasStrafe;
        public readonly int LastAttackIndex;
        public readonly IReadOnlyList<BossAttackDefinition> Attacks;
        public readonly IReadOnlyList<float> Cooldowns;
        public readonly System.Random Random;
        /// <summary>飛び立てるか（竜の第 2 形態・再使用待ちでない）。</summary>
        public readonly bool CanTakeOff;
        /// <summary>霧隠れできるか（暗殺者・再使用待ちでない・距離が範囲内）。</summary>
        public readonly bool CanVanish;
        /// <summary>ステップできるか（槍の武将・再使用待ちでない・懐に入られている）。</summary>
        public readonly bool CanStep;
        /// <summary>居合の構えに入れるか（刀の武将・再使用待ちでない・距離が範囲内）。</summary>
        public readonly bool CanStance;

        public BossBrainInput(float distance, float absAngle, in PlayerRead player, int phase, float hpRatio, float recentDamageRatio,
                              bool canLeap, bool lastWasStrafe, int lastAttackIndex, IReadOnlyList<BossAttackDefinition> attacks,
                              IReadOnlyList<float> cooldowns, System.Random random,
                              bool canTakeOff = false, bool canVanish = false, bool canStep = false, bool canStance = false)
        {
            CanStance = canStance;
            CanTakeOff = canTakeOff;
            CanVanish = canVanish;
            CanStep = canStep;
            Distance = distance;
            AbsAngle = absAngle;
            Player = player;
            Phase = phase;
            HpRatio = hpRatio;
            RecentDamageRatio = recentDamageRatio;
            CanLeap = canLeap;
            LastWasStrafe = lastWasStrafe;
            LastAttackIndex = lastAttackIndex;
            Attacks = attacks;
            Cooldowns = cooldowns;
            Random = random;
        }

        public bool Usable(int i) =>
            i >= 0 && i < Attacks.Count &&
            BossAttackSelector.IsUsable(Attacks[i], Phase, Distance, AbsAngle, Cooldowns[i]);
    }

    /// <summary>
    /// ボスの頭脳。BossModel（体＝アニメ・当たり区間・隙を扱う状態遷移）の上に載る「決める係」。
    ///
    /// 【体と頭脳を分けた理由】体（BossModel の状態遷移）は当たり区間・アニメの同期・隙の長さを正しく扱う所で、
    /// テストもそろっている。ここを触らずに「いつ・何を出すか」だけを差し替えられるようにした。
    /// 頭脳が None を返せば体は今までの決まりで動く＝頭脳を持たないボス（竜・カニ・武将）は何も変わらない。
    /// </summary>
    public interface IBossBrain
    {
        /// <summary>毎フレーム呼ばれる（記憶を更新するだけ。決めない）。</summary>
        void Observe(in BossBrainInput input, float deltaTime);

        /// <summary>様子見・横歩きが終わって「次に何をするか」を決める時。</summary>
        BossIntent Decide(in BossBrainInput input);

        /// <summary>
        /// 様子見・横歩き・追う途中で、見逃せない隙（回復・長い攻撃の振り終わり）に割り込むか。
        /// 割り込まないなら None（体は今の行動を続ける）。
        /// </summary>
        BossIntent Interrupt(in BossBrainInput input);
    }

    /// <summary>頭脳を作る（BossModel.Initialize が呼ぶ）。</summary>
    public static class BossBrains
    {
        public static IBossBrain Create(BossBrainKind kind) => kind switch
        {
            BossBrainKind.Frog => new FrogBrain(),
            BossBrainKind.Dragon => new ReadingBrain(BrainProfile.Dragon),
            BossBrainKind.Crab => new ReadingBrain(BrainProfile.Crab),
            BossBrainKind.General => new ReadingBrain(BrainProfile.General),
            BossBrainKind.Shark => new ReadingBrain(BrainProfile.Shark),
            _ => null,
        };
    }

    /// <summary>
    /// 技の点数づけ（ユーティリティ AI）。出せる技それぞれに「今の場面でどれだけ効くか」の点を付け、
    /// 点の高い技ほど選ばれやすくする（重み付きランダムより狙いが鋭く、毎回同じにならない程度に揺らぐ）。
    /// </summary>
    public static class BossUtility
    {
        /// <summary>
        /// 点数づけで 1 つ選ぶ。<paramref name="score"/> が技ごとの場面の点（技データの重みに掛ける）。
        /// 直前と同じ技は 0.25 倍（連発させない）。点は 2 乗してから比で選ぶ＝良い技ほどはっきり選ばれやすい。
        /// 出せる技が無ければ -1。<paramref name="only"/> を指定すると、その性格を 1 つでも持つ技だけから選ぶ。
        /// </summary>
        public static int Pick(in BossBrainInput input, System.Func<BossAttackDefinition, BossBrainInput, float> score, BossMoveTags only = BossMoveTags.None)
        {
            float total = 0f;
            int count = input.Attacks.Count;
            // 点を 2 回計算しないよう、小さな表に一度だけ書く（技は 10 個前後）。
            var points = PointBuffer(count);
            for (int i = 0; i < count; i++)
            {
                points[i] = 0f;
                if (!input.Usable(i)) continue;
                var a = input.Attacks[i];
                if (only != BossMoveTags.None && (a.Tags & only) == 0) continue;
                float p = a.Weight * System.Math.Max(0f, score(a, input));
                if (i == input.LastAttackIndex) p *= 0.25f;
                p *= p;
                points[i] = p;
                total += p;
            }
            if (total <= 0f) return -1;
            double point = input.Random.NextDouble() * total;
            float acc = 0f;
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                if (points[i] <= 0f) continue;
                acc += points[i];
                last = i;
                if (point < acc) return i;
            }
            return last;
        }

        [System.ThreadStatic] static float[] _buffer;
        static float[] PointBuffer(int n)
        {
            if (_buffer == null || _buffer.Length < n) _buffer = new float[System.Math.Max(16, n)];
            return _buffer;
        }

        /// <summary>技が性格 tag を持つか。</summary>
        public static bool Has(BossAttackDefinition a, BossMoveTags tag) => (a.Tags & tag) != 0;
    }
}

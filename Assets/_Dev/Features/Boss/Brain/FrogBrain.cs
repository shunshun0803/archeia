using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 頭脳の数値（ボスごと）。木の形はどのボスも同じで、反応の速さ・「離れている」の距離・横歩きの多さなどだけを変える。
    /// 体の大きいボス（竜・カニ）は間合いが広いので FarDistance を大きく、武将は小さく。
    /// </summary>
    public sealed class BrainProfile
    {
        public string Name = "";
        public float HealReaction = 0.3f;        // 雫を飲み始めてから咎めるまで(秒)
        public float PunishAttackSeconds = 0.6f; // 割り込み：これ以上攻撃を振り続けていたら
        public float WhiffWindow = 0.4f;         // 振り終わってからこの秒数は「振り終わりの隙」
        public float GuardHeld = 1.2f;           // ガードを固めていると見なす秒数
        public int EvadeSpam = 2;                // 直近 3 秒の回避がこの回数以上なら「回避を読む」
        public float PressuredRatio = 0.10f;     // 数秒で最大 HP のこの割合を削られたら「押されている」
        public float FarDistance = 10f;          // これより遠いと「離れている」(m)
        public float FarSeconds = 2.5f;          // 離れ続けている秒数
        public float HealLeapDistance = 14f;     // 回復を咎める時、これより遠ければ特別な動き（大跳躍など）で
        public float InterruptCooldown = 1.5f;   // 割り込みの間隔(秒)
        public float StrafeChance = 0.25f;       // 中距離での横歩きの確率
        public Vector2 StrafeRange = new Vector2(4f, 12f);
        public float StanceChance = 0.3f;        // 間合いの中で居合の構えに入る確率（構えを持つ武将だけ。刀の武将）
        public float StepChance = 0.5f;          // 懐に入られた時に間合いを取り直す確率（ステップを持つ武将だけ）
        public float IdleSpecialChance = 0.1f;   // ときどき特別な動き（大跳躍・飛び立ち・霧隠れ）
        public bool UnblockableGuardBreak = true; // 固いガードには重い一撃をガード不能で

        /// <summary>この性格の呼び名（第 2 形態の知らせ・デバッグの記録に出す）。</summary>
        public string Style = "";

        /// <summary>
        /// 第 2 形態の性格（2026-10-29、TASKS.md C「第 2 形態は数値だけでなく戦い方を変える」）。
        /// 以前の第 2 形態は体の仕掛け（飛ぶ・潮・霧・潜る・親衛隊）と速さの数値だけで、頭脳の判断は第 1 形態と同じだった。
        ///   大きなボス＝「猛攻」：横歩きで間合いを測るのをやめ、回復・振り・ガードへの反応を速く、特別な動き（飛び立ち・大跳躍・潜る）を多く＝息をつかせない。
        ///   機騎士＝「見切り」：逆にこちらの隙を待つ。周りを回って様子を見る・懐に入られたら退く・構えて誘う・振り終わりを長く狙う・
        ///     1 回避けただけで読んで溜めを入れる＝こちらが攻め急ぐと咎められる。
        /// </summary>
        public BrainProfile Phase2()
        {
            var p = (BrainProfile)MemberwiseClone();
            if (Name == "General")
            {
                p.Style = "見切り";
                p.StrafeChance = 0.45f;
                p.StrafeRange = new Vector2(StrafeRange.x, StrafeRange.y + 2f);
                p.StepChance = Mathf.Max(StepChance, 0.8f);
                p.StanceChance = Mathf.Max(StanceChance, 0.5f);
                p.WhiffWindow = 0.7f;
                p.EvadeSpam = 1;
                p.PressuredRatio = PressuredRatio * 0.6f;
                p.IdleSpecialChance = Mathf.Max(IdleSpecialChance, 0.25f);
            }
            else
            {
                p.Style = "猛攻";
                p.StrafeChance = StrafeChance * 0.3f;
                p.IdleSpecialChance = Mathf.Min(0.5f, Mathf.Max(0.12f, IdleSpecialChance * 1.6f));
                p.HealReaction = 0.15f;
                p.PunishAttackSeconds = 0.45f;
                p.InterruptCooldown = 0.9f;
                p.FarSeconds = 1.5f;
                p.GuardHeld = 0.8f;
                p.UnblockableGuardBreak = true;
            }
            return p;
        }

        /// <summary>霧喰らいのバトラクス（カエル）。最初に作った頭脳の値。</summary>
        public static BrainProfile Frog => new() { Name = "Frog" };

        /// <summary>古代機竜アルケイオン（竜、1.25 倍で間合いが広い）。第 2 形態では押されると空へ。</summary>
        public static BrainProfile Dragon => new()
        {
            Name = "Dragon", FarDistance = 13f, HealLeapDistance = 18f, StrafeRange = new Vector2(5f, 14f),
            StrafeChance = 0.2f, IdleSpecialChance = 0.25f, // 飛び立ちは第 2 形態の見せ場なので、カエルの大跳躍より多め
        };

        /// <summary>潮鎧の番人カルキノス（カニ）。殻で受けながら距離を詰める＝横歩き多め。</summary>
        public static BrainProfile Crab => new()
        {
            Name = "Crab", FarDistance = 13f, StrafeRange = new Vector2(5f, 13f), StrafeChance = 0.3f, IdleSpecialChance = 0f,
        };

        /// <summary>
        /// 嵐牙の番人テュポーン（サメ、第 5 章）。攻めっ気の強い突進型：離れるとすぐ詰め（突進・飛びかかり）、横歩きはほとんどしない、
        /// 回復・ガードへの反応も速い。水中の形態（第 3 形態）は大跳躍＝潜って足元から飛び出す、を頭脳が多めに選ぶ。
        /// </summary>
        public static BrainProfile Shark => new()
        {
            Name = "Shark", HealReaction = 0.22f, PunishAttackSeconds = 0.5f, GuardHeld = 1.0f, FarDistance = 8f, FarSeconds = 1.6f,
            HealLeapDistance = 12f, InterruptCooldown = 1.1f, StrafeChance = 0.12f, StrafeRange = new Vector2(4f, 10f), IdleSpecialChance = 0.3f,
        };

        /// <summary>武将（ヴァルガ・グラウコス・ネブラ）。人の大きさで間合いが近く、反応が少し速い。</summary>
        public static BrainProfile General => new()
        {
            Name = "General", HealReaction = 0.25f, FarDistance = 9f, HealLeapDistance = 12f, StrafeRange = new Vector2(3f, 9f),
            StrafeChance = 0.2f, IdleSpecialChance = 0.15f,
        };
    }

    /// <summary>
    /// プレイヤーを読む頭脳（ビヘイビアツリー＋技の点数づけ）。最初はカエルで試し（2026-10-14「良くなりました。この方針で」）、
    /// 竜・カニ・武将へ広げた。木の形はどのボスも同じで、数値は <see cref="BrainProfile"/>、
    /// 「特別な動き」（大跳躍・飛び立ち・霧隠れ・ステップ）は体（BossModel）が持っている物だけを使う（BossBrainInput の Can〜）。
    ///
    /// 【決め方】ビヘイビアツリー（<see cref="BtSelector"/>）で「今いちばん咎めるべき隙」を上から順に探し、
    /// どれにも当たらなければ技の点数づけ（<see cref="BossUtility.Pick"/>）で場面に合う技を選ぶ。
    ///  1. 回復を咎める      ：雫を 0.3 秒以上飲んでいる → 間合いを詰める技・速い技・飛び道具（遠ければ大跳躍・霧隠れ）
    ///  2. 押されたら仕切り直す：数秒で最大 HP の 1 割を削られた → 大跳躍・飛び立ち・霧隠れ（持っている物）
    ///  3. 固いガードを崩す  ：1.2 秒以上ガードを固めている → 重い一撃をガード不能（頭の赤い光芒で予告）で
    ///  4. 回避を読む        ：直近 3 秒に 2 回以上避けた → ディレイ（溜め）を必ず入れる・何度も当たる技
    ///  5. 振り終わりを突く  ：攻撃を振っている／振り終わった直後 → 出の速い技（届く物だけ）
    ///  6. 間合いを取り直す  ：懐に入られた → ステップ（槍の武将）
    ///  7. 離れた相手を追う  ：2.5 秒以上遠い → 特別な動きか飛び道具・間合いを詰める技
    ///  8. 間合いを測る      ：中距離でときどき横歩き（続けては回らない）
    ///  9. ときどき特別な動き（まれに。読まれにくくするため）
    /// 10. 場面で選ぶ        ：点数づけ（距離・角度・相手の様子で技ごとに点を付ける）
    /// 割り込み（<see cref="Interrupt"/>）は 1 と 5 だけ＝様子見・横歩きの最中でも、見逃せない隙には反応する。
    ///
    /// 【公平さ】反応には遅れを入れる（回復 0.3 秒・攻撃 0.6 秒）・1 回の回復は 1 回だけ咎める・割り込みは 1.5 秒に 1 回まで。
    /// 見てから即座に咎めるボスは人間離れして理不尽に見える。
    /// </summary>
    public class ReadingBrain : IBossBrain
    {
        readonly BrainProfile _phase1;
        readonly BrainProfile _phase2;
        bool _inPhase2;

        /// <summary>今の形態の性格（第 2 形態では Phase2() の性格に切り替わる）。木の条件はこれを毎回読む。</summary>
        BrainProfile _p => _inPhase2 ? _phase2 : _phase1;

        readonly BtNode _decideTree;
        readonly BtNode _interruptTree;
        readonly BtContext _ctx = new();

        float _farSeconds;            // プレイヤーが遠くにいる時間
        float _interruptCooldown;
        int _punishedHealSerial = -1; // もう咎めた回復の番号

        public BrainProfile Profile => _p;

        public ReadingBrain(BrainProfile profile)
        {
            _phase1 = profile ?? BrainProfile.Frog;
            _phase2 = _phase1.Phase2();

            // 決める時の木（上ほど優先）。
            _decideTree = new BtSelector(
                new BtSequence(new BtCondition(IsHealingLongEnough), new BtAct(PunishHeal)),
                new BtSequence(new BtCondition(i => i.RecentDamageRatio >= _p.PressuredRatio), new BtAct(i => Special(i, "押されて仕切り直す"))),
                new BtSequence(new BtCondition(i => i.Player.GuardHeldSeconds >= _p.GuardHeld), new BtAct(BreakGuard)),
                new BtSequence(new BtCondition(i => i.Player.RecentEvades >= _p.EvadeSpam), new BtAct(ReadEvades)),
                new BtSequence(new BtCondition(IsWhiffing), new BtAct(PunishWhiff)),
                new BtSequence(new BtCondition(i => i.CanStance && i.Random.NextDouble() < _p.StanceChance),
                               new BtAct(_ => BossIntent.Stance("構えて誘う"))),
                new BtSequence(new BtCondition(i => i.CanStep && i.Random.NextDouble() < _p.StepChance),
                               new BtAct(_ => BossIntent.Step("間合いを取り直す"))),
                new BtSequence(new BtCondition(i => _farSeconds >= _p.FarSeconds && i.Distance >= _p.FarDistance), new BtAct(ChaseFar)),
                new BtSequence(new BtCondition(i => !i.LastWasStrafe && i.Distance >= _p.StrafeRange.x && i.Distance <= _p.StrafeRange.y &&
                                                    i.Random.NextDouble() < _p.StrafeChance),
                               new BtAct(_ => BossIntent.Strafe("間合いを測る"))),
                new BtSequence(new BtCondition(i => i.Random.NextDouble() < _p.IdleSpecialChance), new BtAct(i => Special(i, "読ませない"))),
                new BtAct(ChooseByScore));

            // 割り込みの木（見逃せない隙だけ）。
            _interruptTree = new BtSelector(
                new BtSequence(new BtCondition(IsHealingLongEnough), new BtAct(PunishHeal)),
                new BtSequence(new BtCondition(i => i.Player.IsAttacking && i.Player.AttackingSeconds >= _p.PunishAttackSeconds),
                               new BtAct(PunishWhiff)));
        }

        /// <summary>第 2 形態の性格になっているか。</summary>
        public bool InPhase2Style => _inPhase2;

        public void Observe(in BossBrainInput input, float deltaTime)
        {
            _inPhase2 = input.Phase >= 2;
            _farSeconds = input.Distance >= _p.FarDistance ? _farSeconds + deltaTime : 0f;
            if (_interruptCooldown > 0f) _interruptCooldown -= deltaTime;
        }

        public BossIntent Decide(in BossBrainInput input)
        {
            _inPhase2 = input.Phase >= 2;
            return Run(_decideTree, input);
        }

        public BossIntent Interrupt(in BossBrainInput input)
        {
            _inPhase2 = input.Phase >= 2;
            if (_interruptCooldown > 0f || !input.Player.Known) return BossIntent.None;
            var intent = Run(_interruptTree, input);
            if (intent.Kind != BossIntentKind.None) _interruptCooldown = _p.InterruptCooldown;
            return intent;
        }

        BossIntent Run(BtNode tree, in BossBrainInput input)
        {
            _ctx.Input = input;
            _ctx.Intent = BossIntent.None;
            tree.Tick(_ctx);
            return _ctx.Intent;
        }

        // ---------------------------------------------------------------- 条件

        bool IsHealingLongEnough(BossBrainInput i) =>
            i.Player.IsHealing && i.Player.HealingSeconds >= _p.HealReaction && i.Player.HealSerial != _punishedHealSerial;

        bool IsWhiffing(BossBrainInput i) => i.Player.IsAttacking || i.Player.SinceAttackEnded <= _p.WhiffWindow;

        // ---------------------------------------------------------------- 行動

        /// <summary>
        /// 特別な動き（体が持っている物を順に）：大跳躍 → 飛び立ち → 霧隠れ。どれも使えなければ決めない（次の枝へ）。
        /// </summary>
        static BossIntent Special(BossBrainInput i, string reason)
        {
            if (i.CanLeap) return BossIntent.Leap(reason + "（霧へ跳ぶ）");
            if (i.CanTakeOff) return BossIntent.TakeOff(reason + "（空へ）");
            if (i.CanVanish) return BossIntent.Vanish(reason + "（霧に消える）");
            if (i.CanStance) return BossIntent.Stance(reason + "（居合の構え）");
            return BossIntent.None;
        }

        /// <summary>回復を咎める：遠ければ特別な動き、でなければ間合いを詰める技・出の速い技・飛び道具。</summary>
        BossIntent PunishHeal(BossBrainInput i)
        {
            BossIntent intent = i.Distance > _p.HealLeapDistance ? Special(i, "回復を咎める") : BossIntent.None;
            if (intent.Kind == BossIntentKind.None)
            {
                int idx = BossUtility.Pick(i, (a, _) => BossUtility.Has(a, BossMoveTags.GapCloser) ? 3f : 1f,
                                           BossMoveTags.GapCloser | BossMoveTags.Fast | BossMoveTags.Ranged);
                intent = idx >= 0 ? BossIntent.Attack(idx, "回復を咎める") : BossIntent.None;
            }
            // 咎めたら、その回復はもう咎めない（同じ 1 口に二度三度は飛んでこない）。
            if (intent.Kind != BossIntentKind.None) _punishedHealSerial = i.Player.HealSerial;
            return intent;
        }

        /// <summary>ガードを固めた相手に、重い一撃を（ガード不能で）。届く重い技が無ければ決めない。</summary>
        BossIntent BreakGuard(BossBrainInput i)
        {
            int idx = BossUtility.Pick(i, (_, __) => 1f, BossMoveTags.GuardBreak);
            return idx >= 0
                ? BossIntent.Attack(idx, _p.UnblockableGuardBreak ? "固いガードを崩す（ガード不能）" : "固いガードを崩す",
                                    unblockable: _p.UnblockableGuardBreak)
                : BossIntent.None;
        }

        /// <summary>回避を続ける相手に、溜めでタイミングをずらす（何度も当たる技を好む）。</summary>
        static BossIntent ReadEvades(BossBrainInput i)
        {
            int idx = BossUtility.Pick(i, (a, _) => BossUtility.Has(a, BossMoveTags.MultiHit) ? 2.5f : 1f);
            return idx >= 0 ? BossIntent.Attack(idx, "回避を読む（溜め）", forceDelay: true) : BossIntent.None;
        }

        /// <summary>振り終わりを突く：出の速い技（届く物だけ。無ければ決めない）。</summary>
        static BossIntent PunishWhiff(BossBrainInput i)
        {
            int idx = BossUtility.Pick(i, (_, __) => 1f, BossMoveTags.Fast);
            return idx >= 0 ? BossIntent.Attack(idx, "振り終わりを突く") : BossIntent.None;
        }

        /// <summary>離れた相手を追う：半分は特別な動き、残りは飛び道具・間合いを詰める技。</summary>
        static BossIntent ChaseFar(BossBrainInput i)
        {
            if (i.Random.NextDouble() < 0.5)
            {
                var special = Special(i, "離れた相手を追う");
                if (special.Kind != BossIntentKind.None) return special;
            }
            int idx = BossUtility.Pick(i, (a, _) => BossUtility.Has(a, BossMoveTags.Ranged) ? 2f : 1f,
                                       BossMoveTags.Ranged | BossMoveTags.GapCloser);
            return idx >= 0 ? BossIntent.Attack(idx, "離れた相手を追う") : BossIntent.None;
        }

        /// <summary>場面で選ぶ（点数づけ）。</summary>
        BossIntent ChooseByScore(BossBrainInput i)
        {
            float far = _p.FarDistance;
            int idx = BossUtility.Pick(i, (a, input) => Score(a, input, far));
            return idx >= 0 ? BossIntent.Attack(idx, "場面で選ぶ") : BossIntent.None;
        }

        /// <summary>
        /// 技ごとの場面の点（技データの重みに掛ける）。1 が「ふつう」。距離・角度・相手の様子に合う性格ほど高い。
        /// </summary>
        public static float Score(BossAttackDefinition a, BossBrainInput i, float farDistance = 10f)
        {
            float s = 1f;
            var p = i.Player;
            if (BossUtility.Has(a, BossMoveTags.GapCloser)) s *= i.Distance >= farDistance * 0.6f ? 1.8f : 0.6f; // 近いのに跳びかかると飛び越す
            if (BossUtility.Has(a, BossMoveTags.Fast))
            {
                if (i.Distance <= farDistance * 0.45f) s *= 1.5f;
                if (p.SinceAttackEnded <= 0.6f) s *= 1.8f; // 振り終わり
            }
            if (BossUtility.Has(a, BossMoveTags.Ranged)) s *= i.Distance >= farDistance ? 2.2f : 0.5f;
            if (BossUtility.Has(a, BossMoveTags.Sweep) && i.AbsAngle >= 25f) s *= 1.8f; // 横・後ろへ回り込まれた
            if (BossUtility.Has(a, BossMoveTags.MultiHit)) s *= 1f + 0.5f * p.RecentEvades;
            if (BossUtility.Has(a, BossMoveTags.GuardBreak) && p.IsGuarding) s *= 2f;
            // 相手が弱っていたら畳みかける（詰める技・速い技）。
            if (p.Known && p.HpRatio < 0.3f && (BossUtility.Has(a, BossMoveTags.GapCloser) || BossUtility.Has(a, BossMoveTags.Fast)))
                s *= 1.4f;
            return s;
        }
    }

    /// <summary>霧喰らいのバトラクス（カエル）の頭脳＝読む頭脳にカエルの数値。</summary>
    public sealed class FrogBrain : ReadingBrain
    {
        public FrogBrain() : base(BrainProfile.Frog) { }
    }
}

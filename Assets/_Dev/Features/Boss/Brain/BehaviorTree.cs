using System;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 小さなビヘイビアツリー（学習用に最小限の 4 種類だけ）。
    ///
    /// 【ビヘイビアツリーとは】「上から順に試して、最初にうまくいった物を採る（Selector）」「全部うまくいった時だけ成功（Sequence）」
    /// を木の形に組んで、行動の優先順位を書く方法。状態遷移（if の連鎖）と違い、優先順位の入れ替え・枝の追加が 1 行で済む。
    /// AAA の敵 AI でよく使われる（Unreal の Behavior Tree など）。
    ///
    /// 【ここでの使い方】ボスの攻撃そのもの（アニメ・当たり区間・隙）は BossModel の状態遷移が担当し、
    /// 木は「決める時に 1 回だけ流す」＝毎フレーム走り続ける Running の状態は持たない（その分シンプル）。
    /// 葉（Act）は決めた行動を <see cref="BtContext.Intent"/> に書いて成功を返す。
    /// </summary>
    public enum BtStatus
    {
        Success,
        Failure,
    }

    /// <summary>木を流す間の入れ物（材料と、決まった行動）。頭脳ごとに 1 つを使い回す。</summary>
    public sealed class BtContext
    {
        public BossBrainInput Input;
        public BossIntent Intent;
    }

    public abstract class BtNode
    {
        public abstract BtStatus Tick(BtContext ctx);
    }

    /// <summary>子を上から順に試し、最初に成功した所で止まる（優先順位つきの「どれか 1 つ」）。</summary>
    public sealed class BtSelector : BtNode
    {
        readonly BtNode[] _children;
        public BtSelector(params BtNode[] children) => _children = children;

        public override BtStatus Tick(BtContext ctx)
        {
            foreach (var c in _children)
                if (c.Tick(ctx) == BtStatus.Success) return BtStatus.Success;
            return BtStatus.Failure;
        }
    }

    /// <summary>子を順に流し、1 つでも失敗したらそこで失敗（「条件 → 行動」の組み）。</summary>
    public sealed class BtSequence : BtNode
    {
        readonly BtNode[] _children;
        public BtSequence(params BtNode[] children) => _children = children;

        public override BtStatus Tick(BtContext ctx)
        {
            foreach (var c in _children)
                if (c.Tick(ctx) == BtStatus.Failure) return BtStatus.Failure;
            return BtStatus.Success;
        }
    }

    /// <summary>条件（材料を見て真偽を返すだけ。何も決めない）。</summary>
    public sealed class BtCondition : BtNode
    {
        readonly Func<BossBrainInput, bool> _test;
        public BtCondition(Func<BossBrainInput, bool> test) => _test = test;
        public override BtStatus Tick(BtContext ctx) => _test(ctx.Input) ? BtStatus.Success : BtStatus.Failure;
    }

    /// <summary>行動（決められたら Intent に書いて成功。出せる技が無いなどで決められなければ失敗＝次の枝へ）。</summary>
    public sealed class BtAct : BtNode
    {
        readonly Func<BossBrainInput, BossIntent> _act;
        public BtAct(Func<BossBrainInput, BossIntent> act) => _act = act;

        public override BtStatus Tick(BtContext ctx)
        {
            var intent = _act(ctx.Input);
            if (intent.Kind == BossIntentKind.None) return BtStatus.Failure;
            ctx.Intent = intent;
            return BtStatus.Success;
        }
    }
}

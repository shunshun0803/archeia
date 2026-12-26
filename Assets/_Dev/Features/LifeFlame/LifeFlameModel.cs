using System;
using R3;
using UnityEngine;

namespace TinkerTinker.LifeFlame
{
    /// <summary>
    /// 命火（いのちび）のルールの本体（純粋 C#。仕様：Docs/Notes/LifeFlame.md の 1〜4 節）。
    ///
    /// 【責務】命火の量（満タン＝1 の割合）と乱れの数を持ち、時間・被弾・撃破・種火に応じて増減させる。
    ///   ・Tick：毎フレーム燃える（呼ぶ側が「燃えない時」＝覚醒中・静かな間・近くに敵なし・演出中を判断して burning=false を渡す）。
    ///   ・OnHit：その場で少し削れ、乱れが 1 つ積もる（燃える速さそのものが上がる＝その後ずっと苦しい）。
    ///   ・OnKill：撃破で戻る（熾火フィーバーの段ほど多い）。数えて、間隔に達したら小さな種火を落とす合図を出す。
    ///   ・種火を拾う／熾火高鳴に届く：乱れが鎮まる。
    /// 【なぜ HP と別に持つか】HP（PlayerHealthModel）は全章共通の仕組み。命火は無双の第 1 章だけのルールなので、
    ///   ここではルールだけを持ち、HP への書き写し（割合 × 最大 HP）と死亡は Presenter に任せる。テストで Unity を起動せずに確かめられる。
    /// 【なぜ乱れは自然に減らないか】時間で減ると、被弾しても待てば元通り＝避ける理由が無くなる（レビュー 2）。鎮めるには攻める（熾火高鳴）か拾う（種火）。
    /// </summary>
    /// <summary>命火の回復やボーナスをプレイヤーへ分かりやすく伝える 1 行メッセージ。</summary>
    public readonly struct FlameFeedback
    {
        public readonly string Message;
        public readonly Color Color;
        public readonly bool Large;

        public FlameFeedback(string message, Color color, bool large = false)
        {
            Message = message;
            Color = color;
            Large = large;
        }
    }

    public sealed class LifeFlameModel : IDisposable
    {
        /// <summary>命火の量（0..1）。</summary>
        public ReadOnlyReactiveProperty<float> Flame => _flame;
        /// <summary>乱れの数（0..MaxUnrest）。</summary>
        public ReadOnlyReactiveProperty<int> Unrest => _unrest;
        /// <summary>燃え尽きた瞬間に 1 回。</summary>
        public Observable<Unit> BurnedOut => _burnedOut;
        /// <summary>撃破が間隔に達して、小さな種火を落とす時（倒した敵の足元に落とすのは Presenter）。</summary>
        public Observable<Unit> SmallEmberDropped => _smallEmber;
        /// <summary>乱れが鎮まった瞬間（数が減った時。演出用）。</summary>
        public Observable<int> Calmed => _calmed;
        /// <summary>回復・ボーナス・見切り種火などの分かりやすい視覚フィードバック。</summary>
        public Observable<FlameFeedback> Feedback => _feedback;

        /// <summary>燃え尽きて、Reset まで止まっているか。</summary>
        public bool IsBurnedOut { get; private set; }
        /// <summary>この走りの中で下がった最低命火（0..1。リザルトの「ギリギリ生還」記録用）。</summary>
        public float MinFlame { get; private set; } = 1f;
        /// <summary>この走りの中で乱れを鎮圧した合計回数。</summary>
        public int CalmedCount { get; private set; }

        /// <summary>今の燃える速さ（割合/秒。乱れと減りの重み込み：満タンに近いほど速い）。HUD の炎の揺れの強さにも使う。</summary>
        public float BurnRate => LifeFlameRules.BurnMultiplier(_unrest.Value) * LifeFlameRules.LevelWeight(_flame.Value) / LifeFlameRules.BurnSeconds;

        readonly ReactiveProperty<float> _flame = new(1f);
        readonly ReactiveProperty<int> _unrest = new(0);
        readonly Subject<Unit> _burnedOut = new();
        readonly Subject<Unit> _smallEmber = new();
        readonly Subject<int> _calmed = new();
        readonly Subject<FlameFeedback> _feedback = new();
        int _killsSinceEmber; // 前の小さな種火から倒した数

        /// <summary>回復やボーナスのフィードバックを流す（Presenter からの残火ボーナス・見切り種火通知にも使う）。</summary>
        public void PublishFeedback(string message, Color color, bool large = false)
        {
            if (string.IsNullOrEmpty(message)) return;
            _feedback.OnNext(new FlameFeedback(message, color, large));
        }

        /// <summary>走りの記録（最低命火・乱れ鎮圧回数）も初期化して開始する。</summary>
        public void ResetRunStats()
        {
            MinFlame = 1f;
            CalmedCount = 0;
        }

        /// <summary>満タン・乱れゼロ（開始・死んで再開）。</summary>
        public void Reset()
        {
            IsBurnedOut = false;
            _killsSinceEmber = 0;
            _unrest.Value = 0;
            _flame.Value = 1f;
        }

        /// <summary>時間で燃える。burning=false の間は減らない。</summary>
        public void Tick(float dt, bool burning)
        {
            if (IsBurnedOut || !burning || dt <= 0f) return;
            Set(_flame.Value - BurnRate * dt);
        }

        /// <summary>
        /// 被弾：chipFraction（割合）だけ削り、乱れを 1 つ積もらせる（上限まで）。
        /// 削りが 0 でも乱れは積もる（当たったこと自体が火を乱す）。
        /// </summary>
        public void OnHit(float chipFraction)
        {
            if (IsBurnedOut) return;
            if (_unrest.Value < LifeFlameRules.MaxUnrest) _unrest.Value++;
            Set(_flame.Value - Mathf.Max(0f, chipFraction));
        }

        /// <summary>撃破：フィーバーの段に応じて戻り、小さな種火の間隔を数える。</summary>
        /// <param name="refillScale">戻る量の倍率（金の祝福「緋の契り」で 2）。</param>
        public void OnKill(int feverTier, float refillScale = 1f)
        {
            if (IsBurnedOut) return;
            // 満タン近くは戻りにくく、空近くは多く戻る（戻りの重み）。
            Set(_flame.Value + LifeFlameRules.KillRefillSeconds * LifeFlameRules.FeverRefill(feverTier) * refillScale
                * LifeFlameRules.RefillWeight(_flame.Value) / LifeFlameRules.BurnSeconds);
            _killsSinceEmber++;
            // 低火の時は間隔を詰める。数え途中で境目をまたいでも、今の数が今の間隔以上なら落とす（苦しい時に待たせない）。
            int every = _flame.Value < LifeFlameRules.LowFlame ? LifeFlameRules.SmallEmberEveryLow : LifeFlameRules.SmallEmberEvery;
            if (_killsSinceEmber >= every)
            {
                _killsSinceEmber = 0;
                _smallEmber.OnNext(Unit.Default);
            }
        }

        /// <summary>
        /// 外から HP が変わった分（割合）をそのまま足す。被弾の削り（HP 側で 0.35 倍済み）・強化の回復（狂戦士・祓い・勝鬨）を命火へ写す口。
        /// 【なぜ「値を写す」でなく「差を足す」か】同じフレームに撃破の戻りや種火も入るので、HP の値で上書きするとそれが消えてしまう。
        /// </summary>
        public void Adjust(float delta)
        {
            if (IsBurnedOut || delta == 0f) return;
            Set(_flame.Value + delta);
        }

        /// <summary>
        /// 熾火フィーバーの段が上がった時（12-06 強化）。
        ///  ・熾火昂揚（段 1）に届く → 命火 +【昂揚に届いた時の命火】秒分。
        ///  ・熾火高鳴（段 2）に届く → 乱れを全部鎮める（以前は 1 つ。連撃 50 は届くまでが大変なので、届いたら罰を全部消す）。
        /// 連撃が切れて 0 に戻り、また届けば何度でも。
        /// </summary>
        public void OnFeverTierReached(int tier)
        {
            if (IsBurnedOut) return;
            if (tier == 1)
            {
                Set(_flame.Value + LifeFlameRules.FeverReachFlameSeconds / LifeFlameRules.BurnSeconds);
                PublishFeedback($"熾火昂揚！　命火 +{LifeFlameRules.FeverReachFlameSeconds:0}s", new Color(1f, 0.86f, 0.45f, 1f));
            }
            if (tier == LifeFlameRules.CalmingFeverTier)
            {
                int before = _unrest.Value;
                Calm(LifeFlameRules.MaxUnrest);
                PublishFeedback(before > 0 ? "熾火高鳴！　命火の減少速度が元に戻った" : "熾火高鳴！　命火の戻り ×1.5", new Color(1f, 0.72f, 0.28f, 1f), large: before > 0);
            }
            if (tier >= LifeFlameRules.FlameFreeTier)
            {
                PublishFeedback("熾火極限！　命火の燃焼停止", new Color(1f, 0.40f, 0.24f, 1f), large: true);
            }
        }

        /// <summary>小さな種火を拾う：+10 秒分（×熾火返し倍率）・乱れ -1。</summary>
        public void PickSmallEmber(float scale = 1f)
        {
            if (IsBurnedOut) return;
            float secs = LifeFlameRules.SmallEmberSeconds * Mathf.Max(0.1f, scale);
            Set(_flame.Value + secs / LifeFlameRules.BurnSeconds);
            int before = _unrest.Value;
            Calm(1);
            PublishFeedback(before > 0
                ? $"種火　命火 +{secs:0}s ／ 命火の減少速度が落ち着いた"
                : $"種火　命火 +{secs:0}s",
                new Color(1f, 0.84f, 0.40f, 1f));
        }

        /// <summary>
        /// パリィ成功の直接報酬：命火を +12 秒分回復し、乱れを 1 つ鎮める。
        /// 【なぜ種火ドロップではなく直接回復か】試遊で「回避で種火はやめてパリィで命火回復＆覚醒ゲージ上昇にして、
        /// パリィをもっと気持ちよくしたい」との声があったため。種火を拾いに行く手間を省き、弾いた瞬間に手応えを返す。
        /// </summary>
        public void OnParryReward(int musouPercent, float scale = 1f)
        {
            if (IsBurnedOut) return;
            float secs = LifeFlameRules.ParryFlameSeconds * Mathf.Max(0.1f, scale);
            Set(_flame.Value + secs / LifeFlameRules.BurnSeconds);
            int before = _unrest.Value;
            Calm(1);
            string detail = musouPercent > 0
                ? $"命火 +{secs:0}s ／ 覚醒 +{musouPercent}%"
                : $"命火 +{secs:0}s";
            if (before > 0) detail += " ／ 減少速度が落ち着いた";
            PublishFeedback($"パリィ成功！　{detail}", new Color(0.58f, 0.94f, 1f, 1f), large: true);
        }

        /// <summary>
        /// 回避成功（攻撃のすり抜け）の報酬：命火の減少速度（乱れ）を 1 段階鎮める（直接回復はせず、命火が減る緊張感は保つ）。
        /// </summary>
        public void OnDodgeCalm(bool inBossBattle)
        {
            if (IsBurnedOut) return;
            int before = _unrest.Value;
            if (before <= 0) return;
            Calm(1);
            PublishFeedback("見切り回避！　命火の減少速度が落ち着いた", new Color(0.52f, 0.96f, 0.86f, 1f), large: false);
        }

        /// <summary>大きな種火を拾う：+40 秒分（×熾火返し倍率）・乱れを全部鎮める。</summary>
        public void PickLargeEmber(float scale = 1f)
        {
            if (IsBurnedOut) return;
            float secs = LifeFlameRules.LargeEmberSeconds * Mathf.Max(0.1f, scale);
            Set(_flame.Value + secs / LifeFlameRules.BurnSeconds);
            int before = _unrest.Value;
            Calm(LifeFlameRules.MaxUnrest);
            PublishFeedback(before > 0
                ? $"大種火　命火 +{secs:0}s ／ 命火の減少速度が元に戻った"
                : $"大種火　命火 大回復 +{secs:0}s",
                new Color(1f, 0.90f, 0.45f, 1f), large: true);
        }

        void Calm(int count)
        {
            int before = _unrest.Value;
            int after = Mathf.Max(0, before - count);
            if (after == before) return;
            int delta = before - after;
            _unrest.Value = after;
            CalmedCount += delta;
            _calmed.OnNext(delta);
        }

        /// <summary>0..1 に収めて書く。0 に届いたら燃え尽き（1 回だけ知らせる）。</summary>
        void Set(float value)
        {
            _flame.Value = Mathf.Clamp01(value);
            if (_flame.Value < MinFlame) MinFlame = _flame.Value;
            if (_flame.Value > 0f || IsBurnedOut) return;
            IsBurnedOut = true;
            _burnedOut.OnNext(Unit.Default);
        }

        public void Dispose()
        {
            _flame.Dispose();
            _unrest.Dispose();
            _burnedOut.Dispose();
            _smallEmber.Dispose();
            _calmed.Dispose();
            _feedback.Dispose();
        }
    }
}

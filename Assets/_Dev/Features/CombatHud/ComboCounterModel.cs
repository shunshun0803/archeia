using System;
using R3;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 連続ヒット数（純粋 C#）。攻撃が 1 体に当たるたびに 1 つ増え、ComboWindow 秒のあいだ次が当たらなければ 0 に戻る。
    ///
    /// 【無双らしさ】1 振りで 5 体斬れば 5 ヒット。薙ぎ払い・スキル・無双乱舞で数が一気に伸びるのが気持ちよさの芯。
    /// 途切れるまでの時間は長め（3 秒）＝群れの中を走り回っても、次の群れに斬り込めば続く。
    /// 区切り（Milestone ごと：50, 100, 150…）で HUD が派手に光る。最大値は将来のクリア表示用に取っておく。
    /// </summary>
    public sealed class ComboCounterModel : IDisposable
    {
        /// <summary>次の当たりまでの猶予(秒)。これを過ぎると途切れる。</summary>
        public const float ComboWindow = 3f;

        /// <summary>区切りの間隔（この倍数に届いたら派手に光る）。</summary>
        public const int Milestone = 50;

        readonly ReactiveProperty<int> _count = new(0);
        readonly Subject<int> _milestones = new();
        float _timer;
        float _window = ComboWindow;

        /// <summary>第1章の試作は、次の群れに斬り込む猶予を2秒にする。</summary>
        public void UseMusouWindow() => _window = 2f;

        /// <summary>猶予に足す秒（祝福「息継ぎ」。PlayerPresenter が毎フレーム入れる）。</summary>
        public float WindowBonus { get; set; }
        float Window => _window + WindowBonus;

        /// <summary>
        /// 熾火フィーバーの段を決める時に連撃を何倍に数えるか（金の祝福「熾火の冠」で 2＝段に届く連撃数が半分）。
        /// 表示の連撃数（Count）は変えない＝数字はそのまま、段だけ早く上がる。
        /// </summary>
        public int FeverHitsScale { get; set; } = 1;

        /// <summary>熾火フィーバーの段を決める連撃数（Count × FeverHitsScale）。段・火力・振りの速さはこれで見る。</summary>
        public int FeverCount => _count.Value * FeverHitsScale;

        /// <summary>今の熾火フィーバーの段（0〜3）。</summary>
        public int FeverTier => EmberFeverRules.TierOf(FeverCount);

        public ReadOnlyReactiveProperty<int> Count => _count;

        /// <summary>区切りに届いた（50, 100, …）。</summary>
        public Observable<int> Milestones => _milestones;

        /// <summary>今回のプレイでの最大ヒット数。</summary>
        public int MaxCount { get; private set; }

        /// <summary>途切れるまでの残り時間の割合（1 = 当てた直後、0 = 途切れる）。HUD のゲージ用。</summary>
        public float RemainingRatio => _count.Value > 0 ? _timer / Window : 0f;

        public void OnHit()
        {
            _timer = Window;
            _count.Value++;
            if (_count.Value > MaxCount) MaxCount = _count.Value;
            if (_count.Value % Milestone == 0) _milestones.OnNext(_count.Value);
        }

        public void Tick(float deltaTime)
        {
            if (_count.Value == 0) return;
            _timer -= deltaTime;
            if (_timer <= 0f) _count.Value = 0;
        }

        public void BreakCombo()
        {
            _timer = 0f;
            _count.Value = 0;
        }

        public void Dispose()
        {
            _count.Dispose();
            _milestones.Dispose();
        }
    }
}

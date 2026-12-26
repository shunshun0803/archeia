namespace TinkerTinker.LifeFlame
{
    /// <summary>
    /// 命火（いのちび）の数値表（仕様の正本：Docs/Notes/LifeFlame.md の「数値の表」）。
    /// 【何か】無双の第 1 章で HP の代わりに使う「時間で燃え減る命」。放っておくと燃え尽き、斬って葬るほど火が継がれる。
    /// 【なぜ定数を 1 か所に集めるか】調整したい値をコードに散らさず、名前と単位つきで並べる（桜井氏の「パラメーターは外に出す」）。
    ///   値はすべて「満タンから燃え尽きるまでの秒数」を物差しにしている：戻る量や種火を「何秒分」で書くと、遊んだ感覚と結びつけやすい。
    ///   Model は割合（満タン＝1）で持つので、秒分の値は ÷ BurnSeconds して使う。
    /// </summary>
    public static class LifeFlameRules
    {
        /// <summary>
        /// 【基準の燃える秒】秒：減りの重みが 1 の時に、満タン分が燃える秒。戻る量（何秒分）の物差しにもする。
        /// 2026-12-09 試遊「時間が無くなっていく感が薄い」：95 → 85 秒に縮めて、じわじわ削れる焦りを強めた。
        /// </summary>
        public const float BurnSeconds = 85f;

        /// <summary>
        /// 【減りの重み（満タン）】【減りの重み（空）】倍：命火の量で燃える速さを変える（2026-12-05 ユーザー案）。
        /// 満タンに近いほど速く（×2.2）、空に近いほど遅く（×0.45）燃える。
        /// 【なぜ】ゲージを普段から低い所（3〜4 割）に置き、削れていく焦りを常に見せたい。速く燃えるのは「余裕がある時」だけなので、
        ///   低い所では減りが緩み、すぐには燃え尽きない（焦るが、立て直せる）。釣り合いは下の【戻りの重み】も込みで普通の遊び方が約 3 割。
        /// </summary>
        public const float WeightAtFull = 2.2f;
        public const float WeightAtEmpty = 0.45f;

        /// <summary>
        /// 【戻りの重み（満タン）】【戻りの重み（空）】倍：撃破で戻る量も命火の量で変える（満タン近くは ×0.35、空近くは ×1.3）。
        /// 【なぜ】燃える速さの重みだけだと、撃破の速い人（試算・ボットで 86 体/分）は戻りが勝って 8〜10 割に張り付き、
        ///   「低い所で削れている焦り」が出なかった（2026-12-05 ボット）。上ほど戻りにくくして、上手い人でも 5 割前後に収める。
        ///   空に近いほど多く戻る＝苦しい時ほど 1 体の重みが増す（立て直しの手応え）。種火は重みを掛けない（拾った分はそのまま）。
        /// 釣り合いの試算：普通（55 体/分・熾火昂揚・乱れ 0.8）約 3 割、上手い（86 体/分・熾火高鳴・乱れ 1.5）約 5 割。
        /// </summary>
        public const float RefillAtFull = 0.35f;
        public const float RefillAtEmpty = 1.3f;

        /// <summary>【燃えない距離】m：この半径に敵が 1 体もいなければ燃えない（歩いているだけで罰しない）。判定は Presenter 側。</summary>
        public const float IdleRadius = 20f;

        /// <summary>【被弾の削り倍率】倍：今の HP ダメージ（最大 100 の HP に対する量）に掛けて、命火をその場で削る量にする。
        /// 2026-12-09 試遊「ダメージを食らっている感が薄い」：0.35 → 0.50 に上げて被弾の痛みをはっきり見せる。</summary>
        public const float HitChipScale = 0.50f;

        /// <summary>【乱れの上限】個：被弾で積もる乱れはここで止まる（苦しくなる一方にしない）。</summary>
        public const int MaxUnrest = 5; // 12-06 ユーザー「3 段より 5 段ぐらい」→ 5。段は命火の燃え方（舌→火の粉→緋→煙と震え→白熱と脈）で見せる

        /// <summary>【乱れ 1 つの加速】倍：乱れ 1 つごとに燃える速さへ足す（乱れ 5 で ×2.5。12-06 ユーザー採用 N2：1 回の罰は前の 0.4 より軽く、積もり切ると前の最大 ×2.2 より苦しい）。</summary>
        public const float UnrestBurnStep = 0.3f;

        /// <summary>【撃破で戻る量】秒分：雑魚 1 体を倒すと、これ ×フィーバーの倍率だけ戻る。</summary>
        /// 2026-12-08：0.72 → 0.45。守備隊が自分から襲う・ノルマ倍にした後、倒すペースが約 60 → 100 体/分に上がり、
        /// 自動の通しで命火の真ん中の値が 84%（目安 40〜80%）に張り付いた。ペースが約 1.6 倍なので 1 体あたりを 1/1.6 にした。
        public const float KillRefillSeconds = 0.45f;

        /// <summary>【小さな種火】秒分。拾うと乱れが 1 つ鎮まる。</summary>
        public const float SmallEmberSeconds = 10f;

        /// <summary>【小さな種火の間隔】体：これだけ倒すごとに 1 つ落ちる。</summary>
        /// 2026-12-08：25 → 40。倒すペースが約 1.6 倍になり、種火（1 つで乱れ -1）が 1 分に 4 つ落ちて、乱れが平均 5 秒で消えていた
        /// （目安は 10 秒以上残る）。間隔もペースに合わせて 1.6 倍にし、1 分あたりの数を前と同じ約 2.5 個に戻す。
        public const int SmallEmberEvery = 40;

        /// <summary>【低火の境目】割合：命火がこれより少ない時は種火が出やすくなる（立て直せるように）。
        /// 重みで普段 3〜4 割に落ち着くので、「本当に危ない」2 割を境にする（3 割だと普段からずっと低火の演出になる）。</summary>
        public const float LowFlame = 0.2f;

        /// <summary>【低火の間隔】体：低火の時の小さな種火の間隔。</summary>
        public const int SmallEmberEveryLow = 12;

        /// <summary>【大きな種火】秒分。拾うと乱れが全部鎮まる（隊長・エリアの入口・ボスの条件）。</summary>
        public const float LargeEmberSeconds = 40f;

        /// <summary>
        /// 【入口の種火を置く境目】割合：エリアに入った時、命火がこれより少ない時だけ入口に大きな種火を置く（2026-12-09）。
        /// 前は毎回置いていたので、覚醒で満タンになった後も入口でまた満タンになり、エリアの序盤がいつも満タン近く＝
        /// 試遊「イージーな感じがある」。自動の通しでも命火の真ん中の値が 95%。立て直しの救い（6 割を切ったら置く）は残す。
        /// </summary>
        public const float EntranceEmberBelow = 0.6f;

        /// <summary>エリアの入口に大きな種火を置くか。</summary>
        public static bool ShouldDropEntranceEmber(float flame) => flame < EntranceEmberBelow;

        /// <summary>
        /// 撃破で戻る量の倍率（覚醒中は 0）。2026-12-09：覚醒中は命火が燃えないうえに、熾火極限（×2）で戻り続けて
        /// 覚醒 1 回（約 100 体）で満タンに張り付いていた。覚醒は「命火の時間が止まる」ご褒美にして、戻りは無しにする
        /// （燃えないのはそのまま。種火の数えは続くので、落ちた種火は拾える）。
        /// </summary>
        public static float KillRefillScale(bool awakening) => awakening ? 0f : 1f;

        /// <summary>【吸い寄せ距離】m：この半径に入った種火はプレイヤーへ飛んでくる（拾いに行く手間でテンポを崩さない）。</summary>
        public const float MagnetRadius = 4f;

        /// <summary>【種火の寿命】秒：落ちてから消えるまで（最後の 4 秒は明滅）。</summary>
        public const float EmberLifetime = 20f;

        /// <summary>【種火の跳ね】秒／m。着地が見えるよう、この間は吸い寄せない。</summary>
        public const float EmberBounceSeconds = 0.35f;
        public const float EmberBounceHeight = 0.36f;

        /// <summary>【種火の飛び方】初速と最高速は m/s、加速は m/s²、拾う距離は m。</summary>
        public const float EmberInitialSpeed = 6f;
        public const float EmberAcceleration = 30f;
        public const float EmberMaxSpeed = 18f;
        public const float EmberPickupRadius = 0.6f;

        /// <summary>【種火の消え際】明滅する長さは秒、周波数は Hz。寿命に近づくにつれて速くする。</summary>
        public const float EmberBlinkSeconds = 4f;
        public const float EmberBlinkStartHz = 1.5f;
        public const float EmberBlinkEndHz = 6f;

        /// <summary>【種火の同時上限】個。【大きな種火の大きさ】小さい種火に対する倍率。</summary>
        public const int EmberCapacity = 24;
        public const float LargeEmberSizeScale = 1.8f;

        /// <summary>乱れを鎮める熾火フィーバーの段（熾火高鳴＝連撃 50）。フィーバー 1 段（20 連撃）ではすぐ届いて罰が消えるので 2 段にした（レビュー 2）。</summary>
        public const int CalmingFeverTier = 2;

        /// <summary>
        /// 【昂揚に届いた時の命火】秒分。【命火が燃えない段】熾火極限（連撃 100）にいる間は時間で燃えない。
        /// 2026-12-06 ユーザー「熾火フィーバーの旨味をもっと強く」：数字が少し増えるだけでは手応えが薄いので、
        /// 段ごとに「届いた瞬間のご褒美」と「その段だけの力」を付けた（表は Docs/Notes/LifeFlame.md）。
        /// </summary>
        public const float FeverReachFlameSeconds = 5f;
        public const int FlameFreeTier = 3;

        /// <summary>
        /// 【フィーバーの倍率】撃破で戻る量に掛ける（段 0＝×1.0、熾火昂揚＝×1.25、熾火高鳴＝×1.5、熾火極限＝×2.0）。
        /// 攻め続けて段が上がるほど火が燃える＝熾火フィーバー（攻撃力）と命火を一本につなぐ。被弾で連撃が切れると戻りも細る。
        /// </summary>
        public static float FeverRefill(int tier) => tier switch
        {
            >= 3 => 2.0f,
            2 => 1.5f,
            1 => 1.25f,
            _ => 1.0f,
        };

        /// <summary>命火の量 flame（0..1）の時の減りの重み（空 0.45 → 満タン 2.0 の直線）。</summary>
        public static float LevelWeight(float flame) =>
            WeightAtEmpty + (WeightAtFull - WeightAtEmpty) * (flame < 0f ? 0f : flame > 1f ? 1f : flame);

        /// <summary>命火の量 flame（0..1）の時の撃破の戻りの重み（空 1.3 → 満タン 0.35 の直線）。</summary>
        public static float RefillWeight(float flame) =>
            RefillAtEmpty + (RefillAtFull - RefillAtEmpty) * (flame < 0f ? 0f : flame > 1f ? 1f : flame);

        /// <summary>乱れ n 個の時の燃える速さの倍率（1 ＋ 0.3n）。</summary>
        public static float BurnMultiplier(int unrest) => 1f + UnrestBurnStep * unrest;

        // ---------------------------------------------------------------- 命火の色（2026-12-07 ユーザー「量に合わせて少しずつ変える」）

        /// <summary>【量で寄る色の上限】0..1：低火の境目より上では、量だけでは緋のここまでしか寄せない（琥珀→橙）。
        /// 境目より下で残りを緋いっぱいまで寄せる＝「本当に危ない」2 割未満だけが真っ赤になる。</summary>
        public const float LevelHeatMax = 0.55f;

        /// <summary>【色が変わり始める量】割合：これより多い間は琥珀のまま。</summary>
        public const float HeatStartFlame = 0.9f;

        /// <summary>【真っ赤になる量】割合。</summary>
        public const float HeatFullFlame = 0.05f;

        /// <summary>
        /// 命火のバーの色の熱さ（0＝琥珀 … 1＝緋。FlameBar.shader の _Heat）。量と乱れの 2 つから決める純粋関数。
        /// 【量】満タン近くは琥珀、減るほど橙へ少しずつ寄り（〜0.55）、低火の境目（2 割）より下で緋いっぱいへ。
        /// 【乱れ】3 段から足す（1・2 段は舌と火の粉で見せる）。量の色に「重ねる」（1-(1-a)(1-b)）ので、
        ///   橙に寄った 3 割の時でも乱れが積もればさらに赤くなり、変化が見える（大きい方を取るだけだと量の色に埋もれた）。
        /// </summary>
        public static float FlameHeat(float flame, int unrest)
        {
            float f = flame < 0f ? 0f : flame > 1f ? 1f : flame;
            float level;
            if (f >= LowFlame)
            {
                float t = (HeatStartFlame - f) / (HeatStartFlame - LowFlame);
                level = LevelHeatMax * (t < 0f ? 0f : t > 1f ? 1f : t);
            }
            else
            {
                float t = (LowFlame - f) / (LowFlame - HeatFullFlame);
                level = LevelHeatMax + (1f - LevelHeatMax) * (t > 1f ? 1f : t);
            }
            float u = (unrest - 2f) / 2f; // 3 で半分、4 から緋いっぱい
            float byUnrest = u < 0f ? 0f : u > 1f ? 1f : u;
            return 1f - (1f - level) * (1f - byUnrest);
        }

        // ---------------------------------------------------------------- 見切り種火・残火ボーナス・走り評価（2026-12-06）

        /// <summary>【パリィ成功の最短間隔】秒。連続パリィでも気持ちよく毎回入るよう短めのクールダウン。</summary>
        public const float CounterEmberCooldown = 0.6f;

        /// <summary>【パリィ成功の命火回復】秒分。小さな種火より少し多めに直接回復し、乱れも 1 つ鎮める。</summary>
        public const float ParryFlameSeconds = 12f;

        /// <summary>【パリィ成功の覚醒ゲージ加算】ボス戦でもパリィから覚醒を狙えるよう 1 回で 14% 相当を加算する。</summary>
        public const float ParryMusouGain = 14f;

        /// <summary>【残火ボーナスの最大必殺ゲージ】エリア制圧時、命火満タンならこの量だけ必殺ゲージへ還元する。</summary>
        public const float ResidualFlameMusouMax = 35f;

        /// <summary>エリア突破時の残火ボーナス（命火割合 0..1 → 必殺ゲージ還元量）。</summary>
        public static float ResidualFlameBonus(float flame01) =>
            (flame01 < 0f ? 0f : flame01 > 1f ? 1f : flame01) * ResidualFlameMusouMax;

        /// <summary>走りの評価結果（S / A / B / C）。</summary>
        public readonly struct RunRankResult
        {
            public readonly string Rank;
            public readonly string Title;
            public readonly int MinFlamePercent;

            public RunRankResult(string rank, string title, int minFlamePercent)
            {
                Rank = rank;
                Title = title;
                MinFlamePercent = minFlamePercent;
            }
        }

        /// <summary>
        /// クリア時の走り評価ランクを決める純粋関数。
        /// S：命火が尽きずに（0 デス）高連撃（80+）または高速（4 分以内）で駆け抜けた。
        /// A：1 デス以内／B：3 デス以内／C：それ以外。
        /// </summary>
        public static RunRankResult EvaluateRunRank(int deaths, int maxCombo, float minFlame01, float elapsedSeconds)
        {
            int minPct = (int)System.Math.Round((minFlame01 < 0f ? 0f : minFlame01 > 1f ? 1f : minFlame01) * 100f);
            if (deaths <= 0 && (maxCombo >= 80 || elapsedSeconds <= 240f))
                return new RunRankResult("S", "不滅の熾火", minPct);
            if (deaths <= 1)
                return new RunRankResult("A", "猛る灯守", minPct);
            if (deaths <= 3)
                return new RunRankResult("B", "灯を継ぐ者", minPct);
            return new RunRankResult("C", "灰からの再起", minPct);
        }
    }
}

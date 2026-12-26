namespace TinkerTinker.Combat
{
    /// <summary>
    /// 難度の倍率を 1 か所に集めた表（2026-11-18「ビルドを足して簡単になりすぎた」の再調整）。
    ///
    /// 【なぜここに集めたか】シーンに保存された設定（BossSettings・PlayerResourceSettings など）を 1 つずつ書き換えると、
    /// 4 章×複数ボスの数値を追う必要があり、戻す・微調整するのも大変になる。そこで「元の値は触らず、使う場所で
    /// この倍率を掛ける」方式にした。難しすぎ／簡単すぎと感じたらこのファイルの値だけを変えればよい（1.0 で元に戻る）。
    /// 倍率はすべて const＝static な状態ではなく、ビルド時に決まる定数。
    /// </summary>
    public static class DifficultyTuning
    {
        /// <summary>ボス・機騎士（BossView を持つ全員）の最大 HP の倍率。BossView.Settings が返す値に掛ける。竜の体勢の調整（PoiseDamageScale）は別なので触らない。</summary>
        public const float BossHpScale = 1.8f; // 0.9 → 1.8（2026-12-12：ビルド強化に合わせて聖骸・使徒の HP を 2 倍へ）

        /// <summary>必殺ゲージが溜まる量の倍率（当たり・被ダメージ・見切りなど全部）。</summary>
        public const float MusouGainScale = 0.75f;

        /// <summary>雑魚（ICrowdTarget）への当たりで必殺ゲージが溜まる量の倍率（ボス・機騎士は MusouGainScale）。2026-11-28 試遊「雑魚に無双できない」。</summary>
        public const float MusouGainScaleVsCrowd = 1.0f;

        /// <summary>当てた相手の種類に応じた、当たりで溜まる必殺ゲージの倍率。</summary>
        public static float MusouGainFor(bool vsCrowd) => vsCrowd ? MusouGainScaleVsCrowd : MusouGainScale;

        /// <summary>気力が戻る量の倍率（毎秒の自然回復・当たりごとの回復・パリィ・強化の回復）。</summary>
        public const float SpiritGainScale = 0.75f;

        /// <summary>特殊ゲージが溜まる量の倍率（当たり・回避・パリィ）。強化「特殊の心得」の倍率はこれに重なる。</summary>
        public const float SpecialGaugeGainScale = 0.75f;

        /// <summary>特殊攻撃・強化特殊攻撃（全ビルド）とヘビースラッシュ（既定の特殊攻撃）が与えるダメージの倍率。</summary>
        public const float SpecialDamageScale = 0.68f; // 0.8 → 0.68（2026-12-13：特殊攻撃の火力を少し抑えて通常・ビルド技とのバランスを整える）
        public const float NormalAttackDamageScale = 1.35f; // 2026-12-13：通常攻撃（弱コンボ・空中コンボ）の火力を +35% 引き上げて基本戦術を強くする

        /// <summary>プレイヤーの攻撃がボスの体勢を削る量の倍率（既存の PoiseDamageScale・PlayerPoiseDamageScale にさらに掛ける）。</summary>
        public const float BossPoiseDamageScale = 0.85f;

        /// <summary>敵（雑魚・ボス・機騎士・弾・衝撃波・つかみ）がプレイヤーへ与えるダメージの倍率。プレイヤーの最大 HP は変えない。ひるむ判定は元の威力で行う。</summary>
        public const float EnemyDamageToPlayerScale = 1.2f;

        /// <summary>
        /// プレイヤーが敵へ与えるダメージ全般の倍率（刃・薙ぎ払い・スキル・強化など）。2026-11-18「まだ強すぎる」。
        /// PlayerPresenter.ApplyHit の 1 か所だけで掛ける＝二重に掛からない（特殊攻撃の SpecialDamageScale は別の層で、重なる）。
        /// </summary>
        public const float PlayerDamageScale = 0.85f;

        // ---------------------------------------------------------------- ボス・機騎士をもっと攻撃的に（2026-11-18）
        // 元の値は触らず、BossView.Settings（HP 倍率と同じ場所）と AttackHitbox が使う場所で掛ける。1.0 で元に戻る。

        /// <summary>ボス・機騎士の攻撃がプレイヤーへ与えるダメージの追加倍率。EnemyDamageToPlayerScale(1.2) に重なり 1.44＝雑魚は 1.2 のまま。BossSettings.AttackPower に掛ける。</summary>
        public const float BossDamageScale = 1.2f;

        /// <summary>様子見（技と技の間の間合い）の時間の倍率。短いほど休まず攻めてくる。</summary>
        public const float BossObserveScale = 0.50f;

        /// <summary>技の後の隙（RecoverySeconds）の倍率。反撃の猶予を締めて緊張感を高める。</summary>
        public const float BossRecoveryScale = 0.68f;

        /// <summary>連携技につなぐ確率に足す値（上限 BossFollowUpCap）。</summary>
        public const float BossFollowUpBonus = 0.25f;

        /// <summary>連携の確率の上限。</summary>
        public const float BossFollowUpCap = 0.95f;

        /// <summary>技ごとのクールダウンの倍率。同じ技を撃てる間隔が短くなる。</summary>
        public const float BossCooldownScale = 0.65f;

        /// <summary>ボスの攻撃判定（AttackHitbox）の半径の倍率。当たり判定は見た目以上に大きくしない（1.0 等倍厳守）。</summary>
        public const float BossHitboxRadiusScale = 1.0f;

        /// <summary>ボスの技の踏み込み（LungeDistance）の倍率（既存の LungeScale に重ねる）。</summary>
        public const float BossLungeScale = 1.20f;

        /// <summary>ボス・聖骸の行動・攻撃速度の倍率（HP を増やさず行動のキレで強くする）。</summary>
        public const float BossSpeedScale = 1.15f;

        /// <summary>着地衝撃波・跳躍爆発・潮柱など「見た目（予告・VFX）と当たり判定が同じ半径を使う技」の拡大倍率。</summary>
        public const float BossBlastRadiusScale = 1.25f;

        /// <summary>ディレイ攻撃（溜め→高速振り下ろし）の追加発生率。</summary>
        public const float BossDelayBonus = 0.22f;

        /// <summary>遠距離からプレイヤーへ間合いを詰める時の急接近ダッシュ倍率（足アニメも同期加速して滑らせない）。</summary>
        public const float BossChaseDashScale = 1.65f;

        /// <summary>攻撃後の硬直明けに、至近距離のプレイヤーからバックステップで距離を取る確率（ヒット＆アウェイ）。</summary>
        public const float BossPostAttackRetreatChance = 0.35f;
    }
}

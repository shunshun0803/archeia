namespace TinkerTinker.Perks
{
    /// <summary>
    /// 強化の効果の数値（純粋関数）。段階（0＝持っていない / 1 / 2）を渡すと数値が返る。
    /// 数値は Docs/Perks.md の表のとおり。効かせる側（PlayerPresenter など）はここだけを見る＝数値の調整はこのファイルで済む。
    /// </summary>
    public static class PerkEffects
    {
        // 【アイス L2】一度で凍結に達する冷えの量（点）と凍結時間（秒）。
        public const float FrostSkillChill = 100f;
        public const float FrostSkillMasterySeconds = 4f;

        // 【ウィスプ L2】極みで放つ精の威力（倍率）。
        public const float WispSkillMasteryScale = 1.3f;
        // ---- 1 残光の衝撃：ワープの終わりに衝撃波
        public static float AfterimageRadius(int lv) => lv >= 2 ? 4.5f : lv == 1 ? 3f : 0f;
        public static float AfterimageDamage(int lv) => lv >= 2 ? 14f : lv == 1 ? 8f : 0f;

        // ---- 2 見切り：すり抜けると必殺ゲージと気力、段階 2 は直後の一撃が 1.5 倍
        public static float ForesightMusou(int lv) => lv >= 2 ? 15f : lv == 1 ? 8f : 0f;
        public static float ForesightSpirit(int lv) => lv >= 1 ? 15f : 0f;
        public static float ForesightDamageScale(int lv) => lv >= 2 ? 1.5f : 1f;
        /// <summary>すり抜けた後の「最初の一撃」の倍率が残る秒数（振らないまま消えないよう長めに）。</summary>
        public const float ForesightWindowSeconds = 4f;

        // ---- 3 二段ワープ：回避の途中でもう 1 回（段階 2 は合計 3 回まで）
        public static int ExtraWarps(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;

        // ---- 4 飛ぶ刃：□ の 4 段目（段階 2 は 3 段目でも）で斬撃が飛ぶ
        public static bool FlyingBladeOnStep(int lv, int step) => lv >= 1 && (step == 4 || (lv >= 2 && step == 3));
        public const float FlyingBladeDistance = 10f;
        public const float FlyingBladeDamage = 12f;
        public const float FlyingBladeSpeed = 28f;
        public const float FlyingBladeHalfWidth = 1.1f;

        // ---- 5 崩しの一撃：△ の強攻撃が盾・大盾を崩す（技あつかい）、段階 2 はボスの体勢の削り +30%
        public static bool BreakerIsTechnique(int lv) => lv >= 1;
        public static float BreakerPoiseScale(int lv) => lv >= 2 ? 1.3f : 1f;

        // ---- 6 雷の連なり：ヒット数が一定ごとに周りへ落雷
        public static int LightningEvery(int lv) => lv >= 2 ? 30 : lv == 1 ? 50 : 0;
        public const float LightningRadius = 8f;
        public const float LightningDamage = 30f;

        /// <summary>ヒット数が previous → current になる間に、落雷の区切りを何回越えたか（ヒット数が途切れて減った時は 0）。</summary>
        public static int LightningStrikes(int lv, int previous, int current)
        {
            int every = LightningEvery(lv);
            if (every <= 0 || current <= previous) return 0;
            return current / every - previous / every;
        }

        // ---- 7 速い手：□・△ の振りが速い
        public static float AttackSpeedScale(int lv) => lv >= 2 ? 1.22f : lv == 1 ? 1.12f : 1f;

        // ---- 17 予備の回復薬：回復薬の本数 +1 / +2
        public static int ExtraEstus(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;

        // ---- 18 勝鬨：拠点を制圧すると HP 全回復、段階 2 は回復薬が 1 本戻る
        public static bool TriumphHealsFull(int lv) => lv >= 1;
        public static int TriumphEstus(int lv) => lv >= 2 ? 1 : 0;

        // ---- 19 しぶとさ：倒れる一撃を HP 1 で耐える、段階 2 は耐えた瞬間に周りを吹き飛ばして 2 秒無敵
        public static bool TenacityBlast(int lv) => lv >= 2;
        public const float TenacityInvulnerableSeconds = 2f;
        public const float TenacityBlastRadius = 5f;
        public const float TenacityBlastDamage = 12f;

        // =====================================================================================
        // 天空（Sky）の強化 5 枚（102〜106）と、極みの決め技「着地の小さな竜巻」。Docs/Perks.md §4。
        // 段階 0＝持っていない。数値はここだけ（PlayerPresenter.Perks / PlayerModel.Air は読むだけ）。
        // =====================================================================================

        // ---- 102 長い滞空：空中攻撃中の重力が弱まる（0.35→0.15）。段階 2 は空中攻撃が 4 段まで続く
        /// <summary>空中攻撃を振っている間の重力の倍率。0 を返す時は「設定の値のまま」（持っていない）。</summary>
        public static float LongHangGravityScale(int lv) => lv >= 1 ? 0.15f : 0f;
        /// <summary>空中攻撃の追加段数（段階 2 で +1＝4 段目。4 段目は 2 段目と同じ斬り下ろしのクリップを使い回す）。</summary>
        public static int LongHangExtraAirAttacks(int lv) => lv >= 2 ? 1 : 0;

        // ---- 103 嵐の着地：ダイブスラッシュの着地の衝撃波が 2.0 倍（広さ・ダメージ）。段階 2 は 0.35 秒後にもう 1 回
        public static float StormScale(int lv) => lv >= 1 ? 2.0f : 1f;
        public static bool StormEcho(int lv) => lv >= 2;
        public const float StormEchoDelaySeconds = 0.35f;

        // ---- 104 空中回避：空中で水平のブリンク。段階 1＝1 回・高度そのまま、段階 2＝2 回・1 回ごとに +1.2m/s 上がる
        public static int AirEvades(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;
        /// <summary>ブリンク中の上向きの速さ(m/s)。段階 1 は 0（高度を保つ）、段階 2 は +1.2。</summary>
        public static float AirEvadeLift(int lv) => lv >= 2 ? 1.2f : 0f;
        /// <summary>ブリンクの長さ(秒)と水平の速さ(m/s)。13m/s×0.28 秒≒3.6m（地上の QuickShift ≒3.9m に近い）。無敵は全区間。</summary>
        public const float AirEvadeSeconds = 0.28f, AirEvadeSpeed = 13f;
        /// <summary>ブリンクを終えた時に残す水平の速さ（そのまま空中の操作へ戻る）。</summary>
        public const float AirEvadeExitSpeed = 3f;

        // ---- 105 風の刃：空中攻撃の当たり区間が開くたびに、前へ風の斬撃（8m・16 ダメージ）。段階 2 は ±12° の 2 本
        public static int WindBlades(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;
        public const float WindBladeAngleDegrees = 12f;
        public const float WindBladeDistance = 8f, WindBladeDamage = 16f, WindBladeSpeed = 24f, WindBladeHalfWidth = 1.1f;

        // ---- 106 跳躍の衝撃：踏み切りで周り 5.5m の雑魚を浮かせる（12 ダメ）。段階 2 は浮いた敵への空中攻撃 ×2.0
        public static bool JumpImpactPops(int lv) => lv >= 1;
        public const float JumpImpactRadius = 5.5f, JumpImpactDamage = 12f;
        /// <summary>空中攻撃のダメージ倍率。飛翔ビルド強化：基本 ×1.5、浮いた敵へは段階 2 で ×2.0。</summary>
        public static float AirborneTargetScale(int lv, bool targetAirborne) => lv >= 2 && targetAirborne ? 2.0f : lv >= 1 ? 1.5f : 1f;
        /// <summary>飛翔ビルドのダイブスラッシュ（着地攻撃）のダメージ倍率（×1.8）。</summary>
        public const float SkyPlungeDamageScale = 1.8f;

        // ---- 大共鳴（飛翔 4 枚以上）：着地のたびに大きな竜巻（半径 4.5m・約 1.5 秒・10 ダメ/tick）
        public static bool SkyMastery(BuildState state) => state != null && state.Count(PerkFamily.Sky) >= BuildStates.MasteryCount;
        public const float TornadoRadius = 4.5f, TornadoSeconds = 1.5f, TornadoTickSeconds = 0.3f, TornadoTickDamage = 10f, TornadoCooldownSeconds = 0.5f;

        // =====================================================================================
        // 残光（Afterglow）の特殊攻撃 2 つ・強化 2 枚（114・115）と、極みの決め技「時間停止の連斬」。Docs/Perks.md §2〜§4。
        // 段階 0＝持っていない。数値はここだけ（PlayerPresenter.Afterglow は読むだけ）。
        // =====================================================================================

        // ---- 特殊攻撃：シャドウスラスト（ダッシュ攻撃のクリップで約 7m 駆け抜ける。通り道の相手を 1 回ずつ斬る。天空基準の広範囲＋高火力へ強化）
        /// <summary>通り道の相手 1 体あたりのダメージ・判定の半径(m)。</summary>
        public const float ShadowThrustDamage = 28f, ShadowThrustRadius = 2.8f;
        /// <summary>駆け抜ける区間（スキルのクリップ進捗）。この間、毎フレーム通り道を調べる（実測：DashAttack は進捗 0→1 で腰が 7.8m 前へ（0.85 で約 6.7m）、手の振りは 0.25〜0.3 と 0.6）。</summary>
        public const float ShadowThrustSweepFrom = 0.10f, ShadowThrustSweepTo = 0.85f;
        /// <summary>駆け抜けた先での締めの一閃（扇＋衝撃波）の進捗・半径・ダメージ。</summary>
        public const float ShadowThrustFinishAt = 0.62f, ShadowThrustFinishRadius = 6.0f, ShadowThrustFinishDamage = 36f;

        // ---- 強化特殊攻撃：ミラージュ（分身 2 体が 0.15 秒・0.3 秒遅れで同じ動きをなぞる。分身の一撃は 65%）
        public static readonly float[] MirageDelays = { 0.15f, 0.3f };
        public const float MirageEchoDamageScale = 0.65f;

        // ---- 114 残像の刃：回避の始まりに残した残像が、0.3 秒後に周囲 4.6m を円弧斬り（16 ダメージ）。段階 2 は 2 体（始まりと中ほど）
        public static int AfterimageBladeCount(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;
        public const float AfterimageBladeDelay = 0.3f, AfterimageBladeMidSeconds = 0.15f;
        public const float AfterimageBladeDamage = 16f, AfterimageBladeRadius = 4.6f;

        // ---- 115 加速：すり抜けた後、移動と攻撃が速くなる（15% を 3 秒 → 25% を 5 秒）
        public static float AccelerationScale(int lv) => lv >= 2 ? 1.25f : lv == 1 ? 1.15f : 1f;
        public static float AccelerationSeconds(int lv) => lv >= 2 ? 5f : lv == 1 ? 3f : 0f;

        // ---- 極み（残光 4 枚以上）：すり抜けた瞬間に時間が止まり、近くの敵を最大 6 体、順に斬って戻る（8 秒に 1 回）
        public static bool AfterglowMastery(BuildState state) => state != null && state.Count(PerkFamily.Afterglow) >= BuildStates.MasteryCount;
        /// <summary>止める実時間(秒)と、止めている間の世界の時間の倍率。</summary>
        public const float TimeStopSeconds = 0.6f, TimeStopScale = 0.05f;
        /// <summary>斬りを出す時刻の範囲（始めてからの秒）。n 回をこの間に等間隔で出し、TimeStopSeconds で戻る。</summary>
        public const float TimeStopFirstCutSeconds = 0.05f, TimeStopLastCutSeconds = 0.5f;
        public const float TimeStopRange = 12f, TimeStopCutDamage = 30f, TimeStopCooldownSeconds = 8f;
        public const int TimeStopMaxTargets = 10;
        /// <summary>相手の手前に立つ距離(m)と、戻った後も無敵を続ける秒数。</summary>
        public const float TimeStopStandOff = 1.3f, TimeStopGraceSeconds = 0.25f;

        // =====================================================================================
        // 氷（Frost）の特殊攻撃 2 つ・強化 5 枚（122〜126）と、極みの決め技「砕けの連鎖」。Docs/Perks.md §2〜§4。
        // 冷え・凍結・砕けの時間の決まりは FrostLogic.cs（FrostField / ShatterQueue）、数値はここだけ。
        // =====================================================================================

        // ---- 特殊攻撃：フロストエッジ（冷え 100＝1 発で即凍結！）／フロストブルーム（冷え 100＝当たった全員が即凍る）
        public const float FrostEdgeChill = 100f, FrostBloomChill = 100f;
        /// <summary>フロストブルーム（C9）の最後の一撃（クリップ進捗 0.69＝戻しの薙ぎ）で、凍っている敵を砕く範囲(m)の基準（見た目エフェクトと完全一致）。</summary>
        public const float FrostBloomShatterAt = 0.69f, FrostBloomShatterRadius = 6.5f;
        /// <summary>「砕く」＝凍った敵に与える一撃（雑魚は HP 16〜45 なので確実に倒れる）。凍結中の 1.3 倍はさらに掛かる。</summary>
        public const float ShatterKillDamage = 180f;

        // ---- 基本の砕け：凍った敵を倒すと、周り 4.5m（強化で 5.8m）に氷の破片（32 ダメージ・冷え +70）。見た目リングと完全一致。
        public const float ShardRadiusBase = 4.5f, ShardRadiusWide = 5.8f, ShardDamageBase = 32f, ShardChill = 70f;

        // ---- 122 霜の刃：□ の通常攻撃にも冷え 15 → 25
        public static float FrostBladeChill(int lv) => lv >= 2 ? 25f : lv == 1 ? 15f : 0f;

        // ---- 123 砕氷：破片の範囲 3 → 4.5m、段階 2 は破片のダメージ 2 倍
        public static float ShardRadius(int lv) => lv >= 1 ? ShardRadiusWide : ShardRadiusBase;
        public static float ShardDamage(int lv) => lv >= 2 ? ShardDamageBase * 2f : ShardDamageBase;

        // ---- 124 永久凍土：凍る時間 2.5 → 4 秒、段階 2 は凍った敵が近く 3m の敵へ冷えを移す（毎秒 +20）
        public const float FreezeSecondsBase = 2.5f, FreezeSecondsLong = 4f;
        public static float FreezeSeconds(int lv) => lv >= 1 ? FreezeSecondsLong : FreezeSecondsBase;
        public static float SpreadChillPerSecond(int lv) => lv >= 2 ? 20f : 0f;
        public const float SpreadRadius = 3f, SpreadTickSeconds = 0.25f;

        // ---- 125 冷気の回避：回避の終わりに周り 4.5m へ冷え 40 → 70＋霜の衝撃波（18 ダメージ）。見た目リングと完全一致。
        public static float ColdEvadeChill(int lv) => lv >= 2 ? 70f : lv == 1 ? 40f : 0f;
        public const float ColdEvadeRadius = 4.5f, ColdEvadeDamage = 18f;

        // ---- 126 氷の鎧：凍った敵が 5m 以内にいる間、受けるダメージ −25%。段階 2 は 3 体以上いると被弾でひるまない
        public const float IceArmorRadius = 5f;
        public static float IceArmorDamageScale(int lv, int frozenNear) => lv >= 1 && frozenNear >= 1 ? 0.75f : 1f;
        public static bool IceArmorNoFlinch(int lv, int frozenNear) => lv >= 2 && frozenNear >= 3;

        // ---- 極み（氷 4 枚以上）：破片が当たった凍った敵も砕け、連鎖が止まらない。0.05 秒ずつずらし、0.5 秒に 12 回まで
        public static bool FrostMastery(BuildState state) => state != null && state.Count(PerkFamily.Frost) >= BuildStates.MasteryCount;

        // ---- ボス・機騎士は凍らない。動きが 3 秒 0.7 倍になる（※ボスの速さを外から変えられる公開の口が無いので未実装。Docs/Perks.md §2）
        public const float BossSlowScale = 0.7f, BossSlowSeconds = 3f;

        // =====================================================================================
        // 灯の精（Wisp）：周りを回る光の精・特殊攻撃 2 つ・強化 5 枚（132〜136）・極み。Docs/Perks.md §2〜§4。
        // 数・時間・位置の決まりは WispLogic.cs（WispCounts / WispScheduler / WispGuardState / WispSwarm）、数値はここだけ。
        // =====================================================================================

        // ---- 基本：0.95 秒ごとに 1 体が 13m 以内の一番近い敵へ飛び、8 ダメージ（ボスが溶けすぎない適正火力へ調整）
        public const float WispBaseInterval = 0.95f, WispRange = 13f, WispHitDamage = 8f;

        // ---- 特殊攻撃 光翼斉射：光翼が全員、前へ扇に飛んで 13 ダメージずつ
        public const float WispShotDamage = 13f, WispShotDistance = 11f, WispShotLaneHalfWidth = 1.9f, WispShotAngleStep = 22f;
        /// <summary>強化特殊攻撃 光翼陣：光翼が倍（最大 12）。剣の一撃ごとに全員が近くの敵へ突撃して 10 ダメージずつ。</summary>
        public const float LegionDamage = 10f;
        /// <summary>ウィスプショット（C10＝Sword2 Attack09 1.42 秒）で精を放つクリップ進捗：剣先が頂点（0.38）から振り下ろされて最速（87m/s）になる 0.47。</summary>
        public const float WispShotAt = 0.47f;

        // ---- 132 精を呼ぶ
        public static int CallBonus(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;

        // ---- 133 精の怒り：精の攻撃が当たると気力 +2、段階 2 は必殺ゲージ +1
        public static float WispRageSpirit(int lv) => lv >= 1 ? 2f : 0f;
        public static float WispRageMusou(int lv) => lv >= 2 ? 1f : 0f;

        // ---- 134 守りの精：一撃を精が肩代わり（精は 8 秒で戻る）。間隔 12 秒 → 6 秒
        public static float WispGuardCooldown(int lv) => lv >= 2 ? 6f : lv == 1 ? 12f : 0f;

        // ---- 135 精の宴：雑魚を倒すと 6 秒だけ精 +1。最大 +3 → +5
        public const float FeastSeconds = 6f;
        public static int FeastMax(int lv) => lv >= 2 ? 5 : lv == 1 ? 3 : 0;

        // ---- 136 迅翼：攻撃の間隔 0.95 → 0.75 → 0.60 秒
        public static float WispInterval(int lv) => lv >= 2 ? 0.60f : lv == 1 ? 0.75f : WispBaseInterval;

        // ---- 大共鳴（光翼 4 枚以上）：光翼が 2 倍の大きさ・当たるたびに周り 3.5m が爆ぜて 12 ダメージ・背中に金の光の輪
        public static bool WispMastery(BuildState state) => state != null && state.Count(PerkFamily.Wisp) >= BuildStates.MasteryCount;
        public static float WispSizeScale(bool mastery) => mastery ? 2f : 1f;
        public const float WispBurstRadius = 3.5f, WispBurstDamage = 12f;

        // =====================================================================================
        // 狂戦士（Berserk）：HP が減るほど強く速い。特殊攻撃 2 つ・強化 5 枚（142〜146 と しぶとさ 19）・極み。Docs/Perks.md §2〜§4。
        // 曲線・コスト・回復の上限・怒りの窓・スロー の「決まり」は BerserkLogic.cs の純粋クラス（テスト済み）、ここは段階→数値の表だけ。
        // =====================================================================================

        /// <summary>背水が働くか：狂戦士の特殊攻撃を選んでいる、または「背水の構え」を持っている。</summary>
        public static bool BerserkDesperationActive(string specialSetId, int stanceLevel) => specialSetId == "berserk" || stanceLevel > 0;

        // ---- 142 血の渇き：雑魚を倒すと最大 HP の 1.5% → 3% を回復
        public static float BloodThirstHealRatio(int lv) => lv >= 2 ? 0.03f : lv == 1 ? 0.015f : 0f;

        // ---- 極み（狂戦士 4 枚以上）：HP 25% 以下で世界が 0.85 倍に遅くなる（プレイヤーは等速）。目が赤く光り、赤い煙とオーラ（見た目は BuildVisuals）
        public static bool BerserkMastery(BuildState state) => state != null && state.Count(PerkFamily.Berserk) >= BuildStates.MasteryCount;

        // =====================================================================================
        // 雷（Thunder）：□ の連なりで帯電→落雷→連鎖。特殊攻撃 2 つ・強化 5 枚（雷の連なり 6 は据え置きで雷へ移動、162〜165）・極み。Docs/Perks.md §2〜§4。
        // 帯電・連鎖・見切りの雷・落雷の雨の時刻の「決まり」は ThunderLogic.cs（ThunderRules ほか。テスト済み）、ここは「段階→数値」の入口だけ。
        // =====================================================================================

        /// <summary>極み（雷 4 枚以上）：□ の 4 段目の締めで大落雷（半径 6m・30 ダメージ・6 秒に 1 回）。見た目は BuildVisuals の紫の稲光。</summary>
        public static bool ThunderMastery(BuildState state) => state != null && state.Count(PerkFamily.Thunder) >= BuildStates.MasteryCount;

        // =====================================================================================
        // 炎（Fire）：スキル・特殊攻撃が敵を燃やす。炎上の継続ダメージ・倒れた時の爆発・炎の線・火柱。特殊攻撃 2 つ・強化 5 枚（172〜176）・極み。
        // 炎上の表・地面の炎・爆発の順番待ちの「決まり」と、段階→数値の表は FireLogic.cs（FireRules ほか。テスト済み）。
        // =====================================================================================

        /// <summary>極み（炎 4 枚以上）：スキル・特殊攻撃が着弾点に火柱を残す（半径 2.5m・3 秒・同時 3 本・1.5 秒に 1 回）。</summary>
        public static bool FireMastery(BuildState state) => state != null && state.Count(PerkFamily.Fire) >= BuildStates.MasteryCount;

        // ---- 151 特殊の心得（共通）：特殊ゲージの溜まり 1.3 倍／3 本まで溜まる（既定 2 本 + 1）
        public static float SpecialGainScale(int lv) => lv >= 1 ? 1.3f : 1f;
        public static int SpecialExtraBars(int lv) => lv >= 2 ? 1 : 0;
        // 聖印（旧：祓い）─ 3 印で起爆＆48 ダメージ＆6.5m へ最大 2 連鎖（無傷の敵への無限ドミノ暴走を防止）
        public const int PurifyThreshold = 3, PurifySpecialMarks = 2, PurifyBurstLimit = 8, PurifyMaxChainDepth = 2;
        public const float PurifyDecaySeconds = 5f, PurifyBurstLockSeconds = 0.4f, PurifyBurstDamage = 48f;
        public const float PurifyChainRadius = 6.5f, PurifyWaveRadius = 11.5f, PurifyWaveCooldown = 5f;
        public const float PurifyStripSeconds = 5f, PurifyWaveHeal = 0.05f;

        public static int PurifyNormalMarks(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;
        // 移す印は段階 1＝1 印、段階 2＝2 印（3 印未満に抑え、既に印が付いていた敵だけ連鎖起爆する）
        public static int PurifyTransferMarks(int lv) => lv >= 2 ? 2 : lv == 1 ? 1 : 0;
        public static float PurifyBurstHeal(int lv) => lv >= 2 ? 0.03f : lv == 1 ? 0.02f : 0f;
        public static float PurifyDamageScale(int lv, bool marked) => !marked ? 1f : lv >= 2 ? 1.45f : lv == 1 ? 1.25f : 1f;
        public static int PurifyFinisherGauge(int lv) => lv >= 2 ? 8 : lv == 1 ? 5 : 0;
        public static bool PurifyMastery(BuildState state) => state != null && state.Count(PerkFamily.Purify) >= BuildStates.MasteryCount;

        // 鋼（金剛）─ 天空基準の広範囲黄金衝撃波へ強化
        public const float ShieldChargeDistance = 4f, ShieldChargePoiseScale = 3f;
        public const float SteadfastSeconds = 1.5f, SteadfastDamagePerHit = 38f;
        // 一撃の進捗は実測：シールドチャージ＝ShieldSkill01（0.40〜0.70 に盾を前へ突き出して突進）、不動の構え＝構え 1.8 秒＋ShieldAttack02（手の最速が 0.40）。
        public const float ShieldChargeStrikeAt = 0.44f, SteadfastStrikeAt = 0.74f;
        /// <summary>シールドチャージの水平のルートモーションの倍率。Play 実測：ShieldSkill01 の突進（進捗 0.8 で操作を返す）は倍率 0.75 で 3.0m＝クリップ本来で約 4.0m なので 1.0（ほぼ ShieldChargeDistance の 4m）。</summary>
        public const float ShieldChargeRootScale = 1.0f;
        public const float ShieldChargeHitRadius = 4.5f, SteadfastCounterRadius = 7.5f;
        public const float SteelGuardGaugeScale = 0.5f, SteelRiposteRadius = 5.5f;
        public const float SteelWaveRadius = 9.0f, SteelBossPoiseRatio = 0.15f, SteelReflectRatio = 0.3f;

        public static float SteelGuardDamageScale(int lv, float original) => lv >= 2 ? 0.1f : lv == 1 ? 0.2f : original;
        public static float SteelParryWindow(int lv, float original) => lv >= 2 ? 0.5f : lv == 1 ? 0.4f : original;
        public static float SteelRiposteScale(int lv) => lv >= 2 ? 1.6f : lv == 1 ? 1.3f : 1f;
        public static int SteelMemoryCap(int lv) => lv >= 1 ? 3 : 0;
        public static int SteelMemoryRetained(int lv) => lv >= 2 ? 1 : 0;
        /// <summary>【蓄剛】盾打ち一撃の威力倍率（段階 1：1.35 倍、段階 2：1.60 倍）。</summary>
        public static float SteelMemoryDamageScale(int lv) => lv >= 2 ? 1.60f : lv >= 1 ? 1.35f : 1f;
        public static float SteelGuardMoveScale(int lv) => lv >= 1 ? 1.3f : 1f;
        public static bool SteelGuardNoFlinch(int lv) => lv >= 2;
        public static bool SteelMastery(BuildState state) => state != null && state.Count(PerkFamily.Steel) >= BuildStates.MasteryCount;

        // ---------------- 無双の第 1 章だけで効く共通の 5 枚（2026-12-06。命火・連撃・覚醒・精鋭を伸ばす）
        /// <summary>【火寄せ】種火を吸い寄せる距離の倍率（段階 1：1.5 倍＝6m、段階 2：2 倍＝8m）。</summary>
        public static float EmberMagnetScale(int lv) => lv >= 2 ? 2f : lv >= 1 ? 1.5f : 1f;
        /// <summary>【とろ火】命火が時間で燃える速さの倍率（段階 1：0.85、段階 2：0.7）。被弾の削りには効かない。</summary>
        public static float SlowBurnScale(int lv) => lv >= 2 ? 0.7f : lv >= 1 ? 0.85f : 1f;
        /// <summary>【息継ぎ】連撃が途切れるまでの猶予に足す秒（無双の 2 秒に +0.5／+1）。</summary>
        public static float ComboBreathSeconds(int lv) => lv >= 2 ? 1f : lv >= 1 ? 0.5f : 0f;
        /// <summary>【名残火】覚醒に足す秒（8 秒に +2／+4。撃破で伸びる上限も同じだけ上がる）。</summary>
        public static float LingeringAwakeningSeconds(int lv) => lv >= 2 ? 4f : lv >= 1 ? 2f : 0f;
        /// <summary>【首狩り】精鋭（旧「隊長」・兵長）へのダメージの倍率（1.3／1.6）。</summary>
        public static float EliteDamageScale(int lv) => lv >= 2 ? 1.6f : lv >= 1 ? 1.3f : 1f;
        /// <summary>【返し火】パリィ成功時の命火回復・覚醒ゲージ上昇の倍率（1.4／1.8）。</summary>
        public static float ParryRewardScale(int lv) => lv >= 2 ? 1.8f : lv >= 1 ? 1.4f : 1f;
        /// <summary>【返し火】段階 2 でパリィ受付へ足す秒（+0.06s）。</summary>
        public static float ParryMasteryWindowBonus(int lv) => lv >= 2 ? 0.06f : 0f;
        /// <summary>【風足】移動とダッシュの速度倍率（1.12／1.22）。</summary>
        public static float SwiftStrideScale(int lv) => lv >= 2 ? 1.22f : lv >= 1 ? 1.12f : 1f;
        /// <summary>【大物狩り】使徒・聖骸（ボス）へのダメージ・体勢削りの倍率（1.15／1.30）。</summary>
        public static float BossSlayerScale(int lv) => lv >= 2 ? 1.30f : lv >= 1 ? 1.15f : 1f;
        /// <summary>【鉄身】受けるダメージの倍率（0.88／0.78）。</summary>
        public static float IronBodyTakenScale(int lv) => lv >= 2 ? 0.78f : lv >= 1 ? 0.88f : 1f;
        /// <summary>【勝鬨】エリア制圧・精鋭撃破時の命火回復割合（0.35／0.60）。</summary>
        public static float TriumphFlameRatio(int lv) => lv >= 2 ? 0.60f : lv >= 1 ? 0.35f : 0f;
        /// <summary>【勝鬨】エリア制圧・精鋭撃破時の覚醒ゲージ加算（25／40）。</summary>
        public static float TriumphAwakeningGain(int lv) => lv >= 2 ? 40f : lv >= 1 ? 25f : 0f;
        /// <summary>【残火の覇気】覚醒終了時の大衝撃波ダメージ（40／80）。</summary>
        public static float AwakeningFinaleDamage(int lv) => lv >= 2 ? 80f : lv >= 1 ? 40f : 0f;
        /// <summary>【残火の覇気】段階 2 の覚醒終了時命火回復割合（0.15）。</summary>
        public static float AwakeningFinaleHealRatio(int lv) => lv >= 2 ? 0.15f : 0f;
        /// <summary>【一閃の極意】通常攻撃 4 段目の威力倍率（1.25／1.50）。</summary>
        public static float FinisherMasteryScale(int lv) => lv >= 2 ? 1.50f : lv >= 1 ? 1.25f : 1f;
        /// <summary>【体幹砕き】ブレイク／ダウン中のボスへの与ダメージ倍率（1.30／1.60）。</summary>
        public static float StaggerCrusherScale(int lv) => lv >= 2 ? 1.60f : lv >= 1 ? 1.30f : 1f;
        /// <summary>【体幹砕き】体勢崩し時の命火回復割合（0.10）。</summary>
        public static float StaggerCrusherHealRatio(int lv) => lv >= 1 ? 0.10f : 0f;
        /// <summary>【疾風連撃】熾火フィーバー中の移動・攻撃速度倍率（1.10／1.20）。</summary>
        public static float FeverRushSpeedScale(int lv) => lv >= 2 ? 1.20f : lv >= 1 ? 1.10f : 1f;
        /// <summary>【気迫】覚醒ゲージの上昇倍率（1.20／1.40）。</summary>
        public static float SwiftChargeScale(int lv) => lv >= 2 ? 1.40f : lv >= 1 ? 1.20f : 1f;
        /// <summary>【熾火返し】種火を拾った時の命火回復倍率（1.25／1.50）。</summary>
        public static float EmberBurstScale(int lv) => lv >= 2 ? 1.50f : lv >= 1 ? 1.25f : 1f;

        /// <summary>【共鳴・大共鳴の攻撃力ボーナス】同じ系統を 2 枚（共鳴）で +15%、4 枚（大共鳴）で +30%。</summary>
        public static float ResonanceDamageScale(BuildState state)
        {
            if (state == null || !state.HasDominant) return 1f;
            return state.Tier == ResonanceTier.Mastery ? 1.30f : state.Tier == ResonanceTier.Resonance ? 1.15f : 1f;
        }
    }
}

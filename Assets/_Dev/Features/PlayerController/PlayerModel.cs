using System;
using R3;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// プレイヤーの移動チューニング値。
    /// View に [SerializeField] で持たせて Inspector で調整 → Model.Tick へ毎フレーム渡す。
    /// 「ロジック（Model）」と「数値（デザイナー調整）」を分離するための入れ物。
    /// struct にしているのは値型で気軽にコピー＆テストから直接渡せるため。
    /// </summary>
    [Serializable]
    public struct PlayerMoveSettings
    {
        [Tooltip("通常移動の最高速度 (m/s)。BlendTree の Run しきい値に合わせる")]
        public float RunSpeed;

        [Tooltip("スプリント時の最高速度 (m/s)。BlendTree の Sprint しきい値に合わせる")]
        public float SprintSpeed;

        [Tooltip("進行方向へ向き直る速さ (度/秒)")]
        public float RotationSpeedDeg;

        [Tooltip("重力の大きさ (m/s^2、正の値で指定)。接地を安定させるため少し強めが扱いやすい")]
        public float Gravity;

        [Range(0.5f, 3f)]
        [Tooltip("移動アニメ（Idle/Walk/Run の BlendTree とガード移動）の再生速度倍率。Animator の MoveAnimSpeed(Float) に流す。" +
                 "上げるときは RunSpeed/SprintSpeed も同じ比率で上げないと足が地面を滑って見える")]
        public float LocomotionAnimSpeed;

        /// <summary>Inspector 未設定時の初期値。アクションゲーム的にやや機敏な設定。</summary>
        public static PlayerMoveSettings Default => new PlayerMoveSettings
        {
            // 2026-11-16 試遊 4「全体的にもっと速く（ストレスを減らす）」：走り 4.0 → 4.6（+15%）、ダッシュ 6.5 → 7.4（+14%）。
            // 試遊 5「走りが小走り・ダッシュが早回し」：走りは Frank 剣盾 Run02（5.0m/s のクリップを 4.6m/s＝0.92 倍）、ダッシュは Sword2 Turbo2（11.2m/s のクリップ）。
            // 7.4m/s だと 0.66 倍で歩幅の大きい足がゆっくり回るだけなので、ダッシュを 8.8m/s に上げて約 0.79 倍で再生（比を保つ＝足が滑らない）。
            // アニメの再生はブレンドツリーの子ごとの timeScale（＝速さ÷クリップ本来の速さ）で合わせる（WarriorMovesetApplier の定数と同じ値）。
            RunSpeed = 5.8f,
            SprintSpeed = 11.2f,     // Sword2 Turbo2 クリップ本来の速さ（11.2m/s）で爽快に疾走
            RotationSpeedDeg = 1000f, // 720 → 1000：半回転 0.18 秒。切り返しのもたつきを減らす
            Gravity = 20f,           // 実重力(9.81)より強め。接地を貼り付かせる用途
            LocomotionAnimSpeed = 1.12f, // 走り・疾走の速さに合わせて足滑りを防ぐ
        };
    }

    /// <summary>
    /// 攻撃コンボのチューニング値。Move 同様 View に [SerializeField] で持たせて Inspector 調整する。
    ///
    /// コンボ判定は「実際のアニメ再生進捗(normalizedTime, 0..1)」に同期させる。
    /// 固定の再生時間を推測する方式（旧 StepDuration）はクリップ長のばらつきで Model と Animator が
    /// 乖離し、「3→4 が繋がらない」「攻撃後に棒立ちのまま動く」といった不具合を生んだため廃止した。
    /// 進捗は View が Animator から取得して Model へ渡す（Model 自体は Unity 非依存のまま）。
    ///
    /// しきい値の意味：
    ///   - ChainPointXtoY: X 段目を再生中、先行入力があるとき「クリップのこの進捗で即 Y 段目へ繋ぐ」点。
    ///     小さいほどキビキビ繋がる（スナッピー）。段ごとにクリップ長が違うので段別に持たせている
    ///     （例: Attack2 のクリップが長いと一律値では 2→3 だけ遅く感じるため、そこだけ下げられる）。
    ///   - EndPointNormalized: 次段が無いとき「クリップのこの進捗でコンボ終了」点（≒クリップ終端）。
    /// </summary>
    [Serializable]
    public struct PlayerAttackSettings
    {
        [Range(0f, 1f)]
        [Tooltip("1段目→2段目へ繋ぐ進捗 (0..1)。小さいほど早く＝キビキビ繋がる")]
        public float ChainPoint1to2;

        [Range(0f, 1f)]
        [Tooltip("2段目→3段目へ繋ぐ進捗 (0..1)。小さいほど早く繋がる")]
        public float ChainPoint2to3;

        [Range(0f, 1f)]
        [Tooltip("3段目→4段目へ繋ぐ進捗 (0..1)。小さいほど早く繋がる")]
        public float ChainPoint3to4;

        [Range(0f, 1f)]
        [Tooltip("次段が無いときコンボ終了する進捗 (0..1)。クリップ終端に近い値")]
        public float EndPointNormalized;

        [Range(0.5f, 3f)]
        [Tooltip("攻撃クリップの再生速度倍率。1=等速、>1 で速く。Animator の AttackSpeed(Float) に流す。" +
                 "段送り/終了は normalizedTime 同期なので、速度を変えてもコンボ判定は自動追従（ChainPoint 再調整不要）")]
        public float AttackSpeed;

        [Tooltip("コンボの最大段数。SS_Attack1〜4 に合わせて 4")]
        public int MaxCombo;

        [Tooltip("安全弁: 進捗が取れない誤設定でも soft-lock しないよう、この秒数を超えたら強制解決")]
        public float MaxAttackSeconds;

        // --- ヒット判定（当たり区間とダメージ）---
        // 当たり区間は「クリップ進捗(normalizedTime)の開始〜終了」で持つ（x=開始, y=終了）。
        // 段送りと同じく実アニメ進捗に同期するので、AttackSpeed を変えても区間の再調整は不要。
        // Animation Event を使わないのは、ThirdParty の FBX インポート設定を書き換えずに済ませるため。
        // 【注意】次段へ繋ぐ ChainPoint より前に区間を終えること。ChainPoint を先に越えると
        //         当たる前に次段へ移ってしまい、その段は空振りになる。

        [Tooltip("1段目の当たり区間 (x=開始, y=終了 の進捗 0..1)")]
        public Vector2 HitWindow1;

        [Tooltip("2段目の当たり区間 (x=開始, y=終了)。ChainPoint2to3 より前に終えること")]
        public Vector2 HitWindow2;

        [Tooltip("3段目の当たり区間 (x=開始, y=終了)")]
        public Vector2 HitWindow3;

        [Tooltip("4段目の当たり区間 (x=開始, y=終了)")]
        public Vector2 HitWindow4;

        [Tooltip("4段目の蹴りの当たり区間 (x=開始, y=終了)。通常コンボ（SS_Attack4）は剣を振った後に蹴るので、足にも当たり判定を出す。(0,0) なら蹴り無し")]
        public Vector2 KickWindow4;

        [Tooltip("通常コンボの踏み込み（ルートモーションの水平移動）の倍率。1 で等倍。縮めると足が滑るので基本は 1")]
        public float RootMotionScale;

        [Header("ダッシュ攻撃（スプリント中の攻撃＝段 5）")]
        [Tooltip("ダッシュ攻撃の当たり区間 (x=開始, y=終了)")]
        public Vector2 HitWindow5;

        [Tooltip("ダッシュ攻撃の剣閃区間")]
        public Vector2 TrailWindow5;

        [Tooltip("ダッシュ攻撃のダメージ")]
        public float Damage5;

        [Tooltip("ダッシュ攻撃から通常コンボの 2 段目へ繋ぐ進捗")]
        public float ChainPointDash;

        [Tooltip("ダッシュ攻撃を終えて操作を返す進捗。0 以下なら EndPointNormalized（共通）。2026-11-15 試遊で候補クリップごとに持たせた")]
        public float EndPointDash;

        [Header("致命の反撃（パリィ成功後の攻撃＝段 6）")]
        public Vector2 HitWindow6;
        public Vector2 TrailWindow6;
        public float Damage6;

        // --- 剣閃（ウェポントレイル）を出す区間 ---
        // 現場の定番（Unreal の Anim Notify State / Unity の Animation Event）と同じく「モーションごとに区間を指定」する。
        // 刃の速度だけで判定するとテイクバック（振りかぶり）も速いので出てしまうため、本振りの区間を明示する。
        // 当たり区間より少し広め（振り出しの弧から見せ、振り抜きで消す）が目安。

        [Tooltip("1段目の剣閃区間 (x=開始, y=終了 の進捗 0..1)。テイクバックを含めないこと")]
        public Vector2 TrailWindow1;

        [Tooltip("2段目の剣閃区間 (x=開始, y=終了)")]
        public Vector2 TrailWindow2;

        [Tooltip("3段目の剣閃区間 (x=開始, y=終了)")]
        public Vector2 TrailWindow3;

        [Tooltip("4段目の剣閃区間 (x=開始, y=終了)")]
        public Vector2 TrailWindow4;

        [Tooltip("1段目のダメージ")]
        public float Damage1;

        [Tooltip("2段目のダメージ")]
        public float Damage2;

        [Tooltip("3段目のダメージ")]
        public float Damage3;

        [Tooltip("4段目のダメージ（締めの一撃なので重め）")]
        public float Damage4;

        /// <summary>段の蹴りの当たり区間（今は 4 段目だけ）。蹴りが無ければ「決して当たらない」区間 (2,2)。</summary>
        public readonly Vector2 GetKickWindow(int step)
        {
            if (step == 4 && KickWindow4.y > KickWindow4.x) return KickWindow4;
            return new Vector2(2f, 2f);
        }

        /// <summary>段(1..4)の当たり区間を返す。範囲外は「決して当たらない」区間 (2,2)。</summary>
        public readonly Vector2 GetHitWindow(int step)
        {
            switch (step)
            {
                case 1: return HitWindow1;
                case 2: return HitWindow2;
                case 3: return HitWindow3;
                case 4: return HitWindow4;
                case PlayerModel.DashAttackStep: return HitWindow5;
                case PlayerModel.RiposteStep: return HitWindow6;
                default: return new Vector2(2f, 2f); // 進捗は 0..1 なので 2 には届かない
            }
        }

        /// <summary>段(1..4)の剣閃区間を返す。範囲外は「決して出ない」区間 (2,2)。</summary>
        public readonly Vector2 GetTrailWindow(int step)
        {
            switch (step)
            {
                case 1: return TrailWindow1;
                case 2: return TrailWindow2;
                case 3: return TrailWindow3;
                case 4: return TrailWindow4;
                case PlayerModel.DashAttackStep: return TrailWindow5;
                case PlayerModel.RiposteStep: return TrailWindow6;
                default: return new Vector2(2f, 2f);
            }
        }

        /// <summary>段(1..4)のダメージを返す。範囲外は 0。</summary>
        public readonly float GetDamage(int step)
        {
            switch (step)
            {
                case 1: return Damage1;
                case 2: return Damage2;
                case 3: return Damage3;
                case 4: return Damage4;
                case PlayerModel.DashAttackStep: return Damage5;
                case PlayerModel.RiposteStep: return Damage6;
                default: return 0f;
            }
        }

        /// <summary>
        /// 「今いる段 currentStep」から次段へ繋ぐための進捗しきい値を返す。
        /// 4 段目（もう次が無い）など対象外は 1f を返し、早期チェインが起きないようにする。
        /// </summary>
        public readonly float GetChainPoint(int currentStep)
        {
            switch (currentStep)
            {
                case 1: return ChainPoint1to2;
                case 2: return ChainPoint2to3;
                case 3: return ChainPoint3to4;
                case PlayerModel.DashAttackStep: return ChainPointDash;
                default: return 1f;
            }
        }

        /// <summary>
        /// 通常攻撃（□）の初期値：CombatGirls の SS_Attack1〜4（Animator の Attack1〜4）。
        /// ダッシュ攻撃（段 5）と致命の反撃（段 6）の値もここに持つ（どちらのコンボからでも同じ）。
        /// </summary>
        public static PlayerAttackSettings Default
        {
            get
            {
                var s = HeavyDefault; // ダッシュ攻撃・致命の反撃の値は強攻撃と共通
                // 【ARPG Warrior の Attack_Combo1〜4（2026-11-16）】剣先の速さを手の位置から 50 分割で実測（クリップ進捗 0..1）：
                //   Combo1 本振り 0.36〜0.46（104m/s、手前の 0.26〜0.34 は振りかぶり）／Combo2 0.38〜0.48／Combo3 0.46〜0.52（短く鋭い）／
                //   Combo4 0.36〜0.50（二段に分かれる 60→86m/s）。戻りは 0.55 以降の剣先が 15m/s 以下の構え直し。
                // 当たり区間は本振りを少し広げ、次段へ繋ぐ点は区間が閉じた直後（先に越えると空振りになる）。4 段目も剣＝蹴りは無い。
                s.ChainPoint1to2 = 0.55f;
                s.ChainPoint2to3 = 0.55f;
                s.ChainPoint3to4 = 0.60f;
                s.EndPointNormalized = 0.80f; // 4 段目は 0.52 以降が戻り。0.80 で構えに戻して操作を返す（試遊 4：0.85 → 0.80）
                s.HitWindow1 = new Vector2(0.32f, 0.50f); // 本振りより少し広め（編集中の低フレームレートでも窓を取りこぼさない）
                s.HitWindow2 = new Vector2(0.34f, 0.52f);
                s.HitWindow3 = new Vector2(0.43f, 0.56f); // 3 段目は盾での体当たり（剣ではない）。左手＝盾の速さが 0.46〜0.50 に 62m/s の山（体ごと 2m 突き出す）
                s.HitWindow4 = new Vector2(0.33f, 0.54f);
                s.KickWindow4 = Vector2.zero; // 4 段目は剣（ARPG）。蹴りの当たりは出さない
                s.TrailWindow1 = new Vector2(0.30f, 0.52f);
                s.TrailWindow2 = new Vector2(0.32f, 0.54f);
                s.TrailWindow3 = new Vector2(0.38f, 0.58f);
                s.TrailWindow4 = new Vector2(0.31f, 0.56f);
                return s;
            }
        }

        /// <summary>強攻撃（△）の初期値：Frank Sword2 のコンボ（Animator の HAttack1〜4）。</summary>
        public static PlayerAttackSettings HeavyDefault => new PlayerAttackSettings
        {
            // 【Frank Sword2 のモーション（HAttack1〜3＝Combo08_1〜3、HAttack4＝Combo07_3、Attack5＝Running_Attack01）】
            // 当たり区間・剣閃区間は、剣を手に持たせた状態で剣先の速さを実測し、最大の 35% を超える区間を少し広げた値。
            // 次段へ繋ぐ進捗は当たり区間が閉じた直後（振り抜いたらすぐ次を振れる＝キビキビ）。
            ChainPoint1to2 = 0.42f,     // Combo08_1：振り 0.18〜0.38
            ChainPoint2to3 = 0.36f,     // Combo08_2：振り 0.15〜0.28
            ChainPoint3to4 = 0.40f,     // Combo08_3：振り 0.25〜0.30
            EndPointNormalized = 0.70f, // 振り抜いた後の戻りの後半はカットして移動へ戻す（パックのモーションは戻りが長い）。試遊 4：0.75 → 0.70
            AttackSpeed = 1.55f,        // 試遊 4「全体的に速く」：1.3 → 1.55（約 +19%）。段送り・終了は normalizedTime 同期なので他の再調整は不要
            MaxCombo = 4,
            MaxAttackSeconds = 3f,      // 1 段が 3 秒を超えることはまず無い。保険

            HitWindow1 = new Vector2(0.24f, 0.40f), // ARPG Warrior_Attack_Heavy1（単発）：剣先の山 0.26〜0.38（93m/s）。その前の 0.14〜0.18 は振りかぶり
            HitWindow2 = new Vector2(0.12f, 0.33f),
            HitWindow3 = new Vector2(0.20f, 0.38f),
            HitWindow4 = new Vector2(0.32f, 0.52f), // Combo07_3（締めの大振り）：振り 0.38〜0.45
            TrailWindow1 = new Vector2(0.22f, 0.43f),
            TrailWindow2 = new Vector2(0.10f, 0.36f),
            TrailWindow3 = new Vector2(0.17f, 0.42f),
            TrailWindow4 = new Vector2(0.30f, 0.56f),
            Damage1 = 10f,
            Damage2 = 10f,
            Damage3 = 12f,
            Damage4 = 20f, // 締めは重く
            // Running_Attack01_RootMotion（前へ進む版）：振り 0.23〜0.30。その場で振る版（0.58〜0.68）とはタイミングが違うので注意。
            HitWindow5 = new Vector2(0.18f, 0.36f),
            TrailWindow5 = new Vector2(0.15f, 0.40f),
            Damage5 = 15f,
            ChainPointDash = 0.42f,
            HitWindow6 = new Vector2(0.30f, 0.47f),  // ARPG Attack_Heavy2（2026-11-16）：剣先の山 0.33〜0.37（102m/s）、25% 超は 0.32〜0.45。前へ 2.7m 踏み込む
            TrailWindow6 = new Vector2(0.28f, 0.48f),
            Damage6 = 50f,                           // 致命の反撃。45 では弱く 75 では強過ぎた（2026-11-15 試遊「パリィが強い」で 75 → 50）
            RootMotionScale = 1f,     // 踏み込みは等倍（縮めると足が滑る）。敵を通り過ぎないよう「敵の手前で止まる」処理で抑える
        };
    }

    /// <summary>
    /// 回避（ドッジ / QuickShift）のチューニング値。Move/Attack と同様 View に [SerializeField] で持たせる。
    ///
    /// 回避は攻撃コンボと同じく「実アニメの再生進捗(normalizedTime)」に終了を同期させる
    /// （固定時間推測だとクリップ長と乖離して棒立ち残り等のバグになるため）。
    /// 回避は段送りが無い 1 ショットなので、しきい値は「終了進捗」だけでよい。
    /// </summary>
    [Serializable]
    public struct PlayerEvadeSettings
    {
        [Range(0f, 1f)]
        [Tooltip("回避クリップのこの進捗(0..1)に達したらロコモーションへ復帰する。クリップ終端に近い値")]
        public float EndPointNormalized;

        [Tooltip("安全弁: 進捗が取れない誤設定でも soft-lock しないよう、この秒数を超えたら強制終了")]
        public float MaxEvadeSeconds;

        [Range(0.5f, 3f)]
        [Tooltip("回避クリップの再生速度倍率。Animator の EvadeSpeed(Float) に流す。上げると同じ距離を短い時間で動く（鋭くなる）。" +
                 "終了は normalizedTime 同期なので EndPoint の再調整は不要")]
        public float EvadeSpeed;

        [Tooltip("回避の移動距離の倍率。回避中のルートモーション（クリップに入っている移動量）にこの値を掛ける。" +
                 "再生速度では距離は変わらないので、ブリンクの距離はこちらで伸ばす")]
        public float DistanceScale;

        /// <summary>Inspector 未設定時の初期値。</summary>
        public static PlayerEvadeSettings Default => new PlayerEvadeSettings
        {
            // QuickShift は短いダッシュ。クリップ終盤の戻り(硬直)モーションは見せず、60% で
            // ロコモーションへ復帰させてキビキビ動けるようにする（踏み込みは 0.6 までで十分成立する）。
            EndPointNormalized = 0.6f,
            MaxEvadeSeconds = 2f, // 回避が 2 秒を超えることはまず無い。保険
            EvadeSpeed = 1.3f,    // 少し速めに再生してキレを出す
            // 試遊 4「回避がもっさり・転がりで短い」：元の QuickShift のブリンクへ戻した。クリップ自体は約 1.5m しか動かないので
            // ルートモーションを伸ばして 1 回で約 3.9m（1.5 は短すぎ、長すぎても困る）。依頼書は 2.5 倍だったが、Play 実測では
            // 2.5 倍で前 4.44／後 5.42／左 5.86／右 4.45m と届き過ぎたので、前・右 1.78m/倍 × 2.2 ≒ 3.9m に合わせ、
            // 後ろ・左は BlinkDirectionBalance で縮める。
            DistanceScale = 2.2f,
        };
    }

    /// <summary>
    /// ガード（防御スタンス）のチューニング値。Move/Attack/Evade と同様 View に [SerializeField] で持たせる。
    ///
    /// ガードは攻撃/回避のような一過性アクションではなく「持続モード」。通常移動の上に被せ、
    /// 移動速度を抑え、停止中はカメラ前方へ向き直る（その間 TurnL/R アニメを再生する）。
    /// </summary>
    [Serializable]
    public struct PlayerGuardSettings
    {
        [Tooltip("ガード中の移動上限速度 (m/s)。通常 Run より遅め。SP_Walk/Run の閾値に合わせる")]
        public float GuardSpeed;

        [Tooltip("ガード停止中にカメラ前方へ向き直る回頭速度 (度/秒)。TurnL/R アニメの体感に合わせる")]
        public float TurnSpeedDeg;

        [Tooltip("カメラ前方との角度がこれ未満なら『揃った』とみなし、回頭アニメを出さず Idle に戻す (度)")]
        public float TurnDeadzoneDeg;

        [Header("パリィ")]
        [Tooltip("ガードを押してからこの秒数の間に正面から近接攻撃を受けると弾く（パリィ）")]
        public float ParryWindowSeconds;

        [Tooltip("パリィ成功後、この秒数の間に攻撃すると致命の反撃（攻撃段 6）")]
        public float RiposteWindowSeconds;

        [Tooltip("パリィのモーション（Parry1）のこの進捗で操作を返す")]
        public float ParryEndPoint;

        [Tooltip("安全弁：パリィのモーションの進捗が取れない時、この秒数で操作を返す")]
        public float MaxParrySeconds;

        /// <summary>Inspector 未設定時の初期値。</summary>
        public static PlayerGuardSettings Default => new PlayerGuardSettings
        {
            GuardSpeed = 2.5f,       // 通常 Run(4) より遅い「ガード歩き」
            TurnSpeedDeg = 360f,     // 180度を約0.5秒で。TurnL/R クリップの体感に近い
            TurnDeadzoneDeg = 10f,   // ±10度以内は揃ったとみなす（微小なカメラ揺れでジッタらせない）
            ParryWindowSeconds = 0.15f,  // 0.2→0.3 秒（2026-10-02）としたが、2026-11-15 試遊「パリィが強い」で 0.15 秒に
            RiposteWindowSeconds = 2.5f,
            ParryEndPoint = 0.85f,       // ARPG Parry（0.5 秒。弾く振りは 0〜0.17、以降は構え直し）。0.85＝約 0.43 秒で操作を返す（旧 Parry1 1.17 秒×0.6≒0.7 秒より短く）
            MaxParrySeconds = 1.5f,
        };
    }

    /// <summary>
    /// 特殊スキル（SS_Sp_Skill1〜3）のチューニング値。攻撃/回避と同じ一過性アクションとして実装する。
    ///
    /// 終了は実アニメ進捗(normalizedTime)に同期（攻撃/回避と同様、固定時間推測による乖離を避ける）。
    /// スキル毎にクールダウン秒を持ち、再発動を制限する。
    /// </summary>
    [Serializable]
    public struct PlayerSkillSettings
    {
        [Tooltip("Skill1 のクールダウン秒")]
        public float Cooldown1;

        [Tooltip("Skill2 のクールダウン秒")]
        public float Cooldown2;

        [Tooltip("Skill3 のクールダウン秒")]
        public float Cooldown3;

        [Range(0f, 1f)]
        [Tooltip("スキルクリップのこの進捗(0..1)でロコモーションへ復帰する。クリップ終端に近い値")]
        public float EndPointNormalized;

        [Tooltip("安全弁: 進捗が取れない誤設定でも soft-lock しないよう、この秒数を超えたら強制終了")]
        public float MaxSkillSeconds;

        [Tooltip("特殊攻撃の枠（スキル番号 12〜15）を終えて操作を返す進捗。スキルより早め（戻りの長い所をカット）。0 以下なら 0.85")]
        public float ChargeEndPointNormalized;

        [Range(0.5f, 3f)]
        [Tooltip("スキルクリップの再生速度倍率。Animator の SkillSpeed(Float) に流す。終了は normalizedTime 同期なので EndPoint 再調整は不要")]
        public float SkillSpeed;

        /// <summary>スキル番号(1..3)に対応するクールダウン秒を返す。範囲外は 0。</summary>
        public readonly float GetCooldown(int index)
        {
            switch (index)
            {
                case 1: return Cooldown1;
                case 2: return Cooldown2;
                case 3: return Cooldown3;
                default: return 0f;
            }
        }

        /// <summary>Inspector 未設定時の初期値。</summary>
        public static PlayerSkillSettings Default => new PlayerSkillSettings
        {
            // 撃てるかどうかは気力（PlayerResourceSettings のコスト）で決める。ここは連打防止だけの短い間隔。
            Cooldown1 = 1f,
            Cooldown2 = 1f,
            Cooldown3 = 1f,
            EndPointNormalized = 0.9f, // ほぼ最後まで再生してから復帰（必殺技は見せ切る）
            MaxSkillSeconds = 4f,      // 1 スキルが 4 秒を超えることはまず無い。保険
            ChargeEndPointNormalized = 0.85f,
            SkillSpeed = 1.2f,         // 少し速め（必殺技は見せたいので攻撃ほどは上げない）
        };
    }

    /// <summary>
    /// プレイヤー移動の「計算」だけを担う純粋 C# クラス（MonoBehaviour ではない）。
    ///
    /// 役割:
    ///   - 入力方向 + 接地状態 + 設定値 から「今フレームの移動量(Vector3)」を求める
    ///   - 重力による垂直速度を内部状態として積分し、接地を安定させる
    ///   - Animator 用の状態（平面速度）を ReactiveProperty で公開する
    ///
    /// Unity に依存しない（Vector3/Mathf は使うが MonoBehaviour ではない）ので、
    /// EditMode テストから直接 new して Tick を呼び、速度計算を検証できる。
    ///
    /// ジャンプ・空中攻撃は別ファイルの空中 FSM（PlayerModel.Air.cs）。空中にいる間は移動量を丸ごとそちらが決める。
    /// 地上では重力で僅かに下へ押し付けて isGrounded を安定させ、坂を降りられるようにしている。
    ///
    /// 攻撃コンボもこのクラスが「時間ベースの FSM」として管理する（<see cref="AttackStep"/>）。
    /// Animator には「今どの段か(step)」だけを伝え、再生タイミング・段送り・終了はすべて
    /// ここで決める。こうすると Animator 側は薄くでき、コンボ判定を EditMode テストできる。
    /// </summary>
    public sealed partial class PlayerModel : IDisposable
    {
        /// <summary>水平移動の速さ (m/s)。Animator の "Speed"(BlendTree) に流す。</summary>
        public ReadOnlyReactiveProperty<float> PlanarSpeed => _planarSpeed;

        /// <summary>
        /// 現在の攻撃段（0 = 非攻撃 / 1..MaxCombo = 攻撃中の段）。
        /// Presenter がこれを監視し、変化したら Animator の再生段切替と Root Motion ON/OFF を行う。
        /// </summary>
        public ReadOnlyReactiveProperty<int> AttackStep => _attackStep;

        /// <summary>
        /// 現在の回避方向（0 = 非回避 / 1=前F, 2=後B, 3=左L, 4=右R）。キャラの向き基準の4分割。
        /// Presenter がこれを監視し、変化したら Animator の回避ステート切替と Root Motion ON/OFF を行う。
        /// </summary>
        public ReadOnlyReactiveProperty<int> EvadeDir => _evadeDir;

        /// <summary>
        /// ガード（防御スタンス）中か。Presenter がこれを監視し、Animator の Guard サブステート切替や
        /// 停止中の回頭処理に使う。攻撃/回避中は false（アクションでガード解除）。
        /// </summary>
        public ReadOnlyReactiveProperty<bool> IsGuarding => _isGuarding;

        /// <summary>
        /// 現在発動中の特殊スキル（0 = 非発動 / 1..3 = SS_Sp_Skill1〜3）。
        /// Presenter が変化を監視し、Animator のスキルステート切替と Root Motion ON/OFF を行う。
        /// </summary>
        public ReadOnlyReactiveProperty<int> SkillIndex => _skillIndex;

        /// <summary>
        /// 今フレーム、剣の当たり判定を有効にすべきか。攻撃中で、現在段のクリップ進捗が当たり区間内のとき true。
        /// 毎フレーム Presenter がポーリングして View の剣判定に渡すだけなので、ReactiveProperty にはしない
        /// （変化通知が要らない＆毎フレーム値が変わりうるものを Reactive にしても購読コストが増えるだけ）。
        /// </summary>
        public bool IsHitActive { get; private set; }

        /// <summary>
        /// 「一振り」を区別する通し番号。攻撃段が始まる（1 段目開始・次段へ送る）たびに 1 増える。
        /// 攻撃側の多段ヒット防止（HitRegistry）が「番号が変わったら新しい振り」と判断するのに使う。
        /// </summary>
        public int SwingId { get; private set; }

        /// <summary>このフレームに蹴りの当たり判定を出すか（通常コンボ 4 段目の蹴りの区間）。</summary>
        public bool IsKickActive { get; private set; }

        /// <summary>通常コンボ 4 段目（SS_Attack4）の蹴りの区間（足の高さと速さを実測）。</summary>
        public static readonly Vector2 KickWindowLight4 = new Vector2(0.22f, 0.50f); // 左足の上段蹴り：足が上がる 0.22〜0.50（速さの山 0.27、高さ 1m）

        // ---------------------------------------------------------------- 回復薬の短い上半身ジェスチャ（2026-11-28 試遊「回復の際にモーション出るのストレス」）
        // 回復は押した瞬間に始まり（GameFlowPresenter の _healRemaining）、動きは一切縛らない。飲むモーションは見た目だけの
        // 約 0.3 秒の上半身ジェスチャ（Animator の UpperBody レイヤー）で、攻撃・回避・スキル・ジャンプ・ガード・ダッシュを
        // 入れたら即座に切れる（回復は続く）。以前の「ScriptedAction.Drink（動作ロック・歩きまで・被弾で回復キャンセル）」は廃止。

        /// <summary>飲むジェスチャの長さ(秒)。</summary>
        public const float DrinkGestureSeconds = 0.3f;

        /// <summary>飲むジェスチャ中か（見た目だけ。ボスの「回復を咎める」頭脳もこの窓で見る）。</summary>
        public bool IsDrinkGesture => _drinkGestureTimer > 0f;

        /// <summary>ジェスチャを始めるたびに増える番号（Presenter が Animator へ伝える合図）。</summary>
        public int DrinkGestureSerial { get; private set; }

        float _drinkGestureTimer;

        /// <summary>
        /// 飲むジェスチャを始める（見た目だけ）。何かしている最中（攻撃・回避・スキル・被弾・空中・ガード・決まった動作）は始めない＝回復だけ入る。
        /// 始めたら true。
        /// </summary>
        public bool TryStartDrinkGesture()
        {
            if (_isDead.Value || ScriptedAction != PlayerScriptedAction.None || _attackStep.Value != 0 || _evadeDir.Value != 0
                || _skillIndex.Value != 0 || _hitReactDir.Value != 0 || IsParrying || _isGuarding.Value
                || _airAction.Value != PlayerAirAction.None) return false;
            _drinkGestureTimer = DrinkGestureSeconds;
            DrinkGestureSerial++;
            return true;
        }

        /// <summary>ジェスチャの時間を進め、何か操作・行動が始まったら切る（Tick の最初に呼ぶ）。</summary>
        void TickDrinkGesture(float deltaTime, bool interrupt)
        {
            if (_drinkGestureTimer <= 0f) return;
            if (interrupt || _isDead.Value || _attackStep.Value != 0 || _evadeDir.Value != 0 || _skillIndex.Value != 0
                || _hitReactDir.Value != 0 || ScriptedAction != PlayerScriptedAction.None || _airAction.Value != PlayerAirAction.None)
            {
                _drinkGestureTimer = 0f;
                return;
            }
            _drinkGestureTimer = Mathf.Max(0f, _drinkGestureTimer - deltaTime);
        }

        /// <summary>
        /// 剣を「本振り」している最中か（現在段のクリップ進捗が剣閃区間 TrailWindowN 内）。
        /// 剣閃（ウェポントレイル）の ON/OFF に使う。テイクバックや振り抜き後の戻りでは false。
        /// IsHitActive と違い、演出側（CombatVfxDirector）が変化だけを購読したいので ReactiveProperty にする。
        /// </summary>
        public ReadOnlyReactiveProperty<bool> IsSwinging => _isSwinging;

        readonly ReactiveProperty<bool> _isSwinging = new(false);

        /// <summary>
        /// スプリント（L3 トグル）で走っている最中か。走りエフェクト（集中線・砂煙の量）の切り替えに使う。
        /// 内部のトグル状態 _sprintActive をそのまま公開する（停止・ガード・アクションで自動的に false に戻る）。
        /// </summary>
        public ReadOnlyReactiveProperty<bool> IsSprinting => _isSprinting;

        readonly ReactiveProperty<bool> _isSprinting = new(false);

        /// <summary>
        /// 被弾リアクション中の向き（0 = 被弾中でない / 1 = 左から(Hit_L) / 2 = 右から(Hit_R)）。
        /// 被弾は最優先の割り込みで、攻撃・回避・スキルを打ち切り、終わるまで入力を受け付けない。
        /// </summary>
        public ReadOnlyReactiveProperty<int> HitReactDir => _hitReactDir;

        /// <summary>
        /// 被弾した回数（のけぞり直しの合図）。被弾中にもう一発食らうと HitReactDir は同じ値のままで
        /// 変化通知が流れないため、Presenter はこの数の変化で「のけぞりを最初から再生し直す」を判断する。
        /// </summary>
        public int HitReactionCount { get; private set; }

        /// <summary>死亡中か。死亡中は一切の操作・移動を受け付けない（HP は PlayerHealthModel が持つ）。</summary>
        public ReadOnlyReactiveProperty<bool> IsDead => _isDead;

        readonly ReactiveProperty<int> _hitReactDir = new(0);
        readonly ReactiveProperty<bool> _isDead = new(false);

        // 被弾リアクションの安全弁タイマー（進捗が取れない誤設定でも操作を返すため）。
        float _hitSafetyTimer;

        // 直近フレームの回避クリップ進捗。回避の無敵時間の判定（IsInvulnerable）に使う。
        float _lastEvadeNormalizedTime = -1f;
        readonly ReactiveProperty<float> _planarSpeed = new(0f);
        readonly ReactiveProperty<int> _attackStep = new(0);
        readonly ReactiveProperty<int> _evadeDir = new(0);
        readonly ReactiveProperty<bool> _isGuarding = new(false);
        readonly ReactiveProperty<int> _skillIndex = new(0);

        /// <summary>今のコンボが強攻撃（△＝Frank のコンボ）か。Animator は同じ段番号で Attack/HAttack を切り替える。</summary>
        public bool IsHeavyCombo => _heavyCombo;

        bool _heavyCombo;
        bool _bufferedHeavy;

        /// <summary>
        /// 前方の一番近い敵までの水平距離(m)（Presenter が攻撃中に毎フレーム入れる。いなければ無限大）。
        /// 攻撃の踏み込みはこの手前 AttackStopDistance で止める＝敵を通り過ぎない（踏み込みを縮めると足が滑るため、止める方式）。
        /// </summary>
        public float ForwardClearance { get; set; } = float.PositiveInfinity;

        /// <summary>
        /// 通常移動の速さの上限(m/s)（スプリント中は効かない）。Presenter がロックオン中に歩きの速さを入れる。
        /// 【なぜ】敵を向いたまま横へ秒速 4m で走ると、体の向きと移動方向が 90° ずれたまま高速で動くので、どう合わせても滑って見えた。
        /// ソウルライクの定番どおり、ロックオン中は歩き（間合いを測る動き）にして、詰める・離れる時はスプリントで走る。
        /// </summary>
        public float MoveSpeedCap { get; set; } = float.PositiveInfinity;

        /// <summary>
        /// 通常移動の速さの倍率（スプリント・ガード中も効く）。第 2 章の浅瀬で足が重くなる（TidePresenter が水の深さから入れる）。
        /// 速さそのものを落とすので、Speed で駆動する走りのブレンドもゆっくりになる＝水をかき分ける見た目。
        /// </summary>
        public float MoveSpeedScale { get; set; } = 1f;

        /// <summary>強化（残光「加速」）による移動の速さの倍率。MoveSpeedScale は潮の浅瀬が毎フレーム上書きするので別に持つ（両方が掛かる）。</summary>
        public float PerkMoveSpeedScale { get; set; } = 1f;

        /// <summary>攻撃の踏み込みで敵の手前に残す距離(m)（剣が届く距離）。</summary>
        public const float AttackStopDistance = 1.1f;

        /// <summary>
        /// 通常コンボ 4 段目（蹴り）だけの止める距離。蹴りの届く距離はルートモーションの踏み込み頼みで、1.1m で止めると
        /// 足が敵の手前 0.5m で空を切った（実測）。敵の中心から 0.5m まで踏み込ませる。
        /// </summary>
        public const float KickStopDistance = 0.5f;

        /// <summary>今している「決まった動作」（灯火の雫を飲む・灯火台で休む）。None なら何もしていない。</summary>
        public PlayerScriptedAction ScriptedAction { get; private set; }

        /// <summary>決まった動作を始めるたびに増える番号（Presenter が Animator へ伝える合図）。</summary>
        public int ScriptedSerial { get; private set; }

        /// <summary>灯火の雫の回復のタイミング（飲むモーションの中ほど）に来たら true。読んだら消える。</summary>
        public bool ConsumeDrinkHeal() { bool r = _drinkHealReady; _drinkHealReady = false; return r; }

        bool _drinkHealReady;
        bool _drinkHealDone;
        float _scriptedTimer;

        /// <summary>灯火の雫の回復が入る進捗、飲み終わる進捗（Potion_Drink）。</summary>
        public const float DrinkHealPoint = 0.45f;
        public const float DrinkEndPoint = 0.8f; // Animator の Drink→Empty の遷移（0.9）より前に。同じ値だと遷移が先に始まって進捗が読めず、安全弁まで待たされた
        /// <summary>休む動作の終わり（立ち上がるクリップ Bonfire_End の進捗）。</summary>
        public const float RestEndPoint = 0.6f; // 立ち上がりきる手前で操作を返す（休むが長いと言われたため）
        /// <summary>安全弁：進捗が取れなくてもこの秒数で操作を返す。</summary>
        public const float MaxDrinkSeconds = 3f;
        public const float MaxRestSeconds = 12f;
        /// <summary>目覚め（WakeUp）の終わりの進捗と安全弁（倒れたまま待つ時間を含むので長め）。</summary>
        public const float WakeUpEndPoint = 0.85f;
        public const float MaxWakeUpSeconds = 10f;
        /// <summary>灯火台の前で立ち上がる（Arrive）の終わり＝休むの立ち上がりと同じ進捗。</summary>
        public const float MaxArriveSeconds = 4f;

        /// <summary>
        /// 決まった動作を始める（何もしていない時だけ。攻撃・回避・スキル・被弾・パリィ中は不可）。始めたら true。
        /// 動作中は動けない・攻撃できない。被弾すると中断される（StartHitReaction）＝灯火の雫は隙を見て飲む。
        /// </summary>
        public bool StartScripted(PlayerScriptedAction action)
        {
            if (action == PlayerScriptedAction.None || _isDead.Value) return false;
            if (ScriptedAction != PlayerScriptedAction.None || _attackStep.Value != 0 || _evadeDir.Value != 0
                || _skillIndex.Value != 0 || _hitReactDir.Value != 0 || IsParrying
                || _airAction.Value != PlayerAirAction.None) return false; // 空中では飲めない・休めない
            ScriptedAction = action;
            ScriptedSerial++;
            _scriptedTimer = 0f;
            _drinkHealReady = false;
            _drinkHealDone = false;
            _isGuarding.Value = false;
            _sprintActive = false;
            return true;
        }

        void EndScripted()
        {
            ScriptedAction = PlayerScriptedAction.None;
            _scriptedTimer = 0f;
        }

        /// <summary>決まった動作の進行。動作中なら true。終わりはクリップの進捗（取れなければ安全弁の秒数）。</summary>
        /// <summary>自動歩きの向き（水平・正規化）。</summary>
        public Vector3 AutoWalkDirection { get; private set; }

        /// <summary>自動歩きの速さ(m/s)。Locomotion のブレンドで歩きのモーションになる速さ。</summary>
        public const float AutoWalkSpeed = 1.6f;

        float _autoWalkSeconds;

        /// <summary>
        /// 決まった方向へ seconds 秒、自動で歩かせる（操作できない）。ボス部屋の霧の門をくぐった時の演出。
        /// 何をしていても割り込む（攻撃・回避・スキル・パリィは打ち切る）。死亡中は何もしない。
        /// </summary>
        public bool StartAutoWalk(Vector3 direction, float seconds)
        {
            if (_isDead.Value) return false;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f || seconds <= 0f) return false;
            EndAir();
            EndCombo();
            if (_evadeDir.Value != 0) EndEvade();
            if (_skillIndex.Value != 0) EndSkill();
            if (_hitReactDir.Value != 0) EndHitReact();
            IsParrying = false;
            AutoWalkDirection = direction.normalized;
            _autoWalkSeconds = seconds;
            ScriptedAction = PlayerScriptedAction.AutoWalk;
            ScriptedSerial++;
            _scriptedTimer = 0f;
            _isGuarding.Value = false;
            _sprintActive = false;
            return true;
        }

        // ---------------------------------------------------------------- 致命の一撃

        /// <summary>
        /// 致命の一撃を出せる相手が近くにいるか（Presenter が毎フレーム入れる。案内「致命の一撃 [□]」の表示に使う）。
        /// </summary>
        public bool DeathblowAvailable { get; set; }

        /// <summary>今出せるとどめが倒れた雑魚への突き下ろしか（案内の文言を変える。灯葬の説明は出さない）。Presenter が毎フレーム入れる。</summary>
        public bool DeathblowIsGroundStab { get; set; }

        /// <summary>突き下ろしが当たる進捗（Grab02 の剣先の速さの実測：0.5〜0.58 で一気に下がる）。</summary>
        public const float DeathblowHitPoint = 0.55f;
        /// <summary>操作を返す進捗（剣を引き抜いて立ち上がる途中）と安全弁の秒数。</summary>
        public const float DeathblowEndPoint = 0.85f;
        public const float MaxDeathblowSeconds = 3f;

        bool _deathblowHitReady;
        bool _deathblowHitDone;

        /// <summary>突き下ろした瞬間（DeathblowHitPoint）に来たら true。読んだら消える。</summary>
        public bool ConsumeDeathblowHit() { bool r = _deathblowHitReady; _deathblowHitReady = false; return r; }

        /// <summary>
        /// 致命の一撃を始める。地上で、回避・スキル・被弾・空中・ほかの決まった動作の最中でなければ始まる（通常コンボの途中は打ち切って出す
        /// ＝倒れた瞬間に □ を連打していても、とどめに切り替わる）。始めたら true。最中は動けず、無敵（Presenter）。
        /// </summary>
        public bool StartDeathblow()
        {
            if (_isDead.Value || ScriptedAction != PlayerScriptedAction.None || _evadeDir.Value != 0 || _skillIndex.Value != 0
                || _hitReactDir.Value != 0 || IsParrying || _airAction.Value != PlayerAirAction.None) return false;
            EndCombo();
            ScriptedAction = PlayerScriptedAction.Deathblow;
            ScriptedSerial++;
            _scriptedTimer = 0f;
            _deathblowHitReady = false;
            _deathblowHitDone = false;
            _isGuarding.Value = false;
            _sprintActive = false;
            return true;
        }

        // ---------------------------------------------------------------- とどめの組み（2026-10-25）

        /// <summary>
        /// とどめの組みの一撃が当たる進捗（Frank の Critical_Warrior。斬られる側の腰の動きの実測：0.25 で押し込まれ、0.41・0.51 で
        /// 斬られて膝をつき、0.81 で崩れ落ちる）。最後が仕留める一撃、それ以外は見た目と手応えだけの斬撃。
        /// </summary>
        public static readonly float[] ExecutionHitPoints = { 0.25f, 0.41f, 0.51f, 0.81f };
        /// <summary>操作を返す進捗（崩れ落ちた相手から離れて構え直す途中）と安全弁の秒数（クリップ 5.8 秒を 2 倍速＝2.9 秒）。</summary>
        public const float ExecutionEndPoint = 0.9f;
        public const float MaxExecutionSeconds = 4.5f;

        int _executionNext;
        int _executionReady = -1;

        /// <summary>とどめの組みの何番目の一撃が今当たったか（0〜。最後＝仕留める一撃）。無ければ -1。読んだら消える。</summary>
        public int ConsumeExecutionHit() { int r = _executionReady; _executionReady = -1; return r; }

        /// <summary>とどめの組みを始める（始められる条件は致命の一撃と同じ）。始めたら true。最中は動けず、無敵（Presenter）。</summary>
        public bool StartExecution()
        {
            if (!StartDeathblow()) return false;
            ScriptedAction = PlayerScriptedAction.Execution;
            _executionNext = 0;
            _executionReady = -1;
            return true;
        }

        // ---------------------------------------------------------------- 足運び（2026-10-28、TASKS.md C「走り出し・急な方向転換・止まる時」）

        /// <summary>
        /// 今の足運びの動作（止まる滑り・切り返し）と、始めた回数（Presenter が変化を見てモーションを再生する）。
        /// 【なぜ】以前は速さが入力にそのまま合わせて一瞬で変わり、走りから手を離すとぴたっと止まる・逆へ入れるとくるっと向きが変わるだけで、
        ///   体の重さが出なかった（研究室の指摘「プレイヤーの挙動はもっと良くできる」）。
        /// </summary>
        public LocomotionAction LocoAction { get; private set; }
        public int LocoActionSerial { get; private set; }

        /// <summary>走り出しの加速の秒（止まった所から走りの速さまで）。止まる時のふつうの減速(m/s²)。</summary>
        const float StartUpSeconds = 0.15f, NormalDecel = 30f;
        /// <summary>止まる滑りの長さ（走り／ダッシュ）と、切り返しのブレーキの長さ（秒）。</summary>
        const float BrakeRunSeconds = 0.32f, BrakeSprintSeconds = 0.45f, PivotBrakeSeconds = 0.2f;
        /// <summary>止まる滑り・切り返しが起きる速さ（走りの速さに対する割合）と、切り返しと見なす向きの差（内積がこれ以下＝おおよそ 120° 以上）。</summary>
        const float FootworkSpeedRatio = 0.85f, PivotDot = -0.5f;

        /// <summary>スティックの倒し量がこの割合で走りの上限速度に届く（試遊 4：走りに入るのを早く）。</summary>
        public const float RunReachInput = 0.7f;

        Vector3 _moveVelocity;  // 今の水平の速度(m/s)
        float _brakeTimer;      // 滑り・ブレーキの残り(秒)
        float _sinceLoco = 10f; // 前回の走り出し・旋回からの秒（LocomotionPolish の連発防止）
        float _brakeDecel;      // 滑りの減速(m/s²)＝始めた速さ÷長さ

        void ResetFootwork(Vector3 velocity)
        {
            _moveVelocity = velocity;
            _brakeTimer = 0f;
            LocoAction = LocomotionAction.None;
        }

        /// <summary>
        /// 普段の移動の速度を決める（勢いあり）。①走り出しは StartUpSeconds で加速 ②走り・ダッシュからスティックを離すと滑って止まる
        /// ③走りから逆へ入れると一瞬ブレーキ（滑り）→ 新しい向きへ走り出す（180° ターンのモーション）。滑りの最中も攻撃・回避などは
        /// 割り込める（アクションの分岐が先に来て、ここは呼ばれない）。
        /// </summary>
        Vector3 TickFootwork(Vector3 moveDir, float wantSpeed, float input, Vector3 characterForward, in PlayerMoveSettings s, float dt)
        {
            float speed = _moveVelocity.magnitude;
            _sinceLoco += dt;
            // 走り出し・旋回は見た目だけの合図（動きは止めない）。次のフレームで None に戻す。
            if (_brakeTimer <= 0f && LocoAction >= LocomotionAction.StartLeft) LocoAction = LocomotionAction.None;
            Vector3 velDir = speed > 1e-3f ? _moveVelocity / speed : moveDir;
            bool fast = speed >= s.RunSpeed * FootworkSpeedRatio;

            if (_brakeTimer > 0f)
            {
                _brakeTimer -= dt;
                bool pivot = LocoAction == LocomotionAction.PivotLeft || LocoAction == LocomotionAction.PivotRight;
                // 止まる滑りの途中で、また同じ向きへ入れたら滑りをやめて走り続ける。
                if (!pivot && input > 0.3f && Vector3.Dot(moveDir, velDir) > 0.5f) _brakeTimer = 0f;
                else
                {
                    _moveVelocity = Vector3.MoveTowards(_moveVelocity, Vector3.zero, _brakeDecel * dt);
                    if (_brakeTimer <= 0f) LocoAction = LocomotionAction.None;
                    return _moveVelocity;
                }
                LocoAction = LocomotionAction.None;
            }

            if (fast && input < 0.1f)
            {
                // 止まる：走り・ダッシュの勢いのまま足を滑らせて止まる。
                bool sprint = speed > s.RunSpeed * 1.15f;
                StartBrake(sprint ? LocomotionAction.BrakeSprint : LocomotionAction.BrakeRun, speed, sprint ? BrakeSprintSeconds : BrakeRunSeconds);
                return _moveVelocity;
            }
            if (fast && input > 0.5f && Vector3.Dot(moveDir, velDir) < PivotDot)
            {
                // 切り返し：今の向きのまま一瞬ブレーキをかけ、向き直って走り出す。回る向きは入れた向きが右か左か。
                bool right = Vector3.Cross(velDir, moveDir).y > 0f;
                StartBrake(right ? LocomotionAction.PivotRight : LocomotionAction.PivotLeft, speed, PivotBrakeSeconds);
                return _moveVelocity;
            }

            // 止まっている所から動き出す時：走り出しの踏み込み／大きく振り向く時の旋回を見た目として出す（遅延なし）。
            if (input > 0.1f)
            {
                Vector3 fwd = new Vector3(characterForward.x, 0f, characterForward.z);
                if (fwd.sqrMagnitude > 1e-6f)
                {
                    float ang = Vector3.SignedAngle(fwd.normalized, new Vector3(moveDir.x, 0f, moveDir.z), Vector3.up);
                    var act = LocomotionPolish.ResolveStart(speed, input, ang, _sinceLoco, false);
                    if (act != LocomotionAction.None)
                    {
                        LocoAction = act;
                        LocoActionSerial++;
                        _sinceLoco = 0f;
                    }
                }
            }

            // ふつう：向きは入力へすぐ合わせ（細かい舵取りはきびきび）、速さだけ加速・減速する。
            float accel = s.RunSpeed / StartUpSeconds;
            float nextSpeed = Mathf.MoveTowards(speed, wantSpeed, (wantSpeed > speed ? accel : NormalDecel) * dt);
            Vector3 dir = wantSpeed > 1e-3f ? moveDir : velDir;
            _moveVelocity = dir * nextSpeed;
            return _moveVelocity;
        }

        void StartBrake(LocomotionAction action, float speed, float seconds)
        {
            LocoAction = action;
            LocoActionSerial++;
            _brakeTimer = seconds;
            _brakeDecel = speed / Mathf.Max(0.05f, seconds);
            _sprintActive = false; // 止まった・切り返したらダッシュは解除（次はまた L3 で）
        }

        /// <summary>捕まっている間の安全弁（秒）。ふつうは Presenter が ReleaseGrab で離す。</summary>
        public const float MaxGrabbedSeconds = 8f;

        /// <summary>
        /// 拘束攻撃で捕まる（何をしていても割り込む：攻撃・回避・スキル・空中・パリィ・被弾は打ち切る）。死亡中は何もしない。
        /// 捕まっている間は動けず、重力も止める（位置は Presenter が掴んだ部位へ寄せる）。
        /// </summary>
        public bool StartGrabbed()
        {
            if (_isDead.Value) return false;
            EndAir();
            EndCombo();
            if (_evadeDir.Value != 0) EndEvade();
            if (_skillIndex.Value != 0) EndSkill();
            if (_hitReactDir.Value != 0) EndHitReact();
            IsParrying = false;
            ScriptedAction = PlayerScriptedAction.Grabbed;
            ScriptedSerial++;
            _scriptedTimer = 0f;
            _verticalVelocity = 0f;
            _isGuarding.Value = false;
            _sprintActive = false;
            return true;
        }

        /// <summary>離された（投げ捨てられた・振りほどいた）：倒れた姿勢から起き上がる（WakeUp）。起き上がるまで動けない。</summary>
        public void ReleaseGrab()
        {
            if (ScriptedAction != PlayerScriptedAction.Grabbed) return;
            ScriptedAction = _isDead.Value ? PlayerScriptedAction.None : PlayerScriptedAction.WakeUp;
            ScriptedSerial++;
            _scriptedTimer = 0f;
        }

        public bool IsGrabbed => ScriptedAction == PlayerScriptedAction.Grabbed;

        /// <summary>電線を滑っている間の安全弁（秒）。ふつうは FortressPresenter が着いたら離す。</summary>
        public const float MaxCableSeconds = 14f;

        public bool IsOnCable => ScriptedAction == PlayerScriptedAction.Cable;

        /// <summary>
        /// 電線にぶら下がる（第 5 章）。攻撃・回避・スキル・空中・被弾を打ち切り、動けず重力も止める（位置は FortressPresenter が電線に沿って動かす）。
        /// 何もしていない時（決まった動作・死亡・捕まっている最中でない）だけ始まる。
        /// </summary>
        public bool StartCable()
        {
            if (_isDead.Value || ScriptedAction != PlayerScriptedAction.None) return false;
            EndAir();
            EndCombo();
            if (_evadeDir.Value != 0) EndEvade();
            if (_skillIndex.Value != 0) EndSkill();
            if (_hitReactDir.Value != 0) EndHitReact();
            IsParrying = false;
            ScriptedAction = PlayerScriptedAction.Cable;
            ScriptedSerial++;
            _scriptedTimer = 0f;
            _verticalVelocity = 0f;
            _isGuarding.Value = false;
            _sprintActive = false;
            return true;
        }

        /// <summary>
        /// 電線から離れる（途中で飛び降りた・滑りきった、どちらも同じ）：通常の空中の状態（Jump）に入る＝空中攻撃・急降下斬りが続けて出せ、
        /// 地面が近ければそのまま通常の着地の動き（JumpLand）で Locomotion へ戻る。horizontalVelocity は離れた時の水平の勢い（着地の滑り）。
        /// </summary>
        public void ReleaseCable(Vector3 horizontalVelocity)
        {
            if (ScriptedAction != PlayerScriptedAction.Cable) return;
            ScriptedAction = PlayerScriptedAction.None;
            ScriptedSerial++;
            _scriptedTimer = 0f;
            _verticalVelocity = 0f;
            if (_isDead.Value) return;
            BeginAirborne(horizontalVelocity);
            SetAir(PlayerAirAction.Jump);
        }

        bool TickScripted(float nt, float deltaTime)
        {
            if (ScriptedAction == PlayerScriptedAction.None) return false;
            _scriptedTimer += deltaTime;
            if (ScriptedAction == PlayerScriptedAction.Grabbed)
            {
                if (_scriptedTimer >= MaxGrabbedSeconds) ReleaseGrab();
                return true;
            }
            if (ScriptedAction == PlayerScriptedAction.Cable)
            {
                if (_scriptedTimer >= MaxCableSeconds) ReleaseCable(Vector3.zero); // 安全弁
                return true;
            }
            if (ScriptedAction == PlayerScriptedAction.Deathblow)
            {
                if (!_deathblowHitDone && nt >= DeathblowHitPoint) { _deathblowHitDone = true; _deathblowHitReady = true; }
                if (nt >= DeathblowEndPoint || _scriptedTimer >= MaxDeathblowSeconds)
                {
                    if (!_deathblowHitDone) { _deathblowHitDone = true; _deathblowHitReady = true; } // 安全弁で抜けても一撃は入れる
                    EndScripted();
                    return false;
                }
                return true;
            }
            if (ScriptedAction == PlayerScriptedAction.Execution)
            {
                var pts = ExecutionHitPoints;
                while (_executionNext < pts.Length && nt >= pts[_executionNext]) _executionReady = _executionNext++;
                if (nt >= ExecutionEndPoint || _scriptedTimer >= MaxExecutionSeconds)
                {
                    if (_executionNext < pts.Length) { _executionNext = pts.Length; _executionReady = pts.Length - 1; } // 安全弁で抜けても仕留める
                    EndScripted();
                    return false;
                }
                return true;
            }
            if (ScriptedAction == PlayerScriptedAction.AutoWalk)
            {
                if (_scriptedTimer >= _autoWalkSeconds) { EndScripted(); return false; }
                return true;
            }
            if (ScriptedAction == PlayerScriptedAction.Drink)
            {
                if (!_drinkHealDone && nt >= DrinkHealPoint) { _drinkHealDone = true; _drinkHealReady = true; }
                if (nt >= DrinkEndPoint || _scriptedTimer >= MaxDrinkSeconds)
                {
                    if (!_drinkHealDone) { _drinkHealDone = true; _drinkHealReady = true; } // 安全弁で抜けても回復は入れる
                    EndScripted();
                    return false;
                }
                return true;
            }
            if (ScriptedAction == PlayerScriptedAction.WakeUp)
            {
                if (nt >= WakeUpEndPoint || _scriptedTimer >= MaxWakeUpSeconds) { EndScripted(); return false; }
                return true;
            }
            float maxSeconds = ScriptedAction == PlayerScriptedAction.Arrive ? MaxArriveSeconds : MaxRestSeconds;
            if (nt >= RestEndPoint || _scriptedTimer >= maxSeconds)
            {
                EndScripted();
                return false;
            }
            return true;
        }

        /// <summary>致命の反撃の攻撃段（パリィ成功後の攻撃。Animator のステート Attack6）。</summary>
        public const int RiposteStep = 6;

        /// <summary>パリィの受付中か（ガードを押した直後）。</summary>
        public bool IsParryWindow => _parryWindowTimer > 0f && !_isDead.Value;

        // ---------------------------------------------------------------- 鋼ビルドが読む口（PlayerPresenter.Steel が毎フレーム入れる。既定のままなら今まで通り）

        /// <summary>パリィの受付の長さ(秒)を差し替える（見切りの盾）。0 以下なら <see cref="PlayerGuardSettings.ParryWindowSeconds"/> のまま。</summary>
        public float ParryWindowOverride { get; set; }

        /// <summary>ガード中の歩く速さの倍率（揺るがぬ身）。</summary>
        public float GuardSpeedScale { get; set; } = 1f;

        /// <summary>次の □ を「盾打ち」（通常コンボ 3 段目）から始めるか（盾の記憶）。true の間に □ で攻撃を始めると、3 段目の盾打ちから入る。</summary>
        public bool ShieldBashArmed { get; set; }

        /// <summary>盾打ちから始めた回数（Presenter が返しを 1 つ消費する合図）。</summary>
        public int ShieldBashSerial { get; private set; }

        /// <summary>特殊攻撃の最中の水平のルートモーションの倍率（スキル番号ごと）。シールドチャージの突進を約 4m にする。</summary>
        public static float SkillRootScale(int skillIndex) =>
            skillIndex == SpecialSets.ShieldChargeSkillIndex ? TinkerTinker.Perks.PerkEffects.ShieldChargeRootScale : 1f;

        /// <summary>パリィのモーション中か（弾いた直後の硬直。攻撃で致命の反撃にキャンセルできる）。</summary>
        public bool IsParrying { get; private set; }

        /// <summary>パリィに成功するたびに増える番号（Animator のトリガー用）。</summary>
        public int ParrySerial { get; private set; }

        float _parryWindowTimer;
        float _riposteTimer;
        bool _dodgeCounter; // 今の反撃の受付が回避で攻撃をすり抜けたことによるものか

        /// <summary>
        /// 今の致命の反撃（攻撃段 6）が「見切り」＝回避で攻撃をすり抜けた直後の反撃か（2026-10-28、TASKS.md C「回避直後の反撃」）。
        /// パリィからの反撃（断罪）より軽い（Presenter が威力を下げる）が、すり抜けた相手へ一気に詰める突き＝避けて終わりにしない。
        /// </summary>
        public bool IsDodgeCounter { get; private set; }

        /// <summary>見切りの受付の長さ(秒)。回避（0.4 秒前後）が終わってから押しても間に合うように長め。</summary>
        public const float DodgeCounterWindowSeconds = 1.0f;

        /// <summary>回避で攻撃をすり抜けた（Presenter が被弾の判定で呼ぶ）。見切りの受付を開く（パリィの反撃の受付が開いていれば何もしない）。</summary>
        public void OpenDodgeCounter()
        {
            if (_riposteTimer > 0f && !_dodgeCounter) return;
            _riposteTimer = DodgeCounterWindowSeconds;
            _dodgeCounter = true;
        }
        float _parrySafetyTimer;
        bool _prevGuardHeld;

        /// <summary>パリィ成功（Presenter が被弾の判定で呼ぶ）。弾くモーションに入り、致命の反撃の受付を開く。</summary>
        public void StartParry(in PlayerGuardSettings g)
        {
            // 攻撃の途中で弾いた時はコンボを打ち切って弾くモーションへ（覚えていた派生攻撃も捨てる）。
            EndCombo();
            _pendingCharge = 0;
            _pendingHeavy = false;
            _parryWindowTimer = 0f;
            _riposteTimer = g.RiposteWindowSeconds;
            _dodgeCounter = false;
            _parrySafetyTimer = 0f;
            IsParrying = true;
            ParrySerial++;
        }

        /// <summary>ダッシュ攻撃の攻撃段（スプリント中に攻撃すると出る。Animator のステート Attack5）。</summary>
        public const int DashAttackStep = 5;

        /// <summary>無双乱舞のスキル番号（SkillIndex がこの値の間は無双乱舞。Animator のステート Skill4）。</summary>
        public const int UltimateSkillIndex = 4;

        // ---------------------------------------------------------------- 特殊攻撃（△）と、旧・派生攻撃のスキル番号
        // 2026-11-16：△ は「特殊攻撃（押す）／強化特殊攻撃（長押し）」になった（Docs/Perks.md）。強攻撃コンボ（△△△△）と
        // 派生攻撃（□△・□□△…）は入力から外した。派生攻撃の技（Charge2〜5＝スキル番号 12〜15）の一撃の表・Animator のステート・演出の台本は
        // 残してあり、ビルドの特殊攻撃の組（PlayerSpecial.cs の SpecialSet）が SkillSlot として再利用する。
        // 初期の組では ランドクラッシュ（旧 Charge5＝番号 15）が強化特殊攻撃。コストもクールダウンも無い番号はこの枠（12〜15）。
        // コンボ中に押した特殊攻撃は覚えておき、今の振りが次の段へつなげる所（ChargeReleasePoint）まで振り切ってから出す＝今の振りの当たりを無駄にしない。

        /// <summary>派生攻撃枠のスキル番号の基準（C2 = 12 … C5 = 15。11 は空き）。</summary>
        public const int ChargeIndexBase = 10;
        public const int ChargeCount = 19; // 鋼の特殊攻撃は C18・C19。

        public static bool IsChargeIndex(int index) => index > ChargeIndexBase && index <= ChargeIndexBase + ChargeCount;

        /// <summary>今の特殊攻撃の組（ビルドの強化で差し替える。初期は SpecialSets.Default）。</summary>
        public SpecialSet SpecialSet { get; set; } = SpecialSets.Default;

        readonly Subject<SpecialKind> _specialStarted = new();

        /// <summary>特殊攻撃・強化特殊攻撃が実際に始まった瞬間（チュートリアル・HUD の案内が数える。Presenter が流す）。</summary>
        public Observable<SpecialKind> SpecialStarted => _specialStarted;

        public void PublishSpecialStarted(SpecialKind kind) => _specialStarted.OnNext(kind);

        /// <summary>コンボ中に押された △ を、今の段のどの進捗で出すか（段 1〜3＝次の段へつなぐ点、4 段目＝蹴りが当たった後）。</summary>
        public static float ChargeReleasePoint(int step, in PlayerAttackSettings atk)
        {
            if (step == 4) return 0.55f;
            float p = atk.GetChainPoint(step);
            return p < 1f ? p : 0.6f;
        }

        /// <summary>
        /// 特殊攻撃（スキル番号 12〜15 の枠）の操作を返す進捗。C3〜C5 は剣盾パックのスキル（2026-11-16 試遊 5）で、当たりが終わった後の戻りの姿勢が長いので、
        /// 全体の値（既定 0.85）より早めに返す：C3（スピンエッジ）は最後の一撃 0.5 の後、C4 は戻しの薙ぎ 0.74 の後、C5 は着地の一撃 0.62 の後。
        /// C2 は従来どおり全体の値。
        /// </summary>
        public static float ChargeEndPoint(int chargeIndex, float common)
        {
            float fallback = common > 0f ? common : 0.85f;
            switch (chargeIndex - ChargeIndexBase)
            {
                case 1: return Mathf.Min(fallback, 0.78f); // スカイフォール：叩き落とし 0.54 の後の戻りを少し切る
                case 3: return Mathf.Min(fallback, 0.68f);
                case 4: return Mathf.Min(fallback, 0.80f);
                case 5: return Mathf.Min(fallback, 0.72f);
                case 6: return Mathf.Min(fallback, 0.88f); // シャドウスラスト：約 7m（クリップ進捗 0.9 で 7m）走り切る手前で操作を返す
                case 7: return Mathf.Min(fallback, 0.85f); // ミラージュ
                case 8: return Mathf.Min(fallback, 0.68f); // フロストエッジ（C3 スピンエッジのクリップ。最後の一撃 0.5 の後で返す）
                case 9: return Mathf.Min(fallback, 0.80f); // フロストブルーム（C4 ワールウィンドのクリップ。戻しの薙ぎ 0.74 の後で返す）
                case 10: return Mathf.Min(fallback, 0.68f); // ウィスプショット（Sword2 Attack09。放つ 0.47 の後、構えを戻す前で返す）
                case 11: return Mathf.Min(fallback, 0.82f); // ウィスプレギオン（Combo06_All。3 つ目の一撃 0.67 の後で返す）
                case 12: return Mathf.Min(fallback, 0.72f); // ブラッドラッシュ（Samurai Heavy2。回転斬り 0.37〜0.41 の後、戻りを切る）
                case 13: return Mathf.Min(fallback, 0.72f); // ラストフューリー（刀 S1_Skill02。着地の回転斬り 0.58 の後、戻りを切る）
                case 14: return Mathf.Min(fallback, 0.62f); // サンダースラスト（Sword2 Skill05。突き 0.48 の後、引き 0.675 の前に操作を返す）
                case 15: return Mathf.Min(fallback, 0.85f); // 雷鳴の円（Sword2 Attack11。掲げて 0.34〜0.41 に振り下ろす。落雷の雨が降り終わる頃（約 1.2 秒）まで操作を返さない）
                case 16: return Mathf.Min(fallback, 0.72f); // ブレイズスラッシュ（Frank 剣盾 Attack06。0.38 に斬り下ろし、その後の引きを切る）
                case 17: return Mathf.Min(fallback, 0.78f); // 火柱（Frank 剣盾 Skill05。0.54 に地面を突き 0.58 に斬り上げ、戻りを切る）
                case 18: return Mathf.Min(fallback, 0.80f); // シールドチャージ（Frank 剣盾 ShieldSkill01。突進 0.40〜0.70 の後、立ち直りの前に操作を返す）
                case 19: return Mathf.Min(fallback, 0.87f); // 不動の構え（構え 1.8 秒＋ShieldAttack02。反撃 0.40 の後、戻りの前に返す）
                default: return fallback;
            }
        }

        int _pendingCharge; // コンボ中に押された △（出すのを待っている強化特殊攻撃などのスキル番号。0 なら無し）
        /// <summary>コンボの途中から特殊攻撃へ切り替えた回数（段が 1→1 のまま変わらない時も Presenter が Animator を撃ち直すための合図）。</summary>
        public int AttackRestartSerial { get; private set; }
        bool _pendingHeavy; // コンボ中に押された △（出すのを待っている特殊攻撃＝強攻撃 1 段目）

        /// <summary>
        /// 押した □ の数で数えた今の段（先行入力で待っている次の段も含む）。□□□△ を素早く押すと、3 回目の □ は
        /// まだ 2 段目を振っている間の先行入力なので、今の段だけで数えると C3 になってしまう（実際に起きた）。
        /// </summary>
        public int QueuedAttackStep
        {
            get
            {
                int step = _attackStep.Value;
                if (step >= 1 && step < 4 && _bufferedAttack) step++;
                return step;
            }
        }

        /// <summary>無双乱舞の最中か（無敵）。</summary>
        public bool IsUltimate => _skillIndex.Value == UltimateSkillIndex;

        /// <summary>
        /// 垂直方向の速度 (m/s)。フレームをまたいで保持し、重力で積分し続ける必要があるため
        /// Model のフィールドとして持つ（Presenter/View には漏らさない内部状態）。
        /// </summary>
        float _verticalVelocity;

        /// <summary>
        /// Sprint モードの ON/OFF。L3 を押すたびにトグルする（押し続け不要・離しても維持）。
        /// 非ロックオン・非ガード中にフル入力で走り続けると自動でも ON になる。
        /// フレームをまたいで保持する必要があるため Model のフィールドに置く。
        /// </summary>
        bool _sprintActive;

        /// <summary>
        /// フル入力で走り続けた累積時間 (秒)。<see cref="AutoSprintSeconds"/> に達すると
        /// 広いフィールドの移動で L3 を押し直さずに済むよう自動で Sprint に入る。
        /// </summary>
        float _autoSprintTimer;

        /// <summary>非ロックオン・非ガード中にフル入力を何秒続けたら自動スプリントに入るか。</summary>
        public const float AutoSprintSeconds = 1.0f;

        /// <summary>
        /// 現在の攻撃段が始まってからの経過時間 (秒)。段送り/終了の判定はアニメ進捗(normalizedTime)で行うが、
        /// 進捗がいつまでも取れない誤設定でも固まらないよう、MaxAttackSeconds 超過で強制解決する安全弁に使う。
        /// </summary>
        float _attackSafetyTimer;

        /// <summary>
        /// 攻撃中に「次の攻撃」を先行入力したか。攻撃の途中で押しても即座には繋がず、
        /// 現在段の再生が終わるタイミング(StepDuration)で消費して次段へ送る（先行入力バッファ）。
        /// </summary>
        bool _bufferedAttack;

        /// <summary>
        /// 現在の回避が始まってからの経過時間 (秒)。攻撃の安全弁と同じく、進捗が取れない誤設定でも
        /// soft-lock しないよう MaxEvadeSeconds 超過で強制終了するために使う。
        /// </summary>
        float _evadeSafetyTimer;

        /// <summary>現在のスキル発動からの経過時間 (秒)。MaxSkillSeconds 超過の安全弁に使う。</summary>
        float _skillSafetyTimer;

        /// <summary>
        /// スキル1〜3の残りクールダウン (秒)。インデックス0=Skill1。毎 Tick で減算し、0 以下なら発動可。
        /// フレームをまたいで保持する必要があるため Model のフィールドに置く。
        /// </summary>
        readonly float[] _skillCooldownTimers = new float[3];

        /// <summary>
        /// 1 フレーム分の移動計算。CharacterController.Move() に渡す変位ベクトルを返す。
        /// </summary>
        /// <param name="moveDirWorld">カメラ相対に変換済みの「進みたい向き」(水平・正規化済み)。入力ゼロなら zero。</param>
        /// <param name="inputMagnitude01">スティックの倒し量 0..1。アナログ歩き/走りの強弱に使う。</param>
        /// <param name="sprintTogglePressed">このフレームに L3(Sprint) を押したか。押すたびに Sprint を ON/OFF する。</param>
        /// <param name="attackPressed">このフレームに攻撃ボタンを押したか。コンボの開始・段送りのトリガ。</param>
        /// <param name="attackNormalizedTime">現在段の攻撃クリップの再生進捗(0..1)。当該 Attack ステートに未入場/遷移中は -1。</param>
        /// <param name="evadePressed">このフレームに回避ボタンを押したか。回避（QuickShift）の開始トリガ。</param>
        /// <param name="evadeNormalizedTime">現在の回避クリップの再生進捗(0..1)。当該 Evade ステートに未入場/遷移中は -1。</param>
        /// <param name="characterForward">キャラの現在の前方向(水平・正規化想定)。回避方向をローカル4分割するのに使う。</param>
        /// <param name="skillPressedIndex">このフレームに押されたスキル番号(0=無 / 1..3)。スキル発動のトリガ。</param>
        /// <param name="skillNormalizedTime">現在のスキルクリップの再生進捗(0..1)。当該 Skill ステートに未入場/遷移中は -1。</param>
        /// <param name="rootMotionDelta">攻撃/回避/スキル中にアニメのルートモーションから供給される「このフレームの水平変位」。それ以外は zero。</param>
        /// <param name="grounded">接地しているか（CharacterController.isGrounded を想定）。</param>
        /// <param name="guardHeld">ガードボタンを押し続けているか（ホールド式）。攻撃/回避/スキルでない時のみガードに入る。</param>
        /// <param name="s">移動チューニング値。</param>
        /// <param name="atk">攻撃チューニング値。</param>
        /// <param name="ev">回避チューニング値。</param>
        /// <param name="g">ガードチューニング値。</param>
        /// <param name="sk">スキルチューニング値。</param>
        /// <param name="deltaTime">フレーム時間。</param>
        /// <returns>このフレームの移動量（= 速度 × deltaTime、攻撃/回避/スキル中はルート変位 + 重力）。</returns>
        public Vector3 Tick(
            Vector3 moveDirWorld,
            float inputMagnitude01,
            bool sprintTogglePressed,
            bool attackPressed,
            float attackNormalizedTime,
            bool evadePressed,
            float evadeNormalizedTime,
            Vector3 characterForward,
            int skillPressedIndex,
            float skillNormalizedTime,
            bool guardHeld,
            Vector3 rootMotionDelta,
            bool grounded,
            in PlayerMoveSettings s,
            in PlayerAttackSettings atk,
            in PlayerEvadeSettings ev,
            in PlayerGuardSettings g,
            in PlayerSkillSettings sk,
            float deltaTime,
            float hitNormalizedTime = -1f,
            PlayerDamageSettings dmg = default,
            float parryNormalizedTime = -1f,
            bool heavyPressed = false,
            PlayerAttackSettings heavyAtk = default,
            float scriptedNormalizedTime = -1f,
            bool jumpPressed = false,
            float airNormalizedTime = -1f,
            PlayerAirSettings air = default)
        {
            // 回復薬のジェスチャ：何かの入力・行動があれば即切る（回復そのものは GameFlowPresenter が続ける）。
            TickDrinkGesture(deltaTime, attackPressed || heavyPressed || evadePressed || skillPressedIndex != 0 || jumpPressed || guardHeld || sprintTogglePressed);

            // --- 着地の硬直（高い所から落ちた）：攻撃・強攻撃・スキル・ジャンプ・ガード・スプリントは出ない。回避だけは抜けられる ---
            bool landingLock = _landLockTimer > 0f;
            if (landingLock)
            {
                if (evadePressed || _isDead.Value || _hitReactDir.Value != 0) { _landLockTimer = 0f; landingLock = false; }
                else
                {
                    _landLockTimer -= deltaTime;
                    attackPressed = false;
                    heavyPressed = false;
                    skillPressedIndex = 0;
                    jumpPressed = false;
                    guardHeld = false;
                    sprintTogglePressed = false;
                }
            }

            // --- パリィの受付：ガードを「押した瞬間」から ParryWindowSeconds の間 ---
            // 攻撃の途中でも受け付ける（攻めながら敵の振りに合わせて弾ける＝ジャストガードが狙いやすい。2026-10-02）。
            // 弾いたら StartParry がコンボを打ち切る。回避・スキル・のけぞりの最中は受け付けない。
            bool guardJustPressed = guardHeld && !_prevGuardHeld;
            if (guardJustPressed && _evadeDir.Value == 0 && _skillIndex.Value == 0
                && _hitReactDir.Value == 0 && !IsParrying)
            {
                _parryWindowTimer = ParryWindowOverride > 0f ? ParryWindowOverride : g.ParryWindowSeconds;
            }
            _prevGuardHeld = guardHeld;
            if (_parryWindowTimer > 0f) _parryWindowTimer -= deltaTime;
            if (_riposteTimer > 0f) _riposteTimer -= deltaTime;
            if (_comboResumeTimer > 0f) _comboResumeTimer -= deltaTime; // 段送りの猶予（ComboResumeSeconds）

            // --- 0. スキルのクールダウンは状態に依らず常に減らす（回避中などで止まらないように）---
            for (int i = 0; i < _skillCooldownTimers.Length; i++)
            {
                if (_skillCooldownTimers[i] > 0f)
                {
                    _skillCooldownTimers[i] = Mathf.Max(0f, _skillCooldownTimers[i] - deltaTime);
                }
            }

            // 回避の無敵時間の判定用に、今フレームの回避進捗を覚えておく（被弾は Tick の外から来るため）。
            _lastEvadeNormalizedTime = evadeNormalizedTime;

            // --- 0.3 死亡中・被弾中（最優先）---
            // 死亡中は何もさせない。被弾リアクション中は終わるまで入力を受け付けない（回避での割り込みも不可＝ソウルライクの被弾硬直）。
            bool dead = _isDead.Value;
            bool hitReacting = !dead && TickHitReact(hitNormalizedTime, dmg, deltaTime);
            // パリィのモーション中も入力を受け付けない。ただし攻撃を押したら致命の反撃でキャンセルする（下の攻撃 FSM へ）。
            bool parrying = !dead && !hitReacting && TickParry(attackPressed, parryNormalizedTime, g, deltaTime);
            // 決まった動作（灯火の雫・休む）の間も入力を受け付けない。
            bool scripting = !dead && !hitReacting && TickScripted(scriptedNormalizedTime, deltaTime);
            bool locked = dead || hitReacting || parrying || scripting;

            // --- 0.4 空中（ジャンプ・空中攻撃・急降下斬り）---
            // 空中にいる間は空中 FSM が移動量を丸ごと決め、地上の攻撃・回避・スキルは出ない。
            if (locked) EndAir(); // 被弾・死亡などで空中の行動は打ち切り（重力で落ちる）
            else if (TickAir(jumpPressed, attackPressed, heavyPressed, evadePressed, characterForward, airNormalizedTime, skillNormalizedTime, moveDirWorld,
                             inputMagnitude01, rootMotionDelta, grounded, s, air, deltaTime, out Vector3 airMotion))
            {
                _pendingCharge = 0;
                _pendingHeavy = false;
                IsKickActive = false;
                _isGuarding.Value = false;
                _sprintActive = false;
                _isSprinting.Value = false;
                _planarSpeed.Value = 0f;
                return airMotion;
            }

            // --- 0.5 アクション FSM を更新する（回避 > スキル > 攻撃 の優先順）---
            // どのモードかでこの後の「水平移動の作り方」が変わるため、最初に確定させる。
            // 回避を最優先に評価するのは「攻撃/スキル中でも回避でキャンセルできる」を成立させるため。
            bool evading = !locked && TickEvade(evadePressed, evadeNormalizedTime, moveDirWorld, characterForward, grounded, ev, deltaTime);
            // スキルは回避の次。回避中はスキル FSM を止める。
            // 特殊攻撃の先行入力：コンボ中の △ は覚えておき、今の振りが次の段へつなげる所まで振り切ってから出す。
            // （強化特殊攻撃＝スキル番号の枠、特殊攻撃＝強攻撃 1 段目の 2 通り。今の振りが強攻撃自身なら覚えず捨てる＝キャンセルしない。）
            int skillPress = skillPressedIndex;
            bool comboActive = _attackStep.Value != 0 && _skillIndex.Value == 0;
            if (!locked && IsChargeIndex(skillPress) && comboActive)
            {
                _pendingCharge = skillPress;
                _pendingHeavy = false;
                skillPress = 0;
            }
            else if (!locked && heavyPressed && comboActive && !(_heavyCombo && _attackStep.Value <= 4))
            {
                _pendingHeavy = true;
                _pendingCharge = 0;
                heavyPressed = false;
            }
            if (_pendingCharge != 0 || _pendingHeavy)
            {
                // 回避・被弾・スキル中は取り消し（割り込まれたら出さない）。
                if (locked || evading || _skillIndex.Value != 0) { _pendingCharge = 0; _pendingHeavy = false; }
                else if (skillPress == 0 && !heavyPressed
                         && (_attackStep.Value == 0 || attackNormalizedTime >= ChargeReleasePoint(_attackStep.Value, atk)))
                {
                    if (_pendingCharge != 0) skillPress = _pendingCharge;
                    else { EndCombo(); heavyPressed = true; attackPressed = false; AttackRestartSerial++; } // 今のコンボを切って、同じフレームに特殊攻撃を始める
                    _pendingCharge = 0;
                    _pendingHeavy = false;
                }
            }
            bool skilling = !locked && !evading && TickSkill(skillPress, skillNormalizedTime, grounded, sk, deltaTime);
            // 通常攻撃・強攻撃の途中でも、ガードを押した瞬間に即キャンセルしてパリィ／ガード構えへ入れる（SEKIRO 型の攻防）。
            // （致命の反撃 RiposteStep やスキル・回避中はキャンセルしない）
            if (!locked && !evading && !skilling && guardJustPressed && _attackStep.Value > 0 && _attackStep.Value != RiposteStep)
            {
                EndCombo();
                _pendingCharge = 0;
                _pendingHeavy = false;
                attackPressed = false;
                heavyPressed = false;
            }
            // 攻撃は最後。回避中/スキル中は攻撃 FSM を完全に止める。
            // FSM 更新前の段を覚えておく（下の当たり区間判定で「進捗がどの段のものか」を確かめるため）。
            int stepBeforeTick = _attackStep.Value;
            bool attacking = !locked && !evading && !skilling && TickAttack(attackPressed, heavyPressed, attackNormalizedTime, atk, heavyAtk, deltaTime);
            // 以降（当たり・剣閃の区間・踏み込み）は今のコンボの設定で判定する。
            PlayerAttackSettings act = _heavyCombo && _attackStep.Value >= 1 && _attackStep.Value <= 4 ? heavyAtk : atk;

            // --- 0.6 剣の当たり区間を決める ---
            // attackNormalizedTime は「Tick 前の段」のクリップ進捗。このフレームで段が変わった（次段へ送った・
            // 終了した・回避でキャンセルされた）なら、その進捗はもう今の段のものではないので判定しない。
            // 段が変わらず攻撃中で、進捗が当たり区間 [開始, 終了] に入っていれば当たり判定を有効にする。
            int stepNow = _attackStep.Value;
            Vector2 window = act.GetHitWindow(stepNow);
            IsHitActive = attacking
                          && stepNow == stepBeforeTick
                          && attackNormalizedTime >= window.x
                          && attackNormalizedTime <= window.y;

            // 蹴り（通常コンボの 4 段目だけ）。刃とは別の区間で、足に当たり判定を出す。
            Vector2 kickWindow = act.GetKickWindow(stepNow);
            IsKickActive = attacking
                           && stepNow == stepBeforeTick
                           && attackNormalizedTime >= kickWindow.x
                           && attackNormalizedTime <= kickWindow.y;

            // 剣閃区間も同じ考え方（段が変わったフレームは前段の進捗なので判定しない）。
            Vector2 trailWindow = act.GetTrailWindow(stepNow);
            _isSwinging.Value = attacking
                                && stepNow == stepBeforeTick
                                && attackNormalizedTime >= trailWindow.x
                                && attackNormalizedTime <= trailWindow.y;

            // --- 1. 水平方向の移動量(変位)を決める ---
            Vector3 horizontalMotion;
            float planarSpeed;
            if (dead)
            {
                // 死亡中は動かない（死亡モーションのルート移動も使わない＝倒れた場所に留まる）。
                horizontalMotion = Vector3.zero;
                planarSpeed = 0f;
                _sprintActive = false;
                _isGuarding.Value = false;
            }
            else if (scripting && ScriptedAction == PlayerScriptedAction.AutoWalk)
            {
                // 自動歩き：決まった向きへ歩きの速さで（Locomotion のブレンドが歩きのモーションになる）。
                planarSpeed = AutoWalkSpeed;
                horizontalMotion = AutoWalkDirection * (planarSpeed * deltaTime);
                _sprintActive = false;
                _isGuarding.Value = false;
            }
            else if (scripting)
            {
                // 休む：その場で止まる（モーションのルート移動も使わない）。とどめの組みだけは斬る側の踏み込みをルートモーションで進める。
                horizontalMotion = ScriptedAction == PlayerScriptedAction.Execution
                    ? new Vector3(rootMotionDelta.x, 0f, rootMotionDelta.z)
                    : Vector3.zero;
                planarSpeed = 0f;
                _sprintActive = false;
                _isGuarding.Value = false;
            }
            else if (hitReacting || parrying || evading || skilling || attacking)
            {
                // 攻撃/回避/スキル中はスティック入力では動かさず、アニメのルートモーションで踏み込む/跳ぶ。
                // rootMotionDelta は既に「変位」（速度ではない）なので dt を掛けない。
                // Y はここでは捨てて、垂直は下の重力処理に一任する（接地を安定させるため）。
                horizontalMotion = new Vector3(rootMotionDelta.x, 0f, rootMotionDelta.z);
                // 回避だけは移動距離を倍率で伸ばせる（ブリンクの距離調整）。再生速度を上げても距離は変わらないため、
                // 距離はここでルート変位そのものを拡大して調整する。0 以下は誤設定（後付けフィールドの 0 初期化など）とみなして等倍。
                if (evading)
                {
                    horizontalMotion *= EvadeDistanceScale(ev);
                }
                // 通常コンボは踏み込みを縮める（パックのモーションは 1 段 1.2〜2m 踏み込み、4 段で 6m 以上進んで敵を通り過ぎる）。
                // ダッシュ攻撃は突っ込むのが持ち味なので等倍。
                else if (attacking && _attackStep.Value != DashAttackStep && _attackStep.Value != RiposteStep)
                {
                    horizontalMotion *= act.RootMotionScale > 0f ? act.RootMotionScale : 1f;
                }
                // 特殊攻撃の突進距離の調整（シールドチャージの約 5.3m を約 4m に）。ほかの技は 1。
                else if (skilling)
                {
                    horizontalMotion *= SkillRootScale(_skillIndex.Value);
                }
                // 攻撃の踏み込みは、前方の敵の手前（AttackStopDistance）で止める（横の動きはそのまま）。
                if (attacking)
                {
                    Vector3 fwd = new Vector3(characterForward.x, 0f, characterForward.z);
                    if (fwd.sqrMagnitude > 1e-6f)
                    {
                        fwd.Normalize();
                        float ahead = Vector3.Dot(horizontalMotion, fwd);
                        float stop = AttackStopDistance; // 4 段目も剣になったので蹴り用の短い止まり距離は使わない
                        float room = Mathf.Max(0f, ForwardClearance - stop);
                        if (ahead > room) horizontalMotion -= fwd * (ahead - room);
                    }
                }
                // BlendTree(Speed) はアクションステートに上書きされるが、復帰時に走りが残らないよう 0 にしておく。
                planarSpeed = 0f;
                ResetFootwork(Vector3.zero); // 攻撃・回避などの後は勢いを持ち越さない（止まる滑りも打ち切り）
                // アクション明けに Sprint トグルが暴発しないよう、明けたら Run から始められるよう解除しておく。
                _sprintActive = false;
                _autoSprintTimer = 0f;
                // 攻撃/回避/スキル/被弾はガードより優先。アクション中はガード解除。
                _isGuarding.Value = false;
            }
            else
            {
                // ガードはホールド式の持続モード。攻撃/回避でない（この else に来た）ときだけ有効。
                bool guarding = guardHeld;
                _isGuarding.Value = guarding;

                // Sprint はトグル式：L3 を押すたびに ON/OFF が切り替わる（押し続け不要・離しても維持）。
                // ただしガード中は Sprint しない（防御中に走らせない）。
                if (sprintTogglePressed && !guarding)
                {
                    _sprintActive = !_sprintActive;
                    _autoSprintTimer = 0f;
                }
                // 入力が無くなって停止(Idle)に戻ったら、またはガード中は Sprint モードを解除する。
                // → 一度止まると次に動き出すときは Run から。
                if (inputMagnitude01 < 0.01f || guarding)
                {
                    _sprintActive = false;
                    _autoSprintTimer = 0f;
                }
                // 非ロックオン・非ガード・接地中にフル入力で走り続けると自動でスプリントに入る。
                // 広いマップの移動で毎回 L3 を押し直す手間を省き、歩く意図（軽い倒し）やロックオン中の間合い調整は邪魔しない。
                bool canAutoSprint = !guarding && grounded && !landingLock
                    && float.IsPositiveInfinity(MoveSpeedCap) && inputMagnitude01 >= 0.85f;
                if (!_sprintActive && canAutoSprint)
                {
                    _autoSprintTimer += deltaTime;
                    if (_autoSprintTimer >= AutoSprintSeconds)
                    {
                        _sprintActive = true;
                        _autoSprintTimer = 0f;
                    }
                }
                else if (!canAutoSprint)
                {
                    _autoSprintTimer = 0f;
                }
                // 上限速度：ガード中は GuardSpeed（遅め）、それ以外は Sprint なら SprintSpeed・通常は RunSpeed。
                // スティックの倒し量(0..1)で Walk〜上限を連続的に変える（軽い倒し→Walk、フル倒し→上限）。
                float maxSpeed = guarding ? g.GuardSpeed * GuardSpeedScale : (_sprintActive ? s.SprintSpeed : s.RunSpeed);
                // ロックオン中（スプリントしていない時）は歩きの速さまで（Presenter が MoveSpeedCap を入れる）。
                if (!_sprintActive) maxSpeed = Mathf.Min(maxSpeed, MoveSpeedCap);
                // スティックの倒し量は RunReachInput（7 割）で上限の速さに届く（以前は全部倒さないと走りにならず、歩きが長くて遅く感じた）。
                // 軽く倒せば歩きの速さまで連続して変わる（歩き 2.4m/s ≒ 5 割の倒し）。
                float stick = Mathf.Clamp01(inputMagnitude01 / RunReachInput);
                float wantSpeed = maxSpeed * stick * MoveSpeedScale * PerkMoveSpeedScale;
                // 着地の硬直：Medium は少しだけ動ける、Heavy は踏ん張って動かない。
                if (landingLock) wantSpeed *= LastLandWeight == TinkerTinker.Combat.LandWeight.Heavy ? 0f : MediumLandMoveScale;
                // ロックオン（横歩き）・ガード中は今まで通りきびきび（勢いを持たせると間合いの細かい調整がしにくい）。
                bool footwork = !guarding && float.IsPositiveInfinity(MoveSpeedCap) && grounded;
                Vector3 velocity = footwork ? TickFootwork(moveDirWorld, wantSpeed, inputMagnitude01, characterForward, s, deltaTime) : moveDirWorld * wantSpeed;
                if (!footwork) ResetFootwork(velocity);
                planarSpeed = velocity.magnitude;
                // 速度ベクトル → dt で変位にする。
                horizontalMotion = velocity * deltaTime;
            }

            // --- 2. 垂直方向（重力のみ）---
            if (grounded && _verticalVelocity < 0f)
            {
                // 接地中に落下速度を貯め込まないようリセット。
                // 完全な 0 ではなく僅かに下向きにして、坂や段差で浮き上がるのを防ぐ。
                _verticalVelocity = -2f;
            }
            // 毎フレーム重力で下向きに加速（Gravity は正の大きさなので引く）。
            _verticalVelocity -= s.Gravity * deltaTime;

            // --- 3. 状態を公開（Presenter 経由で Animator に反映される）---
            _planarSpeed.Value = planarSpeed;
            _isSprinting.Value = _sprintActive;

            // --- 4. このフレームの変位を返す ---
            // スキル中は縦もアニメのルートモーションに任せる（跳び上がって斬り下ろす技を、体ごと・当たり判定ごと跳ばすため）。
            // 重力は止めておき、技が終わったら普段どおり重力で着地する（技の終わりで高さが残っていても落ちる）。
            // 【なぜ】Frank のスキルは縦の動きがルートモーション側に入っていて、クリップの設定（Bake Into Pose Y）を
            // 変えても複製した .anim では効かなかった。普段どおり縦を捨てると地面に張り付いたまま空中の振りをする。
            if (skilling)
            {
                _verticalVelocity = 0f;
                // 【2026-11-18 炎の技「なんか変」の原因】クリップの縦のルートモーションは「しゃがむ（−）→跳ぶ（+）→着地のしゃがみ（−）」と
                // 地面の高さをまたいで上下する。しゃがみの −（地面より下）は CharacterController が動かせず捨てられるのに、
                // 跳ぶ＋は全部足されるので、差し引きの高さが残った（ブレイズスラッシュ・火柱は終わった時に約 1m / 0.6m 浮いたままで、
                // 操作が返ってから重力で落ちた＝着地せずにふわっと止まって見える）。
                // そこで「クリップの縦の動きの合計（_skillRootYDesired）」を覚え、地面より下には行かない値（max(合計, 0)）との差だけ動かす。
                // 地面を離れていない技（合計がずっと 0 以上）は今まで通り同じ動きになる。
                _skillRootYDesired += rootMotionDelta.y;
                float wantY = Mathf.Max(_skillRootYDesired, 0f);
                float stepY = wantY - _skillRootYApplied;
                _skillRootYApplied = wantY;
                return horizontalMotion + Vector3.up * stepY;
            }
            _skillRootYDesired = 0f;
            _skillRootYApplied = 0f;
            // 捕まっている間は動かさない（重力も止める。位置は Presenter が掴んだ部位へ寄せる）。
            if (ScriptedAction == PlayerScriptedAction.Grabbed || ScriptedAction == PlayerScriptedAction.Cable)
            {
                _verticalVelocity = 0f;
                return Vector3.zero;
            }
            // 水平変位(入力 or ルートモーション) + 垂直変位(重力) = CharacterController.Move に渡す移動量。
            return horizontalMotion + Vector3.up * (_verticalVelocity * deltaTime);
        }

        /// <summary>
        /// 攻撃コンボの有限ステートマシン。攻撃中なら true を返す。
        ///
        /// 段送り/終了は「実際のアニメ再生進捗 normalizedTime」に同期する（Animator と乖離させない）：
        ///   - 非攻撃中(step==0)に押されたら 1 段目を開始。
        ///   - 攻撃中に押されたら（最大段未満なら）次段を先行入力としてバッファ。
        ///   - 進捗が ChainPoint を超え、先行入力があれば即次段へ（スナッピー）。
        ///   - 進捗が EndPoint を超えたら、バッファがあれば次段・無ければコンボ終了(step==0)。
        ///   - 進捗が -1（当該 Attack ステートに未入場/遷移中）の間は判定を保留して待つ。
        ///     → 段送り直後に「新ステートの再生が始まる前」に誤って終了/再送りするのを防ぐ。
        ///   - 安全弁：進捗が取れないまま MaxAttackSeconds を超えたら強制解決（soft-lock 回避）。
        /// </summary>
        // ---------------------------------------------------------------- 段送りの猶予（3 段目が出にくい問題の対策・2026-11-18）
        // 試遊 4 で攻撃を 1.55 倍速・終了点 0.80 にしたため、1 段は約 0.42 秒でコンボが終わる（遷移 0.1 秒を含めても 0.5 秒強）。
        // 人間の連打（0.4〜0.5 秒間隔）だと、2 段目の途中で終了点を越えて 3 段目の入力が「新しい 1 段目」になり、3 段目がほとんど出なかった。
        // そこで、次段が残っているのに入力が間に合わず自然終了した直後 ComboResumeSeconds の間は、押した □ を「次の段」として受ける
        // （見た目は構えに戻るが、すぐ押せば続きから振れる＝連打のリズムを許す。操作の返りは遅らせない）。
        public const float ComboResumeSeconds = 0.35f;
        float _skillRootYDesired, _skillRootYApplied; // スキル中の縦のルートモーションの合計と、実際に動かした合計（下の skilling の節）
        float _comboResumeTimer;
        int _comboResumeStep;

        bool TickAttack(bool attackPressed, bool heavyPressed, float attackNormalizedTime, in PlayerAttackSettings lightAtk,
                        in PlayerAttackSettings heavyAtk, float deltaTime)
        {
            // 通常攻撃（□）と強攻撃（△）は同じ段番号の 2 本のコンボ。どちらのボタンで始めたか／次に押したかで切り替える。
            bool anyPressed = attackPressed || heavyPressed;
            PlayerAttackSettings atk = _heavyCombo && _attackStep.Value >= 1 && _attackStep.Value <= 4 ? heavyAtk : lightAtk;
            if (_attackStep.Value == 0)
            {
                // 非攻撃中。押されたら 1 段目を即開始する。ダッシュ（スプリント）中ならダッシュ攻撃（段 5）。
                if (anyPressed)
                {
                    _heavyCombo = heavyPressed && !attackPressed;
                    // パリィ成功後の受付中なら致命の反撃、ダッシュ中ならダッシュ攻撃、それ以外は 1 段目。
                    if (_riposteTimer > 0f)
                    {
                        // 段より先に「見切りか」を入れる（段の変化を購読する技名の表示が読む）。
                        IsDodgeCounter = _dodgeCounter;
                        _dodgeCounter = false;
                        _riposteTimer = 0f;
                        _attackStep.Value = RiposteStep;
                    }
                    // 鋼「盾の記憶」：返しが貯まっていれば、通常コンボ 3 段目（盾打ち）から入る。
                    else if (attackPressed && !_heavyCombo && ShieldBashArmed)
                    {
                        _attackStep.Value = 3;
                        ShieldBashSerial++;
                    }
                    // 特殊攻撃（△）はダッシュ中でもヘビースラッシュ（段 1）。ダッシュ攻撃になるのは □ だけ。
                    else if (attackPressed && !_heavyCombo && _comboResumeTimer > 0f && _comboResumeStep >= 2 && _comboResumeStep <= lightAtk.MaxCombo)
                    {
                        _attackStep.Value = _comboResumeStep; // 猶予内の □ は続きの段から
                    }
                    else _attackStep.Value = _isSprinting.Value && !_heavyCombo ? DashAttackStep : 1;
                    _comboResumeTimer = 0f;
                    _attackSafetyTimer = 0f;
                    _bufferedAttack = false;
                    SwingId++; // 新しい一振り（多段ヒット防止の記録をリセットさせる）
                    return true;
                }
                return false;
            }

            // 攻撃中。安全弁タイマーを進める。
            _attackSafetyTimer += deltaTime;

            // 攻撃中の押下は「次段の先行入力」として記録（最大段に達していれば無視）。
            // タイミングは問わず受け付け、実際の段送りは進捗しきい値で行う（取りこぼし防止）。
            // 次の段があるか（ダッシュ攻撃は 2 段目へ続く、致命の反撃は単発）。
            // 2026-11-15 試遊：強攻撃コンボ（△△△△）は廃止。△ は 1 段目（HAttack1）の単発だけで、HAttack2〜4 へは続けない
            // （hasNext=false）。単発のあとに □ を押せば、コンボ終了後に通常コンボの 1 段目から始まる。
            // 攻撃中の △ は先行入力に数えない（□ だけが次段を予約する。□ 途中の △ は派生攻撃として Presenter が別に扱う）。
            bool heavySingle = _heavyCombo && _attackStep.Value >= 1 && _attackStep.Value <= 4;
            bool hasNext = !heavySingle
                           && (_attackStep.Value == DashAttackStep
                               || (_attackStep.Value != RiposteStep && _attackStep.Value < atk.MaxCombo));
            if (attackPressed && hasNext)
            {
                _bufferedAttack = true;
                _bufferedHeavy = false;
            }

            bool canChain = _bufferedAttack && hasNext;

            // 当該 Attack ステートが再生中（進捗が取れている）なら、進捗しきい値で判定する。
            if (attackNormalizedTime >= 0f)
            {
                // 先行入力あり & その段の ChainPoint を超えた → 即次段へ（キビキビ）。
                // しきい値は「今いる段」によって変わる（段別チューニング）。
                if (canChain && attackNormalizedTime >= atk.GetChainPoint(_attackStep.Value))
                {
                    AdvanceStep();
                    return true;
                }
                // 終端(EndPoint)に到達 → 次段があれば送り、無ければコンボ終了。
                // 2026-11-15 試遊：ダッシュ攻撃（段 5）だけは候補クリップごとに戻りの長さが違うので、専用の終わりの点（0 以下なら共通）を使う。
                float endPoint = _attackStep.Value == DashAttackStep && atk.EndPointDash > 0f ? atk.EndPointDash : atk.EndPointNormalized;
                if (attackNormalizedTime >= endPoint)
                {
                    if (canChain) { AdvanceStep(); return true; }
                    // 次段が残っている通常コンボが入力待ちのまま終わった → 猶予の間は続きの段から振れる。
                    int endedStep = _attackStep.Value;
                    bool resumable = hasNext && !_heavyCombo && endedStep >= 1 && endedStep < atk.MaxCombo;
                    EndCombo();
                    if (resumable) { _comboResumeStep = endedStep + 1; _comboResumeTimer = ComboResumeSeconds; }
                    return false;
                }
                // まだ途中。安全弁タイマーは進捗が取れている限りリセットしておく
                // （正常再生中に保険が誤発火しないように）。
                _attackSafetyTimer = 0f;
                return true;
            }

            // 進捗が取れない（遷移中/未入場）。通常は数フレームで解消するので待つ。
            // ただし取れないまま長時間続いたら、誤設定とみなして強制解決する。
            if (_attackSafetyTimer >= atk.MaxAttackSeconds)
            {
                if (canChain) { AdvanceStep(); return true; }
                EndCombo();
                return false;
            }

            return true;
        }

        /// <summary>次段へ進める。タイマー/バッファをリセット。</summary>
        void AdvanceStep()
        {
            // ダッシュ攻撃の次はコンボの 2 段目へ（突っ込んで斬った勢いのまま連撃に入る）。
            // 次の段は先行入力したボタンのコンボ（□ なら通常、△ なら強攻撃）。途中で混ぜられる。
            // 段より先にコンボの種類を変える（段の変化を受けた Presenter が、正しい種類で Animator へ伝えるため）。
            // 強攻撃は単発（2026-11-15）なので、次の段は必ず通常コンボ。
            _heavyCombo = false;
            _attackStep.Value = _attackStep.Value == DashAttackStep ? 2 : _attackStep.Value + 1;
            _attackSafetyTimer = 0f;
            _bufferedAttack = false;
            SwingId++; // 次段＝新しい一振り。前の段で当てた相手にもまた当てられるようにする
        }


        /// <summary>コンボを終了して通常移動(ロコモーション)へ戻す。</summary>
        void EndCombo()
        {
            _attackStep.Value = 0;
            _attackSafetyTimer = 0f;
            _bufferedAttack = false;
        }

        /// <summary>
        /// 回避（QuickShift）の有限ステートマシン。回避中なら true を返す。
        ///
        /// 攻撃コンボと同じく終了は「実アニメ再生進捗 normalizedTime」に同期させる（Animator と乖離させない）：
        ///   - 非回避中(dir==0)に押されたら回避開始。入力方向をキャラ向き基準で F/B/L/R に量子化して採用し、
        ///     進行中の攻撃コンボがあれば即キャンセルする（dodge-cancel）。
        ///   - 回避中は段送りが無い 1 ショット。再入力・攻撃入力は無視（回避が最優先）。
        ///   - 進捗が EndPoint を超えたらロコモーションへ復帰(dir==0)。
        ///   - 進捗が -1（当該 Evade ステートに未入場/遷移中）の間は判定を保留して待つ。
        ///   - 安全弁：進捗が取れないまま MaxEvadeSeconds を超えたら強制終了（soft-lock 回避）。
        /// </summary>
        // ---------------------------------------------------------------- ロックオン中の回避：短いステップと長い転がり
        // 2026-10-28、TASKS.md C「ロックオン中の回避の種類」。以前はロックオン中も普段と同じ 1 種類のブリンク（約 3.9m）だけで、
        // 間合いの細かい出し入れと、大技から大きく逃げることの区別が無かった（研究室の指摘「プレイヤーの挙動はもっと良くできる」）。
        //   回避を押す → 短いステップ（同じ QuickShift を距離 6 割・早く戻る＝敵の目の前で半歩ずらす）
        //   ステップの途中でもう一度押す → 入力の向き（8 方向）へ転がる（Frank Sword2 の Evade＝前転・後転・側転、約 3.6m）
        // ロックオンしていない時は今まで通りのブリンク。番号は EvadeDir に入れる：1..4＝ブリンク/ステップ、5..12＝転がり。

        /// <summary>ロックオン中の回避か（Presenter が毎フレーム入れる）。true の間の回避はステップ、ステップ中の 2 回目は転がり。</summary>
        public bool EvadeStepMode { get; set; }

        /// <summary>転がりの番号の始まり（5＝前、時計回りに 6＝右前 … 12＝左前）。</summary>
        public const int RollDirBase = 5, RollDirCount = 8;
        /// <summary>ステップの距離の倍率（ブリンクの DistanceScale に掛ける）と、操作を返す進捗（ブリンクより早い）。</summary>
        const float StepDistanceRatio = 0.6f, StepEndPoint = 0.5f;
        /// <summary>ステップから転がりへつなげられる進捗（出だしの直後から）。</summary>
        const float RollChainPoint = 0.12f;
        /// <summary>転がりの距離の倍率（クリップ本来 2.9m）・操作を返す進捗・無敵の区間（転がり始め〜起き上がる手前）。</summary>
        public const float RollDistanceScale = 1.25f, RollEndPoint = 0.72f;
        static readonly Vector2 RollInvulnerableWindow = new Vector2(0f, 0.55f);

        bool _evadeIsStep; // 今の回避がロックオン中のステップか

        // ---------------------------------------------------------------- 強化「二段ワープ」「残光の衝撃」の口（章ごとの強化。Perks/PerkEffects）
        // 回避の途中でもう一度回避できる回数（Presenter が毎フレーム強化の段階から入れる。0＝今まで通り）。
        public int ExtraEvades { get; set; }
        int _evadeChain;                 // この回避で続けて出した回数
        const float WarpChainPoint = 0.3f; // 回避の進捗がここを越えたら次の回避を受け付ける（出だしの踏み込みを終えてから）

        /// <summary>続けて回避した（二段ワープ）たびに増える。Presenter は増えたフレームにアニメを最初から再生し直す（同じ方向でも）。</summary>
        public int EvadeChainSerial { get; private set; }

        /// <summary>ワープ（回避）が終わった・次のワープへつながった瞬間に増える（残光の衝撃のきっかけ。割り込まれて終わった時は増えない）。</summary>
        public int EvadeFinishSerial { get; private set; }

        /// <summary>今の回避が転がりか。</summary>
        public bool IsRolling => IsRollDir(_evadeDir.Value);
        public static bool IsRollDir(int dir) => dir >= RollDirBase && dir < RollDirBase + RollDirCount;

        /// <summary>
        /// 転がりの向きを 8 方向で決める（キャラの前方基準、45° ずつ）。入力が無ければ fallback（ステップの向き 1..4）を引き継ぐ。
        /// 戻り値は 5..12（5＝前、6＝右前、7＝右、8＝右後ろ、9＝後ろ、10＝左後ろ、11＝左、12＝左前）。
        /// </summary>
        public static int ResolveRollDir(Vector3 moveDirWorld, Vector3 characterForward, int fallbackStepDir)
        {
            if (new Vector3(moveDirWorld.x, 0f, moveDirWorld.z).sqrMagnitude < 0.0001f)
            {
                return fallbackStepDir switch { 2 => RollDirBase + 4, 3 => RollDirBase + 6, 4 => RollDirBase + 2, _ => RollDirBase };
            }
            Vector3 fwd = new Vector3(characterForward.x, 0f, characterForward.z);
            fwd = fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;
            float angle = Vector3.SignedAngle(fwd, new Vector3(moveDirWorld.x, 0f, moveDirWorld.z).normalized, Vector3.up); // 右回りが正
            int sector = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;
            return RollDirBase + sector;
        }

        /// <summary>
        /// 方向ごとの距離の補正（1＝前・2＝後ろ・3＝左・4＝右）。QuickShift のクリップは方向で動く量が違う
        /// （Play 実測・倍率 2.5 で 前 4.44m／後ろ 5.42m／左 5.86m／右 4.45m）ため、そのままだと後ろと左だけ遠くへ飛ぶ。
        /// 前・右を基準（1.0）に、後ろ・左を縮めて 4 方向とも約 3.9m にそろえる（2026-11-16 試遊 4）。
        /// </summary>
        public static float BlinkDirectionBalance(int dir) => dir switch { 2 => 0.82f, 3 => 0.76f, _ => 1f };

        /// <summary>今の回避の距離の倍率（転がり・ステップ・ブリンク）。</summary>
        float EvadeDistanceScale(in PlayerEvadeSettings ev)
        {
            float blink = ev.DistanceScale > 0f ? ev.DistanceScale : 1f;
            if (IsRolling) return RollDistanceScale;
            blink *= BlinkDirectionBalance(_evadeDir.Value);
            return _evadeIsStep ? blink * StepDistanceRatio : blink;
        }

        bool TickEvade(
            bool evadePressed,
            float evadeNormalizedTime,
            Vector3 moveDirWorld,
            Vector3 characterForward,
            bool grounded,
            in PlayerEvadeSettings ev,
            float deltaTime)
        {
            if (_evadeDir.Value == 0)
            {
                // 非回避中。接地中に押されたら回避を即開始する（空中回避は今回スコープ外）。
                if (evadePressed && grounded)
                {
                    // 入力方向をキャラの向き基準で4分割し、対応する QuickShift 方向(1..4)を決める。
                    _evadeDir.Value = ResolveEvadeDir(moveDirWorld, characterForward);
                    _evadeIsStep = EvadeStepMode;
                    _evadeSafetyTimer = 0f;
                    _evadeChain = 0;
                    // 回避は最優先。進行中のコンボ・スキルを打ち切ってから回避へ（dodge-cancel / skill-cancel）。
                    // （Tick 側で回避を最初に評価しているので、この後 TickSkill/TickAttack は呼ばれない＝完全停止。）
                    EndCombo();
                    EndSkill();
                    return true;
                }
                return false;
            }

            // 回避中。安全弁タイマーを進める。
            _evadeSafetyTimer += deltaTime;

            // ステップの途中でもう一度押したら、入力の向きへ転がる（ステップ → 転がりの 2 段回避）。
            if (_evadeIsStep && !IsRolling && evadePressed && grounded && evadeNormalizedTime >= RollChainPoint)
            {
                _evadeDir.Value = ResolveRollDir(moveDirWorld, characterForward, _evadeDir.Value);
                _evadeSafetyTimer = 0f;
                return true;
            }

            // 強化「二段ワープ」：回避の途中でもう一度押したら、入力の向きへ続けて回避する（ステート→転がりの 2 段回避が済んだ後・ブリンクの途中）。
            // 同じ向きでも最初から再生し直したいので、Presenter は EvadeChainSerial の変化を見て直接クリップを切り替える。
            if (ExtraEvades > _evadeChain && evadePressed && grounded && evadeNormalizedTime >= WarpChainPoint && (IsRolling || !_evadeIsStep))
            {
                _evadeChain++;
                _evadeDir.Value = IsRolling ? ResolveRollDir(moveDirWorld, characterForward, _evadeDir.Value)
                                            : ResolveEvadeDir(moveDirWorld, characterForward);
                _evadeSafetyTimer = 0f;
                EvadeChainSerial++;
                EvadeFinishSerial++; // 今のワープはここで終わった扱い（残光の衝撃は 1 回ごとに出る）
                return true;
            }

            // 当該 Evade ステートが再生中（進捗が取れている）なら、終了進捗で判定する。
            if (evadeNormalizedTime >= 0f)
            {
                float endPoint = IsRolling ? RollEndPoint : _evadeIsStep ? StepEndPoint : ev.EndPointNormalized;
                if (evadeNormalizedTime >= endPoint)
                {
                    EvadeFinishSerial++; // 最後まで回避しきった（割り込みでない）
                    EndEvade();
                    return false;
                }
                // まだ途中。正常再生中は安全弁が誤発火しないようリセットしておく。
                _evadeSafetyTimer = 0f;
                return true;
            }

            // 進捗が取れない（遷移中/未入場）。通常は数フレームで解消するので待つ。
            // 取れないまま長時間続いたら誤設定とみなして強制終了する。
            if (_evadeSafetyTimer >= ev.MaxEvadeSeconds)
            {
                EndEvade();
                return false;
            }

            return true;
        }

        /// <summary>
        /// 被弾リアクションを始める（PlayerPresenter が被弾判定の結果「食らった」ときに呼ぶ）。
        /// 最優先の割り込みなので、進行中のコンボ・スキル・回避をすべて打ち切る。
        /// 被弾中にもう一発食らったら、のけぞりを最初からやり直す（HitReactionCount が増える）。
        /// </summary>
        /// <param name="hitDir">反応の番号（PlayerHitReactions。1 = 左から / 2 = 右から は HitGeometry.ResolveSide と同じ値）。</param>
        public void StartHitReaction(int hitDir)
        {
            if (_isDead.Value) return;
            EndScripted(); // 灯火の雫・休むは被弾で中断（回復前なら回復しない）
            EndAir();      // 空中で食らったら空中の行動は打ち切り（落ちる）
            EndCombo();
            EndSkill();
            EndEvade();
            _isGuarding.Value = false;
            _hitReactDir.Value = hitDir;
            _hitSafetyTimer = 0f;
            HitReactionCount++;
        }

        /// <summary>
        /// 死亡/復活を反映する（PlayerHealthModel の IsDead を Presenter が流す）。
        /// 死亡したら行動をすべて打ち切り、以降は Tick で一切動かさない。
        /// </summary>
        public void SetDead(bool dead)
        {
            _isDead.Value = dead;
            if (!dead) return;
            EndAir();
            EndCombo();
            EndSkill();
            EndEvade();
            _hitReactDir.Value = 0;
            _isGuarding.Value = false;
            _sprintActive = false;
        }

        /// <summary>
        /// 今この瞬間、回避の無敵時間中か（攻撃をすり抜けるか）。
        /// 回避中で、回避クリップの進捗が無敵区間に入っていれば true。
        /// 回避の出だし（ステートへの遷移中で進捗がまだ取れない -1）は無敵に含める
        /// （押した直後の数フレームで食らうと「避けたのに当たった」と感じるため）。
        /// </summary>
        public bool IsInvulnerable(in PlayerDamageSettings dmg)
        {
            if (_airAction.Value == PlayerAirAction.AirEvade) return true; // 強化「空中回避」：ブリンクの間は全区間無敵
            if (_evadeDir.Value == 0) return false;
            float nt = _lastEvadeNormalizedTime;
            if (nt < 0f) return true;
            Vector2 window = IsRolling ? RollInvulnerableWindow : dmg.EvadeInvulnerableWindow;
            return nt >= window.x && nt <= window.y;
        }

        /// <summary>
        /// 被弾リアクションの有限ステートマシン。被弾中なら true。
        /// 終了は攻撃・回避と同じく「実アニメの進捗(normalizedTime)」に同期する（HitEndPointNormalized で操作を返す）。
        /// 進捗が取れない（遷移中）間は待ち、MaxHitSeconds を超えたら安全弁で強制終了。
        /// </summary>
        bool TickHitReact(float hitNormalizedTime, in PlayerDamageSettings dmg, float deltaTime)
        {
            if (_hitReactDir.Value == 0) return false;

            _hitSafetyTimer += deltaTime;
            if (hitNormalizedTime >= 0f)
            {
                // 操作を返す進捗は反応ごと（軽いのけぞり・強い一撃でよろける・ダウン、PlayerHitReactions）。
                if (hitNormalizedTime >= PlayerHitReactions.EndPoint(_hitReactDir.Value))
                {
                    EndHitReact();
                    return false;
                }
                _hitSafetyTimer = 0f;
                return true;
            }
            if (_hitSafetyTimer >= dmg.MaxHitSeconds)
            {
                EndHitReact();
                return false;
            }
            return true;
        }

        /// <summary>
        /// パリィのモーション（弾いた直後の硬直）。パリィ中なら true。終わりはクリップの進捗 ParryEndPoint。
        /// 攻撃を押したら即終わる（その同じフレームに攻撃 FSM が致命の反撃を始める）。
        /// </summary>
        bool TickParry(bool attackPressed, float parryNormalizedTime, in PlayerGuardSettings g, float deltaTime)
        {
            if (!IsParrying) return false;
            if (attackPressed && _riposteTimer > 0f) { IsParrying = false; return false; }
            _parrySafetyTimer += deltaTime;
            if ((parryNormalizedTime >= 0f && parryNormalizedTime >= g.ParryEndPoint) || _parrySafetyTimer >= Mathf.Max(0.3f, g.MaxParrySeconds))
            {
                IsParrying = false;
                return false;
            }
            return true;
        }

        /// <summary>吹き飛ばされて倒れている（ダウン中）か。倒れている間はほかの攻撃を受けない（Presenter）。</summary>
        public bool IsKnockedDown => PlayerHitReactions.IsKnockdown(_hitReactDir.Value);

        void EndHitReact()
        {
            _hitReactDir.Value = 0;
            _hitSafetyTimer = 0f;
        }

        /// <summary>回避を終了して通常移動(ロコモーション)へ戻す。</summary>
        void EndEvade()
        {
            _evadeDir.Value = 0;
            _evadeSafetyTimer = 0f;
        }

        /// <summary>
        /// 特殊スキルの有限ステートマシン。発動中なら true を返す。回避の FSM に倣う（一過性アクション）。
        ///
        ///   - 非発動(index==0)時：スキル番号が押され、そのスキルのクールダウンが空き、接地中、かつ
        ///     コンボ中でない(_attackStep==0)なら発動。クールダウンを再セットする。
        ///   - 発動中：終了は実アニメ進捗(normalizedTime)に同期。EndPoint 到達でロコモーションへ復帰。
        ///     再入力・攻撃入力は無視。nt<0(遷移中/未入場)は待機、MaxSkillSeconds 超過で安全終了。
        /// （クールダウンの減算は Tick 冒頭で常時行うので、ここでは「空いているか」だけを見る。）
        /// </summary>
        bool TickSkill(int skillPressedIndex, float skillNormalizedTime, bool grounded, in PlayerSkillSettings sk, float deltaTime)
        {
            if (_skillIndex.Value == 0)
            {
                // 無双乱舞：コンボの途中でも割り込んで出せる（撃てるかどうか＝ゲージ満タンは Presenter が見て、
                // 撃てない時は押されていないことにして渡してくる）。
                if (skillPressedIndex == UltimateSkillIndex && grounded)
                {
                    EndCombo();
                    _skillIndex.Value = UltimateSkillIndex;
                    _skillSafetyTimer = 0f;
                    return true;
                }

                // 派生攻撃：コストもクールダウンも無い（通常攻撃の延長）。
                if (IsChargeIndex(skillPressedIndex) && grounded)
                {
                    EndCombo();
                    _skillIndex.Value = skillPressedIndex;
                    _skillSafetyTimer = 0f;
                    return true;
                }

                // 非発動中。押されたスキルが「番号有効・クールダウン空き・接地」なら発動する。
                // コンボの途中でも出せる（コンボを切ってスキルへつなぐ＝通常攻撃からスキルへの流れ）。
                if (skillPressedIndex >= 1 && skillPressedIndex <= 3
                    && grounded
                    && _skillCooldownTimers[skillPressedIndex - 1] <= 0f)
                {
                    EndCombo();
                    _skillIndex.Value = skillPressedIndex;
                    _skillCooldownTimers[skillPressedIndex - 1] = sk.GetCooldown(skillPressedIndex);
                    _skillSafetyTimer = 0f;
                    return true;
                }
                return false;
            }

            // 発動中。安全弁タイマーを進める。
            _skillSafetyTimer += deltaTime;

            // 当該 Skill ステートが再生中（進捗が取れている）なら、終了進捗で判定する。
            if (skillNormalizedTime >= 0f)
            {
                // 派生攻撃は早めに戻す（パックのスキルは戻りが長い。通常攻撃の流れに素早く戻れるように）。
                float end = IsChargeIndex(_skillIndex.Value) ? ChargeEndPoint(_skillIndex.Value, sk.ChargeEndPointNormalized)
                                                              : sk.EndPointNormalized;
                if (skillNormalizedTime >= end)
                {
                    EndSkill();
                    return false;
                }
                // まだ途中。正常再生中は安全弁が誤発火しないようリセットしておく。
                _skillSafetyTimer = 0f;
                return true;
            }

            // 進捗が取れない（遷移中/未入場）。通常は数フレームで解消するので待つ。
            // 取れないまま長時間続いたら誤設定とみなして強制終了する。
            if (_skillSafetyTimer >= sk.MaxSkillSeconds)
            {
                EndSkill();
                return false;
            }

            return true;
        }

        /// <summary>スキルを終了して通常移動(ロコモーション)へ戻す。</summary>
        void EndSkill()
        {
            _skillIndex.Value = 0;
            _skillSafetyTimer = 0f;
        }

        /// <summary>
        /// 「進みたいワールド方向」を「キャラの向き基準の前後左右」に変換し、回避方向(1=F,2=B,3=L,4=R)を返す。
        /// 4方向の QuickShift クリップから最も近い 1 つを選ぶための量子化。純粋計算なので EditMode でテストできる。
        ///
        /// 入力がほぼゼロ（ニュートラル）のときは前方(F)を既定にする（ユーザー決定）。
        /// それ以外は「前後成分(forward との内積)」と「左右成分(右ベクトルとの内積)」の大きい方の軸を採用し、
        /// 符号で前/後・右/左を決める。右ベクトルは up×forward（左手座標系の Unity で forward の右）。
        /// </summary>
        public static int ResolveEvadeDir(Vector3 moveDirWorld, Vector3 characterForward)
        {
            // ニュートラル（入力なし）→ 前方ステップ。
            if (moveDirWorld.sqrMagnitude < 0.0001f)
            {
                return 1; // F
            }

            // キャラの前方を水平に正規化（万一ゼロなら世界 forward でフォールバック）。
            Vector3 fwd = new Vector3(characterForward.x, 0f, characterForward.z);
            fwd = fwd.sqrMagnitude < 0.0001f ? Vector3.forward : fwd.normalized;
            // 右 = up × forward（Unity は左手系なのでこの順で「キャラの右」になる）。
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            Vector3 dir = new Vector3(moveDirWorld.x, 0f, moveDirWorld.z).normalized;
            float forwardAmount = Vector3.Dot(dir, fwd);   // +前 / -後
            float rightAmount = Vector3.Dot(dir, right);   // +右 / -左

            // 前後軸と左右軸の「効いている度合い」が大きい方を採用して4分割する。
            if (Mathf.Abs(forwardAmount) >= Mathf.Abs(rightAmount))
            {
                return forwardAmount >= 0f ? 1 : 2; // F : B
            }
            return rightAmount >= 0f ? 4 : 3;       // R : L
        }

        /// <summary>
        /// ガード停止中の「その場回頭」方向を返す（0=揃った / 1=右(TurnR) / 2=左(TurnL)）。
        /// 現在の向き currentForward と目標の向き targetForward（＝カメラ前方）の符号付き角を取り、
        /// 角度が deadzone 以内なら「揃った」とみなして 0、右に回るなら 1、左なら 2 を返す。純粋計算でテスト可能。
        /// </summary>
        public static int ResolveGuardTurn(Vector3 currentForward, Vector3 targetForward, float deadzoneDeg)
        {
            // 水平投影（上下成分を捨てる）。どちらかがほぼゼロなら回頭しない。
            Vector3 cur = new Vector3(currentForward.x, 0f, currentForward.z);
            Vector3 tgt = new Vector3(targetForward.x, 0f, targetForward.z);
            if (cur.sqrMagnitude < 0.0001f || tgt.sqrMagnitude < 0.0001f)
            {
                return 0;
            }

            // up 軸まわりの符号付き角。+ が右回り（時計回り）、- が左回り。
            float angle = Vector3.SignedAngle(cur.normalized, tgt.normalized, Vector3.up);
            if (Mathf.Abs(angle) <= deadzoneDeg)
            {
                return 0; // ほぼ揃っている → 回頭アニメ無し（Idle へ）
            }
            return angle > 0f ? 1 : 2; // 右(TurnR) : 左(TurnL)
        }

        /// <summary>
        /// VContainer が Scope 破棄時に自動で呼ぶ。公開している Reactive リソースを解放する。
        /// </summary>
        public void Dispose()
        {
            _planarSpeed.Dispose();
            _isSwinging.Dispose();
            _isSprinting.Dispose();
            _attackStep.Dispose();
            _evadeDir.Dispose();
            _isGuarding.Dispose();
            _skillIndex.Dispose();
            _hitReactDir.Dispose();
            _isDead.Dispose();
            _airAction.Dispose();
            _specialStarted.Dispose();
        }
    }

    /// <summary>プレイヤーの「決まった動作」（その間は動けない一過性の動作）。</summary>
    /// <summary>足運びの動作（止まる滑り・切り返し）。</summary>
    public enum LocomotionAction
    {
        None,
        BrakeRun,    // 走りから止まる（短い滑り）
        BrakeSprint, // ダッシュから止まる（長い滑り）
        PivotLeft,   // 走りから逆へ：左回りに切り返す
        PivotRight,  // 右回りに切り返す
        // 以下は見た目だけの合図（移動は止めない。LocomotionPolish.ResolveStart）
        StartLeft,   // 止まった所から走り出す：左足の踏み込み（ARPG Sprint_Start_L）
        StartRight,  // 右足の踏み込み
        TurnLeft,    // 大きく振り向く：その場で左へ旋回（ARPG Turn_90L）
        TurnRight,   // 右へ旋回
    }

    public enum PlayerScriptedAction
    {
        None,
        Drink, // 灯火の雫を飲む（Potion_Drink）
        Rest,  // 灯火台で休む（Bonfire_Start → Bonfire_Idle → Bonfire_End）
        AutoWalk, // 決まった方向へ自動で歩く（ボス部屋の霧をくぐる演出＝フロムゲーの霧の門）
        WakeUp,   // 倒れた姿勢から起き上がる（章の始まり＝目覚めの演出。Frank の Getup01）
        Arrive,   // 灯火台の前で片膝から立ち上がる（祠から渡ってきた・灯火台から復活した時。Bonfire_End）
        Deathblow, // 致命の一撃：ダウンしたボス・武将へ剣を突き下ろす（Frank の Grab02）。最中は無敵
        Execution, // とどめの組み：体幹を崩した隊長・兵長・重装兵を、斬る側と斬られる側の組のモーションで仕留める（Frank の Critical_Warrior）。最中は無敵
        Grabbed,   // 拘束攻撃で捕まっている（ボスの顎に吊られる。動けない・重力なし。位置は Presenter が掴んだ部位へ寄せる）
        Cable,     // 第 5 章の電線を滑っている（剣を引っかけてぶら下がる。動けない・重力なし。位置は FortressPresenter が電線に沿って動かす）
    }
}

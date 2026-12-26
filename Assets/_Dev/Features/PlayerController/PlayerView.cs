using System.Collections.Generic;
using Shun0.Foundations;
using TinkerTinker.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// プレイヤーの View（MonoBehaviour）。
    /// 「Input System を読む」「CharacterController を動かす」「Transform を回す」
    /// 「Animator パラメータを更新する」という Unity 依存の処理だけを担当する。
    /// 移動の計算ロジックは PlayerModel、結線は PlayerPresenter が持つ（MVP 分離）。
    ///
    /// ReactiveView を継承しているので、購読を <c>Disposables</c> に積めば
    /// OnDestroy で自動的に破棄される（今回は直接の購読は無いが規約に合わせる）。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerView : ReactiveView, IPlayerView
    {
        [Header("References")]
        [Tooltip("移動を適用する CharacterController。未設定なら同じ GameObject から自動取得")]
        [SerializeField] CharacterController _characterController;

        [Tooltip("移動アニメを再生する Animator（子のモデルに付く場合が多い）")]
        [SerializeField] Animator _animator;

        [Tooltip("移動方向の基準にするカメラ。未設定なら Camera.main を使う")]
        [SerializeField] Transform _cameraTransform;

        [Header("Input  (InputSystem_Actions の Player マップから割り当て)")]
        [Tooltip("Player/Move (Value, Vector2)")]
        [SerializeField] InputActionReference _moveAction;

        [Tooltip("Player/Sprint (Button)")]
        [SerializeField] InputActionReference _sprintAction;

        [Tooltip("Player/Attack (Button)")]
        [SerializeField] InputActionReference _attackAction;

        [Tooltip("Player/Evade (Button)")]
        [SerializeField] InputActionReference _evadeAction;

        [Tooltip("Player/Guard (Button, ホールド)")]
        [SerializeField] InputActionReference _guardAction;

        [Tooltip("Player/Skill1 (Button, LT+□ など)")]
        [SerializeField] InputActionReference _skill1Action;

        [Tooltip("Player/Skill2 (Button, LT+△ など)")]
        [SerializeField] InputActionReference _skill2Action;

        [Tooltip("Player/Skill3 (Button, LT+○ など)")]
        [SerializeField] InputActionReference _skill3Action;

        [Tooltip("Player/Rest (Button, 十字キー上 / G)。灯火台の前で休む")]
        [SerializeField] InputActionReference _restAction;

        [Tooltip("Player/UseItem (Button, 十字キー下 / X)。灯火の雫を飲む")]
        [SerializeField] InputActionReference _useItemAction;

        [Tooltip("Player/Menu (Button, Start / Esc)。クリア画面からやり直す")]
        [SerializeField] InputActionReference _menuAction;

        [Tooltip("Player/HeavyAttack (Button, △ / E)。特殊攻撃（押す）／強化特殊攻撃（0.25 秒長押し）")]
        [SerializeField] InputActionReference _heavyAttackAction;

        [Tooltip("Player/Musou (Button, RB / V)。無双ゲージが満タンなら無双乱舞")]
        [SerializeField] InputActionReference _musouAction;

        [Tooltip("Player/SkillModifier (Button, LT)。押下中は通常攻撃を抑制する")]
        [SerializeField] InputActionReference _skillModifierAction;

        [Tooltip("ジャンプ（Player/Jump：○ / C）")]
        [SerializeField] InputActionReference _jumpAction;

        [Header("Tuning")]
        [SerializeField] PlayerMoveSettings _moveSettings = PlayerMoveSettings.Default;
        [SerializeField] PlayerAttackSettings _attackSettings = PlayerAttackSettings.Default;
        [Tooltip("特殊攻撃（ヘビースラッシュ＝強攻撃 1 段目）の刃の設定")]
        [SerializeField] PlayerAttackSettings _heavyAttackSettings = PlayerAttackSettings.HeavyDefault;
        [SerializeField] PlayerEvadeSettings _evadeSettings = PlayerEvadeSettings.Default;
        [SerializeField] PlayerGuardSettings _guardSettings = PlayerGuardSettings.Default;
        [SerializeField] PlayerSkillSettings _skillSettings = PlayerSkillSettings.Default;
        [SerializeField] PlayerDamageSettings _damageSettings = PlayerDamageSettings.Default;
        [SerializeField] PlayerCrowdSettings _crowdSettings = PlayerCrowdSettings.Default;
        [SerializeField] PlayerResourceSettings _resourceSettings = PlayerResourceSettings.Default;
        [Tooltip("ジャンプ・空中攻撃・急降下斬り")]
        [SerializeField] PlayerAirSettings _airSettings = PlayerAirSettings.Default;
        [Tooltip("スキル 3 つと無双乱舞の技データ（当たる形・タイミング・演出）")]
        [SerializeField] PlayerSkillMoveset _skillMoveset = PlayerSkillMoveset.CreateDefault();

        [Header("Animator")]
        [Tooltip("Speed 値をなまして BlendTree の切替を滑らかにする時間 (秒)")]
        [SerializeField] float _speedDampTime = 0.1f;

        [Header("Weapon Hitbox（剣の当たり判定）")]
        [Tooltip("刃の根元。Weapon_Sword の下の空 GameObject（剣閃 WeaponTrail と同じものを流用できる）")]
        [SerializeField] Transform _bladeBase;

        [Tooltip("刃の先端。Weapon_Sword の下の空 GameObject")]
        [SerializeField] Transform _bladeTip;

        [Tooltip("刃カプセルの半径 (m)。見た目の刃幅より太めにすると“当たった感”が安定する（アクションゲームは見た目より大きめが定番）")]
        [SerializeField] float _bladeRadius = 0.35f;

        [Tooltip("当たり判定を刃先からさらに伸ばす長さ (m)。大きな敵に届かない・かすっただけで外れる、を減らす")]
        [SerializeField] float _bladeReachExtension = 0.9f; // 無双の大きな斬撃（剣閃 WeaponTrail._tipExtension も同じ値＝光った所まで当たる）

        [Tooltip("検索対象のレイヤー。未設定(Nothing)なら起動時に \"Hurtbox\" レイヤーを自動で使う")]
        [SerializeField] LayerMask _hurtboxMask;

        [Tooltip("前フレーム→今フレームの刃の移動を何 m 刻みで補間判定するか。小さいほど取りこぼしにくいが重い")]
        [SerializeField] float _sweepStepDistance = 0.15f;

        [Tooltip("蹴る足（通常コンボ 4 段目の蹴り）。すね〜つま先のカプセルで当たり判定する")]
        [SerializeField] HumanBodyBones _kickFoot = HumanBodyBones.LeftFoot; // SS_Attack4 は左足で蹴る（実測）

        [Tooltip("蹴りのカプセルの半径 (m)")]
        [SerializeField] float _kickRadius = 0.35f;

        [Tooltip("Scene ビューに刃カプセルを表示する（赤=当たり区間中 / 黄=区間外）")]
        [SerializeField] bool _drawBladeGizmo = true;

        [Header("Debug（表示専用。値を書き換えても反映されない）")]
        [Tooltip("現在 HP。Play 中に被弾で減るのを Inspector で確認する用")]
        [SerializeField] float _debugHp;

        // Animator のパラメータ名は文字列だが、毎フレーム文字列比較すると遅いので
        // ハッシュにキャッシュする。ここの名前は AnimatorController 側のパラメータ名と一致させる。
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int AttackStepHash = Animator.StringToHash("AttackStep");
        static readonly int AttackTriggerHash = Animator.StringToHash("AttackTrigger");
        static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeed");
        static readonly int EvadeDirHash = Animator.StringToHash("EvadeDir");
        static readonly int EvadeTriggerHash = Animator.StringToHash("EvadeTrigger");
        static readonly int IsGuardingHash = Animator.StringToHash("IsGuarding");
        static readonly int GuardTurnHash = Animator.StringToHash("GuardTurn");
        static readonly int SkillIndexHash = Animator.StringToHash("SkillIndex");
        static readonly int SkillTriggerHash = Animator.StringToHash("SkillTrigger");
        static readonly int EvadeSpeedHash = Animator.StringToHash("EvadeSpeed");
        static readonly int SkillSpeedHash = Animator.StringToHash("SkillSpeed");
        static readonly int AirAttackSpeedHash = Animator.StringToHash("AirAttackSpeed");

        // 空中のステート（Tinker/Animation/Setup Air States で作る）。遷移は配線せず CrossFadeInFixedTime で直接切り替える。
        // JumpStart→JumpAir、JumpLand/PlungeLand→Locomotion だけは終了時間の遷移。
        static readonly int JumpStartHash = Animator.StringToHash("JumpStart");
        static readonly int JumpAirHash = Animator.StringToHash("JumpAir");
        static readonly int JumpLandHash = Animator.StringToHash("JumpLand");
        static readonly int AirAttack1Hash = Animator.StringToHash("AirAttack1");
        static readonly int AirAttack2Hash = Animator.StringToHash("AirAttack2");
        static readonly int AirAttack3Hash = Animator.StringToHash("AirAttack3");
        static readonly int PlungeHash = Animator.StringToHash("Plunge");
        static readonly int PlungeLandHash = Animator.StringToHash("PlungeLand");

        static int AirStateHash(PlayerAirAction action) => action switch
        {
            PlayerAirAction.Jump => JumpAirHash,
            PlayerAirAction.Attack1 => AirAttack1Hash,
            PlayerAirAction.Attack2 => AirAttack2Hash,
            PlayerAirAction.Attack3 => AirAttack3Hash,
            PlayerAirAction.Attack4 => AirAttack2Hash, // 強化「長い滞空」段階 2 の 4 段目：2 段目と同じ斬り下ろしを使い回す
            PlayerAirAction.Plunge => PlungeHash,
            PlayerAirAction.PlungeLand => PlungeLandHash,
            _ => 0,
        };
        static readonly int MoveAnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");
        static readonly int StrafeHash = Animator.StringToHash("Strafe");
        static readonly int MoveXHash = Animator.StringToHash("MoveX");
        static readonly int MoveYHash = Animator.StringToHash("MoveY");
        static readonly int StrafeAnimSpeedHash = Animator.StringToHash("StrafeAnimSpeed");
        static readonly int HitDirHash = Animator.StringToHash("HitDir");
        static readonly int HitTriggerHash = Animator.StringToHash("HitTrigger");
        static readonly int IsDeadHash = Animator.StringToHash("IsDead");

        // 被弾ステート名("Hit_L"/"Hit_R")のハッシュ。HitDir(1..2)−1 でインデックス参照する（攻撃・回避と同型）。
        static readonly int[] HitStateHashes =
        {
            Animator.StringToHash("Hit_L"),
            Animator.StringToHash("Hit_R"),
        };

        // 子孫の Hurtbox（プレイヤーの食らい判定）。Awake で一度だけ集める。
        Hurtbox[] _hurtboxes;

        // 攻撃ステート名("Attack1".."Attack4")のハッシュ。GetCurrentAnimatorStateInfo の shortNameHash と
        // 突き合わせて「今どの攻撃クリップが再生中か」を判定する。インデックス0 = Attack1。
        // ステート名は AnimatorController 側のステート名と一致させること。
        static readonly int[] AttackStateHashes =
        {
            Animator.StringToHash("Attack1"),
            Animator.StringToHash("Attack2"),
            Animator.StringToHash("Attack3"),
            Animator.StringToHash("Attack4"),
            Animator.StringToHash("Attack5"), // ダッシュ攻撃（PlayerModel.DashAttackStep）
            Animator.StringToHash("Attack6"), // 致命の反撃（PlayerModel.RiposteStep）
        };
        static readonly int BlockedStateHash = Animator.StringToHash("Blocked");
        static readonly int IsParryingHash = Animator.StringToHash("IsParrying");
        static readonly int ParryStateHash = Animator.StringToHash("Parry");

        // 回避ステート名("Evade_F/B/L/R")のハッシュ。EvadeDir(1..4)−1 でインデックス参照する。
        // インデックス0=Evade_F(前), 1=Evade_B(後), 2=Evade_L(左), 3=Evade_R(右)。
        // ステート名は AnimatorController 側のステート名と一致させること。
        static readonly int[] EvadeStateHashes =
        {
            Animator.StringToHash("Evade_F"),
            Animator.StringToHash("Evade_B"),
            Animator.StringToHash("Evade_L"),
            Animator.StringToHash("Evade_R"),
        };

        // スキルステート名("Skill1".."Skill3")のハッシュ。SkillIndex(1..3)−1 でインデックス参照する。
        // ステート名は AnimatorController 側のステート名と一致させること。
        static readonly int[] SkillStateHashes =
        {
            Animator.StringToHash("Skill1"),
            Animator.StringToHash("Skill2"),
            Animator.StringToHash("Skill3"),
            Animator.StringToHash("Skill4"), // 無双乱舞（PlayerModel.UltimateSkillIndex）
        };

        // 派生攻撃のステート（C2〜C5＝スキル番号 12〜15。Charge1 は使わない）。遷移は配線せず CrossFadeInFixedTime で直接切り替える
        // （AnyState のトリガーだと遷移中に残って遅れて発動することがあった＝パリィと同じ理由）。戻りは ChargeN→Locomotion（SkillIndex==0）。
        static readonly int[] ChargeStateHashes =
        {
            Animator.StringToHash("Charge1"),
            Animator.StringToHash("Charge2"),
            Animator.StringToHash("Charge3"),
            Animator.StringToHash("Charge4"),
            Animator.StringToHash("Charge5"),
            Animator.StringToHash("Charge6"), // 残光：シャドウスラスト
            Animator.StringToHash("Charge7"), // 残光：ミラージュ
            Animator.StringToHash("Charge8"), // 氷：フロストエッジ
            Animator.StringToHash("Charge9"), // 氷：フロストブルーム
            Animator.StringToHash("Charge10"), // 灯の精：ウィスプショット
            Animator.StringToHash("Charge11"), // 灯の精：ウィスプレギオン
            Animator.StringToHash("Charge12"), // 狂戦士：ブラッドラッシュ
            Animator.StringToHash("Charge13"), // 狂戦士：ラストフューリー
            Animator.StringToHash("Charge14"), // 雷：雷突き
            Animator.StringToHash("Charge15"), // 雷：雷鳴の円
            Animator.StringToHash("Charge16"), // 炎：炎の斬り下ろし
            Animator.StringToHash("Charge17"), // 炎：火柱
            Animator.StringToHash("Charge18"), // 鋼：シールドチャージ
            Animator.StringToHash("Charge19"), // 鋼：不動の構え
        };

        static int SkillStateHash(int index)
        {
            if (PlayerModel.IsChargeIndex(index))
            {
                // 技データを先に足した枠は、Animator のステートが揃うまで再生しない。
                int charge = index - PlayerModel.ChargeIndexBase - 1;
                return charge < ChargeStateHashes.Length ? ChargeStateHashes[charge] : 0;
            }
            if (index >= 1 && index <= SkillStateHashes.Length) return SkillStateHashes[index - 1];
            return 0;
        }

        // OnAnimatorMove で蓄積したルートモーション変位。Presenter が ConsumeRootMotionDelta() で
        // 取り出してクリアする。攻撃中(applyRootMotion=true)のみ非ゼロになる。
        Vector3 _rootMotionDelta;

        // --- 剣の当たり判定用 ---
        // 前フレーム位置からの補間を含むカプセル判定は、敵の攻撃判定（AttackHitbox）と共通の CapsuleSweeper に任せる。
        readonly CapsuleSweeper _bladeSweeper = new();
        readonly CapsuleSweeper _kickSweeper = new();
        bool _kickActiveForGizmo;

        // Gizmo の色分け用（直近フレームが当たり区間中だったか）。
        bool _bladeActiveForGizmo;

        // ===== 入力の読み取り（IPlayerView 実装）=====
        // InputActionReference.action から直接読む。Presenter は Tick 内でこれらを参照する。

        public Vector2 MoveInput =>
            _moveAction != null ? _moveAction.action.ReadValue<Vector2>() : Vector2.zero;

        // WasPressedThisFrame は「押した瞬間のフレームだけ true」。Sprint の ON/OFF トグルに使う。
        public bool SprintTogglePressed =>
            _sprintAction != null && _sprintAction.action.WasPressedThisFrame();

        // 攻撃も「押した瞬間だけ true」。コンボ開始・段送りの先行入力に使う。
        public bool AttackPressed =>
            _attackAction != null && _attackAction.action.WasPressedThisFrame();

        // 回避も「押した瞬間だけ true」。回避（QuickShift）開始のトリガに使う。
        public bool EvadePressed =>
            _evadeAction != null && _evadeAction.action.WasPressedThisFrame();

        // ガードはホールド式なので「押している間 true」（WasPressed ではなく IsPressed）。
        public bool GuardHeld =>
            _guardAction != null && _guardAction.action.IsPressed();

        // 盾の Renderer（初回に add_weapon_l の下から集める）。

        // このフレームに押されたスキル番号（押下瞬間のみ）。複数同時押しは小さい番号を優先。
        public int SkillPressedIndex
        {
            get
            {
                if (_skill1Action != null && _skill1Action.action.WasPressedThisFrame()) return 1;
                if (_skill2Action != null && _skill2Action.action.WasPressedThisFrame()) return 2;
                if (_skill3Action != null && _skill3Action.action.WasPressedThisFrame()) return 3;
                if (_musouAction != null && _musouAction.action.WasPressedThisFrame()) return PlayerModel.UltimateSkillIndex;
                return 0;
            }
        }

        // スキルモディファイア(LT)の保持。押下中は通常攻撃を抑制する（LT＋顔ボタンをスキルに使うため）。
        public bool SkillModifierHeld =>
            _skillModifierAction != null && _skillModifierAction.action.IsPressed();

        public bool IsGrounded => _characterController.isGrounded;

        // キャラの前方向。回避方向の量子化・ガード回頭の判定用に Model へ渡す。
        public Vector3 CharacterForward => transform.forward;

        // キャラの位置。ヒット時に「攻撃者の位置」として敵へ渡す（敵が左右どちらから殴られたか判定する）。
        public Vector3 CharacterPosition => transform.position;
        public Transform Root => transform;

        // カメラ前方向を水平投影して正規化。ガード停止中はこの向き（視点方向）へ向き直る。
        public Vector3 CameraForward
        {
            get
            {
                if (_cameraTransform == null) return transform.forward;
                Vector3 f = _cameraTransform.forward;
                f.y = 0f;
                return f.sqrMagnitude < 0.0001f ? transform.forward : f.normalized;
            }
        }

        public PlayerMoveSettings MoveSettings => _moveSettings;

        // 2026-11-15 試遊：ダッシュ攻撃の候補（B2 / B3 / B8）。Animator の Attack5 のクリップはメニューで差し替え、
        // ここは「そのクリップに合う区間・つなぎ・終わりの点」を選ぶ。
        [Tooltip("ダッシュ攻撃の候補。メニュー Tinker/Animation/Dash Attack Variant/… が Animator の Attack5 のクリップと一緒に切り替える")]
        [SerializeField] DashAttackVariant _dashAttackVariant = DashAttackVariant.B2;

        public PlayerAttackSettings AttackSettings =>
            DashAttackVariants.Apply(_attackSettings, _dashAttackVariant);

        public PlayerEvadeSettings EvadeSettings => _evadeSettings;

        public PlayerGuardSettings GuardSettings => _guardSettings;

        public PlayerSkillSettings SkillSettings => _skillSettings;

        // 宝箱の欠片による、その章だけの強化（Inspector の値はそのまま、返す時に足す）。
        float _maxHpBonus;
        float _maxSpiritBonus;

        public PlayerDamageSettings DamageSettings
        {
            get
            {
                var s = _damageSettings;
                s.MaxHp += _maxHpBonus;
                return s;
            }
        }

        public PlayerResourceSettings ResourceSettings
        {
            get
            {
                var s = _resourceSettings;
                s.MaxSpirit += _maxSpiritBonus;
                return s;
            }
        }

        public float BaseMaxHp => _damageSettings.MaxHp;

        public void SetChapterBoost(float maxHpBonus, float maxSpiritBonus)
        {
            _maxHpBonus = Mathf.Max(0f, maxHpBonus);
            _maxSpiritBonus = Mathf.Max(0f, maxSpiritBonus);
        }

        public PlayerAttackSettings HeavyAttackSettings =>
            DashAttackVariants.Apply(_heavyAttackSettings, _dashAttackVariant);

        public bool HeavyAttackPressed => _heavyAttackAction != null && _heavyAttackAction.action.WasPressedThisFrame();

        // 特殊ゲージの本数に応じて剣の輪郭を光らせる部品（Awake で取得・無ければ追加）。
        SpecialBladeGlow _specialGlow;
        Light _awakeningLight;
        bool _awakeningLightHidden; // ムービー中は覚醒の光を灯さない
        float _awakeningAnimScale = 1f;
        CanvasGroup _awakeningEdge;
        AwakeningBladeRing _bladeRing;
        float _floatHeight;
        Vector3 _modelBase;              // 骨格の root の元の位置・回転（浮きの基準）
        bool _modelBaseKnown;
        Transform _floatBone;            // 浮かせる骨格の root
        bool _floatApplied;

        public void ShowAwakeningBlades(bool show, Color color)
        {
            if (_bladeRing == null && show)
            {
                Transform bone = FindDeepChild(transform, "add_weapon_r");
                Transform sword = bone != null ? FindDeepChild(bone, "Weapon_Sword") : null;
                var ring = new GameObject("AwakeningBlades").AddComponent<AwakeningBladeRing>();
                if (ring.Build(transform, sword)) _bladeRing = ring;
                else Destroy(ring.gameObject);
            }
            if (_bladeRing != null) _bladeRing.Show(show, color);
            if (show) _bladeColor = color;
        }

        public void SetAwakeningBladeColors(Color[] colors)
        {
            if (_bladeRing != null) _bladeRing.SetColors(colors);
            FootTrail().SetColors(colors, _bladeColor);
        }

        public void SetAwakeningStormCharge(float charge01)
        {
            if (_bladeRing != null) _bladeRing.SetStormCharge(charge01);
        }

        // 覚醒中の足元の光の粒（刃と同じ色）。浮いている具合に合わせて LateUpdate で置く。
        AwakeningFootTrail _footTrail;
        Color _bladeColor = new Color(1f, 0.75f, 0.35f);

        AwakeningFootTrail FootTrail()
        {
            if (_footTrail != null) return _footTrail;
            var go = new GameObject("AwakeningFootTrail");
            go.transform.SetParent(transform, false);
            _footTrail = go.AddComponent<AwakeningFootTrail>();
            return _footTrail;
        }

        void TickFootTrail()
        {
            if (_floatHeight <= 0f && _footTrail == null) return;
            float strength = _floatHeight / TinkerTinker.Grunt.MusouRunRules.AwakeningFloatHeight;
            // 足元＝本体の位置（地面）から浮いた高さだけ上。粒はそこから地面へ沈んでいく。
            FootTrail().Tick(transform.position + Vector3.up * _floatHeight, strength);
        }

        public bool AttackHeld => _attackAction != null && _attackAction.action.IsPressed();

        // ===== 覚醒の浮いた姿勢と撃つ手（2026-12-05 ファンネル型）=====
        // 浮いて移動する専用のモーションは無い → 脚は空中の姿勢（JumpAir＝W_Airborne）のまま滑り、進む方向へ体を傾けて「飛んでいる」感じを出す。
        // 撃つ時の手は上半身のレイヤー（UpperBody）の BladeCast（雷の突き W_Charge14 の突き出す所だけ）を重ねる＝脚は浮いた姿勢のまま。
        static readonly int LocomotionStateHash = Animator.StringToHash("Locomotion");
        static readonly int BladeCastStateHash = Animator.StringToHash("BladeCast");
        const float BladeCastStart = 0.85f;  // 【突きの切り出し】秒。W_Charge14 は 0.4 まで構え、0.475〜0.50（1.05〜1.11 秒）に手が前へ一直線に出る
        const float FloatLeanForward = 14f;  // 【前傾】度（走りの速さで最大）
        const float FloatLeanSide = 9f;      // 【横の傾き】度（曲がる時に内側へ）
        const float FloatLeanSpeed = 6f;     // 【傾きが最大になる速さ】m/s
        bool _floatPose;                     // 浮いた姿勢へ切り替えたか（覚醒の終わりに戻すため）
        float _castUntil;                    // 撃つ手を出している終わりの時刻
        Quaternion _modelBaseRot = Quaternion.identity;
        Vector3 _floatLastPos;
        Vector2 _floatLean;                  // x＝前傾、y＝横（度）
        float _lastYaw;

        public void PlayBladeCastGesture()
        {
            if (_animator == null || DrinkLayer <= 0 || !_animator.HasState(DrinkLayer, BladeCastStateHash)) return;
            float now = Time.time;
            // 連射中（0.07 秒ごと）に毎回頭から再生すると手が震えるだけ → 1 回の突きが終わる頃まで再生をやり直さず、終わりの時刻だけ延ばす。
            bool playing = now < _castUntil - 0.12f;
            _castUntil = now + TinkerTinker.Grunt.MusouRunRules.AwakeningCastGesture;
            if (!playing) _animator.CrossFadeInFixedTime(BladeCastStateHash, 0.05f, DrinkLayer, BladeCastStart);
        }

        /// <summary>浮いている間：脚を空中の姿勢へ・体の傾きの値を進める。TickAwakeningFloat から毎フレーム（骨へ書くのは LateUpdate）。</summary>
        void TickFloatPose(float intensity)
        {
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            bool inTransition = _animator.IsInTransition(0);
            if (intensity > 0f)
            {
                // 地上の移動（Locomotion）に戻ったら、空中の姿勢へ。攻撃・スキル・回避などはそのまま再生させ、終わって戻ってきたらまた浮く姿勢へ。
                if (!inTransition && state.shortNameHash == LocomotionStateHash && _animator.HasState(0, JumpAirHash))
                {
                    _animator.CrossFadeInFixedTime(JumpAirHash, 0.25f, 0, 0f);
                    _floatPose = true;
                }
            }
            else if (_floatPose && IsGrounded && !inTransition && state.shortNameHash == JumpAirHash)
            {
                _animator.CrossFadeInFixedTime(LocomotionStateHash, 0.3f, 0, 0f);
                _floatPose = false;
            }
            else if (_floatPose && state.shortNameHash != JumpAirHash && !inTransition) _floatPose = false;

            // 傾き：本体の移動量から速さを出し、進む方向へ前傾・曲がる内側へ横に傾ける。浮きの高さに比例して付け外し。
            float dt = Mathf.Max(1e-4f, Time.deltaTime);
            Vector3 v = (transform.position - _floatLastPos) / dt;
            _floatLastPos = transform.position;
            v.y = 0f;
            if (v.magnitude > 30f) v = Vector3.zero; // 瞬間移動・復活のワープは無視
            float forward = Vector3.Dot(v, transform.forward);
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt; // 度/秒
            _lastYaw = yaw;
            float k = _floatHeight / TinkerTinker.Grunt.MusouRunRules.AwakeningFloatHeight;
            Vector2 target = new Vector2(
                Mathf.Clamp01(forward / FloatLeanSpeed) * FloatLeanForward,
                -Mathf.Clamp(yawRate / 360f, -1f, 1f) * FloatLeanSide * Mathf.Clamp01(forward / FloatLeanSpeed)) * k;
            _floatLean = Vector2.Lerp(_floatLean, target, 1f - Mathf.Exp(-dt * 6f)); // 0.2 秒ほどでなめらかに追う
            if (_floatLean.sqrMagnitude < 0.0001f && k <= 0f) _floatLean = Vector2.zero;
        }

        /// <summary>撃つ手：時間が過ぎたら上半身を空（Empty）へ戻す。浮きと関係なく毎フレーム見る（覚醒の終わり際の撃ちも戻す）。</summary>
        void EndBladeCastIfDone()
        {
            if (_animator == null || _castUntil <= 0f || Time.time < _castUntil || DrinkLayer <= 0) return;
            _castUntil = 0f;
            if (_animator.GetCurrentAnimatorStateInfo(DrinkLayer).shortNameHash == BladeCastStateHash)
                _animator.CrossFadeInFixedTime(EmptyStateHash, 0.15f, DrinkLayer, 0f);
        }

        public void LaunchAwakeningBlade(int slot, Vector3 target, float outSeconds, float totalSeconds, bool straight)
        {
            if (_bladeRing != null) _bladeRing.Launch(slot, target, outSeconds, totalSeconds, straight);
        }

        /// <summary>
        /// 覚醒中は体を少し浮かせる（2026-12-05「プレイヤーがちょっと浮いてみたいな感じだと面白い」）。
        /// 【何を動かすか】Animator はキャラクターの本体（Player）に付いているので、本体を動かすと当たり・接地・カメラまで浮く。
        ///   そこで骨格の一番上（root）だけを持ち上げ・傾ける＝見た目だけ浮き、当たり・接地・カメラが追う点は地面のまま。
        /// 【いつ書くか】Animator が骨を書き換えた後（LateUpdate）に毎フレーム「元の位置＋浮き」を書く（ApplyFloatToSkeleton）。
        ///   ここ（Presenter の Tick から毎フレーム）では高さと傾きの値を進めるだけ。
        /// （以前は Animator の子のモデルを動かす作りで、Animator が本体にあるこのキャラでは何も起きていなかった。2026-12-05 撮影で発覚。）
        /// </summary>
        void TickAwakeningFloat(float intensity)
        {
            if (_animator == null) return;
            if (!_modelBaseKnown)
            {
                _floatBone = FindDeepChild(transform, "root");
                if (_floatBone == null || _floatBone.parent != transform) { _floatBone = null; return; } // 想定外の骨格では浮かせない
                _modelBase = _floatBone.localPosition; _modelBaseRot = _floatBone.localRotation; _modelBaseKnown = true;
                _floatLastPos = transform.position; _lastYaw = transform.eulerAngles.y;
            }
            float target = intensity > 0f ? TinkerTinker.Grunt.MusouRunRules.AwakeningFloatHeight : 0f;
            float next = Mathf.MoveTowards(_floatHeight, target, Time.deltaTime * 1.6f); // 0.25 秒ほどで浮き、ゆっくり降りる
            if (Mathf.Approximately(next, _floatHeight) && next == 0f && !_floatPose && _floatLean == Vector2.zero)
            {
                _floatLastPos = transform.position; _lastYaw = transform.eulerAngles.y;
                return;
            }
            _floatHeight = next;
            TickFloatPose(intensity);
        }

        /// <summary>骨格の root に浮きと傾きを書く（Animator の後）。浮いていない時は一度だけ元へ戻して何もしない。</summary>
        void ApplyFloatToSkeleton()
        {
            if (_floatBone == null) return;
            bool active = _floatHeight > 0f || _floatLean.sqrMagnitude > 0.0001f;
            if (!active)
            {
                if (_floatApplied) { _floatBone.localPosition = _modelBase; _floatBone.localRotation = _modelBaseRot; _floatApplied = false; }
                return;
            }
            float bob = _floatHeight > 0f ? Mathf.Sin(Time.time * 2.4f) * 0.04f * (_floatHeight / TinkerTinker.Grunt.MusouRunRules.AwakeningFloatHeight) : 0f;
            _floatBone.localPosition = _modelBase + Vector3.up * (_floatHeight + bob); // 親＝本体の空間（m）で上へ
            // 傾きは本体の空間で掛ける（root の元の回転＝FBX の向きの補正の外側から）：x＝前へ、z＝横へ。
            _floatBone.localRotation = Quaternion.Euler(_floatLean.x, 0f, _floatLean.y) * _modelBaseRot;
            _floatApplied = true;
        }

        void LateUpdate()
        {
            EndBladeCastIfDone();
            ApplyFloatToSkeleton();
            TickFootTrail();
        }

        CanvasGroup BuildAwakeningEdge()
        {
            var root = new GameObject("AwakeningEdge", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var group = root.GetComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            // 四辺だけを光らせる。中央の数字や敵の視認性を落とさない。
            for (int i = 0; i < 4; i++)
            {
                var edge = new GameObject("Edge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                var image = edge.GetComponent<UnityEngine.UI.Image>();
                image.color = TinkerTinker.UiKit.UiStyle.Amber;
                image.raycastTarget = false;
                var rect = image.rectTransform;
                rect.SetParent(root.transform, false);
                bool vertical = i < 2;
                float side = i % 2;
                rect.anchorMin = vertical ? new Vector2(side, 0f) : new Vector2(0f, side);
                rect.anchorMax = vertical ? new Vector2(side, 1f) : new Vector2(1f, side);
                rect.pivot = vertical ? new Vector2(side, 0.5f) : new Vector2(0.5f, side);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = vertical ? new Vector2(5f, 0f) : new Vector2(0f, 5f);
            }
            return group;
        }

        /// <summary>覚醒の光を隠す・戻す（ムービー用。覚醒したままボスを倒すと、エンディングの主人公が琥珀に照らされる）。</summary>
        public void SetAwakeningLightHidden(bool hidden)
        {
            _awakeningLightHidden = hidden;
            if (hidden && _awakeningLight != null) _awakeningLight.enabled = false;
        }

        public void SetAwakeningGlow(float intensity)
        {
            if (_specialGlow != null) _specialGlow.SetAwakening(intensity);
            TickAwakeningFloat(intensity);
            float speed = intensity > 0f ? TinkerTinker.Grunt.MusouRunRules.AwakeningSpeed : 1f;
            if (_animator != null && speed != _awakeningAnimScale)
            {
                _awakeningAnimScale = speed;
                _animator.SetFloat(AirAttackSpeedHash, PositiveOrOne(_airSettings.AttackSpeed) * speed);
                _animator.SetFloat(SkillSpeedHash, PositiveOrOne(_skillSettings.SkillSpeed) * speed);
            }
            if (_awakeningLight == null && intensity > 0f)
            {
                // 剣の輪郭光と同じ琥珀で、体の周囲を照らす。材質の共有設定は書き換えない。
                _awakeningLight = new GameObject("AwakeningLight").AddComponent<Light>();
                _awakeningLight.transform.SetParent(transform, false);
                _awakeningLight.transform.localPosition = Vector3.up * 1.1f;
                _awakeningLight.color = TinkerTinker.UiKit.UiStyle.Amber;
                _awakeningLight.type = LightType.Point;
                _awakeningLight.range = 3.8f;
                _awakeningLight.shadows = LightShadows.None;
            }
            if (_awakeningEdge == null && intensity > 0f) _awakeningEdge = BuildAwakeningEdge();
            if (_awakeningEdge != null)
                _awakeningEdge.alpha = intensity * (0.28f + 0.10f * Mathf.Sin(Time.time * 6f));
            if (_awakeningLight == null) return;
            _awakeningLight.enabled = intensity > 0f && !_awakeningLightHidden;
            // Bloom 白飛びでプレイヤー本体のシルエットが潰れないよう強さを約半分へ抑える（3.0 -> 1.4）。
            _awakeningLight.intensity = intensity * 1.4f;
        }

        /// <summary>
        /// 密集時にプレイヤーの立ち位置が一瞬で分かるよう、足元に控えめな琥珀リングを常設表示する。
        /// </summary>
        void BuildFootRing()
        {
            if (transform.Find("PlayerFootRing") != null) return;
            var go = new GameObject("PlayerFootRing");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            const int segs = 32;
            const float radius = 0.58f;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float rad = i * Mathf.PI * 2f / segs;
                lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius));
            }
            lr.startWidth = 0.055f;
            lr.endWidth = 0.055f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) lr.sharedMaterial = new Material(shader) { name = "PlayerFootRing (runtime)" };
            var c = new Color(1f, 0.76f, 0.34f, 0.42f);
            lr.startColor = c;
            lr.endColor = c;
        }

        public void SetSpecialGlow(int bars)
        {
            if (_specialGlow != null) _specialGlow.SetBars(bars);
        }

        public void SetSpecialGlow(int bars, int capacity)
        {
            if (_specialGlow != null) _specialGlow.SetBars(bars, capacity);
        }

        public void PulseSpecialGlow()
        {
            if (_specialGlow != null) _specialGlow.Pulse();
        }

        public bool HeavyAttackHeld => _heavyAttackAction != null && _heavyAttackAction.action.IsPressed();

        public bool RestPressed => _restAction != null && _restAction.action.WasPressedThisFrame();
        public bool UseItemPressed => _useItemAction != null && _useItemAction.action.WasPressedThisFrame();
        public bool MenuPressed => _menuAction != null && _menuAction.action.WasPressedThisFrame();

        static Transform FindDeepChild(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeepChild(c, name);
                if (r != null) return r;
            }
            return null;
        }

        bool _gameplayInputEnabled = true;

        static void ApplyCursorLock(bool lockCursor)
        {
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        void Start()
        {
            if (_gameplayInputEnabled && Time.timeScale > 0.01f)
                ApplyCursorLock(true);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && _gameplayInputEnabled && Time.timeScale > 0.01f)
                ApplyCursorLock(true);
        }

        protected override void OnDestroy()
        {
            ApplyCursorLock(false);
            base.OnDestroy();
        }

        public void SetGameplayInput(bool enabled)
        {
            _gameplayInputEnabled = enabled;
            ApplyCursorLock(enabled);
            // Player の入力の表（InputSystem_Actions の Player マップ）のうち、メニューボタン以外を止める／戻す。
            var map = _moveAction != null ? _moveAction.action.actionMap : null;
            if (map == null) return;
            var menu = _menuAction != null ? _menuAction.action : null;
            foreach (var a in map.actions)
            {
                if (a == menu) continue;
                if (enabled) a.Enable(); else a.Disable();
            }
        }

        static readonly int DrinkStateHash = Animator.StringToHash("Drink");
        const string UpperBodyLayerName = "UpperBody"; // 灯火の雫を飲む上半身だけのレイヤー（脚は下のレイヤーで歩ける）
        int _upperBodyLayer = -2; // -2=未取得、-1=無し
        static readonly int EmptyStateHash = Animator.StringToHash("Empty");
        static readonly int RestStartStateHash = Animator.StringToHash("RestStart");
        static readonly int RestEndStateHash = Animator.StringToHash("RestEnd");
        static readonly int RestIdleStateHash = Animator.StringToHash("RestIdle");

        public bool IsRestSeated =>
            _animator != null && !_animator.IsInTransition(0) && _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == RestIdleStateHash;
        static readonly int WakeUpStateHash = Animator.StringToHash("WakeUp");
        static readonly int DeathblowStateHash = Animator.StringToHash("Deathblow");
        static readonly int ExecutionStateHash = Animator.StringToHash("Execution");
        static readonly int WakeUpSpeedId = Animator.StringToHash("WakeUpSpeed");

        /// <summary>目覚めのモーションを倒れた姿勢のまま止める（true）／起き上がらせる（false）。暗転明けを待つため。</summary>
        public void SetWakeUpHold(bool hold)
        {
            if (_animator != null) _animator.SetFloat(WakeUpSpeedId, hold ? 0f : 1f);
        }

        /// <summary>起き上がりの速さ（倍率。目覚めの演出は 1、投げ捨てられた後は速く）。</summary>
        public void SetWakeUpSpeed(float speed)
        {
            if (_animator != null) _animator.SetFloat(WakeUpSpeedId, speed);
        }

        /// <summary>飲むモーションのレイヤー（UpperBody。無い古い Animator なら 0）。</summary>
        int DrinkLayer
        {
            get
            {
                if (_upperBodyLayer == -2) _upperBodyLayer = _animator != null ? _animator.GetLayerIndex(UpperBodyLayerName) : -1;
                return _upperBodyLayer >= 0 ? _upperBodyLayer : 0;
            }
        }

        /// <summary>決まった動作を再生する（ステートへ直接切り替え。休むは RestStart→RestIdle→RestEnd が Animator の遷移でつながる）。</summary>
        static readonly int DeathblowSpeedHash = Animator.StringToHash("DeathblowSpeed");

        public void SetDeathblowSpeed(float speed)
        {
            if (_animator != null) _animator.SetFloat(DeathblowSpeedHash, Mathf.Max(0.1f, speed));
        }

        public void PlayDrinkGesture()
        {
            if (_animator == null || DrinkLayer <= 0) return; // UpperBody レイヤーが無い古い Animator では出さない（ベースを上書きしてしまう）
            _animator.CrossFadeInFixedTime(DrinkStateHash, 0.06f, DrinkLayer, 0f);
        }

        public void EndDrinkGesture()
        {
            if (_animator == null || DrinkLayer <= 0) return;
            if (!_animator.GetCurrentAnimatorStateInfo(DrinkLayer).IsName("Empty"))
                _animator.CrossFadeInFixedTime(EmptyStateHash, 0.12f, DrinkLayer, 0f);
        }

        public void PlayScripted(PlayerScriptedAction action)
        {
            if (_animator == null) return;
            if (action == PlayerScriptedAction.Drink) _animator.CrossFadeInFixedTime(DrinkStateHash, 0.15f, DrinkLayer, 0f);
            else if (action == PlayerScriptedAction.Rest) _animator.CrossFadeInFixedTime(RestStartStateHash, 0.2f, 0, 0f);
            // 目覚め・到着は始まりの姿勢（倒れている／片膝）からいきなり始める（立ち姿勢から混ぜると一瞬立って見える）。
            else if (action == PlayerScriptedAction.WakeUp) _animator.CrossFadeInFixedTime(WakeUpStateHash, 0f, 0, 0f);
            else if (action == PlayerScriptedAction.Arrive) _animator.CrossFadeInFixedTime(RestEndStateHash, 0f, 0, 0f);
            else if (action == PlayerScriptedAction.Deathblow) _animator.CrossFadeInFixedTime(DeathblowStateHash, 0.12f, 0, 0f);
            else if (action == PlayerScriptedAction.Execution) _animator.CrossFadeInFixedTime(ExecutionStateHash, 0.1f, 0, 0f);
            // 捕まった：目覚めの最初（倒れた姿勢）で止めて吊られる。離されたら同じステートを最初から（起き上がり）。
            else if (action == PlayerScriptedAction.Grabbed)
            {
                _animator.SetFloat(WakeUpSpeedId, 0f);
                _animator.CrossFadeInFixedTime(WakeUpStateHash, 0.1f, 0, 0.02f);
            }
            // 電線を滑る：空中の姿勢（JumpAir）で手足を伸ばしてぶら下がる（ぶら下がり専用のクリップは無いので空中の姿勢で代用）。
            else if (action == PlayerScriptedAction.Cable) _animator.CrossFadeInFixedTime(JumpAirHash, 0.12f, 0, 0f);
            // None＝飲むのをやめる：上半身レイヤーを空のステートへ戻す（下のレイヤーの動きがそのまま出る）。
            else if (DrinkLayer > 0 && !_animator.GetCurrentAnimatorStateInfo(DrinkLayer).IsName("Empty"))
                _animator.CrossFadeInFixedTime(EmptyStateHash, 0.2f, DrinkLayer, 0f);
        }

        /// <summary>決まった動作の終わりを判定する進捗（飲む＝Drink、休む＝最後の RestEnd。それ以外のステートでは -1）。</summary>
        public float GetScriptedNormalizedTime(PlayerScriptedAction action)
        {
            if (_animator == null) return -1f;
            int layer = action == PlayerScriptedAction.Drink ? DrinkLayer : 0;
            if (_animator.IsInTransition(layer)) return -1f;
            var st = _animator.GetCurrentAnimatorStateInfo(layer);
            int want = action switch
            {
                PlayerScriptedAction.Drink => DrinkStateHash,
                PlayerScriptedAction.Rest or PlayerScriptedAction.Arrive => RestEndStateHash,
                PlayerScriptedAction.WakeUp => WakeUpStateHash,
                PlayerScriptedAction.Deathblow => DeathblowStateHash,
                PlayerScriptedAction.Execution => ExecutionStateHash,
                _ => 0,
            };
            return want != 0 && st.shortNameHash == want ? st.normalizedTime : -1f;
        }

        /// <summary>その場へ移す（復活）。CharacterController は一度切らないと位置を書き換えられない。</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            Vector3 delta = position - transform.position;
            if (_characterController != null) _characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            if (_characterController != null) _characterController.enabled = true;
            // カメラへ「対象がワープした」と知らせる（知らせないとダンピングで遠くから追いかけ、真上から見下ろす変な画になる）。
            // 追う対象は子の CameraTarget なので、子孫の Transform すべてについて知らせる（ワープは稀なので負荷は問題ない）。
            foreach (var t in GetComponentsInChildren<Transform>())
                Unity.Cinemachine.CinemachineCore.OnTargetObjectWarped(t, delta);
            // 布（髪・スカート）は慣性で飛んだ距離ぶん引きずられて爆発するので、今の姿勢のまま再開させる。
            var cloth = GetComponentInChildren<HeroClothDriver>();
            if (cloth != null) cloth.OnWarp();
        }

        static readonly int HeavyComboHash = Animator.StringToHash("HeavyCombo");

        // 強攻撃のコンボのステート（HAttack1〜4）。段番号は通常と共通。
        static readonly int[] HeavyAttackStateHashes =
        {
            Animator.StringToHash("HAttack1"),
            Animator.StringToHash("HAttack2"),
            Animator.StringToHash("HAttack3"),
            Animator.StringToHash("HAttack4"),
        };

        public void SetHeavyCombo(bool heavy)
        {
            if (_animator != null) _animator.SetBool(HeavyComboHash, heavy);
        }

        public PlayerSkillMoveset SkillMoveset => _skillMoveset;

        // ===== ライフサイクル =====

        void Reset()
        {
            // コンポーネントを付けた瞬間に参照を自動補完して、配線の手間を減らす。
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }
        }

        // 局所ヒットストップ（当たった瞬間に自分のアニメだけ一瞬止める）。
        TinkerTinker.Combat.AnimatorFreeze _freeze;

        public void Freeze(float seconds) => _freeze?.Freeze(seconds);

        // 狂戦士の極み：世界が遅い間の補正（AnimatorFreeze の「本来の速さ」に載せるので、ヒットストップの止まり・氷の凍結とは干渉しない）。
        public void SetWorldTimeCompensation(float scale) => _freeze?.SetBaseSpeed(scale > 0.1f ? scale : 1f);

        void Update()
        {
            _freeze?.Tick(Time.unscaledDeltaTime);
            UpdateLandHold();
            TickAshen(Time.unscaledDeltaTime);
        }

        void Awake()
        {
            // Inspector 未設定でも最低限動くようフォールバック。
            if (_characterController == null) _characterController = GetComponent<CharacterController>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            _freeze = new TinkerTinker.Combat.AnimatorFreeze(_animator);
            // 特殊ゲージで剣が光る部品。シーンに無くても（メニュー Tinker/Player/Setup Special Gauge で入れてある）動くよう補う。
            _specialGlow = GetComponent<SpecialBladeGlow>();
            if (_specialGlow == null) _specialGlow = gameObject.AddComponent<SpecialBladeGlow>();
            if (_cameraTransform == null && Camera.main != null) _cameraTransform = Camera.main.transform;

            // 【重要】ルートモーションは必ずオフにする。
            // 本コントローラーは CharacterController.Move() でスクリプト移動するため、
            // Apply Root Motion がオンだとアニメのルート移動と二重駆動になり、
            // キャラが床下へ潜るなどの不具合になる。
            // （CombatGirls プレハブは初期で Apply Root Motion = オンなので、ここで確実に落とす）
            if (_animator != null) _animator.applyRootMotion = false;

            // 描画範囲を毎フレーム、実際の骨の形から測り直す。
            // 【なぜ】主人公のメッシュは範囲の基準が足元の root で、立った姿勢の位置（頭なら高さ約 1.5m）に固定されている。
            // 倒れている時に寄りで映すと、体は画面の中なのに範囲は画面の外と判定され、頭と髪だけ消えた（オープニングの目覚めで発覚）。
            // 主人公 1 体・数枚のメッシュだけなので負荷は小さい。
            foreach (var skinned in GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true))
                if (skinned.enabled) skinned.updateWhenOffscreen = true;

            // 食らい判定（子の Hurtbox）を集める。無ければ敵の攻撃が当たらない（配線漏れに気付けるよう警告）。
            _hurtboxes = GetComponentsInChildren<Hurtbox>(includeInactive: true);
            BuildFootRing();
            if (_hurtboxes.Length == 0)
            {
                Debug.LogWarning("[PlayerView] 子に Hurtbox がありません。敵の攻撃が当たりません。", this);
            }

            // LayerMask.GetMask はフィールド初期化子（コンストラクタ扱い）では呼べないので、ここで補完する。
            // Hurtbox レイヤーが未作成なら 0 のまま＝何にも当たらない（配線漏れに気付けるよう警告）。
            if (_hurtboxMask.value == 0)
            {
                _hurtboxMask = LayerMask.GetMask("Hurtbox");
                if (_hurtboxMask.value == 0)
                {
                    Debug.LogWarning("[PlayerView] \"Hurtbox\" レイヤーがありません。剣の当たり判定が働きません。", this);
                }
            }
        }

        void OnEnable()
        {
            // Input System の Action は明示的に Enable しないと値を返さない。
            _moveAction?.action.Enable();
            _sprintAction?.action.Enable();
            _attackAction?.action.Enable();
            _evadeAction?.action.Enable();
            _guardAction?.action.Enable();
            _skill1Action?.action.Enable();
            _skill2Action?.action.Enable();
            _skill3Action?.action.Enable();
            _musouAction?.action.Enable();
            _heavyAttackAction?.action.Enable();
            _restAction?.action.Enable();
            _useItemAction?.action.Enable();
            _menuAction?.action.Enable();
            _skillModifierAction?.action.Enable();
            _jumpAction?.action.Enable();
        }

        void OnDisable()
        {
            _moveAction?.action.Disable();
            _sprintAction?.action.Disable();
            _attackAction?.action.Disable();
            _evadeAction?.action.Disable();
            _guardAction?.action.Disable();
            _skill1Action?.action.Disable();
            _skill2Action?.action.Disable();
            _skill3Action?.action.Disable();
            _musouAction?.action.Disable();
            _heavyAttackAction?.action.Disable();
            _restAction?.action.Disable();
            _useItemAction?.action.Disable();
            _menuAction?.action.Disable();
            _skillModifierAction?.action.Disable();
            _jumpAction?.action.Disable();
        }

        // ルートモーションの蓄積。applyRootMotion=true（攻撃中）のとき、Animator が評価した
        // このフレームのルート移動量を「transform へ適用せず」自前で貯める。
        // こうすると CharacterController.Move() 経由で動かせ、アニメと CharacterController の
        // 二重駆動（床へ潜る等）を避けられる（applyRootMotion=true かつ OnAnimatorMove を実装すると、
        // Unity は transform へ自動適用せず、適用責任をこちらに委ねる）。
        void OnAnimatorMove()
        {
            if (_animator != null && _animator.applyRootMotion)
            {
                _rootMotionDelta += _animator.deltaPosition;
            }
        }

        // ===== View への指示（IPlayerView 実装）=====

        public Vector3 GetCameraRelativeMoveDirection(Vector2 moveInput)
        {
            // 入力がほぼゼロなら向きは無し（zero を返す）。
            if (moveInput.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            // 基準カメラが無ければワールド座標そのままで前後左右にする。
            Vector3 forward = _cameraTransform != null ? _cameraTransform.forward : Vector3.forward;
            Vector3 right = _cameraTransform != null ? _cameraTransform.right : Vector3.right;

            // カメラの上下成分(y)を捨てて水平面に投影 → 見下ろし角があっても平地を走れる。
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            // スティック上(y)=カメラ前方、スティック右(x)=カメラ右方 に対応させる。
            Vector3 dir = forward * moveInput.y + right * moveInput.x;
            return dir.normalized;
        }

        // ---- 自動ブリンク用の問い合わせ（IPlayerView の既定実装を上書き）
        readonly Dictionary<IHittable, int> _closestIndex = new();
        readonly RaycastHit[] _wallHits = new RaycastHit[16];
        int _blinkWallMask = -2;

        public void GatherTargetsClosest(Vector3 from, float radius, List<BladeHitCandidate> results)
        {
            results.Clear();
            _closestIndex.Clear();
            int n = Physics.OverlapSphereNonAlloc(from, radius, _areaBuffer, _hurtboxMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var col = _areaBuffer[i];
                if (col.transform.IsChildOf(transform)) continue;
                var hb = col.GetComponent<Hurtbox>();
                if (hb == null || hb.Owner == null) continue;
                // ClosestPoint が使えるのは Box/Sphere/Capsule/凸メッシュ。使えない形は境界の中心で代用。
                Vector3 p = col.bounds.center;
                if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex)) p = col.ClosestPoint(from);
                var cand = new BladeHitCandidate(hb.Owner, p, hb.DamageMultiplier, hb.Part, hb.BreakKey);
                if (_closestIndex.TryGetValue(hb.Owner, out int at))
                {
                    // 同じ相手の別の部位：from に近い方を残す。
                    if ((p - from).sqrMagnitude < (results[at].Point - from).sqrMagnitude) results[at] = cand;
                }
                else { _closestIndex[hb.Owner] = results.Count; results.Add(cand); }
            }
        }

        public float WallClearance(Vector3 dir, float maxDistance)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f || _characterController == null || maxDistance <= 0f) return float.PositiveInfinity;
            dir.Normalize();
            if (_blinkWallMask == -2) _blinkWallMask = LayerMask.GetMask("Default", "Environment");
            var cc = _characterController;
            float r = Mathf.Max(0.05f, cc.radius * 0.95f);
            Vector3 c = transform.TransformPoint(cc.center);
            float half = Mathf.Max(0f, cc.height * 0.5f - cc.radius);
            // 足元は段差の高さだけ持ち上げる（坂・小さな段差を壁と見なさないため）。
            Vector3 top = c + Vector3.up * half;
            Vector3 bottom = c - Vector3.up * half + Vector3.up * (cc.stepOffset + 0.05f);
            int n = Physics.CapsuleCastNonAlloc(top, bottom, r, dir, _wallHits, maxDistance, _blinkWallMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var h = _wallHits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance <= 0f) continue;          // 最初から重なっている物は無視
                if (h.normal.y > 0.5f) continue;         // 床・坂は壁ではない
                if (h.distance < best) best = h.distance;
            }
            return best;
        }

        public void Displace(Vector3 worldDelta)
        {
            if (worldDelta.sqrMagnitude < 1e-8f || _characterController == null || !_characterController.enabled) return;
            _characterController.Move(worldDelta);
        }

        public float BodyRadius => _characterController != null ? _characterController.radius : 0.4f;

        public void Move(Vector3 worldMotion)
        {
            // CharacterController.Move は「変位」を渡す API（速度ではない）。
            // 衝突解決・段差登りはこの中で行われる。
            _characterController.Move(worldMotion);
        }

        public void FaceDirection(Vector3 worldDir, float deltaTime)
        {
            // 進行方向が無い（停止中）なら向きは変えない。
            if (worldDir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            // 目標の向き（水平のみ）へ、RotationSpeedDeg の速さで滑らかに回頭する。
            Quaternion target = Quaternion.LookRotation(worldDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                target,
                _moveSettings.RotationSpeedDeg * deltaTime);
        }

        public void FaceTowards(Vector3 worldDir, float degPerSecond, float deltaTime)
        {
            // FaceDirection と同じだが、回頭速度を引数で指定できる版（ガード回頭用）。
            if (worldDir.sqrMagnitude < 0.0001f)
            {
                return;
            }
            Quaternion target = Quaternion.LookRotation(worldDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                target,
                degPerSecond * deltaTime);
        }

        public void SnapFacing(Vector3 worldDir)
        {
            // 水平成分だけで向きを決める（上下に傾かないように）。
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(worldDir, Vector3.up);
        }

        public void SetSpeed(float metersPerSecond)
        {
            if (_animator == null) return;
            // dampTime 付き SetFloat で BlendTree の遷移をなめらかにする（カクつき防止）。
            _animator.SetFloat(SpeedHash, metersPerSecond, _speedDampTime, Time.deltaTime);
            // 移動アニメの再生倍率（Locomotion / Guard_Locomotion の Speed Multiplier に割当）。
            _animator.SetFloat(MoveAnimSpeedHash, PositiveOrOne(_moveSettings.LocomotionAnimSpeed));
        }

        public Vector3 ConsumeRootMotionDelta()
        {
            // 貯めたルート変位を返して 0 に戻す（取り出したら消費する）。
            Vector3 delta = _rootMotionDelta;
            _rootMotionDelta = Vector3.zero;
            return delta;
        }

        public float GetCurrentAttackNormalizedTime(int expectedStep)
        {
            // step の範囲外（非攻撃 0 など）は進捗なし。
            if (_animator == null || expectedStep < 1 || expectedStep > AttackStateHashes.Length)
            {
                return -1f;
            }
            // 遷移中は再生位置が安定しない（前/次ステートが混ざる）ので保留。
            if (_animator.IsInTransition(0))
            {
                return -1f;
            }
            // 現在ステートが「Model が今いると思っている段」の Attack でなければ保留。
            // 段送り直後はまだ前段/ロコモーションにいることがあるため、この一致チェックが重要。
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            bool match = state.shortNameHash == AttackStateHashes[expectedStep - 1]
                         || (expectedStep <= HeavyAttackStateHashes.Length && state.shortNameHash == HeavyAttackStateHashes[expectedStep - 1]);
            if (!match)
            {
                return -1f;
            }
            // 非ループの攻撃クリップなので normalizedTime は 0→1 で進む。
            return state.normalizedTime;
        }

        static readonly int[] RollStateHashes =
        {
            Animator.StringToHash("Roll_F"), Animator.StringToHash("Roll_FR"), Animator.StringToHash("Roll_R"), Animator.StringToHash("Roll_BR"),
            Animator.StringToHash("Roll_B"), Animator.StringToHash("Roll_BL"), Animator.StringToHash("Roll_L"), Animator.StringToHash("Roll_FL"),
        };

        static int RollHash(int dir) => PlayerModel.IsRollDir(dir) ? RollStateHashes[dir - PlayerModel.RollDirBase] : 0;

        public float GetCurrentEvadeNormalizedTime(int expectedDir)
        {
            // 転がり（5..12）は Roll_* のステート。
            if (PlayerModel.IsRollDir(expectedDir))
            {
                if (_animator == null || _animator.IsInTransition(0)) return -1f;
                var rs = _animator.GetCurrentAnimatorStateInfo(0);
                return rs.shortNameHash == RollHash(expectedDir) ? rs.normalizedTime : -1f;
            }
            // dir の範囲外（非回避 0 など）は進捗なし。攻撃版 GetCurrentAttackNormalizedTime と同型。
            if (_animator == null || expectedDir < 1 || expectedDir > EvadeStateHashes.Length)
            {
                return -1f;
            }
            // 遷移中は再生位置が安定しないので保留。
            if (_animator.IsInTransition(0))
            {
                return -1f;
            }
            // 現在ステートが「Model が今いると思っている回避方向」の Evade でなければ保留。
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != EvadeStateHashes[expectedDir - 1])
            {
                return -1f;
            }
            // 非ループの回避クリップなので normalizedTime は 0→1 で進む。
            return state.normalizedTime;
        }

        public PlayerAirSettings AirSettings => _airSettings;

        public bool JumpPressed => _jumpAction != null && _jumpAction.action.WasPressedThisFrame();

        public void PlayAir(PlayerAirAction action, bool fromGround)
        {
            if (_animator == null || action == PlayerAirAction.None) return;
            int hash = action == PlayerAirAction.Jump && fromGround ? JumpStartHash : AirStateHash(action);
            if (PlayerAirActions.IsAirAttack(action))
                _animator.SetFloat(AirAttackSpeedHash, PositiveOrOne(_airSettings.AttackSpeed) * _awakeningAnimScale);
            // 空中攻撃・急降下はすぐ振りに入る（短いフェード）。落下中に戻る時は少し長めになめらかに。
            float fade = action == PlayerAirAction.Jump ? 0.12f : action == PlayerAirAction.PlungeLand ? 0.03f : 0.06f;
            _animator.CrossFadeInFixedTime(hash, fade, 0, 0f);
        }

        static readonly int BrakeRunHash = Animator.StringToHash("BrakeRun");
        static readonly int BrakeSprintHash = Animator.StringToHash("BrakeSprint");
        static readonly int PivotLHash = Animator.StringToHash("PivotL");
        static readonly int PivotRHash = Animator.StringToHash("PivotR");
        static readonly int StartLHash = Animator.StringToHash("StartL");
        static readonly int StartRHash = Animator.StringToHash("StartR");
        static readonly int TurnL90Hash = Animator.StringToHash("TurnL90");
        static readonly int TurnR90Hash = Animator.StringToHash("TurnR90");

        static readonly int ArmedHash = Animator.StringToHash("Armed");
        int _hasArmedParam = -1; // -1＝未確認、0＝無い、1＝ある（parameters を毎回なめない）

        /// <summary>武器の出し入れで武器をしまっているか（Animator の Armed が 0.5 未満）。Armed の無い Animator では false。</summary>
        bool IsUnarmed()
        {
            if (_hasArmedParam < 0)
            {
                _hasArmedParam = 0;
                foreach (var p in _animator.parameters) if (p.nameHash == ArmedHash) { _hasArmedParam = 1; break; }
            }
            return _hasArmedParam == 1 && _animator.GetFloat(ArmedHash) < 0.5f;
        }

        public void PlayLocomotionAction(LocomotionAction action)
        {
            if (_animator == null) return;
            if (_floatHeight > 0f) return; // 覚醒で浮いている間は足運び（走り出し・急停止・切り返し）を出さない＝体の傾きで見せる
            int hash = action switch
            {
                LocomotionAction.BrakeRun => BrakeRunHash,
                LocomotionAction.BrakeSprint => BrakeSprintHash,
                LocomotionAction.PivotLeft => PivotLHash,
                LocomotionAction.PivotRight => PivotRHash,
                LocomotionAction.StartLeft => StartLHash,
                LocomotionAction.StartRight => StartRHash,
                LocomotionAction.TurnLeft => TurnL90Hash,
                LocomotionAction.TurnRight => TurnR90Hash,
                _ => 0,
            };
            // ステートが無い Animator（足運びのステートを足す前）では何もしない。
            if (hash == 0 || !_animator.HasState(0, hash)) return;
            // 武器を持っていない時（武器の出し入れ：Armed＜0.5）は、走り出し・その場の旋回・切り返しを出さない。
            // 武器なしの移動（Shinabro Stander）の旋回クリップは体の回転をモーションに持っていて、コードが向きを即座に変える
            // 今の作りと二重に回るため。ブレーキだけは Stander の止まるモーションに包んであるので出す（WeaponPresenceAnimatorSetup）。
            // Armed が無い・既定 1 のまま（武器の出し入れの無いシーン）は今まで通り。
            bool isBrake = action == LocomotionAction.BrakeRun || action == LocomotionAction.BrakeSprint;
            if (!isBrake && IsUnarmed()) return;
            _animator.CrossFadeInFixedTime(hash, 0.08f, 0, 0f);
        }

        static readonly int LandHeavyHash = Animator.StringToHash("LandHeavy");
        static readonly int LandSpeedHash = Animator.StringToHash("LandSpeed");

        /// <summary>
        /// 重い着地の「沈んだまま溜める」時間（秒）。Frank の着地は 0.28 秒しかなく、ゆっくり再生すると沈み込みまで遅くなってふわっとする。
        /// そこで沈み込みは等速で一気に（進捗 LandHoldPoint まで）、一番沈んだ所でほぼ止めて溜め、立ち上がりはゆっくり（LandRiseSpeed）。
        /// </summary>
        const float MediumLandHold = 0.12f, HeavyLandHold = 0.38f;
        /// <summary>一番沈んだ所の進捗（腰の高さを実測：0.25 で 0.63m＝最も低い）と、溜めの間・立ち上がりの再生倍率。</summary>
        const float LandHoldPoint = 0.25f, LandHoldSpeed = 0.04f, LandRiseSpeed = 0.55f;

        float _landHold; // 重い着地の溜めの残り(秒)

        public void PlayLand(LandWeight weight)
        {
            if (_animator == null) return;
            // 重い着地のステートが無い Animator（Setup Air States の前）や軽い着地はいつもの着地。
            if (weight == LandWeight.Light || !_animator.HasState(0, LandHeavyHash))
            {
                _animator.CrossFadeInFixedTime(JumpLandHash, 0.05f, 0, 0f);
                return;
            }
            _landHold = weight == LandWeight.Heavy ? HeavyLandHold : MediumLandHold;
            _animator.SetFloat(LandSpeedHash, 1f);
            _animator.CrossFadeInFixedTime(LandHeavyHash, 0.03f, 0, 0f);
        }

        /// <summary>重い着地の再生倍率（沈む→溜める→ゆっくり立ち上がる）。Update から毎フレーム。</summary>
        void UpdateLandHold()
        {
            if (_animator == null) return;
            var st = _animator.GetCurrentAnimatorStateInfo(0);
            if (st.shortNameHash != LandHeavyHash) { _landHold = 0f; return; }
            float speed;
            if (st.normalizedTime < LandHoldPoint) speed = 1f;
            else if (_landHold > 0f) { _landHold -= Time.deltaTime; speed = LandHoldSpeed; }
            else speed = LandRiseSpeed;
            _animator.SetFloat(LandSpeedHash, speed);
        }

        public float GetAirNormalizedTime(PlayerAirAction action)
        {
            int want = AirStateHash(action);
            if (_animator == null || want == 0 || _animator.IsInTransition(0)) return -1f;
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            return state.shortNameHash == want ? state.normalizedTime : -1f;
        }

        public float GetCurrentSkillNormalizedTime(int expectedIndex)
        {
            // index の範囲外（非発動 0 など）は進捗なし。回避版 GetCurrentEvadeNormalizedTime と同型。
            int want = SkillStateHash(expectedIndex);
            if (_animator == null || want == 0)
            {
                return -1f;
            }
            if (_animator.IsInTransition(0))
            {
                return -1f;
            }
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != want)
            {
                return -1f;
            }
            return state.normalizedTime;
        }

        public float GetCurrentHitNormalizedTime(int expectedDir)
        {
            // 攻撃・回避・スキル版と同型：当該 Hit ステートが再生中のときだけ進捗を返す。
            if (_animator == null || expectedDir < 1) return -1f;
            if (_animator.IsInTransition(0)) return -1f;
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            // 向きごとの反応（Frank の被弾）のステートか、それが無い Animator では今までの Hit_L/R。
            int want = ReactionHash(expectedDir);
            if (want == 0 || !_animator.HasState(0, want))
                want = expectedDir <= HitStateHashes.Length ? HitStateHashes[expectedDir - 1] : HitStateHashes[0];
            if (state.shortNameHash != want) return -1f;
            return state.normalizedTime;
        }

        public void PlayParry()
        {
            if (_animator == null) return;
            _animator.SetBool(IsParryingHash, true);
            // トリガー（AnyState 遷移）ではなく直接切り替える：ガード構えへの遷移の途中だと AnyState 遷移が待たされ、
            // トリガーが残って反撃の後に遅れてパリィが始まる不具合があったため（ボスと同じ直接再生）。
            _animator.CrossFadeInFixedTime(ParryStateHash, 0.05f, 0, 0f);
        }

        public void SetParrying(bool parrying)
        {
            if (_animator != null) _animator.SetBool(IsParryingHash, parrying);
        }

        public void PlayBlocked()
        {
            if (_animator != null) _animator.CrossFadeInFixedTime(BlockedStateHash, 0.04f, 0, 0f);
        }

        public float GetCurrentParryNormalizedTime()
        {
            if (_animator == null || _animator.IsInTransition(0)) return -1f;
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            return state.shortNameHash == ParryStateHash ? state.normalizedTime : -1f;
        }

        public void SetStrafe(bool strafe, Vector2 localVelocity, float animSpeed)
        {
            if (_animator == null) return;
            _animator.SetBool(StrafeHash, strafe);
            // 2D ブレンドの入力はダンピング付き（毎フレーム呼ぶ前提。向きの切り返しで脚がパタつかないように）。
            _animator.SetFloat(MoveXHash, localVelocity.x, _speedDampTime, Time.deltaTime);
            _animator.SetFloat(MoveYHash, localVelocity.y, _speedDampTime, Time.deltaTime);
            _animator.SetFloat(StrafeAnimSpeedHash, Mathf.Max(0.1f, animSpeed));
        }

        static int[] _reactionHashes;

        /// <summary>反応の番号 → ステート名のハッシュ（無い番号は 0）。</summary>
        static int ReactionHash(int id)
        {
            if (_reactionHashes == null)
            {
                _reactionHashes = new int[PlayerHitReactions.Count];
                for (int i = 1; i < _reactionHashes.Length; i++)
                {
                    string name = PlayerHitReactions.StateName(i);
                    _reactionHashes[i] = name != null ? Animator.StringToHash(name) : 0;
                }
            }
            return id > 0 && id < _reactionHashes.Length ? _reactionHashes[id] : 0;
        }

        public void SetHitReaction(int hitDir)
        {
            if (_animator == null) return;
            // 向きごとの反応のステートがあれば直接切り替える（トリガーを撃たない＝AnyState→Hit_L/R は走らない）。
            // 追撃でも最初から再生し直す。終わり（0）はステートからの HitDir==0 の遷移で Locomotion へ。
            int hash = ReactionHash(hitDir);
            if (hitDir > 0 && hash != 0 && _animator.HasState(0, hash))
            {
                _animator.SetInteger(HitDirHash, hitDir);
                _animator.CrossFadeInFixedTime(hash, 0.05f, 0, 0f);
                return;
            }
            // 方向(Int)を先に入れてからトリガ。Animator 側は AnyState→Hit_L(HitDir==1) / Hit_R(HitDir==2)、
            // Hit_X→Locomotion(HitDir==0)。追撃でものけぞり直すよう Hit ステートの Can Transition To Self は ON。
            _animator.SetInteger(HitDirHash, hitDir);
            if (hitDir > 0) _animator.SetTrigger(HitTriggerHash);
        }

        public void SetDead(bool dead)
        {
            if (_animator == null) return;
            _animator.SetBool(IsDeadHash, dead);
            // 死亡直前に積まれた被弾トリガが残っていると、復活直後にのけぞりが暴発するので消しておく。
            if (dead) _animator.ResetTrigger(HitTriggerHash);
            if (dead) BeginAshen();
            else EndAshen();
        }

        // ---------------------------------------------------------------- 命火が尽きて灰になる（2026-12-12）

        [Tooltip("灰になって舞う演出（シーンに 1 つ）。命火が尽きたら、倒れた体が灰になって昇る")]
        [SerializeField] TinkerTinker.CombatVfx.AshFx _ash;

        public void SetAsh(TinkerTinker.CombatVfx.AshFx ash) => _ash = ash;

        /// <summary>
        /// 倒れてから灰になるまで：倒れるモーション（約 1 秒）の後、0.9 秒かけて骨の周りから灰が昇り、途中で体を消す
        /// （UTS の材質は溶けて消える仕掛けを持たないので、灰の雲が一番濃い瞬間に体を隠す＝崩れたように見せる）。
        /// 復活の暗転は倒れてから 2.5 秒後（GameFlowSettings.RespawnDelay）なので、灰が舞い上がる所まで見える。
        /// </summary>
        const float AshStart = 1.0f, AshDuration = 0.9f, AshHideAt = 0.35f;
        bool _ashing;
        float _ashT, _ashEmit;
        bool _ashHidden;
        Transform[] _ashBones;
        Renderer[] _ashRenderers;
        bool[] _ashWasEnabled;

        void BeginAshen()
        {
            if (_ash == null || _animator == null) return;
            if (_ashBones == null)
            {
                var list = new System.Collections.Generic.List<Transform>();
                foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
                                          HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                                          HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                                          HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                                          HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot })
                {
                    var t = _animator.isHuman ? _animator.GetBoneTransform(b) : null;
                    if (t != null) list.Add(t);
                }
                _ashBones = list.ToArray();
            }
            _ashing = true;
            _ashT = 0f;
            _ashEmit = 0f;
            _ashHidden = false;
        }

        void EndAshen()
        {
            _ashing = false;
            if (!_ashHidden || _ashRenderers == null) return;
            for (int i = 0; i < _ashRenderers.Length; i++)
                if (_ashRenderers[i] != null) _ashRenderers[i].enabled = _ashWasEnabled[i];
            _ashHidden = false;
        }

        void TickAshen(float dt)
        {
            if (!_ashing) return;
            _ashT += dt;
            float t = _ashT - AshStart;
            if (t < 0f) return;
            if (t <= AshDuration)
            {
                // 0.05 秒ごとに灰を出す。始めが一番濃く、だんだん減る（崩れ切ったら名残だけ）。
                _ashEmit -= dt;
                if (_ashEmit <= 0f)
                {
                    _ashEmit = 0.05f;
                    int n = Mathf.RoundToInt(Mathf.Lerp(26f, 6f, t / AshDuration));
                    _ash.Burst(_ashBones, transform.position, n, rise: 0.9f, spread: 0.16f);
                }
            }
            if (!_ashHidden && t >= AshHideAt) HideBodyForAsh();
            if (t > AshDuration) _ashing = false; // 体は復活（SetDead(false)）まで隠したまま
        }

        void HideBodyForAsh()
        {
            // 体・髪・服・剣・盾の見た目（粒・UI は除く）。最初の 1 回だけ集める。
            if (_ashRenderers == null)
            {
                var all = _animator.GetComponentsInChildren<Renderer>(true);
                var list = new System.Collections.Generic.List<Renderer>();
                foreach (var r in all)
                    if (r is SkinnedMeshRenderer || r is MeshRenderer) list.Add(r);
                _ashRenderers = list.ToArray();
                _ashWasEnabled = new bool[_ashRenderers.Length];
            }
            for (int i = 0; i < _ashRenderers.Length; i++)
            {
                var r = _ashRenderers[i];
                if (r == null) continue;
                _ashWasEnabled[i] = r.enabled;
                r.enabled = false;
            }
            _ashHidden = true;
        }

        public void BindHittable(IHittable owner)
        {
            if (_hurtboxes == null) return;
            foreach (var hurtbox in _hurtboxes) hurtbox.Bind(owner);
        }

        public void ShowHp(float hp, float maxHp) => _debugHp = hp;

        public void SetAttackStep(int step)
        {
            if (_animator == null) return;
            // 攻撃クリップの再生倍率を反映してから段を切り替える（ステート再生前に Multiplier を確定させる）。
            // 段送り/終了は normalizedTime 同期なので、速度を上げてもコンボ判定は自動追従する。
            _animator.SetFloat(AttackSpeedHash, AttackSettings.AttackSpeed * _perkAttackSpeed);
            // 現在段(Int)を伝える。Animator 側は AnyState→AttackN(AttackStep==N) で対応クリップへ、
            // AttackN→Locomotion(AttackStep==0) で復帰する。
            _animator.SetInteger(AttackStepHash, step);
            // 非0（攻撃開始/段送り）のときだけトリガを発火し、対応 Attack ステートへ一発で遷移させる。
            // step==0（コンボ終了）ではトリガを撃たない（Int の 0 で復帰遷移が走る）。
            if (step > 0)
            {
                _animator.SetTrigger(AttackTriggerHash);
            }
        }

        // 強化「速い手」：攻撃クリップの再生速度の倍率（PlayerPresenter が毎フレーム強化の段階から入れる。1＝今まで通り）。
        // 段送り・終わりは normalizedTime 同期なので、速くしても当たり区間や繋ぎの再調整は要らない。
        float _perkAttackSpeed = 1f;
        public void SetAttackSpeedScale(float scale)
        {
            _perkAttackSpeed = scale > 0.1f ? scale : 1f;
            // 振っている最中の変化（段階を上げた直後）にも効くよう、すぐ Animator へ。
            if (_animator != null) _animator.SetFloat(AttackSpeedHash, AttackSettings.AttackSpeed * _perkAttackSpeed);
        }

        /// <summary>
        /// 二段ワープ：同じ回避ステートでも最初から再生し直す（AnyState→Evade_X は自己遷移 OFF で撃てないため、転がりと同じく直接切り替える）。
        /// </summary>
        public void ReplayEvade(int dir)
        {
            if (_animator == null) return;
            _animator.SetFloat(EvadeSpeedHash, PositiveOrOne(_evadeSettings.EvadeSpeed));
            _animator.SetInteger(EvadeDirHash, dir);
            int roll = RollHash(dir);
            int state = roll != 0 ? roll : (dir >= 1 && dir <= 4 ? EvadeStateHashes[dir - 1] : 0);
            if (state != 0 && _animator.HasState(0, state)) _animator.CrossFadeInFixedTime(state, 0.05f, 0, 0f);
        }

        public void SetEvadeDir(int dir)
        {
            if (_animator == null) return;
            // 回避クリップの再生倍率を先に反映（Evade_F/B/L/R の Speed Multiplier に割当）。
            _animator.SetFloat(EvadeSpeedHash, PositiveOrOne(_evadeSettings.EvadeSpeed));
            // 転がりは直接切り替える（トリガーを撃たない＝AnyState→Evade_X は走らない）。終わりは EvadeDir==0 の遷移で Locomotion へ。
            int roll = RollHash(dir);
            if (roll != 0 && _animator.HasState(0, roll))
            {
                _animator.SetInteger(EvadeDirHash, dir);
                _animator.CrossFadeInFixedTime(roll, 0.06f, 0, 0f);
                return;
            }
            // 現在の回避方向(Int)を伝える。Animator 側は AnyState→Evade_X(EvadeDir==X) で対応クリップへ、
            // Evade_X→Locomotion(EvadeDir==0) で復帰する。
            _animator.SetInteger(EvadeDirHash, dir);
            // 非0（回避開始）のときだけトリガを発火し、対応 Evade ステートへ一発で遷移させる（攻撃と同型）。
            if (dir > 0)
            {
                _animator.SetTrigger(EvadeTriggerHash);
            }
        }

        public void SetSkillIndex(int index)
        {
            if (_animator == null) return;
            // スキルクリップの再生倍率を先に反映（Skill1〜3 の Speed Multiplier に割当）。
            _animator.SetFloat(SkillSpeedHash, PositiveOrOne(_skillSettings.SkillSpeed) * _awakeningAnimScale);
            // 現在のスキル番号(Int)を伝える。Animator 側は AnyState→SkillN(SkillIndex==N) で対応クリップへ、
            // SkillN→Locomotion(SkillIndex==0) で復帰する。
            _animator.SetInteger(SkillIndexHash, index);
            // 派生攻撃はステートへ直接切り替える（トリガーは使わない）。
            // 溜めが長い特殊攻撃（業火・ミラージュ・サンダースラスト等）は開始進捗を前へ詰めてキレ良く発動させる。
            if (PlayerModel.IsChargeIndex(index))
            {
                int state = SkillStateHash(index);
                if (state != 0)
                {
                    float startNt = ChargeStartOffset(index);
                    if (startNt > 0f) _animator.CrossFade(state, 0.06f, 0, startNt);
                    else _animator.CrossFadeInFixedTime(state, 0.1f, 0, 0f);
                }
                return;
            }
            // 非0（発動）のときだけトリガを発火し、対応 Skill ステートへ一発で遷移させる（攻撃/回避と同型）。
            if (index > 0)
            {
                _animator.SetTrigger(SkillTriggerHash);
            }
        }

        /// <summary>
        /// 溜め（最初の当たりまでの予備動作）が長い特殊攻撃の開始進捗（0..1）。
        /// 余計な構え時間をカットし、押した瞬間にスパンと技が炸裂する無双テンポにする。
        /// </summary>
        static float ChargeStartOffset(int skillIndex) => (skillIndex - PlayerModel.ChargeIndexBase) switch
        {
            5 => 0.28f,  // 聖印・審判の光柱 / ランドクラッシュ（0.41 / 0.585）
            7 => 0.42f,  // 残光・ミラージュ（0.62 まで居合の構え → 一瞬だけ溜めて即一閃）
            10 => 0.24f, // 光翼・ウィスプショット（0.47 発射）
            13 => 0.22f, // 修羅・ラストフューリー（0.38 離陸回転）
            14 => 0.30f, // 紫電・サンダースラスト（0.48 突き）
            16 => 0.24f, // 業火・紅蓮三連波（0.43 大薙ぎ）
            17 => 0.28f, // 業火・業火連爆（0.41 / 0.585 叩きつけ）
            _ => 0f,
        };

        /// <summary>
        /// 再生倍率の保険。0 以下だとアニメが止まって normalizedTime が進まず、アクションが安全弁まで抜けなくなる。
        /// 既存のシーンに後から足した設定が 0 のまま読み込まれるケースに備えて等倍へ置き換える。
        /// </summary>
        static float PositiveOrOne(float value) => value > 0f ? value : 1f;

        public void SetGuarding(bool guarding)
        {
            if (_animator == null) return;
            // Animator 側は IsGuarding(Bool) で Locomotion ↔ Guard サブステートを切り替える。
            _animator.SetBool(IsGuardingHash, guarding);
        }

        public void SetGuardTurn(int turn)
        {
            if (_animator == null) return;
            // ガード停止中の回頭方向。Guard サブステートで GuardTurn==1→TurnR / ==2→TurnL / ==0→Idle。
            _animator.SetInteger(GuardTurnHash, turn);
        }

        public void SetRootMotion(bool enabled)
        {
            // 攻撃モーション等で「アニメの移動量で前進させたい」ときだけ true にする。
            // 終わったら false に戻して通常のスクリプト移動へ。
            if (_animator == null) return;
            _animator.applyRootMotion = enabled;
        }

        public void SweepBlade(bool active, List<BladeHitCandidate> results)
        {
            results.Clear();
            _bladeActiveForGizmo = active;
            if (_bladeBase == null || _bladeTip == null) return;

            // 刃の根元〜先端のカプセルを、前フレーム位置から補間して判定（自分自身の Hurtbox は除外）。
            // 当たり区間外でも呼んで位置を記録させる（区間の開き始めに古い位置と補間しないように）。
            _bladeSweeper.Sweep(_bladeBase.position, BladeHitTip, _bladeRadius, active, _hurtboxMask, transform,
                                _sweepStepDistance, results);
        }

        /// <summary>
        /// 蹴りの当たり判定（すね〜つま先のカプセル）。刃と同じく前フレーム位置から補間し、区間外でも毎フレーム呼んで位置を記録する。
        /// 足の骨は Humanoid の骨を使う（蹴る足は _kickFoot。すね＝その足の LowerLeg、先端＝つま先、無ければ足首から前へ 0.2m）。
        /// </summary>
        public void SweepKick(bool active, List<BladeHitCandidate> results)
        {
            results.Clear();
            _kickActiveForGizmo = active;
            if (!TryGetKickCapsule(out Vector3 a, out Vector3 b)) return;
            _kickSweeper.Sweep(a, b, _kickRadius, active, _hurtboxMask, transform, _sweepStepDistance, results);
        }

        bool TryGetKickCapsule(out Vector3 a, out Vector3 b)
        {
            a = b = Vector3.zero;
            if (_animator == null || !_animator.isHuman) return false;
            bool right = _kickFoot == HumanBodyBones.RightFoot;
            var shin = _animator.GetBoneTransform(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
            var foot = _animator.GetBoneTransform(_kickFoot);
            if (shin == null || foot == null) return false;
            var toes = _animator.GetBoneTransform(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            // すねの中ほど〜つま先（つま先の骨が無ければ足首から足の向きへ 0.2m）。
            a = Vector3.Lerp(shin.position, foot.position, 0.5f);
            b = toes != null ? toes.position : foot.position + foot.forward * 0.2f;
            return true;
        }

        // ---- 盾の当たり判定（通常コンボ 3 段目＝ARPG の Attack_Combo3 は剣ではなく盾で殴る。2026-11-18）----
        // 盾は手の子ではなく root の子の専用の骨 add_weapon_l の下にあり、PlayerWeaponGrip が毎フレーム手へ合わせる（遅い LateUpdate 後の位置を読む）。
        // 当たりの中心は盾の描画の中心（Renderer の bounds）、そこから前へ少し伸ばしたカプセルにして、体ごとの突き出しも拾う。
        // 当たり区間は 3 段目の HitWindow3（クリップ進捗 0.43〜0.56。左手の最速 62m/s が 0.46〜0.50）をそのまま使う。
        [SerializeField] float _shieldRadius = 0.5f;
        readonly CapsuleSweeper _shieldSweeper = new();
        Renderer[] _shieldBoundsRenderers;
        bool _shieldActiveForGizmo;

        public void SweepShield(bool active, List<BladeHitCandidate> results)
        {
            results.Clear();
            _shieldActiveForGizmo = active;
            if (!TryGetShieldCapsule(out Vector3 a, out Vector3 b)) return;
            _shieldSweeper.Sweep(a, b, _shieldRadius, active, _hurtboxMask, transform, _sweepStepDistance, results);
        }

        bool TryGetShieldCapsule(out Vector3 a, out Vector3 b)
        {
            a = b = Vector3.zero;
            if (_shieldBoundsRenderers == null)
            {
                var bone = FindDeepChild(transform, "add_weapon_l");
                _shieldBoundsRenderers = bone != null ? bone.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            }
            bool any = false; Bounds bounds = default;
            foreach (var r in _shieldBoundsRenderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) return false;
            a = bounds.center;
            b = a + transform.forward * 0.4f; // 盾の前（打つ向き）へ少し伸ばす
            return true;
        }

        public PlayerCrowdSettings CrowdSettings => _crowdSettings.Tuned(); // シーンの古い広い値ではなく、絞った定数を使う（PlayerCrowdSettings.Tuned）

        // 64 だと、群れ（雑魚 1 体に複数の食らい判定）が多い戦闘で、遠くのボス（29 個の判定）が溢れて拾えなかったので広げた（2026-11-05）。
        readonly Collider[] _areaBuffer = new Collider[512]; // 敵を増やしたので 256 → 512
        readonly HashSet<object> _gatherSeen = new(); // 同じ相手の重複判定用（results を線形に舐めると O(n²) になるため）
        bool _areaOverflowWarned;

        public void GatherTargets(Vector3 center, float radius, bool crowdOnly, List<BladeHitCandidate> results)
        {
            results.Clear();
            int n = Physics.OverlapSphereNonAlloc(center, radius, _areaBuffer, _hurtboxMask, QueryTriggerInteraction.Collide);
            // バッファが満杯＝取りこぼしている可能性。気づけるよう 1 回だけ警告する。
            if (n >= _areaBuffer.Length && !_areaOverflowWarned)
            {
                _areaOverflowWarned = true;
                Debug.LogWarning("[PlayerView] GatherTargets のバッファが満杯です（" + _areaBuffer.Length + "）。遠くの相手を拾えていない可能性があります。");
            }
            _gatherSeen.Clear();
            for (int i = 0; i < n; i++)
            {
                var col = _areaBuffer[i];
                if (col.transform.IsChildOf(transform)) continue; // 自分の Hurtbox
                var hb = col.GetComponent<Hurtbox>();
                if (hb == null || hb.Owner == null) continue;
                if (crowdOnly && !(hb.Owner is ICrowdTarget)) continue;
                // 同じ相手の複数の部位は 1 件に（多段防止は Presenter の HitRegistry でもするが、候補を減らしておく）。
                if (!_gatherSeen.Add(hb.Owner)) continue;
                results.Add(new BladeHitCandidate(hb.Owner, col.bounds.center, hb.DamageMultiplier, hb.Part, hb.BreakKey));
            }
        }

        /// <summary>刃先からの延長（m）。シーンに保存された 0.9 は使わず 0.45 に固定（2026-11-18「見た目より当たりが広い」）。剣閃 WeaponTrail の延長も同じだけ縮めて「光った所まで当たる」を保つ。</summary>
        public const float BladeReachTuned = 0.45f;

        /// <summary>剣閃を新しい延長に合わせるために、シーンの古い値（0.9）から引く量。CombatVfxConfig が 1 回だけ使う。</summary>
        public const float BladeReachReduction = 0.45f;

        /// <summary>当たり判定の先端（見た目の刃先から刃の向きへ _bladeReachExtension だけ延長した点）。</summary>
        Vector3 BladeHitTip
        {
            get
            {
                Vector3 b = _bladeBase.position;
                Vector3 t = _bladeTip.position;
                Vector3 dir = t - b;
                float reach = BladeReachTuned;
                return dir.sqrMagnitude > 1e-6f ? t + dir.normalized * reach : t;
            }
        }

        void OnDrawGizmos()
        {
            // 刃カプセルを両端の球＋側線で近似表示。当たり区間の調整（HitWindow）を目で詰めるためのもの。
            if (!_drawBladeGizmo || _bladeBase == null || _bladeTip == null) return;
            Gizmos.color = _bladeActiveForGizmo ? Color.red : new Color(1f, 0.9f, 0f, 0.5f);
            Vector3 b = _bladeBase.position;
            Vector3 t = BladeHitTip;
            Gizmos.DrawWireSphere(b, _bladeRadius);
            Gizmos.DrawWireSphere(t, _bladeRadius);
            Gizmos.DrawLine(b, t);
            if (TryGetShieldCapsule(out Vector3 sa, out Vector3 sb))
            {
                Gizmos.color = _shieldActiveForGizmo ? Color.red : new Color(0.3f, 0.8f, 1f, 0.3f);
                Gizmos.DrawWireSphere(sa, _shieldRadius);
                Gizmos.DrawWireSphere(sb, _shieldRadius);
            }
            if (TryGetKickCapsule(out Vector3 ka, out Vector3 kb))
            {
                Gizmos.color = _kickActiveForGizmo ? Color.red : new Color(1f, 0.9f, 0f, 0.3f);
                Gizmos.DrawWireSphere(ka, _kickRadius);
                Gizmos.DrawWireSphere(kb, _kickRadius);
                Gizmos.DrawLine(ka, kb);
            }
        }
    }
}

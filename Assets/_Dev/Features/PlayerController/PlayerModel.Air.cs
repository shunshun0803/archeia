using R3;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerModel の空中部分（ジャンプ・空中攻撃・急降下斬り）。地上の行動 FSM（攻撃・回避・スキル）とは独立した小さな FSM。
    ///
    /// 【なぜ別の FSM にするか】地上の Tick は「水平はスティックかルートモーション、垂直は重力で貼り付け」を前提に組んである。
    ///  空中は「垂直を自分で積分する（ジャンプの初速・空中攻撃の浮き・急降下）」「着地で終わる」と前提が違うので、
    ///  空中にいる間はこちらが移動量を丸ごと決め、地上の FSM は止める（空中で地上の攻撃・回避・スキルは出ない）。
    ///
    /// 【流れ】
    ///  地上 ─○→ Jump ─□→ Attack1 ─□→ Attack2 ─□→ Attack3 ─(終わり)→ Jump … 着地で地上へ
    ///                └△→ Plunge（溜め→真下へ）─着地→ PlungeLand（衝撃波）→ 地上
    ///  昇竜斬（C2）の振り終わりに □ / ○ → 空中へ（打ち上げた雑魚を追いかける）。足場から落ちても一定時間で Jump（落下中）になる。
    /// 被弾・死亡・自動歩きでは空中の行動を打ち切る（重力はそのまま＝落ちる）。
    /// </summary>
    public sealed partial class PlayerModel
    {
        /// <summary>今の空中の行動（None なら地上）。Presenter が変化を Animator に流す。</summary>
        public ReadOnlyReactiveProperty<PlayerAirAction> AirAction => _airAction;

        /// <summary>空中の行動を始めるたびに増える番号（同じ行動でも再生し直す合図）。</summary>
        public int AirActionSerial { get; private set; }

        /// <summary>今の Jump が地上から踏み切ったものか（踏み切りのモーションを出す）。落下・昇竜斬からは空中のモーションから。</summary>
        public bool AirStartedFromGround { get; private set; }

        /// <summary>普通に着地した回数（着地のモーションの合図）。</summary>
        public int LandSerial { get; private set; }

        /// <summary>最後の着地の重さと、落ちた高さ(m)（Presenter がモーションと演出を選ぶ）。</summary>
        public LandWeight LastLandWeight { get; private set; }
        public float LastFallHeight { get; private set; }

        /// <summary>
        /// 着地の重さを分ける落ちた高さ(m)（2026-10-28、TASKS.md C「着地の重さ」）。ふつうのジャンプは 1.8m 上がって同じ高さへ戻る＝Light のまま。
        /// 段差・屋根（3m〜）は Medium、塔・高い屋根（6m〜）は Heavy。
        /// </summary>
        public const float MediumLandHeight = 3f, HeavyLandHeight = 6f;
        /// <summary>
        /// 着地の硬直(秒)。Medium は少し沈んで歩きの 3 割で動ける、Heavy は踏ん張って動けない。どちらも回避で抜けられる（転がって逃げる）。
        /// 攻撃・ジャンプ・スキル・ガードは硬直の間は出ない（体の重さ）。
        /// </summary>
        public const float MediumLandLockSeconds = 0.22f, HeavyLandLockSeconds = 0.6f;
        const float MediumLandMoveScale = 0.3f;

        public static LandWeight LandWeightFor(float fallHeight) =>
            fallHeight >= HeavyLandHeight ? LandWeight.Heavy
            : fallHeight >= MediumLandHeight ? LandWeight.Medium
            : LandWeight.Light;

        /// <summary>着地の硬直が残っているか。</summary>
        public bool IsLandingLocked => _landLockTimer > 0f;

        /// <summary>急降下斬りが地面に着いた回数（Presenter が衝撃波の当たりと演出を出す合図）。</summary>
        public int PlungeImpactSerial { get; private set; }

        /// <summary>
        /// 最後の急降下斬りで落ちた高さ(m)＝その滞空で一番高かった所から地面まで（2026-10-28、TASKS.md C「高所からの斬り下ろし」）。
        /// Presenter が衝撃波の威力と広さを高さで大きくする（屋根・塔から飛び降りて斬ると、ふつうの急降下よりずっと重い）。
        /// </summary>
        public float LastPlungeHeight { get; private set; }

        /// <summary>
        /// 足場から落ちている途中で □ を押した時、もうこれだけ落ちていれば空中攻撃ではなく斬り下ろし（急降下）にする(m)。
        /// その場のジャンプ（1.8m 上がって戻る）の空中攻撃は今まで通り。屋根・段差から飛び降りて □ ＝ソウル系の落下攻撃。
        /// </summary>
        public const float PlungeFromFallHeight = 2.5f;

        /// <summary>空中にいて空中の行動をしているか（急降下の着地硬直は含まない）。</summary>
        public bool IsAirborne
        {
            get
            {
                var a = _airAction.Value;
                return a != PlayerAirAction.None && a != PlayerAirAction.PlungeLand;
            }
        }

        /// <summary>空中攻撃の段（1〜3。強化「長い滞空」段階 2 では 4）。空中攻撃中でなければ 0。</summary>
        public int AirAttackStep => _airAction.Value switch
        {
            PlayerAirAction.Attack1 => 1,
            PlayerAirAction.Attack2 => 2,
            PlayerAirAction.Attack3 => 3,
            PlayerAirAction.Attack4 => 4,
            _ => 0,
        };

        // ---------------------------------------------------------------- 強化「天空」の口（Presenter が毎フレーム強化の段階から入れる。0＝今まで通り）
        /// <summary>空中攻撃中の重力の倍率の上書き（強化「長い滞空」。0 以下なら設定の値のまま）。</summary>
        public float AirAttackGravityOverride { get; set; }
        /// <summary>空中攻撃の追加段数（強化「長い滞空」段階 2 で 1＝4 段目）。</summary>
        public int ExtraAirAttacks { get; set; }
        /// <summary>1 回の滞空で出せる空中回避の回数（強化「空中回避」。0＝出せない）と、回避中の上向きの速さ(m/s)。</summary>
        public int AirEvadesAllowed { get; set; }
        public float AirEvadeLift { get; set; }
        /// <summary>この滞空で使った空中回避の回数（踏み切り・落下の始まりで 0 に戻る＝着地でリセット）。</summary>
        public int AirEvadesUsed => _airEvadesUsed;
        /// <summary>今の（直近の）空中回避の向き（1=前 2=後ろ 3=左 4=右。アニメの選択に使う。ResolveEvadeDir と同じ）。</summary>
        public int AirEvadeDir { get; private set; }
        /// <summary>空中回避の水平方向（正規化）。見た目（残像の向き）に使う。</summary>
        public Vector3 AirEvadeDirection { get; private set; }
        /// <summary>空中回避を始めるたびに増える（Presenter が残像・音・アニメを出す合図）。</summary>
        public int AirEvadeSerial { get; private set; }

        readonly ReactiveProperty<PlayerAirAction> _airAction = new(PlayerAirAction.None);

        float _airTimer;        // 空中にいる時間（安全弁）
        float _airActionTimer;  // 今の空中の行動を始めてからの時間
        float _fallTimer;       // 足場から離れて宙にいる時間（落下中の判定）
        int _airAttacksUsed;    // この滞空で出した空中攻撃の数
        bool _airBuffered;      // 空中攻撃の先行入力（次の段）
        bool _airPlungeBuffered;// 空中攻撃中の △（振り切ったら急降下へ）
        Vector3 _airVelocity;   // 空中の水平速度（踏み切りの勢い＋スティック）
        int _launcherBuffered;  // 昇竜斬の途中で押された追いかけ（0=無し / 1=□ / 2=○）。打ち上げた瞬間に出す
        float _airY;            // 宙に出てからの高さの変化(m)（移動量を足していく。地形を見ずに落ちた高さが分かる）
        float _airPeak;         // その滞空で一番高かった _airY
        float _landLockTimer;   // 着地の硬直の残り(秒)
        int _airEvadesUsed;     // この滞空で使った空中回避の数
        Vector3 _airEvadeVelocity; // 空中回避中の水平速度

        /// <summary>地上の行動が何もない（ジャンプを始められる）か。</summary>
        bool IsFreeOnGround =>
            _attackStep.Value == 0 && _evadeDir.Value == 0 && _skillIndex.Value == 0 && _hitReactDir.Value == 0
            && !IsParrying && ScriptedAction == PlayerScriptedAction.None && !_isDead.Value;

        void SetAir(PlayerAirAction action, bool fromGround = false)
        {
            _airAction.Value = action;
            AirActionSerial++;
            AirStartedFromGround = fromGround;
            _airActionTimer = 0f;
        }

        /// <summary>
        /// 普通の着地。落ちた高さ（一番高かった所から今まで）で重さを決め、硬直を入れる。
        /// Light は走りの勢いを持ち越す（跳んで着地してそのまま走り続ける）、Medium・Heavy は勢いを殺す（沈んで止まる）。
        /// </summary>
        void Land()
        {
            float fall = Mathf.Max(0f, _airPeak - _airY);
            LastFallHeight = fall;
            LastLandWeight = LandWeightFor(fall);
            _landLockTimer = LastLandWeight switch
            {
                LandWeight.Heavy => HeavyLandLockSeconds,
                LandWeight.Medium => MediumLandLockSeconds,
                _ => 0f,
            };
            ResetFootwork(LastLandWeight == LandWeight.Light ? new Vector3(_airVelocity.x, 0f, _airVelocity.z) : Vector3.zero);
            if (LastLandWeight != LandWeight.Light) _sprintActive = false;
            EndAir();
            LandSerial++;
        }

        /// <summary>空中の行動を打ち切る（被弾・死亡・自動歩き）。重力はそのまま＝落ちて着地する。</summary>
        void EndAir()
        {
            if (_airAction.Value == PlayerAirAction.None) return;
            _airAction.Value = PlayerAirAction.None;
            _airBuffered = false;
            _airPlungeBuffered = false;
            _airVelocity = Vector3.zero;
        }

        void BeginAirborne(Vector3 horizontalVelocity)
        {
            _airVelocity = horizontalVelocity;
            _airAttacksUsed = 0;
            _airEvadesUsed = 0;
            _airTimer = 0f;
            _fallTimer = 0f;
            _airY = 0f;
            _airPeak = 0f;
            _isGuarding.Value = false;
            _sprintActive = false;
        }

        void StartAirAttack(int step, in PlayerAirSettings air)
        {
            SetAir(step switch { 1 => PlayerAirAction.Attack1, 2 => PlayerAirAction.Attack2, 3 => PlayerAirAction.Attack3, _ => PlayerAirAction.Attack4 });
            SwingId++; // 新しい一振り（多段ヒット防止）
            _airAttacksUsed++;
            _airBuffered = false;
            _airPlungeBuffered = false;
            // 振るたびに少し浮く（落ちている途中でも上向きに戻す）＝空中に留まって斬り続けられる。
            _verticalVelocity = Mathf.Max(_verticalVelocity, air.AttackHopSpeed);
        }

        /// <summary>
        /// 空中回避（強化「空中回避」）：水平のブリンク。QuickShift と同じく全区間無敵（IsInvulnerable が見る）。
        /// 向きは左スティック（無ければキャラの前）。高度は保つ（強化段階 2 は AirEvadeLift の分だけ上がる）。
        /// 【ジャンプは回復しない】空中の行動は終わると Jump へ戻るだけで、空中攻撃の回数も回避の回数も着地まで戻らない。
        /// </summary>
        void StartAirEvade(Vector3 moveDir, float magnitude, Vector3 characterForward)
        {
            Vector3 flatMove = new Vector3(moveDir.x, 0f, moveDir.z);
            Vector3 fwd = new Vector3(characterForward.x, 0f, characterForward.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            bool hasInput = magnitude >= 0.1f && flatMove.sqrMagnitude > 1e-4f;
            Vector3 dir = hasInput ? flatMove.normalized : fwd;
            AirEvadeDirection = dir;
            AirEvadeDir = ResolveEvadeDir(hasInput ? dir : Vector3.zero, fwd);
            AirEvadeSerial++;
            _airEvadesUsed++;
            _airEvadeVelocity = dir * PerkEvadeSpeed;
            _verticalVelocity = AirEvadeLift; // 段階 1 は 0＝高度を保つ。段階 2 は +1.2m/s で少し上がる
            _airBuffered = false;
            _airPlungeBuffered = false;
            SetAir(PlayerAirAction.AirEvade);
        }

        // 空中回避の速さ・長さ（Perks/PerkEffects と同じ値。PlayerModel は Perks を参照しない向きなので数値だけ持つ。テストが一致を確かめる）。
        public const float PerkEvadeSpeed = 13f, PerkEvadeSeconds = 0.28f, PerkEvadeExitSpeed = 3f;

        void StartPlunge()
        {
            SetAir(PlayerAirAction.Plunge);
            SwingId++;
            _airBuffered = false;
            _airPlungeBuffered = false;
            _verticalVelocity = 0f; // 溜めの間は宙で止まる
            _airVelocity = Vector3.zero;
        }

        /// <summary>空中攻撃中の重力の倍率（強化「長い滞空」の上書きがあればそれ）。</summary>
        float AirAttackGravity(in PlayerAirSettings air) => AirAttackGravityOverride > 0f ? AirAttackGravityOverride : air.AttackGravityScale;

        /// <summary>
        /// 空中の FSM を 1 フレーム進める。空中の行動中なら true と、このフレームの移動量（水平＋垂直）を返す。
        /// 地上にいて何も始まらなければ false（地上の FSM が続きを決める）。
        /// </summary>
        bool TickAir(bool jumpPressed, bool attackPressed, bool heavyPressed, bool evadePressed, Vector3 characterForward,
                     float airNT, float skillNT,
                     Vector3 moveDir, float magnitude, Vector3 rootMotion, bool grounded,
                     in PlayerMoveSettings s, in PlayerAirSettings air, float dt, out Vector3 motion)
        {
            motion = Vector3.zero;
            IsHitActive = false;

            // --- 始まり ---
            if (_airAction.Value == PlayerAirAction.None)
            {
                // 昇竜斬の途中で押した □ / ○ は覚えておく（打ち上げる前に押しても捨てない＝連打で自然につながる）。
                bool inLauncher = _skillIndex.Value == ChargeIndexBase + 2;
                if (!inLauncher) _launcherBuffered = 0;
                else if (attackPressed) _launcherBuffered = 1;
                else if (jumpPressed && _launcherBuffered == 0) _launcherBuffered = 2;
                bool launcher = inLauncher && skillNT >= air.LauncherCancelPoint;
                if (launcher && _launcherBuffered != 0)
                {
                    // 昇竜斬で打ち上げた後：振り終わりを待たずに空中へ（今の高さのまま＝跳び上がりの頂点付近）。□ なら即空中攻撃。
                    bool attack = _launcherBuffered == 1;
                    _launcherBuffered = 0;
                    EndSkill();
                    BeginAirborne(Vector3.zero);
                    _verticalVelocity = attack ? 0f : air.JumpVelocity(s.Gravity) * 0.5f;
                    if (attack) StartAirAttack(1, air);
                    else SetAir(PlayerAirAction.Jump);
                }
                else if (grounded && jumpPressed && IsFreeOnGround)
                {
                    // 踏み切り：v = √(2gh)。走っていればその勢いのまま跳ぶ。
                    BeginAirborne(moveDir * _planarSpeed.Value);
                    _verticalVelocity = air.JumpVelocity(s.Gravity);
                    SetAir(PlayerAirAction.Jump, fromGround: true);
                }
                else
                {
                    // 足場から落ちた：少しの間宙にいたら落下中（空中攻撃ができる）。坂の小さな浮きでは切り替えない。
                    _fallTimer = !grounded && IsFreeOnGround ? _fallTimer + dt : 0f;
                    if (_fallTimer <= air.FallGraceSeconds) return false;
                    // 待っていた間にもう落ちた分（接地中の下向き 2m/s から重力で加速）を高さに入れておく
                    // （着地の重さ・斬り下ろしの高さが 0.8m ほど少なく測れるのを防ぐ）。
                    float graceDrop = 2f * _fallTimer + 0.5f * s.Gravity * _fallTimer * _fallTimer;
                    BeginAirborne(moveDir * _planarSpeed.Value);
                    _airPeak = graceDrop;
                    SetAir(PlayerAirAction.Jump);
                }
            }

            _airTimer += dt;
            _airActionTimer += dt;
            if (_airTimer > air.MaxAirSeconds) { EndAir(); return false; } // 安全弁

            var before = _airAction.Value;
            // 着地：下向きに動いていて接地した（踏み切った直後の数フレームは前フレームの接地が残るので待つ）。
            bool landed = grounded && _verticalVelocity <= 0f && _airActionTimer > 0.08f;
            float gravityScale = 1f;
            Vector3 horizontal;

            // 空中回避（強化）：跳んでいる間・空中攻撃の途中ならいつでも割り込める（急降下の溜め・着地の硬直・すでに回避中は不可）。
            if (evadePressed && !landed && _airEvadesUsed < AirEvadesAllowed
                && (before == PlayerAirAction.Jump || PlayerAirActions.IsAirAttack(before)))
            {
                StartAirEvade(moveDir, magnitude, characterForward);
                before = _airAction.Value;
            }

            switch (before)
            {
                case PlayerAirAction.Jump:
                {
                    if (landed) { Land(); return false; }
                    // 高い所から落ちている途中の □ は斬り下ろし（落下攻撃）。
                    if (attackPressed && _verticalVelocity < 0f && _airPeak - _airY >= PlungeFromFallHeight) StartPlunge();
                    else if (attackPressed && _airAttacksUsed < air.MaxAirAttacks) StartAirAttack(1, air);
                    else if (heavyPressed) StartPlunge();
                    // 空中でも左スティックで少し動ける。踏み切りの勢いがそれより速ければ保つ。
                    float maxSpeed = Mathf.Max(air.AirControlSpeed, new Vector3(_airVelocity.x, 0f, _airVelocity.z).magnitude);
                    Vector3 target = moveDir * (Mathf.Clamp01(magnitude) * maxSpeed);
                    _airVelocity = Vector3.MoveTowards(_airVelocity, target, air.AirAcceleration * dt);
                    horizontal = _airVelocity * dt;
                    break;
                }

                case PlayerAirAction.AirEvade:
                {
                    // 水平に一気に飛ぶ。重力は止めて高度を保つ（_verticalVelocity は始まりの値＝0 か +1.2 のまま）。
                    if (landed) { Land(); return false; }
                    horizontal = _airEvadeVelocity * dt;
                    gravityScale = 0f;
                    if (_airActionTimer >= PerkEvadeSeconds)
                    {
                        // 終わり：少しだけ勢いを残して落下中（Jump）へ。ここから空中攻撃・急降下へ続けられる。
                        _airVelocity = _airEvadeVelocity.normalized * PerkEvadeExitSpeed;
                        SetAir(PlayerAirAction.Jump);
                    }
                    break;
                }

                case PlayerAirAction.Attack1:
                case PlayerAirAction.Attack2:
                case PlayerAirAction.Attack3:
                case PlayerAirAction.Attack4:
                {
                    int step = AirAttackStep;
                    if (landed) { Land(); return false; }
                    int maxStep = 3 + ExtraAirAttacks; // 強化「長い滞空」段階 2 は 4 段まで
                    if (attackPressed && step < maxStep && _airAttacksUsed < air.MaxAirAttacks + ExtraAirAttacks) _airBuffered = true;
                    if (heavyPressed) _airPlungeBuffered = true;
                    if (airNT >= 0f)
                    {
                        // 次の段へ（先行入力）→ 急降下（△）→ 振り終わり（落下中へ）の順。
                        if (airNT >= air.ChainPoint && _airBuffered) StartAirAttack(step + 1, air);
                        else if (airNT >= air.ChainPoint && _airPlungeBuffered) StartPlunge();
                        else if (airNT >= air.EndPoint) SetAir(PlayerAirAction.Jump);
                        else gravityScale = AirAttackGravity(air);
                    }
                    else
                    {
                        gravityScale = AirAttackGravity(air);
                        if (_airActionTimer > 1.5f) SetAir(PlayerAirAction.Jump); // 進捗が取れない誤設定の安全弁
                    }

                    // 当たり区間：段が変わったフレームは前段の進捗なので判定しない。
                    if (_airAction.Value == before)
                    {
                        Vector2 w = air.GetHitWindow(step);
                        IsHitActive = airNT >= w.x && airNT <= w.y;
                    }
                    // 振っている間は踏み切りの勢いを素早く消す（空中で滑っていかない）。前への突っ込みはルートモーションで。
                    _airVelocity = Vector3.MoveTowards(_airVelocity, Vector3.zero, air.AirAcceleration * 3f * dt);
                    horizontal = new Vector3(rootMotion.x, 0f, rootMotion.z) + _airVelocity * dt;
                    break;
                }

                case PlayerAirAction.Plunge:
                {
                    // 一瞬溜めて（宙で止まる）から真下へ突っ込む。着地で衝撃波（Presenter）。
                    bool diving = _airActionTimer >= air.PlungeHoverSeconds;
                    _verticalVelocity = diving ? -air.PlungeSpeed : 0f;
                    if (diving && grounded)
                    {
                        LastPlungeHeight = Mathf.Max(0f, _airPeak - _airY);
                        PlungeImpactSerial++;
                        SetAir(PlayerAirAction.PlungeLand);
                        _verticalVelocity = -2f;
                    }
                    horizontal = Vector3.zero;
                    gravityScale = 0f;
                    break;
                }

                default: // PlungeLand：その場で短く硬直（着地のモーションの進捗で抜ける）
                {
                    if ((airNT >= 0f && airNT >= air.PlungeLandEndPoint) || _airActionTimer > 0.8f)
                    {
                        EndAir();
                        return false;
                    }
                    horizontal = Vector3.zero;
                    break;
                }
            }

            // 剣閃：空中攻撃は当たり区間の少し前後、急降下は突っ込んでいる間。
            var now = _airAction.Value;
            int nowStep = AirAttackStep;
            if (nowStep > 0 && now == before)
            {
                Vector2 w = air.GetHitWindow(nowStep);
                _isSwinging.Value = airNT >= w.x - 0.05f && airNT <= w.y + 0.05f;
            }
            else _isSwinging.Value = now == PlayerAirAction.Plunge && _airActionTimer >= air.PlungeHoverSeconds;

            // 垂直：重力（空中攻撃中は弱く）。急降下は上で速度を直接決めている。
            if (now != PlayerAirAction.Plunge) _verticalVelocity -= s.Gravity * gravityScale * dt;
            if (now == PlayerAirAction.PlungeLand && grounded) _verticalVelocity = -2f;
            motion = horizontal + Vector3.up * (_verticalVelocity * dt);
            _airY += motion.y;
            if (_airY > _airPeak) _airPeak = _airY;
            return true;
        }
    }
}

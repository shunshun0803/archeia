using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerView の抽象。Presenter はこのインターフェース越しに View を操作するので、
    /// EditMode テストでは手書きスタブ（FakePlayerView）に差し替えられる。
    ///
    /// 「入力を読む」「CharacterController を動かす」「Animator を触る」といった
    /// Unity 依存の処理はすべて View 側に閉じ込め、Presenter / Model は純粋ロジックに保つ。
    /// </summary>
    public interface IPlayerView : TinkerTinker.Combat.IHitFreezable
    {
        // --- 入力の読み取り（Input System を View が読んで公開）---

        /// <summary>移動スティック/WASD の生入力 (-1..1, -1..1)。</summary>
        Vector2 MoveInput { get; }

        /// <summary>スプリント(L3)をこのフレームに押したか。押すたびに Sprint モードをトグルする（押し続け不要）。</summary>
        bool SprintTogglePressed { get; }

        /// <summary>攻撃ボタンをこのフレームに押したか。コンボの開始・段送りのトリガに使う。</summary>
        bool AttackPressed { get; }

        /// <summary>回避ボタンをこのフレームに押したか。回避（QuickShift）の開始トリガに使う。</summary>
        bool EvadePressed { get; }

        /// <summary>ガードボタンを押し続けているか（ホールド式）。押している間だけガード状態になる。</summary>
        bool GuardHeld { get; }

        /// <summary>このフレームに押されたスキル番号（0=無 / 1..3）。複数同時なら小さい番号を優先。</summary>
        int SkillPressedIndex { get; }

        /// <summary>
        /// スキルのモディファイア（RB）を保持しているか。押下中は通常攻撃を抑制する
        /// （RB＋顔ボタンでスキルを出すため、RB 中の顔ボタンを攻撃に流さない）。
        /// </summary>
        bool SkillModifierHeld { get; }

        // --- 物理状態 ---

        /// <summary>CharacterController による接地判定。重力リセットの判定に使う。</summary>
        bool IsGrounded { get; }

        /// <summary>
        /// キャラの現在の前方向（transform.forward）。回避方向の量子化やガード回頭の判定に使う。
        /// transform は Unity 依存なので View が公開し、Model へ毎フレーム渡す。
        /// </summary>
        Vector3 CharacterForward { get; }

        /// <summary>キャラの現在位置（transform.position）。被弾側が「どちら側から殴られたか」を判定するのに使う。</summary>
        Vector3 CharacterPosition { get; }

        /// <summary>灯火台で座りきった（休むの待機ステート RestIdle にいる）か。強化のメニューはここで開く。</summary>
        bool IsRestSeated { get; }

        /// <summary>
        /// カメラの前方向（水平投影・正規化）。ガード停止中はこの向きへ向き直る（視点方向を向く）。
        /// </summary>
        Vector3 CameraForward { get; }

        /// <summary>Inspector で調整した移動チューニング値。Model へ毎フレーム渡す。</summary>
        PlayerMoveSettings MoveSettings { get; }

        /// <summary>Inspector で調整した攻撃チューニング値。Model へ毎フレーム渡す。</summary>
        PlayerAttackSettings AttackSettings { get; }

        /// <summary>Inspector で調整した回避チューニング値。Model へ毎フレーム渡す。</summary>
        PlayerEvadeSettings EvadeSettings { get; }

        /// <summary>Inspector で調整したガードチューニング値。Model へ毎フレーム渡す。</summary>
        PlayerGuardSettings GuardSettings { get; }

        /// <summary>Inspector で調整したスキルチューニング値（クールダウン等）。Model へ毎フレーム渡す。</summary>
        PlayerSkillSettings SkillSettings { get; }

        /// <summary>ジャンプ・空中攻撃の調整値。</summary>
        PlayerAirSettings AirSettings { get; }

        /// <summary>気力・無双ゲージの調整値。</summary>
        PlayerResourceSettings ResourceSettings { get; }

        /// <summary>スキル 3 つと無双乱舞の技データ。</summary>
        PlayerSkillMoveset SkillMoveset { get; }

        /// <summary>Inspector で調整した被弾まわりのチューニング値（HP・無敵時間・ガード角度など）。最大 HP には成長分が足してある。</summary>
        PlayerDamageSettings DamageSettings { get; }

        /// <summary>
        /// 宝箱の欠片による「その章だけの」強化（最大 HP・最大気力に足す量）。DamageSettings / ResourceSettings の最大値に足して返す。
        /// 数は章ごとの強化のセーブ（PerkModel）にあり、PlayerPresenter が始めに、GameFlowPresenter が宝箱を開けた時に設定する。
        /// 以前の SetGrowth（能力値・灯片の成長）の置き換え。
        /// </summary>
        void SetChapterBoost(float maxHpBonus, float maxSpiritBonus);

        /// <summary>宝箱の上乗せを含まない基本の最大 HP（「最大 HP +15%」の基準）。</summary>
        float BaseMaxHp { get; }

        /// <summary>
        /// 前回呼び出し以降にアニメのルートモーションで生じた移動量(変位)を返し、内部の蓄積をクリアする。
        /// ルート変位は Animator の <c>OnAnimatorMove</c> でしか取れない Unity 依存情報なので View が担当する。
        /// 攻撃中はこの変位で前進し、通常移動時は（applyRootMotion=false なので）zero が返る。
        /// </summary>
        Vector3 ConsumeRootMotionDelta();

        /// <summary>
        /// 現在再生中の攻撃クリップの進捗(normalizedTime, 0..1)を返す。コンボ送り/終了の判定に使う。
        /// <paramref name="expectedStep"/>（Model が今いると思っている段）の Attack ステートが
        /// 実際に再生中のときだけ進捗を返し、遷移中・別ステート・未入場なら -1 を返す。
        /// こうして Model のタイミングを実アニメに同期させ、固定時間推測による乖離を防ぐ。
        /// </summary>
        float GetCurrentAttackNormalizedTime(int expectedStep);

        /// <summary>
        /// 現在再生中の回避クリップの進捗(normalizedTime, 0..1)を返す。回避終了の判定に使う。
        /// <paramref name="expectedDir"/>（Model が今いると思っている回避方向 1..4）の Evade ステートが
        /// 実際に再生中のときだけ進捗を返し、遷移中・別ステート・未入場なら -1 を返す（攻撃版と同型）。
        /// </summary>
        float GetCurrentEvadeNormalizedTime(int expectedDir);

        /// <summary>
        /// 現在再生中のスキルクリップの進捗(normalizedTime, 0..1)を返す。スキル終了の判定に使う。
        /// <paramref name="expectedIndex"/>（Model が今いると思っているスキル 1..3）の Skill ステートが
        /// 実際に再生中のときだけ進捗を返し、遷移中・別ステート・未入場なら -1 を返す（回避版と同型）。
        /// </summary>
        float GetCurrentSkillNormalizedTime(int expectedIndex);

        /// <summary>
        /// 現在再生中の被弾クリップの進捗(normalizedTime, 0..1)を返す。のけぞりの終了判定に使う（攻撃・回避と同型）。
        /// <paramref name="expectedDir"/>（反応の番号、PlayerHitReactions）のステートが再生中でなければ -1。
        /// </summary>
        float GetCurrentHitNormalizedTime(int expectedDir);

        // --- View への指示 ---

        /// <summary>
        /// 生の入力ベクトルを「カメラから見た前後左右」へ変換して返す（水平・正規化済み）。
        /// カメラの向きが必要なので Unity 依存。Presenter ではなく View が担当する。
        /// </summary>
        Vector3 GetCameraRelativeMoveDirection(Vector2 moveInput);

        /// <summary>このフレームの移動量を CharacterController.Move で適用する。</summary>
        void Move(Vector3 worldMotion);

        /// <summary>
        /// 外から押し出される（大きな敵の体との押し合い）。CharacterController.Move で動かすので地形との衝突は効く。
        /// プレイヤー自身の移動（Move）とは別に、敵側の Presenter から呼ばれる。
        /// </summary>
        void Displace(Vector3 worldDelta);

        /// <summary>押し合いの計算に使うプレイヤーの半径(m)（CharacterController の半径）。</summary>
        float BodyRadius { get; }

        /// <summary>進行方向へキャラクターを徐々に向き直らせる。</summary>
        void FaceDirection(Vector3 worldDir, float deltaTime);

        /// <summary>
        /// 指定した回頭速度(度/秒)で worldDir へ徐々に向き直らせる。ガード停止中にカメラ前方へ追従させる用途。
        /// （通常移動の <see cref="FaceDirection"/> は MoveSettings の回頭速度固定なので、速度可変版を別に持つ。）
        /// </summary>
        void FaceTowards(Vector3 worldDir, float degPerSecond, float deltaTime);

        /// <summary>
        /// 指定方向へ即座に向きを変える（補間なし）。ロックオン中、攻撃・回避・スキルの開始時に敵の方へ向き直る用途。
        /// アクションの最初のフレームで向きを確定させないと、踏み込みや回避の方向が敵からずれるため一気に回す。
        /// </summary>
        void SnapFacing(Vector3 worldDir);

        /// <summary>
        /// 自動ブリンク用：from から radius 以内の敵（Hurtbox の持ち主ごとに 1 件）を、from に一番近い「表面の点」つきで集める。
        /// 大きなボスは中心ではなく一番近い部位までの距離で寄り方を決めたいので、GatherTargets（中心点）とは別。
        /// 既定実装は何も集めない（テスト用の偽 View はブリンクしない）。
        /// </summary>
        void GatherTargetsClosest(Vector3 from, float radius, List<BladeHitCandidate> results) { results.Clear(); }

        /// <summary>
        /// 自動ブリンク用：dir（水平）へ最大 maxDistance 進める時に、壁・建物に当たるまでの距離（当たらなければ +∞）。
        /// 地面・坂（法線が上向き）は壁と見なさない。既定実装は壁なし。
        /// </summary>
        float WallClearance(Vector3 dir, float maxDistance) => float.PositiveInfinity;

        /// <summary>Animator の "Speed"(BlendTree) を更新する。</summary>
        void SetSpeed(float metersPerSecond);

        /// <summary>
        /// Animator に「今どの攻撃段か」を伝える。0 = 非攻撃（ロコモーションへ復帰）、1..N = 攻撃段。
        /// 段が変わって非0になったときは攻撃トリガも発火し、対応する Attack ステートへ遷移させる。
        /// </summary>
        void SetAttackStep(int step);

        /// <summary>
        /// Animator に「今どの回避方向か」を伝える。0 = 非回避（ロコモーションへ復帰）、1..4 = F/B/L/R。
        /// 非0になったときは回避トリガも発火し、対応する Evade ステートへ遷移させる（SetAttackStep と同型）。
        /// </summary>
        void SetEvadeDir(int dir);

        /// <summary>強化「二段ワープ」：続けて回避する時に、同じ方向でも回避クリップを最初から再生し直す。</summary>
        void ReplayEvade(int dir);

        /// <summary>強化「速い手」：攻撃クリップの再生速度の倍率（1＝今まで通り）。</summary>
        void SetAttackSpeedScale(float scale);

        /// <summary>
        /// 狂戦士の極みで世界が遅くなっている間、プレイヤーのアニメだけ等速に感じさせる補正（Animator の再生速度に掛ける。1＝補正なし）。
        /// 世界の時間（Time.timeScale）を 0.85 にすると Animator も 0.85 倍になるので、1/0.85 を掛けて打ち消す。
        /// </summary>
        void SetWorldTimeCompensation(float scale);

        /// <summary>
        /// Animator に「今どのスキルか」を伝える。0 = 非発動（ロコモーションへ復帰）、1..3 = Skill1〜3。
        /// 非0になったときはスキルトリガも発火し、対応する Skill ステートへ遷移させる（SetEvadeDir と同型）。
        /// </summary>
        void SetSkillIndex(int index);

        /// <summary>
        /// Animator に被弾のけぞりを伝える。0 = のけぞり終了（ロコモーションへ復帰）、1/2 = Hit_L / Hit_R。
        /// 非0 のときはトリガも撃つ（被弾中の追撃でも最初から再生し直す）。
        /// </summary>
        void SetHitReaction(int hitDir);

        /// <summary>Animator に死亡状態を伝える（true で Die、false で復活してロコモーションへ）。</summary>
        void SetDead(bool dead);

        /// <summary>自分の Hurtbox の被弾受け取り先を設定する（Presenter が Start で自分を渡す）。</summary>
        void BindHittable(IHittable owner);

        /// <summary>現在 HP を表示する（今は Inspector のデバッグ欄。HP バー UI を作ったら差し替え）。</summary>
        void ShowHp(float hp, float maxHp);

        /// <summary>Animator にガード中か(IsGuarding Bool)を伝える。Locomotion ↔ Guard サブステートの切替に使う。</summary>
        void SetGuarding(bool guarding);

        /// <summary>
        /// Animator にガード停止中の回頭方向(GuardTurn Int)を伝える。0=なし(Idle) / 1=右(TurnR) / 2=左(TurnL)。
        /// </summary>
        void SetGuardTurn(int turn);

        /// <summary>
        /// ロックオン中の横歩き（ストレイフ）。strafe=true の間、Animator は 8 方向の 2D ブレンド（Strafe / Guard_Strafe）になる。
        /// localVelocity = キャラの向き基準の移動速度（x=右, y=前, m/s）。animSpeed = クリップの再生倍率（クリップ本来の速さを超えた分）。
        /// 毎フレーム呼ぶこと（ダンピング付き）。
        /// </summary>
        void SetStrafe(bool strafe, Vector2 localVelocity, float animSpeed);

        /// <summary>パリィのモーション（Animator の Parry ステート）を始める。</summary>
        void PlayParry();

        /// <summary>蹴りの当たり判定（通常コンボ 4 段目）。刃と同じく毎フレーム呼ぶ。</summary>
        void SweepKick(bool active, List<BladeHitCandidate> results);

        /// <summary>盾の当たり判定（通常コンボ 3 段目の盾での打撃）。active でない間も毎フレーム呼んで位置を記録する（刃・蹴りと同じ）。</summary>
        void SweepShield(bool active, List<BladeHitCandidate> results);

        /// <summary>灯火台で休む／灯火の雫／メニューのボタンがこのフレームに押されたか。</summary>
        bool RestPressed { get; }
        bool UseItemPressed { get; }
        bool MenuPressed { get; }

        /// <summary>
        /// ゲームの入力を止める／戻す（ポーズメニューの間）。メニューボタン（Start / Esc）以外の Player の操作をすべて止める
        /// （カメラ・ロックオンも同じ入力の表なので一緒に止まる）。
        /// </summary>
        void SetGameplayInput(bool enabled);

        /// <summary>決まった動作（灯火の雫・休む）のモーションを始める。</summary>
        void PlayScripted(PlayerScriptedAction action);

        /// <summary>回復薬の短い上半身ジェスチャを始める（UpperBody レイヤーだけ。動きは縛らない）。</summary>
        void PlayDrinkGesture();

        /// <summary>回復薬のジェスチャを止める（時間切れ・攻撃などの操作で切れた）。上半身を空のステートへ戻す。</summary>
        void EndDrinkGesture();

        /// <summary>とどめの突き下ろしの再生倍率（ボス・機騎士の灯葬は 1、倒れた雑魚へのとどめは速く）。PlayScripted より先に入れる。</summary>
        void SetDeathblowSpeed(float speed);

        /// <summary>目覚めのモーションを倒れた姿勢のまま止める（true）／起き上がらせる（false）。</summary>
        void SetWakeUpHold(bool hold);

        /// <summary>起き上がりの速さ（倍率）。投げ捨てられた後の起き上がりは速く。</summary>
        void SetWakeUpSpeed(float speed);

        /// <summary>プレイヤーのルートの Transform（演出のカメラが追う）。</summary>
        Transform Root { get; }

        /// <summary>決まった動作の終わりを判定する進捗（該当ステートでなければ -1）。</summary>
        float GetScriptedNormalizedTime(PlayerScriptedAction action);

        /// <summary>その場所へ移す（復活）。</summary>
        void Teleport(Vector3 position, Quaternion rotation);

        /// <summary>強攻撃（△）のコンボの設定。</summary>
        PlayerAttackSettings HeavyAttackSettings { get; }

        /// <summary>強攻撃のボタンがこのフレームに押されたか。</summary>
        bool HeavyAttackPressed { get; }
        /// <summary>特殊攻撃のボタンを押し続けているか。</summary>
        bool HeavyAttackHeld => false;

        /// <summary>特殊ゲージの本数に合わせて剣を光らせる（0＝光らない、1＝ほのかに、2 以上＝強く。剣閃も明るくなる）。既定は何もしない。</summary>
        void SetSpecialGlow(int bars) { }
        /// <summary>特殊ゲージの本数と溜められる本数（縁の光の長さ＝本数÷容量）。</summary>
        void SetSpecialGlow(int bars, int capacity) => SetSpecialGlow(bars);
        void SetAwakeningGlow(float intensity) { }
        /// <summary>覚醒の灯の刃の輪を出す／消す（color＝刃の色）。</summary>
        void ShowAwakeningBlades(bool show, Color color) { }
        /// <summary>刃 1 本ごとの色（共鳴前は 9 系統の色、共鳴後は全部その系統の色）。</summary>
        void SetAwakeningBladeColors(Color[] colors) { }
        /// <summary>覚醒 △ チャージ必殺「剣嵐」の溜め具合（0..1）。溜めるほど周囲の刃が高速旋回して広がる。</summary>
        void SetAwakeningStormCharge(float charge01) { }
        /// <summary>刃を撃つ時の上半身の動き（剣を前へ突き出す）。脚は浮いた姿勢のまま。</summary>
        void PlayBladeCastGesture() { }
        /// <summary>□ を押し続けているか（覚醒中の連射）。</summary>
        bool AttackHeld => false;
        /// <summary>刃 slot を target へ飛ばす（outSeconds で届き、totalSeconds で輪へ戻り終える）。見た目だけ。</summary>
        void LaunchAwakeningBlade(int slot, Vector3 target, float outSeconds, float totalSeconds, bool straight) { }

        /// <summary>ゲージが 1 本分溜まった瞬間に剣を一瞬強く光らせる。既定は何もしない。</summary>
        void PulseSpecialGlow() { }

        /// <summary>このフレームにジャンプ（○ / C）を押したか。</summary>
        bool JumpPressed { get; }

        /// <summary>空中の行動のモーションを再生する（Jump は地上から踏み切ったなら踏み切りから）。None では何もしない。</summary>
        void PlayAir(PlayerAirAction action, bool fromGround);

        /// <summary>着地のモーション。重さで変える（Light＝軽い着地、Medium・Heavy＝深く沈んで溜める）。</summary>
        void PlayLand(LandWeight weight);

        /// <summary>足運びの動作（止まる滑り・切り返しのターン）のモーションを始める。</summary>
        void PlayLocomotionAction(LocomotionAction action);

        /// <summary>空中の行動のクリップ進捗（0..1）。そのステートにいない・遷移中は -1。</summary>
        float GetAirNormalizedTime(PlayerAirAction action);

        /// <summary>今のコンボが強攻撃か（Animator の HeavyCombo：同じ段番号で Attack/HAttack を切り替える）。</summary>
        void SetHeavyCombo(bool heavy);

        /// <summary>パリィのモーション中か（false で Locomotion へ戻る）。</summary>
        void SetParrying(bool parrying);

        /// <summary>ガードで受け止めた（盾で受けるモーション）。</summary>
        void PlayBlocked();

        /// <summary>パリィのモーションの進捗（Parry ステートでなければ -1）。</summary>
        float GetCurrentParryNormalizedTime();

        /// <summary>
        /// 剣の当たり判定（刃に沿ったカプセルの重なり検出）を行い、当たりかもしれない相手を <paramref name="results"/> に詰める。
        /// 多段ヒット防止やダメージ適用はしない（Presenter の仕事）。results は呼び出し側が使い回すバッファで、先頭でクリアされる。
        ///
        /// 【毎フレーム呼ぶこと】<paramref name="active"/>=false でも呼ぶ。刃の「前フレーム位置」を更新し続けないと、
        /// 当たり区間が開いた最初のフレームで古い位置との間を補間してしまい、振っていない場所まで判定が伸びる。
        /// </summary>
        /// <param name="active">当たり区間中か（Model.IsHitActive）。false なら位置の記録だけして検索しない。</param>
        /// <param name="results">検出結果の出力先。</param>
        void SweepBlade(bool active, List<BladeHitCandidate> results);

        /// <summary>無双の範囲攻撃（薙ぎ払い・スキルの爆発）の調整値。</summary>
        PlayerCrowdSettings CrowdSettings { get; }

        /// <summary>
        /// center から radius 以内の食らい判定の持ち主を集める（自分は除く・同じ相手は 1 件）。
        /// crowdOnly なら雑魚（ICrowdTarget）だけ。扇形の絞り込みは呼び出し側（CrowdArc）で行う。
        /// </summary>
        void GatherTargets(Vector3 center, float radius, bool crowdOnly, List<BladeHitCandidate> results);

        /// <summary>
        /// Animator のルートモーション適用を切り替える。
        /// 通常移動はスクリプト（CharacterController）で動かすので false。
        /// 攻撃など「アニメの移動量で前進させたい」場面でのみ一時的に true にする想定。
        /// </summary>
        void SetRootMotion(bool enabled);
    }
}

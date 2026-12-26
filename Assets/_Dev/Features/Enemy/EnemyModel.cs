using System;
using R3;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Enemy
{
    /// <summary>
    /// 敵のチューニング値。View に [SerializeField] で持たせ、Model.Tick / ApplyHit へ渡す
    /// （Player の各 Settings と同じ「ロジックと数値を分離」する流儀）。
    /// </summary>
    [Serializable]
    public struct EnemySettings
    {
        [Tooltip("最大 HP")]
        public float MaxHp;

        [Tooltip("被弾してからひるみ（HitReact）状態が続く秒数。将来の AI はこの間行動できない")]
        public float HitStunSeconds;

        [Tooltip("死亡してから復活するまでの秒数。0 以下なら復活しない（木人用途では復活させる）")]
        public float RespawnSeconds;

        [Tooltip("練習用（チュートリアルの木人）。true なら HP が減らず倒れない＝いつでも当たって反応する。")]
        public bool Immortal;

        /// <summary>Inspector 未設定時の初期値。</summary>
        public static EnemySettings Default => new EnemySettings
        {
            MaxHp = 100f,          // プレイヤーの 1〜4 段(10/10/12/20)で 2 コンボ強で倒れる程度
            HitStunSeconds = 0.4f, // SS_Hit_L/R のクリップ長(約0.5秒)より少し短め
            RespawnSeconds = 3f,   // 死亡モーションを見届けてから起き上がる
        };
    }

    /// <summary>敵の行動状態。</summary>
    public enum EnemyState
    {
        /// <summary>通常（待機）。被弾を受け付ける。</summary>
        Idle,

        /// <summary>被弾ひるみ中。被弾は受け付ける（コンボで殴り続けられる）。将来の AI はこの間行動不可。</summary>
        HitReact,

        /// <summary>死亡中。被弾は受け付けない（死体撃ちでヒット演出が出ないように）。</summary>
        Dead,
    }

    /// <summary>
    /// 敵（今は木人＝ダミー）の状態とロジックを持つ純粋 C# クラス。
    ///
    /// 【責務】HP の増減・状態遷移（Idle / HitReact / Dead）・復活タイマー・被弾方向の左右判定。
    /// Animator や Collider には触らない（View の仕事）。だから EditMode テストで new して検証できる。
    ///
    /// 【設計メモ】
    /// - 状態は <see cref="State"/>、HP は <see cref="Hp"/> を ReadOnlyReactiveProperty で公開し、
    ///   Presenter が購読して View（Animator の IsDead・Inspector 用の HP 表示）へ反映する。
    /// - 被弾リアクション（Hit_L/R の再生）は「状態」ではなく「出来事」なので、戻り値で Presenter に返す。
    ///   ひるみ中にもう一発殴られたら同じ HitReact 状態のまま“もう一度”のけぞらせたいので、
    ///   状態の変化通知（ReactiveProperty は同値だと流れない）では表現できないため。
    ///
    /// 将来の拡張（TODO）：体幹(Poise)ゲージ＋崩し(SS_Stun)、AI の行動状態（追跡/攻撃/隙）をこの FSM に足す。
    /// </summary>
    public sealed class EnemyModel : IDisposable
    {
        /// <summary>被弾リアクションを出さない（受理しなかった／とどめで死亡した）ことを表す値。</summary>
        public const int NoReaction = 0;

        /// <summary>左から殴られた → Hit_L を再生する値。Animator の HitDir と一致させる。</summary>
        public const int HitFromLeft = 1;

        /// <summary>右から殴られた → Hit_R を再生する値。Animator の HitDir と一致させる。</summary>
        public const int HitFromRight = 2;

        /// <summary>現在の HP。</summary>
        public ReadOnlyReactiveProperty<float> Hp => _hp;

        /// <summary>現在の行動状態。</summary>
        public ReadOnlyReactiveProperty<EnemyState> State => _state;

        // HP の初期値は 0。最大 HP は View の Settings 由来で生成時には分からないため、
        // Presenter が Start で <see cref="Reset"/> を呼んで満タンにする。
        readonly ReactiveProperty<float> _hp = new(0f);
        readonly ReactiveProperty<EnemyState> _state = new(EnemyState.Idle);

        // ひるみ残り時間。0 になったら Idle へ戻る。
        float _hitStunTimer;

        // 死亡してからの経過時間。RespawnSeconds を超えたら復活する。
        float _deadTimer;

        /// <summary>HP を満タンにして Idle へ戻す。初期化と復活で使う。</summary>
        public void Reset(in EnemySettings s)
        {
            _hp.Value = s.MaxHp;
            _hitStunTimer = 0f;
            _deadTimer = 0f;
            _state.Value = EnemyState.Idle;
        }

        /// <summary>
        /// 攻撃を受ける。受理したら true。
        /// <paramref name="reaction"/> には再生すべき被弾リアクション（<see cref="HitFromLeft"/> /
        /// <see cref="HitFromRight"/>）を返す。とどめの一撃（死亡）や不受理なら <see cref="NoReaction"/>。
        /// </summary>
        /// <param name="damage">HP ダメージ量。</param>
        /// <param name="hitSide">殴られた側（<see cref="ResolveHitSide"/> の結果）。</param>
        /// <param name="s">チューニング値。</param>
        /// <param name="reaction">再生すべきリアクション。</param>
        public bool ApplyHit(float damage, int hitSide, in EnemySettings s, out int reaction)
        {
            reaction = NoReaction;

            // 死亡中は受け付けない（死体撃ちでヒットストップや欠片が出ないように）。
            if (_state.Value == EnemyState.Dead)
            {
                return false;
            }

            // 2026-11-15 試遊4：木人が数発で倒れ、復活までの 3 秒は被弾を受け付けず「たまに当たらない」ように見えた
            // （死亡中は ApplyHit が false を返す＝ヒット演出もヒット数も出ない）。練習用は倒れない＝HP を減らさない。
            if (!s.Immortal)
            {
                // HP を減らす（0 未満にはしない＝表示が負にならないように）。
                _hp.Value = Mathf.Max(0f, _hp.Value - Mathf.Max(0f, damage));
            }

            if (_hp.Value <= 0f)
            {
                // とどめ。被弾リアクションは出さず、死亡モーションへ直行させる
                // （Hit と Die のトリガが同フレームに重なると Animator がどちらへ行くか不定になるため）。
                _state.Value = EnemyState.Dead;
                _deadTimer = 0f;
                return true;
            }

            // 生存 → ひるみへ。ひるみ中の追撃でもタイマーを張り直す（殴り続ける限りのけぞり続ける）。
            _state.Value = EnemyState.HitReact;
            _hitStunTimer = s.HitStunSeconds;
            reaction = hitSide;
            return true;
        }

        /// <summary>毎フレームの時間経過処理（ひるみ解除・復活）。</summary>
        public void Tick(float deltaTime, in EnemySettings s)
        {
            switch (_state.Value)
            {
                case EnemyState.HitReact:
                    _hitStunTimer -= deltaTime;
                    if (_hitStunTimer <= 0f)
                    {
                        _hitStunTimer = 0f;
                        _state.Value = EnemyState.Idle;
                    }
                    break;

                case EnemyState.Dead:
                    // RespawnSeconds<=0 は「復活しない」設定。
                    if (s.RespawnSeconds <= 0f) break;
                    _deadTimer += deltaTime;
                    if (_deadTimer >= s.RespawnSeconds)
                    {
                        Reset(s);
                    }
                    break;
            }
        }

        /// <summary>
        /// 攻撃者がこの敵の「左右どちら側」にいるかを判定する（Hit_L / Hit_R の選択）。純粋計算でテスト可。
        ///
        /// 敵の右ベクトル（up × forward、Unity は左手系なのでこの順で右）と、敵→攻撃者 ベクトルの内積を見る。
        /// 正なら右側から、負なら左側から殴られた。真正面・真後ろ（内積≒0）は右扱いに寄せる。
        /// ※ SS_Hit_L/R の見た目が逆だった場合は Animator 側でクリップ割当を入れ替えれば直る
        ///    （ここの判定自体は幾何的に正しいので触らない）。
        /// </summary>
        public static int ResolveHitSide(Vector3 enemyPosition, Vector3 enemyForward, Vector3 attackerPosition)
        {
            // 計算はプレイヤーと共通の HitGeometry に集約（HitFromLeft/Right と HitGeometry.FromLeft/Right は同じ値）。
            return HitGeometry.ResolveSide(enemyPosition, enemyForward, attackerPosition);
        }

        public void Dispose()
        {
            _hp.Dispose();
            _state.Dispose();
        }
    }
}

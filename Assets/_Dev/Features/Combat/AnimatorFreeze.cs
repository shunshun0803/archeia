using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 当たった者だけが一瞬止まる「局所ヒットストップ」を受けられる相手（プレイヤー・雑魚・ボス）。
    /// </summary>
    public interface IHitFreezable
    {
        /// <summary>アニメを seconds 秒（実時間）ほぼ止める。重なったら長い方。</summary>
        void Freeze(float seconds);
    }

    /// <summary>
    /// Animator を一瞬止める道具（View が 1 つ持ち、毎フレーム <see cref="Tick"/> を呼ぶ）。
    ///
    /// 【なぜ局所か】以前のヒットストップは Time.timeScale を下げて世界全体を止めていた。群れを斬ると毎回全員が止まってカクつき、
    ///   「誰に当たったか」も伝わりにくかった。AAA のアクションでよく使うのは、斬った側と斬られた側のアニメだけを一瞬止める方法
    ///   （モンハンの肉質ヒットストップ・ゼンゼロの打撃）。周りの雑魚・カメラ・演出は動き続けるので、1 体ずつに重さが出る。
    /// 【止め方】Animator.speed を <see cref="FrozenSpeed"/>（ほぼ 0）に。完全な 0 だと止まった姿勢から戻る時に一瞬跳ぶので少し動かす。
    ///   時間は実時間（スロー演出の間も同じ長さで止まる）。速さを毎フレーム書く View（ボス）は <see cref="SetBaseSpeed"/> で本来の速さを渡す。
    /// </summary>
    public sealed class AnimatorFreeze
    {
        public const float FrozenSpeed = 0.03f;

        /// <summary>
        /// 止まった後、本来の速さへ戻るまでの時間（実時間）。2026-10-21「モンハンを参考に」：モンハンのヒットストップは
        /// ぴたっと止めてすぐ戻すのではなく、刃が肉に食い込んで「ぐっ」と重くなり、そこから振り抜けていく＝止まり＋戻りの粘り。
        /// 戻りは (1-t)² で速さを上げる（最初はゆっくり、最後に一気に）。
        /// </summary>
        public const float RecoverSeconds = 0.08f;

        readonly Animator _animator;
        float _remaining;
        float _recover;     // 戻りの残り（実時間）。0 なら戻りきっている
        float _baseSpeed = 1f;
        bool _frozen;
        bool _hold;

        public AnimatorFreeze(Animator animator) => _animator = animator;

        public bool IsFrozen => _frozen;

        /// <summary>
        /// 氷で凍らされて固まっている間（氷ビルドの凍結。2.5〜4 秒と長い）、アニメを完全に止める。ヒットストップ（一瞬）とは別の旗で、
        /// 解くまでヒットストップの出入りに関係なく 0 のまま。解くと本来の速さ（＋残っているヒットストップ）に戻る。
        /// </summary>
        public void SetHold(bool hold)
        {
            if (_hold == hold) return;
            _hold = hold;
            if (_animator != null) _animator.speed = _baseSpeed * CurrentScale;
        }

        public void Freeze(float seconds)
        {
            if (_animator == null || seconds <= 0f) return;
            _remaining = Mathf.Max(_remaining, seconds);
            _recover = 0f;
            if (!_frozen)
            {
                _frozen = true;
                _animator.speed = _baseSpeed * CurrentScale; // 氷で固まっている最中なら 0 のまま
            }
        }

        /// <summary>本来の再生速度（ボスは技・形態で毎フレーム変わる）。止まっていなければそのまま書く。</summary>
        public void SetBaseSpeed(float speed)
        {
            _baseSpeed = speed;
            if (_animator != null) _animator.speed = speed * CurrentScale;
        }

        /// <summary>今の速さの倍率（止まっている間 FrozenSpeed、戻りの間は FrozenSpeed→1）。</summary>
        float CurrentScale
        {
            get
            {
                if (_hold) return 0f;
                if (_frozen) return FrozenSpeed;
                if (_recover <= 0f) return 1f;
                float u = _recover / RecoverSeconds; // 1→0
                return Mathf.Lerp(FrozenSpeed, 1f, 1f - u * u);
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (_frozen)
            {
                _remaining -= unscaledDeltaTime;
                if (_remaining > 0f) return;
                _frozen = false;
                _remaining = 0f;
                _recover = RecoverSeconds;
            }
            else if (_recover > 0f)
            {
                _recover = Mathf.Max(0f, _recover - unscaledDeltaTime);
            }
            else return;
            if (_animator != null) _animator.speed = _baseSpeed * CurrentScale;
        }
    }
}

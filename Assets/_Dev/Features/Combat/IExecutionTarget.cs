using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// とどめの組み（2026-10-25、研究室の指摘「同じ絵が続く」への答えの 1 つ）を受けられる相手。体幹を崩した隊長・兵長・重装兵（雑魚の Presenter が実装）。
    ///
    /// 【流れ】致命の一撃と同じ入力・同じ探し方（<see cref="IDeathblowTarget"/> を継ぐのはそのため）→ <see cref="CanExecute"/> なら
    /// <see cref="BeginExecution"/>（プレイヤーの正面へ置いて、斬られる側のモーションを始めさせる）→ 途中の斬撃は見た目だけ →
    /// 最後の一撃で <see cref="IHittable.ReceiveHit"/>（<see cref="HitInfo.Deathblow"/> が true）＝必ず倒れる。
    /// </summary>
    public interface IExecutionTarget : IDeathblowTarget
    {
        /// <summary>今とどめの組みに入れるか（体幹を崩して倒れている・よろめいている）。</summary>
        bool CanExecute { get; }

        /// <summary>組みの立ち位置の目安（相手の足元）。プレイヤーがこちらへ向き直るのに使う。</summary>
        Vector3 ExecutionAnchor { get; }

        /// <summary>組みが始まった：position へ移り、forward を向いて斬られる側のモーションを始める。</summary>
        void BeginExecution(Vector3 position, Vector3 forward);
    }

    /// <summary>とどめの組みのカメラへの合図：斬る側・斬られる側の足元、映す長さ(秒、ゲームの時間)。</summary>
    public readonly struct ExecutionShot
    {
        public readonly Vector3 Attacker, Victim;
        public readonly float Seconds;
        public ExecutionShot(Vector3 attacker, Vector3 victim, float seconds) { Attacker = attacker; Victim = victim; Seconds = seconds; }
    }

    /// <summary>決めの一撃のカットへの合図：倒した側（プレイヤー）と倒された側の足元。</summary>
    public readonly struct FinisherCut
    {
        public readonly Vector3 Attacker, Victim;
        public FinisherCut(Vector3 attacker, Vector3 victim) { Attacker = attacker; Victim = victim; }
    }

    /// <summary>仕掛けが動いた時のカットへの合図：見る所・収めたい大きさ(m)・映す長さ(実時間の秒)。</summary>
    public readonly struct ShowcaseShot
    {
        public readonly Vector3 Point;
        public readonly float Radius, Seconds;
        public ShowcaseShot(Vector3 point, float radius, float seconds) { Point = point; Radius = radius; Seconds = seconds; }
    }
}

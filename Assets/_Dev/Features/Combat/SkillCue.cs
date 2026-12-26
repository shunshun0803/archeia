using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>プレイヤーのスキルの一撃に付ける見た目の種類。</summary>
    public enum SkillFxKind
    {
        None,
        Shockwave,   // 地面を叩いた衝撃波（地面に広がる光の輪）
        SlashFan,    // 前方への大きな斬撃の弧（その場で光る）
        SlashWave,   // 飛ぶ斬撃（三日月の光が前へ飛んでいく）
        Spin,        // 回転斬り（自分を中心に光の輪）
        Pillar,      // 光の柱（無双乱舞の発動）
        Finale,      // 無双乱舞の締め（特大の衝撃波＋光の柱）
    }

    /// <summary>
    /// スキルの一撃 1 回分の演出の合図。プレイヤーの Presenter が当たり判定と同じフレームに流し、
    /// 見た目（CombatVfxDirector → SkillFxEmitter）と画面の演出（CombatFxDirector → 揺れ・フラッシュ）が受け取る。
    /// HitInfo・BossCue と同じく、出す側は見た目の中身を知らない。
    /// </summary>
    public readonly struct SkillCue
    {
        public readonly SkillFxKind Kind;
        /// <summary>中心（地面の高さ）。</summary>
        public readonly Vector3 Position;
        /// <summary>向き（水平・正規化）。</summary>
        public readonly Vector3 Direction;
        /// <summary>大きさ（半径 m）。飛ぶ斬撃では幅の半分。</summary>
        public readonly float Radius;
        /// <summary>飛ぶ斬撃の飛距離(m)と速さ(m/s)。</summary>
        public readonly float Distance;
        public readonly float Speed;
        /// <summary>カメラの揺れの強さ（おおよそ揺れ幅 m）。</summary>
        public readonly float Shake;
        /// <summary>無双乱舞の一撃か（演出を一段派手に）。</summary>
        public readonly bool Ultimate;
        public readonly Color? Tint;
        public readonly bool ResonantEcho;

        public SkillCue(SkillFxKind kind, Vector3 position, Vector3 direction, float radius, float distance, float speed, float shake, bool ultimate, Color? tint = null, bool resonantEcho = false)
        {
            Kind = kind;
            Position = position;
            Direction = direction;
            Radius = radius;
            Distance = distance;
            Speed = speed;
            Shake = shake;
            Ultimate = ultimate;
            Tint = tint;
            ResonantEcho = resonantEcho;
        }
    }
}

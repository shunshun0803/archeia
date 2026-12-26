using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>雑魚の節目の種類。</summary>
    public enum EnemyCueKind
    {
        Blocked,          // 盾兵が攻撃を盾で弾いた（弾いた点）
        GuardBroken,      // 盾兵の盾を崩した
        ShotCharge,       // 射手が光弾を溜め始めた（手の位置）
        ShotFired,        // 射手が光弾を放った
        ShotImpact,       // 光弾が当たった・消えた
        CaptainAppeared,  // 隊長（大型）が現れた
        CommanderAppeared,// 拠点兵長が現れた（拠点の中央）
        BaseCaptured,     // 拠点を制圧した（拠点の中央）
        Ambush,           // 待ち伏せが現れた（部隊の中心）
        PatrolSpotted,    // 見回りの部隊に見つかった（部隊の中心）
        AmbushRise,       // 待ち伏せの 1 体が這い出た（浅瀬なら水しぶき。その足元）
        SquadCleared,     // 部隊を倒しきった（部隊の中心）
        DiverSplash,      // 潜り兵が潜った・飛び出した（水面の位置）
        ShellDeflect,     // ボスの殻（カニの正面）に弾かれた（当たった点）。ふつうのヒット演出の代わりに出す
        WeakPointHit,     // 殻のあるボスの弱い所（横・背中・ひっくり返った腹）に入った（当たった点）。ふつうのヒット演出に重ねる
        WallSlam,         // 雑魚が壁・柱に叩きつけられた（ぶつかった所）。土ぼこりの粒・光芒・重い音・小さな揺れ
        PartBroken,       // ボスの部位（尾・発射台・大爪）を壊した（壊れた所）。大きな光芒・火花・崩れる音・知らせ
    }

    /// <summary>
    /// 雑魚の節目 1 回分。群れの Presenter（GruntHordePresenter）が <see cref="CombatEventHub.PublishEnemyCue"/> で流し、
    /// 音（AudioDirector）・火花（CombatVfxDirector）・知らせ（GameFlowPresenter）が受け取る。BossCue と同じ疎結合の形。
    /// </summary>
    public readonly struct EnemyCue
    {
        public readonly EnemyCueKind Kind;
        public readonly Vector3 Position;

        public EnemyCue(EnemyCueKind kind, Vector3 position)
        {
            Kind = kind;
            Position = position;
        }
    }
}

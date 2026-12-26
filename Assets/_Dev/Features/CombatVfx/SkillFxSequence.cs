using System;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>シーケンスの 1 手が何を出すか。</summary>
    public enum SkillFxStepKind
    {
        Prefab,       // 素材パックのプレハブ（PrefabFxPool.SpawnCustom）
        GroundDecal,  // 地面のひび割れ・焦げ（GroundMarkEmitter）＋砂煙・破片
        FlashLight,   // 一瞬の点光源（周りの地面・敵を照らす）
        Embers,       // 漂う熾火（ImpactLayersEmitter）
        Smoke,        // 煙・砂ぼこり（ImpactLayersEmitter）
        Sparks,       // 飛び散る火花（ImpactLayersEmitter）
        Pillar,       // 細い光の柱（SkillFxEmitter.PlaySmallPillar。素材パックに柱が無いので控えめな手続き版を使う）：Scale=幅 / Height=高さ / Life=秒
        Distortion,   // 空気のゆがみの輪（ImpactLayersEmitter.Distortion）：Scale=大きさ / Amount=強さ
        GroundRing,   // 地を這う輪（ImpactLayersEmitter.GroundRing）：Scale=半径(m) / Amount=広がる速さ(m/秒) / Tint=色。12-07 Cartoon FX の青い波の置き換え
    }

    /// <summary>出す場所の基準。</summary>
    public enum SkillFxAnchor
    {
        Character,    // キャラの足元（向きの基準＝キャラの正面）
        Blade,        // 刃先（オフセットはキャラの向きで回す）
    }

    /// <summary>
    /// 技の演出の 1 手。時刻は「スキルのクリップの進捗(normalizedTime)」で指定する＝再生速度を変えても技の形に合う。
    /// </summary>
    [Serializable]
    public struct SkillFxStep
    {
        [Tooltip("メモ（Inspector で見分ける用）")] public string Label;
        public SkillFxStepKind Kind;
        [Tooltip("出す時刻＝スキルのクリップの進捗 0..1")] public float Time;
        public SkillFxAnchor Anchor;
        [Tooltip("キャラの向きで回した相対位置（x=右 / y=上 / z=前, m）")] public Vector3 Offset;
        [Tooltip("Prefab：置く向きの補正（Euler）。基準は「キャラの正面を向く」")] public Vector3 Euler;
        [Tooltip("Prefab：大きさの倍率 / GroundDecal：半径(m) / FlashLight・Embers・Smoke：大きさ")] public float Scale;
        [Tooltip("Prefab：RGB の乗算（1 未満で暗く＝白飛び防止。青寄りにすれば素材の色を青へ寄せる）/ それ以外：HDR の光の色")] public Color Tint;
        [Tooltip("Prefab を出す素材")] public GameObject Prefab;
        [Tooltip("Pillar：高さ(m)")] public float Height;
        [Tooltip("Pillar：寿命(秒)")] public float Life;
        [Tooltip("Embers・Smoke・Sparks の粒数 / GroundDecal の破片の量（0 で破片なし）/ FlashLight の秒数")] public float Amount;
    }

    /// <summary>
    /// 技 1 つ分の演出の台本（データ駆動）。CombatVfxDirector がスキルの開始で読み、SkillFxSequencePlayer が進捗に合わせて 1 手ずつ出す。
    ///
    /// 【なぜデータにするか】「溜め→叩きつけ→余韻→追い斬り」のタイミング・素材・色の調整を、コードを触らず Inspector で回せる。
    /// 従来は SkillCue（当たり判定と同じフレームに 1 回）の種類ごとに手続き的な形（輪・三日月・柱）を出していたが、
    /// 幾何学的で単調（「手作り感」）だった。こちらは素材パックのアートを時系列で重ねる。
    ///
    /// 【置き場所】Resources/SkillFxSequences/ に置くとシーンへの配線なしで全章に効く（Director が Resources.LoadAll で読む）。
    /// </summary>
    /// <summary>台本の時刻の単位。</summary>
    public enum SkillFxTimebase
    {
        Progress, // スキルのクリップの進捗 0..1（スキル・派生攻撃・無双乱舞）
        Seconds,  // 開始からの実時間（秒）。クリップを持たない演出（急降下斬りの着地）
    }

    [CreateAssetMenu(menuName = "Tinker/VFX/Skill Fx Sequence", fileName = "SkillFxSequence")]
    public sealed class SkillFxSequence : ScriptableObject
    {
        /// <summary>急降下斬り（ダイブスラッシュ）の着地の台本の番号。SkillIndex が 0 のまま着地の合図で出す。</summary>
        public const int PlungeIndex = 100;
        /// <summary>通常コンボの薙ぎ払いの弧の台本の番号。最初の 1 手の Prefab を、弧の傾きに合わせて出す。</summary>
        public const int SwingArcIndex = 101;
        /// <summary>当たりの刃の筋（CombatVfxConfig.HitStyle＝HovlMark の時。最初の 1 手の Prefab・Tint・Scale を使う）。2026-12-06 ユーザー採用 H2。</summary>
        public const int HitMarkIndex = 102;

        [Tooltip("対象のスキル番号（PlayerModel.SkillIndex。1〜3=スキル、4=ブレイズストーム、11〜15=派生攻撃 C1〜C5、100=急降下の着地、101=通常の弧）")] public int SkillIndex = 1;
        [Tooltip("Steps の Time の単位。Progress＝クリップの進捗 / Seconds＝秒")] public SkillFxTimebase Timebase = SkillFxTimebase.Progress;
        [Tooltip("ON の間は、このスキルの従来の手続き的な演出（輪・三日月・紋様・薙ぎ払いの弧）を出さない")] public bool ReplaceProcedural = true;
        public SkillFxStep[] Steps = Array.Empty<SkillFxStep>();
    }
}

using System;
using UnityEngine;

namespace TinkerTinker.Boss
{
    public enum BossFxEvent { Slash, GroundImpact, Roar, PhaseShift, Knockdown, Defeated, Telegraph, Glint, Breath, BreathImpact, ShotImpact, Geyser }

    /// <summary>
    /// 台本の 1 手が何を出すか（2026-12-06 追加）。
    /// 以前は素材パックのプレハブ（主に Cartoon FX）だけだった。「Cartoon FX はあまり使わない」方針で、
    /// 自作の部品（ひび割れの跡・空気のゆがみ・地面を這う輪・煙・火花・熾火）も台本から出せるようにした。
    /// 既存のアセットは Kind が 0（Prefab）のまま読まれるので、今までどおり動く。
    /// </summary>
    public enum BossFxStepKind
    {
        Prefab,      // 素材パックのプレハブ（Hovl の斬撃など）
        GroundCrack, // 地面のひび割れ・焦げ跡（GroundMarkEmitter）：Scale＝半径の倍率 / Amount＝砂煙・破片の量
        Distortion,  // 空気のゆがみの輪：Scale＝直径の倍率 / Amount＝強さ（0.02〜0.04）
        GroundRing,  // 地面を這う暗い衝撃の輪（煙）：Scale＝半径の倍率 / Amount＝広がる速さ(m/s) / Tint＝煙の色
        Smoke,       // 煙のかたまり：Scale＝粒の大きさ / Amount＝粒の数 / Tint＝色
        Sparks,      // 飛び散る火花：Amount＝本数 / Tint＝HDR の色
        Embers,      // 漂う熾火（残光）：Scale＝広がり(m) / Amount＝粒の数 / Tint＝HDR の色
    }

    /// <summary>合図に合わせて再生する素材・色・向きの台本。判定や AI の値は持たない。</summary>
    public sealed class BossFxSequence : ScriptableObject
    {
        [Serializable]
        public struct Step
        {
            public BossFxEvent Event;
            [Tooltip("何を出すか。0＝Prefab（今までの台本はすべてこれ）")]
            public BossFxStepKind Kind;
            public GameObject Prefab;
            [ColorUsage(true, true)] public Color Tint;
            public Vector3 Offset;
            public Vector3 Euler;
            public float Scale;
            [Tooltip("自作の部品の量（意味は Kind ごと。BossFxStepKind のコメント）")]
            public float Amount;
        }

        [Tooltip("地面のひび（GroundCrack）の光の色（HDR）。a＝0 ならマテリアルの溶岩の赤橙のまま。" +
                 "2026-12-07：どのボスでも溶岩のひびだったので、ボスの色に染められるようにした")]
        [ColorUsage(true, true)] public Color CrackGlow = new Color(0f, 0f, 0f, 0f);

        public Step[] Steps = Array.Empty<Step>();
    }
}

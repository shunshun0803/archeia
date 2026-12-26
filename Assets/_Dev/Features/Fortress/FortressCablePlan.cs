using System;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 電線（滑空の経路）の計画データ（ScriptableObject）。②で滑空を実装する時はこの表を読む。
    /// 組（from→to）は「高い先端 → 低い先端」。長さ・落差は組み立て時に測って記録してある。
    /// </summary>
    [CreateAssetMenu(menuName = "Tinker/Fortress/Cable Plan", fileName = "FortressCablePlan")]
    public sealed class FortressCablePlan : ScriptableObject
    {
        [Serializable]
        public struct Cable
        {
            public string Id;
            public string FromRod;
            public string ToRod;
            public Vector3 From;
            public Vector3 To;
            [Tooltip("水平の長さ(m)")] public float HorizontalLength;
            [Tooltip("先端どうしの落差(m)＝正で下り")] public float Drop;
            [TextArea] public string Note;
        }

        public Cable[] Cables = Array.Empty<Cable>();
    }
}

using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 第 6 章の仕掛け全体の参照の束（シーンの VolcanoMechanisms に付け、PlayerControllerScope の _volcano に入れる）。
    /// 組み立てツール（VolcanoMechanismBuilder）が登録する。決まりの数値は VolcanoLogic.cs（VolcanoTuning）。
    /// </summary>
    public sealed class VolcanoConfig : MonoBehaviour
    {
        [Tooltip("炉の火の祭壇（層 1..3 の順）")]
        public VolcanoAltar[] Altars = System.Array.Empty<VolcanoAltar>();
        [Tooltip("各層の下への扉（Altars と同じ順）")]
        public VolcanoDoor[] Doors = System.Array.Empty<VolcanoDoor>();
        [Tooltip("炉の鼓動で上下する溶岩だまり")]
        public VolcanoLavaPool[] Pools = System.Array.Empty<VolcanoLavaPool>();
        [Tooltip("炉心の祭壇（最後の目的地）")]
        public Transform CoreAltar;
        public float CoreRadius = 24f;
        [Tooltip("溶岩の湖の水面の高さ（足がここ以下＝落ちた）")]
        public float LakeLevel = 0f;
        [Tooltip("湖の発光用。水位や接触判定には使わない")]
        public Renderer LakeVisual;
    }
}

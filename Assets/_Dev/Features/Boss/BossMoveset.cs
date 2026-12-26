using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスの技一覧（ScriptableObject）。アセットとして `_Dev` に置き、コミットする（ボスの調整データ）。
    /// </summary>
    [CreateAssetMenu(menuName = "Tinker/Boss Moveset", fileName = "BossMoveset")]
    public sealed class BossMoveset : ScriptableObject
    {
        [Tooltip("技の一覧。上から順に番号が付く")]
        public List<BossAttackDefinition> Attacks = new();
    }
}

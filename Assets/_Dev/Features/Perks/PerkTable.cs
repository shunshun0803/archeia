using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    // ScriptableObject は「クラス名＝ファイル名」でないとアセットがスクリプトを見つけられない（BossMoveset と同じ落とし穴）ので、独立したファイルに置く。
    /// <summary>強化の一覧（ScriptableObject）。メニュー Tinker/Perks/Build Perk Table が Docs/Perks.md から作る。</summary>
    public sealed class PerkTable : ScriptableObject
    {
        public const string ResourcePath = "Perks/PerkTable";

        public List<PerkDefinition> Perks = new();

        public PerkDefinition Find(int id)
        {
            foreach (var p in Perks) if (p != null && p.Id == id) return p;
            return null;
        }

        /// <summary>Resources から読む（無ければ null）。</summary>
        public static PerkTable Load() => Resources.Load<PerkTable>(ResourcePath);
    }
}

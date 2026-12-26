using UnityEngine;

namespace TinkerTinker.Field
{
    /// <summary>壊せるフィールドオブジェクトの種類。</summary>
    public enum BreakableKind
    {
        Urn,          // 古代の素焼き壺
        Crate,        // 鉄帯付きの木箱
        EmberCrystal, // 灯片の結晶塊（光るご褒美オブジェクト）
    }

    /// <summary>
    /// 壊せるオブジェクトの報酬・破片数の純粋ルール（EditMode テスト可能）。
    /// 道中のスカスカ感を埋め、通りすがりに一振りで砕く楽しさと小報酬（灯片＝経験値＋微量回復）を提供する。
    /// </summary>
    public static class BreakablePropRules
    {
        /// <summary>壊したときに手に入る灯片（＝経験値にもそのまま加算）。</summary>
        public static int Embers(BreakableKind kind) => kind switch
        {
            BreakableKind.Urn => 2,
            BreakableKind.Crate => 3,
            BreakableKind.EmberCrystal => 6,
            _ => 2,
        };

        /// <summary>壊したときの微量 HP 回復量（道中の消耗を少し和らげるご褒美）。</summary>
        public static float HealAmount(BreakableKind kind) => kind switch
        {
            BreakableKind.Urn => 0f,
            BreakableKind.Crate => 4f,
            BreakableKind.EmberCrystal => 8f,
            _ => 0f,
        };

        /// <summary>飛び散る破片の個数。</summary>
        public static int DebrisCount(BreakableKind kind) => kind switch
        {
            BreakableKind.Urn => 7,
            BreakableKind.Crate => 8,
            BreakableKind.EmberCrystal => 10,
            _ => 7,
        };

        /// <summary>破片の基本色（見た目の一致と視認性）。</summary>
        public static Color DebrisColor(BreakableKind kind) => kind switch
        {
            BreakableKind.Urn => new Color(0.68f, 0.42f, 0.28f, 1f),
            BreakableKind.Crate => new Color(0.52f, 0.36f, 0.22f, 1f),
            BreakableKind.EmberCrystal => new Color(1.0f, 0.72f, 0.25f, 1f),
            _ => new Color(0.6f, 0.5f, 0.4f, 1f),
        };
    }
}

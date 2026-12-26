using System;
using System.Collections.Generic;

namespace TinkerTinker.Perks
{
    /// <summary>系統の集まり具合の段階。0〜1 枚＝なし、2〜3 枚＝共鳴（剣閃などの色が変わる）、4 枚以上＝極み（体の周りに光が出る）。</summary>
    public enum ResonanceTier
    {
        None = 0,
        Resonance = 1,
        Mastery = 2,
    }

    /// <summary>
    /// 今持っているカードを系統ごとに数えた結果（不変）。見た目（BuildVisuals）・HUD・一時停止の画面がこれを見る。
    /// 数え方：1 枚のカードは段階が 2 でも 1 枚（Docs/Perks.md「同じ系統を 2 枚持つと共鳴」）。特殊攻撃のカードも 1 枚。
    /// 一番多い系統（Dominant）は共通（Common）を除いた 5 ビルドから選ぶ。同数なら「最後に選んだ」系統。
    /// </summary>
    public sealed class BuildState : IEquatable<BuildState>
    {
        readonly int[] _counts = new int[PerkFamilies.Count];

        public bool HasDominant { get; }
        public PerkFamily Dominant { get; }
        public ResonanceTier Tier { get; }

        public BuildState(int[] counts, bool hasDominant, PerkFamily dominant, ResonanceTier tier)
        {
            for (int i = 0; i < _counts.Length && i < counts.Length; i++) _counts[i] = counts[i];
            HasDominant = hasDominant; Dominant = dominant; Tier = tier;
        }

        public static readonly BuildState Empty = new BuildState(new int[PerkFamilies.Count], false, PerkFamily.Common, ResonanceTier.None);

        public int Count(PerkFamily f) => _counts[(int)f];

        /// <summary>この系統の段階（その系統だけを見た段階。見た目は Dominant の系統だけが使う）。</summary>
        public ResonanceTier TierOf(PerkFamily f) => BuildStates.TierOf(Count(f));

        public bool Equals(BuildState other)
        {
            if (other == null || HasDominant != other.HasDominant || Dominant != other.Dominant || Tier != other.Tier) return false;
            for (int i = 0; i < _counts.Length; i++) if (_counts[i] != other._counts[i]) return false;
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as BuildState);
        public override int GetHashCode() => (HasDominant ? 1 : 0) * 31 + (int)Dominant * 7 + (int)Tier;
    }

    /// <summary>系統の数え方（純粋関数・テスト `PerkBuildTests`）。</summary>
    public static class BuildStates
    {
        public const int ResonanceCount = 2;
        public const int MasteryCount = 4;

        public static ResonanceTier TierOf(int count) =>
            count >= MasteryCount ? ResonanceTier.Mastery : count >= ResonanceCount ? ResonanceTier.Resonance : ResonanceTier.None;

        /// <summary>
        /// 持っているカードの系統（1 枚 1 回）と、選んだ順の系統の履歴（段階を上げた選択も 1 回と数える。同数の決着に使う）から計算する。
        /// </summary>
        public static BuildState Compute(IEnumerable<PerkFamily> ownedCards, IReadOnlyList<PerkFamily> pickHistory,
                                         bool usesPurifySet = false)
        {
            var counts = new int[PerkFamilies.Count];
            if (ownedCards != null) foreach (var f in ownedCards) counts[(int)f]++;
            // 初期の組による 1 枚分は所持や選択履歴に保存しない。
            if (usesPurifySet) counts[(int)PerkFamily.Purify]++;
            int best = 0;
            foreach (var f in PerkFamilies.Builds) best = Math.Max(best, counts[(int)f]);
            if (best <= 0) return new BuildState(counts, false, PerkFamily.Common, ResonanceTier.None);

            // 最多の系統が複数なら、履歴の中で一番最後に出てくる系統。
            PerkFamily dominant = PerkFamily.Common;
            int latest = int.MinValue;
            foreach (var f in PerkFamilies.Builds)
            {
                if (counts[(int)f] != best) continue;
                int idx = -1;
                if (pickHistory != null)
                    for (int i = pickHistory.Count - 1; i >= 0; i--) if (pickHistory[i] == f) { idx = i; break; }
                if (dominant == PerkFamily.Common || idx > latest) { dominant = f; latest = idx; }
            }
            return new BuildState(counts, true, dominant, TierOf(best));
        }
    }
}

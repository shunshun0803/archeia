using System;
using System.Collections.Generic;

namespace TinkerTinker.Perks
{
    /// <summary>選べる機会の種類。</summary>
    public enum PickKind
    {
        Level = 0,  // レベルが上がった（3 枚）
        Rare = 1,   // 機騎士・ボスを倒した（3 枚。必ず 1 枚は今一番多い系統から）
        MusouCaptain = 3, // 強い隊長の報酬。段階を上げられる候補を優先する。
        Chest = 2,  // 宝箱（2 枚）
    }

    /// <summary>
    /// カードを引く抽選（純粋 C#）。乱数は呼び出し側から渡す（テストで固定できる）。Docs/Perks.md §5。
    ///
    /// 【3 枚の出し方】
    ///  ・1 枚目：今一番多い系統（Dominant）から。まだ系統が無ければ空き＝あとで埋める。
    ///  ・2 枚目：まだ 1 枚も持っていないビルドから（乗り換えのきっかけ）。
    ///  ・3 枚目：自由。
    ///  ・どの枠も、出せるカードが無ければ「残り全部」から埋める。
    ///  ・機騎士・ボスの 3 枚：1 枚目だけ今の系統、残り 2 枚は自由（ビルドを伸ばす手応えを確実に出す）。
    ///  ・宝箱の 2 枚：1・2 枚目の決まりだけ。
    ///  ・最初の 1 回（その章で何も選んでいない・レベルの機会）：別々の系統から 3 枚、うち 1 枚は必ず特殊攻撃のカード。
    /// 【出ないカード】効果が未実装・最大の段階に達した・持っている特殊攻撃のカード。
    /// 【特殊攻撃のカードの重み】まだ特殊攻撃を 1 枚も選んでいない間は <see cref="SetBoostWeight"/> 倍出やすい。
    /// 【選び直し】今出ているカード（avoid）を避けて引き直す。足りなければ同じ物も許す。
    /// </summary>
    public static class PerkDraw
    {
        /// <summary>特殊攻撃のカードを選んでいない間の、特殊攻撃のカードの出やすさ（他のカードは 1）。</summary>
        public const float SetBoostWeight = 3f;

        public static List<PerkDefinition> Draw(IReadOnlyList<PerkDefinition> all, Func<int, int> ownedLevel, PickKind kind, bool firstPick,
                                                Random rng, int count = 3, ICollection<int> avoid = null,
                                                BuildState build = null, bool hasSpecialSet = false)
        {
            var result = new List<PerkDefinition>(count);
            if (count <= 0 || all == null) return result;
            build ??= BuildState.Empty;

            var pool = Candidates(all, ownedLevel, avoid);
            if (kind == PickKind.MusouCaptain)
            {
                var upgrades = pool.FindAll(p => ownedLevel(p.Id) > 0);
                if (upgrades.Count > 0) Take(result, pool, WeightedPick(upgrades, rng, hasSpecialSet));
                kind = PickKind.Rare;
            }
            DrawInto(result, pool, kind, firstPick, rng, count, build, hasSpecialSet);

            // 避けたせいで足りない時は、避けた物も含めて埋め直す（出せるカードが少ない終盤の保険）。
            if (result.Count < count && avoid != null && avoid.Count > 0)
            {
                var again = Candidates(all, ownedLevel, null);
                again.RemoveAll(p => result.Contains(p));
                FillFree(result, again, count, rng, hasSpecialSet);
            }
            return result;
        }

        static void DrawInto(List<PerkDefinition> result, List<PerkDefinition> pool, PickKind kind, bool firstPick, Random rng, int count,
                             BuildState build, bool hasSpecialSet)
        {
            if (firstPick && kind == PickKind.Level)
            {
                // 特殊攻撃のカードを 1 枚、そのあと別々の系統から。
                var sets = pool.FindAll(p => p.IsSpecialSet);
                if (sets.Count > 0) Take(result, pool, WeightedPick(sets, rng, hasSpecialSet));
                var used = new HashSet<PerkFamily>();
                foreach (var r in result) used.Add(r.Family);
                while (result.Count < count)
                {
                    var fresh = pool.FindAll(p => !used.Contains(p.Family));
                    if (fresh.Count == 0) break;
                    var pick = WeightedPick(fresh, rng, false);
                    used.Add(pick.Family);
                    Take(result, pool, pick);
                }
                FillFree(result, pool, count, rng, hasSpecialSet);
                return;
            }

            // 1 枚目：今一番多い系統から。
            if (result.Count < count && build.HasDominant)
            {
                var inDominant = pool.FindAll(p => p.Family == build.Dominant);
                if (inDominant.Count > 0) Take(result, pool, WeightedPick(inDominant, rng, hasSpecialSet));
            }
            // 2 枚目：まだ持っていない系統から（ボスの 3 枚では使わない）。
            if (kind != PickKind.Rare && result.Count < count)
            {
                var unowned = pool.FindAll(p => PerkFamilies.IsBuild(p.Family) && build.Count(p.Family) == 0);
                if (unowned.Count > 0) Take(result, pool, WeightedPick(unowned, rng, hasSpecialSet));
            }
            // 残りは自由（宝箱は 2 枚なので、ここで足りなければ埋まる）。
            FillFree(result, pool, count, rng, hasSpecialSet);
        }

        static List<PerkDefinition> Candidates(IReadOnlyList<PerkDefinition> all, Func<int, int> ownedLevel, ICollection<int> avoid)
        {
            var list = new List<PerkDefinition>();
            foreach (var p in all)
            {
                if (p == null || !p.Implemented || p.IsGold) continue; // 金の祝福はふつうの抽選に入らない（PerkModel が別に引く）
                if (ownedLevel(p.Id) >= p.MaxLevel) continue; // 最大・持っている特殊攻撃のカードはもう出ない
                if (avoid != null && avoid.Contains(p.Id)) continue;
                list.Add(p);
            }
            return list;
        }

        static void Take(List<PerkDefinition> result, List<PerkDefinition> pool, PerkDefinition pick)
        {
            result.Add(pick);
            pool.Remove(pick);
        }

        static void FillFree(List<PerkDefinition> result, List<PerkDefinition> pool, int count, Random rng, bool hasSpecialSet)
        {
            pool.RemoveAll(p => result.Contains(p));
            while (result.Count < count && pool.Count > 0) Take(result, pool, WeightedPick(pool, rng, hasSpecialSet));
        }

        /// <summary>重み付きで 1 枚選ぶ（特殊攻撃のカードは、まだ特殊攻撃を選んでいない間 SetBoostWeight 倍）。</summary>
        static PerkDefinition WeightedPick(List<PerkDefinition> list, Random rng, bool hasSpecialSet)
        {
            float total = 0f;
            foreach (var p in list) total += Weight(p, hasSpecialSet);
            double r = rng.NextDouble() * total;
            foreach (var p in list)
            {
                r -= Weight(p, hasSpecialSet);
                if (r < 0) return p;
            }
            return list[list.Count - 1];
        }

        /// <summary>共通祝福の自由枠での出やすさ倍率（ビルドカードに埋もれず共通も程よく並ぶように 2.2 倍）。</summary>
        public const float CommonBoostWeight = 2.2f;

        static float Weight(PerkDefinition p, bool hasSpecialSet)
        {
            if (p.IsSpecialSet && !hasSpecialSet) return SetBoostWeight;
            if (p.Family == PerkFamily.Common) return CommonBoostWeight;
            return 1f;
        }
    }
}

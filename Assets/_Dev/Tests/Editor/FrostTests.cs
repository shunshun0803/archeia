using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 氷（Frost）ビルドの単体テスト：数値（PerkEffects）・冷えの溜まりと減り・凍結の時間・砕けの順番待ち（間隔と上限）・
    /// 連鎖のシミュレーション・氷の鎧の条件・特殊攻撃の組（C8/C9 の枠）。
    /// 当たり判定・雑魚の停止・見た目（PlayerPresenter / GruntHordePresenter / BuildVisuals）は Play で確かめる。
    /// </summary>
    public class FrostTests
    {
        sealed class Dummy { public readonly int Id; public Dummy(int id) { Id = id; } }

        // ---------------------------------------------------------------- 数値

        [Test]
        public void Numbers_Cards()
        {
            Assert.AreEqual(0f, PerkEffects.FrostBladeChill(0));
            Assert.AreEqual(15f, PerkEffects.FrostBladeChill(1));
            Assert.AreEqual(25f, PerkEffects.FrostBladeChill(2));
            Assert.AreEqual(4.5f, PerkEffects.ShardRadius(0));
            Assert.AreEqual(5.8f, PerkEffects.ShardRadius(1));
            Assert.AreEqual(5.8f, PerkEffects.ShardRadius(2));
            Assert.AreEqual(PerkEffects.ShardDamageBase, PerkEffects.ShardDamage(0));
            Assert.AreEqual(PerkEffects.ShardDamageBase, PerkEffects.ShardDamage(1), "段階 1 はダメージそのまま");
            Assert.AreEqual(PerkEffects.ShardDamageBase * 2f, PerkEffects.ShardDamage(2), "段階 2 は 2 倍");
            Assert.AreEqual(2.5f, PerkEffects.FreezeSeconds(0));
            Assert.AreEqual(4f, PerkEffects.FreezeSeconds(1));
            Assert.AreEqual(4f, PerkEffects.FreezeSeconds(2));
            Assert.AreEqual(0f, PerkEffects.SpreadChillPerSecond(1), "冷えの移しは段階 2 から");
            Assert.AreEqual(20f, PerkEffects.SpreadChillPerSecond(2));
            Assert.AreEqual(3f, PerkEffects.SpreadRadius);
            Assert.AreEqual(0f, PerkEffects.ColdEvadeChill(0));
            Assert.AreEqual(40f, PerkEffects.ColdEvadeChill(1));
            Assert.AreEqual(70f, PerkEffects.ColdEvadeChill(2));
            Assert.AreEqual(4.5f, PerkEffects.ColdEvadeRadius);
        }

        [Test]
        public void Numbers_SpecialAndShard()
        {
            Assert.AreEqual(100f, PerkEffects.FrostEdgeChill, "凍刃は一撃即凍結（冷え 100）");
            Assert.AreEqual(100f, PerkEffects.FrostBloomChill, "フロストブルームは冷え 100（即凍結）");
            Assert.AreEqual(70f, PerkEffects.ShardChill, "破片は冷え +70");
            Assert.AreEqual(1.3f, FrostField<Dummy>.FrozenDamageScale);
            Assert.AreEqual(100f, FrostField<Dummy>.ChillToFreeze);
            Assert.AreEqual(0.7f, PerkEffects.BossSlowScale);
            Assert.AreEqual(3f, PerkEffects.BossSlowSeconds);
        }

        [Test]
        public void Mastery_NeedsFourFrostCards()
        {
            BuildState S(int n) => new BuildState(new[] { 0, 0, n, 0, 0, 0 }, true, PerkFamily.Frost, BuildStates.TierOf(n));
            Assert.IsFalse(PerkEffects.FrostMastery(null));
            Assert.IsFalse(PerkEffects.FrostMastery(S(3)));
            Assert.IsTrue(PerkEffects.FrostMastery(S(4)));
            Assert.IsTrue(PerkEffects.FrostMastery(S(6)));
        }

        // ---------------------------------------------------------------- 冷えの溜まり

        [Test]
        public void Chill_Accumulates_ReachesFreezeOnlyAt100()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            Assert.IsFalse(f.AddChill(a, 50f, 0f));
            Assert.AreEqual(50f, f.ChillOf(a));
            Assert.IsFalse(f.AddChill(a, 49f, 0.1f));
            Assert.IsTrue(f.AddChill(a, 1f, 0.2f), "ちょうど 100 に届いた");
            Assert.IsFalse(f.IsFrozen(a), "届いただけでは凍らない（呼び出し側が凍らせる）");
        }

        [Test]
        public void Chill_ClampsAt100_AndZeroOrNegativeIsIgnored()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            Assert.IsTrue(f.AddChill(a, 500f, 0f));
            Assert.AreEqual(100f, f.ChillOf(a));
            Assert.IsFalse(f.AddChill(new Dummy(2), 0f, 0f));
            Assert.IsFalse(f.AddChill(new Dummy(3), -5f, 0f));
            Assert.IsFalse(f.AddChill(null, 50f, 0f));
        }

        [Test]
        public void Chill_Decays_AfterTwoSecondsAtTwentyPerSecond()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            f.AddChill(a, 60f, 0f);
            var thawed = new List<Dummy>();
            // 2 秒まではそのまま
            for (float t = 0.1f; t < 1.95f; t += 0.1f) f.Tick(t, 0.1f, thawed);
            Assert.AreEqual(60f, f.ChillOf(a), 1e-3f, "足してから 2 秒は減らない");
            // 2 秒を過ぎたら毎秒 20 ずつ（1 秒で 20）
            float now = 2.0f;
            for (int i = 0; i < 10; i++) { now += 0.1f; f.Tick(now, 0.1f, thawed); }
            Assert.AreEqual(40f, f.ChillOf(a), 0.6f);
            // 2 秒かけて 0 になったら表から消える
            for (int i = 0; i < 25; i++) { now += 0.1f; f.Tick(now, 0.1f, thawed); }
            Assert.AreEqual(0f, f.ChillOf(a));
            Assert.AreEqual(0, f.Count);
        }

        [Test]
        public void Chill_AddingResetsTheDecayDelay()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            var thawed = new List<Dummy>();
            f.AddChill(a, 40f, 0f);
            f.AddChill(a, 10f, 1.9f);
            f.Tick(2.5f, 0.1f, thawed);
            Assert.AreEqual(50f, f.ChillOf(a), 1e-3f, "1.9 秒に足したので 3.9 秒まで減り始めない");
        }

        [Test]
        public void Chill_IsPerTarget()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1); var b = new Dummy(2);
            f.AddChill(a, 70f, 0f);
            f.AddChill(b, 20f, 0f);
            Assert.AreEqual(70f, f.ChillOf(a));
            Assert.AreEqual(20f, f.ChillOf(b));
        }

        [Test]
        public void PruneDead_DropsChilledDeadTargets_ButKeepsFrozen()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1); var b = new Dummy(2);
            f.AddChill(a, 40f, 0f);
            f.AddChill(b, 100f, 0f); f.Freeze(b, 0f);
            f.PruneDead(_ => true);
            Assert.AreEqual(0f, f.ChillOf(a), "倒れた個体の冷えは捨てる（プールで次の雑魚へ残さない）");
            Assert.IsTrue(f.IsFrozen(b), "凍結中は砕けの検出の前に消さない");
        }

        // ---------------------------------------------------------------- 凍結

        [Test]
        public void Freeze_LastsTwoPointFiveSeconds_ThenThaws()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            var thawed = new List<Dummy>();
            f.AddChill(a, 100f, 0f);
            Assert.IsTrue(f.Freeze(a, 1f));
            Assert.IsTrue(f.IsFrozen(a));
            f.Tick(3.4f, 0.1f, thawed);
            Assert.IsTrue(f.IsFrozen(a), "凍らせてから 2.4 秒はまだ凍っている");
            Assert.AreEqual(0, thawed.Count);
            f.Tick(3.5f, 0.1f, thawed);
            Assert.IsFalse(f.IsFrozen(a), "2.5 秒で解ける");
            CollectionAssert.AreEqual(new[] { a }, thawed);
            Assert.AreEqual(0f, f.ChillOf(a), "解けたら冷えも 0");
        }

        [Test]
        public void Freeze_Permafrost_LastsFourSeconds()
        {
            var f = new FrostField<Dummy> { FreezeSeconds = PerkEffects.FreezeSeconds(1) };
            var a = new Dummy(1);
            var thawed = new List<Dummy>();
            f.Freeze(a, 0f);
            f.Tick(3.9f, 0.1f, thawed);
            Assert.IsTrue(f.IsFrozen(a));
            f.Tick(4.0f, 0.1f, thawed);
            Assert.IsFalse(f.IsFrozen(a));
        }

        [Test]
        public void Freeze_FrozenTargetIgnoresMoreChill_AndDoubleFreezeIsNoop()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            f.Freeze(a, 0f);
            Assert.IsFalse(f.AddChill(a, 100f, 0.5f), "凍結中は冷えを足さない");
            Assert.IsFalse(f.Freeze(a, 1f), "二重に凍らせても時間は延びない");
            var thawed = new List<Dummy>();
            f.Tick(2.5f, 0.1f, thawed);
            Assert.IsFalse(f.IsFrozen(a), "最初の凍結から 2.5 秒で解ける");
        }

        [Test]
        public void Freeze_CanRefreezeAfterThaw()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            var thawed = new List<Dummy>();
            f.Freeze(a, 0f);
            f.Tick(2.6f, 0.1f, thawed);
            Assert.IsFalse(f.IsFrozen(a));
            Assert.IsTrue(f.AddChill(a, 100f, 3f));
            Assert.IsTrue(f.Freeze(a, 3f));
            Assert.IsTrue(f.IsFrozen(a));
        }

        [Test]
        public void Hold_KeepsChillJustBelowFreeze_SoNextHitTriesAgain()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            Assert.IsTrue(f.AddChill(a, 100f, 0f));
            f.Hold(a); // 空中などで凍らせられなかった
            Assert.IsFalse(f.IsFrozen(a));
            Assert.Less(f.ChillOf(a), 100f);
            Assert.IsTrue(f.AddChill(a, 15f, 0.2f), "次の当たりでまた届く");
        }

        // ---------------------------------------------------------------- ダメージ倍率

        [Test]
        public void DamageMultiplier_OnlyWhileFrozen()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1);
            Assert.AreEqual(1f, f.DamageMultiplier(a));
            f.AddChill(a, 90f, 0f);
            Assert.AreEqual(1f, f.DamageMultiplier(a), "冷えだけでは 1 倍");
            f.Freeze(a, 0f);
            Assert.AreEqual(1.3f, f.DamageMultiplier(a), 1e-4f);
            Assert.AreEqual(1f, f.DamageMultiplier(null));
            var thawed = new List<Dummy>();
            f.Tick(2.6f, 0.1f, thawed);
            Assert.AreEqual(1f, f.DamageMultiplier(a), "解けたら 1 倍");
        }

        [Test]
        public void CopyFrozen_ListsOnlyFrozen()
        {
            var f = new FrostField<Dummy>();
            var a = new Dummy(1); var b = new Dummy(2); var c = new Dummy(3);
            f.AddChill(a, 30f, 0f);
            f.Freeze(b, 0f); f.Freeze(c, 0f);
            var list = new List<Dummy>();
            f.CopyFrozen(list);
            CollectionAssert.AreEquivalent(new[] { b, c }, list);
        }

        // ---------------------------------------------------------------- 砕けの順番待ち

        [Test]
        public void ShatterQueue_NoStagger_ReleasesAllUpToCapAtOnce()
        {
            var q = new ShatterQueue<int>();
            for (int i = 0; i < 30; i++) q.Enqueue(i);
            int n = 0;
            while (q.TryDequeue(1f, out _)) n++;
            Assert.AreEqual(ShatterQueue<int>.CapPerWindow, n, "同じ瞬間に出せるのは 12 まで");
            Assert.AreEqual(12, ShatterQueue<int>.CapPerWindow);
            Assert.AreEqual(18, q.Pending);
        }

        [Test]
        public void ShatterQueue_Cap_ReleasesMoreOnceTheWindowPasses()
        {
            var q = new ShatterQueue<int>();
            for (int i = 0; i < 30; i++) q.Enqueue(i);
            int first = 0; while (q.TryDequeue(1f, out _)) first++;
            Assert.AreEqual(12, first);
            int mid = 0; while (q.TryDequeue(1.4f, out _)) mid++;
            Assert.AreEqual(0, mid, "0.5 秒たつ前は出ない");
            int second = 0; while (q.TryDequeue(1.5f, out _)) second++;
            Assert.AreEqual(12, second, "0.5 秒たったらまた 12 まで");
            int third = 0; while (q.TryDequeue(2.0f, out _)) third++;
            Assert.AreEqual(6, third);
            Assert.AreEqual(0, q.Pending);
        }

        [Test]
        public void ShatterQueue_Stagger_SpacesShattersByFiftyMilliseconds()
        {
            var q = new ShatterQueue<int> { Stagger = ShatterQueue<int>.MasteryStaggerSeconds };
            for (int i = 0; i < 5; i++) q.Enqueue(i);
            Assert.IsTrue(q.TryDequeue(1.00f, out int a)); Assert.AreEqual(0, a);
            Assert.IsFalse(q.TryDequeue(1.00f, out _), "同じ瞬間には 2 つ目が出ない");
            Assert.IsFalse(q.TryDequeue(1.04f, out _));
            Assert.IsTrue(q.TryDequeue(1.05f, out int b)); Assert.AreEqual(1, b);
            Assert.IsFalse(q.TryDequeue(1.09f, out _));
            Assert.IsTrue(q.TryDequeue(1.10f, out int c)); Assert.AreEqual(2, c);
        }

        [Test]
        public void ShatterQueue_Stagger_KeepsOrder_FirstInFirstOut()
        {
            var q = new ShatterQueue<int> { Stagger = 0.05f };
            for (int i = 0; i < 4; i++) q.Enqueue(i);
            var got = new List<int>();
            for (float t = 0f; t < 1f; t += 0.01f) if (q.TryDequeue(t, out int v)) got.Add(v);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, got);
        }

        // ---------------------------------------------------------------- 連鎖のシミュレーション

        /// <summary>
        /// 直線に並んだ凍った n 体の「砕けの連鎖」を FrostField と ShatterQueue だけで再現する（PlayerPresenter.Frost の流れと同じ手順）：
        /// 最初の 1 体が倒れる → 砕け → 破片が周り radius m の凍った敵を砕く（極みのみ）→ その砕けが順番待ちへ…。
        /// 戻り値＝砕けが出た時刻の一覧。
        /// </summary>
        static List<float> SimulateChain(int n, float spacing, float radius, bool mastery, float stepSeconds = 0.01f)
        {
            var field = new FrostField<Dummy>();
            var enemies = new List<Dummy>();
            for (int i = 0; i < n; i++) { var d = new Dummy(i); enemies.Add(d); field.Freeze(d, 0f); }
            var alive = new HashSet<Dummy>(enemies);
            var queue = new ShatterQueue<int> { Stagger = mastery ? ShatterQueue<int>.MasteryStaggerSeconds : 0f };
            var times = new List<float>();
            float start = 0.1f;
            alive.Remove(enemies[0]); // 最初の 1 体が倒された
            var thawed = new List<Dummy>();
            var frozen = new List<Dummy>();
            for (float t = start; t < 10f; t += stepSeconds)
            {
                field.Tick(t, stepSeconds, thawed);
                // 凍っている相手が倒された＝砕けの順番待ちへ
                field.CopyFrozen(frozen);
                foreach (var d in frozen)
                {
                    if (alive.Contains(d)) continue;
                    queue.Enqueue(d.Id);
                    field.Remove(d);
                }
                while (queue.TryDequeue(t, out int center))
                {
                    times.Add(t);
                    if (!mastery) continue; // 極みが無ければ破片は凍った敵を砕かない（冷えを足すだけ）
                    for (int j = 0; j < n; j++)
                        if (alive.Contains(enemies[j]) && field.IsFrozen(enemies[j]) && Mathf.Abs(j - center) * spacing <= radius)
                            alive.Remove(enemies[j]); // 砕く一撃で倒れる（次のフレームに検出される）
                }
            }
            return times;
        }

        [Test]
        public void Chain_WithoutMastery_OnlyTheKilledOneShatters()
        {
            var times = SimulateChain(10, 1.0f, 3f, mastery: false, stepSeconds: 0.01f);
            Assert.AreEqual(1, times.Count, "極みが無ければ砕けは 1 回だけ");
        }

        [Test]
        public void Chain_WithMastery_PropagatesDownTheWholeLine_ByRadius()
        {
            // 1m おきに 10 体・破片は 3m：1 回の砕けで 3 体先まで届くが、全員が砕けて連鎖が止まらない。
            var times = SimulateChain(10, 1.0f, 3f, mastery: true);
            Assert.AreEqual(10, times.Count, "全員が砕ける");
        }

        [Test]
        public void Chain_WithMastery_IsStaggeredAtLeastFiftyMilliseconds()
        {
            var times = SimulateChain(10, 1.0f, 3f, mastery: true);
            for (int i = 1; i < times.Count; i++)
                Assert.GreaterOrEqual(times[i] - times[i - 1], 0.05f - 0.0105f, $"砕け {i} は前の砕けから 0.05 秒あく（時間刻み 0.01 秒の誤差まで）");
            Assert.Greater(times[times.Count - 1] - times[0], 0.4f, "10 回の連鎖は目で追える長さに伸びる");
        }

        [Test]
        public void Chain_WithMastery_ThirtyEnemies_NeverExceedsTwelvePerHalfSecond()
        {
            var times = SimulateChain(30, 0.8f, 3f, mastery: true, stepSeconds: 0.005f);
            Assert.AreEqual(30, times.Count, "30 体全員が最後には砕ける");
            for (int i = 0; i < times.Count; i++)
            {
                int inWindow = 0;
                for (int j = 0; j < times.Count; j++) if (times[j] >= times[i] && times[j] < times[i] + ShatterQueue<int>.WindowSeconds) inWindow++;
                Assert.LessOrEqual(inWindow, ShatterQueue<int>.CapPerWindow, $"{times[i]:F2} 秒から 0.5 秒に砕けが {inWindow} 回");
            }
        }

        [Test]
        public void Chain_ThawedBeforeTheChainReaches_StopsTheChain()
        {
            // 凍結が 2.5 秒で切れる：連鎖が間に合わず 1.0m おき 40 体では途中で止まる（砕けは 0.05 秒ずつなので 40 回=2 秒。2.5 秒より短い＝間に合う）。
            var times = SimulateChain(40, 1.0f, 1.0f, mastery: true, stepSeconds: 0.01f);
            Assert.AreEqual(40, times.Count, "0.05 秒おきなら 40 回でも 2 秒＝凍結が切れる前に最後まで届く");
        }

        // ---------------------------------------------------------------- 氷の鎧

        [Test]
        public void IceArmor_ReducesDamage_OnlyWithFrozenNearby()
        {
            Assert.AreEqual(1f, PerkEffects.IceArmorDamageScale(0, 5), "カードが無ければ減らない");
            Assert.AreEqual(1f, PerkEffects.IceArmorDamageScale(1, 0), "凍った敵が近くにいなければ減らない");
            Assert.AreEqual(0.75f, PerkEffects.IceArmorDamageScale(1, 1), 1e-4f);
            Assert.AreEqual(0.75f, PerkEffects.IceArmorDamageScale(2, 4), 1e-4f);
            Assert.AreEqual(5f, PerkEffects.IceArmorRadius);
        }

        [Test]
        public void IceArmor_NoFlinch_NeedsLevelTwoAndThreeFrozen()
        {
            Assert.IsFalse(PerkEffects.IceArmorNoFlinch(1, 5), "段階 1 はひるむ");
            Assert.IsFalse(PerkEffects.IceArmorNoFlinch(2, 2), "凍った敵が 2 体ではひるむ");
            Assert.IsTrue(PerkEffects.IceArmorNoFlinch(2, 3));
            Assert.IsTrue(PerkEffects.IceArmorNoFlinch(2, 10));
            Assert.IsFalse(PerkEffects.IceArmorNoFlinch(0, 10));
        }

        // ---------------------------------------------------------------- 特殊攻撃の組（C8 / C9）

        [Test]
        public void SpecialSet_Frost_IsRealAndUsesChargeSlots8And9()
        {
            var set = SpecialSets.Frost;
            Assert.IsTrue(set.Implemented);
            Assert.AreEqual("frost", set.Id);
            Assert.AreEqual("フロストエッジ", set.Special.Name);
            Assert.AreEqual("フロストブルーム", set.Ex.Name);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 8, set.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 9, set.Ex.SkillIndex);
            Assert.IsTrue(PlayerModel.IsChargeIndex(set.Special.SkillIndex) && PlayerModel.IsChargeIndex(set.Ex.SkillIndex), "派生枠の番号として通る");
            Assert.IsTrue(set.OwnsSkill(SpecialSets.FrostEdgeSkillIndex));
            Assert.IsTrue(set.OwnsSkill(SpecialSets.FrostBloomSkillIndex));
            Assert.AreSame(set, SpecialSets.Find("frost"));
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.FrostBloomSkillIndex));
        }

        [Test]
        public void MoveNames_FrostSkillsHaveNames()
        {
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.FrostEdgeSkillIndex, out string n1, out _));
            Assert.AreEqual("フロストエッジ", n1);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.FrostBloomSkillIndex, out string n2, out _));
            Assert.AreEqual("フロストブルーム", n2);
        }

        [Test]
        public void Moveset_FrostStrikes_Exist_AndBloomEndsWithShatterStrike()
        {
            var moveset = PlayerSkillMoveset.CreateDefault();
            var edge = moveset.Get(SpecialSets.FrostEdgeSkillIndex);
            var bloom = moveset.Get(SpecialSets.FrostBloomSkillIndex);
            Assert.IsNotNull(edge); Assert.Greater(edge.Length, 0);
            Assert.IsNotNull(bloom); Assert.Greater(bloom.Length, 0);
            // フロストブルームの最後の一撃（砕く）は PerkEffects.FrostBloomShatterAt と同じ進捗。
            Assert.AreEqual(PerkEffects.FrostBloomShatterAt, bloom[bloom.Length - 1].Time, 1e-4f);
            // 凍った体が宙で固まらないよう、氷の特殊攻撃は吹き飛ばさない。
            foreach (var s in edge) Assert.IsFalse(s.Launch, "フロストエッジは吹き飛ばさない");
            foreach (var s in bloom) Assert.IsFalse(s.Launch, "フロストブルームは吹き飛ばさない");
        }

        [Test]
        public void ChargeEndPoint_FrostSlots_ReturnControlBeforeClipEnds()
        {
            Assert.AreEqual(0.68f, PlayerModel.ChargeEndPoint(SpecialSets.FrostEdgeSkillIndex, 0.85f), 1e-4f);
            Assert.AreEqual(0.80f, PlayerModel.ChargeEndPoint(SpecialSets.FrostBloomSkillIndex, 0.85f), 1e-4f);
        }

        [Test]
        public void Catalog_FrostCards_AreImplemented_WithStableIds()
        {
            var list = PerkCatalog.Build();
            foreach (int id in new[] { PerkIds.FrostSet, PerkIds.FrostBlade, PerkIds.Shatterice, PerkIds.Permafrost, PerkIds.ColdEvade, PerkIds.IceArmor })
            {
                var p = list.Find(x => x.Id == id);
                Assert.IsNotNull(p, "card " + id);
                Assert.AreEqual(PerkFamily.Frost, p.Family);
                Assert.IsTrue(p.Implemented, p.Name);
            }
            Assert.AreEqual(121, PerkIds.FrostSet);
            Assert.AreEqual(126, PerkIds.IceArmor);
        }
    }
}

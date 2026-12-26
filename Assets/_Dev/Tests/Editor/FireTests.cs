using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 炎（Fire）ビルドの単体テスト：炎上の表（燃やす・重ならない・継続ダメージの時刻・燃え尽き）・地面の炎（線分の距離・追従・終わり）・
    /// 爆発の順番待ち（1 フレームの上限）・極みの冷却と同時数・燃える気力の上限・強化の数値・特殊攻撃の組と C16/C17 の枠・カードの系統。
    /// 実際の当たり・爆発・見た目（PlayerPresenter.Fire / BuildVisuals）は Play で確かめる。
    /// </summary>
    public class FireTests
    {
        sealed class Foe { }

        // ---------------------------------------------------------------- 炎上の表

        [Test]
        public void Burn_Ignite_NewThenRefreshDoesNotStack()
        {
            var f = new BurnField<Foe>();
            var a = new Foe();
            Assert.IsTrue(f.Ignite(a, 0f, 4f, Vector3.zero), "新しく燃えた");
            Assert.IsFalse(f.Ignite(a, 1f, 4f, Vector3.zero), "2 回目は時間を戻すだけ（重ならない）");
            Assert.AreEqual(1, f.Count);
            var due = new List<Foe>(); var ended = new List<Foe>();
            f.Tick(4.5f, due, ended);
            Assert.AreEqual(0, ended.Count, "1 秒に当て直したので 5 秒まで燃える");
            f.Tick(5.1f, due, ended);
            Assert.AreEqual(1, ended.Count);
            Assert.AreEqual(0, f.Count);
        }

        [Test]
        public void Burn_Tick_FiresEveryHalfSecond_AndNotBeforeFirstInterval()
        {
            var f = new BurnField<Foe>();
            var a = new Foe();
            f.Ignite(a, 0f, 4f, Vector3.zero);
            var due = new List<Foe>(); var ended = new List<Foe>();
            f.Tick(0.3f, due, ended); Assert.AreEqual(0, due.Count);
            f.Tick(0.5f, due, ended); Assert.AreEqual(1, due.Count);
            f.Tick(0.7f, due, ended); Assert.AreEqual(0, due.Count);
            f.Tick(1.0f, due, ended); Assert.AreEqual(1, due.Count);
        }

        [Test]
        public void Burn_FourSeconds_GivesAboutEightTicks()
        {
            var f = new BurnField<Foe>();
            var a = new Foe();
            f.Ignite(a, 0f, FireRules.BurnSeconds, Vector3.zero);
            var due = new List<Foe>(); var ended = new List<Foe>();
            int ticks = 0;
            for (float t = 0.05f; t < 4.2f; t += 0.05f) { f.Tick(t, due, ended); ticks += due.Count; }
            Assert.That(ticks, Is.InRange(7, 8), "0.5 秒ごと（3.5 秒まで 7 回、浮動小数の端で 4.0 の 1 回が入ることもある）");
        }

        [Test]
        public void Burn_RemoveAndPosition()
        {
            var f = new BurnField<Foe>();
            var a = new Foe();
            f.Ignite(a, 0f, 4f, new Vector3(1, 2, 3));
            Assert.IsTrue(f.TryGetPosition(a, out var p)); Assert.AreEqual(new Vector3(1, 2, 3), p);
            f.SetPosition(a, Vector3.one); f.TryGetPosition(a, out p); Assert.AreEqual(Vector3.one, p);
            f.Remove(a);
            Assert.IsFalse(f.IsBurning(a));
        }

        // ---------------------------------------------------------------- 強化の数値

        [Test]
        public void Perks_Numbers()
        {
            Assert.AreEqual(4f, FireRules.BurnSecondsFor(0), 1e-4f);
            Assert.AreEqual(6f, FireRules.BurnSecondsFor(1), 1e-4f);
            Assert.AreEqual(8f, FireRules.BurnSecondsFor(2), 1e-4f);
            Assert.AreEqual(4.8f, FireRules.ExplosionRadius(0), 1e-4f);
            Assert.AreEqual(6.8f, FireRules.ExplosionRadius(1), 1e-4f);
            Assert.AreEqual(36f, FireRules.ExplosionDamage(1), 1e-4f);
            Assert.AreEqual(54f, FireRules.ExplosionDamage(2), 1e-4f);
            Assert.AreEqual(0f, FireRules.SpiritPerHit(0)); Assert.AreEqual(3f, FireRules.SpiritPerHit(1)); Assert.AreEqual(5f, FireRules.SpiritPerHit(2));
            Assert.AreEqual(12f, FireRules.SpiritCap(1)); Assert.AreEqual(20f, FireRules.SpiritCap(2));
            Assert.AreEqual(0f, FireRules.EmberDanceSeconds(0)); Assert.AreEqual(6f, FireRules.EmberDanceSeconds(1)); Assert.AreEqual(10f, FireRules.EmberDanceSeconds(2));
            Assert.AreEqual(1f, FireRules.SpecialGainWhileBurning(0)); Assert.AreEqual(1.3f, FireRules.SpecialGainWhileBurning(1), 1e-4f); Assert.AreEqual(1.6f, FireRules.SpecialGainWhileBurning(2), 1e-4f);
        }

        [Test]
        public void SpiritBudget_StopsAtCap_AndResets()
        {
            var b = new FireSpiritBudget();
            float total = 0f;
            for (int i = 0; i < 10; i++) total += b.Take(3f, 12f);
            Assert.AreEqual(12f, total, 1e-4f, "1 つの技で上限 12");
            b.Reset();
            Assert.AreEqual(3f, b.Take(3f, 12f), 1e-4f);
        }

        // ---------------------------------------------------------------- 地面の炎

        [Test]
        public void Segment_Distance_IsFlatAndClamped()
        {
            var a = new Vector3(0, 0, 0); var b = new Vector3(0, 0, 6);
            Assert.AreEqual(0.5f, FireRules.DistanceToSegmentFlat(new Vector3(0.5f, 3f, 3f), a, b), 1e-4f, "高さは無視する");
            Assert.AreEqual(2f, FireRules.DistanceToSegmentFlat(new Vector3(0, 0, 8), a, b), 1e-4f, "端の外は端までの距離");
            Assert.AreEqual(3f, FireRules.DistanceToSegmentFlat(new Vector3(3, 0, 0), a, a), 1e-4f, "a==b は円");
        }

        [Test]
        public void Zones_LineLastsThreeSeconds_AndTicksEveryHalfSecond()
        {
            var z = new FireZoneSet();
            z.Add(Vector3.zero, new Vector3(0, 0, 6), FireRules.LineHalfWidth, 0f, FireRules.LineSeconds, 0);
            var due = new List<int>();
            z.Tick(0f, due); Assert.AreEqual(1, due.Count, "出た瞬間に 1 回");
            z.Tick(0.3f, due); Assert.AreEqual(0, due.Count);
            z.Tick(0.5f, due); Assert.AreEqual(1, due.Count);
            Assert.IsTrue(z.Contains(0, new Vector3(0.5f, 0, 5f)));
            Assert.IsFalse(z.Contains(0, new Vector3(3f, 0, 3f)));
            z.Tick(3.6f, due);
            Assert.AreEqual(0, z.Count, "3.5 秒で消える");
        }

        [Test]
        public void Zones_Followers_MoveAndCanBeRemoved()
        {
            var z = new FireZoneSet();
            z.Add(Vector3.zero, Vector3.zero, 3f, 0f, 6f, 3, follow: true);
            z.Add(Vector3.zero, Vector3.zero, 2f, 0f, 3f, 2);
            z.MoveFollowers(new Vector3(10, 0, 10));
            Assert.AreEqual(new Vector3(10, 0, 10), z[0].A);
            Assert.AreEqual(Vector3.zero, z[1].A, "追従しない炎は動かない");
            Assert.AreEqual(1, z.CountOfKind(2));
            z.RemoveFollowers();
            Assert.AreEqual(1, z.Count);
        }

        // ---------------------------------------------------------------- 爆発・極み

        [Test]
        public void ExplosionQueue_TakesFourPerFrame()
        {
            var q = new ExplosionQueue();
            for (int i = 0; i < 10; i++) q.Enqueue(new Vector3(i, 0, 0));
            int taken = 0;
            while (q.TryDequeue(taken, out _)) taken++;
            Assert.AreEqual(FireRules.MaxExplosionsPerFrame, taken);
            Assert.AreEqual(6, q.Count, "残りは次のフレームへ");
        }

        [Test]
        public void Mastery_Cooldown_AndMaxActive()
        {
            var m = new FireMasteryState();
            Assert.IsTrue(m.TryUse(0f, 0));
            Assert.IsFalse(m.TryUse(0.5f, 0), "冷却中");
            Assert.IsTrue(m.TryUse(1.6f, 2));
            Assert.IsFalse(m.TryUse(4f, 3), "同時 3 本まで");
        }

        [Test]
        public void Mastery_NeedsFourFireCards()
        {
            var cards = new[] { PerkFamily.Fire, PerkFamily.Fire, PerkFamily.Fire };
            Assert.IsFalse(PerkEffects.FireMastery(BuildStates.Compute(cards, cards)));
            var four = cards.Concat(new[] { PerkFamily.Fire }).ToArray();
            Assert.IsTrue(PerkEffects.FireMastery(BuildStates.Compute(four, four)));
        }

        // ---------------------------------------------------------------- 特殊攻撃の組・枠・カード

        [Test]
        public void SpecialSet_Fire_UsesSlots16And17_AndIsImplemented()
        {
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.FirePillarSkillIndex));
            Assert.IsTrue(SpecialSets.Fire.Implemented);
            Assert.AreSame(SpecialSets.Fire, SpecialSets.Find("fire"));
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 16, SpecialSets.Fire.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 17, SpecialSets.Fire.Ex.SkillIndex);
            Assert.AreEqual("紅蓮三連波", SpecialSets.Fire.Special.Name);
            Assert.AreEqual("業火連爆", SpecialSets.Fire.Ex.Name);
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.FirePillarSkillIndex));
            Assert.IsTrue(SpecialSets.Fire.OwnsSkill(SpecialSets.FireSlashSkillIndex));
            // 技の一撃の表が両方ある（空でない）。
            var set = PlayerSkillMoveset.CreateDefault();
            Assert.GreaterOrEqual(set.Get(SpecialSets.FireSlashSkillIndex).Length, 1);
            Assert.GreaterOrEqual(set.Get(SpecialSets.FirePillarSkillIndex).Length, 2);
            // 終わりの進捗が決めてある（既定の値より手前）。
            Assert.Less(PlayerModel.ChargeEndPoint(PlayerModel.ChargeIndexBase + 16, 0.85f), 0.85f);
            Assert.Less(PlayerModel.ChargeEndPoint(PlayerModel.ChargeIndexBase + 17, 0.85f), 0.85f);
        }

        [Test]
        public void MoveNames_KnowTheFireMoves()
        {
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.FireSlashSkillIndex, out string n1, out _));
            Assert.AreEqual("紅蓮三連波", n1);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.FirePillarSkillIndex, out string n2, out _));
            Assert.AreEqual("業火連爆", n2);
        }

        [Test]
        public void Catalog_FireFamily_HasSetPlusFivePerks_AllImplemented()
        {
            var list = PerkCatalog.Build().FindAll(p => p.Family == PerkFamily.Fire);
            Assert.AreEqual(6, list.Count);
            Assert.AreEqual(PerkIds.FireSet, list.First(p => p.IsSpecialSet).Id);
            CollectionAssert.AreEquivalent(new[] { 171, 172, 173, 174, 175, 176 }, list.ConvertAll(p => p.Id));
            foreach (var p in list) Assert.IsTrue(p.Implemented, p.Name);
            Assert.AreEqual("業火", PerkFamilies.Japanese(PerkFamily.Fire));
        }

        [Test]
        public void FireColor_DiffersFromBerserkAndWisp()
        {
            Color fire = PerkFamilies.Color(PerkFamily.Fire);
            Color red = PerkFamilies.Color(PerkFamily.Berserk);
            Color gold = PerkFamilies.Color(PerkFamily.Wisp);
            Assert.Greater(Mathf.Abs(fire.g - red.g), 0.2f, "赤より緑が強い（橙）");
            Assert.Greater(Mathf.Abs(fire.g - gold.g), 0.15f, "金より緑が弱い（橙）");
            var style = AuraStyle.For(PerkFamily.Fire);
            Assert.Greater(style.StartSpeed, AuraStyle.For(PerkFamily.Wisp).StartSpeed, "熾火より速く昇る");
            Assert.IsTrue(style.Additive, "煙ではなく光");
        }
    }
}

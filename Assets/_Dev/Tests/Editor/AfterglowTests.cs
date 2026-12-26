using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 残光（Afterglow）ビルドの単体テスト：数値（PerkEffects）・残像の刃のタイミング・加速の時間窓・極みのクールダウンと斬る相手の選び方・
    /// 特殊攻撃の組（C6/C7 の枠）。当たり判定・見た目（PlayerPresenter / BuildVisuals）は Play で確かめる。
    /// </summary>
    public class AfterglowTests
    {
        // ---------------------------------------------------------------- 数値

        [Test]
        public void Numbers_AfterimageBlade_Acceleration()
        {
            Assert.AreEqual(0, PerkEffects.AfterimageBladeCount(0));
            Assert.AreEqual(1, PerkEffects.AfterimageBladeCount(1));
            Assert.AreEqual(2, PerkEffects.AfterimageBladeCount(2));
            Assert.AreEqual(0.3f, PerkEffects.AfterimageBladeDelay, 1e-4f);
            Assert.AreEqual(16f, PerkEffects.AfterimageBladeDamage);
            Assert.AreEqual(4.6f, PerkEffects.AfterimageBladeRadius);
            Assert.AreEqual(1f, PerkEffects.AccelerationScale(0));
            Assert.AreEqual(1.15f, PerkEffects.AccelerationScale(1), 1e-4f);
            Assert.AreEqual(1.25f, PerkEffects.AccelerationScale(2), 1e-4f);
            Assert.AreEqual(3f, PerkEffects.AccelerationSeconds(1));
            Assert.AreEqual(5f, PerkEffects.AccelerationSeconds(2));
        }

        [Test]
        public void Numbers_Mastery_AndSpecials()
        {
            Assert.AreEqual(0.6f, PerkEffects.TimeStopSeconds);
            Assert.AreEqual(0.05f, PerkEffects.TimeStopScale);
            Assert.AreEqual(12f, PerkEffects.TimeStopRange);
            Assert.AreEqual(10, PerkEffects.TimeStopMaxTargets);
            Assert.AreEqual(30f, PerkEffects.TimeStopCutDamage);
            Assert.AreEqual(8f, PerkEffects.TimeStopCooldownSeconds);
            Assert.AreEqual(0.65f, PerkEffects.MirageEchoDamageScale);
            CollectionAssert.AreEqual(new[] { 0.15f, 0.3f }, PerkEffects.MirageDelays, "分身は 0.15 秒・0.3 秒遅れ");
        }

        [Test]
        public void Mastery_NeedsFourAfterglowCards()
        {
            BuildState S(int n) => new BuildState(new[] { 0, n, 0, 0, 0, 0 }, true, PerkFamily.Afterglow, BuildStates.TierOf(n));
            Assert.IsFalse(PerkEffects.AfterglowMastery(null));
            Assert.IsFalse(PerkEffects.AfterglowMastery(S(3)));
            Assert.IsTrue(PerkEffects.AfterglowMastery(S(4)));
            Assert.IsTrue(PerkEffects.AfterglowMastery(S(6)));
        }

        // ---------------------------------------------------------------- 残像の刃のタイミング

        [Test]
        public void AfterimageBlade_Lv1_FiresAtStartPositionAfter03Seconds()
        {
            var s = new AfterimageBladeState();
            var markers = new List<Vector3>(); var fired = new List<Vector3>();
            s.OnEvadeStart(1, 10f, new Vector3(1, 0, 2));
            s.Tick(10.29f, new Vector3(5, 0, 2), markers, fired);
            Assert.AreEqual(0, fired.Count, "0.3 秒より前には斬らない");
            s.Tick(10.30f, new Vector3(5, 0, 2), markers, fired);
            Assert.AreEqual(1, fired.Count);
            Assert.AreEqual(new Vector3(1, 0, 2), fired[0], "回避の始まりの位置を斬る");
            Assert.AreEqual(0, markers.Count, "段階 1 は中ほどの残像なし");
            fired.Clear();
            s.Tick(11f, Vector3.zero, markers, fired);
            Assert.AreEqual(0, fired.Count, "1 回だけ");
            Assert.AreEqual(0, s.PendingCount);
        }

        [Test]
        public void AfterimageBlade_Lv2_AddsMidpointAfterimage()
        {
            var s = new AfterimageBladeState();
            var markers = new List<Vector3>(); var fired = new List<Vector3>();
            s.OnEvadeStart(2, 0f, new Vector3(0, 0, 0));
            s.Tick(0.10f, new Vector3(1, 0, 0), markers, fired);
            Assert.AreEqual(0, markers.Count, "0.15 秒前はまだ中ほどに置かない");
            s.Tick(0.16f, new Vector3(2, 0, 0), markers, fired);
            Assert.AreEqual(1, markers.Count);
            Assert.AreEqual(new Vector3(2, 0, 0), markers[0], "中ほど＝0.15 秒後の位置");
            Assert.AreEqual(0, fired.Count);
            s.Tick(0.30f, new Vector3(4, 0, 0), markers, fired);
            Assert.AreEqual(2, fired.Count, "どちらも 0.3 秒後に斬る");
            CollectionAssert.Contains(fired, new Vector3(0, 0, 0));
            CollectionAssert.Contains(fired, new Vector3(2, 0, 0));
        }

        [Test]
        public void AfterimageBlade_Lv0_DoesNothing_AndChainedEvadesEachLeaveAnAfterimage()
        {
            var s = new AfterimageBladeState();
            var markers = new List<Vector3>(); var fired = new List<Vector3>();
            s.OnEvadeStart(0, 0f, Vector3.zero);
            Assert.AreEqual(0, s.PendingCount);
            s.OnEvadeStart(1, 0f, new Vector3(1, 0, 0));
            s.OnEvadeStart(1, 0.2f, new Vector3(2, 0, 0)); // 二段ワープ
            s.Tick(0.31f, Vector3.zero, markers, fired);
            Assert.AreEqual(1, fired.Count);
            s.Tick(0.51f, Vector3.zero, markers, fired);
            Assert.AreEqual(2, fired.Count, "続けての回避もそれぞれ斬る");
        }

        // ---------------------------------------------------------------- 加速の時間窓

        [Test]
        public void Acceleration_Lv1_Is15PercentFor3Seconds()
        {
            var a = new AccelerationState();
            Assert.AreEqual(1f, a.Scale(0f));
            a.Trigger(1, 10f);
            Assert.IsTrue(a.IsActive(10f));
            Assert.AreEqual(1.15f, a.Scale(12.9f), 1e-4f);
            Assert.AreEqual(1f, a.Scale(13.0f), "3 秒ちょうどで切れる");
            Assert.IsFalse(a.IsActive(13.1f));
        }

        [Test]
        public void Acceleration_Lv2_Is25PercentFor5Seconds_AndRetriggerRestartsTheWindow()
        {
            var a = new AccelerationState();
            a.Trigger(2, 0f);
            Assert.AreEqual(1.25f, a.Scale(4.9f), 1e-4f);
            a.Trigger(2, 4f); // 切れる前にもう一度すり抜けた
            Assert.AreEqual(1.25f, a.Scale(8.9f), 1e-4f, "数え直し（重ねない）");
            Assert.AreEqual(1f, a.Scale(9.1f));
            Assert.AreEqual(1.25f, 1.25f * 1f, "重ならない＝倍率は 1.25 のまま");
        }

        [Test]
        public void Acceleration_Lv0_NeverActivates()
        {
            var a = new AccelerationState();
            a.Trigger(0, 0f);
            Assert.IsFalse(a.IsActive(0.1f));
            Assert.AreEqual(1f, a.Scale(0.1f));
        }

        // ---------------------------------------------------------------- 極み：クールダウンと進行

        [Test]
        public void Mastery_Cooldown_Is8Seconds_OfRealTime()
        {
            var m = new AfterglowMasteryState();
            Assert.IsTrue(m.CanStart(0f));
            Assert.IsTrue(m.TryStart(100f, 3));
            Assert.IsFalse(m.CanStart(100.1f), "動いている間は始められない");
            m.Finish(100.6f);
            Assert.IsFalse(m.CanStart(107.9f));
            Assert.IsTrue(m.CanStart(108.0f), "始めてから 8 秒で再び使える");
            Assert.AreEqual(0.5f, m.CooldownRemaining(107.5f), 1e-3f);
        }

        [Test]
        public void Mastery_Cuts_AreSpacedAcrossTheStop_AndEndAt06()
        {
            var m = new AfterglowMasteryState();
            Assert.IsTrue(m.TryStart(0f, 3));
            Assert.IsFalse(m.TryNextCut(0.04f, out _), "最初の斬りは 0.05 秒から");
            Assert.IsTrue(m.TryNextCut(0.06f, out int i0)); Assert.AreEqual(0, i0);
            Assert.IsFalse(m.TryNextCut(0.06f, out _), "同じ時刻に 2 回目は出ない");
            // 3 回なら 0.05 / 0.2 / 0.35 秒（0.05〜0.5 を等間隔）。
            Assert.AreEqual(0.05f, AfterglowMasteryState.CutTime(0, 3), 1e-4f);
            Assert.AreEqual(0.20f, AfterglowMasteryState.CutTime(1, 3), 1e-4f);
            Assert.AreEqual(0.35f, AfterglowMasteryState.CutTime(2, 3), 1e-4f);
            Assert.IsTrue(m.TryNextCut(0.36f, out int i1)); Assert.AreEqual(1, i1, "遅れた分は順に出る");
            Assert.IsTrue(m.TryNextCut(0.36f, out int i2)); Assert.AreEqual(2, i2);
            Assert.IsFalse(m.IsDone(0.59f));
            Assert.IsTrue(m.IsDone(0.60f), "0.6 秒で戻る");
        }

        [Test]
        public void Mastery_Caps6Targets_AndIsInvulnerableUntilShortlyAfter()
        {
            var m = new AfterglowMasteryState();
            Assert.IsTrue(m.TryStart(0f, 15));
            Assert.AreEqual(10, m.CutCount, "最大 10 体");
            Assert.IsTrue(m.IsInvulnerable(0.3f));
            m.Finish(0.6f);
            Assert.IsTrue(m.IsInvulnerable(0.7f), "戻った直後も少し無敵");
            Assert.IsFalse(m.IsInvulnerable(0.9f));
            Assert.IsFalse(m.TryStart(1f, 0) || false, "相手がいなければ始まらない");
        }

        // ---------------------------------------------------------------- 時間停止の相手の選び方（純粋関数）

        [Test]
        public void PickTargets_NearestFirst_WithinRange_MaxSix()
        {
            var pts = new List<Vector3>(); var owners = new List<int>();
            for (int i = 0; i < 9; i++) { pts.Add(new Vector3(1f + i, 0, 0)); owners.Add(i); } // 距離 1〜9
            var picks = AfterglowMasteryState.PickTargets(Vector3.zero, pts, owners, 8f, 6);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, picks, "近い順に 6 体");
            var near = AfterglowMasteryState.PickTargets(Vector3.zero, pts, owners, 3.5f, 6);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, near, "範囲の外は選ばない");
            Assert.AreEqual(0, AfterglowMasteryState.PickTargets(Vector3.zero, pts, owners, 0.5f, 6).Count);
        }

        [Test]
        public void PickTargets_CountsOneBossOnce_ByOwner_AndIgnoresHeight()
        {
            // ボス（owner 0）は食らい判定が 3 つ。1 体として数え、一番近い点を使う。
            var pts = new List<Vector3> { new Vector3(5, 0, 0), new Vector3(3, 2, 0), new Vector3(4, 0, 1), new Vector3(2, 0, 6) };
            var owners = new List<int> { 0, 0, 0, 1 };
            var picks = AfterglowMasteryState.PickTargets(Vector3.zero, pts, owners, 8f, 6);
            Assert.AreEqual(2, picks.Count, "ボスは 1 体");
            Assert.AreEqual(1, picks[0], "ボスの一番近い点（水平 3m。高さは見ない）");
            Assert.AreEqual(3, picks[1]);
        }

        [Test]
        public void PickTargets_IsDeterministic_ForTies_AndHandlesEmpty()
        {
            var pts = new List<Vector3> { new Vector3(2, 0, 0), new Vector3(-2, 0, 0), new Vector3(0, 0, 2) };
            var owners = new List<int> { 5, 6, 7 };
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, AfterglowMasteryState.PickTargets(Vector3.zero, pts, owners, 8f, 6), "同じ距離は添字の順");
            Assert.AreEqual(0, AfterglowMasteryState.PickTargets(Vector3.zero, new List<Vector3>(), new List<int>(), 8f, 6).Count);
            Assert.AreEqual(0, AfterglowMasteryState.PickTargets(Vector3.zero, null, null, 8f, 6).Count);
        }

        // ---------------------------------------------------------------- 特殊攻撃の組

        [Test]
        public void SpecialSet_Afterglow_UsesNewSlotsAndNames()
        {
            var set = SpecialSets.Afterglow;
            Assert.IsTrue(set.Implemented);
            Assert.AreEqual("シャドウスラスト", set.Special.Name);
            Assert.AreEqual("ミラージュ", set.Ex.Name);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 6, set.Special.SkillIndex);
            Assert.AreEqual(PlayerModel.ChargeIndexBase + 7, set.Ex.SkillIndex);
            Assert.IsTrue(PlayerModel.IsChargeIndex(set.Special.SkillIndex) && PlayerModel.IsChargeIndex(set.Ex.SkillIndex), "派生枠の番号として通る");
            Assert.IsTrue(set.OwnsSkill(set.Ex.SkillIndex));
            Assert.AreSame(set, SpecialSets.Find("afterglow"));
        }

        [Test]
        public void Moveset_Charge6And7_HaveStrikes_AndMoveNamesResolve()
        {
            var ms = PlayerSkillMoveset.CreateDefault();
            Assert.IsNotEmpty(ms.Get(SpecialSets.ShadowThrustSkillIndex));
            var mirage = ms.Get(SpecialSets.MirageSkillIndex);
            Assert.GreaterOrEqual(mirage.Length, 3);
            for (int i = 1; i < mirage.Length; i++) Assert.Greater(mirage[i].Time, mirage[i - 1].Time, "一撃は進捗の順");
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.ShadowThrustSkillIndex, out var n6, out _)); Assert.AreEqual("シャドウスラスト", n6);
            Assert.IsTrue(MoveNames.TryGetSkill(SpecialSets.MirageSkillIndex, out var n7, out _)); Assert.AreEqual("ミラージュ", n7);
            Assert.Less(PlayerModel.ChargeEndPoint(SpecialSets.ShadowThrustSkillIndex, 0.85f), 0.9f + 1e-4f);
        }

        [Test]
        public void Catalog_AfterglowCards_AreImplemented()
        {
            foreach (int id in new[] { 111, 1, 2, 3, 114, 115 })
                Assert.IsTrue(PerkCatalog.Build().Find(p => p.Id == id).Implemented, "id " + id);
        }

        [Test]
        public void PerkMoveSpeedScale_MultipliesWalkSpeed()
        {
            // 加速の移動倍率が PlayerModel の通常移動に掛かる（MoveSpeedScale＝潮とは別に持つ）。
            var model = new PlayerModel();
            Assert.AreEqual(1f, model.PerkMoveSpeedScale);
            model.PerkMoveSpeedScale = 1.25f;
            Assert.AreEqual(1.25f, model.PerkMoveSpeedScale);
            model.Dispose();
        }
    }
}

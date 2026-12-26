using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.CombatHud;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>拠点の制圧（BaseCampModel・EncounterModel の拠点・襲いかかる判定・HUD の文字）の単体テスト。</summary>
    public class BaseCampTests
    {
        [Test]
        public void MusouRunMilestonesAndPressureUseDistinctThresholds()
        {
            Assert.AreEqual(0, MusouRunRules.ReachedBlessings(19));
            Assert.AreEqual(1, MusouRunRules.ReachedBlessings(20));
            Assert.AreEqual(10, MusouRunRules.ReachedBlessings(510));
            Assert.AreEqual(3, MusouRunRules.Stage(470));
            Assert.AreEqual(56, MusouRunRules.PressureAt(3).Alive);
            Assert.AreEqual(0f, MusouRunRules.BlessingProgress(50));
        }

        [Test]
        public void MusouDamageUsesComboAndSeparateDisplayRoll()
        {
            Assert.AreEqual(1f, MusouRunRules.ComboDamage(0));
            Assert.AreEqual(1.3f, MusouRunRules.ComboDamage(50), 0.001f);
            Assert.AreEqual(1.6f, MusouRunRules.ComboDamage(130));
            Assert.AreEqual(72f, MusouRunRules.PopupDamage(8f, 0f, 0.1f, out bool normal), 0.001f);
            Assert.IsFalse(normal);
            Assert.AreEqual(158.4f, MusouRunRules.PopupDamage(8f, 1f, 0f, out bool critical), 0.001f);
            Assert.IsTrue(critical);
        }

        [Test]
        public void MusouAreasOpenByAreaKillsAndLastPlazaNeedsApostleDefeat()
        {
            // ①岩場 ②平原 ③森 ④塔跡 → 使徒 → 聖骸。ノルマの数は MusouRunRules.AreaTarget（2026-12-08 から 140/160/180/200）。
            Assert.AreEqual(6, MusouRunRules.PlazaCount);
            Assert.AreEqual(4, MusouRunRules.AreaCount);
            Assert.AreEqual(4, MusouRunRules.BossArea);
            int t0 = MusouRunRules.AreaTarget(0), t1 = MusouRunRules.AreaTarget(1), t2 = MusouRunRules.AreaTarget(2), t3 = MusouRunRules.AreaTarget(3);
            Assert.That(t0 < t1 && t1 < t2 && t2 < t3, "1 つ目を軽くして段々重く");
            var area = new MusouAreaProgress();
            Assert.IsFalse(area.Tick(t0 - 1, 0.1f));
            Assert.IsFalse(area.CanEnter(1, false));
            Assert.AreEqual(1, area.Remaining(t0 - 1));
            Assert.IsTrue(area.Tick(t0, 0.1f));             // エリア 1（岩場）のノルマ
            Assert.IsTrue(area.CanEnter(1, false));
            Assert.IsFalse(area.CanEnter(2, false));
            Assert.IsTrue(area.SpawnPaused);                // 片付けたら次へ入るまで湧かない

            int k = t0 + 15;
            area.Enter(1, k);                                // 道の残りで 15 体倒してから入った
            Assert.AreEqual(t1, area.Remaining(k));          // エリア 2 は入ってから数える
            Assert.IsTrue(area.SpawnPaused);                 // 片付けから 4 秒は静か
            area.Tick(k, MusouRunRules.AreaCalmSeconds);
            Assert.IsFalse(area.SpawnPaused);
            k += t1; Assert.IsTrue(area.Tick(k, 0.1f));
            k += 5; area.Enter(2, k);
            k += t2; Assert.IsTrue(area.Tick(k, 0.1f));      // エリア 3
            area.Enter(3, k);
            Assert.IsFalse(area.CanEnter(4, false));
            k += t3; Assert.IsTrue(area.Tick(k, 0.1f));      // エリア 4
            Assert.IsTrue(area.CanEnter(4, false));          // 使徒の広場
            area.Enter(4, k);
            Assert.IsFalse(area.CanEnter(5, false));         // 聖骸は使徒を倒してから
            Assert.IsTrue(area.CanEnter(5, true));
        }

        [Test]
        public void MusouDeathRestartsOnlyTheUnclearedArea()
        {
            int t0 = MusouRunRules.AreaTarget(0), t1 = MusouRunRules.AreaTarget(1);
            var area = new MusouAreaProgress();
            area.Tick(t0, 0f);
            area.Enter(1, t0);
            area.Tick(t0 + 70, 0f);                          // エリア 2 で 70 体倒して倒れた
            area.Restart(t0 + 70);
            Assert.AreEqual(t1, area.Remaining(t0 + 70));    // そのエリアの 0 から
            Assert.AreEqual(1, area.Area);                   // エリアは戻らない
            Assert.IsTrue(area.CanEnter(1, false));          // 片付けたエリア 1 の門は開いたまま
            area.Tick(t0 + 70 + t1, 0f);
            area.Restart(t0 + 80 + t1);                      // 片付けた後に倒れても片付いたまま
            Assert.IsTrue(area.AreaCleared);
        }

        [Test]
        public void AwakeningBladesLeaveAndReturnOneByOne()
        {
            var blades = new AwakeningBlades();
            blades.Reset(0f);
            int n = MusouRunRules.AwakeningBladeCount;
            Assert.AreEqual(9, n);                            // ビルドの系統の数
            Assert.AreEqual(n, blades.ReadyCount(0f));
            int slot = blades.TakeOne(0f, 0.5f);              // □ の連射
            Assert.AreEqual(0, slot);
            Assert.AreEqual(1, blades.TakeOne(0.01f, 0.5f));  // 次は別の刃（輪で長く待っている方）
            Assert.AreEqual(n - 2, blades.ReadyCount(0.1f));
            Assert.AreEqual(n, blades.ReadyCount(0.5f));      // 戻った
            Assert.AreEqual(2, blades.TakeOne(0.6f, 0.9f));   // 戻ったばかりの 0・1 番より、ずっと待っている 2 番
            blades.Reset(0.9f);
            var slots = new System.Collections.Generic.List<int>();
            Assert.AreEqual(n, blades.TakeAll(1f, 0.25f, 0.6f, slots)); // △ の一斉
            Assert.AreEqual(0, blades.ReadyCount(1.5f));
            Assert.AreEqual(1, blades.ReadyCount(1f + 0.25f + 0.6f));   // 1 本ずつ戻る
            Assert.AreEqual(2, blades.ReadyCount(1f + 0.25f + 1.2f));
            Assert.AreEqual(0, blades.TakeAll(1.3f, 0.25f, 0.6f, slots)); // 輪が空なら撃てない（普段の △）
            Assert.AreEqual(-1, blades.TakeOne(1.3f, 2f));
        }

        [Test]
        public void VolleyIsStrongerWithMoreBlades()
        {
            Assert.AreEqual(1f, MusouRunRules.VolleyDamageScale(MusouRunRules.AwakeningBladeCount), 1e-4f);
            Assert.AreEqual(0.4f, MusouRunRules.VolleyDamageScale(1), 1e-4f);
            Assert.Less(MusouRunRules.VolleyDamageScale(3), MusouRunRules.VolleyDamageScale(6));
            Assert.AreEqual(1.4f, MusouRunRules.AwakeningDamage, 1e-4f);
        }

        [Test]
        public void MusouStageFollowsAreaWithWaveHeaviest()
        {
            Assert.AreEqual(0, MusouRunRules.StageOfArea(0));
            Assert.AreEqual(1, MusouRunRules.StageOfArea(1));
            Assert.AreEqual(2, MusouRunRules.StageOfArea(2));
            Assert.AreEqual(3, MusouRunRules.StageOfArea(3)); // ④大群の波（塔跡）
            Assert.AreEqual(2, MusouRunRules.StageOfArea(MusouRunRules.BossArea)); // 使徒の広場は一段軽く
        }

        [Test]
        public void MusouSpawnDistanceStaysInRangeAndVariationsAreStable()
        {
            Assert.AreEqual(20f, MusouRunRules.SpawnDistance(-1f));
            Assert.AreEqual(27.5f, MusouRunRules.SpawnDistance(0.5f));
            Assert.AreEqual(35f, MusouRunRules.SpawnDistance(2f));
            Assert.AreEqual(MusouRunRules.UnitSpread(11, 3), MusouRunRules.UnitSpread(11, 3));
            Assert.AreNotEqual(MusouRunRules.UnitSpread(11, 3), MusouRunRules.UnitSpread(12, 3));
        }

        [Test]
        public void MusouFieldGruntsChaseUntilLeftBehindThenRecycle()
        {
            // 湧いた群れ（20〜35m 先）は必ず追ってくる。置き去りの距離を超えたら追うのをやめ、回収される（両者は排他）。
            Assert.IsTrue(MusouRunRules.FieldChases(MusouRunRules.SpawnFar));
            Assert.IsFalse(MusouRunRules.LeftBehind(MusouRunRules.SpawnFar));
            Assert.Greater(MusouRunRules.LeftBehindDistance, MusouRunRules.SpawnFar + 5f);
            float beyond = MusouRunRules.LeftBehindDistance + 0.1f;
            Assert.IsFalse(MusouRunRules.FieldChases(beyond));
            Assert.IsTrue(MusouRunRules.LeftBehind(beyond));
        }

        [Test]
        public void MusouPopupShowsKillMarkerWithoutScaling()
        {
            // 必ず倒す印（9999）は 10 倍・会心を掛けず 9999 のまま。普通の威力は 10 倍になる。
            Assert.AreEqual(9999f, MusouRunRules.PopupDamage(9999f, 1f, 0f, out bool critical));
            Assert.IsFalse(critical);
            Assert.AreEqual(80f, MusouRunRules.PopupDamage(8f, 0.5f, 1f, out _), 1e-3f);
        }

        [Test]
        public void MusouGaugeDoesNotChargeWhileAwakened()
        {
            Assert.AreEqual(3 * MusouRunRules.AwakeningGaugePerKill, MusouRunRules.GaugeFromKills(3, false), 1e-5f);
            Assert.AreEqual(0f, MusouRunRules.GaugeFromKills(3, true));
            Assert.AreEqual(0f, MusouRunRules.GaugeFromKills(0, false));
        }

        [Test]
        public void AwakeningExtendsOnlyUntilSixteenSecondsFromStart()
        {
            var awakening = new MusouAwakening();
            awakening.Start(true);
            awakening.Tick(2f);
            awakening.AddKills(10);
            Assert.AreEqual(MusouRunRules.AwakeningSeconds - 2f + 10 * MusouRunRules.AwakeningKillExtension, awakening.Remaining, 0.001f);
            awakening.AddKills(500);
            Assert.AreEqual(MusouRunRules.AwakeningMaximum - 2f, awakening.Remaining, 0.001f);
            Assert.Less(MusouRunRules.TravelTargetScore(7f, 1f), MusouRunRules.TravelTargetScore(1f, -1f));
        }

        [Test]
        public void MusouAwakeningFadesAndCannotRestartWhileActive()
        {
            var awakening = new MusouAwakening();
            Assert.IsFalse(awakening.Start(false));
            Assert.IsTrue(awakening.Start(true));
            awakening.Tick(MusouRunRules.AwakeningSeconds - 0.5f);
            Assert.AreEqual(0.5f, awakening.Glow);
            Assert.IsFalse(awakening.Start(true));
            awakening.Tick(0.5f);
            Assert.IsFalse(awakening.Active);
        }

        [Test]
        public void MusouRunOpensBossRouteOnlyAfterGeneralDefeat()
        {
            using var encounter = new EncounterModel();
            encounter.EnableMusouRun();
            encounter.Begin(0, new[] { "平原の拠点" });
            encounter.ReportCaptured(0, Vector3.zero);
            Assert.IsFalse(encounter.BossUnlocked.CurrentValue);
            encounter.ReportGeneral(GeneralEventKind.Defeated, "機騎士", Vector3.zero);
            Assert.IsTrue(encounter.BossUnlocked.CurrentValue);
        }

        [Test]
        public void MusouCaptainLeavesBeforeTheNextScheduledArrival()
        {
            var clock = new MusouCaptainClock();
            clock.Tick(104f);
            Assert.IsFalse(clock.Ready);
            clock.Tick(1f);
            Assert.IsTrue(clock.Ready);
            clock.Spawned();
            clock.Tick(55f);
            Assert.IsTrue(clock.Expired);
            Assert.IsFalse(clock.Ready);
            clock.Tick(50f);
            Assert.IsTrue(clock.Ready);
        }

        [Test]
        public void MusouObjectivesCanBothSucceed()
        {
            var battle = new MusouBattlefield();
            battle.Tick(MusouBattlefield.StartDelay - 1f);
            Assert.IsFalse(battle.Started);
            battle.Tick(1f);
            Assert.IsTrue(battle.Defending);
            Assert.AreEqual(180f, battle.Remaining);
            battle.DefeatGateGuard();
            for (int i = 0; i < MusouBattlefield.DefenseQuota; i++) battle.DefeatAttacker();
            battle.Tick(180f);
            Assert.IsTrue(battle.BeaconSaved);
            Assert.IsFalse(battle.BeaconLost);
            Assert.IsTrue(battle.GateClosed);
            Assert.IsFalse(battle.GateOverrun);
        }

        [Test]
        public void MusouBeaconLossDoesNotPreventClosingOverrunGate()
        {
            var battle = new MusouBattlefield();
            battle.Tick(MusouBattlefield.StartDelay + 179f);
            Assert.IsTrue(battle.Defending);
            battle.Tick(1f);
            Assert.IsTrue(battle.BeaconLost);
            Assert.IsTrue(battle.GateOverrun);
            for (int i = 0; i < MusouBattlefield.DefenseQuota; i++) battle.DefeatAttacker();
            Assert.IsFalse(battle.BeaconSaved);
            battle.DefeatGateGuard();
            Assert.IsTrue(battle.GateClosed);
            Assert.IsFalse(battle.GateOverrun);
        }

        [Test]
        public void Camp_CommanderAfterRequiredKillsThenCapture()
        {
            var camp = new BaseCampModel(3);
            Assert.AreEqual(3, camp.KillsRemaining);
            camp.OnGarrisonKilled();
            camp.OnGarrisonKilled();
            Assert.IsFalse(camp.ConsumeCommanderRequest(), "規定数まではまだ兵長は出ない");
            camp.OnGarrisonKilled();
            Assert.IsTrue(camp.ConsumeCommanderRequest(), "3 体目で兵長を呼ぶ");
            Assert.IsFalse(camp.ConsumeCommanderRequest(), "呼ぶのは 1 回だけ");
            camp.OnCommanderSpawned();
            Assert.AreEqual(BaseCampState.CommanderOut, camp.State);
            Assert.AreEqual(0, camp.KillsRemaining);
            camp.OnGarrisonKilled(); // 兵長が出た後の守備隊は数えない
            Assert.IsTrue(camp.OnCommanderKilled());
            Assert.IsTrue(camp.IsCaptured);
            Assert.IsFalse(camp.OnCommanderKilled(), "制圧は 1 回だけ");
        }

        [Test]
        public void Camp_RetryWhenCommanderCouldNotSpawn()
        {
            var camp = new BaseCampModel(1);
            camp.OnGarrisonKilled();
            Assert.IsTrue(camp.ConsumeCommanderRequest());
            camp.RetryCommander(); // プールが空だった
            Assert.IsTrue(camp.ConsumeCommanderRequest(), "次のフレームにもう一度頼む");
        }

        [Test]
        public void Camp_CommanderKilledBeforeAppearingIsIgnored()
        {
            var camp = new BaseCampModel(2);
            Assert.IsFalse(camp.OnCommanderKilled(), "兵長が出る前は制圧にならない");
            Assert.AreEqual(BaseCampState.Hostile, camp.State);
        }

        [Test]
        public void Encounter_BasesUnlockBossOnlyWhenAllCaptured()
        {
            var e = new EncounterModel();
            e.Begin(50, new[] { "西", "東" });
            Assert.IsFalse(e.BossUnlocked.CurrentValue);
            Assert.AreEqual(0, e.Quota, "拠点があれば撃破数の規定数は使わない");
            for (int i = 0; i < 100; i++) e.AddKill();
            Assert.IsFalse(e.BossUnlocked.CurrentValue, "撃破数では開かない");

            var events = new List<BaseCampEventKind>();
            using var sub = R3.ObservableSubscribeExtensions.Subscribe(e.BaseEvents, ev => events.Add(ev.Kind));
            e.ReportCommanderAppeared(0, Vector3.zero);
            e.ReportCaptured(0, Vector3.zero);
            Assert.AreEqual(1, e.BasesCaptured.CurrentValue);
            Assert.IsFalse(e.BossUnlocked.CurrentValue);
            e.ReportCaptured(1, Vector3.zero);
            Assert.IsTrue(e.BossUnlocked.CurrentValue, "全部制圧で門が開く");
            CollectionAssert.AreEqual(new[] { BaseCampEventKind.CommanderAppeared, BaseCampEventKind.Captured, BaseCampEventKind.Captured }, events);
            e.Dispose();
        }

        [Test]
        public void Encounter_WithoutBasesUsesKillQuota()
        {
            var e = new EncounterModel();
            e.Begin(2);
            Assert.AreEqual(0, e.BasesTotal.CurrentValue);
            e.AddKill();
            Assert.IsFalse(e.BossUnlocked.CurrentValue);
            e.AddKill();
            Assert.IsTrue(e.BossUnlocked.CurrentValue);
            e.Dispose();
        }

        [Test]
        public void Encounter_StatusChangeBumpsVersionOnlyWhenChanged()
        {
            var e = new EncounterModel();
            e.Begin(0, new[] { "西" });
            int v = e.BasesVersion.CurrentValue;
            e.SetBaseStatus(0, BaseCampState.Hostile, 5);
            Assert.AreEqual(v + 1, e.BasesVersion.CurrentValue);
            e.SetBaseStatus(0, BaseCampState.Hostile, 5);
            Assert.AreEqual(v + 1, e.BasesVersion.CurrentValue, "同じ値なら描き直さない");
            Assert.AreEqual(5, e.Bases[0].KillsRemaining);
            e.Dispose();
        }

        [Test]
        public void Aggro_GarrisonOnlyNearItsCampFieldWithinPlain()
        {
            var centers = new List<Vector3> { new Vector3(-16f, 0f, -12f), new Vector3(17f, 0f, -2f) };
            var aggro = new List<float> { 14f, 14f };
            var field = Vector3.zero;
            var nearWest = new Vector3(-10f, 3f, -12f);
            Assert.IsTrue(GruntAggro.IsEngaged(nearWest, 0, centers, aggro, field, 36f), "西の守備隊は西の近くで襲う（高さは見ない）");
            Assert.IsFalse(GruntAggro.IsEngaged(nearWest, 1, centers, aggro, field, 36f), "東の守備隊は持ち場で待つ");
            Assert.IsTrue(GruntAggro.IsEngaged(nearWest, -1, centers, aggro, field, 36f), "平原の雑魚は平原の中なら襲う");
            Assert.IsFalse(GruntAggro.IsEngaged(new Vector3(0f, 8f, -80f), -1, centers, aggro, field, 36f), "平原の外へは追わない");
        }

        [Test]
        public void Chase_NoticesNearAndGivesUpFarWithGap()
        {
            Assert.IsFalse(GruntAggro.KeepChasing(false, 17f, 15f, 20f), "追っていない雑魚は 15m より遠いと気づかない");
            Assert.IsTrue(GruntAggro.KeepChasing(false, 14f, 15f, 20f), "15m 以内で気づく");
            Assert.IsTrue(GruntAggro.KeepChasing(true, 18f, 15f, 20f), "追っている雑魚は 20m までは追い続ける（境目で行ったり来たりしない）");
            Assert.IsFalse(GruntAggro.KeepChasing(true, 21f, 15f, 20f), "20m より離されたら諦める");
            Assert.IsTrue(GruntAggro.KeepChasing(false, 100f, 0f, 20f), "気づく距離 0 なら距離で絞らない");
        }

        [Test]
        public void ObjectiveText_ShowsEachCampState()
        {
            var bases = new List<BaseCampStatus>
            {
                new BaseCampStatus("西の拠点", BaseCampState.Captured, 0),
                new BaseCampStatus("東の拠点", BaseCampState.CommanderOut, 0),
                new BaseCampStatus("北の拠点", BaseCampState.Hostile, 5, discovered: true),
            };
            string text = BaseObjectiveText.Build(bases);
            StringAssert.StartsWith("拠点 1 / 3", text);
            StringAssert.Contains("西の拠点　制圧", text);
            StringAssert.Contains("東の拠点　拠点兵長 出現", text);
            StringAssert.Contains("北の拠点　あと 5 体", text);

            var unknown = new List<BaseCampStatus> { new BaseCampStatus("東の拠点", BaseCampState.Hostile, 8) };
            string u = BaseObjectiveText.Build(unknown);
            StringAssert.StartsWith("拠点 0 / 1", u, "拠点がいくつあるかは最初から分かる");
            StringAssert.Contains("東の拠点　未発見", u);
            StringAssert.DoesNotContain("あと", u, "残りの敵の数は見つけるまで出さない");

            var all = new List<BaseCampStatus> { new BaseCampStatus("西の拠点", BaseCampState.Captured, 0) };
            StringAssert.Contains("全拠点制圧", BaseObjectiveText.Build(all));
            StringAssert.Contains("門が開いた", BaseObjectiveText.Build(all), "既定（第 1 章）は門が開く");
            StringAssert.Contains("港の守りが崩れた", BaseObjectiveText.Build(all, "港の守りが崩れた"), "章ごとの文言（第 2 章）");
            Assert.AreEqual(string.Empty, BaseObjectiveText.Build(new List<BaseCampStatus>()));
        }

        // ---------------------------------------------------------------- 拠点ごとの決まり（第 2 章）

        [Test]
        public void TideCamp_KillsDoNotCountWhilePaused()
        {
            // 潮の拠点：楔が水に浸かっている間は倒しても数えない。潮が引けば数え始める。
            var camp = new BaseCampModel(2) { KillsPaused = true };
            camp.OnGarrisonKilled();
            camp.OnGarrisonKilled();
            Assert.AreEqual(2, camp.KillsRemaining, "潮が守っている間は減らない");
            Assert.IsFalse(camp.ConsumeCommanderRequest());
            camp.KillsPaused = false;
            camp.OnGarrisonKilled();
            camp.OnGarrisonKilled();
            Assert.IsTrue(camp.ConsumeCommanderRequest(), "潮が引いたら普通の拠点");
        }

        [Test]
        public void BeaconCamp_RaisedAddsRequiredKills()
        {
            var camp = new BaseCampModel(4);
            camp.OnGarrisonKilled();
            camp.AddRequiredKills(6);
            Assert.AreEqual(9, camp.KillsRemaining, "増援で兵長までの数が増える");
            camp.OnCommanderSpawned();
            camp.AddRequiredKills(6);
            Assert.AreEqual(0, camp.KillsRemaining, "兵長が出た後は増えない");
        }

        [Test]
        public void BeaconTimer_BurnsWhenEngagedAndRaisesAfterSeconds()
        {
            var t = new BeaconTimer(10f);
            Assert.IsFalse(t.Tick(5f, engaged: false));
            Assert.AreEqual(BeaconTimer.Phase.Idle, t.State, "踏み込むまでは火が入らない");
            Assert.IsFalse(t.Tick(4f, engaged: true));
            Assert.AreEqual(BeaconTimer.Phase.Burning, t.State);
            Assert.AreEqual(0.4f, t.Progress, 1e-4f);
            Assert.IsFalse(t.Tick(5f, engaged: false), "離れても燃え続ける");
            Assert.IsTrue(t.Tick(1.5f, engaged: false), "時間切れで狼煙が上がる（その瞬間だけ true）");
            Assert.AreEqual(BeaconTimer.Phase.Raised, t.State);
            Assert.IsFalse(t.Tick(1f, engaged: true));
            Assert.IsFalse(t.Destroy(), "上がった後は壊しても戻らない");
        }

        [Test]
        public void BeaconTimer_DestroyStopsIt_EvenBeforeLit()
        {
            var t = new BeaconTimer(10f);
            Assert.IsTrue(t.Destroy(), "燃える前でも壊せる（先回り）");
            Assert.IsFalse(t.Tick(20f, engaged: true));
            Assert.AreEqual(BeaconTimer.Phase.Destroyed, t.State);
            Assert.IsFalse(t.Destroy(), "壊れた瞬間は 1 回だけ");
        }

        [Test]
        public void ObjectiveText_ShowsRuleNote()
        {
            var bases = new List<BaseCampStatus>
            {
                new BaseCampStatus("市場の拠点", BaseCampState.Hostile, 10, discovered: true, note: "澱の柱が水に沈んでいる。水門を開いて潮を引かせろ"),
            };
            string text = BaseObjectiveText.Build(bases);
            StringAssert.Contains("市場の拠点　あと 10 体", text);
            StringAssert.Contains("澱の柱が水に沈んでいる", text);

            var e = new EncounterModel();
            e.Begin(0, new[] { "倉庫街の拠点" });
            int v = e.BasesVersion.CurrentValue;
            e.SetBaseStatus(0, BaseCampState.Hostile, 0, "狼煙まで 30 秒");
            e.SetBaseStatus(0, BaseCampState.Hostile, 0, "狼煙まで 29 秒");
            Assert.AreEqual(v + 2, e.BasesVersion.CurrentValue, "決まりの様子が変わるたびに HUD へ知らせる");
            Assert.AreEqual("狼煙まで 29 秒", e.Bases[0].Note);
        }

        [Test]
        public void Encounter_DiscoveryFlag()
        {
            var e = new EncounterModel();
            e.Begin(0, new[] { "西の拠点", "東の拠点" });
            Assert.IsFalse(e.Bases[0].Discovered);
            e.MarkBaseDiscovered(0);
            Assert.IsTrue(e.Bases[0].Discovered);
            e.SetBaseStatus(0, BaseCampState.Hostile, 4);
            Assert.IsTrue(e.Bases[0].Discovered, "様子が変わっても見つけた印は残る");
            e.SetBaseStatus(1, BaseCampState.CommanderOut, 0);
            Assert.IsTrue(e.Bases[1].Discovered, "兵長が出た拠点＝そこで戦っている");
        }

        [Test]
        public void MusouNextPlaza_PointsOneAheadAndNamesIt()
        {
            // 方角の帯の「次の目的地」：今いる広場の 1 つ先。最後（聖骸）の先は無い。
            Assert.AreEqual(1, MusouRunRules.NextPlaza(0));
            Assert.AreEqual(-1, MusouRunRules.NextPlaza(MusouRunRules.PlazaCount - 1));
            Assert.AreEqual("エリア 2", MusouRunRules.PlazaLabel(1));
            Assert.AreEqual("使徒の広場", MusouRunRules.PlazaLabel(MusouRunRules.BossArea));
            Assert.AreEqual("聖骸", MusouRunRules.PlazaLabel(MusouRunRules.BossArea + 1));
        }
    }
}

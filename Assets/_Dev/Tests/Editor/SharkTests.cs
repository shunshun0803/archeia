using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Fortress;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 第 5 章④ 最後のボス「テュポーン」（サメ）の純粋ロジック（SharkLogic.cs）と、水中の形態の「潜る → 背びれ → 飛び出す」の流れ（BossModel）の単体テスト。
    /// シーン・Presenter は触らず、形態の切り替わり・嵐の居座り・避雷針の痺れ・甲板の沈み・島の逸らし・雷の道・雷を呼ぶ位置を確かめる。
    /// </summary>
    public class SharkTests
    {
        // ---------------------------------------------------------------- 形態

        [Test]
        public void Phase_AdvancesAtThresholds_AndNeverGoesBack()
        {
            var t = new SharkPhaseTracker();
            Assert.AreEqual(SharkPhase.Land, t.Phase);
            Assert.IsFalse(t.Advance(0.7f, out _), "60% より上は陸の形態のまま");
            Assert.IsTrue(t.Advance(SharkRules.StormThreshold, out var e1));
            Assert.AreEqual(SharkPhase.Storm, e1, "HP 60% で嵐の形態");
            Assert.IsFalse(t.Advance(0.45f, out _), "同じ形態の間は知らせない");
            Assert.IsTrue(t.Advance(SharkRules.SunkThreshold, out var e2));
            Assert.AreEqual(SharkPhase.Sunk, e2, "HP 30% で甲板が沈む");
            Assert.IsFalse(t.Advance(0.9f, out _), "HP が戻っても形態は戻らない");
            Assert.AreEqual(SharkPhase.Sunk, t.Phase);
            t.Reset();
            Assert.AreEqual(SharkPhase.Land, t.Phase, "やり直しで陸の形態へ");
        }

        [Test]
        public void Phase_OneBigHitStillEntersEachPhaseInOrder()
        {
            var t = new SharkPhaseTracker();
            Assert.IsTrue(t.Advance(0.2f, out var first));
            Assert.AreEqual(SharkPhase.Storm, first, "70% から一撃で 20% になっても、まず嵐");
            Assert.IsTrue(t.Advance(0.2f, out var second));
            Assert.AreEqual(SharkPhase.Sunk, second, "次の呼び出しで水中の形態");
            Assert.IsFalse(t.Advance(0.2f, out _));
        }

        // ---------------------------------------------------------------- 嵐の居座り

        [Test]
        public void StormLock_RampsToAltarAndStays()
        {
            var m = new StormLockModel();
            Assert.AreEqual(0f, m.Weight);
            m.SetLocked(true);
            m.Tick(SharkRules.StormLockSeconds * 0.5f);
            Assert.AreEqual(0.5f, m.Weight, 1e-4f, "半分の時間で重み 0.5");
            m.Tick(SharkRules.StormLockSeconds);
            Assert.AreEqual(1f, m.Weight, 1e-4f, "寄りきったら 1 のまま（居座る）");
            m.Tick(100f);
            Assert.AreEqual(1f, m.Weight, 1e-4f);

            var orbit = new Vector2(80f, -40f);
            var altar = new Vector2(0f, 182f);
            Assert.AreEqual(orbit, StormLockModel.Blend(orbit, altar, 0f), "重み 0 は軌道のまま");
            Assert.AreEqual(altar, StormLockModel.Blend(orbit, altar, 1f), "重み 1 は祭壇の中心");
            Assert.AreEqual(altar, StormLockModel.Blend(new Vector2(-100f, 3f), altar, 1f), "どの軌道の位置からでも祭壇の上に居座る");
            m.SetLocked(false);
            m.Tick(SharkRules.StormLockSeconds * 2f);
            Assert.AreEqual(0f, m.Weight, 1e-4f, "解けると軌道へ戻る");
            m.Snap(true);
            Assert.AreEqual(1f, m.Weight);
        }

        [Test]
        public void StormEye_LockedOnAltar_StrikesStayInsideZone()
        {
            // 嵐の目が祭壇に居座ると、祭壇の避雷針（中心から 19m）は常に落雷の範囲（60m）の中＝雷が降り続ける。
            var altar = new Vector2(0f, 182f);
            var rodTops = new List<Vector3>
            {
                new Vector3(-15f, 15f, 171f), new Vector3(15f, 15f, 171f), new Vector3(-15f, 15f, 193f), new Vector3(15f, 15f, 193f),
            };
            foreach (var top in rodTops) Assert.IsTrue(StormEyeModel.InZone(altar, top));
            var rng = new System.Random(3);
            int rods = 0;
            for (int i = 0; i < 40; i++)
            {
                var t = StrikeTargeting.Choose(altar, rodTops, new List<Vector3>(), new Vector3(0f, 1.5f, 170f), false, false, Vector3.zero, rng);
                if (t.Kind == StrikeKind.Rod) rods++;
            }
            Assert.Greater(rods, 15, "雷は祭壇の避雷針へ集まる（約 70%）");
        }

        // ---------------------------------------------------------------- 避雷針の痺れ

        [Test]
        public void RodShock_ShocksWhenSharkIsClose()
        {
            var m = new RodShockModel();
            var rod = new Vector3(15f, 15f, 193f);
            var near = new Vector3(15f + 4f, 1.5f, 193f);
            var r = m.Evaluate(near, rod, vulnerable: true, poiseRatio: 0.9f, now: 10f);
            Assert.AreEqual(RodShockKind.Stagger, r.Kind, "体勢が残っていれば大きなよろめき");
            Assert.AreEqual(SharkRules.RodShockPoiseRatio, r.PoiseRatio, 1e-4f);
            Assert.Greater(r.DamageRatio, 0f);
        }

        [Test]
        public void RodShock_KnocksDownWhenPoiseIsLow()
        {
            var m = new RodShockModel();
            var rod = new Vector3(0f, 15f, 0f);
            var r = m.Evaluate(new Vector3(3f, 0f, 0f), rod, true, SharkRules.RodShockKnockdownPoise, 5f);
            Assert.AreEqual(RodShockKind.Knockdown, r.Kind, "体勢が半分以下なら必ずダウン");
        }

        [Test]
        public void RodShock_NotWhenFarOrUnavailableOrCoolingDown()
        {
            var m = new RodShockModel();
            var rod = new Vector3(0f, 15f, 0f);
            Assert.IsFalse(m.Evaluate(new Vector3(SharkRules.RodShockRadius + 1f, 0f, 0f), rod, true, 0.9f, 1f).Shocked, "6m より遠い");
            Assert.IsFalse(m.Evaluate(new Vector3(1f, 0f, 0f), rod, false, 0.9f, 1f).Shocked, "空中・水中・ダウン中は痺れない");
            Assert.IsTrue(m.Evaluate(new Vector3(1f, 0f, 0f), rod, true, 0.9f, 2f).Shocked);
            Assert.IsFalse(m.Evaluate(new Vector3(1f, 0f, 0f), rod, true, 0.9f, 2f + SharkRules.RodShockCooldown - 0.1f).Shocked, "連続では痺れない");
            Assert.IsTrue(m.Evaluate(new Vector3(1f, 0f, 0f), rod, true, 0.9f, 2f + SharkRules.RodShockCooldown + 0.1f).Shocked, "間隔が空けばまた痺れる");
            m.Reset();
            Assert.IsTrue(m.Evaluate(new Vector3(1f, 0f, 0f), rod, true, 0.9f, 2f).Shocked, "やり直しでクールダウンも戻る");
        }

        // ---------------------------------------------------------------- 甲板が沈む

        [Test]
        public void DeckSink_TakesAboutThreeSecondsAndDropsMonotonically()
        {
            var d = new DeckSinkModel();
            d.Tick(1f);
            Assert.AreEqual(0f, d.Drop, "始めるまで沈まない");
            d.Start();
            float last = 0f;
            for (int i = 0; i < 30; i++)
            {
                d.Tick(0.1f);
                Assert.GreaterOrEqual(d.Drop, last, "沈む量は減らない");
                last = d.Drop;
            }
            Assert.IsTrue(d.Done, "3 秒で沈みきる");
            Assert.AreEqual(SharkRules.DeckDrop, d.Drop, 1e-3f);
            d.Reset();
            Assert.IsFalse(d.Started);
            Assert.AreEqual(0f, d.Drop);
        }

        // ---------------------------------------------------------------- 水中の形態

        static BossSettings Base()
        {
            var s = BossSettings.Default;
            s.ObserveSeconds = new Vector2(0.2f, 0.2f);
            s.FlightChance = 0f;
            s.EntranceFromSky = false;
            s.StrafeChance = 0f;
            s.MaxHp = 1000f;
            return s;
        }

        static List<BossAttackDefinition> Moves() => new()
        {
            new BossAttackDefinition
            {
                Name = "Bite", StateName = "SH_Attack1", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 60),
                Weight = 1, TrackUntil = 0.3f, TrackTurnSpeed = 180, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "Head", Window = new Vector2(0.4f, 0.6f), Damage = 20 } },
            },
        };

        [Test]
        public void SwimTuning_MakesASwimmerThatBurrowsAndSurfaces()
        {
            var land = Base();
            Assert.IsFalse(SharkSwimTuning.IsSwimmer(land), "陸の形態は泳がない");
            var swim = SharkSwimTuning.Apply(land);
            Assert.IsTrue(SharkSwimTuning.IsSwimmer(swim));
            Assert.Less(swim.LeapAltitude, 0f, "水へ潜る＝負の高さ");
            Assert.GreaterOrEqual(swim.LeapHangSeconds + swim.LeapFallSeconds, 1f, "背びれが近づく予告は 1 秒以上");
            Assert.GreaterOrEqual(swim.LeapChain, 3, "続けて襲う");
            Assert.GreaterOrEqual(swim.LeapRecoverySeconds, 1.5f, "浮き上がった隙は長め（攻撃のチャンス）");
            Assert.AreEqual(SharkSwimTuning.WarningSeconds, swim.LeapHangSeconds + swim.LeapFallSeconds, 1e-4f);
            Assert.AreEqual(land.MaxHp, swim.MaxHp, "HP などは変えない");
        }

        [Test]
        public void SwimCycle_DivesHidesBurstsAndLeavesAWindow()
        {
            var s = Base();
            var model = new BossModel();
            model.Initialize(s, Moves(), seed: 1);
            try
            {
                const float dt = 0.1f;
                void Tick(float nt = -1f) => model.Tick(new BossSenses(4f, 0f, nt), dt);
                Tick();
                Tick(0.95f); // 咆哮 → 様子見
                var swim = SharkSwimTuning.Apply(s);
                model.ReplaceSettings(swim);
                Assert.AreEqual(swim.LeapChance, model.CurrentSettings.LeapChance, "戦闘の途中で調整値が差し替わる");

                for (int i = 0; i < 200 && model.State.CurrentValue != BossState.Leap; i++) Tick(model.State.CurrentValue == BossState.Attack ? 0.95f : -1f);
                Assert.AreEqual(BossState.Leap, model.State.CurrentValue, "水中の形態では隙のたびに潜る");
                Assert.AreEqual(BossModel.AnimLeapStart, model.Animation);

                Tick(swim.LeapTakeOffPoint + 0.01f); // 踏み切り＝潜り始め
                Assert.IsTrue(model.IsAirborne, "潜っている間は押し合い・体勢の削れなし");
                int aim = model.LeapAimSerial;
                for (int i = 0; i < 20 && model.LeapAimSerial == aim; i++) Tick();
                Assert.AreEqual(aim + 1, model.LeapAimSerial, "潜りきって狙いを決める（背びれ・泡の輪の予告の始まり）");
                Assert.IsTrue(model.IsVanished, "水の中では斬れない");
                Assert.Less(model.CurrentAltitude, -1f, "体は水面の下");
                Assert.IsFalse(model.ApplyDamage(50f, 50f));
                Assert.AreEqual(swim.LeapHangSeconds + swim.LeapFallSeconds, model.LeapWarningSeconds, 1e-4f, "予告の長さ＝背びれが近づく時間");

                int impact = model.LeapImpactSerial;
                for (int i = 0; i < 60 && model.LeapImpactSerial == impact; i++) Tick();
                Assert.AreEqual(impact + 1, model.LeapImpactSerial, "足元から飛び出して衝撃波");
                Assert.AreEqual(0f, model.CurrentAltitude, 1e-3f);
                Assert.IsFalse(model.IsVanished);
                Tick(0.95f);
                Assert.AreEqual(BossState.Recover, model.State.CurrentValue, "飛び出した後は隙");
                Assert.IsTrue(model.ApplyDamage(10f, 0f), "浮き上がっている間は斬れる");
            }
            finally { model.Dispose(); }
        }

        // ---------------------------------------------------------------- 背びれ・島

        [Test]
        public void FinPath_StartsAtStartEndsAtTargetAndAccelerates()
        {
            var a = new Vector3(0f, 0f, 0f);
            var b = new Vector3(0f, 0f, 20f);
            Assert.AreEqual(0f, Vector3.Distance(a, FinPath.Position(a, b, 0f, 1.6f)), 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(b, FinPath.Position(a, b, 1.6f, 1.6f)), 1e-3f, "予告の終わりに足元へ着く");
            float firstHalf = Vector3.Distance(a, FinPath.Position(a, b, 0.8f, 1.6f));
            Assert.Less(firstHalf, 10f, "前半はゆっくり（近づくほど速い）");
            Assert.IsTrue(FinPath.Visible(0.5f, 1.6f));
            Assert.IsFalse(FinPath.Visible(1.55f, 1.6f), "飛び出す直前には水面から消える");
        }

        [Test]
        public void Island_RetargetsBurstAwayFromPlayerOnIsland()
        {
            var islands = new List<Vector3> { new Vector3(-15f, 3f, 171f), new Vector3(15f, 3f, 171f) };
            const float half = 3.6f, water = 2f;
            var onDeckAtWater = new Vector3(0f, 1.2f, 182f);
            Assert.IsFalse(IslandMath.OnIsland(islands, half, onDeckAtWater, water), "水の中（足が水面より低い）は島の上ではない");
            Assert.AreEqual(onDeckAtWater, IslandMath.Retarget(islands, half, onDeckAtWater, water), "島の上でなければ足元のまま");

            var onIsland = new Vector3(-15.5f, 3f, 171.2f);
            Assert.IsTrue(IslandMath.OnIsland(islands, half, onIsland, water));
            var t = IslandMath.Retarget(islands, half, onIsland, water);
            float away = Vector2.Distance(new Vector2(t.x, t.z), new Vector2(onIsland.x, onIsland.z));
            Assert.Greater(away, SharkSwimTuning.Apply(BossSettings.Default).LeapBlastRadius,
                           "島の真ん中付近にいれば、飛び出しの爆風は届かない所へ逸れる");
            Assert.AreEqual(water, t.y, 1e-4f, "狙いは水面");
        }

        // ---------------------------------------------------------------- 雷の道・雷を呼ぶ

        [Test]
        public void LightningTrail_LaysSpacedPointsExpiresAndTicksDamage()
        {
            var tr = new LightningTrail();
            Assert.IsTrue(tr.Lay(new Vector3(0f, 0f, 0f), 0f));
            Assert.IsFalse(tr.Lay(new Vector3(0.5f, 0f, 0f), 0.1f), "近すぎる所には敷かない");
            Assert.IsTrue(tr.Lay(new Vector3(SharkRules.TrailSpacing + 0.1f, 0f, 0f), 0.2f));
            Assert.AreEqual(2, tr.Count);

            var on = new Vector3(0.5f, 0f, 0.5f);
            Assert.IsTrue(tr.TryTick(on, 0.3f), "道の上に立つとダメージ");
            Assert.IsFalse(tr.TryTick(on, 0.4f), "間隔が空くまでは入らない");
            Assert.IsTrue(tr.TryTick(on, 0.3f + SharkRules.TrailTickSeconds + 0.01f), "0.5 秒おきに継続ダメージ");
            Assert.IsFalse(tr.TryTick(new Vector3(30f, 0f, 30f), 5f), "離れていれば入らない");

            tr.Expire(SharkRules.TrailLifetime + 1f);
            Assert.AreEqual(0, tr.Count, "3.5 秒で消える");
            Assert.IsFalse(tr.Touching(on, SharkRules.TrailLifetime + 1f));
        }

        [Test]
        public void StrikeCall_ThreeToFiveStrikesAroundThePlayer()
        {
            var rng = new System.Random(11);
            var center = new Vector3(2f, 1.5f, 180f);
            for (int k = 0; k < 20; k++)
            {
                int n = StrikeCallPattern.CountFor(rng);
                Assert.That(n, Is.InRange(SharkRules.CallMin, SharkRules.CallMax));
                var pts = StrikeCallPattern.Points(center, SharkRules.CallRadius, n, rng);
                Assert.AreEqual(n, pts.Count);
                foreach (var p in pts)
                    Assert.LessOrEqual(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(center.x, center.z)), SharkRules.CallRadius + 1e-3f);
                Assert.Less(Vector2.Distance(new Vector2(pts[0].x, pts[0].z), new Vector2(center.x, center.z)), SharkRules.CallRadius * 0.3f, "1 本は足元に近い");
            }
            Assert.Less(StrikeCallPattern.DelayOf(0), StrikeCallPattern.DelayOf(1), "1 本ずつ遅らせる");
        }
    }
}

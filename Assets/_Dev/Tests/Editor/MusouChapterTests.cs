using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TinkerTinker.Audio;
using TinkerTinker.Grunt;
using TinkerTinker.Perks;

namespace TinkerTinker.Tests.Editor
{
    /// <summary>
    /// 章ごとの無双データ化（MusouChapterLayout / MusouAreaProgress / ChapterBuilds / AudioDirector）の単体テスト。
    /// 第 1 章の既存挙動との完全一致と、3 エリア章・4 エリア章での可変動作を検証する。
    /// </summary>
    public sealed class MusouChapterTests
    {
        [Test]
        public void Chapter1Layout_MatchesLegacyMusouRunRules()
        {
            var layout = MusouChapterLayout.Chapter1;
            Assert.AreEqual(MusouRunRules.AreaCount, layout.AreaCount);
            Assert.AreEqual(MusouRunRules.BossArea, layout.BossArea);
            Assert.AreEqual(MusouRunRules.PlazaCount, layout.PlazaCount);
            Assert.AreEqual(MusouRunRules.WavePlaza, layout.WavePlaza);

            for (int i = 0; i < layout.AreaCount; i++)
            {
                Assert.AreEqual(MusouRunRules.AreaTarget(i), layout.AreaTarget(i), $"Area {i}");
                Assert.AreEqual(MusouRunRules.StageOfArea(i), layout.StageOfArea(i), $"Stage {i}");
            }
            Assert.AreEqual(MusouRunRules.StageOfArea(MusouRunRules.BossArea), layout.StageOfArea(layout.BossArea));

            for (int i = 0; i < layout.PlazaCount; i++)
            {
                Assert.AreEqual(MusouRunRules.PlazaAt(i), layout.PlazaAt(i), $"Plaza {i}");
                Assert.AreEqual(MusouRunRules.PlazaLabel(i), layout.PlazaLabel(i), $"Label {i}");
                Assert.AreEqual(MusouRunRules.NextPlaza(i), layout.NextPlaza(i), $"Next {i}");
            }
        }

        [Test]
        public void ThreeAreaChapter_ProgressesToApostleAndRelic()
        {
            // 第 2 章相当：3 エリア（160/180/200）→ 使徒（index 3）→ 聖骸（index 4）
            var layout = new MusouChapterLayout(
                new[] { 160, 180, 200 },
                new[] { (0f, -34f), (62f, -24f), (-66f, -24f), (0f, -48f), (0f, 108f) },
                wavePlaza: 2);

            Assert.AreEqual(3, layout.AreaCount);
            Assert.AreEqual(3, layout.BossArea);
            Assert.AreEqual(5, layout.PlazaCount);
            Assert.AreEqual(2, layout.WavePlaza);
            Assert.AreEqual("エリア 3", layout.PlazaLabel(2));
            Assert.AreEqual("使徒の広場", layout.PlazaLabel(3));
            Assert.AreEqual("聖骸", layout.PlazaLabel(4));
            Assert.AreEqual(-1, layout.NextPlaza(4));
            Assert.AreEqual(3, layout.StageOfArea(2), "3 エリア章の大群の波（エリア 3）も最大段階 3");
            Assert.AreEqual(2, layout.StageOfArea(3), "使徒の広場は一段軽く段階 2");

            var progress = new MusouAreaProgress();
            progress.Configure(layout);

            // エリア 1（160 体）
            Assert.AreEqual(160, progress.Remaining(0));
            Assert.IsFalse(progress.CanEnter(1, apostleDefeated: false));
            Assert.IsTrue(progress.Tick(160, 0.1f));
            Assert.IsTrue(progress.CanEnter(1, apostleDefeated: false));
            Assert.IsFalse(progress.CanEnter(2, apostleDefeated: false));

            // エリア 2（180 体）→ 途中で死んでやり直し
            progress.Enter(1, 160);
            Assert.AreEqual(180, progress.Remaining(160));
            progress.Restart(210);
            Assert.AreEqual(180, progress.Remaining(210), "死亡時は未制圧エリアの 0 からやり直し");
            Assert.IsTrue(progress.Tick(390, 0.1f));
            Assert.IsTrue(progress.CanEnter(2, apostleDefeated: false));

            // エリア 3（200 体）→ ラストラッシュ判定
            progress.Enter(2, 390);
            Assert.IsTrue(layout.IsLastRush(2, MusouRunRules.LastRushRemaining));
            Assert.IsFalse(layout.IsLastRush(3, 5), "使徒の広場ではラストラッシュにならない");
            Assert.IsTrue(progress.Tick(590, 0.1f));

            // 使徒の広場 → 撃破で聖骸へ
            Assert.IsTrue(progress.CanEnter(3, apostleDefeated: false));
            Assert.IsFalse(progress.CanEnter(4, apostleDefeated: false));
            Assert.IsTrue(progress.CanEnter(4, apostleDefeated: true));
        }

        [Test]
        public void ResolveMusouBgm_RespectsChapterWavePlaza()
        {
            // 3 エリア章（wavePlaza = 2）では広場 2 が MusouWave、広場 1 は MusouBattle
            Assert.AreEqual(BgmTrack.MusouBattle, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, plaza: 1, awakened: false, lastRush: false, wavePlaza: 2));
            Assert.AreEqual(BgmTrack.MusouWave, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, plaza: 2, awakened: false, lastRush: false, wavePlaza: 2));
            Assert.AreEqual(BgmTrack.MusouAwakening, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, plaza: 2, awakened: true, lastRush: false, wavePlaza: 2));
        }

        [Test]
        public void ChapterBuilds_AllSixChaptersHaveFourDistinctFamiliesAndCoverAllNine()
        {
            var chapters = new[]
            {
                ChapterBuilds.Chapter1,
                ChapterBuilds.Chapter2,
                ChapterBuilds.Chapter3,
                ChapterBuilds.Chapter4,
                ChapterBuilds.Chapter5,
                ChapterBuilds.Chapter6,
            };

            var counts = new Dictionary<PerkFamily, int>();
            for (int i = 0; i < chapters.Length; i++)
            {
                var set = chapters[i].ToList();
                Assert.AreEqual(4, set.Count, $"Chapter {i + 1} は 4 系統");
                Assert.AreEqual(4, set.Distinct().Count(), $"Chapter {i + 1} に重複なし");
                Assert.IsFalse(set.Contains(PerkFamily.Common), $"Chapter {i + 1} に Common を直接入れない");
                foreach (var f in set) counts[f] = counts.TryGetValue(f, out int c) ? c + 1 : 1;
            }

            var allNine = new[]
            {
                PerkFamily.Sky, PerkFamily.Afterglow, PerkFamily.Frost,
                PerkFamily.Wisp, PerkFamily.Berserk, PerkFamily.Thunder,
                PerkFamily.Fire, PerkFamily.Purify, PerkFamily.Steel,
            };
            foreach (var f in allNine)
            {
                Assert.IsTrue(counts.TryGetValue(f, out int c), $"{f} がどの章にも出ていない");
                Assert.That(c, Is.InRange(2, 3), $"{f} は 2〜3 章に出る設計（実測 {c}）");
            }
        }

        [Test]
        public void HarborMusou_AutoOpensSluicesOnArea2AndArea3Clear()
        {
            Assert.IsFalse(TinkerTinker.Tide.TidePresenter.ShouldAutoOpenSluice(0, TinkerTinker.Tide.Sluice.East));
            Assert.IsFalse(TinkerTinker.Tide.TidePresenter.ShouldAutoOpenSluice(1, TinkerTinker.Tide.Sluice.East));
            Assert.IsTrue(TinkerTinker.Tide.TidePresenter.ShouldAutoOpenSluice(2, TinkerTinker.Tide.Sluice.East), "エリア 2（造船所）制圧で東水門");
            Assert.IsFalse(TinkerTinker.Tide.TidePresenter.ShouldAutoOpenSluice(2, TinkerTinker.Tide.Sluice.West));
            Assert.IsTrue(TinkerTinker.Tide.TidePresenter.ShouldAutoOpenSluice(3, TinkerTinker.Tide.Sluice.West), "エリア 3（倉庫街）制圧で西水門");
        }

        [Test]
        public void AllSixChapterAssets_LoadAndHaveValidLayouts()
        {
            var expected = new[]
            {
                ("MusouChapter_Ch1.asset", 4, 3),
                ("MusouChapter_Ch2.asset", 3, 2),
                ("MusouChapter_Ch3.asset", 3, 2),
                ("MusouChapter_Ch4.asset", 3, 2),
                ("MusouChapter_Ch5.asset", 3, 2),
                ("MusouChapter_Ch6.asset", 3, 2),
            };
            foreach (var (file, areas, wave) in expected)
            {
                var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<MusouChapterConfig>("Assets/_Dev/Features/Grunt/Data/" + file);
                Assert.IsNotNull(cfg, $"{file} が存在する");
                var layout = cfg.ToLayout();
                Assert.AreEqual(areas, layout.AreaCount, $"{file} のエリア数");
                Assert.AreEqual(areas + 2, layout.PlazaCount, $"{file} の広場数");
                Assert.AreEqual(wave, layout.WavePlaza, $"{file} の大群の波");
                Assert.AreEqual(4, cfg.AllowedFamilies.Count, $"{file} の祝福系統数");
                Assert.Greater(cfg.ProbeWaypoints.Length, 0, $"{file} の PaceProbe 通過点");
            }
        }

        [Test]
        public void MusouGimmickRules_AllFiveChaptersHaveValidParametersAndGeyserPhases()
        {
            var kinds = new[]
            {
                MusouGimmickKind.HarborBarrel,
                MusouGimmickKind.MarshLantern,
                MusouGimmickKind.TempleBell,
                MusouGimmickKind.FortressRod,
                MusouGimmickKind.VolcanoGeyser,
            };
            foreach (var k in kinds)
            {
                Assert.Greater(MusouGimmickRules.RadiusOf(k), 4f, $"{k} radius");
                Assert.Greater(MusouGimmickRules.DamageOf(k), 20f, $"{k} damage");
                Assert.Greater(MusouGimmickRules.CooldownOf(k), 5f, $"{k} cooldown");
                Assert.IsNotEmpty(MusouGimmickRules.NoticeOf(k), $"{k} notice");
            }
            Assert.Greater(MusouGimmickRules.DelayOf(MusouGimmickKind.FortressRod), 0f, "誘雷針は離れるための予告猶予あり");
            Assert.AreEqual(0f, MusouGimmickRules.DelayOf(MusouGimmickKind.HarborBarrel));

            // 第 6 章マグマ間欠泉の周期位相（14 秒周期：0..9.5 Idle, 9.5..12 Warning, 12..14 Erupting）
            Assert.AreEqual(GeyserPhase.Idle, MusouGimmickRules.GeyserPhaseAt(1f));
            Assert.AreEqual(GeyserPhase.Warning, MusouGimmickRules.GeyserPhaseAt(10.5f));
            Assert.AreEqual(GeyserPhase.Erupting, MusouGimmickRules.GeyserPhaseAt(13.0f));
        }

        [Test]
        public void ArenaBarrierRules_LocksOnEntryClampsOutsideAndReleasesOnClear()
        {
            // 未封鎖で遠くにいる間はロックされない
            Assert.IsFalse(MusouArenaBarrierRules.ShouldLock(0, 3, false, false, 30f, 0f, 0f, 0f, 20f));
            // 広場内（20m 以内）へ入ったらロック開始
            Assert.IsTrue(MusouArenaBarrierRules.ShouldLock(0, 3, false, false, 18f, 0f, 0f, 0f, 20f));
            // 制圧されたら即解除
            Assert.IsFalse(MusouArenaBarrierRules.ShouldLock(0, 3, true, true, 0f, 0f, 0f, 0f, 20f));
            // 使徒エリア（areaIndex >= areaCount）は対象外
            Assert.IsFalse(MusouArenaBarrierRules.ShouldLock(3, 3, false, false, 0f, 0f, 0f, 0f, 20f));

            // リング内はそのまま、リング外は円周上へ押し戻される
            Assert.IsFalse(MusouArenaBarrierRules.TryClampInside(10f, 0f, 0f, 0f, 22f, out float ix, out float iz));
            Assert.AreEqual(10f, ix, 1e-4f);
            Assert.IsTrue(MusouArenaBarrierRules.TryClampInside(30f, 0f, 0f, 0f, 22f, out float ox, out float oz));
            Assert.AreEqual(22f, ox, 1e-4f);
            Assert.AreEqual(0f, oz, 1e-4f);
        }
    }
}

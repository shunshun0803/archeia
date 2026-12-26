using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Audio;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>平原の武将（中ボス）の単体テスト：呼ぶ条件・討ち取った時の拠点・出来事・音の置き換え。</summary>
    public class GeneralTests
    {
        [Test]
        public void Summon_OnlyAfterRequiredBasesAndWhenPlayerNear()
        {
            Assert.IsFalse(BossPresenter.ShouldSummonByBases(2, 1, 5f, 34f), "拠点 1 つではまだ");
            Assert.IsTrue(BossPresenter.ShouldSummonByBases(2, 2, 5f, 34f), "2 つ制圧して平原にいれば呼ぶ");
            Assert.IsFalse(BossPresenter.ShouldSummonByBases(2, 3, 80f, 34f), "遠くの灯火台にいる間は降りてこない");
            Assert.IsTrue(BossPresenter.ShouldSummonByBases(2, 2, 80f, 0f), "半径 0 なら距離を問わない");
            Assert.IsFalse(BossPresenter.ShouldSummonByBases(0, 3, 5f, 34f), "0 は使わない（ボス部屋のボス）");
        }

        [Test]
        public void ForceCommander_SkipsRemainingGarrison()
        {
            var camp = new BaseCampModel(8);
            camp.OnGarrisonKilled();
            camp.ForceCommander();
            Assert.AreEqual(0, camp.KillsRemaining, "残りの守備隊を待たない");
            Assert.IsTrue(camp.ConsumeCommanderRequest(), "兵長を呼ぶ");

            var captured = new BaseCampModel(1);
            captured.OnGarrisonKilled();
            captured.ConsumeCommanderRequest();
            captured.OnCommanderSpawned();
            captured.OnCommanderKilled();
            captured.ForceCommander();
            Assert.IsTrue(captured.IsCaptured, "制圧済みの拠点はそのまま");
            Assert.IsFalse(captured.ConsumeCommanderRequest());
        }

        [Test]
        public void Encounter_ReportsGeneralEvents()
        {
            var e = new EncounterModel();
            var got = new List<GeneralEventKind>();
            using var sub = R3.ObservableSubscribeExtensions.Subscribe(e.GeneralEvents, ev => got.Add(ev.Kind));
            e.ReportGeneral(GeneralEventKind.Appeared, "守護将ヴァルガ", Vector3.zero);
            e.ReportGeneral(GeneralEventKind.Defeated, "守護将ヴァルガ", Vector3.zero);
            CollectionAssert.AreEqual(new[] { GeneralEventKind.Appeared, GeneralEventKind.Defeated }, got);
            e.Dispose();
        }

        [Test]
        public void BossCue_DefaultsToFinalBoss()
        {
            Assert.IsTrue(new BossCue(BossCueKind.Defeated, Vector3.zero).Final, "既定は最後のボス（今までの呼び出しはそのまま）");
            Assert.IsFalse(new BossCue(BossCueKind.Defeated, Vector3.zero, false).Final);
        }

        [Test]
        public void GeneralSounds_ReplaceDragonVoices()
        {
            Assert.IsTrue(AudioDirector.TryGeneralSound(BossCueKind.Roar, out var roar));
            Assert.AreEqual(SoundId.CaptainAppear, roar, "咆哮（名乗り）は機械兵の隊長の出現音");
            Assert.IsTrue(AudioDirector.TryGeneralSound(BossCueKind.Defeated, out var dead));
            Assert.AreEqual(SoundId.GruntDeath, dead, "撃破は機械兵の停止音（ドラゴンの悲鳴ではない）");
            Assert.IsFalse(AudioDirector.TryGeneralSound(BossCueKind.Knockdown, out _), "ダウンの悲鳴は鳴らさない");
        }
    }
}

using NUnit.Framework;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>音の仕上げ（カテゴリ・優先度・声部の取り合い・ダッキング・スナップショット・リバーブ・衣擦れ・足音の床）の単体テスト。</summary>
    public class AudioPolishTests
    {
        // ---- カテゴリ・優先度 ----
        [Test]
        public void Category_VoiceUiSfx()
        {
            Assert.AreEqual(AudioCategory.Voice, SoundCategories.Of(SoundId.VoiceAttack));
            Assert.AreEqual(AudioCategory.Voice, SoundCategories.Of(SoundId.BossRoar));
            Assert.AreEqual(AudioCategory.UI, SoundCategories.Of(SoundId.UiConfirm));
            Assert.AreEqual(AudioCategory.Sfx, SoundCategories.Of(SoundId.Hit));
            Assert.AreEqual(AudioCategory.Sfx, SoundCategories.Of(SoundId.FoleyCloth));
        }

        [Test]
        public void Priority_BossAboveGruntSpam()
        {
            Assert.Less(SoundPriority.Of(SoundId.BossRoar), SoundPriority.Of(SoundId.GruntDeath));
            Assert.Less(SoundPriority.Of(SoundId.Parry), SoundPriority.Of(SoundId.FootstepGrass));
            Assert.Less(SoundPriority.ToUnityPriority(SoundPriority.Critical), SoundPriority.ToUnityPriority(SoundPriority.Low));
        }

        [Test]
        public void EverySoundId_HasPriorityInRange()
        {
            foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
                Assert.That(SoundPriority.Of(id), Is.InRange(0, 3));
        }

        // ---- 声部の取り合い ----
        [Test]
        public void Steal_PrefersFreeVoice()
        {
            var playing = new[] { true, false, true };
            var prio = new[] { 2, 2, 2 };
            var start = new[] { 0f, 0f, 0f };
            Assert.AreEqual(1, VoiceStealing.Pick(0, playing, prio, start, 3));
        }

        [Test]
        public void Steal_DropsOldestLowestPriority_NotImportant()
        {
            var playing = new[] { true, true, true, true };
            var prio = new[] { 0, 3, 3, 2 };
            var start = new[] { 0f, 5f, 1f, 0.5f };
            // 新しい音が重要（0）：重要度が一番低い 3 の中で一番古い（index 2）を奪う
            Assert.AreEqual(2, VoiceStealing.Pick(0, playing, prio, start, 4));
        }

        [Test]
        public void Steal_NewLowSoundIsDropped_WhenAllMoreImportant()
        {
            var playing = new[] { true, true };
            var prio = new[] { 0, 1 };
            var start = new[] { 0f, 1f };
            Assert.AreEqual(-1, VoiceStealing.Pick(3, playing, prio, start, 2), "全部が新しい音より重要なら奪わず捨てる");
        }

        [Test]
        public void Steal_EqualPriority_StealsOldest()
        {
            var playing = new[] { true, true };
            var prio = new[] { 2, 2 };
            var start = new[] { 4f, 1f };
            Assert.AreEqual(1, VoiceStealing.Pick(2, playing, prio, start, 2));
        }

        // ---- ダッキング包絡線 ----
        [Test]
        public void Duck_ReachesDepth_HoldsThenRecovers()
        {
            var d = new DuckEnvelope();
            d.Trigger(6f, 1.2f);
            for (int i = 0; i < 20; i++) d.Tick(0.01f); // 0.2 秒（attack 0.1 秒は過ぎた）
            Assert.AreEqual(0.501f, d.Gain, 0.01f, "-6dB ≒ 0.5");
            for (int i = 0; i < 50; i++) d.Tick(0.01f); // 0.7 秒時点＝まだ保持の途中
            Assert.AreEqual(0.501f, d.Gain, 0.01f);
            for (int i = 0; i < 80; i++) d.Tick(0.01f); // 1.5 秒＝戻り終わっている
            Assert.AreEqual(1f, d.Gain, 0.001f);
        }

        [Test]
        public void Duck_TotalDurationAboutRequested()
        {
            var d = new DuckEnvelope();
            d.Trigger(6f, 1.2f);
            float t = 0f;
            bool wasDucked = false;
            while (t < 3f)
            {
                d.Tick(0.01f); t += 0.01f;
                if (d.Gain < 0.9f) wasDucked = true;
                if (wasDucked && d.Gain >= 0.999f) break;
            }
            Assert.IsTrue(wasDucked);
            Assert.AreEqual(1.2f, t, 0.1f, "約 1.2 秒で元に戻る");
        }

        [Test]
        public void Duck_Retrigger_ExtendsAndNeverExceedsDepth()
        {
            var d = new DuckEnvelope();
            d.Trigger(6f, 1.2f);
            for (int i = 0; i < 100; i++) d.Tick(0.01f); // 1 秒＝保持の終わり近く
            d.Trigger(6f, 1.2f);                           // 続けて来た
            for (int i = 0; i < 30; i++) d.Tick(0.01f);
            Assert.AreEqual(0.501f, d.Gain, 0.01f, "引きっぱなしのまま（段が付かない）");
            Assert.GreaterOrEqual(d.Gain, 0.49f, "指定の深さより深くならない");
        }

        [Test]
        public void Duck_IdleIsUnity()
        {
            var d = new DuckEnvelope();
            d.Tick(1f);
            Assert.AreEqual(1f, d.Gain);
        }

        // ---- スナップショット ----
        [Test]
        public void Snapshot_PauseMuffles_ExceptUi()
        {
            Assert.AreEqual(800f, AudioBus.TargetCutoff(AudioSnapshot.Pause, AudioCategory.Sfx));
            Assert.AreEqual(800f, AudioBus.TargetCutoff(AudioSnapshot.Pause, AudioCategory.Bgm));
            Assert.AreEqual(800f, AudioBus.TargetCutoff(AudioSnapshot.Pause, AudioCategory.Voice));
            Assert.GreaterOrEqual(AudioBus.TargetCutoff(AudioSnapshot.Pause, AudioCategory.UI), 20000f);
            Assert.GreaterOrEqual(AudioBus.TargetCutoff(AudioSnapshot.Default, AudioCategory.Sfx), 20000f);
        }

        [Test]
        public void Bus_PauseConvergesSmoothly_AndRecovers()
        {
            var bus = new AudioBus();
            bus.SetSnapshot(AudioSnapshot.Pause, 0.2f);
            bus.Tick(0.05f);
            float mid = bus.Cutoff(AudioCategory.Sfx);
            Assert.Less(mid, 22000f);
            Assert.Greater(mid, 800f, "1 フレームでは落ちきらない（なめらか）");
            for (int i = 0; i < 40; i++) bus.Tick(0.05f);
            Assert.AreEqual(800f, bus.Cutoff(AudioCategory.Sfx), 20f);
            Assert.GreaterOrEqual(bus.Cutoff(AudioCategory.UI), 20000f, "UI はこもらない");
            Assert.AreEqual(AudioBus.PauseBgmGain, bus.Gain(AudioCategory.Bgm), 0.01f);
            bus.SetSnapshot(AudioSnapshot.Default, 0.2f);
            for (int i = 0; i < 80; i++) bus.Tick(0.05f);
            Assert.GreaterOrEqual(bus.Cutoff(AudioCategory.Sfx), 20000f);
            Assert.AreEqual(1f, bus.Gain(AudioCategory.Bgm), 0.01f);
        }

        [Test]
        public void Bus_DeadMufflesAndLowersBgm_Settings_Apply()
        {
            var bus = new AudioBus();
            bus.SetSettings(0.5f, 0.7f);
            bus.SetSnapshot(AudioSnapshot.Dead, 0.2f);
            for (int i = 0; i < 80; i++) bus.Tick(0.05f);
            Assert.AreEqual(AudioBus.DeadCutoff, bus.Cutoff(AudioCategory.Sfx), 30f);
            Assert.AreEqual(0.5f * AudioBus.DeadBgmGain, bus.Gain(AudioCategory.Bgm), 0.01f);
            Assert.AreEqual(0.7f * AudioBus.SfxTrim, bus.Gain(AudioCategory.Sfx), 1e-4f, "効果音は効果音スライダー×下げ幅");
            Assert.AreEqual(0.7f, bus.Gain(AudioCategory.Voice), 1e-4f);
        }

        [Test]
        public void Bus_DuckLowersBgmAndAmbienceOnly()
        {
            var bus = new AudioBus();
            bus.Duck(6f, 1.2f);
            for (int i = 0; i < 20; i++) bus.Tick(0.01f);
            Assert.AreEqual(0.5f, bus.Gain(AudioCategory.Bgm), 0.02f);
            Assert.AreEqual(0.5f, bus.Gain(AudioCategory.Ambience), 0.02f);
            Assert.AreEqual(AudioBus.SfxTrim, bus.Gain(AudioCategory.Sfx), 1e-4f, "ダッキングは効果音に掛からない");
        }

        [Test]
        public void Sfx_IsTrimmed_ButVoiceAndUiAreNot()
        {
            var bus = new AudioBus();
            Assert.Less(bus.Gain(AudioCategory.Sfx), 1f, "戦闘の効果音は BGM を埋めないよう少し下げる");
            Assert.AreEqual(1f, bus.Gain(AudioCategory.Voice), 1e-4f);
            Assert.AreEqual(1f, bus.Gain(AudioCategory.UI), 1e-4f);
        }

        [Test]
        public void CrowdGain_FewSoundsUntouched_ManySoundsLoweredWithFloor()
        {
            Assert.AreEqual(1f, AudioBus.CrowdGain(1));
            Assert.AreEqual(1f, AudioBus.CrowdGain(AudioBus.CrowdFreeVoices));
            Assert.AreEqual(1f / Mathf.Sqrt(2f), AudioBus.CrowdGain(AudioBus.CrowdFreeVoices * 2), 1e-4f, "倍の数で 1/√2");
            Assert.Less(AudioBus.CrowdGain(8), AudioBus.CrowdGain(5), "重なるほど下がる");
            Assert.AreEqual(AudioBus.CrowdMinGain, AudioBus.CrowdGain(100), 1e-4f, "下限より下げない");
        }

        // ---- リバーブ ----
        [Test]
        public void ReverbMath_BoxAndSphereWeights()
        {
            var half = new Vector3(10f, 5f, 10f);
            Assert.AreEqual(1f, ReverbMath.BoxWeight(Vector3.zero, half, 2f), 1e-4f);
            Assert.AreEqual(0f, ReverbMath.BoxWeight(new Vector3(11f, 0f, 0f), half, 2f));
            float edge = ReverbMath.BoxWeight(new Vector3(9f, 0f, 0f), half, 2f);
            Assert.That(edge, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.AreEqual(1f, ReverbMath.SphereWeight(0f, 10f, 4f), 1e-4f);
            Assert.AreEqual(0f, ReverbMath.SphereWeight(12f, 10f, 4f));
            Assert.Less(ReverbMath.SphereWeight(9f, 10f, 4f), ReverbMath.SphereWeight(7f, 10f, 4f), "中へ入るほど強い");
        }

        [Test]
        public void ReverbBlend_NoZones_IsSilent_AndFullZone_IsHall()
        {
            var w = new float[2];
            var p = new ReverbPreset[2];
            Assert.IsTrue(ReverbMath.Blend(w, p, 0).IsSilent);
            w[0] = 1f; p[0] = ReverbPreset.Hall;
            var hall = ReverbMath.Blend(w, p, 1);
            Assert.IsFalse(hall.IsSilent);
            Assert.AreEqual(ReverbPresets.Get(ReverbPreset.Hall).DecayTime, hall.DecayTime, 0.01f);
        }

        [Test]
        public void ReverbBlend_HalfWeight_IsBetween_AndOverlapNormalizes()
        {
            var w = new[] { 0.5f, 0f };
            var p = new[] { ReverbPreset.Hall, ReverbPreset.Cave };
            var half = ReverbMath.Blend(w, p, 1);
            var hall = ReverbPresets.Get(ReverbPreset.Hall);
            Assert.Less(half.Reverb, hall.Reverb, "半分の重みなら wet は小さい");
            Assert.Greater(half.Reverb, ReverbPresets.Get(ReverbPreset.Open).Reverb);
            // 2 領域が重なって合計 2 → 正規化されて、どちらかのプリセットを超えない
            var cave = ReverbPresets.Get(ReverbPreset.Cave);
            var both = ReverbMath.Blend(new[] { 1f, 1f }, p, 2);
            Assert.That(both.DecayTime, Is.GreaterThan(Mathf.Min(hall.DecayTime, cave.DecayTime) - 0.01f)
                                         .And.LessThan(Mathf.Max(hall.DecayTime, cave.DecayTime) + 0.01f));
        }

        // ---- 衣擦れ ----
        [Test]
        public void Foley_StartAndStopAfterRun_WithCooldown()
        {
            var f = new FoleyTracker();
            Assert.AreEqual(FoleyEvent.None, f.Update(0f, true, 0f));
            Assert.AreEqual(FoleyEvent.MoveStart, f.Update(3f, true, 1f));
            Assert.AreEqual(FoleyEvent.None, f.Update(5f, true, 1.1f));
            Assert.AreEqual(FoleyEvent.MoveStop, f.Update(0f, true, 2f));
        }

        [Test]
        public void Foley_ShortWalkDoesNotRattleOnStop_AndAirIsSilent()
        {
            var f = new FoleyTracker();
            f.Update(1.5f, true, 1f);
            Assert.AreEqual(FoleyEvent.None, f.Update(0f, true, 2f), "歩きだけなら止まりの音は出さない");
            Assert.AreEqual(FoleyEvent.None, f.Update(4f, false, 3f), "空中は鳴らさない");
        }

        [Test]
        public void Foley_CooldownBlocksRapidRestart()
        {
            var f = new FoleyTracker();
            Assert.AreEqual(FoleyEvent.MoveStart, f.Update(3f, true, 1f));
            f.Update(0f, true, 1.1f);
            Assert.AreEqual(FoleyEvent.None, f.Update(3f, true, 1.2f), "0.4 秒以内の再開は鳴らさない");
        }

        // ---- 足音の床 ----
        [TestCase("Pier_03", true)]
        [TestCase("TempleWood_floor", true)]
        [TestCase("Dock Planks", true)]
        [TestCase("桟橋の床", true)]
        [TestCase("StoneFloor", false)]
        [TestCase("石板", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void Footstep_WoodNameDetection(string name, bool expected) =>
            Assert.AreEqual(expected, FootstepSurface.IsWoodName(name));

        [Test]
        public void Footstep_WaterAndWoodMapToSounds()
        {
            Assert.AreEqual(SoundId.FootstepWater, AudioDirector.FootstepSound(GroundSurface.Water));
            Assert.AreEqual(SoundId.FootstepWood, AudioDirector.FootstepSound(GroundSurface.Wood));
            Assert.IsFalse(FootstepSurface.IsWading(0.05f));
            Assert.IsTrue(FootstepSurface.IsWading(0.2f));
        }

        [Test]
        public void BigBossCues_AreRoarPhaseShiftDefeated()
        {
            Assert.IsTrue(AudioDirector.IsBigBossCue(BossCueKind.Roar));
            Assert.IsTrue(AudioDirector.IsBigBossCue(BossCueKind.PhaseShift));
            Assert.IsTrue(AudioDirector.IsBigBossCue(BossCueKind.Defeated));
            Assert.IsFalse(AudioDirector.IsBigBossCue(BossCueKind.Swing));
        }
    }
}

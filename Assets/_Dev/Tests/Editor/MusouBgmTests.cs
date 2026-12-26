using NUnit.Framework;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 第 1 章の無双の BGM の振り分け・フェード・続きから鳴らす位置・覚醒のこもりの単体テスト（Docs/Notes/MusouBgm.md の受け入れ条件）。
    /// </summary>
    public class MusouBgmTests
    {
        const int Crowd = 0;                       // ①群れの広場
        const int Wave = MusouRunRules.WavePlaza;  // ③大群の波の広場

        [Test]
        public void NotMusou_KeepsChapterTracks()
        {
            // 他の章・無双でない第 1 章は今まで通り（覚醒の印が立っていても無双でなければ替えない）。
            foreach (var t in new[] { BgmTrack.Explore, BgmTrack.Battle, BgmTrack.Boss, BgmTrack.BossHeroic, BgmTrack.ExploreCh3, BgmTrack.BattleFinal })
                Assert.AreEqual(t, AudioDirector.ResolveMusouBgm(t, false, Wave, true), t.ToString());
        }

        [Test]
        public void Musou_BattleUsesPlazaTrack()
        {
            Assert.AreEqual(BgmTrack.MusouBattle, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, Crowd, false), "①群れ");
            Assert.AreEqual(BgmTrack.MusouBattle, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, 1, false), "②隊長");
            Assert.AreEqual(BgmTrack.MusouWave, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, Wave, false), "③大群の波");
        }

        [Test]
        public void Musou_BossAndExploreStay()
        {
            Assert.AreEqual(BgmTrack.BossHeroic, AudioDirector.ResolveMusouBgm(BgmTrack.BossHeroic, true, 3, false), "使徒戦はボス曲");
            Assert.AreEqual(BgmTrack.Explore, AudioDirector.ResolveMusouBgm(BgmTrack.Explore, true, Crowd, false), "広場の間は道中の曲");
        }

        [Test]
        public void Musou_AwakeningWinsOverEverythingButStory()
        {
            // 覚醒が最優先：群れ戦・大群の波・ボス（使徒）戦・道中のどこで覚醒しても覚醒の曲（2026-12-05 ユーザー決定）。
            foreach (var t in new[] { BgmTrack.Battle, BgmTrack.Explore, BgmTrack.BossHeroic, BgmTrack.Boss })
                Assert.AreEqual(BgmTrack.MusouAwakening, AudioDirector.ResolveMusouBgm(t, true, Wave, true), t.ToString());
            // 物語の場面（プロローグ・クリア）は替えない。
            Assert.AreEqual(BgmTrack.Victory, AudioDirector.ResolveMusouBgm(BgmTrack.Victory, true, Crowd, true));
            Assert.AreEqual(BgmTrack.Prologue, AudioDirector.ResolveMusouBgm(BgmTrack.Prologue, true, Crowd, true));
        }

        [Test]
        public void Fade_FastIntoAwakening_SlowerOut()
        {
            Assert.AreEqual(0.25f, AudioDirector.BgmFadeFor(BgmTrack.MusouBattle, BgmTrack.MusouAwakening), 1e-4f, "入りは一気に");
            Assert.AreEqual(1.0f, AudioDirector.BgmFadeFor(BgmTrack.MusouAwakening, BgmTrack.MusouWave), 1e-4f, "戻りは覚醒の終わりの表示と同じ");
            Assert.AreEqual(1.8f, AudioDirector.BgmFadeFor(BgmTrack.Explore, BgmTrack.MusouBattle), 1e-4f, "他は今まで通り");
        }

        [Test]
        public void Resume_WrapsByClipLength()
        {
            Assert.AreEqual(12.5f, SoundSystem.BgmResumeTime(12.5f, 51.2f), 1e-4f, "続きから");
            Assert.AreEqual(2.0f, SoundSystem.BgmResumeTime(53.2f, 51.2f), 1e-3f, "曲の長さを超えたら頭へ回す");
            Assert.AreEqual(0f, SoundSystem.BgmResumeTime(5f, 0f), "長さ不明なら頭から");
        }

        [Test]
        public void Awakening_MufflesOnlyAmbience()
        {
            Assert.AreEqual(AudioBus.AwakeningAmbienceCutoff, AudioBus.TargetCutoff(AudioSnapshot.Default, AudioCategory.Ambience, true));
            Assert.AreEqual(AudioBus.OpenCutoff, AudioBus.TargetCutoff(AudioSnapshot.Default, AudioCategory.Bgm, true), "覚醒の曲はこもらせない");
            Assert.AreEqual(AudioBus.OpenCutoff, AudioBus.TargetCutoff(AudioSnapshot.Default, AudioCategory.Sfx, true), "攻撃の音はこもらせない");
            Assert.AreEqual(AudioBus.OpenCutoff, AudioBus.TargetCutoff(AudioSnapshot.Default, AudioCategory.Ambience, false), "覚醒でなければ普段通り");
            Assert.AreEqual(AudioBus.PauseCutoff, AudioBus.TargetCutoff(AudioSnapshot.Pause, AudioCategory.Ambience, true), "一時停止の方が強い");
        }

        [Test]
        public void AwakeningCue_PlaysStinger()
        {
            Assert.AreEqual(SoundId.MusouAwaken, AudioDirector.GameSound(GameCue.MusouAwakening));
            Assert.AreEqual(SoundPriority.Critical, SoundPriority.Of(SoundId.MusouAwaken));
        }

        [Test]
        public void LastRush_StepsBattleUpToWaveTrack()
        {
            Assert.AreEqual(BgmTrack.MusouWave, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, 0, false, lastRush: true), "ラストラッシュは大群の波の曲へ一段上げる");
            Assert.AreEqual(BgmTrack.MusouBattle, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, 0, false, lastRush: false));
            Assert.AreEqual(BgmTrack.MusouAwakening, AudioDirector.ResolveMusouBgm(BgmTrack.Battle, true, 0, true, lastRush: true), "覚醒の曲が優先");
        }

        [Test]
        public void LastRushCues_HaveOwnSounds()
        {
            Assert.AreNotEqual(SoundId.Cleared, AudioDirector.GameSound(GameCue.LastRush), "既定のクリア音を鳴らさない");
            Assert.AreNotEqual(SoundId.Cleared, AudioDirector.GameSound(GameCue.AreaSecured));
        }
    }
}

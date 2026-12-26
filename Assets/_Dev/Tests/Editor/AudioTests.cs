using NUnit.Framework;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>音の間引き・BGM の選び方・出来事→音の対応の単体テスト。</summary>
    public class AudioTests
    {
        [Test]
        public void Throttle_BlocksSameSoundWithinInterval()
        {
            var t = new SoundThrottle();
            Assert.IsTrue(t.TryPlay(SoundId.Hit, 0f, 0.05f));
            Assert.IsFalse(t.TryPlay(SoundId.Hit, 0.03f, 0.05f), "間隔内は鳴らさない");
            Assert.IsTrue(t.TryPlay(SoundId.HitHeavy, 0.03f, 0.05f), "別の音は鳴らせる");
            Assert.IsTrue(t.TryPlay(SoundId.Hit, 0.06f, 0.05f), "間隔を過ぎたら鳴らせる");
        }

        [Test]
        public void Story_CuesMapToSounds()
        {
            Assert.IsTrue(AudioDirector.TryStorySound(TinkerTinker.Story.StoryCue.AreaName, out var id));
            Assert.AreEqual(SoundId.AreaName, id);
            Assert.IsTrue(AudioDirector.TryStorySound(TinkerTinker.Story.StoryCue.GreetingLine, out id));
            Assert.AreEqual(SoundId.StoryGreeting, id);
            Assert.IsTrue(AudioDirector.TryStorySound(TinkerTinker.Story.StoryCue.NarrationOpen, out id));
            Assert.AreEqual(SoundId.StoryOpen, id);
        }

        [Test]
        public void Bgm_Movies_HaveTheirOwnTracks_AboveEverything()
        {
            // オープニングはプロローグの中、エンディングはクリアの後に流れる。どちらもムービー専用の曲が勝つ。
            var op = TinkerTinker.Story.StoryMovie.Opening;
            var ed = TinkerTinker.Story.StoryMovie.Ending;
            Assert.AreEqual(BgmTrack.MovieOpening, BgmSelector.Resolve(false, false, false, false, prologue: true, movie: op));
            Assert.AreEqual(BgmTrack.MovieEnding, BgmSelector.Resolve(true, false, false, false, movie: ed), "結果画面の後");
            Assert.AreEqual(BgmTrack.StaffRoll, BgmSelector.Resolve(true, false, false, false, staffRoll: true), "ムービーが終わればスタッフロールの曲");
            // 無双の振り分けでも、ムービーの曲は群れ戦などに替えない。
            Assert.AreEqual(BgmTrack.MovieEnding, AudioDirector.ResolveMusouBgm(BgmTrack.MovieEnding, true, 0, awakened: true));
            // 尺に合わせた曲なので、映像の頭とほぼ同時に入る。
            Assert.Less(AudioDirector.BgmFadeFor(BgmTrack.Victory, BgmTrack.MovieEnding), 0.3f);
        }

        [Test]
        public void Bgm_PriorityOrder()
        {
            Assert.AreEqual(BgmTrack.Explore, BgmSelector.Resolve(false, false, false, false), "道中");
            Assert.AreEqual(BgmTrack.Battle, BgmSelector.Resolve(false, false, true, false), "平原で群れと戦う");
            Assert.AreEqual(BgmTrack.Explore, BgmSelector.Resolve(false, false, true, true), "門が開いたら静かに");
            Assert.AreEqual(BgmTrack.Boss, BgmSelector.Resolve(false, true, true, true), "ボス戦");
            Assert.AreEqual(BgmTrack.Victory, BgmSelector.Resolve(true, true, true, true), "クリアが最優先");
            Assert.AreEqual(BgmTrack.Prologue, BgmSelector.Resolve(false, false, false, false, prologue: true), "プロローグ");
            Assert.AreEqual(BgmTrack.Victory, BgmSelector.Resolve(true, false, false, false, prologue: true), "クリアはプロローグより上");
        }

        [Test]
        public void Bgm_AfterBossFalls_DoesNotReturnToFieldMusic()
        {
            var ed = TinkerTinker.Story.StoryMovie.Ending;
            Assert.AreEqual(BgmTrack.None, BgmSelector.Resolve(false, false, true, true, bossFallen: true), "撃破から結果まで：道中の曲に戻さない");
            Assert.AreEqual(BgmTrack.Victory, BgmSelector.Resolve(true, false, true, true, bossFallen: true), "途中の章の結果：クリアの曲");
            Assert.AreEqual(BgmTrack.None, BgmSelector.Resolve(true, false, true, true, bossFallen: true, finale: true), "最後の章の結果：無音のままエンディングへ");
            Assert.AreEqual(BgmTrack.MovieEnding, BgmSelector.Resolve(true, false, true, true, movie: ed, bossFallen: true, finale: true));
            Assert.AreEqual(BgmTrack.StaffRoll, BgmSelector.Resolve(true, false, true, true, staffRoll: true, bossFallen: true, finale: true));
            // 覚醒したまま倒しても、覚醒の曲に引き戻さない。
            Assert.AreEqual(BgmTrack.None, AudioDirector.ResolveMusouBgm(BgmTrack.None, true, 0, awakened: true));
        }

        [Test]
        public void SwingSound_ByStepAndCombo()
        {
            Assert.AreEqual(SoundId.SwingLight, AudioDirector.SwingSound(1, false));
            Assert.AreEqual(SoundId.Kick, AudioDirector.SwingSound(4, false), "通常コンボの 4 段目は蹴り");
            Assert.AreEqual(SoundId.SwingHeavy, AudioDirector.SwingSound(4, true));
            Assert.AreEqual(SoundId.DashAttack, AudioDirector.SwingSound(PlayerModel.DashAttackStep, false));
            Assert.AreEqual(SoundId.Riposte, AudioDirector.SwingSound(PlayerModel.RiposteStep, true));
        }

        [Test]
        public void Footstep_SurfaceAndVolume()
        {
            Assert.AreEqual(GroundSurface.Grass, FootstepSurface.FromWeights(new[] { 0.7f, 0.2f, 0.1f }));
            Assert.AreEqual(GroundSurface.Dirt, FootstepSurface.FromWeights(new[] { 0.3f, 0.6f, 0.1f }));
            Assert.AreEqual(GroundSurface.Stone, FootstepSurface.FromWeights(new[] { 0f, 0.1f, 0.9f }));
            Assert.AreEqual(SoundId.FootstepStone, AudioDirector.FootstepSound(GroundSurface.Stone));
            Assert.Less(AudioDirector.FootstepVolume(1.6f, false), AudioDirector.FootstepVolume(5f, false), "走りは歩きより大きい");
            Assert.Greater(AudioDirector.FootstepVolume(5f, true), AudioDirector.FootstepVolume(5f, false), "スプリントが一番大きい");
        }

        [Test]
        public void AttackVoice_AlwaysOnFinishersSometimesOtherwise()
        {
            Assert.IsTrue(AudioDirector.ShouldVoiceAttack(4, 0.99), "締めは必ず");
            Assert.IsTrue(AudioDirector.ShouldVoiceAttack(PlayerModel.DashAttackStep, 0.99), "ダッシュ攻撃は必ず");
            Assert.IsTrue(AudioDirector.ShouldVoiceAttack(PlayerModel.RiposteStep, 0.99), "致命の反撃は必ず");
            Assert.IsTrue(AudioDirector.ShouldVoiceAttack(1, 0.1), "確率に入れば出す");
            Assert.IsFalse(AudioDirector.ShouldVoiceAttack(2, 0.9), "確率に外れたら出さない");
        }

        [Test]
        public void EveryBossCueAndSkillKindHasSound()
        {
            foreach (BossCueKind k in System.Enum.GetValues(typeof(BossCueKind)))
            {
                // BreathEnd は音を止める合図、ElectricRing はカニだけの合図（ドラゴンは出さない）。
                Assert.AreEqual(k != BossCueKind.BreathEnd && k != BossCueKind.ElectricRing, AudioDirector.TryBossSound(k, out _), k.ToString());
                Assert.AreEqual(k != BossCueKind.BreathEnd, AudioDirector.TryCrabSound(k, out _), "カニ: " + k);
            }
            foreach (SkillFxKind k in System.Enum.GetValues(typeof(SkillFxKind)))
                Assert.AreEqual(k != SkillFxKind.None, AudioDirector.TrySkillSound(k, out _), k.ToString());
            Assert.AreEqual(SoundId.Cleared, AudioDirector.GameSound(GameCue.Cleared));
        }

        [Test]
        public void ShellCues_HaveTheirOwnSounds()
        {
            // 殻に弾かれた／弱い所に入った、が別の音で聞き分けられる（既定の CaptainAppear に落ちていない）。
            Assert.AreEqual(SoundId.ShellDeflect, AudioDirector.EnemySound(EnemyCueKind.ShellDeflect));
            Assert.AreEqual(SoundId.HitHeavyLayer, AudioDirector.EnemySound(EnemyCueKind.WeakPointHit));
        }

        [Test]
        public void CrabVoice_UsesSeaBeastAndMachineSounds_FallsBackToBossSounds()
        {
            Assert.IsTrue(AudioDirector.TryCrabSound(BossCueKind.Roar, out var roar));
            Assert.AreEqual(SoundId.CrabRoar, roar, "名乗り・挑発は海の怪物の叫び（恐竜ではない）");
            Assert.IsTrue(AudioDirector.TryCrabSound(BossCueKind.Shot, out var shot));
            Assert.AreEqual(SoundId.CrabShot, shot, "泡の弾");
            Assert.IsTrue(AudioDirector.TryCrabSound(BossCueKind.ElectricRing, out var ring));
            Assert.AreEqual(SoundId.CrabElectric, ring, "電撃の輪");
            Assert.IsTrue(AudioDirector.TryCrabSound(BossCueKind.Arrive, out var arrive));
            Assert.AreEqual(SoundId.BossArrive, arrive, "登場はドラゴンと同じホルン");
            Assert.IsFalse(AudioDirector.TryBossSound(BossCueKind.ElectricRing, out _), "ドラゴンには電撃の輪の音は無い");
        }

        [Test]
        public void Bgm_ChapterAndBossResolution()
        {
            // 道中 BGM：全 6 章すべて個別の道中トラックへ振り分けられる。
            Assert.AreEqual(BgmTrack.Explore, AudioDirector.ResolveChapterBgm(BgmTrack.Explore, "ch1", ""));
            Assert.AreEqual(BgmTrack.ExploreCh2, AudioDirector.ResolveChapterBgm(BgmTrack.Explore, "ch2", ""));
            Assert.AreEqual(BgmTrack.ExploreCh3, AudioDirector.ResolveChapterBgm(BgmTrack.Explore, "ch3", ""));
            Assert.AreEqual(BgmTrack.ExploreCh4, AudioDirector.ResolveChapterBgm(BgmTrack.Explore, "ch4", ""));
            Assert.AreEqual(BgmTrack.ExploreCh5, AudioDirector.ResolveChapterBgm(BgmTrack.Explore, "ch5", ""));
            Assert.AreEqual(BgmTrack.ExploreCh6, AudioDirector.ResolveChapterBgm(BgmTrack.Explore, "ch6", ""));

            // 群れ戦 BGM：第 1〜5 章は Battle、第 6 章は BattleFinal。
            Assert.AreEqual(BgmTrack.Battle, AudioDirector.ResolveChapterBgm(BgmTrack.Battle, "ch1", ""));
            Assert.AreEqual(BgmTrack.BattleFinal, AudioDirector.ResolveChapterBgm(BgmTrack.Battle, "ch6", ""));

            // ボス別 BGM：全ボスが個別の専用トラックへ振り分けられる。
            Assert.AreEqual(BgmTrack.Boss, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch1", "蒼白の竜"));
            Assert.AreEqual(BgmTrack.BossCrab, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch2", "潮鉄の巨蟹"));
            Assert.AreEqual(BgmTrack.BossFrog, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch3", "腐沼の大蛙"));
            Assert.AreEqual(BgmTrack.BossSnake, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch4", "砂の大蛇"));
            Assert.AreEqual(BgmTrack.BossShark, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch5", "嵐牙の番人、テュポーン"));
            Assert.AreEqual(BgmTrack.BossHeroic, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch6", "灰炉の使徒、ヴルカン"));
            Assert.AreEqual(BgmTrack.BossBeast, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch6", "炉獣の聖骸、オルトロス"));
            Assert.AreEqual(BgmTrack.BossFinal, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch6", "永遠の鋳造者、アルケウス"));

            // プロローグ・勝利は章やボス名で上書きしない。
            Assert.AreEqual(BgmTrack.Victory, AudioDirector.ResolveChapterBgm(BgmTrack.Victory, "ch6", "永遠の鋳造者、アルケウス"));
            Assert.AreEqual(BgmTrack.Prologue, AudioDirector.ResolveChapterBgm(BgmTrack.Prologue, "ch1", ""));
        }

        /// <summary>
        /// 今のシーンにいるボスの名前（_displayName）で、聖骸は 1 体ずつ別の曲・使徒は全章共通の曲になる。
        /// 2026-12-12：名前を「満潮の聖骸カルキノス」「澱み呑みの聖骸バトラクス」に変えた後、探す言葉が古いままで
        /// 第 2・3 章のボスに第 1 章の竜の曲が流れていた（上のテストは昔の名前で書かれていて気づけなかった）。
        /// </summary>
        [Test]
        public void Bgm_CurrentBossNames_EachSaintHasOwnTrack_ApostlesShareOne()
        {
            Assert.AreEqual(BgmTrack.Boss, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch1", "空墜ちの古竜、ウラノス"));
            Assert.AreEqual(BgmTrack.BossCrab, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch2", "満潮の聖骸カルキノス"));
            Assert.AreEqual(BgmTrack.BossFrog, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch3", "澱み呑みの聖骸バトラクス"));
            Assert.AreEqual(BgmTrack.BossSnake, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch4", "古蛇の聖骸ナーガラジャ"));
            Assert.AreEqual(BgmTrack.BossShark, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch5", "嵐牙の聖骸テュポーン"));
            Assert.AreEqual(BgmTrack.BossBeast, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch6", "炉獣の聖骸、オルトロス"));
            Assert.AreEqual(BgmTrack.BossFinal, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch6", "永遠の鋳造者、アルケウス"));

            foreach (var (region, name) in new[] { ("ch1", "使徒ヴァルガ"), ("ch2", "使徒グラウコス"), ("ch3", "使徒ネブラ"),
                                                   ("ch4", "使徒シラヌイ"), ("ch5", "使徒テンペスタ"), ("ch6", "使徒ヴルカン") })
                Assert.AreEqual(BgmTrack.BossHeroic, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, region, name), name);
        }

        /// <summary>ボスの名前がまた変わっても、聖骸の曲は章で決まり、第 1 章の竜の曲に落ちない。</summary>
        [Test]
        public void Bgm_UnknownBossName_FallsBackToChapterTrack()
        {
            Assert.AreEqual(BgmTrack.BossCrab, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch2", "新しい名前の聖骸"));
            Assert.AreEqual(BgmTrack.BossFrog, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch3", "新しい名前の聖骸"));
            Assert.AreEqual(BgmTrack.BossSnake, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch4", ""));
            Assert.AreEqual(BgmTrack.BossShark, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch5", ""));
            Assert.AreEqual(BgmTrack.Boss, AudioDirector.ResolveChapterBgm(BgmTrack.Boss, "ch1", ""));
        }

        [Test]
        public void SnakeVoice_UsesReptileCryAndMetalScales_FallsBackToBossSounds()
        {
            Assert.IsTrue(AudioDirector.TrySnakeSound(BossCueKind.Roar, out var roar));
            Assert.AreEqual(SoundId.SnakeRoar, roar, "名乗りは爬虫類の叫び（恐竜の咆哮ではない）");
            Assert.IsTrue(AudioDirector.TrySnakeSound(BossCueKind.PhaseShift, out var phase));
            Assert.AreEqual(SoundId.SnakeRoar, phase);
            Assert.IsTrue(AudioDirector.TrySnakeSound(BossCueKind.Swing, out var swing));
            Assert.AreEqual(SoundId.SnakeSwing, swing, "尾・噛みつき＝金属の鱗");
            Assert.IsTrue(AudioDirector.TrySnakeSound(BossCueKind.Defeated, out var defeated));
            Assert.IsTrue(AudioDirector.TryBossSound(BossCueKind.Defeated, out var dragonDefeated));
            Assert.AreEqual(dragonDefeated, defeated, "撃破は竜と同じ");
        }
    }
}

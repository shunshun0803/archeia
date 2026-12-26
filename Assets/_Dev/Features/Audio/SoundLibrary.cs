using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Audio
{
    /// <summary>
    /// 効果音 1 種類ぶんの設定。素材が複数あれば鳴らすたびにランダムに選ぶ（同じ音の連打で機械的に聞こえないように）。
    /// </summary>
    [Serializable]
    public sealed class SoundEntry
    {
        [Tooltip("種類（SoundId の名前）。文字列で持つので、SoundId の並びを変えても割り当てが崩れない")]
        public string Id;

        [Tooltip("素材。複数入れると毎回ランダムに 1 つ選ぶ。空なら鳴らさない")]
        public AudioClip[] Clips = Array.Empty<AudioClip>();

        [Range(0f, 2f)] public float Volume = 1f;

        [Tooltip("音の高さのばらつき（x〜y 倍）。少し揺らすと連打しても単調にならない")]
        public Vector2 Pitch = new Vector2(0.95f, 1.05f);

        [Tooltip("3D（鳴った場所から聞こえる）か。UI・ゲームの流れの音は OFF（2D）")]
        public bool Spatial = true;

        [Tooltip("同じ音を続けて鳴らせる最短の間隔(秒)。雑魚をまとめて斬った時に同じ音が何十個も重なって割れないように")]
        public float MinInterval = 0.04f;

        [Tooltip("この秒数で切り上げる（最後の 0.4 秒でフェードアウト）。0 なら最後まで。素材が長すぎる咆哮などに使う")]
        public float MaxSeconds;
    }

    /// <summary>
    /// 効果音・BGM の素材の割り当て表（ScriptableObject）。`_Dev/Features/Audio/Data/SoundLibrary.asset`。
    /// 【なぜ 1 つのアセットにまとめるか】素材パックを入れ替えても、ここを差し替えるだけでコードは変わらない。
    /// 未割り当ての音は鳴らない（素材が揃う前でもゲームは動く）。
    /// 種類の一覧は SoundId から自動で作る（エディタの OnValidate で足りない行を足す）。
    /// </summary>
    [CreateAssetMenu(menuName = "Tinker/Audio/Sound Library", fileName = "SoundLibrary")]
    public sealed class SoundLibrary : ScriptableObject
    {
        [SerializeField] List<SoundEntry> _sounds = new();

        [Header("BGM")]
        [SerializeField] AudioClip _exploreBgm;
        [SerializeField] AudioClip _exploreDarkBgm;
        [SerializeField] AudioClip _battleBgm;
        [SerializeField] AudioClip _battleFinalBgm;
        [SerializeField] AudioClip _exploreCh2Bgm;
        [SerializeField] AudioClip _exploreCh3Bgm;
        [SerializeField] AudioClip _exploreCh4Bgm;
        [SerializeField] AudioClip _exploreCh5Bgm;
        [SerializeField] AudioClip _exploreCh6Bgm;
        [SerializeField] AudioClip _bossBgm;
        [SerializeField] AudioClip _bossCrabBgm;
        [SerializeField] AudioClip _bossFrogBgm;
        [SerializeField] AudioClip _bossSnakeBgm;
        [SerializeField] AudioClip _bossSharkBgm;
        [SerializeField] AudioClip _bossBeastBgm;
        [SerializeField] AudioClip _bossHeroicBgm;
        [SerializeField] AudioClip _bossFinalBgm;
        [SerializeField] AudioClip _victoryBgm;
        [SerializeField] AudioClip _prologueBgm;
        [Header("BGM（第 1 章の無双）")]
        [SerializeField] AudioClip _musouBattleBgm;
        [SerializeField] AudioClip _musouWaveBgm;
        [SerializeField] AudioClip _musouAwakeningBgm;
        // スタッフロールの曲（未割り当てならプロローグの曲で代わりにする＝無音にしない）。
        [SerializeField] AudioClip _staffRollBgm;
        [Header("BGM（ムービー）")]
        // オープニング・エンディングのムービー専用曲（未割り当てならプロローグ／スタッフロールの曲で代わりにする）。
        [SerializeField] AudioClip _movieOpeningBgm;
        [SerializeField] AudioClip _movieEndingBgm;
        [Range(0f, 1f)] [SerializeField] float _bgmVolume = 0.7f; // 12-06 0.5→0.7：戦闘の効果音に埋もれていた（AudioBus.SfxTrim と組）

        Dictionary<SoundId, SoundEntry> _lookup;

        public float BgmVolume => _bgmVolume;

        public AudioClip GetBgm(BgmTrack track) => track switch
        {
            BgmTrack.Explore => _exploreBgm,
            BgmTrack.ExploreDark => _exploreDarkBgm != null ? _exploreDarkBgm : _exploreBgm,
            BgmTrack.ExploreCh2 => _exploreCh2Bgm != null ? _exploreCh2Bgm : _exploreBgm,
            BgmTrack.ExploreCh3 => _exploreCh3Bgm != null ? _exploreCh3Bgm : (_exploreDarkBgm != null ? _exploreDarkBgm : _exploreBgm),
            BgmTrack.ExploreCh4 => _exploreCh4Bgm != null ? _exploreCh4Bgm : _exploreBgm,
            BgmTrack.ExploreCh5 => _exploreCh5Bgm != null ? _exploreCh5Bgm : (_exploreDarkBgm != null ? _exploreDarkBgm : _exploreBgm),
            BgmTrack.ExploreCh6 => _exploreCh6Bgm != null ? _exploreCh6Bgm : (_exploreDarkBgm != null ? _exploreDarkBgm : _exploreBgm),
            BgmTrack.Battle => _battleBgm,
            BgmTrack.BattleFinal => _battleFinalBgm != null ? _battleFinalBgm : _battleBgm,
            BgmTrack.Boss => _bossBgm,
            BgmTrack.BossCrab => _bossCrabBgm != null ? _bossCrabBgm : _bossBgm,
            BgmTrack.BossFrog => _bossFrogBgm != null ? _bossFrogBgm : _bossBgm,
            BgmTrack.BossSnake => _bossSnakeBgm != null ? _bossSnakeBgm : _bossBgm,
            BgmTrack.BossShark => _bossSharkBgm != null ? _bossSharkBgm : _bossBgm,
            BgmTrack.BossBeast => _bossBeastBgm != null ? _bossBeastBgm : _bossBgm,
            BgmTrack.BossHeroic => _bossHeroicBgm != null ? _bossHeroicBgm : _bossBgm,
            BgmTrack.BossFinal => _bossFinalBgm != null ? _bossFinalBgm : _bossBgm,
            BgmTrack.Victory => _victoryBgm,
            BgmTrack.Prologue => _prologueBgm,
            // 無双の曲が未割り当てでも無音にならないよう、群れ戦の曲へ落とす。
            BgmTrack.MusouBattle => _musouBattleBgm != null ? _musouBattleBgm : _battleBgm,
            BgmTrack.MusouWave => _musouWaveBgm != null ? _musouWaveBgm : (_musouBattleBgm != null ? _musouBattleBgm : _battleBgm),
            BgmTrack.MusouAwakening => _musouAwakeningBgm != null ? _musouAwakeningBgm : (_musouBattleBgm != null ? _musouBattleBgm : _battleBgm),
            BgmTrack.StaffRoll => _staffRollBgm != null ? _staffRollBgm : _prologueBgm,
            BgmTrack.MovieOpening => _movieOpeningBgm != null ? _movieOpeningBgm : _prologueBgm,
            BgmTrack.MovieEnding => _movieEndingBgm != null ? _movieEndingBgm : (_staffRollBgm != null ? _staffRollBgm : _prologueBgm),
            _ => null,
        };

        /// <summary>種類の設定（無ければ null）。</summary>
        public SoundEntry Get(SoundId id)
        {
            if (_lookup == null) BuildLookup();
            return _lookup.TryGetValue(id, out var e) ? e : null;
        }

        void BuildLookup()
        {
            _lookup = new Dictionary<SoundId, SoundEntry>();
            foreach (var e in _sounds)
            {
                if (e != null && Enum.TryParse(e.Id, out SoundId id)) _lookup[id] = e;
            }
        }

        void OnEnable() => _lookup = null;

#if UNITY_EDITOR
        /// <summary>SoundId に足りない行を足す（Inspector で全種類が並ぶように）。既存の割り当ては触らない。</summary>
        void OnValidate() => EnsureAllEntries();

        /// <summary>SoundId に足りない行を足す（割り当てツールからも呼ぶ）。</summary>
        public void EnsureAllEntries()
        {
            _lookup = null;
            var have = new HashSet<string>();
            foreach (var e in _sounds) if (e != null) have.Add(e.Id);
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (have.Contains(id.ToString())) continue;
                _sounds.Add(new SoundEntry { Id = id.ToString(), Spatial = DefaultSpatial(id) });
            }
        }

        /// <summary>ゲームの流れ・UI の音は 2D（どこにいても同じ大きさ）。</summary>
        static bool DefaultSpatial(SoundId id) => id switch
        {
            SoundId.BonfireLit or SoundId.Rest or SoundId.Drink or SoundId.Heal or SoundId.EstusEmpty or SoundId.Respawn
                or SoundId.GateOpen or SoundId.TutorialStep or SoundId.ComboMilestone or SoundId.Cleared
                or SoundId.PerfectDodge or SoundId.PlayerDeath or SoundId.BossRoar or SoundId.BossPhaseShift
                or SoundId.BossDefeated or SoundId.VoiceAttack or SoundId.VoiceSpecial or SoundId.VoiceUltimate
                or SoundId.VoiceGuard or SoundId.VoiceHurt or SoundId.VoiceDeath or SoundId.VoiceVictory
                or SoundId.VoiceBattleStart or SoundId.CaptainAppear
                or SoundId.StoryOpen or SoundId.StoryLine or SoundId.StoryAwaken or SoundId.StoryRise
                or SoundId.StoryGreeting or SoundId.AreaName or SoundId.TreasureOpen or SoundId.MusouAwaken
                or SoundId.UiMove or SoundId.UiConfirm or SoundId.UiBack or SoundId.UiPause or SoundId.UiUnpause => false,
            _ => true,
        };
#endif
    }
}

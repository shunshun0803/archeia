using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatHud;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using TinkerTinker.Tutorial;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Audio
{
    /// <summary>
    /// 音の監督（VContainer のエントリポイント、PlayerControllerScope に相乗り）。
    /// ゲームの出来事を聞いて「何を・どこで」鳴らすかを決め、<see cref="ISoundPlayer"/> に頼む。音の中身（素材）は知らない。
    ///
    /// 【聞いているもの】CombatFx / CombatVfx と同じ窓口（CombatEventHub）と PlayerModel の状態変化。
    ///   ・攻撃の振り＝剣閃の区間が始まった瞬間（IsSwinging の立ち上がり）。押した瞬間ではなく「振った瞬間」に風切りを鳴らす。
    ///   ・当たり＝PlayerHitLanded。1 振りの最初の 1 体はしっかり、2 体目以降は小さく（群れで割れないように。さらに SoundThrottle が間引く）。
    ///   ・回避・ガード・パリィ・被弾・死亡、スキルの一撃（SkillCue）、雑魚の撃破、ボスの節目（BossCue）、ゲームの流れ（GameCue）。
    /// 【BGM】毎フレーム <see cref="BgmSelector"/> で曲を決める（クリア ＞ ボス戦 ＞ 平原の戦い ＞ 道中）。
    ///   ボス戦は「降りてきた（Arrive）」から「撃破・プレイヤーの復活」まで。倒れている間は BGM を絞る。
    ///   合図（Arrive）を取りこぼしてもボス戦の曲になるよう、ボスバーが出ている間（BossHudModel.Visible）もボス戦とみなす
    ///   （第 2 章のカニ戦で無音になったという報告への保険。状態から決めるので合図の順番に左右されない）。
    /// </summary>
    public sealed class AudioDirector : IStartable, ITickable, IDisposable
    {
        readonly ISoundPlayer _sound;
        readonly CombatEventHub _events;
        readonly PlayerModel _player;
        readonly PlayerHealthModel _health;
        readonly IPlayerView _playerView;
        readonly EncounterModel _encounter;
        readonly ComboCounterModel _combo;
        readonly TutorialModel _tutorial;
        readonly StoryModel _story;
        readonly BossHudModel _bossHud;
        readonly TinkerTinker.Menu.SettingsModel _settings;
        readonly TinkerTinker.Tide.TideModel _tide;
        readonly StageConfig _stage;
        readonly FoleyTracker _foley = new();
        readonly CompositeDisposable _disposables = new();

        int _lastHitSwing = int.MinValue;
        int _breathVoice = -1;
        float _lastKillSoundTime = float.NegativeInfinity;
        int _killSoundStreak;
        readonly System.Random _rng = new();

        /// <summary>蹴りの一撃の番号（PlayerPresenter が刃の一振りの番号に足す値と同じ）。</summary>
        const int KickSwingOffset = 1_000_000;
        /// <summary>通常の振りで掛け声を出す確率。</summary>
        public const float AttackVoiceChance = 0.35f;
        bool _bossBattle;
        bool _cleared;
        bool _bossFallen; // 章の最後のボスを倒した（結果が出るまで曲を戻さない）
        string _activeBossName = "";

        const float BgmFadeSeconds = 1.8f;
        /// <summary>【覚醒へ入るフェード】秒。決め音と同時に一気に替える（Docs/Notes/MusouBgm.md）。</summary>
        public const float AwakeningFadeInSeconds = 0.25f;
        /// <summary>【覚醒から戻るフェード】秒。覚醒の終わりの弱まる表示（MusouRunRules.AwakeningFadeSeconds）と同じ長さ。</summary>
        public const float AwakeningFadeOutSeconds = 1.0f;
        BgmTrack _lastBgm = BgmTrack.None;
        bool _lastAwakened;
        const float CrowdHitVolume = 0.45f; // 1 振りの 2 体目以降の当たりの音量

        public AudioDirector(ISoundPlayer sound, CombatEventHub events, PlayerModel player, PlayerHealthModel health,
                             IPlayerView playerView, EncounterModel encounter, ComboCounterModel combo, TutorialModel tutorial,
                             StoryModel story, TinkerTinker.Menu.SettingsModel settings, BossHudModel bossHud,
                             TinkerTinker.Tide.TideModel tide, StageConfig stage = null)
        {
            _tide = tide;
            _stage = stage;
            _bossHud = bossHud;
            _story = story;
            _settings = settings;
            _sound = sound;
            _events = events;
            _player = player;
            _health = health;
            _playerView = playerView;
            _encounter = encounter;
            _combo = combo;
            _tutorial = tutorial;
        }

        Vector3 PlayerPos => _playerView.CharacterPosition + Vector3.up;

        void Play(SoundId id, float volume = 1f) => _sound.Play(id, PlayerPos, volume);

        public void Start()
        {
            // --- プレイヤーの攻撃：振った瞬間（剣閃の区間の始まり）に風切り ---
            _player.IsSwinging
                .Where(s => s)
                .Subscribe(_ =>
                {
                    int step = _player.AttackStep.CurrentValue;
                    Play(SwingSound(step, _player.IsHeavyCombo));
                    // 掛け声：毎回だとうるさいので時々、締め・ダッシュ攻撃・致命の反撃は必ず（連打の間引きは SoundLibrary の最短間隔）。
                    if (ShouldVoiceAttack(step, _rng.NextDouble())) Play(SoundId.VoiceAttack);
                })
                .AddTo(_disposables);

            // 致命の一撃の構え：低い一打（地名の音と同じ予告編の重低音）＝刺す前の溜め。
            _events.DeathblowStarted
                .Subscribe(pos =>
                {
                    _sound.Play(SoundId.AreaName, pos, 0.8f);
                    DuckForBigMoment(); // 灯葬の溜め〜一撃：BGM を引いて重い効果音を立たせる
                })
                .AddTo(_disposables);

            _events.PlayerHitLanded
                .Subscribe(hit =>
                {
                    // 1 振りの最初の当たりはしっかり、同じ振りの 2 体目以降は小さく。
                    bool first = hit.SwingId != _lastHitSwing;
                    _lastHitSwing = hit.SwingId;
                    // 致命の一撃：重い斬撃に、無双乱舞の締めの大爆発の低音と掛け声を重ねる。
                    if (hit.Deathblow)
                    {
                        _sound.Play(SoundId.HitHeavyLayer, hit.Point, 1f);
                        _sound.Play(SoundId.UltimateFinale, hit.Point, 0.9f);
                        _sound.Play(SoundId.VoiceSpecial, hit.Point, 1f);
                    }
                    float vol = first ? 1f : CrowdHitVolume;
                    // 盾での打撃：重い打撃音に、盾が硬い物を打つ金属の鈍い響き（GuardBlock）を重ねる。蹴りより先に判定する（番号が大きいため）。
                    if (hit.Shape == HitShape.ShieldBash) { _sound.Play(SoundId.HitHeavy, hit.Point, vol); _sound.Play(SoundId.GuardBlock, hit.Point, vol * 0.8f); return; }
                    if (hit.SwingId >= KickSwingOffset) { _sound.Play(SoundId.KickHit, hit.Point, vol); return; }
                    _sound.Play(hit.Launch ? SoundId.HitHeavy : SoundId.Hit, hit.Point, vol);
                    // 1 振りの最初の当たりにだけ、装甲を打つ音を重ねる（群れ全員に重ねると濁る）。
                    if (first) _sound.Play(hit.Launch ? SoundId.HitHeavyLayer : SoundId.HitLayer, hit.Point);
                })
                .AddTo(_disposables);

            // --- 守り ---
            _player.EvadeDir.Pairwise().Where(p => p.Previous == 0 && p.Current != 0).Subscribe(_ => { Play(SoundId.Evade); Play(SoundId.FoleyEvade, 0.8f); }).AddTo(_disposables);
            // ロックオン中のステップから転がりへつないだ瞬間も回避の音（番号が 0 を通らずに転がりの番号へ変わる）。
            _player.EvadeDir.Pairwise().Where(p => p.Previous != 0 && PlayerModel.IsRollDir(p.Current) && !PlayerModel.IsRollDir(p.Previous))
                .Subscribe(_ => Play(SoundId.Evade)).AddTo(_disposables);
            // 攻撃の自動ブリンク：回避と同じ風切り（小さめ）。
            _events.PlayerBlinked.Subscribe(_ => { Play(SoundId.Evade, 0.55f); Play(SoundId.FoleyEvade, 0.5f); }).AddTo(_disposables);
            _events.PlayerDodged.Subscribe(_ => Play(SoundId.PerfectDodge)).AddTo(_disposables);
            _events.PlayerBlocked.Subscribe(h => _sound.Play(SoundId.GuardBlock, h.Point)).AddTo(_disposables);
            _events.PlayerParried.Subscribe(h =>
            {
                // パリィ成功：BGM を一瞬引いて金属の芯を重ね、見切った瞬間の快感を際立たせる。
                DuckForBigMoment();
                _sound.Play(SoundId.Parry, h.Point);
                _sound.Play(SoundId.GuardBlock, h.Point, 0.75f);
                Play(SoundId.VoiceGuard);
            }).AddTo(_disposables);
            _events.PlayerDamaged.Subscribe(h => { _sound.Play(SoundId.PlayerHurt, h.Point); Play(SoundId.VoiceHurt); }).AddTo(_disposables);
            _health.IsDead
                .Subscribe(dead =>
                {
                    if (dead) { Play(SoundId.PlayerDeath); Play(SoundId.VoiceDeath); }
                    // 倒れている間は全体をこもらせて BGM を絞る（スナップショット Dead。0.4 秒でなめらかに、復活は 0.8 秒で戻す）。
                    _sound.SetSnapshot(dead ? AudioSnapshot.Dead : AudioSnapshot.Default, dead ? 0.4f : 0.8f);
                })
                .AddTo(_disposables);

            // --- 足音：地面の種類で鳴らし分け、歩き→走り→スプリントで大きく ---
            _events.Footsteps
                .Subscribe(f =>
                {
                    var surface = ResolveSurface(f.Position);
                    _sound.Play(FootstepSound(surface), f.Position, FootstepVolume(f.Speed, f.Sprinting));
                })
                .AddTo(_disposables);

            // --- 重い着地：地面の足音を強く＋Heavy は低い一打（地面を叩く音を小さく）を重ねる ---
            _events.PlayerLanded
                .Subscribe(l =>
                {
                    var surface = ResolveSurface(l.Position);
                    _sound.Play(FootstepSound(surface), l.Position, surface == GroundSurface.Water ? 1.3f : 1f); // 水へ着地は大きなしぶき
                    _sound.Play(SoundId.FoleyLand, l.Position, l.Weight == LandWeight.Heavy ? 1f : 0.6f);
                    if (l.Weight == LandWeight.Heavy) _sound.Play(SoundId.BossStomp, l.Position, 0.35f);
                })
                .AddTo(_disposables);

            // --- スキル・無双乱舞の発動の声 ---
            _player.SkillIndex
                .Pairwise()
                .Where(p => p.Previous == 0 && p.Current != 0)
                .Subscribe(p =>
                {
                    // 派生攻撃は掛け声＋重い風切り、スキルは必殺技の声、無双乱舞は一番長い声。
                    if (PlayerModel.IsChargeIndex(p.Current)) { Play(SoundId.SwingHeavy); Play(SoundId.VoiceAttack); return; }
                    Play(p.Current == PlayerModel.UltimateSkillIndex ? SoundId.VoiceUltimate : SoundId.VoiceSpecial);
                })
                .AddTo(_disposables);

            // --- スキル・ビルド固有 SE・雑魚 ---
            _events.SkillCues.Subscribe(c =>
            {
                if (TrySkillSound(c.Kind, out var id)) _sound.Play(id, c.Position + Vector3.up);
                if (c.Kind == SkillFxKind.Finale) DuckForBigMoment(); // 無双乱舞の締め
            }).AddTo(_disposables);
            // 各ビルドの特殊攻撃・範囲発動に固有の属性 SE を重ねて、どれも同じ音にならないようにする。
            float lastBuildSe = -1f;
            bool CanPlayBuildSe(float gap = 0.12f)
            {
                if (Time.unscaledTime - lastBuildSe < gap) return false;
                lastBuildSe = Time.unscaledTime;
                return true;
            }
            _events.FireCues.Subscribe(c =>
            {
                if (c.Kind == FireCueKind.Explosion && CanPlayBuildSe(0.14f)) _sound.Play(SoundId.BossShotImpact, c.Position + Vector3.up, 0.85f);
                else if ((c.Kind == FireCueKind.Pillar || c.Kind == FireCueKind.Line) && CanPlayBuildSe(0.16f)) _sound.Play(SoundId.BossBreathBurst, c.Position + Vector3.up, 0.9f);
            }).AddTo(_disposables);
            _events.FrostCues.Subscribe(c =>
            {
                if (c.Kind == FrostCueKind.Shatter && CanPlayBuildSe(0.12f)) _sound.Play(SoundId.EnemyGuardBreak, c.Position + Vector3.up, 0.85f);
                else if (c.Kind == FrostCueKind.ColdBurst && CanPlayBuildSe(0.16f)) _sound.Play(SoundId.ShellDeflect, c.Position + Vector3.up, 0.8f);
            }).AddTo(_disposables);
            _events.ThunderCues.Subscribe(c =>
            {
                if ((c.Kind == ThunderCueKind.Strike || c.Kind == ThunderCueKind.Mastery) && CanPlayBuildSe(0.12f))
                    _sound.Play(SoundId.CrabElectric, c.Position + Vector3.up, c.Kind == ThunderCueKind.Mastery ? 1.0f : 0.78f);
            }).AddTo(_disposables);
            _events.PurifyCues.Subscribe(c =>
            {
                if (c.Kind == PurifyCueKind.Burst && CanPlayBuildSe(0.12f)) _sound.Play(SoundId.StoryGreeting, c.Position + Vector3.up, 0.9f);
                else if (c.Kind == PurifyCueKind.Wave && CanPlayBuildSe(0.18f)) _sound.Play(SoundId.UltimatePillar, c.Position + Vector3.up, 0.85f);
            }).AddTo(_disposables);
            _events.SteelCues.Subscribe(c =>
            {
                if (c.Kind == SteelCueKind.Counter && CanPlayBuildSe(0.14f)) _sound.Play(SoundId.Parry, c.Position + Vector3.up, 0.95f);
                else if ((c.Kind == SteelCueKind.Charge || c.Kind == SteelCueKind.StanceBegin) && CanPlayBuildSe(0.16f)) _sound.Play(SoundId.BossStomp, c.Position + Vector3.up, 0.9f);
            }).AddTo(_disposables);
            _events.AfterglowCues.Subscribe(c =>
            {
                if ((c.Kind == AfterglowCueKind.BladeSlash || c.Kind == AfterglowCueKind.TimeStopCut) && CanPlayBuildSe(0.10f))
                    _sound.Play(SoundId.SkillSlash, c.Position + Vector3.up, 0.85f);
            }).AddTo(_disposables);
            // ボスの名乗り（見せ場の Title）：BGM を引いて名乗りの咆哮・名前の表示を立たせる。
            // 同時に現在戦っているボス名を記録し、2 連戦（オルトロス → アルケウス等）でも専用 BGM へ自動で切り替える。
            _events.BossSpotlights.Subscribe(b =>
            {
                if (b.Kind == BossSpotlightKind.Arrive || b.Kind == BossSpotlightKind.Title)
                {
                    if (!string.IsNullOrEmpty(b.Name)) _activeBossName = b.Name;
                }
                else if (b.Kind == BossSpotlightKind.Defeated || b.Kind == BossSpotlightKind.Cancel)
                {
                    _activeBossName = "";
                }
                if (b.Kind == BossSpotlightKind.Title) DuckForBigMoment();
            }).AddTo(_disposables);
            _events.EnemyDefeated.Subscribe(p =>
            {
                _sound.Play(SoundId.GruntDeath, p + Vector3.up);
                // 短時間にまとめて斬り伏せた（マルチキル）ら、重い打撃レイヤーを重ねてなぎ倒し感を出す。
                float now = Time.unscaledTime;
                _killSoundStreak = now - _lastKillSoundTime <= 0.35f ? _killSoundStreak + 1 : 1;
                _lastKillSoundTime = now;
                if (_killSoundStreak >= 2) _sound.Play(SoundId.HitHeavyLayer, p + Vector3.up, 0.7f);
            }).AddTo(_disposables);
            _events.EnemyCues.Subscribe(c => _sound.Play(EnemySound(c.Kind), c.Position)).AddTo(_disposables);

            // --- ボス ---
            _events.BossCues
                .Subscribe(c =>
                {
                    if (IsBigBossCue(c.Kind)) DuckForBigMoment();
                    if (c.Kind == BossCueKind.Arrive) { _bossBattle = true; _bossFallen = false; Play(SoundId.VoiceBattleStart); }
                    if (c.Kind == BossCueKind.Defeated) { _bossBattle = false; if (c.Final) _bossFallen = true; }
                    if (c.Kind == BossCueKind.BreathEnd) { _sound.Stop(_breathVoice, 0.5f); _breathVoice = -1; return; }
                    // 中ボス（機械兵の武将）：ドラゴンの咆哮・悲鳴は合わないので、機械兵の音に置き換える。
                    // （試作のカニは非 Final だがカニの声を鳴らしたいので除く。章のシーンの非 Final は機騎士だけ＝今まで通り）
                    // 【なぜ 2D 相当で鳴らすか】大型ボスや中ボスの攻撃発生位置（頭・尻尾・着弾点）は 3D 減衰で埋もれやすいため、
                    // 戦闘中の攻撃・衝撃・咆哮 SE は距離減衰で消えないよう十分な音量で 2D 再生する。
                    if (!c.Final && c.Voice != BossVoice.Crab)
                    {
                        if (TryGeneralSound(c.Kind, out var gid)) PlayBossCueAudio(gid, c.Kind, c.Position);
                        return;
                    }
                    // 最後のボスでも体ごとに音を変える（第 2 章のカニは恐竜の咆哮ではなく海の怪物＋機械）。
                    if (c.Voice == BossVoice.Crab && TryCrabSound(c.Kind, out var cid))
                    {
                        PlayBossCueAudio(cid, c.Kind, c.Position);
                        return;
                    }
                    if (c.Voice == BossVoice.Frog && TryFrogSound(c.Kind, out var fid))
                    {
                        PlayBossCueAudio(fid, c.Kind, c.Position);
                        return;
                    }
                    if (c.Voice == BossVoice.Snake && TrySnakeSound(c.Kind, out var sid))
                    {
                        PlayBossCueAudio(sid, c.Kind, c.Position);
                        return;
                    }
                    if (c.Voice == BossVoice.Shark && TrySharkSound(c.Kind, out var shid))
                    {
                        PlayBossCueAudio(shid, c.Kind, c.Position);
                        return;
                    }
                    if (TryBossSound(c.Kind, out var id))
                    {
                        int voice = PlayBossCueAudio(id, c.Kind, c.Position);
                        if (c.Kind == BossCueKind.Breath)
                        {
                            _breathVoice = voice; // 止むまで鳴らして、止んだらフェードアウト
                            Play(SoundId.BossBreathBurst, 1.15f); // 出だしの「バチン」を重ねる
                        }
                    }
                })
                .AddTo(_disposables);
            _events.PlayerRespawned.Subscribe(_ => { _bossBattle = false; _activeBossName = ""; }).AddTo(_disposables); // ボス戦はやり直し（登場前へ）

            // --- ゲームの流れ ---
            _events.GameCues
                .Subscribe(c =>
                {
                    if (c == GameCue.Cleared) { _cleared = true; Play(SoundId.VoiceVictory); }
                    Play(GameSound(c), c == GameCue.LevelUp ? 0.75f : 1f);
                })
                .AddTo(_disposables);
            _encounter.Engaged
                .Pairwise()
                .Where(p => !p.Previous && p.Current)
                .Subscribe(_ => Play(SoundId.VoiceBattleStart)) // 平原で群れが動き出した
                .AddTo(_disposables);
            _encounter.BossUnlocked
                .Pairwise()
                .Where(p => !p.Previous && p.Current)
                .Subscribe(_ => Play(SoundId.GateOpen))
                .AddTo(_disposables);
            _tutorial.Step
                .Pairwise()
                .Where(p => p.Current != p.Previous)
                .Subscribe(_ => Play(SoundId.TutorialStep))
                .AddTo(_disposables);
            _combo.Milestones.Subscribe(_ => Play(SoundId.ComboMilestone)).AddTo(_disposables);

            // --- 設定の音量（タイトル・ポーズメニューで変える）：全体＝AudioListener、BGM・効果音＝SoundSystem ---
            _settings.Master.Subscribe(v => AudioListener.volume = v).AddTo(_disposables);
            _settings.Bgm.CombineLatest(_settings.Sfx, (b, s) => (b, s))
                .Subscribe(v => _sound.SetVolumes(v.b, v.s)).AddTo(_disposables);

            // --- 物語：プロローグの曲と、語り・目覚め・灯火の声・地名の効果音（すべて 2D）---
            _story.Cues
                .Subscribe(c =>
                {
                    if (TryStorySound(c, out var id)) Play(id); // 2D の音（SoundLibrary の Spatial OFF）なので位置は関係ない
                })
                .AddTo(_disposables);
        }

        /// <summary>物語の合図 → 効果音。</summary>
        public static bool TryStorySound(StoryCue cue, out SoundId id)
        {
            switch (cue)
            {
                case StoryCue.NarrationOpen: id = SoundId.StoryOpen; return true;
                case StoryCue.NarrationLine: id = SoundId.StoryLine; return true;
                case StoryCue.Awaken: id = SoundId.StoryAwaken; return true;
                case StoryCue.Rise: id = SoundId.StoryRise; return true;
                case StoryCue.Arrive: id = SoundId.Respawn; return true;
                case StoryCue.GreetingLine: id = SoundId.StoryGreeting; return true;
                case StoryCue.AreaName: id = SoundId.AreaName; return true;
                case StoryCue.MovieRed: id = SoundId.StoryOpen; return true;   // 重い角笛＝不吉な始まり
                case StoryCue.MovieRoar: id = SoundId.BossRoar; return true;
                case StoryCue.MovieTitle: id = SoundId.BossArrive; return true; // 映画的なホルン
                default: id = default; return false;
            }
        }

        /// <summary>大場面で BGM を約 -6dB・約 1.2 秒だけ引く（咆哮・形態変化・撃破・灯葬・ブレイズストーム・名乗り）。</summary>
        public const float DuckDepthDb = 6f, DuckSeconds = 1.2f;
        void DuckForBigMoment() => _sound.DuckBgm(DuckDepthDb, DuckSeconds);

        /// <summary>BGM を引く大場面のボスの節目か。</summary>
        public static bool IsBigBossCue(BossCueKind kind) =>
            kind == BossCueKind.Roar || kind == BossCueKind.PhaseShift || kind == BossCueKind.Defeated;

        /// <summary>足元の地面：水に浸かっていれば水（潮のある章のみ）、そうでなければ地形の塗り・床の名前から。</summary>
        GroundSurface ResolveSurface(Vector3 foot)
        {
            if (_tide.IsInitialized && FootstepSurface.IsWading(_tide.DepthAt(foot, foot.y))) return GroundSurface.Water;
            return FootstepSurface.Resolve(foot);
        }

        public void Tick()
        {
            // リバーブ領域の判定に使うリスナー位置、衣擦れ（動き出し・止まり）。
            _sound.SetListener(PlayerPos);
            switch (_foley.Update(_player.PlanarSpeed.CurrentValue, _playerView.IsGrounded, Time.unscaledTime))
            {
                case FoleyEvent.MoveStart: Play(SoundId.FoleyCloth, 0.7f); break;
                case FoleyEvent.MoveStop: Play(SoundId.FoleyArmor, 0.7f); break;
            }
            string regionId = _stage != null && _stage.Stage != null ? _stage.Stage.RegionId : "";
            bool finale = _stage != null && _stage.Stage != null && TinkerTinker.Story.StaffRollLogic.IsFinale(regionId, _stage.Stage.NextScenePath);
            var baseTrack = BgmSelector.Resolve(_cleared, _bossBattle || _bossHud.Visible.CurrentValue, _encounter.Engaged.CurrentValue, _encounter.BossUnlocked.CurrentValue,
                                                _story.InPrologue.CurrentValue, _story.InStaffRoll.CurrentValue, _story.Movie.CurrentValue,
                                                _bossFallen, finale);
            string bossName = _bossHud.Visible.CurrentValue && !string.IsNullOrEmpty(_bossHud.BossName.CurrentValue)
                ? _bossHud.BossName.CurrentValue
                : _activeBossName;
            var track = ResolveChapterBgm(baseTrack, regionId, bossName);

            // 第 1 章の無双：群れ戦・大群の波・覚醒の専用曲へ。覚醒中は環境音もこもらせる。
            bool awakened = _encounter.MusouRun && _encounter.Awakening.Active;
            track = ResolveMusouBgm(track, _encounter.MusouRun, _encounter.MusouPlaza, awakened, _encounter.MusouLastRush, _encounter.MusouArea.WavePlaza);
            if (awakened != _lastAwakened)
            {
                _lastAwakened = awakened;
                _sound.SetAwakened(awakened);
            }
            // 毎フレーム渡す（同じ曲なら SoundSystem が何もしない）。切り替わった瞬間だけ、フェードの長さと「続きから」が効く。
            _sound.SetBgm(track, BgmFadeFor(_lastBgm, track), resume: _lastBgm == BgmTrack.MusouAwakening);
            _lastBgm = track;
        }

        /// <summary>
        /// 第 1 章の無双の曲の振り分け（純粋関数・EditMode テスト `MusouBgmTests`）。
        /// 優先：覚醒 ＞ ボス曲（使徒・聖骸）＞ 大群の波 ＞ 群れ戦。無双でなければ何も変えない（他の章は今まで通り）。
        /// 【設計理由】覚醒は 8〜16 秒の「スター」の時間なので、使徒戦の途中でも覚醒の曲を優先する（2026-12-05 ユーザー決定）。
        /// プロローグとクリアの曲は物語の場面なので替えない。道中（広場の間）で覚醒しても覚醒の曲にする。
        /// </summary>
        /// <param name="lastRush">ラストラッシュ中は群れ戦の曲を大群の波の曲（重い太鼓＋ホルン）へ一段上げる（2026-12-06 L2）。</param>
        public static BgmTrack ResolveMusouBgm(BgmTrack track, bool musouRun, int plaza, bool awakened, bool lastRush = false, int wavePlaza = MusouRunRules.WavePlaza)
        {
            if (!musouRun) return track;
            if (track == BgmTrack.Victory || track == BgmTrack.Prologue || track == BgmTrack.StaffRoll || track == BgmTrack.None
                || track == BgmTrack.MovieOpening || track == BgmTrack.MovieEnding) return track;
            if (awakened) return BgmTrack.MusouAwakening;
            if (track == BgmTrack.Battle) return plaza == wavePlaza || lastRush ? BgmTrack.MusouWave : BgmTrack.MusouBattle;
            return track;
        }

        /// <summary>曲の切り替えのフェード（秒）。覚醒へは一気に、覚醒からは覚醒の終わりの表示に合わせて、他は今まで通り。</summary>
        /// <summary>ムービーの曲の入りのフェード（秒）。映像の頭と曲の頭を揃えるため短く。</summary>
        public const float MovieFadeInSeconds = 0.15f;

        public static float BgmFadeFor(BgmTrack from, BgmTrack to)
        {
            if (to == BgmTrack.MusouAwakening) return AwakeningFadeInSeconds;
            // ムービーの曲は尺に合わせて作ってあるので、映像と頭を揃える（ほぼフェードなしで入る）。
            if (to == BgmTrack.MovieOpening || to == BgmTrack.MovieEnding) return MovieFadeInSeconds;
            if (from == BgmTrack.MusouAwakening) return AwakeningFadeOutSeconds;
            return BgmFadeSeconds;
        }

        /// <summary>
        /// 基本の BGM 種類（道中・群れ戦・ボス戦）を、章の地方 ID と現在戦っているボス名に応じて専用トラックへ振り分ける。
        /// 【設計理由】全 6 章の道中と各ボスで音楽の雰囲気を変えつつ、SoundLibrary のフォールバックと組み合わせて
        /// どのシーンでも無音にならないようにする純粋関数（EditMode テスト可能）。
        /// </summary>
        public static BgmTrack ResolveChapterBgm(BgmTrack baseTrack, string regionId, string bossName)
        {
            string region = (regionId ?? "").Trim().ToLowerInvariant();
            string boss = bossName ?? "";

            switch (baseTrack)
            {
                case BgmTrack.Explore:
                    // 全 6 章それぞれ専用の道中 BGM へ振り分ける（未設定・第 1 章は Explore）。
                    return region switch
                    {
                        "ch2" => BgmTrack.ExploreCh2,
                        "ch3" => BgmTrack.ExploreCh3,
                        "ch4" => BgmTrack.ExploreCh4,
                        "ch5" => BgmTrack.ExploreCh5,
                        "ch6" => BgmTrack.ExploreCh6,
                        _ => BgmTrack.Explore,
                    };

                case BgmTrack.Battle:
                    // 第 6 章（最終決戦の火山炉）は群れ戦も終盤の激しい戦闘曲にする。
                    if (region == "ch6") return BgmTrack.BattleFinal;
                    return BgmTrack.Battle;

                case BgmTrack.Boss:
                    // ボス（聖骸）は 1 体ずつ専用曲、使徒（中ボス）は全章共通の曲（2026-12-12 ユーザー決定）。
                    // 1) 第 6 章の 2 連戦は名前で分ける（同じ章に聖骸が 2 体いるので章だけでは決められない）。
                    if (ContainsAny(boss, "アルケウス")) return BgmTrack.BossFinal;
                    if (ContainsAny(boss, "オルトロス")) return BgmTrack.BossBeast;
                    // 2) 使徒は共通の曲。
                    if (ContainsAny(boss, "使徒", "ヴルカン", "ヴァルガ", "グラウコス", "ネブラ", "シラヌイ", "テンペスタ", "機騎士"))
                        return BgmTrack.BossHeroic;
                    // 3) 聖骸を名前で（今の名前と昔の名前の両方）。
                    if (ContainsAny(boss, "カルキノス", "巨蟹", "カニ", "蟹")) return BgmTrack.BossCrab;
                    if (ContainsAny(boss, "バトラクス", "カエル", "蛙", "ガマ")) return BgmTrack.BossFrog;
                    if (ContainsAny(boss, "ナーガラジャ", "大蛇", "ヘビ", "蛇")) return BgmTrack.BossSnake;
                    if (ContainsAny(boss, "テュポーン", "サメ", "鮫")) return BgmTrack.BossShark;
                    // 4) 名前で決まらなければ章で決める（2026-12-12：名前を変えた後も探す言葉が古いままで、
                    //    第 2・3 章のボスに第 1 章の竜の曲が流れていた。名前が変わっても章の曲が外れないようにする）。
                    return region switch
                    {
                        "ch2" => BgmTrack.BossCrab,
                        "ch3" => BgmTrack.BossFrog,
                        "ch4" => BgmTrack.BossSnake,
                        "ch5" => BgmTrack.BossShark,
                        "ch6" => BgmTrack.BossBeast,
                        _ => BgmTrack.Boss, // 第 1 章の古竜ウラノス
                    };

                default:
                    return baseTrack;
            }
        }

        static bool ContainsAny(string text, params string[] keywords)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (text.IndexOf(keywords[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        public static SoundId FootstepSound(GroundSurface surface) => surface switch
        {
            GroundSurface.Dirt => SoundId.FootstepDirt,
            GroundSurface.Stone => SoundId.FootstepStone,
            GroundSurface.Wood => SoundId.FootstepWood,
            GroundSurface.Water => SoundId.FootstepWater,
            _ => SoundId.FootstepGrass,
        };

        /// <summary>足音の大きさ：歩き 0.35 → 走り 0.6 → スプリント 0.85（速いほど強く踏む）。</summary>
        public static float FootstepVolume(float speed, bool sprinting)
        {
            if (sprinting) return 0.85f;
            return Mathf.Lerp(0.35f, 0.6f, Mathf.InverseLerp(1.5f, 5f, speed));
        }

        /// <summary>この振りで掛け声を出すか。締め（4 段目）・ダッシュ攻撃・致命の反撃は必ず、それ以外は確率で。</summary>
        public static bool ShouldVoiceAttack(int step, double random01)
        {
            if (step == 4 || step == PlayerModel.DashAttackStep || step == PlayerModel.RiposteStep) return true;
            return random01 < AttackVoiceChance;
        }

        /// <summary>攻撃の段とコンボの種類から、振りの音を選ぶ。</summary>
        public static SoundId SwingSound(int step, bool heavyCombo)
        {
            if (step == PlayerModel.DashAttackStep) return SoundId.DashAttack;
            if (step == PlayerModel.RiposteStep) return SoundId.Riposte;
            if (heavyCombo) return SoundId.SwingHeavy;
            return step == 4 ? SoundId.Kick : SoundId.SwingLight; // 通常コンボの 4 段目は蹴り
        }

        public static bool TrySkillSound(SkillFxKind kind, out SoundId id)
        {
            id = kind switch
            {
                SkillFxKind.Shockwave => SoundId.SkillShockwave,
                SkillFxKind.SlashFan => SoundId.SkillSlash,
                SkillFxKind.SlashWave => SoundId.SkillWave,
                SkillFxKind.Spin => SoundId.SkillSpin,
                SkillFxKind.Pillar => SoundId.UltimatePillar,
                SkillFxKind.Finale => SoundId.UltimateFinale,
                _ => default,
            };
            return kind != SkillFxKind.None;
        }

        public static bool TryBossSound(BossCueKind kind, out SoundId id)
        {
            switch (kind)
            {
                case BossCueKind.Arrive: id = SoundId.BossArrive; return true;
                case BossCueKind.LandingImpact: id = SoundId.BossLanding; return true;
                case BossCueKind.Roar: id = SoundId.BossRoar; return true;
                case BossCueKind.PhaseShift: id = SoundId.BossPhaseShift; return true;
                case BossCueKind.Knockdown: id = SoundId.BossKnockdown; return true;
                case BossCueKind.Defeated: id = SoundId.BossDefeated; return true;
                case BossCueKind.TakeOff: id = SoundId.BossTakeOff; return true;
                case BossCueKind.Stomp: id = SoundId.BossStomp; return true;
                case BossCueKind.Telegraph:
                case BossCueKind.LeapAim: id = SoundId.BossTelegraph; return true; // 大跳躍・地中から：着地点を狙った予告
                case BossCueKind.Glint: id = SoundId.StoryLine; return true;       // 当てる部位の光り：小さなきらめき
                case BossCueKind.Swing: id = SoundId.BossSwing; return true;
                case BossCueKind.Breath: id = SoundId.BossBreath; return true;
                case BossCueKind.Shot: id = SoundId.BossShot; return true;
                case BossCueKind.ShotImpact: id = SoundId.BossShotImpact; return true;
                case BossCueKind.Geyser: id = SoundId.CrabShotImpact; return true; // 水が噴き上がる
                default: id = default; return false;
            }
        }

        /// <summary>中ボス（機械兵の武将）の節目の音。咆哮（抜刀の名乗り）は隊長の出現音、撃破は機械兵の停止音。鳴らさない節目は false。</summary>
        /// <summary>
        /// 機械のカニ（第 2 章のボス）の節目の音。咆哮（名乗り・挑発）・形態変化＝海の怪物の叫び、爪＝重い金属の風切り、
        /// 泡＝ぬめった音、電撃の輪＝放電、ダウン＝モーターが止まる音。登場・着地・叩きつけ・撃破などはドラゴンと同じ音。
        /// </summary>
        public static bool TryCrabSound(BossCueKind kind, out SoundId id)
        {
            switch (kind)
            {
                case BossCueKind.Roar:
                case BossCueKind.PhaseShift: id = SoundId.CrabRoar; return true;
                case BossCueKind.Swing: id = SoundId.CrabSwing; return true;
                case BossCueKind.Shot: id = SoundId.CrabShot; return true;
                case BossCueKind.ShotImpact: id = SoundId.CrabShotImpact; return true;
                case BossCueKind.ElectricRing: id = SoundId.CrabElectric; return true;
                case BossCueKind.Knockdown: id = SoundId.CrabKnockdown; return true;
                default: return TryBossSound(kind, out id);
            }
        }

        /// <summary>
        /// カエルの節目の音。声（名乗り・形態変化・振り）だけ差し替え、着地・ロケット・ダウン・撃破などは竜の音のまま
        /// （機械の体の重い音は同じでよい）。
        /// </summary>
        public static bool TryFrogSound(BossCueKind kind, out SoundId id)
        {
            switch (kind)
            {
                case BossCueKind.Roar: id = SoundId.FrogRoar; return true;
                case BossCueKind.PhaseShift: id = SoundId.FrogPhase; return true;
                case BossCueKind.Swing: id = SoundId.FrogSwing; return true;
                default: return TryBossSound(kind, out id);
            }
        }

        /// <summary>ヘビの節目の音。声（名乗り・形態変化）と振りだけ差し替え、地中から飛び出す衝撃・礫・ダウン・撃破は竜の音のまま。</summary>
        public static bool TrySnakeSound(BossCueKind kind, out SoundId id)
        {
            switch (kind)
            {
                case BossCueKind.Roar: id = SoundId.SnakeRoar; return true;
                case BossCueKind.PhaseShift: id = SoundId.SnakeRoar; return true;
                case BossCueKind.Swing: id = SoundId.SnakeSwing; return true;
                default: return TryBossSound(kind, out id);
            }
        }

        /// <summary>
        /// サメの節目の音（新しい素材は足さず、手持ちを組み合わせる）。名乗り・形態変化＝蛇の甲高い叫び（SnakeRoar を低く鳴らした物）、
        /// 水柱・潜る・飛び出す＝カニの水の音、振り＝カニの金属の刃の風切り、電撃＝カニの放電。それ以外は竜の音のまま。
        /// </summary>
        public static bool TrySharkSound(BossCueKind kind, out SoundId id)
        {
            switch (kind)
            {
                case BossCueKind.Roar: id = SoundId.SnakeRoar; return true;
                case BossCueKind.PhaseShift: id = SoundId.CrabRoar; return true;
                case BossCueKind.Swing: id = SoundId.CrabSwing; return true;
                case BossCueKind.Geyser: id = SoundId.CrabElectric; return true;
                case BossCueKind.ElectricRing: id = SoundId.CrabElectric; return true;
                default: return TryBossSound(kind, out id);
            }
        }

        /// <summary>
        /// ボス戦の SE 再生：攻撃・衝撃・咆哮など重要 cue は巨大ボスの距離減衰で消えないよう 2D（1.15 倍音量）で確実に届ける。
        /// </summary>
        int PlayBossCueAudio(SoundId id, BossCueKind kind, Vector3 position)
        {
            switch (kind)
            {
                case BossCueKind.Swing:
                case BossCueKind.Stomp:
                case BossCueKind.Shot:
                case BossCueKind.ShotImpact:
                case BossCueKind.LandingImpact:
                case BossCueKind.ElectricRing:
                case BossCueKind.Geyser:
                case BossCueKind.Roar:
                case BossCueKind.PhaseShift:
                case BossCueKind.TakeOff:
                case BossCueKind.Telegraph:
                case BossCueKind.LeapAim:
                    return _sound.Play(id, PlayerPos, 1.15f);
                default:
                    return _sound.Play(id, position, 1.0f);
            }
        }

        public static bool TryGeneralSound(BossCueKind kind, out SoundId id)
        {
            switch (kind)
            {
                case BossCueKind.Roar:
                case BossCueKind.PhaseShift: id = SoundId.CaptainAppear; return true;
                case BossCueKind.Defeated: id = SoundId.GruntDeath; return true;
                case BossCueKind.LandingImpact: id = SoundId.BossLanding; return true;
                case BossCueKind.Stomp: id = SoundId.BossStomp; return true;
                case BossCueKind.Swing: id = SoundId.BossSwing; return true;
                case BossCueKind.Shot: id = SoundId.BossShot; return true;
                case BossCueKind.ShotImpact: id = SoundId.BossShotImpact; return true;
                case BossCueKind.Breath: id = SoundId.BossBreath; return true;
                case BossCueKind.ElectricRing: id = SoundId.CrabElectric; return true;
                case BossCueKind.TakeOff: id = SoundId.BossTakeOff; return true;
                case BossCueKind.Telegraph:
                case BossCueKind.LeapAim: id = SoundId.BossTelegraph; return true; // 大跳躍・地中から：着地点を狙った予告
                case BossCueKind.Glint: id = SoundId.StoryLine; return true;
                case BossCueKind.Geyser: id = SoundId.CrabShotImpact; return true;
                default: id = default; return false; // 登場（Arrive）の角笛・ダウンの悲鳴などは鳴らさない
            }
        }

        public static SoundId EnemySound(EnemyCueKind kind) => kind switch
        {
            EnemyCueKind.Blocked => SoundId.EnemyBlock,
            EnemyCueKind.ShellDeflect => SoundId.ShellDeflect,
            EnemyCueKind.WeakPointHit => SoundId.HitHeavyLayer, // 弱い所＝装甲を強く打つ音を重ねる
            EnemyCueKind.GuardBroken => SoundId.EnemyGuardBreak,
            EnemyCueKind.PartBroken => SoundId.EnemyGuardBreak, // 部位が千切れる＝崩れる音（重い当たりの音は当たりの方で鳴る）
            EnemyCueKind.ShotCharge => SoundId.EnemyShotCharge,
            EnemyCueKind.ShotFired => SoundId.EnemyShot,
            EnemyCueKind.ShotImpact => SoundId.EnemyShotImpact,
            EnemyCueKind.BaseCaptured => SoundId.GateOpen, // 楔が味方の色に変わる「開けた」音
            EnemyCueKind.AmbushRise => SoundId.CrabShotImpact,
            EnemyCueKind.DiverSplash => SoundId.CrabShotImpact, // 水に潜る・飛び出す水音 // 水・土を割って這い出る（泡が弾ける音を流用）
            EnemyCueKind.SquadCleared => SoundId.ComboMilestone,
            EnemyCueKind.WallSlam => SoundId.HitHeavyLayer, // 壁に叩きつけられた＝装甲を強く打つ音
            _ => SoundId.CaptainAppear,
        };

        public static SoundId GameSound(GameCue cue) => cue switch
        {
            GameCue.BonfireLit => SoundId.BonfireLit,
            GameCue.Rest => SoundId.Rest,
            GameCue.Drink => SoundId.Drink,
            GameCue.Heal => SoundId.Heal,
            GameCue.EstusEmpty => SoundId.EstusEmpty,
            GameCue.Respawn => SoundId.Respawn,
            GameCue.Treasure => SoundId.TreasureOpen,
            GameCue.Sluice => SoundId.GateOpen, // 水門＝重い仕掛けが動く音（門が開く音を流用）
            GameCue.Mirror => SoundId.UiConfirm, // 鏡の台が回る小さな音（決定の音を流用）
            GameCue.MusouMilestone => SoundId.ComboMilestone,
            GameCue.LevelUp => SoundId.ComboMilestone, // レベルアップ時の祝福チャイム（宝箱音に重ねる）
            GameCue.MusouAwakening => SoundId.MusouAwaken, // 覚醒の入りの決め音（曲の切り替えと同時）
            GameCue.LastRush => SoundId.BossStomp,         // 最後の突撃：太鼓のような重い一打（暗転と同時）
            GameCue.AreaSecured => SoundId.BossKnockdown,  // エリア制圧の締め：重く崩れる音（スローと同時）
            _ => SoundId.Cleared,
        };

        public void Dispose() => _disposables.Dispose();
    }
}

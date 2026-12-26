using System;
using UnityEngine;

namespace TinkerTinker.Audio
{
    // =====================================================================================================================
    // 【なぜ AudioMixer アセットではなくコードのバスか】
    //   AudioMixer（.mixer）の作成・グループ追加・パラメータの Expose は UnityEditor.Audio.AudioMixerController（internal）の
    //   リフレクションでしか作れず、Unity のバージョンで壊れやすい。そこで「同じ構造（Master/BGM/SFX/Voice/Ambience/UI のグループ、
    //   スナップショット、ダッキング、ローパス、リバーブセンド）」を、純粋 C#（このファイル）＋ AudioSource 設定
    //   （AudioLowPassFilter / AudioReverbFilter / priority）で組んだ。ロジックが純粋なので EditMode テストで固められる。
    //   将来 .mixer に移すなら、AudioBus の Gain/Cutoff を Exposed Parameter へ書く 1 か所を差し替えるだけで済む。
    // =====================================================================================================================

    /// <summary>ミキサーのグループ相当。効果音・声・UI・環境音・BGM に振り分ける（Master は AudioListener.volume）。</summary>
    public enum AudioCategory { Master, Bgm, Sfx, Voice, Ambience, UI }

    /// <summary>
    /// 状態（スナップショット相当）。Default＝普段、Pause＝一時停止（UI 以外をこもらせる）、Dead＝倒れている間（全体をこもらせ BGM を絞る）。
    /// </summary>
    public enum AudioSnapshot { Default, Pause, Dead }

    /// <summary>SoundId → カテゴリ・優先度の対応表（純粋関数・テスト `AudioPolishTests`）。</summary>
    public static class SoundCategories
    {
        public static AudioCategory Of(SoundId id)
        {
            switch (id)
            {
                // 声（主人公の声・ボスの咆哮・隊長の名乗り・灯火の声）
                case SoundId.VoiceAttack: case SoundId.VoiceSpecial: case SoundId.VoiceUltimate: case SoundId.VoiceGuard:
                case SoundId.VoiceHurt: case SoundId.VoiceDeath: case SoundId.VoiceVictory: case SoundId.VoiceBattleStart:
                case SoundId.BossRoar: case SoundId.BossPhaseShift: case SoundId.BossKnockdown: case SoundId.BossDefeated:
                case SoundId.CrabRoar: case SoundId.FrogRoar: case SoundId.FrogPhase: case SoundId.SnakeRoar:
                case SoundId.CaptainAppear: case SoundId.StoryGreeting:
                    return AudioCategory.Voice;
                // UI（メニュー・画面に出る合図）。一時停止中もこもらせない
                case SoundId.UiMove: case SoundId.UiConfirm: case SoundId.UiBack: case SoundId.UiPause: case SoundId.UiUnpause:
                case SoundId.TutorialStep: case SoundId.ComboMilestone: case SoundId.StoryOpen: case SoundId.StoryLine:
                case SoundId.AreaName:
                    return AudioCategory.UI;
                default:
                    return AudioCategory.Sfx;
            }
        }
    }

    /// <summary>
    /// 音の重要度（0=最重要 … 3=雑音）。ボスの節目・プレイヤーの命に関わる音は、雑魚の足音・撃破音の山に埋もれず、
    /// 声部（AudioSource）が足りない時も奪われない。AudioSource.priority（0=最優先 … 256）にも写す。
    /// </summary>
    public static class SoundPriority
    {
        public const int Critical = 0, High = 1, Normal = 2, Low = 3;

        public static int Of(SoundId id)
        {
            switch (id)
            {
                case SoundId.PlayerDeath: case SoundId.VoiceDeath: case SoundId.BossRoar: case SoundId.BossPhaseShift:
                case SoundId.BossDefeated: case SoundId.BossArrive: case SoundId.BossLanding: case SoundId.UltimateFinale:
                case SoundId.UltimatePillar: case SoundId.Cleared: case SoundId.CrabRoar: case SoundId.FrogRoar:
                case SoundId.FrogPhase: case SoundId.SnakeRoar: case SoundId.StoryOpen:
                case SoundId.MusouAwaken: // 覚醒の決め音は群れの撃破音の山に埋もれさせない
                case SoundId.UiMove: case SoundId.UiConfirm: case SoundId.UiBack: case SoundId.UiPause: case SoundId.UiUnpause:
                    return Critical;
                case SoundId.Parry: case SoundId.GuardBlock: case SoundId.PerfectDodge: case SoundId.PlayerHurt:
                case SoundId.VoiceSpecial: case SoundId.VoiceUltimate: case SoundId.VoiceGuard: case SoundId.VoiceHurt:
                case SoundId.VoiceVictory: case SoundId.VoiceBattleStart: case SoundId.SkillShockwave: case SoundId.SkillSlash:
                case SoundId.SkillWave: case SoundId.SkillSpin: case SoundId.BossKnockdown: case SoundId.BossBreath:
                case SoundId.BossBreathBurst: case SoundId.BossStomp: case SoundId.BossTakeOff: case SoundId.BossShot:
                case SoundId.BossTelegraph: case SoundId.CaptainAppear: case SoundId.GateOpen: case SoundId.Respawn:
                case SoundId.CrabElectric: case SoundId.CrabKnockdown: case SoundId.ShellDeflect:
                    return High;
                // 雑魚の山・足元の細かい音は最後に奪われる側
                case SoundId.GruntDeath: case SoundId.HitLayer: case SoundId.HitHeavyLayer: case SoundId.EnemyBlock:
                case SoundId.EnemyGuardBreak: case SoundId.EnemyShot: case SoundId.EnemyShotImpact: case SoundId.EnemyShotCharge:
                case SoundId.FootstepGrass: case SoundId.FootstepDirt: case SoundId.FootstepStone: case SoundId.FootstepWater:
                case SoundId.FootstepWood: case SoundId.FoleyCloth: case SoundId.FoleyArmor: case SoundId.FoleyEvade:
                case SoundId.FoleyLand: case SoundId.VoiceAttack:
                    return Low;
                default:
                    return Normal;
            }
        }

        /// <summary>重要度 → AudioSource.priority（0=最優先）。BGM は 0 固定なので効果音は 32 から。</summary>
        public static int ToUnityPriority(int priority) => 32 + Mathf.Clamp(priority, 0, 3) * 64;
    }

    /// <summary>
    /// 声部（AudioSource）の取り合い。空きがあればそれを、無ければ「新しい音より重要でない音の中で、一番重要でなく一番古い物」を奪う。
    /// 全部が新しい音より重要なら奪わない（-1＝新しい音を捨てる）。純粋関数・テスト `AudioPolishTests`。
    /// 【なぜ】以前は順番に古い物を奪っていたので、雑魚の足音の山でボスの咆哮が途切れる／咆哮が足音を消すのが運任せだった。
    /// </summary>
    public static class VoiceStealing
    {
        public static int Pick(int newPriority, bool[] playing, int[] priority, float[] startTime, int count)
        {
            for (int i = 0; i < count; i++) if (!playing[i]) return i;
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if (priority[i] < newPriority) continue; // 自分より重要な音は奪わない
                if (best < 0 || priority[i] > priority[best] || (priority[i] == priority[best] && startTime[i] < startTime[best])) best = i;
            }
            return best;
        }
    }

    /// <summary>
    /// BGM のダッキング包絡線（純粋 C#・テスト）。大場面（咆哮・撃破・灯葬・無双乱舞の締め・名乗り）で BGM を depthDb だけ素早く下げ、
    /// 少し保ち、ゆっくり戻す。attack 0.1 秒 → 保持 → release 0.5 秒（全体 totalSeconds）。実時間で進める。
    /// 続けて来たら深い方を採り、保持を延ばす（段が付かず一続きに聞こえる）。
    /// </summary>
    public sealed class DuckEnvelope
    {
        public float AttackSeconds = 0.1f, ReleaseSeconds = 0.5f;
        float _depthDb, _level, _hold;

        /// <summary>今の乗数（1=そのまま、-6dB で約 0.5）。</summary>
        public float Gain => DbToLinear(-_depthDb * _level);
        public float Level => _level;

        public void Trigger(float depthDb, float totalSeconds)
        {
            depthDb = Mathf.Max(0f, depthDb);
            // 今まだ効いている深さと比べて深い方に（浅い要求で戻りかけを上書きしない）。
            float current = _level > 0f ? _depthDb : 0f;
            _depthDb = Mathf.Max(current, depthDb);
            _hold = Mathf.Max(_hold, Mathf.Max(0f, totalSeconds - AttackSeconds - ReleaseSeconds));
        }

        public void Tick(float dt)
        {
            if (_hold > 0f)
            {
                _level = Mathf.MoveTowards(_level, 1f, dt / Mathf.Max(0.001f, AttackSeconds));
                if (_level >= 1f) _hold = Mathf.Max(0f, _hold - dt);
            }
            else
            {
                _level = Mathf.MoveTowards(_level, 0f, dt / Mathf.Max(0.001f, ReleaseSeconds));
                if (_level <= 0f) _depthDb = 0f;
            }
        }

        public static float DbToLinear(float db) => Mathf.Pow(10f, db / 20f);
    }

    /// <summary>
    /// ミキサー相当の状態（純粋 C#）：スナップショット（ローパスとBGM量）・ダッキング・設定の音量。
    /// 毎フレーム実時間 dt で Tick し、SoundSystem が Gain / Cutoff を AudioSource に書く。
    /// </summary>
    public sealed class AudioBus
    {
        public const float OpenCutoff = 22000f;
        public const float PauseCutoff = 800f;
        public const float DeadCutoff = 1200f;
        public const float PauseBgmGain = 0.45f;
        public const float DeadBgmGain = 0.25f;
        /// <summary>
        /// 覚醒中の環境音（風・草原の音・道中の曲の残り）のカットオフ(Hz)。
        /// 覚醒の曲と自分の攻撃音を立たせ、「世界が変わった」差を作る（Docs/Notes/MusouBgm.md）。
        /// 1500Hz＝声や金属の高い成分が消えて「遠くでこもる」程度。一時停止（800）ほど強くはしない。
        /// TODO：敵の音（足音・攻撃）も分けてこもらせるなら、Sfx を自分／敵のカテゴリに分ける。
        /// </summary>
        public const float AwakeningAmbienceCutoff = 1500f;
        /// <summary>
        /// 【効果音の下げ幅】倍：効果音（Sfx。声・UI は除く）だけに掛ける。2026-12-06 ユーザー「戦闘中 SE がでかすぎて BGM が聞こえない」。
        /// 無双は 1 振りで何体も当たり、打撃・撃破・火花の音が同時に重なるので、1 つ 1 つの音を少しずつ下げる（0.75 ≒ -2.5dB）。
        /// 声（咆哮・名乗り）と UI の合図は情報なので下げない（桜井氏の効果音の優先順位：撃破 ＞ ヒット ＞ 声 …、環境音は最低）。
        /// </summary>
        public const float SfxTrim = 0.75f;

        /// <summary>【混み合いの始まり】声部：鳴っている効果音がこれ以下なら下げない（1 対 1 の手応えは残す）。</summary>
        public const int CrowdFreeVoices = 3;
        /// <summary>【混み合いの下限】倍：どれだけ重なってもここより下げない（撃破の音が消えないように）。</summary>
        public const float CrowdMinGain = 0.5f;

        /// <summary>
        /// 同時に鳴っている効果音の数での、新しく鳴らす効果音の音量の倍率。
        /// 【なぜ √】n 個の音が同時に鳴ると音圧はおよそ √n 倍に積もる（位相のばらばらな音の足し算）。
        /// そこで 3 個を超えた分を 1/√(n/3) で打ち消し、群れを薙いだ瞬間の合計の大きさを 3 個鳴っている時と同じくらいに揃える＝BGM を埋めない。
        /// </summary>
        public static float CrowdGain(int playingSfx)
        {
            if (playingSfx <= CrowdFreeVoices) return 1f;
            return Mathf.Max(CrowdMinGain, 1f / Mathf.Sqrt((float)playingSfx / CrowdFreeVoices));
        }

        readonly float[] _logCutoff = new float[6]; // カテゴリごとの今のカットオフ（log2 Hz で補間＝音程の感覚に合う）
        readonly DuckEnvelope _duck = new();
        float _bgmSnapshotGain = 1f;
        float _settingBgm = 1f, _settingSfx = 1f;
        float _fadeSeconds = 0.25f;

        public AudioSnapshot Snapshot { get; private set; } = AudioSnapshot.Default;
        /// <summary>覚醒中か。スナップショットとは別に持つ（一時停止を閉じた時に Default へ戻されても、覚醒のこもりが消えないように）。</summary>
        public bool Awakened { get; private set; }
        public void SetAwakened(bool on) => Awakened = on;
        public float DuckGain => _duck.Gain;
        public float BgmSnapshotGain => _bgmSnapshotGain;

        public AudioBus()
        {
            for (int i = 0; i < _logCutoff.Length; i++) _logCutoff[i] = Mathf.Log(OpenCutoff, 2f);
        }

        public void SetSnapshot(AudioSnapshot snapshot, float fadeSeconds)
        {
            Snapshot = snapshot;
            _fadeSeconds = Mathf.Max(0.01f, fadeSeconds);
        }

        public void Duck(float depthDb, float totalSeconds) => _duck.Trigger(depthDb, totalSeconds);

        public void SetSettings(float bgm, float sfx)
        {
            _settingBgm = Mathf.Clamp01(bgm);
            _settingSfx = Mathf.Clamp01(sfx);
        }

        /// <summary>スナップショットが決める目標のカットオフ(Hz)。</summary>
        public static float TargetCutoff(AudioSnapshot s, AudioCategory c, bool awakened = false)
        {
            switch (s)
            {
                case AudioSnapshot.Pause: return c == AudioCategory.UI ? OpenCutoff : PauseCutoff;
                case AudioSnapshot.Dead: return c == AudioCategory.UI ? OpenCutoff : DeadCutoff;
                // 一時停止・倒れている間の方が強いので、覚醒のこもりは普段の時だけ掛ける。
                default: return awakened && c == AudioCategory.Ambience ? AwakeningAmbienceCutoff : OpenCutoff;
            }
        }

        public static float TargetBgmGain(AudioSnapshot s) =>
            s == AudioSnapshot.Pause ? PauseBgmGain : s == AudioSnapshot.Dead ? DeadBgmGain : 1f;

        public void Tick(float dt)
        {
            // 指数でなめらかに近づける（fade 秒でほぼ到達＝時定数は fade/3）。
            float k = 1f - Mathf.Exp(-3f * dt / _fadeSeconds);
            for (int i = 0; i < _logCutoff.Length; i++)
            {
                float target = Mathf.Log(TargetCutoff(Snapshot, (AudioCategory)i, Awakened), 2f);
                _logCutoff[i] = Mathf.Lerp(_logCutoff[i], target, k);
            }
            _bgmSnapshotGain = Mathf.Lerp(_bgmSnapshotGain, TargetBgmGain(Snapshot), k);
            _duck.Tick(dt);
        }

        /// <summary>今のカットオフ(Hz)。20kHz 以上は「フィルターなし」とみなして構わない。</summary>
        public float Cutoff(AudioCategory c) => Mathf.Pow(2f, _logCutoff[(int)c]);

        /// <summary>カテゴリの音量（設定×ダッキング×スナップショット）。効果音系は鳴らす瞬間に焼く、BGM 系は毎フレーム。</summary>
        public float Gain(AudioCategory c)
        {
            switch (c)
            {
                case AudioCategory.Bgm:
                case AudioCategory.Ambience:
                    return _settingBgm * _duck.Gain * _bgmSnapshotGain;
                case AudioCategory.Master: return 1f;
                case AudioCategory.Sfx: return _settingSfx * SfxTrim;
                default: return _settingSfx;
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // 場所のリバーブ
    // ---------------------------------------------------------------------------------------------------------------------

    public enum ReverbPreset { Open, Hall, StoneCorridor, Cave, Forest }

    /// <summary>AudioReverbFilter に渡す値（ミリベル等は Unity の単位）。</summary>
    public struct ReverbParams
    {
        public float Room, RoomHF, DecayTime, DecayHFRatio, Reflections, Reverb, Diffusion, Density;

        /// <summary>wet（Room/Reflections/Reverb のミリベル）は線形の振幅で混ぜてから戻す＝重みに対して自然に増える。</summary>
        public static ReverbParams Lerp(in ReverbParams a, in ReverbParams b, float t)
        {
            t = Mathf.Clamp01(t);
            return new ReverbParams
            {
                Room = LerpMb(a.Room, b.Room, t),
                RoomHF = Mathf.Lerp(a.RoomHF, b.RoomHF, t),
                DecayTime = Mathf.Lerp(a.DecayTime, b.DecayTime, t),
                DecayHFRatio = Mathf.Lerp(a.DecayHFRatio, b.DecayHFRatio, t),
                Reflections = LerpMb(a.Reflections, b.Reflections, t),
                Reverb = LerpMb(a.Reverb, b.Reverb, t),
                Diffusion = Mathf.Lerp(a.Diffusion, b.Diffusion, t),
                Density = Mathf.Lerp(a.Density, b.Density, t),
            };
        }

        static float LerpMb(float a, float b, float t)
        {
            float la = Mathf.Pow(10f, a / 2000f), lb = Mathf.Pow(10f, b / 2000f);
            float l = Mathf.Lerp(la, lb, t);
            return Mathf.Clamp(2000f * Mathf.Log10(Mathf.Max(l, 1e-5f)), -10000f, 2000f);
        }

        /// <summary>ほぼ無音のリバーブ（フィルターを切ってよい）か。</summary>
        public bool IsSilent => Reverb < -4000f && Reflections < -4000f;
    }

    /// <summary>プリセットの値（OpenAL EFX / Unity 標準プリセットを基にした）。Open は wet ほぼ 0。</summary>
    public static class ReverbPresets
    {
        public static ReverbParams Get(ReverbPreset p)
        {
            switch (p)
            {
                // 大広間：長い残響（講堂相当）
                case ReverbPreset.Hall:
                    return new ReverbParams { Room = -1000f, RoomHF = -476f, DecayTime = 4.3f, DecayHFRatio = 0.59f, Reflections = -789f, Reverb = -289f, Diffusion = 100f, Density = 100f };
                // 石の廊下・祭壇：硬く短めの反射
                case ReverbPreset.StoneCorridor:
                    return new ReverbParams { Room = -1000f, RoomHF = -237f, DecayTime = 2.7f, DecayHFRatio = 0.79f, Reflections = -1214f, Reverb = 395f, Diffusion = 100f, Density = 100f };
                // 洞窟：長く暗い
                case ReverbPreset.Cave:
                    return new ReverbParams { Room = -1000f, RoomHF = 0f, DecayTime = 2.9f, DecayHFRatio = 1.3f, Reflections = -602f, Reverb = -302f, Diffusion = 100f, Density = 100f };
                // 森・沼：木々に吸われる軽い響き（控えめ）
                case ReverbPreset.Forest:
                    return new ReverbParams { Room = -1000f, RoomHF = -700f, DecayTime = 1.5f, DecayHFRatio = 0.42f, Reflections = -2300f, Reverb = -1200f, Diffusion = 80f, Density = 60f };
                default: // Open
                    return new ReverbParams { Room = -10000f, RoomHF = -10000f, DecayTime = 1f, DecayHFRatio = 1f, Reflections = -10000f, Reverb = -10000f, Diffusion = 100f, Density = 100f };
            }
        }
    }

    /// <summary>リバーブ領域の重み計算（純粋関数・テスト）。</summary>
    public static class ReverbMath
    {
        /// <summary>箱：ローカル座標 local、箱の半分の大きさ half、縁から fade の幅で 0→1。外は 0。</summary>
        public static float BoxWeight(Vector3 local, Vector3 half, float fade)
        {
            float inside = Mathf.Min(half.x - Mathf.Abs(local.x), Mathf.Min(half.y - Mathf.Abs(local.y), half.z - Mathf.Abs(local.z)));
            return Edge(inside, fade);
        }

        /// <summary>球：中心からの距離 dist、半径 radius。</summary>
        public static float SphereWeight(float dist, float radius, float fade) => Edge(radius - dist, fade);

        static float Edge(float inside, float fade)
        {
            if (inside <= 0f) return 0f;
            if (fade <= 0.0001f) return 1f;
            float t = Mathf.Clamp01(inside / fade);
            return t * t * (3f - 2f * t); // smoothstep＝縁でなめらかに
        }

        /// <summary>
        /// 複数の領域の重みを混ぜる。重みの合計が 1 を超えたら正規化、足りない分は Open（wet なし）。
        /// </summary>
        public static ReverbParams Blend(float[] weights, ReverbPreset[] presets, int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += weights[i];
            var open = ReverbPresets.Get(ReverbPreset.Open);
            if (sum <= 0.0001f) return open;
            float scale = sum > 1f ? 1f / sum : 1f;
            // ① 領域のプリセットを重みで混ぜた mix を作る（累積の重みで順に寄せる）。
            ReverbParams mix = default;
            float used = 0f;
            for (int i = 0; i < count; i++)
            {
                float w = weights[i] * scale;
                if (w <= 0f) continue;
                float before = used;
                used += w;
                var p = ReverbPresets.Get(presets[i]);
                mix = before <= 0f ? p : ReverbParams.Lerp(mix, p, w / used);
            }
            // ② 重みの合計ぶんだけ Open（wet なし）から mix へ。足りない分は Open のまま。
            return ReverbParams.Lerp(open, mix, Mathf.Clamp01(used));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // 衣擦れ（フォーリー）
    // ---------------------------------------------------------------------------------------------------------------------

    public enum FoleyEvent { None, MoveStart, MoveStop }

    /// <summary>
    /// 動き出し・止まりの検出（純粋 C#・テスト）。止まりは「ある程度の速さで動いたあとの停止」だけ（歩き始めの数歩で止まっても鳴らさない）。
    /// 鳴らしすぎないよう <see cref="Cooldown"/> 秒の間隔を空ける。
    /// </summary>
    public sealed class FoleyTracker
    {
        public float StartSpeed = 1.2f, StopSpeed = 0.4f, StopFromSpeed = 2.5f, Cooldown = 0.4f;
        bool _moving;
        float _peak, _last = -10f;

        public FoleyEvent Update(float speed, bool grounded, float now)
        {
            if (!grounded) { _moving = false; _peak = 0f; return FoleyEvent.None; } // 空中は着地の音の担当
            if (!_moving)
            {
                if (speed >= StartSpeed)
                {
                    _moving = true;
                    _peak = speed;
                    if (now - _last >= Cooldown) { _last = now; return FoleyEvent.MoveStart; }
                }
                return FoleyEvent.None;
            }
            _peak = Mathf.Max(_peak, speed);
            if (speed <= StopSpeed)
            {
                bool wasRunning = _peak >= StopFromSpeed;
                _moving = false;
                _peak = 0f;
                if (wasRunning && now - _last >= Cooldown) { _last = now; return FoleyEvent.MoveStop; }
            }
            return FoleyEvent.None;
        }
    }
}

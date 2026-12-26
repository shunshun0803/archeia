using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Audio
{
    /// <summary>音を鳴らす窓口の抽象（EditMode テストで差し替えられるように）。</summary>
    public interface ISoundPlayer
    {
        /// <summary>
        /// 効果音を鳴らす。3D の音は position から聞こえる。volumeScale で一時的に小さく（群れの 2 体目以降など）。
        /// 鳴らした声部（AudioSource）の番号を返す（鳴らさなかったら -1）。<see cref="Stop"/> で途中で止められる。
        /// </summary>
        int Play(SoundId id, Vector3 position, float volumeScale = 1f);

        /// <summary>鳴っている音を fadeSeconds でフェードアウトして止める（ブレスが終わった時など）。</summary>
        void Stop(int voice, float fadeSeconds);

        /// <summary>
        /// BGM を切り替える（同じ曲なら何もしない）。前の曲とは fadeSeconds でクロスフェード。
        /// resume=true なら、その曲を前に止めた所の続きから鳴らす（覚醒から群れ戦・ボス曲へ戻る時。毎回頭からだと同じ前半ばかり聞こえるため）。
        /// </summary>
        void SetBgm(BgmTrack track, float fadeSeconds, bool resume = false);

        /// <summary>覚醒中か（環境音をこもらせ、覚醒の曲と自分の攻撃音を立たせる）。</summary>
        void SetAwakened(bool on);

        /// <summary>BGM の音量を一時的に下げる（1=そのまま）。倒れている間などに使う。</summary>
        void SetBgmDuck(float volume01);

        /// <summary>設定の音量（0..1）。BGM・効果音それぞれに掛ける（全体の音量は AudioListener.volume）。</summary>
        void SetVolumes(float bgm, float sfx);

        /// <summary>状態（スナップショット）を切り替える。一時停止＝UI 以外をこもらせる／倒れている間＝全体をこもらせ BGM を絞る。fadeSeconds は実時間。</summary>
        void SetSnapshot(AudioSnapshot snapshot, float fadeSeconds);

        /// <summary>BGM を depthDb(dB) だけ一瞬下げて、totalSeconds 秒かけて戻す（大場面のダッキング）。</summary>
        void DuckBgm(float depthDb, float totalSeconds);

        /// <summary>リバーブ領域の判定に使うリスナー（プレイヤー）の位置。毎フレーム AudioDirector が渡す。</summary>
        void SetListener(Vector3 position);
    }

    /// <summary>
    /// 音を鳴らす本体（シーンの `Audio` に付ける。RegisterComponentInHierarchy で ISoundPlayer として注入）。
    ///
    /// 【効果音】AudioSource を <c>_voices</c> 個プールして使い回す（鳴らすたびに new しない）。空きが無ければ一番古い音を止めて使う。
    ///   3D の音は鳴った場所へ AudioSource を動かして鳴らす（spatialBlend 1、距離で小さく）。2D の音は spatialBlend 0。
    /// 【BGM】AudioSource 2 本を交互に使ってクロスフェード。フェードは実時間（撃破のスロー中も進む）。
    /// 【時間】AudioSource は Time.timeScale の影響を受けないので、ヒットストップ中も音は普通に鳴る（それが気持ちいい）。
    /// </summary>
    public sealed class SoundSystem : MonoBehaviour, ISoundPlayer
    {
        [SerializeField] SoundLibrary _library;
        [Tooltip("同時に鳴らせる効果音の数")]
        [SerializeField] int _voices = 24;
        [Tooltip("3D の音がこの距離(m)までは同じ大きさ（ここから遠いほど小さく）")]
        [SerializeField] float _minDistance = 6f;
        [SerializeField] float _maxDistance = 70f;
        [Range(0f, 1f)] [SerializeField] float _sfxVolume = 1f;
        [Tooltip("このシーンだけの道中の音（空なら SoundLibrary の Explore＝草原の環境音）。第 3 章は湿った夜の沼の虫の声")]
        [SerializeField] AudioClip _exploreOverride;

        [Tooltip("リバーブ領域（AudioReverbArea）。空なら起動時に子から集める")]
        [SerializeField] AudioReverbArea[] _reverbAreas;

        readonly List<AudioSource> _pool = new();
        readonly List<AudioLowPassFilter> _poolLowPass = new();
        readonly List<AudioReverbFilter> _poolReverb = new();
        AudioCategory[] _cat;
        int[] _prio;
        float[] _startTime;
        bool[] _playingScratch;
        readonly AudioBus _bus = new();
        AudioLowPassFilter _lpA, _lpB;
        AudioCategory _catA = AudioCategory.Ambience, _catB = AudioCategory.Ambience;
        Vector3 _listener;
        bool _hasListener;
        ReverbParams _reverbNow = ReverbPresets.Get(ReverbPreset.Open);
        float[] _areaWeights = System.Array.Empty<float>();
        ReverbPreset[] _areaPresets = System.Array.Empty<ReverbPreset>();
        readonly SoundThrottle _throttle = new();
        /// <summary>曲ごとの「最後に止めた位置」(秒)。SetBgm の resume で使う。</summary>
        readonly Dictionary<BgmTrack, float> _bgmResume = new();
        int _next;
        float[] _stopAt;       // 0 以外なら、この時刻（実時間）からフェードアウトして止める
        float[] _fadeSeconds;
        float[] _baseVolume;

        AudioSource _bgmA, _bgmB;   // _bgmA が今の曲
        BgmTrack _bgmTrack = BgmTrack.None;
        float _bgmFade = 1f;        // 0→1 でクロスフェードが進む
        float _bgmFadeSeconds = 1f;
        float _duck = 1f, _duckCurrent = 1f;
        float _settingBgm = 1f, _settingSfx = 1f; // 設定の音量（SettingsModel）

        public SoundLibrary Library => _library;
        /// <summary>ミキサー相当の状態（検証・テスト用に読めるようにしてある）。</summary>
        public AudioBus Bus => _bus;
        public ReverbParams CurrentReverb => _reverbNow;
        public int VoiceCount => _pool.Count;
        public AudioSource GetVoice(int i) => _pool[i];
        public AudioLowPassFilter GetVoiceLowPass(int i) => _poolLowPass[i];
        public AudioReverbFilter GetVoiceReverb(int i) => _poolReverb[i];
        public AudioSource BgmSource => _bgmA;
        public AudioLowPassFilter BgmLowPass => _lpA;

        void Awake()
        {
            for (int i = 0; i < Mathf.Max(1, _voices); i++)
            {
                var src = CreateSource($"Voice{i}");
                _pool.Add(src);
                // ローパス（一時停止・倒れた時のこもり）とリバーブ（場所の響き）。使わない間は無効＝負荷なし。
                var lp = src.gameObject.AddComponent<AudioLowPassFilter>();
                var rv = src.gameObject.AddComponent<AudioReverbFilter>();
                rv.reverbPreset = AudioReverbPreset.User;
                lp.enabled = rv.enabled = false;
                _poolLowPass.Add(lp);
                _poolReverb.Add(rv);
            }
            _cat = new AudioCategory[_pool.Count];
            _prio = new int[_pool.Count];
            _startTime = new float[_pool.Count];
            _playingScratch = new bool[_pool.Count];
            _stopAt = new float[_pool.Count];
            _fadeSeconds = new float[_pool.Count];
            _baseVolume = new float[_pool.Count];
            _bgmA = CreateSource("BgmA");
            _bgmB = CreateSource("BgmB");
            _lpA = _bgmA.gameObject.AddComponent<AudioLowPassFilter>();
            _lpB = _bgmB.gameObject.AddComponent<AudioLowPassFilter>();
            _lpA.enabled = _lpB.enabled = false;
            if (_reverbAreas == null || _reverbAreas.Length == 0) _reverbAreas = GetComponentsInChildren<AudioReverbArea>(true);
            _areaWeights = new float[_reverbAreas.Length];
            _areaPresets = new ReverbPreset[_reverbAreas.Length];
            foreach (var s in new[] { _bgmA, _bgmB })
            {
                s.loop = true;
                s.spatialBlend = 0f;
                s.volume = 0f;
                s.priority = 0; // BGM は最優先（効果音が多くても消されない）
            }
        }

        AudioSource CreateSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.rolloffMode = AudioRolloffMode.Linear; // 対数だと 20m 先でほぼ聞こえない。遠くのボスの着地も聞こえるように線形
            s.minDistance = _minDistance;
            s.maxDistance = _maxDistance;
            s.dopplerLevel = 0f; // 高速で動くカメラで音程が揺れないように
            return s;
        }

        public int Play(SoundId id, Vector3 position, float volumeScale = 1f)
        {
            if (_library == null) return -1;
            var e = _library.Get(id);
            if (e == null || e.Clips == null || e.Clips.Length == 0) return -1; // 未割り当て＝鳴らさない
            if (!_throttle.TryPlay(id, Time.unscaledTime, e.MinInterval)) return -1;
            var clip = e.Clips[Random.Range(0, e.Clips.Length)];
            if (clip == null) return -1;

            // 声部の取り合い：空きがあればそれを。無ければ「この音より重要でない物の中で一番重要でなく一番古い物」を奪う。
            // 全部がこの音より重要なら、この音を捨てる（ボスの咆哮の最中に足音が咆哮を消さない）。
            var cat = SoundCategories.Of(id);
            int prio = SoundPriority.Of(id);
            for (int i = 0; i < _pool.Count; i++) _playingScratch[i] = _pool[i].isPlaying;
            int pick = VoiceStealing.Pick(prio, _playingScratch, _prio, _startTime, _pool.Count);
            if (pick < 0) return -1;
            var src = _pool[pick];
            if (src.isPlaying) src.Stop();
            _stopAt[pick] = 0f;

            src.transform.position = position;
            src.spatialBlend = e.Spatial ? 1f : 0f;
            src.pitch = Random.Range(e.Pitch.x, e.Pitch.y);
            // 設定の音量はカテゴリ（効果音・声・UI は「効果音」スライダー）のバスから。鳴らす瞬間に焼く。
            // 効果音は「今いくつ鳴っているか」で少し下げる（群れを薙いだ瞬間に音の山が BGM を埋めないように。AudioBus.CrowdGain）。
            float crowd = 1f;
            if (cat == AudioCategory.Sfx)
            {
                int busy = 0;
                for (int i = 0; i < _pool.Count; i++) if (i != pick && _playingScratch[i] && _cat[i] == AudioCategory.Sfx) busy++;
                crowd = AudioBus.CrowdGain(busy + 1);
            }
            src.volume = Mathf.Clamp01(e.Volume * volumeScale * _sfxVolume * _bus.Gain(cat) * crowd);
            src.priority = SoundPriority.ToUnityPriority(prio);
            src.clip = clip;
            src.Play();
            int index = pick;
            _cat[index] = cat;
            _prio[index] = prio;
            _startTime[index] = Time.unscaledTime;
            // 鳴らす瞬間から今のカットオフを効かせる（一時停止中に鳴った UI 以外の音もこもる）。
            ApplyFilters(index);
            // 長すぎる素材は MaxSeconds で切り上げる（フェードアウト）。
            _stopAt[index] = e.MaxSeconds > 0f ? Time.unscaledTime + e.MaxSeconds : 0f;
            _fadeSeconds[index] = 0.4f;
            _baseVolume[index] = src.volume;
            return index;
        }

        public void Stop(int voice, float fadeSeconds)
        {
            if (voice < 0 || voice >= _pool.Count || !_pool[voice].isPlaying) return;
            _stopAt[voice] = Time.unscaledTime;
            _fadeSeconds[voice] = Mathf.Max(0.01f, fadeSeconds);
            _baseVolume[voice] = _pool[voice].volume;
        }

        /// <summary>切り上げ・停止の予約がある声部を、予約時刻から fade 秒かけて小さくして止める。</summary>
        void UpdateStops()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_stopAt[i] <= 0f) continue;
                var s = _pool[i];
                if (!s.isPlaying) { _stopAt[i] = 0f; continue; }
                float t = (now - _stopAt[i]) / _fadeSeconds[i];
                if (t < 0f) continue;
                if (t >= 1f) { s.Stop(); _stopAt[i] = 0f; continue; }
                s.volume = _baseVolume[i] * (1f - t);
            }
        }

        public void SetBgm(BgmTrack track, float fadeSeconds, bool resume = false)
        {
            if (track == _bgmTrack) return;
            // 今の曲の位置を覚えておく（入れ替える前の A が今鳴っている曲）。フェードアウトの間も少し進むが、
            // 戻った時の数百ミリ秒の差は聞き分けられないので、切り替えた瞬間の位置で十分。
            if (_bgmTrack != BgmTrack.None && _bgmA != null && _bgmA.clip != null) _bgmResume[_bgmTrack] = _bgmA.time;
            _bgmTrack = track;
            // 今の曲を B へ回して消していき、新しい曲を A で鳴らし始める。
            (_bgmA, _bgmB) = (_bgmB, _bgmA);
            (_lpA, _lpB) = (_lpB, _lpA);
            (_catA, _catB) = (track == BgmTrack.Explore ? AudioCategory.Ambience : AudioCategory.Bgm, _catA);
            // 道中の曲は草原の環境音＝Ambience グループ、戦闘曲・ボス曲は Bgm グループ（どちらも BGM スライダーに従う）。
            var clip = track == BgmTrack.Explore && _exploreOverride != null ? _exploreOverride
                     : _library != null ? _library.GetBgm(track) : null;
            _bgmA.Stop();
            _bgmA.clip = clip;
            _bgmA.volume = 0f;
            // クリアの曲（ジングル）・スタッフロール・ムービーの曲は 1 回だけ（曲の終わりで終わる）。他はループ。
            _bgmA.loop = track != BgmTrack.Victory && track != BgmTrack.StaffRoll
                      && track != BgmTrack.MovieOpening && track != BgmTrack.MovieEnding;
            if (clip != null)
            {
                _bgmA.Play();
                // 続きから：曲の長さで割った余りにする（同じ枠に違う長さの曲が入っていても範囲外にならない）。
                if (resume && _bgmResume.TryGetValue(track, out float at)) _bgmA.time = BgmResumeTime(at, clip.length);
            }
            _bgmFade = 0f;
            _bgmFadeSeconds = Mathf.Max(0.01f, fadeSeconds);
        }

        /// <summary>続きから鳴らす位置（秒）。曲の長さを超えていたら頭へ回す（ループ再生と同じ）。純粋関数・テスト用に公開。</summary>
        public static float BgmResumeTime(float stoppedAt, float clipLength) =>
            clipLength <= 0f || stoppedAt <= 0f ? 0f : stoppedAt % clipLength;

        public void SetAwakened(bool on) => _bus.SetAwakened(on);

        public void SetBgmDuck(float volume01) => _duck = Mathf.Clamp01(volume01);

        public void SetVolumes(float bgm, float sfx)
        {
            _settingBgm = Mathf.Clamp01(bgm);
            _settingSfx = Mathf.Clamp01(sfx);
            _bus.SetSettings(_settingBgm, _settingSfx);
        }

        public void SetSnapshot(AudioSnapshot snapshot, float fadeSeconds) => _bus.SetSnapshot(snapshot, fadeSeconds);

        public void DuckBgm(float depthDb, float totalSeconds) => _bus.Duck(depthDb, totalSeconds);

        public void SetListener(Vector3 position)
        {
            _listener = position;
            _hasListener = true;
        }

        /// <summary>声部 i のローパス（スナップショット）とリバーブ（場所）を今の値にする。</summary>
        void ApplyFilters(int i)
        {
            var cat = _cat[i];
            float cutoff = _bus.Cutoff(cat);
            var lp = _poolLowPass[i];
            bool lowPass = cutoff < 20000f;
            if (lp.enabled != lowPass) lp.enabled = lowPass;
            if (lowPass) lp.cutoffFrequency = cutoff;

            // UI にはリバーブを掛けない（メニューの音が風呂場のように響かないように）。
            var rv = _poolReverb[i];
            bool wet = !_reverbNow.IsSilent && cat != AudioCategory.UI && _pool[i].isPlaying;
            if (rv.enabled != wet) rv.enabled = wet;
            if (wet) WriteReverb(rv, _reverbNow);
        }

        static void WriteReverb(AudioReverbFilter rv, in ReverbParams p)
        {
            rv.dryLevel = 0f;
            rv.room = p.Room;
            rv.roomHF = p.RoomHF;
            rv.decayTime = p.DecayTime;
            rv.decayHFRatio = p.DecayHFRatio;
            rv.reflectionsLevel = p.Reflections;
            rv.reverbLevel = p.Reverb;
            rv.diffusion = p.Diffusion;
            rv.density = p.Density;
        }

        /// <summary>リスナーのいる場所のリバーブ領域を混ぜ、今の値へなめらかに近づける（時定数 0.6 秒、実時間）。</summary>
        void UpdateReverb(float dt)
        {
            if (!_hasListener || _reverbAreas == null) return;
            int n = 0;
            for (int i = 0; i < _reverbAreas.Length; i++)
            {
                var a = _reverbAreas[i];
                if (a == null || !a.isActiveAndEnabled) continue;
                float w = a.WeightAt(_listener);
                if (w <= 0f) continue;
                _areaWeights[n] = w;
                _areaPresets[n] = a.Preset;
                n++;
            }
            var target = ReverbMath.Blend(_areaWeights, _areaPresets, n);
            float k = 1f - Mathf.Exp(-dt / 0.6f);
            _reverbNow = ReverbParams.Lerp(_reverbNow, target, k);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _bus.Tick(dt);
            UpdateReverb(dt);
            if (_cat != null) for (int i = 0; i < _pool.Count; i++) ApplyFilters(i);
            if (_stopAt != null) UpdateStops();
            if (_bgmA == null) return;
            _bgmFade = Mathf.MoveTowards(_bgmFade, 1f, dt / _bgmFadeSeconds);
            _duckCurrent = Mathf.MoveTowards(_duckCurrent, _duck, dt * 1.5f);
            float lib = _library != null ? _library.BgmVolume : 0.7f;
            // 曲ごとのカテゴリ（Ambience/Bgm）のバス音量（設定×ダッキング×スナップショット）。
            _bgmA.volume = lib * _duckCurrent * _bus.Gain(_catA) * _bgmFade;
            _bgmB.volume = lib * _duckCurrent * _bus.Gain(_catB) * (1f - _bgmFade);
            ApplyBgmFilter(_lpA, _catA);
            ApplyBgmFilter(_lpB, _catB);
            if (_bgmFade >= 1f && _bgmB.isPlaying) _bgmB.Stop();
        }

        void ApplyBgmFilter(AudioLowPassFilter lp, AudioCategory cat)
        {
            float cutoff = _bus.Cutoff(cat);
            bool on = cutoff < 20000f;
            if (lp.enabled != on) lp.enabled = on;
            if (on) lp.cutoffFrequency = cutoff;
        }
    }
}

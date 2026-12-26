using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace TinkerTinker.Story
{
    /// <summary>ムービーの 1 カットの中で起きること（カットの始めから At 秒後）。</summary>
    public enum MovieEvent
    {
        None,
        RuinsTurnRed,   // 遺跡の光が青から赤へ染まる
        DragonRoar,     // 竜が咆哮する
        DragonWake,     // 竜が目を開けて身を起こす（待機の姿勢へ）
        RedFlash,       // 画面が赤く一瞬光る
        WhiteOut,       // 画面が白く飛ぶ（カットの残りで白へ。熾火が灯る・題字の前）
        // ---- 脚本 v2 の本番の画（2026-12-12）
        SpiritAppear,   // 光の人影（初代の巫女）が現れる（プレイヤー基準の _spiritOffset に、プレイヤーの方を向いて）
        SpiritDissolve, // 光の人影が火の粉になってほどける
        OrbAtSpirit,    // 熾火の光の玉が巫女の胸に灯る
        OrbToPlayer,    // 熾火が巫女の胸から少女の胸へ移る（2.5 秒）
        OrbAtPlayer,    // 熾火が少女の胸に灯る
        OrbRise,        // 熾火が少女の胸を離れ、空へ昇って消える（カットの残りの時間で）
        OrbHide,        // 熾火を消す（胸に沈んだ・白く飛んだ後）
        LavaCool,       // 炉の溶岩が冷えて黒い岩になり、赤い灯りが弱まる（カットの残りの時間で）
    }

    /// <summary>
    /// ムービーの 1 カット：カメラが From から To へ動き（見る所も LookFrom → LookTo）、字幕を 1 行出す。
    /// Relative＝プレイヤーを基準にした位置（向きはプレイヤーの向きで回す）。中庭で倒れている少女を映すカット用。
    /// </summary>
    [Serializable]
    public struct MovieShot
    {
        public float Seconds;
        public Vector3 From, To;
        public Vector3 LookFrom, LookTo;
        public float Fov;
        public bool Relative;
        [TextArea] public string Subtitle;
        public MovieEvent Event;
        public float EventAt;
        public bool ShowDragon;
        [Tooltip("別の章を事前に撮った映像（Story/OpeningClips）。指定したカットは 3D のカメラを使わず、この映像を画面いっぱいに流す。")]
        public VideoClip Video;
        [Tooltip("映像の再生速度（0＝1 倍）。1 未満でゆっくり（夜明けのカットなど、映像より長く見せたい時）")]
        public float VideoSpeed;
        [Tooltip("暗転を挟まずに切り替える（曲の拍で切る連打のカット用）。前のカットの終わりの暗転も省く")]
        public bool HardCut;
        [Tooltip("画を出さず黒いまま（仮組みの間の、まだ作っていない画の場所取り）。字幕は出る")]
        public bool Black;
        [Tooltip("2 つ目・3 つ目の出来事（1 カットに複数起こす時。At はカットの始めからの秒）")]
        public MovieEvent Event2;
        public float Event2At;
        public MovieEvent Event3;
        public float Event3At;
        [Tooltip("このカットの間だけ空を青白く（蒼白の律が満ちていた頃の都）")]
        public bool PaleSky;
        [Tooltip("このカットの間だけ、空をはっきりした朝にして、プレイヤーの正面から朝日を差す（エンディングの最後）")]
        public bool MorningSky;
        [Tooltip("黒の画面に、琥珀の火の粉が 1 つ灯ってゆっくり落ちる（O1）")]
        public bool UiEmber;
    }

    /// <summary>
    /// オープニングムービー（第 1 章のシーンに置く。StageConfig._openingMovie に入れる）。試遊の感想
    /// 「冒頭にオープニングムービーを足して、世界観と物語への没入感を」（2026-10-13）への答え。
    ///
    /// 【作り】Timeline の代わりに、カットの並び（<see cref="MovieShot"/>）をコードで再生する。カットごとにカメラを From → To へ
    ///   なめらかに動かし（SmoothStep）、字幕を出し、決まった秒に出来事（遺跡の光が赤く染まる・竜の咆哮）を起こす。
    ///   カットの間は 0.35 秒の暗転でつなぐ。最後に題「ARCHEIA」。上下に黒い帯（映画の画面比）を出し、字幕は下の帯の中。
    /// 【竜】ゲームの竜は登場前で上空に隠れているので、見た目だけの複製（_dragonActor、当たり判定・頭脳なし、Animator は実時間）を遺跡に置く。
    /// 【時間】実時間で進める。語りとちがって時間は止めない（倒れた少女のアニメ・遺跡の光・草の揺れが動いて見えるように）。
    ///   プレイヤーの操作は Presenter が止める。
    /// 【飛ばす】Start / Esc で残りを飛ばす（StoryPresenter が呼ぶ <see cref="Skip"/>）。
    /// 【音】出来事の合図を <see cref="ConsumeEvent"/> で Presenter へ渡し、StoryCue として流す（音は AudioDirector）。
    /// </summary>
    public sealed class OpeningMovie : MonoBehaviour
    {
        [SerializeField] MovieShot[] _shots = Array.Empty<MovieShot>();
        [Tooltip("見た目だけの竜（当たり判定・頭脳なし）。ムービーの間だけ出す")]
        [SerializeField] Animator _dragonActor;
        [Tooltip("遺跡（光を青→赤にする）")]
        [SerializeField] TinkerTinker.Boss.BossArena _ruins;
        [Tooltip("題（最後に出す）")]
        [SerializeField] string _title = "ARCHEIA";
        [SerializeField] string _subtitle = "The Ember Rite";
        [SerializeField] float _titleSeconds = 5f;
        [Tooltip("始めに遺跡の光を青（本来の光）にしておくか（オープニング用）。エンディングでは使わない")]
        [SerializeField] bool _ruinsStartPure = true;
        [SerializeField] int _sortingOrder = 60; // 物語の語り（StoryView）より上、ポーズより下

        [Header("本番の画（脚本 v2）")]
        [Tooltip("光の人影（灯火の声＝初代の巫女）。見た目だけの役者")]
        [SerializeField] MovieSpirit _spirit;
        [Tooltip("光の人影を立たせる所（プレイヤー基準：x＝右、y＝上、z＝前）")]
        [SerializeField] Vector3 _spiritOffset = new Vector3(0f, 0f, 2.6f);
        [Tooltip("熾火の光の玉の粒のマテリアル（加算。AshFx の火の粉と同じ物）")]
        [SerializeField] Material _emberMaterial;
        [Tooltip("空（O2 で青白くする）")]
        [SerializeField] TinkerTinker.Field.SkyAtmosphere _sky;

        const float CutFade = 0.35f;
        const float BarHeight = 0.12f; // 画面の高さに対する黒い帯の太さ

        CinemachineCamera _camera;
        Transform _anchor;
        int _shot = -1;
        float _t;
        bool _eventDone;
        bool _playing;
        bool _titlePhase;
        MovieEvent _pendingEvent;
        CinemachineBrain _brain;
        CinemachineBlendDefinition _savedBlend;

        // 画面（自前の Canvas）
        Canvas _canvas;
        RectTransform _barTop, _barBottom;
        Image _fade;
        Image _fadeWhite;
        RawImage _videoImage;
        // 映像のカット 1 つにつき VideoPlayer 1 つ（インデックス＝カット番号）。次のカットのぶんは先に Prepare しておく。
        VideoPlayer[] _players = Array.Empty<VideoPlayer>();
        RenderTexture[] _videoTextures = Array.Empty<RenderTexture>();
        Text _line, _titleText, _titleSub;
        CanvasGroup _titleGroup;
        float _bars;      // 0..1 黒い帯の出具合
        float _flash;     // 赤い閃光の強さ
        float _white;     // 白く飛ぶ強さ（WhiteOut）
        bool _whiteOut;   // このカットの残りで白へ向かう
        readonly bool[] _eventsDone = new bool[3];
        MovieEmberOrb _orb;
        Image _uiEmber;
        Animator _anchorAnimator;
        // 溶岩が冷える（LavaCool）：見つけた溶岩の面と赤い灯り、始まりの値、進み具合。
        Renderer[] _lava = Array.Empty<Renderer>();
        Light[] _lavaLights = Array.Empty<Light>();
        float[] _lavaLightIntensity = Array.Empty<float>();
        Color[] _lavaCrack = Array.Empty<Color>(), _lavaMelt = Array.Empty<Color>(), _lavaCrust = Array.Empty<Color>();
        float _coolT = -1f, _coolSeconds;
        MaterialPropertyBlock _mpb;
        static readonly int CrackId = Shader.PropertyToID("_CrackColor");
        static readonly int MeltId = Shader.PropertyToID("_MeltColor");
        static readonly int CrustId = Shader.PropertyToID("_CrustColor");
        static readonly Color CooledCrust = new Color(0.15f, 0.13f, 0.12f, 1f); // 冷えて灰をかぶった岩（赤茶の地を灰黒へ）
        static readonly Color CooledCrack = new Color(0.10f, 0.05f, 0.04f, 1f); // 割れ目の光が消えた、煤けた岩の色
        static readonly Color CooledMelt = new Color(0.07f, 0.05f, 0.05f, 1f);

        public bool IsPlaying => _playing;

        // ムービーの間だけ隠す、ゲームの画面（HUD・地図・灯火の雫など）の Canvas。
        readonly System.Collections.Generic.List<Canvas> _hidden = new();

        /// <summary>
        /// ゲームの画面の Canvas（画面に重ねる種類）を全部隠す。HUD は多くの View が起動時に自前の Canvas を作るので、
        /// 参照を配線できない＝ムービーの始めに 1 回だけ探して隠し、終わったら戻す（毎フレーム探さない）。
        /// </summary>
        void HideGameCanvases()
        {
            _hidden.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == _canvas || !c.isRootCanvas || !c.enabled || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.enabled = false;
                _hidden.Add(c);
            }
        }

        void RestoreGameCanvases()
        {
            foreach (var c in _hidden) if (c != null) c.enabled = true;
            _hidden.Clear();
        }

        // ムービーの間だけ描かない物（遺兵と戦いの光）。ゲームの状態は変えず、描画だけを止めて後で戻す。
        readonly System.Collections.Generic.List<Renderer> _hiddenFoes = new();

        /// <summary>
        /// 遺兵・練習用の人形と戦いの光を画面から消す。ムービー中もゲームは裏で動いているので、オープニングの巫女の奥に練習用の人形が立ち、
        /// エンディングの朝の丘に遠くの戦いの閃光が透けて見えた（2026-12-12）。途中で現れる遺兵もいるので、カットの始めごとに呼ぶ。
        /// Renderer.enabled は敵の側（出現・灰になる演出）が書くので触らず、forceRenderingOff で止める。
        /// </summary>
        void HideCombat()
        {
            foreach (var g in FindObjectsByType<TinkerTinker.Grunt.GruntView>(FindObjectsSortMode.None)) HideRenderers(g);
            // 始まりの広場の練習用の人形（TrainingDummy）。オープニングの巫女の奥に盾を持って立っていたのはこれ。
            foreach (var e in FindObjectsByType<TinkerTinker.Enemy.EnemyView>(FindObjectsSortMode.None)) HideRenderers(e);
            // 主人公の足元の金の輪（群れの中で自分の位置を見失わないための、遊ぶ時だけの印）。
            var footRing = _anchor != null ? _anchor.Find("PlayerFootRing") : null;
            if (footRing != null) HideRenderers(footRing);
            HideBuildEffects(true);
            SetCombatLightsHidden(true);
        }

        void HideRenderers(Component root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                _hiddenFoes.Add(r);
            }
        }

        /// <summary>
        /// 主人公がまとっているビルド（祝福）の見た目を隠す。どの祝福を選んだかで、エンディングの静かな場面に炎・稲妻・灯の精が映り込んだ（2026-12-13）。
        /// 系統ごとに名指しせず「主人公の子にある粒・線・尾」をまとめて止める＝祝福の種類が増えても漏れない（体・服・髪はメッシュなので残る）。
        /// 主人公の子でない物（覚醒の灯の刃の輪・地面の種火・覚醒の光）だけ個別に止める。
        /// </summary>
        void HideBuildEffects(bool hidden)
        {
            if (_anchor == null) return;
            var player = _anchor.GetComponentInChildren<TinkerTinker.PlayerController.PlayerView>(true);
            if (player != null) player.SetAwakeningLightHidden(hidden);
            if (!hidden) return; // 描画は _hiddenFoes にまとめて覚えてあり、RestoreCombat が戻す
            foreach (var r in _anchor.GetComponentsInChildren<Renderer>(true))
            {
                bool effect = r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || r.name == "SpecialGlow"; // SpecialGlow＝剣の縁の光
                if (!effect || r.forceRenderingOff || r.GetComponentInParent<MovieEmberOrb>(true) != null) continue; // 胸の熾火はムービーの物
                r.forceRenderingOff = true;
                _hiddenFoes.Add(r);
            }
            foreach (var ring in FindObjectsByType<TinkerTinker.PlayerController.AwakeningBladeRing>(FindObjectsSortMode.None)) HideRenderers(ring);
            foreach (var field in FindObjectsByType<TinkerTinker.LifeFlame.EmberField>(FindObjectsSortMode.None)) HideRenderers(field);
        }

        void RestoreCombat()
        {
            HideBuildEffects(false);
            foreach (var r in _hiddenFoes) if (r != null) r.forceRenderingOff = false;
            _hiddenFoes.Clear();
            SetCombatLightsHidden(false);
        }

        static void SetCombatLightsHidden(bool hidden)
        {
            foreach (var f in FindObjectsByType<TinkerTinker.CombatVfx.HitFlashEmitter>(FindObjectsSortMode.None)) f.SetHidden(hidden);
            foreach (var f in FindObjectsByType<TinkerTinker.CombatVfx.SkillFxEmitter>(FindObjectsSortMode.None)) f.SetHidden(hidden);
        }

        /// <summary>出来事の合図を 1 つ取り出す（無ければ None）。音のため。</summary>
        public MovieEvent ConsumeEvent()
        {
            var e = _pendingEvent;
            _pendingEvent = MovieEvent.None;
            return e;
        }

        /// <summary>今が題のカットか（題の音を 1 回鳴らすため Presenter が見る）。</summary>
        public bool InTitle => _titlePhase;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(MovieShot[] shots, Animator dragon, TinkerTinker.Boss.BossArena ruins)
        {
            _shots = shots;
            _dragonActor = dragon;
            _ruins = ruins;
        }

        /// <summary>組み立てツールから設定する：本番の画の役者（光の人影・熾火の玉の粒・空）。</summary>
        public void ConfigureActors(MovieSpirit spirit, Vector3 spiritOffset, Material emberMaterial, TinkerTinker.Field.SkyAtmosphere sky)
        {
            _spirit = spirit;
            _spiritOffset = spiritOffset;
            _emberMaterial = emberMaterial;
            _sky = sky;
        }

        /// <summary>組み立てツールから設定する：題の文と長さ、遺跡の光の扱い（エンディングは遺跡を使わない）。</summary>
        public void ConfigureTitle(string title, string subtitle, float seconds, bool ruinsStartPure)
        {
            _title = title;
            _subtitle = subtitle;
            _titleSeconds = seconds;
            _ruinsStartPure = ruinsStartPure;
        }

        void Awake()
        {
            if (_dragonActor != null) _dragonActor.gameObject.SetActive(false);
            if (_spirit != null) _spirit.gameObject.SetActive(false);
            BuildCanvas();
            _canvas.gameObject.SetActive(false);
            if (_emberMaterial != null) _orb = MovieEmberOrb.Create(transform, _emberMaterial);
            _mpb = new MaterialPropertyBlock();
        }

        /// <summary>再生を始める。anchor＝プレイヤー（倒れた少女を映すカットの基準）。</summary>
        public void Play(Transform anchor)
        {
            if (_shots == null || _shots.Length == 0) { _playing = false; return; }
            _anchor = anchor;
            _anchorAnimator = anchor != null ? anchor.GetComponentInChildren<Animator>() : null;
            _coolT = -1f;
            StopVideos();
            _players = new VideoPlayer[_shots.Length];
            _videoTextures = new RenderTexture[_shots.Length];
            _playing = true;
            _titlePhase = false;
            _titleGroup.alpha = 0f;
            _titleText.text = _title;
            _titleSub.text = _subtitle;
            _flash = 0f;
            _pendingEvent = MovieEvent.None;
            _canvas.gameObject.SetActive(true);
            HideGameCanvases();
            _bars = 0f;
            EnsureCamera();
            _brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (_brain != null)
            {
                _savedBlend = _brain.DefaultBlend;
                _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f); // カットはつなぎ目を暗転で隠す
            }
            _camera.enabled = true;
            _white = 0f;
            _whiteOut = false;
            _fade.color = Color.black; // 始まりの 1 コマ目から黒（前の場面を映さない）
            if (_ruins != null && _ruinsStartPure) _ruins.SetMoviePurity(1f, instant: true); // 始めは本来の青い光
            StartShot(0);
        }

        /// <summary>残りを飛ばす（題も出さずに終える）。</summary>
        public void Skip()
        {
            if (!_playing) return;
            Finish();
        }

        void Finish()
        {
            _playing = false;
            _titlePhase = false;
            if (_camera != null) _camera.enabled = false;
            if (_dragonActor != null) _dragonActor.gameObject.SetActive(false);
            if (_ruins != null && _ruinsStartPure) _ruins.SetMoviePurity(0f, instant: true); // ゲームは赤い光から始まる
            if (_spirit != null) _spirit.Hide();
            if (_orb != null) _orb.Hide();
            if (_sky != null) _sky.ClearMovieSky();
            if (_uiEmber != null) _uiEmber.enabled = false;
            if (_coolT >= 0f) { _coolT = _coolSeconds; TickLava(0f); } // 飛ばした時も、冷えた後の姿で終える
            if (_brain != null) _brain.DefaultBlend = _savedBlend;
            StopVideos();
            _videoImage.texture = null;
            _videoImage.enabled = false;
            RestoreCombat();
            // ここで画面を返さない：次の場面（スタッフロール・章の札）を出すのは Presenter の次の Tick なので、
            // その間の 1 コマだけ普段のゲーム画面が見えていた（2026-12-12）。真っ黒で覆ったまま ReleaseScreen を待つ。
            _titleGroup.alpha = 0f;
            _line.text = "";
            _fadeWhite.color = new Color(1f, 0.97f, 0.9f, 0f);
            _fade.color = Color.black;
        }

        /// <summary>次の場面の準備ができたら呼ぶ：ムービーの黒い覆いを外し、隠していたゲームの Canvas を戻す。</summary>
        public void ReleaseScreen()
        {
            if (_playing) return;
            _canvas.gameObject.SetActive(false);
            RestoreGameCanvases();
        }

        void StartShot(int i)
        {
            _shot = i;
            _t = 0f;
            _eventDone = false;
            _eventsDone[0] = _eventsDone[1] = _eventsDone[2] = false;
            _whiteOut = false;
            var s = _shots[i];
            _line.text = s.Subtitle ?? "";
            HideCombat();
            if (_dragonActor != null)
            {
                bool show = s.ShowDragon;
                if (show && !_dragonActor.gameObject.activeSelf)
                {
                    _dragonActor.gameObject.SetActive(true);
                    _dragonActor.Play("Idle1", 0, 0f);
                }
                else if (!show) _dragonActor.gameObject.SetActive(false);
            }
            if (_sky != null) { 
                if (s.PaleSky) _sky.SetMoviePaleSky();
                else if (s.MorningSky) _sky.SetMovieMorningSky(_anchor != null ? _anchor.forward : Vector3.forward);
                else _sky.ClearMovieSky();
                }
            if (_uiEmber != null) _uiEmber.enabled = false;
            var lens = _camera.Lens;
            lens.FieldOfView = s.Fov > 1f ? s.Fov : 40f;
            _camera.Lens = lens;
            ReleaseFinishedVideos(i);
            if (s.Video != null) BeginVideo(i);
            else
            {
                _videoImage.enabled = false;
                if (!s.Black) PlaceCamera(0f);
            }
            PrepareNextVideo(i);
        }

        /// <summary>
        /// 映像のカット：このカット専用の VideoPlayer を頭から再生して画面に映す。
        /// 1 本のプレーヤーでクリップを差し替える作りだと、2 つ前のカットの映像が出続ける不具合があったので、映像のカット 1 つにプレーヤー 1 つにした
        /// （次のカットぶんは 1 つ前のカットの始めに <see cref="PrepareNextVideo"/> が用意する）。
        /// </summary>
        void BeginVideo(int i)
        {
            var vp = EnsurePlayer(i);
            vp.time = 0;
            vp.playbackSpeed = _shots[i].VideoSpeed > 0.01f ? _shots[i].VideoSpeed : 1f;
            vp.Play();
            _videoImage.texture = _videoTextures[i];
            _videoImage.enabled = true;
        }

        /// <summary>カット i 用のプレーヤーと書き出し先を（無ければ）作って Prepare する。</summary>
        VideoPlayer EnsurePlayer(int i)
        {
            if (_players[i] != null) return _players[i];
            _videoTextures[i] = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "OpeningVideo" + i };
            var vgo = new GameObject("VideoPlayer" + i);
            vgo.transform.SetParent(_canvas.transform, false);
            var vp = vgo.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = _videoTextures[i];
            vp.audioOutputMode = VideoAudioOutputMode.None;
            // skipOnDrop を true にすると、フレームレートが高い環境（エディタで 200fps など）で映像が最初と最後のコマしか出なかった。毎コマ出す。
            vp.skipOnDrop = false;
            vp.source = VideoSource.VideoClip;
            vp.clip = _shots[i].Video;
            vp.Prepare();
            _players[i] = vp;
            return vp;
        }

        /// <summary>次の映像のカットがあれば、先に Prepare しておく（切り替え時のカクつき防止）。</summary>
        void PrepareNextVideo(int i)
        {
            // 次のカットが映像の時だけ（先の先まで用意すると、動画デコーダーを何本も抱える）。
            if (i + 1 < _shots.Length && _shots[i + 1].Video != null) EnsurePlayer(i + 1);
        }

        /// <summary>
        /// 終わったカットのプレーヤーを片付ける。デコーダーを何本も持ったままだと、後半のカットで映像が出なくなったため（Windows の動画デコーダーの数に限りがある）。
        /// 画面に出ている映像のカット（keep）と、これから使う先のカットは残す。
        /// </summary>
        void ReleaseFinishedVideos(int keep)
        {
            for (int n = 0; n < keep && n < _players.Length; n++) ReleasePlayer(n);
        }

        void ReleasePlayer(int n)
        {
            if (_players[n] != null) { _players[n].Stop(); Destroy(_players[n].gameObject); _players[n] = null; }
            if (_videoTextures[n] != null) { _videoTextures[n].Release(); Destroy(_videoTextures[n]); _videoTextures[n] = null; }
        }

        /// <summary>全部のプレーヤーと書き出し先を片付ける（ムービーの終わり・飛ばした時）。</summary>
        void StopVideos()
        {
            if (_players == null) return;
            for (int n = 0; n < _players.Length; n++) ReleasePlayer(n);
        }

        void Update()
        {
            if (!_playing) return;
            float dt = Time.unscaledDeltaTime;
            _bars = Mathf.MoveTowards(_bars, 1f, dt / 0.8f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.6f);

            if (_titlePhase)
            {
                _t += dt;
                _white = Mathf.MoveTowards(_white, 0f, dt / 1.5f); // 白く飛んだまま題へ入ったら、白から黒へほどく
                _fadeWhite.color = new Color(1f, 0.97f, 0.9f, _white);
                // 題：黒の上に 1.2 秒でにじみ出て、残り 1 秒で消える。
                float a = Mathf.Clamp01(_t / 1.2f) * Mathf.Clamp01((_titleSeconds - _t) / 1f);
                _titleGroup.alpha = a;
                _fade.color = new Color(0f, 0f, 0f, 1f);
                if (_t >= _titleSeconds) Finish();
                ApplyBars();
                return;
            }

            var s = _shots[_shot];
            _t += dt;
            float k = Mathf.Clamp01(_t / Mathf.Max(0.1f, s.Seconds));
            if (s.Video == null && !s.Black) PlaceCamera(k);

            if (!_eventDone && s.Event != MovieEvent.None && _t >= s.EventAt)
            {
                _eventDone = true;
                Fire(s.Event);
            }
            if (!_eventsDone[1] && s.Event2 != MovieEvent.None && _t >= s.Event2At) { _eventsDone[1] = true; Fire(s.Event2); }
            if (!_eventsDone[2] && s.Event3 != MovieEvent.None && _t >= s.Event3At) { _eventsDone[2] = true; Fire(s.Event3); }
            if (s.UiEmber) TickUiEmber(_t, s.Seconds);
            TickLava(dt);

            // カットのつなぎ目は暗転（始めは 0.35 秒で明ける・終わりは 0.35 秒で暗くなる）。字幕は明けた後に浮かぶ。
            // HardCut（曲の拍で切る連打）は暗転を挟まない：このカットの頭と、次が HardCut の時のこのカットのお尻。
            bool nextHard = _shot + 1 < _shots.Length && _shots[_shot + 1].HardCut;
            float fadeIn = s.HardCut ? 1f : Mathf.Clamp01(_t / CutFade);
            float fadeOut = nextHard ? 1f : Mathf.Clamp01((s.Seconds - _t) / CutFade);
            float black = s.Black ? 1f : 1f - Mathf.Min(fadeIn, fadeOut);
            // 白く飛ぶ（WhiteOut）：起きた所からカットの終わりまでで白へ。白の上では暗転を出さない（白から題の黒へ直接つなぐ）。
            if (_whiteOut) _white = Mathf.Clamp01((_t - s.EventAt) / Mathf.Max(0.1f, s.Seconds - s.EventAt));
            _fadeWhite.color = new Color(1f, 0.97f, 0.9f, _white);
            if (_whiteOut) black = 1f - fadeIn;
            _fade.color = Color.Lerp(new Color(0f, 0f, 0f, black), new Color(0.9f, 0.1f, 0.05f, 0.55f), _flash * (1f - black));
            float lineAlpha = Mathf.Clamp01((_t - (s.HardCut ? 0f : CutFade)) / 0.6f) * Mathf.Clamp01((s.Seconds - _t - 0.2f) / 0.5f);
            _line.color = new Color(1f, 0.95f, 0.88f, lineAlpha);
            ApplyBars();

            if (_t < s.Seconds) return;
            if (_shot + 1 < _shots.Length) StartShot(_shot + 1);
            else
            {
                _titlePhase = true;
                _videoImage.enabled = false;
                StopVideos();
                _t = 0f;
                _line.text = "";
                _pendingEvent = MovieEvent.None;
            }
        }

        void Fire(MovieEvent e)
        {
            _pendingEvent = e;
            switch (e)
            {
                case MovieEvent.RuinsTurnRed:
                    if (_ruins != null) _ruins.SetMoviePurity(0f, instant: false);
                    _flash = 1f;
                    break;
                case MovieEvent.RedFlash:
                    _flash = 1f;
                    break;
                case MovieEvent.WhiteOut:
                    _whiteOut = true;
                    break;
                case MovieEvent.DragonRoar:
                    if (_dragonActor != null && _dragonActor.gameObject.activeSelf) _dragonActor.CrossFadeInFixedTime("Roar", 0.15f, 0, 0f);
                    _flash = 0.6f;
                    break;
                case MovieEvent.DragonWake:
                    if (_dragonActor != null && _dragonActor.gameObject.activeSelf) _dragonActor.CrossFadeInFixedTime("Idle1", 0.3f, 0, 0f);
                    break;
                case MovieEvent.SpiritAppear:
                    if (_spirit != null && _anchor != null)
                    {
                        var rot = Quaternion.Euler(0f, _anchor.eulerAngles.y, 0f);
                        Vector3 pos = _anchor.position + rot * _spiritOffset;
                        // 地面に立たせる（段差のある場所でも足が浮かない・埋まらないように）。
                        if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) pos.y = hit.point.y;
                        _spirit.Appear(pos, _anchor.position, 1.8f);
                    }
                    break;
                case MovieEvent.SpiritDissolve:
                    if (_spirit != null) _spirit.Dissolve(3.5f);
                    break;
                case MovieEvent.OrbAtSpirit:
                    if (_orb != null && _spirit != null) _orb.Hold(() => _spirit.Chest);
                    break;
                case MovieEvent.OrbToPlayer:
                    if (_orb != null) _orb.MoveTo(PlayerChest, 2.5f, nearFace: true);
                    break;
                case MovieEvent.OrbAtPlayer:
                    if (_orb != null) _orb.Hold(PlayerChest, nearFace: true);
                    break;
                case MovieEvent.OrbRise:
                    if (_orb != null) _orb.Rise(28f, Mathf.Max(2f, _shots[_shot].Seconds - _t));
                    break;
                case MovieEvent.OrbHide:
                    if (_orb != null) _orb.Hide();
                    break;
                case MovieEvent.LavaCool:
                    BeginLavaCool(Mathf.Max(2f, _shots[_shot].Seconds - _t));
                    break;
            }
        }

        /// <summary>少女の胸（ブローチ）の位置：人型の胸の骨の少し前。倒れていても立っていても胸に付く。</summary>
        Vector3 PlayerChest()
        {
            var chest = _anchorAnimator != null && _anchorAnimator.isHuman ? _anchorAnimator.GetBoneTransform(HumanBodyBones.UpperChest) ?? _anchorAnimator.GetBoneTransform(HumanBodyBones.Chest) : null;
            if (chest != null)
            {
                // 顔から 10cm 遠ざける（頭 → 胸の向き）。倒れている時は「前」が顔の方なので、前ではなく上へ浮かせる。
                var head = _anchorAnimator.GetBoneTransform(HumanBodyBones.Head);
                Vector3 away = head != null ? (chest.position - head.position).normalized * 0.10f : Vector3.zero;
                bool lying = chest.position.y - _anchor.position.y < 0.7f;
                return chest.position + away + (lying ? Vector3.up * 0.14f : _anchor.forward * 0.12f);
            }
            return _anchor != null ? _anchor.position + Vector3.up * 1.3f + _anchor.forward * 0.15f : transform.position;
        }

        // ---------------------------------------------------------------- 溶岩が冷える（E2）

        /// <summary>
        /// 溶岩の面（溶岩のシェーダー＝_CrackColor を持つマテリアル）と、溶岩の赤い灯り（赤みの強い点光源）を探して、seconds 秒で冷やす。
        /// 「千年燃え続けた不滅の火が、初めて静かに消えた」を、炉の景色で見せる。ムービーの始めに 1 回だけ探す（毎フレーム探さない）。
        /// マテリアルは MaterialPropertyBlock で上書き（アセットは変えない）。ムービーの後はスタッフロール → タイトルなので戻さない。
        /// </summary>
        void BeginLavaCool(float seconds)
        {
            if (_coolT >= 0f) return; // 1 回のムービーで 1 回だけ
            var lava = new System.Collections.Generic.List<Renderer>();
            var crack = new System.Collections.Generic.List<Color>();
            var melt = new System.Collections.Generic.List<Color>();
            var crust = new System.Collections.Generic.List<Color>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty(CrackId)) continue;
                lava.Add(r);
                crack.Add(m.GetColor(CrackId));
                melt.Add(m.HasProperty(MeltId) ? m.GetColor(MeltId) : Color.black);
                crust.Add(m.HasProperty(CrustId) ? m.GetColor(CrustId) : CooledCrust);
            }
            var lights = new System.Collections.Generic.List<Light>();
            var intensity = new System.Collections.Generic.List<float>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                // 溶岩・炉の灯り＝赤みが強い点光源（橙〜赤。青い灯や白い灯は触らない）。熾火の玉の灯りは除く。
                if (l.type != LightType.Point || l.color.r < l.color.b * 2f || l.color.r < l.color.g * 1.3f) continue;
                if (_orb != null && l.transform.IsChildOf(_orb.transform)) continue;
                lights.Add(l);
                intensity.Add(l.intensity);
            }
            _lava = lava.ToArray();
            _lavaCrack = crack.ToArray();
            _lavaMelt = melt.ToArray();
            _lavaCrust = crust.ToArray();
            _lavaLights = lights.ToArray();
            _lavaLightIntensity = intensity.ToArray();
            _coolT = 0f;
            _coolSeconds = Mathf.Max(0.5f, seconds);
        }

        void TickLava(float dt)
        {
            if (_coolT < 0f) return;
            _coolT = Mathf.Min(_coolT + dt, _coolSeconds);
            float k = Mathf.SmoothStep(0f, 1f, _coolT / _coolSeconds);
            for (int i = 0; i < _lava.Length; i++)
            {
                var r = _lava[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(CrackId, Color.Lerp(_lavaCrack[i], CooledCrack, k));
                _mpb.SetColor(MeltId, Color.Lerp(_lavaMelt[i], CooledMelt, k));
                _mpb.SetColor(CrustId, Color.Lerp(_lavaCrust[i], CooledCrust, k));
                r.SetPropertyBlock(_mpb);
            }
            // 灯りは 15% まで（真っ暗にすると灯守が見えなくなる。夜明けの光はこの後の空が担う）。
            for (int i = 0; i < _lavaLights.Length; i++)
                if (_lavaLights[i] != null) _lavaLights[i].intensity = _lavaLightIntensity[i] * Mathf.Lerp(1f, 0.15f, k);
        }

        // ---------------------------------------------------------------- 闇に落ちる火の粉（O1）

        /// <summary>
        /// O1：黒の画面の上の方に、琥珀の火の粉が 1 つ灯り、ゆらぎながらゆっくり落ちる。0.6 秒目に灯り、最後の 1 秒で消える。
        /// 3D ではなく画面の上に描く（どの場面でも同じに見え、映像のカットの前でも使える）。
        /// </summary>
        void TickUiEmber(float t, float seconds)
        {
            if (_uiEmber == null) return;
            _uiEmber.enabled = true;
            float u = Mathf.Clamp01(t / seconds);
            float y = Mathf.Lerp(200f, -40f, u);
            float x = Mathf.Sin(t * 1.3f) * 22f + Mathf.Sin(t * 3.1f) * 6f;
            _uiEmber.rectTransform.anchoredPosition = new Vector2(x, y);
            float a = Mathf.Clamp01((t - 0.6f) / 0.8f) * Mathf.Clamp01((seconds - t) / 1f);
            float flicker = 0.85f + 0.15f * Mathf.Sin(t * 11f) * Mathf.Sin(t * 7.3f);
            _uiEmber.color = new Color(1f, 0.72f, 0.32f, a * flicker);
            float size = 34f + 6f * flicker;
            _uiEmber.rectTransform.sizeDelta = new Vector2(size, size);
        }

        /// <summary>中心が明るく、外へ柔らかく消える丸（火の粉の絵）。実行時に 1 回だけ作る。</summary>
        static Sprite SoftDot()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "MovieEmberDot" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // 芯（半径 0.15 まで白に近い）＋外へ二乗で消える光の暈。
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                float core = Mathf.Clamp01(1f - d / 0.18f);
                byte v = (byte)(255 * Mathf.Clamp01(a + core));
                px[y * n + x] = new Color32(255, (byte)(200 + 55 * core), (byte)(140 + 115 * core), v);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        void PlaceCamera(float k)
        {
            var s = _shots[_shot];
            float e = Mathf.SmoothStep(0f, 1f, k);
            Vector3 pos = Vector3.Lerp(s.From, s.To, e);
            Vector3 look = Vector3.Lerp(s.LookFrom, s.LookTo, e);
            if (s.Relative && _anchor != null)
            {
                var rot = Quaternion.Euler(0f, _anchor.eulerAngles.y, 0f);
                pos = _anchor.position + rot * pos;
                look = _anchor.position + rot * look;
            }
            // 手持ちのような、ごく小さな揺れ（止まった画にしない）。
            float t = Time.unscaledTime;
            pos += new Vector3(Mathf.Sin(t * 0.7f) * 0.04f, Mathf.Sin(t * 0.9f + 1.3f) * 0.03f, 0f);
            Vector3 dir = look - pos;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            _camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        }

        void EnsureCamera()
        {
            if (_camera != null) return;
            var go = new GameObject("OpeningCamera");
            go.transform.SetParent(transform, false);
            _camera = go.AddComponent<CinemachineCamera>();
            _camera.Priority = 200;
            _camera.enabled = false;
        }

        // ---------------------------------------------------------------- 画面（黒い帯・字幕・題・暗転）

        void BuildCanvas()
        {
            var go = new GameObject("OpeningCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = _sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // 映像（事前に撮った他の章のカット）は暗転・字幕・黒い帯より後ろ。画面いっぱいに伸ばす。
            _videoImage = Rect(go.transform, "Video", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            _videoImage.raycastTarget = false;
            _videoImage.enabled = false;

            _fade = Rect(go.transform, "Fade", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            _fade.color = Color.black;
            _fade.raycastTarget = false;
            // O1 の火の粉（暗転の上＝黒の画面に見える。白く飛ぶ板より下）。
            _uiEmber = Rect(go.transform, "Ember", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            _uiEmber.sprite = SoftDot();
            _uiEmber.raycastTarget = false;
            _uiEmber.enabled = false;
            // 白く飛ぶ板（暗転の上・帯と字幕の下）。
            _fadeWhite = Rect(go.transform, "FadeWhite", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            _fadeWhite.color = new Color(1f, 0.97f, 0.9f, 0f);
            _fadeWhite.raycastTarget = false;

            _barTop = Rect(go.transform, "BarTop", new Vector2(0f, 1f), new Vector2(1f, 1f));
            _barBottom = Rect(go.transform, "BarBottom", new Vector2(0f, 0f), new Vector2(1f, 0f));
            foreach (var b in new[] { _barTop, _barBottom })
            {
                var img = b.gameObject.AddComponent<Image>();
                img.color = Color.black;
                img.raycastTarget = false;
            }

            _line = MakeText(_barBottom, "Line", 40, new Color(1f, 0.95f, 0.88f, 0f));
            var lr = _line.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = lr.offsetMax = Vector2.zero;

            var title = new GameObject("Title", typeof(RectTransform));
            title.transform.SetParent(go.transform, false);
            var tr = title.GetComponent<RectTransform>();
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(1600f, 400f);
            _titleGroup = title.AddComponent<CanvasGroup>();
            _titleGroup.alpha = 0f;
            _titleText = MakeText(tr, "Name", 150, new Color(1f, 0.86f, 0.55f));
            _titleText.text = _title; // Play の時にも入れ直す（組み立てツールで変えた題を反映）
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            _titleSub = MakeText(tr, "Sub", 40, new Color(1f, 1f, 1f, 0.75f));
            _titleSub.text = _subtitle;
            _titleSub.rectTransform.anchoredPosition = new Vector2(0f, -80f);
        }

        void OnDestroy() => StopVideos();

        void ApplyBars()
        {
            float h = 1080f * BarHeight * Mathf.SmoothStep(0f, 1f, _bars);
            _barTop.sizeDelta = new Vector2(0f, h);
            _barBottom.sizeDelta = new Vector2(0f, h);
        }

        static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = new Vector2(0.5f, min.y < 0.5f && max.y < 0.5f ? 0f : max.y > 0.5f && min.y > 0.5f ? 1f : 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Text MakeText(Transform parent, string name, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1600f, size * 2f);
            var t = go.AddComponent<Text>();
            t.font = TinkerTinker.CombatHud.UiTheme.Serif;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}

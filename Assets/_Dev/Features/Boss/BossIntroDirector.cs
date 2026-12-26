using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.CombatHud;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
using VContainer.Unity;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 全 6 章の看板ボス（最終ボス 6 体＋第 6 章前座オルトロス）に対して、ソウルゲー風の重厚な
    /// 3 カット登場ムービーを自動再生する VContainer エントリポイント（PlayerControllerScope に登録）。
    ///
    /// 【特徴】
    ///  ・既存の BossPresenter やシーン YAML を変更せず、<see cref="CombatEventHub.BossSpotlights"/> を購読して起動。
    ///  ・再生中は <see cref="MovieTimeScale"/>（0.08x）の極スローで火の粉・光背・ボスの威容を重厚に見せ、
    ///    プレイヤーの操作と被弾の事故を防ぐ。
    ///  ・Start / Esc で 0.3 秒後からいつでも即スキップ可能。リトライ（同セッション 2 回目以降）は自動スキップ。
    /// </summary>
    public sealed class BossIntroDirector : IStartable, ITickable, IDisposable
    {
        const float MovieTimeScale = 0.08f;
        const float CutFadeSeconds = 0.22f;
        const float SkipGuardSeconds = 0.35f;

        readonly CombatEventHub _events;
        readonly IPlayerView _player;
        readonly ISoundPlayer _sound;
        readonly CompositeDisposable _disposables = new();

        // セッション内で一度ムービーを見たボス名（負けてリトライした 2 回目以降は飛ばす）。
        static readonly HashSet<string> SeenBosses = new();

        CinemachineCamera _cam;
        GameObject _camGo;
        Canvas _canvas;
        CanvasGroup _uiGroup;
        Image _cutFade;
        Text _subtitle;

        bool _playing;
        BossIntroShot[] _shots;
        int _shotIndex;
        float _shotElapsed;
        float _totalElapsed;
        Transform _bossRoot;
        Vector3 _bossBasePos;
        Quaternion _bossBaseRot;
        string _lineText;
        float _timeScaleBefore = 1f;

        public BossIntroDirector(CombatEventHub events, IPlayerView player, ISoundPlayer sound)
        {
            _events = events;
            _player = player;
            _sound = sound;
        }

        public void Start()
        {
            _events.BossSpotlights
                .Subscribe(OnSpotlight)
                .AddTo(_disposables);

            _events.PlayerRespawned
                .Subscribe(_ => StopMovie())
                .AddTo(_disposables);
        }

        void OnSpotlight(BossSpotlight s)
        {
            if (s.Kind == BossSpotlightKind.Cancel) { StopMovie(); return; }
            if (s.Kind != BossSpotlightKind.Title) return;
            if (!BossIntroProfile.ShouldPlay(s.Name, s.Final)) return;
            if (s.Focus == null) return;

            string key = string.IsNullOrEmpty(s.Name) ? s.Focus.root.name : s.Name;
            if (!SeenBosses.Add(key)) return; // 2 回目以降のリトライは即戦闘へ

            BeginMovie(s);
        }

        void BeginMovie(in BossSpotlight s)
        {
            StopMovie();

            var (shots, fallback) = BossIntroProfile.Build(s.Name);
            if (shots == null || shots.Length == 0) return;

            _shots = shots;
            _shotIndex = 0;
            _shotElapsed = 0f;
            _totalElapsed = 0f;
            _lineText = !string.IsNullOrEmpty(s.Line) ? s.Line : fallback;

            // ボスのルート Transform（足元基準）と正面向き（プレイヤー側へ向ける）を取得する。
            _bossRoot = s.Focus.root != null ? s.Focus.root : s.Focus;
            _bossBasePos = _bossRoot.position;
            Vector3 toPlayer = (_player != null ? _player.CharacterPosition : _bossBasePos + Vector3.back * 8f) - _bossBasePos;
            toPlayer.y = 0f;
            _bossBaseRot = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up) : _bossRoot.rotation;

            EnsureCameraAndUi();
            _timeScaleBefore = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            Time.timeScale = MovieTimeScale;
            _player?.SetGameplayInput(false);

            _cam.enabled = true;
            _canvas.gameObject.SetActive(true);
            _uiGroup.alpha = 1f;
            _playing = true;

            // ソウル系導入の低い一打（静寂＋地鳴り）
            _sound?.Play(SoundId.AreaName, _bossBasePos, 0.9f);
            ApplyShot(0, 0f);
        }

        public void Tick()
        {
            if (!_playing) return;
            float udt = Time.unscaledDeltaTime;
            _totalElapsed += udt;
            _shotElapsed += udt;

            // Start / Esc でいつでも即スキップ
            if (_totalElapsed >= SkipGuardSeconds && _player != null && _player.MenuPressed)
            {
                StopMovie();
                return;
            }

            if (_shotIndex >= _shots.Length)
            {
                StopMovie();
                return;
            }

            var shot = _shots[_shotIndex];
            if (_shotElapsed >= shot.Seconds)
            {
                _shotIndex++;
                _shotElapsed = 0f;
                if (_shotIndex >= _shots.Length)
                {
                    StopMovie();
                    return;
                }
                shot = _shots[_shotIndex];
            }

            float t = Mathf.Clamp01(_shotElapsed / Mathf.Max(0.01f, shot.Seconds));
            ApplyShot(_shotIndex, t);
            UpdateFadeAndSubtitle(shot, _shotElapsed);
        }

        void ApplyShot(int idx, float t)
        {
            var shot = _shots[idx];
            float eased = t * t * (3f - 2f * t); // SmoothStep の滑らかな映画ドリー

            // ボスがわずかに動いていても追従できるよう、現在位置と基準向きを使う。
            Vector3 bossPos = _bossRoot != null ? _bossRoot.position : _bossBasePos;
            Vector3 camPos;
            Vector3 lookPos;

            if (shot.OverShoulder && _player != null)
            {
                // カット 3：灯守（プレイヤー）の肩越しから巨大なボスを見上げる映画的対峙構図。
                Vector3 playerPos = _player.CharacterPosition;
                Vector3 toBoss = bossPos - playerPos;
                toBoss.y = 0f;
                Vector3 fwd = toBoss.sqrMagnitude > 0.01f ? toBoss.normalized : -(_bossBaseRot * Vector3.forward);
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                Vector3 fromW = playerPos - fwd * 3.4f + right * 1.45f + Vector3.up * 1.75f;
                Vector3 toW = playerPos - fwd * 2.9f + right * 0.75f + Vector3.up * 1.95f;
                camPos = Vector3.Lerp(fromW, toW, eased);
                lookPos = bossPos + Vector3.Lerp(shot.LookFrom, shot.LookTo, eased);
            }
            else
            {
                Vector3 fromW = bossPos + _bossBaseRot * shot.From;
                Vector3 toW = bossPos + _bossBaseRot * shot.To;
                Vector3 lookFromW = bossPos + _bossBaseRot * shot.LookFrom;
                Vector3 lookToW = bossPos + _bossBaseRot * shot.LookTo;
                camPos = Vector3.Lerp(fromW, toW, eased);
                lookPos = Vector3.Lerp(lookFromW, lookToW, eased);
            }

            _camGo.transform.position = camPos;
            Vector3 dir = lookPos - camPos;
            if (dir.sqrMagnitude > 0.0001f) _camGo.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            var lens = _cam.Lens;
            lens.FieldOfView = shot.Fov > 1f ? shot.Fov : 36f;
            _cam.Lens = lens;
        }

        void UpdateFadeAndSubtitle(in BossIntroShot shot, float elapsed)
        {
            // 各カットの始まりと終わりに 0.22 秒の静かな暗転クロスを入れる。
            float fadeIn = elapsed < CutFadeSeconds ? 1f - elapsed / CutFadeSeconds : 0f;
            float left = shot.Seconds - elapsed;
            float fadeOut = left < CutFadeSeconds ? 1f - left / CutFadeSeconds : 0f;
            if (_cutFade != null)
            {
                var c = _cutFade.color;
                c.a = Mathf.Clamp01(Mathf.Max(fadeIn, fadeOut) * 0.85f);
                _cutFade.color = c;
            }
            if (_subtitle != null)
            {
                bool show = shot.ShowSubtitle && !string.IsNullOrEmpty(_lineText);
                if (_subtitle.gameObject.activeSelf != show) _subtitle.gameObject.SetActive(show);
                if (show) _subtitle.text = _lineText;
            }
        }

        void StopMovie()
        {
            if (!_playing) return;
            _playing = false;
            Time.timeScale = _timeScaleBefore > 0.01f ? _timeScaleBefore : 1f;
            _player?.SetGameplayInput(true);
            if (_cam != null) _cam.enabled = false;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        void EnsureCameraAndUi()
        {
            if (_camGo == null)
            {
                _camGo = new GameObject("BossIntroCamera");
                _cam = _camGo.AddComponent<CinemachineCamera>();
                _cam.Priority = 180;
                _cam.enabled = false;
            }
            if (_canvas != null) return;

            var root = new GameObject("BossIntroCanvas");
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 160;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _uiGroup = root.AddComponent<CanvasGroup>();
            _uiGroup.blocksRaycasts = false;

            // カット間の静かな暗転クロス
            _cutFade = NewPanel(root.transform, "CutFade", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0f));

            // 上下 11% の映画黒帯（ソウル系レターボックス）
            NewPanel(root.transform, "BarTop", new Vector2(0f, 0.89f), Vector2.one, Color.black);
            var bottom = NewPanel(root.transform, "BarBottom", Vector2.zero, new Vector2(1f, 0.11f), Color.black);

            // 下部黒帯内の静かな名乗りセリフ字幕
            var subGo = new GameObject("Subtitle", typeof(RectTransform));
            subGo.transform.SetParent(bottom.transform, false);
            var srt = subGo.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(120f, 10f);
            srt.offsetMax = new Vector2(-120f, -10f);
            _subtitle = subGo.AddComponent<Text>();
            _subtitle.font = UiTheme.Serif;
            _subtitle.fontSize = 30;
            _subtitle.alignment = TextAnchor.MiddleCenter;
            _subtitle.color = new Color(0.93f, 0.90f, 0.84f, 0.96f);
            _subtitle.raycastTarget = false;
            subGo.SetActive(false);

            // 右下に控えめなスキップ案内
            var skipGo = new GameObject("SkipHint", typeof(RectTransform));
            skipGo.transform.SetParent(bottom.transform, false);
            var krt = skipGo.GetComponent<RectTransform>();
            krt.anchorMin = krt.anchorMax = new Vector2(1f, 0.5f);
            krt.pivot = new Vector2(1f, 0.5f);
            krt.anchoredPosition = new Vector2(-42f, 0f);
            krt.sizeDelta = new Vector2(280f, 40f);
            var skipTxt = skipGo.AddComponent<Text>();
            skipTxt.font = UiTheme.Gothic;
            skipTxt.fontSize = 18;
            skipTxt.alignment = TextAnchor.MiddleRight;
            skipTxt.color = new Color(0.72f, 0.70f, 0.66f, 0.65f);
            skipTxt.text = TinkerTinker.UiKit.InputGlyphs.Plain("SKIP  [Start / Esc]", TinkerTinker.UiKit.InputDeviceTracker.Device);
            skipTxt.raycastTarget = false;

            root.SetActive(false);
        }

        static Image NewPanel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public void Dispose()
        {
            StopMovie();
            _disposables.Dispose();
            if (_camGo != null) UnityEngine.Object.Destroy(_camGo);
            if (_canvas != null) UnityEngine.Object.Destroy(_canvas.gameObject);
        }
    }
}

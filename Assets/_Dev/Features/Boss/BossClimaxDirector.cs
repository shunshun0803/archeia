using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.CombatFx;
using TinkerTinker.CombatHud;
using UnityEngine;
using UnityEngine.UI;
using VContainer.Unity;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボス・使徒戦の山場演出（第 2 形態オーラ＋一瞬のスロー、撃破時の極大フィニッシュスロー＋大型ソウル風バナー）を
    /// 司る演出監督（VContainer EntryPoint）。
    ///
    /// 【設計】既存の BossPresenter やシーンを変更せず、CombatEventHub の BossSpotlights / BossCues を購読して
    /// 全 6 章のすべての聖骸・使徒に自動適用する。
    /// </summary>
    public sealed class BossClimaxDirector : IStartable, ITickable, IDisposable
    {
        readonly CombatEventHub _events;
        readonly HitStopService _hitStop;
        readonly CompositeDisposable _disposables = new();

        Transform _bossFocus;
        string _bossName = "";
        ParticleSystem _auraPs;

        // 大型撃破バナー UI
        Canvas _canvas;
        CanvasGroup _bannerGroup;
        Text _mainText;
        Text _subText;
        Image _topLine;
        Image _bottomLine;
        float _bannerAge = -1f;
        const float BannerDuration = 3.4f;

        public BossClimaxDirector(CombatEventHub events, HitStopService hitStop)
        {
            _events = events;
            _hitStop = hitStop;
        }

        public void Start()
        {
            _events.BossSpotlights
                .Subscribe(s =>
                {
                    if (s.Kind == BossSpotlightKind.Arrive || s.Kind == BossSpotlightKind.Title)
                    {
                        if (s.Focus != null) _bossFocus = s.Focus;
                        if (!string.IsNullOrEmpty(s.Name)) _bossName = s.Name;
                    }
                    else if (s.Kind == BossSpotlightKind.Cancel)
                    {
                        ClearAura();
                        _bossFocus = null;
                        _bossName = "";
                    }
                })
                .AddTo(_disposables);

            _events.BossCues
                .Subscribe(c =>
                {
                    if (c.Kind == BossCueKind.PhaseShift)
                    {
                        // 第 2 形態突入：一瞬の劇的スロー＋ボス追従の炎・気迫オーラを起動。
                        _hitStop.Request(0.42f, 0.25f);
                        SpawnPhase2Aura(c.Position, BossClimaxRules.Phase2AuraColor(_bossName, c.Final));
                    }
                    else if (c.Kind == BossCueKind.Defeated)
                    {
                        ClearAura();
                        var banner = BossClimaxRules.DefeatBannerFor(_bossName, c.Final);
                        _hitStop.Request(banner.SlowSeconds, banner.SlowScale);
                        ShowBanner(banner);
                    }
                })
                .AddTo(_disposables);

            _events.PlayerRespawned
                .Subscribe(_ =>
                {
                    ClearAura();
                    _bossFocus = null;
                    _bossName = "";
                })
                .AddTo(_disposables);
        }

        void SpawnPhase2Aura(Vector3 fallbackPos, Color color)
        {
            ClearAura();
            var go = new GameObject("BossPhase2Aura");
            go.transform.position = _bossFocus != null ? _bossFocus.position : fallbackPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = 55f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(new Color(1f, 0.92f, 0.7f), 0.5f), new GradientColorKey(color * 0.5f, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.1f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.SetColor("_BaseColor", color);
                    mat.SetColor("_Color", color);
                    mat.SetFloat("_Surface", 1f); // Transparent
                    mat.SetFloat("_Blend", 2f);   // Additive
                    renderer.material = mat;
                }
            }
            ps.Play();
            _auraPs = ps;
        }

        void ClearAura()
        {
            if (_auraPs != null)
            {
                UnityEngine.Object.Destroy(_auraPs.gameObject);
                _auraPs = null;
            }
        }

        void EnsureBannerUi()
        {
            if (_canvas != null) return;
            var go = new GameObject("BossClimaxBannerCanvas");
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 165;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("BannerRoot");
            root.transform.SetParent(go.transform, false);
            var rootRt = root.AddComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0.5f);
            rootRt.anchorMax = new Vector2(1f, 0.5f);
            rootRt.anchoredPosition = new Vector2(0f, 20f);
            rootRt.sizeDelta = new Vector2(0f, 210f);
            _bannerGroup = root.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;
            _bannerGroup.blocksRaycasts = false;
            _bannerGroup.interactable = false;

            // 漆黒の帯
            var bg = root.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.02f, 0.03f, 0.78f);
            bg.raycastTarget = false;

            // 上下の細い金線
            _topLine = CreateLine(root.transform, "TopLine", 104f);
            _bottomLine = CreateLine(root.transform, "BottomLine", -104f);

            // 大見出し（聖骸撃破 / 使徒討伐）
            var mainGo = new GameObject("MainTitle");
            mainGo.transform.SetParent(root.transform, false);
            var mainRt = mainGo.AddComponent<RectTransform>();
            mainRt.anchorMin = mainRt.anchorMax = new Vector2(0.5f, 0.5f);
            mainRt.anchoredPosition = new Vector2(0f, 16f);
            mainRt.sizeDelta = new Vector2(1400f, 110f);
            _mainText = mainGo.AddComponent<Text>();
            _mainText.font = UiTheme.SerifBold;
            _mainText.fontSize = 72;
            _mainText.alignment = TextAnchor.MiddleCenter;
            _mainText.raycastTarget = false;
            var outl = mainGo.AddComponent<Outline>();
            outl.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outl.effectDistance = new Vector2(3f, -3f);

            // 英語副題
            var subGo = new GameObject("SubTitle");
            subGo.transform.SetParent(root.transform, false);
            var subRt = subGo.AddComponent<RectTransform>();
            subRt.anchorMin = subRt.anchorMax = new Vector2(0.5f, 0.5f);
            subRt.anchoredPosition = new Vector2(0f, -52f);
            subRt.sizeDelta = new Vector2(1200f, 44f);
            _subText = subGo.AddComponent<Text>();
            _subText.font = UiTheme.Display;
            _subText.fontSize = 24;
            _subText.alignment = TextAnchor.MiddleCenter;
            _subText.color = new Color(0.92f, 0.94f, 0.96f, 0.88f);
            _subText.raycastTarget = false;

            root.SetActive(false);
        }

        static Image CreateLine(Transform parent, string name, float y)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.12f, 0.5f);
            rt.anchorMax = new Vector2(0.88f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, 2f);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        void ShowBanner(BossDefeatBanner banner)
        {
            EnsureBannerUi();
            _mainText.text = banner.MainTitle;
            _mainText.color = banner.AccentColor;
            _subText.text = banner.SubTitle;
            _topLine.color = banner.AccentColor * new Color(1f, 1f, 1f, 0.75f);
            _bottomLine.color = banner.AccentColor * new Color(1f, 1f, 1f, 0.75f);
            _bannerAge = 0f;
            _bannerGroup.gameObject.SetActive(true);
            _bannerGroup.alpha = 0f;
        }

        public void Tick()
        {
            // 第 2 形態オーラをボス位置へ追従（ボスが消えたら自動消去）
            if (_auraPs != null)
            {
                if (_bossFocus == null || !_bossFocus.gameObject.activeInHierarchy) ClearAura();
                else _auraPs.transform.position = _bossFocus.position - Vector3.up * 0.6f;
            }

            if (_bannerAge >= 0f && _bannerGroup != null)
            {
                _bannerAge += Time.unscaledDeltaTime;
                if (_bannerAge >= BannerDuration)
                {
                    _bannerAge = -1f;
                    _bannerGroup.gameObject.SetActive(false);
                }
                else
                {
                    float t = _bannerAge / BannerDuration;
                    // 0.15 でフェードイン → 0.75 まで保持 → 1.0 で荘厳にフェードアウト
                    float alpha = t < 0.15f ? t / 0.15f : t > 0.72f ? (1f - t) / 0.28f : 1f;
                    _bannerGroup.alpha = Mathf.Clamp01(alpha);
                    // 文字がわずかに広がりながら消える映画的スケール
                    float scale = Mathf.Lerp(0.94f, 1.08f, t);
                    _mainText.rectTransform.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        public void Dispose()
        {
            _disposables.Dispose();
            ClearAura();
            if (_canvas != null) UnityEngine.Object.Destroy(_canvas.gameObject);
        }
    }
}

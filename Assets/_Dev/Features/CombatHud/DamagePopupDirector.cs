using System;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using UnityEngine;
using UnityEngine.UI;
using VContainer.Unity;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// ダメージ数値ポップアップと撃破マイルストーン（50 / 100 / 150 K.O. ...）を描画する演出監督（VContainer EntryPoint）。
    ///
    /// 【設計】専用オーバーレイ Canvas 上に 36 個の Text をプールし、GC アロケーションゼロで描画する。
    /// PlayerControllerScope へ 1 行登録するだけで全章のシーンに自動適用される。
    /// </summary>
    public sealed class DamagePopupDirector : IStartable, ITickable, IDisposable
    {
        readonly CombatEventHub _events;
        readonly EncounterModel _encounter;
        readonly ComboCounterModel _combo;
        readonly TinkerTinker.LifeFlame.LifeFlameModel _flame;
        readonly TinkerTinker.PlayerController.IPlayerView _playerView;
        readonly CompositeDisposable _disposables = new();

        const int PoolSize = 36;
        struct Entry
        {
            public bool Active;
            public Vector3 WorldPos;
            public Vector2 Offset;
            public Vector2 Velocity;
            public float Age;
            public float Duration;
            public float PeakScale;
            public Color BaseColor;
            public Text Label;
            public RectTransform Rect;
        }

        Canvas _canvas;
        RectTransform _canvasRect;
        Entry[] _pool;
        int _cursor;

        // K.O. マイルストーン表示（画面上部中央）
        CanvasGroup _koGroup;
        Text _koNum;
        Text _koSub;
        float _koAge = -1f;
        const float KoDuration = 2.1f;

        // 熾火フィーバーバッジ（画面右：コンボ数の下）
        Text _feverText;
        int _feverTier;
        float _feverPopAge = -1f;   // 札のポップの経過秒（-1＝止まっている）
        float _feverClock;          // 札の常時の動き（息づき・光の滑り）の時計
        Shadow _feverGlow;          // 札の字の後ろの色の滲み（段の色で明滅）
        RectTransform _feverLine;   // 札の下の細い線
        Image _feverLineImage;
        RectTransform _feverGlint;  // 線の上を右から左へ滑る光（常に動いている＝フィーバー中だと一目で分かる）
        Image _feverGlintImage;

        // ---- 段が上がった瞬間の「銘の判」（2026-12-06 ユーザー採用 案 C：Tools/Studio/fever_ui.html）
        // 【何を】連撃の表示の後ろに、段の名前（昂揚・高鳴・極限）の大きな字を判のように押し、横に光の筋を走らせる。1.6 秒で消える。
        // 【なぜ UI で】ユーザー「キャラの周りに炎を出すとかじゃなくて、UI でうまく見せたい」。戦っている最中も目の端の
        //   連撃の表示が「今上がった」と分かれば十分で、キャラの周りを派手にするとその他の演出と混ざって読めなくなる。
        // 【なぜ別の Canvas か】大きな数（HUD の Canvas、描く順 5）の後ろに字を敷くため、描く順 4 の Canvas に置く。
        Canvas _sealCanvas;
        Text _seal;
        Image _streak;
        float _sealAge = -1f;
        /// <summary>【判の長さ】秒。【判の押し込み】最初の秒で 2.2 倍から 1 倍へ。</summary>
        public const float SealSeconds = 1.6f, SealStampSeconds = 0.19f;

        int _lastKills;
        readonly bool _musou;
        readonly System.Random _rng = new();

        // 命火の回復・ボーナス通知（画面左上・命火バーのすぐ下へ最大 4 行スタック）
        const int FeedPoolSize = 4;
        struct FeedEntry
        {
            public bool Active;
            public float Age;
            public float Duration;
            public float BaseY;
            public bool Large;
            public Color BaseColor;
            public Text Label;
            public RectTransform Rect;
        }
        FeedEntry[] _feeds;
        int _feedCursor;

        // 覚醒「剣嵐」チャージ蓄積エフェクト（画面の四辺に光が溜まり、100% で「[△ / E] 解放 — 剣 嵐」を表示）
        Image[] _stormEdges;
        CanvasGroup _stormPromptGroup;
        Text _stormPromptText;
        int _stormDeviceVersion = -1;
        Image _stormReleaseFlash;
        bool _wasStormReady;
        float _stormFlashAge = -1f;

        public DamagePopupDirector(CombatEventHub events, EncounterModel encounter, ComboCounterModel combo = null,
                                   TinkerTinker.Grunt.GruntHordeConfig crowd = null,
                                   TinkerTinker.LifeFlame.LifeFlameModel flame = null,
                                   TinkerTinker.PlayerController.IPlayerView playerView = null)
        {
            _events = events;
            _encounter = encounter;
            _combo = combo;
            _flame = flame;
            _playerView = playerView;
            _musou = crowd != null && crowd.MusouEnabled;
        }

        public void Start()
        {
            _lastKills = _encounter != null ? _encounter.Kills.CurrentValue : 0;

            _events.PlayerHitLanded
                .Subscribe(OnHit)
                .AddTo(_disposables);

            if (_encounter != null)
            {
                _encounter.Kills
                    .Subscribe(kills =>
                    {
                        if (DamagePopupStyle.TryKillMilestone(_lastKills, kills, out int milestone, _musou))
                            ShowKoMilestone(milestone);
                        _lastKills = kills;
                    })
                    .AddTo(_disposables);
            }

            if (_combo != null)
            {
                _combo.Count
                    .Subscribe(OnComboChanged)
                    .AddTo(_disposables);
            }

            if (_flame != null)
            {
                _flame.Feedback
                    .Subscribe(ShowFlameFeedback)
                    .AddTo(_disposables);
            }
        }

        void EnsureFeedUi()
        {
            EnsureUi();
            if (_feeds != null) return;
            _feeds = new FeedEntry[FeedPoolSize];
            for (int i = 0; i < FeedPoolSize; i++)
            {
                var go = new GameObject($"FlameFeed_{i}");
                go.transform.SetParent(_canvas.transform, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(560f, 38f);
                var txt = go.AddComponent<Text>();
                txt.font = UiTheme.SerifBold;
                txt.fontSize = 23;
                txt.alignment = TextAnchor.MiddleLeft;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.raycastTarget = false;
                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0.03f, 0.02f, 0.02f, 0.94f);
                outline.effectDistance = new Vector2(2f, -2f);
                go.SetActive(false);
                _feeds[i] = new FeedEntry { Label = txt, Rect = rt };
            }
        }

        void ShowFlameFeedback(TinkerTinker.LifeFlame.FlameFeedback fb)
        {
            EnsureUi();
            // 画面が UI で渋滞しないよう、基本はプレイヤー頭上（画面中央の視界内）の 1 箇所だけへポップさせる。
            var cam = Camera.main;
            if (_playerView != null && cam != null && _pool != null)
            {
                Vector3 world = _playerView.CharacterPosition + Vector3.up * 2.2f;
                Vector3 vp = cam.WorldToViewportPoint(world);
                if (vp.z > 0.1f)
                {
                    ref var pop = ref _pool[_cursor];
                    _cursor = (_cursor + 1) % PoolSize;
                    pop.Active = true;
                    pop.WorldPos = world;
                    pop.Offset = new Vector2(0f, fb.Large ? 26f : 12f);
                    pop.Velocity = new Vector2(0f, fb.Large ? 78f : 62f);
                    pop.Age = 0f;
                    pop.Duration = fb.Large ? 1.55f : 1.15f;
                    pop.PeakScale = fb.Large ? 1.35f : 1.22f;
                    pop.BaseColor = fb.Color;
                    pop.Label.font = UiTheme.SerifBold;
                    pop.Label.text = fb.Message;
                    pop.Label.fontSize = fb.Large ? 30 : 25;
                    pop.Label.color = fb.Color;
                    pop.Label.gameObject.SetActive(true);
                    PositionEntry(ref pop, cam);
                    return;
                }
            }

            // フォールバック（カメラ外など）：左上へ 1 行だけ表示。
            EnsureFeedUi();
            for (int i = 0; i < FeedPoolSize; i++)
                if (_feeds[i].Active) _feeds[i].BaseY -= 38f;
            ref var e = ref _feeds[_feedCursor];
            _feedCursor = (_feedCursor + 1) % FeedPoolSize;
            e.Active = true;
            e.Age = 0f;
            e.Duration = fb.Large ? 2.4f : 1.9f;
            e.BaseY = -215f;
            e.Large = fb.Large;
            e.BaseColor = fb.Color;
            e.Label.text = fb.Message;
            e.Label.fontSize = fb.Large ? 26 : 22;
            e.Label.color = fb.Color;
            e.Rect.anchoredPosition = new Vector2(54f, e.BaseY);
            e.Label.gameObject.SetActive(true);
        }

        void EnsureStormUi()
        {
            EnsureUi();
            if (_stormEdges != null) return;
            _stormEdges = new Image[4];
            // 上・下・左・右の画面縁にエネルギーの帯を配置（チャージ 0→1 で厚く濃く溜まっていく）。
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"StormEdge_{i}");
                go.transform.SetParent(_canvas.transform, false);
                var rt = go.AddComponent<RectTransform>();
                if (i == 0) { rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f); }
                else if (i == 1) { rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f); }
                else if (i == 2) { rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 0.5f); }
                else { rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 0.5f); }
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                var img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.color = Color.clear;
                _stormEdges[i] = img;
            }

            // 解放フラッシュ（△ を押した瞬間の全画面黄金フラッシュ）
            var flashGo = new GameObject("StormReleaseFlash");
            flashGo.transform.SetParent(_canvas.transform, false);
            var fRt = flashGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one; fRt.sizeDelta = Vector2.zero;
            _stormReleaseFlash = flashGo.AddComponent<Image>();
            _stormReleaseFlash.raycastTarget = false;
            _stormReleaseFlash.color = Color.clear;
            flashGo.SetActive(false);

            // 100% 到達時の解放プロンプト（画面中央やや下）
            var pRoot = new GameObject("StormPrompt");
            pRoot.transform.SetParent(_canvas.transform, false);
            var pRt = pRoot.AddComponent<RectTransform>();
            pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.anchoredPosition = new Vector2(0f, -210f);
            pRt.sizeDelta = new Vector2(640f, 74f);
            _stormPromptGroup = pRoot.AddComponent<CanvasGroup>();
            _stormPromptGroup.alpha = 0f;
            _stormPromptGroup.blocksRaycasts = false;
            _stormPromptGroup.interactable = false;
            var bg = pRoot.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.03f, 0.02f, 0.80f);
            bg.raycastTarget = false;

            var txtGo = new GameObject("StormPromptText");
            txtGo.transform.SetParent(pRoot.transform, false);
            var tRt = txtGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one; tRt.sizeDelta = Vector2.zero;
            _stormPromptText = txtGo.AddComponent<Text>();
            _stormPromptText.font = UiTheme.SerifBold;
            _stormPromptText.fontSize = 32;
            _stormPromptText.alignment = TextAnchor.MiddleCenter;
            _stormPromptText.color = new Color(1f, 0.88f, 0.36f, 1f);
            _stormDeviceVersion = TinkerTinker.UiKit.InputDeviceTracker.Version;
            _stormPromptText.text = TinkerTinker.UiKit.InputGlyphs.Plain("[△ / E]  解放  —  剣 嵐", TinkerTinker.UiKit.InputDeviceTracker.Device);
            _stormPromptText.raycastTarget = false;
            var outl = txtGo.AddComponent<Outline>();
            outl.effectColor = new Color(0.04f, 0.02f, 0.01f, 0.95f);
            outl.effectDistance = new Vector2(2f, -2f);
            pRoot.SetActive(false);
        }

        void TickStormUi(float dt)
        {
            var aw = _encounter != null ? _encounter.Awakening : null;
            float charge = aw != null && aw.Active ? aw.StormCharge : 0f;
            bool ready = aw != null && aw.StormReady;

            // 100% 満タン状態から 0 に戻った（覚醒中に △ で解放した）瞬間に黄金フラッシュを出す。
            if (_wasStormReady && !ready && aw != null && aw.Active)
            {
                EnsureStormUi();
                _stormFlashAge = 0f;
                _stormReleaseFlash.gameObject.SetActive(true);
            }
            _wasStormReady = ready;

            if (charge <= 0.005f && _stormEdges == null && _stormFlashAge < 0f) return;
            EnsureStormUi();

            float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * (ready ? 14f : 6f));
            Color edgeCol = Color.Lerp(new Color(1f, 0.78f, 0.25f, 1f), new Color(1f, 0.38f, 0.16f, 1f), charge);
            edgeCol.a = charge <= 0.005f ? 0f : (0.14f + 0.42f * charge) * pulse;
            float thickness = charge <= 0.005f ? 0f : Mathf.Lerp(8f, ready ? 32f : 22f, charge);
            for (int i = 0; i < 4; i++)
            {
                _stormEdges[i].color = edgeCol;
                var rt = _stormEdges[i].rectTransform;
                rt.sizeDelta = i < 2 ? new Vector2(0f, thickness) : new Vector2(thickness, 0f);
            }

            if (_stormPromptGroup.gameObject.activeSelf != ready)
                _stormPromptGroup.gameObject.SetActive(ready);
            if (ready)
            {
                if (_stormDeviceVersion != TinkerTinker.UiKit.InputDeviceTracker.Version)
                {
                    _stormDeviceVersion = TinkerTinker.UiKit.InputDeviceTracker.Version;
                    _stormPromptText.text = TinkerTinker.UiKit.InputGlyphs.Plain("[△ / E]  解放  —  剣 嵐", TinkerTinker.UiKit.InputDeviceTracker.Device);
                }
                _stormPromptGroup.alpha = 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 12f);
                float s = 1f + 0.055f * Mathf.Sin(Time.unscaledTime * 10f);
                _stormPromptGroup.transform.localScale = new Vector3(s, s, 1f);
            }

            if (_stormFlashAge >= 0f)
            {
                _stormFlashAge += dt;
                const float FlashDur = 0.28f;
                if (_stormFlashAge >= FlashDur)
                {
                    _stormFlashAge = -1f;
                    _stormReleaseFlash.gameObject.SetActive(false);
                }
                else
                {
                    float a = (1f - _stormFlashAge / FlashDur) * 0.42f;
                    _stormReleaseFlash.color = new Color(1f, 0.86f, 0.42f, a);
                }
            }
        }

        void TickFlameFeeds(float dt)
        {
            if (_feeds == null) return;
            for (int i = 0; i < FeedPoolSize; i++)
            {
                ref var e = ref _feeds[i];
                if (!e.Active) continue;
                e.Age += dt;
                if (e.Age >= e.Duration)
                {
                    e.Active = false;
                    e.Label.gameObject.SetActive(false);
                    continue;
                }
                float t = e.Age / e.Duration;
                float slideX = t < 0.12f ? Mathf.Lerp(-24f, 0f, t / 0.12f) : 0f;
                float floatY = t * 14f;
                e.Rect.anchoredPosition = new Vector2(54f + slideX, e.BaseY + floatY);
                float scale = t < 0.14f ? Mathf.Lerp(e.Large ? 1.24f : 1.14f, 1.0f, t / 0.14f) : 1.0f;
                e.Rect.localScale = new Vector3(scale, scale, 1f);
                float alpha = t < 0.10f ? t / 0.10f : t > 0.70f ? (1f - t) / 0.30f : 1f;
                var c = e.BaseColor;
                c.a = e.BaseColor.a * Mathf.Clamp01(alpha);
                e.Label.color = c;
            }
        }

        void OnComboChanged(int count)
        {
            int tier = EmberFeverRules.TierOf(count * (_combo != null ? _combo.FeverHitsScale : 1)); // 熾火の冠：段は 2 倍に数える
            if (tier == _feverTier) return;
            bool upgraded = tier > _feverTier;
            _feverTier = tier;
            if (tier <= 0)
            {
                if (_feverText != null) _feverText.gameObject.SetActive(false);
                return;
            }
            EnsureUi();
            _feverText.text = EmberFeverRules.BadgeText(tier);
            _feverText.color = EmberFeverRules.ColorOf(tier);
            _feverText.gameObject.SetActive(true);
            if (_feverLineImage != null) _feverLineImage.color = WithAlpha(EmberFeverRules.ColorOf(tier), 0.55f);
            if (upgraded)
            {
                // 札が出た時（0→昂揚）も段が上がった時も、大きく弾んでから落ち着く（12-06 ユーザー「各段階と熾火表示時はスケールアップさせてポップしたい」）。
                _feverPopAge = 0f;
                StartSeal(tier);
            }
        }

        void EnsureUi()
        {
            if (_canvas != null) return;
            var go = new GameObject("DamagePopupCanvas");
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 150;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = go.GetComponent<RectTransform>();

            _pool = new Entry[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var item = new GameObject($"Dmg_{i}");
                item.transform.SetParent(go.transform, false);
                var rt = item.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(220f, 70f);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                var txt = item.AddComponent<Text>();
                txt.font = UiTheme.Number;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;
                var outline = item.AddComponent<Outline>();
                outline.effectColor = new Color(0.03f, 0.04f, 0.06f, 0.92f);
                outline.effectDistance = new Vector2(2f, -2f);
                item.SetActive(false);
                _pool[i] = new Entry { Label = txt, Rect = rt };
            }

            // K.O. マイルストーン（画面上部・通知と被らない高さ）
            var koRoot = new GameObject("KoMilestone");
            koRoot.transform.SetParent(go.transform, false);
            var koRt = koRoot.AddComponent<RectTransform>();
            koRt.anchorMin = koRt.anchorMax = new Vector2(0.5f, 1f);
            koRt.anchoredPosition = new Vector2(0f, -155f);
            koRt.sizeDelta = new Vector2(520f, 110f);
            _koGroup = koRoot.AddComponent<CanvasGroup>();
            _koGroup.alpha = 0f;
            _koGroup.blocksRaycasts = false;
            _koGroup.interactable = false;

            var numGo = new GameObject("KoNumber");
            numGo.transform.SetParent(koRoot.transform, false);
            var numRt = numGo.AddComponent<RectTransform>();
            numRt.anchorMin = numRt.anchorMax = new Vector2(0.5f, 0.5f);
            numRt.anchoredPosition = new Vector2(0f, 12f);
            numRt.sizeDelta = new Vector2(520f, 76f);
            _koNum = numGo.AddComponent<Text>();
            _koNum.font = UiTheme.Number;
            _koNum.fontSize = 58;
            _koNum.fontStyle = FontStyle.Bold;
            _koNum.alignment = TextAnchor.MiddleCenter;
            _koNum.color = new Color(1f, 0.84f, 0.38f, 1f);
            _koNum.raycastTarget = false;
            var koOut = numGo.AddComponent<Outline>();
            koOut.effectColor = new Color(0.05f, 0.03f, 0.02f, 0.95f);
            koOut.effectDistance = new Vector2(2.5f, -2.5f);

            var subGo = new GameObject("KoSub");
            subGo.transform.SetParent(koRoot.transform, false);
            var subRt = subGo.AddComponent<RectTransform>();
            subRt.anchorMin = subRt.anchorMax = new Vector2(0.5f, 0.5f);
            subRt.anchoredPosition = new Vector2(0f, -32f);
            subRt.sizeDelta = new Vector2(520f, 34f);
            _koSub = subGo.AddComponent<Text>();
            _koSub.font = UiTheme.Display;
            _koSub.fontSize = 19;
            _koSub.alignment = TextAnchor.MiddleCenter;
            _koSub.color = new Color(0.95f, 0.96f, 0.98f, 0.9f);
            _koSub.raycastTarget = false;
            koRoot.SetActive(false);

            // 熾火フィーバーバッジ（画面右・コンボ表示の直下）
            var fvGo = new GameObject("EmberFeverBadge");
            fvGo.transform.SetParent(go.transform, false);
            var fvRt = fvGo.AddComponent<RectTransform>();
            fvRt.anchorMin = fvRt.anchorMax = new Vector2(1f, 0.5f);
            fvRt.pivot = new Vector2(1f, 0.5f);
            fvRt.anchoredPosition = new Vector2(-46f, -54f);
            fvRt.sizeDelta = new Vector2(360f, 44f);
            _feverText = fvGo.AddComponent<Text>();
            _feverText.font = UiTheme.SerifBold;
            _feverText.fontSize = 24;
            _feverText.alignment = TextAnchor.MiddleRight;
            _feverText.raycastTarget = false;
            // 黒い縁取り → その外側に段の色の滲み（3px の Outline を明滅）。後から付けた Outline が前の縁取りごと写すので、
            // 色は黒縁の外にだけ出る。濃くすると字が二重に見えて読めなくなった（12-06 撮影）ので薄く。
            var fvOut = fvGo.AddComponent<Outline>();
            fvOut.effectColor = new Color(0.03f, 0.02f, 0.02f, 0.92f);
            fvOut.effectDistance = new Vector2(2f, -2f);
            _feverGlow = fvGo.AddComponent<Outline>();
            _feverGlow.effectDistance = new Vector2(3f, -3f);
            _feverGlow.effectColor = Color.clear;

            // 札の下の細い線と、その上を滑る光。札（fvGo）の子なので、札と一緒に弾む・消える。
            var lineGo = new GameObject("Line");
            lineGo.transform.SetParent(fvGo.transform, false);
            _feverLine = lineGo.AddComponent<RectTransform>();
            _feverLine.anchorMin = _feverLine.anchorMax = new Vector2(1f, 0f);
            _feverLine.pivot = new Vector2(1f, 0.5f);
            _feverLine.anchoredPosition = new Vector2(0f, 2f);
            _feverLine.sizeDelta = new Vector2(FeverLineWidth, 2f);
            _feverLineImage = lineGo.AddComponent<Image>();
            _feverLineImage.raycastTarget = false;
            var glintGo = new GameObject("Glint");
            glintGo.transform.SetParent(lineGo.transform, false);
            _feverGlint = glintGo.AddComponent<RectTransform>();
            _feverGlint.anchorMin = _feverGlint.anchorMax = new Vector2(1f, 0.5f);
            _feverGlint.pivot = new Vector2(0.5f, 0.5f);
            _feverGlint.sizeDelta = new Vector2(56f, 4f);
            _feverGlintImage = glintGo.AddComponent<Image>();
            _feverGlintImage.raycastTarget = false;
            fvGo.SetActive(false);
        }

        // ---- 熾火の札の動き（12-06 ユーザー「燃えている感じじゃなくても動きが欲しい」）----
        const float FeverLineWidth = 250f;   // 札の下の線の長さ（字の幅くらい）
        const float FeverPopScale = 0.6f;    // 【ポップの膨らみ】出た瞬間 1.6 倍
        const float FeverPopDamp = 7f;       // 【ポップの収まり】大きいほど早く落ち着く（0.5 秒でほぼ 1 倍）
        const float FeverPopWobble = 17f;    // 【ポップの揺れ】一度縮んでから戻る弾み（rad/秒）
        const float FeverPopSeconds = 0.7f;

        /// <summary>段ごとの息づきの速さ（Hz）。段が上がるほど速く、強く脈打つ。</summary>
        static float FeverBeatHz(int tier) => tier >= 3 ? 2.6f : tier == 2 ? 1.8f : 1.2f;

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        /// <summary>
        /// 札の毎フレームの動き：
        ///  ①ポップ：出た瞬間 1.6 倍 → 減衰する揺れで一度小さくなってから 1 倍へ（ばねの弾み）。最初の 0.12 秒は字が白く光る。
        ///  ②息づき：段の速さで 1±3%（極限は 5%）の拡大縮小と、後ろの色の滲みの明滅。
        ///  ③光の滑り：下の線の上を、光が右から左へ流れ続ける（段が上がるほど速い）。
        /// </summary>
        void TickFeverBadge(float dt)
        {
            if (_feverText == null || !_feverText.gameObject.activeSelf) return;
            _feverClock += dt;
            int tier = Mathf.Max(1, _feverTier);
            Color baseColor = EmberFeverRules.ColorOf(tier);

            float beat = 0.5f + 0.5f * Mathf.Sin(_feverClock * FeverBeatHz(tier) * Mathf.PI * 2f); // 0..1
            float breathe = 1f + (tier >= 3 ? 0.05f : 0.03f) * (beat - 0.5f) * 2f;

            float pop = 0f, flash = 0f;
            if (_feverPopAge >= 0f)
            {
                _feverPopAge += dt;
                float t = _feverPopAge;
                pop = FeverPopScale * Mathf.Exp(-FeverPopDamp * t) * Mathf.Cos(FeverPopWobble * t);
                flash = Mathf.Clamp01(1f - t / 0.12f);
                if (t >= FeverPopSeconds) _feverPopAge = -1f;
            }
            float s = breathe + pop;
            _feverText.rectTransform.localScale = new Vector3(s, s, 1f);
            _feverText.color = Color.Lerp(baseColor, Color.white, flash);
            if (_feverGlow != null) _feverGlow.effectColor = WithAlpha(baseColor, 0.06f + 0.16f * beat + 0.3f * flash);

            if (_feverGlint != null)
            {
                // 1 周 = 線の端から端＋光の幅。段 1 で 1.4 秒、段 3 で 0.7 秒。
                float period = tier >= 3 ? 0.7f : tier == 2 ? 1.0f : 1.4f;
                float u = Mathf.Repeat(_feverClock / period, 1f);
                _feverGlint.anchoredPosition = new Vector2(Mathf.Lerp(28f, -FeverLineWidth - 28f, u), 0f);
                float edge = Mathf.Min(u, 1f - u) * 6f; // 端で消える
                _feverGlintImage.color = WithAlpha(Color.Lerp(baseColor, Color.white, 0.6f), Mathf.Clamp01(edge));
            }
        }

        void StartSeal(int tier)
        {
            if (_sealCanvas == null)
            {
                var go = new GameObject("EmberFeverSealCanvas");
                _sealCanvas = go.AddComponent<Canvas>();
                _sealCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _sealCanvas.sortingOrder = 4; // HUD（5）の大きな連撃の数の後ろ
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                // 光の筋：連撃の数の高さを横切る細い金の帯（右寄せ、右から左へ伸びる）。
                _streak = UiTheme.NewImage(go.transform, "Streak", null, Color.clear);
                var srt = _streak.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
                srt.pivot = new Vector2(1f, 0.5f);
                srt.anchoredPosition = new Vector2(20f, -118f);
                srt.sizeDelta = new Vector2(640f, 6f);
                _streak.raycastTarget = false;

                // 判の字：明朝の太字を大きく、塗りは薄く縁は濃く（判の朱肉のように縁が立つ）。
                var sgo = new GameObject("Seal");
                sgo.transform.SetParent(go.transform, false);
                var rt = sgo.AddComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f); // 右端を画面の内側に揃える（0.85 だと「昂揚」の 2 文字目が画面の外へ切れた 12-06）
                rt.anchoredPosition = new Vector2(-28f, -110f);
                rt.sizeDelta = new Vector2(420f, 190f);
                _seal = sgo.AddComponent<Text>();
                _seal.font = UiTheme.SerifBold;
                _seal.fontSize = 150;
                _seal.alignment = TextAnchor.MiddleRight;
                _seal.horizontalOverflow = HorizontalWrapMode.Overflow;
                _seal.verticalOverflow = VerticalWrapMode.Overflow;
                _seal.raycastTarget = false;
                var ol = sgo.AddComponent<Outline>();
                ol.effectDistance = new Vector2(2f, -2f);
            }
            var c = EmberFeverRules.ColorOf(tier);
            _seal.text = EmberFeverRules.SealText(tier);
            _seal.color = new Color(c.r, c.g, c.b, 0.22f);
            _seal.GetComponent<Outline>().effectColor = new Color(c.r, c.g, c.b, 0.75f);
            _sealAge = 0f;
            _sealCanvas.gameObject.SetActive(true);
            TickSeal(0f);
        }

        /// <summary>判の動き（実時間）：押し込み → 留まる → 少し膨らみながら薄れる。筋は 0.08 秒遅れて走り 0.5 秒で消える。</summary>
        void TickSeal(float dt)
        {
            if (_sealAge < 0f || _seal == null) return;
            _sealAge += dt;
            float t = _sealAge;
            if (t >= SealSeconds)
            {
                _sealAge = -1f;
                _sealCanvas.gameObject.SetActive(false);
                return;
            }
            float alpha, scale;
            if (t < SealStampSeconds) { float k = t / SealStampSeconds; alpha = k; scale = Mathf.Lerp(2.2f, 1f, 1f - (1f - k) * (1f - k)); }
            else if (t < SealSeconds * 0.7f) { alpha = 1f; scale = 1f; }
            else { float k = (t - SealSeconds * 0.7f) / (SealSeconds * 0.3f); alpha = 1f - k; scale = 1f + 0.05f * k; }
            var col = _seal.color; col.a = 0.22f * alpha; _seal.color = col;
            var ol = _seal.GetComponent<Outline>(); var oc = ol.effectColor; oc.a = 0.75f * alpha; ol.effectColor = oc;
            _seal.rectTransform.localScale = new Vector3(scale, scale, 1f);

            float st = t - 0.08f; // 筋
            if (st > 0f && st < 0.5f)
            {
                float k = st / 0.5f;
                float grow = Mathf.Clamp01(k / 0.6f);
                _streak.rectTransform.localScale = new Vector3(Mathf.Lerp(0.1f, 1f, 1f - (1f - grow) * (1f - grow)), 1f, 1f);
                _streak.color = new Color(1f, 0.86f, 0.55f, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
            }
            else _streak.color = Color.clear;
        }

        void OnHit(HitInfo hit)
        {
            if (hit.Damage < 0.5f) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 vp = cam.WorldToViewportPoint(hit.Point + Vector3.up * 0.45f);
            if (vp.z <= 0.1f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) return;

            EnsureUi();
            var kind = DamagePopupStyle.ResolveKind(hit);
            ref var e = ref _pool[_cursor];
            _cursor = (_cursor + 1) % PoolSize;

            e.Active = true;
            e.WorldPos = hit.Point + Vector3.up * (kind == DamagePopupKind.Deathblow ? 0.9f : 0.45f);
            float jx = (float)(_rng.NextDouble() * 2.0 - 1.0) * 34f;
            float jy = (float)(_rng.NextDouble() * 2.0 - 1.0) * 16f;
            e.Offset = new Vector2(jx, jy);
            e.Velocity = new Vector2(jx * 0.65f, kind == DamagePopupKind.Deathblow ? 115f : 82f);
            e.Age = 0f;
            e.Duration = DamagePopupStyle.DurationOf(kind);
            e.PeakScale = DamagePopupStyle.PeakScaleOf(kind);
            e.BaseColor = DamagePopupStyle.ColorOf(kind);

            float shown = hit.Damage;
            bool critical = false;
            if (_musou)
                shown = TinkerTinker.Grunt.MusouRunRules.PopupDamage(shown, (float)_rng.NextDouble(),
                    (float)_rng.NextDouble(), out critical);

            bool awakened = _musou && _encounter != null && _encounter.Awakening.Active;
            if (awakened) e.BaseColor = TinkerTinker.UiKit.UiStyle.Amber;
            else if (critical) e.BaseColor = TinkerTinker.UiKit.UiStyle.Pale;
            if (critical || awakened) e.PeakScale *= 1.18f;
            e.Label.font = UiTheme.Number;
            e.Label.text = DamagePopupStyle.Format(shown, kind);
            e.Label.fontSize = DamagePopupStyle.FontSizeOf(kind) + (critical || awakened ? 12 : 0);
            e.Label.color = e.BaseColor;
            e.Label.gameObject.SetActive(true);
            PositionEntry(ref e, cam);
        }

        void ShowKoMilestone(int milestone)
        {
            EnsureUi();
            _koNum.text = $"{milestone} K.O.";
            _koSub.text = milestone >= 200 ? "UNSTOPPABLE EMBER" : milestone >= 100 ? "BATTLEFIELD DOMINATED" : "EMBER RISING";
            _koAge = 0f;
            _koGroup.gameObject.SetActive(true);
            _koGroup.alpha = 0f;
        }

        void PositionEntry(ref Entry e, Camera cam)
        {
            Vector3 vp = cam.WorldToViewportPoint(e.WorldPos);
            if (vp.z <= 0.05f)
            {
                e.Label.gameObject.SetActive(false);
                e.Active = false;
                return;
            }
            Vector2 size = _canvasRect.sizeDelta;
            e.Rect.anchoredPosition = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y) + e.Offset;
        }

        public void Tick()
        {
            if (_canvas == null) return;
            float dt = Time.unscaledDeltaTime;
            var cam = Camera.main;

            if (cam != null)
            {
                for (int i = 0; i < PoolSize; i++)
                {
                    ref var e = ref _pool[i];
                    if (!e.Active) continue;
                    e.Age += dt;
                    if (e.Age >= e.Duration)
                    {
                        e.Active = false;
                        e.Label.gameObject.SetActive(false);
                        continue;
                    }
                    float t = e.Age / e.Duration;
                    // 上方向へ減速しながら浮かぶ
                    e.Offset += e.Velocity * dt;
                    e.Velocity *= Mathf.Exp(-3.4f * dt);

                    // 最初の 18% で跳ね上がり、その後 1.0 へ落ち着く
                    float scale = t < 0.18f
                        ? Mathf.Lerp(0.65f, e.PeakScale, t / 0.18f)
                        : Mathf.Lerp(e.PeakScale, 1.0f, Mathf.Clamp01((t - 0.18f) / 0.25f));
                    e.Rect.localScale = Vector3.one * scale;

                    // 後半 35% で滑らかにフェードアウト
                    float alpha = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
                    var c = e.BaseColor;
                    c.a = e.BaseColor.a * Mathf.Clamp01(alpha);
                    e.Label.color = c;
                    PositionEntry(ref e, cam);
                }
            }

            if (_koAge >= 0f)
            {
                _koAge += dt;
                if (_koAge >= KoDuration)
                {
                    _koAge = -1f;
                    _koGroup.gameObject.SetActive(false);
                }
                else
                {
                    float t = _koAge / KoDuration;
                    float alpha = t < 0.12f ? t / 0.12f : t > 0.72f ? (1f - t) / 0.28f : 1f;
                    _koGroup.alpha = Mathf.Clamp01(alpha);
                    float s = t < 0.14f ? Mathf.Lerp(1.35f, 1.0f, t / 0.14f) : 1.0f;
                    _koGroup.transform.localScale = Vector3.one * s;
                }
            }

            TickSeal(dt);
            TickFeverBadge(dt);
            TickFlameFeeds(dt);
            TickStormUi(dt);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            if (_canvas != null) UnityEngine.Object.Destroy(_canvas.gameObject);
            if (_sealCanvas != null) UnityEngine.Object.Destroy(_sealCanvas.gameObject);
        }
    }
}

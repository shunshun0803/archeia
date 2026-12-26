using System;
using System.Collections.Generic;
using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using TinkerTinker.Travel;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章「嵐の海上要塞」の仕掛けの Presenter（PlayerControllerScope が FortressConfig のあるシーンでだけ登録）。
    /// 決まり（嵐の目・的の選び方・充電・電線・昇降機・大砲）は StormLogic.cs の純粋ロジック、ここはシーンとプレイヤーへの橋渡し。
    ///
    /// 【流れ】嵐の目が地図の上を回る → 目の近くで落雷を予約（1 秒前に地面へ予告の円）→ 命中（避雷針は 40 秒充電・それ以外は周り 2.2m に 18 ダメージ）
    ///   → 充電中の塔が南門・昇降機・大砲・電線を動かす。操作の案内は GameFlowPresenter が <see cref="IFortressInteractor.Interact"/> を呼んで出す。
    /// 【ファイル分け】本体（嵐）＝このファイル、電線の滑空＝FortressPresenter.Cable.cs、操作・昇降機・大砲・通路・見晴らし＝FortressPresenter.Interact.cs。
    /// </summary>
    public sealed partial class FortressPresenter : IStartable, ITickable, IDisposable, IFortressInteractor
    {
        readonly FortressConfig _cfg;
        readonly IPlayerView _player;
        readonly PlayerModel _model;
        readonly ProgressModel _progress;
        readonly CombatEventHub _events;
        readonly IGameFlowView _view;
        readonly ISoundPlayer _sound;
        readonly TinkerTinker.Story.StageConfig _stage;
        readonly FortressInteractions _hub;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;
        readonly TinkerTinker.Story.StoryModel _story;

        readonly System.Random _rng = new System.Random(5151);
        readonly List<Vector3> _rodTops = new List<Vector3>();
        readonly List<Vector3> _metals = new List<Vector3>();
        readonly List<Vector3> _safeSpots = new List<Vector3>();
        readonly List<BladeHitCandidate> _hits = new List<BladeHitCandidate>();
        FortressFx _fx;
        StormEyeVisual _eye;
        LayerMask _hurtMask, _coverMask;
        float _nextStrike;
        float _eyeFlash;
        Vector2 _eyePos;

        public FortressPresenter(FortressConfig cfg, IPlayerView player, PlayerModel model, ProgressModel progress, CombatEventHub events,
                                 IGameFlowView view, ISoundPlayer sound, TinkerTinker.Story.StageConfig stage, FortressInteractions hub,
                                 TinkerTinker.Grunt.EncounterModel encounter, TinkerTinker.Story.StoryModel story)
        {
            _encounter = encounter; _story = story;
            _cfg = cfg; _player = player; _model = model; _progress = progress; _events = events; _view = view;
            _sound = sound; _stage = stage; _hub = hub;
        }

        string Region => _stage != null && _stage.Stage != null ? _stage.Stage.RegionId : "ch5";
        string Key(string name) => FortressPower.Key(Region, name);

        /// <summary>デバッグ・確認用：嵐の目の今の位置と、落雷の数。</summary>
        public Vector2 EyePosition => _eyePos;
        public int StrikeCount { get; private set; }
        public int PlayerStrikeCount { get; private set; }
        /// <summary>デバッグ：落雷を止める（確認の間だけ）。</summary>
        public bool PauseStrikes;
        /// <summary>デバッグ：嵐の目を固定する位置（null なら通常の軌道）。</summary>
        public Vector2? EyeOverride;

        public void Start()
        {
            _hurtMask = LayerMask.GetMask("Hurtbox");
            _coverMask = LayerMask.GetMask("Default", "Environment");
            foreach (var r in _cfg.Rods) if (r != null) _rodTops.Add(r.Top);
            if (_cfg.MetalPoints != null) foreach (var m in _cfg.MetalPoints) if (m != null) _metals.Add(m.position);
            if (_cfg.SafeSpots != null) foreach (var t in _cfg.SafeSpots) if (t != null) _safeSpots.Add(t.position);

            var go = _cfg.gameObject;
            _fx = go.AddComponent<FortressFx>();
            _fx.Init(_cfg.SparkMaterial, _cfg.EyeCloudMaterial);
            if (_cfg.EyeCloudMaterial != null)
            {
                var eyeGo = new GameObject("StormEye");
                eyeGo.transform.SetParent(go.transform, false);
                _eye = eyeGo.AddComponent<StormEyeVisual>();
                _eye.Init(_cfg.EyeCloudMaterial);
            }
            InitWarnings();
            RestoreSaved();
            _hub.Interactor = this;
            _hub.RevealWholeMap = _progress.IsSwitchOn(Key(FortressPower.KeyVista));
            _nextStrike = Time.time + 6f;
            StartBossHooks();
        }

        public void Dispose()
        {
            if (_hub != null && ReferenceEquals(_hub.Interactor, this)) _hub.Interactor = null;
            _view?.SetObjectiveLine(null);
            if (_hub != null) { _hub.HasObjectivePoint = false; _hub.StormActive = false; _hub.RevealWholeMap = false; _hub.StrikeLanded = null; }
            DisposeBossHooks();
        }

        public void Tick()
        {
            float now = Time.time;
            TickEye(now);
            TickStrikes(now);
            TickRods(now);
            TickCableRide(Time.deltaTime);
            TickLift();
            TickVista();
            TickMusouFortress();
            TickObjective();
            if (_eye != null)
            {
                _eyeFlash = Mathf.MoveTowards(_eyeFlash, _cfg.Lightning != null ? _cfg.Lightning.CurrentFlash : 0f, Time.unscaledDeltaTime * 6f);
                _eye.Flash(Mathf.Max(_eyeFlash, _flashHold));
                _flashHold = Mathf.MoveTowards(_flashHold, 0f, Time.unscaledDeltaTime * 3f);
            }
        }

        float _flashHold;

        // ================================================================ 嵐の目

        void TickEye(float now)
        {
            Vector2 orbit = StormEyeModel.EyePosition(now, _cfg.MapCenter);
            Vector2 eye = orbit;
            // 呼び針が立っている間は、嵐の目がそちらへ寄る（一番強く引いている針へ）。
            FortressLureSpot pull = null; float best = 0f;
            foreach (var l in _cfg.Lures)
            {
                if (l == null) continue;
                float p = l.EyePull;
                if (p > best) { best = p; pull = l; }
            }
            if (pull != null) eye = Vector2.Lerp(orbit, new Vector2(pull.Position.x, pull.Position.z), best);
            // 最後のボス（サメ）が嵐の形態に入ると、嵐の目は祭壇へ寄って居座る（SharkPresenter が重みを上げる）。
            if (_hub.StormLockWeight > 0f) eye = StormLockModel.Blend(eye, _hub.StormLockCenter, _hub.StormLockWeight);
            if (EyeOverride.HasValue) eye = EyeOverride.Value;
            _eyePos = eye;
            if (_hub.StormClear) { TickStormCleared(); return; } // ボスを倒した：嵐は晴れる
            if (_clearedApplied) ResumeStorm();
            _hub.StormActive = true;
            _hub.StormPosition = new Vector3(eye.x, 0f, eye.y);
            if (_eye != null) _eye.SetEye(eye);
            // 雨：目の近くのカメラほど激しく（0.5〜1）。
            var cam = Camera.main;
            if (_cfg.Rain != null && cam != null)
                _cfg.Rain.Intensity = Mathf.Lerp(0.5f, 1f, StormEyeModel.Intensity(eye, cam.transform.position));
        }

        void TickRods(float now)
        {
            // 電線はいつでも使える（2026-11-27：充電を要らなくした）＝いつも光らせておく。
            foreach (var c in _cfg.Cables)
                if (c != null) c.SetPowered(true);
        }

        /// <summary>電線はいつでも滑れる（以前は避雷針の充電が要った。ギミックを減らすため 2026-11-27 に撤廃）。</summary>
        public bool CableUsable(FortressCable c) => true;

        // ================================================================ 落雷

        struct Strike
        {
            public StrikeKind Kind;
            public int Index;
            public Vector3 Point;     // 命中の位置（ダメージの中心）
            public Vector3 Ground;    // 予告の円の位置
            public float Radius;      // 予告の円の半径
            public float Start;
            public int Warning;       // 予告の円の番号
            public bool Called;       // プレイヤーが雷を呼んだ（FortressCallRod）。ダメージなし・仕掛けが動く
            public int CallIndex;     // Called の時の CallRods の番号
        }

        readonly List<Strike> _strikes = new List<Strike>();

        void TickStrikes(float now)
        {
            // 命中の処理（予告から 1 秒）。
            for (int i = _strikes.Count - 1; i >= 0; i--)
            {
                var s = _strikes[i];
                float t = (now - s.Start) / StrikeSchedule.WarningSeconds;
                UpdateWarning(s.Warning, Mathf.Clamp01(t), s.Ground, s.Radius);
                if (t < 1f) continue;
                _strikes.RemoveAt(i);
                ReleaseWarning(s.Warning);
                Hit(s);
            }

            TickCalledStrikes(now);
            if (PauseStrikes || _hub.StormClear || now < _nextStrike) return;
            if (_strikes.Count >= StrikeSchedule.MaxAlive) { _nextStrike = now + 0.4f; return; }
            if (!TrySchedule(now)) _nextStrike = now + 0.5f;
        }

        /// <summary>落雷を 1 本予約する。予約できたら true（次の間隔は的の位置の目からの距離で決まる）。</summary>
        bool TrySchedule(float now)
        {
            Vector3 feet = _player.CharacterPosition;
            // 灯火台・ボスの門の前では、雨ざらしでもプレイヤーは狙わない（立っているだけで削られ続けないように）。
            bool exposed = IsExposed(feet) && !StrikeTargeting.InSafeSpot(feet, _safeSpots);
            var lure = ActiveLure();
            var t = StrikeTargeting.Choose(_eyePos, _rodTops, _metals, feet, exposed, lure != null,
                                           lure != null ? lure.TipPosition : Vector3.zero, _rng);
            // 水中の形態：島（高い所）にいるプレイヤーは雷に余分に狙われる。
            if (!t.IsNone && t.Kind != StrikeKind.Player && _hub.ElevatedPlayerStrike > 0f && exposed
                && StormEyeModel.InZone(_eyePos, feet) && _rng.NextDouble() < _hub.ElevatedPlayerStrike)
                t = new StrikeTarget(StrikeKind.Player, 0, feet);
            if (t.IsNone) return false;

            var s = new Strike { Kind = t.Kind, Index = t.Index, Start = now, Radius = StrikeSchedule.PlayerRadius + 0.6f };
            switch (t.Kind)
            {
                case StrikeKind.Rod:
                {
                    s.Point = t.Position;
                    s.Ground = GroundBelow(new Vector3(t.Position.x, t.Position.y, t.Position.z), t.Position.y);
                    s.Radius = 3f;
                    break;
                }
                case StrikeKind.Metal:
                    s.Point = t.Position;
                    s.Ground = GroundBelow(t.Position, t.Position.y);
                    break;
                case StrikeKind.Player:
                    s.Ground = new Vector3(feet.x, feet.y, feet.z);
                    s.Point = s.Ground + Vector3.up * 0.8f;
                    break;
                case StrikeKind.Lure:
                    s.Point = lure.Position + Vector3.up * 0.5f;
                    s.Ground = lure.Position;
                    s.Radius = StrikeSchedule.LureRadiusHit + 0.5f;
                    break;
                default:
                {
                    if (!RaycastGround(new Vector3(t.Position.x, 150f, t.Position.z), out var g)) return false; // 海への落雷は数えない
                    s.Point = g + Vector3.up * 0.3f;
                    s.Ground = g;
                    break;
                }
            }
            s.Warning = AcquireWarning();
            if (s.Warning < 0) return false;
            _strikes.Add(s);
            float dist = Vector2.Distance(_eyePos, new Vector2(s.Ground.x, s.Ground.z));
            _nextStrike = now + StormEyeModel.NextInterval(Mathf.Min(dist, StormEyeModel.ZoneRadius), (float)_rng.NextDouble());
            // 予告の音は鳴らさない（円の描画だけで 1 秒前に分かる）。
            return true;
        }

        FortressLureSpot ActiveLure()
        {
            foreach (var l in _cfg.Lures) if (l != null && l.IsActive) return l;
            return null;
        }

        /// <summary>プレイヤーが雨ざらしか（頭の真上に屋根・天井が無い）。暗渠の中・建物の下は false＝雷に狙われない。</summary>
        public bool IsExposed(Vector3 feet)
        {
            return !Physics.Raycast(feet + Vector3.up * 1.8f, Vector3.up, 40f, _coverMask, QueryTriggerInteraction.Ignore);
        }

        bool RaycastGround(Vector3 from, out Vector3 point)
        {
            if (Physics.Raycast(from, Vector3.down, out var hit, 260f, _coverMask, QueryTriggerInteraction.Ignore)) { point = hit.point; return true; }
            point = default;
            return false;
        }

        Vector3 GroundBelow(Vector3 p, float fromY)
        {
            return RaycastGround(new Vector3(p.x, Mathf.Max(fromY, 1f) + 1f, p.z), out var g) ? g : new Vector3(p.x, 0f, p.z);
        }

        void Hit(Strike s)
        {
            StrikeCount++;
            if (s.Kind == StrikeKind.Player) PlayerStrikeCount++;
            Vector3 top = s.Point + new Vector3((float)_rng.NextDouble() - 0.5f, 0f, (float)_rng.NextDouble() - 0.5f) * 14f + Vector3.up * 110f;
            _cfg.Bolts?.Strike(top, s.Point, 7f, 0.55f, 0.35f, new Color(0.75f, 0.85f, 1f) * 3.2f);
            _cfg.Bolts?.Strike(top, s.Point, 4f, 0.25f, 0.28f, new Color(1f, 1f, 1f) * 4f);
            var cam = Camera.main;
            float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, s.Point) / 160f) : 0.5f;
            _cfg.Lightning?.TriggerFlash(Mathf.Lerp(0.35f, 1f, near), true);
            _flashHold = Mathf.Max(_flashHold, 0.8f);
            _fx.Sparks(s.Point, new Color(0.7f, 0.85f, 1f, 1f) * 2.2f, 36, 14f, 0.22f, 0.7f);
            _sound.Play(SoundId.CrabElectric, s.Point, Mathf.Lerp(0.5f, 1f, near));

            _hub.StrikeLanded?.Invoke(s.Ground.sqrMagnitude > 1e-4f ? s.Ground : s.Point); // 帯電した雷槍兵への連鎖（群れの Presenter が見る）
            switch (s.Kind)
            {
                case StrikeKind.Rod:
                    if (s.Called) OnCallStruck(s.CallIndex); // 呼んだ雷：ダメージなしで仕掛けが動く
                    else OnRodStruck(s.Index);
                    break;
                case StrikeKind.Lure:
                    Damage(s.Point, StrikeSchedule.LureRadiusHit);
                    OnLureStruck(s);
                    break;
                default:
                    Damage(s.Point, StrikeSchedule.PlayerRadius);
                    _fx.Smoke(s.Ground, 3, 1.4f, 2f);
                    break;
            }
        }

        /// <summary>雷が落ちた所の周りの全員（プレイヤーも雑魚も）に感電のダメージ。回避の無敵ですり抜けられる。</summary>
        void Damage(Vector3 center, float radius)
        {
            _hits.Clear();
            AreaBlast.Query(center, radius, _hurtMask, null, _hits);
            foreach (var c in _hits)
            {
                Vector3 dir = c.Point - center; dir.y = 0f;
                var hit = new HitInfo
                {
                    Damage = StrikeSchedule.PlayerDamage,
                    Point = c.Point,
                    Direction = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward,
                    AttackerPosition = center,
                    AttackStep = 0,
                    Launch = true,
                    Shape = HitShape.Shock,
                };
                c.Target.ReceiveHit(hit);
            }
        }

        /// <summary>
        /// 嵐の雷が避雷針の塔に落ちた。2026-11-27 から仕掛けは動かさない（動かすのは「雷を呼ぶ避雷針」だけ）。
        /// 塔は見た目の充電と、サメ戦（祭壇の避雷針の痺れ）のための物として残している。
        /// </summary>
        void OnRodStruck(int index)
        {
            var rod = _cfg.Rods[index];
            rod.Strike();
            _hub.RodStruck?.Invoke(rod.Id, rod.Top); // サメが近くにいれば痺れる
            _fx.Sparks(rod.Top, new Color(0.4f, 1f, 2f) * 2f, 40, 9f, 0.18f, 1f);
        }

        void OnLureStruck(Strike s)
        {
            _hub.LureStruck?.Invoke(s.Ground); // サメの近くに立てた呼び針でも痺れる（祭壇の呼び針だけ。フィールドの呼び針は廃止）
        }

        /// <summary>壊れる物・門を開けて保存し、知らせとカメラのカットを出す。</summary>
        void OpenBarrier(FortressBarrier b, string keyName, string notice)
        {
            if (b == null || b.IsOpen) return;
            b.Open(false);
            _progress.SetSwitch(Key(keyName), true);
            _events.PublishGameCue(GameCue.Sluice);
            if (!string.IsNullOrEmpty(notice)) _view.ShowNotice(notice, new Color(1f, 0.78f, 0.45f));
            _events.PublishShowcase(new ShowcaseShot(b.ShowcasePoint, b.ShowcaseRadius, 2.8f));
        }

        void RestoreSaved()
        {
            if (_cfg.KeepGate != null && _progress.IsSwitchOn(Key(FortressPower.KeyGate))) _cfg.KeepGate.Open(true);
            if (_cfg.HiddenWall != null && _progress.IsSwitchOn(Key(FortressPower.KeyWall))) _cfg.HiddenWall.Open(true);
            if (_cfg.VaultSeal != null && _progress.IsSwitchOn(Key(FortressPower.KeyVault))) _cfg.VaultSeal.Open(true);
            if (_cfg.PierGates != null && _progress.IsSwitchOn(Key(FortressPower.KeyPierGate)))
                foreach (var g in _cfg.PierGates) if (g != null) g.Open(true);
            if (_cfg.CallRods != null)
                foreach (var r in _cfg.CallRods)
                    if (r != null && _progress.IsSwitchOn(Key(CallKey(r.Id)))) r.MarkDone();
        }

        // ================================================================ 予告の円（GroundMarker）

        readonly List<Transform> _warnQuads = new List<Transform>();
        readonly List<MeshRenderer> _warnRenderers = new List<MeshRenderer>();
        readonly List<bool> _warnBusy = new List<bool>();
        MaterialPropertyBlock _warnMpb;
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void InitWarnings()
        {
            _warnMpb = new MaterialPropertyBlock();
            var root = new GameObject("StrikeWarnings").transform;
            root.SetParent(_cfg.transform, false);
            for (int i = 0; i < StrikeSchedule.MaxAlive + 2; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Warning";
                UnityEngine.Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = _cfg.WarningMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                q.SetActive(false);
                _warnQuads.Add(q.transform);
                _warnRenderers.Add(r);
                _warnBusy.Add(false);
            }
        }

        int AcquireWarning()
        {
            for (int i = 0; i < _warnBusy.Count; i++)
                if (!_warnBusy[i]) { _warnBusy[i] = true; _warnQuads[i].gameObject.SetActive(true); return i; }
            return -1;
        }

        void ReleaseWarning(int i)
        {
            if (i < 0) return;
            _warnBusy[i] = false;
            _warnQuads[i].gameObject.SetActive(false);
        }

        /// <summary>予告の円：縁の輪＋中が塗られていく（塗りが縁に届く＝落ちる）。青白い雷の色。</summary>
        void UpdateWarning(int i, float t, Vector3 ground, float radius)
        {
            if (i < 0) return;
            _warnQuads[i].position = ground + Vector3.up * 0.15f;
            _warnQuads[i].localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            var r = _warnRenderers[i];
            r.GetPropertyBlock(_warnMpb);
            _warnMpb.SetFloat(ProgressId, t);
            _warnMpb.SetFloat(AlphaId, 0.6f + 0.4f * Mathf.Sin(Time.time * 24f));
            _warnMpb.SetColor(ColorId, new Color(0.7f, 0.8f, 2.4f, 1f));
            r.SetPropertyBlock(_warnMpb);
        }
    }
}

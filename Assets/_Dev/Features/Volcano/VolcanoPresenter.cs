using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.Fortress;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using TinkerTinker.Travel;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 第 6 章「溶岩の火山炉」② の仕掛けの Presenter（PlayerControllerScope が VolcanoConfig のあるシーンでだけ登録）。
    /// 決まり（鼓動の高さ・祭壇の溜め・溶岩に触れた時の判定・案内）は VolcanoLogic.cs / VolcanoPools.cs の純粋ロジック、ここはシーンとプレイヤーへの橋渡し。
    ///
    /// 【ルールは 1 つ】各層の炉の火の祭壇で ↑ / G → 約 2 秒溜めると火が灯り、その層の溶岩が低いまま固定され、下への扉が開いたままになる（保存）。
    /// 灯すまでの溶岩だまりは 24 秒周期の「炉の鼓動」で上下し、満ちている間（約 11 秒）は低い道が沈む＝触れると 18 ダメージ＋直前の安全な場所へ戻される。
    ///
    /// 【案内の差し込み】操作の案内は第 5 章と同じ入れ物 FortressInteractions（全章 Singleton）の Interactor に自分を入れて GameFlowPresenter から呼んでもらう。
    ///   「今やること」の 1 行と道しるべの矢印も同じ入れ物の HasObjectivePoint を使う（第 5 章と第 6 章は同じシーンに同居しない）。
    /// 【溶岩の湖】網の外の溶岩の湖（水面 0）に落ちた時も同じ判定（ダメージ＋陸へ戻す）。深み（1.3m）より前に拾う。
    /// </summary>
    public sealed class VolcanoPresenter : IStartable, ITickable, IDisposable, IFortressInteractor
    {
        readonly VolcanoConfig _cfg;
        readonly IPlayerView _player;
        readonly PlayerModel _model;
        readonly ProgressModel _progress;
        readonly CombatEventHub _events;
        readonly IGameFlowView _view;
        readonly TinkerTinker.Audio.ISoundPlayer _sound;
        readonly TinkerTinker.Story.StageConfig _stage;
        readonly FortressInteractions _hub;
        readonly TinkerTinker.Story.StoryModel _story;
        readonly TinkerTinker.Tide.TideConfig _tide;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;
        readonly TinkerTinker.Grunt.GruntHordeConfig _crowd;

        static readonly int VisualPulseId = Shader.PropertyToID("_Pulse");
        MaterialPropertyBlock _lavaProperties;

        readonly LavaPulseModel _pulse = new LavaPulseModel();
        readonly CompositeDisposable _disposables = new CompositeDisposable();
        readonly List<BladeHitCandidate> _hits = new List<BladeHitCandidate>();
        float[] _poolHeight;
        double _clock;          // 章の始まりからのゲーム内秒数（鼓動の位相）
        double _invulnerableUntil;
        float _nextObjective;
        Vector3 _safe;
        bool _hasSafe;
        LayerMask _hurtMask, _groundMask;

        public VolcanoPresenter(VolcanoConfig cfg, IPlayerView player, PlayerModel model, ProgressModel progress, CombatEventHub events,
                                IGameFlowView view, TinkerTinker.Audio.ISoundPlayer sound, TinkerTinker.Story.StageConfig stage,
                                FortressInteractions hub, TinkerTinker.Story.StoryModel story, TinkerTinker.Tide.TideConfig tide,
                                TinkerTinker.Grunt.EncounterModel encounter = null, TinkerTinker.Grunt.GruntHordeConfig crowd = null)
        {
            _cfg = cfg; _player = player; _model = model; _progress = progress; _events = events; _view = view;
            _sound = sound; _stage = stage; _hub = hub; _story = story; _tide = tide; _encounter = encounter; _crowd = crowd;
        }

        /// <summary>デバッグ・確認用：祭壇の状態（層 1..3）と鼓動の時計。</summary>
        public LavaPulseModel Pulse => _pulse;
        public double Clock { get => _clock; set => _clock = value; }
        public int ContactCount { get; private set; }
        public float LastContactDamage { get; private set; }
        /// <summary>
        /// 溶岩のダメージの倍率。敵の攻撃は PlayerPresenter が EnemyDamageToPlayerScale(1.2) を掛けて受けるので、環境の溶岩は
        /// その逆数を掛けて「公称 18 ダメージ」がそのまま HP から引かれるようにする（溶岩は敵ではないので難度倍率の対象外）。
        /// </summary>
        public float DamageScale = 1f / TinkerTinker.Combat.DifficultyTuning.EnemyDamageToPlayerScale;

        public void Start()
        {
            _hurtMask = LayerMask.GetMask("Hurtbox");
            _groundMask = LayerMask.GetMask("Default", "Environment");
            _poolHeight = new float[_cfg.Pools.Length];
            // 保存から戻す：無双モードでは毎回全層閉じた状態から始め、エリア 1〜3 制圧で各層の扉を開く。
            bool musou = _crowd != null && _crowd.MusouEnabled;
            for (int layer = 1; layer <= VolcanoTuning.LayerCount; layer++)
            {
                bool cleared = !musou && _progress.IsSwitchOn(Key(layer));
                _pulse.Altar(layer).Restore(cleared);
                int idx = layer - 1;
                if (cleared && idx < _cfg.Doors.Length && _cfg.Doors[idx] != null) _cfg.Doors[idx].Open(instant: true);
            }
            for (int i = 0; i < _cfg.Altars.Length; i++)
            {
                var altar = _cfg.Altars[i];
                if (altar == null) continue;
                bool lit = _pulse.Altar(altar.Layer).IsLit;
                altar.SetState(lit, lit ? 1f : 0f);
            }
            // 通常モードは拠点制圧、無双モードはエリア制圧で自動でその層の下層門を開く。
            if (_encounter != null)
            {
                if (musou)
                {
                    _encounter.MusouAreaVersion
                        .Subscribe(_ =>
                        {
                            int maxLayer = Math.Min(VolcanoTuning.LayerCount, _encounter.MusouArea.Cleared);
                            for (int layer = 1; layer <= maxLayer; layer++)
                                OnLayerCleared(layer);
                        })
                        .AddTo(_disposables);
                }
                else
                {
                    _encounter.BaseEvents
                        .Where(e => e.Kind == TinkerTinker.Grunt.BaseCampEventKind.Captured)
                        .Subscribe(e => OnLayerCleared(e.Index + 1))
                        .AddTo(_disposables);
                }
            }
            for (int i = 0; i < _cfg.Pools.Length; i++)
            {
                if (_cfg.Pools[i] == null) continue;
                _poolHeight[i] = TargetHeight(_cfg.Pools[i]);
                ApplyPoolVisual(_cfg.Pools[i], _poolHeight[i]);
            }
            ApplyLavaPulse(_cfg.LakeVisual, _pulse.HeightAt(0, _clock));
            _hub.Interactor = this;
            // 被弾・倒れた時は溜めを中断する。
            _events.PlayerDamaged.Subscribe(_ => CancelCharge()).AddTo(_disposables);
            _events.PlayerRespawned.Subscribe(_ => { CancelCharge(); _hasSafe = false; }).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            if (_hub != null && ReferenceEquals(_hub.Interactor, this)) _hub.Interactor = null;
            _view?.SetObjectiveLine(null);
            if (_hub != null) _hub.HasObjectivePoint = false;
        }

        string Key(int layer) => _pulse.Altar(layer).SaveKey;

        public void Tick()
        {
            _clock += Time.deltaTime;
            TickPools();
            ApplyLavaPulse(_cfg.LakeVisual, _pulse.HeightAt(0, _clock));
            TickAltars();
            TickContact();
            TickObjective();
        }

        // ================================================================ 炉の鼓動

        float TargetHeight(VolcanoLavaPool p) => _pulse.HeightAt(p.Layer, _clock);

        void TickPools()
        {
            for (int i = 0; i < _cfg.Pools.Length; i++)
            {
                var pool = _cfg.Pools[i];
                if (pool == null) continue;
                // 灯して低いまま固定になる時は、ぶつ切りにならないよう 4m/秒で沈める。
                _poolHeight[i] = Mathf.MoveTowards(_poolHeight[i], TargetHeight(pool), 4f * Time.deltaTime);
                ApplyPoolVisual(pool, _poolHeight[i]);
            }
        }

        void ApplyPoolVisual(VolcanoLavaPool pool, float height)
        {
            pool.Apply(height);
            ApplyLavaPulse(pool.SurfaceRenderer, height);
        }

        void ApplyLavaPulse(Renderer renderer, float height)
        {
            if (renderer == null) return;
            _lavaProperties ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_lavaProperties);
            _lavaProperties.SetFloat(VisualPulseId, Mathf.Clamp01(height / VolcanoTuning.LavaHigh));
            renderer.SetPropertyBlock(_lavaProperties);
        }

        // ================================================================ 溶岩に触れた時

        void TickContact()
        {
            Vector3 feet = _player.CharacterPosition;
            bool invulnerable = _clock < _invulnerableUntil;
            bool inPoolArea = false;
            VolcanoLavaPool touched = null;
            foreach (var pool in _cfg.Pools)
            {
                if (pool == null || !VolcanoPoolRules.Inside(pool.Center, pool.Radius, feet)) continue;
                inPoolArea = true;
                var r = LavaContactRules.Decide(feet.y, pool.SurfaceY, true, invulnerable);
                if (r.ReturnToLand) { touched = pool; break; }
            }
            // 溶岩の湖（網の外）：どこでも水面以下なら落ちた。
            float lakeY = _cfg.LakeLevel + 0.2f;
            bool lake = feet.y <= lakeY;
            if (touched != null || lake)
            {
                var r = LavaContactRules.Decide(feet.y, lake ? lakeY : touched.SurfaceY, true, invulnerable);
                if (r.ReturnToLand) OnContact(feet, r.Damage, r.InvulnerabilitySeconds);
                return;
            }
            // 安全な場所の記録：接地していて、どのだまりの近くでもなく、湖より高い所。
            // 「接地している」の旗だけだと、ワープ直後の空中（湖の真上）を安全な場所として覚えてしまい、戻しが同じ所へ戻る無限ループになる。
            // 足の真下 1.2m 以内に地面（地形・建物）があり、その地面が湖より 1m 以上高い時だけ覚える。
            if (!inPoolArea && _player.IsGrounded && feet.y > _cfg.LakeLevel + 1f && !NearAnyPool(feet, 2f)
                && Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out var ground, 1.2f, _groundMask, QueryTriggerInteraction.Ignore)
                && ground.point.y > _cfg.LakeLevel + 1f)
            {
                _safe = feet; _hasSafe = true;
            }
        }

        bool NearAnyPool(Vector3 p, float margin)
        {
            foreach (var pool in _cfg.Pools)
                if (pool != null && VolcanoPoolRules.Inside(pool.Center, pool.Radius, p, margin)) return true;
            return false;
        }

        void OnContact(Vector3 feet, float damage, float invulnerableSeconds)
        {
            CancelCharge();
            ContactCount++;
            if (damage > 0f)
            {
                LastContactDamage = damage;
                _invulnerableUntil = _clock + invulnerableSeconds;
                _hits.Clear();
                // 落下・歩きで動いた直後は食らい判定（子のコライダー）の位置が次の物理更新まで古いままなので、先に合わせる。
                Physics.SyncTransforms();
                AreaBlast.Query(feet + Vector3.up, 1.5f, _hurtMask, null, _hits);
                foreach (var c in _hits)
                {
                    c.Target.ReceiveHit(new HitInfo
                    {
                        Damage = damage * DamageScale,
                        Point = c.Point,
                        Direction = Vector3.up,
                        AttackerPosition = feet,
                        Unblockable = true, // 溶岩は構えても弾けない
                        Shape = HitShape.Blast,
                    });
                    break; // プレイヤーの Hurtbox は 1 つ
                }
                _view.ShowNotice("溶岩に触れた\n足場へ戻される", new Color(1f, 0.5f, 0.2f));
            }
            Vector3 to = ReturnPoint(feet);
            Vector3 face = to - feet; face.y = 0f;
            _player.Teleport(to + Vector3.up * 0.1f, face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face) : Quaternion.identity);
        }

        /// <summary>戻す先：直前の安全な場所。無ければ（章の最初の落下など）だまりの外で一番近い陸の点。</summary>
        Vector3 ReturnPoint(Vector3 from)
        {
            // 直前の安全な場所が近い（30m 以内）ならそこへ。遠い（ワープ・復活の直後など）なら一番近い陸の点へ。
            if (_hasSafe && !NearAnyPool(_safe, 0.5f) && (_safe - from).sqrMagnitude < 30f * 30f) return _safe;
            var pts = _tide != null ? _tide.LandPoints : Array.Empty<Vector3>();
            float best = float.MaxValue; Vector3 pick = _hasSafe ? _safe : from + Vector3.up;
            foreach (var p in pts)
            {
                if (NearAnyPool(p, 2f)) continue;
                float d = (p - from).sqrMagnitude;
                if (d < best) { best = d; pick = p; }
            }
            return pick;
        }

        // ================================================================ 炉の火の祭壇

        void CancelCharge()
        {
            foreach (var altar in _cfg.Altars)
            {
                if (altar == null) continue;
                var st = _pulse.Altar(altar.Layer);
                if (st.IsCharging) { st.Cancel(); altar.SetState(false, 0f); }
            }
        }

        void TickAltars()
        {
            Vector3 feet = _player.CharacterPosition;
            foreach (var altar in _cfg.Altars)
            {
                if (altar == null) continue;
                var st = _pulse.Altar(altar.Layer);
                if (st.IsCharging && !Near(feet, altar.Position, VolcanoAltar.Range + 1.2f)) st.Cancel(); // 離れたら中断
                if (st.Tick(_clock)) { OnLit(altar); continue; }
                altar.SetState(st.IsLit, st.IsCharging ? st.ProgressAt(_clock) : (st.IsLit ? 1f : 0f));
            }
        }

        void OnLayerCleared(int layer)
        {
            if (layer < 1 || layer > VolcanoTuning.LayerCount) return;
            var st = _pulse.Altar(layer);
            if (st.IsLit) return;
            st.Restore(true);
            _progress.SetSwitch(Key(layer), true);
            int idx = layer - 1;
            VolcanoDoor door = idx >= 0 && idx < _cfg.Doors.Length ? _cfg.Doors[idx] : null;
            if (door != null && !door.IsOpen)
            {
                door.Open(instant: false);
                _events.PublishShowcase(new ShowcaseShot(door.ShowcasePoint, 9f, 2.4f));
            }
            _events.PublishGameCue(GameCue.Sluice);
            string nextMsg = layer < VolcanoTuning.LayerCount ? $"第{layer + 1}戦場への門が開いた" : "炉心の祭壇への道が開いた";
            _view.ShowNotice($"第{layer}戦場 制圧\n{nextMsg}", new Color(1f, 0.62f, 0.25f));
        }

        void OnLit(VolcanoAltar altar)
        {
            altar.SetState(true, 1f);
            OnLayerCleared(altar.Layer);
        }

        public bool Interact(Vector3 player, bool busy, bool pressed, out string prompt)
        {
            prompt = null;
            // 閉まっている下層扉の前では「この層の拠点を制圧すると開く」を明示する。
            if (_cfg.Doors != null)
            {
                foreach (var door in _cfg.Doors)
                {
                    if (door == null || door.IsOpen || !Near(player, door.Position, 5.0f)) continue;
                    prompt = $"閉ざされている ── 第{door.Layer}戦場の拠点を制圧すると開く";
                    return true;
                }
            }
            return false;
        }

        static bool Near(Vector3 a, Vector3 b, float range)
        {
            Vector3 d = a - b; d.y = 0f;
            return d.magnitude <= range && Mathf.Abs(a.y - b.y) <= 4f;
        }

        // ================================================================ 今やること

        void TickObjective()
        {
            if (Time.unscaledTime < _nextObjective) return;
            _nextObjective = Time.unscaledTime + 0.25f;
            if (_encounter != null && _encounter.MusouRun)
            {
                _view.SetObjectiveLine(null);
                _hub.HasObjectivePoint = false;
                return;
            }
            Vector3 feet = _player.CharacterPosition;
            bool atCore = _cfg.CoreAltar != null && Near2D(feet, _cfg.CoreAltar.position, _cfg.CoreRadius);
            var step = VolcanoObjective.Decide(_pulse.Altar(1).IsLit, _pulse.Altar(2).IsLit, _pulse.Altar(3).IsLit, atCore);
            bool show = _story == null || _story.PlayReady.CurrentValue;
            string line = step switch
            {
                VolcanoStep.FirstLayer => "第1戦場「炉の回廊」の拠点を制圧せよ",
                VolcanoStep.SecondLayer => "第2戦場「溶鉄の工房」の拠点を制圧せよ",
                VolcanoStep.ThirdLayer => "第3戦場「冷えた広場」の拠点を制圧せよ",
                VolcanoStep.CoreAltar => "最深部「炉心の祭壇」へ ── 最終決戦",
                _ => null,
            };
            _view.SetObjectiveLine(show ? line : null);
            _hub.HasObjectivePoint = false;
            if (!show) return;
            if (step == VolcanoStep.CoreAltar && _cfg.CoreAltar != null)
            {
                _hub.HasObjectivePoint = true;
                _hub.ObjectivePoint = _cfg.CoreAltar.position + Vector3.up * 2f;
                _hub.ObjectiveLabel = "炉心の祭壇";
            }
        }

        void PointAt(int layer)
        {
            foreach (var a in _cfg.Altars)
                if (a != null && a.Layer == layer)
                {
                    _hub.HasObjectivePoint = true; _hub.ObjectivePoint = a.Position + Vector3.up * 2.5f; _hub.ObjectiveLabel = "炉の火の祭壇";
                }
        }

        static bool Near2D(Vector3 a, Vector3 b, float r)
        {
            Vector3 d = a - b; d.y = 0f;
            return d.magnitude <= r;
        }
    }
}

using System;
using R3;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 第 6 章④ 最終ボス「永遠の鋳造者、アルケウス」（人型・王剣）の 2 連戦進行と 3 段階決戦の進行役。
    /// BossScope が HellcatConfig のある時だけ登録する。
    ///
    /// 【2 連戦】WaitForBeastDefeat が ON の時：
    ///  ・第 1 戦「炉獣の聖骸、オルトロス」（前座）が倒されたら、2.4 秒の余韻と灯火の声のささやきの後に Summon() して降下・開戦。
    ///  ・オルトロス撃破後にプレイヤーが倒れてやり直す時は、オルトロスは撃破済み（チェックポイント）のまま、
    ///    再び祭壇へ入るとアルケウスからすぐ再戦できる。
    /// 【3 段階】
    ///  ・第 1 段階（〜65%）：古王の威容（赤橙の発光）
    ///  ・第 2 段階（65% 以下）：炉心暴走（灼熱の橙金発光、祭壇ライト強化、溶岩の炎柱解禁）
    ///  ・第 3 段階（30% 以下）：灰と熾火の終局（白熱する蒼白光、HellcatPhase3Tuning で大跳躍と最終猛攻を解禁）
    /// </summary>
    public sealed class HellcatPresenter : IStartable, ITickable, IDisposable
    {
        readonly BossModel _model;
        readonly IBossView _view;
        readonly IBossArenaView _arena;
        readonly IPlayerView _player;
        readonly CombatEventHub _events;
        readonly IGameFlowView _flow;
        readonly HellcatConfig _cfg;
        readonly CompositeDisposable _disposables = new();

        readonly HellcatPhaseTracker _phase = new();
        MaterialPropertyBlock _mpb;
        Renderer[] _renderers = Array.Empty<Renderer>();
        Color _currentGlow;
        Color _targetGlow;
        float[] _baseLightIntensities = Array.Empty<float>();
        bool _defeated;
        bool _beastDefeated;
        float _summonDelay = -1f;

        const float SummonDelaySeconds = 2.4f;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int GlowId = Shader.PropertyToID("_GlowColor");

        public HellcatPresenter(BossModel model, IBossView view, IBossArenaView arena, IPlayerView player,
                                CombatEventHub events, IGameFlowView flow, HellcatConfig cfg)
        {
            _model = model;
            _view = view;
            _arena = arena;
            _player = player;
            _events = events;
            _flow = flow;
            _cfg = cfg;
        }

        public HellcatPhase Phase => _phase.Phase;

        public void Start()
        {
            _mpb = new MaterialPropertyBlock();
            _renderers = _cfg.GetComponentsInChildren<Renderer>(true);
            _currentGlow = _cfg.KingGlow;
            _targetGlow = _cfg.KingGlow;
            var lights = _cfg.ArenaLights;
            _baseLightIntensities = new float[lights != null ? lights.Length : 0];
            for (int i = 0; i < _baseLightIntensities.Length; i++)
                if (lights[i] != null) _baseLightIntensities[i] = lights[i].intensity;

            ApplyGlow(_currentGlow);
            _events.PlayerRespawned.Subscribe(_ => ResetBattle()).AddTo(_disposables);

            // 2 連戦：前座（炉獣オルトロス＝祭壇内の非 Final ボス）撃破を検知してアルケウスを呼び寄せる。
            if (_cfg.WaitForBeastDefeat)
            {
                _events.BossCues
                    .Where(c => c.Kind == BossCueKind.Defeated && !c.Final)
                    .Subscribe(c =>
                    {
                        if (_beastDefeated || !_model.IsHidden) return;
                        Vector3 d = c.Position - _cfg.AltarCenter;
                        d.y = 0f;
                        if (d.magnitude > _cfg.ArenaRadius + 14f) return; // 使徒ヴルカン等の祭壇外の撃破は無視
                        _beastDefeated = true;
                        _summonDelay = SummonDelaySeconds;
                        _flow?.ShowWhisper(StoryWhispers.Speaker, "……番獣が静まりました。けれど炉心の奥から――古王ご自身が降りてきます……！", 5.2f);
                    })
                    .AddTo(_disposables);
            }
        }

        public void Dispose() => _disposables.Dispose();

        public void Tick()
        {
            float dt = Time.deltaTime;
            var state = _model.State.CurrentValue;
            if (state == BossState.Dead)
            {
                if (!_defeated) OnDefeated();
                return;
            }

            // 2 連戦の呼び寄せ待機（前座撃破後の余韻 → 降下、またはチェックポイント再戦時の祭壇侵入）
            if (_cfg.WaitForBeastDefeat && _model.IsHidden)
            {
                if (_summonDelay > 0f)
                {
                    _summonDelay -= dt;
                    if (_summonDelay <= 0f)
                    {
                        _summonDelay = -1f;
                        _arena?.SetSealed(true);
                        _model.Summon();
                    }
                    return;
                }
                if (_beastDefeated && _player != null)
                {
                    Vector3 fromCenter = _player.CharacterPosition - _cfg.AltarCenter;
                    fromCenter.y = 0f;
                    if (fromCenter.magnitude <= _cfg.ArenaRadius)
                    {
                        _arena?.SetSealed(true);
                        _model.Summon();
                    }
                }
                return;
            }

            if (state == BossState.Hidden || state == BossState.Dormant) return;

            float maxHp = Mathf.Max(1f, _view.Settings.MaxHp);
            if (_phase.Advance(_model.Hp.CurrentValue / maxHp, out var entered))
                EnterPhase(entered);

            if (_currentGlow != _targetGlow)
            {
                _currentGlow = Color.Lerp(_currentGlow, _targetGlow, Mathf.Clamp01(dt * 2.5f));
                ApplyGlow(_currentGlow);
            }
        }

        void EnterPhase(HellcatPhase phase)
        {
            if (phase == HellcatPhase.Meltdown)
            {
                _targetGlow = _cfg.MeltdownGlow;
                SetLights(1.35f, new Color(1f, 0.45f, 0.18f));
                _flow?.ShowNotice("炉心が暴走する\n灼熱の炎柱が祭壇を焦がす", new Color(1f, 0.55f, 0.25f));
            }
            else if (phase == HellcatPhase.FinalRite)
            {
                _targetGlow = _cfg.FinalRiteGlow;
                SetLights(1.6f, new Color(0.85f, 0.92f, 1f));
                _view.OverrideSettings(HellcatPhase3Tuning.Apply(_view.BaseSettings));
                _flow?.ShowNotice("古王が最後の律を解き放つ\n終の秘跡で灰へ還せ", new Color(0.7f, 0.92f, 1f));
                _flow?.ShowWhisper(StoryWhispers.Speaker, "……不滅の火が、揺らいでいます。どうか、最後の火を届けてください。", 5.6f);
            }
        }

        void OnDefeated()
        {
            _defeated = true;
            _targetGlow = new Color(0.5f, 0.9f, 1f);
            SetLights(0.85f, new Color(0.6f, 0.85f, 1f));
        }

        void ResetBattle()
        {
            _defeated = false;
            _summonDelay = -1f;
            _phase.Reset();
            _view.OverrideSettings(_view.BaseSettings);
            _currentGlow = _cfg.KingGlow;
            _targetGlow = _cfg.KingGlow;
            ApplyGlow(_currentGlow);
            SetLights(1f, new Color(1f, 0.36f, 0.16f));
        }

        void SetLights(float mul, Color color)
        {
            var lights = _cfg.ArenaLights;
            if (lights == null) return;
            for (int i = 0; i < lights.Length && i < _baseLightIntensities.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].intensity = _baseLightIntensities[i] * mul;
                lights[i].color = color;
            }
        }

        void ApplyGlow(Color glow)
        {
            if (_renderers == null || _mpb == null) return;
            // シーンに古い高 HDR 値（6〜8 倍）がシリアライズされていても、ブルームで真っ白に飛ばないよう最大輝度を 2.2 に抑える。
            float peak = Mathf.Max(glow.r, Mathf.Max(glow.g, glow.b));
            Color clamped = peak > 2.2f ? glow * (2.2f / peak) : glow;
            // 鎧・金・刃など発光部以外のマテリアルには控えめ（0.18 倍）に抑え、シルエットと質感を保つ。
            Color subtle = clamped * 0.18f;

            string matName = _cfg.BodyMaterialName;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || (!string.IsNullOrEmpty(matName) && !mats[i].name.StartsWith(matName))) continue;
                    bool isGlowPart = mats[i].name.IndexOf("Glow", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    Color applied = isGlowPart ? clamped : subtle;
                    r.GetPropertyBlock(_mpb, i);
                    _mpb.SetColor(EmissionId, applied);
                    _mpb.SetColor(GlowId, applied);
                    r.SetPropertyBlock(_mpb, i);
                }
            }
        }
    }
}

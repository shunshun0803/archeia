using System;
using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using TinkerTinker.PlayerController;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 第 2〜6 章の「無双・戦場ギミック」をまとめて駆動する Presenter（VContainer IStartable / ITickable）。
    ///
    /// 【責務】
    ///   ・シーン上の MusouGimmickProp を監視し、斬られたら予告遅延 → 範囲ダメージ・吹き飛ばし・体勢粉砕・霧払い・落雷・VFX を発火する。
    ///   ・第 6 章のマグマ間欠泉（VolcanoGeyser）は周期噴出と「巻き込んだ雑魚からの延焼連鎖爆発」を行う。
    ///   ・プロップが 0 個のシーン（第 1 章など）では何もしない（負荷ゼロ）。
    /// </summary>
    public sealed class MusouGimmickPresenter : IStartable, ITickable, IDisposable
    {
        readonly GruntHordeConfig _horde;
        readonly EncounterModel _encounter;
        readonly CombatEventHub _events;
        readonly IPlayerView _player;
        readonly PlayerHealthModel _health;
        readonly CombatVfxConfig _vfx;

        sealed class Slot
        {
            public MusouGimmickProp Prop;
            public float DelayRemaining;
            public float CooldownRemaining;
            public float FogClearRemaining;
            public float EruptTickTimer;
            public bool DelayArmed;
        }

        readonly List<Slot> _slots = new();
        static readonly Collider[] Overlap = new Collider[64];
        readonly HashSet<IHittable> _dedup = new();
        int _hurtboxMask;
        int _swingId = 910000;
        bool _enabled;
        bool _hintShown;

        public MusouGimmickPresenter(
            GruntHordeConfig horde,
            EncounterModel encounter,
            CombatEventHub events,
            IPlayerView player,
            PlayerHealthModel health,
            CombatVfxConfig vfx = null)
        {
            _horde = horde;
            _encounter = encounter;
            _events = events;
            _player = player;
            _health = health;
            _vfx = vfx;
        }

        public void Start()
        {
            _enabled = _horde != null && _horde.MusouEnabled;
            if (!_enabled) return;
            _hurtboxMask = LayerMask.GetMask("Hurtbox");
            var found = UnityEngine.Object.FindObjectsByType<MusouGimmickProp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var p in found)
            {
                if (p == null) continue;
                _slots.Add(new Slot { Prop = p });
            }
        }

        public void Dispose()
        {
            if (_horde != null && _horde.Fog != null)
            {
                foreach (var s in _slots)
                    if (s.FogClearRemaining > 0f && s.Prop != null) _horde.Fog.SetClearer(s.Prop.transform, 0f);
            }
            _slots.Clear();
        }

        public void Tick()
        {
            if (!_enabled || _slots.Count == 0) return;
            // 全エリア制圧後（使徒戦・聖骸戦フェーズ）は戦場ギミック（第 6 章のマグマ間欠泉など）の周期噴出・判定を止める。
            if (_encounter != null && _encounter.MusouArea.Cleared >= _encounter.MusouArea.AreaCount) return;
            float dt = Time.deltaTime;
            float now = Time.time;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 8f);

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.Prop == null) continue;

                // 初回だけ、プレイヤーが戦場ギミックに近づいた時に章ごとの具体的な効果を 1 行で伝える。
                if (!_hintShown && _player != null)
                {
                    Vector3 d = _player.CharacterPosition - s.Prop.Position;
                    d.y = 0f;
                    if (d.sqrMagnitude <= 22f * 22f)
                    {
                        _hintShown = true;
                        _encounter.ReportMusouNotice(HintTextOf(s.Prop.Kind));
                    }
                }

                // 霧払いの残り時間を更新（第 3 章 火種灯籠）
                if (s.FogClearRemaining > 0f)
                {
                    s.FogClearRemaining -= dt;
                    if (s.FogClearRemaining <= 0f && _horde.Fog != null)
                        _horde.Fog.SetClearer(s.Prop.transform, 0f);
                }

                // 第 6 章 マグマ間欠泉：周期的な予告→噴出
                if (s.Prop.Kind == MusouGimmickKind.VolcanoGeyser)
                {
                    var phase = MusouGimmickRules.GeyserPhaseAt(now, s.Prop.PhaseOffset);
                    if (s.Prop.ConsumeTriggered())
                    {
                        // 斬って強制誘発
                        Detonate(s, chainExplosion: true);
                        s.CooldownRemaining = MusouGimmickRules.CooldownOf(s.Prop.Kind);
                    }
                    else if (phase == GeyserPhase.Erupting)
                    {
                        s.EruptTickTimer -= dt;
                        if (s.EruptTickTimer <= 0f)
                        {
                            s.EruptTickTimer = 0.45f;
                            Detonate(s, chainExplosion: false);
                        }
                    }
                    if (s.CooldownRemaining > 0f)
                    {
                        s.CooldownRemaining -= dt;
                        if (s.CooldownRemaining <= 0f) s.Prop.SetReady(true);
                    }
                    s.Prop.ApplyVisual(ready: s.CooldownRemaining <= 0f, warning: phase != GeyserPhase.Idle, pulse01: pulse);
                    continue;
                }

                // 斬られて発動
                if (s.Prop.ConsumeTriggered())
                {
                    float delay = MusouGimmickRules.DelayOf(s.Prop.Kind);
                    if (delay > 0f)
                    {
                        s.DelayArmed = true;
                        s.DelayRemaining = delay;
                        // 誘雷針の 0.8 秒予告：周囲へ光の輪で警告
                        _vfx?.HitFlash?.PlayRing(s.Prop.Position + Vector3.up * 0.25f, new Color(0.75f, 0.45f, 1.8f, 1f), MusouGimmickRules.RodPlayerHazardRadius * 2f, delay);
                    }
                    else
                    {
                        Detonate(s, chainExplosion: false);
                        s.CooldownRemaining = MusouGimmickRules.CooldownOf(s.Prop.Kind);
                    }
                }

                // 予告遅延カウント（第 5 章 誘雷針）
                if (s.DelayArmed)
                {
                    s.DelayRemaining -= dt;
                    if (s.DelayRemaining <= 0f)
                    {
                        s.DelayArmed = false;
                        Detonate(s, chainExplosion: false);
                        s.CooldownRemaining = MusouGimmickRules.CooldownOf(s.Prop.Kind);
                    }
                }
                else if (s.CooldownRemaining > 0f)
                {
                    s.CooldownRemaining -= dt;
                    if (s.CooldownRemaining <= 0f) s.Prop.SetReady(true);
                }

                s.Prop.ApplyVisual(ready: !s.DelayArmed && s.CooldownRemaining <= 0f, warning: s.DelayArmed, pulse01: pulse);
            }
        }

        void Detonate(Slot s, bool chainExplosion)
        {
            var kind = s.Prop.Kind;
            Vector3 pos = s.Prop.Position;
            float radius = chainExplosion ? MusouGimmickRules.GeyserChainRadius : MusouGimmickRules.RadiusOf(kind);
            float damage = chainExplosion ? MusouGimmickRules.GeyserChainDamage : MusouGimmickRules.DamageOf(kind);

            // 第 3 章：火種灯籠はまず霧を晴らしてからダメージ（霧影兵を実体化させて当てる！）
            if (kind == MusouGimmickKind.MarshLantern && _horde.Fog != null)
            {
                _horde.Fog.SetClearer(s.Prop.transform, MusouGimmickRules.LanternRadius);
                s.FogClearRemaining = MusouGimmickRules.LanternClearSeconds;
            }

            // 周囲の敵へ一斉ダメージ
            int hitEnemies = ApplyAreaDamage(pos, radius, damage, kind);

            // 第 6 章の間欠泉：噴出で敵を 1 体でも巻き込んだら延焼大爆発を連鎖！
            if (kind == MusouGimmickKind.VolcanoGeyser && !chainExplosion && hitEnemies > 0)
            {
                ApplyAreaDamage(pos, MusouGimmickRules.GeyserChainRadius, MusouGimmickRules.GeyserChainDamage, kind);
                _vfx?.HitFlash?.PlayRing(pos + Vector3.up * 0.35f, new Color(2.6f, 0.65f, 0.15f, 1f), MusouGimmickRules.GeyserChainRadius * 1.5f, 0.55f);
            }

            // プレイヤーへの危険判定（第 5 章 誘雷針・第 6 章 マグマ間欠泉）
            if (_player != null && _health != null && !_health.IsDead.CurrentValue)
            {
                Vector3 d = _player.CharacterPosition - pos;
                d.y = 0f;
                if (kind == MusouGimmickKind.FortressRod && d.magnitude <= MusouGimmickRules.RodPlayerHazardRadius)
                    _health.TakeDamage(MusouGimmickRules.RodPlayerDamage);
                else if (kind == MusouGimmickKind.VolcanoGeyser && !chainExplosion && d.magnitude <= MusouGimmickRules.GeyserRadius * 0.75f)
                    _health.TakeDamage(MusouGimmickRules.GeyserPlayerDamage);
            }

            // VFX・音・知らせ
            PlayGimmickVfx(kind, pos, radius);
            if (kind != MusouGimmickKind.VolcanoGeyser || chainExplosion || hitEnemies > 0)
            {
                string notice = MusouGimmickRules.NoticeOf(kind);
                if (!string.IsNullOrEmpty(notice)) _encounter.ReportMusouNotice(notice);
                _events.PublishGameCue(GameCue.MusouMilestone);
            }
        }

        int ApplyAreaDamage(Vector3 center, float radius, float damage, MusouGimmickKind kind)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Overlap, _hurtboxMask, QueryTriggerInteraction.Collide);
            _dedup.Clear();
            int swing = ++_swingId;
            int hits = 0;
            bool technique = kind == MusouGimmickKind.TempleBell || kind == MusouGimmickKind.HarborBarrel || kind == MusouGimmickKind.FortressRod;
            float poiseScale = kind == MusouGimmickKind.TempleBell ? MusouGimmickRules.BellPoiseScale : 1.5f;

            for (int i = 0; i < count; i++)
            {
                var col = Overlap[i];
                if (col == null) continue;
                var hb = col.GetComponent<Hurtbox>();
                if (hb == null || hb.Owner == null || hb.Owner is IBreakableProp) continue;
                if (!_dedup.Add(hb.Owner)) continue;

                Vector3 targetPos = col.bounds.center;
                Vector3 dir = targetPos - center;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

                var info = new HitInfo
                {
                    Damage = damage,
                    Point = targetPos,
                    Direction = dir,
                    AttackerPosition = center,
                    AttackStep = 3,
                    SwingId = swing,
                    Launch = true,
                    Technique = technique,
                    PoiseScale = poiseScale,
                };
                if (hb.Owner.ReceiveHit(info)) hits++;
            }
            return hits;
        }

        void PlayGimmickVfx(MusouGimmickKind kind, Vector3 pos, float radius)
        {
            if (_vfx == null) return;
            Color tint = kind switch
            {
                MusouGimmickKind.HarborBarrel => new Color(2.4f, 0.9f, 0.3f, 1f),
                MusouGimmickKind.MarshLantern => new Color(2.2f, 1.5f, 0.45f, 1f),
                MusouGimmickKind.TempleBell => new Color(0.55f, 1.8f, 2.2f, 1f),
                MusouGimmickKind.FortressRod => new Color(1.1f, 0.7f, 2.8f, 1f),
                MusouGimmickKind.VolcanoGeyser => new Color(2.8f, 0.55f, 0.15f, 1f),
                _ => Color.white,
            };
            _vfx.HitFlash?.PlayRing(pos + Vector3.up * 0.25f, tint, radius * 1.4f, 0.5f);
            _vfx.SkillFx?.PlaySmallPillar(pos, Mathf.Min(3.2f, radius * 0.32f), 8.0f, 0.65f, tint);
            _vfx.HitBurst?.Play(pos + Vector3.up * 0.6f, Vector3.up, 2.0f, true);
            _vfx.HitFlash?.PlayFlare(pos + Vector3.up * 1.4f, tint, 3.0f, 0.35f);
        }

        static string HintTextOf(MusouGimmickKind kind) => kind switch
        {
            MusouGimmickKind.HarborBarrel => "光る火薬樽を斬ると大爆発！　周囲の敵を一掃できる",
            MusouGimmickKind.MarshLantern => "光る火種灯籠を斬ると霧を払い、周囲の敵を焼き払う",
            MusouGimmickKind.TempleBell => "光る共振鐘を斬ると衝撃波が走り、周囲の敵の体勢を崩す",
            MusouGimmickKind.FortressRod => "光る誘雷針を斬ると落雷を呼び、周囲の敵を一掃する",
            MusouGimmickKind.VolcanoGeyser => "間欠泉の噴出に敵を巻き込むと延焼爆発が広がる",
            _ => "光る仕掛けは剣で斬ると発動する",
        };
    }
}

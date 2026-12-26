using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    public sealed partial class PlayerPresenter
    {
        sealed class ResonantCast
        {
            public PerkFamily Family;
            public bool Mastery;
            public float DamageScale = 1f;
            public HashSet<IHittable> Bolted;
            public bool SpawnedTornado;
        }

        readonly List<(float Due, SkillStrike Strike, Vector3 Origin, Vector3 Forward, bool Mastery)> _resonantEchoes = new();
        ResonantCast _resonantCast;
        float _resonantGuardUntil;
        float _resonantGuardScale = 1f;

        void BeginResonantSkill(int index)
        {
            if (_resonantCast?.Family == PerkFamily.Steel)
                _resonantGuardUntil = Time.time + SteelRules.SkillGuardTailSeconds;
            _resonantCast = null;
            if (!_musouCombat || !SkillResonance.TryGet(index, _perks.Build.CurrentValue, out var family, out bool mastery))
                return;

            _resonantCast = new ResonantCast { Family = family, Mastery = mastery };
            if (family == PerkFamily.Berserk)
            {
                float cost = BerserkCost.SkillPayment(_health.Hp.CurrentValue, _view.DamageSettings.MaxHp);
                if (_health.Spend(cost, BerserkCost.HpFloor) > 0f)
                    _resonantCast.DamageScale = mastery ? BerserkCost.SkillMasteryDamageScale : BerserkCost.SkillDamageScale;
            }
            if (family == PerkFamily.Thunder) _resonantCast.Bolted = new HashSet<IHittable>();
            if (family == PerkFamily.Steel)
                _resonantGuardScale = mastery ? SteelRules.SkillMasteryTakenScale : SteelRules.SkillTakenScale;
        }

        float ResonantGuardScale => _resonantCast?.Family == PerkFamily.Steel || Time.time < _resonantGuardUntil
            ? _resonantGuardScale : 1f;

        void TickResonantEchoes()
        {
            if (_model.IsDead.CurrentValue)
            {
                _resonantEchoes.Clear();
                _resonantGuardUntil = 0f;
                return;
            }
            while (_resonantEchoes.Count > 0 && _resonantEchoes[0].Due <= Time.time)
            {
                var e = _resonantEchoes[0];
                _resonantEchoes.RemoveAt(0);
                ExecuteStrike(e.Strike, false, damageScale: e.Mastery ? AfterglowSkillRules.MasteryScale : AfterglowSkillRules.DamageScale,
                    originOverride: e.Origin, forwardOverride: e.Forward, echo: true, l2Echo: true);
            }
        }

        void ResonantSkillHit(ResonantCast cast, in BladeHitCandidate candidate)
        {
            switch (cast.Family)
            {
                case PerkFamily.Sky:
                    if (cast.Mastery && !cast.SpawnedTornado)
                        cast.SpawnedTornado = _perks.Tornado.TrySpawn(Time.time, candidate.Point);
                    break;
                case PerkFamily.Frost:
                    FrostApplyChill(candidate.Target, PerkEffects.FrostSkillChill, cast.Mastery ? PerkEffects.FrostSkillMasterySeconds : 0f);
                    break;
                case PerkFamily.Wisp:
                    if (ThunderAlive(candidate.Target))
                        _resonantWispShots.Enqueue(new WispShot
                        {
                            Has = true,
                            Cand = candidate,
                            Damage = PerkEffects.WispHitDamage * (cast.Mastery ? PerkEffects.WispSkillMasteryScale : 1f)
                        });
                    break;
                case PerkFamily.Thunder:
                    int limit = cast.Mastery ? ThunderRules.SkillMasteryTargets : ThunderRules.SkillTargets;
                    if (cast.Bolted.Count < limit && ThunderAlive(candidate.Target) && cast.Bolted.Add(candidate.Target))
                    {
                        if (ThunderApplyBolt(candidate, ThunderBoltDamage()))
                        {
                            ThunderBoltCount++;
                            _combatEvents.PublishThunderCue(new ThunderCue(ThunderCueKind.Strike, candidate.Point));
                        }
                    }
                    break;
                case PerkFamily.Purify:
                    if (!ThunderAlive(candidate.Target)) break;
                    _purifyCands[candidate.Target] = candidate;
                    _purify.AddNormalHit(candidate.Target, Time.time, cast.Mastery ? 2 : 1);
                    break;
            }
        }

        readonly Queue<WispShot> _resonantWispShots = new();

        void SendResonantWisps()
        {
            while (_resonantWispShots.Count > 0)
            {
                int slot = _perks.Wisps.NextIdle();
                if (slot < 0) return;
                var shot = _resonantWispShots.Dequeue();
                if (ThunderAlive(shot.Cand.Target)) WispSend(slot, shot.Cand, shot.Damage);
            }
        }

        void ResonantFireAt(Vector3 point, bool mastery)
        {
            // 当たりが出た地面にだけ、既存の火柱と同じ仕組みで燃え跡を出す。
            if (mastery && FireAddMasteryPillar(point)) return;
            FireAddPillar(point);
        }
    }
}

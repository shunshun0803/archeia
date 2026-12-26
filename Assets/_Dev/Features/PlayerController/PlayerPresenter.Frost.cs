using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「氷（Frost）ビルド」の効果をまとめた部分（partial。天空は Perks.cs、残光は Afterglow.cs）。
    ///
    /// 【役割分担】冷え・凍結・砕けの時間の決まりは Perks/FrostLogic.cs の純粋クラス（FrostField / ShatterQueue。テスト済み）、数値は PerkEffects。
    /// ここは「それを実際の当たり判定・ダメージ・雑魚の凍結にする」だけ。雑魚側は IFrostable（SetFrozen）しか知らず、見た目は FrostCue を流すだけ。
    ///
    /// 流れ（Docs/Perks.md §2）：
    ///   当たり … ApplyHit が FrostChillForHit で冷えを足す（フロストエッジ 50・フロストブルーム 100・霜の刃 15/25）→ 100 で凍結（FrostApplyChill）。
    ///   凍結 … 雑魚は動かずアニメが止まり氷になる（IFrostable.SetFrozen）。凍っている間は受けるダメージ 1.3 倍（ApplyHit が FrostDamageScale を掛ける）。
    ///   砕け … 凍った雑魚が倒された（IsAlive が false）のを毎フレーム検出し、その場から周り 3m（砕氷で 4.5m）へ破片（ダメージ＋冷え +60）。
    ///   極み … 破片が当たった凍った雑魚も砕く（ShatterKill）→ その砕けがまた破片を出す＝連鎖。0.05 秒ずつずらし、0.5 秒に 12 回まで（ShatterQueue）。
    ///   フロストブルームの最後の一撃（進捗 0.69）… 範囲内の凍った敵を全員砕く（FrostBloomShatter）。
    ///   125 冷気の回避 … 回避の終わりに周り 3m へ冷え（ダメージ無し）。124 永久凍土 … 凍る時間 4 秒、段階 2 は凍った敵から近くへ冷えが移る。
    ///   126 氷の鎧 … 凍った敵が近く（5m）にいる間は受けるダメージ −25%、段階 2 は 3 体以上でひるまない（ReceiveHit が FrostArmorScale / FrostNoFlinch を読む）。
    /// ボス・機騎士は凍結の代わりに ISlowable へ動作の減速を伝える。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly FrostField<IFrostable> _frost = new FrostField<IFrostable>();
        readonly ShatterQueue<Vector3> _shatters = new ShatterQueue<Vector3>();
        readonly List<IFrostable> _frostThawed = new List<IFrostable>();
        readonly List<IFrostable> _frostList = new List<IFrostable>();
        readonly List<IFrostable> _frostNear = new List<IFrostable>();
        readonly List<BladeHitCandidate> _frostHits = new List<BladeHitCandidate>();
        readonly HashSet<IHittable> _frostSeen = new HashSet<IHittable>();
        readonly Dictionary<IHittable, float> _frostBossSlowUntil = new Dictionary<IHittable, float>();
        readonly Dictionary<IHittable, float> _frostBossChill = new Dictionary<IHittable, float>();
        float _frostSpreadTimer;
        int _frostEvadeSerial;

        /// <summary>【計測・テスト】砕けを出した回数と、凍らせた回数（累計）。</summary>
        public int FrostShatterCount { get; private set; }
        public int FrostFreezeCount { get; private set; }
        /// <summary>【計測】今凍っている相手の数。</summary>
        public int FrostFrozenNow { get { _frost.CopyFrozen(_frostList); return _frostList.Count; } }

        // ---------------------------------------------------------------- 毎フレーム

        void TickFrost()
        {
            float now = Time.time;
            _frost.FreezeSeconds = PerkEffects.FreezeSeconds(_perks.LevelOf(PerkIds.Permafrost));
            _shatters.Stagger = PerkEffects.FrostMastery(_perks.Build.CurrentValue) ? ShatterQueue<Vector3>.MasteryStaggerSeconds : 0f;

            // 凍結の終わり：解けた相手を動かす。
            _frost.Tick(now, Time.deltaTime, _frostThawed);
            foreach (var t in _frostThawed) t.SetFrozen(false);

            // 凍っている相手が倒された＝砕ける（死亡処理に手を入れず、生死を毎フレーム見て検出する）。
            _frost.CopyFrozen(_frostList);
            for (int i = 0; i < _frostList.Count; i++)
            {
                var f = _frostList[i];
                if (f.IsAlive) continue;
                _shatters.Enqueue(f.FrostPosition);
                _frost.Remove(f);
                f.SetFrozen(false);
            }
            // 倒された・消された相手の冷えは捨てる（プールで次の雑魚へ残さない）。
            _frost.PruneDead(t => !t.IsAlive);

            // 永久凍土 段階 2：凍った敵から、近くの凍っていない敵へ冷えが移る（0.25 秒おきに毎秒 20 分）。
            float perSecond = PerkEffects.SpreadChillPerSecond(_perks.LevelOf(PerkIds.Permafrost));
            if (perSecond > 0f && _frost.Count > 0)
            {
                _frostSpreadTimer -= Time.deltaTime;
                if (_frostSpreadTimer <= 0f)
                {
                    _frostSpreadTimer = PerkEffects.SpreadTickSeconds;
                    SpreadChill(perSecond * PerkEffects.SpreadTickSeconds);
                }
            }

            // 125 冷気の回避：回避の終わり（続けての回避を含む）に周り 3m へ冷え。ダメージは無い。
            if (_model.EvadeFinishSerial != _frostEvadeSerial)
            {
                _frostEvadeSerial = _model.EvadeFinishSerial;
                ColdEvadeBurst();
            }

            // 砕けの順番待ち：極みなら 0.05 秒ずつずらして出す（連鎖が見える）。極みが無い時は即座。
            while (_shatters.TryDequeue(now, out var pos)) FrostBurst(pos);
        }

        // ---------------------------------------------------------------- ApplyHit から

        /// <summary>この一撃が相手へ足す冷え（0＝足さない）。フロストエッジ・ブルームの最中は全部の当たり、それ以外は霜の刃（□ の通常攻撃）だけ。</summary>
        float FrostChillForHit(bool technique, bool special, bool heavy, bool normalAttack, bool quiet)
        {
            int skill = _model.SkillIndex.CurrentValue;
            if (skill == SpecialSets.FrostEdgeSkillIndex) return PerkEffects.FrostEdgeChill;
            if (skill == SpecialSets.FrostBloomSkillIndex) return PerkEffects.FrostBloomChill;
            if (skill != 0 || technique || special || heavy || quiet || !normalAttack) return 0f;
            return PerkEffects.FrostBladeChill(_perks.LevelOf(PerkIds.FrostBlade));
        }

        /// <summary>凍っている雑魚または冷え（減速）中のボスには与えるダメージが 1.3 倍（ApplyHit が掛ける）。</summary>
        float FrostDamageScale(IHittable target)
        {
            if (target is IFrostable f) return _frost.DamageMultiplier(f);
            if (target is ISlowable && _frostBossSlowUntil.TryGetValue(target, out float until) && Time.time < until) return 1.3f;
            return 1f;
        }

        /// <summary>雑魚には冷えを加え、凍結しないボスには減速＋冷えを蓄積し 100 で「氷爆（大ダメージ＋体勢削り＋氷柱爆発）」を起こす。</summary>
        void FrostApplyChill(IHittable target, float amount, float minimumSeconds = 0f)
        {
            if (amount <= 0f) return;
            if (target is IFrostable frostable) FrostApplyChill(frostable, amount, minimumSeconds);
            else if (target is ISlowable slowable)
            {
                slowable.ApplySlow(PerkEffects.BossSlowSeconds, PerkEffects.BossSlowScale);
                _frostBossSlowUntil[target] = Time.time + PerkEffects.BossSlowSeconds;

                // ボスにも冷えを蓄積し、100 に達したら「氷爆（フロストブレイク）」で大ダメージ＋体勢 10% 削り＋特大氷柱爆発！
                _frostBossChill.TryGetValue(target, out float acc);
                acc += amount;
                if (acc >= 100f)
                {
                    _frostBossChill[target] = 0f;
                    Vector3 pos = _view.CharacterPosition + _view.CharacterForward * 2.5f;
                    if (target is Component comp) pos = comp.transform.position;
                    if (target is IPoiseBreakable pb) pb.BreakPoiseRatio(0.10f);
                    ApplyHit(new BladeHitCandidate(target, pos + Vector3.up), --_strikeSerial, 75f, _view.CharacterPosition,
                             Flat(pos - _view.CharacterPosition), 4, false, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Blast, special: true, quiet: true, noFreeze: true, chill: 0f);
                    _combatEvents.PublishFrostCue(new FrostCue(FrostCueKind.Shatter, pos, 5.5f));
                }
                else
                {
                    _frostBossChill[target] = acc;
                }
            }
        }

        /// <summary>相手へ冷えを足し、100 に届いたら凍らせる（凍らせられない状態なら次の当たりへ持ち越し）。</summary>
        void FrostApplyChill(IFrostable target, float amount, float minimumSeconds = 0f)
        {
            if (target == null || amount <= 0f || !target.IsAlive) return;
            float now = Time.time;
            if (!_frost.AddChill(target, amount, now)) return;
            if (target.CanFreeze)
            {
                if (_frost.Freeze(target, now, minimumSeconds))
                {
                    target.SetFrozen(true);
                    FrostFreezeCount++;
                    _combatEvents.PublishFrostCue(new FrostCue(FrostCueKind.Freeze, target.FrostPosition));
                }
            }
            else _frost.Hold(target);
        }

        // ---------------------------------------------------------------- 砕け

        /// <summary>
        /// 凍った敵が砕けた：その場から周りへ氷の破片（ダメージ＋冷え +60）。雑魚だけ（ボスは対象外）。
        /// 極み：破片が当たった凍った敵は破片のダメージの代わりに砕けて（ShatterKill）、その砕けも順番待ちへ入る＝連鎖。
        /// 継続の当たり（quiet）＝ヒットストップ・画面の演出は出さない（連鎖で毎回止まって動けなくならないように）。
        /// </summary>
        void FrostBurst(Vector3 center)
        {
            FrostShatterCount++;
            int shatterLv = _perks.LevelOf(PerkIds.Shatterice);
            float radius = PerkEffects.ShardRadius(shatterLv);
            float damage = PerkEffects.ShardDamage(shatterLv);
            bool mastery = PerkEffects.FrostMastery(_perks.Build.CurrentValue);
            _combatEvents.PublishFrostCue(new FrostCue(FrostCueKind.Shatter, center, radius));

            int id = --_strikeSerial;
            _view.GatherTargets(center + Vector3.up, radius, crowdOnly: true, _frostHits);
            _frostSeen.Clear();
            for (int i = 0; i < _frostHits.Count; i++)
            {
                var c = _frostHits[i];
                if (!_frostSeen.Add(c.Target)) continue; // 1 体に食らい判定が複数あっても 1 回
                if (c.Target is not IFrostable f || !f.IsAlive) continue;
                if (mastery && _frost.IsFrozen(f)) { ShatterKill(c, center); continue; }
                ApplyHit(c, id, damage, center, Flat(c.Point - center), 4, launch: false, normalAttack: false, ultimate: false,
                         useRegistry: false, technique: true, shape: HitShape.Slash, special: true, quiet: true, noFreeze: true, chill: 0f);
                FrostApplyChill(f, PerkEffects.ShardChill);
            }
        }

        /// <summary>凍った相手を砕く一撃（大ダメージ。凍結中の 1.3 倍が掛かる＝雑魚は確実に倒れる）。倒れたのは次のフレームに検出されて砕けになる。</summary>
        void ShatterKill(in BladeHitCandidate c, Vector3 from)
        {
            ApplyHit(c, --_strikeSerial, PerkEffects.ShatterKillDamage, from, Flat(c.Point - from), 4, launch: false, normalAttack: false, ultimate: false,
                     useRegistry: false, technique: true, shape: HitShape.Slash, special: true, quiet: true, noFreeze: true, chill: 0f);
        }

        /// <summary>フロストブルームの最後の一撃：範囲内の凍った敵を全員砕く。</summary>
        void FrostBloomShatter()
        {
            Vector3 origin = _view.CharacterPosition;
            float radius = PerkEffects.FrostBloomShatterRadius * SkillRangeScale;
            _frost.CopyFrozen(_frostList);
            for (int i = 0; i < _frostList.Count; i++)
            {
                var f = _frostList[i];
                if (!f.IsAlive) continue;
                Vector3 p = f.FrostPosition;
                if (Flat(p - origin).sqrMagnitude > radius * radius) continue;
                ShatterKill(new BladeHitCandidate(f, p + Vector3.up), origin);
            }
            _combatEvents.PublishFrostCue(new FrostCue(FrostCueKind.ColdBurst, origin, radius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, radius, 0f, 0f, 0.32f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, origin, _view.CharacterForward, 2.8f, 0f, 0f, 0.18f, false));
        }

        // ---------------------------------------------------------------- 125 冷気の回避・124 永久凍土

        void ColdEvadeBurst()
        {
            float chill = PerkEffects.ColdEvadeChill(_perks.LevelOf(PerkIds.ColdEvade));
            if (chill > 0f) NotifyPerkProc(PerkIds.ColdEvade, PerkFamily.Frost, "霜踏み", "氷晶衝撃波");
            if (chill <= 0f || _model.IsDead.CurrentValue) return;
            Vector3 origin = _view.CharacterPosition;
            float radius = PerkEffects.ColdEvadeRadius;
            int id = --_strikeSerial;
            _view.GatherTargets(origin + Vector3.up, radius, crowdOnly: true, _frostHits);
            _frostSeen.Clear();
            foreach (var c in _frostHits)
            {
                if (!_frostSeen.Add(c.Target) || c.Target is not IFrostable f) continue;
                // 既に凍っている敵は回避の氷晶衝撃で即砕いて氷片連鎖を起こす。未凍結の敵にはダメージ＋冷えを与える。
                if (_frost.IsFrozen(f))
                {
                    ShatterKill(c, origin);
                }
                else
                {
                    ApplyHit(c, id, PerkEffects.ColdEvadeDamage, origin, Flat(c.Point - origin), 4, false, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Blast, quiet: true, noFreeze: true, chill: 0f);
                    FrostApplyChill(f, chill);
                }
            }
            _combatEvents.PublishFrostCue(new FrostCue(FrostCueKind.ColdBurst, origin, radius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, radius, 0f, 0f, 0.18f, false));
        }

        void SpreadChill(float amount)
        {
            _frost.CopyFrozen(_frostNear); // 凍っている相手（移す元）。FrostApplyChill が凍らせても元の一覧は変えない
            for (int i = 0; i < _frostNear.Count; i++)
            {
                var src = _frostNear[i];
                if (!src.IsAlive) continue;
                _view.GatherTargets(src.FrostPosition + Vector3.up, PerkEffects.SpreadRadius, crowdOnly: true, _frostHits);
                _frostSeen.Clear();
                foreach (var c in _frostHits)
                {
                    if (!_frostSeen.Add(c.Target) || c.Target is not IFrostable g || ReferenceEquals(g, src) || _frost.IsFrozen(g)) continue;
                    FrostApplyChill(g, amount);
                }
            }
        }

        // ---------------------------------------------------------------- 126 氷の鎧（ReceiveHit が読む）

        /// <summary>今、凍った敵が 5m 以内に何体いるか（水平距離）。凍結が無ければ 0。</summary>
        int FrostFrozenNearPlayer()
        {
            if (_frost.Count == 0) return 0;
            _frost.CopyFrozen(_frostNear);
            Vector3 p = _view.CharacterPosition;
            float r2 = PerkEffects.IceArmorRadius * PerkEffects.IceArmorRadius;
            int n = 0;
            for (int i = 0; i < _frostNear.Count; i++)
                if (_frostNear[i].IsAlive && Flat(_frostNear[i].FrostPosition - p).sqrMagnitude <= r2) n++;
            return n;
        }

        /// <summary>受けるダメージの倍率（氷の鎧：凍った敵の近く 5m で 0.75）。</summary>
        float FrostArmorScale()
        {
            int lv = _perks.LevelOf(PerkIds.IceArmor);
            return lv <= 0 ? 1f : PerkEffects.IceArmorDamageScale(lv, FrostFrozenNearPlayer());
        }

        /// <summary>氷の鎧 段階 2：凍った敵が 3 体以上近くにいる間は被弾でひるまない。</summary>
        bool FrostNoFlinch()
        {
            int lv = _perks.LevelOf(PerkIds.IceArmor);
            return lv >= 2 && PerkEffects.IceArmorNoFlinch(lv, FrostFrozenNearPlayer());
        }

        // ---------------------------------------------------------------- テスト・デバッグの入口

        /// <summary>【デバッグ・テスト】周り radius m の雑魚へ冷えを足す（当たりを経由せず、フロストブルーム／冷気の回避の代わり）。足した数。</summary>
        public int DebugChillAround(float radius, float chill)
        {
            _view.GatherTargets(_view.CharacterPosition + Vector3.up, radius, crowdOnly: true, _frostHits);
            _frostSeen.Clear();
            int n = 0;
            foreach (var c in _frostHits)
                if (_frostSeen.Add(c.Target) && c.Target is IFrostable f) { FrostApplyChill(f, chill); n++; }
            return n;
        }

        /// <summary>【デバッグ・テスト】凍っている相手のうち 1 体を砕く（連鎖の最初の 1 つ）。砕いた数。</summary>
        public int DebugShatterOne()
        {
            _frost.CopyFrozen(_frostList);
            foreach (var f in _frostList)
            {
                if (!f.IsAlive) continue;
                ShatterKill(new BladeHitCandidate(f, f.FrostPosition + Vector3.up), _view.CharacterPosition);
                return 1;
            }
            return 0;
        }
    }
}

using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「祓い（Purify）ビルド」の効果をまとめた部分（partial。雷は Thunder.cs、氷は Frost.cs …と同じ並び）。
    ///
    /// 【役割分担】印の数・減衰・弾けの順番（1 フレーム最大 6 体）・移す印・大断の予約・浄化の波の冷却は Perks/PurifyLogic.cs の純粋クラス（テスト済み）、
    /// 数値は PerkEffects。ここは「それを実際の当たり判定・ダメージ・回復・見た目の合図（PurifyCue）にする」だけ。
    ///
    /// 流れ（Docs/Perks.md 祓い）：
    ///   印 … 敵に付く赤い印。□ の通常攻撃が当たるたびに +1（印の刻み 182 で +1/+2）、特殊攻撃（ヘビースラッシュ・ランドクラッシュ）が当たると +2 して必ず弾ける。
    ///        最後に付けてから 4 秒ごとに 1 つ減る。
    ///   弾け … 印が 5 つになる／特殊攻撃が当たった敵は、次の Tick で弾ける（0.5 秒は印を受けない）。蒼白の光で 12 ダメージ、印は消える。
    ///   連なる祓い 183 … 弾けた所の 4m に印を 2/3 個ずつ移す（移した印は連鎖しない）。浄化の恵み 184 … 弾けるたびに最大 HP を 2%/3% 回復。
    ///   灯の裁き 185 … 印の付いた敵への与ダメージ 1.1/1.2 倍（ApplyHit が掛ける）。祓いの大断 186 … ランドクラッシュ（長押しの強化特殊攻撃）の一撃で、
    ///        周り 8m の印の付いた敵を全員弾き、弾けた敵 1 体ごとに特殊ゲージを 5/8 返す。
    ///   極み（祓い 4 枚以上＝初期の組の 1 枚＋カード 3 枚）… 弾けるたびに弾けた所から 8m の浄化の波（6 秒に 1 回）：帯電・霧隠れ・体勢の守りを 5 秒剥がし（IRedPowered）、最大 HP の 5% を回復。
    /// 【弾けは再入しない】弾けのダメージは quiet（止まり・画面の演出なし）の技あつかい＝PurifyOnHit が「quiet は印を足さない」ので、弾けが弾けを呼ぶ無限ループにならない。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly PurifyField<IHittable> _purify = new PurifyField<IHittable>();
        readonly Dictionary<IHittable, BladeHitCandidate> _purifyCands = new Dictionary<IHittable, BladeHitCandidate>();
        readonly List<IHittable> _purifyRemove = new List<IHittable>();
        readonly List<IHittable> _purifyList = new List<IHittable>();
        readonly List<BladeHitCandidate> _purifyHits = new List<BladeHitCandidate>();
        readonly List<(IHittable Target, PurifyRedPower Powers, float Seconds)> _purifyWave = new List<(IHittable, PurifyRedPower, float)>();
        readonly PurifyMasteryState _purifyMastery = new PurifyMasteryState();
        bool _purifyFinisherDone;       // この技ですでに審判の光柱を出したか
        bool _purifyInBurst;            // 弾けの処理中（再入しない）
        int _purifySpecialWaveSwing = int.MinValue; // 聖印波動を出した振り（1 振り 1 回）

        /// <summary>【計測・テスト】弾けた回数・浄化の波を出した回数・弾けた時に回復した量の累計。</summary>
        public int PurifyBurstCount { get; private set; }
        public int PurifyWaveCount { get; private set; }
        public float PurifyHealed { get; private set; }
        /// <summary>【計測・テスト】この敵に今付いている印の数。</summary>
        public int PurifyMarksOf(IHittable target) => _purify.MarksOf(target, Time.time);

        /// <summary>聖印の祝福カードを 1 枚以上持っているか（初期の特殊セットだけでは発動させない）。</summary>
        bool HasPurifyCard =>
            _perks.LevelOf(PerkIds.PurifyInscription) > 0
            || _perks.LevelOf(PerkIds.PurifyChain) > 0
            || _perks.LevelOf(PerkIds.PurifyGrace) > 0
            || _perks.LevelOf(PerkIds.PurifyJudgment) > 0
            || _perks.LevelOf(PerkIds.PurifyFinisher) > 0;

        /// <summary>聖印が働いているか：強化が有効で、聖印の祝福カードを 1 枚以上持っている時だけ。</summary>
        bool PurifyOn => _perks.Enabled && HasPurifyCard;

        /// <summary>聖印の特殊攻撃（ヘビースラッシュ・ランドクラッシュ）を使っているか。</summary>
        bool PurifySetActive => PurifyOn && _model.SpecialSet.Id == SpecialSets.PurifyId;

        // ---------------------------------------------------------------- 毎フレーム

        /// <summary>毎フレーム（TickPerks の最後）：弾けの処理・印の表示・死んだ敵の掃除。</summary>
        void TickPurify()
        {
            if (!PurifyOn || _health.IsDead.CurrentValue)
            {
                if (_purifyCands.Count > 0) { _purify.Clear(); _purifyCands.Clear(); _purifyMastery.Clear(); }
                return;
            }
            float now = Time.time;

            // 倒れた敵の印を消す（プールで使い回される雑魚に前の印を持ち越さない）。
            _purifyRemove.Clear();
            foreach (var kv in _purifyCands)
            {
                if (kv.Key is IFrostable f && !f.IsAlive) _purifyRemove.Add(kv.Key);
            }
            for (int i = 0; i < _purifyRemove.Count; i++) { _purify.Remove(_purifyRemove[i]); _purifyCands.Remove(_purifyRemove[i]); }

            // 弾け：1 フレーム最大 6 体（PurifyField が数える）。超えた分は次のフレーム。
            _purifyInBurst = true;
            for (int guard = 0; guard < 12 && _purify.TryBurst(Time.frameCount, now, out var burst); guard++) PurifyProcessBurst(burst, now);
            _purifyInBurst = false;

            // 印の表示：印が残っている敵ごとに毎フレーム合図（見た目が小さな赤い紋様を出す）。
            foreach (var kv in _purifyCands)
            {
                int marks = _purify.MarksOf(kv.Key, now);
                if (marks <= 0) continue;
                _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Mark, PurifyTargetPosition(kv.Key, kv.Value) + Vector3.up * PurifyMarkHeight(kv.Key), 0f, marks));
            }
        }

        // 敵頭上の HP バーと重ならないよう少し高い位置へ聖印の輪を浮かべる。
        static float PurifyMarkHeight(IHittable t) => t is IFrostable ? 2.65f : 2.2f;

        Vector3 PurifyTargetPosition(IHittable target, in BladeHitCandidate cand)
        {
            if (target is IFrostable f) return f.FrostPosition;
            return new Vector3(cand.Point.x, cand.Point.y - 0.5f, cand.Point.z);
        }

        // ---------------------------------------------------------------- きっかけ

        /// <summary>スキル（特殊攻撃）が始まった瞬間：大断を 1 回出せる状態に戻す。</summary>
        void PurifyOnSkillStart(int skillIndex)
        {
            _purifyFinisherDone = false;
        }

        /// <summary>
        /// 攻撃が 1 体に当たった（ApplyHit が受理した直後）：□ の通常攻撃なら印の刻み、祓いの特殊攻撃（強攻撃経路のヘビースラッシュ・ランドクラッシュ）なら印 +2 で弾ける。
        /// 弾け・継続ダメージ・分身などの quiet な当たりは何もしない（再入防止）。
        /// </summary>
        void PurifyOnHit(in BladeHitCandidate candidate, bool normalAttack, bool technique, bool special, bool heavy, bool quiet)
        {
            if (_purifyInBurst || quiet || candidate.Target == null || !PurifyOn) return;
            float now = Time.time;
            if (PurifySetActive && (special || heavy))
            {
                _purifyCands[candidate.Target] = candidate;
                _purify.AddSpecialHit(candidate.Target, now);
                // 聖印波動（通常特殊）：1 振り 1 回、周囲 7.0m へ蒼金の聖印リングを広げて範囲全員へ聖印＋2（既存印は即起爆連鎖！）。
                if (_model.SwingId != _purifySpecialWaveSwing && _model.SkillIndex.CurrentValue == 0)
                {
                    _purifySpecialWaveSwing = _model.SwingId;
                    PurifySealWave(now);
                }
                return;
            }
            // 聖印カードを 1 枚でも持っていれば通常攻撃で聖印を 1 つ刻む。「灯印」を取ると 2 つ刻めるようになる。
            int lv = _perks.LevelOf(PerkIds.PurifyInscription);
            int effectiveLv = lv > 0 ? 2 : (HasPurifyCard ? 1 : 0);
            if (effectiveLv > 0 && normalAttack && !technique && !special && !heavy && _model.SkillIndex.CurrentValue == 0)
            {
                _purifyCands[candidate.Target] = candidate;
                _purify.AddNormalHit(candidate.Target, now, effectiveLv);
            }
        }

        /// <summary>灯の裁き（185）：印の付いた敵への与ダメージの倍率（ApplyHit が掛ける）。</summary>
        float PurifyDamageScale(IHittable target)
        {
            if (_purifyInBurst || !PurifyOn) return 1f;
            int lv = _perks.LevelOf(PerkIds.PurifyJudgment);
            return lv <= 0 ? 1f : PerkEffects.PurifyDamageScale(lv, _purify.MarksOf(target, Time.time) > 0);
        }

        const float PurifyFinisherRadius = 10f;

        /// <summary>聖印波動（通常特殊）：周囲 7.0m へ蒼金の聖印衝撃波を広げ、範囲全員へダメージ 24＋聖印 2 刻印（既存印は即起爆連鎖）。</summary>
        void PurifySealWave(float now)
        {
            Vector3 origin = _view.CharacterPosition;
            const float radius = 7.0f;
            _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Wave, origin, radius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, radius, 0f, 0f, 0.24f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Spin, origin, _view.CharacterForward, radius, 0f, 0f, 0.14f, false));
            _view.GatherTargets(origin + Vector3.up, radius, crowdOnly: false, _purifyHits);
            int id = --_strikeSerial;
            _purifyInBurst = true;
            for (int i = 0; i < _purifyHits.Count; i++)
            {
                var c = _purifyHits[i];
                if (c.Target == null) continue;
                _purifyCands[c.Target] = c;
                _purify.AddNormalHit(c.Target, now, 2);
                ApplyHit(c, id, 24f, origin, Flat(c.Point - origin), 4, false, false, false,
                         useRegistry: false, technique: true, shape: HitShape.Blast, special: true, quiet: true, noFreeze: true);
            }
            _purifyInBurst = false;
        }

        /// <summary>
        /// 審判の光柱（強化特殊）：周囲 10m 内の聖印持ち全員（いなければ最寄り最大 5 体へ即 2 印刻んでから）の頭上から
        /// 極太の蒼金光柱を同時落下させ、一斉起爆＆大ダメージ（ボスには体勢 12% 削り）。
        /// </summary>
        void PurifyBeforeStrike(int skillIndex)
        {
            if (_purifyFinisherDone || !PurifySetActive || skillIndex != SpecialSets.Default.Ex.SkillIndex) return;
            _purifyFinisherDone = true;
            int lv = Mathf.Max(1, _perks.LevelOf(PerkIds.PurifyFinisher));
            float now = Time.time;
            Vector3 origin = _view.CharacterPosition;
            _purifyList.Clear();
            foreach (var kv in _purifyCands)
            {
                if (_purify.MarksOf(kv.Key, now) <= 0) continue;
                Vector3 d = PurifyTargetPosition(kv.Key, kv.Value) - origin; d.y = 0f;
                if (d.sqrMagnitude <= PurifyFinisherRadius * PurifyFinisherRadius) _purifyList.Add(kv.Key);
            }
            // 周囲にまだ印が付いていない場合でも不発にせず、10m 以内の敵（最大 5 体）へ即座に聖印を刻んで審判の光柱を落とす！
            if (_purifyList.Count == 0)
            {
                _view.GatherTargets(origin + Vector3.up, PurifyFinisherRadius, crowdOnly: false, _purifyHits);
                for (int i = 0; i < _purifyHits.Count && _purifyList.Count < 5; i++)
                {
                    var c = _purifyHits[i];
                    if (c.Target == null || _purifyList.Contains(c.Target)) continue;
                    _purifyCands[c.Target] = c;
                    _purify.AddNormalHit(c.Target, now, 2);
                    _purifyList.Add(c.Target);
                }
            }
            // 対象全員の頭上から極太の蒼金光柱を同時落下！
            int pillarCount = 0;
            for (int i = 0; i < _purifyList.Count; i++)
            {
                var target = _purifyList[i];
                if (!_purifyCands.TryGetValue(target, out var cand)) continue;
                Vector3 pos = PurifyTargetPosition(target, cand);
                if (pillarCount++ < 8)
                {
                    _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, pos, Vector3.forward, 2.4f, 0f, 0f, 0.16f, false));
                    _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Burst, pos + Vector3.up, 4.5f));
                }
                if (!(target is ICrowdTarget) && target is IPoiseBreakable pb) pb.BreakPoiseRatio(0.12f);
            }
            _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Wave, origin, PurifyFinisherRadius));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, PurifyFinisherRadius, 0f, 0f, 0.36f, false));
            _purify.QueueFinisher(_purifyList, now, _perks.LevelOf(PerkIds.PurifyFinisher) > 0 ? lv : 0);
        }

        // ---------------------------------------------------------------- 弾け

        void PurifyProcessBurst(in PurifyBurst<IHittable> burst, float now)
        {
            if (!_purifyCands.TryGetValue(burst.Target, out var cand)) return;
            Vector3 pos = PurifyTargetPosition(burst.Target, cand);
            Vector3 chest = pos + Vector3.up * 1.0f;
            PurifyBurstCount++;
            _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Burst, chest, PerkEffects.PurifyChainRadius));

            // 聖印起爆：ボスへは 90 ダメージ＋体勢 8% 削り、雑魚へは 45 ダメージ＋周囲 4.5m へ蒼金の爆発スプラッシュ（28 ダメ＋吹き飛ばし）。
            Vector3 origin = _view.CharacterPosition;
            Vector3 dir = Flat(chest - origin);
            bool isBoss = !(burst.Target is ICrowdTarget);
            float burstDmg = isBoss ? 90f : Mathf.Max(45f, burst.Damage);
            if (isBoss && burst.Target is IPoiseBreakable pb) pb.BreakPoiseRatio(0.08f);
            ApplyHit(cand, --_strikeSerial, burstDmg, origin, dir, 4, !isBoss, false, false, useRegistry: false, technique: true, shape: HitShape.Blast, quiet: true, noFreeze: true);

            // 雑魚起爆時は周囲 4.5m の群れにも蒼金の爆発スプラッシュを飛ばして爽快に吹き飛ばす。
            if (!isBoss)
            {
                int splashId = --_strikeSerial;
                _view.GatherTargets(chest, 4.5f, crowdOnly: true, _purifyHits);
                for (int i = 0; i < _purifyHits.Count; i++)
                {
                    var sc = _purifyHits[i];
                    if (ReferenceEquals(sc.Target, burst.Target)) continue;
                    ApplyHit(sc, splashId, 28f, chest, Flat(sc.Point - chest), 4, true, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Blast, quiet: true, noFreeze: true);
                }
            }

            // 浄化の恵み：弾けるたびに最大 HP の 2/3% 回復。
            int graceLv = _perks.LevelOf(PerkIds.PurifyGrace);
            if (graceLv > 0 && !_health.IsDead.CurrentValue)
            {
                float before = _health.Hp.CurrentValue;
                _health.Heal(_view.DamageSettings.MaxHp * PerkEffects.PurifyBurstHeal(graceLv), _view.DamageSettings);
                PurifyHealed += Mathf.Max(0f, _health.Hp.CurrentValue - before);
            }

            // 祓いの大断：予約で弾けた敵 1 体ごとに特殊ゲージを返す。
            if (burst.Gauge > 0) _resources.AddSpecial(burst.Gauge, _view.ResourceSettings);

            // 連なる祓い：弾けた所の 4m に印を移す（移した印は連鎖しない＝PurifyField が canTransfer を管理）。
            int chainLv = _perks.LevelOf(PerkIds.PurifyChain);
            if (chainLv > 0 && burst.CanTransfer)
            {
                _view.GatherTargets(pos + Vector3.up, PerkEffects.PurifyChainRadius, crowdOnly: false, _purifyHits);
                _purifyList.Clear();
                for (int i = 0; i < _purifyHits.Count; i++)
                {
                    var c = _purifyHits[i];
                    if (c.Target == null || c.Target == burst.Target || _purifyList.Contains(c.Target)) continue;
                    _purifyCands[c.Target] = c;
                    _purifyList.Add(c.Target);
                }
                _purify.Transfer(burst, _purifyList, now, chainLv);
            }

            // 極み：浄化の波。
            if (PerkEffects.PurifyMastery(_perks.Build.CurrentValue)) PurifyWave(pos, now);
        }

        /// <summary>極みの浄化の波：弾けた所の 8m で、帯電・霧隠れ・体勢の守りを 5 秒剥がし、最大 HP の 5% を回復（6 秒に 1 回）。</summary>
        void PurifyWave(Vector3 center, float now)
        {
            _view.GatherTargets(center + Vector3.up, PerkEffects.PurifyWaveRadius, crowdOnly: false, _purifyHits);
            _purifyList.Clear();
            for (int i = 0; i < _purifyHits.Count; i++)
            {
                var t = _purifyHits[i].Target;
                if (t != null && !_purifyList.Contains(t)) _purifyList.Add(t);
            }
            if (!_purifyMastery.TryWave(true, now, _purifyList, t => t is IRedPowered r ? r.RedPowers : PurifyRedPower.None, _purifyWave, out float healRatio)) return;
            PurifyWaveCount++;
            for (int i = 0; i < _purifyWave.Count; i++)
            {
                var (target, powers, seconds) = _purifyWave[i];
                if (target is IRedPowered r)
                {
                    r.SuppressRedPower(powers, seconds);
                    if (target is IFrostable f)
                        _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Strip, f.FrostPosition + Vector3.up * 1.2f));
                }
            }
            if (!_health.IsDead.CurrentValue)
            {
                float before = _health.Hp.CurrentValue;
                _health.Heal(_view.DamageSettings.MaxHp * healRatio, _view.DamageSettings);
                PurifyHealed += Mathf.Max(0f, _health.Hp.CurrentValue - before);
            }
            _combatEvents.PublishPurifyCue(new PurifyCue(PurifyCueKind.Wave, center, PerkEffects.PurifyWaveRadius));
        }

        // ---------------------------------------------------------------- 計測・確認用（エディタの確認メニュー・テストが使う）

        /// <summary>【確認用】周りの敵に印を足す（5 つで弾ける）。戻り値は足した敵の数。</summary>
        public int DebugPurifyMarkAround(float radius, int marks)
        {
            if (!_perks.Enabled) return 0;
            var list = new List<BladeHitCandidate>();
            _view.GatherTargets(_view.CharacterPosition + Vector3.up, radius, crowdOnly: false, list);
            for (int i = 0; i < list.Count; i++)
            {
                _purifyCands[list[i].Target] = list[i];
                for (int m = 0; m < marks; m++) _purify.AddNormalHit(list[i].Target, Time.time, 1);
            }
            return list.Count;
        }

        /// <summary>【確認用】周りの敵に特殊攻撃の当たり（印 +2 で弾ける）を与える。</summary>
        public int DebugPurifySpecialAround(float radius)
        {
            if (!_perks.Enabled) return 0;
            var list = new List<BladeHitCandidate>();
            _view.GatherTargets(_view.CharacterPosition + Vector3.up, radius, crowdOnly: false, list);
            for (int i = 0; i < list.Count; i++) { _purifyCands[list[i].Target] = list[i]; _purify.AddSpecialHit(list[i].Target, Time.time); }
            return list.Count;
        }
    }
}

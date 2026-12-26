using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// PlayerPresenter のうち「炎（Fire）ビルド」の効果をまとめた部分（partial。天空は Perks.cs、残光は Afterglow.cs、氷は Frost.cs、灯の精は Wisp.cs、狂戦士は Berserk.cs、雷は Thunder.cs）。
    ///
    /// 【役割分担】炎上の表・地面の炎・爆発の順番待ちは Perks/FireLogic.cs の純粋クラス（テスト済み）、数値は FireRules。
    /// ここは「それを実際の当たり判定・ダメージ・見た目の合図（FireCue）にする」だけ。見た目は BuildVisuals が合図を受けて出す（橙と金の炎）。
    ///
    /// 流れ（Docs/Perks.md §2 炎）：
    ///   炎上 … スキル・特殊攻撃・強化特殊攻撃・ブレイズストーム（技の当たり）が敵を燃やす（ApplyHit の最後で FireOnHit）。4 秒・0.5 秒ごとに 3 ダメージ。当て直すと時間が戻るだけ（重ならない）。
    ///   継続ダメージ … 毎フレームの TickFire が時刻の来た敵へ「静かな当たり」（quiet＝ヒットストップ・画面の演出・ヒット数なし。特殊ゲージ・必殺ゲージも溜めない）を入れる。
    ///   爆発 … 炎上したまま倒れた雑魚（IsAlive が false になったのを毎フレーム見て検出。死亡処理には触らない）は爆ぜて、周り 3m に 10 ダメージ＋炎上を移す。
    ///          1 フレームに 4 個まで（連鎖が見える・固まらない）。ボスは燃えるが爆発しない（IFrostable ではないので死亡検出の対象外）。
    ///   炎の線 … 特殊攻撃（ブレイズスラッシュ）の斬りで前の地面に 6m・3 秒。立っている敵を 0.5 秒ごとに燃やす。
    ///   火柱 … 強化特殊攻撃の突きで半径 4m に一撃＋炎の床（2.5m・2 秒）。極み（炎 4 枚）はスキルの着弾点に火柱（2.5m・3 秒・同時 3 本・1.5 秒に 1 回）。
    ///   残り火の舞 175 … ブレイズストーム後、周りに残り火が 6/10 秒付いて回り、近づく敵を燃やす。
    ///   燃える気力 174 … 技が炎上中の敵に当たるたびに気力（1 つの技で上限あり）。火の勢い 176 … 燃えている敵がいる間、特殊ゲージの溜まり 1.3/1.6 倍（Berserk.cs の心得の行で掛ける）。
    ///
    /// 【炎上の判定は「技」だけ】ApplyHit の technique かつスキル番号が 0 でない時。□ の通常攻撃・強攻撃では燃えない（ビルドの主役は技）。
    /// 【DoT が敵をのけぞらせる】雑魚の被弾の反応は ReceiveHit の中で決まる（Grunt 側は触らない方針）ので、継続ダメージも軽いのけぞりになる。燃えている雑魚が攻めにくくなる＝炎の長所として許容。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly BurnField<IHittable> _burn = new BurnField<IHittable>();
        readonly FireZoneSet _fireZones = new FireZoneSet();
        readonly ExplosionQueue _fireQueue = new ExplosionQueue();
        readonly FireMasteryState _fireMastery = new FireMasteryState();
        readonly FireSpiritBudget _fireSpirit = new FireSpiritBudget();
        readonly List<IHittable> _fireDue = new List<IHittable>();
        readonly List<IHittable> _fireEnded = new List<IHittable>();
        readonly List<IHittable> _fireList = new List<IHittable>();
        readonly List<int> _fireZoneDue = new List<int>();
        readonly List<BladeHitCandidate> _fireHits = new List<BladeHitCandidate>();
        readonly HashSet<IHittable> _fireSeen = new HashSet<IHittable>();
        bool _fireInHit;          // 継続ダメージ・爆発の ApplyHit の中（再入しない）
        int _firePrevSkill;       // ブレイズストームの終わり検出用
        float _fireIgniteCueAt;   // 炎上の火花の間引き（実時間）
        float _fireTickCueAt;     // 継続ダメージの火の粉の間引き（実時間）

        /// <summary>【計測・テスト】炎上させた回数・継続ダメージを入れた回数・爆発した回数（累計）。</summary>
        public int FireIgniteCount { get; private set; }
        public int FireTickCount { get; private set; }
        public int FireExplosionCount { get; private set; }
        public int FireZoneMasteryCount { get; private set; }
        /// <summary>【計測】今燃えている相手の数・地面の炎の数。</summary>
        public int FireBurningNow => _burn.Count;
        public int FireZonesNow => _fireZones.Count;
        public bool FireIsBurning(IHittable t) => _burn.IsBurning(t);

        /// <summary>炎の仕組みが働いているか：強化が有効で、炎の特殊攻撃を選んでいる、または炎のカードを 1 枚でも持っている。</summary>
        bool FireOn => _perks.Enabled && (_perks.CurrentSpecialSetId == "fire" || _perks.Build.CurrentValue.Count(PerkFamily.Fire) > 0);

        /// <summary>火の勢い（176）：燃えている敵がいる間の特殊ゲージの倍率。Berserk.cs の心得の行が掛ける。</summary>
        float FireSpecialGainScale() =>
            _perks.Enabled && _burn.Count > 0 ? FireRules.SpecialGainWhileBurning(_perks.LevelOf(PerkIds.FireMomentum)) : 1f;

        // ---------------------------------------------------------------- 毎フレーム

        /// <summary>毎フレーム（TickPerks の最後）：継続ダメージ・死亡の検出と爆発・地面の炎・残り火の舞。</summary>
        void TickFire()
        {
            if (!_perks.Enabled)
            {
                if (_burn.Count > 0 || _fireZones.Count > 0) ClearFire();
                return;
            }
            float now = Time.time;
            if (_health.IsDead.CurrentValue) { if (_burn.Count > 0 || _fireZones.Count > 0) ClearFire(); return; }

            // ブレイズストームが終わった：残り火の舞（175）を始める。
            int skill = _model.SkillIndex.CurrentValue;
            if (_firePrevSkill == PlayerModel.UltimateSkillIndex && skill != PlayerModel.UltimateSkillIndex) FireEmberDanceBegin(now);
            _firePrevSkill = skill;

            // 1) 継続ダメージ。時刻の来た敵へ静かな当たり（3 ダメージ）。
            _burn.Tick(now, _fireDue, _fireEnded);
            for (int i = 0; i < _fireDue.Count; i++) FireTickDamage(_fireDue[i]);
            // 燃え尽きたとき既に倒れていた雑魚も爆発する（燃え尽きと死亡が同じフレームでも取りこぼさない）。
            for (int i = 0; i < _fireEnded.Count; i++)
                if (_fireEnded[i] is IFrostable f && !f.IsAlive) _fireQueue.Enqueue(f.FrostPosition);

            // 2) 炎上したまま倒された雑魚を検出して爆発の順番待ちへ（死亡処理に手を入れず、生死を毎フレーム見る）。
            _burn.CopyBurning(_fireList);
            for (int i = 0; i < _fireList.Count; i++)
            {
                if (_fireList[i] is IFrostable f && !f.IsAlive)
                {
                    _fireQueue.Enqueue(f.FrostPosition);
                    _burn.Remove(_fireList[i]);
                }
            }

            // 3) 地面の炎（炎の線・火柱の床・極みの火柱・残り火の舞）。
            _fireZones.MoveFollowers(_view.CharacterPosition);
            _fireZones.Tick(now, _fireZoneDue);
            for (int i = 0; i < _fireZoneDue.Count; i++) FireZoneIgnite(_fireZoneDue[i]);

            // 4) 爆発（1 フレームに 4 個まで）。
            int taken = 0;
            while (_fireQueue.TryDequeue(taken, out Vector3 pos)) { taken++; FireExplode(pos); }

            // 5) 燃えている最中の見た目（体の色・体から上がる炎）。
            TickBurnLook();
        }

        // ---------------------------------------------------------------- 燃えている最中の見た目（体の橙のちらつき・体から上がる炎）
        // 状態は _burn が持つ。ここは毎フレーム「燃えている相手」を見て、①新しく燃えた/燃え終わった相手の体の色を切り替え（IBurnLook）
        // ②1 フレームに最大 BurnCuesPerFrame 体ぶんだけ炎の合図を出す（順番に回す＝30 体燃えていても粒の数が一定で重くならない）。
        const int BurnCuesPerFrame = 4;
        readonly HashSet<IBurnLook> _burnLooked = new HashSet<IBurnLook>();
        readonly HashSet<IBurnLook> _burnNow = new HashSet<IBurnLook>();
        readonly List<IBurnLook> _burnGone = new List<IBurnLook>();
        int _burnRoundRobin;

        void TickBurnLook()
        {
            _burn.CopyBurning(_fireList);
            _burnNow.Clear();
            for (int i = 0; i < _fireList.Count; i++)
                if (_fireList[i] is IBurnLook b) { _burnNow.Add(b); if (_burnLooked.Add(b)) b.SetBurning(true); }
            _burnGone.Clear();
            foreach (var b in _burnLooked) if (!_burnNow.Contains(b)) _burnGone.Add(b);
            for (int i = 0; i < _burnGone.Count; i++) { _burnGone[i].SetBurning(false); _burnLooked.Remove(_burnGone[i]); }

            int n = _fireList.Count;
            if (n == 0) return;
            int budget = Mathf.Min(BurnCuesPerFrame, n);
            for (int k = 0; k < budget; k++)
            {
                var t = _fireList[_burnRoundRobin++ % n];
                Vector3 p; float spread = 0f;
                if (t is IBurnLook b && b.TryGetFirePoint(out p)) { }
                else if (_burn.TryGetPosition(t, out p)) spread = 0.7f; // ボス・機騎士：体が大きいので周りへばらす
                else continue;
                _combatEvents.PublishFireCue(new FireCue(FireCueKind.Burning, p, default, spread));
            }
        }

        void ResetBurnLooks()
        {
            foreach (var b in _burnLooked) b.SetBurning(false);
            _burnLooked.Clear();
        }

        void ClearFire()
        {
            // 燃えている雑魚の見た目は合図で出すだけ（雑魚側に状態は無い）ので、表を空にするだけでよい。
            _burn.Clear(); _fireZones.Clear(); _fireQueue.Clear();
            ResetBurnLooks();
        }

        // ---------------------------------------------------------------- きっかけ

        /// <summary>スキル（特殊攻撃）が始まった瞬間：燃える気力の「1 つの技の上限」を数え直す。</summary>
        void FireOnSkillStart(int skillIndex)
        {
            _fireSpirit.Reset();
        }

        /// <summary>
        /// ApplyHit が当たりを受理した直後：技の当たりなら敵を燃やす。燃えている敵への当たりなら燃える気力で気力を返す。
        /// 継続ダメージ・爆発（quiet）では呼ばれても何もしない。
        /// </summary>
        void FireOnHit(in BladeHitCandidate candidate, bool technique, bool quiet)
        {
            if (_fireInHit || quiet || !technique || !FireOn) return;
            if (_model.SkillIndex.CurrentValue <= 0) return;
            bool was = _burn.IsBurning(candidate.Target);
            FireIgnite(candidate.Target, candidate.Point);
            if (was)
            {
                int lv = _perks.LevelOf(PerkIds.BurningSpirit);
                float give = _fireSpirit.Take(FireRules.SpiritPerHit(lv), FireRules.SpiritCap(lv));
                if (give > 0f) _resources.AddSpirit(give, _view.ResourceSettings);
            }
        }

        /// <summary>敵を燃やす（炎上の長さは 長い炎上 172 の段階で変わる）。新しく燃えた時だけ火花の合図。</summary>
        void FireIgnite(IHittable target, Vector3 point)
        {
            if (target == null) return;
            if (target is IFrostable f) { if (!f.IsAlive) return; point = f.FrostPosition + Vector3.up; }
            float seconds = FireRules.BurnSecondsFor(_perks.LevelOf(PerkIds.LongBurn));
            if (!_burn.Ignite(target, Time.time, seconds, point)) return;
            FireIgniteCount++;
            if (Time.unscaledTime >= _fireIgniteCueAt)
            {
                _fireIgniteCueAt = Time.unscaledTime + 0.04f;
                _combatEvents.PublishFireCue(new FireCue(FireCueKind.Ignite, point));
            }
        }

        // ---------------------------------------------------------------- 継続ダメージ・爆発

        /// <summary>燃えている 1 体へ継続ダメージ（静かな当たり）。受けられない状態になったら燃え終わりにする。</summary>
        void FireTickDamage(IHittable t)
        {
            Vector3 pos;
            if (t is IFrostable f)
            {
                if (!f.IsAlive) return; // 倒れた者の爆発は検出側が処理する
                pos = f.FrostPosition + Vector3.up;
                _burn.SetPosition(t, pos);
            }
            else if (!_burn.TryGetPosition(t, out pos)) return;

            if (FireApplyQuietHit(new BladeHitCandidate(t, pos), FireRules.TickDamage, HitShape.Slash))
            {
                FireTickCount++;
                if (Time.unscaledTime >= _fireTickCueAt)
                {
                    _fireTickCueAt = Time.unscaledTime + 0.08f;
                    _combatEvents.PublishFireCue(new FireCue(FireCueKind.Tick, pos));
                }
            }
            else _burn.Remove(t); // 無敵・倒れた・消えた（ボスの演出中など）＝燃え終わり
        }

        /// <summary>
        /// 炎のダメージ 1 回分（技あつかい＝大盾に弾かれない・quiet＝ヒットストップも画面の演出もヒット数も無い）。受理されたら true。
        /// ultimate=true にして必殺ゲージを溜めない、special=true にして特殊ゲージも溜めない（燃やし続けるだけでゲージが溜まる抜け道を塞ぐ）。
        /// </summary>
        bool FireApplyQuietHit(in BladeHitCandidate c, float damage, HitShape shape, bool noReaction = true)
        {
            Vector3 origin = _view.CharacterPosition;
            _fireInHit = true;
            ApplyHit(c, --_strikeSerial, damage, origin, Flat(c.Point - origin), 4, false, false, true, useRegistry: false, technique: true,
                     shape: shape, special: true, quiet: true, noFreeze: true, chill: 0f, noReaction: noReaction);
            _fireInHit = false;
            return _wispApplyAccepted;
        }

        /// <summary>炎上したまま倒れた雑魚の爆発：周り 3m（爆ぜる広がり 173 で 4.5m）の雑魚へ 10 ダメージ（段階 2 は 1.5 倍）＋炎上を移す。</summary>
        void FireExplode(Vector3 center)
        {
            FireExplosionCount++;
            int lv = _perks.LevelOf(PerkIds.BurstSpread);
            float radius = FireRules.ExplosionRadius(lv);
            float damage = FireRules.ExplosionDamage(lv);
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.Explosion, center, default, radius));

            _view.GatherTargets(center + Vector3.up, radius, crowdOnly: true, _fireHits);
            _fireSeen.Clear();
            for (int i = 0; i < _fireHits.Count; i++)
            {
                var c = _fireHits[i];
                if (!_fireSeen.Add(c.Target)) continue; // 1 体に食らい判定が複数あっても 1 回
                if (c.Target is IFrostable f && !f.IsAlive) continue;
                // 爆発は 1 回きりの出来事なので反応あり（のけぞらせる）。tick だけが反応なし。
                bool ok = FireApplyQuietHit(c, damage, HitShape.Blast, noReaction: false);
                if (ok) FireIgnite(c.Target, c.Point); // 倒れた者には移らない（FireIgnite が生死を見る）
            }
        }

        // ---------------------------------------------------------------- 地面の炎

        /// <summary>地面の炎 1 つの時刻が来た：その中に立つ敵を燃やす（ダメージは継続ダメージが入れる）。</summary>
        void FireZoneIgnite(int zoneIndex)
        {
            var z = _fireZones[zoneIndex];
            Vector3 mid = (z.A + z.B) * 0.5f;
            float reach = (z.B - z.A).magnitude * 0.5f + z.Radius;
            _view.GatherTargets(mid + Vector3.up, reach, crowdOnly: false, _fireHits);
            _fireSeen.Clear();
            for (int i = 0; i < _fireHits.Count; i++)
            {
                var c = _fireHits[i];
                if (!_fireSeen.Add(c.Target)) continue;
                Vector3 p = c.Target is IFrostable f ? f.FrostPosition : c.Point;
                if (!_fireZones.Contains(zoneIndex, p)) continue;
                FireIgnite(c.Target, c.Point);
            }
        }

        /// <summary>ブレイズスラッシュ：前の地面に 6m・3 秒の炎の線。</summary>
        void FireAddLine(Vector3 origin, Vector3 forward)
        {
            float now = Time.time;
            // ブレイズスラッシュは跳びながら斬る技で、斬った瞬間のプレイヤーは宙にいる（高さ約 1.4m）。線は地面に引く。
            if (Physics.Raycast(origin + Vector3.up * 0.5f, Vector3.down, out var gh, 4f, ~0, QueryTriggerInteraction.Ignore)) origin = gh.point;
            Vector3 a = origin + forward * 1.2f, b = a + forward * FireRules.LineLength;
            _fireZones.Add(a, b, FireRules.LineHalfWidth, now, FireRules.LineSeconds, 0);
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.Line, a, b, FireRules.LineSeconds));
        }

        /// <summary>火柱（強化特殊攻撃）：突いた所に炎の床（2 秒）と立ち上る炎。一撃のダメージは技の一撃（周り 4m）が入れる。</summary>
        void FireAddPillar(Vector3 center)
        {
            _fireZones.Add(center, center, FireRules.PillarZoneRadius, Time.time, FireRules.PillarZoneSeconds, 1);
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.Pillar, center, default, FireRules.PillarRadius));
        }

        /// <summary>極みの火柱：スキルの着弾点に 3 秒。冷却と同時数で抑える。出せたら true。</summary>
        bool FireAddMasteryPillar(Vector3 center)
        {
            if (!_fireMastery.TryUse(Time.time, _fireZones.CountOfKind(2))) return false;
            _fireZones.Add(center, center, FireRules.MasteryRadius, Time.time, FireRules.MasterySeconds, 2);
            FireZoneMasteryCount++;
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.Pillar, center, default, FireRules.MasteryRadius * 1.4f));
            return true;
        }

        /// <summary>紅蓮三連波（通常特殊）：前方 3 方向（-22°/0°/+22°）へ貫通する火炎斬撃波を一斉発射し、通った全員を即炎上させる。</summary>
        void FireTripleWave(Vector3 origin, Vector3 forward)
        {
            FireAddLine(origin, forward);
            Vector3 start = origin + Vector3.up * 0.4f + forward * 0.8f;
            float[] angles = { -22f, 0f, 22f };
            // 3 本で同じ HitId を共有し、至近距離の同じ敵（特にボス）へ 3 重ヒットして過剰火力になるのを防ぐ。
            int sharedWaveId = --_strikeSerial;
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angles[i], 0f) * forward;
                _waves.Add(new SlashWave
                {
                    Position = start,
                    Direction = dir,
                    Remaining = 9.5f,
                    Speed = 24f,
                    HalfWidth = 1.4f,
                    Damage = 18f,
                    Id = sharedWaveId,
                    Ultimate = false,
                    Special = true,
                    Launch = false,
                });
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.SlashWave, start, dir, 1.4f, 9.5f, 24f, 0.14f, false));
            }
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.Explosion, origin + forward * 2.2f, default, 4.5f));
            // 扇状の炎上を確実に付与するため、前方 8.5m 扇内の敵へも即炎上を乗せる。
            _view.GatherTargets(origin + Vector3.up, 8.5f, crowdOnly: false, _fireHits);
            _fireSeen.Clear();
            for (int i = 0; i < _fireHits.Count; i++)
            {
                var c = _fireHits[i];
                if (!_fireSeen.Add(c.Target)) continue;
                Vector3 to = Flat(c.Point - origin);
                if (to.sqrMagnitude > 0.04f && Vector3.Dot(forward, to.normalized) < 0.65f) continue;
                FireIgnite(c.Target, c.Point);
            }
        }

        /// <summary>業火連爆（強化特殊）：周囲 9m の敵（最大 5 体）の足元へ巨大な火柱を連続噴出＋自分中心 7.5m の特大炎爆！</summary>
        void FireInfernoVolley(Vector3 origin)
        {
            float now = Time.time;
            // 1) 周囲 9m からターゲットを最大 5 体選び、足元へ巨大な火柱を噴き上げる（敵が少なければ周囲 5 方向へ噴出）。
            _view.GatherTargets(origin + Vector3.up, 9.0f, crowdOnly: false, _fireHits);
            var centers = new List<Vector3>(5);
            _fireSeen.Clear();
            for (int i = 0; i < _fireHits.Count && centers.Count < 5; i++)
            {
                var c = _fireHits[i];
                if (!_fireSeen.Add(c.Target)) continue;
                Vector3 p = c.Target is IFrostable f ? f.FrostPosition : new Vector3(c.Point.x, origin.y, c.Point.z);
                bool tooClose = false;
                for (int k = 0; k < centers.Count; k++)
                    if (Flat(centers[k] - p).sqrMagnitude < 2.2f * 2.2f) { tooClose = true; break; }
                if (!tooClose) centers.Add(p);
            }
            for (int i = centers.Count; i < 5; i++)
            {
                float rad = (i * 72f) * Mathf.Deg2Rad;
                centers.Add(origin + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * 4.5f);
            }
            int pillarStrikeId = --_strikeSerial;
            // 複数火柱が重なっても同じ敵（特にボス）へ多重ヒットしないよう 1 体 1 ヒット上限にする。
            var hitByPillar = new HashSet<IHittable>();
            for (int i = 0; i < centers.Count; i++)
            {
                Vector3 p = centers[i];
                _fireZones.Add(p, p, 3.6f, now, FireRules.PillarZoneSeconds, 1);
                _combatEvents.PublishFireCue(new FireCue(FireCueKind.Pillar, p, default, 4.5f));
                _combatEvents.PublishFireCue(new FireCue(FireCueKind.Explosion, p, default, 4.2f));
                _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Pillar, p, Vector3.forward, 2.8f, 0f, 0f, 0.16f, false));
                _view.GatherTargets(p + Vector3.up, 4.2f, crowdOnly: false, _fireHits);
                for (int j = 0; j < _fireHits.Count; j++)
                {
                    var hc = _fireHits[j];
                    if (!hitByPillar.Add(hc.Target)) continue;
                    ApplyHit(hc, pillarStrikeId, 24f, p, Flat(hc.Point - p), 4, true, false, false,
                             useRegistry: false, technique: true, shape: HitShape.Blast, special: true, quiet: true, noFreeze: true);
                    FireIgnite(hc.Target, hc.Point);
                }
            }
            // 2) 自分中心 7.5m へ特大の大炎爆（吹き飛ばし＋大衝撃波＋炎爆リング）！
            PerkBlast(7.5f, 32f, launch: true, SkillFxKind.Shockwave, 0.42f, HitShape.Blast);
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.Explosion, origin, default, 7.5f));
        }

        /// <summary>
        /// ExecuteStrike の最後：紅蓮三連波（Charge16）＝3 方向貫通火炎波、業火連爆（Charge17）＝5 連火柱＋7.5m 大炎爆、
        /// 極みならほかのスキルの円（着弾の衝撃波）にも火柱。分身（echo）は出さない。
        /// </summary>
        void FireOnStrike(in SkillStrike strike, Vector3 origin, Vector3 forward, Vector3 center, bool echo)
        {
            if (echo || !FireOn) return;
            int skill = _model.SkillIndex.CurrentValue;
            if (skill <= 0) return;
            if (skill == SpecialSets.FireSlashSkillIndex)
            {
                if (strike.Shape == SkillShape.Fan) FireTripleWave(origin, forward);
            }
            else if (skill == SpecialSets.FirePillarSkillIndex)
            {
                if (strike.Shape == SkillShape.Circle) FireInfernoVolley(origin);
            }
            else if (strike.Shape == SkillShape.Circle && PerkEffects.FireMastery(_perks.Build.CurrentValue))
            {
                FireAddMasteryPillar(center);
            }
        }

        // ---------------------------------------------------------------- 残り火の舞

        /// <summary>ブレイズストームの後：周りに残り火が付いて回る（6 秒／10 秒）。近づく敵を燃やす。</summary>
        void FireEmberDanceBegin(float now)
        {
            if (!FireOn) return;
            float seconds = FireRules.EmberDanceSeconds(_perks.LevelOf(PerkIds.EmberDance));
            if (seconds <= 0f) return;
            _fireZones.RemoveFollowers();
            Vector3 p = _view.CharacterPosition;
            _fireZones.Add(p, p, FireRules.EmberDanceRadius, now, seconds, 3, follow: true);
            _combatEvents.PublishFireCue(new FireCue(FireCueKind.EmberDance, p, default, FireRules.EmberDanceRadius));
        }

        // ---------------------------------------------------------------- 計測・確認用（エディタの確認メニュー・テストが使う）

        /// <summary>【確認用】周りの敵を燃やす（技の当たりを経由しない）。燃やした数。</summary>
        public int DebugIgniteAround(float radius)
        {
            if (!_perks.Enabled) return 0;
            _view.GatherTargets(_view.CharacterPosition + Vector3.up, radius, crowdOnly: false, _fireHits);
            _fireSeen.Clear();
            int n = 0;
            for (int i = 0; i < _fireHits.Count; i++)
                if (_fireSeen.Add(_fireHits[i].Target)) { FireIgnite(_fireHits[i].Target, _fireHits[i].Point); n++; }
            return n;
        }

        /// <summary>【確認用】炎の線を今すぐ前に置く。</summary>
        public void DebugFireLine() { FireAddLine(_view.CharacterPosition, Flat(_view.CharacterForward).normalized); }

        /// <summary>【確認用】火柱を前 2.8m に置く（一撃のダメージは入らない＝炎の床だけ）。</summary>
        public void DebugFirePillar() { FireAddPillar(_view.CharacterPosition + Flat(_view.CharacterForward).normalized * 2.8f); }

        /// <summary>【確認用】極みの火柱を今すぐ前 2.8m に置く（冷却・同時数は守る）。</summary>
        public bool DebugFireMasteryPillar() => FireAddMasteryPillar(_view.CharacterPosition + Flat(_view.CharacterForward).normalized * 2.8f);

        /// <summary>【確認用】周りの燃えている雑魚を 1 体倒す（爆発を試す）。倒した数。</summary>
        public int DebugKillOneBurning()
        {
            _burn.CopyBurning(_fireList);
            for (int i = 0; i < _fireList.Count; i++)
            {
                if (_fireList[i] is not IFrostable f || !f.IsAlive) continue;
                var c = new BladeHitCandidate(f, f.FrostPosition + Vector3.up);
                Vector3 origin = _view.CharacterPosition;
                ApplyHit(c, --_strikeSerial, 9999f, origin, Flat(c.Point - origin), 4, false, false, true, useRegistry: false, technique: true,
                         shape: HitShape.Slash, special: true, quiet: true, noFreeze: true, chill: 0f);
                return 1;
            }
            return 0;
        }
    }
}

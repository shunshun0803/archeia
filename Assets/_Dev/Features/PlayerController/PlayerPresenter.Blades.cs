using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 覚醒「灯の刃」（第 1 章の無双 v4。Docs/Notes/MusouCh1.md 1 節）。
    ///
    /// 【なぜ作り直したか】v3 の覚醒「渡り」は □ を押すたびに敵へ瞬間移動して斬った。
    ///   ・□連打で全部片付く（考える所が無い）
    ///   ・プレイヤー本人が飛ぶのでカメラも毎回飛び、「画面が切り替わりすぎ・飛びすぎ」（2026-12-05 試遊）
    /// → 本人は動かさず、周りに浮かぶ灯の刃を飛ばす形にした。手本のイメージは「召喚した刃が周りを舞って戦う」。
    ///
    /// 【2026-12-05 ファンネル型へ作り直し】□ の当たりから刃が追い撃つ形は「プレイヤー本人が振っている」のでイメージと違った。
    ///   → 覚醒中は本人は剣を振らず、刃そのものが敵へ飛んで斬る（「バババババ」）。刃は 9 本＝ビルドの 9 系統。
    /// 【操作】
    ///   □ 長押し：輪の刃を 1 本ずつ連射（TickBladeBarrage）。撃つたびに上半身だけ剣を前へ突き出す（View の BladeCast）。
    ///   □ を離している時：近くの敵へ勝手に迎撃（輪に半分より多く残っている時だけ）。
    ///   △：輪に残っている刃を全部、前方へ扇形に放つ（貫通・吹き飛ばし・技あつかい＝盾や重装も崩れる）。
    ///       刃が全部戻るまで次の △ は撃てない（クールダウン）。
    ///   終わり際（残り 1 秒）：輪にある刃を全部、周りへ降らせる決めの一撃（自動）。
    ///   AwakeningChase（□ の当たりからの追い撃ち）は本人が振らなくなったので今は呼ばれない（渡りと同じく保留で残す）。
    /// 【固い敵】連射は吹き飛ばさない（v3 は覚醒中の当たりを全部吹き飛ばしにしていた）。盾兵・重装兵・隊長は
    ///   体勢や大盾で受け止めるので、崩すのは △ の一斉（技あつかい＋吹き飛ばし）の役目になる。
    /// 【カメラ】瞬間移動もカメラのワープ通知も使わない。刃の見た目は View（AwakeningBladeRing）が動かす。
    /// 【刃の色】共鳴前は 1 本ずつ 9 系統の色、共鳴後は全部その系統の色（AwakeningBladeColors）。
    ///   刃の当たりは技あつかいなので、持っている系統の当たりの効果（氷の冷え・雷の帯電・炎・祓いの印）も ApplyHit が乗せる。
    /// </summary>
    public sealed partial class PlayerPresenter
    {
        readonly TinkerTinker.Grunt.AwakeningBlades _blades = new TinkerTinker.Grunt.AwakeningBlades();
        readonly List<int> _bladeSlots = new List<int>();
        readonly List<BladeHitCandidate> _bladeScan = new List<BladeHitCandidate>();
        readonly List<PendingBladeHit> _pendingBladeHits = new List<PendingBladeHit>();
        int _lastChaseSwing = int.MinValue;
        float _barrageNextAt;   // 次に連射できる時刻
        float _interceptNextAt; // 次に自動で迎撃する時刻
        float _volleyReadyAt;   // △ の一斉／剣嵐のクールダウン（前の刃が全部戻る時刻）
        bool _stormCharging;
        float _stormChargeTime;
        int _barrageCursor;     // 近い順の何体目へ飛ばすか（順番に回す）
        readonly List<KeyValuePair<float, int>> _barrageOrder = new List<KeyValuePair<float, int>>();
        Color[] _bladeColors;
        bool _bladesShown;
        bool _bladeFinisherDone;

#if UNITY_EDITOR
        /// <summary>【デバッグ・エディタのみ】□ 長押しの代わり（入力を流し込めない撮影・計測用）。</summary>
        public bool DebugBladeHold;
        bool _debugVolley;
        /// <summary>【デバッグ・エディタのみ】次の Tick で △ の一斉を撃つ。</summary>
        public void DebugBladeVolley() => _debugVolley = true;
        bool ConsumeDebugVolley() { bool v = _debugVolley; _debugVolley = false; return v; }
#else
        const bool DebugBladeHold = false;
        static bool ConsumeDebugVolley() => false;
#endif

        /// <summary>刃が届いた時に当てる一撃の予約（刃が飛んでいる間は当てない＝見た目と当たりを合わせる）。</summary>
        struct PendingBladeHit
        {
            public BladeHitCandidate Target;
            public float At;
            public int SwingId;
            public float Damage;
            public Vector3 From;
            public bool Heavy; // 一斉・決めの一撃（技あつかい＋吹き飛ばし）
        }

        /// <summary>覚醒の始まり：刃を輪に揃えて見せる。</summary>
        void BeginAwakeningBlades()
        {
            _blades.Reset(Time.time);
            _pendingBladeHits.Clear();
            _bladeFinisherDone = false;
            _lastChaseSwing = int.MinValue;
            _barrageNextAt = _interceptNextAt = _volleyReadyAt = 0f;
            _stormCharging = false;
            _stormChargeTime = 0f;
            _view.SetAwakeningStormCharge(0f);
            _view.ShowAwakeningBlades(true, AwakeningBladeColor());
            _view.SetAwakeningBladeColors(AwakeningBladeColors());
            _bladesShown = true;
        }

        /// <summary>毎フレーム：予約した当たりを出し、終わり際の決めの一撃を出し、覚醒が終わったら刃を消す。</summary>
        void TickAwakeningBlades()
        {
            if (!Awakened)
            {
                _pendingBladeHits.Clear();
                if (_bladesShown) { _view.ShowAwakeningBlades(false, Color.clear); _bladesShown = false; }
                return;
            }
            float now = Time.time;
            for (int i = _pendingBladeHits.Count - 1; i >= 0; i--)
            {
                var h = _pendingBladeHits[i];
                if (now < h.At) continue;
                _pendingBladeHits.RemoveAt(i);
                if (h.Target.Target == null) continue;
                // 刃の当たり：通常攻撃ではない（normalAttack=false）ので、ここから次の追い撃ちは生まれない。
                ApplyHit(h.Target, h.SwingId, h.Damage, h.From, Flat(h.Target.Point - h.From), 4,
                         launch: h.Heavy, normalAttack: false, ultimate: false, technique: h.Heavy, noFreeze: !h.Heavy);
            }
            if (!_bladeFinisherDone && _awakening.Remaining <= TinkerTinker.Grunt.MusouRunRules.AwakeningFinisherSeconds)
            {
                _bladeFinisherDone = true;
                BladeRain();
            }
        }

        /// <summary>□ の当たりから刃を 1 本、近くの別の敵へ飛ばす（1 振りに 1 本まで）。</summary>
        void AwakeningChase(in BladeHitCandidate struck, int swingId)
        {
            if (swingId == _lastChaseSwing) return;
            float now = Time.time;
            if (_blades.ReadyCount(now) <= 0) return;
            Vector3 origin = _view.CharacterPosition;
            float range = TinkerTinker.Grunt.MusouRunRules.AwakeningChaseRange;
            _view.GatherTargets(origin + Vector3.up, range, false, _bladeScan);
            int solid = LayerMask.GetMask("Default", "Environment");
            BladeHitCandidate best = default;
            float bestSq = float.PositiveInfinity;
            foreach (var c in _bladeScan)
            {
                if (c.Target == struck.Target || !(c.Target is ICrowdTarget) || c.Target is IBreakableProp) continue;
                float sq = Flat(c.Point - origin).sqrMagnitude;
                if (sq >= bestSq || sq > range * range) continue;
                if (Physics.Linecast(origin + Vector3.up * 1.2f, c.Point + Vector3.up * 0.3f, solid, QueryTriggerInteraction.Ignore)) continue;
                bestSq = sq;
                best = c;
            }
            // 別の敵がいなければ、今斬った相手へもう一太刀（1 体しかいない時も刃が働いて見えるように）。
            if (best.Target == null) best = struck;
            _lastChaseSwing = swingId;
            float outSec = TinkerTinker.Grunt.MusouRunRules.AwakeningChaseOut;
            float total = outSec + TinkerTinker.Grunt.MusouRunRules.AwakeningChaseBack;
            int slot = _blades.TakeOne(now, now + total);
            if (slot < 0) return;
            _view.LaunchAwakeningBlade(slot, best.Point + Vector3.up * 0.6f, outSec, total, false);
            _pendingBladeHits.Add(new PendingBladeHit
            {
                Target = best, At = now + outSec, SwingId = --_strikeSerial, From = origin,
                Damage = _view.AttackSettings.GetDamage(2) * TinkerTinker.Grunt.MusouRunRules.AwakeningChaseDamage,
            });
        }

        /// <summary>
        /// □：押している間、輪の刃を 1 本ずつ敵へ飛ばす（連射）。押していない時は近くの敵へゆっくり自動で迎撃する。
        /// 撃てるのは輪に戻っている刃だけなので、連射の速さは刃の本数と往復の時間で頭打ちになる（9 本で途切れない）。
        /// </summary>
        void TickBladeBarrage(bool hold)
        {
            float now = Time.time;
            if (hold)
            {
                if (now < _barrageNextAt) return;
                if (FireOneBlade(TinkerTinker.Grunt.MusouRunRules.AwakeningBarrageRange, TinkerTinker.Grunt.MusouRunRules.AwakeningBarrageSpread))
                {
                    _barrageNextAt = now + TinkerTinker.Grunt.MusouRunRules.AwakeningBarrageInterval;
                    _view.PlayBladeCastGesture(); // 剣を前へ突き出す（View 側で続けて押しても動きは途切れない長さにまとめる）
                }
                return;
            }
            // 迎撃：輪に半分より多く残っている時だけ（△ の一斉のために刃を残す）。手の動きは出さない＝「刃が勝手に守る」。
            if (now < _interceptNextAt || _blades.ReadyCount(now) <= TinkerTinker.Grunt.MusouRunRules.AwakeningBladeCount / 2) return;
            _interceptNextAt = now + TinkerTinker.Grunt.MusouRunRules.AwakeningInterceptInterval;
            FireOneBlade(TinkerTinker.Grunt.MusouRunRules.AwakeningInterceptRange, 1);
        }

        /// <summary>刃を 1 本、range 以内の敵へ飛ばす。前にいる敵を優先し、近い順の spread 体に順番に振り分ける。飛ばせたら true。</summary>
        bool FireOneBlade(float range, int spread)
        {
            float now = Time.time;
            if (_blades.ReadyCount(now) <= 0) return false;
            Vector3 origin = _view.CharacterPosition;
            Vector3 forward = Flat(_view.CharacterForward).normalized;
            _view.GatherTargets(origin + Vector3.up, range, false, _bladeScan);
            int solid = LayerMask.GetMask("Default", "Environment");
            _barrageOrder.Clear();
            for (int i = 0; i < _bladeScan.Count; i++)
            {
                var c = _bladeScan[i];
                if (c.Target == null || c.Target is IBreakableProp) continue;
                Vector3 to = Flat(c.Point - origin);
                float d = to.magnitude;
                if (d > range) continue;
                // 後ろの敵は「range 分遠い」あつかい（前にいれば前を撃つ。後ろしかいなければ後ろも撃つ）。
                float score = d + (d > 0.5f && Vector3.Angle(forward, to) > 75f ? range : 0f);
                _barrageOrder.Add(new KeyValuePair<float, int>(score, i));
            }
            if (_barrageOrder.Count == 0) return false;
            _barrageOrder.Sort((a, b) => a.Key.CompareTo(b.Key));
            BladeHitCandidate target = default;
            int pick = Mathf.Min(spread, _barrageOrder.Count);
            for (int tries = 0; tries < pick && target.Target == null; tries++)
            {
                var c = _bladeScan[_barrageOrder[(_barrageCursor++ & 0x7fffffff) % pick].Value];
                if (Physics.Linecast(origin + Vector3.up * 1.2f, c.Point + Vector3.up * 0.3f, solid, QueryTriggerInteraction.Ignore)) continue;
                target = c;
            }
            if (target.Target == null) return false;
            float outSec = TinkerTinker.Grunt.MusouRunRules.AwakeningChaseOut;
            float total = outSec + TinkerTinker.Grunt.MusouRunRules.AwakeningChaseBack;
            int slot = _blades.TakeOne(now, now + total);
            if (slot < 0) return false;
            _view.LaunchAwakeningBlade(slot, target.Point + Vector3.up * 0.6f, outSec, total, false);
            _pendingBladeHits.Add(new PendingBladeHit
            {
                Target = target, At = now + outSec, SwingId = --_strikeSerial, From = origin,
                Damage = _view.AttackSettings.GetDamage(2) * TinkerTinker.Grunt.MusouRunRules.AwakeningBarrageDamage,
            });
            _awakening?.AddStormCharge(0.075f); // 約 14 ヒットで 100% 満タン → △ で「剣嵐」解放
            return true;
        }

        /// <summary>
        /// 覚醒中の △ 入力を処理する：
        /// □ 長押し連射のヒットで「剣嵐チャージ」が 100% に溜まっていれば、△ 一押しで全方位 360° の特大必殺技「剣嵐」を解放！
        /// まだ溜まり切っていない時は素早い前方扇一斉（または長押しチャージ解放）を出す。
        /// </summary>
        void TickBladeStormInput(bool pressed, bool held, float dt)
        {
            // チャージゲージの進み具合を周囲の剣の回転へ常時反映（溜まるほど刃が速く渦巻く）。
            float gauge = _awakening != null ? _awakening.StormCharge : 0f;
            if (pressed && _awakening != null && _awakening.StormReady)
            {
                _awakening.ConsumeStormCharge();
                _stormCharging = false;
                _stormChargeTime = 0f;
                _view.SetAwakeningStormCharge(0f);
                TryBladeStorm(1f);
                return;
            }

            if (pressed && Time.time >= _volleyReadyAt)
            {
                _stormCharging = true;
                _stormChargeTime = 0f;
            }
            if (!_stormCharging)
            {
                _view.SetAwakeningStormCharge(gauge * 0.85f);
                return;
            }
            if (held)
            {
                _stormChargeTime += dt;
                float ratio = Mathf.Max(gauge, Mathf.Clamp01(_stormChargeTime / TinkerTinker.Grunt.MusouRunRules.AwakeningStormMaxCharge));
                _view.SetAwakeningStormCharge(ratio);
                if (_stormChargeTime >= TinkerTinker.Grunt.MusouRunRules.AwakeningStormMaxCharge)
                {
                    _stormCharging = false;
                    _stormChargeTime = 0f;
                    _awakening?.ConsumeStormCharge();
                    _view.SetAwakeningStormCharge(0f);
                    TryBladeStorm(1f);
                }
                return;
            }
            // ボタンを離した：一定以上チャージしていれば「剣嵐」、短押しなら素早い扇一斉。
            float t = _stormChargeTime;
            _stormCharging = false;
            _stormChargeTime = 0f;
            _view.SetAwakeningStormCharge(gauge * 0.85f);
            if (t >= TinkerTinker.Grunt.MusouRunRules.AwakeningStormMinCharge)
            {
                float ratio = Mathf.Clamp01((t - TinkerTinker.Grunt.MusouRunRules.AwakeningStormMinCharge)
                    / Mathf.Max(0.05f, TinkerTinker.Grunt.MusouRunRules.AwakeningStormMaxCharge - TinkerTinker.Grunt.MusouRunRules.AwakeningStormMinCharge));
                TryBladeStorm(ratio);
            }
            else
            {
                TryBladeVolley();
            }
        }

        /// <summary>覚醒 △ チャージ必殺「剣嵐」：360° 全方位へ 9 本の刃を大展開し、2 連波の広範囲斬撃で一掃する。</summary>
        bool TryBladeStorm(float charge01)
        {
            float now = Time.time;
            if (now < _volleyReadyAt) return false;
            int count = _blades.TakeAll(now, 0.28f, TinkerTinker.Grunt.MusouRunRules.AwakeningBladeReturn, _bladeSlots);
            if (count <= 0) return false;

            Vector3 origin = _view.CharacterPosition;
            Vector3 forward = Flat(_view.CharacterForward).normalized;
            float radius = Mathf.Lerp(TinkerTinker.Grunt.MusouRunRules.AwakeningStormMinRadius,
                                      TinkerTinker.Grunt.MusouRunRules.AwakeningStormMaxRadius, charge01);
            // 360° 全方位へ刃を放射状に大展開する。
            for (int k = 0; k < _bladeSlots.Count; k++)
            {
                float a = k * 360f / Mathf.Max(1, count);
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * forward;
                float total = _blades.ReadyAt(_bladeSlots[k]) - now;
                _volleyReadyAt = Mathf.Max(_volleyReadyAt, _blades.ReadyAt(_bladeSlots[k]));
                _view.LaunchAwakeningBlade(_bladeSlots[k], origin + dir * radius + Vector3.up * 1.1f, 0.28f, total, true);
            }
            _view.PlayBladeCastGesture();
            _view.GatherTargets(origin + Vector3.up, radius, false, _bladeScan);
            int swing1 = --_strikeSerial;
            int swing2 = --_strikeSerial;
            float baseDmg = _view.AttackSettings.GetDamage(4)
                * TinkerTinker.Grunt.MusouRunRules.VolleyDamageScale(count)
                * TinkerTinker.Grunt.MusouRunRules.StormDamageScale(charge01);
            foreach (var c in _bladeScan)
            {
                if (c.Target is IBreakableProp) continue;
                Vector3 to = Flat(c.Point - origin);
                if (to.sqrMagnitude > radius * radius) continue;
                float distT = Mathf.Clamp01(to.magnitude / radius);
                // 第 1 波（斬り裂き）＋第 2 波（吹き飛ばしフィニッシュ）の 2 連撃。
                _pendingBladeHits.Add(new PendingBladeHit
                {
                    Target = c, At = now + 0.06f + 0.14f * distT, SwingId = swing1, From = origin,
                    Damage = baseDmg * 0.45f, Heavy = true,
                });
                _pendingBladeHits.Add(new PendingBladeHit
                {
                    Target = c, At = now + 0.22f + 0.12f * distT, SwingId = swing2, From = origin,
                    Damage = baseDmg * 0.75f, Heavy = true,
                });
            }
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Finale, origin, forward, radius * 0.45f, 0f, 0f, 0.22f, false));
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, forward, radius * 0.55f, 0f, 0f, 0.16f, false));
            return true;
        }

        /// <summary>△：輪に残っている刃を全部、前方の扇へ放つ。前の一斉の刃が戻り切るまでは撃てない（クールダウン）。撃てたら true。</summary>
        bool TryBladeVolley()
        {
            float now = Time.time;
            if (now < _volleyReadyAt) return false;
            int count = _blades.TakeAll(now, TinkerTinker.Grunt.MusouRunRules.AwakeningVolleyOut,
                                        TinkerTinker.Grunt.MusouRunRules.AwakeningBladeReturn, _bladeSlots);
            if (count <= 0) return false;
            Vector3 origin = _view.CharacterPosition;
            Vector3 forward = Flat(_view.CharacterForward).normalized;
            float range = TinkerTinker.Grunt.MusouRunRules.AwakeningBladeRange;
            float half = TinkerTinker.Grunt.MusouRunRules.AwakeningVolleyAngle * 0.5f;
            float outSec = TinkerTinker.Grunt.MusouRunRules.AwakeningVolleyOut;
            // 見た目：刃を扇に均等に並べて真っすぐ飛ばす。戻りは 1 本ずつ（TakeAll が決めた順）。
            for (int k = 0; k < _bladeSlots.Count; k++)
            {
                float a = count == 1 ? 0f : Mathf.Lerp(-half, half, k / (float)(count - 1));
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * forward;
                float total = _blades.ReadyAt(_bladeSlots[k]) - now;
                _volleyReadyAt = Mathf.Max(_volleyReadyAt, _blades.ReadyAt(_bladeSlots[k]));
                _view.LaunchAwakeningBlade(_bladeSlots[k], origin + dir * range + Vector3.up * 1.0f, outSec, total, true);
            }
            _view.PlayBladeCastGesture();
            // 当たり：扇の中の全員に 1 回ずつ（貫通）。刃が届く頃（距離に比例）に当てる。本数が多いほど強い。
            _view.GatherTargets(origin + Vector3.up, range, false, _bladeScan);
            int swing = --_strikeSerial;
            float damage = _view.AttackSettings.GetDamage(4) * TinkerTinker.Grunt.MusouRunRules.VolleyDamageScale(count);
            foreach (var c in _bladeScan)
            {
                if (c.Target is IBreakableProp) continue;
                Vector3 to = Flat(c.Point - origin);
                if (to.sqrMagnitude > range * range) continue;
                if (to.sqrMagnitude > 0.25f && Vector3.Angle(forward, to) > half) continue;
                _pendingBladeHits.Add(new PendingBladeHit
                {
                    Target = c, At = now + outSec * Mathf.Clamp01(to.magnitude / range), SwingId = swing, From = origin,
                    Damage = damage, Heavy = true,
                });
            }
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, forward, 3f, 0f, 0f, 0.1f, false));
            return true;
        }

        /// <summary>終わり際：輪の刃を全部、周りへ降らせる（自動・カメラは動かさない）。</summary>
        void BladeRain()
        {
            float now = Time.time;
            int count = _blades.TakeAll(now, 0.2f, 0f, _bladeSlots);
            if (count <= 0) return;
            Vector3 origin = _view.CharacterPosition;
            float radius = TinkerTinker.Grunt.MusouRunRules.AwakeningFinisherRadius;
            for (int k = 0; k < _bladeSlots.Count; k++)
            {
                float a = k * Mathf.PI * 2f / count;
                Vector3 p = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 0.6f);
                _view.LaunchAwakeningBlade(_bladeSlots[k], p, 0.2f, 0.9f, true);
            }
            _view.GatherTargets(origin + Vector3.up, radius, true, _bladeScan);
            int swing = --_strikeSerial;
            float damage = _view.AttackSettings.GetDamage(4) * TinkerTinker.Grunt.MusouRunRules.VolleyDamageScale(count);
            foreach (var c in _bladeScan)
                _pendingBladeHits.Add(new PendingBladeHit { Target = c, At = now + 0.2f, SwingId = swing, From = origin, Damage = damage, Heavy = true });
            _combatEvents.PublishSkillCue(new SkillCue(SkillFxKind.Shockwave, origin, _view.CharacterForward, radius, 0f, 0f, 0.22f, false));
        }

        /// <summary>
        /// 刃 1 本ごとの色。9 本＝ビルドの 9 系統（2026-12-05 決定）。
        ///   共鳴前：1 本ずつ系統の色（天空・残光・氷・灯の精・狂戦士・雷・炎・祓い・鋼）＝「全部の可能性を持っている」。
        ///   共鳴後：全部その系統の色にそろう＝ビルドを集めた結果が覚醒の見た目に出る。
        /// </summary>
        Color[] AwakeningBladeColors()
        {
            int n = TinkerTinker.Grunt.MusouRunRules.AwakeningBladeCount;
            if (_bladeColors == null || _bladeColors.Length != n) _bladeColors = new Color[n];
            var build = _perks != null ? _perks.Build.CurrentValue : null;
            bool resonant = build != null && build.HasDominant && build.Tier >= TinkerTinker.Perks.ResonanceTier.Resonance;
            int k = 0;
            for (int f = 0; k < n && f <= (int)TinkerTinker.Perks.PerkFamily.Steel; f++)
            {
                var family = (TinkerTinker.Perks.PerkFamily)f;
                if (family == TinkerTinker.Perks.PerkFamily.Common) continue; // 共通はビルドではない
                _bladeColors[k++] = TinkerTinker.Perks.AuraStyle.For(resonant ? build.Dominant : family).Tint;
            }
            for (; k < n; k++) _bladeColors[k] = TinkerTinker.UiKit.UiStyle.Amber;
            return _bladeColors;
        }

        /// <summary>刃の色：ビルドが共鳴していればその系統の色、していなければ灯の琥珀。</summary>
        Color AwakeningBladeColor()
        {
            var build = _perks != null ? _perks.Build.CurrentValue : null;
            if (build != null && build.HasDominant && build.Tier >= TinkerTinker.Perks.ResonanceTier.Resonance)
                return TinkerTinker.Perks.AuraStyle.For(build.Dominant).Tint;
            return TinkerTinker.UiKit.UiStyle.Amber;
        }
    }
}

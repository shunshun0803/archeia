using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 炎（Fire）ビルドの「決まり」だけを持つ純粋クラス群（PlayerPresenter.Fire が当たり・ダメージ・見た目へ結びつける）。
    ///
    /// 【なぜ分けるか】氷（FrostLogic）・雷（ThunderLogic）と同じ方針：時間と数の決まりを EditMode テストで固め、
    /// Presenter 側は「それを実際の敵・ダメージにする」だけにする。
    ///
    /// 流れ（Docs/Perks.md §2 炎）：
    ///   スキル・特殊攻撃・強化特殊攻撃・ブレイズストーム（技）の当たりが敵を「炎上」させる（4 秒・0.5 秒ごとに 3 ダメージ）。
    ///   炎上中に当たり直すと時間が戻るだけで、重ならない。炎上したまま倒れた雑魚は爆ぜて、周り 3m に 10 ダメージ＋炎上を移す（連鎖）。
    ///   ボスは燃える（継続ダメージ）が、倒れた時の爆発は無い。
    ///   特殊攻撃は地面に炎の線（6m・3 秒）、強化特殊攻撃は大きな火柱（半径 4m）。極みはスキルの着弾点に火柱を残す。
    /// </summary>
    public static class FireRules
    {
        /// <summary>炎上の長さ(秒)・継続ダメージの間隔(秒)・1 回のダメージ（業火ビルド大強化：6 -> 11＝毎秒 22 ダメ）。</summary>
        public const float BurnSeconds = 4f, TickInterval = 0.5f, TickDamage = 11f;

        /// <summary>炎上したまま倒れた雑魚の爆発：半径・ダメージ（4.8 / 6.8m、36 / 54 ダメ。周りへ炎上も移す）。</summary>
        public const float ExplosionRadiusBase = 4.8f, ExplosionRadiusWide = 6.8f, ExplosionDamageBase = 36f;
        /// <summary>1 フレームに処理する爆発の数の上限（連鎖で一斉に爆ぜて 1 フレームに固まらない）。</summary>
        public const int MaxExplosionsPerFrame = 4;

        /// <summary>炎の線（ブレイズスラッシュ）：長さ・半幅（2.2m で広範囲を焼き払う）・続く秒数。</summary>
        public const float LineLength = 8.5f, LineHalfWidth = 2.2f, LineSeconds = 3.5f;
        /// <summary>地面の炎が敵へ炎上を足す間隔(秒)。</summary>
        public const float ZoneTick = 0.5f;

        /// <summary>火柱（強化特殊攻撃）：半径 6.8m・ダメージ 65・炎の床 4.5m。</summary>
        public const float PillarRadius = 6.8f, PillarDamage = 65f, PillarZoneRadius = 4.5f, PillarZoneSeconds = 3.0f;

        /// <summary>大共鳴の火柱：半径 4.5m・続く秒数・同時に出せる数・使い直すまでの秒数。</summary>
        public const float MasteryRadius = 4.5f, MasterySeconds = 3.5f, MasteryCooldown = 1.2f;
        public const int MasteryMaxActive = 3;

        /// <summary>燃える気力：炎上している敵への技の当たりで気力を返す量と、1 つの技で返せる上限。</summary>
        public const float SpiritCapPerSkillLv1 = 12f, SpiritCapPerSkillLv2 = 20f;

        // ---- 172 長い炎上：炎上の長さ ×1.5 / ×2
        public static float BurnSecondsFor(int lv) => lv >= 2 ? BurnSeconds * 2f : lv == 1 ? BurnSeconds * 1.5f : BurnSeconds;

        // ---- 173 爆ぜる広がり：爆発の半径 3 → 4.5m、段階 2 は爆発のダメージ ×1.5
        public static float ExplosionRadius(int lv) => lv >= 1 ? ExplosionRadiusWide : ExplosionRadiusBase;
        public static float ExplosionDamage(int lv) => lv >= 2 ? ExplosionDamageBase * 1.5f : ExplosionDamageBase;

        // ---- 174 燃える気力：技が炎上中の敵に当たるたびに気力 +3 / +5（1 つの技で上限 12 / 20）
        public static float SpiritPerHit(int lv) => lv >= 2 ? 5f : lv == 1 ? 3f : 0f;
        public static float SpiritCap(int lv) => lv >= 2 ? SpiritCapPerSkillLv2 : lv == 1 ? SpiritCapPerSkillLv1 : 0f;

        // ---- 175 残り火の舞：ブレイズストーム後、周りに残り火が 6 秒 / 10 秒残って近づく敵を燃やす
        public static float EmberDanceSeconds(int lv) => lv >= 2 ? 10f : lv == 1 ? 6f : 0f;
        public const float EmberDanceRadius = 3.2f;

        // ---- 176 火の勢い：どれかの敵が燃えている間、特殊ゲージの溜まりが ×1.3 / ×1.6
        public static float SpecialGainWhileBurning(int lv) => lv >= 2 ? 1.6f : lv == 1 ? 1.3f : 1f;

        /// <summary>点 p（水平）と線分 a-b の水平距離。a==b なら円（点との距離）。</summary>
        public static float DistanceToSegmentFlat(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 pp = new Vector2(p.x, p.z), aa = new Vector2(a.x, a.z), bb = new Vector2(b.x, b.z);
            Vector2 ab = bb - aa;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-6f) return (pp - aa).magnitude;
            float t = Mathf.Clamp01(Vector2.Dot(pp - aa, ab) / len2);
            return (pp - (aa + ab * t)).magnitude;
        }
    }

    /// <summary>
    /// 炎上の表（敵ごと）。Ignite で燃やし始め／時間を戻す（重ならない）。Tick で「継続ダメージの時刻が来た敵」と「燃え尽きた敵」を返す。
    /// 敵の型には依存しない（T は IHittable でテストでは string）。
    /// </summary>
    public sealed class BurnField<T> where T : class
    {
        struct Entry { public float EndAt; public float NextTick; public Vector3 Pos; }
        readonly Dictionary<T, Entry> _map = new Dictionary<T, Entry>();
        readonly List<T> _keys = new List<T>();

        public int Count => _map.Count;
        public bool IsBurning(T t) => t != null && _map.ContainsKey(t);

        /// <summary>燃やす。すでに燃えていれば終わる時刻を延ばすだけ（継続ダメージの間隔は崩さない）。新しく燃えた時 true。</summary>
        public bool Ignite(T t, float now, float seconds, Vector3 pos)
        {
            if (t == null) return false;
            if (_map.TryGetValue(t, out var e))
            {
                e.EndAt = Mathf.Max(e.EndAt, now + seconds);
                e.Pos = pos;
                _map[t] = e;
                return false;
            }
            _map[t] = new Entry { EndAt = now + seconds, NextTick = now + FireRules.TickInterval, Pos = pos };
            return true;
        }

        public void SetPosition(T t, Vector3 pos) { if (_map.TryGetValue(t, out var e)) { e.Pos = pos; _map[t] = e; } }
        public bool TryGetPosition(T t, out Vector3 pos) { pos = default; if (!_map.TryGetValue(t, out var e)) return false; pos = e.Pos; return true; }
        public void Remove(T t) { if (t != null) _map.Remove(t); }
        public void Clear() => _map.Clear();

        public void CopyBurning(List<T> into) { into.Clear(); foreach (var k in _map.Keys) into.Add(k); }

        /// <summary>
        /// 時間を進める。継続ダメージの時刻が来た敵を due へ（間隔 TickInterval。遅れた分は 1 回にまとめる）、燃え尽きた敵を ended へ入れて表から外す。
        /// </summary>
        public void Tick(float now, List<T> due, List<T> ended)
        {
            due.Clear(); ended.Clear();
            _keys.Clear();
            foreach (var k in _map.Keys) _keys.Add(k);
            for (int i = 0; i < _keys.Count; i++)
            {
                var k = _keys[i];
                var e = _map[k];
                if (now >= e.EndAt) { ended.Add(k); _map.Remove(k); continue; }
                if (now >= e.NextTick)
                {
                    due.Add(k);
                    e.NextTick = now + FireRules.TickInterval;
                    _map[k] = e;
                }
            }
        }
    }

    /// <summary>地面の炎（炎の線・火柱の床・極みの火柱・残り火の舞）。線分（a==b なら円）と半径と終わる時刻を持ち、一定間隔で「今燃やす時刻」を知らせる。</summary>
    public sealed class FireZoneSet
    {
        public struct Zone
        {
            public Vector3 A, B;
            public float Radius;
            public float EndAt, NextTick;
            public int Kind; // 見た目の区別（0 線 / 1 火柱 / 2 極みの火柱 / 3 残り火）
            public bool Follow; // true なら A を毎フレーム外から動かす（残り火の舞＝プレイヤーに付く）
        }

        readonly List<Zone> _zones = new List<Zone>();
        public int Count => _zones.Count;
        public int CountOfKind(int kind) { int n = 0; foreach (var z in _zones) if (z.Kind == kind) n++; return n; }
        public Zone this[int i] => _zones[i];

        public void Add(Vector3 a, Vector3 b, float radius, float now, float seconds, int kind, bool follow = false)
        {
            _zones.Add(new Zone { A = a, B = b, Radius = radius, EndAt = now + seconds, NextTick = now, Kind = kind, Follow = follow });
        }

        /// <summary>追従する炎（残り火の舞）の中心を動かす。</summary>
        public void MoveFollowers(Vector3 center)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                if (!_zones[i].Follow) continue;
                var z = _zones[i]; z.A = center; z.B = center; _zones[i] = z;
            }
        }

        /// <summary>残り火の舞を作り直す／消す時に、追従する炎を全部外す。</summary>
        public void RemoveFollowers() => _zones.RemoveAll(z => z.Follow);

        /// <summary>時間を進める：終わった炎を外し、燃やす時刻が来た炎の番号を due へ入れる（ZoneTick 間隔）。</summary>
        public void Tick(float now, List<int> due)
        {
            due.Clear();
            for (int i = _zones.Count - 1; i >= 0; i--)
                if (now >= _zones[i].EndAt) _zones.RemoveAt(i);
            for (int i = 0; i < _zones.Count; i++)
            {
                if (now < _zones[i].NextTick) continue;
                var z = _zones[i]; z.NextTick = now + FireRules.ZoneTick; _zones[i] = z;
                due.Add(i);
            }
        }

        /// <summary>点 p（水平）がこの炎の中か。</summary>
        public bool Contains(int i, Vector3 p) => FireRules.DistanceToSegmentFlat(p, _zones[i].A, _zones[i].B) <= _zones[i].Radius;

        public void Clear() => _zones.Clear();
    }

    /// <summary>極みの火柱の冷却と同時数の上限（連発で画面と負荷が溢れない）。</summary>
    public sealed class FireMasteryState
    {
        float _readyAt;
        public bool TryUse(float now, int activeCount)
        {
            if (now < _readyAt || activeCount >= FireRules.MasteryMaxActive) return false;
            _readyAt = now + FireRules.MasteryCooldown;
            return true;
        }
    }

    /// <summary>燃える気力：1 つの技（技が始まるたびに Reset）で返した気力の累計を数え、上限を超えないようにする。</summary>
    public sealed class FireSpiritBudget
    {
        float _given;
        public void Reset() { _given = 0f; }
        /// <summary>今回返してよい量（上限までの残りと perHit の小さい方）。0 なら返さない。</summary>
        public float Take(float perHit, float cap)
        {
            float v = Mathf.Min(perHit, cap - _given);
            if (v <= 0f) return 0f;
            _given += v;
            return v;
        }
    }

    /// <summary>爆発の順番待ち：1 フレームに MaxExplosionsPerFrame 個まで取り出す（残りは次のフレームへ＝連鎖が見える）。</summary>
    public sealed class ExplosionQueue
    {
        readonly Queue<Vector3> _q = new Queue<Vector3>();
        public int Count => _q.Count;
        public void Enqueue(Vector3 p) => _q.Enqueue(p);
        public bool TryDequeue(int takenThisFrame, out Vector3 p)
        {
            p = default;
            if (takenThisFrame >= FireRules.MaxExplosionsPerFrame || _q.Count == 0) return false;
            p = _q.Dequeue();
            return true;
        }
        public void Clear() => _q.Clear();
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 灯の精（Wisp）ビルドの「数・時間・位置」の決まりを持つ純粋 C# の部品群（テスト `WispTests`）。
    ///
    /// 【なぜ純粋クラスに分けるか】灯の精は「何体いて、何秒おきに 1 体が飛び、守りの精がいつ戻るか」という数と時間の決まりが中心。
    /// Unity の物理・描画から切り離しておくと、テストで秒数・上限をそのまま確かめられる（AfterglowLogic / FrostLogic と同じ方針）。
    /// 当たりの実行（敵を集めてダメージ）は PlayerPresenter.Wisp.cs、見た目（光の玉・尾・輪）は WispOrbs が
    /// ここの <see cref="WispSwarm"/> の位置を読んで描くだけ。時刻は呼び出し側が渡す（Time.time）＝テストでは好きな値を入れられる。
    /// 数値は PerkEffects（Wisp の節）だけ。
    /// </summary>

    /// <summary>精の数の決まり（純粋関数）。</summary>
    public static class WispCounts
    {
        /// <summary>通常の最大数／レギオン中の最大数（倍になっても超えない）。</summary>
        public const int Max = 6, LegionMax = 12;

        /// <summary>
        /// 精の数。特殊攻撃のカードで 1 体、「精を呼ぶ」で +1/+2、「精の宴」の一時の精を足し、最大 6 体。
        /// レギオン中は倍（最大 12）。
        /// </summary>
        public static int Compute(bool setCard, int callLv, int feastTemp, bool legion)
        {
            int n = (setCard ? 1 : 0) + (callLv >= 2 ? 2 : callLv == 1 ? 1 : 0) + Mathf.Max(0, feastTemp);
            n = Mathf.Min(n, Max);
            return legion ? Mathf.Min(n * 2, LegionMax) : n;
        }
    }

    /// <summary>
    /// 精の宴（135）：雑魚を倒すと 6 秒だけ精が +1（最大 +3、段階 2 は +5）。倒すたびに 1 体ずつ足し、各自 6 秒で消える
    /// （すでに最大なら足さず、いちばん古い 1 体の時間を延ばさない＝連続で倒して増やし続けられない）。
    /// </summary>
    public sealed class WispFeastState
    {
        readonly List<float> _expiry = new List<float>();

        public void OnKill(float now, int max, float seconds)
        {
            Prune(now);
            if (max > 0 && _expiry.Count < max) _expiry.Add(now + seconds);
        }

        public int Count(float now) { Prune(now); return _expiry.Count; }

        public void Clear() => _expiry.Clear();

        void Prune(float now)
        {
            for (int i = _expiry.Count - 1; i >= 0; i--) if (now >= _expiry[i]) _expiry.RemoveAt(i);
        }
    }

    /// <summary>
    /// 攻撃間隔の予定表：interval 秒おきに「精を 1 体飛ばせ」と合図する。
    /// 標的がいない間は時間だけ貯めて（interval で頭打ち）、敵が現れたらすぐ 1 体飛ぶ＝待たされない。飛ばしたら 0 に戻る。
    /// 間隔が途中で縮んでも（灯の導き）、貯まった分がそのまま効く。
    /// </summary>
    public sealed class WispScheduler
    {
        float _timer;

        public float Timer => _timer;

        /// <returns>このフレームに 1 体飛ばすなら true。</returns>
        public bool Tick(float dt, float interval, bool hasTarget, bool hasIdleWisp)
        {
            _timer = Mathf.Min(_timer + Mathf.Max(0f, dt), interval);
            if (!hasTarget || !hasIdleWisp || _timer < interval) return false;
            _timer = 0f;
            return true;
        }

        public void Reset() => _timer = 0f;

        /// <summary>標的が見つからなかった：貯めた時間を interval のまま持ち越す（敵が現れたらすぐ飛べる）。</summary>
        public void Hold(float interval) => _timer = interval;
    }

    /// <summary>
    /// 守りの精（134）：受けるはずの一撃を精 1 体が肩代わり（その一撃は完全に無かったことになる）。
    /// 肩代わりした精は 8 秒で戻り、次の肩代わりまで 12 秒（段階 2 は 6 秒）。精が 1 体も空いていなければ肩代わりできない。
    /// 段階 2 は間隔(6 秒) &lt; 戻り(8 秒) なので、精が複数いれば同時に 2 体が離れていることもある（AbsorbedCount）。
    /// </summary>
    public sealed class WispGuardState
    {
        public const float WispReturnSeconds = 8f;

        float _cooldownUntil = float.NegativeInfinity;
        readonly List<float> _returnAt = new List<float>();

        /// <summary>今、肩代わりして離れている精の数。</summary>
        public int AbsorbedCount(float now)
        {
            for (int i = _returnAt.Count - 1; i >= 0; i--) if (now >= _returnAt[i]) _returnAt.RemoveAt(i);
            return _returnAt.Count;
        }

        /// <summary>肩代わりできる状態か（段階 1 以上・間隔が空いた・空いている精がいる）。</summary>
        public bool CanAbsorb(float now, int lv, int totalWisps) =>
            lv > 0 && now >= _cooldownUntil && totalWisps - AbsorbedCount(now) >= 1;

        /// <summary>肩代わりを試す。成功したら精 1 体が 8 秒離れ、間隔が始まる。</summary>
        public bool TryAbsorb(float now, int lv, int totalWisps)
        {
            if (!CanAbsorb(now, lv, totalWisps)) return false;
            _cooldownUntil = now + PerkEffects.WispGuardCooldown(lv);
            _returnAt.Add(now + WispReturnSeconds);
            return true;
        }

        public void Reset() { _cooldownUntil = float.NegativeInfinity; _returnAt.Clear(); }
    }

    /// <summary>極みの爆ぜ（周り 2m・6 ダメージ）の相手選び：中心から radius 以内（水平）の点の番号を返す。当たった本人（exclude）は除く。</summary>
    public static class WispBurst
    {
        public static void Select(Vector3 center, float radius, IList<Vector3> points, int exclude, List<int> result)
        {
            result.Clear();
            float r2 = radius * radius;
            for (int i = 0; i < points.Count; i++)
            {
                if (i == exclude) continue;
                var d = points[i] - center; d.y = 0f;
                if (d.sqrMagnitude <= r2) result.Add(i);
            }
        }
    }

    /// <summary>精が狙う相手の選び方（水平距離。純粋関数）。</summary>
    public static class WispTargeting
    {
        /// <summary>origin から range 以内で最も近い点の番号（無ければ -1）。</summary>
        public static int Nearest(Vector3 origin, IList<Vector3> points, float range)
        {
            int best = -1; float bestD = range * range;
            for (int i = 0; i < points.Count; i++)
            {
                var d = points[i] - origin; d.y = 0f;
                float s = d.sqrMagnitude;
                if (s <= bestD) { bestD = s; best = i; }
            }
            return best;
        }

        /// <summary>origin から dir の向きの「道（幅 halfWidth）」の中で、いちばん手前（道に沿って近い）点の番号（無ければ -1）。ウィスプショットの扇の 1 本ぶん。</summary>
        public static int InLane(Vector3 origin, Vector3 dir, IList<Vector3> points, float maxDistance, float halfWidth)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return -1;
            dir.Normalize();
            int best = -1; float bestAlong = maxDistance;
            for (int i = 0; i < points.Count; i++)
            {
                var d = points[i] - origin; d.y = 0f;
                float along = Vector3.Dot(d, dir);
                if (along < 0f || along > bestAlong) continue;
                float side = (d - dir * along).magnitude;
                if (side > halfWidth) continue;
                bestAlong = along; best = i;
            }
            return best;
        }
    }

    /// <summary>精の 1 体の局面。</summary>
    public enum WispPhase
    {
        Hidden,  // いない（数の外・守りの精で離れている間）
        Orbit,   // 周りを回っている
        Out,     // 標的へ飛んでいる
        Back,    // 戻っている
    }

    /// <summary>
    /// 精の群れの位置と局面（純粋 C#。Vector3 は使うが Unity の物体には触らない）。
    /// 軌道：高さ 1.6m・半径 1.2m の輪を、各自 0.9rad/秒でゆっくり回り、少し上下にゆれる。
    /// 飛ぶ：Launch で標的へ（Out）→ 着いた瞬間に arrived へ番号を入れる → 軌道の自分の場所へ戻る（Back）→ Orbit。
    /// 見た目の部品はここの Position / Phase / Scale / Count を読むだけ。当たりは arrived を受けた側（PlayerPresenter）が行う。
    /// </summary>
    public sealed class WispSwarm
    {
        public const int MaxSlots = WispCounts.LegionMax;
        public const float OrbitHeight = 1.6f, OrbitRadius = 1.2f, OrbitSpeed = 0.9f, BobAmount = 0.08f;
        public const float OutSeconds = 0.16f, BackSeconds = 0.28f, SpawnGrowSeconds = 0.3f;

        struct Slot
        {
            public WispPhase Phase;
            public Vector3 Pos;
            public Vector3 From, To;
            public float T, Dur;
            public float Grow;       // 0..1 出現の拡大
            public float AwayUntil;  // 守りの精で離れている間（Hidden）の戻る時刻
        }

        readonly Slot[] _s = new Slot[MaxSlots];
        int _count;
        float _time;
        int _rr;

        /// <summary>今いるはずの精の数（Hidden の離れた精も含む）。</summary>
        public int Count => _count;
        public float Time => _time;

        public WispPhase PhaseOf(int i) => _s[i].Phase;
        public Vector3 Position(int i) => _s[i].Pos;
        public float Scale(int i) => _s[i].Grow;
        public bool IsVisible(int i) => i >= 0 && i < _count && _s[i].Phase != WispPhase.Hidden;

        /// <summary>見えている精の数。</summary>
        public int VisibleCount { get { int n = 0; for (int i = 0; i < _count; i++) if (_s[i].Phase != WispPhase.Hidden) n++; return n; } }

        /// <summary>飛べる（軌道にいる）精の数。</summary>
        public int IdleCount { get { int n = 0; for (int i = 0; i < _count; i++) if (_s[i].Phase == WispPhase.Orbit) n++; return n; } }

        /// <summary>精の数を合わせる。増えた分は軌道に現れ（小さく始まって育つ）、減った分は消える。</summary>
        public void SetCount(int n, Vector3 owner)
        {
            n = Mathf.Clamp(n, 0, MaxSlots);
            if (n > _count)
            {
                for (int i = _count; i < n; i++)
                {
                    _s[i] = new Slot { Phase = WispPhase.Orbit, Pos = OrbitPosition(owner, i, n, _time), Grow = 0f };
                }
            }
            else
            {
                for (int i = n; i < _count; i++) _s[i] = new Slot { Phase = WispPhase.Hidden };
            }
            _count = n;
        }

        /// <summary>軌道のいちばん手前の空き（Orbit）の精を 1 体選ぶ（順番に回す）。いなければ -1。</summary>
        public int NextIdle()
        {
            for (int k = 0; k < _count; k++)
            {
                int i = (_rr + k) % _count;
                if (_s[i].Phase == WispPhase.Orbit) { _rr = (i + 1) % _count; return i; }
            }
            return -1;
        }

        /// <summary>標的へ飛ばす（Orbit の精だけ）。</summary>
        public bool Launch(int i, Vector3 target, float seconds = OutSeconds)
        {
            if (i < 0 || i >= _count || _s[i].Phase != WispPhase.Orbit) return false;
            _s[i].Phase = WispPhase.Out; _s[i].From = _s[i].Pos; _s[i].To = target; _s[i].T = 0f; _s[i].Dur = Mathf.Max(0.02f, seconds);
            return true;
        }

        /// <summary>守りの精：軌道の精を 1 体、seconds 秒だけ消す（戻る時に現れる）。消した精の番号（無ければ -1）。</summary>
        public int HideOne(float seconds)
        {
            for (int i = _count - 1; i >= 0; i--)
                if (_s[i].Phase == WispPhase.Orbit || _s[i].Phase == WispPhase.Back)
                {
                    _s[i].Phase = WispPhase.Hidden; _s[i].AwayUntil = _time + seconds;
                    return i;
                }
            return -1;
        }

        /// <summary>
        /// 毎フレーム：位置と局面を進める。標的に着いた精の番号を arrived に入れる（このフレームだけ）。
        /// 守りの精で離れていた精は、戻る時刻が来たら軌道の自分の場所に現れる。
        /// </summary>
        public void Tick(float dt, Vector3 owner, List<int> arrived)
        {
            arrived?.Clear();
            _time += Mathf.Max(0f, dt);
            for (int i = 0; i < _count; i++)
            {
                ref var s = ref _s[i];
                if (s.Grow < 1f) s.Grow = Mathf.Min(1f, s.Grow + dt / SpawnGrowSeconds);
                var orbit = OrbitPosition(owner, i, _count, _time);
                switch (s.Phase)
                {
                    case WispPhase.Hidden:
                        // 離れていた精が戻る（数の外で Hidden にされた精は AwayUntil=0 で、_count の外なのでここへは来ない）。
                        if (s.AwayUntil > 0f && _time >= s.AwayUntil) { s.Phase = WispPhase.Orbit; s.AwayUntil = 0f; s.Pos = orbit; s.Grow = 0f; }
                        break;
                    case WispPhase.Orbit:
                        // 軌道の位置へ素早く追いつく（持ち主が走っても置いていかれない）。
                        s.Pos = Vector3.Lerp(s.Pos, orbit, 1f - Mathf.Exp(-14f * dt));
                        break;
                    case WispPhase.Out:
                        s.T += dt;
                        float k = Mathf.Clamp01(s.T / s.Dur);
                        s.Pos = Vector3.Lerp(s.From, s.To, k * k * (3f - 2f * k));
                        if (k >= 1f)
                        {
                            arrived?.Add(i);
                            s.Phase = WispPhase.Back; s.From = s.To; s.T = 0f; s.Dur = BackSeconds;
                        }
                        break;
                    case WispPhase.Back:
                        s.T += dt;
                        float b = Mathf.Clamp01(s.T / s.Dur);
                        s.Pos = Vector3.Lerp(s.From, orbit, b * b * (3f - 2f * b)); // 戻り先は動く軌道の位置
                        if (b >= 1f) s.Phase = WispPhase.Orbit;
                        break;
                }
            }
        }

        /// <summary>軌道上の i 番目（全 n 体）の位置。</summary>
        public static Vector3 OrbitPosition(Vector3 owner, int i, int n, float time)
        {
            float ang = time * OrbitSpeed + (n > 0 ? i * Mathf.PI * 2f / n : 0f);
            float bob = Mathf.Sin(time * 2.1f + i * 1.7f) * BobAmount;
            return owner + new Vector3(Mathf.Cos(ang) * OrbitRadius, OrbitHeight + bob, Mathf.Sin(ang) * OrbitRadius);
        }
    }
}

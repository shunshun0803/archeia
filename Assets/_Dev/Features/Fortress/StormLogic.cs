using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    // 第 5 章「嵐の海上要塞」②の純粋ロジック（MonoBehaviour・シーンを一切触らない＝EditMode テストで固める）。
    // 見た目・当たり・操作は FortressPresenter などがこの結果を使って行う。
    // 数値は 1 か所（このファイル）に集めた。強さの調整はここだけ。

    /// <summary>嵐の目の動きと、雷の頻度（目の近くほど多い）。</summary>
    public static class StormEyeModel
    {
        /// <summary>目が地図を 1 周する秒数（約 3 分）。</summary>
        public const float Period = 180f;
        /// <summary>軌道の半径の平均と振れ幅(m)。半径が 60〜140m で伸び縮みする＝内郭のような中央の塔にも目が近づく時間がある。</summary>
        public const float BaseRadius = 100f;
        public const float RadiusSwing = 40f;
        /// <summary>半径が伸び縮みする周期（1 周より長い＝毎周違う道を通る）。</summary>
        public const float SwingPeriod = Period * 1.7f;

        /// <summary>雷が落ちる範囲（目からの距離）。これより外は安全。</summary>
        public const float ZoneRadius = 60f;
        /// <summary>目の中心の「濃い」範囲。ここでは一番短い間隔で落ちる。</summary>
        public const float CoreRadius = 18f;

        /// <summary>落雷の間隔（秒）。目の中心 1.5〜2.8、縁 5〜9。</summary>
        public const float CoreMin = 1.5f, CoreMax = 2.8f, EdgeMin = 5f, EdgeMax = 9f;

        /// <summary>時刻 time での嵐の目の位置（水平）。center は地図の中心。</summary>
        public static Vector2 EyePosition(float time, Vector2 center)
        {
            float a = time / Period * Mathf.PI * 2f + 0.6f;
            float r = BaseRadius + RadiusSwing * Mathf.Sin(time / SwingPeriod * Mathf.PI * 2f);
            return center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        /// <summary>目からの距離 distance での次の落雷までの秒数（rnd は 0..1）。範囲の外は無限大＝落ちない。</summary>
        public static float NextInterval(float distance, float rnd)
        {
            if (distance > ZoneRadius) return float.PositiveInfinity;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CoreRadius, ZoneRadius, distance));
            float lo = Mathf.Lerp(CoreMin, EdgeMin, k);
            float hi = Mathf.Lerp(CoreMax, EdgeMax, k);
            return Mathf.Lerp(lo, hi, Mathf.Clamp01(rnd));
        }

        /// <summary>範囲の中にいるか。</summary>
        public static bool InZone(Vector2 eye, Vector3 point) => Vector2.Distance(eye, new Vector2(point.x, point.z)) <= ZoneRadius;

        /// <summary>雲・雨を強める割合（0..1）。目の中心で 1、範囲の外で 0。</summary>
        public static float Intensity(Vector2 eye, Vector3 point)
        {
            float d = Vector2.Distance(eye, new Vector2(point.x, point.z));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CoreRadius, ZoneRadius * 1.6f, d));
        }
    }

    public enum StrikeKind { None, Rod, Metal, Player, Ground, Lure }

    /// <summary>落雷の的 1 つ（Index は種類ごとの配列の番号、Ground は -1）。</summary>
    public readonly struct StrikeTarget
    {
        public readonly StrikeKind Kind;
        public readonly int Index;
        public readonly Vector3 Position;
        public StrikeTarget(StrikeKind kind, int index, Vector3 position) { Kind = kind; Index = index; Position = position; }
        public bool IsNone => Kind == StrikeKind.None;
    }

    /// <summary>落雷の的の選び方。優先順位：避雷針 ＞ 金属・高い所 ＞ 外にいるプレイヤー ＞ 地面（ランダム）。呼び針が立っていれば近くの落雷は呼び針へ。</summary>
    public static class StrikeTargeting
    {
        /// <summary>避雷針・金属を優先する確率（残りは次の候補へ回る＝毎回同じ塔ばかりに落ちない）。</summary>
        public const float RodBias = 0.7f, MetalBias = 0.6f, PlayerBias = 0.85f;
        /// <summary>呼び針が落雷を引き寄せる距離(m)。</summary>
        public const float LureRadius = 40f;

        /// <summary>雷にプレイヤーを狙わせない場所（灯火台・ボスの門の前）の半径(m)。</summary>
        public const float SafeSpotRadius = 9f;

        /// <summary>
        /// プレイヤーが安全な場所（灯火台・ボスの門の前）の近くか。そこでは雨ざらしでも雷はプレイヤーを狙わない
        /// （休む・門の前で待つ・復活した直後に立っているだけで雷に削られ続けたため）。高さは見ない。
        /// </summary>
        public static bool InSafeSpot(Vector3 p, IReadOnlyList<Vector3> spots, float radius = SafeSpotRadius)
        {
            if (spots == null) return false;
            float r2 = radius * radius;
            for (int i = 0; i < spots.Count; i++)
            {
                float dx = p.x - spots[i].x, dz = p.z - spots[i].z;
                if (dx * dx + dz * dz <= r2) return true;
            }
            return false;
        }

        public static StrikeTarget Choose(Vector2 eye, IReadOnlyList<Vector3> rods, IReadOnlyList<Vector3> metals,
                                          Vector3 player, bool playerExposed, bool lureActive, Vector3 lurePos, System.Random rng)
        {
            var natural = ChooseNatural(eye, rods, metals, player, playerExposed, rng);
            if (lureActive && !natural.IsNone)
            {
                Vector3 d = natural.Position - lurePos; d.y = 0f;
                if (d.magnitude <= LureRadius) return new StrikeTarget(StrikeKind.Lure, 0, lurePos);
            }
            return natural;
        }

        static StrikeTarget ChooseNatural(Vector2 eye, IReadOnlyList<Vector3> rods, IReadOnlyList<Vector3> metals,
                                          Vector3 player, bool playerExposed, System.Random rng)
        {
            int r = Nearest(eye, rods, rng);
            if (r >= 0 && rng.NextDouble() < RodBias) return new StrikeTarget(StrikeKind.Rod, r, rods[r]);
            int m = Nearest(eye, metals, rng);
            if (m >= 0 && rng.NextDouble() < MetalBias) return new StrikeTarget(StrikeKind.Metal, m, metals[m]);
            // 外（屋根の無い所）にいるプレイヤーは、範囲の中なら狙われる。屋根の下・暗渠の中は絶対に狙わない。
            if (playerExposed && StormEyeModel.InZone(eye, player) && rng.NextDouble() < PlayerBias)
                return new StrikeTarget(StrikeKind.Player, 0, player);
            // 避雷針・金属が範囲に無ければ、取り残した候補（確率で外れた分）にも落とす＝何も無い所への落雷は最後の手段。
            if (r >= 0) return new StrikeTarget(StrikeKind.Rod, r, rods[r]);
            if (m >= 0) return new StrikeTarget(StrikeKind.Metal, m, metals[m]);
            // 地面：目の周り（範囲の 6 割＝呼び針の引き寄せ 40m の内側）のランダムな点。
            double ang = rng.NextDouble() * Math.PI * 2.0;
            float rad = Mathf.Sqrt((float)rng.NextDouble()) * StormEyeModel.ZoneRadius * 0.6f;
            return new StrikeTarget(StrikeKind.Ground, -1, new Vector3(eye.x + (float)Math.Cos(ang) * rad, 0f, eye.y + (float)Math.Sin(ang) * rad));
        }

        /// <summary>範囲の中の候補から、近いほど選ばれやすい 1 つ（無ければ -1）。</summary>
        static int Nearest(Vector2 eye, IReadOnlyList<Vector3> list, System.Random rng)
        {
            if (list == null) return -1;
            float total = 0f;
            for (int i = 0; i < list.Count; i++)
                if (StormEyeModel.InZone(eye, list[i])) total += Weight(eye, list[i]);
            if (total <= 0f) return -1;
            float pick = (float)rng.NextDouble() * total;
            for (int i = 0; i < list.Count; i++)
            {
                if (!StormEyeModel.InZone(eye, list[i])) continue;
                pick -= Weight(eye, list[i]);
                if (pick <= 0f) return i;
            }
            for (int i = list.Count - 1; i >= 0; i--) if (StormEyeModel.InZone(eye, list[i])) return i;
            return -1;
        }

        static float Weight(Vector2 eye, Vector3 p)
        {
            float d = Vector2.Distance(eye, new Vector2(p.x, p.z));
            return 0.2f + (1f - d / StormEyeModel.ZoneRadius);
        }
    }

    /// <summary>落雷の予告（地面の円）→ 命中の流れ。予告は 1.0 秒、同時に生きる数の上限は 6。</summary>
    public static class StrikeSchedule
    {
        public const float WarningSeconds = 1.0f;
        public const int MaxAlive = 6;
        public const float PlayerDamage = 18f, PlayerRadius = 2.2f;
        public const float LureRadiusHit = 5f;
    }

    /// <summary>避雷針の塔の充電。落雷を受けると 40 秒光る。永続（一度でも電気が通った扱い）の印は別に持つ。</summary>
    public sealed class RodChargeState
    {
        public const float ChargeSeconds = 40f;
        float _until = float.NegativeInfinity;

        public void Strike(float now) => _until = now + ChargeSeconds;
        public bool IsCharged(float now) => now < _until;
        public float Remaining(float now) => Mathf.Max(0f, _until - now);
        /// <summary>光の強さ 0..1（充電の最初の 1 秒で最大、最後の 4 秒で消えていく）。</summary>
        public float Glow(float now)
        {
            if (!IsCharged(now)) return 0f;
            float fadeOut = Mathf.Clamp01(Remaining(now) / 4f);
            return fadeOut;
        }
    }

    /// <summary>呼び針：立てると 20 秒間、近くの落雷を引き寄せる。立てている間は嵐の目もそちらへ寄る。</summary>
    public sealed class LureState
    {
        public const float ActiveSeconds = 20f;
        public const float PullSeconds = 5f;
        public const float MaxPull = 0.85f;
        float _start = float.NegativeInfinity;

        public void Activate(float now) => _start = now;
        public bool IsActive(float now) => now >= _start && now < _start + ActiveSeconds;
        public float Remaining(float now) => IsActive(now) ? _start + ActiveSeconds - now : 0f;

        /// <summary>嵐の目が呼び針へ寄る割合（0..MaxPull）。立てて 5 秒で寄り、終わってから 5 秒で元の軌道へ戻る。</summary>
        public float EyePull(float now)
        {
            float t = now - _start;
            if (t < 0f || t > ActiveSeconds + PullSeconds) return 0f;
            if (t < PullSeconds) return MaxPull * Mathf.SmoothStep(0f, 1f, t / PullSeconds);
            if (t < ActiveSeconds) return MaxPull;
            return MaxPull * (1f - Mathf.SmoothStep(0f, 1f, (t - ActiveSeconds) / PullSeconds));
        }
    }

    /// <summary>電線の滑空の速さ・時間・位置。始めは 5m/s から 1 秒で 16m/s へ加速（ease-in）。</summary>
    public static class CableMath
    {
        public const float StartSpeed = 5f, MaxSpeed = 16f, RampSeconds = 1f;
        const float RampDistance = (StartSpeed + MaxSpeed) * 0.5f * RampSeconds;

        public static float SpeedAt(float t) => t <= 0f ? StartSpeed : StartSpeed + (MaxSpeed - StartSpeed) * Mathf.Min(1f, t / RampSeconds);

        /// <summary>滑り始めから t 秒で進んだ距離(m)。</summary>
        public static float DistanceAt(float t)
        {
            if (t <= 0f) return 0f;
            if (t <= RampSeconds) return StartSpeed * t + 0.5f * (MaxSpeed - StartSpeed) / RampSeconds * t * t;
            return RampDistance + MaxSpeed * (t - RampSeconds);
        }

        /// <summary>長さ length(m) を滑りきるまでの秒数。</summary>
        public static float DurationFor(float length)
        {
            if (length <= 0f) return 0f;
            if (length <= RampDistance)
            {
                float a = 0.5f * (MaxSpeed - StartSpeed) / RampSeconds;
                return (-StartSpeed + Mathf.Sqrt(StartSpeed * StartSpeed + 4f * a * length)) / (2f * a);
            }
            return RampSeconds + (length - RampDistance) / MaxSpeed;
        }

        /// <summary>電線は両端の塔のどちらかが充電中なら使える。</summary>
        public static bool IsUsable(bool charged1, bool charged2) => charged1 || charged2;

        /// <summary>電線に沿った位置（たるみ付き）。f は 0..1、sag はたるみの最大(m)。</summary>
        public static Vector3 PointOn(Vector3 a, Vector3 b, float f, float sag)
        {
            f = Mathf.Clamp01(f);
            Vector3 p = Vector3.Lerp(a, b, f);
            p.y -= Mathf.Sin(f * Mathf.PI) * sag;
            return p;
        }
    }

    /// <summary>電気の通り道（どの塔が何を動かすか）と保存の鍵。</summary>
    public static class FortressPower
    {
        // 仕掛けごとの「雷を呼ぶ避雷針」（FortressCallRod の id）。呼ぶと雷が落ちて、つながった仕掛けが動き、保存される。
        public const string CallPier = "call_pier";       // 桟橋の門（最初に覚える決まり。暗渠の格子も同時に開く）
        public const string CallKeep = "call_keep";       // 内郭の南門
        public const string CallLift = "call_lift";       // 昇降機
        public const string CallWall = "call_wall";       // 中庭の隠し壁（崩れて隠し部屋）
        public const string CallVault = "call_vault";     // 宝物庫の封印

        public const string KeyPierGate = "gate:pier";
        public const string KeyGate = "gate:keep";
        public const string KeyLiftPowered = "lift:powered";
        public const string KeyWall = "wall:hidden";
        public const string KeyVault = "vault:burned";
        public const string KeyVista = "vista";

        public static string Key(string region, string name) => region + ":" + name;
    }

    /// <summary>昇降機：下（船渠）と上の間を一定の速さで動く。電気が通っている間か、一度でも動かした後は両端から呼べる。</summary>
    public sealed class LiftModel
    {
        public const float Speed = 4.5f; // m/s
        readonly float _travel;
        float _pos;       // 下端からの高さ(m)
        int _target;      // 0=下 1=上

        public LiftModel(float travel, bool startAtTop = false)
        {
            _travel = Mathf.Max(0.1f, travel);
            _target = startAtTop ? 1 : 0;
            _pos = startAtTop ? _travel : 0f;
        }

        public float Position => _pos;
        public float Normalized => _pos / _travel;
        public bool Moving => Mathf.Abs(_pos - _target * _travel) > 0.001f;
        public bool AtBottom => _pos <= 0.001f;
        public bool AtTop => _pos >= _travel - 0.001f;
        public int Target => _target;

        /// <summary>動かせるか：充電中か、一度でも動かして永続的に電気が通った後。</summary>
        public static bool CanOperate(bool charged, bool permanent) => charged || permanent;

        /// <summary>目的の端へ送る（0=下 1=上）。動いている間は受けない。送れたら true。</summary>
        public bool Send(int end)
        {
            if (Moving) return false;
            end = Mathf.Clamp(end, 0, 1);
            if ((end == 0 && AtBottom) || (end == 1 && AtTop)) return false;
            _target = end;
            return true;
        }

        /// <summary>今いる端と反対の端へ送る。</summary>
        public bool SendOpposite() => Send(AtBottom ? 1 : 0);

        public void Tick(float dt)
        {
            float goal = _target * _travel;
            _pos = Mathf.MoveTowards(_pos, goal, Speed * Mathf.Max(0f, dt));
        }
    }

    /// <summary>
    /// 第 5 章の「今やること」（2026-11-27 のギミック整理）。ルールは 1 つだけ：<b>仕掛けの横の避雷針で雷を呼ぶと開く</b>。
    /// 順番＝桟橋の門 → 拠点の制圧 → 内郭の南門 → 祭壇。純粋関数（テスト可能）。表示は FortressPresenter が画面上部へ出す。
    /// </summary>
    public enum FortressStep { PierGate, Camps, KeepGate, Altar, None }

    public static class FortressObjective
    {
        /// <summary>今の段階。祭壇（北の堤道の先）まで来たらもう案内しない（None）。</summary>
        public static FortressStep Decide(bool pierGateOpen, int campsTotal, int campsCaptured, bool keepGateOpen, bool atAltar)
        {
            if (atAltar) return FortressStep.None;
            if (!pierGateOpen) return FortressStep.PierGate;
            if (campsTotal > 0 && campsCaptured < campsTotal) return FortressStep.Camps;
            if (!keepGateOpen) return FortressStep.KeepGate;
            return FortressStep.Altar;
        }

        public static string Text(FortressStep step, int campsTotal, int campsCaptured)
        {
            switch (step)
            {
                case FortressStep.PierGate: return "南門を開けろ。横の避雷針で雷を呼ぶ [↑ / G]";
                case FortressStep.Camps: return $"拠点を制圧しろ（{campsCaptured} / {campsTotal}）";
                case FortressStep.KeepGate: return "内郭の南門を開けろ。横の避雷針で雷を呼ぶ [↑ / G]";
                case FortressStep.Altar: return "嵐の祭壇へ。内郭の北の堤道を進め";
                default: return null;
            }
        }
    }
}

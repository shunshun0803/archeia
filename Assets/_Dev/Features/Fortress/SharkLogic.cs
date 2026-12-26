using System.Collections.Generic;
using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    // 第 5 章④ 最後のボス「嵐牙の番人テュポーン」（サメ）の純粋ロジック。
    // MonoBehaviour・シーンを一切触らない＝EditMode テストで固める。見た目・当たり・シーンへの橋渡しは SharkPresenter が行う。
    // 数値（しきい値・秒数・距離）は SharkRules に集めた。強さの調整はここだけ。

    /// <summary>サメ戦の 3 つの形態（HP で決まる）。Land＝陸の戦い／Storm＝嵐をまとう（HP 60%）／Sunk＝甲板が沈む（HP 30%）。</summary>
    public enum SharkPhase { Land = 1, Storm = 2, Sunk = 3 }

    /// <summary>サメ戦の数値。</summary>
    public static class SharkRules
    {
        /// <summary>この HP 割合以下で嵐の形態（嵐の目が祭壇へ寄って居座る）。BossSettings.Phase2Threshold と同じ値にする。</summary>
        public const float StormThreshold = 0.6f;
        /// <summary>この HP 割合以下で甲板が沈む（水中の形態）。</summary>
        public const float SunkThreshold = 0.3f;

        /// <summary>嵐の目が祭壇へ寄りきるまでの秒数（寄ったあとはそのまま居座る）。</summary>
        public const float StormLockSeconds = 4f;

        /// <summary>避雷針の雷でサメが痺れる距離（避雷針の足元からサメの体まで、水平）。</summary>
        public const float RodShockRadius = 6f;
        /// <summary>痺れた後、次に痺れるまでの秒数（連続で転ばせ続けられないように）。</summary>
        public const float RodShockCooldown = 10f;
        /// <summary>痺れで削る体勢（最大体勢に対する割合）。体勢が半分を切っていれば、そのまま転ぶ。</summary>
        public const float RodShockPoiseRatio = 0.55f;
        /// <summary>この体勢の割合以下なら痺れで必ずダウンする。</summary>
        public const float RodShockKnockdownPoise = 0.5f;
        /// <summary>痺れで入るダメージ（最大 HP に対する割合）。</summary>
        public const float RodShockDamageRatio = 0.04f;

        /// <summary>甲板が沈む秒数と、沈む深さ(m)。深さは甲板の上面が地形（1.2m）より下へ隠れる量。</summary>
        public const float DeckSinkSeconds = 3f;
        public const float DeckDrop = 3f;

        /// <summary>水中の形態で、島の上の相手を雷が余分に狙う確率。</summary>
        public const float ElevatedStrikeChance = 0.35f;
        /// <summary>島の上にいるとみなす、床の水面からの高さ(m)。</summary>
        public const float IslandFreeboard = 0.5f;

        /// <summary>突進が残す雷の道：生きている秒数・同じ所に敷く間隔(m)・当たりの半径・継続ダメージの間隔と量。</summary>
        public const float TrailLifetime = 3.5f;
        public const float TrailSpacing = 2.2f;
        public const float TrailRadius = 1.6f;
        public const float TrailTickSeconds = 0.5f;
        public const float TrailDamage = 7f;

        /// <summary>技が呼ぶ落雷の本数（3〜5）・散らす半径・1 本ずつ遅らせる秒数。</summary>
        public const int CallMin = 3, CallMax = 5;
        public const float CallRadius = 5.5f;
        public const float CallStagger = 0.22f;
    }

    /// <summary>
    /// 形態の見張り。HP の割合から今の形態を決める。形態は戻らない（HP は増えない・やり直しは <see cref="Reset"/>）。
    /// 1 回の呼び出しで 1 段ずつ進む＝一撃で 70%→20% に落ちても、嵐 → 水中の順に 1 回ずつ「入った」知らせが出る。
    /// </summary>
    public sealed class SharkPhaseTracker
    {
        public SharkPhase Phase { get; private set; } = SharkPhase.Land;

        /// <summary>HP の割合を渡す。次の形態へ入った時だけ true と入った形態を返す。</summary>
        public bool Advance(float hpRatio, out SharkPhase entered)
        {
            entered = Phase;
            if (Phase == SharkPhase.Land && hpRatio <= SharkRules.StormThreshold) { Phase = SharkPhase.Storm; entered = Phase; return true; }
            if (Phase == SharkPhase.Storm && hpRatio <= SharkRules.SunkThreshold) { Phase = SharkPhase.Sunk; entered = Phase; return true; }
            return false;
        }

        public void Reset() => Phase = SharkPhase.Land;
    }

    /// <summary>
    /// 嵐の目の居座り。嵐の形態に入ると、嵐の目の位置を軌道から祭壇の中心へ <see cref="SharkRules.StormLockSeconds"/> かけて寄せて、そこに留める。
    /// 重み 0＝いつもの軌道、1＝祭壇に固定。やり直し・撃破で重みを 0 へ戻す（戻る時は同じ秒数で軌道へ）。
    /// </summary>
    public sealed class StormLockModel
    {
        float _weight;
        bool _locked;

        public float Weight => _weight;
        public bool Locked => _locked;

        public void SetLocked(bool locked) => _locked = locked;

        public void Tick(float deltaTime) =>
            _weight = Mathf.MoveTowards(_weight, _locked ? 1f : 0f, Mathf.Max(0f, deltaTime) / SharkRules.StormLockSeconds);

        public void Snap(bool locked) { _locked = locked; _weight = locked ? 1f : 0f; }

        /// <summary>軌道の位置 orbit と祭壇の中心 altar を重みで混ぜる（SmoothStep＝寄り始めと着く所がなめらか）。</summary>
        public static Vector2 Blend(Vector2 orbit, Vector2 altar, float weight) =>
            Vector2.Lerp(orbit, altar, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(weight)));
    }

    public enum RodShockKind { None, Stagger, Knockdown }

    /// <summary>避雷針の痺れの結果。DamageRatio・PoiseRatio は最大 HP・最大体勢に対する割合。</summary>
    public readonly struct RodShockResult
    {
        public readonly RodShockKind Kind;
        public readonly float DamageRatio;
        public readonly float PoiseRatio;
        public RodShockResult(RodShockKind kind, float damageRatio, float poiseRatio) { Kind = kind; DamageRatio = damageRatio; PoiseRatio = poiseRatio; }
        public bool Shocked => Kind != RodShockKind.None;
    }

    /// <summary>
    /// 避雷針（と呼び針）に雷が落ちた時、サメが近くにいれば痺れさせるかの判定。
    /// 近く＝避雷針の足元から水平に <see cref="SharkRules.RodShockRadius"/> 以内。空中・水中に潜っている・ダウン中・撃破後（vulnerable=false）は痺れない。
    /// 痺れると体勢が大きく削れる：体勢が半分以下なら必ずダウン、そうでなければ大きなよろめき（体勢を削るだけ）。
    /// </summary>
    public sealed class RodShockModel
    {
        float _lastShock = float.NegativeInfinity;

        public RodShockResult Evaluate(Vector3 sharkPosition, Vector3 shockPoint, bool vulnerable, float poiseRatio, float now)
        {
            if (!vulnerable) return default;
            if (now - _lastShock < SharkRules.RodShockCooldown) return default;
            var d = new Vector2(sharkPosition.x - shockPoint.x, sharkPosition.z - shockPoint.z);
            if (d.magnitude > SharkRules.RodShockRadius) return default;
            _lastShock = now;
            var kind = poiseRatio <= SharkRules.RodShockKnockdownPoise ? RodShockKind.Knockdown : RodShockKind.Stagger;
            return new RodShockResult(kind, SharkRules.RodShockDamageRatio, SharkRules.RodShockPoiseRatio);
        }

        public void Reset() => _lastShock = float.NegativeInfinity;
    }

    /// <summary>甲板が沈む進み具合。Start から <see cref="SharkRules.DeckSinkSeconds"/> かけて 0→1、沈む量は SmoothStep。</summary>
    public sealed class DeckSinkModel
    {
        float _t;
        bool _started;

        public bool Started => _started;
        public float Progress => _t;
        public bool Done => _started && _t >= 1f;

        /// <summary>甲板の下がり量(m、正)。</summary>
        public float Drop => SharkRules.DeckDrop * Mathf.SmoothStep(0f, 1f, _t);

        public void Start() => _started = true;

        public void Tick(float deltaTime)
        {
            if (!_started) return;
            _t = Mathf.Min(1f, _t + Mathf.Max(0f, deltaTime) / SharkRules.DeckSinkSeconds);
        }

        public void Reset() { _started = false; _t = 0f; }
    }

    /// <summary>水中の形態の調整値（サメの BossSettings に重ねる）。大跳躍の仕組みを「水へ潜って足元から飛び出す」に使い回す（ヘビの地中と同じ）。</summary>
    public static class SharkSwimTuning
    {
        /// <summary>潜る深さ(m)。水（甲板の上 0.8m）の下の見えない所まで。</summary>
        public const float DiveAltitude = -6f;
        /// <summary>背びれが近づく＋足元に泡の輪が出ている時間（予告）。LeapHangSeconds ＋ LeapFallSeconds。</summary>
        public const float WarningSeconds = 1.6f;

        public static BossSettings Apply(BossSettings s)
        {
            s.LeapChance = 0.9f;            // 隙のたびにほぼ潜る＝泳ぐサメ
            s.LeapPhase = 1;
            s.LeapCooldown = 1.0f;
            s.LeapChain = 3;                // 続けて 3 回襲う
            s.LeapTakeOffPoint = 0.1f;
            s.LeapAltitude = DiveAltitude;
            s.LeapRiseSeconds = 0.5f;
            s.LeapHangSeconds = 1.3f;       // 背びれが近づく間（泡の輪の予告）
            s.LeapFallSeconds = 0.3f;       // 足元から飛び出す
            s.LeapDamage = 28f;
            s.LeapBlastRadius = 4.2f;       // 島の上は届きにくい広さ
            s.LeapRecoverySeconds = 2.2f;   // 浮き上がった隙＝ダメージを与えるチャンス
            s.StrafeChance = 0f;
            s.FlightChance = 0f;
            s.BaseSpeed = Mathf.Max(s.BaseSpeed, 1f) * 1.08f;
            s.Phase2Speed = Mathf.Max(s.Phase2Speed, 1f) * 1.08f;
            return s;
        }

        /// <summary>水中の形態の設定として妥当か（組み立てとテストの確認用）。</summary>
        public static bool IsSwimmer(in BossSettings s) =>
            s.LeapChance >= 0.5f && s.LeapAltitude < 0f && s.LeapHangSeconds + s.LeapFallSeconds >= 1f && s.LeapRecoverySeconds >= 1.5f;
    }

    /// <summary>背びれの動き：潜った場所から、飛び出す所まで、予告の間に滑る（だんだん速く）。</summary>
    public static class FinPath
    {
        /// <summary>経過 elapsed／全体 total での背びれの水平位置（ease-in＝最初はゆっくり、飛び出す直前に速い）。</summary>
        public static Vector3 Position(Vector3 start, Vector3 target, float elapsed, float total)
        {
            if (total <= 0f) return target;
            float f = Mathf.Clamp01(elapsed / total);
            float eased = f * f * (3f - 2f * f) * 0.5f + f * f * 0.5f; // smoothstep と 2 乗の平均＝後ろ寄りの加速
            Vector3 p = Vector3.Lerp(start, target, eased);
            // 左右へ小さく蛇行する（近づくほど収まる）。進む向きに垂直。
            Vector3 dir = target - start; dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
                p += side * Mathf.Sin(f * 9f) * 0.9f * (1f - f);
            }
            return p;
        }

        /// <summary>背びれを見せるか：潜りきってから（0.0）飛び出す直前の 0.25 秒前まで。</summary>
        public static bool Visible(float elapsed, float total) => elapsed >= 0f && elapsed < total - 0.1f;
    }

    /// <summary>島（水に沈んでも残る石の台）の判定と、島の上の相手への飛び出しの逸らし方。</summary>
    public static class IslandMath
    {
        /// <summary>水平の位置が島（一辺 2*halfSize の四角、中心 center）の上か。margin は縁の余裕。</summary>
        public static bool Contains(Vector3 center, float halfSize, Vector3 point, float margin = 0.3f) =>
            Mathf.Abs(point.x - center.x) <= halfSize + margin && Mathf.Abs(point.z - center.z) <= halfSize + margin;

        /// <summary>足が島の上にいるか（水平が島の中で、足の高さが水面より freeboard 以上高い）。</summary>
        public static bool OnIsland(IReadOnlyList<Vector3> centers, float halfSize, Vector3 feet, float waterLevel)
        {
            if (centers == null || feet.y < waterLevel + SharkRules.IslandFreeboard) return false;
            for (int i = 0; i < centers.Count; i++) if (Contains(centers[i], halfSize, feet)) return true;
            return false;
        }

        /// <summary>
        /// 島の上のプレイヤーへの飛び出しの狙い：島のすぐ外の水面へ逸らす（島の中心から相手の向きへ halfSize＋outside）。
        /// 島の上にいなければ元の位置のまま。島の真ん中にいれば爆風（半径 4.2m）は届かず、縁に寄るほど巻き込まれる。
        /// </summary>
        public static Vector3 Retarget(IReadOnlyList<Vector3> centers, float halfSize, Vector3 feet, float waterLevel, float outside = 2.6f)
        {
            if (centers == null || feet.y < waterLevel + SharkRules.IslandFreeboard) return feet;
            for (int i = 0; i < centers.Count; i++)
            {
                if (!Contains(centers[i], halfSize, feet)) continue;
                Vector3 d = feet - centers[i]; d.y = 0f;
                // 真ん中ぴったりなら南（-Z）側へ。
                d = d.sqrMagnitude < 0.01f ? Vector3.back : d.normalized;
                Vector3 p = centers[i] + d * (halfSize * 1.41f + outside); // 四角の角までの距離で外へ出す
                p.y = waterLevel;
                return p;
            }
            return feet;
        }
    }

    /// <summary>突進が残す雷の道。一定間隔で点を置き、3.5 秒で消える。上に立つと 0.5 秒ごとに継続ダメージ。</summary>
    public sealed class LightningTrail
    {
        struct Seg { public Vector3 Pos; public float Born; }

        readonly List<Seg> _segs = new List<Seg>();
        float _nextTick;

        public int Count => _segs.Count;

        /// <summary>サメの位置を渡す。前の点から <see cref="SharkRules.TrailSpacing"/> 以上動いていれば点を足す。足したら true。</summary>
        public bool Lay(Vector3 position, float now)
        {
            if (_segs.Count > 0)
            {
                var last = _segs[_segs.Count - 1].Pos;
                var d = new Vector2(position.x - last.x, position.z - last.z);
                if (d.magnitude < SharkRules.TrailSpacing) return false;
            }
            _segs.Add(new Seg { Pos = position, Born = now });
            return true;
        }

        /// <summary>寿命の過ぎた点を捨てる。</summary>
        public void Expire(float now)
        {
            for (int i = _segs.Count - 1; i >= 0; i--)
                if (now - _segs[i].Born > SharkRules.TrailLifetime) _segs.RemoveAt(i);
        }

        /// <summary>相手の足が道に触れているか（生きている点の半径内）。</summary>
        public bool Touching(Vector3 feet, float now)
        {
            for (int i = 0; i < _segs.Count; i++)
            {
                if (now - _segs[i].Born > SharkRules.TrailLifetime) continue;
                var d = new Vector2(feet.x - _segs[i].Pos.x, feet.z - _segs[i].Pos.z);
                if (d.magnitude <= SharkRules.TrailRadius) return true;
            }
            return false;
        }

        /// <summary>触れていて、前の継続ダメージから間隔が空いていれば true（ダメージを入れる）。</summary>
        public bool TryTick(Vector3 feet, float now)
        {
            if (now < _nextTick || !Touching(feet, now)) return false;
            _nextTick = now + SharkRules.TrailTickSeconds;
            return true;
        }

        /// <summary>生きている点の位置（見た目の更新用）。</summary>
        public void CopyAlive(float now, List<Vector3> into)
        {
            into.Clear();
            for (int i = 0; i < _segs.Count; i++) if (now - _segs[i].Born <= SharkRules.TrailLifetime) into.Add(_segs[i].Pos);
        }

        public void Clear() { _segs.Clear(); _nextTick = 0f; }
    }

    /// <summary>プレイヤーの周りに落とす雷の位置。3〜5 本を輪に散らす（1 本は必ず足元寄り）。</summary>
    public static class StrikeCallPattern
    {
        public static int CountFor(System.Random rng) => rng.Next(SharkRules.CallMin, SharkRules.CallMax + 1);

        /// <summary>center の周り radius 以内に count 本ぶんの位置（水平）。角度を均等に割って少し揺らす。</summary>
        public static List<Vector3> Points(Vector3 center, float radius, int count, System.Random rng)
        {
            var list = new List<Vector3>(count);
            if (count <= 0) return list;
            double a0 = rng.NextDouble() * System.Math.PI * 2.0;
            for (int i = 0; i < count; i++)
            {
                double a = a0 + i * System.Math.PI * 2.0 / count + (rng.NextDouble() - 0.5) * 0.4;
                // 1 本目は足元に近く（動かないと当たる）、あとは輪の外へ。
                float r = i == 0 ? radius * 0.25f : radius * (0.55f + (float)rng.NextDouble() * 0.45f);
                list.Add(new Vector3(center.x + (float)System.Math.Cos(a) * r, center.y, center.z + (float)System.Math.Sin(a) * r));
            }
            return list;
        }

        /// <summary>i 本目の雷を落とすまでの遅れ（秒）。</summary>
        public static float DelayOf(int i) => i * SharkRules.CallStagger;
    }
}

using UnityEngine;

namespace TinkerTinker.Lantern
{
    /// <summary>灯籠の種類（第 3 章「霧の湿地」の霧払いの灯）。</summary>
    public enum LanternKind
    {
        /// <summary>大灯籠：大きく晴らし（30m 前後）、ずっと灯る（保存）。3 つ灯すと祭殿への近道の赤い霧が晴れる。</summary>
        Great,
        /// <summary>灯籠：道沿いの小さな灯（15m 前後）。ずっと灯る（保存）。</summary>
        Small,
        /// <summary>残り火の灯籠：しばらくで消える（保存しない・何度でも灯せる）。灯の足場を浮かべる＝消える前に渡りきる。</summary>
        Timed,
    }

    /// <summary>
    /// 灯籠 1 つの状態（純粋 C#・テスト LanternTests）。灯す → 霧を押し退けながら半径が広がる → （残り火なら）消える前に縮んで消える。
    /// 見た目・霧への書き込みは FogLantern（MonoBehaviour）が毎フレームこの値を読んで行う。
    /// </summary>
    public sealed class LanternState
    {
        public readonly LanternKind Kind;
        public readonly float Duration;     // 残り火の灯っている秒数（Great/Small は使わない）
        public readonly float GrowSeconds;  // 灯してから半径がいっぱいになるまで（霧が押し退けられていく見え方）
        public readonly float ShrinkSeconds; // 残り火が消える前に縮む秒数

        public bool IsLit { get; private set; }
        /// <summary>灯してからの秒数。</summary>
        public float Age { get; private set; }

        public LanternState(LanternKind kind, float duration = 40f, float growSeconds = 2.5f, float shrinkSeconds = 6f)
        {
            Kind = kind;
            Duration = Mathf.Max(1f, duration);
            GrowSeconds = Mathf.Max(0.01f, growSeconds);
            ShrinkSeconds = Mathf.Clamp(shrinkSeconds, 0.01f, Duration);
        }

        /// <summary>保存されて残る灯（大灯籠・灯籠）か。</summary>
        public bool Persistent => Kind != LanternKind.Timed;

        /// <summary>灯せるか（消えている時だけ）。</summary>
        public bool CanLight => !IsLit;

        /// <summary>灯す。instant＝最初から半径いっぱい（保存から戻す時）。灯せなければ false。</summary>
        public bool Light(bool instant = false)
        {
            if (IsLit) return false;
            IsLit = true;
            Age = instant ? GrowSeconds : 0f;
            return true;
        }

        /// <summary>時間を進める。残り火は Duration で消える（消えた瞬間 true）。</summary>
        public bool Tick(float dt)
        {
            if (!IsLit) return false;
            Age += Mathf.Max(0f, dt);
            if (Kind == LanternKind.Timed && Age >= Duration)
            {
                IsLit = false;
                Age = 0f;
                return true;
            }
            return false;
        }

        /// <summary>晴らす半径の割合（0..1）：灯すと GrowSeconds でなめらかに広がり、残り火は最後の ShrinkSeconds で縮む。</summary>
        public float RadiusFactor
        {
            get
            {
                if (!IsLit) return 0f;
                float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Age / GrowSeconds));
                if (Kind != LanternKind.Timed) return grow;
                float shrink = Mathf.Clamp01((Duration - Age) / ShrinkSeconds);
                return grow * Mathf.SmoothStep(0f, 1f, shrink);
            }
        }

        /// <summary>残り火の残り秒数（灯っていなければ 0、ずっと灯る灯籠は無限）。</summary>
        public float Remaining => !IsLit ? 0f : Kind == LanternKind.Timed ? Mathf.Max(0f, Duration - Age) : float.PositiveInfinity;

        /// <summary>消えかけ（残り火の最後の ShrinkSeconds）＝炎が揺らいで知らせる。</summary>
        public bool Fading => IsLit && Kind == LanternKind.Timed && Duration - Age < ShrinkSeconds;
    }

    /// <summary>灯籠まわりの判定（純粋関数・テスト LanternTests）。</summary>
    public static class LanternMath
    {
        /// <summary>点 p が、中心 c・半径 r の晴れた球の「内側（縁の margin 割は除く）」にあるか。灯の足場が浮かぶ条件。</summary>
        public static bool InsideClear(Vector3 p, Vector3 c, float r, float margin = 0.15f) =>
            r > 0f && (p - c).sqrMagnitude <= (r * (1f - margin)) * (r * (1f - margin));

        /// <summary>灯の足場の浮かび具合（0＝沈んでいる、1＝浮いて乗れる）を目標へ一定の速さで近づける。</summary>
        public static float StepRise(float current, bool lit, float dt, float riseSeconds = 0.6f, float sinkSeconds = 1.2f)
        {
            float target = lit ? 1f : 0f;
            float speed = 1f / Mathf.Max(0.01f, lit ? riseSeconds : sinkSeconds);
            return Mathf.MoveTowards(current, target, speed * Mathf.Max(0f, dt));
        }

        /// <summary>乗れる（当たり判定がある）浮かび具合のしきい値。</summary>
        public const float SolidRise = 0.7f;

        /// <summary>必要な灯籠が全部灯っているか（赤い霧の壁が晴れる条件）。必要な物が 0 個なら晴れている。</summary>
        public static bool AllLit(bool[] lit)
        {
            if (lit == null) return true;
            foreach (var l in lit) if (!l) return false;
            return true;
        }
    }
}

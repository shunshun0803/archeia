using System;

namespace TinkerTinker.Volcano
{
    /// <summary>炉の周期、祭壇の溜め、溶岩に触れた時の調整値。</summary>
    public static class VolcanoTuning
    {
        public const int LayerCount = 3;
        public const double PulseSeconds = 24.0;
        public const float LavaLow = 0f;
        public const float LavaHigh = 3.5f;
        public const double IgnitionSeconds = 2.0;
        public const float ContactDamage = 18f;
        public const float ContactInvulnerabilitySeconds = 1f;
    }

    /// <summary>一つの層の祭壇。溜めを始め、完了した瞬間を一度だけ通知できる。</summary>
    public sealed class FurnaceAltarState
    {
        double? _startedAt;

        public FurnaceAltarState(int layer)
        {
            if (layer < 1 || layer > VolcanoTuning.LayerCount)
                throw new ArgumentOutOfRangeException(nameof(layer));
            Layer = layer;
        }

        public int Layer { get; }
        public string SaveKey => FormattableString.Invariant($"ch6:altar:{Layer}");
        public bool IsLit { get; private set; }
        public bool IsCharging => _startedAt.HasValue;

        public bool TryStart(double now)
        {
            if (IsLit || IsCharging || double.IsNaN(now) || double.IsInfinity(now)) return false;
            _startedAt = now;
            return true;
        }

        public float ProgressAt(double now)
        {
            if (IsLit) return 1f;
            if (!_startedAt.HasValue || double.IsNaN(now)) return 0f;
            return (float)Math.Max(0.0, Math.Min(1.0, (now - _startedAt.Value) / VolcanoTuning.IgnitionSeconds));
        }

        public void Cancel() => _startedAt = null;

        /// <summary>今回灯った時だけ真を返す。呼び出し側で扉を開き、保存する。</summary>
        public bool Tick(double now)
        {
            if (!_startedAt.HasValue || !(now - _startedAt.Value >= VolcanoTuning.IgnitionSeconds)
                || double.IsInfinity(now)) return false;
            Restore(true);
            return true;
        }

        /// <summary>保存済みの状態を反映し、途中の溜めを破棄する。</summary>
        public void Restore(bool lit)
        {
            IsLit = lit;
            Cancel();
        }
    }

    /// <summary>祭壇の状態を共有し、各層の溶岩の高さを時刻から求める。</summary>
    public sealed class LavaPulseModel
    {
        readonly FurnaceAltarState[] _altars = new FurnaceAltarState[VolcanoTuning.LayerCount];

        public LavaPulseModel()
        {
            for (int i = 0; i < _altars.Length; i++)
                _altars[i] = new FurnaceAltarState(i + 1);
        }

        public FurnaceAltarState Altar(int layer)
        {
            if (layer < 1 || layer > _altars.Length)
                throw new ArgumentOutOfRangeException(nameof(layer));
            return _altars[layer - 1];
        }

        /// <summary>章の開始からのゲーム内秒数を使う。周期の前半で満ち、後半で引く。</summary>
        public float HeightAt(int layer, double elapsedSeconds)
        {
            // layer 0＝祭壇の無い溶岩（炉の底の最後の関門）。常に脈打つ。
            if (layer >= 1 && Altar(layer).IsLit) return VolcanoTuning.LavaLow;
            return PulseAt(elapsedSeconds);
        }

        /// <summary>祭壇に関係なく、時刻だけで決まる炉の鼓動の高さ。</summary>
        public static float PulseAt(double elapsedSeconds)
        {
            if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) return VolcanoTuning.LavaLow;

            double phase = Math.Max(0.0, elapsedSeconds) % VolcanoTuning.PulseSeconds / VolcanoTuning.PulseSeconds;
            double t = 1.0 - Math.Abs(2.0 * phase - 1.0);
            double eased = t * t * (3.0 - 2.0 * t);
            return (float)(VolcanoTuning.LavaLow + (VolcanoTuning.LavaHigh - VolcanoTuning.LavaLow) * eased);
        }
    }

    /// <summary>溶岩の範囲内で、足が水面に届いた時のダメージと陸への復帰を判定する。</summary>
    public static class LavaContactRules
    {
        public static (bool ReturnToLand, float Damage, float InvulnerabilitySeconds) Decide(
            float footY, float lavaY, bool inLavaArea, bool invulnerable)
        {
            if (!inLavaArea || !(footY <= lavaY)) return (false, 0f, 0f);
            if (invulnerable) return (true, 0f, 0f);
            return (true, VolcanoTuning.ContactDamage, VolcanoTuning.ContactInvulnerabilitySeconds);
        }
    }

    public enum VolcanoStep { FirstLayer, SecondLayer, ThirdLayer, CoreAltar, None }

    /// <summary>最初に灯っていない層を案内する。到達できる順番は地形と扉が決める。</summary>
    public static class VolcanoObjective
    {
        public static VolcanoStep Decide(bool firstLit, bool secondLit, bool thirdLit, bool atCoreAltar)
        {
            if (atCoreAltar) return VolcanoStep.None;
            if (!firstLit) return VolcanoStep.FirstLayer;
            if (!secondLit) return VolcanoStep.SecondLayer;
            if (!thirdLit) return VolcanoStep.ThirdLayer;
            return VolcanoStep.CoreAltar;
        }

        public static string Text(VolcanoStep step) => step switch
        {
            VolcanoStep.FirstLayer => "第1層の炉の火を灯せ [↑ / G]",
            VolcanoStep.SecondLayer => "第2層の炉の火を灯せ [↑ / G]",
            VolcanoStep.ThirdLayer => "第3層の炉の火を灯せ [↑ / G]",
            VolcanoStep.CoreAltar => "炉心の祭壇へ",
            _ => null,
        };
    }
}

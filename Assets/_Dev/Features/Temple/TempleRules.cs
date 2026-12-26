using System.Collections.Generic;

namespace TinkerTinker.Temple
{
    /// <summary>
    /// 寺院の機構（第 4 章）の決まり（純粋な関数＝テストできる）。
    ///
    /// 【寺院の機構】古代の技師が築いた寺院は「生きた仕掛け」で、赤い光に軋んで道が閉ざされている。
    ///   機構（大歯車・水車・鐘など）を一度動かすと、つながった仕掛け（跳ね橋・封印の扉）が動いて道が開く。
    ///   動かした機構は保存（「地方:mech:id」）＝次からはシーンの始めに動いた状態。
    /// </summary>
    public static class TempleRules
    {
        /// <summary>機構の保存のキー（ProgressModel のスイッチ）。</summary>
        public static string Key(string regionId, string mechanismId) => (regionId ?? "") + ":mech:" + mechanismId;

        /// <summary>扉が開くか：決められた機構が全部動いている（決まりが空なら閉じたまま＝配線忘れで勝手に開かない）。</summary>
        public static bool GateOpen(IReadOnlyList<bool> required)
        {
            if (required == null || required.Count == 0) return false;
            foreach (var on in required) if (!on) return false;
            return true;
        }

        /// <summary>動いている機構の数（知らせの「k / n」に使う）。</summary>
        public static int CountActive(IReadOnlyList<bool> required)
        {
            int n = 0;
            if (required != null) foreach (var on in required) if (on) n++;
            return n;
        }

        /// <summary>
        /// 動きの進み具合（0..1）を、ゆっくり動き出してゆっくり止まる形に（重い石の仕掛けの手応え）。
        /// 跳ね橋の角度・封印の扉の沈み方に使う。
        /// </summary>
        public static float Ease(float t01)
        {
            if (t01 <= 0f) return 0f;
            if (t01 >= 1f) return 1f;
            return t01 * t01 * (3f - 2f * t01);
        }
    }
}

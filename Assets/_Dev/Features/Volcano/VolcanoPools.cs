using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 溶岩だまり（低い道の上で、炉の鼓動に合わせて上下する溶岩）の幾何と、案内の目的地の決め方。純粋関数（テスト対象）。
    ///
    /// 【なぜ床より 2m 下を基準にするか】鼓動の高さ h は 0〜3.5m。床の高さに足すと 75% の時間は足が溶岩に浸かってしまう。
    ///   床の 2m 下から数えると、床を越えるのは h &gt; 2m（周期の約 46%＝24 秒のうち約 11 秒）だけ＝引いている間に渡れる。
    /// </summary>
    public static class VolcanoPoolRules
    {
        /// <summary>溶岩が一番低い時、床より下にある深さ(m)。</summary>
        public const float Drop = 2f;

        /// <summary>だまりの溶岩の水面の高さ。</summary>
        public static float SurfaceY(float floorY, float pulseHeight) => floorY - Drop + pulseHeight;

        /// <summary>水平の円の中か。margin は円を広げる量（案内用の余裕）。</summary>
        public static bool Inside(Vector3 center, float radius, Vector3 point, float margin = 0f)
        {
            float dx = point.x - center.x, dz = point.z - center.z;
            float r = radius + margin;
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>見た目の円盤の大きさ 0..1。溶岩が床の下から顔を出すまでは小さく、床を越える頃にだまり全体へ広がる（突然現れない）。</summary>
        public static float DiscScale(float floorY, float pulseHeight)
        {
            float above = SurfaceY(floorY, pulseHeight) - (floorY - Drop);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(above / (Drop * 0.9f)));
        }

        /// <summary>その層の祭壇を最初に灯していないなら、その層の番号（1..3）。全部灯っていれば 0。</summary>
        public static int NextUnlitLayer(bool first, bool second, bool third) => !first ? 1 : !second ? 2 : !third ? 3 : 0;
    }
}

using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 敵撃破（単体・連続マルチキル）とレベルアップ時の画面演出レシピ（純粋 C#）。
    /// 大群をまとめて斬り伏せたときの「抜ける快感」と、レベルが上がった瞬間の高揚感を作る。
    /// いずれも Priority = 0 のため、パリィ・致命の一撃・ボス撃破などの大演出は上書きしない。
    /// </summary>
    public static class KillFx
    {
        /// <summary>この秒数以内の連続撃破をマルチキル（同時斬り伏せ）とみなす。</summary>
        public const float MultiKillWindowSeconds = 0.35f;

        /// <summary>
        /// 敵撃破の演出プロファイルを組み立てる。
        /// <paramref name="streak"/> が 1 は単体撃破、2 以上は短時間での連続撃破。
        /// 3 体以上の同時撃破では一瞬のマイクロヒットストップを入れて無双感を高める。
        /// </summary>
        public static ImpactProfile BuildKill(int streak)
        {
            int s = Mathf.Clamp(streak, 1, 5);
            bool multi = s >= 2;
            bool bigMulti = s >= 3;
            return new ImpactProfile
            {
                Duration = bigMulti ? 0.26f : multi ? 0.21f : 0.16f,
                RadialBlur = Mathf.Min(0.52f, 0.22f + (s - 1) * 0.08f),
                Chroma = Mathf.Min(0.45f, 0.16f + (s - 1) * 0.07f),
                // 単体撃破はフラッシュ 0 で画面のチカチカを防ぎ、2 体以上のマルチキル時のみ控えめな閃光を出す。
                Flash = multi ? Mathf.Min(0.14f, 0.06f + (s - 2) * 0.03f) : 0f,
                FlashColor = bigMulti
                    ? new Color(1.5f, 1.25f, 0.75f, 1f) // 大量撃破は暖かな金白
                    : new Color(1.25f, 1.2f, 1.1f, 1f),
                Vignette = bigMulti ? 0.25f : 0.12f,
                Desaturate = 0f,
                Center = new Vector2(0.5f, 0.5f),
                HitStopDuration = bigMulti ? 0.018f : 0f,
                HitStopScale = bigMulti ? 0.40f : 1f,
                Shake = Mathf.Min(0.32f, 0.12f + (s - 1) * 0.05f),
                ShakeDuration = bigMulti ? 0.2f : 0.13f,
                Priority = 0,
            };
        }

        /// <summary>レベルアップ時の祝福フラッシュ（暖金＋放射ブラー。戦闘の大演出を邪魔しない Priority = 0）。</summary>
        public static ImpactProfile BuildLevelUp() => new ImpactProfile
        {
            Duration = 0.45f,
            RadialBlur = 0.35f,
            Chroma = 0.18f,
            Flash = 0.22f,
            FlashColor = new Color(1.6f, 1.3f, 0.6f, 1f), // 眩しすぎない暖金
            Vignette = 0.2f,
            Desaturate = 0f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = 0f,
            HitStopScale = 1f,
            Shake = 0.14f,
            ShakeDuration = 0.18f,
            Priority = 0,
        };
    }
}

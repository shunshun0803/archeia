using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// パリィ成功の画面演出レシピ。回避成功（DodgeFx）と対になる「見切った」手応え：
    /// 一瞬強いスロー＋金白の閃光＋色収差。弾いた金属音の代わりに、画面を短く大きく揺らす。
    /// </summary>
    public static class ParryFx
    {
        public static ImpactProfile Build() => new ImpactProfile
        {
            Duration = 0.55f,
            RadialBlur = 0.72f,
            Chroma = 0.75f,
            Flash = 0.6f,
            FlashColor = new Color(2.4f, 2.0f, 1.2f), // 金白（HDR）
            Vignette = 0.35f,
            Desaturate = 0.3f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = 0.35f,
            HitStopScale = 0.12f,
            Shake = 0.38f,
            ShakeDuration = 0.28f,
            Priority = 1,
        };
    }
}

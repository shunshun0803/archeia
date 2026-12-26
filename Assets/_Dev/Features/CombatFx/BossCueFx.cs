using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// ボス戦の節目（<see cref="BossCueKind"/>）ごとの画面演出レシピ。CombatFxDirector が BossCue を受けて使う。
    ///
    /// 【狙い】プレイヤーの攻撃の演出（0.04 秒の短いフリーズ）より一段大きく・長くして、
    /// 「戦いの流れが変わった」ことを体で感じさせる。
    ///  ・着地   : ドンと一発の揺れ＋放射ブラー（重さ）
    ///  ・咆哮   : ゴゴゴと続く揺れ＋ブラー＋少し色が抜ける（威圧）
    ///  ・形態変化: 咆哮より強く、赤いフラッシュ＋大きく脱色（空気が変わった）
    ///  ・ダウン : 白フラッシュ＋0.15 秒のフリーズ（崩した手応え＝ご褒美）
    ///  ・撃破   : 1.4 秒のスローモーション＋白フラッシュ＋脱色（決着の余韻）
    /// 優先度 1 にして、同じフレームに来るプレイヤーの打撃演出（優先度 0）に上書きされないようにする。
    ///
    /// TODO: 値を詰める段階になったら CombatFxSettings に移して Inspector で調整できるようにする。
    /// </summary>
    public static class BossCueFx
    {
        static readonly Vector2 ScreenCenter = new Vector2(0.5f, 0.5f);

        /// <summary>種類に応じたレシピを作る。演出の無い種類なら false。</summary>
        public static bool TryBuild(BossCueKind kind, out ImpactProfile profile)
        {
            switch (kind)
            {
                case BossCueKind.LandingImpact:
                    profile = new ImpactProfile
                    {
                        Duration = 0.5f, RadialBlur = 0.5f, Chroma = 0.3f, Vignette = 0.3f,
                        FlashColor = Color.white,
                        Shake = 0.5f, ShakeDuration = 0.45f, ShakeRumble = false,
                    };
                    break;

                case BossCueKind.Roar:
                    profile = new ImpactProfile
                    {
                        Duration = 1.2f, RadialBlur = 0.6f, Chroma = 0.4f, Vignette = 0.5f, Desaturate = 0.2f,
                        FlashColor = Color.white,
                        Shake = 0.35f, ShakeDuration = 1.2f, ShakeRumble = true,
                    };
                    break;

                case BossCueKind.PhaseShift:
                    profile = new ImpactProfile
                    {
                        Duration = 1.6f, RadialBlur = 0.8f, Chroma = 0.6f, Vignette = 0.6f, Desaturate = 0.5f,
                        Flash = 0.35f, FlashColor = new Color(1.5f, 0.2f, 0.1f), // 赤（HDR）
                        Shake = 0.5f, ShakeDuration = 1.5f, ShakeRumble = true,
                    };
                    break;

                case BossCueKind.Knockdown:
                    profile = new ImpactProfile
                    {
                        Duration = 0.5f, RadialBlur = 0.7f, Chroma = 0.3f,
                        Flash = 0.5f, FlashColor = Color.white,
                        HitStopDuration = 0.15f, HitStopScale = 0.05f,
                        Shake = 0.4f, ShakeDuration = 0.35f, ShakeRumble = false,
                    };
                    break;

                case BossCueKind.Defeated:
                    profile = new ImpactProfile
                    {
                        Duration = 2f, RadialBlur = 0.5f, Vignette = 0.4f, Desaturate = 0.7f,
                        Flash = 0.8f, FlashColor = Color.white,
                        // 実時間 1.4 秒の間、時間を 0.2 倍に＝スローモーション（HitStopService は実時間で数える）。
                        HitStopDuration = 1.4f, HitStopScale = 0.2f,
                        Shake = 0.6f, ShakeDuration = 0.6f, ShakeRumble = false,
                    };
                    break;

                case BossCueKind.TakeOff:
                    profile = new ImpactProfile
                    {
                        Duration = 0.7f, RadialBlur = 0.35f, Chroma = 0.2f, Vignette = 0.25f,
                        FlashColor = Color.white,
                        Shake = 0.4f, ShakeDuration = 0.8f, ShakeRumble = true,
                    };
                    break;

                case BossCueKind.Stomp:
                    profile = new ImpactProfile
                    {
                        Duration = 0.35f, RadialBlur = 0.3f, Chroma = 0.25f,
                        FlashColor = Color.white,
                        Shake = 0.35f, ShakeDuration = 0.3f, ShakeRumble = false,
                    };
                    break;

                case BossCueKind.Geyser:
                    // 潮柱：小さな揺れだけ（何本も続けて噴くので、画面を白くしない）。
                    profile = new ImpactProfile
                    {
                        Duration = 0.2f, FlashColor = Color.white,
                        Shake = 0.12f, ShakeDuration = 0.18f, ShakeRumble = false,
                    };
                    break;

                default:
                    // Arrive（降りてくる途中）と Telegraph（予告の光は VFX 側）は画面演出なし。
                    profile = default;
                    return false;
            }

            profile.Center = ScreenCenter;
            profile.Priority = 1;
            if (profile.HitStopScale <= 0f) profile.HitStopScale = 1f;
            return true;
        }
    }
}

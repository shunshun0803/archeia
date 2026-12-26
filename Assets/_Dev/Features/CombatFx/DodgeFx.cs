using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 回避成功（無敵時間で攻撃をすり抜けた瞬間）の画面演出レシピ。
    ///
    /// 【狙い】ベヨネッタのウィッチタイムやゼンゼロの「極限回避」のように、見切った瞬間だけ世界がゆっくりになり、
    /// 青白い光と色の抜けで「今のは避けた」をはっきり伝える。普段の回避（色収差＋ビネットだけ）と差をつける。
    ///  ・時間: 実時間 0.45 秒だけ 0.3 倍速（スロー）。長すぎると爽快感より待たされ感が勝つ
    ///  ・画面: 青白いフラッシュ＋放射ブラー（避けた攻撃の位置から）＋少し脱色＋色収差
    ///  ・残像: CombatVfxDirector が同じイベントで青白い残像を長めに出す
    /// 優先度 1（プレイヤーの打撃演出に上書きされない）。
    ///
    /// TODO: 値を詰める段階で Inspector へ。将来は「スロー中は敵だけ遅い」（プレイヤーは等速）にすると反撃が気持ちいい。
    /// </summary>
    public static class DodgeFx
    {
        /// <summary>演出を出す最短の間隔（実秒）。1 回の回避で何発すり抜けても 1 回だけにするため。</summary>
        public const float MinInterval = 0.8f;

        /// <summary>回避成功の残像の色（HDR の青白）。</summary>
        public static readonly Color AfterimageColor = new Color(0.5f, 1.4f, 3.2f, 1f);

        public static ImpactProfile Build() => new ImpactProfile
        {
            Duration = 0.6f,
            RadialBlur = 0.45f,
            Chroma = 0.6f,
            Flash = 0.3f,
            FlashColor = new Color(0.5f, 1.2f, 2.0f), // 青白（HDR）
            Vignette = 0.35f,
            Desaturate = 0.35f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = 0.45f,
            HitStopScale = 0.3f,
            Priority = 1,
        };
    }
}

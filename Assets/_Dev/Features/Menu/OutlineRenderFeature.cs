using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TinkerTinker.Menu
{
    /// <summary>
    /// 輪郭線（FlatKit の Outline レンダラー機能）を実行時に ON/OFF する小さな道具（2026-11-15 試験導入）。
    ///
    /// 【なぜ名前で探すのか】FlatKit の型を直接参照すると、アセットを入れていない環境（ThirdParty は git 管理外）でコンパイルが通らない。
    /// そこで読み込み済みの ScriptableRendererFeature を型名 "FlatKitOutline" で探し、基底クラスの SetActive だけを使う。
    /// 機能が PC_Renderer / Mobile_Renderer に入っていなければ何もしない（安全）。
    ///
    /// 【ON/OFF の持ち方】アセット側の既定は OFF（Tinker/Look/Install Outline Feature）。ゲームの設定「輪郭線」を見て
    /// 各シーンの Presenter が起動時と変更時にこれを呼ぶ。UI は Screen Space Overlay なので、画面全体への後処理（輪郭線）に巻き込まれない。
    /// </summary>
    public static class OutlineRenderFeature
    {
        public const string TypeName = "FlatKitOutline";

        /// <summary>読み込み済みの輪郭線機能すべてを ON/OFF する。反映した個数を返す。</summary>
        public static int Apply(bool on)
        {
            int n = 0;
            foreach (var f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
            {
                if (f == null || f.GetType().Name != TypeName) continue;
                f.SetActive(on);
                n++;
            }
            return n;
        }
    }
}

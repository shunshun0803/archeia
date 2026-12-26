using UnityEngine;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 第 1 章の「大気の演出」（光芒・霧の層・ちり：Atmosphere_Ch1）の共通パラメータを毎フレーム流す小さなコンポーネント。
    ///
    /// 【責務】MistLayer シェーダーが霧の色を「今のフォグの色」に合わせられるよう、
    /// RenderSettings.fogColor をグローバル `_AtmoFogColor` として書く。
    /// 時間帯（FieldTimeOfDay）や SkyAtmosphere がフォグの色を変えても、霧の板が浮いて見えない。
    /// ExecuteAlways なので編集中（Scene ビュー・エディタ撮影）でも効く。
    ///
    /// 【なぜ別の MaterialPropertyBlock にしないか】板が 30 枚前後あっても、グローバル 1 本なら
    /// 書き込みは 1 回で済み、SRP Batcher も壊さない。
    /// このオブジェクトを非アクティブにすれば（子も含めて）演出全体が消える＝性能比較の On/Off に使う。
    /// </summary>
    [ExecuteAlways]
    public sealed class AtmosphereDriver : MonoBehaviour
    {
        static readonly int FogColorId = Shader.PropertyToID("_AtmoFogColor");

        void OnEnable() => Push();

        void LateUpdate() => Push();

        static void Push()
        {
            // フォグが無効でも色は読める。α は使わないので 1 にしておく。
            Color c = RenderSettings.fogColor;
            c.a = 1f;
            Shader.SetGlobalColor(FogColorId, c);
        }
    }
}

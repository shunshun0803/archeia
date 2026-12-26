using UnityEngine;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// UI のフォントをまとめて持つ ScriptableObject（Assets/_Dev/Resources/UiFonts/UiFontSet.asset）。
    /// コードで組む View（GameFlowView・MoveNameView・Navigation・Menu など）はシーンに参照を置けないので、
    /// Resources 経由でこの 1 つを読んで全員が同じ書体を使う。フォントのファイルは Assets/_Dev/Fonts（OFL）。
    /// 【注意】ScriptableObject はクラス名とファイル名が同じでないとアセットがスクリプトを見失う
    ///   （以前は UiTheme.cs の中にあり、アセットの m_Script が空＝読めず、全 UI が標準フォントに落ちていた）。
    /// </summary>
    public sealed class UiFontSet : ScriptableObject
    {
        [Tooltip("本文・ラベル・名前（Noto Serif JP Regular）")] public Font Serif;
        [Tooltip("強調（Noto Serif JP Bold）")] public Font SerifBold;
        [Tooltip("数字（Rajdhani SemiBold）")] public Font Number;
        [Tooltip("数字の細め（Rajdhani Medium）")] public Font NumberLight;
    }
}

using System;
using UnityEngine;

namespace TinkerTinker.Story
{
    /// <summary>章の中の場所 1 つ（初めて入った時に地名を出す範囲）。</summary>
    [Serializable]
    public struct StoryArea
    {
        public string Name;
        [Tooltip("地名の上に小さく出す一言（空なら出さない）")]
        public string Subtitle;
        public Vector3 Center;
        [Tooltip("水平の半径(m)")]
        public float Radius;
    }

    /// <summary>
    /// 1 章分の物語と流れ（ScriptableObject。章ごとに 1 つ、`Features/Story/Data/` に置く）。
    ///
    /// 【なぜデータにするか】6 章とも「始まりのあらすじ → 地名 → ボスの名乗り → 結末 → 次の章」の形は同じで、
    /// 違うのは文と場所だけ。文をコードに書くと章ごとに分岐が増えるので、章の数だけアセットを作って差し替える。
    /// ボスの名前・肩書き・名乗りの台詞はボス自身（BossView）が持つ（ボスを別の章へ移しても一緒に動く）。
    /// </summary>
    [CreateAssetMenu(menuName = "Tinker/Story/Stage Definition", fileName = "Stage")]
    public sealed class StageDefinition : ScriptableObject
    {
        [Tooltip("地方の名前（保存の鍵。祠の渡りの門の RegionId と同じ文字列。例: ch1）")]
        public string RegionId = "";

        [Header("始まり")]
        [Tooltip("「第一章」など")]
        public string ChapterLabel = "第一章";
        public string Title = "";
        [Tooltip("始まりのあらすじ（1 行ずつ現れる）")]
        [TextArea] public string[] OpeningLines = Array.Empty<string>();

        [Header("目覚めの後の語りかけ（字幕。初めてその地方に来た時だけ。終わるとチュートリアルが始まる）")]
        [Tooltip("話し手の名前（「灯火の声」など）")]
        public string GreetingSpeaker = "";
        [TextArea] public string[] GreetingLines = Array.Empty<string>();

        [Header("場所（初めて入った時に地名を出す。並びの先にある方が優先）")]
        public StoryArea[] Areas = Array.Empty<StoryArea>();

        [Header("終わり")]
        [Tooltip("章のボスを倒した時の結果画面の見出し")]
        public string ClearTitle = "";

        [UnityEngine.Tooltip("拠点を全部制圧した時の HUD の見出しと知らせの続き（空なら「門が開いた」＝第 1 章）。第 2 章は門ではなく潮が道なので別の文言")]
        public string AllBasesCapturedText = "";
        [Tooltip("結果画面のあとの結末（1 行ずつ現れる）")]
        [TextArea] public string[] EndingLines = Array.Empty<string>();
        [Tooltip("次の章のシーン（Assets/ からのパス）。空なら最後の章＝最初の章へ戻る")]
        public string NextScenePath = "";
        [Tooltip("最後の章のあとに戻るシーン（空なら今のシーンを読み直す）")]
        public string FirstScenePath = "";
    }
}

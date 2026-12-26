using System.Collections.Generic;
using System.Text;
using TinkerTinker.Grunt;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// HUD 右上の「拠点の制圧状況」の文字を組み立てる（純粋関数・テスト可）。
    ///   拠点 1 / 3
    ///   ◆ 西の拠点　あと 5 体      （敵の拠点：白）
    ///   ◆ 東の拠点　拠点兵長 出現  （兵長が出ている：赤橙）
    ///   ◇ 北の拠点　制圧           （制圧済み：シアン）
    ///   ◆ 東の拠点　未発見         （まだ見つけていない：灰。残りの敵の数は見つけてから出す。2026-10-02）
    /// 全部制圧したら見出しを「全拠点制圧 ─ 門が開いた」に変える。行ごとの色は Legacy Text のリッチテキスト。
    /// </summary>
    public static class BaseObjectiveText
    {
        const string White = "#FFFFFF";
        const string Alert = "#FF7A55";
        const string Ally = "#80F2FF";
        const string Unknown = "#9AA3AD";

        /// <summary>全拠点を制圧した時の見出しの続き（既定＝第 1 章）。</summary>
        public const string DefaultAllCapturedText = "門が開いた";

        public static string Build(IReadOnlyList<BaseCampStatus> bases, string allCapturedText = null)
        {
            if (string.IsNullOrEmpty(allCapturedText)) allCapturedText = DefaultAllCapturedText;
            if (bases == null || bases.Count == 0) return string.Empty;
            int captured = 0;
            foreach (var b in bases) if (b.State == BaseCampState.Captured) captured++;

            var sb = new StringBuilder();
            if (captured >= bases.Count) sb.Append($"<color={Ally}>全拠点制圧　{allCapturedText}</color>");
            else sb.Append($"拠点 {captured} / {bases.Count}");
            foreach (var b in bases)
            {
                sb.Append('\n');
                if (!b.Discovered && b.State == BaseCampState.Hostile)
                {
                    sb.Append($"<color={Unknown}>◆ {b.Name}　未発見</color>");
                    continue;
                }
                switch (b.State)
                {
                    case BaseCampState.Captured:
                        sb.Append($"<color={Ally}>◇ {b.Name}　制圧</color>");
                        break;
                    case BaseCampState.CommanderOut:
                        sb.Append($"<color={Alert}>◆ {b.Name}　拠点兵長 出現</color>");
                        break;
                    default:
                        // 拠点の決まりの様子（潮が澱の柱を守る・狼煙まで n 秒）は橙で添える。
                        string note = string.IsNullOrEmpty(b.Note) ? "" : $"　<color={Alert}>{b.Note}</color>";
                        sb.Append($"<color={White}>◆ {b.Name}　あと {b.KillsRemaining} 体</color>{note}");
                        break;
                }
            }
            return sb.ToString();
        }
    }
}

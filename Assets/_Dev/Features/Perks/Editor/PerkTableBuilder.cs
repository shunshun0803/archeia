using System.IO;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Perks.EditorTools
{
    /// <summary>
    /// 強化カードの一覧（PerkTable.asset）を作る（メニュー Tinker/Perks/Build Perk Table）。
    ///
    /// 【第 2 版でやり方を変えた理由】第 1 版は Docs/Perks.md の Markdown の表を読んでいたが、第 2 版の表は「旧番号」の注記や
    /// 差分の書き方があり壊れやすい。カードの文は単独で読めるように書き直す必要もあるので、データの正本を
    /// <see cref="PerkCatalog"/>（コード）にして、このメニューが asset へ書き写すだけにした。Docs/Perks.md は企画の資料として同期する。
    /// 何度実行しても同じ結果（決定的）。
    /// </summary>
    public static class PerkTableBuilder
    {
        public const string AssetPath = "Assets/_Dev/Features/Perks/Resources/Perks/PerkTable.asset";

        [MenuItem("Tinker/Perks/Build Perk Table")]
        public static void Build()
        {
            var perks = PerkCatalog.Build();
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var table = AssetDatabase.LoadAssetAtPath<PerkTable>(AssetPath);
            bool created = table == null;
            if (created) table = ScriptableObject.CreateInstance<PerkTable>();
            table.Perks = perks;
            if (created) AssetDatabase.CreateAsset(table, AssetPath);
            else EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            int implemented = perks.FindAll(p => p.Implemented).Count;
            Debug.Log($"[PerkTable] {perks.Count} 枚（実装済み {implemented} 枚）を {AssetPath} に書きました。");
        }
    }
}

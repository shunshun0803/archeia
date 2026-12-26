using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinkerTinker.UiKit.Editor
{
    /// <summary>
    /// シーン・章データに焼き込み済みの「─」入りの文言を、ビルダーが今書いている文へ直接置き換える小さな決定的メニュー。
    /// 【なぜ】全シーンの組み立て（Build Fortress Scene など）を回さずに、仕掛けの知らせ・章末の文だけを更新するため。
    /// ビルダー側の文（TempleMechanismBuilder・LanternBuilder・FortressBossBuilder・JungleBuilder）と同じ文字列にそろえてある。
    /// 何度実行しても同じ結果（置き換え元が無ければ何もしない）。
    /// </summary>
    public static class HintTextPatcher
    {
        static readonly (string from, string to)[] Table =
        {
            ("大歯車が回りだした ─ 大河の跳ね橋が下りていく", "大歯車が回りだした\n大河の跳ね橋が下りていく"),
            ("水車が回りだした ─ 水の神殿の機構が目を覚ます", "水車が回りだした\n水の神殿の機構が目を覚ます"),
            ("鐘の音が寺院に響いた ─ 鐘の楼閣の機構が目を覚ます", "鐘の音が寺院に響いた\n鐘の楼閣の機構が目を覚ます"),
            ("水車と鐘がそろった ─ 月の回廊への封印が解けた", "水車と鐘がそろった\n月の回廊への封印が解けた"),
            ("赤い霧が晴れていく ─ 霧の炉の祭殿への道が開いた", "赤い霧が晴れていく\n霧の炉の祭殿への道が開いた"),
            ("─ The Ember Rite ─", "The Ember Rite"),
            ("─ つづく ─", "つづく"),
        };

        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity", "Assets/_Dev/Scenes/Hub.unity", "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity", "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity", "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        static readonly string[] Assets =
        {
            "Assets/_Dev/Features/Story/Data/Chapter4_JungleTemple.asset",
            "Assets/_Dev/Features/Story/Data/Chapter5_StormFortress.asset",
        };

        [MenuItem("Tinker/UI/Patch Hint Texts (All Scenes)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[HintTextPatcher] Play 中は実行できません。"); return; }
            EditorSceneManager.SaveOpenScenes();
            string startScene = SceneManager.GetActiveScene().path;
            int total = 0;
            foreach (var path in Scenes)
            {
                if (!System.IO.File.Exists(path)) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (mb == null) continue;
                        n += PatchObject(mb);
                    }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                Debug.Log($"[HintTextPatcher] {System.IO.Path.GetFileName(path)}: {n} 件");
                total += n;
            }
            foreach (var path in Assets)
            {
                var obj = AssetDatabase.LoadAssetAtPath<Object>(path);
                if (obj == null) continue;
                int n = PatchObject(obj);
                if (n > 0) { EditorUtility.SetDirty(obj); AssetDatabase.SaveAssetIfDirty(obj); }
                Debug.Log($"[HintTextPatcher] {System.IO.Path.GetFileName(path)}: {n} 件");
                total += n;
            }
            if (!string.IsNullOrEmpty(startScene)) EditorSceneManager.OpenScene(startScene, OpenSceneMode.Single);
            Debug.Log($"[HintTextPatcher] 合計 {total} 件を置き換えました。");
        }

        /// <summary>オブジェクトの全文字列フィールドを調べ、表の置き換えを当てる。置き換えた数を返す。</summary>
        static int PatchObject(Object o)
        {
            var so = new SerializedObject(o);
            var it = so.GetIterator();
            int count = 0;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.String) continue;
                string s = it.stringValue;
                if (string.IsNullOrEmpty(s) || s.IndexOf('─') < 0) continue;
                string t = s;
                foreach (var (from, to) in Table) t = t.Replace(from, to);
                if (t == s) continue;
                it.stringValue = t;
                count++;
            }
            if (count > 0) so.ApplyModifiedPropertiesWithoutUndo();
            return count;
        }
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TinkerTinker.Grunt;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// 無双の手応え調整（2026-11-28 試遊「雑魚敵に対して無双できない」）を 5 つの章のシーンへ書く。決定的＝何度実行しても同じ。
    ///
    /// 【書くもの】
    ///  ① PlayerView の薙ぎ払いの範囲（_crowdSettings。実行時は PlayerCrowdSettings.Tuned() の定数が使われるが、シーンの値も揃えて食い違いを無くす）
    ///  ② GruntHordeConfig の種類ごとの設定：ふつうの雑魚（剣兵・盾兵・射手・潜り兵・霧影兵・雷槍兵）は章に関係なく HP を本来の値（通常攻撃 2 発）へ、
    ///     攻撃力は章の倍率を最大 1.2 倍までに。隊長・重装兵（強い種類）の HP・体幹は章の倍率のまま。雷槍兵の帯電の攻撃倍率は 1.15。
    ///  各章の組み立て（HarborBuilder など）は GruntSettings.Harder を使うので、作り直しても同じ値になる。
    /// 章の倍率は各ビルダーの定数と同じ値を表で持つ（ビルダーの定数は private なため）。
    /// </summary>
    public static class MusouTuningApplier
    {
        // シーン名 → 章の難しさ（hp, damage, recovery）。Dev（第 1 章）は Harder を通さない＝等倍。
        static readonly (string scene, string path, float hp, float damage, float recovery)[] Scenes =
        {
            ("Dev", "Assets/_Dev/Scenes/Dev.unity", 1f, 1f, 1f),
            ("Chapter2_Harbor", "Assets/_Dev/Scenes/Chapter2_Harbor.unity", 1.3f, 1.3f, 0.85f),
            ("Chapter3_Marsh", "Assets/_Dev/Scenes/Chapter3_Marsh.unity", 1.45f, 1.35f, 0.8f),
            ("Chapter4_Jungle", "Assets/_Dev/Scenes/Chapter4_Jungle.unity", 1.6f, 1.4f, 0.78f),
            ("Chapter5_Fortress", "Assets/_Dev/Scenes/Chapter5_Fortress.unity", 1.4f, 1.2f, 0.85f),
            ("Chapter6_Volcano", "Assets/_Dev/Scenes/Chapter6_Volcano.unity", 0.88f, 0.95f, 0.90f),
        };

        [MenuItem("Tinker/Player/Apply Musou Tuning (All Scenes)")]
        static void ApplyAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string start = EditorSceneManager.GetActiveScene().path;
            foreach (var s in Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) == null) continue;
                var scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
                int crowd = WriteCrowd();
                int variants = WriteVariants(s.hp, s.damage, s.recovery);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[MusouTuning] {s.scene}：薙ぎ払い {crowd} 件・雑魚の種類 {variants} 件を書きました。");
            }
            if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }

        static int WriteCrowd()
        {
            int n = 0;
            foreach (var view in Object.FindObjectsByType<PlayerView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(view);
                var c = so.FindProperty("_crowdSettings");
                if (c == null) continue;
                c.FindPropertyRelative("ArcRadius").floatValue = PlayerCrowdSettings.TunedArcRadius;
                c.FindPropertyRelative("ArcHalfAngle").floatValue = PlayerCrowdSettings.TunedArcHalfAngle;
                c.FindPropertyRelative("FinisherRadius").floatValue = PlayerCrowdSettings.TunedFinisherRadius;
                c.FindPropertyRelative("FinisherHalfAngle").floatValue = PlayerCrowdSettings.TunedFinisherHalfAngle;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(view);
                n++;
            }
            return n;
        }

        static GruntSettings BaseOf(string name)
        {
            switch (name)
            {
                case "盾兵": return GruntSettings.Shield;
                case "重装兵": return GruntSettings.Heavy;
                case "射手": return GruntSettings.Archer;
                case "隊長": return GruntSettings.Captain;
                case "潜り兵": return GruntSettings.Diver;
                case "霧影兵": return GruntSettings.Shade;
                case "雷槍兵": return GruntSettings.StormSpear;
                default: return GruntSettings.Default;
            }
        }

        static int WriteVariants(float hp, float damage, float recovery)
        {
            int n = 0;
            foreach (var horde in Object.FindObjectsByType<GruntHordeConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(horde);
                var variants = so.FindProperty("_variants");
                for (int i = 0; i < variants.arraySize; i++)
                {
                    var v = variants.GetArrayElementAtIndex(i);
                    string name = v.FindPropertyRelative("Name").stringValue;
                    var t = BaseOf(name).Harder(hp, damage, recovery);
                    var st = v.FindPropertyRelative("Settings");
                    st.FindPropertyRelative("MaxHp").floatValue = t.MaxHp;
                    st.FindPropertyRelative("Damage").floatValue = t.Damage;
                    if (t.IsStrongType) st.FindPropertyRelative("Poise").floatValue = t.Poise;
                    st.FindPropertyRelative("ChargedDamageScale").floatValue = t.ChargedDamageScale;
                    n++;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(horde);
            }
            return n;
        }
    }
}

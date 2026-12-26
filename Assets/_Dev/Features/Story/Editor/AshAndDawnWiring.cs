using TinkerTinker.CombatVfx;
using TinkerTinker.Field;
using TinkerTinker.Boss;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Story.EditorTools
{
    /// <summary>
    /// 「灰になって舞う」と「葬った後の夜明け」を全 6 章のシーンへ配線する（メニュー <c>Tinker/Story/Wire Ash And Dawn (All Chapters)</c>）。
    /// 各章のシーンを順に開き、<see cref="AshFx"/> を 1 つ置いて（無ければ作る）、雑魚の撃破（GruntDissolveFx）・灯守（PlayerView）へつなぎ、
    /// StageConfig に章の空（SkyAtmosphere）を入れて保存する。2026-12-12：世界観「灰のみが清い」を遊びで見せる。
    /// 開いているシーンに未保存の変更があれば何もしない（他の作業を巻き込まない）。最後に元のシーンを開き直す。
    /// </summary>
    public static class AshAndDawnWiring
    {
        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        // 灰＝半透明の粒（足元の土ぼこりと同じ材質。Particles/Unlit・Alpha）。
        const string AshMaterialPath = "Assets/_Dev/ShaderLab/Materials/FootDust.mat";

        [MenuItem("Tinker/Story/Wire Ash And Dawn (All Chapters)")]
        public static void WireAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty || EditorSceneManager.sceneCount != 1)
            {
                Debug.LogWarning("[AshAndDawnWiring] 開いているシーンを保存して、1 つだけ開いた状態で実行してください。");
                return;
            }
            string back = active.path;
            var ash = AssetDatabase.LoadAssetAtPath<Material>(AshMaterialPath);
            if (ash == null) { Debug.LogError("[AshAndDawnWiring] 灰の材質がありません: " + AshMaterialPath); return; }

            var report = new System.Text.StringBuilder();
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var fx = Object.FindFirstObjectByType<AshFx>();
                if (fx == null) fx = new GameObject("AshFx").AddComponent<AshFx>();

                // 火の粉は、雑魚の撃破の粒と同じ加算の材質を借りる（色は AshFx が琥珀に塗る）。
                var dissolve = Object.FindFirstObjectByType<GruntDissolveFx>();
                Material ember = null;
                if (dissolve != null)
                {
                    var ps = new SerializedObject(dissolve).FindProperty("_particles").objectReferenceValue as ParticleSystem;
                    if (ps != null) ember = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                    dissolve.SetAsh(fx);
                    EditorUtility.SetDirty(dissolve);
                }
                fx.Configure(ash, ember);
                EditorUtility.SetDirty(fx);

                var player = Object.FindFirstObjectByType<PlayerView>();
                if (player != null)
                {
                    player.SetAsh(fx);
                    EditorUtility.SetDirty(player);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                }

                // 使徒・聖骸（シーンのボスすべて）も葬られたら灰になる。
                int bosses = 0;
                foreach (var boss in Object.FindObjectsByType<BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    boss.SetAsh(fx);
                    EditorUtility.SetDirty(boss);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
                    bosses++;
                }

                var stage = Object.FindFirstObjectByType<StageConfig>();
                var sky = Object.FindFirstObjectByType<SkyAtmosphere>();
                if (stage != null)
                {
                    stage.SetSky(sky);
                    // エリアの緋の澱：霧は灰と同じ半透明の材質、漂う粒は火の粉と同じ加算の材質。
                    stage.SetDregsMaterials(ash, ember);
                    EditorUtility.SetDirty(stage);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"{scene.name}: 雑魚={(dissolve != null)} 灯守={(player != null)} ボス={bosses} 空={(sky != null && stage != null)} 火の粉={(ember != null)}");
            }
            EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Debug.Log("[AshAndDawnWiring] 灰と夜明けを配線しました。\n" + report);
        }
    }
}

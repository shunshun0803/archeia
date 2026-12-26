using System.Collections.Generic;
using System.Linq;
using TinkerTinker.Field.Editor.Fortress;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>第6章の寄り道と近道を組み立てる。本編の地形・敵・灯火台から独立したルートにまとめる。</summary>
    public static class VolcanoExtrasBuilder
    {
        const string RootName = "VolcanoExtras";
        const string ShortcutId = "furnace_outer_ascent";

        [MenuItem("Tinker/Chapter6/Build Volcano Extras")]
        public static void BuildMenu()
        {
            if (!CanBuild(out var terrain)) return;
            BuildFor(terrain);
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>章の組み立てから呼ぶ。保存は呼び出し側でまとめて行う。</summary>
        public static void Build()
        {
            if (CanBuild(out var terrain)) BuildFor(terrain);
        }

        static bool CanBuild(out Terrain terrain)
        {
            var scene = EditorSceneManager.GetActiveScene();
            terrain = null;
            if (scene.path == VolcanoBuilder.ScenePath && !EditorApplication.isPlayingOrWillChangePlaymode)
                terrain = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Terrain>())
                    .FirstOrDefault(t => t.isActiveAndEnabled && t.terrainData != null);
            if (terrain != null) return true;
            Debug.LogWarning("[VolcanoExtrasBuilder] 編集モードで地形のある第6章を開いてください。");
            return false;
        }

        static void BuildFor(Terrain terrain)
        {
            var scene = terrain.gameObject.scene;
            var flow = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GameFlowConfig>(true)).FirstOrDefault();
            if (flow == null)
            {
                Debug.LogWarning("[VolcanoExtrasBuilder] 第6章の GameFlowConfig が見つかりません。");
                return;
            }

            var old = scene.GetRootGameObjects().FirstOrDefault(root => root.name == RootName);
            if (old != null) Object.DestroyImmediate(old);
            Physics.SyncTransforms();

            var rootObject = new GameObject(RootName);
            var root = rootObject.transform;
            int layer = LayerMask.NameToLayer(BossArenaBuilder.EnvironmentLayer);
            if (layer < 0) layer = rootObject.layer;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(6560));
            // 無双×ローグライトのノンストップ進行に統一するため、寄り道宝箱は撤去。
            var chests = new List<TreasureChest>(0);

            // 道の折れ線は炉の底の手前から火口の縁へ向かう。手前へ戻る向きを開けられる側にする。
            const string shortcutPath = "炉の外周の近道";
            Vector3 doorPosition = ctx.Ground(VolcanoLayout.ShortcutDoorPos);
            Vector3 openSide = VolcanoLayout.PathPoint(shortcutPath, 0.53f) - VolcanoLayout.ShortcutDoorPos;
            openSide.y = 0f;
            var door = ShortcutDoorBuilder.Build(ctx, root, doorPosition, openSide, 6f, ShortcutId, layer);
            // 道端の岩の斜面を伝っても閉じた扉を迂回できないよう、見えない板だけを横に広げる。
            var blocker = door.transform.Find("Slab/Blocker").GetComponent<BoxCollider>();
            Vector3 size = blocker.size;
            size.x += 10f;
            blocker.size = size;

            // 他の組み立てで登録した参照を保ち、消した前回の仕上げ分だけ入れ替える。
            var registered = flow.Chests.Where(chest => chest != null).Concat(chests).ToArray();
            var serialized = new SerializedObject(flow);
            var chestList = serialized.FindProperty("_chests");
            chestList.arraySize = registered.Length;
            for (int i = 0; i < registered.Length; i++)
                chestList.GetArrayElementAtIndex(i).objectReferenceValue = registered[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            flow.SetDoors(flow.Doors.Where(existing => existing != null).Concat(new[] { door }).ToArray());
            EditorUtility.SetDirty(flow);
            Physics.SyncTransforms();
            HintMessageBuilder.Build(VolcanoMechanismBuilder.Hints());
            Debug.Log($"[VolcanoExtrasBuilder] 宝箱 {chests.Count}/3・近道の扉 1 枚・言伝を組みました。");
        }

        /// <summary>炉の仕掛けの言伝に続く、戦いの手引き。最終戦の結末は明かさない。</summary>
        internal static IEnumerable<HintMessageBuilder.Spec> EncounterHints()
        {
            var apostle = VolcanoLayout.PathPoint("炉の回廊から溶鉄の工房へ", 0.43f);
            yield return new HintMessageBuilder.Spec(apostle.x, apostle.z,
                "遺兵の拠点を二つ祓うと、使徒ヴルカンが降りてくる\n両手斧の大振りを見届けてから、刃を返せ");

            var relic = VolcanoLayout.PathPoint("炉心への低い道", 0.16f);
            yield return new HintMessageBuilder.Spec(relic.x, relic.z,
                "炉心には、聖骸を鍛えた古王アルケウスが待つ\n緋の澱が勢いを増しても、足元と退く道を見失うな");
        }
    }
}

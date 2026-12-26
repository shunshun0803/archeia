using System.Collections.Generic;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章「密林の寺院」の寄り道：宝箱と地面の言伝。密林の組み立て（JungleBuilder）の最後（景色の後）に呼ぶ。
    /// メニュー <c>Tinker/Chapter4/Build Jungle Extras</c>。
    ///
    /// 【宝箱】立体の探索のご褒美＝どれも「登った先・降りた先」に置く（小寺院の翼の屋根・涸れた水路の底・大塔の 2 段目の縁・
    ///   僧院の堂の上・外回廊の北東の角の屋根）。高さは真上からの当たり判定で一番上の面を測る（建物の上に置くため）。
    /// 【言伝】決まりに気づくきっかけだけ：寺院は登って攻める・封印の拠点・跳ね橋と大歯車・廃塔の登り方・根の坂と屋根の道・
    ///   月の回廊の扉（水車と鐘）・涸れた水路・刀の将の構え・大塔の登り方・屋根の穴。灯火台から 10m 以上離す。
    /// </summary>
    internal static class JungleExtrasBuilder
    {
        const string RootName = "JungleExtras";

        internal static readonly (string id, TreasureKind kind, Vector2 xz, Vector3 facing)[] Chests =
        {
            ("ch4_smalltemple_roof", TreasureKind.Vitality, new Vector2(-18f, -130f), new Vector3(0f, 0f, 1f)),  // 小寺院の西の翼の屋根の南の端
            ("ch4_sluice", TreasureKind.Estus, new Vector2(-96f, -8f), new Vector3(1f, 0f, 0f)),                 // 涸れた水路の底（水車のそば）
            ("ch4_pyramid_ledge", TreasureKind.Spirit, new Vector2(8f, 112f), new Vector3(-1f, 0f, 0f)),         // 大塔の 2 段目の北東の縁
            ("ch4_monastery_hall", TreasureKind.Vitality, new Vector2(132.5f, -70f), new Vector3(-1f, 0f, 0f)),  // 大伽藍の奥の壇の上（本尊の前・天窓の真下、拠点を抜けた先）
            ("ch4_gallery_ne", TreasureKind.Estus, new Vector2(62f, 152f), new Vector3(-1f, 0f, 0f)),            // 外回廊の北東の角の屋根
        };

        internal static readonly HintMessageBuilder.Spec[] Hints =
        {
            new HintMessageBuilder.Spec(4f, -165f, "この寺院は上へ登って進む\n屋根・木の根・塔の縁も道になる"),
            new HintMessageBuilder.Spec(6f, -92f, "封印された拠点は制圧できない\n近くの高い所にある封石を解こう"),
            new HintMessageBuilder.Spec(9f, -22f, "跳ね橋を下ろすには\n西の廃塔のてっぺんの大歯車を回す"),
            new HintMessageBuilder.Spec(-122f, -64f, "廃塔は外側の階段で登る\n一段目の角に封石がある"),
            new HintMessageBuilder.Spec(-34f, 64f, "大樹の根から回廊の屋根に登れる\n屋根を伝って鐘楼へ行ける"),
            new HintMessageBuilder.Spec(9f, 62f, "この扉は\n水車と鐘の 2 つを動かすと開く"),
            new HintMessageBuilder.Spec(-86f, -30f, "水車は涸れた水路の底にある"),
            new HintMessageBuilder.Spec(-8f, -44f, "刀の使徒が構えたら攻撃しない\n斬りかかってくる瞬間にガードで弾こう"),
            new HintMessageBuilder.Spec(-17f, 86f, "大塔は外側の階段で登る\nてっぺんの石橋が祭壇へ続く"),
            new HintMessageBuilder.Spec(-32f, 41f, "屋根の穴から\n回廊の中へ降りられる"),
            new HintMessageBuilder.Spec(90f, -77f, "大伽藍の封石は屋根の上\n北側の木の根から登り、天窓から中へ"),
            new HintMessageBuilder.Spec(-40f, 79f, "経蔵の屋根へは\n西の回廊の屋根から渡れる"),
        };

        [MenuItem("Tinker/Chapter4/Build Jungle Extras")]
        static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != JungleBuilder.ScenePath) { Debug.LogWarning("[JungleExtrasBuilder] 第 4 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            Physics.SyncTransforms();
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) return;
            var root = new GameObject(RootName).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(4404));
            var gold = TreasureBuilder.GoldMaterial();
            var chests = new List<TreasureChest>();
            foreach (var c in Chests)
            {
                var chest = TreasureBuilder.BuildChest(ctx, root, c.id, c.kind, Top(c.xz, envLayer), c.facing.normalized, gold, envLayer);
                if (chest != null) chests.Add(chest);
            }
            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                var arr = so.FindProperty("_chests");
                arr.arraySize = chests.Count;
                for (int i = 0; i < chests.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = chests[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flow);
            }
            HintMessageBuilder.Build(Hints);
            Debug.Log($"[JungleExtrasBuilder] 宝箱 {chests.Count}・言伝 {Hints.Length} を置きました。");
        }

        /// <summary>景色が物を置かない所（宝箱の周り）。</summary>
        internal static bool IsReserved(Vector3 p, float margin)
        {
            foreach (var c in Chests)
                if (new Vector2(p.x - c.xz.x, p.z - c.xz.y).magnitude < 2.5f + margin) return true;
            return false;
        }

        /// <summary>真上から当たり判定（建物＋地形）を調べ、一番上の面。木の幹は避けるため Environment と地形だけ。</summary>
        static Vector3 Top(Vector2 xz, int envLayer)
        {
            var origin = new Vector3(xz.x, 80f, xz.y);
            int mask = (envLayer >= 0 ? 1 << envLayer : 0) | LayerMask.GetMask("Default");
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 120f, mask, QueryTriggerInteraction.Ignore).OrderByDistance())
            {
                if (hit.collider is CapsuleCollider) continue; // 木の幹
                return hit.point;
            }
            var t = Terrain.activeTerrain;
            return new Vector3(xz.x, t.SampleHeight(origin) + t.GetPosition().y, xz.y);
        }
    }

    static class RaycastHitOrder
    {
        /// <summary>RaycastAll の結果を近い順に並べる（RaycastAll は順不同）。</summary>
        public static RaycastHit[] OrderByDistance(this RaycastHit[] hits)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            return hits;
        }
    }
}

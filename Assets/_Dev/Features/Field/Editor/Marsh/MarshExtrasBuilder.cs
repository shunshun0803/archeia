using System.Collections.Generic;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章⑤の仕上げ（第 1・2 章と比べて足りなかった物）：近道の扉・寄り道の宝箱・拠点の外の部隊・武将の親衛隊・沼の環境音。
    /// 灯火台は <see cref="MarshBuilder"/> の BuildBonfire が <see cref="ExtraBonfires"/> を使って置く（復活地点なので最初に）。
    /// 沼の組み立て（Build Marsh Scene）の中で灯籠・群れ・ボスの後に呼ばれる。メニュー <c>Tinker/Chapter3/Build Marsh Extras</c> で単独でも。
    ///
    /// 【置き場所の考え方】
    ///  ・灯火台：360m と一番広い章なのに渡し場の 1 基だけで、倒れるたびに南端から歩き直しだった。
    ///    大灯籠のある 3 か所（白骨の森・止水の水車場・見捨てられた灯台）と、祭殿への南の道（赤い霧の壁の手前）に置く。
    ///  ・近道の扉：計画の「森 → 渡し場（根の洞）」。森の側からだけ開く＝森まで来た人が開けると、渡し場の灯火台から森へすぐ行ける。
    ///  ・宝箱：沈んだ祠（命）だけだった → 沼底の墓所（雫）・水車場の裏（命）・灯台の頂（気）。どれも寄り道の奥。
    ///  ・部隊：霧影兵が水から這い出る待ち伏せ（葦原・墓所・水道橋）、土手道の見回り。墓所の部隊は宝箱の番。
    /// </summary>
    internal static class MarshExtrasBuilder
    {
        const string RootName = "MarshExtras";
        const string AmbiencePath = "Assets/_Dev/Audio/Sonniss/AMBTrop_Loop Ambience Jungle Night Humid Birds Bug Chirps 01_ESM_SNLS.wav";

        static Vector3 P(float x, float z) => new Vector3(x, 0f, z);

        /// <summary>渡し場のほかの灯火台（名前・位置）。灯籠から 4m・言伝から 10m 以上離す。</summary>
        internal static readonly (string name, Vector3 pos)[] ExtraBonfires =
        {
            ("Bonfire_Forest", P(-98f, -18f)),     // 白骨の森の入口（大灯籠の南）
            ("Bonfire_Mill", P(117f, -50f)),       // 止水の水車場の南東
            ("Bonfire_Lighthouse", P(95f, 93f)),   // 見捨てられた灯台の丘の上（16m）
            ("Bonfire_FurnaceRoad", P(0f, 68f)),   // 祭殿への南の道（赤い霧の壁の 40m 手前）
        };

        // 近道の扉：「森→渡し場（近道）」の道の、渡し場寄り（(-60,-110)→(-16,-148) の 8 割の所）。森の側（北西）から開く。
        static readonly Vector3 DoorPos = P(-24.8f, -140.4f);
        static readonly Vector3 DoorOpenSide = new Vector3(-44f, 0f, 38f);

        /// <summary>寄り道の宝箱（id・中身・位置・向き）。</summary>
        static readonly (string id, TreasureKind kind, Vector3 pos, Vector3 facing)[] Chests =
        {
            ("ch3_crypt", TreasureKind.Estus, P(-104f, 120f), new Vector3(-1f, 0f, -1f)),      // 沼底の墓所の奥
            ("ch3_mill", TreasureKind.Vitality, P(124f, -36f), new Vector3(-1f, 0f, 0f)),      // 水車場の裏（東の岸）
            ("ch3_lighthouse", TreasureKind.Spirit, P(111f, 92f), new Vector3(-1f, 0f, 0.3f)), // 灯台の頂の床の東
        };

        /// <summary>拠点の外の部隊（霧影兵の待ち伏せ・土手道の見回り）。</summary>
        static readonly SquadBuilder.SquadSpec[] Squads =
        {
            new SquadBuilder.SquadSpec("葦原の待ち伏せ", SquadKind.Ambush, P(-3f, -96f), M(("霧影兵", 6)), 6f, 20f, 8),
            new SquadBuilder.SquadSpec("森への土手道の見回り", SquadKind.Patrol, P(-42f, -33f), M(("剣兵", 2), ("射手", 1)), 10f, 24f, 8,
                                       P(-42f, -33f), P(-60f, -24f), P(-78f, -12f)),
            new SquadBuilder.SquadSpec("墓所の番", SquadKind.Ambush, P(-110f, 112f), M(("霧影兵", 4), ("重装兵", 2)), 7f, 20f, 14),
            new SquadBuilder.SquadSpec("水車場への土手の待ち伏せ", SquadKind.Ambush, P(64f, -33f), M(("剣兵", 4), ("盾兵", 2)), 6f, 20f, 8),
            new SquadBuilder.SquadSpec("灯台への坂の見回り", SquadKind.Patrol, P(115f, 2f), M(("剣兵", 2), ("射手", 1)), 10f, 24f, 8,
                                       P(115f, 2f), P(116f, 20f), P(112f, 48f)),
            new SquadBuilder.SquadSpec("水道橋の道の待ち伏せ", SquadKind.Ambush, P(58f, 121f), M(("霧影兵", 4), ("射手", 2), ("重装兵", 2)), 7f, 22f, 14),
        };

        /// <summary>影刃将ネブラの親衛隊：第 2 形態の咆哮で霧から這い出る（霧影兵 3・重装兵 1）。</summary>
        static readonly SquadBuilder.SquadSpec GeneralGuard =
            new SquadBuilder.SquadSpec("ネブラの親衛隊", SquadKind.Ambush, P(2f, -12f), M(("霧影兵", 3), ("重装兵", 1)), 0f, 40f, 20);

        /// <summary>景色（MarshScenery）が物を置かない所：灯火台 4.5m・近道の扉 5m・宝箱 2.5m。</summary>
        internal static bool IsReserved(Vector3 p, float margin)
        {
            foreach (var (_, pos) in ExtraBonfires) if (Flat(p - pos) < 4.5f + margin) return true;
            if (Flat(p - DoorPos) < 5f + margin) return true;
            foreach (var c in Chests) if (Flat(p - c.pos) < 2.5f + margin) return true;
            return false;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        static SquadMember[] M(params (string v, int n)[] rows)
        {
            var list = new SquadMember[rows.Length];
            for (int i = 0; i < rows.Length; i++) list[i] = new SquadMember(rows[i].v, rows[i].n);
            return list;
        }

        [MenuItem("Tinker/Chapter3/Build Marsh Extras")]
        public static void BuildMenu()
        {
            if (EditorSceneManager.GetActiveScene().path != MarshBuilder.ScenePath)
            {
                Debug.LogWarning("[MarshExtrasBuilder] 第 3 章のシーンを開いてから実行してください。");
                return;
            }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) return;
            var root = new GameObject(RootName).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(3303));

            var door = ShortcutDoorBuilder.Build(ctx, root, ctx.Ground(DoorPos), DoorOpenSide, 6.5f, "root_hollow", envLayer);

            var gold = TreasureBuilder.GoldMaterial();
            var chests = new List<TreasureChest>();
            foreach (var c in Chests)
            {
                var chest = TreasureBuilder.BuildChest(ctx, root, c.id, c.kind, ctx.Ground(c.pos), c.facing.normalized, gold, envLayer);
                if (chest != null) chests.Add(chest);
            }

            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                var so = new SerializedObject(flow);
                var doors = so.FindProperty("_doors");
                doors.arraySize = 1;
                doors.GetArrayElementAtIndex(0).objectReferenceValue = door;
                // 宝箱：灯籠の組み立てが入れた沈んだ祠の宝箱は残し、前回の分（消えて null）を詰めてから足す。
                var arr = so.FindProperty("_chests");
                var keep = new List<Object>();
                for (int i = 0; i < arr.arraySize; i++)
                {
                    var o = arr.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (o != null && !chests.Contains(o as TreasureChest)) keep.Add(o);
                }
                foreach (var c in chests) keep.Add(c);
                arr.arraySize = keep.Count;
                for (int i = 0; i < keep.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = keep[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flow);
            }

            SquadBuilder.Build(Squads, null, GeneralGuard);
            SetAmbience();
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log($"[MarshExtrasBuilder] 近道の扉 1・宝箱 {chests.Count}・部隊 {Squads.Length}＋親衛隊・沼の環境音を置きました。");
        }

        /// <summary>道中の音を湿った夜の沼の虫の声に（このシーンの SoundSystem だけ。長いのでストリーミング再生）。</summary>
        static void SetAmbience()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AmbiencePath);
            if (clip == null) { Debug.LogWarning("[MarshExtrasBuilder] 沼の環境音が見つかりません: " + AmbiencePath); return; }
            if (AssetImporter.GetAtPath(AmbiencePath) is AudioImporter importer)
            {
                var s = importer.defaultSampleSettings;
                if (s.loadType != AudioClipLoadType.Streaming)
                {
                    s.loadType = AudioClipLoadType.Streaming;
                    importer.defaultSampleSettings = s;
                    importer.SaveAndReimport();
                }
            }
            var system = Object.FindFirstObjectByType<TinkerTinker.Audio.SoundSystem>();
            if (system == null) return;
            var so = new SerializedObject(system);
            so.FindProperty("_exploreOverride").objectReferenceValue = clip;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

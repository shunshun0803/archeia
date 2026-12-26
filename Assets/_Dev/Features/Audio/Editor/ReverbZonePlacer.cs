using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TinkerTinker.Field.Editor.Jungle;
using TinkerTinker.Field.Editor.Marsh;

namespace TinkerTinker.Audio.EditorTools
{
    /// <summary>
    /// 各章のシーンにリバーブ領域（AudioReverbArea）を置くエディタツール。メニュー <c>Tinker/Audio/Place Reverb Zones (All Chapters)</c>。
    /// 決定的（何度実行しても同じ）：シーンの `Audio`（SoundSystem）の子 `ReverbZones` を消して作り直し、シーンを保存する。
    /// 座標は各章の組み立てコードの定数（JungleLayout の大広間、BossArenaBuilder.Center など）から取る＝地形・建物を作り直しても追従する。
    /// 【置き方】
    ///   第 4 章：大伽藍（僧院）・経蔵 = Hall、蛇神の祭壇 = Stone（石の廊下）。
    ///   第 1 章：ボス部屋（番人の遺跡）= Stone。第 3 章：腐れ沼 = 軽い Forest（湿地）。祠 = Hall 寄り（浮かぶ石の広間）。
    ///   第 2 章（港）と開けた場所は Open のまま（置かない）。
    /// </summary>
    public static class ReverbZonePlacer
    {
        const string RootName = "ReverbZones";

        readonly struct Zone
        {
            public readonly string Name;
            public readonly AudioReverbArea.AreaShape Shape;
            public readonly ReverbPreset Preset;
            public readonly Vector3 Center;
            public readonly Vector3 Size;
            public readonly float Radius;
            public readonly float Fade;

            public Zone(string name, AudioReverbArea.AreaShape shape, ReverbPreset preset, Vector3 center, Vector3 size, float radius, float fade)
            {
                Name = name; Shape = shape; Preset = preset; Center = center; Size = size; Radius = radius; Fade = fade;
            }

            public static Zone Box(string name, ReverbPreset p, Vector3 center, Vector3 size, float fade) =>
                new Zone(name, AudioReverbArea.AreaShape.Box, p, center, size, 0f, fade);

            public static Zone Sphere(string name, ReverbPreset p, Vector3 center, float radius, float fade) =>
                new Zone(name, AudioReverbArea.AreaShape.Sphere, p, center, Vector3.zero, radius, fade);
        }

        [MenuItem("Tinker/Audio/Place Reverb Zones (All Chapters)")]
        public static void PlaceAll()
        {
            string original = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            EditorSceneManager.SaveOpenScenes(); // 開いている途中の変更を失わない（確認ダイアログを出さない）
            int total = 0;
            foreach (var (path, zones) in Plan())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                total += Place(scene, zones());
            }
            if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            Debug.Log($"[ReverbZonePlacer] 全 {total} 領域を置いて保存しました。");
        }

        static IEnumerable<(string, System.Func<List<Zone>>)> Plan()
        {
            yield return ("Assets/_Dev/Scenes/Dev.unity", Chapter1);
            yield return ("Assets/_Dev/Scenes/Chapter2_Harbor.unity", () => new List<Zone>()); // 開けた港＝Open のまま（古い領域は消す）
            yield return ("Assets/_Dev/Scenes/Chapter3_Marsh.unity", Chapter3);
            yield return ("Assets/_Dev/Scenes/Chapter4_Jungle.unity", Chapter4);
            yield return ("Assets/_Dev/Scenes/Hub.unity", Hub);
        }

        static List<Zone> Chapter1()
        {
            // ボス部屋（番人の遺跡）：壁の半径 26m の石の広場。半径 25m・縁 6m の球で、門をくぐって少しずつ響きが乗る。
            var c = Ground(Field.Editor.BossArenaBuilder.Center);
            return new List<Zone> { Zone.Sphere("BossRuins_Stone", ReverbPreset.StoneCorridor, c + Vector3.up * 3f, 25f, 6f) };
        }

        static List<Zone> Chapter3()
        {
            // 腐れ沼（半径 52m）：木々と湿気に吸われる軽い響き。縁を広く 14m かけてなじませる。
            var c = MarshLayout.MarshCenter;
            return new List<Zone> { Zone.Sphere("Marsh_Forest", ReverbPreset.Forest, new Vector3(c.x, 2f, c.z), 58f, 14f) };
        }

        static List<Zone> Chapter4()
        {
            // 大広間は壁と屋根のある屋内：床 -1m〜+11m（大伽藍は天井 11m）／経蔵は天井 8.5m。縁 2.5m で入口をくぐるとすぐ響く。
            var mon = JungleLayout.MonasteryHallCenter;
            var arc = JungleLayout.ArchiveHallCenter;
            var altar = JungleLayout.AltarCenter;
            return new List<Zone>
            {
                Zone.Box("MonasteryHall_Hall", ReverbPreset.Hall, new Vector3(mon.x, JungleLayout.FloorY + 5f, mon.z), new Vector3(44f, 12f, 32f), 2.5f),
                Zone.Box("ArchiveHall_Hall", ReverbPreset.Hall, new Vector3(arc.x, JungleLayout.EnclosureFloorY + 4f, arc.z), new Vector3(22f, 10f, 32f), 2.5f),
                Zone.Sphere("Altar_Stone", ReverbPreset.StoneCorridor, new Vector3(altar.x, JungleLayout.AltarFloorY + 3f, altar.z), 24f, 5f),
            };
        }

        static List<Zone> Hub()
        {
            // 祠：夜空に浮かぶ丸い石の広間（壁は見えない＝半径 17.5m）。広間らしい響きを弱めに（縁 6m）。
            return new List<Zone> { Zone.Sphere("Shrine_Hall", ReverbPreset.Hall, new Vector3(0f, 2f, 0f), 22f, 6f) };
        }

        static Vector3 Ground(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
            return p;
        }

        static int Place(UnityEngine.SceneManagement.Scene scene, List<Zone> zones)
        {
            var sound = Object.FindFirstObjectByType<SoundSystem>();
            if (sound == null) { Debug.LogWarning($"[ReverbZonePlacer] {scene.name} に SoundSystem（Audio）がありません。"); return 0; }
            var old = sound.transform.Find(RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (zones.Count > 0)
            {
                var root = new GameObject(RootName).transform;
                root.SetParent(sound.transform, false);
                foreach (var z in zones)
                {
                    var go = new GameObject(z.Name);
                    go.transform.SetParent(root, false);
                    // Audio オブジェクトが原点でなくても世界座標に置く。
                    go.transform.position = z.Center;
                    go.AddComponent<AudioReverbArea>().Configure(z.Shape, z.Preset, z.Size, z.Radius, z.Fade);
                }
            }
            // SoundSystem の領域配列は実行時に子から集める（シリアライズ値は空のまま＝置き直しても参照が切れない）。
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ReverbZonePlacer] {scene.name}：{zones.Count} 領域");
            return zones.Count;
        }
    }
}

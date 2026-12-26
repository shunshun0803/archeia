using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// 第 5 章のサメ（Sci-Fi Shark）のクリップを測る道具。技の当たり区間は「頭・顎・尾の先・両手の速さの山」から決める
    /// （他のボスと同じ流儀）ので、技データを書く前にここで実測する。
    ///
    /// 【測るもの】各クリップを 60 分割で SampleAnimation し、
    ///  ・root と pelvis の水平移動量（クリップが体ごと前へ出る物は SharkBuilder が root を固定する）
    ///  ・部位（head / Jaw / Tail3 / hand_l / hand_r）の最高速度 m/s と、最高の半分以上の速さが出ている進捗の区間
    /// を書き出す。結果は Captures/shark_measure.txt（git 対象外）。メニュー <c>Tinker/Boss/Measure Shark Moves</c>、
    /// バッチモードでは <c>-executeMethod TinkerTinker.Boss.EditorTools.SharkMeasure.Run</c>。
    /// </summary>
    public static class SharkMeasure
    {
        const string PrefabPath = "Assets/Sci-Fi Boss pack/Sci-Fi Shark/Prefab/Sci-Fi Shark Skin3.prefab";
        const string ClipFolder = "Assets/Sci-Fi Boss pack/Sci-Fi Shark/Animations/Anim_SciFi_Shark@";
        static readonly string[] Clips =
        {
            "Attack1", "Attack2", "Attack3", "Attack4", "Attack5", "Attack6", "Attack7", "Attack8",
            "Idle1", "Run", "Walk_F", "Walk_B", "Walk_L", "Walk_R", "Roar", "Provoke", "Turn180",
            "KnockStart", "KnockLoop", "KnockEnd", "Death1", "Death2", "GetHit_F", "GetHit_F2",
        };
        static readonly string[] Parts = { "head", "Jaw", "Tail3", "hand_l", "hand_r" };
        const int Steps = 60;

        [MenuItem("Tinker/Boss/Measure Shark Moves")]
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var sb = new StringBuilder();
            if (prefab == null) { sb.AppendLine("prefab not found"); Write(sb); return; }
            var go = Object.Instantiate(prefab);
            var bones = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            sb.AppendLine("# shark measure (model scale 1, meters). part: max m/s [from-to of normalized time where speed >= 50% of max]");
            foreach (var name in Clips)
            {
                AnimationClip clip = null;
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(ClipFolder + name + ".fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
                if (clip == null) { sb.AppendLine(name + ": clip not found"); continue; }
                var pos = new Dictionary<string, Vector3[]>();
                var all = new List<string>(Parts) { "root", "pelvis" };
                foreach (var p in all) pos[p] = new Vector3[Steps + 1];
                for (int i = 0; i <= Steps; i++)
                {
                    clip.SampleAnimation(go, clip.length * i / Steps);
                    foreach (var p in all) if (bones.TryGetValue(p, out var t)) pos[p][i] = t.position;
                }
                sb.AppendLine($"{name}: length {clip.length:F2}s loop={clip.isLooping}");
                foreach (var rp in new[] { "root", "pelvis" })
                {
                    var a = pos[rp][0]; var b = pos[rp][Steps];
                    float hz = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                    float maxDx = 0f;
                    for (int i = 0; i <= Steps; i++) maxDx = Mathf.Max(maxDx, new Vector2(pos[rp][i].x - a.x, pos[rp][i].z - a.z).magnitude);
                    sb.AppendLine($"  {rp}: dz {b.z - a.z:F2} dx {b.x - a.x:F2} dy {b.y - a.y:F2} horizontal {hz:F2} maxHoriz {maxDx:F2}");
                }
                foreach (var part in Parts)
                {
                    var v = new float[Steps];
                    float max = 0f; int maxAt = 0;
                    float dt = clip.length / Steps;
                    for (int i = 0; i < Steps; i++)
                    {
                        v[i] = (pos[part][i + 1] - pos[part][i]).magnitude / Mathf.Max(1e-4f, dt);
                        if (v[i] > max) { max = v[i]; maxAt = i; }
                    }
                    int from = maxAt, to = maxAt;
                    while (from > 0 && v[from - 1] >= max * 0.5f) from--;
                    while (to < Steps - 1 && v[to + 1] >= max * 0.5f) to++;
                    // 最高の時の部位の高さ（地面を叩く技か）と、本体 root からの距離（届く範囲の目安）。
                    var at = pos[part][maxAt];
                    var rootAt = pos["root"][maxAt];
                    float reach = new Vector2(at.x - rootAt.x, at.z - rootAt.z).magnitude;
                    sb.AppendLine($"  {part}: {max:F1} m/s [{(float)from / Steps:F2}-{(float)(to + 1) / Steps:F2}] peak {(float)maxAt / Steps:F2} height {at.y:F2} reach {reach:F2}");
                }
            }
            Object.DestroyImmediate(go);
            Write(sb);
        }

        static void Write(StringBuilder sb)
        {
            string path = Path.Combine(Directory.GetCurrentDirectory(), "Captures", "shark_measure.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[SharkMeasure] " + path);
        }
    }
}

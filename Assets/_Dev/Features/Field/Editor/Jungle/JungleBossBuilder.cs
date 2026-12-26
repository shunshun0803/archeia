using System.Collections.Generic;
using TinkerTinker.Boss;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Jungle
{
    /// <summary>
    /// 第 4 章④：蛇神の祭壇（ボス部屋）と、ボス「蛇神ナーガラジャ」（ヘビ、Boss/Editor/SnakeBuilder）を置く。
    /// 密林の組み立て（JungleBuilder）の中で、建物・機構・拠点の後に呼ぶ。メニュー <c>Tinker/Chapter4/Build Jungle Boss</c>。
    ///
    /// 【部屋】祭壇の岩山（頂 30m・平らな所は半径 26m）。入口は南＝中央の大塔の頂から渡る空中の石橋の北の端だけ。
    ///  そこに霧の門（戦闘前は薄く通り抜けられる → 戦闘中は閉じる → 撃破で晴れる）。岩山の縁（半径 24.5m）は見えない壁で囲む
    ///  （外は 24m 下まで切り立った崖。落ちると寺院の外へ出てしまう）。石柱の輪（TempleArchitecture）に光の溝＝撃破で赤から水色へ祓われる。
    /// 【登場】祭壇に入るとヘビが地面の下から飛び出してきて、咆哮で名乗る。入口の拠点の制圧は条件にしない（道の条件は月の回廊の扉）。
    /// </summary>
    internal static class JungleBossBuilder
    {
        const string RootName = "AltarArena";
        const float ArenaRadius = 22f;
        const float WallRadius = 24.5f;

        [MenuItem("Tinker/Chapter4/Build Jungle Boss")]
        static void BuildMenu()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (scene.path != JungleBuilder.ScenePath) { Debug.LogWarning("[JungleBossBuilder] 第 4 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        public static void Build(Terrain terrain)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) return;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(6606));
            var c = ctx.Ground(JungleLayout.AltarCenter);
            var root = new GameObject(RootName).transform;
            root.position = c;

            // ---- 霧の門：石橋の北の端（岩山の南の縁）。北＝部屋の中を向く。
            float gateZ = JungleLayout.AltarCenter.z - 23f;
            var gate = BossArenaBuilder.BuildFogGate(root, new Vector3(0f, c.y - 1.5f, gateZ), 6.6f, 10f);
            gate.transform.rotation = Quaternion.LookRotation(Vector3.forward);

            // ---- 縁の見えない壁（石橋の着く南だけ空ける）。
            int boundsLayer = BossArenaBuilder.EnsureLayer(FieldBoundsBuilder.BoundsLayer);
            var walls = new GameObject("EdgeWalls").transform;
            walls.SetParent(root, false);
            int n = Mathf.CeilToInt(2f * Mathf.PI * WallRadius / 3f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * WallRadius;
                if (p.z < c.z && Mathf.Abs(p.x - c.x) < 3.8f) continue; // 石橋の着く所
                var w = new GameObject("Wall");
                w.transform.SetParent(walls, false);
                w.transform.SetPositionAndRotation(new Vector3(p.x, c.y + 5f, p.z), Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))));
                w.layer = boundsLayer;
                w.AddComponent<BoxCollider>().size = new Vector3(3.3f, 14f, 0.6f);
            }

            // ---- 石柱の輪の光の溝（撃破で祓われる＝BossArena._glows）。
            var glows = new List<Renderer>();
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                Vector3 p = JungleLayout.AltarCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 20f;
                if (p.z < JungleLayout.AltarCenter.z - 16f && Mathf.Abs(p.x) < 6f) continue; // 石橋の着く所（柱が無い）
                Vector3 g = ctx.Ground(p);
                Vector3 inward = (c - g); inward.y = 0f; inward.Normalize();
                float h = i % 3 == 0 ? 3f : 7f;
                var strip = BossArenaBuilder.AddGlowStrip(root, g + inward * 0.66f + Vector3.up * (h * 0.5f), new Vector3(0.18f, h * 0.75f, 0.05f));
                strip.transform.rotation = Quaternion.LookRotation(-inward);
                glows.Add(strip);
            }
            // 床に光る回路の輪（祭壇の中心）。
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var strip = BossArenaBuilder.AddGlowStrip(root, c + new Vector3(Mathf.Cos(a) * 9f, 0.06f, Mathf.Sin(a) * 9f), new Vector3(0.25f, 0.04f, 3.4f));
                strip.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                glows.Add(strip);
            }

            // 祭壇の灯り（夜の岩山の上は月明かりだけで、16m のヘビの姿がほとんど見えなかった＝2026-10-21 の Play）。
            // 赤橙の点光源を石柱の輪の内側に 6 つ＋中央に 1 つ（侵された光の色。撃破で祓われても灯りはそのまま）。
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 6f;
                AddLight(root, c + new Vector3(Mathf.Cos(a) * 16f, 4f, Mathf.Sin(a) * 16f), new Color(1f, 0.5f, 0.32f), 18f, 2.6f);
            }
            AddLight(root, c + Vector3.up * 8f, new Color(1f, 0.6f, 0.45f), 26f, 2f);

            var arena = root.gameObject.AddComponent<BossArena>();
            var so = new SerializedObject(arena);
            so.FindProperty("_radius").floatValue = ArenaRadius;
            so.FindProperty("_lockUntilBasesCaptured").boolValue = false; // 祭壇への道の条件は月の回廊の扉（水車と鐘）
            var gp = so.FindProperty("_gates");
            gp.arraySize = 1;
            gp.GetArrayElementAtIndex(0).objectReferenceValue = gate;
            var gl = so.FindProperty("_glows");
            gl.arraySize = glows.Count;
            for (int i = 0; i < glows.Count; i++) gl.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // ヘビ：祭壇の奥から南（石橋）を向いて地中で待つ。
            Vector3 spot = ctx.Ground(JungleLayout.AltarCenter + new Vector3(0f, 0f, 6f));
            TinkerTinker.Boss.EditorTools.SnakeBuilder.Build(spot, Quaternion.LookRotation(Vector3.back), arena);

            // 道しるべ：ボスの門を地図・画面の端の矢印に。
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var nso = new SerializedObject(nav);
                var bg = nso.FindProperty("_bossGate");
                if (bg != null) bg.objectReferenceValue = gate.transform;
                nso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void AddLight(Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }
    }
}

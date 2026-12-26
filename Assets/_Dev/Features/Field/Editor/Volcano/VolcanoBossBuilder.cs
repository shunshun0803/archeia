using System.Collections.Generic;
using TinkerTinker.Boss;
using TinkerTinker.Boss.EditorTools;
using TinkerTinker.Volcano;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Volcano
{
    /// <summary>
    /// 第 6 章④：炉心の祭壇（ボス部屋）と、最終ボス「永遠の鋳造者、アルケウス」（ヘルキャット、3 段階決戦）を置く。
    /// 火山炉の組み立て（VolcanoBuilder）からも呼ぶ。メニュー <c>Tinker/Chapter6/Build Volcano Boss</c>（決定的）。
    ///
    /// 【部屋】炉心の祭壇（中心 (0, 2, 20)・半径 27m）。入口は南東の「炉心への低い道」の端だけ＝霧の門（全拠点制圧で開く）。
    ///  外周に見えない壁（入口のみ開ける）・床の光る回路の輪（撃破で赤から蒼白へ祓われる）・炉心の灯り（段階で色が変わる）。
    /// 【配線】ボスのルートに HellcatConfig を付け、BossScope._hellcat へ繋ぐ。道しるべに霧の門を渡す。
    /// </summary>
    public static class VolcanoBossBuilder
    {
        const string RootName = "HellcatArena";
        const float ArenaRadius = 22f;
        const float WallRadius = 26.5f;
        const float GateOffset = 24.5f;

        [MenuItem("Tinker/Chapter6/Build Volcano Boss")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != VolcanoBuilder.ScenePath)
            {
                Debug.LogWarning("[VolcanoBossBuilder] 第 6 章のシーンを開いてから実行してください。");
                return;
            }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        internal static void Build(Terrain terrain, int envLayer)
        {
            if (terrain == null) { Debug.LogWarning("[VolcanoBossBuilder] 地形がありません。"); return; }
            Physics.SyncTransforms();

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            Vector3 c = VolcanoLayout.AltarCenter;
            c.y = terrain.SampleHeight(c) + terrain.GetPosition().y;
            var root = new GameObject(RootName).transform;
            root.position = new Vector3(c.x, 0f, c.z);

            // 入口の方向：祭壇中心 (0, 20) → 炉の底の手前 (60, -28)
            Vector3 approach = VolcanoLayout.Areas[6].Center;
            Vector3 entryDir = new Vector3(approach.x - c.x, 0f, approach.z - c.z).normalized;

            // ---- 霧の門（入口の端に置き、祭壇の内側を向く）
            Vector3 gatePos = c + entryDir * GateOffset;
            gatePos.y = terrain.SampleHeight(gatePos) + terrain.GetPosition().y;
            var gate = BossArenaBuilder.BuildFogGate(root, gatePos, 7.0f, 10f);
            gate.transform.rotation = Quaternion.LookRotation(-entryDir);

            // ---- 外周の見えない壁（入口だけ開ける）
            int boundsLayer = BossArenaBuilder.EnsureLayer(FieldBoundsBuilder.BoundsLayer);
            var walls = new GameObject("EdgeWalls").transform;
            walls.SetParent(root, false);
            int n = Mathf.CeilToInt(2f * Mathf.PI * WallRadius / 3f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Vector3.Dot(dir, entryDir) > 0.94f) continue; // 入口の通り道
                Vector3 p = c + dir * WallRadius;
                var w = new GameObject("Wall");
                w.transform.SetParent(walls, false);
                w.transform.SetPositionAndRotation(new Vector3(p.x, c.y + 5f, p.z), Quaternion.LookRotation(dir));
                w.layer = boundsLayer;
                w.AddComponent<BoxCollider>().size = new Vector3(3.4f, 14f, 0.6f);
            }

            // ---- 光る回路の輪（撃破で赤から蒼白へ祓われる＝BossArena._glows）
            var glows = new List<Renderer>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var strip = BossArenaBuilder.AddGlowStrip(root, new Vector3(c.x + Mathf.Cos(a) * 10f, c.y + 0.08f, c.z + Mathf.Sin(a) * 10f), new Vector3(0.28f, 0.04f, 3.6f));
                strip.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                glows.Add(strip);
            }
            for (int i = 0; i < 24; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 24f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Vector3.Dot(dir, entryDir) > 0.92f) continue;
                var strip = BossArenaBuilder.AddGlowStrip(root, new Vector3(c.x + dir.x * 22f, c.y + 0.08f, c.z + dir.z * 22f), new Vector3(0.22f, 0.04f, 2.8f));
                strip.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                glows.Add(strip);
            }

            // ---- 炉心の灯り（3 段階で HellcatPresenter が色と強さを切り替える）
            var lights = new List<Light>();
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 6f;
                lights.Add(AddLight(root, c + new Vector3(Mathf.Cos(a) * 17f, 6.5f, Mathf.Sin(a) * 17f), new Color(1f, 0.36f, 0.16f), 24f, 2.8f));
            }
            lights.Add(AddLight(root, c + Vector3.up * 10f, new Color(1f, 0.42f, 0.2f), 32f, 2.4f));

            // ---- BossArena（中心は root.position、全拠点制圧で霧の門が開く）
            var arena = root.gameObject.AddComponent<BossArena>();
            var aso = new SerializedObject(arena);
            aso.FindProperty("_radius").floatValue = ArenaRadius;
            var gatesProp = aso.FindProperty("_gates");
            gatesProp.arraySize = 1;
            gatesProp.GetArrayElementAtIndex(0).objectReferenceValue = gate;
            var glowsProp = aso.FindProperty("_glows");
            glowsProp.arraySize = glows.Count;
            for (int i = 0; i < glows.Count; i++) glowsProp.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            aso.ApplyModifiedPropertiesWithoutUndo();

            // ---- 炉心の祭壇 2 連戦：第 1 戦「炉獣の聖骸、オルトロス」（前座・弱め）→ 第 2 戦「永遠の鋳造者、アルケウス」（人型・王剣・真ラスボス）
            Vector3 bossSpot = c - entryDir * 7f;
            bossSpot.y = terrain.SampleHeight(bossSpot) + terrain.GetPosition().y;
            Quaternion bossFacing = Quaternion.LookRotation(entryDir);
            HellcatBuilder.Build(bossSpot, bossFacing, arena);

            float facingY = bossFacing.eulerAngles.y;
            var archeus = GeneralBuilder.Build(ArcheusGeneral.Spec(bossSpot, facingY, arena));
            if (archeus != null)
            {
                ArcheusGeneral.DressArcheus(archeus);
                var cfg = archeus.gameObject.AddComponent<HellcatConfig>();
                var cso = new SerializedObject(cfg);
                cso.FindProperty("_altarCenter").vector3Value = c;
                cso.FindProperty("_arenaRadius").floatValue = ArenaRadius;
                cso.FindProperty("_waitForBeastDefeat").boolValue = true;
                cso.FindProperty("_bodyMaterialName").stringValue = "ArcheusGlow";
                var lProp = cso.FindProperty("_arenaLights");
                lProp.arraySize = lights.Count;
                for (int i = 0; i < lights.Count; i++) lProp.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
                cso.ApplyModifiedPropertiesWithoutUndo();

                var scope = archeus.GetComponent<BossScope>();
                if (scope != null)
                {
                    var sso = new SerializedObject(scope);
                    sso.FindProperty("_hellcat").objectReferenceValue = cfg;
                    sso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // ---- 道しるべに霧の門を渡す
            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav != null)
            {
                var nso = new SerializedObject(nav);
                nso.FindProperty("_bossGate").objectReferenceValue = gate.transform;
                nso.ApplyModifiedPropertiesWithoutUndo();
            }

            Debug.Log("[VolcanoBossBuilder] 炉心の祭壇 2 連戦（第 1 戦：炉獣オルトロス → 第 2 戦：人型古王アルケウス）を組み立てました。");
        }

        static Light AddLight(Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject("AltarLight");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}

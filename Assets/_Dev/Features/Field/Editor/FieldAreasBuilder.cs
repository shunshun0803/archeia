using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// フィールドの 3 エリア（初期エリア → 雑魚エリア → ボスエリア）をまとめて作り直すエディタツール。
    /// メニュー <c>Tinker/Field/Build Field Areas</c>（<c>Build Boss Arena</c> も同じ処理）。
    ///
    /// 【なぜ 1 回の処理にまとめるか】地形の削り・盛りと塗りは「元の高さ／基本の塗りから毎回作り直す」方式なので、
    /// ボス部屋だけ作り直すと初期エリアの削りが元に戻ってしまう（逆も同じ）。そこで
    ///   1. 元の高さ → ボス部屋の削り → 初期エリアと谷道の削り → 地形へ書く
    ///   2. 両エリアの物を組み立てる（壁・門・オベリスク・木人・判定）＋遊べる範囲の縁の見えない壁（FieldBoundsBuilder）
    ///   3. 基本の塗り → ボス部屋の塗り → 初期エリアの塗り → エリアをつなぐ一本道 → 草を作り直す
    ///   4. プレイヤーを初期エリアへ置き、フィールドの木・岩・花を置き直す
    /// を毎回この順で行う。雑魚エリア（中央の平原）は地形をいじらない（群れの湧く範囲は GruntHordeConfig）。
    /// </summary>
    public static class FieldAreasBuilder
    {
        [MenuItem("Tinker/Field/Build Field Areas")]
        public static void BuildAll()
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null) { Debug.LogWarning("[FieldAreasBuilder] Terrain がありません。"); return; }
            if (!BossArenaBuilder.KitAvailable())
            {
                Debug.LogWarning("[FieldAreasBuilder] ToonScapes - Spring Isles が見つかりません（THIRDPARTY_ASSETS.md 参照）。");
                return;
            }
            int envLayer = BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer);
            var data = terrain.terrainData;

            // 1. 地形
            float[,] heights = BossArenaBuilder.LoadOrSaveBaseHeights(data);
            if (heights == null) return;
            heights = (float[,])heights.Clone();
            Vector3 origin = terrain.GetPosition();
            Vector3 size = data.size;
            BossArenaBuilder.Shape(heights, origin, size);
            StartAreaBuilder.Shape(heights, origin, size);
            ExplorationLayout.Shape(heights, origin, size); // 歩ける所（エリアと道）の外を崖にする（探索型の第 1 章）
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 2. 物
            Vector3 bossGate = BossArenaBuilder.BuildObjects(terrain, envLayer);
            StartAreaBuilder.BuildObjects(terrain, envLayer);
            // エリアの外へ抜けられないように、遊べる範囲の縁に見えない壁（専用レイヤー：カメラには当たらない）。
            int boundsLayer = BossArenaBuilder.EnsureLayer(FieldBoundsBuilder.BoundsLayer);
            FieldBoundsBuilder.Build(terrain, boundsLayer >= 0 ? boundsLayer : 0);

            // 3. 塗りと草
            if (data.alphamapLayers >= 3)
            {
                TinkerTinker.Field.EditorTools.FieldTerrainBuilder.RepaintLayers();
                var alpha = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
                BossArenaBuilder.PaintOver(terrain, alpha, bossGate);
                StartAreaBuilder.PaintOver(terrain, alpha);
                ExplorationLayout.PaintPaths(terrain, alpha); // 谷道・脇道・尾根の参道・崖沿いの小道を土で塗る
                data.SetAlphamaps(0, 0, alpha);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
            }
            RebuildGrass();

            // 4. プレイヤーと小物
            StartAreaBuilder.PlacePlayer(terrain);
            BonfireBuilder.Build(terrain, envLayer); // 灯火台（復活地点）と GameFlow
            TreasureBuilder.Build(terrain, envLayer); // 宝箱（寄り道の奥・塔の中）と 2 本目の近道の扉（塔跡 → 平原）
            BaseCampBuilder.Build();                 // 拠点（森・岩場・平原の北）
            SquadBuilder.Build(SquadBuilder.Chapter1, null, SquadBuilder.Chapter1GeneralGuard); // 拠点の外の部隊（坂・尾根の待ち伏せ、崖沿いの見回り、武将の親衛隊）
            WireScene();
            FieldPropScatter.Scatter();
            HintMessageBuilder.Build(HintMessageBuilder.Chapter1); // 地面の言伝（ジャストガード・拠点・盾兵・遺跡の門・寄り道・竜の飛行）
            ExplorationLayout.LogSteepPaths(terrain); // 道に段差（ジャンプが要る所）ができていないか

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Debug.Log("[FieldAreasBuilder] 第 1 章（探索型：中庭・谷道・平原・森・岩場・塔跡・遺跡）を作り直しました。");
        }

        /// <summary>
        /// 作り直した物をシーンの仕組みへつなぎ直す：近道の扉（GameFlow）、道しるべの参照と地図（エリアの輪・道の線分）。
        /// 門や灯火台は作り直すたびに新しい物になるので、参照も毎回付け直す。
        /// </summary>
        static void WireScene()
        {
            var flow = Object.FindFirstObjectByType<TinkerTinker.GameFlow.GameFlowConfig>();
            if (flow != null)
            {
                var doors = Object.FindObjectsByType<TinkerTinker.Travel.ShortcutDoor>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
                var so = new SerializedObject(flow);
                var d = so.FindProperty("_doors");
                d.arraySize = doors.Length;
                for (int i = 0; i < doors.Length; i++) d.GetArrayElementAtIndex(i).objectReferenceValue = doors[i];
                so.ApplyModifiedProperties();
            }

            var nav = Object.FindFirstObjectByType<TinkerTinker.Navigation.NavigationView>();
            if (nav == null) return;
            var nso = new SerializedObject(nav);
            var horde = Object.FindFirstObjectByType<TinkerTinker.Grunt.GruntHordeConfig>();
            if (horde != null)
            {
                var src = new SerializedObject(horde).FindProperty("_bases");
                var dst = nso.FindProperty("_bases");
                dst.arraySize = src.arraySize;
                for (int i = 0; i < src.arraySize; i++) dst.GetArrayElementAtIndex(i).objectReferenceValue = src.GetArrayElementAtIndex(i).objectReferenceValue;
            }
            var fires = Object.FindObjectsByType<TinkerTinker.GameFlow.Bonfire>(FindObjectsSortMode.None);
            var fp = nso.FindProperty("_bonfires");
            fp.arraySize = fires.Length;
            for (int i = 0; i < fires.Length; i++) fp.GetArrayElementAtIndex(i).objectReferenceValue = fires[i];
            var arena = Object.FindFirstObjectByType<TinkerTinker.Boss.BossArena>();
            if (arena != null)
            {
                var gates = new SerializedObject(arena).FindProperty("_gates");
                if (gates.arraySize > 0) nso.FindProperty("_bossGate").objectReferenceValue = ((Component)gates.GetArrayElementAtIndex(0).objectReferenceValue).transform;
            }
            var areas = nso.FindProperty("_mapAreas");
            var mapAreas = ExplorationLayout.MapAreas();
            areas.arraySize = mapAreas.Length;
            for (int i = 0; i < mapAreas.Length; i++) areas.GetArrayElementAtIndex(i).vector4Value = mapAreas[i];
            var segs = nso.FindProperty("_mapSegments");
            var mapSegs = ExplorationLayout.MapSegments();
            segs.arraySize = mapSegs.Length;
            for (int i = 0; i < mapSegs.Length; i++) segs.GetArrayElementAtIndex(i).vector4Value = mapSegs[i];
            nso.ApplyModifiedProperties();
        }

        /// <summary>草を作り直す（GrassField は塗りの重みで草を生やす）。</summary>
        static void RebuildGrass()
        {
            var grassType = System.Type.GetType("TinkerTinker.Field.GrassField, Assembly-CSharp");
            if (grassType == null) return;
            var grass = Object.FindAnyObjectByType(grassType);
            if (grass == null) return;
            grassType.GetMethod("Rebuild", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(grass, null);
        }
    }
}

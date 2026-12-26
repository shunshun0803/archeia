using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.EditorTools
{
    /// <summary>
    /// BotW 風フィールドの「たたき台」になる Terrain を生成するエディタツール。
    /// メニュー <c>Tinker/Field/Build Terrain</c> から実行する。
    ///
    /// 【何を作るか】
    ///  ・中央（半径 FlatRadius）は戦闘用の平地。高さはワールド y=0（今のプレイヤー位置）にぴったり合わせる。
    ///  ・外へ向かってノイズでなだらかな丘、外周は山並み（遠景が空に溶けて奥行きが出る）。
    ///  ・塗り分け：草地（レイヤー0）を基本に、蛇行する土の小道（レイヤー1）、急斜面の岩肌（レイヤー2）。
    ///
    /// 【一度だけ作る】TerrainData アセットが既にあれば作り直さない（ブラシで手直しした地形を消さないため）。
    /// 作り直したいときは <see cref="DataPath"/> のアセットを削除してから再実行する。
    ///
    /// 【なぜエディタツールか】手順をコードで残せば、同じ地形をいつでも再現でき、数値を変えて試しやすい。
    /// 生成後は Unity 標準の Terrain ブラシで自由に彫ったり塗ったりしてよい（そちらがレベルデザインの本番）。
    /// </summary>
    public static class FieldTerrainBuilder
    {
        const string Folder = "Assets/_Dev/Environment";
        const string DataPath = Folder + "/FieldTerrainData.asset";
        const string MaterialPath = "Assets/_Dev/ShaderLab/Materials/ToonTerrain.mat";

        // --- 地形の寸法 ---
        const float Size = 240f;          // 一辺(m)。中央から ±120m
        const float MaxHeight = 40f;      // 高さの最大(m)。heightmap の 1.0 がこの高さ
        const float BaseHeight = 4f;      // 平地の高さ(m)。ここを y=0 に合わせる（掘り下げる余地を残す）
        const int HeightRes = 257;        // heightmap 解像度（2^n+1 が必須）。240m/256 ≒ 0.94m 間隔
        const int AlphaRes = 256;         // 塗り分けの解像度。≒ 0.94m 間隔

        // --- 起伏 ---
        const float FlatRadius = 28f;     // 中央の平地の半径(m)
        const float HillStart = 30f;      // 丘が始まる距離
        const float HillFull = 75f;       // 丘が最大の高さになる距離
        const float HillHeight = 14f;     // 丘の高さ(m)
        const float MountainStart = 85f;  // 外周の山が始まる距離
        const float MountainHeight = 22f; // 外周の山の追加の高さ(m)

        // --- 塗り分け ---
        // （旧：土の小道の半幅。道は FieldAreasBuilder.PaintMainRoad に移した）
        const float RockSlopeDeg = 38f;   // この傾斜(度)以上は岩肌（低いと山すそ全体が灰色の帯になる）
        const int Seed = 1234;

        [MenuItem("Tinker/Field/Build Terrain")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                Directory.CreateDirectory(Folder);
                AssetDatabase.Refresh();
            }

            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(DataPath);
            bool created = false;
            if (data == null)
            {
                data = CreateTerrainData();
                AssetDatabase.CreateAsset(data, DataPath);
                created = true;
            }
            else
            {
                Debug.Log($"[FieldTerrainBuilder] {DataPath} が既にあるので地形は作り直しません（手直しを守るため）。作り直すにはアセットを削除して再実行。");
            }

            var terrain = Object.FindFirstObjectByType<Terrain>();
            if (terrain == null)
            {
                GameObject go = Terrain.CreateTerrainGameObject(data);
                go.name = "FieldTerrain";
                Undo.RegisterCreatedObjectUndo(go, "Build Field Terrain");
                terrain = go.GetComponent<Terrain>();
            }
            else
            {
                terrain.terrainData = data;
                var col = terrain.GetComponent<TerrainCollider>();
                if (col != null) col.terrainData = data;
            }

            // 中央の平地（heightmap 上の BaseHeight）がワールド y=0 に来るよう、Terrain 全体を下げる。
            terrain.transform.position = new Vector3(-Size * 0.5f, -BaseHeight, -Size * 0.5f);

            // --- 描画設定（ToonTerrain シェーダーの前提）---
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Tinker/ToonTerrain"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            terrain.materialTemplate = mat;
            terrain.drawInstanced = false;        // ON だと頂点データの形が変わり ToonTerrain で描けない
            terrain.basemapDistance = 2000f;      // 遠景で標準のベースマップ描画に切り替えない
            terrain.heightmapPixelError = 4f;     // 地形 LOD の粗さ（小さいほど細かい）
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // Terrain 標準の草・木は使わない（草は GrassField で自前描画する）。
            terrain.detailObjectDistance = 0f;
            terrain.treeDistance = 0f;

            EditorUtility.SetDirty(terrain);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            AssetDatabase.SaveAssets();

            // 【重要】塗り分け（alphamap）は Build とは「別の処理」で書く。
            // 塗り分けは TerrainData 内のサブアセット（テクスチャ）に入る。新規作成・保存したのと同じ処理の中で書くと、
            // 保存に伴う再インポートで「塗る前の状態」に戻され、全面が草地になる（何度か確認済み）。
            // 作成が落ち着いた次のエディタ更新（delayCall）で書けば残る。手動でやり直したいときは下の Repaint メニュー。
            if (created)
            {
                EditorApplication.delayCall += RepaintLayers;
            }
            Debug.Log($"[FieldTerrainBuilder] Terrain を{(created ? "生成" : "再設定")}しました。");
        }

        /// <summary>
        /// 自動の塗り分け（草地・土の小道・岩肌）を書き直す。Build の直後にも自動で呼ばれる。
        /// 【注意】Terrain ブラシで手塗りした内容は上書きされる。
        /// </summary>
        [MenuItem("Tinker/Field/Repaint Terrain Layers")]
        public static void RepaintLayers()
        {
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(DataPath);
            if (data == null)
            {
                Debug.LogWarning($"[FieldTerrainBuilder] {DataPath} がありません。先に Build Terrain を実行してください。");
                return;
            }
            data.SetAlphamaps(0, 0, GenerateSplat(data));
            EditorUtility.SetDirty(data);
            // プロジェクト全体の SaveAssets ではなく、この TerrainData だけを保存する。
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log("[FieldTerrainBuilder] 塗り分け（草地・土の小道・岩肌）を書き込みました。草は GrassField の Rebuild Grass で更新してください。");
        }

        static TerrainData CreateTerrainData()
        {
            var data = new TerrainData
            {
                heightmapResolution = HeightRes,
                alphamapResolution = AlphaRes,
                baseMapResolution = 256,
            };
            data.SetDetailResolution(0, 16); // Detail（標準の草）は使わない
            data.size = new Vector3(Size, MaxHeight, Size);

            data.SetHeights(0, 0, GenerateHeights());
            data.terrainLayers = CreateLayers();
            // 塗り分けはアセット保存後に書く（Build 参照）。
            return data;
        }

        /// <summary>
        /// 高さ（0..1、MaxHeight に対する比率）を作る。
        /// 中央からの距離で「平地 → 丘 → 山」を決め、Perlin ノイズで起伏の形を作る。
        /// </summary>
        static float[,] GenerateHeights()
        {
            var heights = new float[HeightRes, HeightRes];
            float offset = Seed * 0.618f; // シードでノイズの場所をずらす（別の地形にしたい時はシードを変える）

            for (int z = 0; z < HeightRes; z++)
            {
                for (int x = 0; x < HeightRes; x++)
                {
                    // 配列の添字 → ワールド座標（中心 0）。SetHeights は [y, x] = [z, x] の順。
                    float wx = (x / (float)(HeightRes - 1) - 0.5f) * Size;
                    float wz = (z / (float)(HeightRes - 1) - 0.5f) * Size;
                    float d = Mathf.Sqrt(wx * wx + wz * wz);

                    // 丘：大きいうねり(0.012)と小さいうねり(0.04)を重ねる。
                    float hills = Mathf.PerlinNoise(wx * 0.012f + offset, wz * 0.012f + offset) * 0.75f
                                + Mathf.PerlinNoise(wx * 0.04f + offset * 2f, wz * 0.04f + offset * 2f) * 0.25f;
                    // 中央の平地から徐々に丘へ（SmoothStep で継ぎ目をなだらかに）。
                    float hillMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HillStart, HillFull, d));
                    // 平地のすぐ外は起伏を控えめにして、戦闘エリアの縁がいきなり壁にならないように。
                    float h = hills * HillHeight * hillMask;

                    // 外周の山並み：遠景のシルエット。距離に沿って高く、ノイズで稜線をギザギザに。
                    float mountainMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MountainStart, Size * 0.5f, d));
                    float ridge = Mathf.PerlinNoise(wx * 0.02f + offset * 3f, wz * 0.02f + offset * 3f);
                    h += mountainMask * MountainHeight * (0.6f + 0.4f * ridge);

                    // 中央の平地は完全に平ら（プレイヤーの初期位置 y=0 を保証する）。
                    if (d < FlatRadius) h = 0f;

                    heights[z, x] = (BaseHeight + h) / MaxHeight;
                }
            }
            return heights;
        }

        /// <summary>
        /// 塗り分け（各点のレイヤー重み）を作る。0=草地 / 1=土 / 2=岩。
        /// ・急斜面は岩 ・それ以外は草地（道は FieldAreasBuilder が 3 エリアをつなぐ一本道として塗る）。
        /// </summary>
        static float[,,] GenerateSplat(TerrainData data)
        {
            int layers = data.terrainLayers.Length;
            var splat = new float[AlphaRes, AlphaRes, layers];

            for (int z = 0; z < AlphaRes; z++)
            {
                for (int x = 0; x < AlphaRes; x++)
                {
                    float u = x / (float)(AlphaRes - 1);
                    float v = z / (float)(AlphaRes - 1);
                    float wx = (u - 0.5f) * Size;
                    float wz = (v - 0.5f) * Size;

                    // 傾斜（度）。GetSteepness は正規化座標で聞く。
                    float steep = data.GetSteepness(u, v);
                    float rock = Mathf.InverseLerp(RockSlopeDeg - 6f, RockSlopeDeg + 4f, steep);

                    // 道はここでは塗らない。以前はフィールド全体を南北に通る蛇行した小道を塗っていたが、
                    // 3 エリアの一本道（FieldAreasBuilder.PaintMainRoad）と二重になって分かれ道に見えたので廃止。
                    float dirt = 0f;

                    float grass = Mathf.Clamp01(1f - rock - dirt);

                    splat[z, x, 0] = grass;
                    splat[z, x, 1] = dirt;
                    splat[z, x, 2] = rock;
                }
            }
            return splat;
        }

        /// <summary>
        /// レイヤー（草地・土・岩）のアセットを作る。ToonTerrain はレイヤーのテクスチャを使わず色で塗るが、
        /// TerrainLayer にはテクスチャが必須なので、1 色の小さなテクスチャを作って割り当てる
        /// （Terrain ブラシのパレットで見分けがつくよう、それぞれの代表色にしておく）。
        /// </summary>
        static TerrainLayer[] CreateLayers()
        {
            return new[]
            {
                CreateLayer("Grass", new Color(0.42f, 0.66f, 0.26f)),
                CreateLayer("Dirt", new Color(0.66f, 0.56f, 0.40f)),
                CreateLayer("Rock", new Color(0.58f, 0.58f, 0.55f)),
            };
        }

        static TerrainLayer CreateLayer(string name, Color color)
        {
            string layerPath = $"{Folder}/Field_{name}.terrainlayer";
            var existing = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (existing != null) return existing;

            // 4x4 の単色テクスチャを PNG として保存（アセットとして残すため）。
            string texPath = $"{Folder}/Field_{name}.png";
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);

            var layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath),
                tileSize = new Vector2(4f, 4f),
            };
            AssetDatabase.CreateAsset(layer, layerPath);
            return layer;
        }
    }
}

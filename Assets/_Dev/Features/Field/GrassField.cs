using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.Field
{
    /// <summary>
    /// Terrain の上に、風で揺れる大量の草を GPU インスタンシングで描く（BotW 風の草原）。
    ///
    /// 【なぜ Terrain 標準の草（Detail）を使わないか】
    /// 標準の草は URP で独自シェーダーに差し替えにくく、「突風の帯が草原を渡る風」や
    /// 「プレイヤーが歩くと草がよける」表現を自由に作れない。そこで草は自前で描き、Terrain からは
    /// 「高さ（SampleHeight）」と「どこに生やすか（草地レイヤーの塗り重み）」だけを借りる。
    /// → Terrain ブラシで草地レイヤーを塗れば、そこに草が生える（道や岩には生えない）。
    ///
    /// 【描き方】
    ///  1. 起動時に、フィールドを ChunkSize 四方のチャンクに分け、チャンクごとに草のデータ（位置・向き・高さ）を
    ///     作って GraphicsBuffer（GPU 側の配列）に入れる。
    ///  2. 毎フレーム、カメラから DrawDistance 以内のチャンクだけ Graphics.RenderMeshPrimitives で描く。
    ///     RenderParams.worldBounds にチャンクの範囲を入れるので、画面外のチャンクは Unity が自動で省く（視錐台カリング）。
    ///  3. 草の形・色・風はすべてシェーダー（ToonGrass）が計算する。C# は毎フレーム何も書き換えない（軽い）。
    ///
    /// 【地面との色合わせ】草の根元の色を地面と一致させるため、Terrain のマテリアルの色設定を
    /// 各チャンクの MaterialPropertyBlock にコピーする（地面の色を変えれば草も追従する）。
    ///
    /// 【ExecuteAlways】編集中の Scene ビューにも草を出して、配置や Terrain の塗りを見ながら調整できるようにする。
    ///
    /// ゲームロジックを持たない描画専用の部品なので MVP にはしていない（プレイヤー位置は Inspector 参照で受け取る）。
    /// </summary>
    [ExecuteAlways]
    public sealed class GrassField : MonoBehaviour
    {
        /// <summary>草 1 本のデータ。ToonGrass.shader の BladeData と同じ並び・32 byte にそろえる。</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct BladeData
        {
            public Vector3 Position;
            public float Rotation;
            public float Height;
            public float Width;
            public float Random;
            public float Pad; // 16 byte 境界そろえ（GPU 側の読み出し効率のため）
        }

        /// <summary>チャンク 1 つぶんの草。</summary>
        sealed class Chunk
        {
            public GraphicsBuffer Buffer;
            public int Count;
            public Bounds Bounds;
            public MaterialPropertyBlock Props;
        }

        [Header("参照")]
        [Tooltip("草を生やす Terrain")]
        [SerializeField] Terrain _terrain;

        [Tooltip("草のマテリアル（Tinker/ToonGrass）")]
        [SerializeField] Material _material;

        [Tooltip("草をよけさせる対象（プレイヤー）。未設定なら押しのけ無し")]
        [SerializeField] Transform _interactor;

        [Header("生やし方")]
        [Tooltip("草を生やす Terrain レイヤーの番号（0 = 草地）")]
        [SerializeField] int _grassLayer = 0;

        [Tooltip("1 平方メートルあたりの草の本数（上限）。多いほど密だが重い")]
        [SerializeField, Range(1f, 40f)] float _density = 14f;

        [Tooltip("この傾斜(度)より急な所には生やさない（崖に草が刺さって見えないように）")]
        [SerializeField, Range(0f, 90f)] float _maxSlopeDeg = 35f;

        [Tooltip("草の高さの範囲(m)")]
        [SerializeField] Vector2 _heightRange = new Vector2(0.35f, 0.75f);

        [Tooltip("草の根元の幅の範囲(m)")]
        [SerializeField] Vector2 _widthRange = new Vector2(0.06f, 0.1f);

        [Tooltip("乱数の種。変えると草の並びが変わる")]
        [SerializeField] int _seed = 42;

        [Header("描画")]
        [Tooltip("チャンク（まとめて描く単位）の一辺(m)")]
        [SerializeField] float _chunkSize = 16f;

        [Tooltip("カメラからこの距離(m)以内のチャンクだけ描く。シェーダーの Fade End と合わせる")]
        [SerializeField] float _drawDistance = 70f;

        [Tooltip("プレイヤーの周りで草をよけさせる半径(m)")]
        [SerializeField] float _interactRadius = 1.1f;

        static readonly int BladesId = Shader.PropertyToID("_Blades");
        static readonly int InteractorId = Shader.PropertyToID("_GrassInteractor");
        // 地面（ToonTerrain）から草へコピーする色設定。
        static readonly int GrassColorId = Shader.PropertyToID("_GrassColor");
        static readonly int GrassColorDarkId = Shader.PropertyToID("_GrassColorDark");
        static readonly int PatchScaleId = Shader.PropertyToID("_PatchScale");

        readonly List<Chunk> _chunks = new();
        Mesh _bladeMesh;

        /// <summary>生成された草の総数（確認用）。</summary>
        public int TotalBlades { get; private set; }

        void OnEnable() => Build();

        void OnDisable() => Release();

        // Inspector で値が変わったら、次の Update で作り直す（予約）。
        // OnValidate の中で直接メッシュやバッファを破棄・生成すると Unity に警告される操作が含まれるため、ここでは印を付けるだけ。
        bool _rebuildRequested;

        void OnValidate() => _rebuildRequested = true;

        /// <summary>Terrain を塗り直した後などに、右クリックメニューから草を作り直す。</summary>
        [ContextMenu("Rebuild Grass")]
        public void Rebuild()
        {
            Release();
            Build();
        }

        void Build()
        {
            // TerrainData が読めない（未生成・アセット破損・再生成中）ときは何もしない。
            if (_terrain == null || _material == null || _terrain.terrainData == null) return;
            _bladeMesh = CreateBladeMesh();

            TerrainData data = _terrain.terrainData;
            Vector3 origin = _terrain.transform.position;
            Vector3 size = data.size;

            // 草地レイヤーの塗り重みを一度だけ読み出す（草ごとに API を呼ぶと遅いため）。
            float[,,] alpha = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            int layer = Mathf.Clamp(_grassLayer, 0, alpha.GetLength(2) - 1);

            int chunksX = Mathf.CeilToInt(size.x / _chunkSize);
            int chunksZ = Mathf.CeilToInt(size.z / _chunkSize);
            // 1 チャンクに試しに置く本数（ここから塗り重み・傾斜で間引く）。
            int candidates = Mathf.CeilToInt(_density * _chunkSize * _chunkSize);
            var blades = new List<BladeData>(candidates);

            TotalBlades = 0;
            for (int cz = 0; cz < chunksZ; cz++)
            {
                for (int cx = 0; cx < chunksX; cx++)
                {
                    blades.Clear();
                    // チャンクごとに乱数の種を変える（どのチャンクも同じ並びにならないように。再生成しても同じ結果）。
                    var rng = new System.Random(_seed * 73856093 ^ cx * 19349663 ^ cz * 83492791);
                    float minY = float.MaxValue, maxY = float.MinValue;

                    for (int i = 0; i < candidates; i++)
                    {
                        // チャンク内のランダムな点（Terrain ローカル座標, m）。
                        float lx = (cx + (float)rng.NextDouble()) * _chunkSize;
                        float lz = (cz + (float)rng.NextDouble()) * _chunkSize;
                        if (lx >= size.x || lz >= size.z) continue;

                        // 正規化座標(0..1)。塗り重み・傾斜の問い合わせに使う。
                        float u = lx / size.x;
                        float v = lz / size.z;

                        // 草地の塗り重みの確率で生やす（重み 1 なら必ず・0.3 なら 3 割）。道の縁で自然にまばらになる。
                        int ax = Mathf.Min((int)(u * data.alphamapWidth), data.alphamapWidth - 1);
                        int az = Mathf.Min((int)(v * data.alphamapHeight), data.alphamapHeight - 1);
                        if ((float)rng.NextDouble() > alpha[az, ax, layer]) continue;

                        if (data.GetSteepness(u, v) > _maxSlopeDeg) continue;

                        float height = data.GetInterpolatedHeight(u, v);
                        var pos = new Vector3(origin.x + lx, origin.y + height, origin.z + lz);

                        float r = (float)rng.NextDouble();
                        blades.Add(new BladeData
                        {
                            Position = pos,
                            Rotation = (float)rng.NextDouble() * Mathf.PI * 2f,
                            Height = Mathf.Lerp(_heightRange.x, _heightRange.y, (float)rng.NextDouble()),
                            Width = Mathf.Lerp(_widthRange.x, _widthRange.y, (float)rng.NextDouble()),
                            Random = r,
                        });
                        minY = Mathf.Min(minY, pos.y);
                        maxY = Mathf.Max(maxY, pos.y);
                    }

                    if (blades.Count == 0) continue;

                    var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, blades.Count, Marshal.SizeOf<BladeData>());
                    buffer.SetData(blades);

                    // チャンクの範囲。風で倒れる・押しのけで動くぶん（草の高さ程度）を上と横に余裕として足す
                    // （狭すぎると、画面の端で揺れた草がカリングで消えてしまう）。
                    float margin = _heightRange.y + 0.5f;
                    var center = new Vector3(origin.x + (cx + 0.5f) * _chunkSize, (minY + maxY) * 0.5f + _heightRange.y * 0.5f, origin.z + (cz + 0.5f) * _chunkSize);
                    var boundsSize = new Vector3(_chunkSize + margin * 2f, (maxY - minY) + _heightRange.y + margin, _chunkSize + margin * 2f);

                    var props = new MaterialPropertyBlock();
                    props.SetBuffer(BladesId, buffer);
                    _chunks.Add(new Chunk { Buffer = buffer, Count = blades.Count, Bounds = new Bounds(center, boundsSize), Props = props });
                    TotalBlades += blades.Count;
                }
            }
            SyncGroundColors();
        }

        void Release()
        {
            foreach (var chunk in _chunks) chunk.Buffer?.Release();
            _chunks.Clear();
            TotalBlades = 0;
            if (_bladeMesh != null)
            {
                if (Application.isPlaying) Destroy(_bladeMesh); else DestroyImmediate(_bladeMesh);
                _bladeMesh = null;
            }
        }

        /// <summary>地面（Terrain のマテリアル）の草色・まだらの設定を草へコピーする。根元の色を地面と一致させるため。</summary>
        void SyncGroundColors()
        {
            Material ground = _terrain != null ? _terrain.materialTemplate : null;
            if (ground == null) return;
            foreach (var chunk in _chunks)
            {
                if (ground.HasColor(GrassColorId)) chunk.Props.SetColor(GrassColorId, ground.GetColor(GrassColorId));
                if (ground.HasColor(GrassColorDarkId)) chunk.Props.SetColor(GrassColorDarkId, ground.GetColor(GrassColorDarkId));
                if (ground.HasFloat(PatchScaleId)) chunk.Props.SetFloat(PatchScaleId, ground.GetFloat(PatchScaleId));
            }
        }

        void Update()
        {
            if (_rebuildRequested)
            {
                _rebuildRequested = false;
                Rebuild();
            }
            if (_chunks.Count == 0 || _bladeMesh == null) return;

            // プレイヤー位置と押しのけ半径をシェーダー全体へ（草シェーダーだけが読む）。
            Vector3 p = _interactor != null ? _interactor.position : new Vector3(0f, -10000f, 0f);
            Shader.SetGlobalVector(InteractorId, new Vector4(p.x, p.y, p.z, _interactor != null ? _interactRadius : 0f));

            // 編集中は地面の色をいじったらすぐ草にも反映したいので毎フレーム同期する（実行中は起動時の 1 回で十分）。
            if (!Application.isPlaying) SyncGroundColors();

            Camera cam = GetViewCamera();
            if (cam == null) return;
            Vector3 camPos = cam.transform.position;
            float maxDistSq = (_drawDistance + _chunkSize) * (_drawDistance + _chunkSize);

            foreach (var chunk in _chunks)
            {
                // 遠すぎるチャンクは描かない（シェーダー側でも手前でフェードして消している）。
                if ((chunk.Bounds.center - camPos).sqrMagnitude > maxDistSq) continue;

                var rp = new RenderParams(_material)
                {
                    worldBounds = chunk.Bounds,       // 画面外なら Unity がこのチャンクを丸ごと省く
                    matProps = chunk.Props,
                    shadowCastingMode = ShadowCastingMode.Off, // 草自身は影を落とさない（軽さ優先・トゥーン調では目立たない）
                    receiveShadows = true,
                    layer = gameObject.layer,
                };
                Graphics.RenderMeshPrimitives(rp, _bladeMesh, 0, chunk.Count);
            }
        }

        /// <summary>距離判定に使うカメラ。実行中はメインカメラ、編集中は Scene ビューのカメラ。</summary>
        static Camera GetViewCamera()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                var sceneView = UnityEditor.SceneView.lastActiveSceneView;
                if (sceneView != null && sceneView.camera != null) return sceneView.camera;
            }
#endif
            return Camera.main;
        }

        /// <summary>
        /// 草 1 本のメッシュを作る。幅 1・高さ 1 の細長い葉を縦に 4 分割し、先端を 1 点にすぼめる。
        /// 実際の幅と高さはシェーダーが草ごとのデータで掛ける。分割しているのは風で「しなる」曲線を表すため。
        /// </summary>
        static Mesh CreateBladeMesh()
        {
            const int segments = 4;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();

            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)segments;
                float halfWidth = 0.5f * (1f - t); // 先端へ向けて細く
                vertices.Add(new Vector3(-halfWidth, t, 0f));
                vertices.Add(new Vector3(halfWidth, t, 0f));
                uvs.Add(new Vector2(0f, t));
                uvs.Add(new Vector2(1f, t));
            }
            // 先端の 1 点。
            vertices.Add(new Vector3(0f, 1f, 0f));
            uvs.Add(new Vector2(0.5f, 1f));

            for (int i = 0; i < segments - 1; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                indices.AddRange(new[] { a, c, b, b, c, d });
            }
            int lastLeft = (segments - 1) * 2;
            indices.AddRange(new[] { lastLeft, vertices.Count - 1, lastLeft + 1 });

            var mesh = new Mesh { name = "GrassBlade", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

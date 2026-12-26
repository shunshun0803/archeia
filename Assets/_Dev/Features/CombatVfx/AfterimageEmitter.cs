using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 回避（ダッシュ/ブリンク）の残像（アフターイメージ）。
    /// 回避の瞬間から一定間隔でキャラの「その瞬間のポーズ」を焼き出して置いていき、光るシルエットとして消していく。
    ///
    /// 【方式：SkinnedMeshRenderer.BakeMesh】
    /// アニメで変形した体のメッシュを、その瞬間の形で普通の Mesh にコピーする Unity 標準 API。
    /// コピーしたメッシュを専用の光るシェーダー（Afterimage.shader）で描けば、動かない残像になる。
    /// 剣・盾のような変形しないメッシュ（MeshRenderer）は、メッシュをそのまま使って位置と向きだけ写す。
    ///
    /// 【プール】残像は回避のたびに数体作っては消える。毎回 GameObject や Mesh を new すると GC とメモリが荒れるので、
    /// 使い終わった残像は非表示にして取っておき、次の回避で使い回す。
    ///
    /// 【残像を置く場所】残像はキャラに付いていかず、その場に残ってほしい。
    /// そのためキャラの子ではなく、シーン直下に作る専用の親（プール）の下に置く。
    ///
    /// 【駆動】<see cref="CombatVfxDirector"/> が PlayerModel.EvadeDir の 0→非0（回避開始）で <see cref="Play"/> を呼ぶ。
    ///
    /// 将来の拡張（TODO）：スキル発動やジャスト回避で色を変える（Play に色を渡す）、残像を少しずつずらして流す等。
    /// </summary>
    public sealed class AfterimageEmitter : MonoBehaviour
    {
        [Header("元になるキャラ")]
        [Tooltip("残像にするキャラのルート（Player）。この子孫の SkinnedMeshRenderer / MeshRenderer を写す")]
        [SerializeField] Transform _source;

        [Tooltip("残像に使うマテリアル（Unlit/Afterimage）")]
        [SerializeField] Material _material;

        [Header("出し方")]
        [Tooltip("回避開始からこの秒数の間、残像を出し続ける")]
        [SerializeField] float _spawnDuration = 0.15f;

        [Tooltip("残像を置く間隔(秒)。小さいほど密に並ぶ（焼き出し回数が増えるので重くなる）")]
        [SerializeField] float _spawnInterval = 0.03f;

        [Tooltip("1体の残像が消えるまでの秒数")]
        [SerializeField] float _ghostLifetime = 0.3f;

        [Tooltip("寿命に沿った不透明度（左=出た瞬間／右=消え際）")]
        [SerializeField] AnimationCurve _alphaOverLife = new AnimationCurve(
            new Keyframe(0f, 0.8f), new Keyframe(1f, 0f));

        // シェーダーの _Alpha（残像ごとに違う値を MaterialPropertyBlock で流す）。
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>写し元の 1 パーツ（体・髪・剣など）。</summary>
        sealed class SourcePart
        {
            public Renderer Renderer;
            public SkinnedMeshRenderer Skinned; // 変形するメッシュ（BakeMesh する）
            public MeshFilter Filter;           // 変形しないメッシュ（そのまま使う）
        }

        /// <summary>残像 1 パーツぶんの描画物。</summary>
        sealed class GhostPart
        {
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh BakedMesh; // BakeMesh の書き込み先（使い回す）
        }

        /// <summary>残像 1 体（全パーツの束）。</summary>
        sealed class Ghost
        {
            public GameObject Root;
            public GhostPart[] Parts;
            public float Age;
            public Color Color; // この残像の色（出した時の指定色。回避成功は別の色で出す）
            public float Delay;  // 出てから見え始めるまでの秒（分身＝遅れて再生する残光ミラージュ用。普通の残像は 0）
            public float Life;   // 見え始めてから消えるまでの秒
            public float Strength = 1f; // 不透明度の倍率
        }

        readonly List<SourcePart> _sources = new();
        readonly List<Ghost> _active = new();
        readonly Stack<Ghost> _pool = new();
        MaterialPropertyBlock _mpb;
        Transform _poolRoot;

        // 残り発生時間と、次の残像までの時間。
        float _emitRemaining;
        float _nextSpawnIn;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();

            // 残像の置き場。キャラの子にすると一緒に動いてしまうので、シーン直下に作る。
            _poolRoot = new GameObject("AfterimagePool").transform;

            CollectSources();
        }

        void OnDestroy()
        {
            // 焼いた Mesh は自前で作ったアセットなので明示的に破棄する（残すとメモリリーク）。
            foreach (var g in _active) DestroyGhost(g);
            while (_pool.Count > 0) DestroyGhost(_pool.Pop());
            if (_poolRoot != null) Destroy(_poolRoot.gameObject);
        }

        /// <summary>写し元のパーツ一覧を作る。非表示の着せ替えパーツも含めて集め、写すときに表示中か判定する。</summary>
        void CollectSources()
        {
            _sources.Clear();
            if (_source == null)
            {
                Debug.LogWarning("[AfterimageEmitter] _source（キャラのルート）が未設定です。残像が出ません。", this);
                return;
            }

            foreach (var smr in _source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                _sources.Add(new SourcePart { Renderer = smr, Skinned = smr });
            }
            foreach (var mr in _source.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                // 剣閃など自前生成メッシュのレンダラーが子にいても拾わないよう、MeshFilter 付きの通常メッシュだけ。
                if (mf == null || mf.sharedMesh == null) continue;
                _sources.Add(new SourcePart { Renderer = mr, Filter = mf });
            }
        }

        /// <summary>残像の発生を開始する（回避開始時に Director が呼ぶ）。発生中に呼ばれたら時間を延長する。</summary>
        public void Play()
        {
            _tint = BuildTint.Apply(_material != null ? _material.GetColor(ColorId) : Color.white, _buildTint, _buildTintAmount);
            _emitRemaining = _spawnDuration;
            _nextSpawnIn = 0f; // 開始した瞬間のポーズを 1 体目にする
        }

        /// <summary>
        /// 色と長さを指定して残像を出す（回避成功の演出用：普段と違う色で、少し長く出して「決まった」を見せる）。
        /// </summary>
        public void Play(Color tint, float duration)
        {
            _tint = BuildTint.Apply(tint, _buildTint, _buildTintAmount);
            _emitRemaining = Mathf.Max(_emitRemaining, duration);
            _nextSpawnIn = 0f;
        }

        // ビルドの共鳴の色（BuildVisuals が書く）と、残像の長さの倍率（共鳴で長く濃く）。
        Color _buildTint = Color.white;
        float _buildTintAmount;

        /// <summary>ビルドの共鳴の色と寄せる割合を設定する（0 で元の色）。</summary>
        public void SetBuildTint(Color tint, float amount) { _buildTint = tint; _buildTintAmount = Mathf.Clamp01(amount); }

        // 次に出す残像の色。
        Color _tint = Color.white;

        // ---- 残光ビルド（Presenter から CombatEventHub.AfterglowCues 経由）の置き方。ポーズを焼くのは LateUpdate なので、要求を溜めておく。
        struct GhostRequest { public Color Tint; public float Delay, Life, Strength; }
        readonly List<GhostRequest> _requests = new();
        const int MaxActiveGhosts = 48; // 分身は 0.04 秒おきに焼くので、積み上がらないよう上限を設ける

        /// <summary>今のポーズで残像を 1 体その場へ置く。life 秒かけて消える（残像の刃：斬るまで立っている）。</summary>
        public void PinGhost(Color tint, float life) =>
            _requests.Add(new GhostRequest { Tint = BuildTint.Apply(tint, _buildTint, _buildTintAmount), Delay = 0f, Life = life, Strength = 1f });

        /// <summary>今のポーズを焼いて、delay 秒遅れて show 秒だけ見せる（ミラージュの分身の 1 コマ。続けて置けば遅れた動きになる）。</summary>
        public void CloneFrame(Color tint, float delay, float show) =>
            _requests.Add(new GhostRequest { Tint = tint, Delay = delay, Life = show, Strength = 0.75f });

        // アニメでボーンが動くのは Update の後。ポーズを焼くのは LateUpdate で行う（1 フレーム前の姿勢を拾わないように）。
        void LateUpdate()
        {
            float dt = Time.deltaTime;

            // 0) 溜めておいた要求（ピン留め・分身）を、今のポーズで置く。
            for (int r = 0; r < _requests.Count; r++)
            {
                if (_active.Count >= MaxActiveGhosts) break;
                SpawnGhost(_requests[r].Tint, _requests[r].Delay, _requests[r].Life, _requests[r].Strength);
            }
            _requests.Clear();

            // 1) 発生中なら、間隔ごとに新しい残像を置く。
            if (_emitRemaining > 0f)
            {
                _nextSpawnIn -= dt;
                // 低フレームレートで 1 フレームに複数回分たまっても、同じポーズを重ねるだけなので 1 体に抑える。
                if (_nextSpawnIn <= 0f)
                {
                    SpawnGhost();
                    _nextSpawnIn += Mathf.Max(0.005f, _spawnInterval);
                    if (_nextSpawnIn < 0f) _nextSpawnIn = 0f;
                }
                _emitRemaining -= dt;
            }

            // 2) 出ている残像を年取らせ、寿命に合わせて薄くし、消えたらプールへ戻す。
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var g = _active[i];
                g.Age += dt;
                float t = (g.Age - g.Delay) / Mathf.Max(0.0001f, g.Life);
                if (g.Age < g.Delay) continue; // まだ見せない（遅れて出す分身）
                if (!g.Root.activeSelf) g.Root.SetActive(true);
                if (t >= 1f)
                {
                    g.Root.SetActive(false);
                    _active.RemoveAt(i);
                    _pool.Push(g);
                    continue;
                }
                SetGhostAlpha(g, _alphaOverLife.Evaluate(t) * g.Strength);
            }
        }

        /// <summary>今のポーズで残像を 1 体置く。</summary>
        void SpawnGhost(Color? tint = null, float delay = 0f, float life = -1f, float strength = 1f)
        {
            if (_material == null || _sources.Count == 0) return;

            Ghost g = _pool.Count > 0 ? _pool.Pop() : CreateGhost();
            g.Color = tint ?? _tint;
            g.Delay = delay;
            g.Life = life > 0f ? life : _ghostLifetime;
            g.Strength = strength;
            g.Age = 0f;

            for (int i = 0; i < _sources.Count; i++)
            {
                SourcePart src = _sources[i];
                GhostPart part = g.Parts[i];

                // 着せ替えで非表示のパーツは写さない。
                bool visible = src.Renderer != null && src.Renderer.enabled && src.Renderer.gameObject.activeInHierarchy;
                part.Renderer.enabled = visible;
                if (!visible) continue;

                Transform st = src.Renderer.transform;
                Mesh mesh;
                if (src.Skinned != null)
                {
                    // その瞬間の変形後メッシュを焼く。useScale=false で焼くと、頂点は「描画の Transform の向き・スケール 1」の空間の
                    // 実寸（m）で出てくるので、残像側はスケール 1 のまま位置と回転だけ合わせればよい。
                    // 【2026-12-09】true だと描画の Transform のスケールで割った大きさになる。CombatGirls（スケール 1）では同じだったが、
                    // 灯守の体（スケール 145）では 1/145 の大きさになって残像の体が見えず、翼盾とランタンだけが残っていた
                    // （ユーザー「回避したときの残像エフェクトが弱くなった？」）。
                    src.Skinned.BakeMesh(part.BakedMesh, false);
                    mesh = part.BakedMesh;
                    part.Transform.SetPositionAndRotation(st.position, st.rotation);
                    part.Transform.localScale = Vector3.one;
                }
                else
                {
                    // 変形しないメッシュはそのまま流用し、位置・回転・スケールを写す。
                    mesh = src.Filter.sharedMesh;
                    part.Transform.SetPositionAndRotation(st.position, st.rotation);
                    part.Transform.localScale = st.lossyScale;
                }

                part.Filter.sharedMesh = mesh;
                // サブメッシュ（顔の目・口など）ごとにマテリアル枠が要るので、同じ残像マテリアルで数を合わせる。
                // 【注意】AddComponent した直後の MeshRenderer は「空(null)の枠が 1 つ」ある。枠の数だけで判定すると
                // サブメッシュ 1 つのパーツで割り当てが飛ばされ、マテリアル無し＝マゼンタ表示になる。中身も確認する。
                if (part.Renderer.sharedMaterials.Length != mesh.subMeshCount || part.Renderer.sharedMaterial != _material)
                {
                    var mats = new Material[mesh.subMeshCount];
                    for (int m = 0; m < mats.Length; m++) mats[m] = _material;
                    part.Renderer.sharedMaterials = mats;
                }
            }

            SetGhostAlpha(g, _alphaOverLife.Evaluate(0f) * strength);
            g.Root.SetActive(delay <= 0f); // 遅れて見せる分身は、時間が来るまで隠しておく
            _active.Add(g);
        }

        /// <summary>残像 1 体ぶんの GameObject 群を作る（プールが空のときだけ）。</summary>
        Ghost CreateGhost()
        {
            var root = new GameObject("Afterimage");
            root.transform.SetParent(_poolRoot, false);

            var parts = new GhostPart[_sources.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                var go = new GameObject(_sources[i].Renderer != null ? _sources[i].Renderer.name : "Part");
                go.transform.SetParent(root.transform, false);
                var mr = go.AddComponent<MeshRenderer>();
                // 光るシルエットなので影は不要。
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                parts[i] = new GhostPart
                {
                    Transform = go.transform,
                    Filter = go.AddComponent<MeshFilter>(),
                    Renderer = mr,
                    // 変形メッシュ用の焼き先。変形しないパーツでは使わないが、数を揃えて扱いを単純にする。
                    BakedMesh = _sources[i].Skinned != null ? new Mesh { name = "AfterimageBaked" } : null,
                };
            }
            return new Ghost { Root = root, Parts = parts };
        }

        /// <summary>残像 1 体の全パーツに不透明度を流す。MaterialPropertyBlock なのでマテリアル自体は汚さない。</summary>
        void SetGhostAlpha(Ghost g, float alpha)
        {
            _mpb.SetFloat(AlphaId, alpha);
            _mpb.SetColor(ColorId, g.Color);
            foreach (var part in g.Parts)
            {
                if (part.Renderer.enabled) part.Renderer.SetPropertyBlock(_mpb);
            }
        }

        static void DestroyGhost(Ghost g)
        {
            foreach (var part in g.Parts)
            {
                if (part.BakedMesh != null) Destroy(part.BakedMesh);
            }
            if (g.Root != null) Destroy(g.Root);
        }
    }
}

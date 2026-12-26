using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>地面の跡の種類（色づけだけが違う）。</summary>
    public enum GroundMarkStyle
    {
        Skill,  // 主人公の技：シアンに光るひび割れ＋うすい焦げ
        Boss,   // ボスの衝撃：濃い焦げ＋赤橙の熾火が縁とひびに残る
    }

    /// <summary>
    /// 地面の跡（ひび割れ＋焦げのデカール）と、叩きつけた所の砂煙・破片を出す。ダイブ着地・スキルの衝撃波・重い一撃・
    /// ボスの着地/叩きつけ・ラストライツの突き刺しなど「地面を叩いた」瞬間に CombatVfxDirector が呼ぶ。
    ///
    /// 【デカールの方式】Tinker/GroundDecal シェーダー（深度復元のボックス投影）＋単位キューブ。URP の DecalProjector は
    /// 組み込みシェーダーが無く Shader Graph が必要なため使っていない（シェーダー冒頭の説明参照）。
    /// 跡は <see cref="_maxMarks"/> 個のプールを古い順に使い回す＝同時に出る数に上限（12）。マテリアルは 2 枚（スタイル別）で、
    /// 1 個ずつ違う値（広がり・消え・熱）は MaterialPropertyBlock で書く。
    ///
    /// 【時間】跡の広がり・消えは実時間（unscaledDeltaTime）。ヒットストップ中も跡は一定に出る。
    /// 砂煙・破片の ParticleSystem はゲーム時間（ヒットストップで止まって「食い込む」見た目）。
    ///
    /// TODO: 地形の傾きに合わせてボックスを傾ける（今は水平。急斜面ではシェーダーが法線で貼らない）。
    /// </summary>
    public sealed class GroundMarkEmitter : MonoBehaviour
    {
        [Header("デカール")]
        [Tooltip("主人公の技の跡（シアンの光）。Tinker/GroundDecal")]
        [SerializeField] Material _skillMaterial;
        [Tooltip("ボスの衝撃の跡（赤橙の熾火）。Tinker/GroundDecal")]
        [SerializeField] Material _bossMaterial;
        [Tooltip("ひび割れテクスチャの種違い（ランダムに選ぶ）")]
        [SerializeField] Texture2D[] _crackTextures;
        [Tooltip("同時に残る跡の最大数（古い順に消して使い回す）")]
        [SerializeField, Range(1, 32)] int _maxMarks = 12;
        [Tooltip("跡が残る秒数（最後の 2 秒で消える）")]
        [SerializeField] float _lifeSeconds = 5f;

        [Header("砂煙・破片")]
        [Tooltip("砂煙の粒のマテリアル（FootDust.mat など。半透明のソフトな粒）")]
        [SerializeField] Material _dustMaterial;
        [Tooltip("破片のマテリアル（不透明。AncientMachine を暗い石色で）")]
        [SerializeField] Material _debrisMaterial;

        static readonly int RevealId = Shader.PropertyToID("_Reveal");
        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int HeatId = Shader.PropertyToID("_Heat");
        static readonly int TexId = Shader.PropertyToID("_CrackTex");
        static readonly int GlowId = Shader.PropertyToID("_GlowColor");
        static readonly int EdgeGlowId = Shader.PropertyToID("_EdgeGlowColor");

        sealed class Mark
        {
            public Transform Tf;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block = new();
            public Texture2D Tex;
            public bool Active;
            public float Born;
            public float Radius;
            public GroundMarkStyle Style;
            public Color? Glow;   // ひびの光の色（null＝マテリアルの色。ボスごとの色に染める時だけ入る）
        }

        Mark[] _marks;
        int _next;
        Mesh _cube;
        ParticleSystem _dust, _debris;
        LayerMask _groundMask;

        void Awake()
        {
            _groundMask = LayerMask.GetMask("Default", "Environment");
            _cube = BuildCube();
            _marks = new Mark[_maxMarks];
            var root = _root = new GameObject("GroundMarks").transform; // シーン直下に置く（キャラ・Anchor に付いていかない）
            for (int i = 0; i < _marks.Length; i++)
            {
                var go = new GameObject("GroundMark");
                go.transform.SetParent(root, false);
                go.SetActive(false);
                go.AddComponent<MeshFilter>().sharedMesh = _cube;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                _marks[i] = new Mark { Tf = go.transform, Renderer = r };
            }
            _dust = BuildParticles("GroundDust", _dustMaterial, false, 160);
            _debris = BuildParticles("GroundDebris", _debrisMaterial, true, 120);
        }

        Transform _root;

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }

        /// <summary>
        /// point の足元の地面に跡を出す。radius は跡の半径(m)、debris は砂煙・破片の量の倍率（0 で出さない）。
        /// 直前（0.25 秒以内）に近くへ出した跡があれば出さない（同じ衝撃に複数の合図が重なる対策）。
        /// glow：ひびの光の色（HDR）。null ならマテリアルの色（ボスは溶岩の赤橙）。
        /// 2026-12-07：水のカニや雷の騎士でも溶岩のひびが出ていたので、ボスごとの色に染められるようにした。
        /// </summary>
        public void Play(Vector3 point, float radius, GroundMarkStyle style, float debris = 1f, Color? glow = null)
        {
            if (_marks == null || radius <= 0.1f) return;
            // 巨大なデカール箱で正方形の輪郭が目立つ事故を防ぐため半径上限を 4.2m に抑える。
            radius = Mathf.Min(radius, 4.2f);
            Vector3 g = GroundPoint(point);

            float now = Time.unscaledTime;
            foreach (var m in _marks)
            {
                if (m.Active && now - m.Born < 0.25f && (m.Tf.position - g).sqrMagnitude < radius * radius * 0.5f) return;
            }

            // ボスの GroundDecal（単位キューブ投影）は斜面やカメラ角度で「赤い正方形」が露出するため、
            // ボス用デカール箱は出さず砂煙・破片のみを発生させる（衝撃波リング・爆発 VFX 側で迫力を出す）。
            if (style == GroundMarkStyle.Boss)
            {
                if (debris > 0f) EmitDust(g, radius, debris);
                return;
            }

            var mat = _skillMaterial;
            if (mat != null)
            {
                var mark = _marks[_next];
                _next = (_next + 1) % _marks.Length; // 古い順に使い回す
                mark.Active = true;
                mark.Born = now;
                mark.Radius = radius;
                mark.Style = style;
                mark.Glow = glow;
                mark.Tex = _crackTextures != null && _crackTextures.Length > 0 ? _crackTextures[Random.Range(0, _crackTextures.Length)] : null;
                mark.Renderer.sharedMaterial = mat;
                // キューブ：xz が跡の直径、y は高さ（0.7m＝地面の上下 0.35m だけ受ける。足元のキャラに塗りすぎない）。
                mark.Tf.SetPositionAndRotation(g + Vector3.up * 0.05f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                mark.Tf.localScale = new Vector3(radius * 2.2f, 0.7f, radius * 2.2f);
                mark.Tf.gameObject.SetActive(true);
                WriteBlock(mark, 0f, 1f, 1f);
            }

            if (debris > 0f) EmitDust(g, radius, debris);
        }

        void Update()
        {
            if (_marks == null) return;
            float now = Time.unscaledTime;
            foreach (var m in _marks)
            {
                if (!m.Active) continue;
                float age = now - m.Born;
                if (age >= _lifeSeconds) { m.Active = false; m.Tf.gameObject.SetActive(false); continue; }

                // 広がり：衝撃の波が外へ出るのに合わせて 0.28 秒でひびが伸びきる（easeOut）。
                float reveal = Mathf.Clamp01(age / 0.28f);
                reveal = 1f - (1f - reveal) * (1f - reveal);
                // 消え：最後の 2 秒で smoothstep。
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_lifeSeconds - 2f, _lifeSeconds, age));
                // 熱：出た直後が最大、約 2 秒で 0.25 まで冷める（光り続けない）。
                float heat = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(age / 2f));
                WriteBlock(m, reveal, fade, heat);
            }
        }

        void WriteBlock(Mark m, float reveal, float fade, float heat)
        {
            var b = m.Block;
            b.Clear();
            b.SetFloat(RevealId, reveal);
            b.SetFloat(FadeId, fade);
            b.SetFloat(HeatId, heat);
            if (m.Tex != null) b.SetTexture(TexId, m.Tex);
            if (m.Glow.HasValue)
            {
                // 焦げの縁の熾火はひびの光の約 7 割（ボスのマテリアルの 2.2 / 3.2 に合わせた比）。
                b.SetColor(GlowId, m.Glow.Value);
                b.SetColor(EdgeGlowId, m.Glow.Value * 0.69f);
            }
            m.Renderer.SetPropertyBlock(b);
        }

        /// <summary>point の真下の地面の高さへ。足元から上 2m〜下 6m を Raycast、当たらなければそのまま（地形が無いシーン）。</summary>
        Vector3 GroundPoint(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 8f, _groundMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            var t = Terrain.activeTerrain;
            if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
            return p;
        }

        // ---------------------------------------------------------------- 砂煙と破片
        void EmitDust(Vector3 g, float radius, float amount)
        {
            if (_dust != null)
            {
                var ep = new ParticleSystem.EmitParams();
                int n = Mathf.RoundToInt(Mathf.Clamp(radius * 5f, 6f, 20f) * amount);
                for (int i = 0; i < n; i++)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    ep.position = g + dir * Random.Range(0.2f, radius * 0.5f) + Vector3.up * 0.15f;
                    ep.velocity = dir * Random.Range(1.2f, 3.2f) * Mathf.Clamp(radius * 0.5f, 0.8f, 2f) + Vector3.up * Random.Range(0.3f, 1.1f);
                    ep.startSize = Random.Range(0.6f, 1.3f) * Mathf.Clamp(radius * 0.45f, 0.7f, 1.8f);
                    ep.startLifetime = Random.Range(0.7f, 1.3f);
                    ep.startColor = new Color(0.55f, 0.5f, 0.44f, Random.Range(0.25f, 0.45f));
                    ep.rotation = Random.value * 360f;
                    _dust.Emit(ep, 1);
                }
            }
            if (_debris != null)
            {
                var ep = new ParticleSystem.EmitParams();
                int n = Mathf.RoundToInt(Mathf.Clamp(radius * 3f, 4f, 12f) * amount);
                for (int i = 0; i < n; i++)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    ep.position = g + dir * Random.Range(0.1f, radius * 0.4f) + Vector3.up * 0.1f;
                    ep.velocity = dir * Random.Range(1.5f, 4.5f) + Vector3.up * Random.Range(3.5f, 7f);
                    ep.startSize = Random.Range(0.07f, 0.2f);
                    ep.startLifetime = Random.Range(0.6f, 0.95f);
                    ep.startColor = Color.white;
                    ep.rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f);
                    ep.angularVelocity3D = new Vector3(Random.Range(-500f, 500f), Random.Range(-500f, 500f), Random.Range(-500f, 500f));
                    _debris.Emit(ep, 1);
                }
            }
        }

        /// <summary>放出は Emit() で手動、ワールド空間、重力あり。破片は小さな岩（不規則な四面体）のメッシュ。</summary>
        ParticleSystem BuildParticles(string name, Material mat, bool meshDebris, int max)
        {
            if (mat == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = meshDebris ? 2.2f : -0.05f;   // 破片は重く落ち、砂煙はごくゆっくり浮く
            main.startSpeed = 0f;                                 // 速度は Emit 時に指定
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;

            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, meshDebris
                ? new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)) // 破片は最後に縮んで消える
                : new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));                   // 砂煙は広がる
            if (!meshDebris)
            {
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var vol = ps.velocityOverLifetime; vol.enabled = false;
                var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.dampen = 0.12f; lim.limit = 0.5f; // 砂煙は急に減速して漂う
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (meshDebris)
            {
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = BuildRock();
            }
            return ps;
        }

        // ---------------------------------------------------------------- 手続きメッシュ（アセットを増やさない）
        static Mesh BuildCube()
        {
            var m = new Mesh { name = "GroundDecalCube" };
            m.vertices = new[]
            {
                new Vector3(-.5f,-.5f,-.5f), new Vector3(.5f,-.5f,-.5f), new Vector3(.5f,.5f,-.5f), new Vector3(-.5f,.5f,-.5f),
                new Vector3(-.5f,-.5f,.5f),  new Vector3(.5f,-.5f,.5f),  new Vector3(.5f,.5f,.5f),  new Vector3(-.5f,.5f,.5f),
            };
            m.triangles = new[]
            {
                0,2,1, 0,3,2,  1,6,5, 1,2,6,  5,7,4, 5,6,7,  4,3,0, 4,7,3,  3,6,2, 3,7,6,  0,5,4, 0,1,5,
            };
            m.bounds = new Bounds(Vector3.zero, Vector3.one);
            return m;
        }

        /// <summary>角ばった小さな岩片（四面体を少しいびつにしたもの。面ごとの法線で割れた石らしく）。</summary>
        static Mesh BuildRock()
        {
            Vector3 a = new Vector3(0.0f, 0.6f, 0.05f), b = new Vector3(-0.5f, -0.35f, 0.3f), c = new Vector3(0.45f, -0.3f, 0.35f), d = new Vector3(0.05f, -0.25f, -0.55f);
            var v = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var idx = new System.Collections.Generic.List<int>();
            void Tri(Vector3 p, Vector3 q, Vector3 r)
            {
                int s = v.Count;
                v.Add(p); v.Add(q); v.Add(r);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0.5f, 1));
                idx.Add(s); idx.Add(s + 1); idx.Add(s + 2);
            }
            Tri(a, c, b); Tri(a, d, c); Tri(a, b, d); Tri(b, c, d);
            var m = new Mesh { name = "GroundRock" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(idx, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}

using UnityEngine;

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 地面に置かれた「灯火の言伝（ことづて）」＝ダークソウルの地面のメッセージ（シーンに置く。GameFlowConfig に登録）。
    ///
    /// 【なぜ】カニの殻・潮の引かせ方など、黙っていると気づきにくい決まりを、チュートリアルのパネルではなく
    /// 「先に来た灯守が残した言葉」として世界の中に置く。読むかどうかはプレイヤーが決める（押し付けない）。
    /// 【見た目】地面に寝かせた琥珀色の紋様（SkillFx の _Mode 3＝二重の輪＋回る図形）がゆっくり回り、脈打つ。小さな灯りで足元を照らす。
    ///   近くに来ると少し明るくなる（読める距離の合図）。読み終えても消えない（何度でも読める）。
    /// 【読む】近くで ↑ / G（GameFlowPresenter.TickMessages）。文は画面の下寄りの板に出て、離れるかもう一度押すと閉じる。
    /// </summary>
    public sealed class HintMessage : MonoBehaviour
    {
        [Tooltip("言伝の本文（改行可）")]
        [TextArea(2, 5)] [SerializeField] string _text = "";
        [Tooltip("読める距離(m)")]
        [SerializeField] float _range = 2.2f;
        [Tooltip("地面の紋様（SkillFx のマテリアル、_Mode 3）")]
        [SerializeField] Renderer _sigil;
        [SerializeField] Light _light;

        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int ModeId = Shader.PropertyToID("_Mode");

        MaterialPropertyBlock _mpb;
        float _baseLight = -1f;
        float _near;     // 0..1 近くに来たら 1 へ（実時間でなめらかに）
        bool _isNear;
        float _phase;    // 個体ごとに脈のずれ（並んでいても同時に脈打たない）
        ParticleSystem _ashSmoke;
        ParticleSystem _ashEmbers;
        Renderer _ashDisk;

        public string Text => _text;
        public float Range => _range;
        public Vector3 Position => transform.position;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string text, float range, Renderer sigil, Light light)
        {
            _text = text;
            _range = range;
            _sigil = sigil;
            _light = light;
        }

        /// <summary>プレイヤーが読める距離にいるか（GameFlowPresenter が毎フレーム知らせる＝見た目を少し明るくする）。</summary>
        public void SetNear(bool near) => _isNear = near;

        void Awake()
        {
            _phase = (transform.position.x * 0.37f + transform.position.z * 0.61f) % 6.28f;
            if (_light != null) _baseLight = _light.intensity;
            // 魔法陣の幾何学模様（Sigil）は世界観と合わないため非表示にし、「くすぶる灰の円＋細い白煙＋熾火の粒」へ置き換える。
            if (_sigil != null) _sigil.enabled = false;
            BuildAshVisual();
        }

        static Texture2D _softCircleTex;
        static Texture2D _ashDecalTex;

        static Texture2D GetSoftCircleTex()
        {
            if (_softCircleTex != null) return _softCircleTex;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 2.2f);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _softCircleTex = tex;
            return tex;
        }

        static Texture2D GetAshDecalTex()
        {
            if (_ashDecalTex != null) return _ashDecalTex;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(x * 0.09f + 3.1f, y * 0.09f + 7.4f);
                    float edge = Mathf.Clamp01(1f - (d + (n - 0.5f) * 0.28f));
                    float alpha = Mathf.SmoothStep(0f, 1f, edge) * 0.85f;
                    // 外周はくすぶる灰、中心にほんのり熾火の赤みが滲む有機的な質感。
                    float ember = Mathf.Clamp01(1f - d * 2.1f) * n;
                    Color c = Color.Lerp(new Color(0.20f, 0.19f, 0.18f, alpha), new Color(0.85f, 0.42f, 0.16f, alpha), ember * 0.75f);
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _ashDecalTex = tex;
            return tex;
        }

        static Material MakeSoftParticleMat(Texture2D tex, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        void BuildAshVisual()
        {
            Vector3 anchor = _sigil != null ? _sigil.transform.position : transform.position + Vector3.up * 0.05f;
            var softTex = GetSoftCircleTex();
            var ashTex = GetAshDecalTex();

            // 地面のくすぶる灰デカール（角ばったシリンダーではなく、有機的な縁の柔らかい透過 Quad）。
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "AshDecal";
            quad.transform.SetParent(transform, false);
            quad.transform.position = new Vector3(anchor.x, transform.position.y + 0.04f, anchor.z);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * 1.85f;
            var col = quad.GetComponent<Collider>(); if (col != null) Destroy(col);
            _ashDisk = quad.GetComponent<Renderer>();
            if (_ashDisk != null)
            {
                _ashDisk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ashDisk.receiveShadows = false;
                var decalMat = MakeSoftParticleMat(ashTex, additive: false);
                if (decalMat != null) _ashDisk.sharedMaterial = decalMat;
            }

            // 細い白煙（必ず柔らかい円形テクスチャを使い、□が出ないようにする）。
            var smokeGo = new GameObject("AshSmoke");
            smokeGo.transform.SetParent(transform, false);
            smokeGo.transform.position = new Vector3(anchor.x, transform.position.y + 0.08f, anchor.z);
            _ashSmoke = smokeGo.AddComponent<ParticleSystem>();
            var sm = _ashSmoke.main;
            sm.loop = true;
            sm.prewarm = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            sm.startColor = new Color(0.82f, 0.82f, 0.85f, 0.24f);
            sm.maxParticles = 28;
            var se = _ashSmoke.emission; se.rateOverTime = 8f;
            var ss = _ashSmoke.shape; ss.shapeType = ParticleSystemShapeType.Circle; ss.radius = 0.42f; ss.rotation = new Vector3(-90f, 0f, 0f);
            var scol = _ashSmoke.colorOverLifetime; scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;
            var ssize = _ashSmoke.sizeOverLifetime; ssize.enabled = true;
            ssize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.45f));
            var sr = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (sr != null) sr.material = Resources.Load<Material>("BuildAura/BuildAuraAlpha") ?? MakeSoftParticleMat(softTex, additive: false);
            _ashSmoke.Play();

            // わずかな琥珀の熾火の粒（柔らかい丸い光点）。
            var embGo = new GameObject("AshEmbers");
            embGo.transform.SetParent(transform, false);
            embGo.transform.position = new Vector3(anchor.x, transform.position.y + 0.1f, anchor.z);
            _ashEmbers = embGo.AddComponent<ParticleSystem>();
            var em = _ashEmbers.main;
            em.loop = true;
            em.prewarm = true;
            em.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            em.startColor = new Color(1f, 0.68f, 0.28f, 0.92f);
            em.maxParticles = 18;
            var ee = _ashEmbers.emission; ee.rateOverTime = 5f;
            var es = _ashEmbers.shape; es.shapeType = ParticleSystemShapeType.Circle; es.radius = 0.38f; es.rotation = new Vector3(-90f, 0f, 0f);
            var ecol = _ashEmbers.colorOverLifetime; ecol.enabled = true;
            var egrad = new Gradient();
            egrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            ecol.color = egrad;
            var er = embGo.GetComponent<ParticleSystemRenderer>();
            if (er != null) er.material = Resources.Load<Material>("BuildAura/BuildAuraAdd") ?? MakeSoftParticleMat(softTex, additive: true);
            _ashEmbers.Play();
        }

        void Update()
        {
            float t = Time.unscaledTime;
            _near = Mathf.MoveTowards(_near, _isNear ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (_ashEmbers != null)
            {
                var em = _ashEmbers.emission;
                em.rateOverTime = Mathf.Lerp(4f, 14f, _near);
            }
            if (_light != null && _baseLight >= 0f)
                _light.intensity = _baseLight * (0.65f + 0.65f * _near + 0.15f * Mathf.Sin(t * 1.8f + _phase));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.7f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, _range);
        }
    }
}

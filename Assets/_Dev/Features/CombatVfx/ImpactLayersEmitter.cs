using UnityEngine;
using UnityEngine.Rendering;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 「層になった衝撃演出」の共通部品（AAA 演出 第 2 弾 2026-11-15）。CombatVfxConfig と同じ GameObject に付ける。
    ///
    /// 【責務・設計意図】
    /// 打撃の迫力は「予備→衝撃→余韻」の時間差のある重なりで決まる。既存の演出（閃光の板・火花・CFXR）は 0〜0.1 秒に集中しているので、
    /// ここでは“その後ろ”に層を足す。層は 4 種類で、どれも呼び出し側が数と強さを渡すだけ（形・寿命・上限はここが持つ）。
    ///   1. 空気のゆがみの輪   Tinker/ImpactDistort（_Mode 0）を貼ったカメラ正対 Quad を広げる。0〜0.3 秒。
    ///   2. 煙のかたまり       暗いグレー＋熾火の色味のやわらかい粒。0.6〜1.0 秒かけて広がって消える。
    ///   3. 漂う熾火           上へゆっくり昇る光の粒。0.8〜1.5 秒。
    ///   4. 小さな火花         細長く飛んで落ちる（ボスの爪・ブレスの着弾用）。
    /// 主人公の一撃は <see cref="PlayHit"/> が 0 / 0.03 / 0.06 秒の時間差で 1・2・3 を重ねる（衝撃→煙→熾火の順で立ち上がる）。
    /// ボスの着地・光弾の着弾・ブレスの足元は <see cref="BossGroundImpact"/> / <see cref="BossProjectileImpact"/> 等から呼ぶ。
    ///
    /// 【予算（群れ対策）】
    ///  ・大きい層（輪・煙）は「1 振りに 1 回」を呼び出し側（Director の first 判定）が守る。ここでは輪を最大 4 枚・0.05 秒に 1 枚に制限。
    ///  ・粒は 1 フレームに <see cref="FrameParticleBudget"/> 個まで。超えた分は捨てる（群れを一度に斬っても粒が溢れない）。
    ///  ・ParticleSystem は 3 つを共有（煙 120・熾火 160・火花 120 が上限）。
    ///
    /// 【時間】輪と時間差の予約は実時間（ヒットストップ中も衝撃の屈折は走る）。粒の動きはゲーム時間
    ///  （ヒットストップ中は粒が止まって見える＝食い込んだ“止め絵”になる。HitBurstEmitter と同じ考え方）。
    ///
    /// TODO: 煙を光源の方向で明暗付けする（今は unlit の単色）。
    /// </summary>
    public sealed class ImpactLayersEmitter : MonoBehaviour
    {
        [Header("マテリアル")]
        [Tooltip("空気のゆがみ（Tinker/ImpactDistort）")]
        [SerializeField] Material _distortMaterial;
        [Tooltip("煙の粒（FootDust.mat など、アルファ合成のやわらかい粒）")]
        [SerializeField] Material _smokeMaterial;
        [Tooltip("熾火・火花の粒（SparkParticle.mat＝加算）")]
        [SerializeField] Material _emberMaterial;

        [Header("連携する演出")]
        [Tooltip("光芒（点光源の一瞬の灯りも兼ねる）。未設定なら出さない")]
        [SerializeField] HitFlashEmitter _flash;
        [Tooltip("地面の焦げ跡。未設定なら出さない")]
        [SerializeField] GroundMarkEmitter _marks;

        /// <summary>連携している地面の焦げ跡の部品（ボスの台本が未配線の時に借りる）。</summary>
        public GroundMarkEmitter Marks => _marks;

        /// <summary>1 フレームに出してよい粒の最大数（煙・熾火・火花の合計）。</summary>
        public const int FrameParticleBudget = 70;

        // ボス（赤い光に侵された番人）の色＝赤橙。プレイヤーのシアンと対になる危険の色。
        public static readonly Color BossEmber = new Color(3.0f, 0.75f, 0.18f, 1f);
        public static readonly Color BossSpark = new Color(3.4f, 1.3f, 0.35f, 1f);
        public static readonly Color BossSmoke = new Color(0.24f, 0.11f, 0.08f, 0.65f);
        // 主人公の打撃の色：機械兵に当たった金属の火花＝暖色の熾火。
        public static readonly Color HitEmber = new Color(2.6f, 1.25f, 0.4f, 1f);
        public static readonly Color HitSmoke = new Color(0.34f, 0.30f, 0.28f, 0.6f);

        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        // ---- 輪（空気のゆがみ）----
        sealed class Ring
        {
            public Transform Tf;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block = new();
            public float Age, Life, Strength, Size;
            public bool Active;
        }

        // ---- 時間差の予約 ----
        enum PendingKind { Smoke, Embers }
        struct Pending
        {
            public float At;            // 実時間の発火時刻
            public PendingKind Kind;
            public Vector3 Pos;
            public int Count;
            public float Size;
            public Color Color;
            public bool Used;
        }

        const int RingCount = 4;
        const int PendingMax = 12;
        Ring[] _rings;
        readonly Pending[] _pending = new Pending[PendingMax];
        ParticleSystem _smoke, _embers, _sparks;
        Mesh _quad;
        Transform _root;
        int _budget;
        float _lastRingTime = -1f;
        Camera _cam;

        void Awake()
        {
            _quad = BuildQuad();
            _root = new GameObject("ImpactLayers").transform; // シーン直下（キャラ・Anchor に付いていかない）
            _rings = new Ring[RingCount];
            for (int i = 0; i < RingCount; i++)
            {
                var go = new GameObject("DistortRing");
                go.transform.SetParent(_root, false);
                go.SetActive(false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.sharedMaterial = _distortMaterial;
                _rings[i] = new Ring { Tf = go.transform, Renderer = r };
            }
            _smoke = BuildParticles("ImpactSmoke", _smokeMaterial, 120, 0f, false);
            _embers = BuildParticles("ImpactEmbers", _emberMaterial, 160, -0.12f, false); // 負の重力＝ゆっくり昇る
            _sparks = BuildParticles("ImpactSparks", _emberMaterial, 120, 1.6f, true);    // 細長く飛んで落ちる
        }

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }

        // ======================================================================== 公開 API

        /// <summary>
        /// 主人公の一撃の層（振りの最初の当たりだけ呼ぶ）。fx は打撃演出の倍率（0 以下で何も出さない）。
        /// 通常＝輪（小）＋熾火 4。強攻撃・吹き飛ばし＝輪（大）→0.03 秒後に煙→0.06 秒後に熾火（多）。
        /// </summary>
        public void PlayHit(Vector3 point, Vector3 dir, bool strong, bool launch, float fx)
        {
            if (fx <= 0f) return;
            // 層 1（0 秒）：空気のゆがみ。
            float size = (launch ? 3.2f : strong ? 2.3f : 1.4f) * Mathf.Sqrt(fx);
            float strength = (launch ? 0.040f : strong ? 0.028f : 0.015f) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(fx));
            Distortion(point, size, strength);

            if (strong)
            {
                // 層 2（0.03 秒）：煙。攻撃の向きへ少し流れる位置に出す＝当たった点の奥へ押し出された感じ。
                dir.y = 0f;
                Vector3 smokePos = point + (dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.zero) * 0.25f;
                Schedule(0.03f, PendingKind.Smoke, smokePos, Mathf.RoundToInt((launch ? 8 : 5) * fx), launch ? 1.5f : 1.1f, HitSmoke);
                // 層 3（0.06 秒）：漂う熾火。
                Schedule(0.06f, PendingKind.Embers, point, Mathf.RoundToInt((launch ? 12 : 8) * fx), 1f, HitEmber);
            }
            else
            {
                Schedule(0.05f, PendingKind.Embers, point, Mathf.RoundToInt(4 * fx), 0.8f, HitEmber);
            }
        }

        /// <summary>空気のゆがみの輪を 1 枚出す。size＝見た目の直径(m)、strength＝画面 UV のずらし量（0.01〜0.03）。</summary>
        public void Distortion(Vector3 point, float size, float strength)
        {
            if (_rings == null || _distortMaterial == null) return;
            float now = Time.unscaledTime;
            if (now - _lastRingTime < 0.05f) return; // 群れで同時に何枚も出さない
            _lastRingTime = now;

            // 空きを探す。無ければ最も古い輪を奪う（同時 4 枚が上限）。
            Ring ring = null;
            float oldest = -1f;
            foreach (var r in _rings)
            {
                if (!r.Active) { ring = r; break; }
                if (r.Age > oldest) { oldest = r.Age; ring = r; }
            }
            ring.Active = true;
            ring.Age = 0f;
            ring.Life = Mathf.Lerp(0.26f, 0.42f, Mathf.Clamp01(size / 4f));
            ring.Strength = strength;
            ring.Size = size;
            ring.Tf.position = point;
            ring.Tf.localScale = new Vector3(size, size, 1f);
            Face(ring.Tf);
            ring.Tf.gameObject.SetActive(true);
            WriteRing(ring, 0f);
        }

        /// <summary>煙を count 個。size は粒の大きさの倍率、tint は色（アルファ込み）、up は上昇の速さ。</summary>
        public void Smoke(Vector3 point, int count, float size, Color tint, float up = 0.5f)
        {
            if (_smoke == null || count <= 0) return;
            count = Take(count);
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = point + Random.insideUnitSphere * 0.3f * size;
                Vector3 v = Random.insideUnitSphere * 0.9f; v.y = Mathf.Abs(v.y) * 0.5f;
                ep.velocity = v + Vector3.up * up;
                ep.startSize = Random.Range(0.8f, 1.4f) * size;
                ep.startLifetime = Random.Range(0.6f, 1.0f);                   // 0.6〜1.0 秒
                ep.startColor = new Color(tint.r, tint.g, tint.b, tint.a * Random.Range(0.6f, 1f));
                ep.rotation = Random.value * 360f;
                ep.angularVelocity = Random.Range(-40f, 40f);
                _smoke.Emit(ep, 1);
            }
        }

        /// <summary>漂う熾火を count 個（寿命 0.8〜1.5 秒、ゆっくり昇る）。color は HDR の光の色。</summary>
        public void Embers(Vector3 point, int count, Color color, float spread = 0.3f, float size = 1f)
        {
            if (_embers == null || count <= 0) return;
            count = Take(count);
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = point + Random.insideUnitSphere * spread;
                ep.velocity = Random.insideUnitSphere * 0.9f + Vector3.up * Random.Range(0.8f, 1.7f);
                ep.startSize = Random.Range(0.05f, 0.1f) * size;
                ep.startLifetime = Random.Range(0.8f, 1.5f);                  // 0.8〜1.5 秒
                ep.startColor = color;
                _embers.Emit(ep, 1);
            }
        }

        /// <summary>細長い火花を count 本。dir の向きへ円錐状に飛んで落ちる（ボスの爪・ブレスの着弾用）。</summary>
        public void Sparks(Vector3 point, Vector3 dir, int count, Color color, float speed = 6f)
        {
            if (_sparks == null || count <= 0) return;
            count = Take(count);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = point;
                ep.velocity = (dir + Random.insideUnitSphere * 0.8f + Vector3.up * 0.3f).normalized * Random.Range(0.6f, 1.3f) * speed;
                ep.startSize = Random.Range(0.035f, 0.075f);
                ep.startLifetime = Random.Range(0.2f, 0.5f);
                ep.startColor = color;
                _sparks.Emit(ep, 1);
            }
        }

        /// <summary>地面の焦げ跡を 1 つ（ブレスが地面を舐めた軌跡・光弾の着弾）。dust は砂煙・破片の倍率（0 で出さない）。</summary>
        public void Scorch(Vector3 point, float radius, float dust = 0f, GroundMarkStyle style = GroundMarkStyle.Boss)
        {
            _marks?.Play(point, radius, style, dust);
        }

        /// <summary>
        /// 地面を這う衝撃の輪（2026-12-06 ヴァルガの叩きつけ・アルケイオンの着弾。Cartoon FX の爆発の置き換え）。
        /// 煙の粒を円周に並べ、ほぼ水平に外へ飛ばす＝「地面を走る暗い衝撃波」と「低く這う土煙」を兼ねる。
        /// tint は煙の色（暗いほど明るい草原で輪の形が見える＝桜井氏の「暗い色も混ぜる」）。
        /// </summary>
        public void GroundRing(Vector3 point, float radius, Color tint, float speed = 6f)
        {
            if (_smoke == null || radius <= 0f) return;
            int n = Take(Mathf.Clamp(Mathf.RoundToInt(radius * 4f), 10, 24));
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.4f) / n * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ep.position = point + dir * radius * 0.25f + Vector3.up * 0.15f;
                // ほぼ水平（上へは 0.1〜0.4 だけ）＝舞い上がらず地面を舐めて広がる。
                ep.velocity = dir * Random.Range(0.8f, 1.2f) * speed + Vector3.up * Random.Range(0.1f, 0.4f);
                ep.startSize = Random.Range(1.1f, 1.8f) * Mathf.Clamp(radius * 0.35f, 0.8f, 2f);
                ep.startLifetime = Random.Range(0.8f, 1.3f);
                ep.startColor = new Color(tint.r, tint.g, tint.b, tint.a * Random.Range(0.7f, 1f));
                ep.rotation = Random.value * 360f;
                _smoke.Emit(ep, 1);
            }
        }

        /// <summary>
        /// 光の粒を point へ吸い込ませる（2026-12-06 アルケイオンのブレスの溜め＝「いつ来るか」を見せる）。
        /// 細長い火花の粒を半径 radius の球面から出し、life 秒でちょうど point に届く速さで飛ばす。
        /// 火花の系統は重力 1.6 倍で落ちるので、落ちる分（½·g·t²）を上向きの初速で打ち消す（v_up = g·t/2）。
        /// </summary>
        public void Converge(Vector3 point, int count, float radius, Color color, float life = 0.45f)
        {
            if (_sparks == null || count <= 0 || life <= 0.05f) return;
            count = Take(count);
            const float sparkGravity = 1.6f; // BuildParticles の火花の重力の倍率と同じ
            Vector3 lift = Vector3.up * (-Physics.gravity.y * sparkGravity * life * 0.5f);
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 from = point + Random.onUnitSphere * radius * Random.Range(0.7f, 1f);
                ep.position = from;
                ep.velocity = (point - from) / life + lift;
                ep.startSize = Random.Range(0.12f, 0.22f); // 火花より太く（細いとボスの遠いカメラでは見えなかった）
                ep.startLifetime = life;
                ep.startColor = color;
                _sparks.Emit(ep, 1);
            }
        }

        /// <summary>
        /// ボスの着地・地面を叩く技：砂煙の輪（外へ広がる煙の環）＋熾火＋地面の屈折の輪。
        /// 焦げ跡と砂煙・破片は既存の GroundMarkEmitter が出す（呼び出し側）ので、ここは「煙の環」だけを足す。
        /// </summary>
        public void BossGroundImpact(Vector3 point, float radius)
        {
            Distortion(point + Vector3.up * 0.4f, radius * 1.6f, 0.026f);
            // 煙の環：円周上から外向きへ。粒は少なめに大きく（予算を食わない）。
            int n = Mathf.Clamp(Mathf.RoundToInt(radius * 3.5f), 8, 16);
            n = Take(n);
            if (_smoke != null)
            {
                var ep = new ParticleSystem.EmitParams();
                for (int i = 0; i < n; i++)
                {
                    float a = (i + Random.value * 0.5f) / n * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    ep.position = point + dir * radius * 0.35f + Vector3.up * 0.25f;
                    ep.velocity = dir * Random.Range(2.5f, 4.5f) * Mathf.Clamp(radius * 0.4f, 0.8f, 1.8f) + Vector3.up * Random.Range(0.3f, 0.9f);
                    ep.startSize = Random.Range(1.0f, 1.8f) * Mathf.Clamp(radius * 0.4f, 0.8f, 1.6f);
                    ep.startLifetime = Random.Range(0.7f, 1.0f);
                    ep.startColor = new Color(BossSmoke.r * 1.4f, BossSmoke.g * 1.4f, BossSmoke.b * 1.4f, 0.5f);
                    ep.rotation = Random.value * 360f;
                    _smoke.Emit(ep, 1);
                }
            }
            Embers(point + Vector3.up * 0.2f, Mathf.RoundToInt(radius * 3f), BossEmber, radius * 0.5f, 1.2f);
        }

        /// <summary>ボスの光弾の着弾：焦げ跡＋煙＋火花＋輪＋光芒（光芒は一瞬の点光源を兼ねる）。</summary>
        public void BossProjectileImpact(Vector3 point, float radius)
        {
            Scorch(point, Mathf.Clamp(radius * 0.8f, 1f, 2.6f), 0.5f);
            Distortion(point + Vector3.up * 0.5f, radius * 2.2f, 0.024f);
            Smoke(point + Vector3.up * 0.3f, 7, Mathf.Clamp(radius * 0.55f, 0.8f, 1.6f), BossSmoke, 0.9f);
            Sparks(point + Vector3.up * 0.2f, Vector3.up, 16, BossSpark, 8f);
            Embers(point + Vector3.up * 0.2f, 8, BossEmber, radius * 0.4f);
            _flash?.PlayFlare(point + Vector3.up * 0.6f, new Color(3.0f, 0.8f, 0.3f, 1f), Mathf.Clamp(radius * 1.3f, 2.2f, 4f), 0.3f);
        }

        // ======================================================================== 内部

        void Schedule(float delay, PendingKind kind, Vector3 pos, int count, float size, Color color)
        {
            if (count <= 0) return;
            for (int i = 0; i < PendingMax; i++)
            {
                if (_pending[i].Used) continue;
                _pending[i] = new Pending { At = Time.unscaledTime + delay, Kind = kind, Pos = pos, Count = count, Size = size, Color = color, Used = true };
                return;
            }
            // 満杯なら捨てる（群れで予約が溢れた時の安全弁）。
        }

        /// <summary>今フレームの粒の予算から最大 want 個を引き出す（残りが無ければ 0）。</summary>
        int Take(int want)
        {
            int n = Mathf.Min(want, _budget);
            _budget -= n;
            return n;
        }

        void Update()
        {
            _budget = FrameParticleBudget;
            float now = Time.unscaledTime;

            // 時間差の予約を実行する。
            for (int i = 0; i < PendingMax; i++)
            {
                if (!_pending[i].Used || now < _pending[i].At) continue;
                var p = _pending[i];
                _pending[i].Used = false;
                if (p.Kind == PendingKind.Smoke) Smoke(p.Pos, p.Count, p.Size, p.Color);
                else Embers(p.Pos, p.Count, p.Color, 0.3f, p.Size);
            }

            if (_rings == null) return;
            float dt = Time.unscaledDeltaTime;
            foreach (var r in _rings)
            {
                if (!r.Active) continue;
                r.Age += dt;
                float n = r.Age / r.Life;
                if (n >= 1f) { r.Active = false; r.Tf.gameObject.SetActive(false); continue; }
                Face(r.Tf);
                WriteRing(r, n);
            }
        }

        void WriteRing(Ring r, float progress)
        {
            var b = r.Block;
            r.Renderer.GetPropertyBlock(b);
            b.SetFloat(ModeId, 0f);
            b.SetFloat(ProgressId, progress);
            b.SetFloat(StrengthId, r.Strength);
            b.SetFloat(AlphaId, 1f);
            r.Renderer.SetPropertyBlock(b);
        }

        void Face(Transform t)
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            Vector3 to = t.position - _cam.transform.position;
            if (to.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(to, Vector3.up);
        }

        /// <summary>
        /// 手動 Emit 用の共有 ParticleSystem。ワールド空間・放出なし。mesh 不要のビルボード（stretch=true なら速い粒が細い筋になる）。
        /// 煙は大きさが広がり（0.6→1.6 倍）アルファで消える。熾火・火花は最後に縮んで消える。
        /// </summary>
        ParticleSystem BuildParticles(string name, Material mat, int max, float gravity, bool stretch)
        {
            if (mat == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;

            bool smoke = mat == _smokeMaterial;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, smoke
                ? new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.6f))      // 煙は広がる
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            if (smoke)
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
            else
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.35f), 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (!stretch)
            {
                // 煙・熾火は急に減速してふわっと漂う。
                var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.dampen = smoke ? 0.18f : 0.08f; lim.limit = smoke ? 0.7f : 1.2f;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.05f;
                r.lengthScale = 2.2f;
            }
            return ps;
        }

        /// <summary>単位 Quad（中心原点・1×1・表を +Z 側へ向ける。Face で LookRotation(カメラ→点) にするので裏から見る形）。</summary>
        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "ImpactQuad" };
            m.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; // 両面（シェーダーも Cull Off）
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.1f));
            return m;
        }
    }
}

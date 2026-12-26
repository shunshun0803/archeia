using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 特殊ゲージの本数を「剣の光」で見せる部品（Player に付ける。PlayerView が毎フレーム本数を渡す）。
    ///
    /// 【なぜ剣を光らせるか】新しいバーを増やさず、手元（いつも見ている剣）で「強化特殊攻撃が撃てる」を知らせるため。
    ///
    /// 【案 A：刃の縁が根元から伸びる（2026-12-05 決定）】
    ///   以前は剣全体を輪郭光で包み、溜まると金色に点滅していた → 試遊で「ダサい」。
    ///   ・光るのは刃の縁の細い線だけ。溜まった本数に応じて根元から伸びる（最大の本数で切っ先まで）。
    ///   ・本数が増えた瞬間は、伸びた先までの所に明るい帯が一度だけ走る。満タンの瞬間は切っ先まで走る（＋音は別）。点滅はしない。
    ///   ・色はビルドが共鳴した系統の色（BuildVisuals が Tint を書く）。系統の小さな飾り（粒）も BuildVisuals が SetMotif で渡す。
    ///     例：氷＝雪がゆっくり落ちる、雷＝火花がパチパチ、炎＝火の粉が舞い上がる（粒の形は BuildVisuals の AuraStyle をそのまま使う）。
    ///   ・剣閃（WeaponTrail）も同じ色・強さで少し明るくなる（CombatVfxConfig.SetTrailBoost）。
    ///
    /// 【なぜ重ね合わせのメッシュか】剣の材質は UTS の Toon で、発光の設定がキーワード頼みで書き換えにくく、ほかの見た目を壊しやすい。
    ///   そこで剣のメッシュを少し大きくした複製に、縁だけ光るシェーダー（Tinker/BladeEdgeGlow）を貼って重ねる。
    /// </summary>
    public sealed class SpecialBladeGlow : MonoBehaviour
    {
        [Tooltip("光の色（暖かい白金）。ビルドの共鳴で系統の色へ差し替える（Tint プロパティ）")]
        [SerializeField] Color _tint = new Color(1f, 0.82f, 0.45f, 1f);

        [Tooltip("縁の光の材質（Tinker/BladeEdgeGlow）。空なら起動時にシェーダー名から探す")]
        [SerializeField] Material _glowMaterial;

        [Tooltip("剣閃を明るくするために参照する（空なら剣閃は変えない）")]
        [SerializeField] CombatVfxConfig _vfxConfig;

        [Tooltip("剣より少し大きくして、縁の線が剣の外側に乗るようにする倍率")]
        [SerializeField] float _overlayScale = 1.06f;

        /// <summary>光の色（HDR 倍率は内部で掛ける）。</summary>
        public Color Tint { get => _tint; set => _tint = value; }

        int _bars;
        int _capacity = 2;
        float _shown;      // なめらかに追う今の本数（0〜容量）
        float _awakening;
        float _sweep = -1f;     // 走る帯の位置（-1＝無し）
        float _sweepEnd;        // 帯が止まる位置（増えた本数の先まで）
        float _sweepStrength;
        Renderer _swordRenderer;
        Renderer _overlay;
        MaterialPropertyBlock _block;
        ParticleSystem _motes;
        float _motifRate;

        public void SetAwakening(float intensity) => _awakening = intensity;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int GrowId = Shader.PropertyToID("_Grow");
        static readonly int SweepId = Shader.PropertyToID("_Sweep");
        static readonly int SweepStrengthId = Shader.PropertyToID("_SweepStrength");
        static readonly int AxisId = Shader.PropertyToID("_Axis");
        static readonly int AxisMinId = Shader.PropertyToID("_AxisMin");
        static readonly int AxisMaxId = Shader.PropertyToID("_AxisMax");
        static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");

        /// <summary>光り方に反映する最大の本数（強化「特殊の心得」段階 2 で 3 本まで溜まる）。</summary>
        public const int MaxShownBars = 3;

        /// <summary>見せている本数（0〜2 の連続値）から光の強さ（0〜1）を出す純粋関数：1 本で 0.4、2 本で 1.0（剣閃の明るさに使う。テスト用に公開）。</summary>
        public static float Level(float shown) => Mathf.Clamp01(shown) * 0.4f + Mathf.Clamp01(shown - 1f) * 0.6f;

        /// <summary>縁の光の長さ（0〜1）：溜まった本数 ÷ 溜められる本数。2 本までなら 1 本で半分、3 本までなら 1 本で 1/3。</summary>
        public static float GrowOf(float shown, int capacity) => Mathf.Clamp01(shown / Mathf.Max(1, capacity));

        /// <summary>今の特殊ゲージの本数（0 で光らない）と、溜められる本数。</summary>
        public void SetBars(int bars, int capacity)
        {
            _capacity = Mathf.Clamp(capacity, 1, MaxShownBars);
            SetBars(bars);
        }

        public void SetBars(int bars)
        {
            int next = Mathf.Clamp(bars, 0, MaxShownBars);
            if (next > _bars) StartSweep(GrowOf(next, _capacity), next >= _capacity);
            _bars = next;
        }

        /// <summary>1 本溜まった瞬間の合図（SetBars の増加でも走るので、ここでは強めの帯だけ）。</summary>
        public void Pulse() => StartSweep(GrowOf(Mathf.Max(1, _bars), _capacity), _bars >= _capacity);

        void StartSweep(float end, bool full)
        {
            _sweep = 0f;
            _sweepEnd = end + (full ? 0.15f : 0f); // 満タンは切っ先を抜けるまで走らせる
            _sweepStrength = full ? 4.5f : 2.2f;
        }

        /// <summary>
        /// 系統の小さな飾り（粒）。BuildVisuals が共鳴した系統の AuraStyle と粒の材質を渡す（strength 0 で消す）。
        /// 粒は刃の表面から出て、溜まり具合に比例して増える。
        /// </summary>
        public void SetMotif(in TinkerTinker.Perks.AuraStyle style, Material material, float strength)
        {
            if (strength <= 0.001f || material == null)
            {
                _motifRate = 0f;
                if (_motes != null) { var e0 = _motes.emission; e0.rateOverTime = 0f; }
                return;
            }
            if (_motes == null) _motes = BuildMotes();
            if (_motes == null) return;
            var main = _motes.main;
            main.startColor = new ParticleSystem.MinMaxGradient(style.ParticleA, style.ParticleB);
            // 刃の上の飾りなので体の周りの粒より小さく・短く。
            main.startSize = new ParticleSystem.MinMaxCurve(style.Size.x * 0.6f, style.Size.y * 0.6f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Min(style.Life.x, 0.9f) * 0.5f, Mathf.Min(style.Life.y, 1.2f) * 0.6f);
            main.startSpeed = style.StartSpeed * 0.4f;
            main.gravityModifier = style.Gravity;
            var noise = _motes.noise;
            noise.enabled = style.Noise > 0.01f;
            noise.strength = style.Noise * 0.5f;
            var r = _motes.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = style.Stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            r.lengthScale = 2f;
            // 【飾りの量】粒/秒。満タンで 14 粒/秒（体の周りの極みの粒より控えめ＝剣だけがうるさくならない）。
            _motifRate = 14f * Mathf.Clamp01(strength);
        }

        ParticleSystem BuildMotes()
        {
            if (_swordRenderer == null) return null;
            var go = new GameObject("BladeMotif");
            go.transform.SetParent(_swordRenderer.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 振った軌跡に粒が残る
            main.maxParticles = 32;
            main.playOnAwake = true;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.MeshRenderer;
            shape.meshRenderer = _swordRenderer as MeshRenderer;
            var e = ps.emission;
            e.rateOverTime = 0f;
            ps.Play();
            return ps;
        }

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            Transform bone = FindDeep(transform, "add_weapon_r");
            Transform sword = bone != null ? FindDeep(bone, "Weapon_Sword") : null;
            var filter = sword != null ? sword.GetComponent<MeshFilter>() : null;
            _swordRenderer = sword != null ? sword.GetComponent<Renderer>() : null;
            if (filter == null || filter.sharedMesh == null) return;

            if (_glowMaterial == null || _glowMaterial.shader == null || _glowMaterial.shader.name != "Tinker/BladeEdgeGlow")
            {
                var shader = Shader.Find("Tinker/BladeEdgeGlow");
                if (shader != null) _glowMaterial = new Material(shader) { name = "BladeEdgeGlow (runtime)" };
            }
            if (_glowMaterial == null) return;

            // 刃の向き＝メッシュの一番長い軸。刃のある側（境界の中心がずれている側）を切っ先にする。
            var b = filter.sharedMesh.bounds;
            Vector3 axis;
            if (b.extents.x >= b.extents.y && b.extents.x >= b.extents.z) axis = Vector3.right * (b.center.x < 0f ? -1f : 1f);
            else if (b.extents.y >= b.extents.z) axis = Vector3.up * (b.center.y < 0f ? -1f : 1f);
            else axis = Vector3.forward * (b.center.z < 0f ? -1f : 1f);
            float c = Vector3.Dot(b.center, axis), ext = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)));
            _block.SetVector(AxisId, axis);
            _block.SetFloat(AxisMinId, c - ext);
            _block.SetFloat(AxisMaxId, c + ext);

            // 既にあれば使い回す（メニューの再実行・再生成で増やさない）。
            Transform existing = sword.Find("SpecialGlow");
            var go = existing != null ? existing.gameObject : new GameObject("SpecialGlow");
            go.transform.SetParent(sword, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * _overlayScale;
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = filter.sharedMesh;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _glowMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            _overlay = mr;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _shown = Mathf.MoveTowards(_shown, Mathf.Min(_bars, _capacity), 3f * dt); // 伸びる速さ：1 本ぶんを約 0.33 秒で
            // 覚醒中は灯の刃が主役。剣の縁は切っ先まで琥珀に灯したまま（点滅しない）。
            float grow = Mathf.Max(GrowOf(_shown, _capacity), _awakening > 0.01f ? 1f : 0f);
            float level = Level(_shown);
            if (_sweep >= 0f)
            {
                _sweep += dt * 2.4f; // 刃の長さを約 0.4 秒で走る
                if (_sweep > _sweepEnd) _sweep = -1f;
            }

            if (_overlay != null)
            {
                bool on = (grow > 0.001f || _sweep >= 0f) && (_swordRenderer == null || _swordRenderer.enabled);
                _overlay.enabled = on;
                if (on)
                {
                    var tint = Color.Lerp(_tint, TinkerTinker.UiKit.UiStyle.Amber, _awakening);
                    // 覚醒時の HDR 強さを抑え、剣周辺が Bloom で白飛びしてプレイヤーを見失うのを防ぐ。
                    float hdr = 2.1f + level * 0.9f + _awakening * 0.7f;
                    _block.SetColor(ColorId, new Color(tint.r * hdr, tint.g * hdr, tint.b * hdr, 1f));
                    _block.SetFloat(AlphaId, 1f);
                    _block.SetFloat(GrowId, grow);
                    _block.SetFloat(SweepId, _sweep);
                    _block.SetFloat(SweepStrengthId, _sweepStrength);
                    _block.SetFloat(RimStrengthId, 2.2f + level * 0.8f);
                    _overlay.SetPropertyBlock(_block);
                }
            }

            if (_motes != null)
            {
                var e = _motes.emission;
                e.rateOverTime = _motifRate * GrowOf(_shown, _capacity) * (_swordRenderer == null || _swordRenderer.enabled ? 1f : 0f);
            }

            // 剣閃：溜まるほど少し明るく、色も少し系統色へ寄せる（以前の強さの 7 割＝縁の光の主張を剣閃が食わない程度）。
            if (_vfxConfig != null)
                _vfxConfig.SetTrailBoost(1f + level * 0.55f + (_sweep >= 0f ? 0.3f : 0f), _tint, level * 0.35f);
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}

using R3;
using TinkerTinker.UiKit;
using UnityEngine;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;

namespace TinkerTinker.LifeFlame
{
    /// <summary>種火を固定枠で管理し、同種の粒をまとめて描く。寿命と移動は Presenter の Tick に従う。</summary>
    public sealed class EmberField : MonoBehaviour, IEmberField
    {
        struct Ember
        {
            public bool Active, Large;
            public Vector3 Ground, Position, FlightDirection;
            public float Age, Speed;
        }

        const float HoverHeight = 0.55f;
        const int BurstLimit = 48;
        const int AccentsPerEmber = 3;
        // 炎の絵と共通材質が持つ赤を抑え、薄い部分まで黄橙に寄せる。
        static readonly Color FlameSheetTint = new Color(0.60f, 1f, 0.66f);
        static readonly Color FlameFallbackTint = new Color(1f, 0.84f, 0.31f);

        readonly Ember[] _embers = new Ember[LifeFlameRules.EmberCapacity];
        readonly Subject<bool> _picked = new();
        readonly ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[LifeFlameRules.EmberCapacity * AccentsPerEmber];
        ParticleSystem _core, _flame, _ground, _beam, _accents, _burst;
        // 案 C（古代熾火＋交差ルーン輪）：各スロットに熾火コア・交差回転リング 2 本・大種火用の光の冠をプールする。
        Transform[] _orbMeshes;
        Transform[] _ringA;
        Transform[] _ringB;
        Transform[] _crownMeshes;
        Mesh _ringMesh;
        bool _usesFlameSheet;
        int _activeCount;
        int _groundMask;
        public Observable<bool> Picked => _picked;

        void Awake()
        {
            _groundMask = LayerMask.GetMask("Default", "Environment");
            var add = Resources.Load<Material>("BuildAura/BuildAuraAdd");
            var alpha = Resources.Load<Material>("BuildAura/BuildAuraAlpha");
            _core = MakeParticles("種火の芯", alpha, LifeFlameRules.EmberCapacity, ParticleSystemRenderMode.Billboard);
            var flameSheet = Resources.Load<Material>("BuildAura/FlameSheet");
            _usesFlameSheet = flameSheet != null && flameSheet.mainTexture != null;
            _flame = MakeParticles("種火の炎", _usesFlameSheet ? flameSheet : add, LifeFlameRules.EmberCapacity, ParticleSystemRenderMode.Billboard);
            if (_usesFlameSheet)
            {
                var sheet = _flame.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 16;
                sheet.numTilesY = 5;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.cycleCount = 1;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            }
            _ground = MakeParticles("種火の接地光", add, LifeFlameRules.EmberCapacity, ParticleSystemRenderMode.HorizontalBillboard);
            _beam = MakeParticles("大きな種火の光筋", add, LifeFlameRules.EmberCapacity, ParticleSystemRenderMode.Billboard);
            _accents = MakeParticles("種火の火の粉と尾", add, _particles.Length, ParticleSystemRenderMode.Billboard);
            _burst = MakeParticles("種火を拾った火花", add, BurstLimit, ParticleSystemRenderMode.Billboard);
            if (_burst != null)
            {
                var fade = _burst.colorOverLifetime;
                fade.enabled = true;
                fade.color = new Gradient
                {
                    alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
                };
            }
            BuildVisualMeshes();
        }

        void BuildVisualMeshes()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material coreMat = null, ringMat = null, crownMat = null;
            if (shader != null)
            {
                coreMat = new Material(shader);
                coreMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.65f, 1f));
                coreMat.SetColor("_Color", new Color(1f, 0.92f, 0.65f, 1f));

                ringMat = new Material(shader);
                ringMat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.30f, 1f));
                ringMat.SetColor("_Color", new Color(1f, 0.78f, 0.30f, 1f));

                crownMat = new Material(shader);
                crownMat.SetColor("_BaseColor", new Color(1f, 0.94f, 0.62f, 1f));
                crownMat.SetColor("_Color", new Color(1f, 0.94f, 0.62f, 1f));
            }
            _ringMesh = BuildTorusMesh(0.52f, 0.040f, 32, 8);

            int cap = LifeFlameRules.EmberCapacity;
            _orbMeshes = new Transform[cap];
            _ringA = new Transform[cap];
            _ringB = new Transform[cap];
            _crownMeshes = new Transform[cap];
            for (int i = 0; i < cap; i++)
            {
                // ルートを等倍（1.0）に保ち、子に小さな熾火コアと大きく見やすい交差ルーン輪をぶら下げる。
                var root = new GameObject($"EmberRelic_{i}");
                root.transform.SetParent(transform, false);

                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "EmberCore";
                core.transform.SetParent(root.transform, false);
                core.transform.localScale = Vector3.one * 0.26f;
                var col = core.GetComponent<Collider>(); if (col != null) Destroy(col);
                var r = core.GetComponent<Renderer>();
                if (r != null) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; if (coreMat != null) r.sharedMaterial = coreMat; }

                // 交差回転する黄金ルーン輪 2 本（直径約 1.04m / 大種火は約 1.85m で戦場でも一目で分かる）
                _ringA[i] = MakeRingChild(root.transform, "RingA", ringMat, 1.0f);
                _ringB[i] = MakeRingChild(root.transform, "RingB", ringMat, 1.18f);
                // 大種火専用の頭上リング（光の冠）
                var crown = MakeRingChild(root.transform, "HaloCrown", crownMat, 0.95f);
                crown.localPosition = new Vector3(0f, 0.88f, 0f);
                crown.localRotation = Quaternion.identity;
                crown.gameObject.SetActive(false);
                _crownMeshes[i] = crown;

                root.SetActive(false);
                _orbMeshes[i] = root.transform;
            }
        }

        Transform MakeRingChild(Transform parent, string name, Material mat, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _ringMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (mat != null) mr.sharedMaterial = mat;
            return go.transform;
        }

        static Mesh BuildTorusMesh(float majorR, float minorR, int segs, int sides)
        {
            var mesh = new Mesh { name = "EmberRelicRing" };
            int vCount = (segs + 1) * (sides + 1);
            var verts = new Vector3[vCount];
            var tris = new int[segs * sides * 6];
            int vi = 0;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs * Mathf.PI * 2f;
                float cu = Mathf.Cos(u), su = Mathf.Sin(u);
                for (int j = 0; j <= sides; j++)
                {
                    float v = j / (float)sides * Mathf.PI * 2f;
                    float r = majorR + minorR * Mathf.Cos(v);
                    verts[vi++] = new Vector3(r * cu, minorR * Mathf.Sin(v), r * su);
                }
            }
            int ti = 0;
            int stride = sides + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = d;
                }
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Drop(Vector3 position, bool large)
        {
            int index = FindSlot(large);
            if (index < 0) return;
            if (Physics.Raycast(position + Vector3.up * 2f, Vector3.down, out var hit, 16f, _groundMask, QueryTriggerInteraction.Ignore))
                position = hit.point;
            if (!_embers[index].Active) _activeCount++;
            _embers[index] = new Ember
            {
                Active = true, Large = large, Ground = position, Position = position + Vector3.up * HoverHeight
            };
        }

        int FindSlot(bool large)
        {
            // 満杯の時は古い小種火から入れ替え、大種火の取りこぼしを抑える。
            int oldestSmall = -1, oldestLarge = -1;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref var e = ref _embers[i];
                if (!e.Active) return i;
                if (e.Large)
                {
                    if (oldestLarge < 0 || e.Age > _embers[oldestLarge].Age) oldestLarge = i;
                }
                else if (oldestSmall < 0 || e.Age > _embers[oldestSmall].Age) oldestSmall = i;
            }
            return oldestSmall >= 0 ? oldestSmall : large ? oldestLarge : -1;
        }

        /// <summary>吸い寄せる距離の倍率（祝福「火寄せ」）。距離を倍率で割って判定する＝半径が倍率だけ広がる。</summary>
        public float MagnetScale { get; set; } = 1f;

        public void Tick(Vector3 playerPosition, float dt)
        {
            if (_activeCount == 0 || dt <= 0f) return;
            Vector3 target = playerPosition + Vector3.up * HoverHeight;
            uint pickedSlots = 0, largeSlots = 0;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref var e = ref _embers[i];
                if (!e.Active) continue;
                float previousAge = e.Age;
                e.Age += dt;
                if (EmberLogic.IsExpired(e.Age))
                {
                    e.Active = false;
                    _activeCount--;
                    continue;
                }
                if (previousAge < LifeFlameRules.EmberBounceSeconds)
                {
                    e.Position = e.Ground + Vector3.up * (HoverHeight + EmberLogic.BounceHeight(e.Age));
                    if (e.Age >= LifeFlameRules.EmberBounceSeconds) Burst(e.Ground + Vector3.up * 0.09f, false);
                }
                Vector3 to = target - e.Position;
                float distance = to.magnitude;
                // 一度飛び始めた種火は、プレイヤーが半径の外へ出ても追いかける。
                if (e.Speed <= 0f && !EmberLogic.CanAttract(e.Age, distance / Mathf.Max(0.01f, MagnetScale))) continue;
                float flyDt = Mathf.Min(dt, e.Age - LifeFlameRules.EmberBounceSeconds);
                float travel = EmberLogic.Advance(e.Speed, flyDt, out e.Speed);
                if (EmberLogic.CanPickUp(e.Age, distance - travel))
                {
                    e.Active = false;
                    _activeCount--;
                    pickedSlots |= 1u << i;
                    if (e.Large) largeSlots |= 1u << i;
                }
                else
                {
                    e.FlightDirection = to / distance;
                    e.Position += e.FlightDirection * travel;
                }
            }

            Draw();
            if (pickedSlots == 0) return;
            Burst(target, true);
            // 通知先が Clear や Drop を呼んでも、処理済みの枠を読み直さない。
            for (int i = 0; i < _embers.Length; i++)
            {
                uint bit = 1u << i;
                if ((pickedSlots & bit) != 0) _picked.OnNext((largeSlots & bit) != 0);
            }
        }

        void Draw()
        {
            DrawLayer(_core, 0);
            DrawLayer(_flame, 1);
            DrawLayer(_ground, 2);
            // 案 C（古代熾火＋交差ルーン輪）のシルエットが棒パーティクルで隠れないよう _beam は出さない。
            if (_beam != null) _beam.Clear();
            DrawAccents();
            SyncVisualMeshes();
        }

        void SyncVisualMeshes()
        {
            if (_orbMeshes == null) return;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref var e = ref _embers[i];
                var orb = _orbMeshes[i];
                if (!e.Active)
                {
                    if (orb != null && orb.gameObject.activeSelf) orb.gameObject.SetActive(false);
                    continue;
                }
                float scale = e.Large ? LifeFlameRules.LargeEmberSizeScale : 1f;
                float pulse = 1f + 0.10f * Mathf.Sin(e.Age * 8f + i);
                float blink = EmberLogic.BlinkOpacity(e.Age);
                if (orb != null)
                {
                    if (!orb.gameObject.activeSelf) orb.gameObject.SetActive(true);
                    float bob = e.Speed <= 0f ? Mathf.Sin(e.Age * 3.4f + i) * 0.08f : 0f;
                    orb.position = e.Position + Vector3.up * (0.28f + bob);
                    orb.localScale = Vector3.one * (scale * pulse * Mathf.Max(0.25f, blink));

                    // 2 本の黄金ルーン輪を斜めに交差回転させる（ジャイロ風の聖遺物シルエット）。
                    float deg = e.Age * 135f + i * 47f;
                    if (_ringA[i] != null) _ringA[i].localRotation = Quaternion.Euler(52f, deg, 24f);
                    if (_ringB[i] != null) _ringB[i].localRotation = Quaternion.Euler(-48f, -deg * 0.85f, -32f);
                    if (_crownMeshes[i] != null)
                    {
                        bool showCrown = e.Large && e.Speed <= 0f;
                        if (_crownMeshes[i].gameObject.activeSelf != showCrown) _crownMeshes[i].gameObject.SetActive(showCrown);
                        if (showCrown) _crownMeshes[i].localRotation = Quaternion.Euler(0f, deg * 0.5f, 0f);
                    }
                }
            }
        }

        void DrawLayer(ParticleSystem system, int layer)
        {
            if (system == null) return;
            int count = 0;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref var e = ref _embers[i];
                if (!e.Active || (layer == 2 && e.Speed > 0f) || (layer == 3 && e.Speed > 0f)) continue;
                float scale = e.Large ? LifeFlameRules.LargeEmberSizeScale : 1f;
                float opacity = EmberLogic.BlinkOpacity(e.Age);
                float sway = Mathf.Sin(e.Age * 13f + i);
                Vector3 position = e.Position;
                Vector3 size = new Vector3(0.36f, 0.44f, 1f) * scale;
                Color color = UiStyle.AmberCore;
                float particleAge = 0f;
                switch (layer)
                {
                    case 1:
                        // ルーン輪を覆い隠さないよう炎はコア周りの小さな揺らめきに抑える。
                        position += new Vector3(sway * 0.02f, 0.28f, 0f) * scale;
                        size = new Vector3(0.38f, 0.48f + sway * 0.04f, 1f) * scale;
                        color = _usesFlameSheet ? FlameSheetTint : FlameFallbackTint;
                        opacity *= 0.65f;
                        particleAge = Mathf.Repeat(e.Age * 1.25f + i * 0.19f, 1f);
                        break;
                    case 2:
                        position = e.Ground + Vector3.up * 0.06f;
                        size = Vector3.one * (1.45f * scale);
                        color = UiStyle.Amber;
                        opacity *= 0.52f;
                        break;
                    case 3:
                        // 小種火にも細い光柱を立てて群れ越しでも見つけやすくし、大種火は太く高い光柱で目立たせる。
                        float beamH = e.Large ? 4.6f : 2.3f;
                        float beamW = e.Large ? 0.28f : 0.14f;
                        position = e.Ground + Vector3.up * (beamH * 0.5f);
                        size = new Vector3(beamW, beamH, 1f);
                        color = e.Large ? UiStyle.AmberCore : UiStyle.Amber;
                        opacity *= e.Large ? 0.78f : 0.52f;
                        break;
                }
                color.a = opacity;
                _particles[count++] = new ParticleSystem.Particle
                {
                    position = position, startSize3D = size, startColor = color,
                    startLifetime = 1f, remainingLifetime = 1f - particleAge, randomSeed = (uint)i + 1u
                };
            }
            system.SetParticles(_particles, count);
        }

        void DrawAccents()
        {
            if (_accents == null) return;
            int count = 0;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref var e = ref _embers[i];
                if (!e.Active) continue;
                bool flying = e.Speed > 0f;
                if (!flying && !e.Large) continue;
                float opacity = EmberLogic.BlinkOpacity(e.Age);
                for (int j = 0; j < AccentsPerEmber; j++)
                {
                    float t = Mathf.Repeat(e.Age * 0.85f + j / (float)AccentsPerEmber, 1f);
                    Vector3 offset = flying
                        ? -e.FlightDirection * (e.Speed / LifeFlameRules.EmberMaxSpeed) * (0.15f + j * 0.17f)
                        : new Vector3(Mathf.Sin(t * 6f + i) * 0.10f, 0.2f + t * 1.25f, 0f);
                    Color color = j == 0 ? UiStyle.AmberCore : UiStyle.Amber;
                    color.a = opacity * (flying ? 0.60f - j * 0.15f : (1f - t) * 0.85f);
                    float size = flying ? 0.17f - j * 0.04f : 0.07f + 0.03f * (1f - t);
                    _particles[count++] = new ParticleSystem.Particle
                    {
                        position = e.Position + offset, startSize3D = Vector3.one * size, startColor = color,
                        startLifetime = 1f, remainingLifetime = 1f, randomSeed = (uint)count
                    };
                }
            }
            _accents.SetParticles(_particles, count);
        }

        void Burst(Vector3 position, bool pickup)
        {
            if (_burst == null) return;
            int available = Mathf.Min(pickup ? 9 : 4, BurstLimit - _burst.particleCount);
            for (int i = 0; i < available; i++)
            {
                float angle = i * (pickup ? 2.4f : Mathf.PI * 0.5f);
                float speed = pickup ? 1.45f + (i % 3) * 0.65f : 0.8f;
                _burst.Emit(new ParticleSystem.EmitParams
                {
                    position = position, velocity = new Vector3(Mathf.Cos(angle), 0.38f + (i % 3) * 0.28f, Mathf.Sin(angle)) * speed,
                    startSize3D = Vector3.one * (pickup ? 0.15f - (i % 3) * 0.025f : 0.10f),
                    startColor = i % 3 == 0 ? UiStyle.AmberCore : UiStyle.Amber,
                    startLifetime = pickup ? 0.26f : 0.17f
                }, 1);
            }
        }

        ParticleSystem MakeParticles(string label, Material material, int capacity, ParticleSystemRenderMode mode)
        {
            if (material == null) return null;
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSize3D = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            return system;
        }

        public void Clear()
        {
            System.Array.Clear(_embers, 0, _embers.Length);
            _activeCount = 0;
            _core?.Clear();
            _flame?.Clear();
            _ground?.Clear();
            _beam?.Clear();
            _accents?.Clear();
            _burst?.Clear();
        }

        void OnDestroy() => _picked.Dispose();
    }
}

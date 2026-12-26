using System;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using TinkerTinker.Tide;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 戦場に「生きている空気」を作る動的環境演出監督（VContainer EntryPoint）。
    ///
    /// 【役割】
    ///   1. プレイヤーの周囲 26m に、章ごとの常時パーティクル（火の粉・灰・砂塵・瘴気・雨粒・胞子）を追従させる。
    ///   2. 第 6 章（溶岩の火山炉）では、周囲の溶岩面から数秒おきに溶岩の間欠泉を噴き上げる。
    ///   3. 無双モードでは、開始時は「緋の澱」で赤く澱んだ霧にし、エリア制圧が進むにつれて灰と夜明けの色へ晴らしていく。
    /// </summary>
    public sealed class AmbientAtmosphereDirector : IStartable, ITickable, IDisposable
    {
        readonly IPlayerView _player;
        readonly StageConfig _stage;
        readonly TideModel _tide;
        readonly EncounterModel _encounter;

        AmbientAtmosphereSpec _spec;
        GameObject _root;
        ParticleSystem _ambientPs;
        ParticleSystem _ashPs;
        ParticleSystem _geyserPs;
        float _geyserTimer = 1.8f;
        readonly System.Random _rng = new();

        // 赤い澱み→晴れ演出用の元 Fog 退避
        bool _fogTouched;
        bool _origFog;
        Color _origFogColor;
        float _origFogDensity;
        FogMode _origFogMode;
        float _clearBlend;
        AreaDregsField _areaDregs; // エリアごとの赤い霧・赤い光（制圧で晴れる。2026-12-12）

        static readonly Color DregsFogColor = new Color(0.36f, 0.11f, 0.13f, 1f); // 緋の澱（暗紅）
        static readonly Color PureFogColor = new Color(0.70f, 0.62f, 0.56f, 1f);  // 祓われた後＝灰と夜明けの色（12-12：蒼白には戻さない。WorldBible 1 節）

        public AmbientAtmosphereDirector(IPlayerView player, StageConfig stage = null, TideModel tide = null, EncounterModel encounter = null)
        {
            _player = player;
            _stage = stage;
            _tide = tide;
            _encounter = encounter;
        }

        public void Start()
        {
            string region = _stage != null && _stage.Stage != null ? _stage.Stage.RegionId : "";
            _spec = AmbientAtmosphereProfile.ForRegion(region);
            BuildSystems();
            if (_encounter != null && _encounter.MusouRun)
            {
                _fogTouched = true;
                _origFog = RenderSettings.fog;
                _origFogColor = RenderSettings.fogColor;
                _origFogDensity = RenderSettings.fogDensity;
                _origFogMode = RenderSettings.fogMode;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                _clearBlend = 0f;
                ApplyDregsFog(0f);
            }
        }

        void ApplyDregsFog(float clear01)
        {
            RenderSettings.fogColor = Color.Lerp(DregsFogColor, PureFogColor, clear01);
            RenderSettings.fogDensity = Mathf.Lerp(0.0115f, 0.0042f, clear01);
        }

        void BuildSystems()
        {
            _root = new GameObject($"AmbientAtmosphere_{_spec.Label}");
            _ambientPs = CreateAmbientSystem(_root.transform, _spec);

            // 第 6 章は明るい火の粉に加えて、暗い燃えかす（灰）＋溶岩間欠泉システムも用意する。
            if (_spec.EnableLavaGeysers)
            {
                _ashPs = CreateAshSystem(_root.transform);
                _geyserPs = CreateLavaGeyserSystem(_root.transform);
            }
        }

        static Material CreateParticleMaterial(Color tint, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", tint);
            mat.SetColor("_Color", tint);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f); // 2=Additive, 0=Alpha
            // 2026-12-06 不具合「画面に白い四角が浮く」：_Surface/_Blend の値を書くだけでは、URP の材質の描き方（混ぜ方・深度・描く順番・
            // キーワード）は切り替わらない（エディタの材質の画面が裏でやっている処理）。さらにテクスチャが無いと粒は四角のまま。
            // → 柔らかい丸のテクスチャを入れ、透明の描き方を自分で設定する。
            var dot = SoftDot();
            mat.SetTexture("_BaseMap", dot);
            mat.mainTexture = dot;
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        static Texture2D _softDot;

        /// <summary>真ん中が濃く、縁へなめらかに消える白い丸（粒の形）。1 枚作って使い回す。</summary>
        static Texture2D SoftDot()
        {
            if (_softDot != null) return _softDot;
            const int size = 64;
            _softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "AmbientSoftDot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a); // なめらかに
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            _softDot.SetPixels32(px);
            _softDot.Apply(false, true);
            return _softDot;
        }

        static ParticleSystem CreateAmbientSystem(Transform parent, AmbientAtmosphereSpec spec)
        {
            var go = new GameObject("AmbientParticles");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(spec.UpwardSpeed < -2f ? 1.4f : 3.2f, spec.UpwardSpeed < -2f ? 2.2f : 5.4f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(spec.MinSize, spec.MaxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(spec.PrimaryColor, spec.SecondaryColor);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 240;

            var emission = ps.emission;
            emission.rateOverTime = spec.EmissionRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, spec.UpwardSpeed < -2f ? 4f : 14f, 32f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(spec.WindVelocity.x * 0.7f, spec.WindVelocity.x * 1.3f);
            vel.y = new ParticleSystem.MinMaxCurve(spec.UpwardSpeed * 0.75f, spec.UpwardSpeed * 1.25f);
            vel.z = new ParticleSystem.MinMaxCurve(spec.WindVelocity.z * 0.7f, spec.WindVelocity.z * 1.3f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = spec.UpwardSpeed < -2f ? 0.25f : 0.85f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.35f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                var mat = CreateParticleMaterial(Color.white, spec.AdditiveBlend);
                if (mat != null) rend.material = mat;
                if (spec.UpwardSpeed < -2f)
                {
                    rend.renderMode = ParticleSystemRenderMode.Stretch;
                    rend.lengthScale = 3.2f;
                }
            }
            ps.Play();
            return ps;
        }

        static ParticleSystem CreateAshSystem(Transform parent)
        {
            var go = new GameObject("VolcanoAsh");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.0f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new Color(0.18f, 0.14f, 0.12f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 22f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 14f, 30f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.65f;
            noise.frequency = 0.35f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                var mat = CreateParticleMaterial(Color.white, additive: false);
                if (mat != null) rend.material = mat;
            }
            ps.Play();
            return ps;
        }

        static ParticleSystem CreateLavaGeyserSystem(Transform parent)
        {
            var go = new GameObject("LavaGeyserBurst");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 19f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.88f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.34f, 0.08f, 0.95f), new Color(1f, 0.78f, 0.22f, 0.95f));
            main.gravityModifier = 1.65f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 180;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 1.1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.32f, 0.08f), 0.55f), new GradientColorKey(new Color(0.45f, 0.08f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                var mat = CreateParticleMaterial(Color.white, additive: true);
                if (mat != null) rend.material = mat;
            }
            return ps;
        }

        public void Tick()
        {
            if (_root == null || _player == null) return;
            Vector3 p = _player.CharacterPosition;
            float yOffset = _spec.UpwardSpeed < -2f ? 14f : 5.5f;
            if (_ambientPs != null) _ambientPs.transform.position = p + Vector3.up * yOffset;
            if (_ashPs != null) _ashPs.transform.position = p + Vector3.up * 6f;

            // 第 6 章の溶岩間欠泉：プレイヤー周囲 16〜42m の溶岩面から 2.2〜4.2 秒おきに噴き上げる（演出専用・安全圏）。
            // 王を葬って夜明けが始まったら止める（炉の火は消えた。エンディングで、冷えた溶岩からまだ噴いていた）。
            bool furnaceOut = _stage != null && _stage.Sky != null && _stage.Sky.IsDawning;
            if (_geyserPs != null && !furnaceOut && _tide != null && _tide.IsInitialized)
            {
                _geyserTimer -= Time.deltaTime;
                if (_geyserTimer <= 0f)
                {
                    _geyserTimer = 2.2f + (float)_rng.NextDouble() * 2.0f;
                    TryTriggerLavaGeyser(p);
                }
            }
            // エリアごとの緋の澱：最初の Tick で作る（章のレイアウトの差し替えが Start で済んでから）。
            if (_encounter != null && _encounter.MusouRun)
            {
                if (_areaDregs == null && _stage != null)
                    _areaDregs = new AreaDregsField(_encounter, _stage.DregsFogMaterial, _stage.DregsGlowMaterial);
                _areaDregs?.Tick(Time.unscaledDeltaTime);
            }
            // 無双モード：エリア制圧が進むほど赤い澱みの霧が蒼白へ滑らかに晴れていく。
            // 聖骸を葬った後の夜明け（SkyAtmosphere.BeginDawn）が始まったら、霧の色は夜明けに任せる（ここで上書きしない）。
            bool dawning = _stage != null && _stage.Sky != null && (_stage.Sky.IsDawning || _stage.Sky.HasMovieOverride); // ムービーの空の間も霧を書かない
            if (_fogTouched && _encounter != null && !dawning)
            {
                float cleared = _encounter.MusouArea.Cleared + (_encounter.BossUnlocked.CurrentValue ? 1f : 0f);
                float target = Mathf.Clamp01(cleared / (_encounter.MusouArea.AreaCount + 1f));
                _clearBlend = Mathf.MoveTowards(_clearBlend, target, Time.deltaTime * 0.35f);
                ApplyDregsFog(_clearBlend);
            }
        }

        void TryTriggerLavaGeyser(Vector3 playerPos)
        {
            // 最大 8 回サンプルして、プレイヤーから 16〜42m 離れた「溶岩が出ている場所（DepthAt > 0.35m）」を探す。
            for (int tries = 0; tries < 8; tries++)
            {
                float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float dist = 16f + (float)_rng.NextDouble() * 26f;
                float x = playerPos.x + Mathf.Cos(angle) * dist;
                float z = playerPos.z + Mathf.Sin(angle) * dist;
                float groundY = Terrain.activeTerrain != null
                    ? Terrain.activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + Terrain.activeTerrain.transform.position.y
                    : _tide.SeaLevel - 2f;
                float depth = _tide.DepthAt(new Vector3(x, groundY, z), groundY);
                if (depth <= 0.35f) continue;

                _geyserPs.transform.position = new Vector3(x, groundY + depth + 0.15f, z);
                _geyserPs.Emit(26 + _rng.Next(14));
                return;
            }
        }

        public void Dispose()
        {
            if (_fogTouched)
            {
                RenderSettings.fog = _origFog;
                RenderSettings.fogColor = _origFogColor;
                RenderSettings.fogDensity = _origFogDensity;
                RenderSettings.fogMode = _origFogMode;
            }
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _areaDregs?.Dispose();
        }
    }
}

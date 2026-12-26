using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// エリアごとの「緋の澱」：まだ制圧していないエリアに赤い霧・赤い光・漂う赤い粒を置き、制圧したら赤が引いて澄む（2026-12-12）。
    ///
    /// 【狙い】画面全体の霧の色（AmbientAtmosphereDirector の制圧数に応じた変化）だけでは「この場所が晴れた」が分からない
    ///   （ユーザー「エリアに赤い光、赤い霧を足して、制圧したエリアは赤くなくなる」）。遠くからでも「あそこはまだ赤い」が見え、
    ///   自分が斬って取り戻した所から赤が消える＝世界観（緋の澱を祓う）を遊びの手応えにする。
    /// 【範囲】エリア 1〜N と使徒の広場（MusouChapterLayout の広場 0〜BossArea）。聖骸の広場はボス部屋の霧があるので置かない。
    ///   エリアは Cleared > i で、使徒の広場は使徒の撃破（BossUnlocked）で晴れる。
    /// 【作り】広場ごとに GameObject 1 つ：赤い点光源 1・地面を這う霧の粒（半透明・大きな板）1・漂う赤い粒（加算）1。
    ///   晴れる時は 3 秒かけて光と霧の濃さを 0 へ、粒の放出を止める。最後に暖かい光を一瞬ふくらませる（夜明けの色。蒼白にはしない）。
    /// 純粋 C#（AmbientAtmosphereDirector が持つ）。材質は StageConfig から（無ければ作らない）。
    /// </summary>
    public sealed class AreaDregsField
    {
        // 【見た目の数値】
        const float ZoneRadius = 20f;          // m。霧を撒く半径（広場は半径 25〜30m。隣の広場と重ならないよう少し狭く）
        const float LightRange = 34f;          // m
        const float LightIntensity = 40f;      // 赤い光の強さ（URP の点光源は距離の 2 乗で弱まる。7 では地面に色が乗らなかった）
        const float ClearSeconds = 3f;         // 赤が引くまでの秒
        const float ClearGlowPeak = 5f;        // 晴れた瞬間の暖かい光の山
        static readonly Color DregsLight = new Color(1f, 0.16f, 0.1f);
        static readonly Color DregsFog = new Color(0.6f, 0.06f, 0.08f, 0.45f); // 0.22 では薄くて見えなかった（12-12 撮影）
        static readonly Color DregsMote = new Color(3.2f, 0.35f, 0.25f, 1f); // HDR（加算）
        static readonly Color ClearGlow = new Color(1f, 0.82f, 0.6f);        // 夜明けの暖かい白

        sealed class Zone
        {
            public GameObject Root;
            public Light Light;
            public ParticleSystem Fog, Motes;
            public Material FogMat;
            public Color FogBase;          // 材質の元の色（晴れる時はこのアルファを下げる）
            public int FogColorId;
            public bool Cleared;
            public float ClearT = -1f;
        }

        readonly List<Zone> _zones = new();
        readonly MusouAreaProgress _area;
        readonly EncounterModel _encounter;
        GameObject _root;

        public AreaDregsField(EncounterModel encounter, Material fogMaterial, Material glowMaterial)
        {
            _encounter = encounter;
            _area = encounter.MusouArea;
            if (fogMaterial == null || glowMaterial == null) return;
            var layout = _area.Layout;
            _root = new GameObject("AreaDregs");
            int last = Mathf.Min(layout.BossArea, layout.PlazaCount - 1);
            for (int i = 0; i <= last; i++)
            {
                var (x, z) = layout.PlazaAt(i);
                _zones.Add(Build(i, new Vector3(x, GroundY(x, z), z), fogMaterial, glowMaterial));
            }
        }

        /// <summary>広場の地面の高さ：真上から下へ光線を落とす（地形でもメッシュの床でも拾える）。当たらなければ 0。</summary>
        static float GroundY(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x, 400f, z), Vector3.down, out var hit, 800f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return 0f;
        }

        Zone Build(int index, Vector3 ground, Material fogMat, Material glowMat)
        {
            var zone = new Zone { Root = new GameObject($"Dregs_{index}") };
            zone.Root.transform.SetParent(_root.transform, false);
            zone.Root.transform.position = ground;

            // 赤い光：地面から 6m 上。影なし（軽く）。
            var lightGo = new GameObject("DregsLight");
            lightGo.transform.SetParent(zone.Root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 6f;
            zone.Light = lightGo.AddComponent<Light>();
            zone.Light.type = LightType.Point;
            zone.Light.color = DregsLight;
            zone.Light.range = LightRange;
            zone.Light.intensity = LightIntensity;
            zone.Light.shadows = LightShadows.None;

            // 地を這う霧：大きな半透明の板を、広場の円の中にゆっくり湧かせる。材質はゾーンごとに複製（晴れる時に濃さを下げる）。
            zone.FogMat = new Material(fogMat) { name = fogMat.name + " (Dregs)" };
            zone.FogColorId = Shader.PropertyToID(zone.FogMat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");
            zone.FogBase = zone.FogMat.HasProperty(zone.FogColorId) ? zone.FogMat.GetColor(zone.FogColorId) : Color.white;
            zone.Fog = MakePs(zone.Root.transform, "DregsFog", zone.FogMat, 110, 13f, 9f,
                new Vector2(6f, 11f), new Vector2(0.15f, 0.5f), DregsFog, 0.4f, 1.5f);
            // 漂う赤い粒：小さな加算の点が、ゆっくり昇る（緋の澱が地から滲み出す）。
            zone.Motes = MakePs(zone.Root.transform, "DregsMotes", glowMat, 140, 16f, 5f,
                new Vector2(0.05f, 0.13f), new Vector2(0.3f, 0.9f), DregsMote, 0.2f, 4f);
            return zone;
        }

        static ParticleSystem MakePs(Transform parent, string name, Material mat, int max, float rate, float life,
                                     Vector2 size, Vector2 rise, Color color, float minY, float maxY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * minY;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true; // 入った時にはもう霧が溜まっている
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = 0f;
            main.startColor = color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = ZoneRadius;
            shape.rotation = new Vector3(90f, 0f, 0f); // 円を地面に寝かせる
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(rise.x * (maxY / 4f), rise.y * (maxY / 4f));
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        bool IsCleared(int index) =>
            index < _area.AreaCount ? _area.Cleared > index : _encounter.BossUnlocked.CurrentValue;

        public void Tick(float dt)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (!z.Cleared && IsCleared(i))
                {
                    z.Cleared = true;
                    z.ClearT = 0f;
                    z.Fog.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    z.Motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                if (z.ClearT < 0f) continue;
                z.ClearT += dt;
                float k = Mathf.Clamp01(z.ClearT / ClearSeconds);
                // 赤い光は消えながら暖かい色へ移り、途中で一度ふくらんでから消える（祓われて朝の光が差したように）。
                float swell = Mathf.Sin(k * Mathf.PI);
                z.Light.color = Color.Lerp(DregsLight, ClearGlow, Mathf.SmoothStep(0f, 1f, k * 2f));
                z.Light.intensity = Mathf.Lerp(LightIntensity, 0f, k) + swell * ClearGlowPeak;
                // 残っている霧の板も一緒に透かす（材質の色のアルファを下げる）。
                var fc = z.FogBase;
                fc.a *= 1f - k;
                z.FogMat.SetColor(z.FogColorId, fc);
                if (k >= 1f)
                {
                    z.ClearT = -1f;
                    z.Light.enabled = false;
                    z.Root.SetActive(false);
                }
            }
        }

        public void Dispose()
        {
            foreach (var z in _zones) if (z.FogMat != null) Object.Destroy(z.FogMat);
            if (_root != null) Object.Destroy(_root);
        }
    }
}

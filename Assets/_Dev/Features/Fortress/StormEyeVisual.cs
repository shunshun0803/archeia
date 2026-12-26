using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 嵐の目の見た目（第 5 章）：目の真上にゆっくり回る暗い渦雲（上空の大きな層＋少し低い小さな層）。遠くからでも「あの下が危ない」と読める。
    /// 位置は FortressPresenter が毎フレーム <see cref="SetEye"/> で渡す（地面の水平位置）。雲は粒の軌道運動（orbital）で渦を巻く。
    /// 稲光に合わせて雲の中が青白く光る（<see cref="Flash"/>＝材質の _Flash）。
    /// </summary>
    public sealed class StormEyeVisual : MonoBehaviour
    {
        [SerializeField] Material _material;
        Transform _high, _low;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        float _flash;

        public void Init(Material material)
        {
            _material = material;
            _high = Layer("HighSwirl", 80f, 46f, 70f, 110f, 0.16f, 3f, 0.55f);
            _low = Layer("LowSwirl", 52f, 20f, 30f, 50f, -0.3f, 2f, 0.5f);
        }

        Transform Layer(string name, float height, float radius, float sizeMin, float sizeMax, float orbit, float rate, float alpha)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // 目と一緒に動く
            main.maxParticles = 90;
            main.startLifetime = 38f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // 頂点カラーの R を雲の模様の種に使う（粒ごとに違う模様）。
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0f, 1f, 1f, alpha), new Color(1f, 1f, 1f, alpha));
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            sh.radiusThickness = 0.55f;
            sh.rotation = new Vector3(90f, 0f, 0f); // 水平な円
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = 0f; vel.y = 0f; vel.z = 0f;
            vel.orbitalY = orbit; // 渦：中心の鉛直軸まわりに回る(rad/s)
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = _material;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            ps.Play();
            ps.Simulate(20f, true, false); // 最初から雲がある状態で始める
            ps.Play();
            return go.transform;
        }

        /// <summary>目の位置（水平）。雲の高さは層ごとに決まっている。</summary>
        public void SetEye(Vector2 eyeXz) => transform.position = new Vector3(eyeXz.x, 0f, eyeXz.y);

        /// <summary>稲光の強さ 0..1（雲の中が光る）。</summary>
        public void Flash(float value)
        {
            _flash = Mathf.Clamp01(value);
            if (_material != null) _material.SetFloat(FlashId, _flash);
        }

        public float CurrentFlash => _flash;
    }
}

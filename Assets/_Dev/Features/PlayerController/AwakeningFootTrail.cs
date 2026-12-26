using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 覚醒中、浮いて滑るプレイヤーの足元に残る光の粒（2026-12-05「足元の粒もやっといて」）。
    /// 【狙い】浮いて滑る移動は脚が動かないので、速さが見えにくい。通った跡に粒を置くと「滑っている」ことと速さが目で分かる。
    /// 【色】周りを回る 9 本の刃と同じ色（共鳴前は系統ごとの 9 色がまざり、共鳴後は 1 色にそろう）＝刃と足元が同じ光でつながって見える。
    /// 【作り】ParticleSystem を 1 つだけ（世界座標）。自動の放出は切り、Tick で「進んだ距離に比例した数」を Emit で手置きする
    ///   （速く動くほど跡が濃く、止まっている時は浮遊のきらめき程度）。粒はその場でゆっくり沈みながら消える＝跡として残る。
    /// 材質は祝福のオーラと同じ加算の材質（Resources/BuildAura/BuildAuraAdd）を共有する（新しい材質を作らない）。
    /// </summary>
    public sealed class AwakeningFootTrail : MonoBehaviour
    {
        // 数値（試遊で調整する。Docs/Notes/MusouCh1.md の数値表と合わせる）
        const float PerMeter = 12f;       // 進んだ 1m あたりの粒の数（走る速さ ~8m/s で 100 粒/秒くらい）
        const float IdlePerSecond = 5f;   // 止まって浮いている時の粒（/秒）。足元が光っていると分かる程度
        const float Life = 0.9f;          // 粒の寿命(秒)：短い＝跡が長く伸びすぎず、群れの中で見失わない
        const float SizeMin = 0.07f, SizeMax = 0.16f;
        const float Spread = 0.22f;       // 足元からのばらつき(m)：両足の幅くらい
        const float Sink = 0.35f;         // 沈む速さ(m/s)：浮いた足から地面へ落ちていく光
        const float Brightness = 3f;      // HDR の強さ（ブルームで少しにじむ）

        ParticleSystem _ps;
        Color[] _colors;
        Color _fallback = new Color(1f, 0.75f, 0.35f);
        Vector3 _lastPos;
        bool _hasLast;
        float _carry; // 端数の粒（小数を次のフレームへ持ち越す）

        public void SetColors(Color[] colors, Color fallback)
        {
            _fallback = fallback;
            if (colors == null || colors.Length == 0) { _colors = null; return; }
            if (_colors == null || _colors.Length != colors.Length) _colors = new Color[colors.Length];
            System.Array.Copy(colors, _colors, colors.Length);
        }

        /// <summary>
        /// 毎フレーム呼ぶ。feet＝足元の位置（世界）、strength＝浮きの具合 0..1（降りる途中は薄く、0 なら出さない）。
        /// </summary>
        public void Tick(Vector3 feet, float strength)
        {
            if (strength <= 0.01f) { _hasLast = false; _carry = 0f; return; }
            if (_ps == null && !Build()) return;
            float dt = Time.deltaTime;
            float moved = _hasLast ? Vector3.Distance(new Vector3(feet.x, 0f, feet.z), new Vector3(_lastPos.x, 0f, _lastPos.z)) : 0f;
            if (moved > 3f) moved = 0f; // ワープ・復活で飛んだ時は線を引かない
            _lastPos = feet; _hasLast = true;
            _carry += (moved * PerMeter + IdlePerSecond * dt) * strength;
            int n = (int)_carry;
            _carry -= n;
            for (int i = 0; i < n; i++)
            {
                // 進んだ線の上に散らす（1 フレームで数 m 動いても点がかたまらないように、前の位置との間へ）。
                Vector2 r = Random.insideUnitCircle * Spread;
                Color c = _colors != null ? _colors[Random.Range(0, _colors.Length)] : _fallback;
                var ep = new ParticleSystem.EmitParams
                {
                    position = feet + new Vector3(r.x, Random.Range(-0.05f, 0.1f), r.y),
                    velocity = new Vector3(0f, -Sink * Random.Range(0.6f, 1.2f), 0f),
                    startSize = Random.Range(SizeMin, SizeMax),
                    startColor = new Color(c.r * Brightness, c.g * Brightness, c.b * Brightness, 1f),
                    startLifetime = Life * Random.Range(0.7f, 1.1f),
                };
                _ps.Emit(ep, 1);
            }
        }

        bool Build()
        {
            var mat = Resources.Load<Material>("BuildAura/BuildAuraAdd");
            if (mat == null) return false;
            var ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // AddComponent 直後は再生中なので止めてから設定する
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 置いた所に残る＝跡になる
            main.startSpeed = 0f;
            var em = ps.emission; em.enabled = false;  // 自動では出さない（Tick で手置き）
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f)); // 小さくなりながら消える
            var rend = GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = mat;
            ps.Play();
            _ps = ps;
            return true;
        }
    }
}

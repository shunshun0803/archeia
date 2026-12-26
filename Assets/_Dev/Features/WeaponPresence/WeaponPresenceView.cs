using System.Collections.Generic;
using Shun0.Foundations;
using TinkerTinker.LockOn;
using UnityEngine;

namespace TinkerTinker.WeaponPresence
{
    /// <summary>
    /// 武器の出し入れの見た目（原神風）。プレイヤー（Animator の付いた GameObject）に付ける。
    ///
    /// 設計の意図：
    /// - 武器の「骨」（add_weapon_r／add_weapon_l）は消さず、下の描画（MeshRenderer・SkinnedMeshRenderer）だけを止める。
    ///   PlayerWeaponGrip の手への追従・剣の当たり判定（剣の子の _bladeBase/_bladeTip）・盾の当たりはそのまま動き続けるので、
    ///   出した瞬間に正しい位置にある（＝攻撃の 1 フレーム目から見える）。
    /// - 他の部品が自分で切り替える描画（必殺の刃の光 SpecialBladeGlow の重ね描きなど）を勝手に点けないよう、
    ///   「しまう時に自分が消したものだけ」を覚えて、出す時にそれだけを戻す。
    /// - 光と火の粉は実時間（unscaled）で動かす。ヒットストップ（timeScale 0.05）の最中に出しても光が止まらないように。
    /// - しまう時は武器を少し縮めながら火の粉を散らし、【消える長さ】の後に描画を止めて大きさを戻す。
    /// </summary>
    public sealed class WeaponPresenceView : ReactiveView, IWeaponPresenceView
    {
        static readonly int ArmedParam = Animator.StringToHash("Armed");

        [Tooltip("プレイヤーの Animator（Armed を流す先）。空なら同じ GameObject から探す")]
        [SerializeField] Animator _animator;

        [Tooltip("武器の骨（剣＝add_weapon_r、盾＝add_weapon_l）。下の描画をまとめて出し入れする")]
        [SerializeField] Transform[] _weaponRoots = new Transform[0];

        [Tooltip("火の粉の材質（Assets/_Dev/ShaderLab/Materials/SparkParticle.mat。加算の丸い光の粒）")]
        [SerializeField] Material _sparkMaterial;

        [Tooltip("出す・しまう時の色（琥珀＝熾火。WorldBible：赤とシアンは使わない）")]
        [SerializeField] Color _emberColor = new Color(1f, 0.62f, 0.22f);

        [Tooltip("出す時の光の強さ（点光源の最大値）")]
        [SerializeField] float _drawLightIntensity = 6f;

        [Tooltip("狙える敵の当たりの層（LockOnView と同じ Hurtbox）")]
        [SerializeField] LayerMask _enemyMask;

        WeaponPresenceSettings _settings = WeaponPresenceSettings.Default;
        readonly List<Renderer> _hiddenByMe = new();
        readonly Collider[] _overlap = new Collider[32];
        ParticleSystem[] _sparks = new ParticleSystem[0];
        Light _drawLight;
        float _drawTimer = -1f;    // 出す光の経過（負＝出していない）
        float _sheatheTimer = -1f; // しまう演出の経過（負＝しまっていない）
        bool _armed = true;        // 置いた時は武器が見えている（Prefab のまま）。Presenter が最初に SetArmed(false) を呼ぶ

        /// <summary>Presenter が数値表（演出の長さ）を渡す。</summary>
        public void Configure(in WeaponPresenceSettings settings) => _settings = settings;

        void Awake()
        {
            if (_animator == null) _animator = GetComponent<Animator>();
            if (_enemyMask.value == 0) _enemyMask = LayerMask.GetMask("Hurtbox");
            _sparks = new ParticleSystem[_weaponRoots.Length];
            for (int i = 0; i < _weaponRoots.Length; i++)
                if (_weaponRoots[i] != null) _sparks[i] = CreateSparks(_weaponRoots[i]);
            if (_weaponRoots.Length > 0 && _weaponRoots[0] != null) _drawLight = CreateLight(_weaponRoots[0]);
        }

        public void SetArmed(bool armed)
        {
            if (armed == _armed) return;
            _armed = armed;
            if (armed)
            {
                // 出す：しまう演出の途中でも打ち切って、すぐ元の大きさで見せる（攻撃の 1 フレーム目に間に合わせる）。
                _sheatheTimer = -1f;
                ResetScale();
                foreach (var r in _hiddenByMe) if (r != null) r.enabled = true;
                _hiddenByMe.Clear();
                _drawTimer = 0f;
                // 手元で光が弾ける：粒を外へ飛ばす（速め・短命）。
                // 2026-12-09 ユーザー「火の粉が小さすぎる」→ 粒を 2〜3 倍・寿命を約 2 倍に（最初は 0.02〜0.05m・0.2〜0.3 秒で撮影でほぼ見えなかった）。
                foreach (var ps in _sparks) if (ps != null) Burst(ps, 36, 1.6f, 3.6f, 0.35f, 0.6f, 0.06f, 0.14f);
            }
            else
            {
                // しまう：火の粉を散らしながら縮み、【消える長さ】の後に描画を止める。
                _drawTimer = -1f;
                if (_drawLight != null) _drawLight.enabled = false;
                _sheatheTimer = 0f;
                foreach (var ps in _sparks) if (ps != null) Burst(ps, 50, 0.4f, 1.4f, 0.6f, 1.0f, 0.05f, 0.11f);
            }
        }

        public void SetLocomotionArmed(float weight)
        {
            if (_animator != null) _animator.SetFloat(ArmedParam, weight);
        }

        public bool IsEnemyNear(float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, _overlap, _enemyMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var target = _overlap[i].GetComponentInParent<LockOnTarget>();
                if (target == null || target.transform.IsChildOf(transform)) continue; // 自分の当たりは除く
                if (target.IsTargetable) return true; // 倒れた敵（狙えない）は数えない
            }
            return false;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            // 出す光：最初に強く、【出す光の長さ】で消える（二乗で落とすと「弾けた」感じになる）。
            if (_drawTimer >= 0f && _drawLight != null)
            {
                _drawTimer += dt;
                float k = 1f - Mathf.Clamp01(_drawTimer / Mathf.Max(0.01f, _settings.DrawFxSeconds));
                _drawLight.enabled = k > 0f;
                _drawLight.intensity = _drawLightIntensity * k * k;
                if (k <= 0f) _drawTimer = -1f;
            }

            // しまう演出：大きさを 1 → 0.6 へ縮め、終わったら描画を止めて大きさを戻す。
            if (_sheatheTimer >= 0f)
            {
                _sheatheTimer += dt;
                float t = Mathf.Clamp01(_sheatheTimer / Mathf.Max(0.01f, _settings.SheatheFxSeconds));
                float s = Mathf.Lerp(1f, 0.6f, t * t);
                foreach (var root in _weaponRoots) if (root != null) root.localScale = Vector3.one * s;
                if (t >= 1f)
                {
                    _sheatheTimer = -1f;
                    HideRenderers();
                    ResetScale();
                }
            }
        }

        void HideRenderers()
        {
            foreach (var root in _weaponRoots)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue; // 火の粉・剣閃などは触らない
                    if (!r.enabled) continue; // 他の部品が消しているものは覚えない（出す時に勝手に点けない）
                    r.enabled = false;
                    _hiddenByMe.Add(r);
                }
            }
        }

        void ResetScale()
        {
            foreach (var root in _weaponRoots) if (root != null) root.localScale = Vector3.one;
        }

        static void Burst(ParticleSystem ps, int count, float minSpeed, float maxSpeed, float minLife, float maxLife, float minSize, float maxSize)
        {
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            ps.Emit(count);
        }

        ParticleSystem CreateSparks(Transform parent)
        {
            var go = new GameObject("WeaponPresenceSparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.useUnscaledTime = true; // ヒットストップ中でも止まらない
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(_emberColor, new Color(1f, 0.85f, 0.55f));
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 手が動いても粒はその場に残る＝軌跡が見える
            main.gravityModifier = -0.15f; // 火の粉は少し昇る
            main.maxParticles = 160;
            var emission = ps.emission;
            emission.rateOverTime = 0f; // Emit で出すだけ
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f; // 剣の柄〜盾の大きさのあたりから湧く
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            // 寿命の終わりへ向けて縮める（ふっと消える。急に消えると粒が「切れた」ように見える）。
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _sparkMaterial;
            // 速く飛ぶ粒ほど細長い光の筋に（SparkParticle は Stretched Billboard 前提の丸い粒）。弾ける勢いが見える。
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;
            r.enabled = _sparkMaterial != null;
            return ps;
        }

        Light CreateLight(Transform parent)
        {
            var go = new GameObject("WeaponPresenceLight");
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = _emberColor;
            l.range = 2.5f;
            l.intensity = 0f;
            l.shadows = LightShadows.None; // 影は描かない（一瞬の光に影の負荷は見合わない）
            l.enabled = false;
            return l;
        }
    }
}

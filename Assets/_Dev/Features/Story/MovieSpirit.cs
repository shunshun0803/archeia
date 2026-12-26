using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Story
{
    /// <summary>
    /// ムービーの「光の人影」（灯火の声＝初代の巫女）。主人公のモデルを複製し、見た目だけの役者にした物（組み立ては
    /// OpeningMovieBuilder / EndingMovieBuilder の BuildSpiritActor。竜の役者と同じ作り方：頭脳・当たり判定なし、Animator は実時間）。
    ///
    /// 【見た目】全身のマテリアルを Tinker/SpiritGlow（輪郭が光る琥珀の光）に替えてある。脚本 v2：
    ///   「形は光の輪郭だけ」（O6）、「微笑んで、火の粉になってほどける」（E4）。
    /// 【動き】Appear で seconds 秒かけて光が濃くなり、Dissolve で灰と火の粉（AshFx）になって昇りながら消える。
    ///   どちらも実時間（ムービーは時間を止めないが、念のためスローの影響を受けない）。
    /// 【なぜ同じモデルか】巫女も灯守の長＝同じ装いの灯守だった、という設定と合い、新しいモデルを作らずに済む。
    ///   光の輪郭だけなので、顔や服で主人公と見分ける必要はない（並んだ時は、光っている方が巫女）。
    /// </summary>
    public sealed class MovieSpirit : MonoBehaviour
    {
        [SerializeField] Renderer[] _renderers = System.Array.Empty<Renderer>();
        [SerializeField] Animator _animator;
        [SerializeField] AshFx _ash;

        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        MaterialPropertyBlock _mpb;
        float _alpha;          // 今の光の濃さ 0..1
        float _from, _to, _t, _seconds = -1f;
        bool _dissolving;
        float _emitClock;
        Transform[] _bones = System.Array.Empty<Transform>();

        public void Configure(Renderer[] renderers, Animator animator, AshFx ash)
        {
            _renderers = renderers;
            _animator = animator;
            _ash = ash;
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            // 灰の出どころ：人型の主な骨（無ければ自分の位置）。
            if (_animator != null && _animator.isHuman)
            {
                var list = new System.Collections.Generic.List<Transform>();
                foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Spine, HumanBodyBones.Hips,
                                          HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
                                          HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                {
                    var t = _animator.GetBoneTransform(b);
                    if (t != null) list.Add(t);
                }
                _bones = list.ToArray();
            }
            SetAlpha(0f);
        }

        /// <summary>胸の位置（熾火の光の玉を抱かせる所）。</summary>
        public Vector3 Chest
        {
            get
            {
                var c = _animator != null && _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Chest) : null;
                return c != null ? c.position + transform.forward * 0.18f : transform.position + Vector3.up * 1.25f + transform.forward * 0.18f;
            }
        }

        /// <summary>pos に、target の方を向いて立たせ、seconds 秒で光が濃くなる。</summary>
        public void Appear(Vector3 pos, Vector3 lookAt, float seconds)
        {
            Vector3 d = lookAt - pos;
            d.y = 0f;
            transform.SetPositionAndRotation(pos, d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : transform.rotation);
            gameObject.SetActive(true);
            if (_animator != null) { _animator.updateMode = AnimatorUpdateMode.UnscaledTime; _animator.Rebind(); _animator.Update(0f); }
            _dissolving = false;
            Fade(_alpha, 1f, seconds);
        }

        /// <summary>seconds 秒で灰と火の粉になってほどける（光が薄れていく間、骨の周りから火の粉が昇る）。</summary>
        public void Dissolve(float seconds)
        {
            if (!gameObject.activeSelf) return;
            _dissolving = true;
            _emitClock = 0f;
            Fade(_alpha, 0f, seconds);
            // 始めにまとまった火の粉（ほどけ始めの合図）。
            if (_ash != null) _ash.Burst(_bones, transform.position + Vector3.up, 40, rise: 1.6f, spread: 0.3f);
        }

        /// <summary>すぐ隠す（ムービーの終わり・飛ばした時）。</summary>
        public void Hide()
        {
            _seconds = -1f;
            _dissolving = false;
            SetAlpha(0f);
            gameObject.SetActive(false);
        }

        void Fade(float from, float to, float seconds)
        {
            _from = from;
            _to = to;
            _t = 0f;
            _seconds = Mathf.Max(0.05f, seconds);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_seconds > 0f)
            {
                _t += dt;
                float k = Mathf.Clamp01(_t / _seconds);
                SetAlpha(Mathf.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, k)));
                if (k >= 1f)
                {
                    _seconds = -1f;
                    if (_dissolving) { _dissolving = false; gameObject.SetActive(false); }
                }
            }
            // ほどけている間：0.12 秒ごとに、残っている光の濃さに比例した量の火の粉を骨の周りから昇らせる。
            if (_dissolving && _ash != null)
            {
                _emitClock += dt;
                if (_emitClock >= 0.12f)
                {
                    _emitClock = 0f;
                    int n = Mathf.RoundToInt(Mathf.Lerp(3f, 14f, _alpha));
                    _ash.Burst(_bones, transform.position + Vector3.up, n, rise: 1.4f, spread: 0.25f);
                }
            }
        }

        void SetAlpha(float a)
        {
            _alpha = a;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(AlphaId, a);
                r.SetPropertyBlock(_mpb);
                r.enabled = a > 0.001f;
            }
        }
    }
}

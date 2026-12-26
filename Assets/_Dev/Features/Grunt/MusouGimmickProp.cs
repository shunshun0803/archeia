using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 第 2〜6 章の戦場に置く「斬って発動する戦闘ギミック」の小道具（爆薬樽・火種灯籠・共振鐘・誘雷針・マグマ間欠泉）。
    ///
    /// 【なぜ IBreakableProp を実装するか】
    ///   ICrowdTarget を継承するため、通常斬り・薙ぎ払い・スキル・覚醒の刃のどれで斬っても
    ///   気持ちよくヒット演出付きで反応しつつ、周囲の敵チェック（祝福画面の自動開閉・命火の燃えない距離）を邪魔しない。
    /// </summary>
    public sealed class MusouGimmickProp : MonoBehaviour, IBreakableProp
    {
        [SerializeField] MusouGimmickKind _kind = MusouGimmickKind.HarborBarrel;
        [SerializeField] Transform _body;
        [SerializeField] Renderer _glowRenderer;
        [SerializeField] Light _light;
        [SerializeField] float _phaseOffset;
        [ColorUsage(true, true)]
        [SerializeField] Color _readyColor = new Color(2.4f, 0.7f, 0.25f, 1f);
        [ColorUsage(true, true)]
        [SerializeField] Color _warningColor = new Color(3.2f, 0.25f, 0.2f, 1f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        MaterialPropertyBlock _mpb;
        Collider[] _colliders;
        bool _ready = true;
        bool _pendingTrigger;
        float _baseLightIntensity = 2f;

        public MusouGimmickKind Kind => _kind;
        public Vector3 Position => transform.position;
        public float PhaseOffset => _phaseOffset;

        public void Configure(MusouGimmickKind kind, Transform body, Renderer glowRenderer, Light light, Color readyColor, Color warningColor, float phaseOffset = 0f)
        {
            _kind = kind;
            _body = body;
            _glowRenderer = glowRenderer;
            _light = light;
            _readyColor = readyColor;
            _warningColor = warningColor;
            _phaseOffset = phaseOffset;
        }

        void Awake()
        {
            foreach (var hb in GetComponentsInChildren<Hurtbox>(true)) hb.Bind(this);
            _colliders = GetComponentsInChildren<Collider>(true);
            if (_light != null) _baseLightIntensity = _light.intensity;
            ApplyVisual(ready: true, warning: false, pulse01: 0.5f);
        }

        public bool ReceiveHit(in HitInfo hit)
        {
            if (!_ready) return false;
            _ready = false;
            _pendingTrigger = true;
            SetCollidersEnabled(false);
            return true;
        }

        /// <summary>斬られて発動待ちになった瞬間を 1 回だけ消費する（MusouGimmickPresenter が毎フレーム呼ぶ）。</summary>
        public bool ConsumeTriggered()
        {
            if (!_pendingTrigger) return false;
            _pendingTrigger = false;
            return true;
        }

        /// <summary>クールダウン完了で再び斬れる状態へ戻す。</summary>
        public void SetReady(bool ready)
        {
            _ready = ready;
            SetCollidersEnabled(ready);
        }

        public void ApplyVisual(bool ready, bool warning, float pulse01)
        {
            if (_body != null)
            {
                // 爆薬樽はクールダウン中に沈んで再設置を分かりやすく見せる。
                if (_kind == MusouGimmickKind.HarborBarrel)
                    _body.localScale = ready ? Vector3.one : Vector3.one * 0.25f;
                else if (warning)
                    _body.localScale = Vector3.one * (1f + 0.14f * pulse01);
                else
                    _body.localScale = Vector3.one;
            }
            if (_glowRenderer != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                Color c = warning ? Color.Lerp(_readyColor, _warningColor, 0.5f + 0.5f * pulse01)
                        : ready ? _readyColor * (0.85f + 0.25f * pulse01)
                        : new Color(0.22f, 0.22f, 0.24f, 1f);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(ColorId, c);
                _mpb.SetColor(EmissionColorId, c);
                _glowRenderer.SetPropertyBlock(_mpb);
            }
            if (_light != null)
            {
                _light.enabled = ready || warning;
                _light.color = warning ? _warningColor : _readyColor;
                _light.intensity = warning ? _baseLightIntensity * (1.4f + 0.6f * pulse01) : _baseLightIntensity;
            }
        }

        void SetCollidersEnabled(bool on)
        {
            if (_colliders == null) return;
            foreach (var c in _colliders)
                if (c != null) c.enabled = on;
        }
    }
}

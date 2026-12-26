using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 霧の門 1 枚（Quad＋Unlit/FogWall のマテリアル＋見えない壁の BoxCollider）。
    ///
    /// ・開いている（戦闘前）: 霧は薄め（_openIntensity）で、壁は無効＝通り抜けられる。
    /// ・閉じている（戦闘中）: 霧を濃く（_sealedIntensity）して、壁を有効＝出られない。
    /// ・晴れる（撃破後）   : 霧を 0 へフェードさせて、壁も無効。以後は霧の無い門になる。
    /// 霧の濃さは MaterialPropertyBlock の _Intensity で、毎フレーム目標へなめらかに近づける。
    /// </summary>
    public sealed class FogGate : MonoBehaviour
    {
        [SerializeField] Renderer _renderer;
        [SerializeField] Collider _blocker;

        [SerializeField] float _openIntensity = 0.85f;
        [SerializeField] float _sealedIntensity = 1f;
        [Tooltip("霧の濃さが目標へ近づく速さ（1 秒あたり）")]
        [SerializeField] float _fadeSpeed = 1.2f;

        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        MaterialPropertyBlock _mpb;
        float _current;
        float _target;
        bool _cleared; // 一度晴れたら戻さない
        bool _sealed;  // 戦闘中で閉じている
        bool _locked;  // 雑魚の撃破数が足りず、まだ通れない

        void Awake()
        {
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            if (_blocker == null) _blocker = GetComponent<Collider>();
            _current = _target = _openIntensity;
            if (_blocker != null) _blocker.enabled = false;
            Apply();
        }

        /// <summary>閉じる（true）/ 晴らす（false）。</summary>
        public void SetSealed(bool sealedIn)
        {
            _sealed = sealedIn;
            if (!sealedIn) _cleared = true; // 撃破で晴れる
            else _cleared = false;
            Refresh();
        }

        /// <summary>
        /// 施錠（true）/ 解錠（false）。雑魚の撃破数が規定に届くまでは、濃い障壁で通れない。
        /// 解錠すると薄い障壁に戻り、通り抜けられる（中に入ると戦闘が始まり、今度は閉じ込められる）。
        /// </summary>
        public void SetLocked(bool locked)
        {
            _locked = locked;
            Refresh();
        }

        /// <summary>戦闘前の状態へ戻す（プレイヤーが倒れてボス戦をやり直す時）。施錠の状態はそのまま。</summary>
        public void ResetOpen()
        {
            _sealed = false;
            _cleared = false;
            Refresh();
        }

        void Refresh()
        {
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            if (_blocker == null) _blocker = GetComponent<Collider>();
            bool closed = _sealed || _locked;
            _target = _cleared && !closed ? 0f : (closed ? _sealedIntensity : _openIntensity);
            if (_blocker != null) _blocker.enabled = closed;
            if (_renderer != null && _target > 0f) _renderer.enabled = true;
            if (_cleared && !closed)
            {
                _current = 0f;
                if (_renderer != null) _renderer.enabled = false;
            }
        }

        void Update()
        {
            if (Mathf.Approximately(_current, _target)) return;
            _current = Mathf.MoveTowards(_current, _target, _fadeSpeed * Time.deltaTime);
            Apply();
            // 晴れきったら描画を止める（見えない板を描き続けない）。
            if (_cleared && _current <= 0f && _renderer != null) _renderer.enabled = false;
        }

        void Apply()
        {
            if (_renderer == null) return;
            // Play 中のスクリプト再読み込みでは Awake を経ずに描画が再開するため、使う直前に確保する。
            _mpb ??= new MaterialPropertyBlock();
            _renderer.enabled = _current > 0f || !_cleared;
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(IntensityId, _current);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}

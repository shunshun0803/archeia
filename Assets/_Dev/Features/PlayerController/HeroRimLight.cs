using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 主人公の輪郭を暗い背景から浮かせる、キャラ専用の小さな「縁取りライト」。
    ///
    /// 【なぜ UTS のリムだけでなくライトか】夜（月明かり）では UTS の Rim が光源色に依存して弱くなる。
    /// そこでカメラの反対側（プレイヤーの背後・やや上）に弱いシアンの点光源を置き、体の縁だけを冷たく光らせる。
    /// 影は落とさず（コスト最小）、範囲も狭いので地面へのにじみは足元だけ。
    /// ※ URP の Light の Culling Mask は Rendering Layers 設定が前提でこのプロジェクトでは使っていないため、
    ///   「範囲を狭く・弱く」で近似した（キャラ専用レイヤー化は将来の拡張）。
    /// 位置は毎フレーム「カメラ → プレイヤー」方向の延長上に置く＝どの角度から見ても背後から当たる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroRimLight : MonoBehaviour
    {
        [SerializeField] Light _light;
        [Tooltip("プレイヤー（体の中心の基準）。空なら親")]
        [SerializeField] Transform _target;
        [SerializeField] float _backDistance = 1.3f;
        [SerializeField] float _height = 1.7f;

        Transform _cam;

        void Awake()
        {
            if (_light == null) _light = GetComponent<Light>();
            if (_target == null) _target = transform.parent;
        }

        void LateUpdate()
        {
            if (_target == null) return;
            if (_cam == null)
            {
                var c = Camera.main;
                if (c != null) _cam = c.transform;
                else return;
            }
            // カメラから見て手前→奥へ（水平のみ）。この向きの奥側（キャラの後ろ）に置く。
            Vector3 away = _target.position - _cam.position; away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = _target.forward;
            away.Normalize();
            transform.position = _target.position + away * _backDistance + Vector3.up * _height;
        }
    }
}

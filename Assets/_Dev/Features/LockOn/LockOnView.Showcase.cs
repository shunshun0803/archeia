using Unity.Cinemachine;
using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// 仕掛けが動いた時のカット（2026-10-28、TASKS.md B）。大歯車を回した → 遠くの跳ね橋が下りる、封印の扉が開く、赤い霧の壁が晴れる、
    /// のように「操作した所」と「動いた所」が離れている仕掛けで、動いた所を 2〜3 秒だけ映してからプレイの画面へ戻る（フロムゲーの定番）。
    ///
    /// 【置き方】プレイヤーの側から的を見る向き（的→プレイヤーの水平の向き）に、収めたい大きさ（radius）に合わせた距離と高さで置き、
    ///   ゆっくり回り込みながら少し寄る。地形・建物に当たるなら手前で止める。入りも戻りもカット。
    /// 【時間】実時間（仕掛けの動きと同じ速さで見せる。ヒットストップの影響を受けない）。
    /// 組みのカメラ（LockOnView.Execution.cs）と同じく、必要になった時に CinemachineCamera を作り、LateUpdate で位置を直接書く。
    /// </summary>
    public sealed partial class LockOnView
    {
        [Header("仕掛けが動いた時のカット")]
        [Tooltip("回り込む角度（度）")]
        [SerializeField] float _showcaseOrbit = 14f;
        [Tooltip("画角（度）")]
        [SerializeField] float _showcaseFov = 45f;

        CinemachineCamera _showcaseCamera;
        Vector3 _showPoint, _showDir;
        float _showRadius, _showTime, _showSeconds;
        bool _showActive;

        CinemachineCamera ShowcaseCamera()
        {
            if (_showcaseCamera != null) return _showcaseCamera;
            var go = new GameObject("ShowcaseCamera");
            go.transform.SetParent(transform, false);
            _showcaseCamera = go.AddComponent<CinemachineCamera>();
            _showcaseCamera.Priority = 95; // 組みのカメラ(90)より上、目覚めの演出(100)より下
            var lens = _showcaseCamera.Lens;
            lens.FieldOfView = _showcaseFov;
            _showcaseCamera.Lens = lens;
            _showcaseCamera.enabled = false;
            return _showcaseCamera;
        }

        public void PlayShowcase(Vector3 point, float radius, float seconds)
        {
            _showPoint = point;
            _showRadius = Mathf.Max(2f, radius);
            _showSeconds = Mathf.Max(0.5f, seconds);
            _showTime = 0f;
            // 的からプレイヤーの方へ（プレイヤーのいる側から見る＝「あそこが動いた」と位置関係が分かる）。
            Vector3 from = _player != null ? _player.position : (_camera != null ? _camera.transform.position : point - Vector3.forward);
            Vector3 d = from - point;
            d.y = 0f;
            _showDir = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.back;
            var cam = ShowcaseCamera();
            PlaceShowcaseCamera();
            CutNextBlend();
            cam.enabled = true;
            _showActive = true;
        }

        /// <summary>LateUpdate から呼ぶ（実時間）。</summary>
        void UpdateShowcase(float unscaledDt)
        {
            if (!_showActive) return;
            _showTime += unscaledDt;
            if (_showTime >= _showSeconds)
            {
                _showActive = false;
                CutNextBlend(); // 戻りもカット
                if (_showcaseCamera != null) _showcaseCamera.enabled = false;
                return;
            }
            PlaceShowcaseCamera();
        }

        /// <summary>距離＝収めたい大きさ÷tan(画角の半分)×1.1、高さ＝距離の 0.35 倍。時間とともに回り込みながら 1 割寄る。</summary>
        void PlaceShowcaseCamera()
        {
            if (_showcaseCamera == null) return;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_showTime / _showSeconds));
            float dist = _showRadius / Mathf.Tan(_showcaseFov * 0.5f * Mathf.Deg2Rad) * 1.1f * Mathf.Lerp(1f, 0.9f, s);
            Vector3 dir = Quaternion.AngleAxis(_showcaseOrbit * (s - 0.5f), Vector3.up) * _showDir;
            Vector3 ray = dir * dist + Vector3.up * dist * 0.35f;
            if (Physics.SphereCast(_showPoint, 0.4f, ray.normalized, out var hit, ray.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore))
                ray = ray.normalized * Mathf.Max(3f, hit.distance - 0.3f);
            Vector3 pos = _showPoint + ray;
            _showcaseCamera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(_showPoint - pos, Vector3.up));
        }
    }
}

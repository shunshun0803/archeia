using UnityEngine;

namespace TinkerTinker.Menu
{
    /// <summary>タイトルの背景のカメラ：夜空の下をゆっくり回る（Update だけの小さな部品）。</summary>
    public sealed class TitleCamera : MonoBehaviour
    {
        [SerializeField] Vector3 _center = new Vector3(0f, 2f, 0f);
        [SerializeField] float _radius = 21f;
        [SerializeField] float _height = 2.6f;
        [SerializeField] float _degreesPerSecond = 3f;
        [SerializeField] float _lookUp = 5.2f;
        [Tooltip("祭壇を画面の右へずらす角度（度）。左下のメニューを柱から離すため、注視点より左を向く")]
        [SerializeField] float _yawOffsetDegrees = 16f;
        float _angle;

        void LateUpdate()
        {
            _angle += _degreesPerSecond * Time.unscaledDeltaTime;
            float a = _angle * Mathf.Deg2Rad;
            transform.position = _center + new Vector3(Mathf.Sin(a) * _radius, _height, Mathf.Cos(a) * _radius);
            transform.LookAt(_center + Vector3.up * _lookUp);
            // 注視後にワールドの上方向まわりで左へ回す＝被写体が右へずれ、メニューのある左側に空きができる。
            transform.Rotate(Vector3.up, -_yawOffsetDegrees, Space.World);
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 古王アルケウスの背後に浮かぶ「始原の律の光背」をゆっくり回転させる装飾用コンポーネント。
    /// 外輪と内輪を逆向きに回転させることで、古代神殿の機械王らしい威厳を出す。
    /// </summary>
    public sealed class ArcheusHaloSpin : MonoBehaviour
    {
        [SerializeField] float _degreesPerSecond = 22f;
        [SerializeField] Vector3 _axis = Vector3.forward;

        void Update()
        {
            transform.Rotate(_axis, _degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}

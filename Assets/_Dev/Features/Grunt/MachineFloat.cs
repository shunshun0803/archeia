using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 機械兵の「浮かぶ部品」（背中の光輪・周りを回る結晶のかけら）をゆっくり回し、上下に漂わせる。
    ///
    /// 【なぜ骨に付けてスクリプトで回すか】光輪は体から少し離れて浮いているが、キャラと一緒に動いてほしい。
    ///  そこで背骨の骨の子に置き、ローカルの回転・位置だけをこのスクリプトで揺らす（骨のアニメとは独立）。
    ///  雑魚は何十体も出るので、処理は Update で回転と sin を 1 回ずつ足すだけの最小限にしている。
    ///  個体ごとに位相をずらし（Awake で乱数）、群れ全体が同じ動きにそろって見えないようにする。
    /// </summary>
    public sealed class MachineFloat : MonoBehaviour
    {
        [Tooltip("回転の軸（ローカル）")]
        [SerializeField] Vector3 _spinAxis = Vector3.forward;

        [Tooltip("回転の速さ(度/秒)。負で逆回り")]
        [SerializeField] float _spinSpeed = 30f;

        [Tooltip("上下に漂う幅(m、ワールドの上下)")]
        [SerializeField] float _bobAmplitude = 0.015f;

        [Tooltip("上下に漂う速さ(往復/秒)")]
        [SerializeField] float _bobFrequency = 0.6f;

        Vector3 _basePosition;
        Quaternion _baseRotation;
        float _phase;
        float _angle;

        void Awake()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
            _phase = Random.value * Mathf.PI * 2f;
            _angle = Random.value * 360f;
        }

        void Update()
        {
            _angle += _spinSpeed * Time.deltaTime;
            transform.localRotation = _baseRotation * Quaternion.AngleAxis(_angle, _spinAxis);
            float bob = Mathf.Sin(Time.time * _bobFrequency * Mathf.PI * 2f + _phase) * _bobAmplitude;
            // 骨のローカル軸は骨ごとにばらばら（背骨の +Y が上とは限らない）なので、上下はワールドの上で揺らす。
            transform.localPosition = _basePosition;
            transform.position += Vector3.up * bob;
        }

        /// <summary>組み立てツールから設定する（Inspector と同じ値）。</summary>
        public void Configure(Vector3 spinAxis, float spinSpeed, float bobAmplitude, float bobFrequency)
        {
            _spinAxis = spinAxis;
            _spinSpeed = spinSpeed;
            _bobAmplitude = bobAmplitude;
            _bobFrequency = bobFrequency;
        }
    }
}

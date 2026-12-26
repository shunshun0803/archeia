using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 本振りの間、剣先から火の粉（光の粒）を散らす部品。剣閃（WeaponTrail）と同じく Director が SetEmit で ON/OFF する。
    ///
    /// 【出し方】「時間あたり」ではなく「剣先が動いた距離あたり」に粒を出す（_particlesPerMeter）。
    /// 速く振るほど多く、止まると出ない＝振りの勢いがそのまま粒の量になる。
    /// 1 フレームで剣先が大きく動いても、前フレームの位置から今の位置まで線上に並べて出すので途切れない。
    ///
    /// 【粒の動き】剣先の動きの向きに少し引っ張られて（_inheritVelocity）、ばらつき（_spread）を足して飛ぶ。
    /// ParticleSystem は World シミュレーション・Emission 0 で置いておき、ここから Emit だけ呼ぶ
    /// （見た目の細かい調整＝寿命・重力・大きさ・色の変化 は ParticleSystem の Inspector 側でできる）。
    /// </summary>
    public sealed class BladeSparkEmitter : MonoBehaviour
    {
        [Tooltip("刃の先端（剣閃と同じ空 GameObject）")]
        [SerializeField] Transform _bladeTip;

        [Tooltip("刃の根元。先端をこの向きへ延長した点から出す（剣閃の延長と揃える）")]
        [SerializeField] Transform _bladeBase;

        [Tooltip("刃先からさらに伸ばす長さ(m)。WeaponTrail._tipExtension と揃える")]
        [SerializeField] float _tipExtension = 0.4f;

        [Tooltip("粒を出す ParticleSystem（World シミュレーション・Emission 0 推奨）")]
        [SerializeField] ParticleSystem _particles;

        [Tooltip("剣先が 1m 動くごとに出す粒の数")]
        [SerializeField] float _particlesPerMeter = 14f;

        [Tooltip("剣先の速度をどれだけ粒に受け継がせるか（0=その場に残る / 1=剣と同じ速さで飛ぶ）")]
        [SerializeField] float _inheritVelocity = 0.25f;

        [Tooltip("粒の速さのばらつき(m/s)")]
        [SerializeField] float _spread = 2.5f;

        [Tooltip("剣先がこの速さ(m/s)以上の時だけ出す（振りかぶりのゆっくりした動きでは出さない）")]
        [SerializeField] float _minTipSpeed = 4f;

        bool _emit;
        Vector3 _prevTip;
        bool _hasPrev;
        float _carry; // 前フレームから持ち越した「出しそびれた粒」の端数

        /// <summary>火の粉を出すか（本振り区間だけ ON）。</summary>
        public void SetEmit(bool emit)
        {
            if (emit && !_emit) _hasPrev = false; // 出し始めは前の位置と補間しない
            _emit = emit;
        }

        Vector3 TipPosition
        {
            get
            {
                Vector3 t = _bladeTip.position;
                if (_bladeBase == null) return t;
                Vector3 dir = t - _bladeBase.position;
                return dir.sqrMagnitude > 1e-6f ? t + dir.normalized * _tipExtension : t;
            }
        }

        // ボーンが動いた後の位置で出す。
        void LateUpdate()
        {
            if (_bladeTip == null || _particles == null) return;
            Vector3 tip = TipPosition;
            float dt = Time.deltaTime;

            if (_emit && _hasPrev && dt > 1e-5f)
            {
                Vector3 move = tip - _prevTip;
                float distance = move.magnitude;
                Vector3 tipVelocity = move / dt;

                if (tipVelocity.magnitude >= _minTipSpeed)
                {
                    // 距離 × 密度 ＋ 前回の端数 ＝ 今回出す数（小数点以下は次回へ持ち越す）。
                    float want = distance * _particlesPerMeter + _carry;
                    int count = Mathf.FloorToInt(want);
                    _carry = want - count;

                    var p = new ParticleSystem.EmitParams();
                    for (int i = 0; i < count; i++)
                    {
                        // 前フレーム位置→今の位置の線上に並べる（速い振りでも粒の列が途切れない）。
                        p.position = Vector3.Lerp(_prevTip, tip, (i + Random.value) / Mathf.Max(1, count));
                        p.velocity = tipVelocity * _inheritVelocity + Random.insideUnitSphere * _spread;
                        p.applyShapeToPosition = false;
                        _particles.Emit(p, 1);
                    }
                }
            }

            _prevTip = tip;
            _hasPrev = true;
        }
    }
}

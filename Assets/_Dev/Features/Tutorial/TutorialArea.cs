using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Tutorial
{
    /// <summary>
    /// 初期エリア（チュートリアルの中庭）。エリアのルートに付ける（StartAreaBuilder が作る）。
    /// 中にいるかの判定と、出口のエネルギー障壁の開け閉めだけを受け持つ。
    ///
    /// 出口の障壁はボス部屋と同じ FogGate を使う：施錠（SetLocked）で濃い障壁＋見えない壁、
    /// 開ける時は施錠を解いてから「晴らす」（SetSealed(false)）＝障壁が消えて普通の門になる。
    /// </summary>
    public sealed class TutorialArea : MonoBehaviour
    {
        [Tooltip("中にいるとみなす半径(m)。この中から始めるとチュートリアルが始まる")]
        [SerializeField] float _radius = 18f;

        [Tooltip("出口のエネルギー障壁")]
        [SerializeField] FogGate _exitGate;

        [Tooltip("チェックを外すとチュートリアルを飛ばす（出口は最初から開いている）")]
        [SerializeField] bool _tutorialEnabled = true;

        public Vector3 Center => transform.position;
        public float Radius => _radius;
        public bool TutorialEnabled => _tutorialEnabled;

        public bool Contains(Vector3 p) => Contains(p, 0f);

        /// <summary>半径に margin(m) を足した範囲の中か（壁際を「外」と誤判定しないための余裕）。</summary>
        public bool Contains(Vector3 p, float margin)
        {
            Vector3 d = p - Center;
            d.y = 0f;
            float r = _radius + margin;
            return d.sqrMagnitude <= r * r;
        }

        /// <summary>出口を開ける（障壁が消える）/ 閉める（通れない）。</summary>
        public void SetExitOpen(bool open)
        {
            if (_exitGate == null) return;
            _exitGate.SetLocked(!open);
            if (open) _exitGate.SetSealed(false); // 晴らす＝障壁がフェードして消える
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.8f);
            const int n = 40;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Gizmos.DrawLine(Center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * _radius,
                                Center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * _radius);
            }
        }
    }
}

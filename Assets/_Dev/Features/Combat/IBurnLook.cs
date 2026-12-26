using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 炎上している間、体が橙色にちらつき、体のあちこちから炎が上がる相手（雑魚）。
    ///
    /// 【なぜ専用の口か】炎上の状態（いつまで燃えるか）は主人公側の BurnField が持つ。相手が知るのは
    /// 「今燃えている間は体を橙に光らせる」ことと「炎を出す体の位置（骨）」だけ＝氷の IFrostable と同じ分担。
    /// </summary>
    public interface IBurnLook
    {
        /// <summary>燃え始め（true）／燃え終わり・倒された（false）。体の色（MaterialPropertyBlock）を橙のちらつきにする／戻す。</summary>
        void SetBurning(bool on);

        /// <summary>炎を出す体の位置を 1 つ返す（骨の周りからランダム）。取れなければ false。</summary>
        bool TryGetFirePoint(out Vector3 point);
    }
}

using MagicaCloth2;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 主人公の布（スカート・髪＝MagicaCloth2）を「このゲームの時間の流れ」に合わせる小さな橋渡し。
    ///
    /// 【なぜ必要か】
    ///  1) <b>局所ヒットストップ</b>：<c>AnimatorFreeze</c> は Animator の speed だけを 0.03 倍に落とす（世界の timeScale は触らない）。
    ///     MagicaCloth は Animator の speed を知らないので、そのままだと体が止まっているのに髪とスカートだけ
    ///     等速で揺れ続けて「止まった瞬間の違和感」になる。→ 毎フレーム <c>SetTimeScale(animator.speed)</c> で布も一緒に止める。
    ///     （世界のヒットストップ＝Time.timeScale は ClothUpdateMode.AnimatorLinkage→Normal が自動で追従するので別処理は不要）
    ///  2) <b>ワープ</b>：復活・灯火台への移動・見せ場の位置合わせで transform が一瞬で飛ぶと、
    ///     慣性で髪が何十 m も引きずられて爆発する。<see cref="OnWarp"/> で「今の姿勢を保ったまま再開（keepPose）」する。
    ///     通常の回避ブリンク（約 4m を 0.3〜0.6 秒）はワープではなく、MagicaCloth 側の Teleport=Keep（距離しきい値）と
    ///     移動速度の上限（Movement Speed Limit）で吸収する（<c>Tinker/Player/Setup Hero Cloth</c> が値を入れる）。
    ///
    /// 見た目の設定（コライダー・値）は編集時にメニューが書き込む。このクラスは実行時の時間同期とリセットだけを担当する。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroClothDriver : MonoBehaviour
    {
        [Tooltip("速さを参照する Animator（空なら自分から探す）")]
        [SerializeField] Animator _animator;

        [Tooltip("制御する布。空なら子から自動収集")]
        [SerializeField] MagicaCloth[] _cloths;

        [Tooltip("布の時間倍率の下限。0 にすると完全停止（復帰時の姿勢ずれを避けるため既定は 0.02）")]
        [SerializeField, Range(0f, 0.2f)] float _minTimeScale = 0.02f;

        float _lastScale = 1f;

        void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_cloths == null || _cloths.Length == 0) _cloths = GetComponentsInChildren<MagicaCloth>(true);
        }

        /// <summary>Editor 設定ツールが参照を直接書き込む。</summary>
        public void Configure(Animator animator, MagicaCloth[] cloths)
        {
            _animator = animator;
            _cloths = cloths;
        }

        void LateUpdate()
        {
            if (_animator == null || _cloths == null) return;

            // Animator.speed は AnimatorFreeze が毎フレーム書く（0.03〜1）。そのまま布の時間倍率にする。
            float s = Mathf.Clamp(_animator.speed, _minTimeScale, 1f);
            if (Mathf.Approximately(s, _lastScale)) return; // 変化が無ければ API を呼ばない（毎フレームの無駄を避ける）
            _lastScale = s;
            for (int i = 0; i < _cloths.Length; i++)
                if (_cloths[i] != null) _cloths[i].SetTimeScale(s);
        }

        /// <summary>
        /// ワープ直後に呼ぶ。今の姿勢を保ったままシミュレーションを再開し、飛んだ距離ぶんの慣性を捨てる。
        /// （ResetCloth(false) の完全初期化だと髪が一瞬まっすぐに戻るので keepPose=true を使う）
        /// </summary>
        public void OnWarp()
        {
            if (_cloths == null) return;
            for (int i = 0; i < _cloths.Length; i++)
                if (_cloths[i] != null) _cloths[i].ResetCloth(true);
        }
    }
}

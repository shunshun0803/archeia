using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// ロックオン View の抽象。入力・物理検索・カメラ・マーカーといった Unity 依存をまとめて隠す。
    /// Presenter はこれ越しにしか Unity に触らない。
    /// </summary>
    public interface ILockOnView
    {
        /// <summary>チューニング値。</summary>
        LockOnSettings Settings { get; }

        /// <summary>ロックオンボタン（R3 / マウス中ボタン / Tab）をこのフレームに押したか。</summary>
        bool LockOnPressed { get; }

        /// <summary>「右の対象へ」ボタン（十字キー右 / 2 キー）をこのフレームに押したか。</summary>
        bool NextPressed { get; }

        /// <summary>「左の対象へ」ボタン（十字キー左 / 1 キー）をこのフレームに押したか。</summary>
        bool PreviousPressed { get; }

        /// <summary>右スティックの左右入力(-1..1)。ゲームパッド以外（マウス移動）では 0。弾き切り替えに使う。</summary>
        float SwitchStickX { get; }

        /// <summary>今の状況（プレイヤーとカメラの位置・向き）。</summary>
        LockOnContext GetContext();

        /// <summary>プレイヤーの周り（半径 radius）にいるロックオン候補を集めて results に詰める（先頭でクリア）。</summary>
        void GatherCandidates(float radius, List<ILockOnTarget> results, bool includeParts = false);

        /// <summary>ロック対象が変わったことを反映する（カメラの切り替え・マーカーの表示）。null で解除。</summary>
        void SetLockedTarget(ILockOnTarget target);

        /// <summary>
        /// 見せ場のカメラ（ボスの登場・撃破）にする／戻す。見上げる角度を広げ、カメラを少し引いて、ゆっくり追い、マーカーを隠す。
        /// </summary>
        void SetCinematic(bool on);

        /// <summary>とどめの組みのカメラ：seconds 秒（ゲームの時間）、斬る側と斬られる側を横から収める。</summary>
        void PlayExecutionShot(Vector3 attacker, Vector3 victim, float seconds);

        /// <summary>決めの一撃の一瞬のカット：倒された側の斜め前の低い所から、倒した側越しに映す（ゲームの時間で短く）。</summary>
        void PlayFinisherCut(Vector3 attacker, Vector3 victim);

        /// <summary>仕掛けが動いた時のカット：point を radius(m) が収まる距離で seconds 秒（実時間）映して戻る。</summary>
        void PlayShowcase(Vector3 point, float radius, float seconds);

        /// <summary>演出の寄り・引き（大技の溜めで寄って、放つ瞬間に一気に引く）。</summary>
        /// <param name="onlyIfIdle">true なら、ほかの寄り・引きの最中は何もしない（頻繁に出る小さな寄りが大技の寄りを潰さないように）。</param>
        void PlayZoom(in CameraZoomShot shot, bool onlyIfIdle = false);

        /// <summary>寄ったまま待っている演出を、一気に引く所へ進める。</summary>
        void ReleaseZoom();

        /// <summary>
        /// カメラをプレイヤーの背後へ戻す（ロックオンのボタンを押したが近くに敵がいない時＝ダークソウルと同じ）。なめらかに 0.2 秒ほどで回す。
        /// </summary>
        void RecenterBehind();

        /// <summary>Focus の Transform からロックオンの対象を探す（無ければ null）。</summary>
        ILockOnTarget ResolveTarget(Transform focus);
    }
}

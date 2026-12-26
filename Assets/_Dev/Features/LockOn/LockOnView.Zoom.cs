using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// 寄って引く 1 回分の形（距離の割合と秒）。InAmount だけ InSeconds かけて寄り、HoldSeconds 待って（負なら解放の合図まで）、
    /// OutAmount だけ一気に引き、OutHold 留まって OutDecay で戻る。
    /// </summary>
    public readonly struct CameraZoomShot
    {
        public readonly float InAmount, InSeconds, HoldSeconds, OutAmount, OutHold, OutDecay;
        /// <summary>引ききるまでの秒（0 以下なら 0.12＝放つ瞬間に一気に）。ボスの大技の予兆はゆっくり引いて全体を見せる。</summary>
        public readonly float ReleaseSeconds;
        public CameraZoomShot(float inAmount, float inSeconds, float holdSeconds, float outAmount, float outHold, float outDecay, float releaseSeconds = 0f)
        {
            InAmount = inAmount; InSeconds = inSeconds; HoldSeconds = holdSeconds;
            OutAmount = outAmount; OutHold = outHold; OutDecay = outDecay;
            ReleaseSeconds = releaseSeconds;
        }
    }

    /// <summary>
    /// 演出の寄り・引き（2026-10-27、研究室の指摘「同じ絵が続く」→ TASKS.md B「大技の寄って引く」）。
    /// カメラの距離（普段のカメラの軌道の半径・高さ、ロックオンの距離）を一時的に伸び縮みさせる。
    ///
    /// 【形】寄る（InSeconds かけて InAmount だけ近づく）→ 寄ったまま待つ（HoldSeconds、負なら <see cref="ReleaseZoom"/> まで）→
    ///   放つ瞬間に一気に引く（0.12 秒で OutAmount だけ遠く）→ 少し留まる（OutHold）→ ゆっくり戻る（OutDecay、(1-n)² で）。
    ///   溜めで寄って放つ瞬間に引く＝無双乱舞・スキルの締め・ボスの咆哮の「間」と「解放」が画面の動きで見える。
    /// 【量】距離の割合（0.3＝3 割近く／遠く）。普段の敵の数で引く割合（_combatZoom）に足すだけなので、そちらは壊さない。
    /// 【時間】実時間（無双乱舞の締めのスロー・ヒットストップ中も同じ速さで動く）。
    /// </summary>
    public sealed partial class LockOnView
    {
        const float ZoomReleaseSeconds = 0.12f; // 放つ瞬間に引ききるまで（既定）
        const float ZoomMaxHold = 8f;           // 解放の合図が来ない時の安全弁

        CameraZoomShot _zoom;
        int _zoomPhase;       // 0=なし 1=寄る 2=寄ったまま 3=引く 4=留まる 5=戻る
        float _zoomT;
        float _zoomValue;     // 今の割合（負＝近い、正＝遠い）
        float _zoomFrom;      // 引き始めた時の値

        /// <summary>寄って引く演出を始める（今の演出は上書き）。</summary>
        public void PlayZoom(in CameraZoomShot shot, bool onlyIfIdle = false)
        {
            if (onlyIfIdle && _zoomPhase != 0) return;
            _zoom = shot;
            _zoomT = 0f;
            _zoomPhase = shot.InAmount > 0f && shot.InSeconds > 0f ? 1 : 3;
            _zoomFrom = _zoomValue;
        }

        /// <summary>寄ったまま待っている演出を、一気に引く所へ進める（無双乱舞の締め）。待っていなければ何もしない。</summary>
        public void ReleaseZoom()
        {
            if (_zoomPhase != 1 && _zoomPhase != 2) return;
            _zoomPhase = 3;
            _zoomT = 0f;
            _zoomFrom = _zoomValue;
        }

        /// <summary>今の割合（距離に 1 + これ を掛ける）。</summary>
        float ZoomScale => 1f + _zoomValue;

        void UpdateZoom(float dt)
        {
            if (_zoomPhase == 0) { _zoomValue = 0f; return; }
            _zoomT += dt;
            switch (_zoomPhase)
            {
                case 1:
                    _zoomValue = Mathf.Lerp(_zoomFrom, -_zoom.InAmount, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_zoomT / _zoom.InSeconds)));
                    if (_zoomT >= _zoom.InSeconds) { _zoomPhase = 2; _zoomT = 0f; }
                    break;
                case 2:
                    _zoomValue = -_zoom.InAmount;
                    if ((_zoom.HoldSeconds >= 0f && _zoomT >= _zoom.HoldSeconds) || _zoomT >= ZoomMaxHold) ReleaseZoom();
                    break;
                case 3:
                    float release = _zoom.ReleaseSeconds > 0f ? _zoom.ReleaseSeconds : ZoomReleaseSeconds;
                    _zoomValue = Mathf.Lerp(_zoomFrom, _zoom.OutAmount, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_zoomT / release)));
                    if (_zoomT >= release) { _zoomPhase = 4; _zoomT = 0f; }
                    break;
                case 4:
                    _zoomValue = _zoom.OutAmount;
                    if (_zoomT >= _zoom.OutHold) { _zoomPhase = 5; _zoomT = 0f; }
                    break;
                case 5:
                    float k = Mathf.Clamp01(_zoomT / Mathf.Max(0.05f, _zoom.OutDecay));
                    _zoomValue = _zoom.OutAmount * (1f - k) * (1f - k);
                    if (k >= 1f) { _zoomPhase = 0; _zoomValue = 0f; }
                    break;
            }
        }
    }
}

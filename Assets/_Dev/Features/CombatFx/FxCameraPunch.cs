using Unity.Cinemachine;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 画角の押し込み（FOV パンチ）。重い一撃・パリィ・技の締めで、カメラの画角を一瞬だけ狭めて戻す＝画面がぐっと寄る手応え。
    ///
    /// 【書き方】シーンの CinemachineCamera 全部（FreeLook・ロックオン・演出用）の Lens.FieldOfView に「今の押し込み量の差分」だけ足す。
    ///   値を上書きせず差分で足すので、物語の演出カメラが自分で FOV を変えても壊さない。カメラの一覧は CinemachineCore から取る
    ///   （GameObject.Find を使わない）。
    /// 【時間】実時間（撃破のスロー中も同じ速さで戻る）。押し込みは「すぐ入って（0.04 秒）ゆっくり戻る（Decay 秒）」形。
    /// </summary>
    public sealed class CameraPunch
    {

        const float AttackSeconds = 0.04f;
        const float MaxDegrees = 10f;

        float _peak;      // 今回の押し込みの深さ（度）
        float _decay = 0.25f;
        float _t = -1f;   // 押し込んでからの実時間（-1＝何もしていない）
        float _applied;   // 今カメラに足している量（度。負＝狭める）

        /// <summary>degrees 度だけ画角を狭め、decaySeconds 秒かけて戻す。重なったら深い方。</summary>
        public void Punch(float degrees, float decaySeconds = 0.25f)
        {
            if (degrees <= 0f) return;
            float now = Current();
            if (degrees < now) return; // 今の押し込みの方が深い
            _peak = Mathf.Min(MaxDegrees, degrees);
            _decay = Mathf.Max(0.05f, decaySeconds);
            _t = 0f;
        }

        float Current()
        {
            if (_t < 0f) return 0f;
            if (_t < AttackSeconds) return _peak * (_t / AttackSeconds);
            float k = Mathf.Clamp01((_t - AttackSeconds) / _decay);
            return _peak * (1f - k) * (1f - k); // (1-n)^2 で戻る＝最初は速く、最後はなめらかに
        }

        // ---------------------------------------------------------------- 傾き（ダッチアングル、2026-10-28）
        // 画角と同じく全カメラの Lens.Dutch に差分で足す。被弾・咆哮で少し傾け、斬った向きへほんの少し振る。
        // 形は「InSeconds で傾いて、Decay 秒で (1-n)² に戻る」。正＝時計回り（画面が右に傾く）。

        const float MaxTilt = 12f;
        float _tiltPeak;
        float _tiltIn = 0.06f;
        float _tiltDecay = 0.4f;
        float _tiltT = -1f;
        float _tiltApplied;

        /// <summary>degrees 度だけ傾け（負で反時計回り）、inSeconds で傾ききって decaySeconds で戻す。今の傾きより浅ければ無視。</summary>
        public void Tilt(float degrees, float inSeconds = 0.06f, float decaySeconds = 0.4f)
        {
            if (Mathf.Abs(degrees) < 0.01f || Mathf.Abs(degrees) < Mathf.Abs(CurrentTilt())) return;
            _tiltPeak = Mathf.Clamp(degrees, -MaxTilt, MaxTilt);
            _tiltIn = Mathf.Max(0.01f, inSeconds);
            _tiltDecay = Mathf.Max(0.05f, decaySeconds);
            _tiltT = 0f;
        }

        float CurrentTilt()
        {
            if (_tiltT < 0f) return 0f;
            if (_tiltT < _tiltIn) return _tiltPeak * Mathf.SmoothStep(0f, 1f, _tiltT / _tiltIn);
            float k = Mathf.Clamp01((_tiltT - _tiltIn) / _tiltDecay);
            return _tiltPeak * (1f - k) * (1f - k);
        }

        void TickTilt(float dt)
        {
            if (_tiltT >= 0f)
            {
                _tiltT += dt;
                if (_tiltT > _tiltIn + _tiltDecay) _tiltT = -1f;
            }
            float want = CurrentTilt();
            float delta = want - _tiltApplied;
            if (Mathf.Abs(delta) < 1e-4f) return;
            _tiltApplied = want;
            for (int i = 0; i < CinemachineCore.VirtualCameraCount; i++)
            {
                if (CinemachineCore.GetVirtualCamera(i) is CinemachineCamera cam)
                    cam.Lens.Dutch = Mathf.Clamp(cam.Lens.Dutch + delta, -180f, 180f);
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            TickTilt(unscaledDeltaTime);
            if (_t >= 0f)
            {
                _t += unscaledDeltaTime;
                if (_t > AttackSeconds + _decay) _t = -1f;
            }
            float want = -Current();
            float delta = want - _applied;
            if (Mathf.Abs(delta) < 1e-4f) return;
            _applied = want;
            for (int i = 0; i < CinemachineCore.VirtualCameraCount; i++)
            {
                if (CinemachineCore.GetVirtualCamera(i) is CinemachineCamera cam)
                    cam.Lens.FieldOfView = Mathf.Clamp(cam.Lens.FieldOfView + delta, 1f, 179f);
            }
        }

        /// <summary>押し込みを戻しきる（シーンを離れる時。カメラに足したままにしない）。</summary>
        public void Reset()
        {
            _tiltT = -1f;
            TickTilt(0f);
            _t = -1f;
            Tick(0f);
        }
    }
}

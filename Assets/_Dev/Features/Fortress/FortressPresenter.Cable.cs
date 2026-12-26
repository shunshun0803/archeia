using TinkerTinker.Audio;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 電線の滑空（FortressPresenter の一部）。足場で ↑ / G → 剣を電線に引っかけてぶら下がり、5m/s から 16m/s へ加速しながら終点へ滑る。
    ///
    /// 【動かし方】プレイヤーは「決まった動作 Cable」（動けない・重力なし）にして、毎フレーム電線の点（たるみ付き）の 1.9m 下へ Displace する
    ///   （CharacterController.Move なので途中の壁には当たる）。始めの 0.3 秒は足場の立ち位置から電線の下へ吊り上がる。
    /// 【降りる】滑り始めて 0.35 秒後から、□（攻撃）か ○（ジャンプ）で飛び降りる＝通常の空中の状態（空中攻撃・急降下斬りが続けて出せる）。
    ///   電線に沿った水平の勢いを持ったまま跳ぶ。終点まで滑りきった時も通常の空中に入り、着地は通常の着地の動き（少し前へ滑る）。
    /// 【無敵ではない】滑っている間に雷に当たれば外れる（通常の被弾）。雑魚は電線の足場まで来られても滑っている間は届かない（空中にいるため）。
    /// </summary>
    public sealed partial class FortressPresenter
    {
        sealed class Ride
        {
            public FortressCable Cable;
            public float T;
            public float Duration;
            public Vector3 StandStart;
            public float SparkT;
        }

        Ride _ride;
        public bool IsRiding => _ride != null;
        /// <summary>デバッグ：最後に滑った電線で、飛び降りずに最後まで滑りきった回数と途中で降りた回数。</summary>
        public int RideFinished { get; private set; }
        public int RideDropped { get; private set; }

        void StartRide(FortressCable c)
        {
            if (!_model.StartCable()) return;
            _ride = new Ride { Cable = c, Duration = CableMath.DurationFor(c.Length), StandStart = _player.CharacterPosition };
            _sound.Play(SoundId.BossTakeOff, _player.CharacterPosition, 0.7f);
            _fx.Sparks(c.Start, new Color(0.5f, 0.9f, 2f) * 2f, 24, 8f, 0.14f, 0.5f);
        }

        void TickCableRide(float dt)
        {
            var r = _ride;
            if (r == null) return;
            if (!_model.IsOnCable) { _ride = null; return; } // 雷・被弾で外れた（通常の状態に戻っている）
            r.T += dt;
            var c = r.Cable;
            float len = Mathf.Max(0.1f, c.Length);
            float f = Mathf.Clamp01(CableMath.DistanceAt(r.T) / len);
            Vector3 point = c.PointAt(f);
            Vector3 hang = point + Vector3.down * FortressCable.HangDrop;
            float ramp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(r.T / 0.3f));
            Vector3 target = Vector3.Lerp(r.StandStart, hang, ramp);
            _player.Displace(target - _player.CharacterPosition);

            Vector3 dir = c.End - c.Start; dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f) _player.SnapFacing(dir);

            // 火花（電線の上＝剣を引っかけた所から後ろへ散る）と、風を切る音。
            r.SparkT -= dt;
            if (r.SparkT <= 0f)
            {
                r.SparkT = 0.045f;
                _fx.Sparks(point, new Color(0.45f, 0.9f, 2.2f) * 2f, 3, 6f, 0.12f, 0.45f, -dir);
            }

            float speed = CableMath.SpeedAt(r.T);
            Vector3 flat = dir.sqrMagnitude > 1e-4f ? dir.normalized : _player.CharacterForward;
            if (r.T > 0.35f && (_player.AttackPressed || _player.JumpPressed))
            {
                RideDropped++;
                _model.ReleaseCable(flat * speed * 0.75f); // 飛び降り：空中攻撃・急降下斬りへ
                _ride = null;
                return;
            }
            if (f >= 1f)
            {
                RideFinished++;
                _model.ReleaseCable(flat * 4f);             // 滑りきった：少し前へ滑って着地（短い転がり代わり）
                _fx.Sparks(c.End, new Color(0.5f, 0.9f, 2f) * 2f, 20, 7f, 0.14f, 0.5f);
                _ride = null;
            }
        }
    }
}

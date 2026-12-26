using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>部隊の状態。</summary>
    public enum SquadState
    {
        Dormant, // まだ現れていない（待ち伏せは踏み込むまで、見回りは近づくまで）
        Active,  // 現れている（襲っている／見回っている）
        Cleared, // 倒しきった（このシーンでは戻らない）
    }

    /// <summary>
    /// 拠点の外の部隊 1 つのルール（純粋 C#・テスト `GruntSquadTests`）。
    /// Presenter（GruntHordePresenter）が毎フレーム <see cref="Tick"/> を呼び、true が返ったら部隊を出して <see cref="OnSpawned"/>、
    /// 部隊の 1 体が倒れたら <see cref="OnMemberDied"/>（倒しきったら true＝おまけの欠片と知らせ）。
    /// 襲うかどうか（<see cref="Engaged"/>）は部隊でまとめて決める＝1 体だけ追ってくる・残りは見回り、のようにばらけない。
    /// 襲っていない者は <see cref="Center"/> を囲む輪へ戻るので、見回りは中心が道を進むのにつられて歩く。
    /// </summary>
    public sealed class GruntSquadModel
    {
        readonly SquadKind _kind;
        readonly IReadOnlyList<Vector3> _waypoints;
        readonly float _trigger, _leash, _wake, _speed;
        readonly bool _manual;
        readonly int _waves;
        readonly float _waveDelay;
        int _next = 1;
        int _direction = 1;
        int _alive;
        bool _pending;       // 合図で出る部隊：出してほしいと言われた
        bool _waitingWave;   // 1 波を倒しきって、次の波を待っている
        float _waveTimer;

        public SquadState State { get; private set; } = SquadState.Dormant;
        public Vector3 Center { get; private set; }
        public bool Engaged { get; private set; }
        public SquadKind Kind => _kind;
        /// <summary>今の波（1 から）と波の数。</summary>
        public int Wave { get; private set; }
        public int WaveCount => _waves;
        public bool IsManual => _manual;

        public GruntSquadModel(SquadKind kind, Vector3 position, IReadOnlyList<Vector3> waypoints,
                               float trigger, float leash, float wake, float speed,
                               bool manual = false, int waves = 1, float waveDelay = 2f)
        {
            _manual = manual;
            _waves = Mathf.Max(1, waves);
            _waveDelay = waveDelay;
            _kind = kind;
            _waypoints = waypoints ?? new Vector3[0];
            _trigger = trigger;
            _leash = Mathf.Max(leash, trigger);
            _wake = Mathf.Max(wake, trigger);
            _speed = speed;
            // 見回りは道の始まりから歩き出す（道が無ければ置いた場所に立つ）。
            Center = kind == SquadKind.Patrol && _waypoints.Count > 0 ? _waypoints[0] : position;
        }

        /// <summary>
        /// 1 フレーム進める。部隊を今出すべきなら true（Dormant → Active）。
        /// 襲っている間は中心を止め（戻ってくる場所）、離れられたら諦める。見回りは襲っていない間、道を行き来する。
        /// </summary>
        public bool Tick(Vector3 player, float dt)
        {
            float d = Flat(player - Center).magnitude;
            switch (State)
            {
                case SquadState.Dormant:
                    if (_manual ? !_pending : d > (_kind == SquadKind.Ambush ? _trigger : _wake)) return false;
                    _pending = false;
                    Wave = 1;
                    State = SquadState.Active;
                    Engaged = _kind == SquadKind.Ambush; // 待ち伏せは現れた瞬間に襲う。見回りは見つかるまで歩く
                    return true;
                case SquadState.Active:
                    if (_waitingWave)
                    {
                        // 次の波：間を置いて同じ顔ぶれがもう一度現れる（襲いかかった状態のまま）。
                        _waveTimer -= dt;
                        if (_waveTimer > 0f) return false;
                        _waitingWave = false;
                        Wave++;
                        Engaged = true;
                        return true;
                    }
                    if (Engaged)
                    {
                        if (d > _leash) Engaged = false;
                    }
                    else if (d <= _trigger) Engaged = true;
                    else Walk(dt);
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>見回りの中心を道に沿って進める（端で折り返す）。</summary>
        void Walk(float dt)
        {
            if (_kind != SquadKind.Patrol || _waypoints.Count < 2 || _speed <= 0f) return;
            Vector3 target = _waypoints[_next];
            Vector3 to = Flat(target - Center);
            float step = _speed * dt;
            if (to.magnitude <= step)
            {
                Center = new Vector3(target.x, Center.y, target.z);
                if (_next + _direction < 0 || _next + _direction >= _waypoints.Count) _direction = -_direction;
                _next += _direction;
                return;
            }
            Center += to.normalized * step;
        }

        /// <summary>出せた数を知らせる。1 体も出せなかった（プールが空）なら、次に近づいた時にもう一度。</summary>
        public void OnSpawned(int count)
        {
            _alive = count;
            if (count > 0) return;
            if (Wave > 1)
            {
                // 2 波目以降で出せなかった：少し待ってもう一度。
                Wave--;
                _waitingWave = true;
                _waveTimer = 1f;
                return;
            }
            State = SquadState.Dormant;
            Engaged = false;
            if (_manual) _pending = true; // 合図で出る部隊は、空きができたらすぐ出直す
        }

        /// <summary>合図で出る部隊を出す（まだ現れていない時だけ）。</summary>
        public void ForceTrigger()
        {
            // 倒しきった合図の部隊も、もう一度呼ばれたら最初の波から出直す（試作 1 の部屋の繰り返し・ボス戦のやり直しで親衛隊が出直す）。
            if (State == SquadState.Cleared && _manual)
            {
                State = SquadState.Dormant;
                Wave = 0;
                _alive = 0;
                _waitingWave = false;
                Engaged = false;
            }
            if (State == SquadState.Dormant) _pending = true;
        }

        /// <summary>部隊の 1 体が倒れた。倒しきったら true。</summary>
        public bool OnMemberDied()
        {
            if (State != SquadState.Active) return false;
            _alive--;
            if (_alive > 0) return false;
            if (Wave < _waves)
            {
                _waitingWave = true;
                _waveTimer = _waveDelay;
                return false;
            }
            State = SquadState.Cleared;
            Engaged = false;
            return true;
        }

        public int Alive => _alive;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

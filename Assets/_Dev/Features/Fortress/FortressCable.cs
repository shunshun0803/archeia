using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 電線 1 本（第 5 章の滑空）。始点の足場（高い所の小さな台座＋門形の掛け金）から終点の掛け金まで、細い鉄の線を少したるませて張る。
    /// 両端の避雷針の塔のどちらかが充電中なら、線が水色に光って滑れる（<see cref="CableMath.IsUsable"/>）。
    ///
    /// 【滑る向き】始点（高い）→ 終点（低い）の一方通行。始点の足場の近くで ↑ / G。戻りの電線は別の部品として反対向きに張る。
    /// 【掛け金】線の端は門形の掛け金の上端（Anchor）。プレイヤーは剣を線に引っかけて、線の 1.9m 下に足がある姿でぶら下がる。
    /// 【塔との関係】塔は動力源（_rodA / _rodB）。足場と塔の間に細い給電線（_feeders）を引いて、どの塔が電気を送っているか見えるようにする。
    /// </summary>
    public sealed class FortressCable : MonoBehaviour
    {
        [SerializeField] string _id;
        [SerializeField] string _label;
        [SerializeField] string _rodA;
        [SerializeField] string _rodB;
        [Tooltip("線の始点（高い方の掛け金の上端）")]
        [SerializeField] Transform _start;
        [Tooltip("線の終点（低い方の掛け金の上端）")]
        [SerializeField] Transform _end;
        [Tooltip("始点の足場の、立つ場所（床の高さ）")]
        [SerializeField] Transform _stand;
        [SerializeField] LineRenderer _line;
        [SerializeField] LineRenderer[] _feeders;
        [SerializeField] Material _ironMaterial;
        [SerializeField] Material _glowMaterial;
        [SerializeField] float _sag = 1.4f;
        [Tooltip("空でなければ、この近道の扉（ShortcutDoor の id）が開いた後は電気が通っていなくても使える（扉の外の近道の電線）")]
        [SerializeField] string _unlockDoor = "";

        /// <summary>線の下にぶら下がる深さ(m)＝足が線よりこれだけ下。</summary>
        public const float HangDrop = 1.9f;
        /// <summary>案内を出す距離（水平）と高さの許容。</summary>
        public const float StandRange = 3.2f, StandHeight = 2.6f;

        bool _powered;

        public string Id => _id;
        public string Label => _label;
        public string RodA => _rodA;
        public string RodB => _rodB;
        public Vector3 Start => _start != null ? _start.position : transform.position;
        public Vector3 End => _end != null ? _end.position : transform.position;
        public Vector3 StandPosition => _stand != null ? _stand.position : Start;
        public float Sag => _sag;
        public bool IsPowered => _powered;
        /// <summary>この近道の扉が開くと常に使える電線になる（空なら塔の電気だけ）。</summary>
        public string UnlockDoor => _unlockDoor;
        public void SetUnlockDoor(string doorId) => _unlockDoor = doorId ?? "";

        /// <summary>水平の長さ(m)。</summary>
        public float HorizontalLength
        {
            get { Vector3 d = End - Start; d.y = 0f; return d.magnitude; }
        }

        /// <summary>線に沿った長さ(m)（滑る時間の計算に使う）。</summary>
        public float Length => Vector3.Distance(Start, End);

        public Vector3 PointAt(float f) => CableMath.PointOn(Start, End, f, _sag);

        public void Configure(string id, string label, string rodA, string rodB, Transform start, Transform end, Transform stand,
                              LineRenderer line, LineRenderer[] feeders, Material iron, Material glow, float sag)
        {
            _id = id; _label = label; _rodA = rodA; _rodB = rodB; _start = start; _end = end; _stand = stand;
            _line = line; _feeders = feeders; _ironMaterial = iron; _glowMaterial = glow; _sag = sag;
        }

        /// <summary>電気が通っているかを見た目に反映する（変わった時だけ材質を替える）。</summary>
        public void SetPowered(bool powered)
        {
            if (_powered == powered && _line != null && _line.sharedMaterial != null) return;
            _powered = powered;
            var m = powered ? _glowMaterial : _ironMaterial;
            if (_line != null && m != null) _line.sharedMaterial = m;
            if (_feeders != null)
                foreach (var f in _feeders) if (f != null && m != null) f.sharedMaterial = m;
        }

        /// <summary>プレイヤーが始点の足場で案内の範囲にいるか。</summary>
        public bool IsAtStand(Vector3 player)
        {
            Vector3 d = StandPosition - player;
            float dy = Mathf.Abs(d.y);
            d.y = 0f;
            return d.magnitude <= StandRange && dy <= StandHeight;
        }
    }
}

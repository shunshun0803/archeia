using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Puzzle
{
    /// <summary>
    /// 光の導管の謎解き 1 つ分（第 2 章・鐘楼の島）。光の源・鏡の台・封印の結晶・封印の障壁と、光の線の見た目を持つ。
    /// 光のたどり方は LightPathModel（純粋関数）。台を回したら Retrace で光を引き直し、解けたら障壁を消す。
    /// 操作（近くの台を ↑ / G で回す）と保存は GameFlowPresenter が行う（水門・宝箱と同じ並び）。
    /// </summary>
    public sealed class LightPuzzle : MonoBehaviour
    {
        [Tooltip("保存の鍵の名前（地方の中で一意）")]
        [SerializeField] string _id = "bell";
        [Tooltip("光の源（塔の結晶）と光が出る向き（0=北 1=東 2=南 3=西）")]
        [SerializeField] Transform _source;
        [SerializeField] int _sourceDirection = 2;
        [SerializeField] MirrorPedestal[] _mirrors;
        [Tooltip("封印の結晶と、解ける光の向き（この向きで当たった時だけ）")]
        [SerializeField] Transform _receiver;
        [SerializeField] int _receiverDirection = 1;
        [Tooltip("解けたら消える物（宝箱を囲む障壁）")]
        [SerializeField] GameObject[] _seals;
        [Tooltip("結晶の光（解けると明るく）")]
        [SerializeField] Renderer[] _receiverGlows;
        [Tooltip("光の線")]
        [SerializeField] LineRenderer _beam;
        [Tooltip("光の線の高さ(m、源の高さに合わせる)")]
        [SerializeField] float _beamHeight = 1.6f;

        readonly List<Vector2> _points = new();
        readonly List<int> _lit = new();
        readonly List<Vector2> _mirrorPos = new();
        readonly List<int> _mirrorDirs = new();
        static readonly int ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock _mpb;

        public string Id => _id;
        public IReadOnlyList<MirrorPedestal> Mirrors => _mirrors ?? System.Array.Empty<MirrorPedestal>();
        public bool Solved { get; private set; }

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string id, Transform source, int sourceDir, MirrorPedestal[] mirrors, Transform receiver, int receiverDir,
                              GameObject[] seals, Renderer[] receiverGlows, LineRenderer beam, float beamHeight)
        {
            _id = id; _source = source; _sourceDirection = sourceDir; _mirrors = mirrors; _receiver = receiver;
            _receiverDirection = receiverDir; _seals = seals; _receiverGlows = receiverGlows; _beam = beam; _beamHeight = beamHeight;
        }

        void Start() => Retrace();

        /// <summary>光を引き直す。解けた（今回初めて）なら true。</summary>
        public bool Retrace()
        {
            if (_source == null || _receiver == null) return false;
            _mirrorPos.Clear();
            _mirrorDirs.Clear();
            foreach (var m in Mirrors) { _mirrorPos.Add(m.PositionXZ); _mirrorDirs.Add(m.Direction); }
            bool reached = LightPathModel.Trace(XZ(_source.position), _sourceDirection, _mirrorPos, _mirrorDirs,
                                                XZ(_receiver.position), _receiverDirection, _points, _lit);
            for (int i = 0; i < Mirrors.Count; i++) Mirrors[i].SetLit(_lit.Contains(i));
            if (_beam != null)
            {
                _beam.positionCount = _points.Count;
                for (int i = 0; i < _points.Count; i++)
                {
                    // 地面の起伏に関係なく、源の高さで水平に引く（島の床は平ら）。
                    _beam.SetPosition(i, new Vector3(_points[i].x, _source.position.y, _points[i].y));
                }
            }
            bool first = reached && !Solved;
            if (reached) SetSolved(true);
            return first;
        }

        /// <summary>解けた状態にする（保存から戻す時も）。障壁を消し、結晶を明るく。</summary>
        public void SetSolved(bool solved)
        {
            Solved = solved;
            if (_seals != null) foreach (var s in _seals) if (s != null) s.SetActive(!solved);
            if (_receiverGlows == null) return;
            _mpb ??= new MaterialPropertyBlock();
            foreach (var r in _receiverGlows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, solved ? new Color(1.5f, 3.6f, 4.5f) : new Color(1.4f, 0.25f, 0.2f));
                r.SetPropertyBlock(_mpb);
            }
        }

        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
    }
}

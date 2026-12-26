using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Lantern
{
    /// <summary>
    /// 赤い霧の壁（第 3 章）：決められた灯籠（_required、大灯籠 3 つ）が全部灯るまで道を塞ぐ。霧の門（FogGate）を赤くして使う。
    /// 施錠＝濃い赤い霧＋見えない壁、全部灯ったら晴れて消える（以後は戻らない）。判定は GameFlowPresenter が灯した時と始めに呼ぶ。
    /// 【置き場所】霧の炉の祭殿（ボス）の入口すべて（南の道・東の水道橋の道）。最初は北の近道だけを塞いでいたが、
    ///   遠回りすれば済むので意味が無かった（2026-10-14）＝大灯籠 3 つがこの章の目的になるよう、入口を全部塞ぐ。
    /// </summary>
    public sealed class LanternSeal : MonoBehaviour
    {
        [SerializeField] string _label = "赤い霧";
        [SerializeField] FogGate[] _gates;
        [Tooltip("晴れた時の知らせ")]
        [SerializeField] string _openNotice = "赤い霧が晴れていく";
        [SerializeField] FogLantern[] _required;

        bool _open;

        public string Label => _label;
        public string OpenNotice => _openNotice;
        public bool IsOpen => _open;

        /// <summary>仕掛けが動いた時のカットで見る所（最初の霧の門）。</summary>
        public Vector3 ShowcasePoint
        {
            get
            {
                foreach (var g in Gates) if (g != null) return g.transform.position + Vector3.up * 2f;
                return transform.position;
            }
        }
        public FogLantern[] Required => _required ?? System.Array.Empty<FogLantern>();

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string label, string openNotice, FogGate[] gates, FogLantern[] required)
        {
            _label = label; _openNotice = openNotice; _gates = gates; _required = required;
        }

        FogGate[] Gates => _gates ?? System.Array.Empty<FogGate>();

        void Start()
        {
            if (_open) return;
            foreach (var g in Gates) if (g != null) g.SetLocked(true);
        }

        /// <summary>灯った数（知らせに使う）。</summary>
        public int LitCount
        {
            get
            {
                int n = 0;
                foreach (var l in Required) if (l != null && l.IsLit) n++;
                return n;
            }
        }

        /// <summary>条件を確かめて、そろっていれば晴らす。今晴れたら true。</summary>
        public bool Refresh()
        {
            if (_open) return false;
            var lit = new bool[Required.Length];
            for (int i = 0; i < lit.Length; i++) lit[i] = Required[i] != null && Required[i].IsLit;
            if (!LanternMath.AllLit(lit))
            {
                foreach (var g in Gates) if (g != null) g.SetLocked(true);
                return false;
            }
            _open = true;
            foreach (var g in Gates)
            {
                if (g == null) continue;
                g.SetLocked(false);
                g.SetSealed(false); // 晴れて消える
            }
            return true;
        }

        /// <summary>無双モード用：大灯籠の条件を待たずに赤い霧の壁を晴らす（使徒ネブラ撃破と連動）。今晴れたら true。</summary>
        public bool ForceOpen()
        {
            if (_open) return false;
            _open = true;
            foreach (var g in Gates)
            {
                if (g == null) continue;
                g.SetLocked(false);
                g.SetSealed(false);
            }
            return true;
        }
    }
}

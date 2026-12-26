using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章④ 最後のボス「テュポーン」（サメ）との戦いに関わる、嵐側の受け口（FortressPresenter の一部）。
    /// 嵐の目の居座り（TickEye の StormLockWeight）・避雷針／呼び針の雷の知らせ（RodStruck／LureStruck）は本体側の数行で済ませ、
    /// ここには ①技が呼ぶ落雷（CallStrikes）②ボスを倒した後の嵐の収まり（TickStormCleared）だけを置く。
    /// サメの形態・痺れ・甲板の沈みなどの決まりは SharkPresenter（ボスの子スコープ）と SharkLogic.cs の純粋ロジック。
    /// </summary>
    public sealed partial class FortressPresenter
    {
        /// <summary>技が呼んだ落雷の予約（due＝落とす時刻・ground＝地面の位置）。予告の円は時刻が来てから出す。</summary>
        readonly List<(float due, Vector3 ground)> _called = new List<(float, Vector3)>();
        bool _clearedApplied;

        void StartBossHooks()
        {
            _hub.CallStrikes = CallStrikes;
        }

        void DisposeBossHooks()
        {
            if (_hub == null) return;
            _hub.CallStrikes = null;
            _hub.StormLockWeight = 0f;
            _hub.StormClear = false;
            _hub.ElevatedPlayerStrike = 0f;
            _hub.RodStruck = null;
            _hub.LureStruck = null;
        }

        /// <summary>技が雷を呼ぶ：center の周り radius に count 本。1 本ずつ少し遅らせ、どれも 1 秒前に地面へ予告の円が出る。</summary>
        void CallStrikes(Vector3 center, float radius, int count)
        {
            var points = StrikeCallPattern.Points(center, radius, count, _rng);
            float now = Time.time;
            for (int i = 0; i < points.Count; i++)
            {
                // 足元の高さの床へ（海の上なら数えない）。
                if (!RaycastGround(new Vector3(points[i].x, center.y + 20f, points[i].z), out var g)) continue;
                _called.Add((now + StrikeCallPattern.DelayOf(i), g));
            }
        }

        /// <summary>時刻の来た予約を、ふつうの落雷（予告 1 秒 → 命中）として始める。同時に生きる数の上限は予告の円の数まで。</summary>
        void TickCalledStrikes(float now)
        {
            for (int i = _called.Count - 1; i >= 0; i--)
            {
                if (_called[i].due > now) continue;
                int w = AcquireWarning();
                if (w < 0) { if (_called[i].due + 1.5f < now) _called.RemoveAt(i); continue; } // 円が全部使われている間は待つ（1.5 秒で諦める）
                var g = _called[i].ground;
                _strikes.Add(new Strike
                {
                    Kind = StrikeKind.Ground, Index = -1, Start = now, Radius = StrikeSchedule.PlayerRadius + 0.6f,
                    Ground = g, Point = g + Vector3.up * 0.3f, Warning = w,
                });
                _called.RemoveAt(i);
            }
        }

        /// <summary>ボスを倒した：嵐の目の雲を消し、雨を弱め、予約・予告の円を片づける。稲光の頻度はそのまま（遠くで鳴る程度）。</summary>
        void TickStormCleared()
        {
            _hub.StormActive = false;
            if (_clearedApplied) return;
            _clearedApplied = true;
            _called.Clear();
            for (int i = _strikes.Count - 1; i >= 0; i--) { ReleaseWarning(_strikes[i].Warning); _strikes.RemoveAt(i); }
            if (_eye != null) _eye.gameObject.SetActive(false);
            if (_cfg.Rain != null) _cfg.Rain.Intensity = 0.2f;
        }

        /// <summary>嵐が晴れた後でやり直した時：嵐の目の雲を戻す。</summary>
        void ResumeStorm()
        {
            _clearedApplied = false;
            if (_eye != null) _eye.gameObject.SetActive(true);
        }
    }
}

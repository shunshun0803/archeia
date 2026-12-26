using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Navigation
{
    /// <summary>
    /// 地図の「見えた所」（純粋 C#・テスト `NavigationTests`）。地図は最初は何も描かず、歩いた所から少しずつ描き足す。
    ///
    /// 【見える条件】
    ///  ・エリアの輪＝その円の中に入った（＋縁から EnterMargin m 手前）。
    ///  ・道の線分＝線分まで PathRevealRadius m 以内に近づいた（歩いた道とその少し先が見える＝探索の手がかり）。
    ///  ・目印（拠点・灯火台・門・武将）＝見えたエリアの中にある、または MarkerRevealRadius m 以内に近づいた。
    ///    見えたエリアの外の目印でも、近くまで行けば分かる（遠くの光の柱を見て近づくのが探索）。
    /// 【保存】見えたエリア・道・目印は ProgressModel に「地方:a番号 / s番号 / m x,z」で残す＝もう一度来ても地図は描けている。
    /// 地図の要素の番号は ExplorationLayout の並び順（組み立てツールが NavigationView に書く順）と同じ。
    /// </summary>
    public sealed class MapReveal
    {
        public const float EnterMargin = 2f;
        public const float PathRevealRadius = 22f;
        public const float MarkerRevealRadius = 28f;

        readonly Vector4[] _areas;     // x, z, 半径
        readonly Vector4[] _segments;  // x0, z0, x1, z1
        readonly bool[] _areaShown;
        readonly bool[] _segmentShown;
        readonly HashSet<Vector2Int> _markers = new();

        public MapReveal(Vector4[] areas, Vector4[] segments)
        {
            _areas = areas ?? System.Array.Empty<Vector4>();
            _segments = segments ?? System.Array.Empty<Vector4>();
            _areaShown = new bool[_areas.Length];
            _segmentShown = new bool[_segments.Length];
        }

        public IReadOnlyList<bool> AreaShown => _areaShown;
        public IReadOnlyList<bool> SegmentShown => _segmentShown;

        /// <summary>目印の鍵（位置を 1m 単位に丸める＝毎フレーム作り直す目印でも同じ物と分かる）。</summary>
        public static Vector2Int MarkerKey(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));

        /// <summary>保存から戻す（見えていた物を見えた状態に）。</summary>
        public void RestoreArea(int index) { if (index >= 0 && index < _areaShown.Length) _areaShown[index] = true; }
        public void RestoreSegment(int index) { if (index >= 0 && index < _segmentShown.Length) _segmentShown[index] = true; }
        public void RestoreMarker(Vector2Int key) => _markers.Add(key);

        /// <summary>
        /// 地図の全域を見えるようにする（第 5 章の灯台の見晴らし）。新しく見えた輪・道を newAreas / newSegments に入れる（保存用）。何か増えたら true。
        /// </summary>
        public bool RevealAll(List<int> newAreas, List<int> newSegments)
        {
            bool changed = false;
            for (int i = 0; i < _areaShown.Length; i++)
                if (!_areaShown[i]) { _areaShown[i] = true; newAreas?.Add(i); changed = true; }
            for (int i = 0; i < _segmentShown.Length; i++)
                if (!_segmentShown[i]) { _segmentShown[i] = true; newSegments?.Add(i); changed = true; }
            return changed;
        }

        /// <summary>
        /// プレイヤーの位置で見える所を増やす。新しく見えたエリア・道を newAreas / newSegments に入れる（保存用）。何か増えたら true。
        /// </summary>
        public bool Explore(Vector3 player, List<int> newAreas, List<int> newSegments)
        {
            bool changed = false;
            Vector2 p = new Vector2(player.x, player.z);
            for (int i = 0; i < _areas.Length; i++)
            {
                if (_areaShown[i]) continue;
                if (Vector2.Distance(p, new Vector2(_areas[i].x, _areas[i].y)) > _areas[i].z + EnterMargin) continue;
                _areaShown[i] = true;
                newAreas?.Add(i);
                changed = true;
            }
            for (int i = 0; i < _segments.Length; i++)
            {
                if (_segmentShown[i]) continue;
                var s = _segments[i];
                if (DistanceToSegment(p, new Vector2(s.x, s.y), new Vector2(s.z, s.w)) > PathRevealRadius) continue;
                _segmentShown[i] = true;
                newSegments?.Add(i);
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// 目印が分かっているか。分かっていなければ、プレイヤーが近い時はここで分かったことにする（newlyKnown＝保存用）。
        /// </summary>
        public bool IsMarkerKnown(Vector3 marker, Vector3 player, out bool newlyKnown, bool remember = true)
        {
            newlyKnown = false;
            var key = MarkerKey(marker);
            if (remember && _markers.Contains(key)) return true;
            Vector2 m = new Vector2(marker.x, marker.z);
            bool known = Vector2.Distance(m, new Vector2(player.x, player.z)) <= MarkerRevealRadius;
            for (int i = 0; !known && i < _areas.Length; i++)
                if (_areaShown[i] && Vector2.Distance(m, new Vector2(_areas[i].x, _areas[i].y)) <= _areas[i].z) known = true;
            if (!known) return false;
            if (!remember) return true; // 動く目印（武将）は覚えない＝位置が変わるたびに鍵が変わって増え続けるので
            _markers.Add(key);
            newlyKnown = true;
            return true;
        }

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }
    }
}

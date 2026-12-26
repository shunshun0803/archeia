using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Puzzle
{
    /// <summary>
    /// 光の導管の謎解き（第 2 章・鐘楼の島）の光のたどり方（純粋 C#・テスト `LightPuzzleTests`）。
    ///
    /// 【決まり】
    ///  ・光の源から決まった向きへ光がまっすぐ進む（水平面 XZ で考える）。
    ///  ・鏡の台に当たる（光の線が台の中心から HitRadius 以内を通る）と、光はその台が向いている向き（東西南北の 4 つ）へ折れる。
    ///    台が光の来た方（真後ろ）を向いていたら、光はそこで止まる。
    ///  ・封印の結晶に「決まった向きから」当たったら解ける（逆向き・横からは解けない＝近道の台では解けない）。
    ///  ・どこにも当たらなければ MaxLength で消える。同じ台を 2 回通ったら止める（輪になって終わらないように）。
    /// 鏡の向きは 0=北(+Z) 1=東(+X) 2=南(-Z) 3=西(-X)。
    /// </summary>
    public static class LightPathModel
    {
        public const float HitRadius = 1.0f;
        public const float MaxLength = 40f;

        public static Vector2 Dir(int index)
        {
            switch (((index % 4) + 4) % 4)
            {
                case 0: return new Vector2(0f, 1f);
                case 1: return new Vector2(1f, 0f);
                case 2: return new Vector2(0f, -1f);
                default: return new Vector2(-1f, 0f);
            }
        }

        /// <summary>
        /// 光をたどる。points に光の折れ点（源 → 当たった台 … → 終点）を入れ、lit に当たった台の番号を入れる。
        /// 結晶に receiverDir の向きで当たれば true（解けた）。
        /// </summary>
        public static bool Trace(Vector2 source, int sourceDir, IReadOnlyList<Vector2> mirrors, IReadOnlyList<int> mirrorDirs,
                                 Vector2 receiver, int receiverDir, List<Vector2> points, List<int> lit)
        {
            points.Clear();
            lit.Clear();
            Vector2 pos = source;
            int dir = sourceDir;
            points.Add(pos);
            for (int step = 0; step < mirrors.Count + 2; step++)
            {
                Vector2 d = Dir(dir);
                // この向きで一番近く当たる物（台 or 結晶）を探す。
                float best = MaxLength;
                int hitMirror = -1;
                bool hitReceiver = false;
                for (int i = 0; i < mirrors.Count; i++)
                {
                    if (lit.Contains(i)) continue;
                    float t = Along(pos, d, mirrors[i]);
                    if (t > 0.01f && t < best) { best = t; hitMirror = i; hitReceiver = false; }
                }
                float tr = Along(pos, d, receiver);
                if (tr > 0.01f && tr < best) { best = tr; hitReceiver = true; hitMirror = -1; }

                if (hitReceiver)
                {
                    points.Add(receiver);
                    return dir == receiverDir; // 決まった向きから当たった時だけ解ける
                }
                if (hitMirror < 0)
                {
                    points.Add(pos + d * MaxLength);
                    return false;
                }
                pos = mirrors[hitMirror];
                points.Add(pos);
                lit.Add(hitMirror);
                int next = mirrorDirs[hitMirror];
                if (((next - dir) % 4 + 4) % 4 == 2) return false; // 来た方へ返す向き＝光はそこで止まる
                dir = next;
            }
            return false;
        }

        /// <summary>光の線（pos から d 方向）が点 target の HitRadius 以内を通るなら、そこまでの距離。通らなければ -1。</summary>
        static float Along(Vector2 pos, Vector2 d, Vector2 target)
        {
            Vector2 v = target - pos;
            float t = Vector2.Dot(v, d);
            if (t <= 0f) return -1f;
            float side = Mathf.Abs(v.x * d.y - v.y * d.x);
            return side <= HitRadius ? t : -1f;
        }
    }
}

using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// フィールドの「見えない壁」と谷道の中心線を持つエディタの部品（FieldAreasBuilder から呼ぶ）。
    ///
    /// 【見えない壁】中庭とボス部屋の石壁には崩れた所（瓦礫は 1.6m）があり、瓦礫を越えて外へ出られたので、
    /// 石壁の内側を一周する高さ 12m の見えない箱を並べる（中庭＝北の門と東の裏口、ボス部屋＝門だけ空ける）。
    /// それ以外（平原・谷道・森・岩場・塔跡）の外周は崖（ExplorationLayout）が囲むので見えない壁は置かない
    /// （以前は平原の外周・谷道と参道の両脇にも並べていた）。
    /// 壁は専用のレイヤー（"Bounds"）に置く。キャラ（CharacterController）は全レイヤーとぶつかるので止まるが、
    /// ロックオンカメラの障害物判定（Default＋Environment）には入れない＝カメラが見えない壁に押されない。
    ///
    /// 【谷道の中心線】RoadX＝中庭の門から平原へ下りる谷道の中心の x（道の塗り・灯火台の位置に使う）。
    /// </summary>
    internal static class FieldBoundsBuilder
    {
        const string RootName = "FieldBounds";
        internal const string BoundsLayer = "Bounds";
        const float WallHeight = 12f;
        const float WallThickness = 1f;
        const float SegmentLength = 3f;

        /// <summary>平原（雑魚エリア）の中心と外周の半径。群れの湧く範囲（中心 (0,0,0)・半径 24m）を包む。</summary>
        public static readonly Vector3 PlainCenter = new Vector3(0f, 0f, -2f);
        public const float PlainRadius = 34f;

        const float GateOpeningHalfWidth = 3.2f; // 石の門の柱の内側（門の幅 5〜6m）

        /// <summary>一本道の中心の x（z の関数）。谷道は StartAreaBuilder.PathX、平原でなめらかに x=0 へ寄せ、参道は x=0。</summary>
        internal static float RoadX(float z)
        {
            float valleyEnd = StartAreaBuilder.ValleyEndZ;
            if (z <= valleyEnd) return StartAreaBuilder.PathX(z);
            const float joinZ = 6f;
            if (z >= joinZ) return 0f;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(valleyEnd, joinZ, z));
            return Mathf.Lerp(StartAreaBuilder.PathX(valleyEnd), 0f, t);
        }

        internal static void Build(Terrain terrain, int layer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Field Bounds");

            // --- 初期エリア・ボス部屋：石壁の内側を一周（門だけ空ける。石壁には崩れた所があり瓦礫を越えて出られたため） ---
            // 平原・谷道・森などの外周は崖（ExplorationLayout）が囲むので、見えない壁は要らない。
            Vector3 sc = StartAreaBuilder.Center;
            float sr = StartAreaBuilder.WallRadius + 0.6f;
            Ring(terrain, root, sc, sr, 90f, GateOpeningHalfWidth, 0f, 2.2f, layer); // 北の門と東の裏口
            Vector3 bc = BossArenaBuilder.Center;
            float br = BossArenaBuilder.WallRadius + 0.6f;
            Ring(terrain, root, bc, br, BossArenaBuilder.GateDeg, GateOpeningHalfWidth, float.NaN, 0f, layer);
        }

        /// <summary>
        /// 中心 center・半径 radius の輪に沿って見えない壁を並べる。
        /// 角度 openA 度（0=東, 90=北, 270=南）の方向に半幅 openAHalf(m) の出入口を空ける（openB は 2 つ目、NaN なら無し）。
        /// </summary>
        static void Ring(Terrain terrain, Transform root, Vector3 center, float radius, float openA, float openAHalf, float openB,
                         float openBHalf, int layer)
        {
            float aHalfDeg = Mathf.Asin(Mathf.Clamp01(openAHalf / radius)) * Mathf.Rad2Deg;
            float bHalfDeg = float.IsNaN(openB) ? 0f : Mathf.Asin(Mathf.Clamp01(openBHalf / radius)) * Mathf.Rad2Deg;
            int count = Mathf.CeilToInt(2f * Mathf.PI * radius / SegmentLength);
            float step = 360f / count;
            for (int i = 0; i < count; i++)
            {
                float s0 = i * step, s1 = (i + 1) * step;
                // 出入口にかかる区画は、出入口の縁で切りそろえる（縁まで壁が届き、谷道・参道の壁と隙間なくつながる）。
                if (!Clip(ref s0, ref s1, openA, aHalfDeg)) continue;
                if (!float.IsNaN(openB) && !Clip(ref s0, ref s1, openB, bHalfDeg)) continue;
                float a0 = s0 * Mathf.Deg2Rad, a1 = s1 * Mathf.Deg2Rad;
                Vector3 p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Segment(terrain, root, p0, p1, layer);
            }
        }

        /// <summary>
        /// 区画 [s0, s1]（度）から出入口 [open-half, open+half] を取り除く。全部が出入口なら false。
        /// 区画は出入口より十分短いので「両端のどちらかが出入口の中」の場合だけ縁へ寄せればよい。
        /// </summary>
        static bool Clip(ref float s0, ref float s1, float open, float half)
        {
            bool in0 = InOpening(s0, open, half), in1 = InOpening(s1, open, half);
            if (in0 && in1) return false;
            if (in0) s0 = s0 + (half - Mathf.DeltaAngle(open, s0));      // 出入口の右の縁（open+half）へ
            else if (in1) s1 = s1 - (half + Mathf.DeltaAngle(open, s1)); // 出入口の左の縁（open-half）へ
            // 区画の中に出入口がまるごと入っている（区画のほうが長い）場合は、区画を 2 つに割らずに省く（出入口優先）。
            else if (InOpening((s0 + s1) * 0.5f, open, half)) return false;
            return s1 - s0 > 0.01f;
        }

        static bool InOpening(float deg, float openDeg, float halfDeg) => Mathf.Abs(Mathf.DeltaAngle(deg, openDeg)) < halfDeg;

        /// <summary>p0〜p1 を結ぶ見えない壁 1 枚（地面から高さ WallHeight。端を少し重ねて隙間を作らない）。</summary>
        static void Segment(Terrain terrain, Transform root, Vector3 p0, Vector3 p1, int layer)
        {
            Vector3 mid = (p0 + p1) * 0.5f;
            float ground = Mathf.Min(Ground(terrain, p0), Ground(terrain, p1));
            Vector3 d = p1 - p0; d.y = 0f;
            float len = d.magnitude + 0.4f;
            var go = new GameObject("Wall");
            go.transform.SetParent(root, false);
            go.layer = layer;
            go.transform.SetPositionAndRotation(new Vector3(mid.x, ground - 1f + WallHeight * 0.5f, mid.z),
                                                Quaternion.LookRotation(d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward));
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(WallThickness, WallHeight, len);
        }

        static float Ground(Terrain t, Vector3 p) => t.SampleHeight(p) + t.GetPosition().y;
    }
}

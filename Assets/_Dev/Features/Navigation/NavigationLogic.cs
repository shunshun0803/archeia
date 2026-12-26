using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Navigation
{
    /// <summary>道しるべ・地図に出す物の種類（色と形が決まる）。</summary>
    public enum NavKind
    {
        Base,           // 敵の拠点（まだ制圧していない）
        BaseCommander,  // 拠点兵長が出ている拠点（赤く脈打つ）
        BaseCaptured,   // 制圧した拠点（地図だけ）
        General,        // 平原の武将
        BossGate,       // 遺跡（ボス部屋）の門。開くまでは地図に灰色で出すだけ
        BossGateLocked,
        Plain,          // チュートリアルを終えた直後の行き先（平原）
        Bonfire,        // 灯火台（地図だけ）
        BonfireUnlit,
        Storm,          // 第 5 章の嵐の目（地図だけ。動く）
        Captain,        // 第1章の強い隊長
        NextArea,       // 無双：次に向かう広場（エリア・使徒の広場・聖骸）。方角の帯にはいつも出し、門が開いたら画面の矢印も出す
    }

    /// <summary>道しるべ 1 つ分。Arrow＝画面の端の矢印・画面上の印を出すか（地図にはいつも出す）。</summary>
    public readonly struct NavTarget
    {
        public readonly NavKind Kind;
        public readonly Vector3 Position;
        public readonly string Label;
        public readonly bool Arrow;
        /// <summary>2026-11-15 試遊2：次に向かう拠点（未制圧のうちプレイヤーに最も近い所）。矢印を大きく金色に光らせ、ほかの矢印は薄くする。</summary>
        public readonly bool Next;

        public NavTarget(NavKind kind, Vector3 position, string label, bool arrow, bool next = false)
        {
            Kind = kind;
            Position = position;
            Label = label;
            Arrow = arrow;
            Next = next;
        }
    }

    /// <summary>道しるべを決めるための今の状況（Presenter が毎フレーム集める）。</summary>
    public struct NavSituation
    {
        public bool TutorialRunning;   // 初期エリアのチュートリアル中（道しるべは出さない＝目の前の指示に集中）
        public bool PlainEngaged;      // 平原に入って群れが動き出した
        public bool BossUnlocked;      // 全拠点を制圧して門が開いた
        public bool GeneralActive;     // 武将が戦場にいる
        public Vector3 GeneralPosition;
        public Vector3 PlainCenter;
        public bool HasPlain;          // 平原があるシーンか（祠には無い）
        public bool HasGate;
        public Vector3 GatePosition;
        public Vector3 PlayerPosition; // 次の拠点（いちばん近い未制圧）を決めるのに使う
        public bool HasPlayerPosition;
        public bool BossFight;         // 章のボスが現れた（戦闘中・撃破後）。門はもうくぐった後なので矢印を出さない
    }

    /// <summary>
    /// 「今どこへ行けばいいか」を決める純粋関数（テスト可能）。
    ///
    /// 【何に矢印を出すか】無双の「次の目標」は 1 段ずつ変わる：
    ///  チュートリアル中 → 何も出さない／終えたら平原 → 平原に入ったら未制圧の拠点（兵長が出ている所は強調）
    ///  → 武将が降りてきたら武将だけ（拠点の矢印は一騎打ちの邪魔なので隠す）→ 全拠点制圧で遺跡の門。
    /// 制圧した拠点・灯火台・まだ閉じている門は地図にだけ出す（矢印は「今やること」だけに絞る）。
    /// </summary>
    public static class NavObjectives
    {
        public static void Build(in NavSituation s, IReadOnlyList<Vector3> basePositions, IReadOnlyList<BaseCampStatus> baseStatus,
                                 IReadOnlyList<Vector3> bonfirePositions, IReadOnlyList<bool> bonfireLit, List<NavTarget> results)
        {
            results.Clear();
            bool guide = !s.TutorialRunning;

            // 灯火台（地図だけ）。
            for (int i = 0; i < bonfirePositions.Count; i++)
            {
                bool lit = i < bonfireLit.Count && bonfireLit[i];
                results.Add(new NavTarget(lit ? NavKind.Bonfire : NavKind.BonfireUnlit, bonfirePositions[i], "灯火台", false));
            }

            // 次の拠点＝未制圧のうちプレイヤーに最も近い所（制圧の進みを一目で分かるように矢印を強調する）。
            int next = -1;
            if (s.HasPlayerPosition)
            {
                float best = float.MaxValue;
                for (int i = 0; i < basePositions.Count; i++)
                {
                    if (i < baseStatus.Count && baseStatus[i].State == BaseCampState.Captured) continue;
                    var d = basePositions[i] - s.PlayerPosition;
                    d.y = 0f;
                    if (d.sqrMagnitude < best) { best = d.sqrMagnitude; next = i; }
                }
            }

            // 拠点：未制圧には矢印（武将がいる間・門が開いた後は地図だけ）。
            for (int i = 0; i < basePositions.Count; i++)
            {
                BaseCampState state = i < baseStatus.Count ? baseStatus[i].State : BaseCampState.Hostile;
                string name = i < baseStatus.Count ? baseStatus[i].Name : "拠点";
                if (state == BaseCampState.Captured)
                {
                    results.Add(new NavTarget(NavKind.BaseCaptured, basePositions[i], name, false));
                    continue;
                }
                bool arrow = guide && s.PlainEngaged && !s.GeneralActive && !s.BossUnlocked;
                var kind = state == BaseCampState.CommanderOut ? NavKind.BaseCommander : NavKind.Base;
                results.Add(new NavTarget(kind, basePositions[i], name, arrow, i == next));
            }

            if (s.GeneralActive) results.Add(new NavTarget(NavKind.General, s.GeneralPosition, "使徒", guide));

            if (s.HasGate)
            {
                bool open = s.BossUnlocked;
                results.Add(new NavTarget(open ? NavKind.BossGate : NavKind.BossGateLocked, s.GatePosition, "遺跡の門", guide && open && !s.BossFight));
            }

            // チュートリアルを終えて、まだ平原に入っていない：平原の方を指す。
            if (guide && s.HasPlain && !s.PlainEngaged) results.Add(new NavTarget(NavKind.Plain, s.PlainCenter, "平原", true));
        }
    }

    /// <summary>画面の端の矢印の置き場所（純粋関数）。</summary>
    public static class ScreenEdge
    {
        /// <summary>上下左右同じ余白の枠で <see cref="Place(Vector3, Rect, out Vector2, out float)"/>。</summary>
        public static bool Place(Vector3 screenPoint, Vector2 screenSize, float margin, out Vector2 pos, out float angle) =>
            Place(screenPoint, new Rect(margin, margin, screenSize.x - margin * 2f, screenSize.y - margin * 2f), out pos, out angle);

        /// <summary>
        /// screenPoint（Camera.WorldToScreenPoint の結果。z が負＝カメラの後ろ）を、枠 safe に収める。
        /// 枠の中なら true（pos＝そのまま）。外なら false で、pos＝枠の中心から目標の方向へ伸ばした線が枠と交わる点、
        /// angle＝その方向の角度（度。右＝0、上＝90）。枠を上下で非対称にできるのは、上の HP バー・下のボスバーに矢印を重ねないため。
        /// カメラの後ろにある点は WorldToScreenPoint が上下左右反対に写すので、中心を挟んで反転してから扱う
        /// （そのままだと真後ろの目標の矢印が正面を指す）。
        /// </summary>
        public static bool Place(Vector3 screenPoint, Rect safe, out Vector2 pos, out float angle)
        {
            Vector2 center = safe.center;
            Vector2 p = new Vector2(screenPoint.x, screenPoint.y);
            bool behind = screenPoint.z < 0f;
            if (behind) p = center - (p - center);

            Vector2 half = safe.size * 0.5f;
            Vector2 d = p - center;
            if (!behind && Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.y) <= half.y)
            {
                pos = p;
                angle = 90f;
                return true;
            }
            // 真後ろで中央と重なる時は真下を指す（後ろを振り向け）。
            if (d.sqrMagnitude < 1e-4f) d = Vector2.down;
            // 方向 d を、枠（半幅 half）にちょうど届く長さへ縮める：x と y のうち先に枠へ当たる方の比で決まる。
            float sx = Mathf.Abs(d.x) > 1e-4f ? half.x / Mathf.Abs(d.x) : float.MaxValue;
            float sy = Mathf.Abs(d.y) > 1e-4f ? half.y / Mathf.Abs(d.y) : float.MaxValue;
            float s = Mathf.Min(sx, sy);
            // カメラの後ろの点は手前に近いほど d が小さくなり枠の内側に収まることがあるので、必ず枠まで押し出す。
            pos = center + d * s;
            angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            return false;
        }
    }

    /// <summary>地図の座標変換（純粋関数）。北（+Z）が上の固定の地図。</summary>
    public static class MapProjection
    {
        /// <summary>ワールドの水平位置を、地図の中心からのピクセル位置へ（地図は center を中心に半幅 halfExtent(m) を mapHalfPx に写す）。</summary>
        public static Vector2 ToMap(Vector3 world, Vector2 center, float halfExtent, float mapHalfPx)
        {
            float k = halfExtent > 0f ? mapHalfPx / halfExtent : 0f;
            return new Vector2((world.x - center.x) * k, (world.z - center.y) * k);
        }

        /// <summary>地図の枠（半幅 mapHalfPx の正方形）から inset 内側に押し込む（枠の外の物は縁に貼り付ける）。</summary>
        /// <summary>方向 A：地図が丸いダイヤルになったので、円の内側（半径 mapHalfPx−inset）に収める版。</summary>
        public static Vector2 ClampToDial(Vector2 p, float mapHalfPx, float inset)
        {
            float r = Mathf.Max(0f, mapHalfPx - inset);
            return p.magnitude > r ? p.normalized * r : p;
        }

        public static Vector2 ClampToMap(Vector2 p, float mapHalfPx, float inset)
        {
            float h = Mathf.Max(0f, mapHalfPx - inset);
            return new Vector2(Mathf.Clamp(p.x, -h, h), Mathf.Clamp(p.y, -h, h));
        }

        /// <summary>水平な向き（forward）を地図上の回転角（度。上＝0、時計回りが負＝UI の Z 回転）へ。</summary>
        public static float HeadingToUiRotation(Vector3 forward)
        {
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg; // 北＝0、東＝90
            return -yaw;
        }
    }
}

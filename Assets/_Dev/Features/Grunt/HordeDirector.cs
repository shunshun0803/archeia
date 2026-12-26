using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚の群れの監督（純粋 C#）。無双の「囲まれても一度に全員からは殴られない」を作る 2 つの仕組み。
    ///
    /// ①【囲む輪の場所】生きている雑魚を、プレイヤーを中心とした輪の上に等間隔で並べる。
    ///   今いる角度の順に並べ替えてから等間隔の角度を割り当てるので、互いの前を横切らずに輪が広がる。
    ///   輪の半径は数に応じて広げる（円周 ≥ 数 × 間隔）。
    ///
    /// ②【攻撃の番（トークン）】同時に攻撃できるのは MaxAttackers 体だけ。番は「移動中（のけぞり・ダウン中でない）で
    ///   プレイヤーに一番近い雑魚」に、GrantInterval 秒おきに 1 つずつ配る（攻撃のタイミングがずれて順番に来る）。
    ///   攻撃が終わる・被弾で潰されると番は返され、次の雑魚へ回る。
    ///   ソウルライク/無双の「待っている敵は様子を見ていて、順番に斬りかかってくる」定番の作り（Batman Arkham の Freeflow と同じ考え方）。
    /// </summary>
    public sealed class HordeDirector
    {
        public int MaxAttackers = 2;
        public float GrantInterval = 0.6f;
        public float MinRingRadius = 4.5f;
        public float SlotSpacing = 1.6f;

        readonly HashSet<int> _holders = new();
        readonly List<int> _order = new();
        readonly List<int> _removeBuf = new();
        float[] _angles = new float[128];
        readonly AngleComparer _cmp;

        public HordeDirector() { _cmp = new AngleComparer(this); }

        /// <summary>_angles の値で番号を比べる、使い回しの比較器（Sort のたびにラムダを作らないため）。</summary>
        sealed class AngleComparer : IComparer<int>
        {
            readonly HordeDirector _d;
            public AngleComparer(HordeDirector d) { _d = d; }
            public int Compare(int a, int b) => _d._angles[a].CompareTo(_d._angles[b]);
        }
        readonly List<Vector3> _directions = new();

        // 並べ替えの比較器は使い回し、生成は初回だけにする。
        System.Comparison<int> _compareDirection;
        public bool UseVectorOrder;
        float _grantTimer;

        public bool HasToken(int index) => _holders.Contains(index);
        public int AttackerCount => _holders.Count;

        /// <summary>番を返す（攻撃が終わった・潰された・撃破された）。</summary>
        public void Release(int index) => _holders.Remove(index);

        /// <summary>全員の番を回収する（プレイヤーが追跡範囲の外へ出た時）。</summary>
        public void ReleaseAll() => _holders.Clear();

        /// <summary>
        /// プレイヤーが群れの追跡範囲（中心 center・半径 radius の水平の円）の外にいるか。radius が 0 以下なら無制限（常に false）。
        /// 【なぜ要るか】範囲が無いと、群れは谷道を登って灯火台の中庭まで追ってきて、力尽きて復活した直後にまた囲まれた。
        /// </summary>
        public static bool IsBeyondLeash(Vector3 player, Vector3 center, float radius)
        {
            if (radius <= 0f) return false;
            Vector3 d = player - center;
            d.y = 0f;
            return d.sqrMagnitude > radius * radius;
        }

        /// <summary>
        /// 番の配り直し。alive[i] = 生きているか、canAttack[i] = 番を受け取れる状態か（移動中）、distances[i] = プレイヤーまでの距離。
        /// </summary>
        public void UpdateTokens(IReadOnlyList<bool> alive, IReadOnlyList<bool> canAttack, IReadOnlyList<float> distances, float deltaTime)
        {
            // 生きていない者の番は回収。
            // 【最適化】RemoveWhere にラムダを渡すとキャプチャで毎フレーム確保が起きるので、再利用する一時リストに集めて消す。
            _removeBuf.Clear();
            foreach (int h in _holders) if (h >= alive.Count || !alive[h]) _removeBuf.Add(h);
            for (int k = 0; k < _removeBuf.Count; k++) _holders.Remove(_removeBuf[k]);

            _grantTimer -= deltaTime;
            if (_holders.Count >= MaxAttackers || _grantTimer > 0f) return;

            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < alive.Count; i++)
            {
                if (!alive[i] || !canAttack[i] || _holders.Contains(i)) continue;
                if (distances[i] < bestDist) { bestDist = distances[i]; best = i; }
            }
            if (best < 0) return;
            _holders.Add(best);
            _grantTimer = GrantInterval;
        }

        /// <summary>
        /// 輪の場所を計算する。positions = 各雑魚の位置（生きていない者は無視）、結果は slots[i] に書く。
        /// </summary>
        /// <summary>
        /// 輪の場所を今の位置より少し先へずらす角度（ラジアン）。正なら反時計回り（2026-10-21「雑魚の動きも増やして」）。
        /// 0 だと雑魚は輪の自分の場所に着いたら止まって待つだけだった。少しずらし続けると、プレイヤーの周りを横歩きで回り続ける。
        /// </summary>
        public float OrbitLead;

        public void ComputeSlots(Vector3 player, IReadOnlyList<Vector3> positions, IReadOnlyList<bool> alive, IList<Vector3> slots)
        {
            _order.Clear();
            for (int i = 0; i < positions.Count; i++) if (alive[i]) _order.Add(i);
            int n = _order.Count;
            if (n == 0) return;

            // 今いる角度の順に並べる（互いの前を横切らないように）。
            if (UseVectorOrder)
            {
                while (_directions.Count < positions.Count) _directions.Add(Vector3.zero);
                foreach (int i in _order) _directions[i] = positions[i] - player;
                _order.Sort(_compareDirection ??= CompareDirection);
            }
            else
            {
                // 【最適化】比較のたびに Atan2 を 2 回呼ぶ・ラムダで確保する、をやめる：角度を 1 体 1 回だけ先に計算して配列に置き、
                // 使い回す比較器（確保なし）でその値を比べる。並びの結果は同じ。
                if (_angles.Length < positions.Count) _angles = new float[positions.Count * 2];
                for (int k = 0; k < n; k++) _angles[_order[k]] = Angle(player, positions[_order[k]]);
                _order.Sort(_cmp);
            }

            // 半径：円周 ≥ 数 × 間隔。少なければ最小半径。
            float radius = Mathf.Max(MinRingRadius, n * SlotSpacing / (2f * Mathf.PI));
            float step = 2f * Mathf.PI / n;
            // 並びの基準は先頭の今の角度（輪全体がその場で回るだけで、大きく動かない）。
            if (UseVectorOrder)
            {
                var first = _directions[_order[0]];
                Vector3 axis = new Vector3(first.x, 0f, first.z);
                axis = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.right;
                var tangent = new Vector3(-axis.z, 0f, axis.x);
                for (int k = 0; k < n; k++)
                {
                    int index = _order[k];
                    float angle = OrbitLead + k * step
                        + (MusouRunRules.UnitSpread(index, 1) * 2f - 1f) * MusouRunRules.SurroundDegrees * Mathf.Deg2Rad;
                    float distance = radius + (MusouRunRules.UnitSpread(index, 2) * 2f - 1f) * MusouRunRules.SurroundRadius;
                    if (MusouRunRules.UnitSpread(index, 3) < MusouRunRules.WanderShare)
                    {
                        Vector3 outward = positions[index] - player;
                        if (outward.sqrMagnitude > 0.01f)
                            angle = Vector3.SignedAngle(axis, new Vector3(outward.x, 0f, outward.z), Vector3.down) * Mathf.Deg2Rad + OrbitLead * 0.5f;
                        distance += 2f;
                    }
                    slots[index] = player + (axis * Mathf.Cos(angle) + tangent * Mathf.Sin(angle)) * distance;
                }
                return;
            }
            float start = _angles[_order[0]] + OrbitLead;
            for (int k = 0; k < n; k++)
            {
                float a = start + k * step;
                slots[_order[k]] = player + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            }
        }

        int CompareDirection(int a, int b)
        {
            Vector3 left = _directions[a], right = _directions[b];
            int sector = Sector(left).CompareTo(Sector(right));
            if (sector != 0) return sector;
            float cross = left.x * right.z - left.z * right.x;
            return cross > 0f ? -1 : cross < 0f ? 1 : a.CompareTo(b);
        }

        // Atan2 の -π〜π と同じ継ぎ目。ゼロベクトルは正の X と同じ位置に置く。
        static int Sector(Vector3 v) => v.z < 0f ? 0 : v.z == 0f && v.x >= 0f ? 1 : v.z > 0f ? 2 : 3;

        static float Angle(Vector3 center, Vector3 p) => Mathf.Atan2(p.z - center.z, p.x - center.x);
    }
}

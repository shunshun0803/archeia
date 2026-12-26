using System;
using UnityEngine;

namespace TinkerTinker.Tide
{
    /// <summary>水の区画（水平面の長方形。中の水位は区画ごと）。</summary>
    [Serializable]
    public struct TideRegion
    {
        public Vector2 Min; // x, z
        public Vector2 Max;

        public TideRegion(float xMin, float zMin, float xMax, float zMax)
        {
            Min = new Vector2(xMin, zMin);
            Max = new Vector2(xMax, zMax);
        }

        public bool Contains(Vector2 xz) => xz.x >= Min.x && xz.x <= Max.x && xz.y >= Min.y && xz.y <= Max.y;
    }

    /// <summary>潮の設定（高さはワールド座標 m）。</summary>
    [Serializable]
    public struct TideSettings
    {
        [Tooltip("海の水位：満潮／両方の水門を開けた時")]
        public float SeaHigh;
        public float SeaLow;
        [Tooltip("東の船渠の水位：閉じている時（海と同じ）／東の水門を開けた時")]
        public float BasinHigh;
        public float BasinLow;
        [Tooltip("西の運河の水位：閉じている時（海より高く溜めている）／西の水門を開けた時")]
        public float CanalHigh;
        public float CanalLow;
        [Tooltip("水位が動く速さ(m/秒)")]
        public float Speed;
        [Tooltip("東の船渠・西の運河の範囲（この中の水位はそれぞれの区画のもの、外は海）")]
        public TideRegion Basin;
        public TideRegion Canal;
        [Tooltip("これより深い水には入れない(m)＝足元から水面まで")]
        public float DeepThreshold;
        [Tooltip("ボス戦の第 2 形態で潮が満ちる円（x,z＝中心、半径 0 なら満ちない）と、満ちた時の水位(m)")]
        public Vector2 FloodCenter;
        public float FloodRadius;
        public float FloodLevel;
        [Tooltip("true なら形態変化（PhaseShift）の合図では満ちない。ボス自身（第 5 章のサメ：HP 30% で甲板が沈む）が SetFlooded で満たす")]
        public bool FloodManual;
        [Tooltip("浅瀬で足が重くなる深さ(m)。足元の水がこれ以上なら WadeSpeedScale まで遅くなる（その半分の深さから徐々に）")]
        public float WadeDepth;
        [Tooltip("浅瀬での移動速度の倍率（プレイヤーも雑魚も）。0 以下なら 0.85")]
        public float WadeSpeedScale;

        public static TideSettings Default => new TideSettings
        {
            WadeDepth = 0.2f,
            WadeSpeedScale = 0.85f,
            SeaHigh = 0f, SeaLow = -2.6f,
            BasinHigh = 0f, BasinLow = -4.6f,
            CanalHigh = 1.6f, CanalLow = -3.2f,
            Speed = 0.9f,
            DeepThreshold = 1.3f,
        };
    }

    /// <summary>水門の番号（塔ごと）。</summary>
    public enum Sluice
    {
        East = 0, // 造船所：船渠の水を抜く
        West = 1, // 倉庫街：運河の水を抜く（浮き橋が沈む）
    }

    /// <summary>
    /// 潮と水門（純粋 C#・テスト `TideTests`）。第 2 章「水没した港」の謎解きの軸。
    ///
    /// 【決まり】
    ///  ・東の水門を開ける＝東の船渠の水が抜ける（底へ下りられる）。
    ///  ・西の水門を開ける＝西の運河の水が抜ける（運河の底へ行ける。代わりに浮き橋が沈んで鐘楼の島へ渡れない）。
    ///  ・両方開けている間だけ海の潮が引く（市場が乾き、沈んでいた防波堤が現れる＝ボスへの道）。
    ///  ・水門は何度でも開け閉めできる（順番を間違えても詰まない）。開け閉めはセーブに残す（TidePresenter）。
    /// 【水位】目標の高さへ一定の速さで動かす（すぐには変わらない＝水が引いていく様子を見せる）。
    /// 【深み】足元の水の深さ（その場所の水位 − 足の高さ）が DeepThreshold を超えたら入れない（TidePresenter が押し戻す）。
    /// </summary>
    public sealed class TideModel
    {
        readonly bool[] _open = new bool[2];
        TideSettings _s;
        bool _initialized;

        public float SeaLevel { get; private set; }
        public float BasinLevel { get; private set; }
        public float CanalLevel { get; private set; }
        /// <summary>満ちる円（祭殿）の水位。満ちていない時は海の水位（円の中もふつうの海）。</summary>
        public float FloodWaterLevel { get; private set; }
        /// <summary>ボス戦で祭殿に潮が満ちているか（第 2 形態）。</summary>
        public bool Flooded { get; private set; }
        public TideSettings Settings => _s;

        /// <summary>水門の開け閉め・水位の変化の通し番号（表示の更新の合図）。</summary>
        public int Version { get; private set; }

        public void Initialize(in TideSettings settings)
        {
            _s = settings;
            _initialized = true;
            SnapToTargets();
        }

        public bool IsInitialized => _initialized;

        public bool IsOpen(Sluice s) => _open[(int)s];

        /// <summary>水門を開ける／閉める。instant＝保存から戻す時（水位もすぐ合わせる）。</summary>
        public void SetOpen(Sluice s, bool open, bool instant = false)
        {
            if (_open[(int)s] == open && !instant) return;
            _open[(int)s] = open;
            Version++;
            if (instant) SnapToTargets();
        }

        public void Toggle(Sluice s) => SetOpen(s, !IsOpen(s));

        /// <summary>
        /// 祭殿に潮を満たす／引かせる（カニの第 2 形態で満ち、撃破・倒れてやり直しで引く）。instant＝すぐ合わせる。
        /// 満ちる円が無い場面（FloodRadius 0）では何もしない。
        /// </summary>
        public void SetFlooded(bool flooded, bool instant = false)
        {
            if (_s.FloodRadius <= 0f) return;
            if (Flooded == flooded && !instant) return;
            Flooded = flooded;
            Version++;
            if (instant) FloodWaterLevel = FloodTarget;
        }

        float FloodTarget => Flooded ? Mathf.Max(_s.FloodLevel, SeaTarget) : SeaTarget;

        public float SeaTarget => _open[0] && _open[1] ? _s.SeaLow : _s.SeaHigh;
        public float BasinTarget => _open[0] ? _s.BasinLow : _s.BasinHigh;
        public float CanalTarget => _open[1] ? _s.CanalLow : _s.CanalHigh;

        /// <summary>海の潮が引いて防波堤が出ているか（引ききった時）。</summary>
        public bool BreakwaterExposed => Mathf.Approximately(SeaLevel, _s.SeaLow) && SeaTarget == _s.SeaLow;

        public void Tick(float deltaTime)
        {
            if (!_initialized) return;
            float step = Mathf.Max(0.01f, _s.Speed) * deltaTime;
            float sea = Mathf.MoveTowards(SeaLevel, SeaTarget, step);
            float basin = Mathf.MoveTowards(BasinLevel, BasinTarget, step);
            float canal = Mathf.MoveTowards(CanalLevel, CanalTarget, step);
            // 祭殿の潮は満ちる時は速く（1 つの技の間に足元が水に浸かる）、引く時はふつうの速さ。
            float flood = Mathf.MoveTowards(FloodWaterLevel, FloodTarget, step * (Flooded ? 1.6f : 1f));
            if (sea != SeaLevel || basin != BasinLevel || canal != CanalLevel || flood != FloodWaterLevel) Version++;
            SeaLevel = sea;
            BasinLevel = basin;
            CanalLevel = canal;
            FloodWaterLevel = flood;
        }

        void SnapToTargets()
        {
            SeaLevel = SeaTarget;
            BasinLevel = BasinTarget;
            CanalLevel = CanalTarget;
            FloodWaterLevel = FloodTarget;
            Version++;
        }

        /// <summary>その場所（水平面）の水位。船渠・運河の中はそれぞれの水位、外は海。</summary>
        public float LevelAt(Vector3 world)
        {
            var xz = new Vector2(world.x, world.z);
            if (_s.Basin.Contains(xz)) return BasinLevel;
            if (_s.Canal.Contains(xz)) return CanalLevel;
            if (_s.FloodRadius > 0f && (xz - _s.FloodCenter).sqrMagnitude <= _s.FloodRadius * _s.FloodRadius)
                return Mathf.Max(SeaLevel, FloodWaterLevel);
            return SeaLevel;
        }

        /// <summary>足の高さ feetY のこの場所が、入れない深み（足元から水面まで DeepThreshold 超え）か。</summary>
        public bool IsTooDeep(Vector3 world, float feetY) => _initialized && LevelAt(world) - feetY > _s.DeepThreshold;

        /// <summary>足元の水の深さ（水より上なら 0）。</summary>
        public float DepthAt(Vector3 world, float feetY) => Mathf.Max(0f, LevelAt(world) - feetY);

        /// <summary>
        /// 深みに入った時の戻り先：陸地の点（地面の高さ込み）のうち、今の潮で水が maxDepth 未満の所で、from に一番近い点の番号。
        /// 無ければ -1。【なぜ】「最後に立っていた安全な場所」へ戻すと、そこ自体が岩や小物に挟まれた抜けにくい所だった時に
        /// 何度も同じ所へ戻されて進めなくなった（2026-10-05）。組み立てで用意した開けた陸地の点（エリアの中心・道沿い）から選ぶ。
        /// </summary>
        public int NearestLandPoint(Vector3 from, System.Collections.Generic.IReadOnlyList<Vector3> points, float maxDepth = 0.8f)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            if (points == null) return -1;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                if (DepthAt(p, p.y) >= maxDepth) continue; // 今の潮で沈んでいる（満潮の防波堤・水のある船渠など）
                float d = new Vector2(p.x - from.x, p.z - from.z).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// この場所での移動速度の倍率（浅瀬で足が重い＝第 2 章の難しさ。プレイヤーも雑魚も同じ式）。
        /// 水が無ければ 1、足元の水が WadeDepth の半分 → WadeDepth で 1 → WadeSpeedScale へなめらかに落とす
        /// （水際の 1 歩で急に遅くならないように）。潮が引いて市場が乾けば元の速さに戻る。
        /// 【注意】設定は後から足したフィールドなので、古いシーンのコンポーネントでは 0 が入っている → 既定値に置き換える。
        /// </summary>
        public float SpeedScaleAt(Vector3 world, float feetY)
        {
            if (!_initialized) return 1f;
            float wade = _s.WadeDepth > 0f ? _s.WadeDepth : 0.2f;
            float scale = _s.WadeSpeedScale > 0f ? _s.WadeSpeedScale : 0.85f;
            float t = Mathf.InverseLerp(wade * 0.5f, wade, DepthAt(world, feetY));
            return Mathf.Lerp(1f, scale, Mathf.SmoothStep(0f, 1f, t));
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>潮柱の並び方。</summary>
    public enum GeyserPattern
    {
        None,
        Line,  // 正面へ一直線に、手前から順に噴き上がる
        Fan,   // 正面と左右 28° の 3 列
        Rings, // 足元を囲む 2 重の輪（内側 → 外側の順）
    }

    /// <summary>潮柱 1 本（噴き上がる場所と、予告が出てから噴くまでの遅れ）。</summary>
    public readonly struct Geyser
    {
        public readonly Vector3 Position;
        public readonly float Delay;

        public Geyser(Vector3 position, float delay)
        {
            Position = position;
            Delay = delay;
        }
    }

    /// <summary>
    /// 港の武将グラウコスの「潮柱」の配置（純粋関数・テスト `GeyserTests`）。
    ///
    /// 【なぜ】「武将が地味」（2026-10-06）。槍の突きだけでは第 1 章の武将と変わらず、港の武将らしさも無かった。
    ///  地面（浅瀬）を突く技の瞬間、突いた所から海水の柱が順に噴き上がる＝遠くからでも見える派手さと、
    ///  「予告の円 → 少し遅れて噴く」で避け方が読める（列なら横へ、輪なら内側か外側へ）。
    /// 実際の位置は地面の高さに合わせて Presenter が置き、予告（地面の円）・噴き上がり（水柱の光）・当たり判定は Presenter が行う。
    /// </summary>
    public static class GeyserVolley
    {
        /// <summary>柱の間隔(m)・最初の柱までの距離(m)・1 本ごとの遅れ(秒)。拡大率 scale を掛ける（距離のみ）。</summary>
        public const float Spacing = 3f;
        public const float StartDistance = 2.5f;
        public const float StepDelay = 0.12f;
        /// <summary>扇の左右の角度(°)。</summary>
        public const float FanDegrees = 28f;
        /// <summary>輪の半径(m)と、外側の輪の遅れ(秒)。</summary>
        public const float InnerRing = 5f;
        public const float OuterRing = 9f;
        public const float OuterRingDelay = 0.45f;

        public static void Build(GeyserPattern pattern, int count, Vector3 origin, Vector3 forward, float scale, List<Geyser> into)
        {
            into.Clear();
            if (pattern == GeyserPattern.None || count <= 0) return;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            switch (pattern)
            {
                case GeyserPattern.Line:
                    AddLine(origin, forward, count, scale, into);
                    break;
                case GeyserPattern.Fan:
                    AddLine(origin, Quaternion.Euler(0f, -FanDegrees, 0f) * forward, count, scale, into);
                    AddLine(origin, forward, count, scale, into);
                    AddLine(origin, Quaternion.Euler(0f, FanDegrees, 0f) * forward, count, scale, into);
                    break;
                case GeyserPattern.Rings:
                    AddRing(origin, forward, count, InnerRing * scale, 0f, 0f, into);
                    AddRing(origin, forward, count, OuterRing * scale, 180f / count, OuterRingDelay, into);
                    break;
            }
        }

        static void AddLine(Vector3 origin, Vector3 dir, int count, float scale, List<Geyser> into)
        {
            for (int i = 0; i < count; i++)
                into.Add(new Geyser(origin + dir * (StartDistance + i * Spacing) * scale, i * StepDelay));
        }

        static void AddRing(Vector3 origin, Vector3 forward, int count, float radius, float offsetDeg, float delay, List<Geyser> into)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, offsetDeg + i * 360f / count, 0f) * forward;
                into.Add(new Geyser(origin + dir * radius, delay));
            }
        }
    }
}

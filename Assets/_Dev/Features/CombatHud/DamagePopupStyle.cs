using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.CombatHud
{
    /// <summary>ダメージ数値ポップアップの種類。</summary>
    public enum DamagePopupKind
    {
        Normal,    // 通常攻撃
        Heavy,     // 強攻撃・吹き飛ばし
        Skill,     // 技・スキル・無双乱舞
        Deathblow, // 致命の一撃（ラストライツ）・とどめの組み
        Dot,       // 炎上などの継続ダメージ
    }

    /// <summary>
    /// ダメージ数値ポップアップの見た目と、無双の撃破マイルストーン（50 / 100 / 150 ... K.O.）を決める純粋 C# ルール。
    /// 攻撃の種類に応じて色・サイズ・跳ね幅を変え、祝福で火力が上がった実感と大技の爽快感を視覚化する。
    /// </summary>
    public static class DamagePopupStyle
    {
        static readonly int[] MusouMilestones = { 100, 300, 500, 1000 };
        static readonly int[] KillMilestones = { 50, 100, 150, 200, 300, 500, 750, 1000 };

        /// <summary>当たり情報からポップアップの種類を決める。</summary>
        public static DamagePopupKind ResolveKind(HitInfo hit)
        {
            if (hit.Deathblow || hit.Execution) return DamagePopupKind.Deathblow;
            if (hit.NoReaction) return DamagePopupKind.Dot;
            if (hit.Technique) return DamagePopupKind.Skill;
            if (hit.Heavy || hit.Launch) return DamagePopupKind.Heavy;
            return DamagePopupKind.Normal;
        }

        /// <summary>種類ごとの表示色。</summary>
        public static Color ColorOf(DamagePopupKind kind) => kind switch
        {
            DamagePopupKind.Deathblow => new Color(1f, 0.38f, 0.25f, 1f), // 緋金（致命の一撃）
            DamagePopupKind.Skill => new Color(0.58f, 0.93f, 1f, 1f),     // 蒼白の光（技・スキル）
            DamagePopupKind.Heavy => new Color(1f, 0.80f, 0.36f, 1f),     // 暖かな琥珀金（強攻撃）
            DamagePopupKind.Dot => new Color(1f, 0.56f, 0.30f, 0.92f),    // 炎上の橙
            _ => new Color(0.96f, 0.97f, 0.99f, 1f),                      // 白銀（通常）
        };

        /// <summary>種類ごとの基本フォントサイズ（1920x1080 基準）。</summary>
        public static int FontSizeOf(DamagePopupKind kind) => kind switch
        {
            DamagePopupKind.Deathblow => 54,
            DamagePopupKind.Skill => 38,
            DamagePopupKind.Heavy => 34,
            DamagePopupKind.Dot => 22,
            _ => 27,
        };

        /// <summary>出現直後の最大拡大率（バネのように跳ねて縮む）。</summary>
        public static float PeakScaleOf(DamagePopupKind kind) => kind switch
        {
            DamagePopupKind.Deathblow => 1.55f,
            DamagePopupKind.Skill => 1.35f,
            DamagePopupKind.Heavy => 1.28f,
            DamagePopupKind.Dot => 1.05f,
            _ => 1.18f,
        };

        /// <summary>表示時間（秒）。</summary>
        public static float DurationOf(DamagePopupKind kind) => kind switch
        {
            DamagePopupKind.Deathblow => 1.05f,
            DamagePopupKind.Skill => 0.78f,
            DamagePopupKind.Heavy => 0.72f,
            DamagePopupKind.Dot => 0.52f,
            _ => 0.62f,
        };

        /// <summary>表示文字列（致命の一撃は「!」付きで強調）。</summary>
        public static string Format(float damage, DamagePopupKind kind)
        {
            int v = Mathf.Max(1, Mathf.RoundToInt(damage));
            return kind == DamagePopupKind.Deathblow ? $"{v}!" : v.ToString();
        }

        /// <summary>撃破数がマイルストーン（50 / 100 / 150 ...）をまたいだ瞬間に true と到達値を返す。</summary>
        public static bool TryKillMilestone(int prevKills, int curKills, out int milestone, bool musou = false)
        {
            var limits = musou ? MusouMilestones : KillMilestones;
            milestone = 0;
            if (curKills <= prevKills) return false;
            for (int i = 0; i < limits.Length; i++)
            {
                int m = limits[i];
                if (prevKills < m && curKills >= m)
                {
                    milestone = m;
                    return true;
                }
            }
            return false;
        }
    }
}

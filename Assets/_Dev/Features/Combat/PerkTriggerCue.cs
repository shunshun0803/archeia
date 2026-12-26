using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 祝福由来の効果・攻撃が発動した瞬間の合図（CombatEventHub.PerkTriggers）。
    /// PerkPresenter が受けて左下プロック通知（最大 3 行）を出し、Major=true の大発動は
    /// LifeFlamePresenter の中央バナーへも連動する。
    /// </summary>
    public readonly struct PerkTriggerCue
    {
        public readonly int PerkId;
        public readonly string Title;
        public readonly string Detail;
        public readonly Color Accent;
        public readonly bool Major;

        public PerkTriggerCue(int perkId, string title, string detail, Color accent, bool major = false)
        {
            PerkId = perkId;
            Title = title ?? "";
            Detail = detail ?? "";
            Accent = accent;
            Major = major;
        }
    }

    /// <summary>現在アクティブになっている継続バフ・スタック型祝福のバッジ 1 件（左下 HUD に常時点灯）。</summary>
    public readonly struct PerkBadgeState
    {
        public readonly string Label;
        public readonly Color Accent;

        public PerkBadgeState(string label, Color accent)
        {
            Label = label ?? "";
            Accent = accent;
        }
    }
}

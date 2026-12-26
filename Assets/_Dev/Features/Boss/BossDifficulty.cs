using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// シーンに保存された BossSettings に DifficultyTuning のボス強化を重ねる純粋関数（2026-11-18「ボスをもっと攻撃的に」）。
    /// なぜ関数に分けるか：BossView.Settings（HP 倍率と同じ場所）から呼ぶだけで全ボス・機騎士に効き、
    /// 元のアセット・シーンの値は書き換えない（毎回元の値から計算＝何度呼んでも同じ結果）。EditMode テストで倍率を確かめられる。
    /// </summary>
    public static class BossDifficulty
    {
        public static BossSettings Apply(BossSettings s)
        {
            s.MaxHp *= DifficultyTuning.BossHpScale;
            // 攻撃力：0 以下は「等倍」扱いなので、先に 1 へ直してから倍率を掛ける。
            s.AttackPower = (s.AttackPower > 0f ? s.AttackPower : 1f) * DifficultyTuning.BossDamageScale;
            // 様子見は短く（休まず攻める）。
            s.ObserveSeconds *= DifficultyTuning.BossObserveScale;
            // 隙・クールダウン・連携は実行時の専用フィールドへ（モデルが読む）。
            s.RecoveryScale = DifficultyTuning.BossRecoveryScale;
            s.CooldownScale = DifficultyTuning.BossCooldownScale;
            s.FollowUpBonus = DifficultyTuning.BossFollowUpBonus;
            s.FollowUpCap = DifficultyTuning.BossFollowUpCap;
            // 踏み込みは大きく（既存の LungeScale に重ねる）。
            s.LungeScale = (s.LungeScale > 0f ? s.LungeScale : 1f) * DifficultyTuning.BossLungeScale;
            // 行動・攻撃速度の高速化（HP を増やさず行動で強くする）。
            s.BaseSpeed = (s.BaseSpeed > 0f ? s.BaseSpeed : 1f) * DifficultyTuning.BossSpeedScale;
            if (s.Phase2Speed > 0f) s.Phase2Speed *= DifficultyTuning.BossSpeedScale;
            // 見た目（予告円・VFX）と当たり判定が完全一致する範囲技を拡大する（物理当たり判定は見かけ以上に膨らませない）。
            if (s.LandingBlastRadius > 0f) s.LandingBlastRadius *= DifficultyTuning.BossBlastRadiusScale;
            if (s.LeapBlastRadius > 0f) s.LeapBlastRadius *= DifficultyTuning.BossBlastRadiusScale;
            if (s.GeyserRadius > 0f) s.GeyserRadius *= DifficultyTuning.BossBlastRadiusScale;
            // ディレイ攻撃・遠距離急接近ダッシュ・攻撃後バックステップ離脱を有効化して読みづらく手強くする。
            s.DelayBonus = DifficultyTuning.BossDelayBonus;
            s.ChaseDashScale = DifficultyTuning.BossChaseDashScale;
            s.PostAttackRetreatChance = DifficultyTuning.BossPostAttackRetreatChance;
            return s;
        }
    }
}

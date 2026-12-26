using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Boss.EditorTools;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>第4・5章の比較指標を、組み立てで使う値と同じ難度式で確かめる。</summary>
    public sealed class ChapterBalanceTests
    {
        [TestCase(SnakeBuilder.BalanceHp, SnakeBuilder.BalanceAttack)]
        [TestCase(SharkBuilder.BalanceHp, SharkBuilder.BalanceAttack)]
        public void TunedBosses_StayWithinReferenceBudget(float hp, float power)
        {
            var source = BossSettings.Default;
            source.MaxHp = hp;
            source.AttackPower = power;
            var settings = BossDifficulty.Apply(source);

            // 祝福強化＋HP 2 倍（BossHpScale 1.8）前提での比較指標
            float minutes = settings.MaxHp / 7f / 60f;
            float damage = 20f * settings.AttackPower * DifficultyTuning.EnemyDamageToPlayerScale;
            Assert.That(minutes, Is.InRange(4.0f, 8.5f));
            Assert.That(Mathf.CeilToInt(100f / damage), Is.InRange(4, 7));
        }
    }
}

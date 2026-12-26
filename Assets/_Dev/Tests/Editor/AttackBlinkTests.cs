using NUnit.Framework;
using System.Collections.Generic;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 2026-11-18 の調整：攻撃の自動ブリンク（狙う敵の選び方・ブリンクかスライドか）、薙ぎ払いの範囲、ボスの強化倍率。
    /// 判断はどれも純粋関数なので Unity の物理なしで確かめられる。
    /// </summary>
    public class AttackBlinkTests
    {
        static readonly AttackBlinkSettings S = AttackBlinkSettings.Default;
        static List<Vector3> L(params Vector3[] v) => new List<Vector3>(v);

        [Test]
        public void SettingsDefaultsAreTheAgreedOnes()
        {
            Assert.AreEqual(8f, S.BlinkRange); Assert.AreEqual(2.5f, S.MagnetRange);
            Assert.AreEqual(70f, S.Angle); Assert.AreEqual(0.1f, S.BlinkSeconds, 1e-5f);
        }

        [Test]
        public void FarEnemyInFrontBlinksToStopDistance()
        {
            var d = AttackBlink.Decide(Vector3.forward, L(new Vector3(0, 0, 6f)), -1, S, false);
            Assert.AreEqual(0, d.Index);
            Assert.AreEqual(AttackBlinkKind.Blink, d.Kind);
            Assert.AreEqual(6f - S.StopDistance, d.Distance, 1e-4f);
            Assert.AreEqual(S.BlinkSeconds, d.Seconds, 1e-5f);
        }

        [Test]
        public void NearEnemySlidesInsteadOfBlinking()
        {
            var d = AttackBlink.Decide(Vector3.forward, L(new Vector3(0, 0, 2f)), -1, S, false);
            Assert.AreEqual(AttackBlinkKind.Slide, d.Kind);
            Assert.AreEqual(2f - S.StopDistance, d.Distance, 1e-4f);
        }

        [Test]
        public void AlreadyCloseOnlyFaces()
        {
            var d = AttackBlink.Decide(Vector3.forward, L(new Vector3(0, 0, 1f)), -1, S, false);
            Assert.AreEqual(0, d.Index);
            Assert.AreEqual(AttackBlinkKind.None, d.Kind);
        }

        [Test]
        public void BeyondRangeOrOutsideConeIsIgnored()
        {
            Assert.AreEqual(-1, AttackBlink.Decide(Vector3.forward, L(new Vector3(0, 0, 9f)), -1, S, false).Index);
            Assert.AreEqual(-1, AttackBlink.Decide(Vector3.forward, L(new Vector3(5f, 0, 0)), -1, S, false).Index, "真横は ±70° の外");
            Assert.AreEqual(-1, AttackBlink.Decide(Vector3.forward, L(), -1, S, false).Index);
        }

        [Test]
        public void PrefersTheEnemyInFrontOverANearerOneToTheSide()
        {
            // 0 = 斜め 60° で近い、1 = 正面でやや遠い。点数 = 角度/最大角 + 距離/最大距離 → 正面が勝つ。
            var offs = L(new Vector3(3.4f, 0, 2f), new Vector3(0, 0, 5f));
            Assert.AreEqual(1, AttackBlink.Decide(Vector3.forward, offs, -1, S, false).Index);
        }

        [Test]
        public void LockedTargetWinsEvenBehindTheCone()
        {
            var offs = L(new Vector3(0, 0, 3f), new Vector3(-5f, 0, 0));
            var d = AttackBlink.Decide(Vector3.forward, offs, 1, S, false);
            Assert.AreEqual(1, d.Index);
            Assert.AreEqual(AttackBlinkKind.Blink, d.Kind);
        }

        [Test]
        public void LockedTargetOutOfRangeDoesNothing()
        {
            Assert.AreEqual(-1, AttackBlink.Decide(Vector3.forward, L(new Vector3(0, 0, 12f)), 0, S, false).Index);
        }

        [Test]
        public void AirborneNeverBlinksOnlyShortSlide()
        {
            var d = AttackBlink.Decide(Vector3.forward, L(new Vector3(0, 0, 6f)), -1, S, true);
            Assert.AreEqual(AttackBlinkKind.Slide, d.Kind);
            Assert.LessOrEqual(d.Distance, S.MagnetRange - S.StopDistance + 1e-4f);
        }

        [Test]
        public void WallClampStopsBeforeTheWall()
        {
            Assert.AreEqual(5f, AttackBlink.ClampToWall(5f, float.PositiveInfinity, 0.05f), 1e-5f);
            Assert.AreEqual(1.95f, AttackBlink.ClampToWall(5f, 2f, 0.05f), 1e-5f);
            Assert.AreEqual(0f, AttackBlink.ClampToWall(5f, 0.02f, 0.05f), 1e-5f, "壁に張り付いていれば動かない");
            Assert.AreEqual(1f, AttackBlink.ClampToWall(1f, 3f, 0.05f), 1e-5f, "空きが十分なら元の距離");
        }

        // ---- 薙ぎ払いの範囲（見た目に合わせて絞った）
        [Test]
        public void CrowdSweepIsTightenedRegardlessOfSceneValues()
        {
            var old = new PlayerCrowdSettings { ArcRadius = 4.8f, ArcHalfAngle = 100f, FinisherRadius = 6.5f, FinisherHalfAngle = 180f, SkillRangeScale = 1.35f, ShowSwingArc = true };
            var t = old.Tuned();
            // 2026-11-28：雑魚に無双できないという試遊を受けて 6.0m/±130°・締め 8.0m/全周へ広げた。
            Assert.AreEqual(6.0f, t.ArcRadius); Assert.AreEqual(130f, t.ArcHalfAngle);
            Assert.AreEqual(8.0f, t.FinisherRadius); Assert.AreEqual(180f, t.FinisherHalfAngle);
            Assert.AreEqual(1.1f, t.SkillRangeScale, 1e-5f);
            Assert.IsTrue(t.ShowSwingArc, "三日月の ON/OFF はシーンの値のまま");
            Assert.AreEqual(6.0f, PlayerCrowdSettings.Default.ArcRadius);
        }

        // ---- ボスの強化
        [Test]
        public void BossDifficultyScalesTheAgreedFields()
        {
            var b = BossSettings.Default;
            var a = BossDifficulty.Apply(b);
            Assert.AreEqual(b.MaxHp * DifficultyTuning.BossHpScale, a.MaxHp, 1e-3f);
            Assert.AreEqual(b.AttackPower * 1.2f, a.AttackPower, 1e-4f);
            Assert.AreEqual(b.ObserveSeconds.x * 0.50f, a.ObserveSeconds.x, 1e-5f);
            Assert.AreEqual(b.ObserveSeconds.y * 0.50f, a.ObserveSeconds.y, 1e-5f);
            Assert.AreEqual(0.68f, a.RecoveryScale, 1e-5f);
            Assert.AreEqual(0.65f, a.CooldownScale, 1e-5f);
            Assert.AreEqual(0.25f, a.FollowUpBonus, 1e-5f);
            Assert.AreEqual(0.95f, a.FollowUpCap, 1e-5f);
            Assert.AreEqual(1.20f, a.LungeScale / (b.LungeScale > 0f ? b.LungeScale : 1f), 1e-5f);
            Assert.AreEqual(DifficultyTuning.BossDelayBonus, a.DelayBonus, 1e-5f);
            Assert.AreEqual(DifficultyTuning.BossChaseDashScale, a.ChaseDashScale, 1e-5f);
            Assert.AreEqual(DifficultyTuning.BossPostAttackRetreatChance, a.PostAttackRetreatChance, 1e-5f);
        }

        [Test]
        public void BossDifficultyIsIdempotentFromTheSameSource()
        {
            var b = BossSettings.Default;
            Assert.AreEqual(BossDifficulty.Apply(b).AttackPower, BossDifficulty.Apply(b).AttackPower);
            b.AttackPower = 0f; // 0 は等倍扱い
            Assert.AreEqual(1.2f, BossDifficulty.Apply(b).AttackPower, 1e-5f);
        }

        [Test]
        public void BossDifficultyConstantsAreTheAgreedOnes()
        {
            Assert.AreEqual(1.2f, DifficultyTuning.BossDamageScale); Assert.AreEqual(0.50f, DifficultyTuning.BossObserveScale);
            Assert.AreEqual(0.68f, DifficultyTuning.BossRecoveryScale); Assert.AreEqual(0.65f, DifficultyTuning.BossCooldownScale);
            Assert.AreEqual(1.0f, DifficultyTuning.BossHitboxRadiusScale); Assert.AreEqual(1.20f, DifficultyTuning.BossLungeScale);
            Assert.AreEqual(1.15f, DifficultyTuning.BossSpeedScale); Assert.AreEqual(1.25f, DifficultyTuning.BossBlastRadiusScale);
            // 敵全般 ×1.2 に重なってボスは 1.44、雑魚は 1.2 のまま。
            Assert.AreEqual(1.44f, DifficultyTuning.EnemyDamageToPlayerScale * DifficultyTuning.BossDamageScale, 1e-4f);
        }
    }
}

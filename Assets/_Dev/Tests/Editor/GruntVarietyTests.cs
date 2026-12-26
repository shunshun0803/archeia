using NUnit.Framework;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>雑魚の種類（盾兵・射手・隊長・重装兵）の頭脳の単体テスト。</summary>
    public class GruntVarietyTests
    {
        const float Dt = 0.1f;

        static GruntModel Spawn(GruntSettings s)
        {
            var m = new GruntModel();
            m.Spawn(s);
            return m;
        }

        static void Tick(GruntModel m, float toPlayer, bool token, float nt = -1f) =>
            m.Tick(new GruntSenses(toPlayer, 0f, token, nt), Dt);

        // 攻撃の向き：プレイヤーが敵の正面（+Z 側）から -Z 方向へ斬る。敵は +Z を向いている。
        static readonly Vector3 Facing = Vector3.forward;
        static readonly Vector3 FromFront = Vector3.back;
        static readonly Vector3 FromBehind = Vector3.forward;

        [Test]
        public void Shield_BlocksWeakFrontalHits()
        {
            var m = Spawn(GruntSettings.Shield);
            float hp = m.Hp;
            Assert.AreEqual(GruntHitResult.Blocked, m.Hit(10f, FromFront, false, false, Facing), "正面の通常攻撃は弾く");
            Assert.AreEqual(hp, m.Hp, "弾いたらダメージ無し");
            Assert.AreEqual(GruntState.Move, m.State, "のけぞらない");
        }

        [Test]
        public void Shield_BrokenByHeavyHitOrLaunch_HitFromBehind()
        {
            var m = Spawn(GruntSettings.Shield);
            Assert.AreEqual(GruntHitResult.GuardBreak, m.Hit(14f, FromFront, false, false, Facing), "強い一撃は盾ごと崩す（HP 16 の盾兵＝崩して 2 残る）");
            Assert.AreEqual(GruntState.GuardBroken, m.State);
            Assert.AreEqual(GruntHitResult.Hit, m.Hit(10f, FromFront, false, false, Facing), "崩れている間は正面でも当たる");

            var b = Spawn(GruntSettings.Shield);
            Assert.AreEqual(GruntHitResult.Hit, b.Hit(10f, FromBehind, false, false, Facing), "後ろからは弾けない");

            var c = Spawn(GruntSettings.Shield);
            Assert.AreEqual(GruntHitResult.Hit, c.Hit(8f, FromFront, false, true, Facing), "吹き飛ばす一撃（蹴り・スキル）は弾けない");
            Assert.AreEqual(GruntState.Launched, c.State);
        }

        [Test]
        public void Archer_CastsAndFiresOnceWithToken()
        {
            var s = GruntSettings.Archer;
            var m = Spawn(s);
            Assert.IsTrue(m.IsRanged);
            Tick(m, 25f, true);
            Assert.AreEqual(GruntState.Move, m.State, "遠すぎると近づく");
            Tick(m, 12f, true);
            Assert.AreEqual(GruntState.Cast, m.State, "撃てる距離で溜め始める");
            Assert.IsTrue(m.Charging);
            Tick(m, 12f, true, s.FirePoint - 0.1f);
            Assert.IsFalse(m.ConsumeFire(), "まだ放たない");
            Tick(m, 12f, true, s.FirePoint + 0.01f);
            Assert.IsTrue(m.ConsumeFire(), "放つ");
            Assert.IsFalse(m.Charging);
            Tick(m, 12f, true, s.FirePoint + 0.05f);
            Assert.IsFalse(m.ConsumeFire(), "1 回だけ");
            Tick(m, 12f, true, s.CastEndPoint + 0.01f);
            Assert.AreEqual(GruntState.Recover, m.State, "撃ったら休む");
        }

        [Test]
        public void Captain_NoPoise_SuperArmorOnlyHeavyHitsFlinch()
        {
            // 2026-11-16 試遊「分隊長とかの体幹はいらない」：体幹ゲージ廃止。軽い一撃ではのけぞらず、強攻撃・技・吹き飛ばしだけがのけぞらせる。
            var s = GruntSettings.Captain;
            Assert.AreEqual(0f, s.Poise, "体幹は無い");
            Assert.IsTrue(s.SuperArmor);
            var m = Spawn(s);
            Assert.AreEqual(0f, m.MaxPoise);
            float hp = m.Hp;
            m.Hit(10f, FromFront, false, false, Vector3.zero);
            Assert.AreEqual(GruntState.Move, m.State, "軽い一撃ではのけぞらない");
            Assert.AreEqual(10f, hp - m.Hp, 1e-3f, "ダメージは普通に入る");
            for (int i = 0; i < 20; i++) m.Hit(50f, FromFront, false, false, Vector3.zero);
            Assert.AreNotEqual(GruntState.Down, m.State, "何度殴っても体幹で崩れてダウンしない");
            Assert.IsFalse(m.CanExecute, "ラストライト（組み）の機会は無い");

            var h = Spawn(s);
            h.Hit(10f, FromFront, false, false, Vector3.zero, heavy: true);
            Assert.AreEqual(GruntState.Flinch, h.State, "強攻撃ではのけぞる");
            var t = Spawn(s);
            t.Hit(10f, FromFront, false, false, Vector3.zero, technique: true);
            Assert.AreEqual(GruntState.Flinch, t.State, "技ではのけぞる");
            var l = Spawn(s);
            l.Hit(10f, FromFront, false, true, Vector3.zero);
            Assert.AreEqual(GruntState.Flinch, l.State, "吹き飛ばす一撃はのけぞる（吹き飛ばず転がし続けない）");
        }

        [Test]
        public void Heavy_GreatShieldBlocksEvenHeavyFrontalHits_ButChipsPoise()
        {
            var m = Spawn(GruntSettings.Heavy);
            float hp = m.Hp;
            Assert.AreEqual(GruntHitResult.Blocked, m.Hit(10f, FromFront, false, false, Facing), "正面の通常攻撃は受け止める");
            Assert.AreEqual(GruntHitResult.Blocked, m.Hit(20f, FromFront, false, false, Facing), "強攻撃でも受け止める（盾兵と違う）");
            Assert.AreEqual(hp, m.Hp, "受け止めたらダメージ無し");
            Assert.AreEqual(GruntState.Move, m.State);
            Assert.AreEqual(GruntSettings.Heavy.Poise - 30f * GruntModel.PoiseDamageScale, m.PoiseValue, 1e-3f, "受け止めるたびに体幹が削れる");
        }

        [Test]
        public void Heavy_PoiseBrokenByBlocks_StaggersAndTakesExtraDamage_ThenRecovers()
        {
            var s = GruntSettings.Heavy;
            var m = Spawn(s);
            m.Hit(20f, FromFront, false, false, Facing);
            m.Hit(20f, FromFront, false, false, Facing);
            m.Hit(20f, FromFront, false, false, Facing); // 試遊2：体勢減りを 0.6 倍にしたので受け止める数を増やした
            Assert.AreEqual(GruntHitResult.GuardBreak, m.Hit(16f, FromFront, false, false, Facing), "体幹を削り切ると盾ごと崩れる");
            Assert.AreEqual(GruntState.GuardBroken, m.State);
            float hp = m.Hp;
            Assert.AreEqual(GruntHitResult.Hit, m.Hit(10f, FromFront, false, false, Facing), "よろめきの間は正面でも通る");
            Assert.AreEqual(hp - 10f * s.DownDamageMultiplier, m.Hp, 1e-3f, "よろめきの間は被ダメ倍率");
            Assert.AreEqual(GruntState.GuardBroken, m.State, "普通の一撃でよろめきが途切れない");
            for (int i = 0; i < 40; i++) Tick(m, 5f, false);
            Assert.AreEqual(GruntState.Move, m.State, "立て直す");
            Assert.AreEqual(s.Poise, m.PoiseValue, 1e-3f, "立て直したら体幹は満タン");
            Assert.AreEqual(GruntHitResult.Blocked, m.Hit(10f, FromFront, false, false, Facing), "また受け止める");
        }

        [Test]
        public void Heavy_TechniquesLaunchesAndFlanksGetThrough_WithSuperArmor()
        {
            var a = Spawn(GruntSettings.Heavy);
            float hp = a.Hp;
            Assert.AreEqual(GruntHitResult.Hit, a.Hit(15f, FromFront, false, false, Facing, technique: true), "技は大盾を貫く");
            Assert.AreEqual(hp - 15f, a.Hp, 1e-3f);
            Assert.AreEqual(GruntState.Move, a.State, "体幹があるうちはのけぞらない");

            var b = Spawn(GruntSettings.Heavy);
            Assert.AreEqual(GruntHitResult.Hit, b.Hit(10f, FromBehind, false, false, Facing), "後ろからは通る");

            var c = Spawn(GruntSettings.Heavy);
            Assert.AreEqual(GruntHitResult.Hit, c.Hit(8f, FromFront, false, true, Facing), "吹き飛ばす一撃も通る");
            Assert.AreEqual(GruntSettings.Heavy.Poise - 16f * GruntModel.PoiseDamageScale, c.PoiseValue, 1e-3f, "吹き飛ばす一撃は体幹を倍削る");
        }

        // ---- 雷槍兵（第 5 章）

        [Test]
        public void StormSpear_LongReachChargedFasterAndHarder_ButOtherwiseAnOrdinaryGrunt()
        {
            var s = GruntSettings.StormSpear;
            Assert.IsTrue(s.IsStormSpear);
            Assert.Greater(s.AttackRange, GruntSettings.Default.AttackRange, "槍は剣兵より間合いが長い");
            Assert.Greater(s.StrikeDistance, GruntSettings.Default.StrikeDistance);
            Assert.Greater(s.ChargedSpeedScale, 1f, "帯電中は速い");
            Assert.Greater(s.ChargedDamageScale, 1f, "帯電中は痛い");
            Assert.IsFalse(GruntSettings.Default.IsStormSpear, "剣兵は帯電しない");
            // 章の難しさを掛けても、帯電の性格は残る。
            var hard = s.Harder(1.7f, 1.45f, 0.76f);
            Assert.IsTrue(hard.IsStormSpear);
            Assert.AreEqual(s.MaxHp, hard.MaxHp, 1e-3f, "ふつうの雑魚の HP は章の難しさで増やさない（2026-11-28）");
        }

        [Test]
        public void StormSpear_LightningChainKillsInOneHit_AndWaterKillsToo()
        {
            // 落雷の連鎖・海への転落は「とても大きなダメージ」の一撃で倒す（HP が章の難しさで増えても一撃）。
            var m = Spawn(GruntSettings.StormSpear.Harder(1.7f, 1.45f, 0.76f));
            Assert.IsTrue(m.IsAlive);
            m.Hit(99999f, FromFront, false, false, Vector3.zero, false, true, TinkerTinker.Combat.HitShape.Shock, true);
            Assert.IsFalse(m.IsAlive, "連鎖の雷で一撃");
        }
    }
}

using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 難度調整（2026-11-18）：DifficultyTuning の倍率が使う場所に効いていることと、
    /// 通常コンボの 3 段目が「間に合わなかった連打」でも出ること（段送りの猶予）の確認。
    /// </summary>
    public class DifficultyTuningTests
    {
        [Test]
        public void SpiritGainIsScaled()
        {
            var s = PlayerResourceSettings.Default;
            var r = new PlayerResourceModel();
            r.Reset(s);
            r.Spend(1, s); // 70 になる
            float before = r.Spirit.CurrentValue;
            r.OnHitLanded(true, false, s);
            Assert.AreEqual(s.SpiritPerHit * DifficultyTuning.SpiritGainScale, r.Spirit.CurrentValue - before, 1e-4f);
            r.Dispose();
        }

        [Test]
        public void MusouAndSpecialGainAreScaled()
        {
            var s = PlayerResourceSettings.Default;
            var r = new PlayerResourceModel();
            r.Reset(s);
            r.OnHitLanded(false, false, s);
            Assert.AreEqual(s.MusouPerHit * DifficultyTuning.MusouGainScale, r.Musou.CurrentValue, 1e-4f);
            r.AddSpecialOnHit(s);
            Assert.AreEqual(s.PerHit * DifficultyTuning.SpecialGaugeGainScale, r.Special.CurrentValue, 1e-4f);
            r.Dispose();
        }

        [Test]
        public void MusouGain_VsGrunts_IsNotScaledDown_ButVsBossesIs()
        {
            var s = PlayerResourceSettings.Default;
            var crowd = new PlayerResourceModel();
            var boss = new PlayerResourceModel();
            crowd.Reset(s);
            boss.Reset(s);
            crowd.OnHitLanded(false, false, s, vsCrowd: true);
            boss.OnHitLanded(false, false, s, vsCrowd: false);
            Assert.AreEqual(s.MusouPerHit * DifficultyTuning.MusouGainScaleVsCrowd, crowd.Musou.CurrentValue, 1e-4f);
            Assert.AreEqual(1f, DifficultyTuning.MusouGainScaleVsCrowd, 1e-5f, "雑魚は等倍（2026-11-28）");
            Assert.Greater(crowd.Musou.CurrentValue, boss.Musou.CurrentValue, "ボスへの当たりは 0.75 倍のまま");
            crowd.Dispose();
            boss.Dispose();
        }

        [Test]
        public void OrdinaryGrunts_DieInTwoNormalHits_AtAnyChapter()
        {
            // 通常攻撃 1 発 = 10（1 段目）× PlayerDamageScale。章の難しさ（Harder）を掛けても、ふつうの雑魚の HP は増えない。
            float hit = 10f * DifficultyTuning.PlayerDamageScale;
            var chapters = new[] { (1f, 1f, 1f), (1.3f, 1.3f, 0.85f), (1.45f, 1.35f, 0.8f), (1.6f, 1.4f, 0.78f), (1.4f, 1.2f, 0.85f) };
            var ordinary = new[]
            {
                TinkerTinker.Grunt.GruntSettings.Default, TinkerTinker.Grunt.GruntSettings.Shield, TinkerTinker.Grunt.GruntSettings.Archer,
                TinkerTinker.Grunt.GruntSettings.Diver, TinkerTinker.Grunt.GruntSettings.Shade, TinkerTinker.Grunt.GruntSettings.StormSpear,
            };
            foreach (var (hp, dmg, rec) in chapters)
                foreach (var g in ordinary)
                {
                    var h = g.Harder(hp, dmg, rec);
                    Assert.LessOrEqual(h.MaxHp, hit * 2f + 1e-3f, $"通常攻撃 2 発で倒れる（hp 倍率 {hp}）");
                    Assert.LessOrEqual(h.Damage, g.Damage * TinkerTinker.Grunt.GruntSettings.MaxChapterDamageScale + 1e-3f, "攻撃力の上げ幅は 1.2 倍まで");
                }
        }

        [Test]
        public void StrongGrunts_StillGetTougherPerChapter()
        {
            foreach (var g in new[] { TinkerTinker.Grunt.GruntSettings.Heavy, TinkerTinker.Grunt.GruntSettings.Captain })
            {
                Assert.IsTrue(g.IsStrongType);
                Assert.AreEqual(g.MaxHp * 1.6f, g.Harder(1.6f, 1.4f, 0.78f).MaxHp, 1e-3f, "隊長・兵長・重装兵は章ごとに硬くなる");
            }
            Assert.IsFalse(TinkerTinker.Grunt.GruntSettings.Default.IsStrongType);
            Assert.AreEqual(1.15f, TinkerTinker.Grunt.GruntSettings.StormSpear.ChargedDamageScale, 1e-5f);
        }

        [Test]
        public void TuningValuesAreTheAgreedOnes()
        {
            Assert.AreEqual(1.8f, DifficultyTuning.BossHpScale, 1e-5f);
            Assert.AreEqual(0.75f, DifficultyTuning.MusouGainScale, 1e-5f);
            Assert.AreEqual(0.75f, DifficultyTuning.SpiritGainScale, 1e-5f);
            Assert.AreEqual(0.75f, DifficultyTuning.SpecialGaugeGainScale, 1e-5f);
            Assert.AreEqual(0.68f, DifficultyTuning.SpecialDamageScale, 1e-5f);
            Assert.AreEqual(0.85f, DifficultyTuning.PlayerDamageScale, 1e-5f);
            Assert.AreEqual(0.85f, DifficultyTuning.BossPoiseDamageScale, 1e-5f);
            Assert.AreEqual(1.2f, DifficultyTuning.EnemyDamageToPlayerScale, 1e-5f);
        }

        // ---- 3 段目の猶予：2 段目の途中で終了点を越えるほど遅い連打でも、続けて押せば 3 段目から始まる。

        PlayerModel _m;
        void Tick(bool attack, float nt)
        {
            _m.Tick(Vector3.zero, 0f, false, attack, nt, false, -1f, Vector3.forward, 0, -1f, false, Vector3.zero, true,
                    PlayerMoveSettings.Default, PlayerAttackSettings.Default, PlayerEvadeSettings.Default, PlayerGuardSettings.Default,
                    PlayerSkillSettings.Default, 0.1f);
        }

        [Test]
        public void SlowTapStillReachesThirdStep()
        {
            _m = new PlayerModel();
            var a = PlayerAttackSettings.Default;
            Tick(true, -1f);                                   // 1 段目
            Tick(true, 0.1f);                                  // 2 段目を先行入力
            Tick(false, a.ChainPoint1to2 + 0.01f);             // → 2 段目
            Assert.AreEqual(2, _m.AttackStep.CurrentValue);
            // 3 段目の入力が間に合わず、2 段目が終了点まで進んでしまう。
            Tick(false, a.EndPointNormalized + 0.01f);
            Assert.AreEqual(0, _m.AttackStep.CurrentValue, "入力が無ければコンボは終わる（操作は返る）");
            // 猶予（0.35 秒）の中で押す → 新しい 1 段目ではなく 3 段目。
            Tick(true, -1f);
            Assert.AreEqual(3, _m.AttackStep.CurrentValue, "遅れた 3 段目の入力は続きの段から");
            _m.Dispose();
        }

        [Test]
        public void ResumeExpiresAfterGrace()
        {
            _m = new PlayerModel();
            var a = PlayerAttackSettings.Default;
            Tick(true, -1f);
            Tick(true, 0.1f);
            Tick(false, a.ChainPoint1to2 + 0.01f);
            Tick(false, a.EndPointNormalized + 0.01f);
            for (int i = 0; i < 5; i++) Tick(false, -1f); // 0.5 秒（猶予 0.35 秒を過ぎる）
            Tick(true, -1f);
            Assert.AreEqual(1, _m.AttackStep.CurrentValue, "猶予を過ぎたら普通に 1 段目から");
            _m.Dispose();
        }
    }
}

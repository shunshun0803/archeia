using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 体勢（体幹）の溜まりにくさ（2026-11-16 試遊 4「ラストライツが 1 戦に 3〜4 回出る」→ 1〜2 回）の単体テスト。
    /// 削りの倍率・ダウン明けの軽減・回復の倍率・パリィの削りは倍率の対象外、を確かめる。
    /// </summary>
    public class BossPoiseTuningTests
    {
        const float Dt = 0.1f;
        BossSettings _s;
        BossModel _model;

        static List<BossAttackDefinition> Moves() => new()
        {
            new BossAttackDefinition
            {
                Name = "Claw", StateName = "Attack1", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 60),
                Weight = 1, TrackUntil = 0.3f, TrackTurnSpeed = 180, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "ClawR", Window = new Vector2(0.4f, 0.6f), Damage = 20 } },
            },
        };

        [SetUp]
        public void SetUp()
        {
            _s = BossSettings.Default;
            _s.ObserveSeconds = new Vector2(0.2f, 0.2f);
            _s.FlightChance = 0f;
            _s.EntranceFromSky = false;
            _s.StrafeChance = 0f;
            _s.MaxPoise = 100f;
            _s.PoiseRegenDelay = 3f;
            _s.PoiseRegenPerSecond = 10f;
        }

        void Start()
        {
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Tick(3f, 0f);          // 近づかれて咆哮
            Tick(3f, 0f, 0.95f);   // 様子見へ
        }

        [TearDown]
        public void TearDown() => _model?.Dispose();

        void Tick(float distance, float angle, float nt = -1f) => _model.Tick(new BossSenses(distance, angle, nt), Dt);

        [Test]
        public void PoiseDamageScale_ReducesPoiseLoss()
        {
            _s.PoiseDamageScale = 0.55f;
            Start();
            _model.ApplyDamage(1f, 20f);
            Assert.AreEqual(100f - 11f, _model.Poise.CurrentValue, 1e-3f, "20 の削りが 0.55 倍の 11");
        }

        [Test]
        public void PoiseDamageScale_ZeroMeansUnscaled_ForOldSerializedScenes()
        {
            _s.PoiseDamageScale = 0f; // 後付けフィールドの 0 初期化
            Start();
            _model.ApplyDamage(1f, 20f);
            Assert.AreEqual(80f, _model.Poise.CurrentValue, 1e-3f);
        }

        [Test]
        public void Parry_PoiseLossIsNotScaled()
        {
            _s.PoiseDamageScale = 0.55f;
            Start();
            _model.ApplyParried();
            Assert.AreEqual(100f - 100f * BossModel.ParryPoiseRatio, _model.Poise.CurrentValue, 1e-3f, "パリィの削りは倍率の対象外");
        }

        [Test]
        public void AfterKnockdown_PoiseLossIsHalvedForTwelveSeconds()
        {
            _s.PoiseDamageScale = 1f;
            _s.PostKnockdownSeconds = 12f;
            _s.PostKnockdownPoiseScale = 0.5f;
            Start();
            _model.ApplyDamage(1f, 100f); // 一撃でダウン
            Assert.AreEqual(BossState.KnockdownStart, _model.State.CurrentValue);
            Tick(3f, 0f, 0.96f);
            for (int i = 0; i < 40; i++) Tick(3f, 0f);
            Tick(3f, 0f, 0.96f); // 起き上がり
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);

            float grownMax = _model.CurrentMaxPoise; // 1 回ブレイク後は 145
            _model.ApplyDamage(1f, 20f);
            Assert.AreEqual(grownMax - 10f, _model.Poise.CurrentValue, 1e-3f, "ダウン明けは 20 の削りが半分の 10");

            for (int i = 0; i < 130; i++) _model.Tick(new BossSenses(30f, 0f, -1f), Dt); // 13 秒経過（遠くで様子見のまま）
            Assert.AreEqual(grownMax, _model.Poise.CurrentValue, 1e-3f, "回復して満タン");
            _model.ApplyDamage(1f, 20f);
            Assert.AreEqual(grownMax - 20f, _model.Poise.CurrentValue, 1e-3f, "12 秒たてば等倍に戻る");
        }

        [Test]
        public void PoiseRegenMultiplier_RecoversFaster()
        {
            _s.PoiseRegenMultiplier = 2.5f;
            Start();
            _model.ApplyDamage(1f, 50f);
            for (int i = 0; i < 31; i++) Tick(30f, 0f); // 遅延 3 秒を過ぎるまで
            float afterDelay = _model.Poise.CurrentValue;
            for (int i = 0; i < 10; i++) Tick(30f, 0f); // さらに 1 秒
            Assert.AreEqual(25f, _model.Poise.CurrentValue - afterDelay, 1.5f, "毎秒 10 × 2.5 倍 ≒ 25 戻る");
        }
    }
}

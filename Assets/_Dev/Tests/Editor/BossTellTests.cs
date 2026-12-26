using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>読みやすい予備動作（当てる部位の光り）とフェイント（振りかぶりの途中で別の技へ）の単体テスト。</summary>
    public class BossTellTests
    {
        const float Dt = 0.05f;
        BossSettings _s;
        BossModel _model;

        // 0 = 爪（当たり 0.5〜0.6、ClipLength 2 秒）、1 = 尾（当たり 0.5〜0.6）。どちらも正面・近距離で出せる。
        static List<BossAttackDefinition> Moves() => new()
        {
            new BossAttackDefinition
            {
                Name = "Claw", StateName = "Attack1", ClipLength = 2f, Range = new Vector2(0, 6), Angle = new Vector2(0, 180),
                Weight = 1, TrackUntil = 0.4f, TrackTurnSpeed = 180, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "ClawR", Window = new Vector2(0.5f, 0.6f), Damage = 20 } },
            },
            new BossAttackDefinition
            {
                Name = "Tail", StateName = "Attack6", ClipLength = 2f, Range = new Vector2(0, 6), Angle = new Vector2(0, 180),
                Weight = 1, TrackUntil = 0.4f, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "Tail", Window = new Vector2(0.5f, 0.6f), Damage = 15 } },
            },
        };

        void Make(float flinchDamage, int seed)
        {
            _s = BossSettings.Default;
            _s.ObserveSeconds = new Vector2(0.1f, 0.1f);
            _s.FlightChance = 0f;
            _s.EntranceFromSky = false;
            _s.StrafeChance = 0f;
            _s.FollowUpChance = 0f;
            _s.FlinchDamage = flinchDamage; // >0 ＝機騎士（フェイントする）
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: seed);
            _model.Tick(new BossSenses(3f, 0f, -1f), Dt);
            _model.Tick(new BossSenses(3f, 0f, 0.95f), Dt);
        }

        [TearDown]
        public void TearDown() => _model?.Dispose();

        /// <summary>技が始まるまで進める（様子見 → 技）。</summary>
        void UntilAttack()
        {
            for (int i = 0; i < 40 && _model.State.CurrentValue != BossState.Attack; i++) _model.Tick(new BossSenses(3f, 0f, -1f), Dt);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue);
        }

        [Test]
        public void Glint_FiresJustBeforeFirstHitWindow()
        {
            Make(0f, 1); // 大きなボスの第 1 形態＝フェイントしない
            UntilAttack();
            int g = _model.GlintSerial;
            _model.Tick(new BossSenses(3f, 0f, 0.2f), Dt);
            Assert.AreEqual(g, _model.GlintSerial, "まだ早い");
            // 予告の残り秒：進捗 0.2 → 当たり 0.5 まで 0.3 ×（2 秒のクリップ ÷ 速さ 1.2）＝ 0.5 秒。
            Assert.AreEqual(0.5f, _model.FirstHitIn, 0.02f, "最初の当たりまでの残り秒（予告の扇・光の玉の満ち具合）");
            // 0.45 秒前＝2 秒のクリップ（速さ 1.2 倍）で進捗 0.27 前 → 0.5 − 0.27 ≒ 0.23 以降で光る。
            _model.Tick(new BossSenses(3f, 0f, 0.42f), Dt);
            Assert.AreEqual(g + 1, _model.GlintSerial, "当たる少し前に光る");
            Assert.IsFalse(string.IsNullOrEmpty(_model.GlintPart), "光る部位＝最初の当たり区間の部位");
            _model.Tick(new BossSenses(3f, 0f, 0.45f), Dt);
            Assert.AreEqual(g + 1, _model.GlintSerial, "1 つの技で 1 回だけ");
        }

        [Test]
        public void Feint_SwitchesToAnotherMove_WithoutGlint()
        {
            // 機騎士はフェイントする。何回か技を出して、フェイントが入った技を見つける。
            bool found = false;
            for (int seed = 1; seed < 60 && !found; seed++)
            {
                _model?.Dispose();
                Make(18f, seed);
                UntilAttack();
                if (!_model.IsFeintPlanned) continue;
                found = true;
                int first = _model.CurrentAttackIndex;
                int serial = _model.AttackSerial;
                int g = _model.GlintSerial;
                _model.Tick(new BossSenses(3f, 0f, 0.1f), Dt);
                _model.Tick(new BossSenses(3f, 0f, 0.3f), Dt); // 振りかぶり（TrackUntil 0.4）の 6 割を越えた
                Assert.AreEqual(serial + 1, _model.AttackSerial, "別の技に切り替わる");
                Assert.AreNotEqual(first, _model.CurrentAttackIndex);
                Assert.AreEqual(g, _model.GlintSerial, "フェイントした技は光らない");
                Assert.IsFalse(_model.IsFeintPlanned, "切り替えた先の技はフェイントしない");
            }
            Assert.IsTrue(found, "機騎士はいずれフェイントする");
        }

        [Test]
        public void BigBoss_Phase1_NeverFeints()
        {
            for (int seed = 1; seed < 30; seed++)
            {
                _model?.Dispose();
                Make(0f, seed);
                UntilAttack();
                Assert.IsFalse(_model.IsFeintPlanned);
            }
        }
    }
}

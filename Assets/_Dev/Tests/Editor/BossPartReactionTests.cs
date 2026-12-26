using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>ボスの部位の反応（頭への重い一撃でよろける・脚を斬り続けると転ぶ）と、食らい判定の名前からの部位の判別の単体テスト。</summary>
    public class BossPartReactionTests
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
            _s.ObserveSeconds = new Vector2(5f, 5f); // 様子見のまま（技を出さない）
            _s.FlightChance = 0f;
            _s.EntranceFromSky = false;
            _s.StrafeChance = 0f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            _model.Tick(new BossSenses(3f, 0f, -1f), Dt);    // 咆哮
            _model.Tick(new BossSenses(3f, 0f, 0.95f), Dt);  // 様子見へ
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        [Test]
        public void PartFromName_MatchesBossHurtboxes()
        {
            Assert.AreEqual(HurtboxPart.Head, Hurtbox.PartFromName("Hurt_Head"));
            Assert.AreEqual(HurtboxPart.Head, Hurtbox.PartFromName("Hurtbox_Neck"));
            Assert.AreEqual(HurtboxPart.Leg, Hurtbox.PartFromName("Hurtbox_LegL"));
            Assert.AreEqual(HurtboxPart.Leg, Hurtbox.PartFromName("Hurtbox_ArmR"), "竜の前脚");
            Assert.AreEqual(HurtboxPart.Leg, Hurtbox.PartFromName("Hurt_Claws_l9"), "カニの脚の付け根");
            Assert.AreEqual(HurtboxPart.Leg, Hurtbox.PartFromName("Hurt_ThighL"));
            Assert.AreEqual(HurtboxPart.Arm, Hurtbox.PartFromName("Hurt_ClawR"), "カニの大きな爪は腕");
            Assert.AreEqual(HurtboxPart.Arm, Hurtbox.PartFromName("Hurt_HandL"));
            Assert.AreEqual(HurtboxPart.Tail, Hurtbox.PartFromName("Hurt_tail_main6"));
            Assert.AreEqual(HurtboxPart.Body, Hurtbox.PartFromName("Hurtbox"));
            Assert.AreEqual(HurtboxPart.Body, Hurtbox.PartFromName("Hurt_Chest"));
        }

        [Test]
        public void Head_StrongHitsStagger_WithCooldown()
        {
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
            float hit = _s.MaxHp * BossModel.HeadStaggerRatio / 1.6f / 3f + 0.01f; // 強い一撃 3 発で溜まる量
            Assert.AreEqual(BossPartReaction.None, _model.ApplyPartHit(HurtboxPart.Head, hit, true));
            Assert.AreEqual(BossPartReaction.None, _model.ApplyPartHit(HurtboxPart.Head, hit, true));
            Assert.AreEqual(BossPartReaction.HeadStagger, _model.ApplyPartHit(HurtboxPart.Head, hit, true), "頭に重い一撃が溜まるとよろける");
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimStagger, _model.Animation);
            for (int i = 0; i < 3; i++) Assert.AreEqual(BossPartReaction.None, _model.ApplyPartHit(HurtboxPart.Head, hit * 3f, true), "すぐには続けてよろけない");
        }

        [Test]
        public void Leg_RepeatedHitsTrip()
        {
            float hit = _s.MaxHp * BossModel.LegTripRatio / 5f + 0.01f;
            for (int i = 0; i < 4; i++) Assert.AreEqual(BossPartReaction.None, _model.ApplyPartHit(HurtboxPart.Leg, hit, false));
            Assert.AreEqual(BossPartReaction.LegTrip, _model.ApplyPartHit(HurtboxPart.Leg, hit, false), "脚を斬り続けると転ぶ");
            Assert.IsTrue(_model.IsKnockedDown, "転倒＝ダウン（灯葬の好機）");
        }

        [Test]
        public void Leg_BuildDecaysWhenNotHit()
        {
            float hit = _s.MaxHp * BossModel.LegTripRatio * 0.8f;
            _model.ApplyPartHit(HurtboxPart.Leg, hit, false);
            for (int i = 0; i < 200; i++) _model.Tick(new BossSenses(3f, 0f, -1f), Dt); // 20 秒斬られない
            Assert.Less(_model.LegBuildRatio, 0.1f, "斬られなくなると溜まりが抜ける");
        }

        [Test]
        public void Body_And_Tail_DoNothing()
        {
            Assert.AreEqual(BossPartReaction.None, _model.ApplyPartHit(HurtboxPart.Body, _s.MaxHp, true));
            Assert.AreEqual(BossPartReaction.None, _model.ApplyPartHit(HurtboxPart.Tail, _s.MaxHp, true));
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
        }
    }
}

using NUnit.Framework;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 雑魚の動きの幅（2026-10-21「雑魚の動きも増やして」）：避ける・斬った後に下がる・飛び込み斬り・輪を回す。
    /// くじ（Roll）を固定して、確率で決まる動きを決め打ちで確かめる。
    /// </summary>
    public class GruntMoveVarietyTests
    {
        const float Dt = 0.1f;
        GruntSettings _s;
        GruntModel _m;

        [SetUp]
        public void SetUp()
        {
            _s = GruntSettings.Default;
            _m = new GruntModel();
            _m.Spawn(_s);
        }

        void Tick(float toPlayer, bool token, float nt = -1f, bool threatened = false, float roll = 1f) =>
            _m.Tick(new GruntSenses(toPlayer, 0.2f, token, nt, 0f, false, true, threatened, roll), Dt);

        [Test]
        public void Dodge_WhenThreatenedAndLucky_JumpsAwayThenCoolsDown()
        {
            Tick(2.5f, false, threatened: true, roll: 0.05f);
            Assert.AreEqual(GruntState.Dodge, _m.State, "近くで振りかぶられ、くじに当たれば避ける");
            Assert.AreEqual(GruntModel.AnimDodgeB, _m.Animation, "くじが小さいほど後ろへ");
            Tick(2.5f, false);
            Assert.AreEqual(GruntMoveMode.Away, _m.MoveMode);
            Assert.AreEqual(_s.DodgeSpeed, _m.MoveSpeed);
            for (int i = 0; i < 5; i++) Tick(3f, false);
            Assert.AreEqual(GruntState.Move, _m.State, "跳び終えたら戻る");
            Tick(2.5f, false, threatened: true, roll: 0.05f);
            Assert.AreEqual(GruntState.Move, _m.State, "続けては避けない（DodgeCooldown）");
        }

        [Test]
        public void Dodge_NotWhenUnlucky_OrNotThreatened()
        {
            Tick(2.5f, false, threatened: true, roll: 0.9f);
            Assert.AreEqual(GruntState.Move, _m.State, "くじに外れたら避けない");
            Tick(2.5f, false, threatened: false, roll: 0.01f);
            Assert.AreEqual(GruntState.Move, _m.State, "振りかぶられていなければ避けない");
        }

        [Test]
        public void Dodge_SideDependsOnRoll()
        {
            Tick(2.5f, false, threatened: true, roll: _s.DodgeChance * 0.6f);
            Assert.AreEqual(GruntModel.AnimDodgeL, _m.Animation);
            _m.Spawn(_s);
            Tick(2.5f, false, threatened: true, roll: _s.DodgeChance * 0.9f);
            Assert.AreEqual(GruntModel.AnimDodgeR, _m.Animation);
        }

        [Test]
        public void HeavyAndShield_DoNotDodge()
        {
            _m.Spawn(GruntSettings.Heavy);
            Tick(2.5f, false, threatened: true, roll: 0f);
            Assert.AreEqual(GruntState.Move, _m.State, "重装兵は跳ばない");
            _m.Spawn(GruntSettings.Shield);
            Tick(2.5f, false, threatened: true, roll: 0f);
            Assert.AreEqual(GruntState.Move, _m.State, "盾兵は盾で受ける");
        }

        [Test]
        public void Lunge_FromMidRange_RushesThenStrikesThenRecovers()
        {
            Tick(5f, true, roll: 0.1f);
            Assert.AreEqual(GruntState.Lunge, _m.State, "番が来て少し離れていれば、ときどき飛び込む");
            Tick(5f, true, nt: 0.1f);
            Assert.AreEqual(_s.LungeSpeed, _m.MoveSpeed, "当たり区間の前は一気に突っ込む");
            Tick(1f, true, nt: 0.28f);
            Assert.IsTrue(_m.HitActive, "当たり区間");
            Assert.AreEqual(0f, _m.MoveSpeed, "当たってからは滑らない");
            Tick(1f, true, nt: 0.7f);
            Assert.AreEqual(GruntState.Recover, _m.State);
            Assert.IsTrue(_m.ConsumeReleaseToken(), "終わったら番を返す");
        }

        [Test]
        public void Lunge_NotWhenClose_OrUnlucky()
        {
            Tick(2f, true, roll: 0.1f);
            Assert.AreEqual(GruntState.Attack, _m.State, "近ければふつうに斬る");
            _m.Spawn(_s);
            Tick(5f, true, roll: 0.9f);
            Assert.AreEqual(GruntState.Move, _m.State, "くじに外れたら走って詰める");
        }

        [Test]
        public void Backstep_AfterAttack_WhenLucky()
        {
            Tick(1.5f, true);
            Tick(1.5f, true, nt: 0.8f);
            Assert.AreEqual(GruntState.Recover, _m.State);
            Tick(1.5f, false, roll: 0.05f);
            Assert.AreEqual(GruntState.Dodge, _m.State, "斬った後、くじに当たれば後ろへ跳んで間合いを取る");
            Assert.AreEqual(GruntModel.AnimDodgeB, _m.Animation);
        }

        [Test]
        public void Drop_FromRoof_ArcsDownAndStrikesOnLanding()
        {
            // 屋根の上（プレイヤーより 6m 高い）、水平 5m。
            _m.Tick(new GruntSenses(5f, 0.2f, false, -1f, 0f, false, true, false, 0.1f, 6f, new Vector3(5f, 0f, 0f)), Dt);
            Assert.AreEqual(GruntState.Drop, _m.State, "下を通るプレイヤーへ飛び降りる");
            Assert.IsTrue(_m.Airborne, "空中＝縁から落ちてよい");
            float t = _s.DropSeconds;
            // 放物線の確認：初速で t 秒後に 6m 下・プレイヤーの 1.2m 手前へ。
            Vector3 v0 = _m.KnockVelocity;
            Assert.AreEqual((5f - 1.2f) / t, v0.x, 0.01f);
            Assert.AreEqual(-6f, v0.y * t - 0.5f * 20f * t * t, 0.05f);
            _m.Land();
            Assert.IsTrue(_m.ConsumeDropLanded(), "着地の一撃の合図");
            Assert.AreEqual(GruntState.Recover, _m.State, "着地の後は隙");
            Assert.AreEqual(GruntModel.AnimDropLand, _m.Animation);
        }

        [Test]
        public void Drop_NotWhenLevelOrFar_OrArcher()
        {
            _m.Tick(new GruntSenses(5f, 0.2f, false, -1f, 0f, false, true, false, 0.1f, 0.5f, new Vector3(5f, 0f, 0f)), Dt);
            Assert.AreEqual(GruntState.Move, _m.State, "同じ高さでは飛び降りない");
            _m.Tick(new GruntSenses(20f, 0.2f, false, -1f, 0f, false, true, false, 0.1f, 6f, new Vector3(20f, 0f, 0f)), Dt);
            Assert.AreEqual(GruntState.Move, _m.State, "遠すぎれば飛び降りない");
            _m.Spawn(GruntSettings.Archer);
            _m.Tick(new GruntSenses(5f, 0.2f, false, -1f, 0f, false, true, false, 0.1f, 6f, new Vector3(5f, 0f, 0f)), Dt);
            Assert.AreNotEqual(GruntState.Drop, _m.State, "射手は高い所から撃ち続ける");
        }

        [Test]
        public void Orbit_ShiftsSlotsAroundPlayer()
        {
            var d = new HordeDirector();
            var positions = new System.Collections.Generic.List<Vector3> { new Vector3(3f, 0f, 0f) };
            var alive = new System.Collections.Generic.List<bool> { true };
            var slots = new System.Collections.Generic.List<Vector3> { Vector3.zero };
            d.ComputeSlots(Vector3.zero, positions, alive, slots);
            Vector3 still = slots[0];
            d.OrbitLead = 0.4f;
            d.ComputeSlots(Vector3.zero, positions, alive, slots);
            Assert.Greater(Vector3.Distance(slots[0], still), 0.5f, "輪をずらすと、場所が今の位置より先へ動く＝回り込み続ける");
            Assert.Greater(slots[0].z, 0f, "正の角度は反時計回り");
        }
    }
}

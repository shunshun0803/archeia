using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 雑魚（GruntModel）・群れの監督（HordeDirector）・戦いの進み具合（EncounterModel）の単体テスト。
    /// 実 Animator 無しで、アニメ進捗を手で与えて状態遷移を検証する。
    /// </summary>
    public class GruntTests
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

        void Tick(float toPlayer, float toSlot, bool token, float nt = -1f, float side = 0f) =>
            _m.Tick(new GruntSenses(toPlayer, toSlot, token, nt, side), Dt);

        // ---------------------------------------------------------------- 雑魚

        [Test]
        public void Move_RunsFarWalksNearWaitsAtSlot()
        {
            Tick(10f, 10f, false);
            Assert.AreEqual(GruntModel.AnimRun, _m.Animation, "遠ければ走る");
            Assert.AreEqual(_s.RunSpeed, _m.MoveSpeed);
            Tick(5f, 3f, false);
            Assert.AreEqual(GruntModel.AnimWalk, _m.Animation, "輪の場所が近ければ歩く");
            Tick(5f, 0.2f, false);
            Assert.AreEqual(GruntModel.AnimIdle, _m.Animation, "着いたら待つ");
            Assert.AreEqual(0f, _m.MoveSpeed);
            Assert.Greater(_m.TurnSpeed, 0f, "待っている間もプレイヤーの方を向く");
            Tick(5f, 3f, false, -1f, 0.9f);
            Assert.AreEqual(GruntModel.AnimStrafeR, _m.Animation, "行き先が右なら横歩き");
            Tick(5f, 3f, false, -1f, -0.9f);
            Assert.AreEqual(GruntModel.AnimStrafeL, _m.Animation);
        }

        [Test]
        public void Attack_OnlyWithTokenAndInRange()
        {
            Tick(1.5f, 0.2f, false);
            Assert.AreEqual(GruntState.Move, _m.State, "番が無ければ近くても攻撃しない");
            Tick(5f, 0.2f, true);
            Assert.AreEqual(GruntState.Move, _m.State, "番があっても遠ければ詰める");
            Assert.AreEqual(GruntModel.AnimRun, _m.Animation);
            Tick(1.5f, 0.2f, true);
            Assert.AreEqual(GruntState.Attack, _m.State);

            Tick(1.5f, 0.2f, true, 0.4f);
            Assert.IsTrue(_m.HitActive, "当たり区間");
            Tick(1.5f, 0.2f, true, 0.8f);
            Assert.AreEqual(GruntState.Recover, _m.State);
            Assert.IsTrue(_m.ConsumeReleaseToken(), "攻撃が終わったら番を返す");
            Assert.IsFalse(_m.ConsumeReleaseToken(), "合図は 1 回読んだら消える");
        }

        [Test]
        public void Attack_LungesDuringWindUpUntilStrikeDistance()
        {
            Tick(2.0f, 0.2f, true);
            Assert.AreEqual(GruntState.Attack, _m.State);
            Tick(2.0f, 0.2f, true, 0.1f);
            Assert.Greater(_m.MoveSpeed, 0f, "振りかぶり中は踏み込む（その場で振ると剣先が届かない）");
            Tick(_s.StrikeDistance, 0.2f, true, 0.2f);
            Assert.AreEqual(0f, _m.MoveSpeed, "踏み込みの距離に着いたら止まる");
            Tick(2.0f, 0.2f, true, _s.HitWindow.x + 0.01f);
            Assert.AreEqual(0f, _m.MoveSpeed, "当たり区間に入ったら踏み込まない（振りの最中に滑らない）");
        }

        [Test]
        public void StrikeDistance_FallsBackWhenUnset()
        {
            var s = GruntSettings.Default;
            s.StrikeDistance = 0f; // シーンに保存済みの設定（後から足したフィールドは 0）
            var m = new GruntModel();
            m.Spawn(s);
            Assert.AreEqual(s.AttackRange * 0.5f, m.StrikeStopDistance, 1e-4f);
        }

        [Test]
        public void Leash_OnlyBeyondRadiusAndIgnoresHeight()
        {
            var center = new Vector3(0f, 0f, 0f);
            Assert.IsFalse(HordeDirector.IsBeyondLeash(new Vector3(0f, 0f, -30f), center, 36f), "平原の中は追う");
            Assert.IsTrue(HordeDirector.IsBeyondLeash(new Vector3(0f, 8f, -80f), center, 36f), "灯火台の中庭までは追わない");
            Assert.IsFalse(HordeDirector.IsBeyondLeash(new Vector3(0f, 50f, 10f), center, 36f), "高さは見ない（水平の距離だけ）");
            Assert.IsFalse(HordeDirector.IsBeyondLeash(new Vector3(0f, 0f, -500f), center, 0f), "0 以下は無制限");
        }

        [Test]
        public void Director_ReleaseAllClearsTokens()
        {
            var d = new HordeDirector { MaxAttackers = 2, GrantInterval = 0f };
            var alive = new[] { true, true };
            var can = new[] { true, true };
            var dist = new[] { 2f, 3f };
            d.UpdateTokens(alive, can, dist, 0.1f);
            d.UpdateTokens(alive, can, dist, 0.1f);
            Assert.AreEqual(2, d.AttackerCount);
            d.ReleaseAll();
            Assert.AreEqual(0, d.AttackerCount);
        }

        [Test]
        public void Hit_LightFlinchesHeavyLaunches()
        {
            _m.SetFacing(Vector3.right); // 右を向いている所へ、前（+z）向きに押す一撃＝左から殴られた
            Assert.IsTrue(_m.ApplyHit(5f, Vector3.forward, fromLeft: true));
            Assert.AreEqual(GruntState.Flinch, _m.State);
            Assert.AreEqual("R_Mid_L", _m.Animation, "左から殴られたら左ののけぞり（中段）");
            Assert.Greater(_m.KnockVelocity.z, 0f, "殴られた方向へ押される");

            _m.Spawn(_s);
            _m.ApplyHit(5f, Vector3.forward, false, launch: true);
            Assert.AreEqual(GruntState.Launched, _m.State, "吹き飛ばす一撃（締め・スキル）は威力に関係なく吹き飛ぶ");
            Assert.IsTrue(_m.Airborne);
            Assert.Greater(_m.KnockVelocity.y, 0f, "上へ飛ぶ");
            _m.Land();
            Assert.AreEqual(GruntState.Down, _m.State, "着地したら倒れる");
            for (int i = 0; i < 10; i++) Tick(5f, 1f, false);
            StringAssert.StartsWith("R_Getup", _m.Animation, "少し寝てから起き上がる");
            Tick(5f, 1f, false, 0.5f);
            Assert.AreEqual(GruntState.Down, _m.State, "起き上がりきるまでは倒れたまま");
            Tick(5f, 1f, false, 0.9f);
            Assert.AreEqual(GruntState.Move, _m.State, "起き上がって戦いに戻る");
        }

        [Test]
        public void Hit_InterruptsAttackAndReturnsToken()
        {
            Tick(1.5f, 0.2f, true);
            Assert.AreEqual(GruntState.Attack, _m.State);
            _m.ApplyHit(5f, Vector3.forward, false);
            Assert.AreEqual(GruntState.Flinch, _m.State, "攻撃を潰せる");
            Assert.IsTrue(_m.ConsumeReleaseToken(), "潰されたら番を返す（次の雑魚へ回る）");
        }

        // 反応なしの当たり（炎の継続ダメージ）：HP だけ減り、のけぞり・押し・攻撃の中断・番の返却が起きない。
        [Test]
        public void NoReaction_DamagesWithoutFlinchOrPush()
        {
            float hp = _m.Hp;
            var r = _m.Hit(3f, Vector3.forward, false, false, Vector3.zero, noReaction: true);
            Assert.AreEqual(GruntHitResult.Hit, r);
            Assert.AreEqual(hp - 3f, _m.Hp, 1e-4f, "ダメージは入る");
            Assert.AreEqual(GruntState.Move, _m.State, "のけぞらない");
            Assert.AreEqual(Vector3.zero, _m.KnockVelocity, "押されない");
        }

        [Test]
        public void NoReaction_DoesNotBreakAttackOrToken()
        {
            Tick(1.5f, 0.2f, true);
            Assert.AreEqual(GruntState.Attack, _m.State);
            _m.Hit(3f, Vector3.forward, false, false, Vector3.zero, noReaction: true);
            Assert.AreEqual(GruntState.Attack, _m.State, "攻撃を潰さない");
            Assert.IsFalse(_m.ConsumeReleaseToken(), "番を返さない");
        }

        [Test]
        public void NoReaction_StillDiesNormally()
        {
            var m = new GruntModel();
            m.Spawn(_s);
            m.Hit(_s.MaxHp - 1f, Vector3.forward, false, false, Vector3.zero, noReaction: true);
            Assert.AreEqual(GruntState.Move, m.State, "削っただけではのけぞらない");
            m.Hit(5f, Vector3.forward, false, false, Vector3.zero, noReaction: true);
            Assert.AreEqual(GruntState.Dead, m.State, "最後の 1 回で通常どおり倒れる");
            Assert.IsTrue(m.ConsumeDied(), "撃破の合図は出る（爆発・砕けの検出につながる）");
        }

        [Test]
        public void NoReaction_IgnoresFrontShield()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Shield);
            float hp = m.Hp;
            var r = m.Hit(3f, Vector3.back, false, false, Vector3.forward, noReaction: true);
            Assert.AreEqual(GruntHitResult.Hit, r, "継続ダメージは盾に弾かれない（炎上が途切れない）");
            Assert.AreEqual(hp - 3f, m.Hp, 1e-4f);
        }

        [Test]
        public void Death_LaunchesCountsOnceAndDespawns()
        {
            Assert.IsTrue(_m.ApplyHit(999f, Vector3.forward, false, launch: true));
            Assert.AreEqual(GruntState.Dead, _m.State);
            Assert.IsTrue(_m.Airborne, "吹き飛ばす一撃で倒れたら吹き飛ぶ");
            Assert.IsTrue(_m.ConsumeDied(), "撃破の合図");
            Assert.IsFalse(_m.ConsumeDied(), "撃破は 1 回だけ数える");
            Assert.IsFalse(_m.ApplyHit(10f, Vector3.forward, false), "撃破後は攻撃を受け付けない");

            Tick(5f, 1f, false);
            Assert.Less(_m.KnockVelocity.y, _s.LaunchVelocity.y, "重力で落ちてくる");
            _m.Land();
            bool despawned = false;
            for (int i = 0; i < 40 && !despawned; i++) { Tick(5f, 1f, false); despawned = _m.JustDespawned; }
            Assert.IsTrue(despawned, "倒れてしばらくすると消える（プールへ）");
            Assert.AreEqual(GruntState.Inactive, _m.State);
        }

        [Test]
        public void Hit_TwoNormalHitsKill()
        {
            Assert.IsTrue(_m.ApplyHit(10f, Vector3.forward, false));
            Assert.IsTrue(_m.IsAlive);
            _m.ApplyHit(10f, Vector3.forward, false);
            Assert.AreEqual(GruntState.Dead, _m.State, "無双の雑魚は通常攻撃 2 発で倒れる");
        }

        [Test]
        public void CrowdArc_FrontFanAndFullCircle()
        {
            var o = Vector3.zero; var f = Vector3.forward;
            Assert.IsTrue(CrowdArc.Contains(o, f, new Vector3(0, 0, 3), 3.2f, 80f), "正面");
            Assert.IsTrue(CrowdArc.Contains(o, f, new Vector3(2.5f, 0, 0.5f), 3.2f, 80f), "斜め前");
            Assert.IsFalse(CrowdArc.Contains(o, f, new Vector3(0, 0, -2), 3.2f, 80f), "後ろは当たらない");
            Assert.IsFalse(CrowdArc.Contains(o, f, new Vector3(0, 0, 4), 3.2f, 80f), "遠い");
            Assert.IsTrue(CrowdArc.Contains(o, f, new Vector3(0, 0, -2), 4f, 180f), "全周なら後ろも");
            Assert.IsTrue(CrowdArc.Contains(o, f, new Vector3(0, 5, 2), 3.2f, 80f), "高さは見ない");
        }

        // ---------------------------------------------------------------- 監督

        [Test]
        public void Director_LimitsAttackersAndStaggersGrants()
        {
            var d = new HordeDirector { MaxAttackers = 2, GrantInterval = 0.5f };
            var alive = new List<bool> { true, true, true, true };
            var can = new List<bool> { true, true, true, true };
            var dist = new List<float> { 3f, 1f, 5f, 2f };

            d.UpdateTokens(alive, can, dist, Dt);
            Assert.IsTrue(d.HasToken(1), "一番近い雑魚に最初の番");
            Assert.AreEqual(1, d.AttackerCount);
            d.UpdateTokens(alive, can, dist, Dt);
            Assert.AreEqual(1, d.AttackerCount, "間隔を空けて配る（一斉に斬りかからない）");
            for (int i = 0; i < 5; i++) d.UpdateTokens(alive, can, dist, Dt);
            Assert.AreEqual(2, d.AttackerCount);
            Assert.IsTrue(d.HasToken(3), "次に近い雑魚");
            for (int i = 0; i < 10; i++) d.UpdateTokens(alive, can, dist, Dt);
            Assert.AreEqual(2, d.AttackerCount, "同時に攻撃するのは MaxAttackers まで");

            d.Release(1);
            alive[3] = false; // 撃破
            for (int i = 0; i < 10; i++) d.UpdateTokens(alive, can, dist, Dt);
            Assert.IsFalse(d.HasToken(3), "撃破された雑魚の番は回収");
            Assert.AreEqual(2, d.AttackerCount, "空いた番は次の雑魚へ");
        }

        [Test]
        public void Director_SpreadsSlotsEvenlyAroundPlayer()
        {
            var d = new HordeDirector { MinRingRadius = 4f };
            var player = Vector3.zero;
            var pos = new List<Vector3> { new Vector3(5, 0, 0), new Vector3(5, 0, 1), new Vector3(5, 0, -1), new Vector3(-5, 0, 0) };
            var alive = new List<bool> { true, true, true, true };
            var slots = new List<Vector3> { default, default, default, default };
            d.ComputeSlots(player, pos, alive, slots);
            foreach (var s in slots) Assert.AreEqual(4f, s.magnitude, 1e-3f, "輪の上");
            // 4 体なら 90° おき：どの 2 つも 90° 以上離れている。
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    Assert.GreaterOrEqual(Vector3.Angle(slots[i], slots[j]), 89f);
        }

        // ---------------------------------------------------------------- 進み具合

        [Test]
        public void Encounter_UnlocksBossAtQuota()
        {
            using var e = new EncounterModel();
            e.Begin(3);
            Assert.IsFalse(e.BossUnlocked.CurrentValue);
            e.AddKill(); e.AddKill();
            Assert.IsFalse(e.BossUnlocked.CurrentValue);
            e.AddKill();
            Assert.IsTrue(e.BossUnlocked.CurrentValue, "規定数でボスへの道が開く");
            Assert.AreEqual(3, e.Kills.CurrentValue);

            e.Begin(0);
            Assert.IsTrue(e.BossUnlocked.CurrentValue, "規定数 0 なら最初から開いている");
        }
    }
}

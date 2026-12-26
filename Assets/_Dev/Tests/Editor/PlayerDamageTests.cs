using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// プレイヤーの被弾まわりの単体テスト。
    ///  ・PlayerDamageResolver：死亡中 → 無敵 → ガード → 被弾 の優先順とガードの向き
    ///  ・PlayerHealthModel：ダメージ・死亡・復活
    ///  ・PlayerModel：のけぞり FSM（アクションの打ち切り・入力ロック・終了）、死亡ロック、回避の無敵時間
    ///
    /// 設定（Default）：MaxHp=100 / HitEndPoint=0.35 / 無敵 0.05〜0.45 / ガード半角 70° / 8 割カット / 復活 3 秒。
    /// </summary>
    public class PlayerDamageTests
    {
        const float Dt = 0.1f;

        PlayerDamageSettings _dmg;
        PlayerModel _model;

        [SetUp]
        public void SetUp()
        {
            _dmg = PlayerDamageSettings.Default;
            _model = new PlayerModel();
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(bool attack = false, bool evade = false, float evadeNt = -1f, float hitNt = -1f,
                     Vector3 moveDir = default, bool guard = false, Vector3 root = default)
        {
            return _model.Tick(
                moveDirWorld: moveDir,
                inputMagnitude01: moveDir.sqrMagnitude > 0.0001f ? 1f : 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: -1f,
                evadePressed: evade,
                evadeNormalizedTime: evadeNt,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: guard,
                rootMotionDelta: root,
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: PlayerEvadeSettings.Default,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt,
                hitNormalizedTime: hitNt,
                dmg: _dmg);
        }

        static float Planar(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---------------------------------------------------------------- 判定

        static PlayerHitOutcome Resolve(bool dead, bool invuln, bool guard, Vector3 attackerPos)
        {
            return PlayerDamageResolver.Resolve(dead, invuln, guard, Vector3.zero, Vector3.forward, attackerPos,
                PlayerDamageSettings.Default);
        }

        [Test]
        public void Guard_Cuts6Tenths_AndOnlyHeavyHitsStagger()
        {
            // 2026-11-15 試遊「ガードが強い」：6 割カット、重い一撃（しきい値以上）だけ受けてもよろめく。
            var s = PlayerDamageSettings.Default;
            Assert.AreEqual(0.6f, s.GuardDamageReduction, 1e-4f);
            Assert.IsFalse(PlayerDamageResolver.ShouldBlockStagger(3f, 99f, s), "雑魚の剣を受けてもよろめかない");
            Assert.IsTrue(PlayerDamageResolver.ShouldBlockStagger(10f, 99f, s), "重い一撃は受けてもよろめく");
            Assert.IsFalse(PlayerDamageResolver.ShouldBlockStagger(10f, 0.1f, s), "よろめいた直後は続けてよろめかない");
        }

        [Test]
        public void Flinch_OnlyHeavyHitsAndNotRightAfterAnotherFlinch()
        {
            var s = PlayerDamageSettings.Default;
            Assert.IsFalse(PlayerDamageResolver.ShouldFlinch(3f, 99f, s), "雑魚の剣ではひるまない");
            Assert.IsFalse(PlayerDamageResolver.ShouldFlinch(5f, 99f, s), "射手の光弾でもひるまない");
            Assert.IsTrue(PlayerDamageResolver.ShouldFlinch(10f, 99f, s), "隊長の一撃ではひるむ");
            Assert.IsFalse(PlayerDamageResolver.ShouldFlinch(20f, 0.5f, s), "ひるんだ直後は重い一撃でもひるまない");
            Assert.IsTrue(PlayerDamageResolver.ShouldFlinch(20f, s.FlinchImmuneSeconds, s));
            s.FlinchDamageThreshold = 0f;
            s.FlinchImmuneSeconds = 0f;
            Assert.IsTrue(PlayerDamageResolver.ShouldFlinch(1f, 0f, s), "0 なら全部ひるむ（旧来）");
        }

        [Test]
        public void Resolve_PriorityOrder()
        {
            Vector3 front = new Vector3(0f, 0f, 3f);
            Assert.AreEqual(PlayerHitOutcome.Ignored, Resolve(true, true, true, front), "死亡中は何よりも優先して無視");
            Assert.AreEqual(PlayerHitOutcome.Dodged, Resolve(false, true, true, front), "無敵はガードより優先");
            Assert.AreEqual(PlayerHitOutcome.Blocked, Resolve(false, false, true, front));
            Assert.AreEqual(PlayerHitOutcome.Hit, Resolve(false, false, false, front));
        }

        [Test]
        public void Resolve_GuardOnlyBlocksFromFront()
        {
            Assert.AreEqual(PlayerHitOutcome.Blocked, Resolve(false, false, true, new Vector3(2f, 0f, 2f)), "斜め前(45°)は受けられる");
            Assert.AreEqual(PlayerHitOutcome.Hit, Resolve(false, false, true, new Vector3(3f, 0f, 0f)), "真横(90°)は貫通");
            Assert.AreEqual(PlayerHitOutcome.Hit, Resolve(false, false, true, new Vector3(0f, 0f, -3f)), "背後は貫通");
        }

        [Test]
        public void HitGeometry_ResolveSide()
        {
            Assert.AreEqual(HitGeometry.FromRight, HitGeometry.ResolveSide(Vector3.zero, Vector3.forward, new Vector3(2f, 0f, 1f)));
            Assert.AreEqual(HitGeometry.FromLeft, HitGeometry.ResolveSide(Vector3.zero, Vector3.forward, new Vector3(-2f, 0f, 1f)));
        }

        // ---------------------------------------------------------------- HP

        [Test]
        public void Health_DamageDeathAndRespawn()
        {
            using var health = new PlayerHealthModel();
            health.Reset(_dmg);
            Assert.AreEqual(100f, health.Hp.CurrentValue);

            Assert.AreEqual(30f, health.TakeDamage(30f), 1e-4f, "実際に減った量を返す");
            Assert.IsFalse(health.IsDead.CurrentValue);

            Assert.AreEqual(70f, health.TakeDamage(500f), 1e-4f, "HP より大きいダメージは残り HP ぶんだけ減る");
            Assert.IsTrue(health.IsDead.CurrentValue);
            Assert.AreEqual(0f, health.TakeDamage(10f), "死亡中はダメージを受けない");

            health.Tick(2.9f, _dmg);
            Assert.IsTrue(health.IsDead.CurrentValue);
            health.Tick(0.2f, _dmg);
            Assert.IsFalse(health.IsDead.CurrentValue, "3 秒で復活");
            Assert.AreEqual(100f, health.Hp.CurrentValue, "復活時は満タン");
        }

        // ---------------------------------------------------------------- のけぞり FSM

        [Test]
        public void HitReaction_CancelsComboAndLocksInput()
        {
            Tick(attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue);

            _model.StartHitReaction(HitGeometry.FromLeft);
            Assert.AreEqual(0, _model.AttackStep.CurrentValue, "被弾でコンボを打ち切る");
            Assert.AreEqual(HitGeometry.FromLeft, _model.HitReactDir.CurrentValue);

            // のけぞり中は攻撃・回避・移動入力を受け付けない（移動はルートモーションだけ）。
            Vector3 motion = Tick(attack: true, evade: true, hitNt: 0.1f, moveDir: Vector3.forward);
            Assert.AreEqual(0, _model.AttackStep.CurrentValue);
            Assert.AreEqual(0, _model.EvadeDir.CurrentValue);
            Assert.AreEqual(0f, Planar(motion), 1e-4f);
        }

        [Test]
        public void HitReaction_EndsAtEndPoint()
        {
            _model.StartHitReaction(HitGeometry.FromRight);
            Tick(hitNt: 0.5f);
            Assert.AreEqual(HitGeometry.FromRight, _model.HitReactDir.CurrentValue, "終わりの進捗（軽いのけぞり 0.65）未満はまだのけぞり中");
            Tick(hitNt: 0.7f);
            Assert.AreEqual(0, _model.HitReactDir.CurrentValue, "終わりの進捗を超えたら操作を返す");

            Tick(attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "復帰後はすぐ攻撃できる");
        }

        [Test]
        public void HitReaction_RepeatIncrementsCount()
        {
            _model.StartHitReaction(HitGeometry.FromLeft);
            int first = _model.HitReactionCount;
            _model.StartHitReaction(HitGeometry.FromLeft);
            Assert.AreEqual(first + 1, _model.HitReactionCount, "同じ向きの追撃でも回数が増える（のけぞり直しの合図）");
        }

        [Test]
        public void HitReaction_SafetyValve()
        {
            _model.StartHitReaction(HitGeometry.FromLeft);
            for (int i = 0; i < 25; i++) Tick(hitNt: -1f); // 2.5 秒ずっと進捗が取れない
            Assert.AreEqual(0, _model.HitReactDir.CurrentValue, "MaxHitSeconds(2) で必ず操作を返す");
        }

        [Test]
        public void Dead_LocksEverything()
        {
            _model.SetDead(true);
            Vector3 motion = Tick(attack: true, evade: true, moveDir: Vector3.forward);
            Assert.AreEqual(0, _model.AttackStep.CurrentValue);
            Assert.AreEqual(0, _model.EvadeDir.CurrentValue);
            Assert.AreEqual(0f, Planar(motion), 1e-4f, "死亡中は動かない");

            _model.StartHitReaction(HitGeometry.FromLeft);
            Assert.AreEqual(0, _model.HitReactDir.CurrentValue, "死亡中はのけぞらない");

            _model.SetDead(false);
            Tick(attack: true);
            Assert.AreEqual(1, _model.AttackStep.CurrentValue, "復活後は操作できる");
        }

        // ---------------------------------------------------------------- 回避の無敵時間

        [Test]
        public void Invulnerable_OnlyInsideEvadeWindow()
        {
            Assert.IsFalse(_model.IsInvulnerable(_dmg), "回避していなければ無敵ではない");

            Tick(evade: true); // 回避開始（進捗はまだ -1）
            Assert.IsTrue(_model.IsInvulnerable(_dmg), "出だし（遷移中）は無敵に含める");

            Tick(evadeNt: 0.3f);
            Assert.IsTrue(_model.IsInvulnerable(_dmg), "区間内 (0..0.6＝ブリンク全体)");

            Tick(evadeNt: 0.55f);
            Assert.IsTrue(_model.IsInvulnerable(_dmg), "終わり際（戻り硬直の手前）まで無敵");
        }
    }
}

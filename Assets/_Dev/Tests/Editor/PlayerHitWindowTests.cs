using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 剣の当たり区間（PlayerModel.IsHitActive / SwingId）と多段ヒット防止（HitRegistry）の単体テスト。
    ///
    /// 当たり区間は「現在段のクリップ進捗(attackNormalizedTime)」が HitWindowN に入っている間だけ開く。
    /// 設定（Default）：HitWindow1 = (0.20, 0.50)、ChainPoint1to2 = 0.55、EndPoint = 0.95。
    /// </summary>
    public class PlayerHitWindowTests
    {
        const float Dt = 0.1f;

        PlayerModel _model;
        PlayerMoveSettings _move;
        PlayerAttackSettings _atk;
        PlayerEvadeSettings _ev;
        PlayerGuardSettings _guard;
        PlayerSkillSettings _skill;

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _move = PlayerMoveSettings.Default;
            _atk = PlayerAttackSettings.Default;
            _ev = PlayerEvadeSettings.Default;
            _guard = PlayerGuardSettings.Default;
            _skill = PlayerSkillSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        void Tick(bool attack = false, float attackNt = -1f, bool evade = false)
        {
            _model.Tick(
                moveDirWorld: Vector3.zero,
                inputMagnitude01: 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: attackNt,
                evadePressed: evade,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: Vector3.zero,
                grounded: true,
                s: _move,
                atk: _atk,
                ev: _ev,
                g: _guard,
                sk: _skill,
                deltaTime: Dt);
        }

        int Step => _model.AttackStep.CurrentValue;

        [Test]
        public void NotActiveWhenIdle()
        {
            Tick();
            Assert.IsFalse(_model.IsHitActive);
        }

        [Test]
        public void NotActiveOnStartFrame()
        {
            // 攻撃開始フレームはまだ Attack1 の進捗が取れていない（-1）ので閉じている。
            Tick(attack: true);
            Assert.AreEqual(1, Step);
            Assert.IsFalse(_model.IsHitActive);
        }

        [Test]
        public void OpensOnlyInsideWindow()
        {
            Tick(attack: true);

            Tick(attackNt: 0.10f);
            Assert.IsFalse(_model.IsHitActive, "振りかぶり（区間前）は当たらない");

            Tick(attackNt: 0.40f);
            Assert.IsTrue(_model.IsHitActive, "区間内 (ARPG Combo1 の 0.34..0.48) は当たる");

            Tick(attackNt: 0.52f);
            Assert.IsFalse(_model.IsHitActive, "振り抜き後（区間後）は当たらない");
        }

        [Test]
        public void UsesWindowOfCurrentStep()
        {
            // 2 段目は区間が早め (0.15..0.38)。1 段目なら閉じている 0.17 で開くことを確かめる。
            _atk.HitWindow1 = new Vector2(0.20f, 0.50f);
            _atk.HitWindow2 = new Vector2(0.15f, 0.38f);

            Tick(attack: true);
            Tick(attack: true, attackNt: 0.10f); // 先行入力
            Tick(attackNt: 0.60f);               // ChainPoint(0.55) 超え → 2 段目へ
            Assert.AreEqual(2, Step);

            Tick(attackNt: 0.17f);
            Assert.IsTrue(_model.IsHitActive);
        }

        [Test]
        public void NotActiveOnFrameStepAdvances()
        {
            // 段が変わったフレームの進捗は前段のもの。たまたま区間内の値でも開かない。
            _atk.HitWindow1 = new Vector2(0.20f, 0.50f);
            _atk.ChainPoint1to2 = 0.30f; // 1 段目の区間 (0.20..0.50) の中で繋ぐ設定
            Tick(attack: true);
            Tick(attack: true, attackNt: 0.25f); // 先行入力（まだ ChainPoint 前・区間内）
            Assert.IsTrue(_model.IsHitActive);

            Tick(attackNt: 0.35f); // ChainPoint 超え → 2 段目へ送られるフレーム
            Assert.AreEqual(2, Step);
            Assert.IsFalse(_model.IsHitActive);
        }

        [Test]
        public void EvadeCancelClosesWindow()
        {
            Tick(attack: true);
            Tick(attackNt: 0.40f);
            Assert.IsTrue(_model.IsHitActive);

            Tick(attackNt: 0.35f, evade: true);
            Assert.AreEqual(0, Step);
            Assert.IsFalse(_model.IsHitActive, "回避キャンセルした瞬間に当たり判定は消える");
        }

        [Test]
        public void SwingIdIncrementsPerStep()
        {
            int before = _model.SwingId;

            Tick(attack: true);
            Assert.AreEqual(before + 1, _model.SwingId, "1 段目開始で新しい振り");

            Tick(attack: true, attackNt: 0.10f);
            Assert.AreEqual(before + 1, _model.SwingId, "先行入力しただけでは変わらない");

            Tick(attackNt: 0.60f); // 2 段目へ
            Assert.AreEqual(before + 2, _model.SwingId, "次段で新しい振り");
        }

        // --- 剣閃区間（IsSwinging）---

        [Test]
        public void TrailOnlyDuringSwingWindow()
        {
            // 既定 TrailWindow1 = (0.32, 0.50)。テイクバック中(0.05)と振り抜き後(0.60)は出さない。
            Tick(attack: true);
            Assert.IsFalse(_model.IsSwinging.CurrentValue, "攻撃開始直後（進捗未取得）は出さない");

            Tick(attackNt: 0.05f);
            Assert.IsFalse(_model.IsSwinging.CurrentValue, "テイクバック中は出さない");

            Tick(attackNt: 0.40f);
            Assert.IsTrue(_model.IsSwinging.CurrentValue, "本振りの区間は出す");

            Tick(attackNt: 0.60f);
            Assert.IsFalse(_model.IsSwinging.CurrentValue, "振り抜き後は出さない");
        }

        [Test]
        public void TrailStopsOnEvadeCancel()
        {
            Tick(attack: true);
            Tick(attackNt: 0.40f);
            Assert.IsTrue(_model.IsSwinging.CurrentValue);

            Tick(attackNt: 0.35f, evade: true);
            Assert.IsFalse(_model.IsSwinging.CurrentValue, "回避キャンセルで即 OFF");
        }

        // --- HitRegistry（多段ヒット防止）---

        sealed class DummyTarget : IHittable
        {
            public bool ReceiveHit(in HitInfo hit) => true;
        }

        [Test]
        public void Registry_SameSwingHitsOnce()
        {
            var registry = new HitRegistry();
            var enemy = new DummyTarget();

            Assert.IsTrue(registry.TryRegister(1, enemy));
            Assert.IsFalse(registry.TryRegister(1, enemy), "同じ振りで同じ相手には 2 回目を当てない");
        }

        [Test]
        public void Registry_DifferentTargetsInSameSwing()
        {
            var registry = new HitRegistry();

            Assert.IsTrue(registry.TryRegister(1, new DummyTarget()));
            Assert.IsTrue(registry.TryRegister(1, new DummyTarget()), "別の相手なら同じ振りでも当たる（なぎ払い）");
        }

        [Test]
        public void Registry_NewSwingResets()
        {
            var registry = new HitRegistry();
            var enemy = new DummyTarget();

            registry.TryRegister(1, enemy);
            Assert.IsTrue(registry.TryRegister(2, enemy), "次の振りではまた当たる");
        }

        [Test]
        public void Registry_InterleavedSwingsStillHitOnce()
        {
            // 通常コンボ 4 段目：剣（1）と蹴り（1＋100 万）を毎フレーム交互に判定しても、それぞれ 1 回しか当たらない
            // （以前は番号が変わるたびに記録を捨て、毎フレーム当たり続けてボスが一瞬で倒れた）。
            var registry = new HitRegistry();
            var boss = new DummyTarget();
            int hits = 0;
            for (int frame = 0; frame < 10; frame++)
            {
                if (registry.TryRegister(1, boss)) hits++;
                if (registry.TryRegister(1_000_001, boss)) hits++;
            }
            Assert.AreEqual(2, hits, "剣 1 回＋蹴り 1 回だけ");
        }

        [Test]
        public void Registry_ForgetsOldSwingsBeyondCapacity()
        {
            var registry = new HitRegistry();
            var enemy = new DummyTarget();
            registry.TryRegister(1, enemy);
            for (int id = 2; id <= HitRegistry.Capacity + 1; id++) registry.TryRegister(id, enemy);
            Assert.IsTrue(registry.TryRegister(1, enemy), "覚えきれないほど古い振りは忘れる（記録が増え続けない）");
        }

        [Test]
        public void Registry_IgnoresNull()
        {
            Assert.IsFalse(new HitRegistry().TryRegister(1, null));
        }

    }
}

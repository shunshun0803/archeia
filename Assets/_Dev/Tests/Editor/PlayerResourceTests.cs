using NUnit.Framework;
using TinkerTinker.PlayerController;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>気力（スキルのコスト）・無双ゲージ（PlayerResourceModel）と、技データの一撃のタイミングの単体テスト。</summary>
    public class PlayerResourceTests
    {
        PlayerResourceSettings _s;
        PlayerResourceModel _r;

        [SetUp]
        public void SetUp()
        {
            _s = PlayerResourceSettings.Default;
            _r = new PlayerResourceModel();
            _r.Reset(_s);
        }

        [TearDown]
        public void TearDown() => _r.Dispose();

        [Test]
        public void StartsWithFullSpiritAndEmptyMusou()
        {
            Assert.AreEqual(_s.MaxSpirit, _r.Spirit.CurrentValue);
            Assert.AreEqual(0f, _r.Musou.CurrentValue);
            Assert.IsFalse(_r.CanAfford(PlayerModel.UltimateSkillIndex, _s), "無双乱舞はゲージが空だと撃てない");
        }

        [Test]
        public void SkillsCostSpiritUntilEmpty()
        {
            Assert.IsTrue(_r.CanAfford(3, _s));
            _r.Spend(3, _s);
            _r.Spend(3, _s);
            Assert.AreEqual(_s.MaxSpirit - 2 * _s.SkillCost3, _r.Spirit.CurrentValue, 1e-3f);
            Assert.IsFalse(_r.CanAfford(3, _s), "気力が足りなければ撃てない");
            Assert.IsFalse(_r.CanAfford(1, _s));
            _r.Tick(10f / TinkerTinker.Combat.DifficultyTuning.SpiritGainScale, _s); // 時間で 20 回復（難度調整の 0.75 倍を割り戻す）（回復 2/秒＝2026-11-15 で半減）→ 30
            Assert.IsTrue(_r.CanAfford(1, _s), "回復すれば安いスキルから撃てる");
        }

        [Test]
        public void NormalHitsRestoreSpiritAndRegenOverTime()
        {
            _r.Spend(3, _s);
            float before = _r.Spirit.CurrentValue;
            _r.OnHitLanded(normalAttack: true, ultimate: false, _s);
            Assert.AreEqual(before + _s.SpiritPerHit * TinkerTinker.Combat.DifficultyTuning.SpiritGainScale, _r.Spirit.CurrentValue, 1e-3f, "通常攻撃の当たりで気力が戻る");
            _r.OnHitLanded(normalAttack: false, ultimate: false, _s);
            Assert.AreEqual(before + _s.SpiritPerHit * TinkerTinker.Combat.DifficultyTuning.SpiritGainScale, _r.Spirit.CurrentValue, 1e-3f, "スキルの当たりでは戻らない");
            _r.Tick(1f, _s);
            Assert.AreEqual(before + (_s.SpiritPerHit + _s.SpiritRegenPerSecond) * TinkerTinker.Combat.DifficultyTuning.SpiritGainScale, _r.Spirit.CurrentValue, 1e-3f, "時間でも回復");
        }

        [Test]
        public void MusouFillsFromHitsAndDamageThenEmptiesOnUltimate()
        {
            int hits = UnityEngine.Mathf.CeilToInt(_s.MaxMusou / (_s.MusouPerHit * TinkerTinker.Combat.DifficultyTuning.MusouGainScale));
            for (int i = 0; i < hits - 1; i++) _r.OnHitLanded(false, false, _s);
            Assert.IsFalse(_r.CanAfford(PlayerModel.UltimateSkillIndex, _s));
            _r.OnHitLanded(false, ultimate: true, _s);
            Assert.IsFalse(_r.CanAfford(PlayerModel.UltimateSkillIndex, _s), "無双乱舞の当たりでは溜まらない");
            _r.OnDamaged(40f, _s); // 難度調整で溜まりが 0.75 倍なので、足りない分を確実に超える量
            Assert.IsTrue(_r.CanAfford(PlayerModel.UltimateSkillIndex, _s), "食らっても溜まる");
            _r.Spend(PlayerModel.UltimateSkillIndex, _s);
            Assert.AreEqual(0f, _r.Musou.CurrentValue, "撃つと空になる");
            Assert.AreEqual(_s.MaxSpirit, _r.Spirit.CurrentValue, "無双乱舞は気力を使わない");
        }

        [Test]
        public void StrikeFiresOnceWhenProgressCrossesItsTime()
        {
            var st = SkillStrike.Circle(0.36f, 0f, 4f, 10f, true, TinkerTinker.Combat.SkillFxKind.Shockwave, 0f);
            Assert.IsFalse(st.CrossedBetween(0.2f, 0.3f));
            Assert.IsTrue(st.CrossedBetween(0.3f, 0.4f));
            Assert.IsFalse(st.CrossedBetween(0.4f, 0.5f), "越えた後は出ない");
            Assert.IsTrue(st.CrossedBetween(0f, 0.5f), "遷移明けに一気に進んでも出る");
        }

        [Test]
        public void DefaultMovesetHasEverySkill()
        {
            var m = PlayerSkillMoveset.CreateDefault();
            for (int i = 1; i <= 3; i++) Assert.Greater(m.Get(i).Length, 0);
            Assert.Greater(m.Get(PlayerModel.UltimateSkillIndex).Length, 3, "無双乱舞は連続で斬る");
            foreach (var st in m.Get(2)) if (st.Shape == SkillShape.Wave) return;
            Assert.Fail("Skill2 は飛ぶ斬撃を持つ");
        }
    }
}

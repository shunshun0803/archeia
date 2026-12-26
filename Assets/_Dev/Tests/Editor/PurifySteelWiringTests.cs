using R3;
using System.Linq;
using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 祓い・鋼を戦闘へつないだ部分の単体テスト（純粋ロジックは PurifyTests / SteelTests）：カードの実装状態、
    /// PlayerModel の鋼の口（パリィの受付・ガード歩き・盾打ちから始める・突進の倍率）、雑魚の体勢の守りを剥がす口。
    /// </summary>
    public class PurifySteelWiringTests
    {
        [Test]
        public void Cards_PurifyAndSteel_AreImplemented_AndCountsMatch()
        {
            var list = PerkCatalog.Build();
            Assert.AreEqual(82, list.Count);
            foreach (var p in list.FindAll(x => x.Family == PerkFamily.Purify || x.Family == PerkFamily.Steel))
                Assert.IsTrue(p.Implemented, p.Name);
            Assert.AreEqual(5, list.Count(p => p.Family == PerkFamily.Purify));
            Assert.AreEqual(6, list.Count(p => p.Family == PerkFamily.Steel));
            Assert.IsTrue(SpecialSets.Steel.Implemented);
            Assert.AreEqual(0, list.Count(p => !p.Implemented && p.Id != PerkIds.SpareEstus), "予備の回復薬（12-06 に外した）のほかは実装済み");
        }

        [Test]
        public void SteelSlots_AreChargeIndices_WithMeasuredStrikes()
        {
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.ShieldChargeSkillIndex));
            Assert.IsTrue(PlayerModel.IsChargeIndex(SpecialSets.SteadfastSkillIndex));
            var moveset = PlayerSkillMoveset.CreateDefault();
            var charge = moveset.Get(SpecialSets.ShieldChargeSkillIndex);
            Assert.GreaterOrEqual(charge.Length, 3, "突進の間に何度も当たる");
            Assert.IsTrue(charge.Last().Launch, "最後の打ち当ては吹き飛ばす");
            var stance = moveset.Get(SpecialSets.SteadfastSkillIndex);
            Assert.AreEqual(1, stance.Length);
            Assert.AreEqual(PerkEffects.SteadfastStrikeAt, stance[0].Time, 1e-4f);
            Assert.Less(PlayerModel.ChargeEndPoint(SpecialSets.SteadfastSkillIndex, 0.85f), 0.9f + 1e-3f);
            Assert.Greater(PlayerModel.ChargeEndPoint(SpecialSets.SteadfastSkillIndex, 0.85f), PerkEffects.SteadfastStrikeAt, "反撃の後で操作を返す");
        }

        [Test]
        public void SkillRootScale_OnlyShieldChargeIsShortened()
        {
            Assert.AreEqual(PerkEffects.ShieldChargeRootScale, PlayerModel.SkillRootScale(SpecialSets.ShieldChargeSkillIndex));
            Assert.AreEqual(1f, PlayerModel.SkillRootScale(SpecialSets.FireSlashSkillIndex));
            // Play 実測：クリップ本来の水平の突進（操作を返すまで）が約 4.0m。
            Assert.AreEqual(1f, PerkEffects.ShieldChargeRootScale, 1e-4f);
        }

        [Test]
        public void ShieldBashArmed_StartsComboAtStepThree_AndCountsSerial()
        {
            var m = new PlayerModel();
            var s = PlayerMoveSettings.Default; var atk = PlayerAttackSettings.Default; var ev = PlayerEvadeSettings.Default;
            var g = PlayerGuardSettings.Default; var sk = PlayerSkillSettings.Default;
            void Tick(bool attack) => m.Tick(Vector3.zero, 0f, false, attack, -1f, false, -1f, Vector3.forward, 0, -1f, false, Vector3.zero, true, s, atk, ev, g, sk, 0.1f);
            Tick(false);
            m.ShieldBashArmed = true;
            int before = m.ShieldBashSerial;
            Tick(true);
            Assert.AreEqual(3, m.AttackStep.CurrentValue, "返しが貯まっていれば盾打ち（3 段目）から");
            Assert.AreEqual(before + 1, m.ShieldBashSerial);
            m.Dispose();

            var n = new PlayerModel();
            n.Tick(Vector3.zero, 0f, false, true, -1f, false, -1f, Vector3.forward, 0, -1f, false, Vector3.zero, true, s, atk, ev, g, sk, 0.1f);
            Assert.AreEqual(1, n.AttackStep.CurrentValue, "貯まっていなければ今まで通り 1 段目");
            n.Dispose();
        }

        [Test]
        public void ParryWindowOverride_ReplacesSettingsWindow_AndGuardSpeedScaleDefaultsToOne()
        {
            var m = new PlayerModel();
            Assert.AreEqual(1f, m.GuardSpeedScale);
            Assert.AreEqual(0f, m.ParryWindowOverride);
            var s = PlayerMoveSettings.Default; var atk = PlayerAttackSettings.Default; var ev = PlayerEvadeSettings.Default;
            var g = PlayerGuardSettings.Default; var sk = PlayerSkillSettings.Default;
            m.ParryWindowOverride = 0.5f;
            void Tick(bool guard, float dt) => m.Tick(Vector3.zero, 0f, false, false, -1f, false, -1f, Vector3.forward, 0, -1f, guard, Vector3.zero, true, s, atk, ev, g, sk, dt);
            Tick(false, 0.05f);
            Tick(true, 0.05f); // 押した瞬間に受付が開く
            Tick(true, 0.3f);  // 元の 0.15 秒なら閉じているが、0.5 秒なら残っている
            Assert.IsTrue(m.IsParryWindow, "見切りの盾：受付が 0.5 秒に伸びる");
            m.Dispose();
        }

        static readonly Vector3 Facing = Vector3.forward;

        [Test]
        public void PoiseGuardStripped_LetsPoiseHoldersFlinchLikeOrdinaryGrunts()
        {
            var a = new GruntModel(); a.Spawn(GruntSettings.Heavy);
            a.Hit(15f, Vector3.forward, false, false, Facing, technique: true); // 後ろから
            Assert.AreEqual(GruntState.Move, a.State, "体勢があるうちはのけぞらない");
            Assert.IsTrue(a.HasPoiseGuard);

            var b = new GruntModel(); b.Spawn(GruntSettings.Heavy);
            b.PoiseGuardStripped = true;
            Assert.IsFalse(b.HasPoiseGuard, "剥がされている間は体勢の守りを持たない");
            b.Hit(15f, Vector3.forward, false, false, Facing, technique: true);
            Assert.AreNotEqual(GruntState.Move, b.State, "浄化の波の間は、体勢のある雑魚も普通にのけぞる");
        }


        [Test]
        public void EveryChargeIndex_HasAMoveName()
        {
            // 枠を増やした時に技名の表が足りないと、スキルが始まった瞬間に IndexOutOfRange（Play で踏んだ）。
            for (int i = PlayerModel.ChargeIndexBase + 1; i <= PlayerModel.ChargeIndexBase + PlayerModel.ChargeCount; i++)
                Assert.IsTrue(TinkerTinker.CombatHud.MoveNames.TryGetSkill(i, out string name, out _) && !string.IsNullOrEmpty(name), "番号 " + i);
        }
        [Test]
        public void SteelCues_AndPurifyCues_ReachTheEventHub()
        {
            var hub = new CombatEventHub();
            int purify = 0, steel = 0;
            using var d1 = hub.PurifyCues.Subscribe(_ => purify++);
            using var d2 = hub.SteelCues.Subscribe(_ => steel++);
            hub.PublishPurifyCue(new PurifyCue(PurifyCueKind.Burst, Vector3.zero));
            hub.PublishSteelCue(new SteelCue(SteelCueKind.Wave, Vector3.zero, 6f));
            Assert.AreEqual(1, purify); Assert.AreEqual(1, steel);
        }
    }
}

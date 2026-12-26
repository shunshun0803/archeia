using NUnit.Framework;
using TinkerTinker.Tutorial;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>チュートリアルの進行（TutorialModel）の単体テスト。</summary>
    public class TutorialTests
    {
        TutorialModel _m;

        [SetUp]
        public void SetUp()
        {
            _m = new TutorialModel();
            _m.Begin();
        }

        [TearDown]
        public void TearDown() => _m.Dispose();

        // 特殊攻撃の段階は「当てた回数」ではなく「出した回数」。刃の当たりは通常攻撃だけが数える。
        [Test]
        public void ClassifyHit_OnlyNormalBladeCounts()
        {
            var normal = new TinkerTinker.Combat.HitInfo { SwingId = 5 };
            var heavy = new TinkerTinker.Combat.HitInfo { SwingId = 6, Heavy = true };
            var skill = new TinkerTinker.Combat.HitInfo { SwingId = -4, Technique = true };
            Assert.AreEqual(TutorialAction.HitLanded, TutorialPresenter.ClassifyHit(normal, false));
            Assert.IsNull(TutorialPresenter.ClassifyHit(heavy, false), "特殊攻撃（ヘビースラッシュ）の当たりは通常攻撃に数えない");
            Assert.IsNull(TutorialPresenter.ClassifyHit(normal, true));
            Assert.IsNull(TutorialPresenter.ClassifyHit(skill, false));
        }

        [Test]
        public void SpecialStep_TwoSpecialsThenOneEx()
        {
            for (var step = TutorialStep.Move; step != TutorialStep.SpecialAttack; step++)
                _m.Report(TutorialModel.ActionFor(step), TutorialModel.Required(step));
            Assert.AreEqual(TutorialStep.SpecialAttack, _m.Step.CurrentValue);
            Assert.AreEqual("特殊攻撃", TutorialTexts.Title(TutorialStep.SpecialAttack));

            Assert.IsFalse(_m.Report(TutorialAction.ExUsed), "特殊攻撃 2 回の前の強化特殊攻撃は数えない");
            Assert.IsFalse(_m.Report(TutorialAction.SpecialUsed));
            Assert.AreEqual(1f, _m.Amount.CurrentValue, 1e-4f);
            Assert.IsFalse(_m.Report(TutorialAction.SpecialUsed, 5f), "2 回を超えては数えず、まだ進まない");
            Assert.AreEqual(2f, _m.Amount.CurrentValue, 1e-4f);
            StringAssert.Contains("強化特殊攻撃", TutorialTexts.Progress(TutorialStep.SpecialAttack, 2f));
            Assert.IsFalse(_m.Report(TutorialAction.SpecialUsed), "2 回出した後は強化特殊攻撃だけ");
            Assert.IsTrue(_m.Report(TutorialAction.ExUsed));
            Assert.AreEqual(TutorialStep.Evade, _m.Step.CurrentValue, "12-06 作り直し：特殊攻撃の次は回避");
        }

        [Test]
        public void StartsAtMoveAndCountsDistance()
        {
            Assert.AreEqual(TutorialStep.Move, _m.Step.CurrentValue);
            Assert.IsFalse(_m.Report(TutorialAction.Moved, 5f));
            Assert.AreEqual(5f, _m.Amount.CurrentValue, 1e-4f);
            Assert.IsTrue(_m.Report(TutorialAction.Moved, 5f), "必要な距離に届いたら進む");
            Assert.AreEqual(TutorialStep.Attack, _m.Step.CurrentValue);
            Assert.AreEqual(0f, _m.Amount.CurrentValue, "次の段階は 0 から");
        }

        [Test]
        public void IgnoresActionsOfOtherSteps()
        {
            Assert.IsFalse(_m.Report(TutorialAction.HitLanded));
            Assert.IsFalse(_m.Report(TutorialAction.MusouUsed));
            Assert.AreEqual(TutorialStep.Move, _m.Step.CurrentValue, "順番どおりにしか進まない");
            Assert.AreEqual(0f, _m.Amount.CurrentValue);
        }

        [Test]
        public void GoesThroughAllStepsToDone()
        {
            for (var step = TutorialStep.Move; step != TutorialStep.Done; step++)
            {
                Assert.AreEqual(step, _m.Step.CurrentValue);
                _m.Report(TutorialModel.ActionFor(step), TutorialModel.Required(step));
                if (step == TutorialStep.SpecialAttack) _m.Report(TutorialAction.ExUsed); // 特殊攻撃 2 回のあと強化特殊攻撃 1 回
            }
            Assert.AreEqual(TutorialStep.Done, _m.Step.CurrentValue);
            Assert.IsFalse(_m.IsRunning);
            Assert.IsFalse(_m.Report(TutorialAction.Moved, 100f), "終わった後は何もしない");
        }

        [Test]
        public void FiveStepsInOrder_NoHealOrGuardOrLockOn()
        {
            // 12-06 作り直し 案 B：囲いの段は 移動→攻撃→特殊攻撃→回避→スキル の 5 つ。回復・ガード・ロックオン・覚醒は戦いの中の知らせへ。
            Assert.AreEqual(5, TutorialModel.StepCount);
            CollectionAssert.AreEqual(
                new[] { TutorialStep.Move, TutorialStep.Attack, TutorialStep.SpecialAttack, TutorialStep.Evade, TutorialStep.Skill, TutorialStep.Done },
                (TutorialStep[])System.Enum.GetValues(typeof(TutorialStep)));
            StringAssert.Contains("命火", TutorialTexts.Body(TutorialStep.Done), "完了の文で命火を一言教える");
        }

        // ---- 戦いの中の知らせ（BattleTipQueue） ----

        [Test]
        public void Tip_ShownOnlyOnce()
        {
            var q = new BattleTipQueue();
            Assert.IsTrue(q.Trigger(BattleTip.Unrest, true));
            Assert.IsFalse(q.Trigger(BattleTip.Unrest, true), "同じ知らせは 1 回だけ");
            Assert.AreEqual(BattleTip.Unrest, q.Tick(0.016f));
            Assert.IsNull(q.Tick(100f));
            Assert.IsFalse(q.Trigger(BattleTip.Unrest, true), "出し終えた後も出し直さない");
            Assert.IsTrue(q.WasShown(BattleTip.Unrest));
        }

        [Test]
        public void Tip_QueuedInOrder_WaitsForPreviousToFinish()
        {
            var q = new BattleTipQueue();
            q.Trigger(BattleTip.Unrest, true);
            q.Trigger(BattleTip.Ember, true);
            Assert.AreEqual(BattleTip.Unrest, q.Tick(0.016f));
            Assert.IsNull(q.Tick(BattleTipQueue.ShowSeconds), "前の知らせ（＋間）が終わるまで次は出ない");
            Assert.AreEqual(BattleTip.Ember, q.Tick(BattleTipQueue.GapSeconds + 0.01f));
        }

        [Test]
        public void Tip_DiscardedWhenCannotShow_AndHoldDelays()
        {
            var q = new BattleTipQueue();
            Assert.IsFalse(q.Trigger(BattleTip.Ember, false), "出せない間の知らせは捨てる");
            Assert.IsFalse(q.WasShown(BattleTip.Ember), "捨てた知らせは後でまた出せる");
            Assert.IsNull(q.Tick(1f));

            q.Hold(8f);
            q.Trigger(BattleTip.Ember, true);
            Assert.IsNull(q.Tick(7.9f), "完了の表示の間は待つ");
            Assert.AreEqual(BattleTip.Ember, q.Tick(0.2f));
        }

        [Test]
        public void FeverTipTitle_MatchesHudLabelOfTier1()
        {
            // 知らせは段 1 で出るので、その瞬間に連撃の表示に出る名前（熾火昂揚）と同じ見出しにする。
            StringAssert.StartsWith(BattleTipTexts.Title(BattleTip.Fever), TinkerTinker.CombatHud.EmberFeverRules.BadgeText(1));
        }

        [Test]
        public void FeverSeal_IsTheLastTwoCharsOfEachBadge()
        {
            // 段が上がった瞬間の「銘の判」の字は、札の名前（熾火昂揚・熾火高鳴・熾火極限）の後ろ 2 文字と同じ。
            for (int tier = 1; tier <= 3; tier++)
                StringAssert.StartsWith("熾火" + TinkerTinker.CombatHud.EmberFeverRules.SealText(tier), TinkerTinker.CombatHud.EmberFeverRules.BadgeText(tier));
        }

        [Test]
        public void EveryTipHasTexts()
        {
            foreach (BattleTip t in System.Enum.GetValues(typeof(BattleTip)))
            {
                Assert.IsNotEmpty(BattleTipTexts.Title(t));
                Assert.IsNotEmpty(BattleTipTexts.Body(t));
            }
        }

        [Test]
        public void SkipGoesStraightToDone()
        {
            _m.Skip();
            Assert.AreEqual(TutorialStep.Done, _m.Step.CurrentValue);
            Assert.IsFalse(_m.IsRunning);
        }

        [Test]
        public void EveryStepHasTexts()
        {
            for (var step = TutorialStep.Move; step <= TutorialStep.Done; step++)
            {
                Assert.IsNotEmpty(TutorialTexts.Title(step));
                Assert.IsNotEmpty(TutorialTexts.Body(step));
            }
            Assert.AreEqual("3 / 8", TutorialTexts.Progress(TutorialStep.Attack, 3f));
        }
    }
}

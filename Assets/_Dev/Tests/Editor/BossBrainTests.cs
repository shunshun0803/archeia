using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// ボスの頭脳（ビヘイビアツリー＋点数づけ。FrogBrain）と、プレイヤーの行動の記録（PlayerActivity）のテスト。
    /// 頭脳は材料（BossBrainInput）だけを見て決めるので、場面を手で作って「何を選ぶか」を確かめられる。
    /// </summary>
    public class BossBrainTests
    {
        const float Dt = 0.1f;

        // カエルに似せた技：0 噛みつき（速い）/ 1 叩きつけ（重い）/ 2 のしかかり（詰める・重い）/ 3 ロケット（遠い）/ 4 二連鞭（何度も当たる）。
        static List<BossAttackDefinition> Moves() => new()
        {
            Def("Bite", 0f, 4.5f, 45f, BossMoveTags.Fast),
            Def("Slam", 0f, 5.5f, 45f, BossMoveTags.GuardBreak),
            Def("Pounce", 5f, 14f, 35f, BossMoveTags.GapCloser | BossMoveTags.GuardBreak),
            Def("Rockets", 6f, 24f, 70f, BossMoveTags.Ranged),
            Def("Whip", 2f, 8.5f, 30f, BossMoveTags.MultiHit),
        };

        static BossAttackDefinition Def(string name, float min, float max, float angle, BossMoveTags tags) => new()
        {
            Name = name, StateName = name, ClipLength = 2f, Range = new Vector2(min, max), Angle = new Vector2(0f, angle),
            Weight = 1f, TrackUntil = 0.3f, EndPoint = 0.8f, RecoverySeconds = 0.5f, Tags = tags,
            Hits = new List<BossHitWindow> { new BossHitWindow { Part = "Head", Window = new Vector2(0.4f, 0.5f), Damage = 10 } },
        };

        static PlayerRead Player(bool healing = false, float healingSeconds = 0f, int healSerial = 0, float guardSeconds = 0f,
                                 bool attacking = false, float attackingSeconds = 0f, float sinceAttackEnded = 99f, int evades = 0,
                                 float hp = 1f) =>
            new PlayerRead(true, healing, healingSeconds, healSerial, guardSeconds > 0f, guardSeconds, attacking, attackingSeconds,
                           sinceAttackEnded, evades, false, false, hp);

        static BossBrainInput Input(float distance, in PlayerRead player, bool canLeap = false, float pressured = 0f, int seed = 1,
                                    List<BossAttackDefinition> moves = null, bool canTakeOff = false, bool canVanish = false,
                                    bool canStep = false)
        {
            moves ??= Moves();
            return new BossBrainInput(distance, 0f, player, 1, 1f, pressured, canLeap, lastWasStrafe: true, lastAttackIndex: -1,
                                      moves, new float[moves.Count], new System.Random(seed), canTakeOff, canVanish, canStep);
        }

        static string NameOf(in BossIntent intent) => intent.Kind == BossIntentKind.Attack ? Moves()[intent.AttackIndex].Name : intent.Kind.ToString();

        // ---------------------------------------------------------------- PlayerActivity

        [Test]
        public void Activity_CountsDurationsAndRecentEvades()
        {
            var a = new PlayerActivity();
            var idle = new PlayerActivitySample(false, false, false, false, false, false, 1f);
            var guard = new PlayerActivitySample(false, true, false, false, false, false, 1f);
            var evade = new PlayerActivitySample(false, false, false, true, false, false, 1f);
            var heal = new PlayerActivitySample(true, false, false, false, false, false, 1f);
            for (int i = 0; i < 12; i++) a.Update(guard, Dt);
            Assert.AreEqual(1.2f, a.Read.GuardHeldSeconds, 1e-3f, "構え続けた秒数");
            a.Update(idle, Dt);
            Assert.AreEqual(0f, a.Read.GuardHeldSeconds, "構えを解いたら 0 から");
            a.Update(evade, Dt); a.Update(idle, Dt); a.Update(evade, Dt); a.Update(idle, Dt);
            Assert.AreEqual(2, a.Read.RecentEvades, "回避の始まりを数える（押しっぱなしの間は 1 回）");
            for (int i = 0; i < 35; i++) a.Update(idle, Dt);
            Assert.AreEqual(0, a.Read.RecentEvades, $"{PlayerActivity.EvadeWindow} 秒を過ぎた回避は数えない");
            int serial = a.Read.HealSerial;
            a.Update(heal, Dt); a.Update(heal, Dt);
            Assert.AreEqual(serial + 1, a.Read.HealSerial, "飲み始めるたびに番号が増える");
            Assert.AreEqual(0.2f, a.Read.HealingSeconds, 1e-3f);
        }

        [Test]
        public void Activity_TracksTimeSinceAttackEnded()
        {
            var a = new PlayerActivity();
            var attack = new PlayerActivitySample(false, false, true, false, false, false, 1f);
            var idle = new PlayerActivitySample(false, false, false, false, false, false, 1f);
            for (int i = 0; i < 5; i++) a.Update(attack, Dt);
            Assert.AreEqual(0.5f, a.Read.AttackingSeconds, 1e-3f);
            a.Update(idle, Dt); a.Update(idle, Dt);
            Assert.AreEqual(0.2f, a.Read.SinceAttackEnded, 1e-3f, "振り終わってからの秒数");
        }

        // ---------------------------------------------------------------- 決める木

        [Test]
        public void Heal_IsPunishedAfterReactionDelay_OnlyOnce()
        {
            var brain = new FrogBrain();
            var early = brain.Decide(Input(3f, Player(healing: true, healingSeconds: 0.1f, healSerial: 5)));
            Assert.AreNotEqual("回復を咎める", early.Reason, "飲み始めてすぐは反応しない（人間離れした反応にしない）");

            var punish = brain.Decide(Input(3f, Player(healing: true, healingSeconds: 0.5f, healSerial: 5)));
            Assert.AreEqual(BossIntentKind.Attack, punish.Kind);
            Assert.AreEqual("回復を咎める", punish.Reason);
            Assert.AreEqual("Bite", NameOf(punish), "3m では出の速い噛みつきで咎める");

            var again = brain.Decide(Input(3f, Player(healing: true, healingSeconds: 0.8f, healSerial: 5)));
            Assert.AreNotEqual("回復を咎める", again.Reason, "同じ 1 口は 2 度咎めない");
        }

        [Test]
        public void Heal_FarAway_PrefersGapCloserOrLeap()
        {
            var near = new FrogBrain().Decide(Input(9f, Player(healing: true, healingSeconds: 0.5f)));
            Assert.That(NameOf(near), Is.EqualTo("Pounce").Or.EqualTo("Rockets"), "9m なら詰めるか撃つ");
            var far = new FrogBrain().Decide(Input(18f, Player(healing: true, healingSeconds: 0.5f), canLeap: true));
            Assert.AreEqual(BossIntentKind.Leap, far.Kind, "遠ければ霧から落ちてくる");
        }

        [Test]
        public void Turtling_GetsAnUnblockableHeavyBlow()
        {
            var intent = new FrogBrain().Decide(Input(3f, Player(guardSeconds: 1.5f)));
            Assert.AreEqual("Slam", NameOf(intent), "近ければ叩きつけ");
            Assert.IsTrue(intent.Unblockable, "ガード不能で出す");
            var shortGuard = new FrogBrain().Decide(Input(3f, Player(guardSeconds: 0.5f)));
            Assert.IsFalse(shortGuard.Unblockable, "ちょっと構えただけでは崩しに来ない");
        }

        [Test]
        public void EvadeSpam_IsReadWithADelay()
        {
            var intent = new FrogBrain().Decide(Input(4f, Player(evades: 2)));
            Assert.AreEqual(BossIntentKind.Attack, intent.Kind);
            Assert.IsTrue(intent.ForceDelay, "溜めて回避の早押しをずらす");
        }

        [Test]
        public void Pressured_LeapsIntoTheFog()
        {
            var intent = new FrogBrain().Decide(Input(3f, Player(), canLeap: true, pressured: 0.15f));
            Assert.AreEqual(BossIntentKind.Leap, intent.Kind);
            var cannot = new FrogBrain().Decide(Input(3f, Player(), canLeap: false, pressured: 0.15f));
            Assert.AreNotEqual(BossIntentKind.Leap, cannot.Kind, "跳べない時（再使用待ち）は跳ばない");
        }

        [Test]
        public void Whiff_IsPunishedWithAFastMove()
        {
            var intent = new FrogBrain().Decide(Input(3f, Player(sinceAttackEnded: 0.2f)));
            Assert.AreEqual("振り終わりを突く", intent.Reason);
            Assert.AreEqual("Bite", NameOf(intent));
        }

        [Test]
        public void StayingFar_IsChased()
        {
            var brain = new FrogBrain();
            var input = Input(16f, Player());
            for (int i = 0; i < 30; i++) brain.Observe(input, Dt); // 3 秒離れている
            var intent = brain.Decide(input);
            Assert.That(intent.Reason, Does.Contain("離れた相手"));
            Assert.AreEqual("Rockets", NameOf(intent), "16m で届くのはロケットだけ（跳べない時）");
        }

        [Test]
        public void Interrupt_OnlyForBigOpenings_WithCooldown()
        {
            var brain = new FrogBrain();
            Assert.AreEqual(BossIntentKind.None, brain.Interrupt(Input(3f, Player(guardSeconds: 2f))).Kind,
                            "ガードには割り込まない（決める時まで待つ）");
            var heal = brain.Interrupt(Input(3f, Player(healing: true, healingSeconds: 0.5f, healSerial: 1)));
            Assert.AreEqual(BossIntentKind.Attack, heal.Kind, "回復には様子見を切り上げて割り込む");
            var swing = brain.Interrupt(Input(3f, Player(attacking: true, attackingSeconds: 1f)));
            Assert.AreEqual(BossIntentKind.None, swing.Kind, "割り込みは続けてはしない");
            for (int i = 0; i < 20; i++) brain.Observe(Input(3f, Player()), Dt);
            swing = brain.Interrupt(Input(3f, Player(attacking: true, attackingSeconds: 1f)));
            Assert.AreEqual("振り終わりを突く", swing.Reason, "長く振り続けていたら割り込む");
        }

        [Test]
        public void Score_MatchesMoveToSituation()
        {
            var moves = Moves();
            float rocketsFar = FrogBrain.Score(moves[3], Input(16f, Player()));
            float rocketsNear = FrogBrain.Score(moves[3], Input(7f, Player()));
            Assert.Greater(rocketsFar, rocketsNear, "飛び道具は遠いほど");
            float whipCalm = FrogBrain.Score(moves[4], Input(5f, Player()));
            float whipEvasive = FrogBrain.Score(moves[4], Input(5f, Player(evades: 3)));
            Assert.Greater(whipEvasive, whipCalm, "よく避ける相手には何度も当たる技");
        }

        // ---------------------------------------------------------------- 竜・カニ・武将へ広げた分

        [Test]
        public void Pressured_UsesWhicheverSpecialTheBodyHas()
        {
            var dragon = new ReadingBrain(BrainProfile.Dragon).Decide(Input(4f, Player(), pressured: 0.2f, canTakeOff: true));
            Assert.AreEqual(BossIntentKind.TakeOff, dragon.Kind, "竜（第 2 形態）は空へ");
            var assassin = new ReadingBrain(BrainProfile.General).Decide(Input(4f, Player(), pressured: 0.2f, canVanish: true));
            Assert.AreEqual(BossIntentKind.Vanish, assassin.Kind, "暗殺者は霧に消える");
            var crab = new ReadingBrain(BrainProfile.Crab).Decide(Input(4f, Player(), pressured: 0.2f));
            Assert.AreEqual(BossIntentKind.Attack, crab.Kind, "特別な動きが無いボスは押されても技で返す");
        }

        [Test]
        public void TooClose_StepsBackWhenTheBodyCan()
        {
            var brain = new ReadingBrain(new BrainProfile { StepChance = 1f });
            Assert.AreEqual(BossIntentKind.Step, brain.Decide(Input(2f, Player(), canStep: true)).Kind, "槍の武将は懐から下がる");
            Assert.AreNotEqual(BossIntentKind.Step, brain.Decide(Input(2f, Player())).Kind, "ステップを持たないボスは下がらない");
        }

        [Test]
        public void Kinds_CreateBrains()
        {
            foreach (var kind in new[] { BossBrainKind.Frog, BossBrainKind.Dragon, BossBrainKind.Crab, BossBrainKind.General })
                Assert.IsNotNull(BossBrains.Create(kind), kind.ToString());
        }

        [Test]
        public void Model_GeneralBrain_VanishesWhenPressured()
        {
            var s = BossSettings.Default;
            s.Brain = BossBrainKind.General;
            s.ObserveSeconds = new Vector2(0.2f, 0.2f);
            s.EntranceFromSky = false;
            s.StrafeChance = 0f;
            s.VanishChance = 0.01f;          // ふつうはほとんど消えない（頭脳が押された時に使う）
            s.VanishRange = new Vector2(0f, 20f);
            s.VanishCooldown = 8f;
            var model = new BossModel();
            model.Initialize(s, Moves(), seed: 1);
            model.Tick(new BossSenses(3f, 0f, -1f), Dt);
            model.Tick(new BossSenses(3f, 0f, 0.95f), Dt);
            model.ApplyDamage(s.MaxHp * 0.2f, 0f); // 一気に 2 割削る＝押されている
            for (int i = 0; i < 5 && model.State.CurrentValue == BossState.Observe; i++)
                model.Tick(new BossSenses(3f, 0f, -1f, 0f, Player()), Dt);
            Assert.AreEqual(BossState.Vanish, model.State.CurrentValue, "押されたら霧に消えて仕切り直す");
            Assert.That(model.BrainReason, Does.Contain("押されて"));
            model.Dispose();
        }

        // ---------------------------------------------------------------- BossModel に載せた時

        [Test]
        public void Model_WithBrain_InterruptsObserveToPunishHeal()
        {
            var s = BossSettings.Default;
            s.Brain = BossBrainKind.Frog;
            s.ObserveSeconds = new Vector2(5f, 5f); // 様子見は長い＝割り込まない限り技は出ない
            s.EntranceFromSky = false;
            s.StrafeChance = 0f;
            var model = new BossModel();
            model.Initialize(s, Moves(), seed: 1);
            model.Tick(new BossSenses(3f, 0f, -1f), Dt);        // 咆哮
            model.Tick(new BossSenses(3f, 0f, 0.95f), Dt);      // 様子見へ
            Assert.AreEqual(BossState.Observe, model.State.CurrentValue);
            model.Tick(new BossSenses(3f, 0f, -1f, 0f, Player(healing: true, healingSeconds: 0.5f, healSerial: 1)), Dt);
            Assert.AreEqual(BossState.Attack, model.State.CurrentValue, "回復を見て様子見を切り上げる");
            Assert.AreEqual("回復を咎める", model.BrainReason);
            model.Dispose();
        }

        [Test]
        public void Model_WithBrain_MarksUnblockableAndTelegraphs()
        {
            var s = BossSettings.Default;
            s.Brain = BossBrainKind.Frog;
            s.ObserveSeconds = new Vector2(0.2f, 0.2f);
            s.EntranceFromSky = false;
            s.StrafeChance = 0f;
            var model = new BossModel();
            model.Initialize(s, Moves(), seed: 1);
            model.Tick(new BossSenses(3f, 0f, -1f), Dt);
            model.Tick(new BossSenses(3f, 0f, 0.95f), Dt);
            int telegraph = model.TelegraphSerial;
            var guarding = Player(guardSeconds: 2f);
            for (int i = 0; i < 5 && model.State.CurrentValue != BossState.Attack; i++)
                model.Tick(new BossSenses(3f, 0f, -1f, 0f, guarding), Dt);
            Assert.AreEqual(BossState.Attack, model.State.CurrentValue);
            Assert.IsTrue(model.CurrentAttackUnblockable, "ガードを固めた相手にはガード不能");
            Assert.Greater(model.TelegraphSerial, telegraph, "頭の赤い光芒で予告する");
            model.Dispose();
        }

        [Test]
        public void Model_WithoutBrain_IsUnchanged()
        {
            Assert.AreEqual(BossBrainKind.None, BossSettings.Default.Brain, "既定（竜・カニ・武将）は頭脳なし＝今までどおり");
            Assert.IsNull(BossBrains.Create(BossBrainKind.None));
        }
    }
}

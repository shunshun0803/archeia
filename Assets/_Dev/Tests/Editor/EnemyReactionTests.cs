using NUnit.Framework;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 敵の被弾の反応（2026-10-23「同じ絵が続く」）：一撃の形・強さ・向きで反応が変わる、同じ種類の中で毎回違うモーション、
    /// 倒れた向きに合う起き上がり、壁に叩きつけられる、よろめきの流れ、倒れ方。
    /// </summary>
    public class EnemyReactionTests
    {
        static ReactionInput In(HitShape shape, HitSide side = HitSide.Front, bool heavy = false, bool launch = false,
                                bool juggle = false, bool technique = false, bool dying = false, bool airborne = false, int roll = 0) =>
            new ReactionInput(shape, heavy, technique, launch, juggle, side, dying, airborne, roll);

        [Test]
        public void Side_FromPushDirectionAndFacing()
        {
            Assert.AreEqual(HitSide.Front, EnemyReactions.ResolveSide(Vector3.forward, Vector3.back, false), "正面から押された＝前から殴られた");
            Assert.AreEqual(HitSide.Back, EnemyReactions.ResolveSide(Vector3.forward, Vector3.forward, false), "後ろから押された");
            Assert.AreEqual(HitSide.Left, EnemyReactions.ResolveSide(Vector3.forward, Vector3.right, true));
            Assert.AreEqual(HitSide.Right, EnemyReactions.ResolveSide(Vector3.forward, Vector3.left, false));
        }

        [Test]
        public void Light_HeightAndSideChooseTheFlinch()
        {
            Assert.AreEqual("R_High_F", EnemyReactions.Choose(In(HitShape.Overhead)).Anim, "袈裟斬り・斬り下ろし＝上段");
            Assert.AreEqual("R_Mid_B", EnemyReactions.Choose(In(HitShape.Slash, HitSide.Back)).Anim, "横薙ぎ＝中段、後ろから");
            StringAssert.StartsWith("R_Low_L", EnemyReactions.Choose(In(HitShape.Low, HitSide.Left)).Anim, "足元＝下段");
            Assert.AreEqual("R_Sting_R", EnemyReactions.Choose(In(HitShape.Thrust, HitSide.Right)).Anim, "突き＝突き刺される");
            Assert.AreEqual(ReactionKind.Flinch, EnemyReactions.Choose(In(HitShape.Slash)).Kind);
        }

        [Test]
        public void Heavy_BigFlinchOrFall()
        {
            StringAssert.StartsWith("R_Strong_F", EnemyReactions.Choose(In(HitShape.Slash, heavy: true)).Anim, "強攻撃は大きくのけぞる");
            Assert.AreEqual("R_Strong_L_Head", EnemyReactions.Choose(In(HitShape.Overhead, HitSide.Left, heavy: true)).Anim, "横から上段＝頭を打たれる");
            var sweep = EnemyReactions.Choose(In(HitShape.Low, heavy: true));
            Assert.AreEqual(ReactionKind.Fall, sweep.Kind, "強い足払いは倒れ込む");
            StringAssert.StartsWith("R_KnockDown", sweep.Anim);
            var slam = EnemyReactions.Choose(In(HitShape.Overhead, heavy: true, technique: true));
            StringAssert.StartsWith("R_Bound", slam.Anim, "技で上から叩きつけると地面で跳ねる");
            Assert.Greater(EnemyReactions.Choose(In(HitShape.Slash, heavy: true)).Push, EnemyReactions.Choose(In(HitShape.Slash)).Push, "重いほど押し戻す");
        }

        [Test]
        public void Launch_ShapeChoosesTheAirMotion()
        {
            Assert.AreEqual("R_Air", EnemyReactions.Choose(In(HitShape.Rising, launch: true, juggle: true)).Anim, "打ち上げは真っすぐ");
            Assert.AreEqual("R_Air_Spin", EnemyReactions.Choose(In(HitShape.Spin, launch: true)).Anim, "回転斬りは回りながら");
            var a = EnemyReactions.Choose(In(HitShape.Blast, launch: true, technique: true, roll: 0)).Anim;
            var b = EnemyReactions.Choose(In(HitShape.Blast, launch: true, technique: true, roll: 1)).Anim;
            Assert.AreNotEqual(a, b, "衝撃波は錐もみと回転を交互に");
            Assert.AreEqual(ReactionKind.Launch, EnemyReactions.Choose(In(HitShape.Slash, launch: true)).Kind);
        }

        [Test]
        public void Variants_DoNotRepeatBackToBack()
        {
            for (int roll = 0; roll < 6; roll++)
            {
                var x = EnemyReactions.Choose(In(HitShape.Low, heavy: true, roll: roll)).Anim;
                var y = EnemyReactions.Choose(In(HitShape.Low, heavy: true, roll: roll + 1)).Anim;
                Assert.AreNotEqual(x, y, "くじが進めば倒れ込み方が変わる");
            }
        }

        [Test]
        public void Death_CollapsesByHeightOrFliesWhenLaunched()
        {
            StringAssert.StartsWith("R_KO_High", EnemyReactions.Choose(In(HitShape.Overhead, dying: true)).Anim);
            StringAssert.StartsWith("R_KO_Low", EnemyReactions.Choose(In(HitShape.Low, dying: true)).Anim);
            StringAssert.StartsWith("R_KO_Mid", EnemyReactions.Choose(In(HitShape.Thrust, dying: true)).Anim);
            StringAssert.StartsWith("R_Air", EnemyReactions.Choose(In(HitShape.Slash, launch: true, dying: true)).Anim, "吹き飛ばす一撃で倒れたら宙を飛ぶ");
            StringAssert.StartsWith("R_Air", EnemyReactions.Choose(In(HitShape.Slash, dying: true, airborne: true)).Anim, "宙で倒れたら宙の倒れ方");
        }

        [Test]
        public void GetUp_MatchesHowTheyFell()
        {
            Assert.AreEqual("R_Getup01_P", EnemyReactions.GetUp(true, 0).anim, "うつ伏せは手をついて起き上がる");
            StringAssert.EndsWith("_L", EnemyReactions.GetUp(false, 1).anim, "仰向けは仰向けの起き上がり");
            Assert.IsTrue(EnemyReactions.IsFaceDown("Air_Spin"));
            Assert.IsFalse(EnemyReactions.IsFaceDown("Air"));
        }

        [Test]
        public void Wall_AirborneSlamsOrStandingHitsBackAndSides()
        {
            Assert.AreEqual("R_WallBound", EnemyReactions.Wall(true, Vector3.forward, Vector3.back).Anim);
            Assert.AreEqual("R_Wall_B", EnemyReactions.Wall(false, Vector3.forward, Vector3.back).Anim, "後ろへ押されて背中を打つ");
            Assert.AreEqual("R_Wall_R", EnemyReactions.Wall(false, Vector3.forward, Vector3.right).Anim, "右へ押されて右を打つ");
        }

        // ---------------------------------------------------------------- 雑魚の頭脳に組み込んだ動き

        [Test]
        public void Grunt_LowHeavyKnocksDownThenGetsUpFacingTheRightWay()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Default);
            m.SetFacing(Vector3.back);
            m.Hit(5f, Vector3.forward, false, false, Vector3.back, shape: HitShape.Low, heavy: true);
            Assert.AreEqual(GruntState.Down, m.State, "強い足払いで倒れ込む");
            StringAssert.StartsWith("R_KnockDown", m.Animation);
            for (int i = 0; i < 25; i++) m.Tick(new GruntSenses(5f, 1f, false, -1f, 0f), 0.1f);
            StringAssert.StartsWith("R_Getup", m.Animation, "倒れきって少し寝たら起き上がる");
            m.Tick(new GruntSenses(5f, 1f, false, 0.9f, 0f), 0.1f);
            Assert.AreEqual(GruntState.Move, m.State);
        }

        [Test]
        public void Grunt_WallSlamWhileFlying()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Default);
            m.Hit(5f, Vector3.forward, false, true, Vector3.back);
            Assert.AreEqual(GruntState.Launched, m.State);
            Assert.IsTrue(m.HitWall(Vector3.back), "吹き飛び中に壁へ");
            Assert.AreEqual("R_WallBound", m.Animation);
            Assert.IsTrue(m.ConsumeWallHit(), "土ぼこり・揺れの合図");
            Assert.AreEqual(0f, new Vector2(m.KnockVelocity.x, m.KnockVelocity.z).magnitude, 1e-4f, "壁で横の勢いが止まる");
            m.Land();
            Assert.AreEqual(GruntState.Down, m.State);
        }

        [Test]
        public void Grunt_LightFlinchIsNotAWallSlam()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Default);
            m.Hit(5f, Vector3.forward, false, false, Vector3.back);
            Assert.IsFalse(m.HitWall(Vector3.back), "軽いのけぞりは壁に叩きつけない（押される速さが足りない）");
        }

        [Test]
        public void Grunt_ShieldStaggerStartsLoopsAndRecovers()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Shield);
            m.Tick(new GruntSenses(5f, 1f, false, -1f, 0f), 0.1f); // 盾を構える（Move）
            var r = m.Hit(15f, Vector3.back, false, false, Vector3.forward); // 盾を崩す威力（14 以上）・HP 30 は残る
            Assert.AreEqual(GruntHitResult.GuardBreak, r);
            StringAssert.EndsWith("_start", m.Animation, "よろめき始め");
            m.Tick(new GruntSenses(5f, 1f, false, 0.96f, 0f), 0.1f);
            StringAssert.EndsWith("_loop", m.Animation, "ふらつき");
            for (int i = 0; i < 20 && m.Animation.EndsWith("_loop"); i++) m.Tick(new GruntSenses(5f, 1f, false, 0.3f, 0f), 0.1f);
            StringAssert.EndsWith("_end", m.Animation, "立て直し");
            for (int i = 0; i < 20 && m.State == GruntState.GuardBroken; i++) m.Tick(new GruntSenses(5f, 1f, false, 0.3f, 0f), 0.1f);
            Assert.AreEqual(GruntState.Move, m.State);
        }

        // ---------------------------------------------------------------- とどめの組み（2026-10-25）

        [Test]
        public void Execution_OnlyPoiseBrokenCaptainOrHeavy()
        {
            var soldier = new GruntModel();
            soldier.Spawn(GruntSettings.Default);
            soldier.Hit(5f, Vector3.forward, false, false, Vector3.back, shape: HitShape.Low, heavy: true);
            Assert.AreEqual(GruntState.Down, soldier.State);
            Assert.IsFalse(soldier.CanExecute, "体幹の無い雑魚は倒れていても組みに入らない");

            var captain = new GruntModel();
            captain.Spawn(GruntSettings.Captain);
            Assert.IsFalse(captain.CanExecute, "隊長は体幹が無いので最初から入らない");
            captain.Hit(200f, Vector3.forward, false, false, Vector3.back);
            Assert.IsFalse(captain.CanExecute, "2026-11-16：どれだけ殴っても体幹で崩れない＝組みの機会が無い");
            captain.Hit(200f, Vector3.forward, false, true, Vector3.back, technique: true, heavy: true);
            Assert.IsFalse(captain.CanExecute, "強い一撃でも倒れない（のけぞるだけ）");

            var heavy = new GruntModel();
            heavy.Spawn(GruntSettings.Heavy);
            heavy.Tick(new GruntSenses(5f, 1f, false, -1f, 0f), 0.1f); // 大盾を構える
            for (int i = 0; i < 10 && !heavy.CanExecute; i++) heavy.Hit(8f, Vector3.back, false, false, Vector3.forward);
            Assert.IsTrue(heavy.CanExecute, "重装兵は大盾を崩されたらとどめの組みに入れる（別の仕組み）");
        }

        /// <summary>重装兵が大盾を崩されてよろめく所まで（組みに入れる状態）進める。</summary>
        static void BreakHeavyShield(GruntModel heavy)
        {
            heavy.Tick(new GruntSenses(5f, 1f, false, -1f, 0f), 0.1f); // 大盾を構える
            for (int i = 0; i < 12 && !heavy.CanExecute; i++) heavy.Hit(8f, Vector3.back, false, false, Vector3.forward);
        }

        [Test]
        public void Execution_HeavyStaggerAfterShieldBreak()
        {
            var heavy = new GruntModel();
            heavy.Spawn(GruntSettings.Heavy);
            heavy.Tick(new GruntSenses(5f, 1f, false, -1f, 0f), 0.1f); // 大盾を構える
            for (int i = 0; i < 10 && heavy.State != GruntState.GuardBroken; i++) heavy.Hit(8f, Vector3.back, false, false, Vector3.forward);
            Assert.AreEqual(GruntState.GuardBroken, heavy.State, "受け止め続けて大盾が崩れる");
            Assert.IsTrue(heavy.CanExecute);
        }

        [Test]
        public void Execution_IgnoresOtherHitsThenFinishKills()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Heavy); // 隊長は体幹廃止（2026-11-16）なので、組みに入れる重装兵で確かめる
            BreakHeavyShield(m);
            Assert.IsTrue(m.BeginExecution());
            Assert.AreEqual(GruntState.Executed, m.State);
            Assert.AreEqual(GruntModel.AnimExecuted, m.Animation);
            Assert.AreEqual(GruntHitResult.Ignored, m.Hit(500f, Vector3.forward, false, true, Vector3.back), "組みの最中はほかの一撃を受けない");
            int serial = m.AnimationSerial;
            Assert.IsTrue(m.FinishExecution());
            Assert.IsFalse(m.IsAlive);
            Assert.IsTrue(m.ConsumeDied(), "撃破として数える");
            Assert.AreEqual(serial, m.AnimationSerial, "アニメは組みのまま崩れ落ちる（再生し直さない）");
        }

        [Test]
        public void Execution_SafetyKillsIfFinalBlowNeverComes()
        {
            var m = new GruntModel();
            m.Spawn(GruntSettings.Heavy);
            BreakHeavyShield(m);
            m.BeginExecution();
            for (int i = 0; i < 50; i++) m.Tick(new GruntSenses(1f, 1f, false, 0.5f, 0f), 0.1f);
            Assert.IsFalse(m.IsAlive);
        }
    }
}

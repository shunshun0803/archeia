using System.Collections.Generic;
using NUnit.Framework;
using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// ボスの技選択（BossAttackSelector）と頭脳（BossModel）の単体テスト。
    /// 実 Animator 無しで、アニメ進捗（StateNormalizedTime）を手で与えて状態遷移を検証する。
    /// </summary>
    public class BossTests
    {
        const float Dt = 0.1f;

        // テスト用の技一覧：0 = 近距離の爪（正面）、1 = 尻尾（側面・背後）、2 = 飛びかかり（遠距離・第 2 形態）。
        static List<BossAttackDefinition> Moves() => new()
        {
            new BossAttackDefinition
            {
                Name = "Claw", StateName = "Attack1", ClipLength = 2f, Range = new Vector2(0, 5), Angle = new Vector2(0, 60),
                Weight = 1, TrackUntil = 0.3f, TrackTurnSpeed = 180, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "ClawR", Window = new Vector2(0.4f, 0.6f), Damage = 20 } },
            },
            new BossAttackDefinition
            {
                Name = "Tail", StateName = "Attack6", ClipLength = 2f, Range = new Vector2(0, 6), Angle = new Vector2(70, 180),
                Weight = 1, TrackUntil = 0f, EndPoint = 0.8f, RecoverySeconds = 0.5f,
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "Tail", Window = new Vector2(0.5f, 0.6f), Damage = 15 } },
            },
            new BossAttackDefinition
            {
                Name = "Pounce", StateName = "Attack8", ClipLength = 2f, MinPhase = 2, Range = new Vector2(7, 16), Angle = new Vector2(0, 40),
                Weight = 1, TrackUntil = 0.2f, EndPoint = 0.8f, RecoverySeconds = 1f, LungeDistance = 6f, LungeWindow = new Vector2(0.2f, 0.4f),
                Hits = new List<BossHitWindow> { new BossHitWindow { Part = "Head", Window = new Vector2(0.25f, 0.4f), Damage = 25 } },
            },
        };

        BossSettings _s;
        BossModel _model;

        [SetUp]
        public void SetUp()
        {
            _s = BossSettings.Default;
            _s.ObserveSeconds = new Vector2(0.2f, 0.2f); // 様子見を短く固定（テストを速く・決定的に）
            _s.FlightChance = 0f;                        // 飛行は飛行のテストでだけ有効にする
            _s.EntranceFromSky = false;                  // 空からの登場は登場のテストでだけ有効にする
            _s.StrafeChance = 0f;                        // 横歩きは横歩きのテストでだけ有効にする
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        void Tick(float distance, float angle, float nt = -1f) => _model.Tick(new BossSenses(distance, angle, nt), Dt);

        /// <summary>左右つきの角度で Tick（＋が右）。</summary>
        void TickSigned(float distance, float signedAngle, float nt = -1f) =>
            _model.Tick(new BossSenses(distance, Mathf.Abs(signedAngle), nt, signedAngle), Dt);

        /// <summary>眠り→咆哮→様子見まで進める。</summary>
        void Engage(float distance = 3f, float angle = 0f)
        {
            Tick(distance, angle);           // 近づかれて咆哮
            Tick(distance, angle, 0.95f);    // 咆哮が終わる → 様子見
        }

        // ---------------------------------------------------------------- 選択

        [Test]
        public void Selector_PicksByRangeAndAngle()
        {
            var moves = Moves();
            var cd = new float[moves.Count];
            Assert.AreEqual(0, BossAttackSelector.Select(moves, 1, 3f, 10f, -1, cd, 0.5), "正面の近距離は爪");
            Assert.AreEqual(1, BossAttackSelector.Select(moves, 1, 3f, 150f, -1, cd, 0.5), "背後は尻尾");
            Assert.AreEqual(-1, BossAttackSelector.Select(moves, 1, 10f, 10f, -1, cd, 0.5), "第 1 形態では遠距離技が無い");
            Assert.AreEqual(2, BossAttackSelector.Select(moves, 2, 10f, 10f, -1, cd, 0.5), "第 2 形態なら飛びかかり");
        }

        [Test]
        public void Selector_AvoidsRepeatAndRespectsCooldown()
        {
            var moves = Moves();
            moves[1].Angle = new Vector2(0, 180); // 尻尾も正面から出せるようにして候補を 2 つに
            var cd = new float[moves.Count];
            Assert.AreEqual(1, BossAttackSelector.Select(moves, 1, 3f, 10f, lastIndex: 0, cd, 0.0), "直前の爪は避ける");

            cd[1] = 5f;
            Assert.AreEqual(0, BossAttackSelector.Select(moves, 1, 3f, 10f, lastIndex: 0, cd, 0.0), "他が使えなければ直前の技も許す");
        }

        // ---------------------------------------------------------------- 流れ

        [Test]
        public void Dormant_UntilPlayerComesClose()
        {
            Tick(50f, 0f);
            Assert.AreEqual(BossState.Dormant, _model.State.CurrentValue);
            Tick(10f, 0f);
            Assert.AreEqual(BossState.Intro, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimRoar, _model.Animation);
        }

        [Test]
        public void Parry_InterruptsAttackAndStaggers()
        {
            Engage();
            Tick(3f, 0f); Tick(3f, 0f); Tick(3f, 0f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue);
            _model.ApplyParried();
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue, "弾かれた技はそこで止まる");
            Assert.AreEqual(BossModel.AnimStagger, _model.Animation, "よろける");
            int ticks = Mathf.CeilToInt(BossModel.ParryStaggerSeconds / Dt) - 2;
            for (int i = 0; i < ticks; i++) Tick(3f, 0f);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue, "よろけている間は動かない（反撃の隙）");
        }

        [Test]
        public void AttackFlow_TrackThenLockThenHitThenRecover()
        {
            Engage();
            Tick(3f, 0f); Tick(3f, 0f); Tick(3f, 0f); // 様子見 0.2 秒が明けて技を選ぶ
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue);
            Assert.AreEqual("Attack1", _model.Animation);

            Tick(3f, 0f, 0.1f);
            Assert.Greater(_model.TurnSpeed, 0f, "予備動作中は向き直る");
            Assert.AreEqual(0, _model.ActiveHits.Count);

            Tick(3f, 0f, 0.5f);
            Assert.AreEqual(0f, _model.TurnSpeed, "振り始めたら向きを固定（避けられる）");
            Assert.AreEqual(1, _model.ActiveHits.Count);
            Assert.AreEqual("ClawR", _model.ActiveHits[0].Part);

            Tick(3f, 0f, 0.85f);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue, "終了点で隙へ");
            Tick(3f, 0f);
            Assert.AreEqual(0f, _model.TurnSpeed, "隙の間は向き直らない（反撃のチャンス）");
        }

        [Test]
        public void Chase_WhenNoAttackInRange()
        {
            Engage(distance: 12f);
            Tick(12f, 0f); Tick(12f, 0f); Tick(12f, 0f);
            Assert.AreEqual(BossState.Chase, _model.State.CurrentValue);
            Tick(12f, 0f);
            Assert.Greater(_model.MoveSpeed, 0f, "遠いので歩いて近づく");
        }

        [Test]
        public void PoiseBreak_KnocksDownAndBoostsDamage()
        {
            Engage();
            for (int i = 0; i < 6; i++) _model.ApplyDamage(10f, 20f); // 体幹 120 を削りきる
            Assert.AreEqual(BossState.KnockdownStart, _model.State.CurrentValue);

            float before = _model.Hp.CurrentValue;
            _model.ApplyDamage(10f, 0f);
            Assert.AreEqual(before - 15f, _model.Hp.CurrentValue, 1e-3f, "ダウン中は 1.5 倍");

            Tick(3f, 0f, 0.96f);
            Assert.AreEqual(BossState.KnockdownLoop, _model.State.CurrentValue);
            for (int i = 0; i < 31; i++) Tick(3f, 0f);
            Assert.AreEqual(BossState.KnockdownEnd, _model.State.CurrentValue);
            Tick(3f, 0f, 0.96f);
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
            Assert.AreEqual(_model.CurrentMaxPoise, _model.Poise.CurrentValue, 1e-3f, "起き上がったら増えた最大体幹まで満タン");
        }

        [Test]
        public void PhaseShift_AtHalfHpAfterCurrentAction()
        {
            Engage();
            _model.ApplyDamage(_s.MaxHp * 0.55f, 0f);
            Assert.AreEqual(1, _model.Phase.CurrentValue, "変身はすぐではなく次の区切りで");

            Tick(3f, 0f); // 様子見中 → 咆哮へ
            Assert.AreEqual(BossState.PhaseShift, _model.State.CurrentValue);
            Tick(3f, 0f, 0.95f);
            Assert.AreEqual(2, _model.Phase.CurrentValue);
            Assert.AreEqual(_s.Phase2Speed, _model.AnimationSpeed, 1e-4f, "第 2 形態は速くなる");
        }

        [Test]
        public void Lunge_MovesForwardInsideWindow()
        {
            Engage(distance: 10f);
            _model.ApplyDamage(_s.MaxHp * 0.6f, 0f);
            Tick(10f, 0f); Tick(10f, 0f, 0.95f); // 第 2 形態へ
            Tick(10f, 0f); Tick(10f, 0f);        // 様子見（第 2 形態は半分）→ 飛びかかり
            Assert.AreEqual("Attack8", _model.Animation);

            Tick(10f, 0f, 0.3f);
            // 6m を 0.2×2 秒 / 速度 1.2 の区間で進む → 18 m/s
            Assert.AreEqual(6f / (0.2f * 2f / _s.Phase2Speed), _model.MoveSpeed, 1e-3f);
        }

        // ---------------------------------------------------------------- 動きの自然さ・脅威

        [Test]
        public void Turn_UsesTurnClipAndCommitsRotationAtEnd()
        {
            Engage();
            TickSigned(3f, -80f); // 左へ 80° 回り込まれた
            Assert.AreEqual(BossState.Turn, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimTurnL, _model.Animation);
            Assert.AreEqual(0f, _model.TurnSpeed, "旋回アニメ中はスクリプトで回さない（骨格ごとアニメが回す）");

            TickSigned(3f, -80f, 0.5f);
            Assert.AreEqual(0f, _model.TurnCommitDegrees);
            TickSigned(3f, -80f, 0.98f);
            Assert.AreEqual(-90f, _model.TurnCommitDegrees, "終わった瞬間に -90° を本体へ確定");
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
            Assert.AreEqual(0f, _model.AnimationFade, "待機へは即切り替え（同じ姿勢なのでつながる）");

            TickSigned(3f, 170f);
            Tick(3f, 0f); // 次の様子見で 180° 後ろ
            Assert.AreEqual(BossModel.AnimTurn180, _model.Animation, "真後ろは 180° 旋回");
        }

        [Test]
        public void Observe_SmallAngleOnlyNudges()
        {
            Engage();
            TickSigned(3f, 20f);
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue, "小さなずれでは旋回しない");
            Assert.AreEqual(_s.IdleTurnSpeed * _model.AnimationSpeed, _model.TurnSpeed, 1e-4f, "控えめな速さで合わせるだけ（形態の速度倍率込み）");
        }

        [Test]
        public void Strafe_CirclesAtMidRange()
        {
            _model.Dispose();
            _s.StrafeChance = 1f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 8f);
            Tick(8f, 0f); Tick(8f, 0f); Tick(8f, 0f);
            Assert.AreEqual(BossState.Strafe, _model.State.CurrentValue, "中距離では横歩きで間合いを測る");
            Assert.AreNotEqual(0f, _model.StrafeSpeed);
            Assert.AreEqual(_s.StrafeSpeed * _model.AnimationSpeed, Mathf.Abs(_model.StrafeSpeed), 1e-4f);
            for (int i = 0; i < 40 && _model.State.CurrentValue == BossState.Strafe; i++) Tick(8f, 0f);
            Assert.AreNotEqual(BossState.Strafe, _model.State.CurrentValue, "続けては横歩きしない");
        }

        [Test]
        public void Step_BacksOffWhenCrowded_ThenThrusts()
        {
            _model.Dispose();
            _s.StepChance = 1f;
            _s.StepSideRatio = 0f;
            _s.StepAttackChance = 1f;
            _s.StepRange = 3f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 2f);
            Tick(2f, 0f); Tick(2f, 0f); Tick(2f, 0f);
            Assert.AreEqual(BossState.Step, _model.State.CurrentValue, "懐に潜り込まれたらステップで下がる");
            Assert.AreEqual(BossModel.AnimStepB, _model.Animation);
            Tick(2f, 0f, 0.2f);
            Assert.AreEqual(-_s.StepDistance / _s.StepSeconds * _model.AnimationSpeed, _model.MoveSpeed, 1e-4f, "後ろへ等速で下がる");
            Assert.Greater(_model.TurnSpeed, 0f, "下がりながらプレイヤーを向く");
            Tick(4f, 0f, 0.85f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue, "下がって作った間合いからすぐ突く");
        }

        // ---------------------------------------------------------------- 機騎士ののけぞり（2026-10-27）

        void MakeKnight()
        {
            _model.Dispose();
            _s.FlinchDamage = 18f;
            _s.FlinchCooldown = 2f;
            _s.FlinchPush = 0.6f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage();
        }

        [Test]
        public void Flinch_OffByDefault()
        {
            Assert.AreEqual(0f, BossSettings.Default.FlinchDamage, "既定（大きなボス）はのけぞらない");
            Engage();
            Assert.IsFalse(_model.ApplyFlinch(50f, TinkerTinker.Combat.HitShape.Slash, TinkerTinker.Combat.HitSide.Front, true, true, true));
        }

        [Test]
        public void Flinch_StrongHitsFlinchAndPushBack_WithCooldown()
        {
            MakeKnight();
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
            Assert.IsFalse(_model.ApplyFlinch(8f, TinkerTinker.Combat.HitShape.Slash, TinkerTinker.Combat.HitSide.Front, false, false, false), "弱い一撃ではのけぞらない");
            Assert.IsTrue(_model.ApplyFlinch(8f, TinkerTinker.Combat.HitShape.Overhead, TinkerTinker.Combat.HitSide.Front, true, false, false), "強攻撃はのけぞる");
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue);
            StringAssert.StartsWith("R_", _model.Animation, "雑魚と同じ被弾パックのモーション");
            Tick(3f, 0f, 0.2f);
            Assert.Less(_model.MoveSpeed, 0f, "後ろへ押し戻される");
            Assert.IsFalse(_model.ApplyFlinch(30f, TinkerTinker.Combat.HitShape.Slash, TinkerTinker.Combat.HitSide.Front, true, true, true), "続けてはのけぞらない（ハメ防止）");
        }

        [Test]
        public void Flinch_NeverFallsDown_AndArmorWhileSwinging()
        {
            MakeKnight();
            Assert.IsTrue(_model.ApplyFlinch(30f, TinkerTinker.Combat.HitShape.Low, TinkerTinker.Combat.HitSide.Front, true, false, false));
            StringAssert.DoesNotStartWith("R_KnockDown", _model.Animation, "足払いでも倒れ込まない（ダウンと紛らわしい）");

            MakeKnight();
            for (int i = 0; i < 20 && _model.State.CurrentValue != BossState.Attack; i++) Tick(3f, 0f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue);
            Tick(3f, 0f, 0.5f); // 振っている最中（予備動作 0.3 の後）
            Assert.IsFalse(_model.ApplyFlinch(50f, TinkerTinker.Combat.HitShape.Slash, TinkerTinker.Combat.HitSide.Front, true, true, true), "振っている最中はのけぞらない");
        }

        [Test]
        public void Vanish_HidesThenReappearsWithItsAttack()
        {
            Assert.AreEqual(0f, BossSettings.Default.VanishChance, "既定（ドラゴン）は霧隠れしない");
            _model.Dispose();
            _s.VanishChance = 1f;
            _s.VanishRange = new Vector2(1f, 10f);
            _s.VanishOutSeconds = 0.5f; // 1 フレーム（Dt）より長く＝跳んでいる最中を見られる
            _s.VanishSeconds = 0.5f;
            _s.VanishAttack = 1; // テスト用：尻尾（全方向でなくても、現れた瞬間は角度を問わず出す）
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 4f);
            for (int i = 0; i < 20 && _model.State.CurrentValue != BossState.Vanish; i++) Tick(4f, 0f);
            Assert.AreEqual(BossState.Vanish, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimVanish, _model.Animation);
            Tick(4f, 0f);
            Assert.IsFalse(_model.IsVanished, "まず後ろへ跳ぶ（まだ見える）");
            Assert.Less(_model.MoveSpeed, 0f, "跳ぶ間は後ろへ下がる");
            for (int i = 0; i < 10; i++) Tick(4f, 0f);
            Assert.IsTrue(_model.IsVanished, "跳んだあと霧に消える");
            Assert.IsFalse(_model.ApplyDamage(50f, 50f), "消えている間は斬れない");
            int serial = _model.ReappearSerial;
            for (int i = 0; i < 40 && _model.State.CurrentValue == BossState.Vanish; i++) Tick(4f, 0f);
            Assert.AreEqual(serial + 1, _model.ReappearSerial, "現れる合図（Presenter が背後へ移す）");
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue, "現れてすぐ霧隠れの技");
            Assert.AreEqual(1, _model.CurrentAttackIndex);
            Assert.IsFalse(_model.IsVanished);
        }

        [Test]
        public void Leap_RisesHidesDropsAndLands()
        {
            Assert.AreEqual(0f, BossSettings.Default.LeapChance, "既定（ドラゴン）は大跳躍しない");
            _model.Dispose();
            _s.LeapChance = 1f;
            _s.LeapPhase = 1;
            _s.LeapChain = 1;
            _s.LeapRiseSeconds = 0.3f;
            _s.LeapHangSeconds = 0.5f;
            _s.LeapFallSeconds = 0.3f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 4f);
            for (int i = 0; i < 20 && _model.State.CurrentValue != BossState.Leap; i++) Tick(4f, 0f);
            Assert.AreEqual(BossState.Leap, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimLeapStart, _model.Animation, "まずしゃがんで踏み切る");
            Tick(4f, 0f, _s.LeapTakeOffPoint + 0.01f);
            Assert.AreEqual(BossModel.AnimLeapAir, _model.Animation, "地面を蹴って宙へ");
            Assert.IsTrue(_model.IsAirborne);
            int aim = _model.LeapAimSerial;
            for (int i = 0; i < 10 && _model.LeapAimSerial == aim; i++) Tick(4f, 0f);
            Assert.AreEqual(aim + 1, _model.LeapAimSerial, "霧の上で着地点を決める");
            Assert.IsTrue(_model.IsVanished, "霧の上では姿が無い");
            Assert.IsFalse(_model.ApplyDamage(50f, 50f), "消えている間は斬れない");
            int drop = _model.LeapDropSerial, impact = _model.LeapImpactSerial;
            for (int i = 0; i < 20 && _model.LeapImpactSerial == impact; i++) Tick(4f, 0f);
            Assert.AreEqual(drop + 1, _model.LeapDropSerial, "着地点の真上から落ちる");
            Assert.AreEqual(impact + 1, _model.LeapImpactSerial, "地面に着いて衝撃波");
            Assert.AreEqual(0f, _model.CurrentAltitude, 1e-4f);
            Assert.AreEqual(BossModel.AnimLeapLand, _model.Animation);
            Tick(4f, 0f, 0.95f);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue, "着地の後は隙");
        }

        [Test]
        public void Leap_ChainsInPhase2Only()
        {
            _model.Dispose();
            _s.LeapChance = 1f;
            _s.LeapPhase = 1;
            _s.LeapChain = 3;
            _s.LeapRiseSeconds = 0.1f;
            _s.LeapHangSeconds = 0.1f;
            _s.LeapFallSeconds = 0.1f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 4f);
            for (int i = 0; i < 20 && _model.State.CurrentValue != BossState.Leap; i++) Tick(4f, 0f);
            for (int i = 0; i < 40 && _model.State.CurrentValue == BossState.Leap; i++) Tick(4f, 0f, _model.Animation == BossModel.AnimLeapLand ? 0.95f : _s.LeapTakeOffPoint + 0.01f);
            Assert.AreEqual(1, _model.LeapImpactSerial, "第 1 形態は 1 回だけ跳ぶ");
        }

        [Test]
        public void Stance_CountersWhenStruck_AndReleasesWhenLeftAlone()
        {
            Assert.AreEqual(0f, BossSettings.Default.StanceChance, "既定（ドラゴン）は構えない");
            _model.Dispose();
            _s.StanceChance = 1f;
            _s.StanceRange = new Vector2(1f, 10f);
            _s.StanceSeconds = 0.5f;
            _s.StanceCooldown = 0f;
            _s.StanceCounterAttack = 1;
            _s.StanceReleaseAttack = 0;
            _s.StanceDamageScale = 0.1f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 4f);
            for (int i = 0; i < 20 && _model.State.CurrentValue != BossState.Stance; i++) Tick(4f, 0f);
            Assert.AreEqual(BossState.Stance, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimStance, _model.Animation);

            // 斬りかかる → 受け流し（ダメージは 1 割・体幹は削れない）→ 返しの居合。
            float hp = _model.Hp.CurrentValue, poise = _model.Poise.CurrentValue;
            Assert.IsTrue(_model.ApplyDamage(50f, 50f));
            Assert.IsTrue(_model.ConsumeDeflected(), "構えで受け流した");
            Assert.IsFalse(_model.ConsumeDeflected(), "1 回読んだら消える");
            Assert.AreEqual(hp - 5f, _model.Hp.CurrentValue, 0.01f);
            Assert.AreEqual(poise, _model.Poise.CurrentValue, 0.01f, "構えの間は体幹が削れない");
            int counter = _model.CounterSerial;
            Tick(4f, 0f);
            Assert.AreEqual(counter + 1, _model.CounterSerial);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue, "返しの居合");
            Assert.AreEqual(1, _model.CurrentAttackIndex);

            // 次の構えは放っておく → 時間切れで踏み込みの居合。
            for (int i = 0; i < 200 && _model.State.CurrentValue != BossState.Stance; i++) Tick(4f, 0f);
            Assert.AreEqual(BossState.Stance, _model.State.CurrentValue);
            for (int i = 0; i < 40 && _model.State.CurrentValue == BossState.Stance; i++) Tick(4f, 0f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue, "時間切れで踏み込みの居合");
            Assert.AreEqual(0, _model.CurrentAttackIndex);
        }

        [Test]
        public void Vanish_HasCooldown()
        {
            _model.Dispose();
            _s.VanishChance = 1f;
            _s.VanishRange = new Vector2(1f, 10f);
            _s.VanishOutSeconds = 0.1f;
            _s.VanishSeconds = 0.1f;
            _s.VanishCooldown = 30f;
            _s.VanishAttack = -1; // 技なし：現れたら様子見へ
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 4f);
            Tick(4f, 0f); Tick(4f, 0f); Tick(4f, 0f);
            Assert.AreEqual(BossState.Vanish, _model.State.CurrentValue);
            for (int i = 0; i < 30 && _model.State.CurrentValue == BossState.Vanish; i++) Tick(4f, 0f);
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
            Tick(4f, 0f); Tick(4f, 0f); Tick(4f, 0f);
            Assert.AreNotEqual(BossState.Vanish, _model.State.CurrentValue, "クールダウン中は続けて消えない");
        }

        [Test]
        public void Step_HasCooldown_AndIsOffByDefault()
        {
            Assert.AreEqual(0f, BossSettings.Default.StepChance, "ドラゴン（既定）はステップしない");
            _model.Dispose();
            _s.StepChance = 1f;
            _s.StepSideRatio = 0f;
            _s.StepAttackChance = 0f;
            _s.StepRange = 3f;
            _s.StepCooldown = 5f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 2f);
            Tick(2f, 0f); Tick(2f, 0f); Tick(2f, 0f);
            Assert.AreEqual(BossState.Step, _model.State.CurrentValue);
            Tick(2f, 0f, 0.85f);
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue, "突かない時は様子見へ");
            Tick(2f, 0f); Tick(2f, 0f); Tick(2f, 0f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue, "クールダウン中は続けて下がらず攻める");
        }

        [Test]
        public void FollowUp_ChainsWithoutRecovery()
        {
            var moves = Moves();
            moves[0].FollowUps = new List<int> { 0 }; // 爪 → 爪（テスト用に自分自身へ連携）
            _model.Dispose();
            _s.FollowUpChance = 1f;
            _s.MaxFollowUps = 2;
            _model = new BossModel();
            _model.Initialize(_s, moves, seed: 1);
            Engage();
            Tick(3f, 0f); Tick(3f, 0f); Tick(3f, 0f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue);
            int serial = _model.AttackSerial;

            Tick(3f, 0f, 0.85f);
            Assert.AreEqual(BossState.Attack, _model.State.CurrentValue, "隙を作らず連携へ");
            Assert.AreEqual(serial + 1, _model.AttackSerial, "別の一振り（多段防止が効く）");
            Tick(3f, 0f, 0.85f);
            Assert.AreEqual(serial + 2, _model.AttackSerial, "2 回目の連携");
            Tick(3f, 0f, 0.85f);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue, "MaxFollowUps を使い切ったら隙");
        }

        [Test]
        public void Delay_HoldsWindupThenSwingsFast()
        {
            var moves = Moves();
            moves[0].DelayChance = 1f;
            _model.Dispose();
            _model = new BossModel();
            _model.Initialize(_s, moves, seed: 1);
            Engage();
            Tick(3f, 0f); Tick(3f, 0f); Tick(3f, 0f);
            Assert.AreEqual("Attack1", _model.Animation);

            Tick(3f, 0f, 0.1f);
            Assert.AreEqual(1f, _model.AnimationSpeedScale, "溜めの前は普通の速さ");
            Tick(3f, 0f, 0.26f); // TrackUntil(0.3)×0.8 を過ぎた
            Assert.Less(_model.AnimationSpeedScale, 0.5f, "溜め：ほぼ止まる");
            Assert.Greater(_model.TurnSpeed, 0f, "溜め中はプレイヤーを見つめる（向き直る）");
            for (int i = 0; i < 10; i++) Tick(3f, 0f, 0.27f); // 溜めが明ける（最大 0.85 秒）
            Assert.Greater(_model.AnimationSpeedScale, 1f, "溜めのあと一気に振る");
        }

        [Test]
        public void Recovery_PlaysStanceReturnClipUntilDone()
        {
            var moves = Moves();
            moves[0].RecoveryAnimation = BossModel.AnimLanding;
            _model.Dispose();
            _model = new BossModel();
            _model.Initialize(_s, moves, seed: 1);
            Engage();
            Tick(3f, 0f); Tick(3f, 0f); Tick(3f, 0f);
            Tick(3f, 0f, 0.85f);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimLanding, _model.Animation, "立ち姿勢から待機へ戻るクリップ");
            for (int i = 0; i < 20; i++) Tick(3f, 0f, 0.5f);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue, "戻りクリップの途中では次へ行かない");
            Tick(3f, 0f, 0.96f);
            Assert.AreEqual(BossState.Observe, _model.State.CurrentValue);
        }

        // ---------------------------------------------------------------- 登場

        void SetUpEntrance(float engageDistance)
        {
            _model.Dispose();
            _s.EntranceFromSky = true;
            _s.EngageDistance = engageDistance;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
        }

        [Test]
        public void Entrance_HiddenAboveUntilSummoned()
        {
            SetUpEntrance(engageDistance: 0f); // 近づいても始まらない＝外から Summon する設定
            Assert.AreEqual(BossState.Hidden, _model.State.CurrentValue);
            Assert.IsTrue(_model.IsHidden);
            Assert.AreEqual(_s.EntranceAltitude, _model.CurrentAltitude, 1e-4f, "上空で待機");

            for (int i = 0; i < 5; i++) Tick(1f, 0f);
            Assert.AreEqual(BossState.Hidden, _model.State.CurrentValue, "EngageDistance 0 なら近づいても出てこない");
            Assert.IsFalse(_model.ApplyDamage(100f, 100f), "姿が無い間は攻撃を受け付けない");
            Assert.AreEqual(_s.MaxHp, _model.Hp.CurrentValue);

            _model.Summon();
            Assert.AreEqual(BossState.Arrive, _model.State.CurrentValue);
            Assert.IsFalse(_model.IsHidden);
            Assert.IsTrue(_model.IsAirborne, "降りてくる間は押し合いしない");
        }

        [Test]
        public void Entrance_ProximitySummonsThenLandsAndRoars()
        {
            SetUpEntrance(engageDistance: 22f);
            Tick(30f, 0f);
            Assert.AreEqual(BossState.Hidden, _model.State.CurrentValue, "遠いうちは出てこない");
            Tick(20f, 0f);
            Assert.AreEqual(BossState.Arrive, _model.State.CurrentValue, "近づくと呼び寄せる");

            // EntranceSeconds かけて降りてくる → 残り 1.5m で着地へ。
            for (int i = 0; i < 100 && _model.State.CurrentValue == BossState.Arrive; i++) Tick(20f, 0f);
            Assert.AreEqual(BossState.Landing, _model.State.CurrentValue);

            Tick(20f, 0f, _s.LandingImpactPoint + 0.01f);
            Assert.AreEqual(1, _model.LandingSerial, "着地で地面を叩く（衝撃波）");
            Assert.AreEqual(0f, _model.CurrentAltitude, 1e-4f);

            // 着地が終わったら隙ではなく咆哮（戦闘開始）へ。
            Tick(20f, 0f, 0.95f);
            Assert.AreEqual(BossState.Intro, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimRoar, _model.Animation);
        }

        [Test]
        public void Roar_SignalsOncePerRoar()
        {
            Engage(); // 咆哮の途中は進捗を与えずに終わらせている → 声の通知は安全弁でなく進捗で出る
            int afterIntro = _model.RoarSerial;

            // 第 2 形態への咆哮：声の瞬間（RoarPeakPoint）を過ぎたら 1 回だけ増える。
            _model.ApplyDamage(_s.MaxHp * 0.55f, 0f);
            Tick(3f, 0f); // 様子見 → 形態変化の咆哮
            Assert.AreEqual(BossState.PhaseShift, _model.State.CurrentValue);
            Tick(3f, 0f, _s.RoarPeakPoint * 0.5f);
            Assert.AreEqual(afterIntro, _model.RoarSerial, "声の瞬間の前は鳴らない");
            Tick(3f, 0f, _s.RoarPeakPoint + 0.05f);
            Tick(3f, 0f, _s.RoarPeakPoint + 0.2f);
            Assert.AreEqual(afterIntro + 1, _model.RoarSerial, "1 回の咆哮で 1 回だけ");
        }

        // ---------------------------------------------------------------- 飛行

        /// <summary>必ず飛ぶ設定で作り直し、第 2 形態の様子見まで進める。</summary>
        void SetUpFlight(bool classicOnly = true)
        {
            _model.Dispose();
            _s.FlightChance = 1f;
            if (classicOnly)
            {
                // 斉射→急降下の基本の流れだけを見る（旋回飛行・急襲・空中ブレスは別のテストで）。
                _s.AirCircleSpeed = 0f;
                _s.AirSwoops = 0;
                _s.AirBreaths = 0;
            }
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 10f);
            _model.ApplyDamage(_s.MaxHp * 0.6f, 0f);
            Tick(10f, 0f); Tick(10f, 0f, 0.95f); // 第 2 形態へ
            Assert.AreEqual(2, _model.Phase.CurrentValue);
        }

        /// <summary>状態が変わるまで（最大 n 回）同じ入力で Tick する。</summary>
        void TickUntilLeaves(BossState state, float distance, float nt, int n = 100)
        {
            for (int i = 0; i < n && _model.State.CurrentValue == state; i++) Tick(distance, 0f, nt);
        }

        [Test]
        public void Flight_NeverInPhase1()
        {
            _model.Dispose();
            _s.FlightChance = 1f;
            _model = new BossModel();
            _model.Initialize(_s, Moves(), seed: 1);
            Engage(distance: 3f);
            for (int i = 0; i < 5; i++) Tick(3f, 0f);
            Assert.AreNotEqual(BossState.TakeOff, _model.State.CurrentValue, "第 1 形態では飛ばない");
        }

        [Test]
        public void Flight_TakeOffVolleysDiveAndLand()
        {
            SetUpFlight();
            Tick(10f, 0f); Tick(10f, 0f); // 様子見 → 飛び立ち
            Assert.AreEqual(BossState.TakeOff, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimTakeOff, _model.Animation);
            Assert.IsTrue(_model.IsAirborne);

            // 跳躍の途中（0.5）ではまだ持ち上げない。頂点（0.78〜0.92）で持ち上げ、終わったら滞空へ。
            Tick(10f, 0f, 0.5f);
            Assert.AreEqual(0f, _model.CurrentAltitude, 1e-4f, "跳躍の頂点までは持ち上げない（アニメが跳ぶ）");
            int gust = _model.TakeOffSerial;
            Tick(10f, 0f, 0.85f);
            Assert.Greater(_model.CurrentAltitude, 0f, "頂点で持ち上げ始める");
            Assert.AreEqual(gust + 1, _model.TakeOffSerial, "地面を蹴った合図（衝撃波）");
            Tick(10f, 0f, 0.95f);
            Assert.AreEqual(BossState.AirHover, _model.State.CurrentValue);
            Assert.AreEqual(_s.FlightAltitude, _model.CurrentAltitude, 1e-4f, "滞空の高さ");

            // 斉射 × VolleysPerFlight。1 回の斉射で ShotsPerVolley 発。
            for (int v = 0; v < _s.VolleysPerFlight; v++)
            {
                TickUntilLeaves(BossState.AirHover, 10f, -1f);
                Assert.AreEqual(BossState.AirAttack, _model.State.CurrentValue, $"{v + 1} 回目の斉射");
                int before = _model.ProjectileSerial;
                Tick(10f, 0f, 0.2f);
                Assert.AreEqual(before, _model.ProjectileSerial, "溜めの間は撃たない");
                Tick(10f, 0f, 0.5f);
                Tick(10f, 0f, 0.8f);
                Assert.AreEqual(before + _s.ShotsPerVolley, _model.ProjectileSerial, "発射進捗を過ぎた分だけ撃つ");
                Tick(10f, 0f, 0.95f);
                bool last = v == _s.VolleysPerFlight - 1;
                Assert.AreEqual(last ? BossState.Dive : BossState.AirHover, _model.State.CurrentValue,
                                last ? "最後の斉射のあとは間を空けずに急降下" : "斉射の合間は滞空");
            }

            // 撃ち終えたら急降下：プレイヤーへ突っ込む。
            Assert.AreEqual(BossState.Dive, _model.State.CurrentValue);
            Tick(10f, 0f, 0.5f);
            Assert.AreEqual(_s.DiveSpeed * _s.Phase2Speed, _model.MoveSpeed, 1e-3f);

            // 近づいたら着地。途中で地面を叩き、終わったら長い隙。
            Tick(_s.DiveEndDistance - 0.5f, 0f, 0.5f);
            Assert.AreEqual(BossState.Landing, _model.State.CurrentValue);
            Assert.IsFalse(_model.IsAirborne);
            Tick(3f, 0f, _s.LandingImpactPoint + 0.01f);
            Assert.AreEqual(1, _model.LandingSerial, "着地の衝撃波は 1 回");
            Tick(3f, 0f, 0.95f);
            Assert.AreEqual(1, _model.LandingSerial);
            Assert.AreEqual(BossState.Recover, _model.State.CurrentValue);
            Assert.AreEqual(0f, _model.CurrentAltitude, 1e-4f, "着地したら高さ 0");

            // 隙は LandingRecoverySeconds（第 2 形態の速度で割る）。その間は動かない。
            int recoverTicks = 0;
            while (_model.State.CurrentValue == BossState.Recover && recoverTicks < 100) { Tick(3f, 0f); recoverTicks++; }
            Assert.GreaterOrEqual(recoverTicks * Dt, _s.LandingRecoverySeconds / _s.Phase2Speed - Dt);

            // 着地直後は飛行のクールダウン中なので、すぐには飛ばない。
            Assert.AreNotEqual(BossState.TakeOff, _model.State.CurrentValue);
        }

        [Test]
        public void Flight_CirclesSwoopsAndBreathes()
        {
            SetUpFlight(classicOnly: false);
            // 既定：旋回飛行 9m/s・急襲 1・ブレス 1・斉射 2
            Tick(10f, 0f); Tick(10f, 0f);
            Tick(10f, 0f, 0.95f); // 飛び立ち完了
            Assert.AreEqual(BossState.AirHover, _model.State.CurrentValue);
            Assert.AreEqual(BossModel.AnimHover, _model.Animation, "空に上がったら、まずその場で滞空して見下ろす（すぐ攻撃しない）");
            Tick(14f, 0f);
            Assert.AreEqual(0f, _model.MoveSpeed, "見下ろしの間は動かない");
            for (int i = 0; i < 20 && _model.Animation == BossModel.AnimHover; i++) Tick(14f, 0f);
            Assert.AreEqual(BossState.AirHover, _model.State.CurrentValue, "見下ろしのあとも、まだ攻撃せず旋回");
            Assert.AreEqual(BossModel.AnimFly, _model.Animation, "旋回飛行（前へ飛ぶ）");
            Tick(14f, 0f); // 旋回飛行の 1 フレーム目
            Assert.Greater(_model.MoveSpeed, 0f);
            Assert.IsFalse(float.IsNaN(_model.DesiredPlayerAngle), "プレイヤーを横に見ながら回る");
            Assert.AreEqual(90f, Mathf.Abs(_model.DesiredPlayerAngle), 30f);

            // 予定（斉射×2・急襲・ブレス）を全部こなしてから急降下する。
            bool swooped = false, breathed = false, volleyed = false;
            var prev = _model.State.CurrentValue;
            float localNt = 0f;
            for (int i = 0; i < 2000 && _model.State.CurrentValue != BossState.Dive; i++)
            {
                var st = _model.State.CurrentValue;
                if (st != prev) { localNt = 0f; prev = st; } // 状態が変わったらクリップの進捗は 0 から
                float dist = st == BossState.Swoop ? 4f : 14f;
                bool clip = st == BossState.AirAttack || st == BossState.AirBreath;
                Tick(dist, 0f, clip ? localNt : -1f);
                localNt += 0.05f;
                if (_model.State.CurrentValue == BossState.Swoop && _model.ActiveHits.Count > 0) swooped = true;
                if (_model.State.CurrentValue == BossState.AirBreath && _model.ActiveHits.Count > 0 && _model.ActiveHits[0].Part == "Breath") breathed = true;
                if (_model.State.CurrentValue == BossState.AirAttack) volleyed = true;
            }
            Assert.AreEqual(BossState.Dive, _model.State.CurrentValue, "予定を使い切ったら急降下");
            Assert.IsTrue(volleyed, "斉射した");
            Assert.IsTrue(swooped, "急襲で爪が当たる区間があった");
            Assert.IsTrue(breathed, "空中ブレスの区間があった");
        }

        [Test]
        public void Lunge_ShortensToStopBeforePlayer()
        {
            // 飛びかかり（最大 6m・射程 7〜16m）を 8m の相手に出す → 「2.5m 手前まで」＝5.5m に縮める。
            Engage(distance: 8f);
            _model.ApplyDamage(_s.MaxHp * 0.6f, 0f);
            Tick(8f, 0f); Tick(8f, 0f, 0.95f); // 第 2 形態へ
            Tick(8f, 0f); Tick(8f, 0f);
            Assert.AreEqual("Attack8", _model.Animation);
            Tick(8f, 0f, 0.3f);
            float windowSeconds = 0.2f * 2f / _s.Phase2Speed;
            Assert.AreEqual(5.5f / windowSeconds, _model.MoveSpeed, 1e-3f, "プレイヤーの 2.5m 手前で止まる距離だけ踏み込む");
        }

        [Test]
        public void Flight_PoiseNotReducedInAir()
        {
            SetUpFlight();
            Tick(10f, 0f); Tick(10f, 0f);
            Assert.IsTrue(_model.IsAirborne);
            float poise = _model.Poise.CurrentValue;
            float hp = _model.Hp.CurrentValue;
            _model.ApplyDamage(10f, 999f);
            Assert.AreEqual(poise, _model.Poise.CurrentValue, "空中では体幹が削れない（ダウンしない）");
            Assert.AreEqual(hp - 10f, _model.Hp.CurrentValue, 1e-3f, "HP は減る");
            Assert.IsTrue(_model.IsAirborne);
        }

        [Test]
        public void Flight_DeathInAirFallsToGround()
        {
            SetUpFlight();
            Tick(10f, 0f); Tick(10f, 0f);
            Tick(10f, 0f, 0.95f); // 飛び立ち完了＝滞空の高さ
            Assert.Greater(_model.CurrentAltitude, 0f);
            _model.ApplyDamage(99999f, 0f);
            Assert.AreEqual(BossState.Dead, _model.State.CurrentValue);
            for (int i = 0; i < 10; i++) Tick(10f, 0f);
            Assert.AreEqual(0f, _model.CurrentAltitude, 1e-4f, "空中で倒されたら落ちてくる");
        }

        [Test]
        public void Death_IgnoresFurtherDamage()
        {
            Engage();
            Assert.IsTrue(_model.ApplyDamage(99999f, 0f));
            Assert.AreEqual(BossState.Dead, _model.State.CurrentValue);
            Assert.IsFalse(_model.ApplyDamage(10f, 10f), "撃破後はダメージを受け付けない");
        }
    }
}
